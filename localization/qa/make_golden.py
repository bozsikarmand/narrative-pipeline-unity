"""Builds hu.golden.jsonl: every translated line of the story catalogs as a correct item, plus broken variants.

Each variant changes one translation in one way and lists the categories it should trigger. The broken
translations are written by hand below; the correct ones come from the reviewed story catalogs, so the set follows
them: The Sunday Caller (story/hu.po, translated by the author) and Night Ferry (night_ferry/hu.po, drafted by the AI
assistant and reviewed by the author). A catalog that nobody has reviewed is not a reference and stays out.

    uv run --project tools/translation-qa python localization/qa/make_golden.py
"""

from __future__ import annotations

import json
from pathlib import Path

from translation_qa.po import read_po

HERE = Path(__file__).parent
REVIEWED = ["story", "night_ferry"]  # story catalogs whose translation a person has reviewed

# key, variant tag, broken translation, labels
VARIANTS: list[tuple[str, str, str, list[str]]] = [
    # glossary: a synonym where the glossary fixes the term
    ("ring_007", "glossary", "Három éles koppanás. Csend. Aztán újra három. Az ágyad melletti fűtőtest mindegyiktől megkondul.", ["glossary"]),
    ("the_request_004", "glossary", "A fűtőtest melegét érzed a kezeden. Nem kellene melegnek lennie. Napok óta nincs fűtés.", ["glossary"]),
    ("wrong_number_012", "glossary", "Minden éjjel bement a seprűvel az ágy alá. Azt mondta, ott bujkálnak. Órákig üvöltött velük.", ["glossary"]),
    ("hang_up_005", "glossary", "Valahol fent felrúgnak egy vedret. A víz csöpögni kezd a plafonodon át.", ["glossary"]),
    ("call_001", "glossary", "Felveszed a telefont. A műanyag hideg és nyirkos, mintha kint felejtették volna.", ["glossary"]),
    ("ring_024", "glossary", "A pótkulcsokat a tulajdonos sosem kapta vissza az előző lakótól...", ["glossary"]),
    # placeholder: the variable is dropped, misspelt or replaced by its value
    ("call_005", "placeholder", "{caller_name}? Te vagy az?", ["placeholder", "omission"]),
    ("pretend_010", "placeholder", "Tudod te, mi az, {caler_name}. Ott voltál. Mindketten ott voltunk.", ["placeholder"]),
    ("do_it_005", "placeholder", "– Hát itt vagy, {nev} – sóhajtja a hang. Már nem a telefonból jön.", ["placeholder"]),
    ("call_009", "placeholder", "Azt mondom, én vagyok Myrl", ["placeholder"]),
    # punctuation: a question or exclamation turned into a statement
    ("wrong_number_003", "punctuation", "Melyik lakásban van.", ["punctuation"]),
    ("call_008", "punctuation", "Megint csinálja odafent. Innen is hallom.", ["punctuation"]),
    ("pretend_002", "punctuation", "Hála istennek! Azt mondták, elköltöztél. Tudtam, hogy sosem hagynád ott azt a lakást!", ["punctuation"]),
    # untranslated
    ("pretend_009", "untranslated", "The line goes quiet.", ["untranslated"]),
    ("do_it_002", "untranslated", "For a moment, nothing.", ["untranslated"]),
    # length: a choice over its limit
    ("call_010", "length", "Azt mondom, hogy ez biztosan téves hívás lehetett, elnézést", ["length", "addition"]),
    # address: the wrong form of address for the speaker and scene
    ("the_request_011", "address", "Tegyél meg nekem valamit. Menj oda a radiátorhoz, és kopogj a csövön. Háromszor.", ["address"]),
    ("the_request_012", "address", "Aztán figyelj. Csak figyelj, és mondd el, mit hallasz.", ["address"]),
    ("the_request_001", "address", "Tegyen meg nekem valamit. Menjen oda a radiátorhoz, és kopogjon a csövön. Háromszor.", ["address"]),
    ("wrong_number_006", "address", "Akkor te az ő lakásában vagy, kedvesem. Negyven évig lakott ott. Pont ott, ahol most állsz.", ["address"]),
    ("wrong_number_017", "address", "Mondd, hogy sosem kopogtál vissza neki.", ["address"]),
    ("do_it_011", "address", "Köszönöm, hogy felvetted. A legtöbben nem veszik fel.", ["address"]),
    ("pretend_003", "address", "Még mindig sebes a keze? Mindig véresre súrolta.", ["address"]),
    ("pretend_008", "address", "Ne, drágám. Ne játszadozzon. Ma éjjel ne.", ["address"]),
    ("ring_004", "address", "Éjszaka súrol. Hosszú, erős mozdulatokkal, pont az Ön ágya fölött.", ["address"]),
    # omission: part of the meaning is missing
    ("ring_011", "omission", "Az ajtó résnyire nyílt, a lánc engedte. Sovány, szürke arcú asszony.", ["omission"]),
    ("wrong_number_010", "omission", "Tavasszal elvitték.", ["omission"]),
    ("the_request_005", "omission", "Fent minden elcsendesedett. Valaki vár.", ["omission", "glossary"]),
    ("do_it_018", "omission", "Később rákérdezel a telefontársaságnál. Nem volt hívás.", ["omission"]),
    # addition: meaning that is not in the source
    ("pretend_005", "addition", "Fent leteszik a vödröt. Kilöttyen belőle a véres víz.", ["addition"]),
    ("ring_023", "addition", "Mögötte az egész padló csurom víz volt, és vértől vöröslött.", ["addition"]),
    ("hang_up_011", "addition", "A kilincs lenyomódik, és valaki belép a szobába.", ["addition"]),
    # mistranslation: the meaning is changed
    ("ring_022", "mistranslation", "Rákérdeztél a zajra. Zaj? Rosszul aludt, mondta. Semmire sem emlékezett.", ["mistranslation"]),
    ("do_it_016", "mistranslation", "Mögötte most először nedves a padló.", ["mistranslation"]),
    ("ring_012", "mistranslation", "Azóta virágillatú a fürdőszobád. A lefolyóból jön fel.", ["mistranslation"]),
    ("hang_up_009", "mistranslation", "Aztán a szomszéd előszobájában kulcs fordul a zárban.", ["mistranslation"]),
    ("ring_015", "mistranslation", "Ezt a számot senki sem tudja, hisz nyolc napja költöztél be, és senkinek sem adtad meg.", ["mistranslation"]),
    ("do_it_009", "mistranslation", "Három. Megszámolta? Három.", ["mistranslation"]),
    ("wrong_number_002", "mistranslation", "Nem. Nem, ez az ő száma. Harminc évig hívtam minden vasárnap.", ["mistranslation"]),
    # tone: slang or a flippant register in a quiet horror scene
    ("pretend_004", "tone", "Fáradtnak tűnsz, haver. Még mindig takarítasz? Megígérted, hogy abbahagyod.", ["tone"]),
    ("hang_up_004", "tone", "A telefon nem csörög többé. Minek is? Odafent már tutira tudja, hogy egyedül vagy.", ["tone"]),
    ("do_it_010", "tone", "Akkor talált valaki újat. Bocsi, kedvesem. Nagyon bocsi.", ["tone"]),
    ("wrong_number_007", "tone", "A végén éjjel-nappal pucolt. Azt mondta, a padló sose lesz tiszta, na.", ["tone"]),
]


def item(e, id_: str, translation: str, labels: list[str]) -> dict:
    r = {"id": id_, "source": e.source, "translation": translation, "speaker": e.speaker, "scene": e.scene,
         "labels": labels}
    if e.is_choice:
        r["type"] = "choice"
    if e.max_length:
        r["max_length"] = e.max_length
    return r


def main() -> None:
    entries = {e.key: e for story in REVIEWED for e in read_po(HERE.parent / story / "hu.po").entries}
    # An untranslated entry is not a correct translation: the catalog may hold lines still waiting for one.
    translated = [e for e in entries.values() if e.translation]
    rows = [item(e, e.key, e.translation, []) for e in translated]
    for key, tag, translation, labels in VARIANTS:
        e = entries[key]
        if translation == e.translation:
            raise ValueError(f"{key}#{tag} is identical to the catalog")
        rows.append(item(e, f"{key}#{tag}", translation, labels))
    out = HERE / "hu.golden.jsonl"
    out.write_text("".join(json.dumps(r, ensure_ascii=False) + "\n" for r in rows), encoding="utf-8")
    print(f"{out}: {len(translated)} correct, {len(VARIANTS)} broken")


if __name__ == "__main__":
    main()
