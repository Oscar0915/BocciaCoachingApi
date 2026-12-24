"""Canadá: 5.161 subdivisiones censales (municipios y sus equivalentes) del censo de 2021.

Fuente: Statistics Canada, Clasificación Geográfica Estándar 2021 (subdivisiones censales,
CSD), vía data/CSD.rda y data/CD.rda del paquete joellecayen/canadianmaps (límites del censo
2021, Statistics Canada Open Licence).

Descarga y dependencia:
    git clone --depth 1 https://github.com/joellecayen/canadianmaps <fuentes>/canadianmaps
    pip install rdata

Incluye ciudades, pueblos, municipios rurales, reservas indígenas pobladas y territorios no
organizados: todo el país queda cubierto, como en la clasificación oficial.
Nombre: el oficial sin la abreviatura de tipo, que pasa a `type` («Montréal (V)» -> Montréal,
Ciudad). Código: CA + CSDUID de 7 dígitos (CA2466023 = Montréal, CA3520005 = Toronto).
"""
import re
from collections import defaultdict
from pathlib import Path

from geo_catalog import Catalog, municipality_code, norm
from countries._result import Result

COUNTRY = "CA"
LABEL = "Municipio"
EXPECTED = 5161
SOURCE_TEXT = ("Statistics Canada, subdivisiones censales 2021 (5.161 municipios y equivalentes; "
               "código CA + CSDUID de 7 dígitos)")

ISO_BY_OFFICIAL = {"10": "CA-NL", "11": "CA-PE", "12": "CA-NS", "13": "CA-NB", "24": "CA-QC",
                   "35": "CA-ON", "46": "CA-MB", "47": "CA-SK", "48": "CA-AB", "59": "CA-BC",
                   "60": "CA-YT", "61": "CA-NT", "62": "CA-NU"}
TYPES = {
    "IRI": "Reserva indígena", "S-É": "Asentamiento indígena", "SE": "Asentamiento indígena",
    "T": "Pueblo", "TV": "Pueblo", "VL": "Villa", "VN": "Villa nórdica", "V": "Ciudad", "CY": "Ciudad",
    "C": "Ciudad", "MÉ": "Municipio", "MU": "Municipio", "M": "Municipio", "RM": "Municipio rural",
    "MD": "Distrito municipal", "DM": "Municipio de distrito", "TP": "Municipio (township)",
    "CT": "Cantón", "CU": "Cantón unido", "P": "Parroquia", "PE": "Parroquia", "RDA": "Área electoral regional",
    "NO": "Territorio no organizado", "SNO": "Territorio no organizado", "SV": "Villa de verano",
    "RV": "Villa turística", "HAM": "Aldea", "SC": "Comunidad", "ID": "Distrito de mejoras",
    "SM": "Municipio especializado", "TI": "Tierra inuit", "TC": "Tierra cri", "TK": "Tierra naskapi",
    "VC": "Villa cri", "VK": "Villa naskapi", "NV": "Villa nórdica", "NH": "Aldea nórdica",
    "RCR": "Comunidad rural", "RGM": "Municipio regional", "SG": "Gobierno autónomo",
    "CG": "Gobierno comunitario", "IGD": "Distrito de gobierno indígena", "LGD": "Distrito de gobierno local",
    "FD": "Distrito de bomberos", "RMU": "Municipio regional", "MRM": "Municipio rural regional",
    "GR": "Gobierno regional", "CV": "Ciudad", "CN": "Tierra de la Corona", "SA": "Área especial",
    "IM": "Municipio insular", "TWL": "Tierras tsawwassen", "TAL": "Tierras de tratado",
    "NL": "Tierras nisga'a", "SÉ": "Asentamiento", "SET": "Asentamiento", "TL": "Tierras teslin",
    "CC": "Comunidad cartaria",
}
OTHER = "Subdivisión censal"
TYPE_RE = re.compile(r"\s*\(([^()]+)\)$")


def load(path: Path, name: str):
    import rdata  # pip install rdata

    parsed = rdata.parser.parse_file(str(path))
    # Los textos del paquete vienen en latin-1 sin marca de codificación.
    return rdata.conversion.convert(parsed, default_encoding="latin1", force_default_encoding=True)[name]


def split(raw: str) -> tuple[str, str]:
    raw = " ".join(raw.split())
    m = TYPE_RE.search(raw)
    if not m:
        return raw, ""
    return raw[: m.start()].strip(), m.group(1)


def build(sources: Path, cat: Catalog) -> Result:
    base = sources / "canadianmaps" / "data"
    csd, cd = load(base / "CSD.rda", "CSD"), load(base / "CD.rda", "CD")
    divisions = {str(r.rmapshaperid): split(str(r.CDNAME))[0] for r in cd.itertuples()}

    items, updates = [], {}
    for r in csd.itertuples():
        uid, pr = str(r.rmapshaperid), str(r.PRUID)
        if len(uid) != 7 or not uid.startswith(pr):
            raise ValueError(f"CSDUID inesperado {uid} ({r.CDNAME})")
        iso = ISO_BY_OFFICIAL[pr]
        updates[iso] = {"official": pr, "officialSource": "Statistics Canada"}
        name, abbr = split(str(r.CDNAME))
        kind = TYPES.get(abbr, OTHER)
        items.append({"code": municipality_code(COUNTRY, uid), "subdivision": iso, "name": name,
                      "type": kind, "_cd": divisions.get(uid[:4], ""), "_kind": kind})

    # Homónimos en una provincia: tipo si los distingue; si no, la división censal.
    groups = defaultdict(list)
    for m in items:
        groups[(m["subdivision"], norm(m["name"]))].append(m)
    for same in groups.values():
        if len(same) < 2:
            continue
        by_kind = len({m["_kind"] for m in same}) == len(same)
        by_cd = len({m["_cd"] for m in same}) == len(same)
        for m in same:
            if by_kind:
                q = m["_kind"].lower()
            elif by_cd:
                q = m["_cd"]
            else:
                q = f"{m['_kind'].lower()}, {m['_cd']}"
            m["name"] = f"{m['name']} ({q})"
    again = defaultdict(list)
    for m in items:
        again[(m["subdivision"], norm(m["name"]))].append(m["code"])
    dup = {k: v for k, v in again.items() if len(v) > 1}
    if dup:
        raise ValueError(f"Homónimos sin resolver: {list(dup.items())[:5]}")
    for m in items:
        m.pop("_cd"), m.pop("_kind")
    return Result(municipalities=items, subdivision_updates=updates)
