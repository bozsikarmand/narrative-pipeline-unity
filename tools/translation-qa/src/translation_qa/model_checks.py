"""Model-assisted checks. The model only classifies or flags; it never rewrites a translation.

- Address (tegezés/magázás): the model labels each line's form of address; a rule then compares
  it with the configured register, or, without one, with the speaker's usual form in the catalog.
- Meaning: the model reviews source/translation pairs scene by scene and reports omissions,
  additions, mistranslations and tone shifts, with a short explanation.
"""

from __future__ import annotations

import json
from collections import Counter, defaultdict
from collections.abc import Iterable, Iterator

from . import findings as f
from .config import QaConfig
from .llm import ChatClient, extract_json
from .po import PoEntry

BATCH = 12

ADDRESS_SYSTEM = """You label Hungarian dialogue lines by how the speaker addresses the listener (the person spoken to).
Labels:
- "informal": tegezés. Second person singular: te, téged, neked, veled, nálad; verbs such as "vagy", "hallod",
  "jössz", "várj", "gyere"; possessives such as "a lakásod".
- "formal": magázás. The listener is addressed with ön, önt, önnek, maga, magát, magának, or with a polite
  third person verb whose subject is the listener ("Ön is jön?", "Hallja?", "Jöjjön!", "a lakása" said to the listener).
- "none": the line does not address the listener. Third person verbs about someone or something else are "none"
  ("A vonat 9-kor indul.", "Vera két jegyet vett."), and so is narration.
Judge only the Hungarian text. When unsure, answer "none".
Reply with a JSON array only, one item per line: [{"id": <number>, "address": "informal" | "formal" | "none"}]."""

MEANING_SYSTEM = """You review a Hungarian translation of an English interactive story, scene by scene.
Report only real problems, in these categories:
- "omission": meaning in the English source is missing from the Hungarian.
- "addition": the Hungarian adds meaning that is not in the source.
- "mistranslation": the Hungarian says something different from the source.
- "tone": the register or emotional tone clearly differs (e.g. eerie becomes comic, gentle becomes rude).
Do not report style preferences, word order, idiomatic rewording, or valid alternative translations.
Placeholders in braces such as {caller_name} are filled in at runtime; ignore them.
Reply with a JSON array only, [] if there are no problems:
[{"id": <number>, "category": "omission" | "addition" | "mistranslation" | "tone", "explanation": "<one short English sentence>"}]"""


def _batches(entries: list[PoEntry], size: int = BATCH) -> Iterator[list[PoEntry]]:
    """Groups consecutive entries of the same scene, so the model sees lines in context."""
    batch: list[PoEntry] = []
    for entry in entries:
        if batch and (entry.scene != batch[-1].scene or len(batch) >= size):
            yield batch
            batch = []
        batch.append(entry)
    if batch:
        yield batch


def _items(reply: str) -> list[dict]:
    value = extract_json(reply)
    if isinstance(value, dict):  # some models wrap the array: {"results": [...]}
        value = next((v for v in value.values() if isinstance(v, list)), [])
    return [item for item in value if isinstance(item, dict)]


def classify_address(entries: Iterable[PoEntry], client: ChatClient) -> dict[str, str]:
    """Returns key → "informal" / "formal" / "none" for every spoken (non-choice) translated line."""
    spoken = [e for e in entries if e.translated and e.speaker and not e.is_choice]
    labels: dict[str, str] = {}
    for batch in _batches(spoken):
        lines = "\n".join(f"{i}. [{e.speaker}] {e.translation}" for i, e in enumerate(batch, 1))
        reply = client.complete([{"role": "system", "content": ADDRESS_SYSTEM},
                                 {"role": "user", "content": lines}])
        for item in _items(reply):
            idx, label = item.get("id"), item.get("address")
            if isinstance(idx, int) and 1 <= idx <= len(batch) and label in ("informal", "formal", "none"):
                labels[batch[idx - 1].key] = label
    return labels


def check_address(entries: list[PoEntry], config: QaConfig, client: ChatClient) -> list[f.Finding]:
    labels = classify_address(entries, client)
    by_key = {e.key: e for e in entries}
    usual: dict[str, str] = {}
    if not config.has_register:
        per_speaker: dict[str, Counter] = defaultdict(Counter)
        for key, label in labels.items():
            if label != "none":
                per_speaker[by_key[key].speaker][label] += 1
        usual = {s: c.most_common(1)[0][0] for s, c in per_speaker.items()}
    out = []
    for key, label in labels.items():
        if label == "none":
            continue
        e = by_key[key]
        expected = config.expected_register(e.speaker, e.scene, e.key) if config.has_register else usual.get(e.speaker, "")
        if expected and label != expected:
            why = "configured" if config.has_register else "the speaker's usual form"
            out.append(f.Finding(key, f.ADDRESS, f.ERROR,
                                 f"{e.speaker} uses {label} address; expected {expected} ({why})",
                                 e.source, e.translation))
    return out


def check_meaning(entries: Iterable[PoEntry], client: ChatClient) -> list[f.Finding]:
    translated = [e for e in entries if e.translated]
    out = []
    for batch in _batches(translated):
        payload = [
            {"id": i, "speaker": e.speaker or ("player choice" if e.is_choice else ""),
             "en": e.source, "hu": e.translation}
            for i, e in enumerate(batch, 1)
        ]
        reply = client.complete([{"role": "system", "content": MEANING_SYSTEM},
                                 {"role": "user", "content": f"Scene: {batch[0].scene}\n"
                                  + json.dumps(payload, ensure_ascii=False, indent=1)}])
        for item in _items(reply):
            idx, category = item.get("id"), item.get("category")
            if isinstance(idx, int) and 1 <= idx <= len(batch) and category in (
                    f.OMISSION, f.ADDITION, f.MISTRANSLATION, f.TONE):
                e = batch[idx - 1]
                out.append(f.Finding(e.key, category, f.WARNING, str(item.get("explanation", "")).strip(),
                                     e.source, e.translation))
    return out


def run_model(entries: list[PoEntry], config: QaConfig, client: ChatClient) -> list[f.Finding]:
    return check_address(entries, config, client) + check_meaning(entries, client)
