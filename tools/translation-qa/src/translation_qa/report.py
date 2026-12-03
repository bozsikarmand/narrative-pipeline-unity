"""JSON and Markdown reports."""

from __future__ import annotations

from collections import Counter

from . import findings as f
from .po import Catalog


def build_report(catalog: Catalog, found: list[f.Finding], model: str = "") -> dict:
    entries = catalog.entries
    by_category = Counter(x.category for x in found)
    return {
        "catalog": catalog.path,
        "language": catalog.language,
        "model": model or None,
        "summary": {
            "entries": len(entries),
            "translated": sum(e.translated for e in entries),
            "untranslated": sum(not e.translation for e in entries),
            "fuzzy": sum(e.fuzzy for e in entries),
            "errors": sum(x.severity == f.ERROR for x in found),
            "warnings": sum(x.severity == f.WARNING for x in found),
            "by_category": {c: by_category[c] for c in f.ALL if by_category[c]},
        },
        "findings": [x.to_dict() for x in found],
    }


def _cell(text: str) -> str:
    return text.replace("|", "\\|").replace("\n", " ")


def to_markdown(report: dict) -> str:
    s = report["summary"]
    lines = [
        f"# Translation QA: {report['catalog'] or 'catalog'} ({report['language'] or '?'})",
        "",
        f"{s['entries']} entries: {s['translated']} translated, {s['untranslated']} untranslated, "
        f"{s['fuzzy']} fuzzy. {s['errors']} error(s), {s['warnings']} warning(s)."
        + (f" Model: `{report['model']}`." if report["model"] else " Deterministic checks only."),
        "",
    ]
    if report["findings"]:
        lines += ["| Key | Category | Severity | Message | Source | Translation |", "|---|---|---|---|---|---|"]
        lines += [
            f"| `{x['key']}` | {x['category']} | {x['severity']} | {_cell(x['message'])} | "
            f"{_cell(x['source'])} | {_cell(x['translation'])} |"
            for x in report["findings"]
        ]
    return "\n".join(lines) + "\n"
