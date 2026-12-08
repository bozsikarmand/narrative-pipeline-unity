from pathlib import Path

import pytest

from translation_qa import findings as f
from translation_qa.checks import (
    check_glossary,
    check_length,
    check_names,
    check_numbers,
    check_placeholders,
    check_punctuation,
    check_untranslated,
    run_deterministic,
)
from translation_qa.config import GlossaryTerm, load_config, parse_config
from translation_qa.po import PoEntry, read_po

FIXTURES = Path(__file__).parent / "fixtures"


def entry(source, translation, **kw):
    return PoEntry(key="k", source=source, translation=translation, **kw)


RADIATOR = GlossaryTerm("radiator", ("radiátor", "fűtőtest"))


@pytest.mark.parametrize("source, translation, ok", [
    ("The radiator is warm.", "A radiátor meleg.", True),
    ("Two radiators knocked.", "Két radiátor kopogott.", True),
    ("Touch the radiator.", "Érintsd meg a fűtőtestet.", True),          # suffixed second target
    ("The radiator is warm.", "A hősugárzó meleg.", False),
    ("The room is warm.", "A szoba meleg.", True),                        # term not in source
])
def test_glossary(source, translation, ok):
    assert (check_glossary(entry(source, translation), [RADIATOR]) == []) is ok


def test_glossary_matches_english_inflections_but_not_other_words():
    knock = GlossaryTerm("knock", ("kopog",))
    assert check_glossary(entry("Someone knocked.", "Valaki dörömbölt."), [knock])
    assert not check_glossary(entry("A knockout.", "Kiütés."), [knock])


@pytest.mark.parametrize("translation, ok", [
    ("Vera nincs itt.", True),
    ("Verát keresem.", True),        # a → á before a suffix
    ("Verának mondd el.", True),
    ("Véra nincs itt.", False),
    ("Nincs itt senki.", False),
])
def test_names_allow_hungarian_inflection(translation, ok):
    assert (check_names(entry("Vera is not here.", translation), ["Vera"]) == []) is ok


def test_placeholders():
    assert not check_placeholders(entry("Hi {name}.", "Szia, {name}."))
    [x] = check_placeholders(entry("Hi {name}.", "Szia, {nev}."))
    assert x.category == f.PLACEHOLDER and "missing {name}" in x.message and "unknown {nev}" in x.message
    assert check_placeholders(entry("{a} and {a}", "{a}"))


def test_numbers():
    assert not check_numbers(entry("At 23:40.", "23:40-kor."))
    assert not check_numbers(entry("It costs 2.5.", "2,5-be kerül."))
    assert check_numbers(entry("At 9.", "8-kor."))
    assert not check_numbers(entry("Room {n}.", "{n}. szoba."))


def test_punctuation():
    assert not check_punctuation(entry("Are you there?", "Ott vagy?"))
    assert not check_punctuation(entry('"Is it you?"', "„Te vagy az?”"))   # closing quotes are skipped
    assert check_punctuation(entry("Are you there?", "Ott vagy."))
    assert check_punctuation(entry("Wait.", "Várj!"))


def test_punctuation_finds_a_question_lost_inside_the_line():
    found = check_punctuation(entry("Is she at it again? I can hear her.", "Megint csinálja. Hallom."))
    assert found and "'?'" in found[0].message
    assert not check_punctuation(entry("Is she at it again? I can hear her.", "Megint csinálja? Hallom."))
    # Position and count are free: two questions may become one.
    assert not check_punctuation(entry("Who? Why?", "Ki és miért?"))


def test_untranslated():
    assert check_untranslated(entry("Good night.", "Good night."))
    assert not check_untranslated(entry("OK", "OK"))   # single words can be identical


def test_length_counts_visible_characters():
    assert not check_length(entry("Run", "<b>Fuss</b>", max_length=4))
    assert check_length(entry("Run", "Rohanj el", max_length=4))
    assert not check_length(entry("Run", "Rohanj el"))


def test_clean_catalog_has_no_findings_and_fuzzy_is_skipped():
    catalog = read_po(FIXTURES / "sample.po")
    config = load_config(FIXTURES / "qa.toml")
    assert run_deterministic(catalog.entries, config) == []
    catalog.entries[3].fuzzy = False          # "Vigyázz a résre." misses "please" but no rule covers that
    catalog.entries[2].max_length = 10
    assert [(x.key, x.category) for x in run_deterministic(catalog.entries, config)] == [("platform_003", f.LENGTH)]


def test_config_rejects_unknown_register():
    with pytest.raises(ValueError):
        parse_config({"register": {"default": "polite"}})


def test_register_lookup_order():
    config = load_config(FIXTURES / "qa.toml")
    assert config.expected_register("guard", "office") == "formal"
    assert config.expected_register("guard", "platform") == "informal"
    assert config.expected_register("someone", "x") == "informal"


def test_register_key_overrides_scene():
    config = parse_config({"register": {"scenes": {"caller@request": "informal"}, "keys": {"request_011": "formal"}}})
    assert config.expected_register("caller", "request", "request_011") == "formal"
    assert config.expected_register("caller", "request", "request_001") == "informal"
    assert config.expected_register("caller", "request", "request_011#tv") == "formal"  # golden-set variant
