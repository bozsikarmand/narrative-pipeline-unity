import datetime as dt
import json
import re
from pathlib import Path

import pytest

from story_gen import cli
from story_gen.brief import BriefError, load_brief, parse_brief
from story_gen.generate import GenerationError, generate, make_outline
from story_gen.ink import Line, validate_lines
from story_gen.originality import (
    BraveSearch,
    check,
    clauses,
    distinctive,
    ink_texts,
    plot_resemblances,
    similar,
)
from story_gen.outline import parse_outline, validate_outline

SAMPLE = Path(__file__).parents[1] / "briefs" / "sample.toml"

BRIEF = parse_brief("""
[story]
title = "Test"
premise = "A test."
[[characters]]
id = "guard"
description = "a guard"
[shape]
scenes = [3, 5]
lines_per_scene = [1, 3]
choice_points = 1
endings = 2
[avoid]
phrases = ["suddenly"]
""")

OUTLINE = {"scenes": [
    {"id": "gate", "summary": "You reach the gate.",
     "choices": [{"text": "Knock", "to": "inside"}, {"text": "Walk away", "to": "road"}]},
    {"id": "inside", "summary": "The guard lets you in.", "ending": "inside"},
    {"id": "road", "summary": "You walk the road.", "next": "dawn"},
    {"id": "dawn", "summary": "Dawn comes.", "ending": "alone"},
]}


def lines(*pairs):
    return json.dumps({"lines": [{"speaker": s, "text": t} for s, t in pairs]})


class FakeClient:
    """Answers with scripted replies in order and records every request."""

    def __init__(self, *replies):
        self.replies = list(replies)
        self.requests = []

    def complete(self, messages):
        self.requests.append(messages)
        return self.replies.pop(0)


def test_sample_brief_loads():
    brief = load_brief(SAMPLE)
    assert brief.title == "Night Ferry"
    assert brief.speakers == ["narrator", "ferryman", "passenger"]
    assert brief.endings == 2 and brief.scenes == (5, 8)
    assert "suddenly" in brief.stock_phrases
    assert len(brief.digest) == 12


def test_brief_errors():
    with pytest.raises(BriefError, match="premise"):
        parse_brief('[story]\ntitle = "x"\n')
    with pytest.raises(BriefError, match="narrator"):
        parse_brief('[story]\ntitle = "x"\npremise = "y"\n[[characters]]\nid = "narrator"\n')


def test_valid_outline_has_no_problems():
    assert validate_outline(parse_outline(OUTLINE), BRIEF) == []


def test_outline_problems_are_reported_in_words():
    bad = {"scenes": [
        {"id": "gate", "summary": "s", "choices": [{"text": "Go", "to": "nowhere"}]},
        {"id": "lost", "summary": "s", "next": "lost"},
        {"id": "Bad Id", "summary": "s", "ending": "end", "next": "gate"},
    ]}
    problems = validate_outline(parse_outline(bad), BRIEF)
    assert any("unknown scene 'nowhere'" in p for p in problems)
    assert any("lower_snake_case" in p for p in problems)
    assert any("exactly one of" in p for p in problems)


def test_a_single_choice_is_allowed_but_is_not_a_choice_point():
    single = {"scenes": [
        {"id": "a", "summary": "s", "choices": [{"text": "Say nothing", "to": "b"}]},
        {"id": "b", "summary": "s", "ending": "one"},
        {"id": "c", "summary": "s", "ending": "two"},
    ]}
    problems = validate_outline(parse_outline(single), BRIEF)
    assert any(p.startswith("the story has 0 scene(s) whose choices lead to different scenes; "
                            "the brief asks for at least 1.") for p in problems)
    assert not any("choice" in p and "single" in p for p in problems)


def test_unreachable_scene_loop_and_counts():
    looped = {"scenes": [
        {"id": "a", "summary": "s", "choices": [{"text": "x", "to": "b"}, {"text": "y", "to": "c"}]},
        {"id": "b", "summary": "s", "next": "b2"},
        {"id": "b2", "summary": "s", "next": "b"},
        {"id": "c", "summary": "s", "ending": "end"},
        {"id": "orphan", "summary": "s", "ending": "other"},
    ]}
    problems = validate_outline(parse_outline(looped), BRIEF)
    assert "scene 'orphan' cannot be reached from the start scene 'a'" in problems
    assert "scene 'b' never leads to an ending (a loop with no exit?)" in problems


def test_lines_are_checked_for_ink_syntax_length_speaker_and_stock_phrases():
    problems = validate_lines([
        Line("guard", "Halt. -> Who goes there?"),
        Line("ghost", "Boo."),
        Line("narrator", "Suddenly, " + "x" * 120),
        Line("narrator", "* a bullet"),
    ], BRIEF, "gate")
    text = "\n".join(problems)
    assert "has 4 lines; write 1 to 3" in text
    assert "line 1: do not use" in text
    assert "unknown speaker 'ghost'" in text
    assert "line 3:" in text and "keep it under 100" in text
    assert "stock phrase 'suddenly'" in text
    assert "line 4: do not use" in text


def test_outline_repair_round_sends_the_problems_back():
    broken = json.dumps({"scenes": [{"id": "gate", "summary": "s", "ending": "only"}]})
    client = FakeClient("Here you go: " + broken, json.dumps(OUTLINE))
    outline, rounds = make_outline(BRIEF, client)
    assert rounds == 2
    retry = client.requests[1]
    assert retry[2] == {"role": "assistant", "content": "Here you go: " + broken}
    assert "1 ending(s); the brief asks for 2" in retry[3]["content"]
    assert "whose choices lead to different scenes; the brief asks for at least 1. Make another scene branch" \
        in retry[3]["content"]
    assert [s.id for s in outline.scenes] == ["gate", "inside", "road", "dawn"]


def test_outline_gives_up_after_the_last_round():
    bad = json.dumps({"scenes": [{"id": "gate", "summary": "s", "ending": "only"}]})
    with pytest.raises(GenerationError) as e:
        make_outline(BRIEF, FakeClient(bad, bad), rounds=2)
    assert e.value.step == "outline"


