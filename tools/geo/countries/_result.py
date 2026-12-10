from dataclasses import dataclass, field


@dataclass
class Result:
    """Lo que devuelve build() de cada país."""
    municipalities: list[dict]                                   # [{code, subdivision, name, type}]
    subdivision_updates: dict[str, dict] = field(default_factory=dict)  # {"EC-P": {"official": "17", ...}}
    new_subdivisions: list[dict] = field(default_factory=list)
    remove_subdivisions: list[str] = field(default_factory=list)
    empty_subdivisions: list[str] = field(default_factory=list)  # Subdivisiones sin municipios a propósito
