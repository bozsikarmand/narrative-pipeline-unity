"""Measures the checks against a golden set of labelled translations.

A golden set is JSON Lines, one translation per line. ``labels`` lists the problems that were put
in on purpose; an empty list marks a correct translation (it measures false alarms).

    {"id": "call_003#tv", "source": "...", "translation": "...", "speaker": "caller",
     "scene": "call", "labels": ["address"]}

Optional fields: ``type`` ("choice"), ``max_length``.
"""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path

from . import findings as f
from .checks import run_deterministic
from .config import QaConfig
from .llm import ChatClient
from .model_checks import run_model
from .po import PoEntry


@dataclass
class GoldenItem:
    entry: PoEntry
    labels: frozenset[str]


def load_golden(path: str | Path) -> list[GoldenItem]:
    items = []
    for n, line in enumerate(Path(path).read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip():
            continue
        r = json.loads(line)
        unknown = set(r.get("labels", [])) - set(f.ALL)
        if unknown:
            raise ValueError(f"{path}:{n}: unknown label(s) {sorted(unknown)}")
        entry = PoEntry(key=r["id"], source=r["source"], translation=r["translation"],
                        speaker=r.get("speaker", ""), scene=r.get("scene", ""),
                        is_choice=r.get("type") == "choice", max_length=int(r.get("max_length", 0)))
        items.append(GoldenItem(entry, frozenset(r.get("labels", []))))
    ids = [i.entry.key for i in items]
    if len(ids) != len(set(ids)):
        raise ValueError(f"{path}: ids must be unique")
    return items


def _rounds(entries: list[PoEntry]) -> list[list[PoEntry]]:
    """Splits the set so that no request holds two variants of the same source line.

    A golden set has a correct line and its broken variants side by side; in one batch a model compares them
    with each other instead of with the source. Round n holds the n-th variant of every source line.
    """
    rounds: list[list[PoEntry]] = []
    seen: dict[str, int] = {}
    for e in entries:
        n = seen.get(e.source, 0)
        seen[e.source] = n + 1
        if n == len(rounds):
            rounds.append([])
        rounds[n].append(e)
    return rounds


def evaluate(items: list[GoldenItem], config: QaConfig, client: ChatClient | None = None) -> dict:
    entries = sorted((i.entry for i in items), key=lambda e: e.scene)  # model checks batch by scene
    found = run_deterministic(entries, config)
    categories = list(f.DETERMINISTIC)
    if client is not None:
        for round_ in _rounds(entries):
            found += run_model(round_, config, client)
        categories += f.MODEL
    predicted: dict[str, set[str]] = {}
    messages: dict[tuple[str, str], str] = {}
    for x in found:
        predicted.setdefault(x.key, set()).add(x.category)
        messages.setdefault((x.key, x.category), x.message)

    metrics = {}
    for c in categories:
        tp = sum(c in i.labels and c in predicted.get(i.entry.key, ()) for i in items)
        fp = sum(c not in i.labels and c in predicted.get(i.entry.key, ()) for i in items)
        fn = sum(c in i.labels and c not in predicted.get(i.entry.key, ()) for i in items)
        metrics[c] = {
            "labelled": tp + fn, "tp": tp, "fp": fp, "fn": fn,
            "precision": round(tp / (tp + fp), 3) if tp + fp else None,
            "recall": round(tp / (tp + fn), 3) if tp + fn else None,
        }
    mistakes = []  # per line, so a weak category can be traced to the model or to the set
    for i in items:
        got = predicted.get(i.entry.key, set())
        for c in categories:
            if (c in got) != (c in i.labels):
                mistakes.append({"id": i.entry.key, "category": c,
                                 "kind": "missed" if c in i.labels else "false_alarm",
                                 "translation": i.entry.translation,
                                 "message": messages.get((i.entry.key, c), "")})
    clean = [i for i in items if not i.labels]
    return {
        "items": len(items),
        "clean_items": len(clean),
        "clean_items_flagged": sum(bool(predicted.get(i.entry.key, set()) & set(categories)) for i in clean),
        "skipped_categories": [c for c in f.ALL if c not in categories],
        "categories": metrics,
        "mistakes": mistakes,
    }


def _pct(value: float | None) -> str:
    return "–" if value is None else f"{value:.0%}"


def eval_markdown(result: dict, model: str = "") -> str:
    lines = [
        f"Golden set: {result['items']} translations, {result['clean_items']} of them correct "
        f"({result['clean_items_flagged']} falsely flagged)." + (f" Model: `{model}`." if model else ""),
        "",
        "| Category | Labelled | Found | False alarms | Missed | Precision | Recall |",
        "|---|---|---|---|---|---|---|",
    ]
    for c, m in result["categories"].items():
        lines.append(f"| {c} | {m['labelled']} | {m['tp']} | {m['fp']} | {m['fn']} | "
                     f"{_pct(m['precision'])} | {_pct(m['recall'])} |")
    if result["skipped_categories"]:
        lines += ["", "Not measured (needs a model): " + ", ".join(result["skipped_categories"]) + "."]
    return "\n".join(lines) + "\n"