def test_generate_renders_ink_in_the_pipeline_conventions():
    client = FakeClient(
        json.dumps(OUTLINE),
        lines(("narrator", "The gate is shut."), ("guard", "State your business.")),          # gate
        lines(("narrator", "The door closes behind you.")),                                   # inside
        lines(("narrator", "You take the road -> away."), ("narrator", "The road is long.")),  # road: syntax
        lines(("narrator", "The road is long.")),                                             # road, repaired
        lines(("narrator", "The sun comes up. You are alone.")),                              # dawn
    )
    run = generate(BRIEF, client, "fake-model", today=dt.date(2026, 12, 7))
    assert run.rounds == {"outline": 1, "gate": 1, "inside": 1, "road": 2, "dawn": 1}
    assert run.ink == f"""// Test
// Generated by story-gen 0.1.0 with model fake-model from brief {BRIEF.digest} on 2026-12-07.
// Line keys (#id:) are added by the pipeline's tagger.

# title: Test

-> gate

== gate ==
The gate is shut. #speaker:narrator
State your business. #speaker:guard
* [Knock #maxlen:40]
    -> inside
* [Walk away #maxlen:40]
    -> road

== inside ==
The door closes behind you. #speaker:narrator #ending:inside
-> END

== road ==
The road is long. #speaker:narrator
-> dawn

== dawn ==
The sun comes up. You are alone. #speaker:narrator #ending:alone
-> END
"""


def test_scene_prompt_carries_the_previous_scene():
    client = FakeClient(
        json.dumps(OUTLINE),
        lines(("guard", "Who is there?")),
        lines(("narrator", "Warm light.")),
        lines(("narrator", "Cold wind.")),
        lines(("narrator", "Morning comes.")),
    )
    generate(BRIEF, client, "m")
    road_prompt = client.requests[3][1]["content"]
    assert "Write scene 'road'" in road_prompt
    assert "guard: Who is there?" in road_prompt  # road follows the gate scene


BEATS = parse_brief("""
[story]
title = "Test"
premise = "A test."
beats = ["the gate is locked", "the guard lies"]
[shape]
scenes = [3, 5]
lines_per_scene = [1, 3]
choice_points = 1
endings = 2
""")


def test_sample_brief_has_beats():
    assert len(load_brief(SAMPLE).beats) == 2


def test_every_beat_must_be_shown_by_a_scene_in_range():
    outline = json.loads(json.dumps(OUTLINE))
    outline["scenes"][0]["beats"] = [1, 3]
    problems = validate_outline(parse_outline(outline), BEATS)
    assert "scene 'gate' lists beat 3; the brief has beats 1 to 2" in problems
    assert any(p.startswith("no scene shows beat 2 ('the guard lies')") for p in problems)
    outline["scenes"][0]["beats"] = [1]
    outline["scenes"][1]["beats"] = [2]
    assert validate_outline(parse_outline(outline), BEATS) == []


def test_beats_must_be_numbers():
    outline = json.loads(json.dumps(OUTLINE))
    outline["scenes"][0]["beats"] = ["the gate is locked"]
    with pytest.raises(Exception, match="beats must be a list of beat numbers"):
        parse_outline(outline)


def test_prompts_carry_the_beats():
    from story_gen.generate import outline_prompt, scene_prompt
    assert "1. the gate is locked" in outline_prompt(BEATS)
    outline = json.loads(json.dumps(OUTLINE))
    outline["scenes"][0]["beats"] = [2]
    prompt = scene_prompt(BEATS, parse_outline(outline), "gate", None)
    assert "This scene must show: the guard lies" in prompt


def test_lines_must_be_full_sentences_of_some_length():
    problems = validate_lines([
        Line("narrator", "The water was cold and"),
        Line("narrator", "Silence."),
        Line("guard", "Who goes there?”"),
    ], BRIEF, "gate")
    text = "\n".join(problems)
    assert "line 1: write a full sentence" in text
    assert "line 2: too short; at least 2 words" in text
    assert "line 3" not in text


def test_lines_may_not_repeat_within_or_across_scenes():
    earlier = ["The fog rolls in."]
    problems = validate_lines([
        Line("narrator", "the fog  rolls in!"),
        Line("guard", "Stay where you are."),
        Line("guard", "Stay where you are..."),
    ], BRIEF, "gate", earlier)
    assert [p.split(":")[0] for p in problems] == ["scene 'gate', line 1", "scene 'gate', line 3"]
    assert all("repeats an earlier line" in p for p in problems)


def test_generate_rejects_a_line_from_an_earlier_scene():
    client = FakeClient(
        json.dumps(OUTLINE),
        lines(("narrator", "The gate is shut.")),
        lines(("narrator", "The door closes behind you.")),
        lines(("narrator", "The gate is shut.")),          # road repeats gate
        lines(("narrator", "The road is long.")),
        lines(("narrator", "The sun comes up.")),
    )
    run = generate(BRIEF, client, "m")
    assert run.rounds["road"] == 2
    assert "repeats an earlier line ('The gate is shut.')" in client.requests[4][3]["content"]


def test_unknown_target_names_the_way_out():
    full = {"scenes": [
        {"id": f"s{i}", "summary": "s", "next": f"s{i + 1}"} for i in range(4)
    ] + [{"id": "s4", "summary": "s", "next": "gone"}]}
    problems = validate_outline(parse_outline(full), BRIEF)  # BRIEF allows 3 to 5 scenes
    assert "scene 's4' leads to unknown scene 'gone'; the story already has the most scenes allowed, " \
           "so point it to one of: s0, s1, s2, s3, s4" in problems
    full["scenes"] = full["scenes"][3:]
    problems = validate_outline(parse_outline(full), BRIEF)
    assert "scene 's4' leads to unknown scene 'gone'; add a scene 'gone' or point it to one of: s3, s4" in problems


def test_nearly_repeated_lines_are_rejected():
    earlier = ["The radio crackles, a faint voice speaking in a language you don't recognize."]
    problems = validate_lines([
        Line("narrator", "The radio crackles, a voice speaking in a language you don't recognize."),  # 11 of 12 words
        Line("narrator", "The radio falls silent, and the lake is still again."),                    # different
        Line("guard", "It's not for you."),                                                           # short
    ], BRIEF, "gate", earlier + ["It's not the first time."])                                          # shares 2 of 7
    assert len(problems) == 1
    assert problems[0].startswith("scene 'gate', line 1: says nearly the same as an earlier line (\"The radio")


