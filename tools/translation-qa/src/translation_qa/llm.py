"""A minimal client for OpenAI-compatible chat endpoints (Ollama, Groq, LM Studio, ...).

Responses are cached on disk by a hash of the model and the messages, so a repeated run
(an evaluation, a CI replay) gives the same answers and costs nothing.
"""

from __future__ import annotations

import hashlib
import json
import os
import re
import time
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any, Protocol

PRESETS = {
    "ollama": {"base_url": "http://localhost:11434/v1", "key_env": ""},
    "groq": {"base_url": "https://api.groq.com/openai/v1", "key_env": "GROQ_API_KEY"},
}


class ChatClient(Protocol):
    def complete(self, messages: list[dict[str, str]]) -> str: ...


class LlmError(RuntimeError):
    pass


class OpenAICompatibleClient:
    def __init__(self, base_url: str, model: str, api_key: str = "", cache_dir: str | Path | None = None,
                 timeout: float = 120.0, retries: int = 3):
        self.base_url = base_url.rstrip("/")
        self.model = model
        self.api_key = api_key
        self.cache_dir = Path(cache_dir) if cache_dir else None
        self.timeout = timeout
        self.retries = retries

    @classmethod
    def from_preset(cls, preset: str, model: str, cache_dir: str | Path | None = None) -> "OpenAICompatibleClient":
        if preset not in PRESETS:
            raise ValueError(f"unknown preset {preset!r}; use one of {sorted(PRESETS)} or --base-url")
        p = PRESETS[preset]
        key = os.environ.get(p["key_env"], "") if p["key_env"] else ""
        if p["key_env"] and not key:
            raise LlmError(f"{p['key_env']} is not set")
        return cls(p["base_url"], model, key, cache_dir)

    def _cache_path(self, messages: list[dict[str, str]]) -> Path | None:
        if not self.cache_dir:
            return None
        digest = hashlib.sha256(json.dumps([self.model, messages], ensure_ascii=False).encode()).hexdigest()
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
        body = json.dumps({"model": self.model, "messages": messages, "temperature": 0}).encode()
        headers = {"Content-Type": "application/json"}
        if self.api_key:
            headers["Authorization"] = f"Bearer {self.api_key}"
        request = urllib.request.Request(f"{self.base_url}/chat/completions", body, headers)
        for attempt in range(self.retries + 1):
            try:
                with urllib.request.urlopen(request, timeout=self.timeout) as response:
                    data = json.load(response)
                return data["choices"][0]["message"]["content"]
            except urllib.error.HTTPError as e:
                # 429: rate limited (free tiers); 5xx: transient. Anything else is a real error.
                if attempt < self.retries and (e.code == 429 or e.code >= 500):
                    time.sleep(float(e.headers.get("retry-after") or 2 ** (attempt + 1)))
                    continue
                raise LlmError(f"HTTP {e.code} from {self.base_url}: {e.read()[:300]!r}") from e
            except urllib.error.URLError as e:
                raise LlmError(f"cannot reach {self.base_url}: {e.reason}") from e
        raise LlmError("unreachable")


def extract_json(text: str) -> Any:
    """Parses the first JSON array or object in a model reply (ignores ``<think>`` blocks and code fences)."""
    text = re.sub(r"<think>.*?</think>", "", text, flags=re.S)
    fence = re.search(r"```(?:json)?\s*(.*?)```", text, re.S)
    if fence:
        text = fence.group(1)
    starts = [i for i in (text.find("["), text.find("{")) if i >= 0]
    if not starts:
        raise ValueError(f"no JSON in model reply: {text[:200]!r}")
    value, _ = json.JSONDecoder().raw_decode(text[min(starts):])
    return value
