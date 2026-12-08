"""A minimal client for OpenAI-compatible chat endpoints (Ollama, Groq, LM Studio, ...).

Same client as tools/translation-qa, plus temperature and seed: a story wants some variety, so the temperature is
not fixed at 0. Responses are cached on disk by a hash of the model, the messages and these settings, so a repeated
run gives the same story and costs nothing.
"""

from __future__ import annotations

import hashlib
import json
import os
import re
import sys
import time
import urllib.error
import urllib.request
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Protocol

from . import __version__

PRESETS = {
    "ollama": {"base_url": "http://localhost:11434/v1", "key_env": ""},
    "groq": {"base_url": "https://api.groq.com/openai/v1", "key_env": "GROQ_API_KEY"},
}


@dataclass
class Usage:
    """Requests and tokens a client sent to its server in this run; answers from the cache cost nothing and are not
    counted. Output tokens include a reasoning model's thinking."""

    requests: int = 0
    input_tokens: int = 0
    output_tokens: int = 0

    def add(self, input_tokens: int | None, output_tokens: int | None) -> None:
        self.requests += 1
        self.input_tokens += input_tokens or 0
        self.output_tokens += output_tokens or 0

    def __str__(self) -> str:
        return f"{self.requests} request(s), {self.input_tokens} input and {self.output_tokens} output tokens"


def usage_of(client: ChatClient, name: str) -> list[tuple[str, Usage]]:
    """What each server behind a client was asked in this run, by model name."""
    if isinstance(client, FallbackClient):
        return usage_of(client.primary, client.primary_name) + usage_of(client.fallback, client.fallback_name)
    usage = getattr(client, "usage", None)
    return [(name, usage)] if isinstance(usage, Usage) else []


class ChatClient(Protocol):
    def complete(self, messages: list[dict[str, str]]) -> str: ...


class LlmError(RuntimeError):
    pass


class LimitReached(LlmError):
    """The server asks to wait longer than we will: usually a daily limit. A fallback client may take over."""


class FallbackClient:
    """Asks ``primary`` until it reports a limit, then ``fallback`` for the rest of the run.

    Answers the primary already gave come from its cache on a later run; the fallback picks up where the limit was hit.
    ``describe`` names both models only when the fallback answered, so the provenance header says who wrote what.
    """

    def __init__(self, primary: ChatClient, fallback: ChatClient, primary_name: str, fallback_name: str):
        self.primary, self.fallback = primary, fallback
        self.primary_name, self.fallback_name = primary_name, fallback_name
        self.switched = False

    def complete(self, messages: list[dict[str, str]]) -> str:
        if not self.switched:
            try:
                return self.primary.complete(messages)
            except LimitReached as e:
                print(f"story-gen: {e}; continuing with {self.fallback_name}", file=sys.stderr)
                self.switched = True
        return self.fallback.complete(messages)

    def describe(self) -> str:
        if not self.switched:
            return describe(self.primary, self.primary_name)
        return (f"{describe(self.primary, self.primary_name)}, and after its limit was reached "
                f"{describe(self.fallback, self.fallback_name)}")


def describe(client: ChatClient, model: str) -> str:
    """The model(s) behind a client, for the provenance header."""
    return client.describe() if hasattr(client, "describe") else model