def test_overlap_limit_comes_from_the_brief():
    loose = parse_brief('[story]\ntitle = "x"\npremise = "y"\n[limits]\nmax_overlap = 0.95\n')
    assert loose.max_overlap == 0.95
    earlier = ["The radio crackles, a faint voice drifting over the cold water."]
    line = Line("narrator", "A faint voice crackles on the old radio by the water.")  # 5 of 6 content words, no phrase
    assert not any("nearly" in p for p in validate_lines([line], loose, "gate", earlier))
    assert any("nearly" in p for p in validate_lines([line], BRIEF, "gate", earlier))


def test_choices_to_the_same_scene_are_allowed_but_are_not_a_choice_point():
    same = json.loads(json.dumps(OUTLINE))
    same["scenes"][0]["choices"][1]["to"] = "inside"   # gate: both choices go inside; road and dawn become orphans
    same["scenes"][1] = {"id": "inside", "summary": "s", "next": "road"}
    problems = validate_outline(parse_outline(same), BRIEF)
    assert any(p.startswith("the story has 0 scene(s) whose choices lead to different scenes; "
                            "the brief asks for at least 1.") for p in problems)
    assert not any("same scene" in p for p in problems)


def test_repair_requests_differ_even_when_the_answer_does_not():
    bad = json.dumps({"scenes": [{"id": "gate", "summary": "s", "ending": "only"}]})
    client = FakeClient(bad, bad, bad)
    with pytest.raises(GenerationError):
        make_outline(BRIEF, client, rounds=3)
    second, third = client.requests[1][3]["content"], client.requests[2][3]["content"]
    assert second.startswith("Attempt 2. Fix these problems")
    assert third.startswith("Attempt 3. Your answer still has the same problems as before")


def test_a_line_contained_in_an_earlier_one_or_reworded_by_inflection_is_a_repeat():
    from story_gen.ink import stem
    assert stem("speaks") == stem("speaking") == stem("speak")
    assert stem("crackles") == stem("crackled") == stem("crackle")
    earlier = ["A faint hum fills the air, as if the lake is holding its breath.",
               "A static-filled voice speaks in a language you don't recognize."]
    problems = validate_lines([
        Line("narrator", "A faint hum fills the air."),
        Line("narrator", "The radio crackles, a voice speaking in a language you don't recognize."),
        Line("narrator", "The water grows still, and the silence holds."),
    ], BRIEF, "gate", earlier)
    assert [p.split(":")[0] for p in problems] == ["scene 'gate', line 1", "scene 'gate', line 2"]


def test_lines_that_share_only_function_words_are_not_repeats():
    earlier = ["The radio crackles, a voice speaking of a place you’ve never heard."]
    assert not any("nearly" in p for p in validate_lines(
        [Line("narrator", "The voice speaks of a name you’ve never known.")], BRIEF, "gate", earlier))
    assert any("repeats" in p for p in validate_lines(
        [Line("narrator", "The radio crackles, a voice speaking of a place you've never heard!")], BRIEF, "gate", earlier))


# --- reviewer -------------------------------------------------------------------------------------------------------

from story_gen.review import (
    ReviewUnreadable,
    ancestors,
    parse_review,
    review_kinds,
    review_prompt,
)


def review(*items):
    """Reviewer reply; each item is (line number, quoted text, kind, fix)."""
    return json.dumps({"problems": [{"line": n, "quote": q, "kind": k, "fix": f} for n, q, k, f in items]})


NO_PROBLEMS = review()


def test_parse_review_keeps_valid_items_only():
    scene = [Line("narrator", "The gate is shut."), Line("guard", "The guard frowns."), Line("guard", "Go away.")]
    reply = json.dumps({"problems": [
        {"line": 2, "quote": "The guard frowns.", "kind": "speaker", "fix": "Give this line to the narrator."},
        {"line": 9, "quote": "Go away.", "kind": "speaker", "fix": "out of range"},
        {"line": 1, "quote": "The gate is shut.", "kind": "style", "fix": "not a kind we ask for"},
        {"line": 1, "quote": "the gate is shut", "kind": "repeat"},
        {"line": 3, "quote": "The gate is shut.", "kind": "speaker", "fix": "quote is another line"},
        {"line": 3, "kind": "speaker", "fix": "no quote"},
        "junk",
    ]})
    assert parse_review(reply, "gate", scene) == [
        "scene 'gate', line 2: reviewer: wrong speaker; Give this line to the narrator.",
        "scene 'gate', line 1: reviewer: repeats an earlier event",
    ]
    with pytest.raises(ReviewUnreadable):
        parse_review("I think it is fine.", "gate", scene)


def test_review_sees_only_the_scenes_on_the_way():
    outline = parse_outline(OUTLINE)
    assert ancestors(outline, "dawn") == {"gate", "road"}
    assert ancestors(outline, "inside") == {"gate"}
    assert ancestors(outline, "gate") == set()
    prompt = review_prompt(BRIEF, "road", [Line("guard", "He walks away.")], [Line("narrator", "The gate is shut.")])
    assert "guard: a guard; only what they say aloud" in prompt
    assert '"My hands tighten around the suitcase." and "It\'s fine,' in prompt
    assert "would this character say the sentence aloud to someone on the spot?" in prompt
    assert "narrator: The gate is shut." in prompt and "1. guard: He walks away." in prompt


def test_generate_with_review_repairs_what_the_reviewer_finds():
    client = FakeClient(
        json.dumps(OUTLINE),
        lines(("narrator", "The gate is shut."), ("guard", "The guard frowns at you.")),     # gate
        review((2, "The guard frowns at you.", "speaker", "Give it to the narrator.")),
        lines(("narrator", "The gate is shut."), ("narrator", "The guard frowns at you.")),  # gate, repaired
        NO_PROBLEMS,
        lines(("narrator", "The door closes behind you.")), NO_PROBLEMS,                  # inside
        lines(("narrator", "The road is long and empty.")), NO_PROBLEMS,                  # road
        lines(("narrator", "The sun comes up over the hills.")), NO_PROBLEMS,             # dawn
    )
    run = generate(BRIEF, client, "m", review=True, today=dt.date(2026, 12, 7))
    assert run.rounds["gate"] == 2 and run.warnings == {}
    repair = client.requests[3][3]["content"]
    assert "scene 'gate', line 2: reviewer: wrong speaker; Give it to the narrator." in repair
    dawn_review = client.requests[-1][1]["content"]
    assert "The road is long and empty." in dawn_review and "The door closes" not in dawn_review
    assert "// Each scene was reviewed by the same model for speakers and repeated events." in run.ink


