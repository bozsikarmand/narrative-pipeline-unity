"""Deterministic checks: cheap, exact, and run before any model is asked."""

from __future__ import annotations

import re
from collections import Counter
from collections.abc import Iterable

from . import findings as f
from .config import GlossaryTerm, QaConfig
from .po import PoEntry

_PLACEHOLDER = re.compile(r"\{[^{}]+\}")
_NUMBER = re.compile(r"\d+(?:[.,]\d+)?")
_TAG = re.compile(r"<[^<>]+>")
_CLOSERS = "\"'”’»)]… \t"
_HU_LONG = {"a": "[aá]", "e": "[eé]"}


def _source_pattern(term: str) -> re.Pattern:
    # English: the term plus simple inflections (radiator → radiators, knock → knocked/knocking).
    return re.compile(r"\b" + re.escape(term) + r"(?:s|es|ed|ing)?\b", re.IGNORECASE)


def _stem_pattern(stem: str) -> re.Pattern:
    # Hungarian adds suffixes and lengthens a final a/e before them (Vera → Verát, csempe → csempét).
    body = re.escape(stem[:-1]) + _HU_LONG[stem[-1].lower()] if stem[-1:].lower() in _HU_LONG else re.escape(stem)
    return re.compile(r"(?<!\w)" + body, re.IGNORECASE)


def _finding(entry: PoEntry, category: str, severity: str, message: str) -> f.Finding:
    return f.Finding(entry.key, category, severity, message, entry.source, entry.translation)


def check_glossary(entry: PoEntry, terms: Iterable[GlossaryTerm]) -> list[f.Finding]:
    out = []
    for term in terms:
        if not _source_pattern(term.source).search(entry.source):
            continue
        if any(_stem_pattern(t).search(entry.translation) for t in term.targets):
            continue
        hint = f" ({term.note})" if term.note else ""
        out.append(_finding(entry, f.GLOSSARY, f.ERROR,
                            f"'{term.source}' should be translated as {' / '.join(term.targets)}{hint}"))
    return out


def check_names(entry: PoEntry, names: Iterable[str]) -> list[f.Finding]:
    return [
        _finding(entry, f.NAME, f.ERROR, f"name '{name}' is missing or changed")
        for name in names
        if re.search(r"\b" + re.escape(name) + r"\b", entry.source)
        and not _stem_pattern(name).search(entry.translation)
    ]


def check_placeholders(entry: PoEntry) -> list[f.Finding]:
    src, dst = Counter(_PLACEHOLDER.findall(entry.source)), Counter(_PLACEHOLDER.findall(entry.translation))
    if src == dst:
        return []
    missing, extra = sorted((src - dst).elements()), sorted((dst - src).elements())
    parts = ([f"missing {', '.join(missing)}"] if missing else []) + ([f"unknown {', '.join(extra)}"] if extra else [])
    return [_finding(entry, f.PLACEHOLDER, f.ERROR, "placeholders differ: " + "; ".join(parts))]


def check_numbers(entry: PoEntry) -> list[f.Finding]:
    norm = lambda s: Counter(n.replace(",", ".") for n in _NUMBER.findall(_PLACEHOLDER.sub("", s)))
    if norm(entry.source) == norm(entry.translation):
        return []
    return [_finding(entry, f.NUMBER, f.WARNING, "numbers differ between source and translation")]


def _final_mark(text: str) -> str:
    text = text.rstrip(_CLOSERS)
    return text[-1] if text and text[-1] in "?!" else ""


def check_punctuation(entry: PoEntry) -> list[f.Finding]:
    """The final ? or ! must match; and a ? or ! anywhere in the source must appear somewhere in the translation.

    The second rule catches a question lost in the middle of a line ("Is she at it again? I can hear her."). It only
    asks for the mark, not its position or count: a translation may join or split sentences.
    """
    src, dst = _final_mark(entry.source), _final_mark(entry.translation)
    if src != dst:
        what = f"ends with '{src}'" if src else "is not a question or exclamation"
        return [_finding(entry, f.PUNCTUATION, f.WARNING, f"source {what}, translation does not match")]
    lost = [m for m in "?!" if m in entry.source and m not in entry.translation]
    if lost:
        return [_finding(entry, f.PUNCTUATION, f.WARNING,
                         f"source has {' and '.join(repr(m) for m in lost)} in the line, translation has none")]
    return []


def check_untranslated(entry: PoEntry) -> list[f.Finding]:
    if len(entry.source.split()) > 1 and entry.translation.strip() == entry.source.strip():
        return [_finding(entry, f.UNTRANSLATED, f.WARNING, "translation is identical to the source")]
    return []


def check_length(entry: PoEntry) -> list[f.Finding]:
    if not entry.max_length:
        return []
    visible = len(_TAG.sub("", entry.translation))
    if visible <= entry.max_length:
        return []
    return [_finding(entry, f.LENGTH, f.ERROR, f"{visible} characters, limit {entry.max_length}")]


def run_deterministic(entries: Iterable[PoEntry], config: QaConfig) -> list[f.Finding]:
    """Runs every deterministic check on the translated (non-empty, non-fuzzy) entries."""
    out: list[f.Finding] = []
    for entry in entries:
        if not entry.translated:
            continue
        out += check_glossary(entry, config.glossary)
        out += check_names(entry, config.names)
        out += check_placeholders(entry)
        out += check_numbers(entry)
        out += check_punctuation(entry)
        out += check_untranslated(entry)
        out += check_length(entry)
    return out
