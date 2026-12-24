"""Ayudas de texto compartidas por los países nuevos."""

def title_case(text: str, small: set[str]) -> str:
    """'PÓVOA DE VARZIM' -> 'Póvoa de Varzim'. Respeta guiones y apóstrofos."""
    words = " ".join(text.split()).lower().split(" ")
    out = []
    for i, w in enumerate(words):
        if i > 0 and w in small:
            out.append(w)
            continue
        parts = w.split("-")
        out.append("-".join(p if j > 0 and p in small else p[:1].upper() + p[1:] for j, p in enumerate(parts)))
    return " ".join(out)