def test_review_problems_left_after_the_last_round_become_warnings():
    client = FakeClient(
        json.dumps(OUTLINE),
        lines(("narrator", "The gate is shut.")), review((1, "The gate is shut.", "repeat", "Already shut.")),
        lines(("narrator", "The gate is shut again.")),
        review((1, "The gate is shut again.", "repeat", "The gate was already shut.")),
        lines(("narrator", "Syntax -> here.")),                                             # last round fails code checks
        lines(("narrator", "The door closes behind you.")), "not json at all",            # inside: unreadable review
        lines(("narrator", "The road is long and empty.")), NO_PROBLEMS,
        lines(("narrator", "The sun comes up over the hills.")), NO_PROBLEMS,
    )
    run = generate(BRIEF, client, "m", review=True)
    assert [l.text for l in run.lines["gate"]] == ["The gate is shut again."] and run.rounds["gate"] == 3
    assert run.warnings["gate"] == ["scene 'gate', line 1: reviewer: repeats an earlier event; The gate was already shut."]
    assert "could not be read" in run.warnings["inside"][0]


def test_a_character_line_that_reads_as_narration_is_rejected():
    problems = validate_lines([
        Line("guard", "She presses the suitcase tighter, her fingers white."),
        Line("guard", "He shifts his weight, the lantern trembling."),
        Line("narrator", "She looks away from the gate."),                # the narrator may
    ], BRIEF, "gate")
    assert [p.split(":")[0] for p in problems] == ["scene 'gate', line 1", "scene 'gate', line 2"]
    assert "reads as narration (it opens with 'she'" in problems[0]
    for spoken in ("She's lying to you.", "He never came back, I know it.", "They won't let us leave."):
        assert validate_lines([Line("guard", spoken)], BRIEF, "gate") == []


def test_the_reviewer_can_use_its_own_client():
    writer = FakeClient(
        json.dumps(OUTLINE),
        lines(("narrator", "The gate is shut.")),
        lines(("narrator", "The door closes behind you.")),
        lines(("narrator", "The road is long and empty.")),
        lines(("narrator", "The sun comes up over the hills.")),
    )
    reviewer = FakeClient(*[NO_PROBLEMS] * 4)
    run = generate(BRIEF, writer, "m", review=True, review_client=reviewer,
                   reviewer="the same model at reasoning effort high")
    assert len(reviewer.requests) == 4 and len(writer.requests) == 5
    assert "// Each scene was reviewed by the same model at reasoning effort high for speakers" in run.ink


def test_an_empty_answer_is_retried_and_never_cached(tmp_path, monkeypatch):
    import io

    from story_gen import llm

    answers = [{"choices": [{"message": {"content": ""}, "finish_reason": "stop"}]},
               {"choices": [{"message": {"content": "ok"}, "finish_reason": "stop"}]}]
    monkeypatch.setattr(llm.urllib.request, "urlopen",
                        lambda request, timeout: io.BytesIO(json.dumps(answers.pop(0)).encode()))
    monkeypatch.setattr(llm.time, "sleep", lambda s: None)
    client = llm.OpenAICompatibleClient("http://x/v1", "m", "", tmp_path)
    assert client.complete([{"role": "user", "content": "hi"}]) == "ok"
    assert [json.loads(p.read_text())["content"] for p in tmp_path.iterdir()] == ["ok"]


def test_max_tokens_goes_into_the_request_and_the_cache_key(tmp_path, monkeypatch):
    import io

    from story_gen import llm

    sent = []

    def urlopen(request, timeout):
        sent.append(json.loads(request.data))
        return io.BytesIO(json.dumps({"choices": [{"message": {"content": "ok"}, "finish_reason": "stop"}]}).encode())

    monkeypatch.setattr(llm.urllib.request, "urlopen", urlopen)
    messages = [{"role": "user", "content": "hi"}]
    llm.OpenAICompatibleClient("http://x/v1", "m", "", tmp_path).complete(messages)
    llm.OpenAICompatibleClient("http://x/v1", "m", "", tmp_path, max_tokens=16384).complete(messages)
    assert "max_tokens" not in sent[0] and sent[1]["max_tokens"] == 16384
    assert len(list(tmp_path.iterdir())) == 2


def test_the_narrator_never_speaks_in_the_first_person_outside_quotes():
    problems = validate_lines([
        Line("narrator", "The lake holds its breath with us."),
        Line("narrator", 'The radio says, "We are coming for you." Then it is silent.'),
        Line("narrator", "You hold your breath as the lights go out."),
    ], BRIEF, "gate")
    assert len(problems) == 1
    assert problems[0].startswith("scene 'gate', line 1: the narrator speaks to the player as 'you', never in the "
                                  "first person (us)")


def test_a_long_rate_limit_wait_stops_with_a_clear_error(tmp_path, monkeypatch):
    import email.message
    import urllib.error

    from story_gen import llm

    def urlopen(request, timeout):
        headers = email.message.Message()
        headers["retry-after"] = "3600"
        raise urllib.error.HTTPError("http://x/v1", 429, "Too Many Requests", headers, None)

    monkeypatch.setattr(llm.urllib.request, "urlopen", urlopen)
    monkeypatch.setattr(llm.time, "sleep", lambda s: pytest.fail("must not sleep for an hour"))
    client = llm.OpenAICompatibleClient("http://x/v1", "m", "", tmp_path)
    with pytest.raises(llm.LlmError, match="asks to wait 3600 s, more than 120 s"):
        client.complete([{"role": "user", "content": "hi"}])


def test_a_knot_prefix_namespaces_every_knot_and_divert():
    client = FakeClient(
        json.dumps(OUTLINE),
        lines(("narrator", "The gate is shut.")),
        lines(("narrator", "The door closes behind you.")),
        lines(("narrator", "The road is long and empty.")),
        lines(("narrator", "The sun comes up over the hills.")),
    )
    ink = generate(BRIEF, client, "m", knot_prefix="t").ink
    assert "-> t_gate\n" in ink and "== t_road ==" in ink and "    -> t_inside" in ink and "-> t_dawn" in ink
    assert not re.search(r"(==|->) (gate|inside|road|dawn)\b", ink)


