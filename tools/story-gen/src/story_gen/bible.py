"""The story bible: what is really going on, written once and given to every later step.

Without it each scene is written from the outline and the end of the previous scene only, and a model fills the gaps
with vague hints that never add up. With a ``secret`` in the brief, the model first writes the truth behind the story,
a few concrete clues that point at it, what each character wants and knows, and what each ending means. Code checks
the bible like any other answer; the outline then assigns the clues and ending meanings to scenes, and every scene is
written with the bible in view. The player never reads the bible; the story shows it through what is seen and said.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any

from .brief import Brief

CLUES = (3, 8)
MAX_CLUE_LENGTH = 200


class BibleError(ValueError):
    pass


@dataclass
class Bible:
    truth: str
    clues: list[str] = field(default_factory=list)
    characters: dict[str, str] = field(default_factory=dict)
    endings: list[str] = field(default_factory=list)

    def to_json(self) -> dict[str, Any]:
        return {"truth": self.truth, "clues": self.clues, "characters": self.characters, "endings": self.endings}


def parse_bible(data: Any) -> Bible:
    """Builds a bible from the model's JSON; raises BibleError when the shape itself is wrong."""
    if not isinstance(data, dict):
        raise BibleError('expected {"truth": ..., "clues": [...], "characters": {...}, "endings": [...]}')
    clues, characters, endings = data.get("clues", []), data.get("characters", {}), data.get("endings", [])
    if not isinstance(clues, list) or not isinstance(endings, list) or not isinstance(characters, dict):
        raise BibleError("clues and endings must be lists of sentences, characters an object of id: sentence")
    return Bible(
        truth=str(data.get("truth", "")).strip(),
        clues=[str(c).strip() for c in clues],
        characters={str(k): str(v).strip() for k, v in characters.items()},
        endings=[str(e).strip() for e in endings],
    )


def validate_bible(bible: Bible, brief: Brief) -> list[str]:
    """Every problem with the bible, in words the model can act on; empty when it is usable."""
    from .ink import normalize  # ink imports the outline, which imports this module
    problems: list[str] = []
    if len(bible.truth.split()) < 15:
        problems.append("truth must explain in at least 15 words what is really going on")
    lo, hi = CLUES
    if not lo <= len(bible.clues) <= hi:
        problems.append(f"give {lo} to {hi} clues; there are {len(bible.clues)}")
    seen: set[str] = set()
    for i, clue in enumerate(bible.clues, 1):
        if len(clue.split()) < 4:
            problems.append(f"clue {i} must be a concrete sentence: something the player can see or hear")
        elif len(clue) > MAX_CLUE_LENGTH:
            problems.append(f"clue {i} is longer than {MAX_CLUE_LENGTH} characters")
        if normalize(clue) in seen:
            problems.append(f"clue {i} repeats an earlier clue")
        seen.add(normalize(clue))
    expected = {c.id for c in brief.characters}
    for cid in sorted(expected - set(bible.characters)):
        problems.append(f"characters has no entry for {cid!r}: what they want and what they know")
    for cid in sorted(set(bible.characters) - expected):
        problems.append(f"characters has {cid!r}, which is not in the brief; use only: {', '.join(sorted(expected))}")
    for cid, note in bible.characters.items():
        if cid in expected and not note:
            problems.append(f"the entry for {cid!r} is empty")
    if len(bible.endings) != brief.endings:
        problems.append(f"give exactly {brief.endings} ending meaning(s); there are {len(bible.endings)}")
    if len({normalize(e) for e in bible.endings}) != len(bible.endings):
        problems.append("two endings mean the same; each ending must mean something different")
    if any(not e for e in bible.endings):
        problems.append("an ending meaning is empty")
    return problems


def bible_prompt(brief: Brief, brief_text: str) -> str:
    lo, hi = CLUES
    cast = ", ".join(c.id for c in brief.characters) or "(no characters besides the narrator)"
    return f"""{brief_text}

The secret behind the story (the player is never told it outright): {brief.secret}

Before any scene is planned, write the story bible: the facts every scene must agree with.
- "truth": what is really going on, in plain words, consistent with the premise and the secret.
- "clues": {lo} to {hi} concrete things the player can see or hear that point at the truth (an object, a detail, a
  sentence someone says). Each is one sentence; together they let an attentive player work the truth out.
- "characters": for each of {cast}: what they want, what they know about the truth and what they hide.
- "endings": exactly {brief.endings} short sentences, one per ending: what that ending means for the player and the
  others. Each ending must mean something different.

Answer with JSON only:
{{"truth": "...", "clues": ["...", "..."], "characters": {{"id": "..."}}, "endings": ["...", "..."]}}"""


def bible_text(bible: Bible) -> str:
    """The bible as prompt text for the later steps."""
    parts = [f"What is really going on (never state it outright; let the clues show it): {bible.truth}"]
    parts.append("Clues:" + "".join(f"\n  {i}. {c}" for i, c in enumerate(bible.clues, 1)))
    if bible.characters:
        parts.append("What each character wants, knows and hides:"
                     + "".join(f"\n  {cid}: {note}" for cid, note in bible.characters.items()))
    parts.append("What the endings mean:" + "".join(f"\n  {i}. {e}" for i, e in enumerate(bible.endings, 1)))
    return "\n".join(parts)