class OpenAICompatibleClient:
    def __init__(self, base_url: str, model: str, api_key: str = "", cache_dir: str | Path | None = None,
                 timeout: float = 300.0, retries: int = 3, reasoning_effort: str | None = None,
                 temperature: float = 0.0, seed: int | None = None, max_tokens: int | None = None,
                 max_wait: float = 120.0):
        self.base_url = base_url.rstrip("/")
        self.model = model
        self.api_key = api_key
        self.cache_dir = Path(cache_dir) if cache_dir else None
        self.timeout = timeout
        self.retries = retries
        # "none" turns thinking off on reasoning models (Qwen3, DeepSeek-R1, ...): much faster, same labels.
        self.reasoning_effort = reasoning_effort
        self.temperature = temperature
        self.seed = seed
        # Upper bound on the answer, reasoning included. Unset, the server's default applies, and a reasoning model at a
        # high effort can spend all of it thinking and answer with nothing (finish reason "length").
        self.max_tokens = max_tokens
        self.max_wait = max_wait
        self.usage = Usage()

    @classmethod
    def from_preset(cls, preset: str, model: str, cache_dir: str | Path | None = None,
                    **options) -> OpenAICompatibleClient:
        if preset not in PRESETS:
            raise ValueError(f"unknown preset {preset!r}; use one of {sorted(PRESETS)} or --base-url")
        p = PRESETS[preset]
        key = os.environ.get(p["key_env"], "") if p["key_env"] else ""
        if p["key_env"] and not key:
            raise LlmError(f"{p['key_env']} is not set")
        base_url = p["base_url"]
        if preset == "ollama" and os.environ.get("OLLAMA_HOST"):  # same variable the ollama CLI reads
            host = os.environ["OLLAMA_HOST"]
            base_url = (host if "://" in host else f"http://{host}").rstrip("/") + "/v1"
        return cls(base_url, model, key, cache_dir, **options)

    def _cache_path(self, messages: list[dict[str, str]]) -> Path | None:
        if not self.cache_dir:
            return None
        key = ([self.model, messages, self.temperature, self.seed] + ([self.reasoning_effort] if self.reasoning_effort else [])
               + ([self.max_tokens] if self.max_tokens else []))
        digest = hashlib.sha256(json.dumps(key, ensure_ascii=False).encode()).hexdigest()
        return self.cache_dir / f"{digest}.json"

    def complete(self, messages: list[dict[str, str]]) -> str:
        cached = self._cache_path(messages)
        if cached and cached.exists():
            return json.loads(cached.read_text(encoding="utf-8"))["content"]
        content = self._post(messages)
        if cached:
            cached.parent.mkdir(parents=True, exist_ok=True)
            cached.write_text(json.dumps({"model": self.model, "content": content}, ensure_ascii=False),
                              encoding="utf-8")
        return content

    def _post(self, messages: list[dict[str, str]]) -> str:
        payload = {"model": self.model, "messages": messages, "temperature": self.temperature}
        if self.seed is not None:
            payload["seed"] = self.seed
        if self.reasoning_effort:
            payload["reasoning_effort"] = self.reasoning_effort
        if self.max_tokens:
            payload["max_tokens"] = self.max_tokens
        body = json.dumps(payload).encode()
        # Groq sits behind Cloudflare, which refuses Python's default User-Agent (HTTP 403, error code 1010).
        headers = {"Content-Type": "application/json", "User-Agent": f"story-gen/{__version__}"}
        if self.api_key:
            headers["Authorization"] = f"Bearer {self.api_key}"
        request = urllib.request.Request(f"{self.base_url}/chat/completions", body, headers)
        for attempt in range(self.retries + 1):
            try:
                with urllib.request.urlopen(request, timeout=self.timeout) as response:
                    data = json.load(response)
                choice = data["choices"][0]
                content = choice["message"].get("content")
                if content:
                    tokens = data.get("usage") or {}
                    self.usage.add(tokens.get("prompt_tokens"), tokens.get("completion_tokens"))
                    return content
                # Reasoning models now and then answer with an empty content. Asking again usually works; an empty
                # answer must never reach the cache, or every later run would replay it.
                if attempt < self.retries:
                    time.sleep(2 ** (attempt + 1))
                    continue
                raise LlmError(f"empty answer from {self.base_url} (finish reason: {choice.get('finish_reason')})")
            except urllib.error.HTTPError as e:
                # 429: rate limited (free tiers); 5xx: transient. Anything else is a real error.
                if attempt < self.retries and (e.code == 429 or e.code >= 500):
                    wait = float(e.headers.get("retry-after") or 2 ** (attempt + 1))
                    if wait > self.max_wait:
                        # A daily limit asks for a wait of minutes or hours: say so instead of sleeping silently.
                        raise LimitReached(f"HTTP {e.code} from {self.base_url}: the server asks to wait {wait:.0f} s, "
                                       f"more than {self.max_wait:.0f} s; try again later") from e
                    print(f"story-gen: HTTP {e.code}, waiting {wait:.0f} s before asking again", file=sys.stderr)
                    time.sleep(wait)
                    continue
                raise LlmError(f"HTTP {e.code} from {self.base_url}: {e.read()[:300]!r}") from e
            except urllib.error.URLError as e:
                if isinstance(e.reason, TimeoutError):
                    raise LlmError(f"no answer from {self.base_url} within {self.timeout:g} s (see --timeout)") from e
                raise LlmError(f"cannot reach {self.base_url}: {e.reason}") from e
            except TimeoutError as e:
                raise LlmError(f"no answer from {self.base_url} within {self.timeout:g} s (see --timeout)") from e
        raise LlmError("unreachable")


def extract_json(text: str) -> Any:
    """Parses the first JSON array or object in a model reply (ignores ``<think>`` blocks and code fences)."""
    text = re.sub(r"<think>.*?</think>", "", text, flags=re.DOTALL)
    fence = re.search(r"```(?:json)?\s*(.*?)```", text, re.DOTALL)
    if fence:
        text = fence.group(1)
    starts = [i for i in (text.find("["), text.find("{")) if i >= 0]
    if not starts:
        raise ValueError(f"no JSON in model reply: {text[:200]!r}")
    value, _ = json.JSONDecoder().raw_decode(text[min(starts):])
    return value
