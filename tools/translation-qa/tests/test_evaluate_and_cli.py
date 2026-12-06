import json
from pathlib import Path

import pytest

from translation_qa import findings as f
from translation_qa.cli import main
from translation_qa.config import load_config
from translation_qa.evaluate import evaluate, load_golden

FIXTURES = Path(__file__).parent / "fixtures"


class FakeClient:
    def __init__(self, address_reply="[]", meaning_reply="[]"):
        self.address_reply, self.meaning_reply = address_reply, meaning_reply

    def complete(self, messages):
        return self.address_reply if "form of address" in messages[0]["content"] or \
            "addresses the listener" in messages[0]["content"] else self.meaning_reply


def test_deterministic_eval_finds_every_planted_problem():
    result = evaluate(load_golden(FIXTURES / "golden.jsonl"), load_config(FIXTURES / "qa.toml"))
    cats = result["categories"]
    for c in (f.GLOSSARY, f.NAME, f.NUMBER, f.PUNCTUATION, f.LENGTH):
        assert (cats[c]["recall"], cats[c]["precision"]) == (1.0, 1.0), c
    assert result["clean_items_flagged"] == 0
    assert result["skipped_categories"] == list(f.MODEL)
    assert f.ADDRESS not in cats


def test_model_eval_counts_misses_and_false_alarms():
    items = load_golden(FIXTURES / "golden.jsonl")
    # The fake model labels every spoken line in the batch as informal: the planted "Ön" line is missed.
    spoken = sum(1 for i in items if i.entry.speaker)
    client = FakeClient(json.dumps([{"id": n, "address": "informal"} for n in range(1, spoken + 1)]))
    cats = evaluate(items, load_config(FIXTURES / "qa.toml"), client)["categories"]
    assert cats[f.ADDRESS] == {"labelled": 1, "tp": 0, "fp": 0, "fn": 1, "precision": None, "recall": 0.0}
    result = evaluate(items, load_config(FIXTURES / "qa.toml"), client)
    assert {"id": "p5#tv", "category": f.ADDRESS, "kind": "missed"}.items() <= next(
        m for m in result["mistakes"] if m["category"] == f.ADDRESS).items()


def test_golden_rejects_unknown_labels_and_duplicate_ids(tmp_path):
    bad = tmp_path / "bad.jsonl"
    bad.write_text('{"id": "a", "source": "x", "translation": "y", "labels": ["typo"]}\n')
    with pytest.raises(ValueError, match="unknown label"):
        load_golden(bad)
    bad.write_text('{"id": "a", "source": "x", "translation": "y"}\n' * 2)
    with pytest.raises(ValueError, match="unique"):
        load_golden(bad)


def test_cli_check_writes_reports_and_sets_exit_code(tmp_path, capsys):
    po = tmp_path / "hu.po"
    po.write_text((FIXTURES / "sample.po").read_text(encoding="utf-8").replace("jegyed", "tiketed"),
                  encoding="utf-8")
    out_json, out_md = tmp_path / "r.json", tmp_path / "r.md"
    code = main(["check", str(po), "--config", str(FIXTURES / "qa.toml"),
                 "--json", str(out_json), "--markdown", str(out_md)])
    assert code == 1
    report = json.loads(out_json.read_text(encoding="utf-8"))
    assert report["summary"]["by_category"] == {"glossary": 1}
    assert report["summary"]["fuzzy"] == 1 and report["summary"]["untranslated"] == 1
    assert "| `platform_002` | glossary | error |" in out_md.read_text(encoding="utf-8")
    assert "platform_002 [glossary]" in capsys.readouterr().out
    assert main(["check", str(po), "--config", str(FIXTURES / "qa.toml"), "--fail-on", "never"]) == 0


def test_cli_eval_prints_table(capsys):
    assert main(["eval", str(FIXTURES / "golden.jsonl"), "--config", str(FIXTURES / "qa.toml")]) == 0
    out = capsys.readouterr().out
    assert "| glossary | 1 | 1 | 0 | 0 | 100% | 100% |" in out
    assert "Not measured (needs a model)" in out


def test_cli_needs_a_model_name_for_llm():
    with pytest.raises(SystemExit):
        main(["check", str(FIXTURES / "sample.po"), "--llm", "ollama"])


def test_cli_reports_errors_without_a_traceback(capsys):
    assert main(["check", "missing.po"]) == 2
    assert "translation-qa:" in capsys.readouterr().err


def test_variants_of_one_line_never_share_a_model_request():
    from translation_qa.evaluate import _rounds
    from translation_qa.po import PoEntry
    es = [PoEntry("a", "S1", "x"), PoEntry("a#1", "S1", "y"), PoEntry("b", "S2", "z"), PoEntry("a#2", "S1", "w")]
    assert [[e.key for e in r] for r in _rounds(es)] == [["a", "b"], ["a#1"], ["a#2"]]
