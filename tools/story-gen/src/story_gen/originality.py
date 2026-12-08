"""Originality checks: is a story, or part of it, taken from a known text?

Three checks, from the word to the plot:
- exact: a language model rarely copies a known text word for word, but when it does, a clause of six or more
  uncommon words in a row is how it shows. The most distinctive clauses are searched in quotes (Brave Search API),
  and a page counts when its title or snippet holds the same words in the same order. Search engines treat quotes
  loosely, so a result that does not show the phrase itself is not counted.
- similar: a lightly reworded sentence keeps most of its content words and about its length. The same clauses'
  content words are searched without quotes, and a sentence of a result's snippets counts when the content words
  (stemmed) the two share are most of the longer one's.
- plot: a story can follow a known work without sharing a sentence with it. A language model reads the whole story
  and names a published work it closely resembles in specific details, if any. The model can be wrong.

Every finding is a warning for the author, not a failure of the run: a clause can match by chance.
"""

from __future__ import annotations

import hashlib
import html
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
from .ink import _STOP, normalize, stems
from .llm import ChatClient, Usage, extract_json

BRAVE_URL = "https://api.search.brave.com/res/v1/web/search"
BRAVE_KEY_ENV = "BRAVE_API_KEY"
# A clause shorter than this matches too much by chance to say anything.
CLAUSE_MIN_WORDS = 6
# A snippet sentence is similar when the content words (stemmed) it shares with the clause are this share of the
# longer of the two: a sentence that holds the clause's words among many others is not a rewording of it.
SIMILARITY = 0.7
# Fewer content words than this say too little to call two sentences similar ("Water starts to drip through your
# ceiling" has four, and so has many a page about leaks).
_SIMILAR_MIN_STEMS = 5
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
_SENTENCE = re.compile(r"(?<=[.!?…;])\s+|\s+[-–—|]\s+")


class SearchError(RuntimeError):
    pass


@dataclass
class Match:
    phrase: str
    url: str
    title: str


@dataclass
class Similar:
    phrase: str
    sentence: str
    url: str
    share: float


@dataclass
class Resemblance:
    work: str
    creator: str
    how: str
    closeness: str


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


def _parts(result: dict) -> list[str]:
    parts = [result.get("title") or "", result.get("description") or "", *(result.get("extra_snippets") or [])]
    return [html.unescape(_HTML.sub("", p)) for p in parts]


def _shown(result: dict) -> str:
    return normalize(" ".join(_parts(result)))


def _ignored(url: str, ignore: Sequence[str]) -> bool:
    return any(part in url for part in ignore)


def check(phrases: Sequence[str], search, ignore: Sequence[str] = DEFAULT_IGNORE) -> list[Match]:
    """Pages that show one of ``phrases`` word for word, outside the ``ignore`` URLs."""
    matches = []
    for phrase in phrases:
        want = normalize(phrase)
        for result in search.search(f'"{phrase}"'):
            url = result.get("url") or ""
            if _ignored(url, ignore):
                continue
            if want and f" {want} " in f" {_shown(result)} ":
                matches.append(Match(phrase, url, result.get("title") or ""))
                break
    return matches


def similar(phrases: Sequence[str], search, ignore: Sequence[str] = DEFAULT_IGNORE,
            threshold: float = SIMILARITY) -> list[Similar]:
    """For each phrase, the snippet sentence most like it, when the content words they share are at least
    ``threshold`` of the longer one's. The search query is the phrase's content words without quotes."""
    found = []
    for phrase in phrases:
        want = stems(phrase)
        if len(want) < _SIMILAR_MIN_STEMS:
            continue
        query = " ".join(dict.fromkeys(w for w in normalize(phrase).split() if w not in _STOP))
        best = None
        for result in search.search(query):
            url = result.get("url") or ""
            if _ignored(url, ignore):
                continue
            for part in _parts(result):
                for sentence in _SENTENCE.split(part):
                    have = stems(sentence)
                    if len(have) < _SIMILAR_MIN_STEMS:
                        continue
                    share = len(want & have) / max(len(want), len(have))
                    if share >= threshold and (best is None or share > best.share):
                        best = Similar(phrase, sentence.strip(), url, share)
        if best:
            found.append(best)
    return found


def plot_prompt(texts: Sequence[str]) -> str:
    story = "\n".join(texts)
    return f"""Below is the text of a short interactive story: its lines and choices in the order of the source, so \
branches follow each other.

Does it closely follow a specific published work (a story, novel, film, play, game, folk tale or urban legend) in its \
plot, its premise or a particular scene? Conventions that many works share (a haunted house, a stranded boat, a \
mysterious phone call, a twist ending) do not count: name a work only when the story resembles it in specific details, \
and say which.

Answer only with JSON:
{{"resembles": [{{"work": "title", "creator": "author or studio, or unknown", \
"how": "one sentence: the specific details both share", "closeness": "plot" or "premise" or "scene"}}]}}
An empty list when no specific work comes to mind.

The story:
{story}
"""


def plot_resemblances(texts: Sequence[str], client: ChatClient) -> list[Resemblance]:
    """Published works a model says the story closely resembles. Raises ValueError on an answer it cannot read."""
    data = extract_json(client.complete([{"role": "user", "content": plot_prompt(texts)}]))
    items = data.get("resembles") if isinstance(data, dict) else None
    if not isinstance(items, list):
        raise ValueError("the answer has no list of works")  # noqa: TRY004 (an unreadable answer, as in review)
    found = []
    for item in items[:5]:
        if isinstance(item, dict) and isinstance(item.get("work"), str) and isinstance(item.get("how"), str):
            closeness = item.get("closeness") if item.get("closeness") in ("plot", "premise", "scene") else "unspecified"
            found.append(Resemblance(item["work"].strip(), str(item.get("creator") or "unknown").strip(),
                                     item["how"].strip(), closeness))
    return found


def report(name: str, phrases: Sequence[str], matches: Sequence[Match], similars: Sequence[Similar] = (),
           plot: Sequence[Resemblance] | None = None) -> None:
    print(f"{name}: {len(phrases)} distinctive clause(s) searched on the web, {len(matches)} found elsewhere, "
          f"{len(similars)} similar" + ("" if plot is None else f"; plot: {len(plot)} resemblance(s) named"))
    for m in matches:
        print(f'warning: found elsewhere: "{m.phrase}" in {m.url} ({_HTML.sub("", m.title)})', file=sys.stderr)
    for s in similars:
        print(f'warning: similar elsewhere ({s.share:.0%} of its words): "{s.phrase}" ~ "{s.sentence}" in {s.url}',
              file=sys.stderr)
    for r in plot or ():
        print(f"warning: the plot may follow {r.work} ({r.creator}), {r.closeness}: {r.how}", file=sys.stderr)
