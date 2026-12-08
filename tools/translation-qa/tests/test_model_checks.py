import io
import json
import urllib.error

import pytest

from translation_qa import findings as f
from translation_qa.config import QaConfig, parse_config
from translation_qa.llm import LlmError, OpenAICompatibleClient, extract_json
from translation_qa.model_checks import check_address, check_meaning, classify_address
from translation_qa.po import PoEntry


class FakeClient:
    """Answers with the queued replies and records the prompts."""

    def __init__(self, *replies):
        self.replies = list(replies)
        self.prompts = []

    def complete(self, messages):
        self.prompts.append(messages)
        return self.replies.pop(0)


def line(key, translation, speaker="caller", scene="call", **kw):
    return PoEntry(key=key, source="(en)", translation=translation, speaker=speaker, scene=scene, **kw)


@pytest.mark.parametrize("reply, expected", [
    ('[{"id": 1}]', [{"id": 1}]),
    ('Sure!\n```json\n[{"id": 2}]\n```', [{"id": 2}]),
    ('<think>[not this]</think> {"results": []}', {"results": []}),
])
def test_extract_json(reply, expected):
    assert extract_json(reply) == expected


def test_extract_json_without_json_fails():
    with pytest.raises(ValueError):
        extract_json("no idea")


def test_address_batches_by_scene_and_skips_choices_and_narrator_less_lines():
    entries = [line("a", "Hallod?"), line("b", "Hallja?"), line("c", "Válassz", speaker="", is_choice=True),
               line("d", "Gyere ide.", scene="hall")]
    client = FakeClient('[{"id": 1, "address": "informal"}, {"id": 2, "address": "formal"}]',
                        '[{"id": 1, "address": "informal"}]')
    assert classify_address(entries, client) == {"a": "informal", "b": "formal", "d": "informal"}
    assert len(client.prompts) == 2 and "[caller] Hallod?" in client.prompts[0][1]["content"]


def test_address_against_configured_register():
    config = parse_config({"register": {"speakers": {"caller": "informal"}}})
    entries = [line("a", "Hallod?"), line("b", "Hallja?"), line("c", "Esik.")]
    client = FakeClient('[{"id": 1, "address": "informal"}, {"id": 2, "address": "formal"}, '
                        '{"id": 3, "address": "none"}]')
    [x] = check_address(entries, config, client)
    assert (x.key, x.category, x.severity) == ("b", f.ADDRESS, f.ERROR)
    assert "expected informal (configured)" in x.message


def test_address_without_config_uses_the_speakers_usual_form():
    entries = [line("a", "1"), line("b", "2"), line("c", "3")]
    client = FakeClient('[{"id": 1, "address": "informal"}, {"id": 2, "address": "informal"}, '
                        '{"id": 3, "address": "formal"}]')
    [x] = check_address(entries, QaConfig(), client)
    assert x.key == "c" and "usual form" in x.message


def test_meaning_maps_ids_and_ignores_unknown_categories_and_bad_ids():
    entries = [line("a", "Egy"), line("b", "Kettő")]
    client = FakeClient('[{"id": 2, "category": "omission", "explanation": "Drops \'please\'."},'
                        ' {"id": 1, "category": "style", "explanation": "x"}, {"id": 9, "category": "tone"}]')
    [x] = check_meaning(entries, client)
    assert (x.key, x.category, x.severity, x.message) == ("b", f.OMISSION, f.WARNING, "Drops 'please'.")
    payload = client.prompts[0][1]["content"]
    assert payload.startswith("Scene: call") and '"hu": "Kettő"' in payload


class FakeResponse(io.BytesIO):
    def __enter__(self):
        return self

    def __exit__(self, *exc):
        return False


