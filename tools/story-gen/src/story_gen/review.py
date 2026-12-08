"""A second model call that reads a written scene and names problems code cannot see.

A few kinds only, so the reviewer stays focused and its answers stay checkable:
- speaker: a line does not fit its speaker (narration given to a character, a character speaking of themselves in the
  third person, a character's words given to the narrator);
- repeat: the scene shows again an event that already happened earlier on the way to it;
- contradiction (only with a story bible): a line contradicts the bible or the story so far.

The reviewer advises; it does not gate. Its problems go back into the repair loop like any other, but when only review
problems are left after the last round the scene is kept and the problems are reported as warnings. A reviewer answer
that cannot be read is reported the same way and never stops a run.

Each problem must quote the line it is about. Code drops a problem whose quote does not match that line: small models
otherwise copy the line number from the answer format and report a problem with a line that has none.
"""

from __future__ import annotations

from .bible import Bible, bible_text
from .brief import Brief
from .ink import Line, normalize
from .llm import extract_json
from .outline import Outline

KINDS = ("speaker", "repeat", "contradiction")
LABELS = {"speaker": "wrong speaker", "repeat": "repeats an earlier event",
          "contradiction": "contradicts the story bible or the story so far"}


class ReviewUnreadable(ValueError):
    pass


def ancestors(outline: Outline, scene_id: str) -> set[str]:
    """Scenes that can come before ``scene_id`` on some path from the start."""
    reverse: dict[str, list[str]] = {}
    for s in outline.scenes:
        for t in s.targets:
            reverse.setdefault(t, []).append(s.id)
    seen, stack = set(), [scene_id]
    while stack:
        for p in reverse.get(stack.pop(), []):
            if p not in seen:
                seen.add(p)
                stack.append(p)
    seen.discard(scene_id)
    return seen


def review_prompt(brief: Brief, scene_id: str, lines: list[Line], before: list[Line],
                  bible: Bible | None = None) -> str:
    cast = "narrator: describes what happens and speaks to the player as 'you'" + "".join(
        f"\n{c.id}: {c.description}; only what they say aloud" for c in brief.characters)
    story = "\n".join(f"{l.speaker}: {l.text}" for l in before) if before else "(nothing yet: this is the first scene)"
    scene = "\n".join(f"{i}. {l.speaker}: {l.text}" for i, l in enumerate(lines, 1))
    kinds = "three kinds" if bible else "two kinds"
    contradiction, facts, kind_list = "", "", "speaker or repeat"
    if bible is not None:
        contradiction = """
- "contradiction": the line states or shows something that cannot be true given the story bible below or the story
  so far (a character knows what they cannot know, an object or fact changes, a clue points the wrong way). Hints and
  mysteries are fine; only report what cannot be true."""
        facts = f"\n\nStory bible (what is really true; the player is not told it outright):\n{bible_text(bible)}"
        kind_list = "speaker, repeat or contradiction"
    return f"""You review one scene of a branching story. Report only these {kinds} of problem:
- "speaker": the line does not fit its speaker. A character's line must be only words that character says aloud to
  someone. Describing what anyone does, sees or feels is narration and belongs to the narrator, also when it is in
  the first person: "I tighten my grip on the suitcase.", "My hands tighten around the suitcase." and "It's fine,
  I say." are narration, not speech. The test: would this character say the sentence aloud to someone on the spot?
  Nobody says "My fingers claw the leather tighter." aloud. A character never speaks of themselves in the third
  person. The narrator never speaks a character's words.
- "repeat": the line shows again an event that already happened in the story so far (for example, something stops,
  breaks or arrives a second time).{contradiction}
Do not report style, tone or anything else. Most scenes have no such problem: then answer {{"problems": []}}.

Speakers:
{cast}{facts}

Story so far, on the way to this scene:
{story}

Scene {scene_id!r}:
{scene}

Answer with JSON only. For each problem give the line number, the line's text exactly as written above, the kind
and what to change:
{{"problems": [{{"line": <number>, "quote": "<the line's text>", "kind": "{kind_list}", "fix": "<one sentence>"}}]}}"""


def parse_review(reply: str, scene_id: str, lines: list[Line], kinds: tuple[str, ...] = KINDS[:2]) -> list[str]:
    """The reviewer's problems as repair messages. Items that name no valid line or kind, or whose quote is not that
    line, are dropped."""
    try:
        data = extract_json(reply)
    except ValueError as e:
        raise ReviewUnreadable(str(e)) from e
    items = data.get("problems") if isinstance(data, dict) else data
    if not isinstance(items, list):
        raise ReviewUnreadable('expected {"problems": [...]}')
    problems = []
    for item in items:
        if not isinstance(item, dict):
            continue
        line, kind, fix = item.get("line"), item.get("kind"), str(item.get("fix", "")).strip()
        if not isinstance(line, int) or not 1 <= line <= len(lines) or kind not in kinds:
            continue
        if normalize(str(item.get("quote", ""))) != normalize(lines[line - 1].text):
            continue
        label = LABELS[kind]
        problems.append(f"scene {scene_id!r}, line {line}: reviewer: {label}" + (f"; {fix}" if fix else ""))
    return problems


def review_scene(client, brief: Brief, scene_id: str, lines: list[Line], before: list[Line],
                 bible: Bible | None = None) -> list[str]:
    from .generate import SYSTEM  # one system prompt for every call
    reply = client.complete([{"role": "system", "content": SYSTEM},
                             {"role": "user", "content": review_prompt(brief, scene_id, lines, before, bible)}])
    return parse_review(reply, scene_id, lines, KINDS if bible is not None else KINDS[:2])

