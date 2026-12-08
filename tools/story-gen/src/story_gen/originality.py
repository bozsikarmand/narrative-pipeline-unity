"""Originality check: a story's most distinctive clauses searched on the web as exact phrases.

A language model rarely copies a known text word for word, but when it does, a clause of six or more uncommon words
in a row is how it shows. This module picks such clauses from a story, asks a search engine (the Brave Search API)
for each one in quotes, and reports a page whose title or snippet holds the same words in the same order. Search
engines treat quotes loosely, so a result that does not show the phrase itself is not counted.

A match is a warning for the author, not a failure of the run: a short clause can match by chance.
"""

from __future__ import annotations

import hashlib
import json
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from collections.abc import Iterable, Sequence
from dataclasses import dataclass
from pathlib import Path

from . import __version__
from .ink import _STOP, normalize
from .llm import Usage

BRAVE_URL = "https://api.search.brave.com/res/v1/web/search"
BRAVE_KEY_ENV = "BRAVE_API_KEY"
# A clause shorter than this matches too much by chance to say anything.
CLAUSE_MIN_WORDS = 6
# Where the demo's own stories are published: a match there is the story itself.
DEFAULT_IGNORE = ("armands.dev", "narrative-pipeline-unity")

# Ink lines that are not text: knots, diverts, logic, declarations, comments, tags, conditionals and gathers.
# A line that opens with "{" may be text that starts with a variable; a conditional's opening line ends with ":".
_NOT_TEXT = re.compile(r"^(=|->|~|VAR\b|CONST\b|LIST\b|INCLUDE\b|EXTERNAL\b|//|#|\})")
_GATHER = re.compile(r"^(?:-\s*)+(?!>)")
_CHOICE = re.compile(r"^[*+]+\s*(.*)$")
_CLAUSE_BREAK = re.compile(r"\{[^}]*\}|[.,;:!?…—–()\"“”]|\s-\s|\s'|'\s|‘|’(?=\s|$)")
_TAG = re.compile(r"\s#.*$")
_HTML = re.compile(r"<[^>]+>")


class SearchError(RuntimeError):
    pass


@dataclass
class Match:
    phrase: str
    url: str
    title: str


def ink_texts(ink: str) -> list[str]:
    """The text of every line and choice of an Ink story, without tags, diverts or logic."""
    texts = []
    for raw in ink.splitlines():
        line = raw.split("//")[0].strip() if "//" in raw and "://" not in raw else raw.strip()
        if not line:
            continue
        if m := _CHOICE.match(line):
            line = m.group(1)
            bracket = re.search(r"\[([^\]]*)\]", line)
            line = (bracket.group(1) if bracket else line.split("->")[0])
        elif _NOT_TEXT.match(line):
            continue
        else:
            line = _GATHER.sub("", line)  # a gather may carry text; "- else:" and "{ condition:" are logic
            if line.endswith(":"):
                continue
        line = _TAG.sub("", line.split("->")[0]).strip()
        line = re.sub(r"#\S+", "", line).strip()
        if line:
            texts.append(line)
    return texts


def clauses(text: str) -> list[str]:
    """Runs of words between punctuation and Ink variables, of at least CLAUSE_MIN_WORDS words."""
    found = []
    for part in _CLAUSE_BREAK.split(text):
        words = part.split()
        if len(words) >= CLAUSE_MIN_WORDS:
            found.append(" ".join(words))
    return found


def _score(clause: str) -> int:
    """Letters in the clause's content words: long, uncommon words make a phrase distinctive."""
    return sum(len(w) for w in normalize(clause).split() if w not in _STOP)


def distinctive(texts: Iterable[str], limit: int) -> list[str]:
    """The ``limit`` most distinctive clauses of a story, best first, each once."""
    seen: set[str] = set()
    candidates = []
    for text in texts:
        for clause in clauses(text):
            key = normalize(clause)
            if key not in seen:
                seen.add(key)
                candidates.append(clause)
    return sorted(candidates, key=_score, reverse=True)[:limit]


class BraveSearch:
    """Web search through the Brave Search API. Answers are cached on disk by query, so a repeated check is free."""

    def __init__(self, api_key: str, cache_dir: str | Path | None = None, timeout: float = 30.0,
                 interval: float = 1.1, retries: int = 3):
        self.api_key = api_key
        self.cache_dir = Path(cache_dir) / "brave" if cache_dir else None
        self.timeout = timeout
        self.interval = interval  # the free plan allows about one request a second
        self.retries = retries
        self.usage = Usage()
        self._last = 0.0

    def describe(self) -> str:
        return "Brave Search API"

    def search(self, query: str) -> list[dict]:
        cached = self.cache_dir / f"{hashlib.sha256(query.encode()).hexdigest()}.json" if self.cache_dir else None
        if cached and cached.exists():
            return json.loads(cached.read_text(encoding="utf-8"))["results"]
        results = self._get(query)
        if cached:
            cached.parent.mkdir(parents=True, exist_ok=True)
            cached.write_text(json.dumps({"query": query, "results": results}, ensure_ascii=False), encoding="utf-8")
        return results

    def _get(self, query: str) -> list[dict]:
        url = f"{BRAVE_URL}?{urllib.parse.urlencode({'q': query, 'count': 20})}"
        headers = {"Accept": "application/json", "X-Subscription-Token": self.api_key,
                   "User-Agent": f"story-gen/{__version__}"}
        for attempt in range(self.retries + 1):
            time.sleep(max(0.0, self._last + self.interval - time.monotonic()))
            self._last = time.monotonic()
            try:
                with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=self.timeout) as r:
                    data = json.load(r)
                self.usage.add(None, None)
                return [{k: item.get(k) for k in ("title", "url", "description", "extra_snippets")}
                        for item in (data.get("web") or {}).get("results", [])]
            except urllib.error.HTTPError as e:
                if attempt < self.retries and (e.code == 429 or e.code >= 500):
                    time.sleep(float(e.headers.get("retry-after") or 2 ** (attempt + 1)))
                    continue
                raise SearchError(f"HTTP {e.code} from the Brave Search API: {e.read()[:300]!r}") from e
            except (urllib.error.URLError, TimeoutError) as e:
                raise SearchError(f"cannot reach the Brave Search API: {getattr(e, 'reason', e)}") from e
        raise SearchError("unreachable")


def _shown(result: dict) -> str:
    parts = [result.get("title") or "", result.get("description") or "", *(result.get("extra_snippets") or [])]
    return normalize(_HTML.sub("", " ".join(parts)))


def check(phrases: Sequence[str], search, ignore: Sequence[str] = DEFAULT_IGNORE) -> list[Match]:
    """Pages that show one of ``phrases`` word for word, outside the ``ignore`` URLs."""
    matches = []
    for phrase in phrases:
        want = normalize(phrase)
        for result in search.search(f'"{phrase}"'):
            url = result.get("url") or ""
            if any(part in url for part in ignore):
                continue
            if want and f" {want} " in f" {_shown(result)} ":
                matches.append(Match(phrase, url, result.get("title") or ""))
                break
    return matches


def report(name: str, phrases: Sequence[str], matches: Sequence[Match]) -> None:
    print(f"{name}: {len(phrases)} distinctive clause(s) searched on the web, {len(matches)} found elsewhere")
    for m in matches:
        print(f'warning: found elsewhere: "{m.phrase}" in {m.url} ({_HTML.sub("", m.title)})', file=sys.stderr)
