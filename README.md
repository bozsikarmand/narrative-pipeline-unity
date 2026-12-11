**English** · [Magyar](README.hu.md)

# narrative-pipeline-unity

Text pipeline for a narrative Unity game, from script to localized, tested build:
Ink dialogue with stable line keys, PO/XLIFF localization round-trip, TextMeshPro render validation,
automated branch-coverage playthrough tests, and an offline AI translation QA tool.

**Status:** active (2026); pipeline ready, story in progress. See [docs/DESIGN.md](docs/DESIGN.md) for the design and its
[decision records](docs/adr/README.md), [docs/PLAN.md](docs/PLAN.md) for the roadmap and
[docs/WRITING.md](docs/WRITING.md) for the write → translate → check workflow.

**Reviewers:** the Python part runs without Unity in a minute — see [Running tests locally](#running-tests-locally).

## The demo

**Play it in the browser:** [narrative.armands.dev](https://narrative.armands.dev).

![The demo in a browser (WebGL): two lines in English, then the settings menu switches to 150% text, high
contrast and Hungarian, and the story continues in Hungarian](docs/images/demo.gif)

Two short branching stories, chosen from a story menu and played with the keyboard: *The Sunday Caller*, in English
and Hungarian, and *Night Ferry*, written by the story generator, also in both languages. In the recording the settings menu changes the text size to 150%,
turns on high contrast and switches to Hungarian; the story continues from the same line in the new language.

| Choices | Settings |
|---|---|
| ![Two choices above the dialogue box, the first one focused](docs/images/choices.png) | ![Settings menu: text speed, text size, high contrast, language](docs/images/settings.png) |

The playthrough check plays every branch of every story and writes a map per story into its report
(`artifacts/playthrough.md`). *The Sunday Caller*:
Where two endings follow the same scene, the map shows the variable that decides between them:

```mermaid
flowchart TD
    start((Start)) --> ring
    ring -->|"Answer the phone"| call
    ring -->|"Let it ring"| let_it_ring --> call
    call -->|"Say you're Myrl"| pretend --> the_request
    call -->|"Say it's a wrong number"| wrong_number --> the_request
    the_request -->|"Knock on the pipe"| do_it
    the_request -->|"Hang up"| hang_up
    do_it -->|"if played_along = true"| taken(["ending: taken"])
    do_it -->|"if played_along = false"| hunted(["ending: hunted"])
    hang_up --> inside(["ending: inside"])
```

## Pipeline

```mermaid
flowchart LR
    ink["story.ink<br/>(author)"] --> keys["Line keys<br/>(id tags)"]
    keys --> compile["Compile<br/>story.json"]
    keys --> pot["Export<br/>one .pot per story, ui.pot"]
    pot --> po["&lt;story&gt;/hu.po<br/>(translator, Poedit)"]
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
| `tools/story-gen/` | Story generator: an Ink story from a brief, gated by code checks (Python). Details in its [README](tools/story-gen/README.md). |
| `ci/` | Shell scripts the GitLab jobs run; the GitHub QA workflow runs the translation QA and story generator scripts too |
| `.github/workflows/`, `.gitlab-ci.yml` | CI on GitHub Actions and GitLab CI |
| `deploy/web/` | Cloudflare Worker configuration for the WebGL demo |
| `docs/` | Design, decision records, plan, writing workflow, CI setup, images (English and Hungarian) |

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
uv run translation-qa check ../../localization/story/hu.po --config ../../localization/qa/hu.toml   # rules only
uv run translation-qa check ../../localization/story/hu.po --llm ollama --model qwen3:8b             # plus model checks
```

## Running tests locally

### Without Unity

Needs Python 3.11+ and [uv](https://docs.astral.sh/uv/); no account, no network after `uv` has installed the
dependencies.

```bash
cd tools/translation-qa
uv run pytest                                                                         # QA tool tests
uv run translation-qa check ../../localization/story/hu.po --config ../../localization/qa/hu.toml   # rule checks on the real PO
cd ../story-gen
uv run pytest                                                                         # story generator tests
cd ../.. && bash ci/story-gen.sh                                                      # as CI: also compiles the generated story (downloads inklecate, sha256-checked)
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

The WebGL build is served from [narrative.armands.dev](https://narrative.armands.dev) by a Cloudflare Worker with
static assets (`deploy/web/wrangler.toml`). After a WebGL build, `ci/deploy-web.sh` deploys it; it needs a wrangler
login or `CLOUDFLARE_API_TOKEN`.

**Acceptance in the browser.** The PlayMode tests run in the editor, which never unloads a String Table; a WebGL
player does, and one bug showed only there. `ci/webgl-acceptance.sh` plays the WebGL build in a headless Chromium with
the keyboard only: every ending of every story (paths from `artifacts/playthrough.md`), in English, then in
Hungarian after switching the language in the settings menu. Every line and choice on screen must be the PO
catalog's text. The page is opened with `?trace`, which makes the demo write each screen to the browser console as
a line of JSON (`Assets/Demo/Runtime/PlaythroughTrace.cs`); without it the demo writes nothing. An error in the
console fails the run. Screenshots of every ending's last line, the story menu and the settings menu go to
`artifacts/webgl/` for a person to look over. `--url https://narrative.armands.dev/` checks the deployed site instead
of a local build. Last run: 12 endings, 764 lines and choices checked, 318 s.

## AI translation QA: measurements

The checks are measured with `translation-qa eval` on a golden set (`localization/qa/hu.golden.jsonl`, built by
`make_golden.py`): all 195 lines of the two stories' reviewed Hungarian translations as correct items (112 of
*The Sunday Caller*, 83 of *Night Ferry*), plus 43 deliberately broken variants, each labelled with the problem
categories it should trigger. CI rebuilds the set, fails if it no longer matches the story catalogs, and measures the
deterministic checks on it.

Deterministic checks (no model): every planted glossary, placeholder, punctuation, untranslated and length problem
is found, with no false alarms. The punctuation check compares the final `?`/`!` and also asks that a `?` or `!`
anywhere in the source appears somewhere in the translation, so a question lost mid-line (`call_008`) is caught
while a translation may still join or split sentences.

Model-assisted checks, `qwen3:8b` (Q4_K_M, Ollama, thinking off, temperature 0; 15 min on a Radeon RX 5500 XT),
measured before *Night Ferry* joined the set, on its 112 *Sunday Caller* lines:

| Category | Labelled | Found | False alarms | Precision | Recall |
|---|---|---|---|---|---|
| address | 9 | 6 | 13 | 32% | 67% |
| omission | 5 | 0 | 3 | 0% | 0% |
| addition | 4 | 2 | 0 | 100% | 50% |
| mistranslation | 7 | 1 | 20 | 5% | 14% |
| tone | 4 | 0 | 4 | 0% | 0% |

27 of the 112 correct lines were flagged. An 8B local model is not good enough for this job: it labelled the
informal lines of a whole scene as formal, and most of its mistranslation reports are correct, literal
translations (`vödröt` for "bucket"). The deterministic checks are the reliable part. The model checks only report
and never rewrite, so their output is a reading list for a human reviewer. `translation-qa eval --json` lists every
missed problem and false alarm per line. Larger models have not been measured yet; the same set and report allow a
direct comparison.

## Configuration

Environment variables, names only; keys are kept outside the repository.

| Variable | Used by |
|---|---|
| `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_SERIAL` | CI: Unity licence activation (see [docs/CI.md](docs/CI.md)) |
| `CLOUDFLARE_API_TOKEN` | `ci/deploy-web.sh`, when there is no wrangler login |
| `OLLAMA_HOST` | translation-qa and story-gen: address of the Ollama server |
| `GROQ_API_KEY` | translation-qa and story-gen: key for Groq-hosted models (optional) |
| `ANTHROPIC_API_KEY` | story-gen: key for Claude through the Anthropic API (optional) |
| `OPENAI_API_KEY` | story-gen: default key variable for an OpenAI-compatible `--base-url` (optional) |
| `BRAVE_API_KEY` | story-gen: web search for a story's distinctive clauses (optional) |
| `INKLECATE`, `INKLECATE_DIR` | story-gen and `ci/story-gen.sh`: where the Ink compiler is |

## Own work and third-party parts

**Author's own work:** the design of the pipeline, the package and the demo code, the tests, the CI setup, the
translation QA and story generator tools, the edits to the demo story and its Hungarian translation.

**AI assistance:** the project was built with an AI coding assistant (Claude Code), which wrote code, tests and
documentation under the author's direction; the author made the decisions and reviewed and tested the result.
The demo story, *The Sunday Caller*, was also drafted with the assistant under the author's direction, then edited
by the author. The translation QA tool's model only reports problems; it never writes a translation. The story
generator ([tools/story-gen](tools/story-gen)) makes a model's part explicit: a generated story records the model,
the brief and the date in its header ([ADR 0010](docs/adr/0010-story-generator-gated-by-the-pipeline.md)). The
demo's second story, *Night Ferry*, is such a generated story (`claude-opus-5-5` through the Anthropic API, from
[briefs/night-ferry.toml](tools/story-gen/briefs/night-ferry.toml), a brief the AI assistant drafted and the author
reviewed). Four lines were edited by hand afterwards by the assistant at the author's request; the header says so.
Its Hungarian translation was drafted by the AI coding assistant at the author's request and reviewed by the
author; it passes the pipeline's checks and is part of the QA golden set.

**Third-party parts**, each under its own licence:

| Part | Author | Licence |
|---|---|---|
| [Ink](https://github.com/inkle/ink) and its [Unity integration](https://github.com/inkle/ink-unity-integration) | inkle | MIT |
| Unity Localization, TextMeshPro, uGUI, Input System, Addressables | Unity Technologies | Unity Companion License |
| [Atkinson Hyperlegible Next](https://github.com/googlefonts/atkinson-hyperlegible-next) font | The Atkinson Hyperlegible Next Project Authors (Braille Institute) | SIL OFL 1.1 ([OFL.txt](Assets/Demo/Fonts/AtkinsonHyperlegibleNext/OFL.txt)) |
| [GameCI](https://game.ci) actions and Docker images (CI only) | GameCI | MIT |

The demo has no graphics or music beyond the font.

## Licence

Code: MIT, see [LICENSE](LICENSE). The demo stories and their translations: CC BY-NC 4.0, see
[LICENSE-STORY.md](LICENSE-STORY.md), which lists the files it covers.
Third-party parts keep their own licences (above).

## Author

Armand Viktor Bozsik
