"""Polonia: 2.479 gminas (municipios) al 1 de enero de 2025.

Fuente: Główny Urząd Geodezji i Kartografii (Geoportal, PRG) con códigos TERYT del GUS,
vía gminy.json y powiaty.json del repositorio waszkiewiczja/GeoJSON-Polska-Wojewodztwa-Powiaty-Gminy
(descargados del Geoportal en agosto de 2025).

Descarga:
    git clone --depth 1 https://github.com/waszkiewiczja/GeoJSON-Polska-Wojewodztwa-Powiaty-Gminy <fuentes>/pl-prg

TERYT de una gmina: voivodato (2) + powiat (2) + gmina (2) + tipo (1: urbana, 2: rural,
3: urbano-rural). Los 6 primeros dígitos ya la identifican, así que el código del catálogo
es PL + esos 6 dígitos (PL146501 = Warszawa) y el tipo queda en `type`.
Homónimos en un mismo voivodato: si son de tipos distintos (la ciudad y la gmina rural que la
rodea, p. ej. Nowy Targ) la ciudad conserva el nombre y la otra lleva «(gmina rural)»; si no,
se distinguen por el powiat.
"""
import json
from collections import defaultdict
from pathlib import Path

from geo_catalog import Catalog, municipality_code, norm
from countries._result import Result

COUNTRY = "PL"
LABEL = "Gmina"
EXPECTED = 2479
SOURCE_TEXT = "GUGiK / GUS TERYT, 2025 (2.479 gminas; código PL + TERYT de 6 dígitos)"

TYPES = {"1": "Gmina urbana", "2": "Gmina rural", "3": "Gmina urbano-rural"}
SHORT = {"1": "urbana", "2": "rural", "3": "urbano-rural"}


def build(sources: Path, cat: Catalog) -> Result:
    base = sources / "pl-prg"
    gminy = json.loads((base / "gminy.json").read_text(encoding="utf-8"))["features"]
    powiaty = {f["properties"]["JPT_KOD_JE"]: f["properties"]["JPT_NAZWA_"]
               for f in json.loads((base / "powiaty.json").read_text(encoding="utf-8"))["features"]}
    iso_codes = {s["code"] for s in cat.subdivisions(COUNTRY)}

    items, updates = [], {}
    for f in gminy:
        teryt, name = f["properties"]["JPT_KOD_JE"], f["properties"]["JPT_NAZWA_"].strip()
        woj, pow_, kind = teryt[:2], teryt[:4], teryt[6]
        iso = f"PL-{woj}"
        if iso not in iso_codes:
            raise ValueError(f"Voivodato desconocido {woj} ({name})")
        updates[iso] = {"official": woj, "officialSource": "GUS"}
        powiat = powiaty[pow_].removeprefix("powiat ").strip()
        items.append({
            "code": municipality_code(COUNTRY, teryt[:6]),
            "subdivision": iso,
            "name": name,
            "type": TYPES[kind],
            "_powiat": powiat,
            "_kind": kind,
        })

    groups = defaultdict(list)
    for m in items:
        groups[(m["subdivision"], norm(m["name"]))].append(m)
    for same in groups.values():
        if len(same) < 2:
            continue
        by_kind = len({m["_kind"] for m in same}) == len(same)
        by_powiat = len({m["_powiat"] for m in same}) == len(same)
        for m in same:
            if by_kind and m["_kind"] == "1":
                continue  # La ciudad conserva su nombre; la gmina vecina lleva el calificador.
            if by_kind:
                q = "gmina " + SHORT[m["_kind"]]
            elif by_powiat:
                q = f"powiat {m['_powiat']}"
            else:
                q = f"{SHORT[m['_kind']]}, powiat {m['_powiat']}"
            m["name"] = f"{m['name']} ({q})"
    again = defaultdict(int)
    for m in items:
        again[(m["subdivision"], norm(m["name"]))] += 1
    dup = [k for k, n in again.items() if n > 1]
    if dup:
        raise ValueError(f"Homónimos sin resolver: {dup[:5]}")
    for m in items:
        m.pop("_powiat"), m.pop("_kind")
    return Result(municipalities=items, subdivision_updates=updates)