# --- compile with inklecate ---

from story_gen.cli import main
from story_gen.compile import compile_ink, find_inklecate, parse_output


def test_inklecate_errors_and_warnings_are_read_from_its_output():
    errors, warnings = parse_output("ERROR: 'a.ink' line 4: Divert target not found: '-> nowhere'\n"
                                    "WARNING: 'a.ink' line 2: Apparent loose end\nTODO: later\n")
    assert errors == ["'a.ink' line 4: Divert target not found: '-> nowhere'"]
    assert warnings == ["'a.ink' line 2: Apparent loose end"]


def fake_inklecate(tmp_path, body: str) -> str:
    """A stand-in for inklecate: a shell script with the same arguments (-o <out> <ink>)."""
    script = tmp_path / "inklecate"
    script.write_text("#!/bin/sh\n" + body, encoding="utf-8")
    script.chmod(0o755)
    return str(script)


def test_a_compile_error_fails_and_returns_no_json(tmp_path):
    bad = fake_inklecate(tmp_path, "echo \"ERROR: 'story.ink' line 3: Divert target not found\"\nexit 1\n")
    result = compile_ink("-> nowhere\n", bad)
    assert not result.ok and result.json is None
    assert result.errors == ["'story.ink' line 3: Divert target not found"]


def test_a_clean_compile_returns_the_json(tmp_path):
    good = fake_inklecate(tmp_path, 'printf \'\\357\\273\\277{"inkVersion":21}\' > "$2"\n')
    result = compile_ink("Hello.\n", good)
    assert result.ok and result.json == '{"inkVersion":21}', "the byte order mark inklecate writes is dropped"


def test_the_compile_command_reports_errors_with_exit_code_1(tmp_path, capsys):
    bad = fake_inklecate(tmp_path, "echo \"ERROR: 'x.ink' line 1: Unexpected token\"\nexit 1\n")
    ink = tmp_path / "x.ink"
    ink.write_text("{\n", encoding="utf-8")
    assert main(["compile", str(ink), "--inklecate", bad]) == 1
    assert "inklecate error: 'x.ink' line 1: Unexpected token" in capsys.readouterr().err


def test_inklecate_is_found_through_the_environment(tmp_path, monkeypatch):
    binary = fake_inklecate(tmp_path, "exit 0\n")
    monkeypatch.setenv("INKLECATE", binary)
    assert find_inklecate() == binary
    monkeypatch.setenv("INKLECATE", str(tmp_path / "missing"))
    assert find_inklecate() is None


@pytest.mark.skipif(find_inklecate() is None, reason="inklecate is not installed (set INKLECATE or put it on the PATH)")
def test_a_generated_story_compiles_with_the_real_inklecate():
    client = FakeClient(
        json.dumps(OUTLINE),
        lines(("narrator", "The gate is shut."), ("guard", "State your business.")),
        lines(("narrator", "The door closes behind you.")),
        lines(("narrator", "The road is long.")),
        lines(("narrator", "The sun comes up. You are alone.")),
    )
    run = generate(BRIEF, client, "fake-model", knot_prefix="t")
    result = compile_ink(run.ink, find_inklecate())
    assert result.ok, result.errors
    assert json.loads(result.json)["inkVersion"] >= 20


# --- Story bible (a brief with a secret) ---

from story_gen.bible import Bible, parse_bible, validate_bible

SECRET_BRIEF = parse_brief("""
[story]
title = "Test"
premise = "A test."
secret = "The guard is the player's brother, who left home years ago."
[[characters]]
id = "guard"
description = "a guard"
[shape]
scenes = [3, 5]
lines_per_scene = [1, 3]
choice_points = 1
endings = 2
""")

BIBLE = {
    "truth": "The guard is your brother, who left home ten years ago after a quarrel and never wrote back to anyone.",
    "clues": ["The guard hums the song your mother used to sing.", "A scar runs across his left hand, like yours.",
              "He calls the town by its old name, the one only locals use."],
    "characters": {"guard": "Wants you to leave before you recognise him; knows who you are; hides his name."},
    "endings": ["You go in and he lets you, without a word: the quarrel stays unspoken.",
                "You walk away and never learn who he was; he watches you go."],
}

BIBLE_OUTLINE = {"scenes": [
    {"id": "gate", "summary": "You reach the gate.", "purpose": "The guard seems to know you.", "clues": [1, 2],
     "choices": [{"text": "Knock", "to": "inside"}, {"text": "Walk away", "to": "road"}]},
    {"id": "inside", "summary": "The guard lets you in.", "purpose": "He says the old name.", "clues": [3],
     "ending": "inside", "meaning": 1},
    {"id": "road", "summary": "You walk the road.", "purpose": "Distance.", "next": "dawn"},
    {"id": "dawn", "summary": "Dawn comes.", "purpose": "Alone.", "ending": "alone", "meaning": 2},
]}


def outline_with_bible(data=None, bible=None):
    outline = parse_outline(data or BIBLE_OUTLINE)
    outline.bible = parse_bible(bible or BIBLE)
    return outline


def test_the_brief_reads_a_secret():
    assert SECRET_BRIEF.secret.startswith("The guard is the player's brother")
    assert BRIEF.secret == ""


def test_a_good_bible_has_no_problems():
    assert validate_bible(parse_bible(BIBLE), SECRET_BRIEF) == []


def test_bible_problems_are_reported_in_words():
    bad = parse_bible({"truth": "He is your brother.", "clues": ["A song.", "A song."],
                       "characters": {"stranger": "x"}, "endings": ["Same.", "same"]})
    problems = validate_bible(bad, SECRET_BRIEF)
    assert "truth must explain in at least 15 words what is really going on" in problems
    assert "give 3 to 8 clues; there are 2" in problems
    assert "clue 1 must be a concrete sentence: something the player can see or hear" in problems
    assert "clue 2 repeats an earlier clue" in problems
    assert "characters has no entry for 'guard': what they want and what they know" in problems
    assert "characters has 'stranger', which is not in the brief; use only: guard" in problems
    assert "two endings mean the same; each ending must mean something different" in problems


