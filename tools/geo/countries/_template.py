"""Plantilla: copiar como countries/<cc>.py (p. ej. ec.py).

Fuente: <instituto oficial, año>, vía <repositorio o URL>.
Descarga:
    git clone --depth 1 https://github.com/<usuario>/<repo> <fuentes>/<repo>

Reglas de nombres (las mismas de los países que ya están):
  * Nombre oficial con tildes y mayúsculas normales (no TODO EN MAYÚSCULAS).
  * Sin prefijos administrativos ("Municipio de", "Autónomo"...).
  * Si la ciudad conocida se llama distinto al municipio: "Municipio (Ciudad)".
  * Homónimos dentro de la misma subdivisión: "Nombre (Provincia)".
  * Código: prefijo del país + código oficial (municipality_code).
  * Cada subdivisión lleva su código oficial: {"official": "17", "officialSource": "INEC"}.
"""
from pathlib import Path

from geo_catalog import Catalog, disambiguate, municipality_code, with_city  # noqa: F401
from countries._result import Result

COUNTRY = "XX"
LABEL = "Municipio"          # Cómo se llama el segundo nivel en el país
EXPECTED = 0                 # Cantidad oficial; build.py falla si no coincide
SOURCE_TEXT = "INSTITUTO año (N municipios; código XX + código oficial de N dígitos)"

# Código oficial de la subdivisión -> código ISO 3166-2 del catálogo.
ISO_BY_OFFICIAL: dict[str, str] = {}

# Municipio oficial -> ciudad conocida, solo cuando el nombre no la deja clara.
CITY: dict[str, str] = {}


def build(sources: Path, cat: Catalog) -> Result:
    rows: list[dict] = []  # Leer aquí las filas de la fuente: [{"official": ..., "sub": ..., "name": ...}]
    items, updates = [], {}
    for row in rows:
        iso = ISO_BY_OFFICIAL[row["sub"]]
        updates[iso] = {"official": row["sub"], "officialSource": "INSTITUTO"}
        items.append({
            "code": municipality_code(COUNTRY, row["official"]),
            "subdivision": iso,
            "name": with_city(row["name"], CITY.get(row["official"])),
            "type": LABEL,
            "_qualifier": row.get("province"),
        })
    disambiguate(items, lambda m: m["_qualifier"])
    return Result(municipalities=items, subdivision_updates=updates)
