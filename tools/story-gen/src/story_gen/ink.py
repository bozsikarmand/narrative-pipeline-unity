"""Turns an outline and its scene lines into Ink that follows the pipeline's conventions.

The model never writes Ink syntax: it returns plain lines, and this module renders them. Text that Ink would read as
syntax is rejected by validate_lines() before it gets here.
"""

from __future__ import annotations

import re
from collections.abc import Sequence
from dataclasses import dataclass

from .brief import Brief
from .outline import Outline

# Characters and sequences Ink treats as syntax inside a line of text.
_SYNTAX = re.compile(r"[{}\[\]#<>\\|]|//|->")
_LEADING = re.compile(r"^\s*[*+\-=~]")
# A line is a full sentence: it ends with . ! ? or an ellipsis, optionally followed by a closing quote or bracket.
_SENTENCE_END = re.compile(r"[.!?…][\"”’')]?$")
_WORDS = re.compile(r"[^\W\d_]+(?:['’][^\W\d_]+)?")
# Function words carry no content: two lines that share only these are not saying the same thing.
# The word lists below are written as text and split, which reads better than long list literals (hence the noqa).
_STOP = frozenset("""
a an the and or but nor so yet of in on at to for with from by as into onto over under up down out off about than then
is are was were be been being am do does did has have had will would can could shall should may might must
it its it's this that these those there here what who whom which whose when where why how if not no
i i'm i've i'll i'd me my mine you you're you've you'll you'd your yours he he's him his she she's her hers
we we're we've us our ours they they're they've them their theirs one just very too all some any
""".split())  # noqa: SIM905


# A character's line that opens with one of these and has none of _SPEAKING reads as narration ("She grips the rail.").
_THIRD_PERSON = frozenset("he she his her they their".split())  # noqa: SIM905
_SPEAKING = frozenset("""i i'm i've i'll i'd me my mine myself you you're you've you'll you'd your yours yourself
we we're we've we'll us our ours let's""".split())  # noqa: SIM905
# The narrator speaks to the player as "you": outside quoted speech it never says I or we.
_FIRST_PERSON = frozenset("i i'm i've i'll i'd me my mine myself we we're we've we'll us our ours ourselves".split())  # noqa: SIM905
_QUOTED = re.compile(r"[\"“][^\"”]*[\"”]")
# Lines shorter than this many words may share most of their words ("It's not for you." / "It's not the time.").
_CLOSE_MIN_WORDS = 5
# A run of this many words in a row, stemmed, taken over from an earlier line is a repeated phrase.
_PHRASE_WORDS = 6


def normalize(text: str) -> str:
    """Lower case, letters only, straight apostrophes: how repeated lines are recognised."""
    return " ".join(_WORDS.findall(text.lower().replace("’", "'")))


def stem(word: str) -> str:
    """A light English stemmer, enough to match "speaks", "speaking" and "spoke"-free variants of one word."""
    for suffix in ("ing", "ed", "es", "s"):
        if word.endswith(suffix) and len(word) - len(suffix) >= 3:
            word = word[: -len(suffix)]
            break
    return word[:-1] if word.endswith("e") and len(word) > 3 else word


def stems(text: str) -> set[str]:
    """Stems of the content words of a line."""
    return {stem(w) for w in normalize(text).split() if w not in _STOP}


def phrases(text: str) -> set[tuple[str, ...]]:
    """Every run of _PHRASE_WORDS stemmed words in a row, function words included."""
    words = [stem(w) for w in normalize(text).split()]
    return {tuple(words[i:i + _PHRASE_WORDS]) for i in range(len(words) - _PHRASE_WORDS + 1)}


def overlap(a: set[str], b: set[str]) -> float:
    """Share of the shorter line's words that the other line also has (overlap coefficient of the stem sets).

    Measured against the shorter line, so a line that is wholly contained in a longer one counts as a repeat."""
    return len(a & b) / min(len(a), len(b)) if a and b else 0.0


@dataclass
class Line:
    speaker: str
    text: str


