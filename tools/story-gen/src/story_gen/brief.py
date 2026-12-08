"""The brief: what the author asks for. Read from TOML."""

from __future__ import annotations

import hashlib
import re
import tomllib
from dataclasses import dataclass, field
from pathlib import Path

ID = re.compile(r"^[a-z][a-z0-9_]*$")


class BriefError(ValueError):
    pass


@dataclass
class Character:
    id: str
    description: str


@dataclass
class Brief:
    title: str
    premise: str
    tone: str = ""
    secret: str = ""
    beats: list[str] = field(default_factory=list)
    characters: list[Character] = field(default_factory=list)
    scenes: tuple[int, int] = (5, 9)
    lines_per_scene: tuple[int, int] = (4, 10)
    choice_points: int = 2
    endings: int = 2
    max_line_length: int = 100
    max_choice_length: int = 40
    min_words: int = 2
    max_overlap: float = 0.8
    avoid: list[str] = field(default_factory=list)
    stock_phrases: list[str] = field(default_factory=list)
    digest: str = ""

    @property
    def speakers(self) -> list[str]:
        """Speaker ids a line may use: the narrator and every character."""
        return ["narrator"] + [c.id for c in self.characters]


def _range(value, where: str) -> tuple[int, int]:
    if isinstance(value, int):
        return value, value
    if isinstance(value, list) and len(value) == 2 and all(isinstance(v, int) for v in value) and 0 < value[0] <= value[1]:
        return value[0], value[1]
    raise BriefError(f"{where}: expected a number or [min, max]")


def parse_brief(text: str, where: str = "brief") -> Brief:
    data = tomllib.loads(text)
    story = data.get("story", {})
    for key in ("title", "premise"):
        if not story.get(key):
            raise BriefError(f"{where}: [story] {key} is required")
    characters = []
    for c in data.get("characters", []):
        if not ID.match(c.get("id", "")) or c["id"] == "narrator":
            raise BriefError(f"{where}: character id {c.get('id')!r} must be lower_snake_case and not 'narrator'")
        characters.append(Character(c["id"], c.get("description", "")))
    shape = data.get("shape", {})
    limits = data.get("limits", {})
    brief = Brief(
        title=story["title"],
        premise=story["premise"].strip(),
        tone=story.get("tone", "").strip(),
        secret=story.get("secret", "").strip(),
        beats=[str(b).strip() for b in story.get("beats", [])],
        characters=characters,
        scenes=_range(shape.get("scenes", [5, 9]), f"{where}: shape.scenes"),
        lines_per_scene=_range(shape.get("lines_per_scene", [4, 10]), f"{where}: shape.lines_per_scene"),
        choice_points=int(shape.get("choice_points", 2)),
        endings=int(shape.get("endings", 2)),
        max_line_length=int(limits.get("max_line_length", 100)),
        max_choice_length=int(limits.get("max_choice_length", 40)),
        min_words=int(limits.get("min_words", 2)),
        max_overlap=float(limits.get("max_overlap", 0.8)),
        avoid=list(data.get("avoid", {}).get("themes", [])),
        stock_phrases=[p.lower() for p in data.get("avoid", {}).get("phrases", [])],
        digest=hashlib.sha256(text.encode()).hexdigest()[:12],
    )
    if brief.endings < 1 or brief.choice_points < 1:
        raise BriefError(f"{where}: a story needs at least one choice point and one ending")
    return brief


def load_brief(path: str | Path) -> Brief:
    path = Path(path)
    return parse_brief(path.read_text(encoding="utf-8"), str(path))
