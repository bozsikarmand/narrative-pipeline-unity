**English** · [Magyar](README.hu.md)

# Architecture decision records

One file per decision that shaped the pipeline: the context, the options considered, what was decided and what
followed from it. The design as a whole is described in [DESIGN.md](../DESIGN.md).

The decisions were made during implementation (dates from the git history) and recorded afterwards, in December 2026.
A record is not rewritten when a decision changes; a new record supersedes it.

| No. | Decision | Status |
|---|---|---|
| [0001](0001-ink-as-script-format.md) | Ink as the script format | Accepted |
| [0002](0002-stable-line-keys-in-source.md) | Stable line keys written into the Ink source | Accepted |
| [0003](0003-po-as-translation-source-of-truth.md) | PO files as the source of truth for translation | Accepted |
| [0004](0004-render-check-with-real-ui.md) | Render check with the real UI prefab at every text size | Accepted |
| [0005](0005-separate-keys-per-form-of-address.md) | Separate keys when a line needs two forms of address | Accepted |
| [0006](0006-exhaustive-branch-exploration.md) | Exhaustive branch exploration instead of scripted playthroughs | Accepted |
| [0007](0007-ai-translation-qa-reports-only.md) | AI translation QA that only reports, runs offline and is measured | Accepted |
| [0008](0008-localizer-tolerates-unloaded-tables.md) | Localization survives unloaded String Tables in player builds | Accepted |
| [0009](0009-ci-on-two-hosts-with-one-licence.md) | CI on GitHub and GitLab with one Unity licence seat | Accepted |
| [0010](0010-story-generator-gated-by-the-pipeline.md) | A story generator whose output is gated by the pipeline | Accepted |

## Template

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
