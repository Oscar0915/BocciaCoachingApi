"""China: 2.852 divisiones de nivel de condado (distritos, condados, ciudades de nivel de
condado, banderas y sus formas autónomas) de 2023.

Fuente: Oficina Nacional de Estadística (国家统计局), Códigos de división administrativa para
estadística 2023 (corte 30-06-2023), vía dist/areas.csv y dist/cities.csv del repositorio
modood/Administrative-divisions-of-China (la ONE dejó de publicar los códigos en 2024).

Descarga y dependencia:
    git clone --depth 1 https://github.com/modood/Administrative-divisions-of-China <fuentes>/cn
    pip install pypinyin

Se excluyen las zonas estadísticas que no son divisiones administrativas (códigos con 71 a 79
en los dígitos 5-6: zonas de desarrollo, parques industriales), el comité administrativo de
Da Qaidam y las aguas de las islas Zhongsha. Hong Kong, Macao y Taiwán no tienen municipios
en esta fuente.
Nombre: pinyin sin tonos y sin el sufijo de tipo, que queda en `type` (东城区 -> Dongcheng,
长阳土家族自治县 -> Changyang; los de una sílaba lo conservan: 城区 -> Chengqu). Código: CN + código de 6 dígitos (CN110101 = Dongcheng).
"""
import csv
import re
from collections import defaultdict
from pathlib import Path

from geo_catalog import Catalog, municipality_code, norm
from countries._result import Result

COUNTRY = "CN"
LABEL = "Condado"
EXPECTED = 2852
SOURCE_TEXT = ("Oficina Nacional de Estadística de China, códigos de división administrativa 2023 "
               "(2.852 divisiones de nivel de condado; código CN + código de 6 dígitos)")

ISO_BY_OFFICIAL = {
    "11": "CN-BJ", "12": "CN-TJ", "13": "CN-HE", "14": "CN-SX", "15": "CN-NM", "21": "CN-LN",
    "22": "CN-JL", "23": "CN-HL", "31": "CN-SH", "32": "CN-JS", "33": "CN-ZJ", "34": "CN-AH",
    "35": "CN-FJ", "36": "CN-JX", "37": "CN-SD", "41": "CN-HA", "42": "CN-HB", "43": "CN-HN",
    "44": "CN-GD", "45": "CN-GX", "46": "CN-HI", "50": "CN-CQ", "51": "CN-SC", "52": "CN-GZ",
    "53": "CN-YN", "54": "CN-XZ", "61": "CN-SN", "62": "CN-GS", "63": "CN-QH", "64": "CN-NX",
    "65": "CN-XJ",
}
EMPTY = ["CN-HK", "CN-MO", "CN-TW"]
SKIP = {"460323", "632857"}
RENAME = {"460321": ("西沙区", "Xisha"), "460322": ("南沙区", "Nansha")}

ETHNIC = (
    "蒙古 回 藏 维吾尔 苗 彝 壮 布依 朝鲜 满 侗 瑶 白 土家 哈尼 哈萨克 傣 黎 傈僳 佤 畲 高山 拉祜 水 东乡 纳西 "
    "景颇 柯尔克孜 土 达斡尔 仫佬 羌 布朗 撒拉 毛南 仡佬 锡伯 阿昌 普米 塔吉克 怒 乌孜别克 俄罗斯 鄂温克 德昂 "
    "保安 裕固 京 塔塔尔 独龙 鄂伦春 赫哲 门巴 珞巴 基诺"
).split()
ETHNIC_RE = re.compile("(?:" + "|".join(sorted((e + "族" for e in ETHNIC), key=len, reverse=True)) + ")+自治([县旗])$")
SUFFIXES = [("林区", "Distrito forestal"), ("特区", "Distrito especial"), ("新区", "Nuevo distrito"), ("区", "Distrito"),
            ("县", "Condado"), ("市", "Ciudad de nivel de condado"), ("旗", "Bandera")]


def split_name(name: str) -> tuple[str, str]:
    m = ETHNIC_RE.search(name)
    if m:
        kind = "Condado autónomo" if m.group(1) == "县" else "Bandera autónoma"
        # Si el nombre es el del pueblo (鄂温克族自治旗), el nombre es el pueblo: Ewenki.
        return (name[: m.start()] or name.split("族")[0]), kind
    for suffix, kind in SUFFIXES:
        if suffix == "新区" and len(name) < 4:
            continue  # 清新区 es Qingxin (distrito), no «Qing» + nuevo distrito
        if name.endswith(suffix) and len(name) > len(suffix):
            return name[: -len(suffix)], kind
    raise ValueError(f"Sufijo desconocido: {name}")


def pinyin(text: str) -> str:
    from pypinyin import Style, lazy_pinyin  # pip install pypinyin

    syl = lazy_pinyin(text, style=Style.NORMAL, errors="ignore")
    out = syl[0]
    for s in syl[1:]:
        out += ("'" if s[:1] in "aoe" else "") + s
    return out[:1].upper() + out[1:]


def build(sources: Path, cat: Catalog) -> Result:
    base = sources / "cn" / "dist"
    with (base / "cities.csv").open(encoding="utf-8") as f:
        prefectures = {r["code"]: r["name"] for r in csv.DictReader(f)}
    with (base / "areas.csv").open(encoding="utf-8") as f:
        rows = list(csv.DictReader(f))

    items, updates = [], {}
    for r in rows:
        code, name = r["code"], r["name"].strip()
        if code in SKIP or 70 <= int(code[4:6]) <= 79:
            continue
        iso = ISO_BY_OFFICIAL[code[:2]]
        updates[iso] = {"official": code[:2], "officialSource": "NBS"}
        if code in RENAME:
            name, latin = RENAME[code][0], RENAME[code][1]
            kind = "Distrito"
        else:
            stem, kind = split_name(name)
            # Nombres de una sílaba conservan el sufijo, como se escriben en pinyin (城区 -> Chengqu).
            latin = pinyin(stem if len(stem) > 1 else name)
        pref = prefectures.get(code[:4], "")
        pref_latin = "" if pref in ("市辖区", "县", "省直辖县级行政区划", "自治区直辖县级行政区划") else pinyin(
            re.sub(r"(市|地区|盟|自治州)$", "", pref) or pref)
        items.append({"code": municipality_code(COUNTRY, code), "subdivision": iso, "name": latin,
                      "type": kind, "_pref": pref_latin, "_kind": kind})

    # Homónimos en una misma provincia: prefectura; si no alcanza, también el tipo.
    groups = defaultdict(list)
    for m in items:
        groups[(m["subdivision"], norm(m["name"]))].append(m)
    for same in groups.values():
        if len(same) < 2:
            continue
        by_pref = len({m["_pref"] for m in same}) == len(same) and all(m["_pref"] for m in same)
        by_kind = len({m["_kind"] for m in same}) == len(same)
        for m in same:
            if by_pref:
                q = m["_pref"]
            elif by_kind:
                q = m["_kind"].lower()
            else:
                q = ", ".join(x for x in (m["_pref"], m["_kind"].lower()) if x)
            m["name"] = f"{m['name']} ({q})"
    again = defaultdict(int)
    for m in items:
        again[(m["subdivision"], norm(m["name"]))] += 1
    dup = [k for k, n in again.items() if n > 1]
    if dup:
        raise ValueError(f"Homónimos sin resolver: {dup[:5]}")
    for m in items:
        m.pop("_pref"), m.pop("_kind")
    return Result(municipalities=items, subdivision_updates=updates, empty_subdivisions=EMPTY)
