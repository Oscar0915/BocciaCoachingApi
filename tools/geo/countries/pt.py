"""Portugal: 308 municipios (concelhos).

Fuente: Direção-Geral do Território, Carta Administrativa Oficial de Portugal (CAOP),
con el código DICO del INE (distrito o isla + concelho, 4 dígitos). Se lee de
Portugal_Municipalities.geojson del repositorio nmota/caop_GeoJSON (generado desde el
servicio WFS de la DGT).

Descarga:
    git clone --depth 1 https://github.com/nmota/caop_GeoJSON <fuentes>/caop_GeoJSON

Los distritos 31 y 32 (Madeira) van a PT-30 y los 41 a 49 (islas de las Azores) a PT-20.
Código: PT + DICO (PT1313 = Póvoa de Varzim).
"""
import json
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code, norm
from countries._result import Result
from countries._texto import title_case

COUNTRY = "PT"
LABEL = "Municipio"
EXPECTED = 308
SOURCE_TEXT = "DGT, Carta Administrativa Oficial de Portugal (308 concelhos; código PT + DICO de 4 dígitos)"

SMALL = {"de", "da", "do", "das", "dos", "e", "a", "o"}
NAMES = {"Calheta de S. Jorge": "Calheta"}  # Nombre oficial del INE (en la isla de São Jorge)


def iso_for(district: str) -> str:
    n = int(district)
    if 31 <= n <= 32:
        return "PT-30"
    if 41 <= n <= 49:
        return "PT-20"
    return f"PT-{n:02d}"


def build(sources: Path, cat: Catalog) -> Result:
    data = json.loads((sources / "caop_GeoJSON" / "Portugal_Municipalities.geojson").read_text(encoding="utf-8"))
    iso_names = {s["code"]: s["name"] for s in cat.subdivisions(COUNTRY)}
    items, updates = [], {}
    for f in data["features"]:
        p = f["properties"]
        dico = p.get("DICO") or p.get("Codigo")
        name = p.get("Concelho") or p.get("MUNICIPIO")
        district = dico[:2]
        iso = iso_for(district)
        if iso not in ("PT-20", "PT-30"):
            if norm(iso_names[iso]) != norm(p.get("Distrito") or ""):
                raise ValueError(f"{dico} {p.get('Distrito')} no corresponde a {iso} {iso_names[iso]}")
            updates[iso] = {"official": district, "officialSource": "INE"}
        name = title_case(name, SMALL)
        items.append({
            "code": municipality_code(COUNTRY, dico),
            "subdivision": iso,
            "name": NAMES.get(name, name),
            "type": LABEL,
            "_island": p.get("ILHA") or p.get("Ilha_1"),
        })
    disambiguate(items, lambda m: m["_island"] and title_case(m["_island"], SMALL))
    for m in items:
        m.pop("_island")
    return Result(municipalities=items, subdivision_updates=updates)
