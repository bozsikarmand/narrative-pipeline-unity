"""The outline: a scene graph the model proposes and code validates before any prose is written."""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any

from .bible import Bible, parse_bible
from .brief import ID, Brief


@dataclass
class Choice:
    text: str
    to: str


@dataclass
class Scene:
    id: str
    summary: str
    choices: list[Choice] = field(default_factory=list)
    next: str | None = None
    ending: str | None = None
    beats: list[int] = field(default_factory=list)
    purpose: str = ""
    clues: list[int] = field(default_factory=list)
    meaning: int | None = None

    @property
    def targets(self) -> list[str]:
        return [c.to for c in self.choices] + ([self.next] if self.next else [])


@dataclass
class Outline:
    scenes: list[Scene]
    bible: Bible | None = None

    @property
    def start(self) -> str:
        return self.scenes[0].id

    def scene(self, scene_id: str) -> Scene:
        return next(s for s in self.scenes if s.id == scene_id)

    def to_json(self, with_bible: bool = True) -> dict[str, Any]:
        """The outline as JSON. The bible is saved with it, so an edited outline keeps its bible; prompts that show
        the bible on its own leave it out here."""
        data: dict[str, Any] = {"scenes": [
            {"id": s.id, "summary": s.summary,
             **({"purpose": s.purpose} if s.purpose else {}),
             **({"choices": [{"text": c.text, "to": c.to} for c in s.choices]} if s.choices else {}),
             **({"next": s.next} if s.next else {}),
             **({"ending": s.ending} if s.ending else {}),
             **({"meaning": s.meaning} if s.meaning is not None else {}),
             **({"beats": s.beats} if s.beats else {}),
             **({"clues": s.clues} if s.clues else {})}
            for s in self.scenes]}
        if with_bible and self.bible is not None:
            data["bible"] = self.bible.to_json()
        return data


class OutlineError(ValueError):
    pass


def parse_outline(data: Any) -> Outline:
    """Builds an outline from the model's JSON; raises OutlineError when the shape itself is wrong."""
    if not isinstance(data, dict) or not isinstance(data.get("scenes"), list) or not data["scenes"]:
        raise OutlineError('expected {"scenes": [...]} with at least one scene')
    scenes = []
    for i, s in enumerate(data["scenes"]):
        if not isinstance(s, dict):
            raise OutlineError(f"scene {i} is not an object")
        choices = s.get("choices") or []
        if not isinstance(choices, list) or not all(isinstance(c, dict) for c in choices):
            raise OutlineError(f"scene {s.get('id', i)}: choices must be a list of objects")
        beats = s.get("beats") or []
        if not isinstance(beats, list) or not all(isinstance(b, int) for b in beats):
            raise OutlineError(f"scene {s.get('id', i)}: beats must be a list of beat numbers")
        clues = s.get("clues") or []
        if not isinstance(clues, list) or not all(isinstance(c, int) for c in clues):
            raise OutlineError(f"scene {s.get('id', i)}: clues must be a list of clue numbers")
        meaning = s.get("meaning")
        if meaning is not None and not isinstance(meaning, int):
            raise OutlineError(f"scene {s.get('id', i)}: meaning must be an ending number")
        scenes.append(Scene(
            id=str(s.get("id", "")),
            summary=str(s.get("summary", "")).strip(),
            choices=[Choice(str(c.get("text", "")).strip(), str(c.get("to", ""))) for c in choices],
            next=s.get("next") or None,
            ending=s.get("ending") or None,
            beats=beats,
            purpose=str(s.get("purpose", "")).strip(),
            clues=clues,
            meaning=meaning,
        ))
    bible = None
    if data.get("bible") is not None:
        try:
            bible = parse_bible(data["bible"])
        except ValueError as e:
            raise OutlineError(f"bible: {e}") from e
    return Outline(scenes, bible)