def test_an_outline_with_a_bible_needs_purposes_clues_and_ending_meanings():
    assert validate_outline(outline_with_bible(), SECRET_BRIEF) == []
    data = json.loads(json.dumps(BIBLE_OUTLINE))
    del data["scenes"][2]["purpose"]
    data["scenes"][0]["clues"] = [1, 9]           # clue 2 unused, clue 9 unknown
    del data["scenes"][1]["meaning"]
    data["scenes"][3]["meaning"] = 2
    data["scenes"][2]["meaning"] = 1              # not an ending
    problems = validate_outline(outline_with_bible(data), SECRET_BRIEF)
    assert "scene 'road' has no purpose: say what it reveals or changes" in problems
    assert "scene 'gate' lists clue 9; the bible has clues 1 to 3" in problems
    assert "no scene shows clue 2 ('A scar runs across his left hand, like yours.'); list it in a scene's \"clues\"" \
        in problems
    assert any(p.startswith("ending scene 'inside' needs a \"meaning\"") for p in problems)
    assert "scene 'road' has a meaning but is not an ending; remove it" in problems


def test_two_endings_may_not_share_a_meaning():
    data = json.loads(json.dumps(BIBLE_OUTLINE))
    data["scenes"][3]["meaning"] = 1
    problems = validate_outline(outline_with_bible(data), SECRET_BRIEF)
    assert "bible ending 1 is used by more than one ending; each ending means something different" in problems


def test_the_bible_is_saved_with_the_outline_and_read_back():
    outline = outline_with_bible()
    data = outline.to_json()
    assert data["bible"]["truth"] == BIBLE["truth"]
    assert data["scenes"][1]["meaning"] == 1 and data["scenes"][0]["clues"] == [1, 2]
    again = parse_outline(json.loads(json.dumps(data)))
    assert again.bible == outline.bible and again.scene("gate").purpose == "The guard seems to know you."
    assert "bible" not in outline.to_json(with_bible=False)


def test_without_a_secret_the_outline_prompt_is_unchanged():
    from story_gen.generate import outline_prompt
    prompt = outline_prompt(BRIEF)
    assert "purpose" not in prompt and "clues" not in prompt and "\n\nPlan the story" in prompt


def test_generate_with_a_secret_writes_the_bible_first_and_gives_it_to_every_scene():
    client = FakeClient(
        json.dumps(BIBLE),
        json.dumps(BIBLE_OUTLINE),
        lines(("narrator", "The guard hums an old song."), ("guard", "State your business.")),  # gate
        review((1, "The guard hums an old song.", "contradiction", "He would not hum it yet.")),
        lines(("narrator", "The gate is shut tight."), ("guard", "State your business.")),     # gate, repaired
        NO_PROBLEMS,
        lines(("guard", "Welcome back to Oldbridge.")), NO_PROBLEMS,                         # inside
        lines(("narrator", "The road is long and empty.")), NO_PROBLEMS,                     # road
        lines(("narrator", "The sun comes up over the hills.")), NO_PROBLEMS,                # dawn
    )
    run = generate(SECRET_BRIEF, client, "m", review=True, today=dt.date(2026, 12, 8))
    assert run.rounds["bible"] == 1 and run.rounds["outline"] == 1 and run.rounds["gate"] == 2
    assert "The secret behind the story" in client.requests[0][1]["content"]
    outline_request = client.requests[1][1]["content"]
    assert "The guard hums the song your mother used to sing." in outline_request
    assert '"meaning": 1' in outline_request
    gate = client.requests[2][1]["content"]
    assert "Story bible (for you, not for the player" in gate
    assert "Purpose of this scene: The guard seems to know you." in gate
    assert "Show this clue through something seen or said, without explaining it: A scar runs" in gate
    assert '"bible"' not in gate  # the bible is shown once, not again inside the outline JSON
    inside = client.requests[6][1]["content"]
    assert "What this ending means: You go in and he lets you, without a word" in inside
    gate_review = client.requests[3][1]["content"]
    assert '"contradiction"' in gate_review and "Story bible (what is really true" in gate_review
    assert "reviewer: contradicts the story bible or the story so far; He would not hum it yet." in \
        client.requests[4][3]["content"]
    assert run.outline.bible.truth == BIBLE["truth"]
    assert "// The model first wrote a story bible from the brief's secret" in run.ink
    assert "for speakers, repeated events and contradictions with the bible." in run.ink


def test_without_a_bible_the_reviewer_may_not_report_contradictions():
    scene = [Line("narrator", "The gate is shut.")]
    reply = review((1, "The gate is shut.", "contradiction", "x"))
    assert parse_review(reply, "gate", scene) == []
    prompt = review_prompt(BRIEF, "gate", scene, [])
    assert "contradiction" not in prompt and "two kinds" in prompt


def test_a_saved_outline_without_a_bible_is_refused_when_the_brief_has_a_secret():
    with pytest.raises(GenerationError, match="the outline has no bible"):
        generate(SECRET_BRIEF, FakeClient(), "m", outline=parse_outline(BIBLE_OUTLINE))


def test_the_bible_step_is_repaired_like_the_others():
    from story_gen.generate import make_bible
    short = dict(BIBLE, truth="He is your brother.")
    client = FakeClient(json.dumps(short), json.dumps(BIBLE))
    bible, rounds = make_bible(SECRET_BRIEF, client)
    assert rounds == 2 and isinstance(bible, Bible)
    assert "truth must explain in at least 15 words" in client.requests[1][3]["content"]


def test_an_ending_scene_is_told_what_it_means_and_what_the_other_endings_mean():
    from story_gen.generate import scene_prompt
    outline = outline_with_bible()
    prompt = scene_prompt(SECRET_BRIEF, outline, "inside", None)
    mine, other = outline.bible.endings
    assert f"What this ending means: {mine}" in prompt
    assert f"Another ending means (this one must not read like it): {other}" in prompt
    assert "Another ending means" not in scene_prompt(SECRET_BRIEF, outline, "gate", None)


