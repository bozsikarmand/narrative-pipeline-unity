**English** · [Magyar](0004-render-check-with-real-ui.hu.md)

# 0004. Render check with the real UI prefab at every text size

- **Status:** Accepted
- **Decided:** 2026-12-03 (`22efb72`, step 4)
- **Recorded:** 2026-12-05

**In short:** Every string is measured in the real dialogue box, in every locale, at every text size the player can choose.

## Context

A translation can be correct and still break the game: it overflows the dialogue box, uses a letter the font lacks
(Hungarian *ő* and *ű* are the usual suspects), or fits at the default text size but not at the larger sizes the
accessibility settings offer. These problems depend on the font, the box layout and the text size, not just on the
text.

## Options considered

| Option | For | Against |
|---|---|---|
| Character limits only (`#maxlen:`) | Simple; works outside Unity. | Characters are not width: *W* and *i* differ, wrapping depends on word lengths, and a limit says nothing about missing glyphs or larger text sizes. |
| Pseudo-localization | Shows layout problems early, before translation. | Finds problems only when someone looks; does not test the real translation. |
| Screenshot review by a person | Sees everything. | Slow, easy to skip, and impossible to repeat on every push for every line at every size. |
| **Measure the real text with the real UI** | Same font, fallback chain, box and sizes as the game; runs in CI. | Needs Unity, and is tied to TextMeshPro. |

## Decision

`RenderCheck` instantiates the real dialogue box prefab and measures every string in every locale at every text size
the player can choose (1×, 1.25×, 1.5×), with TextMeshPro's `GetPreferredValues` against the box height. It also checks
for missing glyphs (`HasCharacters`, including the fallback chain) and empty text. `{variables}` are measured with a
deliberately wide sample value.

Character limits are kept as well, for choices and other places where a short text is a design rule rather than a
layout one (`#maxlen:`, checked by `TranslationChecks`).

## Consequences

- The check runs in EditMode and in batch mode without a graphics device, so it is part of the normal test run and
  needs no extra CI job or licence seat.
- The prefab is generated from the same code as the runtime UI (`DefaultDialogueUI`), so a layout change is measured
  on the next run and cannot drift from what players see.
- Measuring with a dynamic TMP font adds glyphs to the font asset as a side effect, which hides missing glyphs and
  changes a committed file. `DynamicFontGuard` stops the font from adding glyphs during the check and clears
  disposable dynamic fonts afterwards.
- It found real problems: the choice button did not fit at 1.5× (its height was raised from 76 to 96 px), and while
  the story was written, several long lines overflowed at 1.5× and were shortened or split.
- It does not judge contrast, line breaks that look awkward, or variables with unusually long values; those need
  `#maxlen:` or a person looking at the playthrough screenshots.
