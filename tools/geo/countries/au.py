"""Australia: 544 áreas de gobierno local (LGA) de 2022.

Fuente: Australian Bureau of Statistics, ASGS Edition 3, Local Government Areas 2022,
vía data/lga2022.rda del paquete absmapsdata (wfmackey, CC BY 4.0 de la ABS).

Descarga y dependencia:
    git clone --depth 1 https://github.com/wfmackey/absmapsdata <fuentes>/absmapsdata
    pip install rdata

Se excluyen los códigos estadísticos que no son territorio (No usual address, Migratory -
Offshore - Shipping), «Outside Australia» y los Otros Territorios (Christmas, Cocos, Jervis
Bay, Norfolk), que no son estados en ISO 3166-2:AU. Las zonas no incorporadas de cada estado
se conservan; la del Territorio de la Capital es Canberra.
Nombre: el de la ABS sin el estado entre paréntesis (ya lo dice la subdivisión).
Código: AU + código LGA de 5 dígitos (AU17200 = Sydney).
"""
import re
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code
from countries._result import Result

COUNTRY = "AU"
LABEL = "Municipio"
EXPECTED = 544
SOURCE_TEXT = "ABS, ASGS Local Government Areas 2022 (544 áreas de gobierno local; código AU + código LGA de 5 dígitos)"

ISO_BY_OFFICIAL = {"1": "AU-NSW", "2": "AU-VIC", "3": "AU-QLD", "4": "AU-SA", "5": "AU-WA",
                   "6": "AU-TAS", "7": "AU-NT", "8": "AU-ACT"}
STATE_SUFFIX = re.compile(r"\s*\((NSW|Vic\.|Qld|SA|WA|Tas\.|NT|ACT)\)$")
NAMES = {"89399": "Unincorporated ACT (Canberra)"}


def build(sources: Path, cat: Catalog) -> Result:
    import rdata  # pip install rdata

    parsed = rdata.parser.parse_file(str(sources / "absmapsdata" / "data" / "lga2022.rda"))
    lga = rdata.conversion.convert(parsed, default_encoding="utf8")["lga2022"]
    items, updates = [], {}
    for r in lga.itertuples():
        code, name, state = str(r.lga_code_2022), str(r.lga_name_2022), str(r.state_code_2021)
        if state not in ISO_BY_OFFICIAL or code.endswith(("9499", "9799")):
            continue
        iso = ISO_BY_OFFICIAL[state]
        if not code.startswith(state):
            raise ValueError(f"{code} {name} no es del estado {state}")
        updates[iso] = {"official": state, "officialSource": "ABS"}
        unincorporated = code.endswith("9399")
        items.append({
            "code": municipality_code(COUNTRY, code),
            "subdivision": iso,
            "name": NAMES.get(code) or STATE_SUFFIX.sub("", name).strip(),
            "type": "Área no incorporada" if unincorporated else "Área de gobierno local",
        })
    disambiguate(items, lambda m: None)
    # Nombres en español de los estados (el catálogo traía traducciones literales).
    updates["AU-NT"]["name"] = "Territorio del Norte"
    updates["AU-WA"]["name"] = "Australia Occidental"
    updates["AU-SA"]["name"] = "Australia Meridional"
    return Result(municipalities=items, subdivision_updates=updates)
