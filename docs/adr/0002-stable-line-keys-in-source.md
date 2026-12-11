**English** · [Magyar](0002-stable-line-keys-in-source.hu.md)

# 0002. Stable line keys written into the Ink source

- **Status:** Accepted
- **Decided:** 2026-12-03 (`86a466a`, step 2)
- **Recorded:** 2026-12-05

**In short:** Every line gets an `#id:` key written into the `.ink` once and never renumbered, so translations follow the line through any edit.

## Context

Every line and choice needs an identifier that links it to its translations, its screenshots and its test results.
The identifier must survive the edits a script goes through: rewording a line, inserting lines before it, moving a
scene, splitting a knot. If it does not, translations are lost or, worse, attached to the wrong line.

## Options considered

| Option | What happens when the script changes |
|---|---|
| Hash of the line text | Any rewording gives a new key: the translation is lost instead of being marked for review. Two identical lines collide. |
| Position (file, line number or Ink path) | Inserting a line shifts every key after it; translations move to the wrong lines. |
| Ink's internal content path | Changes with the structure (knots, gathers, choice order), and it is not visible to the writer. |
| Keys written by hand | Error-prone; duplicates and gaps; writers should not manage identifiers. |
| **Generated once, stored in the source** | The key travels with the line through any edit, move or reorder. |

## Decision

Every line and choice carries an Ink tag `#id:<knot>_<nnn>`. `InkLineTagger` writes the missing ones; existing keys
are never renumbered. A new line gets the next free number in its knot, so numbers in a knot need not be in order.

- The key's prefix is the knot where the line was first tagged; it doubles as the *scene* in translator context.
- A choice gets its key inside the brackets (`* [Text #id:…]`), so the key tags the choice text only. A choice that
  shows different text before and after it is picked gets two keys.
- Duplicate keys are detected across all `.ink` files, not just within one.
- `-check` mode only reports, and fails CI if a line lacks a key or a key is duplicated.

## Consequences

- Rewording a line keeps its key. The PO merge then keeps the translation, marks it *fuzzy* and stores the previous
  source text, so the translator sees exactly what changed ([ADR 0003](0003-po-as-translation-source-of-truth.md)).
- Moving a line to another knot keeps its old prefix. The scene shown to the translator can then be out of date;
  this is accepted, because renaming the key would orphan the translation.
- The same English text can deliberately have two keys when it needs two translations (for example a formal and an
  informal form of address in Hungarian).
- Keys are visible in the source. Inky shows them as tags; they cost the writer some reading noise.
- Tag placement had to be measured against the Ink compiler (before a divert, inside choice brackets, mixed choices),
  and the tagger's rules are covered by tests that compile the tagged result.
- At runtime `DialogueSession` exposes the key and a `KeyIssue` (missing, multiple) for every line, so the playthrough
  checks can prove that every reachable line has exactly one key.
