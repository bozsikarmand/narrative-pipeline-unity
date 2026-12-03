# narrative-pipeline-unity

Text pipeline for a narrative Unity game, from script to localized, tested build:
Ink dialogue with stable line keys, PO/XLIFF localization round-trip, TextMeshPro render validation,
automated branch-coverage playthrough tests, and an offline AI translation QA tool.

**Status:** early skeleton. See [docs/PLAN.md](docs/PLAN.md) (Hungarian) for the roadmap.

## Layout

| Path | What |
|---|---|
| `Packages/dev.armands.narrative-pipeline/` | The UPM package (Runtime, Editor, Tests) |
| `Assets/Demo/` | Sample project: a short playable story that exercises the pipeline |
| `localization/` | PO files (source of truth for translation) |
| `tools/translation-qa/` | Offline AI-assisted translation QA (Python) |

## Requirements

Unity 6000.6.11f1 (moving to 6.7 LTS when released).

## Running tests locally

```bash
unity test . --mode EditMode -o artifacts/EditMode.xml
unity test . --mode PlayMode -o artifacts/PlayMode.xml
```

## License

Code: MIT, see [LICENSE](LICENSE). Third-party packages (Ink, Unity packages) keep their own licenses.
