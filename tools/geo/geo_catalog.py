"""Lectura, escritura y validación de BocciaCoaching/Data/Geo/geo-catalog.json.

El archivo se guarda minificado y en UTF-8 sin BOM, igual que siempre, para que
los diffs de git solo muestren lo que cambió de verdad.

Formato de códigos de municipio:
  * CO: DIVIPOLA, 5 dígitos (23001)
  * BR: IBGE, 7 dígitos (3550308)
  * AR: INDEC, 8 dígitos (82084270)
  * Resto: prefijo ISO alfa-2 + código oficial de 3 a 7 dígitos (CL13101, PE150122,
    VE0101, MX19039, CA2466023). El prefijo evita choques entre países con códigos del mismo largo.
"""
from __future__ import annotations

import json
import re
import unicodedata
from collections import Counter, defaultdict
from dataclasses import dataclass, field
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
CATALOG_PATH = REPO / "BocciaCoaching" / "Data" / "Geo" / "geo-catalog.json"
EXPECTED_PATH = Path(__file__).resolve().parent / "expected.json"

# Códigos sin prefijo, heredados (no cambiarlos: ya están guardados en la base de datos).
LEGACY_CODE_RULES = {"CO": re.compile(r"^\d{5}$"), "BR": re.compile(r"^\d{7}$"), "AR": re.compile(r"^\d{8}$")}

# Debe coincidir con la expresión de la app (lib/core/services/geo_service.dart).
APP_MUNICIPALITY_REGEX = re.compile(r"^(\d{5}(\d{2,3})?|[A-Z]{2}\d{3,7})$")

VERSION_REGEX = re.compile(r"^\d{4}-\d{2}\.\d+$")


def norm(text: str) -> str:
    """Igual que GeoCatalog.Normalize en C#: minúsculas, sin tildes ni apóstrofos y
    cualquier otro signo convertido en un espacio simple."""
    if not text or not text.strip():
        return ""
    out, space = [], False
    for ch in unicodedata.normalize("NFD", text.strip().lower()):
        if unicodedata.category(ch) == "Mn" or ch in "'\u2019\u2018`\u00b4":
            continue
        if ch.isalnum():
            out.append(ch)
            space = False
        elif not space and out:
            out.append(" ")
            space = True
    return "".join(out).strip()


def municipality_code(country: str, official: str) -> str:
    """Código del catálogo para un municipio nuevo: prefijo del país + código oficial."""
    if country in LEGACY_CODE_RULES:
        raise ValueError(f"{country} usa códigos heredados sin prefijo")
    if not re.fullmatch(r"\d{3,7}", official):
        raise ValueError(f"Código oficial inválido para {country}: {official!r}")
    return f"{country}{official}"


def disambiguate(items: list[dict], qualifier) -> None:
    """Agrega '(calificador)' a los nombres repetidos dentro de una misma subdivisión.

    `qualifier(item)` devuelve el texto que distingue cada homónimo (provincia,
    distrito, departamento...). Si dos homónimos siguen iguales, lanza un error.
    """
    groups: dict[tuple[str, str], list[dict]] = defaultdict(list)
    for m in items:
        groups[(m["subdivision"], norm(m["name"]))].append(m)
    for (_, _), same in groups.items():
        if len(same) < 2:
            continue
        for m in same:
            q = qualifier(m)
            if not q:
                raise ValueError(f"Homónimo sin calificador: {m}")
            m["name"] = f"{m['name']} ({q})"
    again = Counter((m["subdivision"], norm(m["name"])) for m in items)
    dup = [k for k, n in again.items() if n > 1]
    if dup:
        raise ValueError(f"Siguen homónimos después de calificar: {dup[:5]}")


def with_city(name: str, city: str | None) -> str:
    """'Benito Juárez' + 'Cancún' -> 'Benito Juárez (Cancún)'. No repite si son iguales."""
    if not city or norm(city) == norm(name) or norm(city) in norm(name):
        return name
    return f"{name} ({city})"


