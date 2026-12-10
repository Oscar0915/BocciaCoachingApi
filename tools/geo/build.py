"""Agrega o reconstruye los municipios de un país en geo-catalog.json.

Uso:
  python3 tools/geo/build.py EC --sources /ruta/a/fuentes          # solo muestra el resumen
  python3 tools/geo/build.py EC --sources /ruta/a/fuentes --write  # guarda el catálogo

Cada país vive en tools/geo/countries/<cc>.py (ver _template.py) y expone:
  COUNTRY, LABEL, SOURCE_TEXT, EXPECTED  y  build(sources: Path) -> Result
Las fuentes no se guardan en el repo: cada módulo dice en su docstring de dónde
descargarlas (git clone / URL oficial) para que el resultado sea reproducible.
"""
from __future__ import annotations

import argparse
import datetime as dt
import importlib
import json
import sys
from collections import Counter
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from geo_catalog import EXPECTED_PATH, Catalog, load_expected, validate  # noqa: E402


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("country", help="Código ISO alfa-2, p. ej. EC")
    ap.add_argument("--sources", type=Path, required=True, help="Carpeta con los datos descargados")
    ap.add_argument("--write", action="store_true", help="Guardar geo-catalog.json y expected.json")
    ap.add_argument("--month", default=dt.date.today().strftime("%Y-%m"), help="Mes de la versión (AAAA-MM)")
    args = ap.parse_args()

    cc = args.country.upper()
    mod = importlib.import_module(f"countries.{cc.lower()}")
    if mod.COUNTRY != cc:
        raise SystemExit(f"countries/{cc.lower()}.py declara COUNTRY={mod.COUNTRY}")

    cat = Catalog.load()
    before = len(cat.municipalities(cc))
    res = mod.build(args.sources, cat)
    if len(res.municipalities) != mod.EXPECTED:
        raise SystemExit(f"{cc}: {len(res.municipalities)} municipios; el módulo espera {mod.EXPECTED}")

    cat.replace_country(cc, municipality_label=mod.LABEL, municipalities=res.municipalities,
                        subdivision_updates=res.subdivision_updates, new_subdivisions=res.new_subdivisions,
                        remove_subdivisions=res.remove_subdivisions)
    cat.set_source(cat.country(cc)["name"], mod.SOURCE_TEXT)
    version = cat.bump_version(args.month)

    expected = load_expected()
    expected[cc] = mod.EXPECTED
    for code in res.empty_subdivisions:
        if code not in expected["_emptySubdivisions"]:
            expected["_emptySubdivisions"].append(code)
    rep = validate(cat, expected)

    per_sub = Counter(m["subdivision"] for m in res.municipalities)
    print(f"{cc}: {before} -> {len(res.municipalities)} ({mod.LABEL}), versión {version}")
    for s in cat.subdivisions(cc):
        print(f"  {s['code']:<8} {per_sub.get(s['code'], 0):>5}  {s['name']} ({s['type']})")
    renamed = [m["name"] for m in res.municipalities if m["name"].endswith(")")]
    if renamed:
        print(f"  Con paréntesis ({len(renamed)}): {', '.join(renamed[:12])}{' ...' if len(renamed) > 12 else ''}")
    for w in rep.warnings[:20]:
        print("AVISO", w)
    for e in rep.errors[:50]:
        print("ERROR", e)
    if not rep.ok:
        print("No se guardó nada.")
        return 1
    if args.write:
        cat.save()
        EXPECTED_PATH.write_text(json.dumps(expected, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        print("Guardado.")
    else:
        print("Validación OK. Ejecuta de nuevo con --write para guardar.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
