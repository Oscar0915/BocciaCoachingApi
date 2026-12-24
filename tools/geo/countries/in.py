"""India: 790 distritos (diciembre de 2026).

Fuente: Ministerio de Panchayati Raj, Local Government Directory (LGD), con el código LGD
de cada distrito. Se tomó de la página pública https://lgdirectory.gov.in/downloadDirectory.do
(la lista de distritos de cada estado que carga el propio formulario) y se guardó como
districts.txt con «código de estado|estado|código LGD|distrito».

Descarga:
    En la página de descarga del LGD, elegir «All Districts of India» y guardar el resultado
    en <fuentes>/in/districts.txt con ese formato (una línea por distrito).

En India el nivel equivalente al municipio para ubicar a una persona es el distrito (los
tehsil o mandal son más de 6.000 y cambian de nombre según el estado).
Código: IN + código LGD de 3 dígitos (IN438 = Ahmedabad).
"""
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code
from countries._result import Result

COUNTRY = "IN"
LABEL = "Distrito"
EXPECTED = 790
SOURCE_TEXT = "Local Government Directory (LGD), diciembre de 2026 (790 distritos; código IN + código LGD de 3 dígitos)"

ISO_BY_OFFICIAL = {
    "35": "IN-AN", "28": "IN-AP", "12": "IN-AR", "18": "IN-AS", "10": "IN-BR", "4": "IN-CH",
    "22": "IN-CG", "7": "IN-DL", "38": "IN-DH", "30": "IN-GA", "24": "IN-GJ", "6": "IN-HR",
    "2": "IN-HP", "1": "IN-JK", "20": "IN-JH", "29": "IN-KA", "32": "IN-KL", "37": "IN-LA",
    "31": "IN-LD", "23": "IN-MP", "27": "IN-MH", "14": "IN-MN", "17": "IN-ML", "15": "IN-MZ",
    "13": "IN-NL", "21": "IN-OD", "34": "IN-PY", "3": "IN-PB", "8": "IN-RJ", "11": "IN-SK",
    "33": "IN-TN", "36": "IN-TS", "16": "IN-TR", "9": "IN-UP", "5": "IN-UK", "19": "IN-WB",
}
NAMES = {"766": "Mauganj", "749": "NTR", "553": "Lakshadweep", "760": "Manendragarh-Chirmiri-Bharatpur"}


def build(sources: Path, cat: Catalog) -> Result:
    items, updates = [], {}
    for line in (sources / "in" / "districts.txt").read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        state, _, code, name = (p.strip() for p in line.split("|"))
        iso = ISO_BY_OFFICIAL[state]
        updates[iso] = {"official": state.zfill(2), "officialSource": "LGD"}
        items.append({"code": municipality_code(COUNTRY, code.zfill(3)), "subdivision": iso,
                      "name": NAMES.get(code, name), "type": LABEL})
    disambiguate(items, lambda m: None)
    return Result(municipalities=items, subdivision_updates=updates)
