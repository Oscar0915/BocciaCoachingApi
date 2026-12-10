"""Ecuador: 223 cantones.

Fuente: Comité Nacional de Límites Internos (CONALI), Organización Territorial del
Estado, versión del 17 de julio de 2026 (incluye Sevilla Don Bosco, cantón 222, y
Borbón, cantón 223). Códigos DPA del clasificador geográfico estadístico del INEC.
Se lee del catálogo `dpa` del paquete geoecu 0.4.2 (CRAN, MIT; datos CC BY).

Descarga y dependencia:
    git clone --depth 1 https://github.com/cran/geoecu <fuentes>/geoecu
    pip install rdata            # para leer geoecu/data/dpa.rda

Se excluyen las zonas en estudio (Jaramijó-Manta 1390 y Juval 9006): no son cantones.
"""
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code, norm, with_city
from countries._result import Result

COUNTRY = "EC"
LABEL = "Cantón"
EXPECTED = 223
SOURCE_TEXT = ("CONALI / INEC, Organización Territorial del Estado, julio de 2026 "
               "(223 cantones; código EC + código DPA de 4 dígitos)")

# Código DPA de la provincia -> ISO 3166-2.
ISO_BY_OFFICIAL = {
    "01": "EC-A", "02": "EC-B", "03": "EC-F", "04": "EC-C", "05": "EC-X", "06": "EC-H",
    "07": "EC-O", "08": "EC-E", "09": "EC-G", "10": "EC-I", "11": "EC-L", "12": "EC-R",
    "13": "EC-M", "14": "EC-S", "15": "EC-N", "16": "EC-Y", "17": "EC-P", "18": "EC-T",
    "19": "EC-Z", "20": "EC-W", "21": "EC-U", "22": "EC-D", "23": "EC-SD", "24": "EC-SE",
}

# Cantón -> ciudad conocida, cuando la cabecera se llama distinto (según la cabecera
# cantonal del CONALI; Coca, Limones y Bucay son el nombre de uso común).
CITY = {
    "0403": "El Ángel", "0405": "San Gabriel", "0503": "El Corazón", "0505": "San Miguel",
    "0603": "Villa La Unión", "0703": "Paccha", "0714": "La Victoria", "0802": "Limones",
    "0804": "Rosa Zárate", "0908": "Velasco Ibarra", "0921": "General Villamil",
    "0925": "Narcisa de Jesús", "0927": "Bucay", "1002": "Atuntaqui", "1102": "Cariamanga",
    "1106": "Amaluza", "1109": "Catacocha", "1110": "Alamor", "1206": "Catarama",
    "1302": "Calceta", "1314": "Bahía de Caráquez", "1316": "Sucre", "1401": "Macas",
    "1405": "Méndez", "1412": "Santiago", "1507": "Baeza", "1601": "Puyo", "1703": "Machachi",
    "1704": "Tabacundo", "1705": "Sangolquí", "1902": "Zumba", "1903": "Guayzimi",
    "1904": "28 de Mayo", "1907": "Zumbi", "2001": "Puerto Baquerizo Moreno",
    "2002": "Puerto Villamil", "2003": "Puerto Ayora", "2101": "Nueva Loja",
    "2102": "Lumbaquí", "2103": "Puerto El Carmen", "2105": "La Bonita",
    "2106": "El Dorado de Cascales", "2107": "Tarapoa", "2201": "Coca",
    "2202": "Nuevo Rocafuerte",
}

# Nombres que no salen bien del paso a mayúsculas/minúsculas o que se conocen distinto.
NAMES = {"1701": "Quito"}
TYPES = {"1701": "Distrito metropolitano"}

SMALL = {"de", "del", "la", "las", "los", "y", "el"}


def title(text: str) -> str:
    words = " ".join(text.split()).lower().split(" ")
    out = []
    for i, w in enumerate(words):
        if i > 0 and w in SMALL:
            out.append(w)
        elif w.startswith("("):
            out.append("(" + w[1:2].upper() + w[2:])
        else:
            out.append(w[:1].upper() + w[1:])
    return " ".join(out)


def build(sources: Path, cat: Catalog) -> Result:
    import rdata  # pip install rdata

    dpa = rdata.read_rda(str(sources / "geoecu" / "data" / "dpa.rda"))["dpa"]
    cantons = dpa[dpa["tipo"] != "zona en estudio"][["dpa_canton", "canton", "dpa_provin", "provincia"]]
    cantons = cantons.drop_duplicates().sort_values("dpa_canton")

    iso_names = {s["code"]: s["name"] for s in cat.subdivisions(COUNTRY)}
    items, updates = [], {}
    for row in cantons.itertuples():
        iso = ISO_BY_OFFICIAL[row.dpa_provin]
        if norm(iso_names[iso]) != norm(row.provincia):
            raise ValueError(f"{row.dpa_provin} {row.provincia} no corresponde a {iso} {iso_names[iso]}")
        updates[iso] = {"official": row.dpa_provin, "officialSource": "INEC"}
        code = str(row.dpa_canton)
        items.append({
            "code": municipality_code(COUNTRY, code),
            "subdivision": iso,
            "name": with_city(NAMES.get(code) or title(row.canton), CITY.get(code)),
            "type": TYPES.get(code, LABEL),
            "_qualifier": None,
        })
    disambiguate(items, lambda m: m["_qualifier"])
    return Result(municipalities=items, subdivision_updates=updates)
