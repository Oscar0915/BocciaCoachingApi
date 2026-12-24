"""Japón: 1.741 municipios (792 ciudades, 23 barrios especiales de Tokio, 743 pueblos y 183 villas).

Fuente: Ministerio del Interior y Comunicaciones (総務省), Código de Entidades Locales
(全国地方公共団体コード) al 1 de enero de 2024, vía cities.json del paquete
nojimage/local-gov-code-jp.

La lectura en kana sale de localgovjp (code4fukui), que escribe bien los diptongos con kana
pequeña (しょうない, no しようない); si un municipio no está ahí se usa la de nojimage.

Descarga y dependencia:
    git clone --depth 1 https://github.com/nojimage/local-gov-code-jp <fuentes>/local-gov-code-jp
    git clone --depth 1 https://github.com/code4fukui/localgovjp <fuentes>/localgovjp
    pip install pykakasi

Se excluyen las 6 villas de las islas Kuriles del Sur (códigos 01695 a 01700), que el código
incluye pero no administra Japón. Los barrios de las ciudades designadas no se incluyen:
la ciudad es el municipio.
Nombre: lectura oficial en kana pasada a romaji Hepburn sin macrones (Sapporo, Chuo, Osaka),
sin el sufijo de tipo (-shi, -ku, -machi/-cho, -mura/-son), que queda en `type`.
Código: JP + código de 5 dígitos sin el dígito de control (JP13101 = Chiyoda).
"""
import csv
import json
import re
from pathlib import Path

from geo_catalog import Catalog, municipality_code, norm
from countries._result import Result

COUNTRY = "JP"
LABEL = "Municipio"
EXPECTED = 1741
SOURCE_TEXT = ("Ministerio del Interior de Japón, Código de Entidades Locales, enero de 2024 "
               "(1.741 municipios; código JP + código de 5 dígitos)")

TYPES = {"市": "Ciudad", "区": "Barrio especial", "町": "Pueblo", "村": "Villa"}
KANA_SUFFIX = {"市": ("し",), "区": ("く",), "町": ("ちょう", "まち"), "村": ("むら", "そん")}
KURILES = {f"0{n}" for n in range(1695, 1701)}
# Lecturas compuestas que la regla de vocales largas acortaría mal (nombre oficial en romaji).
NAMES = {"01560": "Takinoue", "35216": "San'yo-Onoda", "35305": "Suo-Oshima", "44212": "Bungo-Ono",
         "44213": "Bungo-Takada"}
# Homónimos del mismo tipo: se distinguen por la subprefectura de Hokkaido.
QUALIFIER = {"01361": "Hiyama", "01514": "Soya"}


def romaji(kana: str, converter) -> str:
    text = "".join(part["hepburn"] for part in converter.convert(kana))
    # Vocales largas sin macrón (Tokyo, Chuo, Osaka). Las pocas palabras compuestas donde la
    # vocal siguiente empieza otra palabra (Takinoue, Bungo-Ono) van en NAMES.
    text = re.sub(r"uu", "u", text)
    text = re.sub(r"o[ou]", "o", text)
    text = re.sub(r"\s+", " ", text).strip()
    return " ".join(w[:1].upper() + w[1:] for w in text.split(" "))


def build(sources: Path, cat: Catalog) -> Result:
    import pykakasi  # pip install pykakasi

    conv = pykakasi.kakasi()
    rows = json.loads((sources / "local-gov-code-jp" / "cities.json").read_text(encoding="utf-8"))
    with (sources / "localgovjp" / "localgovjp-utf8.csv").open(encoding="utf-8-sig") as f:
        kana_by_code = {r["lgcode"][:5]: r["citykana"].strip() for r in csv.DictReader(f)}
    iso_codes = {s["code"] for s in cat.subdivisions(COUNTRY)}
    items, updates = [], {}
    for r in rows:
        code5 = r["code"][:5]
        if code5 in KURILES:
            continue
        pref = r["code"][:2]
        iso = f"JP-{pref}"
        if iso not in iso_codes:
            raise ValueError(f"Prefectura desconocida {pref}")
        updates[iso] = {"official": pref, "officialSource": "MIC"}
        kanji = r["city_name"]
        kana = kana_by_code.get(code5) or r["city_kana"]
        if " " in kana:  # localgovjp separa ciudad y barrio; aquí solo hay municipios
            kana = r["city_kana"]
        kind = kanji[-1]
        suffix = next((s for s in KANA_SUFFIX[kind] if kana.endswith(s)), None)
        if suffix is None:
            raise ValueError(f"Lectura sin sufijo esperado: {kanji} {kana}")
        items.append({
            "code": municipality_code(COUNTRY, code5),
            "subdivision": iso,
            "name": NAMES.get(code5) or romaji(kana[: -len(suffix)], conv),
            "type": TYPES[kind],
            "_kanji": kanji,
        })

    # Homónimos en romaji dentro de una prefectura: se agrega el tipo (o la subprefectura).
    groups: dict = {}
    for m in items:
        groups.setdefault((m["subdivision"], norm(m["name"])), []).append(m)
    for same in groups.values():
        if len(same) < 2:
            continue
        by_type = len({m["type"] for m in same}) == len(same)
        for m in same:
            code5 = m["code"][len(COUNTRY):]
            q = QUALIFIER.get(code5) or (m["type"].lower() if by_type else None)
            if not q:
                raise ValueError(f"Homónimo sin calificador: {m['name']} ({m['_kanji']})")
            m["name"] = f"{m['name']} ({q})"
    for m in items:
        m.pop("_kanji")
    return Result(municipalities=items, subdivision_updates=updates)