def validate_lines(lines: list[Line], brief: Brief, scene_id: str, earlier: Sequence[str] = ()) -> list[str]:
    """Problems with one scene's lines, in words the model can act on; empty when they are usable.

    ``earlier`` holds the text of the lines already written. A line may not repeat one of them, nor one before it in
    the same scene, word for word or nearly: when both lines have five or more words and the other line has at least
    ``brief.max_overlap`` of the shorter one's content words (stemmed, function words left out), or when the two share
    a phrase of six words in a row, it counts as a repeat."""
    problems = []
    seen = [(normalize(t), stems(t), phrases(t), len(normalize(t).split()), t.strip()) for t in earlier]
    lo, hi = brief.lines_per_scene
    if not lo <= len(lines) <= hi:
        problems.append(f"scene {scene_id!r} has {len(lines)} lines; write {lo} to {hi}")
    for i, line in enumerate(lines, 1):
        where = f"scene {scene_id!r}, line {i}"
        if line.speaker not in brief.speakers:
            problems.append(f"{where}: unknown speaker {line.speaker!r}; use one of {', '.join(brief.speakers)}")
        if not line.text.strip():
            problems.append(f"{where}: empty text")
            continue
        if "\n" in line.text:
            problems.append(f"{where}: one line of text only, no line breaks")
        if len(line.text) > brief.max_line_length:
            problems.append(f"{where}: {len(line.text)} characters; keep it under {brief.max_line_length} or split it")
        if _SYNTAX.search(line.text) or _LEADING.match(line.text):
            problems.append(f"{where}: do not use these characters: {{ }} [ ] # < > \\ | // -> or a leading * + - = ~")
        if not _SENTENCE_END.search(line.text.strip()):
            problems.append(f"{where}: write a full sentence that ends with . ! ? or …")
        if len(_WORDS.findall(line.text)) < brief.min_words:
            problems.append(f"{where}: too short; at least {brief.min_words} words")
        key = normalize(line.text)
        words, runs, length = stems(line.text), phrases(line.text), len(key.split())
        for other_key, other_words, other_runs, other_length, other in seen:
            if key == other_key:
                problems.append(f"{where}: repeats an earlier line ({other!r}); write something new")
                break
            if runs & other_runs or (min(length, other_length) >= _CLOSE_MIN_WORDS
                                     and overlap(words, other_words) >= brief.max_overlap):
                problems.append(f"{where}: says nearly the same as an earlier line ({other!r}); "
                                "write something new or move the story on")
                break
        seen.append((key, words, runs, length, line.text.strip()))
        words_in_line = key.split()
        if (line.speaker != "narrator" and words_in_line and words_in_line[0] in _THIRD_PERSON
                and not _SPEAKING & set(words_in_line)):
            problems.append(f"{where}: reads as narration (it opens with {words_in_line[0]!r} and no one speaks in the "
                            f"first or second person); give it to the narrator or write what {line.speaker} says aloud")
        if line.speaker == "narrator":
            outside_quotes = set(normalize(_QUOTED.sub(" ", line.text)).split())
            found = sorted(_FIRST_PERSON & outside_quotes)
            if found:
                problems.append(f"{where}: the narrator speaks to the player as 'you', never in the first person "
                                f"({', '.join(found)}); rewrite it with 'you', or give spoken words to a character")
        lowered = line.text.lower()
        for phrase in brief.stock_phrases:
            if phrase in lowered:
                problems.append(f"{where}: avoid the stock phrase {phrase!r}")
    return problems


def render(outline: Outline, lines: dict[str, list[Line]], brief: Brief, provenance: list[str],
           knot_prefix: str = "") -> str:
    """The story as Ink. ``knot_prefix`` goes in front of every knot name, so the line keys the tagger derives from
    them (``<knot>_001``) cannot collide with another story's in the same string table."""
    def knot(scene_id: str) -> str:
        return f"{knot_prefix}_{scene_id}" if knot_prefix else scene_id

    out = ([f"// {brief.title}"] + [f"// {p}" for p in provenance]
           + ["", f"# title: {brief.title}", "", f"-> {knot(outline.start)}", ""])
    for scene in outline.scenes:
        out.append(f"== {knot(scene.id)} ==")
        scene_lines = lines[scene.id]
        for i, line in enumerate(scene_lines):
            tags = f"#speaker:{line.speaker}"
            if scene.ending and i == len(scene_lines) - 1:
                tags += f" #ending:{scene.ending}"
            out.append(f"{line.text.strip()} {tags}")
        for c in scene.choices:
            out += [f"* [{c.text} #maxlen:{brief.max_choice_length}]", f"    -> {knot(c.to)}"]
        if scene.next:
            out.append(f"-> {knot(scene.next)}")
        if scene.ending:
            out.append("-> END")
        out.append("")
    return "\n".join(out)
