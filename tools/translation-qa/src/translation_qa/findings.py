"""Finding categories and the record every check returns."""

from __future__ import annotations

from dataclasses import asdict, dataclass

# Deterministic checks: no model needed, run in CI.
GLOSSARY = "glossary"
NAME = "name"
PLACEHOLDER = "placeholder"
NUMBER = "number"
PUNCTUATION = "punctuation"
UNTRANSLATED = "untranslated"
LENGTH = "length"

# Model-assisted checks.
ADDRESS = "address"
OMISSION = "omission"
ADDITION = "addition"
MISTRANSLATION = "mistranslation"
TONE = "tone"

DETERMINISTIC = (GLOSSARY, NAME, PLACEHOLDER, NUMBER, PUNCTUATION, UNTRANSLATED, LENGTH)
MODEL = (ADDRESS, OMISSION, ADDITION, MISTRANSLATION, TONE)
ALL = DETERMINISTIC + MODEL

ERROR = "error"
WARNING = "warning"


@dataclass(frozen=True)
class Finding:
    key: str
    category: str
    severity: str
    message: str
    source: str = ""
    translation: str = ""

    def to_dict(self) -> dict:
        return asdict(self)
