"""Command line: ``translation-qa check`` and ``translation-qa eval``."""

from __future__ import annotations

import argparse
import json
import os
import sys
from pathlib import Path

from . import findings as f
from .checks import run_deterministic
from .config import load_config
from .evaluate import eval_markdown, evaluate, load_golden
from .llm import LlmError, OpenAICompatibleClient
from .model_checks import run_model
from .po import read_po
from .report import build_report, to_markdown

DEFAULT_CACHE = Path(os.environ.get("XDG_CACHE_HOME", Path.home() / ".cache")) / "translation-qa"


def _add_common(p: argparse.ArgumentParser) -> None:
    p.add_argument("--config", help="per-language TOML: glossary, names, register")
    p.add_argument("--llm", default="none",
                   help="none (default), ollama, groq, or 'openai' with --base-url for any compatible server")
    p.add_argument("--model", help="model name (required with --llm)")
    p.add_argument("--base-url", help="OpenAI-compatible endpoint, e.g. http://localhost:1234/v1")
    p.add_argument("--api-key-env", default="", help="environment variable holding the API key (with --base-url)")
    p.add_argument("--timeout", type=float, default=300.0, help="seconds to wait for one answer (default 300)")
    p.add_argument("--reasoning-effort", choices=("none", "low", "medium", "high"),
                   help="for reasoning models; 'none' turns thinking off (faster)")
    p.add_argument("--cache", default=str(DEFAULT_CACHE), help=f"response cache directory (default {DEFAULT_CACHE})")
    p.add_argument("--json", dest="json_out", help="write the result as JSON")
    p.add_argument("--markdown", help="write the result as Markdown")


def _client(args) -> OpenAICompatibleClient | None:
    if args.llm == "none":
        return None
    if not args.model:
        raise SystemExit("--model is required with --llm")
    if args.llm == "openai":
        if not args.base_url:
            raise SystemExit("--base-url is required with --llm openai")
        key = os.environ.get(args.api_key_env, "") if args.api_key_env else ""
        return OpenAICompatibleClient(args.base_url, args.model, key, args.cache,
                                      timeout=args.timeout, reasoning_effort=args.reasoning_effort)
    return OpenAICompatibleClient.from_preset(args.llm, args.model, args.cache,
                                              timeout=args.timeout, reasoning_effort=args.reasoning_effort)


def _write(path: str | None, text: str) -> None:
    if path:
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        Path(path).write_text(text, encoding="utf-8")


def cmd_check(args) -> int:
    catalog = read_po(args.po)
    config = load_config(args.config)
    client = _client(args)
    found = run_deterministic(catalog.entries, config)
    if client:
        found += run_model(catalog.entries, config, client)
    report = build_report(catalog, found, args.model if client else "")
    _write(args.json_out, json.dumps(report, ensure_ascii=False, indent=2) + "\n")
    _write(args.markdown, to_markdown(report))
    s = report["summary"]
    print(f"{catalog.path}: {s['translated']}/{s['entries']} translated, "
          f"{s['errors']} error(s), {s['warnings']} warning(s)")
    for x in found:
        print(f"  {x.severity}: {x.key} [{x.category}] {x.message}")
    if args.fail_on == "never":
        return 0
    failing = s["errors"] + (s["warnings"] if args.fail_on == f.WARNING else 0)
    return 1 if failing else 0


def cmd_eval(args) -> int:
    items = load_golden(args.golden)
    client = _client(args)
    result = evaluate(items, load_config(args.config), client)
    md = eval_markdown(result, args.model if client else "")
    _write(args.json_out, json.dumps(result, indent=2) + "\n")
    _write(args.markdown, md)
    print(md, end="")
    return 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="translation-qa", description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    check = sub.add_parser("check", help="check a translated PO file")
    check.add_argument("po")
    check.add_argument("--fail-on", choices=("error", "warning", "never"), default="error")
    _add_common(check)
    check.set_defaults(run=cmd_check)
    ev = sub.add_parser("eval", help="measure the checks against a labelled golden set (JSONL)")
    ev.add_argument("golden")
    _add_common(ev)
    ev.set_defaults(run=cmd_eval)
    args = parser.parse_args(argv)
    try:
        return args.run(args)
    except (LlmError, ValueError, OSError) as e:
        print(f"translation-qa: {e}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
