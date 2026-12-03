from pathlib import Path

import pytest

from translation_qa.po import parse_po, read_po

FIXTURES = Path(__file__).parent / "fixtures"


def test_reads_entries_with_context():
    catalog = read_po(FIXTURES / "sample.po")
    assert catalog.language == "hu"
    assert [e.key for e in catalog.entries] == [f"platform_00{i}" for i in range(1, 6)]
    first, second, choice = catalog.entries[:3]
    assert first.speaker == "guard" and first.scene == "platform"
    assert first.reference == "Assets/Story/fixture.ink:3"
    assert second.previous == "The last train leaves at 23:40."
    assert choice.is_choice and choice.max_length == 20 and not choice.speaker


def test_fuzzy_and_empty_entries_are_not_translated():
    entries = read_po(FIXTURES / "sample.po").entries
    fuzzy, empty = entries[3], entries[4]
    assert fuzzy.fuzzy and fuzzy.translation and not fuzzy.translated
    assert not empty.translated


def test_multiline_strings_escapes_and_notes():
    entry = read_po(FIXTURES / "sample.po").entries[4]
    assert entry.source == 'Line one,\nline "two".'
    assert entry.notes == ["A note for translators: keep it short."]


def test_obsolete_entries_are_skipped():
    assert all(e.key != "platform_006" for e in read_po(FIXTURES / "sample.po").entries)


def test_entry_without_context_uses_msgid_as_key():
    catalog = parse_po('msgid "Hello"\nmsgstr "Szia"\n')
    assert catalog.entries[0].key == "Hello"


def test_continuation_without_keyword_is_an_error():
    with pytest.raises(ValueError):
        parse_po('"orphan"\n')
