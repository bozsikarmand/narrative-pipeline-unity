# Narrative Pipeline (UPM package)

Work in progress. See the repository README for the full picture.

Install via git URL:

```
https://github.com/bozsikarmand/narrative-pipeline-unity.git?path=Packages/dev.armands.narrative-pipeline
```

## Line keys

Every line of Ink content and every choice carries a stable key as an Ink tag: `#id:<knot>_<nnn>`.
Keys are written into the `.ink` source once and never renumbered, so translations stay attached
when the surrounding text changes.

- **Add missing keys:** *Tools → Narrative Pipeline → Add Missing Ink Line Keys*, or in batch mode
  `-executeMethod NarrativePipeline.Editor.InkLineTaggerCommands.RunFromCommandLine [-inkRoot Assets]`.
- **Check only (CI):** add `-check`. Exit code 1 if a line lacks a key or a key is duplicated.

Writing conventions the tagger relies on:

| Write | Why |
|---|---|
| `Line text. #speaker:anna` | Speaker as a tag, not as `Anna:` in the text. |
| `* [Choice text]` | Key goes inside the brackets and tags the choice only. |
| `* Start [choice] output` | Gets two keys: choice text and output text differ. |
| Divert on its own line | `Text -> next` joins with the next knot's first line at runtime (two keys on one line). |
| One text per line | `{a|b}` or `{cond: x|y}` inline gives several texts under one key; split into lines. |

At runtime `DialogueSession` exposes each line's `Key`, `Speaker`, `Scene` (key prefix) and a
`KeyIssue` (`Missing` / `Multiple`), so tests can assert that every reachable line is keyed.