@dataclass
class Catalog:
    data: dict
    path: Path = CATALOG_PATH

    @classmethod
    def load(cls, path: Path = CATALOG_PATH) -> "Catalog":
        return cls(json.loads(path.read_bytes().decode("utf-8-sig")), path)

    def dumps(self) -> bytes:
        return json.dumps(self.data, ensure_ascii=False, separators=(",", ":")).encode("utf-8")

    def save(self, path: Path | None = None) -> None:
        (path or self.path).write_bytes(self.dumps())

    # ---- consultas -----------------------------------------------------------------
    def country(self, code: str) -> dict:
        found = [c for c in self.data["countries"] if c["code"] == code]
        if not found:
            raise KeyError(code)
        return found[0]

    def subdivisions(self, country: str) -> list[dict]:
        return [s for s in self.data["subdivisions"] if s["country"] == country]

    def municipalities(self, country: str) -> list[dict]:
        subs = {s["code"] for s in self.subdivisions(country)}
        return [m for m in self.data["municipalities"] if m["subdivision"] in subs]

    # ---- cambios -------------------------------------------------------------------
    def bump_version(self, today: str) -> str:
        """'2026-12' + versión anterior -> '2026-12.N+1' (o '.1' si cambió el mes)."""
        prev = self.data["version"]
        month, _, n = prev.partition(".")
        self.data["version"] = f"{today}.{int(n) + 1}" if month == today else f"{today}.1"
        return self.data["version"]

    def set_source(self, country_name: str, text: str) -> None:
        """Agrega o reemplaza la frase '<País>: ...' en sources.municipalities."""
        parts = [p.strip() for p in self.data["sources"]["municipalities"].split(". ") if p.strip()]
        parts = [p.rstrip(".") for p in parts if not p.startswith(country_name + ":")]
        parts.append(f"{country_name}: {text.rstrip('.')}")
        self.data["sources"]["municipalities"] = ". ".join(parts)

    def replace_country(self, country: str, *, municipality_label: str, municipalities: list[dict],
                        subdivision_updates: dict[str, dict] | None = None,
                        new_subdivisions: list[dict] | None = None,
                        remove_subdivisions: list[str] | None = None) -> None:
        """Reemplaza todos los municipios de un país.

        * municipalities: [{code, subdivision, name, type}] ya con nombres finales.
        * subdivision_updates: {"EC-P": {"name": ..., "type": ..., "official": "17",
          "officialSource": "INEC"}}; un valor None borra la clave.
        * new_subdivisions / remove_subdivisions: para países cuyo primer nivel en ISO
          no corresponde al oficial (p. ej. Lima Metropolitana en Perú).
        """
        c = self.country(country)
        subs = self.data["subdivisions"]
        if remove_subdivisions:
            used = {m["subdivision"] for m in self.data["municipalities"]} - {
                m["subdivision"] for m in self.municipalities(country)}
            for code in remove_subdivisions:
                if code in used:
                    raise ValueError(f"{code} tiene municipios de otro país")
            subs[:] = [s for s in subs if s["code"] not in set(remove_subdivisions)]
        for s in new_subdivisions or []:
            if any(x["code"] == s["code"] for x in subs):
                raise ValueError(f"La subdivisión {s['code']} ya existe")
            # Se inserta junto a las del mismo país para mantener el orden por país.
            last = max(i for i, x in enumerate(subs) if x["country"] == country)
            subs.insert(last + 1, {"code": s["code"], "country": country, **{k: v for k, v in s.items() if k != "code"}})
        index = {s["code"]: s for s in subs}
        for code, changes in (subdivision_updates or {}).items():
            if code not in index:
                raise KeyError(f"Subdivisión desconocida {code}")
            for k, v in changes.items():
                if v is None:
                    index[code].pop(k, None)
                else:
                    index[code][k] = v

        own = {s["code"] for s in self.subdivisions(country)}
        old = self.data["municipalities"]
        positions = [i for i, m in enumerate(old) if m["subdivision"] in own]
        at = positions[0] if positions else len(old)
        rest = [m for m in old if m["subdivision"] not in own]
        clean = [{"code": m["code"], "subdivision": m["subdivision"], "name": m["name"].strip(),
                  "type": m["type"]} for m in municipalities]
        self.data["municipalities"] = rest[:at] + clean + rest[at:]

        c["hasMunicipalities"] = True
        c["municipalityLabel"] = municipality_label


# ---- validación ------------------------------------------------------------------------
@dataclass
class Report:
    errors: list[str] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)
    counts: dict[str, int] = field(default_factory=dict)

    @property
    def ok(self) -> bool:
        return not self.errors


