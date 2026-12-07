"""Brief → outline → scene lines → Ink, with a repair loop at each step.

Each step asks the model for JSON, validates it in code and, if there are problems, sends them back and asks again,
up to a fixed number of rounds. A step that still fails stops the run with the remaining problems.
"""

from __future__ import annotations

import datetime as dt
import json
from dataclasses import dataclass, field

from . import __version__
from .brief import Brief
from .ink import Line, render, validate_lines
from .llm import ChatClient, LlmError, extract_json
from .outline import Outline, OutlineError, parse_outline, validate_outline
from .review import ReviewUnreadable, ancestors, review_scene

SYSTEM = (
    "You write short branching interactive fiction for a text-only game. Prose is plain and concrete, in the second "
    "person for the narrator. You answer with JSON only, exactly in the requested shape."
)


class GenerationError(RuntimeError):
    def __init__(self, step: str, problems: list[str]):
        super().__init__(f"{step}: still failing after the last repair round:\n  " + "\n  ".join(problems))
        self.step = step
        self.problems = problems


@dataclass
class Run:
    outline: Outline
    lines: dict[str, list[Line]]
    ink: str
    rounds: dict[str, int] = field(default_factory=dict)
    warnings: dict[str, list[str]] = field(default_factory=dict)


def _brief_text(brief: Brief) -> str:
    parts = [f"Title: {brief.title}", f"Premise: {brief.premise}"]
    if brief.tone:
        parts.append(f"Tone: {brief.tone}")
    if brief.beats:
        parts.append("Beats the story must show:" + "".join(f"\n  {i}. {b}" for i, b in enumerate(brief.beats, 1)))
    parts.append("Characters: narrator (describes, speaks to the player as 'you')"
                 + "".join(f"; {c.id} ({c.description})" for c in brief.characters))
    if brief.avoid:
        parts.append("Avoid: " + "; ".join(brief.avoid))
    return "\n".join(parts)


def outline_prompt(brief: Brief) -> str:
    lo, hi = brief.scenes
    return f"""{_brief_text(brief)}

Plan the story as a graph of {lo} to {hi} scenes. The first scene is the start.
Every scene ends in exactly one way:
- "choices": two or more choices the player can make, each leading to a scene ("to"), or
- "next": the scene that follows without a choice, or
- "ending": a short lower_snake_case name for an ending.
The story needs at least {brief.choice_points} branching scene(s), where the choices lead to different scenes, and
exactly {brief.endings} different endings. Choices that all lead to the same scene are allowed but are not a branch.
Every scene must be reachable from the start and every path must reach an ending.
{"Each beat must happen in at least one scene: list its number in that scene's " + chr(34) + "beats" + chr(34) + "." if brief.beats else ""}
Choice texts are what the player clicks: first person or imperative, at most {brief.max_choice_length} characters.
Scene ids are lower_snake_case.

Answer with JSON only:
{{"scenes": [{{"id": "...", "summary": "what happens, two or three sentences",
  "choices": [{{"text": "...", "to": "scene_id"}}], "beats": [1]}}, {{"id": "...", "summary": "...", "next": "scene_id"}},
  {{"id": "...", "summary": "...", "ending": "ending_name"}}]}}"""


def scene_prompt(brief: Brief, outline: Outline, scene_id: str, previous: list[Line] | None) -> str:
    scene = outline.scene(scene_id)
    lo, hi = brief.lines_per_scene
    if scene.choices:
        exit_text = "The scene ends just before the player chooses: " + " / ".join(c.text for c in scene.choices)
    elif scene.next:
        exit_text = f"The story then continues with scene {scene.next!r}: {outline.scene(scene.next).summary}"
    else:
        exit_text = f"This is the ending {scene.ending!r}: the last line closes the story."
    prev = "\n".join(f"{l.speaker}: {l.text}" for l in previous) if previous else "(this is the first scene)"
    beats = "".join(f"\nThis scene must show: {brief.beats[b - 1]}" for b in scene.beats)
    return f"""{_brief_text(brief)}

Story outline:
{json.dumps(outline.to_json(), ensure_ascii=False)}

The scene just before this one ended with:
{prev}

Write scene {scene_id!r}: {scene.summary}{beats}
{exit_text}

Rules:
- {lo} to {hi} lines. Each line is one or two full sentences ending with . ! ? or …, at most {brief.max_line_length}
  characters. Do not repeat or reword lines from earlier scenes; move the story on.
- speaker is one of: {", ".join(brief.speakers)}. A character's line is only what they say aloud, without quotation
  marks, something they would say aloud to someone there. What anyone does or feels is narration, even in the
  first person ("I grip the rail", "My hands tighten", "I say"): give it to the narrator. The narrator speaks to
  the player as "you" and never says "I" or "we".
- Plain text only: no line breaks and none of these characters: {{ }} [ ] # < > \\ | // ->
- Do not write the choices themselves; they are added for you.

Answer with JSON only: {{"lines": [{{"speaker": "narrator", "text": "..."}}]}}"""


