"""A client for Claude through the official Anthropic SDK (``--llm anthropic``).

Same interface and disk cache as the OpenAI-compatible client, so every step works unchanged. The SDK is an optional
dependency (``uv run --extra anthropic ...``); the key comes from ``ANTHROPIC_API_KEY``. Current Claude models think
adaptively and take no temperature or seed, so those settings are not sent; ``--reasoning-effort`` maps to the API's
effort (``none`` becomes ``low``). A refusal falls back server-side to a model the API chooses; a refusal of the whole
chain is an error, never an answer.
"""

from __future__ import annotations

import hashlib
import json
from pathlib import Path

from .llm import LlmError, Usage

DEFAULT_MODEL = "claude-opus-5-5"
EFFORTS = ("low", "medium", "high", "xhigh", "max")
# Thinking counts towards the answer limit; the reviewer's 6000 (sized for Groq's free tier) would cut it short.
MIN_MAX_TOKENS = 16000


class AnthropicClient:
    def __init__(self, model: str = DEFAULT_MODEL, cache_dir: str | Path | None = None, timeout: float = 300.0,
                 reasoning_effort: str | None = None, max_tokens: int | None = None, sdk_client=None, **_ignored):
        self.model = model
        self.cache_dir = Path(cache_dir) if cache_dir else None
        effort = "low" if reasoning_effort == "none" else (reasoning_effort or "medium")
        if effort not in EFFORTS:
            raise ValueError(f"reasoning effort {reasoning_effort!r}: use one of none, {', '.join(EFFORTS)}")
        self.effort = effort
        self.max_tokens = max(max_tokens or 0, MIN_MAX_TOKENS)
        self.timeout = timeout
        self._sdk = sdk_client
        self.served: set[str] = set()  # models that answered, fallbacks included, for the provenance header
        self.usage = Usage()

    def _client(self):
        if self._sdk is None:
            try:
                import anthropic
            except ImportError as e:
                raise LlmError("the anthropic package is missing; run with: uv run --extra anthropic story-gen ...") from e
            try:
                self._sdk = anthropic.Anthropic(timeout=self.timeout)
            except anthropic.AnthropicError as e:
                raise LlmError(f"no Anthropic credentials: set ANTHROPIC_API_KEY ({e})") from e
        return self._sdk

    def _cache_path(self, messages: list[dict[str, str]]) -> Path | None:
        if not self.cache_dir:
            return None
        key = ["anthropic", self.model, messages, self.effort, self.max_tokens]
        return self.cache_dir / f"{hashlib.sha256(json.dumps(key, ensure_ascii=False).encode()).hexdigest()}.json"

    def complete(self, messages: list[dict[str, str]]) -> str:
        cached = self._cache_path(messages)
        if cached and cached.exists():
            data = json.loads(cached.read_text(encoding="utf-8"))
            self.served.add(data.get("model", self.model))
            return data["content"]
        content, served = self._post(messages)
        self.served.add(served)
        if cached:
            cached.parent.mkdir(parents=True, exist_ok=True)
            cached.write_text(json.dumps({"model": served, "content": content}, ensure_ascii=False), encoding="utf-8")
        return content

    def _post(self, messages: list[dict[str, str]]) -> tuple[str, str]:
        system = "\n\n".join(m["content"] for m in messages if m["role"] == "system")
        turns = [{"role": m["role"], "content": m["content"]} for m in messages if m["role"] != "system"]
        try:
            response = self._client().beta.messages.create(
                model=self.model,
                max_tokens=self.max_tokens,
                system=system,
                messages=turns,
                output_config={"effort": self.effort},
                betas=["server-side-fallback-2026-07-01"],
                fallbacks="default",
            )
        except Exception as e:
            raise _as_llm_error(e) from e
        if response.stop_reason == "refusal":
            category = getattr(response.stop_details, "category", None) if response.stop_details else None
            raise LlmError(f"{response.model} declined the request (category: {category})")
        if response.stop_reason == "max_tokens":
            raise LlmError(f"{response.model} hit the answer limit of {self.max_tokens} tokens")
        usage = getattr(response, "usage", None)
        self.usage.add(getattr(usage, "input_tokens", 0), getattr(usage, "output_tokens", 0))
        text = "".join(b.text for b in response.content if b.type == "text")
        if not text:
            raise LlmError(f"empty answer from {response.model} (stop reason: {response.stop_reason})")
        return text, response.model

    def describe(self) -> str:
        served = sorted(self.served - {self.model})
        return self.model + (f" (refusals answered by {', '.join(served)})" if served else "")


def _as_llm_error(e: Exception) -> Exception:
    """The SDK's typed errors as LlmError; anything else (a bug) unchanged."""
    if isinstance(e, TypeError) and "authentication" in str(e):  # the SDK found no credentials
        return LlmError("no Anthropic credentials: set ANTHROPIC_API_KEY (or sign in with: ant auth login)")
    try:
        import anthropic
    except ImportError:
        return e
    if isinstance(e, anthropic.RateLimitError):
        return LlmError(f"Anthropic rate limit, still after the SDK's retries: {e.message}")
    if isinstance(e, anthropic.APIStatusError):
        return LlmError(f"Anthropic API error {e.status_code}: {e.message}")
    if isinstance(e, anthropic.APIConnectionError):
        return LlmError(f"cannot reach the Anthropic API: {e}")
    return e