def validate(cat: Catalog, expected: dict | None = None) -> Report:
    d, r = cat.data, Report()
    err, warn = r.errors.append, r.warnings.append

    if not VERSION_REGEX.match(d.get("version", "")):
        err(f"Versión inválida: {d.get('version')!r} (se espera AAAA-MM.N)")
    for key in ("countries", "subdivisions", "municipalities"):
        if key not in d.get("sources", {}):
            err(f"Falta sources.{key}")

    countries = {c["code"]: c for c in d["countries"]}
    for code, n in Counter(c["code"] for c in d["countries"]).items():
        if n > 1:
            err(f"País repetido: {code}")

    subs: dict[str, dict] = {}
    for s in d["subdivisions"]:
        if s["code"] in subs:
            err(f"Subdivisión repetida: {s['code']}")
        subs[s["code"]] = s
        if s["country"] not in countries:
            err(f"{s['code']}: país {s['country']} no existe")
        elif not s["code"].startswith(s["country"] + "-"):
            err(f"{s['code']}: no empieza por {s['country']}-")
        for k in ("name", "type"):
            if not (s.get(k) or "").strip():
                err(f"{s['code']}: falta {k}")
        if ("official" in s) != ("officialSource" in s):
            err(f"{s['code']}: official y officialSource van juntos")

    seen: set[str] = set()
    by_country: dict[str, list[dict]] = defaultdict(list)
    for m in d["municipalities"]:
        code = m["code"]
        if code in seen:
            err(f"Código de municipio repetido: {code}")
        seen.add(code)
        s = subs.get(m["subdivision"])
        if s is None:
            err(f"{code}: subdivisión {m['subdivision']} no existe")
            continue
        cc = s["country"]
        by_country[cc].append(m)
        rule = LEGACY_CODE_RULES.get(cc) or re.compile(rf"^{cc}\d{{3,7}}$")
        if not rule.match(code):
            err(f"{code}: formato inválido para {cc}")
        if not APP_MUNICIPALITY_REGEX.match(code):
            err(f"{code}: la app no lo reconoce como código de municipio")
        name = m.get("name") or ""
        if name != name.strip() or "  " in name or not name:
            err(f"{code}: nombre con espacios sobrantes o vacío: {name!r}")
        if len(name) > 4 and name.isupper():
            warn(f"{code}: nombre en mayúsculas: {name}")
        if not (m.get("type") or "").strip():
            err(f"{code}: falta type")

    allowed_empty = set((expected or {}).get("_emptySubdivisions", []))
    for cc, items in by_country.items():
        c = countries[cc]
        r.counts[cc] = len(items)
        if not c.get("hasMunicipalities"):
            err(f"{cc}: tiene municipios pero hasMunicipalities es false")
        if not c.get("municipalityLabel"):
            err(f"{cc}: falta municipalityLabel")
        if cc not in LEGACY_CODE_RULES:
            lengths = {len(m["code"]) for m in items}
            if len(lengths) > 1:
                err(f"{cc}: códigos de largo distinto {sorted(lengths)}")
        names = Counter((m["subdivision"], norm(m["name"])) for m in items)
        for (sub, n), k in names.items():
            if k > 1:
                err(f"{sub}: nombre repetido '{n}' ({k} veces); agregar calificador")
        with_items = {m["subdivision"] for m in items}
        for s in subs.values():
            if s["country"] == cc and s["code"] not in with_items and s["code"] not in allowed_empty:
                err(f"{s['code']}: no tiene municipios (si es correcto, agregarlo a _emptySubdivisions)")
        if c["name"] + ":" not in d["sources"]["municipalities"]:
            err(f"{cc}: falta la fuente en sources.municipalities")
        officials = Counter(s.get("official") for s in subs.values() if s["country"] == cc and s.get("official"))
        for o, k in officials.items():
            if k > 1:
                err(f"{cc}: código oficial de subdivisión repetido {o}")

    for c in countries.values():
        if c.get("hasMunicipalities") and c["code"] not in by_country:
            err(f"{c['code']}: hasMunicipalities sin municipios")

    for cc, total in (expected or {}).items():
        if cc.startswith("_"):
            continue
        got = r.counts.get(cc, 0)
        if got != total:
            err(f"{cc}: {got} municipios, se esperaban {total} (expected.json)")
    for cc in r.counts:
        if expected is not None and cc not in expected:
            err(f"{cc}: falta en expected.json")
    return r


def load_expected() -> dict:
    return json.loads(EXPECTED_PATH.read_text(encoding="utf-8"))
