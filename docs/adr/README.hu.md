[English](README.md) · **Magyar**

# Döntési jegyzőkönyvek (architektúra)

Minden olyan döntésről egy fájl, amely a pipeline-t alakította: a háttér, a megfontolt lehetőségek, a döntés és
annak következményei. A teljes tervet a [DESIGN.md](../DESIGN.hu.md) írja le.

A döntések a megvalósítás során születtek (a dátumok a git-történetből származnak), és utólag, 2026 decemberében
kerültek rögzítésre. Egy jegyzőkönyvet nem írnak át, ha a döntés megváltozik; egy új jegyzőkönyv váltja fel.

| Sorszám | Döntés | Állapot |
|---|---|---|
| [0001](0001-ink-as-script-format.hu.md) | Az Ink mint forgatókönyv-formátum | Elfogadva |
| [0002](0002-stable-line-keys-in-source.hu.md) | Stabil sorkulcsok az Ink-forrásba írva | Elfogadva |
| [0003](0003-po-as-translation-source-of-truth.hu.md) | A PO-fájlok mint a fordítás hiteles forrása | Elfogadva |
| [0004](0004-render-check-with-real-ui.hu.md) | Megjelenítési ellenőrzés a valódi UI-prefabbal, minden szövegméretben | Elfogadva |
| [0005](0005-separate-keys-per-form-of-address.hu.md) | Külön kulcsok, ha egy sornak két megszólítási formára van szüksége | Elfogadva |
| [0006](0006-exhaustive-branch-exploration.hu.md) | Minden ág bejárása forgatókönyvezett végigjátszások helyett | Elfogadva |
| [0007](0007-ai-translation-qa-reports-only.hu.md) | MI-alapú fordításellenőrzés, amely csak jelez, offline fut, és mérve van | Elfogadva |
| [0008](0008-localizer-tolerates-unloaded-tables.hu.md) | A lokalizáció túléli a kiürített String Table-öket a player buildekben | Elfogadva |
| [0009](0009-ci-on-two-hosts-with-one-licence.hu.md) | CI GitHubon és GitLabon egyetlen Unity-licenchellyel | Elfogadva |
| [0010](0010-story-generator-gated-by-the-pipeline.hu.md) | Történetgenerátor, amelynek kimenetét a pipeline kapuzza | Elfogadva |

## Sablon

```markdown
# NNNN. Title

- **Status:** Proposed | Accepted | Superseded by NNNN
- **Decided:** YYYY-MM-DD (commit)
- **Recorded:** YYYY-MM-DD

**In short:** the decision in one sentence.

## Context
## Options considered
## Decision
## Consequences
```
