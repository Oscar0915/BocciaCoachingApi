"""Reino Unido: 361 autoridades locales (local authority districts y unitary authorities).

Fuente: Office for National Statistics (códigos GSS) y registros oficiales de autoridades
locales de Inglaterra, Escocia, Gales e Irlanda del Norte, vía data/uk_local_authorities.csv
del repositorio mysociety/uk_local_authority_names_and_codes (actualizado en noviembre de 2026).
Se toman las autoridades vigentes de nivel inferior o unitario: 296 en Inglaterra, 32 en
Escocia, 22 en Gales y 11 en Irlanda del Norte.

Descarga:
    git clone --depth 1 https://github.com/mysociety/uk_local_authority_names_and_codes <fuentes>/uk

Código: el GSS (E08000012) tiene letras, así que se pasa a 6 dígitos sin perder nada:
nación (E=1, W=2, S=3, N=4) + tipo de entidad (2 dígitos) + número (3 últimos dígitos).
E08000012 (Liverpool) -> GB108012.
"""
import csv
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code
from countries._result import Result

COUNTRY = "GB"
LABEL = "Autoridad local"
EXPECTED = 361
SOURCE_TEXT = ("ONS / registros de autoridades locales, noviembre de 2026 (361 autoridades locales; "
               "código GB + código GSS en 6 dígitos)")

ISO_BY_NATION = {"England": "GB-ENG", "Scotland": "GB-SCT", "Wales": "GB-WLS", "Northern Ireland": "GB-NIR"}
NATION_DIGIT = {"E": "1", "W": "2", "S": "3", "N": "4"}
TYPES = {
    "NMD": "Distrito", "UA": "Autoridad unitaria", "MD": "Distrito metropolitano",
    "LBO": "Distrito de Londres", "CC": "Ciudad de Londres", "SCO": "Área de concejo",
    "WPA": "Área principal", "NID": "Distrito",
}


def gss_to_code(gss: str) -> str:
    if len(gss) != 9 or gss[0] not in NATION_DIGIT or not gss[1:].isdigit() or gss[3:6] != "000":
        raise ValueError(f"Código GSS inesperado: {gss}")
    return NATION_DIGIT[gss[0]] + gss[1:3] + gss[6:]


def build(sources: Path, cat: Catalog) -> Result:
    rows = list(csv.DictReader((sources / "uk" / "data" / "uk_local_authorities.csv").open(encoding="utf-8")))
    items = []
    for r in rows:
        if r["current-authority"] != "True" or r["lower-or-unitary"] != "True":
            continue
        items.append({
            "code": municipality_code(COUNTRY, gss_to_code(r["gss-code"])),
            "subdivision": ISO_BY_NATION[r["nation"]],
            "name": r["nice-name"].strip(),
            "type": TYPES[r["local-authority-type"]],
        })
    disambiguate(items, lambda m: None)
    # El nombre ISO de Gales venía con texto de más ("Wales [Cymru GB-CYM]").
    return Result(municipalities=items, subdivision_updates={"GB-WLS": {"name": "Wales"}})