def test_the_reviewer_checks_an_ending_against_its_meaning_only_in_ending_scenes():
    outline = outline_with_bible()
    mine, other = outline.bible.endings
    scene = [Line("narrator", "The guard opens the gate."), Line("narrator", "You go in.")]
    prompt = review_prompt(SECRET_BRIEF, "inside", scene, [], outline.bible, mine, [other])
    assert "four kinds" in prompt and mine in prompt and other in prompt and "last line (2)" in prompt
    reply = review((2, "You go in.", "ending", "show the guard naming you"))
    assert parse_review(reply, "inside", scene, review_kinds(outline.bible, mine)) == [
        ("scene 'inside', line 2: reviewer: the ending does not show what it means, or reads like another ending; "
         "show the guard naming you")]
    assert parse_review(reply, "gate", scene, review_kinds(outline.bible)) == []
    assert "three kinds" in review_prompt(SECRET_BRIEF, "gate", scene, [], outline.bible)


from types import SimpleNamespace

from story_gen.anthropic_client import AnthropicClient
from story_gen.llm import FallbackClient, LimitReached, LlmError


class LimitedClient(FakeClient):
    """Answers a few times, then reports a daily limit."""

    def __init__(self, *replies, limit_after=0):
        super().__init__(*replies)
        self.limit_after = limit_after

    def complete(self, messages):
        if len(self.requests) >= self.limit_after:
            raise LimitReached("HTTP 429: the server asks to wait 900 s")
        return super().complete(messages)


class FakeSdk:
    """Stands in for anthropic.Anthropic(): records the request, answers with a scripted response."""

    def __init__(self, text="Hello.", stop_reason="end_turn", model="claude-opus-5-5"):
        self.calls = []
        response = SimpleNamespace(content=[SimpleNamespace(type="thinking", thinking=""),
                                            SimpleNamespace(type="text", text=text)],
                                   stop_reason=stop_reason, stop_details=None, model=model,
                                   usage=SimpleNamespace(input_tokens=1200, output_tokens=300))
        self.beta = SimpleNamespace(messages=SimpleNamespace(create=lambda **kw: self.calls.append(kw) or response))


def test_the_fallback_takes_over_when_the_first_client_reaches_its_limit():
    primary, fallback = LimitedClient("one", limit_after=1), FakeClient("two", "three")
    client = FallbackClient(primary, fallback, "groq-model", "claude-model")
    assert client.describe() == "groq-model"
    assert [client.complete([]) for _ in range(3)] == ["one", "two", "three"]
    assert len(primary.requests) == 1  # once switched, the first client is not asked again
    assert client.describe() == "groq-model, and after its limit was reached claude-model"


def test_the_anthropic_client_sends_system_effort_and_fallbacks_and_caches(tmp_path):
    sdk = FakeSdk("A line.")
    client = AnthropicClient("claude-opus-5-5", tmp_path, reasoning_effort="none", max_tokens=6000, sdk_client=sdk)
    messages = [{"role": "system", "content": "Be brief."}, {"role": "user", "content": "Write."}]
    assert client.complete(messages) == "A line."
    call = sdk.calls[0]
    assert call["system"] == "Be brief." and call["messages"] == [{"role": "user", "content": "Write."}]
    assert call["output_config"] == {"effort": "low"} and call["fallbacks"] == "default"
    assert call["max_tokens"] == 16000 and "temperature" not in call
    again = AnthropicClient("claude-opus-5-5", tmp_path, reasoning_effort="none", max_tokens=6000, sdk_client=FakeSdk())
    assert again.complete(messages) == "A line."  # from the cache, not the second fake


def test_the_anthropic_client_never_returns_a_refusal_and_names_a_fallback_model():
    with pytest.raises(LlmError, match="declined"):
        AnthropicClient(sdk_client=FakeSdk("", stop_reason="refusal")).complete([{"role": "user", "content": "x"}])
    client = AnthropicClient(sdk_client=FakeSdk("Fine.", model="claude-opus-4-8"))
    client.complete([{"role": "user", "content": "x"}])
    assert client.describe() == "claude-opus-5-5 (refusals answered by claude-opus-4-8)"


def test_the_header_names_both_models_when_the_fallback_wrote_part_of_the_story():
    writer = FallbackClient(LimitedClient(json.dumps(OUTLINE), limit_after=1),
                            FakeClient(*[lines(("narrator", t)) for t in (
                                "The gate is shut tight.", "The guard lets you in at last.",
                                "The road is long and empty.", "The sun comes up over the hills.")]), "gpt", "claude")
    run = generate(BRIEF, writer, "gpt", today=dt.date(2026, 12, 8))
    assert "with model gpt, and after its limit was reached claude from brief" in run.ink


def test_usage_counts_live_answers_only_and_follows_the_fallback(tmp_path):
    from story_gen.llm import usage_of
    claude = AnthropicClient("claude-opus-5-5", tmp_path, sdk_client=FakeSdk("Hi."))
    messages = [{"role": "user", "content": "x"}]
    claude.complete(messages)
    claude.complete(messages)  # from the cache: free, not counted
    assert str(claude.usage) == "1 request(s), 1200 input and 300 output tokens"
    client = FallbackClient(LimitedClient(limit_after=0), claude, "gpt", "claude-opus-5-5")
    assert [name for name, _ in usage_of(client, "gpt")] == ["claude-opus-5-5"]  # FakeClient keeps no usage


# --- originality ---------------------------------------------------------------------------------------------------

ORIGINALITY_INK = """\
# title: Test
VAR caller_name = "Myrl"
-> start
== start ==
The lighthouse keeper counts the gulls on the breakwater every morning. #speaker:narrator #id:start_001
{caller_name}, the harbour bell has rung for nobody since the winter storms. #speaker:caller
* [Climb the spiral staircase to the lamp room #maxlen:40]
    -> END
- else:
- The tide comes in over the slipway and the old boats creak at their ropes.
"""


class FakeSearch:
    def __init__(self, results):
        self.results, self.queries = results, []

    def search(self, query):
        self.queries.append(query)
        return self.results.get(query, [])


def test_ink_texts_keep_text_and_drop_tags_logic_and_variables():
    texts = ink_texts(ORIGINALITY_INK)
    assert texts == ["The lighthouse keeper counts the gulls on the breakwater every morning.",
                     "{caller_name}, the harbour bell has rung for nobody since the winter storms.",
                     "Climb the spiral staircase to the lamp room",
                     "The tide comes in over the slipway and the old boats creak at their ropes."]
    assert clauses(texts[1]) == ["the harbour bell has rung for nobody since the winter storms"]
    assert clauses("Short one. Also short, really.") == []


