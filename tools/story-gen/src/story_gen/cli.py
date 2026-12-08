"""story-gen command line."""

from __future__ import annotations

import argparse
import json
import os
import sys
import time
from pathlib import Path

from .brief import BriefError, load_brief
from .compile import compile_ink, find_inklecate
from .generate import GenerationError, generate, make_bible, make_outline
from .llm import FallbackClient, LlmError, OpenAICompatibleClient, usage_of
from .originality import (
    BRAVE_KEY_ENV,
    DEFAULT_IGNORE,
    SIMILARITY,
    BraveSearch,
    SearchError,
    check,
    distinctive,
    ink_texts,
    plot_resemblances,
    report,
    similar,
)
from .outline import parse_outline


def _one_client(llm: str, model: str, args, options: dict):
    cache = None if args.no_cache else args.cache
    if llm == "anthropic":
        from .anthropic_client import AnthropicClient
        return AnthropicClient(model, cache, **options)
    if args.base_url and llm == args.llm:
        import os
        return OpenAICompatibleClient(args.base_url, model, os.environ.get(args.api_key_env, ""), cache, **options)
    return OpenAICompatibleClient.from_preset(llm, model, cache, **options)


def _client(args, reasoning_effort: str | None = None, max_tokens: int | None = None):
    options = {"timeout": args.timeout, "temperature": args.temperature, "seed": args.seed,
               "reasoning_effort": reasoning_effort or args.reasoning_effort, "max_tokens": max_tokens}
    client = _one_client(args.llm, args.model, args, options)
    if not args.fallback_llm:
        return client
    from .anthropic_client import DEFAULT_MODEL
    model = args.fallback_model or (DEFAULT_MODEL if args.fallback_llm == "anthropic" else args.model)
    return FallbackClient(client, _one_client(args.fallback_llm, model, args, options), args.model, model)


def _report_usage(started: float, clients: list, model: str) -> None:
    """Time and tokens of the run, for measuring what a story costs (cached answers count as free)."""
    seconds = time.monotonic() - started
    print(f"story-gen: {int(seconds // 60)} min {int(seconds % 60)} s", file=sys.stderr)
    for role, client in clients:
        for name, usage in usage_of(client, model) if client is not None else []:
            if usage.requests:
                print(f"story-gen: {role}{name}: {usage}", file=sys.stderr)


def _originality(ink: str, name: str, args, web: bool, client=None) -> int:
    """The originality checks: on the web (exact and similar clauses) and, with a model client, the plot.

    Returns the number of findings; each is printed as a warning."""
    texts = ink_texts(ink)
    phrases, matches, similars, plot = [], [], [], None
    if web:
        key = os.environ.get(BRAVE_KEY_ENV, "")
        if not key:
            raise SearchError(f"{BRAVE_KEY_ENV} is not set")
        search = BraveSearch(key, None if args.no_cache else args.cache)
        ignore = [*DEFAULT_IGNORE, *(args.ignore or [])]
        phrases = distinctive(texts, args.originality_max)
        matches = check(phrases, search, ignore)
        exact = {m.phrase for m in matches}
        similars = similar([p for p in phrases if p not in exact], search, ignore, args.similarity)
        if search.usage.requests:
            print(f"story-gen: {search.describe()}: {search.usage.requests} request(s)", file=sys.stderr)
    if client is not None:
        try:
            plot = plot_resemblances(texts, client)
        except ValueError as e:
            print(f"warning: plot check: unreadable answer ({e})", file=sys.stderr)
    report(name, phrases, matches, similars, plot)
    return len(matches) + len(similars) + len(plot or [])


