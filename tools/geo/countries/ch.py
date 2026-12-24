"""Suiza: 2.110 municipios (Gemeinden / communes / comuni) al 1 de enero de 2026.

Fuente: Bundesamt für Statistik (BFS), Amtliches Gemeindeverzeichnis, vía swissBOUNDARIES3D
(swisstopo) en el paquete npm swiss-maps 4.7.0 (Interactive Things, datos 2026).
El archivo de 2026 trae el número BFS y el cantón pero no el nombre: los nombres salen del
archivo de 2024 del mismo paquete, y los municipios creados en 2025 o con número nuevo
están en NEW_NAMES (BFS, fusiones 2025 y 2026; Moutier pasó a Jura en 2026).

Descarga y dependencia:
    npm pack swiss-maps@4.7.0 && tar xzf swiss-maps-4.7.0.tgz -C <fuentes>/swiss-maps
    pip install dbfread

Se excluyen las Kommunanzen y el bosque cantonal (2391, 5391, 5394): no son municipios.
Código: CH + número BFS de 4 dígitos (CH0261 = Zürich, CH6621 = Genève).
"""
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code
from countries._result import Result

COUNTRY = "CH"
LABEL = "Municipio"
EXPECTED = 2110
SOURCE_TEXT = "BFS, Amtliches Gemeindeverzeichnis 2026 (2.110 municipios; código CH + número BFS de 4 dígitos)"

# Número de cantón del BFS -> ISO 3166-2.
ISO_BY_OFFICIAL = {
    1: "CH-ZH", 2: "CH-BE", 3: "CH-LU", 4: "CH-UR", 5: "CH-SZ", 6: "CH-OW", 7: "CH-NW", 8: "CH-GL",
    9: "CH-ZG", 10: "CH-FR", 11: "CH-SO", 12: "CH-BS", 13: "CH-BL", 14: "CH-SH", 15: "CH-AR",
    16: "CH-AI", 17: "CH-SG", 18: "CH-GR", 19: "CH-AG", 20: "CH-TG", 21: "CH-TI", 22: "CH-VD",
    23: "CH-VS", 24: "CH-NE", 25: "CH-GE", 26: "CH-JU",
}

NEW_NAMES = {2056: "Fétigny-Ménières", 2239: "Grolley-Ponthaux", 5395: "Lema", 6513: "Laténa", 6831: "Moutier"}
NOT_MUNICIPALITIES = {2391, 5391, 5394}


def build(sources: Path, cat: Catalog) -> Result:
    from dbfread import DBF  # pip install dbfread

    base = sources / "swiss-maps" / "package"
    names = {r["id"]: r["name"] for r in DBF(str(base / "2024" / "municipalities.dbf"), encoding="utf-8")}
    items, updates = [], {}
    for r in DBF(str(base / "2026" / "municipalities.dbf"), encoding="utf-8"):
        bfs, canton = int(r["id"]), int(r["KTNR"])
        if bfs in NOT_MUNICIPALITIES:
            continue
        name = NEW_NAMES.get(bfs) or names.get(bfs)
        if not name:
            raise ValueError(f"Sin nombre para el municipio BFS {bfs}")
        iso = ISO_BY_OFFICIAL[canton]
        updates[iso] = {"official": f"{canton:02d}", "officialSource": "BFS"}
        items.append({
            "code": municipality_code(COUNTRY, f"{bfs:04d}"),
            "subdivision": iso,
            "name": name.strip(),
            "type": LABEL,
        })
    disambiguate(items, lambda m: None)
    return Result(municipalities=items, subdivision_updates=updates)
