"""Finlandia: 308 municipios (kunta) de 2026.

Fuente: Tilastokeskus (Statistics Finland), clasificación de municipios 2026
(kunta_1_20260101) y su correspondencia con las regiones (maakunta). Se lee del
conjunto `municipality_key` del paquete geofi (rOpenGov, BSD-2), que la replica año a año.

Descarga y dependencia:
    git clone --depth 1 https://github.com/rOpenGov/geofi <fuentes>/geofi
    pip install rdata            # para leer geofi/data/municipality_key.rda

Nombre: el del idioma mayoritario del municipio (finés, o sueco donde el sueco es mayoría,
como Pargas o todo Åland). Código: FI + número de municipio de 3 dígitos (FI091 = Helsinki).
"""
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code, norm
from countries._result import Result

COUNTRY = "FI"
LABEL = "Municipio"
EXPECTED = 308
SOURCE_TEXT = "Tilastokeskus, municipios 2026 (308 municipios; código FI + número de municipio de 3 dígitos)"

# Código de región (maakunta) de Tilastokeskus -> ISO 3166-2.
ISO_BY_OFFICIAL = {
    "01": "FI-18", "02": "FI-19", "04": "FI-17", "05": "FI-06", "06": "FI-11", "07": "FI-16",
    "08": "FI-09", "09": "FI-02", "10": "FI-04", "11": "FI-15", "12": "FI-13", "13": "FI-08",
    "14": "FI-03", "15": "FI-12", "16": "FI-07", "17": "FI-14", "18": "FI-05", "19": "FI-10",
    "21": "FI-01",
}


def build(sources: Path, cat: Catalog) -> Result:
    import rdata  # pip install rdata

    key = rdata.read_rda(str(sources / "geofi" / "data" / "municipality_key.rda"))["municipality_key"]
    rows = key[key["year"] == 2026.0]

    iso_names = {s["code"]: s["name"] for s in cat.subdivisions(COUNTRY)}
    items, updates = [], {}
    for r in rows.itertuples():
        region = f"{int(r.maakunta_code):02d}"
        iso = ISO_BY_OFFICIAL[region]
        if norm(iso_names[iso]) not in (norm(r.maakunta_name_fi), norm(r.maakunta_name_sv),
                                        norm("Landskapet " + r.maakunta_name_sv)):
            raise ValueError(f"{region} {r.maakunta_name_fi} no corresponde a {iso} {iso_names[iso]}")
        updates[iso] = {"official": region, "officialSource": "Tilastokeskus"}
        swedish = int(r.kielisuhde_code) in (2, 3)  # 2 = bilingüe, sueco mayoritario; 3 = solo sueco
        items.append({
            "code": municipality_code(COUNTRY, f"{int(r.kunta):03d}"),
            "subdivision": iso,
            "name": (r.municipality_name_sv if swedish else r.municipality_name_fi).strip(),
            "type": LABEL,
        })
    disambiguate(items, lambda m: None)
    return Result(municipalities=items, subdivision_updates=updates)
