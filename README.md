# narrative-pipeline-unity

Text pipeline for a narrative Unity game, from script to localized, tested build:
Ink dialogue with stable line keys, PO/XLIFF localization round-trip, TextMeshPro render validation,
automated branch-coverage playthrough tests, and an offline AI translation QA tool.

**Status:** pipeline ready, story in progress. See [docs/DESIGN.md](docs/DESIGN.md) for the design and its
[decision records](docs/adr/README.md), [docs/PLAN.md](docs/PLAN.md) for the roadmap and
[docs/WRITING.md](docs/WRITING.md) for the write → translate → check workflow.

**Reviewers:** the Python part runs without Unity in a minute — see [Running tests locally](#running-tests-locally).

## Pipeline

```mermaid
flowchart LR
    ink["story.ink<br/>(author)"] --> keys["Line keys<br/>(id tags)"]
    keys --> compile["Compile<br/>story.json"]
    keys --> pot["Export<br/>dialogue.pot, ui.pot"]
    pot --> po["hu.po<br/>(translator, Poedit)"]
    po --> qa["translation-qa<br/>rules + optional LLM"]
    po --> import["Import<br/>String Tables"]
    import --> checks["Checks<br/>placeholders, length,<br/>TMP render"]
    compile --> play["Playthrough tests<br/>every branch, every locale"]
    import --> play
    checks --> build["Build<br/>WebGL, Linux, Windows"]
    play --> build
```

Every step runs from the command line, and CI runs all of them except the build on every push
(GitHub Actions and GitLab CI; setup in [docs/CI.md](docs/CI.md)).

## Layout

| Path | What |
|---|---|
| `Packages/dev.armands.narrative-pipeline/` | The UPM package (Runtime, Editor, Tests). Details in its [README](Packages/dev.armands.narrative-pipeline/README.md). |
| `Assets/Demo/` | Sample project: a short playable story that exercises the pipeline |
| `localization/` | PO files (source of truth for translation) and the QA configuration |
| `tools/translation-qa/` | Offline AI-assisted translation QA (Python). Details in its [README](tools/translation-qa/README.md). |
| `ci/` | Shell scripts the GitLab jobs run |

## Installing the package

Requires Unity 6000.6 (the project moves to 6.7 LTS when it is released). The package depends on the Ink
integration, which is not on the Unity registry, so add both git URLs to `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.inkle.ink-unity-integration": "https://github.com/inkle/ink-unity-integration.git#upm",
    "dev.armands.narrative-pipeline": "https://github.com/bozsikarmand/narrative-pipeline-unity.git?path=Packages/dev.armands.narrative-pipeline"
  }
}
```

Unity Localization (`com.unity.localization`) and uGUI come in as regular dependencies.

## Command line

All entry points take `-batchmode -nographics -quit -projectPath . -executeMethod <method>` and exit with 1 on failure.
Each also has a menu item under *Tools → Narrative Pipeline*.

| Method | What |
|---|---|
| `NarrativePipeline.Editor.InkLineTaggerCommands.RunFromCommandLine` | Writes missing `#id:` keys into the `.ink` files; `-check` only reports. |
| `NarrativePipeline.Editor.InkStoryCompiler.CompileAllFromCommandLine` | Compiles every master `.ink` to `.json`; `-check` fails on a stale file. |
| `NarrativePipeline.Editor.LocalizationCommands.ExportFromCommandLine` | Writes the `.pot` files and merges them into every `.po`; `-check` fails if they are out of date. |
| `NarrativePipeline.Editor.LocalizationCommands.ImportFromCommandLine` | Fills the String Tables from the `.ink` (source) and the `.po` files. |
| `NarrativePipeline.Editor.LocalizationCommands.AddLanguageFromCommandLine -lang hu` | Adds a locale, its tables and empty `.po` files. |
| `NarrativePipeline.Editor.LocalizationCommands.ExportXliffFromCommandLine` | XLIFF 1.2 export, for tools that prefer it to PO. |
| `NarrativePipeline.Editor.LocalizationChecks.RunFromCommandLine` | Keys, file freshness, placeholders, rich text, length limits, TMP render in every locale and text size. |
| `NarrativePipeline.Editor.PlaythroughChecks.RunFromCommandLine -out artifacts` | Plays every branch, localizes and render-checks what it reaches, writes `artifacts/playthrough.md`. |

Translation QA, without Unity:

```bash
cd tools/translation-qa
uv run translation-qa check ../../localization/hu.po --config ../../localization/qa/hu.toml   # rules only
uv run translation-qa check ../../localization/hu.po --llm ollama --model qwen3:8b             # plus model checks
```

## Running tests locally

### Without Unity

Needs Python 3.11+ and [uv](https://docs.astral.sh/uv/); no account, no network after `uv` has installed the
dependencies.

```bash
cd tools/translation-qa
uv run pytest                                                                         # QA tool tests
uv run translation-qa check ../../localization/hu.po --config ../../localization/qa/hu.toml   # rule checks on the real PO
```

### With Unity

Needs **Unity 6000.6.11f1** (the version in `ProjectSettings/ProjectVersion.txt`, installable from Unity Hub) and an
activated **Unity licence** — the free Personal licence is enough. The first run imports the project and resolves the
packages (including the Ink integration from GitHub), which takes several minutes. The standard Unity command line:

```bash
UNITY=~/Unity/Hub/Editor/6000.6.11f1/Editor/Unity   # Linux; macOS: /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity
                                                    # Windows: "C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe"
"$UNITY" -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults artifacts/EditMode.xml -logFile -
"$UNITY" -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode -testResults artifacts/PlayMode.xml -logFile -
```

Exit code 0 means passed, 2 failed tests, 3 a run error; results are NUnit XML in `artifacts/`. Without `-nographics`
(or under `xvfb-run` on a headless Linux box) the screenshot tests also run; with it they skip themselves. CI runs the
same command through [`ci/unity-test.sh`](ci/unity-test.sh) in the GameCI image, which provides the `unity-editor`
binary and `CI_PROJECT_DIR`; licence setup for CI is in [docs/CI.md](docs/CI.md). The pipeline steps in
[Command line](#command-line) use the same binary with `-quit -executeMethod <method>`.

## Building the demo

```bash
Unity -batchmode -nographics -projectPath . -buildTarget WebGL \
  -executeMethod NarrativePipelineDemo.Editor.DemoBuild.BuildFromCommandLine -customBuildTarget WebGL
```

Linux: `-buildTarget Linux64 ... -customBuildTarget StandaloneLinux64`; Windows: `-buildTarget Win64 ...
-customBuildTarget StandaloneWindows64`. Unity has to start on the target platform: switching platforms recompiles the
scripts after the build method returns. Add `-development` for a development build with full stack traces.
Output goes to `builds/<target>/`. In the editor: *Tools → Narrative Pipeline Demo → Build*. CI builds all three
targets on demand (`.github/workflows/build.yml`).

## AI translation QA: measurements

The model-assisted checks are measured with `translation-qa eval` on a golden set: deliberately broken variants of
the real Hungarian translation, each labelled with its problem categories, plus the correct lines to count false
alarms. The table (precision and recall per category, per model) will be filled in once the story and its
translation are final; the current test fixture has too few lines to give meaningful numbers.

| Category | Model | Precision | Recall |
|---|---|---|---|
| — | — | — | — |

## Own work and third-party parts

**Author's own work:** the design of the pipeline, the package and the demo code, the tests, the CI setup, the
translation QA and story generator tools, the edits to the demo story and its Hungarian translation.

**AI assistance:** the project was built with an AI coding assistant (Claude Code), which wrote code, tests and
documentation under the author's direction; the author made the decisions and reviewed and tested the result.
The demo story, *The Sunday Caller*, was also drafted with the assistant under the author's direction, then edited
by the author. The translation QA tool's model only reports problems; it never writes a translation. The story
generator ([tools/story-gen](tools/story-gen)) makes a model's part explicit: a generated story records the model,
the brief and the date in its header ([ADR 0010](docs/adr/0010-story-generator-gated-by-the-pipeline.md)).

**Third-party parts**, each under its own licence:

| Part | Author | Licence |
|---|---|---|
| [Ink](https://github.com/inkle/ink) and its [Unity integration](https://github.com/inkle/ink-unity-integration) | inkle | MIT |
| Unity Localization, TextMeshPro, uGUI, Input System, Addressables | Unity Technologies | Unity Companion License |
| [Atkinson Hyperlegible Next](https://github.com/googlefonts/atkinson-hyperlegible-next) font | The Atkinson Hyperlegible Next Project Authors (Braille Institute) | SIL OFL 1.1 ([OFL.txt](Assets/Demo/Fonts/AtkinsonHyperlegibleNext/OFL.txt)) |
| [GameCI](https://game.ci) actions and Docker images (CI only) | GameCI | MIT |

The demo has no graphics or music beyond the font.

## Licence

Code: MIT, see [LICENSE](LICENSE). The story text's licence will be decided when it is final.
Third-party parts keep their own licences (above).