def main(argv: list[str] | None = None) -> int:
    p = argparse.ArgumentParser(prog="story-gen", description="Generate an Ink story from a brief.")
    sub = p.add_subparsers(dest="command", required=True)
    for name, help_text in (("outline", ("plan the scene graph only, as JSON (with the story bible when the "
                                         "brief has a secret)")),
                            ("write", "write the whole story as Ink"),
                            ("originality", ("check a story for text or a plot taken from elsewhere: its distinctive "
                                            f"clauses on the web (Brave Search API, key in ${BRAVE_KEY_ENV}) and, "
                                            "with --model, its plot; exit code 1 on a finding"))):
        s = sub.add_parser(name, help=help_text)
        if name == "originality":
            s.add_argument("ink", help="Ink file")
        else:
            s.add_argument("brief", help="brief file (TOML)")
            s.add_argument("-o", "--out", required=True, help="output file")
        s.add_argument("--llm", default="ollama",
                       help="server preset: ollama, groq or anthropic (Claude; needs --extra anthropic and "
                            "ANTHROPIC_API_KEY) (default: ollama)")
        s.add_argument("--fallback-llm", help="preset to continue with when the first one reports a limit "
                                              "(e.g. Groq's daily limit), e.g. anthropic")
        s.add_argument("--fallback-model", help="model for --fallback-llm (default for anthropic: claude-opus-5-5)")
        s.add_argument("--base-url", help="any OpenAI-compatible server instead of a preset")
        s.add_argument("--api-key-env", default="OPENAI_API_KEY", help="environment variable with the key for --base-url")
        s.add_argument("--model", required=name != "originality",
                       help="model for the plot check; without it only the web is searched" if name == "originality"
                       else None)
        s.add_argument("--temperature", type=float, default=0.7)
        s.add_argument("--seed", type=int, default=1)
        s.add_argument("--reasoning-effort", help="e.g. none, to turn thinking off on reasoning models")
        s.add_argument("--timeout", type=float, default=300.0, help="seconds per request (default 300)")
        s.add_argument("--rounds", type=int, default=3, help="attempts per step, including repairs (default 3)")
        s.add_argument("--cache", default=str(Path.home() / ".cache" / "story-gen"))
        s.add_argument("--no-cache", action="store_true")
    sub.choices["write"].add_argument("--inklecate",
                                      help="inklecate binary for the compile check (default: $INKLECATE or the PATH)")
    c = sub.add_parser("compile", help="compile an .ink file with inklecate and report its errors")
    c.add_argument("ink", help="Ink file")
    c.add_argument("-o", "--out", help="also write the compiled JSON here")
    c.add_argument("--inklecate", help="inklecate binary (default: $INKLECATE or the PATH)")
    sub.choices["write"].add_argument("--outline", help="use this outline (JSON) instead of planning a new one")
    sub.choices["write"].add_argument("--no-review", action="store_true",
                                      help="skip the reviewer call that checks speakers and repeated events")
    sub.choices["write"].add_argument("--knot-prefix", default="",
                                      help="put this in front of every knot name (e.g. ferry), so line keys cannot "
                                           "collide with another story's")
    sub.choices["write"].add_argument("--review-reasoning-effort",
                                      help="reasoning effort for the reviewer call (default: --reasoning-effort)")
    # 6000 leaves room to reason and answer, yet with the prompt stays under Groq's free-tier limit of 8000 tokens per
    # minute, which counts the requested limit too (a larger one is refused with HTTP 413).
    sub.choices["write"].add_argument("--review-max-tokens", type=int, default=6000,
                                      help="answer limit for the reviewer call, reasoning included (default 6000)")
    o = sub.choices["originality"]
    o.add_argument("--no-search", action="store_true", help="skip the web search (only the plot check, with --model)")
    for s in (o, sub.choices["write"]):
        s.add_argument("--originality-max", type=int, default=15,
                       help="clauses to search, the most distinctive first (default 15)")
        s.add_argument("--similarity", type=float, default=SIMILARITY,
                       help=f"share of a clause's content words that makes a sentence similar (default {SIMILARITY})")
        s.add_argument("--ignore", action="append", metavar="TEXT",
                       help=f"skip result URLs containing TEXT (repeatable; always skipped: {', '.join(DEFAULT_IGNORE)})")
    sub.choices["write"].add_argument("--originality-search", choices=["brave"],
                                      help="after writing, search the story's distinctive clauses on the web, word for "
                                           "word and reworded; a finding is a warning")
    sub.choices["write"].add_argument("--plot-check", action="store_true",
                                      help="after writing, ask the reviewer model whether the plot follows a known "
                                           "work; a finding is a warning")
    args = p.parse_args(argv)
    if args.command == "compile":
        return _compile_file(args)
    if args.command == "originality":
        started = time.monotonic()
        try:
            path = Path(args.ink)
            ink = path.read_text(encoding="utf-8")
            client = _client(args) if args.model else None
            found = _originality(ink, path.name, args, web=not args.no_search, client=client)
            if client is not None:
                _report_usage(started, [("plot check ", client)], args.model)
            return 1 if found else 0
        except (OSError, ValueError) as e:
            print(f"story-gen: {e}", file=sys.stderr)
            return 2
        except (SearchError, LlmError) as e:
            print(f"story-gen: {e}", file=sys.stderr)
            return 1

    started = time.monotonic()
    try:
        brief = load_brief(args.brief)
        client = _client(args)
        out = Path(args.out)
        if args.command == "outline":
            bible, note = None, ""
            if brief.secret:
                bible, bible_rounds = make_bible(brief, client, args.rounds)
                note = f"; story bible accepted in round {bible_rounds}"
            outline, rounds = make_outline(brief, client, args.rounds, bible)
            out.write_text(json.dumps(outline.to_json(), ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
            print(f"{out}: {len(outline.scenes)} scenes, outline accepted in round {rounds}{note}")
            _report_usage(started, [("", client)], args.model)
            return 0
        outline = parse_outline(json.loads(Path(args.outline).read_text(encoding="utf-8"))) if args.outline else None
        review_client, reviewer = None, "the same model"
        if not args.no_review:
            review_client = _client(args, args.review_reasoning_effort, args.review_max_tokens)
            if args.review_reasoning_effort and args.review_reasoning_effort != args.reasoning_effort:
                reviewer = f"the same model at reasoning effort {args.review_reasoning_effort}"
        run = generate(brief, client, args.model, args.rounds, outline, review=not args.no_review,
                       review_client=review_client, reviewer=reviewer, knot_prefix=args.knot_prefix)
        out.write_text(run.ink, encoding="utf-8")
        lines = sum(len(v) for v in run.lines.values())
        repaired = {k: v for k, v in run.rounds.items() if v > 1}
        print(f"{out}: {len(run.outline.scenes)} scenes, {lines} lines"
              + (f"; repaired: {', '.join(f'{k} ({v} rounds)' for k, v in repaired.items())}" if repaired else ""))
        for problems in run.warnings.values():
            for p in problems:
                print(f"warning: {p}", file=sys.stderr)
        _report_usage(started, [("writer ", client), ("reviewer ", review_client)], args.model)
        if args.originality_search or args.plot_check:
            _originality(run.ink, out.name, args, web=bool(args.originality_search),
                         client=(review_client or client) if args.plot_check else None)
        return _compile_check(run.ink, out.name, args.inklecate)
    except (BriefError, OSError, ValueError) as e:
        print(f"story-gen: {e}", file=sys.stderr)
        return 2
    except (GenerationError, LlmError, SearchError) as e:
        print(f"story-gen: {e}", file=sys.stderr)
        return 1


def _report(result, label: str) -> int:
    for w in result.warnings:
        print(f"{label}: inklecate warning: {w}", file=sys.stderr)
    for e in result.errors:
        print(f"{label}: inklecate error: {e}", file=sys.stderr)
    return 0 if result.ok else 1


def _compile_check(ink: str, name: str, explicit: str | None) -> int:
    """Compiles the written story; a story Ink rejects fails the run (the file is kept for inspection)."""
    inklecate = find_inklecate(explicit)
    if inklecate is None:
        print(f"{name}: not compiled: inklecate not found (--inklecate, $INKLECATE or the PATH)", file=sys.stderr)
        return 0
    result = compile_ink(ink, inklecate, name)
    if result.ok:
        print(f"{name}: compiled with inklecate")
    return _report(result, name)


def _compile_file(args) -> int:
    inklecate = find_inklecate(args.inklecate)
    if inklecate is None:
        print("story-gen: inklecate not found (--inklecate, $INKLECATE or the PATH)", file=sys.stderr)
        return 2
    path = Path(args.ink)
    try:
        result = compile_ink(path.read_text(encoding="utf-8"), inklecate, path.name)
    except OSError as e:
        print(f"story-gen: {e}", file=sys.stderr)
        return 2
    if result.ok:
        if args.out:
            Path(args.out).write_text(result.json, encoding="utf-8")
        print(f"{path}: compiled with inklecate" + (f" to {args.out}" if args.out else ""))
    return _report(result, str(path))


if __name__ == "__main__":
    sys.exit(main())