def test_client_posts_caches_and_retries(monkeypatch, tmp_path):
    calls = []

    def fake_urlopen(request, timeout):
        calls.append(json.loads(request.data))
        if len(calls) == 1:
            raise urllib.error.HTTPError(request.full_url, 429, "slow down", {"retry-after": "0"}, io.BytesIO())
        assert request.full_url == "http://llm/v1/chat/completions"
        assert request.headers["Authorization"] == "Bearer k"
        return FakeResponse(json.dumps({"choices": [{"message": {"content": "[]"}}]}).encode())

    monkeypatch.setattr("urllib.request.urlopen", fake_urlopen)
    client = OpenAICompatibleClient("http://llm/v1/", "m", "k", cache_dir=tmp_path)
    messages = [{"role": "user", "content": "hi"}]
    assert client.complete(messages) == "[]"
    assert client.complete(messages) == "[]"          # second answer comes from the cache
    assert len(calls) == 2 and calls[0]["temperature"] == 0 and calls[0]["model"] == "m"


def test_client_reports_unreachable_server(monkeypatch):
    def fail(request, timeout):
        raise urllib.error.URLError("refused")

    monkeypatch.setattr("urllib.request.urlopen", fail)
    with pytest.raises(LlmError, match="cannot reach"):
        OpenAICompatibleClient("http://nowhere/v1", "m").complete([])


def test_groq_preset_needs_a_key(monkeypatch):
    monkeypatch.delenv("GROQ_API_KEY", raising=False)
    with pytest.raises(LlmError, match="GROQ_API_KEY"):
        OpenAICompatibleClient.from_preset("groq", "m")


def test_client_sends_reasoning_effort_and_reports_timeouts(monkeypatch):
    bodies = []

    def slow(request, timeout):
        bodies.append(json.loads(request.data))
        raise urllib.error.URLError(TimeoutError("timed out"))

    monkeypatch.setattr("urllib.request.urlopen", slow)
    client = OpenAICompatibleClient("http://llm/v1", "m", timeout=5, reasoning_effort="none")
    with pytest.raises(LlmError, match="within 5 s"):
        client.complete([])
    assert bodies[0]["reasoning_effort"] == "none"


def test_ollama_preset_follows_ollama_host(monkeypatch):
    monkeypatch.setenv("OLLAMA_HOST", "127.0.0.1:11435")
    assert OpenAICompatibleClient.from_preset("ollama", "m").base_url == "http://127.0.0.1:11435/v1"
    monkeypatch.delenv("OLLAMA_HOST")
    assert OpenAICompatibleClient.from_preset("ollama", "m").base_url == "http://localhost:11434/v1"


def test_an_empty_answer_is_retried_and_never_cached(tmp_path, monkeypatch):
    import io

    from translation_qa import llm

    answers = [{"choices": [{"message": {"content": ""}, "finish_reason": "stop"}]},
               {"choices": [{"message": {"content": "ok"}, "finish_reason": "stop"}]}]
    monkeypatch.setattr(llm.urllib.request, "urlopen",
                        lambda request, timeout: io.BytesIO(json.dumps(answers.pop(0)).encode()))
    monkeypatch.setattr(llm.time, "sleep", lambda s: None)
    client = OpenAICompatibleClient("http://x/v1", "m", "", tmp_path)
    assert client.complete([{"role": "user", "content": "hi"}]) == "ok"
    assert [json.loads(p.read_text())["content"] for p in tmp_path.iterdir()] == ["ok"]


def test_a_long_rate_limit_wait_stops_with_a_clear_error(tmp_path, monkeypatch):
    import email.message
    import urllib.error

    from translation_qa import llm

    def urlopen(request, timeout):
        headers = email.message.Message()
        headers["retry-after"] = "3600"
        raise urllib.error.HTTPError("http://x/v1", 429, "Too Many Requests", headers, None)

    monkeypatch.setattr(llm.urllib.request, "urlopen", urlopen)
    monkeypatch.setattr(llm.time, "sleep", lambda s: pytest.fail("must not sleep for an hour"))
    client = OpenAICompatibleClient("http://x/v1", "m", "", tmp_path)
    with pytest.raises(LlmError, match="asks to wait 3600 s, more than 120 s"):
        client.complete([{"role": "user", "content": "hi"}])
