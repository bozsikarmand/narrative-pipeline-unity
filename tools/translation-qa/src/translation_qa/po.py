"""A small PO reader for the catalogs the Unity package writes.

Translator context comes from the extracted comments (``#.``) the exporter writes:
``type: choice``, ``speaker: <id>``, ``scene: <name>``, ``previous: <text>``, ``max length: <n>``.
Any other ``#.`` line is kept as a free-form note.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field
from pathlib import Path

_ESCAPES = {"n": "\n", "t": "\t", "r": "\r", '"': '"', "\\": "\\"}


@dataclass
class PoEntry:
    key: str
    source: str
    translation: str = ""
    fuzzy: bool = False
    speaker: str = ""
    scene: str = ""
    previous: str = ""
    is_choice: bool = False
    max_length: int = 0
    notes: list[str] = field(default_factory=list)
    reference: str = ""

    @property
    def translated(self) -> bool:
        return bool(self.translation) and not self.fuzzy


@dataclass
class Catalog:
    language: str
    entries: list[PoEntry]
    path: str = ""


def _unquote(text: str) -> str:
    text = text.strip()
    if len(text) < 2 or text[0] != '"' or text[-1] != '"':
        raise ValueError(f"expected a quoted string: {text!r}")
    return re.sub(r"\\(.)", lambda m: _ESCAPES.get(m.group(1), m.group(1)), text[1:-1])


def _apply_comment(entry: PoEntry, comment: str) -> None:
    name, sep, value = comment.partition(":")
    name, value = name.strip().lower(), value.strip()
    if not sep:
        entry.notes.append(comment)
    elif name == "type":
        entry.is_choice = value == "choice"
    elif name == "speaker":
        entry.speaker = value
    elif name == "scene":
        entry.scene = value
    elif name == "previous":
        entry.previous = value
    elif name == "max length" and value.isdigit():
        entry.max_length = int(value)
    else:
        entry.notes.append(comment)


def parse_po(text: str, path: str = "") -> Catalog:
    """Parses PO text. Obsolete (``#~``) entries and the header are skipped."""
    language = ""
    entries: list[PoEntry] = []
    for block in re.split(r"\n\s*\n", text.replace("\r\n", "\n")):
        lines = [line for line in block.split("\n") if line.strip()]
        comments, flags, reference = [], [], ""
        fields: dict[str, str] = {}
        current = None
        obsolete = False
        for line in lines:
            if line.startswith("#~"):
                obsolete = True
            elif line.startswith("#."):
                comments.append(line[2:].strip())
            elif line.startswith("#:"):
                reference = line[2:].strip()
            elif line.startswith("#,"):
                flags += [f.strip() for f in line[2:].split(",")]
            elif line.startswith("#"):
                continue
            elif line.startswith('"'):
                if current is None:
                    raise ValueError(f"{path}: string continuation without a keyword: {line!r}")
                fields[current] += _unquote(line)
            else:
                keyword, _, rest = line.partition(" ")
                if keyword == "msgstr[0]":
                    keyword = "msgstr"
                current = keyword
                fields[current] = _unquote(rest)
        if obsolete or "msgid" not in fields:
            continue
        if fields["msgid"] == "" and "msgctxt" not in fields:
            match = re.search(r"^Language:\s*(\S+)", fields.get("msgstr", ""), re.MULTILINE)
            language = match.group(1) if match else language
            continue
        entry = PoEntry(
            key=fields.get("msgctxt", fields["msgid"]),
            source=fields["msgid"],
            translation=fields.get("msgstr", ""),
            fuzzy="fuzzy" in flags,
            reference=reference,
        )
        for comment in comments:
            _apply_comment(entry, comment)
        entries.append(entry)
    return Catalog(language=language, entries=entries, path=path)


def read_po(path: str | Path) -> Catalog:
    path = Path(path)
    return parse_po(path.read_text(encoding="utf-8"), str(path))
