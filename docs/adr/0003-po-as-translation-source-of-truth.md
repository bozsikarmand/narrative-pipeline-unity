**English** · [Magyar](0003-po-as-translation-source-of-truth.hu.md)

# 0003. PO files as the source of truth for translation

- **Status:** Accepted
- **Decided:** 2026-12-03 (`11ba559`, step 3)
- **Recorded:** 2026-12-05

**In short:** Translators work in `.po` files; Unity String Tables are generated from them and never edited by hand.

## Context

Unity Localization stores translations in String Table assets. The game reads from them, but they are a poor place
for translators to work: editing them needs Unity, the assets are serialized YAML that diffs and merges badly, and
they carry no notion of "the source changed, review this translation".

The translator needs a standard tool, context for every line, and a clear signal for lines that changed since they
were translated. The team needs the translation in a reviewable text format in git.

## Options considered

| Option | For | Against |
|---|---|---|
| Edit String Tables in Unity | No extra step. | Translators need Unity; poor diffs; no review state; conflicts in shared assets. |
| CSV or Google Sheets (Localization package extension) | Familiar to everyone. | No standard fields for context or review state; online service; quoting and line-break pitfalls. |
| XLIFF as the primary format | Industry standard; supported by CAT tools; the Localization package can import it. | Verbose XML; heavier for a single translator; review state handling varies between tools. |
| **PO (gettext)** | Plain text, diffs well; free editors (Poedit) and most CAT tools read it; `msgctxt` for the key, translator comments for context, the *fuzzy* flag with the previous `msgid` for changed lines; `msgmerge` semantics are well known. | Unity has no PO support: a reader, writer and merge have to be written. |

## Decision

The `.po` files in `localization/` are the source of truth for translations. String Tables are generated from them
and are never edited by hand.

- **Export** writes `dialogue.pot` (story) and `ui/ui.pot` (menu, end screen, speaker names) from the keyed `.ink`
  and merges them into every `<lang>.po` the way `msgmerge` does: a changed source line becomes *fuzzy* and keeps the
  previous `msgid`; a removed key becomes obsolete (`#~`).
- Every entry carries the key as `msgctxt`, and translator comments with the speaker, scene, previous line, whether it
  is a choice, and the length limit.
- **Import** fills the String Tables: the source locale from the `.ink`, the others from the `.po` files. Empty and
  *fuzzy* entries are skipped, so an unreviewed translation never reaches players. Keys that left the story are
  removed from every table.
- XLIFF 1.2 export is kept as a secondary format for tools that prefer it.

## Consequences

- The package contains its own PO implementation (`PoDocument`, `PoCatalog`) with no external dependency, covered by
  round-trip tests (escapes, multi-line strings, flags, previous `msgid`, obsolete entries).
- `Export -check` fails CI when the `.pot` or `.po` files are older than the story, so the files in git always match
  the script. A PO file edited by hand may need one export run to normalize its formatting.
- Translation QA (`tools/translation-qa`) reads the same `.po` files and their context comments, without Unity.
- A skipped *fuzzy* entry falls back to the source text in the game. This is visible in testing, which is the
  intent: the translator has to clear the mark.
- The String Table assets are still committed, because the player build reads them; they are build products that
  happen to live in `Assets/`.

## Update (2026-12-08): one catalog per story

With a second story in the demo, one `dialogue.pot` mixed a reviewed translation with an unreviewed draft. Export now
writes one catalog per story (`localization/<story>/<story>.pot` and its `<lang>.po` files); Import still fills the one
`Dialogue` String Table collection from all of them, so the runtime is unchanged. Each story can be translated,
reviewed and kept out of or put into the QA golden set on its own. `-singleCatalog` keeps the old layout.