def _ask(client: ChatClient, prompt: str, problems: list[str] | None, last_reply: str | None,
         attempt: int = 1, repeated: bool = False) -> str:
    messages = [{"role": "system", "content": SYSTEM}, {"role": "user", "content": prompt}]
    if problems and last_reply is not None:
        # The attempt number keeps every repair request distinct: otherwise an unchanged answer gives a byte-identical
        # request, and the cache (or a fixed seed) returns the same answer again for every remaining round.
        intro = f"Attempt {attempt}. "
        if repeated:
            intro += "Your answer still has the same problems as before; change the parts they name. "
        messages += [{"role": "assistant", "content": last_reply},
                     {"role": "user", "content": intro + "Fix these problems and answer with the whole JSON again:"
                                                 "\n- " + "\n- ".join(problems)}]
    return client.complete(messages)


def make_outline(brief: Brief, client: ChatClient, rounds: int = 3) -> tuple[Outline, int]:
    prompt, problems, reply, before = outline_prompt(brief), None, None, None
    for attempt in range(1, rounds + 1):
        reply = _ask(client, prompt, problems, reply, attempt, problems is not None and problems == before)
        before = problems
        try:
            outline = parse_outline(extract_json(reply))
            problems = validate_outline(outline, brief)
        except (ValueError, OutlineError) as e:
            problems = [str(e)]
        if not problems:
            return outline, attempt
    raise GenerationError("outline", problems or [])


def _parse_lines(reply: str) -> list[Line]:
    data = extract_json(reply)
    items = data.get("lines") if isinstance(data, dict) else data
    if not isinstance(items, list) or not all(isinstance(i, dict) for i in items):
        raise ValueError('expected {"lines": [{"speaker": ..., "text": ...}]}')
    return [Line(str(i.get("speaker", "")).strip(), str(i.get("text", "")).strip()) for i in items]


def write_scene(brief: Brief, outline: Outline, scene_id: str, previous: list[Line] | None,
                client: ChatClient, rounds: int = 3, earlier: list[str] | None = None,
                story_so_far: list[Line] | None = None, review: bool = False,
                review_client: ChatClient | None = None) -> tuple[list[Line], int, list[str]]:
    """Write one scene: code checks gate it; with ``review``, the reviewer's problems are repaired too while rounds
    last. When rounds run out, the last version that passed the code checks is kept and what the reviewer said about
    it comes back as warnings; only a scene that never passed the code checks fails."""
    prompt, problems, reply, before = scene_prompt(brief, outline, scene_id, previous), None, None, None
    kept: tuple[list[Line], int, list[str]] | None = None
    for attempt in range(1, rounds + 1):
        reply = _ask(client, prompt, problems, reply, attempt, problems is not None and problems == before)
        before = problems
        try:
            lines = _parse_lines(reply)
            problems = validate_lines(lines, brief, scene_id, earlier or [])
        except ValueError as e:
            problems = [str(e)]
        if problems:
            continue
        if not review:
            return lines, attempt, []
        try:
            problems = review_scene(review_client or client, brief, scene_id, lines, story_so_far or [])
        except (ReviewUnreadable, LlmError) as e:
            return lines, attempt, [f"scene {scene_id!r}: the review could not be read ({e}); lines kept unreviewed"]
        if not problems:
            return lines, attempt, []
        kept = (lines, attempt, problems)
    if kept is not None:
        return kept[0], rounds, kept[2]
    raise GenerationError(f"scene {scene_id}", problems or [])


def generate(brief: Brief, client: ChatClient, model: str, rounds: int = 3,
             outline: Outline | None = None, today: dt.date | None = None, review: bool = False,
             review_client: ChatClient | None = None, reviewer: str = "the same model", knot_prefix: str = "") -> Run:
    used: dict[str, int] = {}
    if outline is None:
        outline, used["outline"] = make_outline(brief, client, rounds)
    else:
        problems = validate_outline(outline, brief)
        if problems:
            raise GenerationError("outline", problems)
    lines: dict[str, list[Line]] = {}
    # Scenes in story order: a scene is written after the one that leads to it, so it can follow on.
    came_from: dict[str, str] = {}
    for s in outline.scenes:
        for t in s.targets:
            came_from.setdefault(t, s.id)
    earlier: list[str] = []
    warnings: dict[str, list[str]] = {}
    order = _story_order(outline)
    for s in order:
        previous = lines.get(came_from.get(s.id, ""))
        before = ancestors(outline, s.id)
        story_so_far = [l for o in order if o.id in before and o.id in lines for l in lines[o.id]]
        lines[s.id], used[s.id], found = write_scene(brief, outline, s.id, previous, client, rounds, earlier,
                                                     story_so_far, review, review_client)
        if found:
            warnings[s.id] = found
        earlier += [l.text for l in lines[s.id]]
    provenance = [
        f"Generated by story-gen {__version__} with model {model} from brief {brief.digest} on "
        f"{(today or dt.date.today()).isoformat()}.",
        "Line keys (#id:) are added by the pipeline's tagger.",
    ]
    if review:
        provenance.insert(1, f"Each scene was reviewed by {reviewer} for speakers and repeated events.")
    return Run(outline, lines, render(outline, lines, brief, provenance, knot_prefix), used, warnings)


def _story_order(outline: Outline):
    order, seen, queue = [], set(), [outline.start]
    while queue:
        sid = queue.pop(0)
        if sid in seen:
            continue
        seen.add(sid)
        scene = outline.scene(sid)
        order.append(scene)
        queue += scene.targets
    return order