def validate_outline(outline: Outline, brief: Brief) -> list[str]:
    """Every problem with the outline, in words the model can act on; empty when it is usable."""
    problems: list[str] = []
    ids = [s.id for s in outline.scenes]
    known = set(ids)
    for s in outline.scenes:
        if not ID.match(s.id):
            problems.append(f"scene id {s.id!r} must be lower_snake_case")
        if ids.count(s.id) > 1:
            problems.append(f"scene id {s.id!r} is used more than once")
        if not s.summary:
            problems.append(f"scene {s.id!r} has no summary")
        exits = sum([bool(s.choices), bool(s.next), bool(s.ending)])
        if exits != 1:
            problems.append(f"scene {s.id!r} must have exactly one of: choices, next, ending")
        for c in s.choices:
            if not c.text:
                problems.append(f"scene {s.id!r} has a choice without text")
            elif len(c.text) > brief.max_choice_length:
                problems.append(f"choice {c.text!r} in scene {s.id!r} is longer than {brief.max_choice_length} characters")
        for t in s.targets:
            if t not in known:
                # Name the way out: without it a model tends to add the scene, overshoot the scene limit, remove it
                # again and bring the dangling target back.
                existing = ", ".join(ids)
                if len(outline.scenes) >= brief.scenes[1]:
                    fix = f"the story already has the most scenes allowed, so point it to one of: {existing}"
                else:
                    fix = f"add a scene {t!r} or point it to one of: {existing}"
                problems.append(f"scene {s.id!r} leads to unknown scene {t!r}; {fix}")
        for b in s.beats:
            if not 1 <= b <= len(brief.beats):
                problems.append(f"scene {s.id!r} lists beat {b}; the brief has beats 1 to {len(brief.beats)}")
        if s.ending is not None and not ID.match(s.ending):
            problems.append(f"ending name {s.ending!r} in scene {s.id!r} must be lower_snake_case")
    for b, beat in enumerate(brief.beats, 1):
        if not any(b in s.beats for s in outline.scenes):
            problems.append(f"no scene shows beat {b} ({beat!r}); list it in a scene's \"beats\"")
    if outline.bible is not None:
        problems += _bible_problems(outline, outline.bible)
    if problems:
        return problems  # the graph checks below assume valid ids and targets

    reachable = _reach(outline.start, {s.id: s.targets for s in outline.scenes})
    for s in outline.scenes:
        if s.id not in reachable:
            problems.append(f"scene {s.id!r} cannot be reached from the start scene {outline.start!r}")
    reverse: dict[str, list[str]] = {}
    for s in outline.scenes:
        for t in s.targets:
            reverse.setdefault(t, []).append(s.id)
    finishing: set[str] = set()
    for s in outline.scenes:
        if s.ending:
            finishing |= _reach(s.id, reverse)
    for s in outline.scenes:
        if s.id in reachable and s.id not in finishing:
            problems.append(f"scene {s.id!r} never leads to an ending (a loop with no exit?)")

    endings = {s.ending for s in outline.scenes if s.ending}
    if len(endings) != brief.endings:
        problems.append(f"the story has {len(endings)} ending(s); the brief asks for {brief.endings}")
    # A single choice is allowed (a "Say nothing" that only moves on) but is not a choice point.
    # A choice point is a real branch: two or more choices leading to different scenes. Choices that all lead to the
    # same scene (a single choice, or flavour choices) are allowed but do not count.
    choice_points = sum(1 for s in outline.scenes if len({c.to for c in s.choices}) >= 2)
    if choice_points < brief.choice_points:
        problems.append(f"the story has {choice_points} scene(s) whose choices lead to different scenes; "
                        f"the brief asks for at least {brief.choice_points}. Make another scene branch: point its "
                        f"choices to different scenes (an existing scene is fine), without adding scenes past "
                        f"{brief.scenes[1]}")
    lo, hi = brief.scenes
    if not lo <= len(outline.scenes) <= hi:
        problems.append(f"the story has {len(outline.scenes)} scenes; the brief asks for {lo} to {hi}")
    return problems


def _bible_problems(outline: Outline, bible: Bible) -> list[str]:
    """With a bible: every scene has a purpose, every clue is shown somewhere, and the endings carry the bible's
    meanings one to one."""
    problems: list[str] = []
    for s in outline.scenes:
        if not s.purpose:
            problems.append(f"scene {s.id!r} has no purpose: say what it reveals or changes")
        for c in s.clues:
            if not 1 <= c <= len(bible.clues):
                problems.append(f"scene {s.id!r} lists clue {c}; the bible has clues 1 to {len(bible.clues)}")
        if s.ending is not None and (s.meaning is None or not 1 <= s.meaning <= len(bible.endings)):
            problems.append(f"ending scene {s.id!r} needs a \"meaning\": the number of the bible ending it plays out "
                            f"(1 to {len(bible.endings)})")
        if s.ending is None and s.meaning is not None:
            problems.append(f"scene {s.id!r} has a meaning but is not an ending; remove it")
    for c, clue in enumerate(bible.clues, 1):
        if not any(c in s.clues for s in outline.scenes):
            problems.append(f"no scene shows clue {c} ({clue!r}); list it in a scene's \"clues\"")
    meaning_of: dict[str, set[int]] = {}
    for s in outline.scenes:
        if s.ending is not None and s.meaning is not None:
            meaning_of.setdefault(s.ending, set()).add(s.meaning)
    for name, meanings in meaning_of.items():
        if len(meanings) > 1:
            problems.append(f"ending {name!r} is given more than one meaning; one ending, one meaning")
    used = [m for ms in meaning_of.values() for m in ms]
    for m in range(1, len(bible.endings) + 1):
        if used.count(m) > 1:
            problems.append(f"bible ending {m} is used by more than one ending; each ending means something different")
    return problems


def _reach(start: str, edges: dict[str, list[str]]) -> set[str]:
    seen, stack = {start}, [start]
    while stack:
        for t in edges.get(stack.pop(), []):
            if t not in seen:
                seen.add(t)
                stack.append(t)
    return seen
