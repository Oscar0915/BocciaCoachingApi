"""Sudáfrica: 213 municipios (8 metropolitanos y 205 locales).

Fuente: Municipal Demarcation Board (límites de 2016, vigentes en las elecciones de 2021) con
los nombres actuales, vía la lista de municipios de Wikipedia (List of municipalities in
South Africa), copiada en municipalities.txt como «código MDB|nombre|provincia».

Descarga:
    Copiar la tabla de https://en.wikipedia.org/wiki/List_of_municipalities_in_South_Africa
    en <fuentes>/za/municipalities.txt (una línea por municipio).

Los municipios de distrito no se incluyen: agrupan a los locales y no son el lugar donde vive
nadie. El código MDB tiene letras (EC101, CPT), así que se pasa a 4 dígitos:
provincia según Stats SA (WC=1, EC=2, NC=3, FS=4, KZN=5, NW=6, GT=7, MP=8, LIM=9) +
los 3 dígitos del municipio local (EC101 -> ZA2101); los metropolitanos usan 00 + número
(CPT -> ZA1001, JHB -> ZA7002).
"""
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code
from countries._result import Result

COUNTRY = "ZA"
LABEL = "Municipio"
EXPECTED = 213
SOURCE_TEXT = ("Municipal Demarcation Board (213 municipios metropolitanos y locales; "
               "código ZA + provincia y código MDB en 4 dígitos)")

PROVINCES = {  # prefijo MDB -> (dígito Stats SA, ISO 3166-2, nombre en la lista)
    "WC": ("1", "ZA-WC", "Western Cape"), "EC": ("2", "ZA-EC", "Eastern Cape"),
    "NC": ("3", "ZA-NC", "Northern Cape"), "FS": ("4", "ZA-FS", "Free State"),
    "KZN": ("5", "ZA-KZN", "KwaZulu-Natal"), "NW": ("6", "ZA-NW", "North West"),
    "GT": ("7", "ZA-GP", "Gauteng"), "MP": ("8", "ZA-MP", "Mpumalanga"),
    "LIM": ("9", "ZA-LP", "Limpopo"),
}
METROS = {"CPT": "1001", "BUF": "2001", "NMA": "2002", "MAN": "4001", "ETH": "5001",
          "EKU": "7001", "JHB": "7002", "TSH": "7003"}


def build(sources: Path, cat: Catalog) -> Result:
    by_name = {v[2]: (k, *v) for k, v in PROVINCES.items()}
    items, updates = [], {}
    for line in (sources / "za" / "municipalities.txt").read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        mdb, name, province = (p.strip() for p in line.split("|"))
        prefix, digit, iso, _ = by_name[province]
        if mdb in METROS:
            official, kind = METROS[mdb], "Municipio metropolitano"
            if not official.startswith(digit):
                raise ValueError(f"{mdb} no es de {province}")
        else:
            if not mdb.startswith(prefix) or len(mdb) != len(prefix) + 3:
                raise ValueError(f"Código MDB inesperado {mdb} ({province})")
            official, kind = digit + mdb[len(prefix):], "Municipio local"
        updates[iso] = {"official": digit, "officialSource": "Stats SA"}
        items.append({"code": municipality_code(COUNTRY, official), "subdivision": iso,
                      "name": name, "type": kind})
    disambiguate(items, lambda m: None)
    return Result(municipalities=items, subdivision_updates=updates)
