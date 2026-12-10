"""Valida geo-catalog.json. Uso: python3 tools/geo/validate.py [ruta]

Sale con código 1 si hay errores, para poder usarlo antes de cada commit o en CI.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from geo_catalog import CATALOG_PATH, Catalog, load_expected, validate  # noqa: E402


def main() -> int:
    path = Path(sys.argv[1]) if len(sys.argv) > 1 else CATALOG_PATH
    cat = Catalog.load(path)
    rep = validate(cat, load_expected())
    print(f"Versión {cat.data['version']}: {len(cat.data['countries'])} países, "
          f"{len(cat.data['subdivisions'])} subdivisiones, {len(cat.data['municipalities'])} municipios")
    for cc, n in sorted(rep.counts.items()):
        print(f"  {cc}: {n:>5}")
    for w in rep.warnings[:30]:
        print("AVISO", w)
    if len(rep.warnings) > 30:
        print(f"AVISO ... y {len(rep.warnings) - 30} más")
    for e in rep.errors[:50]:
        print("ERROR", e)
    if len(rep.errors) > 50:
        print(f"ERROR ... y {len(rep.errors) - 50} más")
    print("OK" if rep.ok else f"{len(rep.errors)} errores")
    return 0 if rep.ok else 1


if __name__ == "__main__":
    sys.exit(main())