def test_distinctive_clauses_come_first_and_once():
    texts = ink_texts(ORIGINALITY_INK)
    picked = distinctive([*texts, texts[0]], 2)
    assert picked == ["The lighthouse keeper counts the gulls on the breakwater every morning",
                      "the harbour bell has rung for nobody since the winter storms"]


def test_a_match_needs_the_phrase_on_the_page_and_not_on_our_site():
    phrase = "the harbour bell has rung for nobody since the winter storms"
    search = FakeSearch({f'"{phrase}"': [
        {"url": "https://narrative.armands.dev/", "title": "Demo", "description": phrase},
        {"url": "https://example.org/loose", "title": "Bells", "description": "harbour bell and winter storms"},
        {"url": "https://example.org/copy", "title": "<b>Poem</b>",
         "description": "…and <strong>The harbour bell has rung for nobody</strong> since the winter storms, she…"},
    ]})
    matches = check([phrase, "the tide comes in over the slipway and the old boats creak"], search)
    assert [(m.phrase, m.url) for m in matches] == [(phrase, "https://example.org/copy")]
    assert search.queries[1] == '"the tide comes in over the slipway and the old boats creak"'


def test_brave_search_sends_the_key_and_caches_the_answer(tmp_path, monkeypatch):
    sent = []

    class Response:
        def __enter__(self):
            return self

        def __exit__(self, *a):
            return False

        def read(self, *a):
            return json.dumps({"web": {"results": [{"title": "T", "url": "https://x.org", "description": "d",
                                                    "page_age": "ignored"}]}}).encode()

    def urlopen(request, timeout):
        sent.append(request)
        return Response()

    monkeypatch.setattr("urllib.request.urlopen", urlopen)
    search = BraveSearch("secret-key", tmp_path, interval=0)
    first = search.search('"a phrase"')
    again = BraveSearch("secret-key", tmp_path, interval=0).search('"a phrase"')
    assert first == again == [{"title": "T", "url": "https://x.org", "description": "d", "extra_snippets": None}]
    assert len(sent) == 1 and search.usage.requests == 1
    assert sent[0].get_header("X-subscription-token") == "secret-key"
    assert "q=%22a+phrase%22" in sent[0].full_url


def test_originality_command_reports_matches_with_exit_code_1(tmp_path, monkeypatch, capsys):
    ink = tmp_path / "story.ink"
    ink.write_text(ORIGINALITY_INK, encoding="utf-8")
    monkeypatch.delenv("BRAVE_API_KEY", raising=False)
    assert cli.main(["originality", str(ink), "--no-cache"]) == 1
    assert "BRAVE_API_KEY is not set" in capsys.readouterr().err

    monkeypatch.setenv("BRAVE_API_KEY", "k")
    copied = "the harbour bell has rung for nobody since the winter storms"
    monkeypatch.setattr(BraveSearch, "search", lambda self, q: [{"url": "https://e.org", "title": "E",
                                                                 "description": copied}] if copied in q else [])
    assert cli.main(["originality", str(ink), "--no-cache"]) == 1
    out = capsys.readouterr()
    assert "found elsewhere: 1" not in out.out and "1 found elsewhere" in out.out
    assert f'"{copied}" in https://e.org' in out.err

    monkeypatch.setattr(BraveSearch, "search", lambda self, q: [])
    assert cli.main(["originality", str(ink), "--no-cache"]) == 0


def test_a_reworded_clause_is_similar_and_a_loose_one_is_not():
    phrase = "the harbour bell has rung for nobody since the winter storms"
    query = "harbour bell rung nobody since winter storms"
    search = FakeSearch({query: [
        {"url": "https://narrative.armands.dev/", "title": "", "description": phrase},
        {"url": "https://example.org/loose", "title": "Storms", "description": "Winter storms closed the harbour."},
        {"url": "https://example.org/long", "title": "",
         "description": "Since the winter storms the harbour bell has rung for nobody, the old keeper told the young "
                        "reporters from the city newspaper on a grey wet afternoon."},
        {"url": "https://example.org/reworded", "title": "Poem",
         "description": "Gulls again. Since the storms of winter the harbour&#39;s bell has rung for nobody at all."},
    ]})
    found = similar([phrase, "Short and plain words here"], search)
    assert search.queries == [query]
    # 6 shared of 7 content words each: "harbour's" is not stemmed to "harbour"
    assert [(s.url, round(s.share, 2)) for s in found] == [("https://example.org/reworded", 0.86)]
    assert found[0].sentence == "Since the storms of winter the harbour's bell has rung for nobody at all."


def test_plot_check_reads_named_works_and_rejects_an_unreadable_answer():
    client = FakeClient(json.dumps({"resembles": [
        {"work": "The Monkey's Paw", "creator": "W. W. Jacobs", "how": "Three wishes come true at a cost.",
         "closeness": "plot"},
        {"work": "Untitled", "how": "x", "closeness": "vibes"},
        {"title": "no work field"},
    ]}), "no JSON here")
    found = plot_resemblances(["The paw grants three wishes."], client)
    assert [(r.work, r.creator, r.closeness) for r in found] == [("The Monkey's Paw", "W. W. Jacobs", "plot"),
                                                                ("Untitled", "unknown", "unspecified")]
    assert "The paw grants three wishes." in client.requests[0][0]["content"]
    with pytest.raises(ValueError):
        plot_resemblances(["x"], client)


def test_originality_reports_plot_findings_without_a_web_search(tmp_path, capsys):
    import argparse
    args = argparse.Namespace(no_cache=True, cache=str(tmp_path), ignore=None, originality_max=15, similarity=0.7)
    client = FakeClient(json.dumps({"resembles": [{"work": "W", "creator": "C", "how": "H", "closeness": "premise"}]}),
                        "unreadable")
    assert cli._originality(ORIGINALITY_INK, "t.ink", args, web=False, client=client) == 1
    out = capsys.readouterr()
    assert "plot: 1 resemblance(s) named" in out.out and "the plot may follow W (C), premise: H" in out.err
    assert cli._originality(ORIGINALITY_INK, "t.ink", args, web=False, client=client) == 0
    assert "plot check: unreadable answer" in capsys.readouterr().err
