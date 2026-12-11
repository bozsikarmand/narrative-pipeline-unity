**English** · [Magyar](PLAN.hu.md)

# narrative-pipeline-unity: implementation plan

Status: 2026-12-03. Editor: **Unity 6.6.11f1** (not LTS). The project moves to **6.7 LTS** when it is released
(decided 2026-12-03; 6.3 LTS was the alternative). GameCI images (`unityci/editor:ubuntu-<ver>-<module>-4`) exist for both.

## Environment (development machine, 2026-12-03)

| Item | State | Action |
|---|---|---|
| Ubuntu 26.04.1 LTS | Unity officially supports only 22.04/24.04 | If the Editor fails to start, fall back to an Ubuntu 24.04 distrobox |
| Unity Hub | installed (`/usr/bin/unityhub`) | — |
| Unity CLI 1.2.0 | installed (`~/.local/bin/unity`, author's machine only) | build, test and project creation from the command line; the README uses the standard `Unity -batchmode` command line instead |
| Unity Editor 6000.6.11f1 | installed: Web, Linux IL2CPP, Windows Mono | — |
| Licence | Unity Personal, active | stored separately as a CI secret for GameCI |
| GPU: Radeon RX 5500 (Mesa) | fine | — |
| .NET SDK | missing | `dotnet-sdk-8.0` or newer, for the IDE only (VS Code C# Dev Kit) |
| Python 3.14, git, gh | present | `uv` for the AI QA tool |
| Ollama | missing | only for step 8 (or a free Groq key) |

## Repository layout

The repository root is the sample project. The package is an embedded UPM package, so it can also be installed on its
own from a git URL (`...git?path=Packages/dev.armands.narrative-pipeline`).

```
narrative-pipeline-unity/
├─ Assets/
│  ├─ Demo/
│  │  ├─ Story/            story.ink (+ compiled .json), the author's text
│  │  ├─ Localization/     String Tables (en, hu), Locale assets
│  │  ├─ Fonts/            TMP font assets (Latin Extended: ő, ű), fallback chain
│  │  ├─ UI/               text-first dialogue prefab, settings menu
│  │  ├─ Scenes/           Boot, Story
│  │  └─ ThirdParty/       CC0 assets + LICENSE files (if any)
│  └─ Tests/
│     ├─ EditMode/         Demo.Tests.EditMode.asmdef
│     └─ PlayMode/         Demo.Tests.PlayMode.asmdef (playthroughs, screenshots)
├─ Packages/
│  ├─ manifest.json
│  └─ dev.armands.narrative-pipeline/
│     ├─ package.json
│     ├─ Runtime/          NarrativePipeline.Runtime.asmdef
│     │  ├─ DialogueRunner.cs        steps the Ink Story, raises events
│     │  ├─ LineKey.cs               #id: tag parsing, speaker/scene metadata
│     │  ├─ LocalizedLineProvider.cs Localization StringTable lookup + fallback
│     │  └─ Accessibility/           text speed, text size, contrast, instant text
│     ├─ Editor/           NarrativePipeline.Editor.asmdef
│     │  ├─ InkLineTagger.cs         writes missing #id: tags into the .ink source
│     │  ├─ PoExporter.cs / PoImporter.cs
│     │  ├─ XliffBridge.cs           builds on the Localization package's XLIFF support
│     │  ├─ Validation/
│     │  │  ├─ PlaceholderCheck.cs   {0}, <i>, Ink tags match
│     │  │  └─ RenderCheck.cs        TMP render: overflow, missing glyph, missing key
│     │  └─ Cli.cs                   -executeMethod entry points for CI
│     ├─ Tests/
│     │  ├─ Editor/        unit tests (tagger, PO round-trip, placeholders)
│     │  └─ Runtime/       runner tests with a small fixture story
│     ├─ Samples~/Minimal/ minimal sample for the package
│     ├─ README.md, CHANGELOG.md, LICENSE.md
├─ tools/translation-qa/   Python (uv): offline AI translation QA
│  ├─ pyproject.toml
│  ├─ src/translation_qa/  po_reader, glossary, checks, llm_client (OpenAI-compatible: Ollama/Groq)
│  ├─ golden/              deliberately broken translations + labels (JSONL)
│  ├─ glossary.yaml
│  └─ tests/
├─ localization/           PO files (story/, night_ferry/, ui/): the source of truth for translation
├─ .github/workflows/
│  ├─ test.yml             GameCI unity-test-runner (EditMode + PlayMode), report artifact
│  ├─ build.yml            GameCI unity-builder: Win64, Linux64, WebGL
│  └─ qa.yml               translation-qa pytest + golden eval (the parts without an LLM)
├─ ProjectSettings/
├─ docs/                   PLAN.md, WRITING.md, CI.md, architecture, screenshots
├─ .gitignore (Unity), .gitattributes, .editorconfig
└─ README.md               Mermaid diagram, own work vs. third-party assets, role of the AI assistant
```

The layout above is the original plan. File names changed during implementation; the package README describes what exists.

## Steps

Every step ends with green CI and a commit. ✋ marks the author's own work (writing and translation).

### 0. Environment
1. ✅ Hub, Unity CLI, Editor 6.6.11f1, Personal licence.
2. ✅ Modules: Web, Linux IL2CPP, Windows Mono. ✅ Smoke test: a project is created in batch mode, the Linux build succeeds.
3. If Ubuntu 26.04 causes trouble: an Ubuntu 24.04 distrobox image with Hub + Editor inside.
4. `dotnet-sdk`, VS Code C# Dev Kit + Unity extension.

### 1. Skeleton and CI backbone
1. ✅ New empty Built-in project at the repository root (`Unity -batchmode -createProject`, because the CLI only offers a
   URP template), with a Boot scene in the build list.
2. ✅ Packages in `manifest.json`: `com.unity.localization`, `com.unity.ugui` (includes TMP), `com.unity.inputsystem`,
   `com.unity.test-framework`, Ink: `https://github.com/inkle/ink-unity-integration.git#upm`.
3. ✅ Embedded package + asmdefs, one trivial EditMode and one PlayMode test.
4. ✅ `git init` (no LFS for now: few binary assets are expected), `.gitignore`, `.gitattributes`.
   ✅ GitHub and GitLab repositories, remotes `origin` and `gitlab`.
5. ✅ GameCI licence with the author's own Unity account (decided 2026-12-03). GitHub: `UNITY_LICENSE`, `UNITY_EMAIL`,
   `UNITY_PASSWORD`; GitLab: `UNITY_SERIAL`, `UNITY_EMAIL`, `UNITY_PASSWORD` (masked + protected). Steps: [CI.md](CI.md).
6. ✅ `test.yml` (GitHub) and `.gitlab-ci.yml` (GitLab) green (2026-12-03, `f6e112d`), with a Library cache.
   Locally the same: `unity test`.
7. When 6.7 LTS is released: `unity install`, project upgrade, `ProjectVersion.txt` and CI image version in one commit.

### 2. Ink runner and stable keys
1. ✅ Key scheme: every line and choice has an `#id:<knot>_<nnn>` tag; speaker `#speaker:`, scene = the key's prefix.
   Tag placement was measured against the Ink compiler (before a divert; inside `* [..]` brackets; a mixed choice gets two keys).
2. ✅ `InkLineTagger`: writes missing keys, detects duplicates (across files), warns about mid-line diverts and
   inline alternatives; menu item + `-executeMethod ...InkLineTaggerCommands.RunFromCommandLine [-inkRoot] [-check]`.
3. ✅ `DialogueSession` (engine-independent: Continue/ContinueToText/Choose/ChooseByKey, Save/LoadState, `KeyIssue`)
   and the `DialogueRunner` MonoBehaviour (`LineShown`, `ChoicesShown`, `Ended`).
4. ✅ Tests: tagger rules, session, runner (PlayMode), and an integration test: the tagged fixture compiles, and every
   line and choice on every branch carries exactly one known key.
5. ✅ `-check` is part of the step 4 `LocalizationChecks` run (an EditMode test in CI).

### 3. Localization pipeline: extraction and import
1. ✅ `InkStringExtractor` + a shared `InkLineScanner` (it sees the same lines as the tagger): per key the visible text
   (`{variable}` placeholders kept), speaker, scene, previous line, `#maxlen:`, source location.
2. ✅ `PoDocument` (reader/writer, escapes, multi-line strings, flags, `#|`, `#~`) and `PoCatalog`: builds the `.pot`,
   msgmerge-style merge (changed source → fuzzy + previous msgid; removed key → obsolete).
3. ✅ `StringTableSync`: source table from the .ink (+ context as `Comment` metadata), translations from the `.po`;
   empty and fuzzy entries are skipped. `LocalizationProject`: creates settings, locales and the collection.
   Commands: Export (`-check`), Import, XLIFF 1.2.
4. ✅ Runtime: `StringTableLineLocalizer` (from a loaded table, WebGL-safe; `{variable}` filled from Ink variables;
   a missing entry falls back to the Ink text and raises an event).
5. ✅ Tests: PO round-trip, extraction, merge, table sync, and a full in-memory round trip
   (source → pot → po → table → Hungarian run). A CLI trial run with real assets (export, tag, import, XLIFF);
   the trial assets were removed afterwards.
6. The real `Dialogue` collection and `localization/dialogue.pot` are created with the story (step 7);
   ✅ `Export -check` runs as part of the step 4 `LocalizationChecks`.

### 4. Checks: placeholders and rendering
1. ✅ `TranslationChecks`: the multiset of `{variable}`s and rich-text tags must match between source and translation,
   wrong tag nesting, `#maxlen:` (visible characters), leading/trailing whitespace (warning); per catalog: stale msgid,
   untranslated and fuzzy counts.
2. ✅ `RenderCheck` (EditMode, also runs in batch mode): instantiates the real `DialogueBoxView` prefab and measures
   every string at every text-size step (1×, 1.25×, 1.5×) (`GetPreferredValues` against the box height), missing glyphs
   (`HasCharacters` with the fallback chain), empty text; a wide sample text stands in for `{variable}`s.
3. ✅ `LocalizationChecks`: keys (tagger `-check`) + up-to-date `.pot`/`.po` (`Export -check`) + translations + rendering;
   menu item and `-executeMethod NarrativePipeline.Editor.LocalizationChecks.RunFromCommandLine [-dialogueView ...]`.
4. ✅ Demo assets: Atkinson Hyperlegible Next SDF font (OFL), TMP Essentials, `DialogueBox.prefab` (`DemoAssetBuilder`).
5. ✅ Acceptance test (`Assets/Tests/EditMode/DemoContentTests`): a deliberately too long Hungarian line → red, a normal
   line → green; the Hungarian accented letters are in the font. The project's whole content runs through
   `LocalizationChecks` here too.
   Decision: an EditMode test instead of a separate `loc-check` CI job, so no second licence activation is needed.
   The first real run caught a bug: the choice button did not fit at 1.5× (76 → 96 px).

### 5. Automated playthrough tests
1. ✅ `StoryExplorer` (runtime, engine-independent): depth-first traversal of every choice point (`state.ToJson()`
   save/restore). Reports dead ends (no choices but no END), Ink runtime errors, empty or unkeyed text, loops with no way
   out (state graph, backward reachability) and lines or choices unreachable compared with the source.
   Loop protection: a state key (offered choices + variables), depth and state limits.
   Endings: the `#ending:` tag or the last line's key, with a count and the shortest path.
2. ✅ `PlaythroughChecks` (editor): compiles the master `.ink` files from source (with `INCLUDE`s), explores them, runs
   every line and choice in every language from the String Table (with `{variable}`s filled in) through `RenderCheck`,
   writes a PNG per language for `#screenshot` lines and an `artifacts/playthrough.md` report.
   Menu item and `-executeMethod NarrativePipeline.Editor.PlaythroughChecks.RunFromCommandLine`.
3. ✅ Screenshots: `ViewCapture` (camera + Screen Space - Camera canvas → RenderTexture). Under `-nographics` there is no
   graphics device (`Null`) and the test skips the picture; without it (OpenGLCore) the picture is correct.
   CI produces pictures on both hosts: GameCI (GitHub) on OpenGLCore, GitLab under `xvfb-run` on OpenGLCore;
   the PNGs are in the artifacts.
4. ✅ NUnit report (CI artifact) + `artifacts/playthrough.md` + `artifacts/screenshots/<locale>/<key>.png`.
5. ✅ Tests: the explorer with fixture stories, `ViewCapture` in PlayMode, `DemoPlaythroughTests` at project level.
   Decision: the project's playthrough test is an EditMode test because it uses editor APIs (String Table collection,
   prefab, compiler); the explorer is engine-independent and runs the same in PlayMode.
   Trial run with a temporary bilingual story: 2 endings, a Hungarian screenshot with a filled-in variable; the deliberate
   dead end and the unreachable scene were reported. The trial assets were deleted afterwards.
6. ✅ Side effect fixed: measuring and drawing wrote glyphs into the dynamic font asset (git noise). `DynamicFontGuard`
   clears disposable dynamic fonts afterwards.

### 6. UI and accessibility
1. ✅ Text-first dialogue UI (TMP): dialogue box with the choices above it, settings button, click-to-continue backdrop.
   One source builds it: `DefaultDialogueUI` creates it in code, the demo prefabs are generated from it
   (`DemoAssetBuilder`), and the tests use it too. The Boot scene is generated as well (camera, canvas,
   Input System event system, logic).
2. ✅ `DialoguePresenter`: typewriter effect (`TextReveal`, the first press finishes it), continue (Space, Enter, A button,
   click), choices with arrows / d-pad / 1–9 / mouse. Mouse hover also moves the focus.
   Guards against double steps: no continue in the same frame after a choice or after closing the menu, and while the
   continue button is held the newly shown choices take no input (A and Enter are also the UI submit).
3. ✅ Settings menu (Esc / Start; `OptionStepper` rows, left–right): text speed (slow, normal, fast, instant),
   text size (100/125/150%, the same steps as the render check), high contrast (black and white, yellow focus),
   language. A clearly visible focus frame (`SelectionOutline`), saved in PlayerPrefs (`ReaderSettings`).
4. ✅ `LocalizedDialogue`: the bridge to Unity Localization. Locale list, saved locale, asynchronous loading of the
   `Dialogue` table (WebGL-safe); menu texts from the `UI` table. Without Localization settings the Ink text is shown.
5. ✅ PlayMode tests with virtual devices (`InputTestFixture`): a full playthrough with the keyboard only and with a
   controller only, choosing by number keys, operating the menu by keyboard, instant text.
   The tests caught two real bugs: the menu rows' events were not wired for UI built in code, and the A button
   finished the line and picked the first choice in the same press.
6. ✅ Keyboard playthrough of the real Boot scene: `BootScenePlaythroughTests` (built in step 7, waiting for the story).

### 7. The story ✋
1. ✋ The author writes it in English in Ink (5–8 minutes, 2–3 choices, at least two endings).
2. Tagger → `dialogue.pot` + `ui/ui.pot` → ✋ Hungarian translation (Poedit) → import → render and playthrough tests in
   both languages. Step by step: [WRITING.md](WRITING.md).
   Prepared (✅): the `hu` locale (`AddLanguage`), the `UI` collection and catalog (menu, end screen, speaker names under
   `speaker.<id>` keys), *Compile Ink Stories* + a stale-JSON check, the Boot scene gets `story.json` from
   *Rebuild Demo Assets*, an end screen with a *Play again* button, orphaned table values removed on import.
   `BootScenePlaythroughTests`: every ending with the keyboard only, then a language switch through the menu and a check
   of the Hungarian lines. Everything was green with a temporary trial story; until the story exists the test is skipped.
3. Graphics only if needed: CC0 (Kenney), licence in `ThirdParty/` and in the README.

### 8. AI translation QA (`tools/translation-qa`)
1. ✅ PO reader with the exporter's translator context (speaker, scene, previous line, choice, length limit).
   No runtime dependencies (standard library only); configuration in TOML (`localization/qa/<lang>.toml`)
   instead of the YAML first planned, because `tomllib` is built in.
2. ✅ Deterministic checks first: glossary (English inflections, Hungarian suffixes and the lengthened final vowel,
   *Vera → Verát*), names, placeholders, length limit, numbers, question/exclamation marks, untranslated text.
3. ✅ Model checks through an OpenAI-compatible client (local Ollama, free Groq, or any compatible server):
   - form of address (tegezés/magázás): the model only labels each line; a rule compares the label with the
     register configured per speaker and scene, or with the speaker's usual form;
   - omission, addition, mistranslation and tone, reviewed scene by scene with a one-sentence explanation.
   Temperature 0 and an on-disk answer cache, so runs are repeatable. JSON and Markdown reports; translations are
   never rewritten.
4. ✅ `eval` command: precision/recall per category on a labelled golden set (JSONL), false alarms on correct lines.
5. ✅ CI on both hosts (`ci/translation-qa.sh`, no Unity licence needed): unit tests with a fake model client, then the
   deterministic checks on every `.po`; reports in the artifacts.
6. ✅ With the final story and its translation: the register (with per-key overrides) and glossary in
   `localization/qa/hu.toml`; the golden set (195 correct lines of both stories, 43 labelled broken variants, rebuilt and checked
   in CI); a `qwen3:8b` run and the measured table in the README. Larger models are not measured: the set and the per-line
   `--json` report are ready for a comparison run.

### 9. Builds and demo
1. ✅ `DemoBuild` (editor): builds the Addressables content first (the Localization string tables live there) instead
   of relying on the per-machine "build with player" preference, then the player. WebGL: Gzip with the JavaScript
   decompression fallback, so it plays on hosts that send no `Content-Encoding` header (itch.io). `-development`
   gives a development build with full stack traces. Menu items and
   `-buildTarget <name> -executeMethod NarrativePipelineDemo.Editor.DemoBuild.BuildFromCommandLine -customBuildTarget <target>`.
   Unity must start on the target platform: a switch inside the same run recompiles the scripts too late, and the
   Addressables step fails ("Unable to build with the current configuration"); the script now says so instead.
2. ✅ `build.yml` (GitHub): GameCI `unity-builder` for WebGL, StandaloneLinux64, StandaloneWindows64, one licence seat
   at a time; on demand and for `v*` tags. GitLab keeps to tests.
3. ✅ Local WebGL trial with the sample story (not committed): tables load from Addressables, the font renders,
   mouse and keyboard work. It found a real bug: switching language threw a `NullReferenceException`, because the
   player unloads the previous locale's tables and the UI table arrived first and redrew the line with the
   unloaded dialogue table. The editor never unloads tables, so the PlayMode test could not see it. Fixed in
   `StringTableLineLocalizer` (an unloaded table falls back to the source text) and `LocalizedDialogue` (the UI
   table waits for the dialogue table, so both switch at once), with a regression test.
4. ✅ WebGL deployment: [narrative.armands.dev](https://narrative.armands.dev), a Cloudflare Worker with static assets
   (`deploy/web/wrangler.toml`, `ci/deploy-web.sh`), linked from the labs.armands.dev experiment cards.
5. ✅ Acceptance: every ending can be played in English and Hungarian, with the keyboard too.
   ✅ Automated in the WebGL build: `ci/webgl-acceptance.sh` plays all 12 endings in a headless Chromium with the
   keyboard only and checks every line and choice on screen against the PO catalogs (764), with screenshots.
   By hand: the author looked over the screenshots of the deployed site (readability, layout, tone), 2026-12-08.

### 10. Documentation
1. ✅ README: Mermaid diagram (script → keys → PO → translation → import → render check → playthrough test → build),
   installation from a git URL (with the Ink integration, which is not on the Unity registry), command line table.
   The AI QA measurement table holds the `qwen3:8b` run (step 8.6).
2. ✅ "Own work and third-party parts" section: the system, code, tests, story text and translation are the author's own;
   Ink, the Unity packages, the font and GameCI are third-party, with licences; the role of the AI assistant.

### 11. Story generator (`tools/story-gen`)
Design and alternatives: [ADR 0010](adr/0010-story-generator-gated-by-the-pipeline.md).
1. ✅ Brief format (TOML) with required beats, and a sample brief; the Ink conventions live in the renderer.
2. ✅ Outline step: scene graph as JSON, validated in code (reachability, endings, branches, beats) before any prose.
3. ✅ Scene step: the model returns lines with a speaker as JSON; code renders Ink with `#speaker:`, `#ending:`,
   `#maxlen:`; keys left to the tagger.
4. Checks without Unity: ✅ structure, length, sentence, repetition and speaker checks, a reviewer call, and a
   repair loop that returns the problems to the model with a round limit; ✅ the finished story is compiled with
   inklecate (a gate, not part of the repair loop: the model returns lines, not Ink).
5. Originality: ✅ a stock-phrase list; ✅ exact-phrase and reworded-sentence web search for distinctive clauses, and a
   plot check by the model (`story-gen originality`, Brave Search API; a finding is a warning).
5a. ✅ Story bible: an optional `secret` in the brief; the model writes the truth, clues, characters' aims and
   ending meanings first; the outline assigns them to scenes, every scene is written with them, and the reviewer
   reports contradictions; ending scenes are also checked against what they mean.
5b. ✅ A second backend: Claude through the Anthropic API (`--llm anthropic`), and `--fallback-llm` to finish a run
   on it when Groq reports its daily limit; the header names every model that wrote part of the story.
6. ✅ Provenance header in the `.ink` (generator version, model, brief hash, date, reviewer); answer cache.
7. ✅ Tests with a fake model client, as in `translation-qa`; CI runs them without a model (`ci/story-gen.sh`).
8. ✅ End to end: brief → story → tagger → export → Hungarian translation (✋) → checks → WebGL build.
   So far: *Night Ferry* (`claude-opus-5-5`, from `briefs/night-ferry.toml` with a story bible, `--knot-prefix ferry`;
   the first version, by `openai/gpt-oss-120b` without a bible, did not add up) is the demo's second story, next to
   *The Sunday Caller*, chosen from a story menu; keyed, exported, compiled with inklecate, checked and played through, and
   built for WebGL. Hungarian translation: drafted by the AI assistant, reviewed by the author, in the golden set.
   README: what is generated, what is the author's, and the measured cost and time of a run (story-gen README,
   *Measured runs*: about 5 minutes, about 30 requests, USD 1.04 on Claude).

## Open decisions
- Package id: decided `dev.armands.narrative-pipeline` (from the domain), 2026-12-08.
- Licence: code MIT; the story text CC BY-NC 4.0 (decided 2026-12-07, `LICENSE-STORY.md`).
- Exchange format: decided PO as primary (Poedit-friendly), XLIFF secondary, 2026-12-08.
- WebGL demo location: decided narrative.armands.dev (2026-12-07), like the other demos on armands.dev subdomains.
- Render pipeline: decided Built-in (simpler, smaller WebGL) over URP, 2026-12-08.
- Story generator (step 11): model or service. Decided 2026-12-08: no fixed choice, `--model` is always given;
  Claude (`claude-opus-5-5`) wrote the demo story and is the `--fallback-llm` for Groq's daily limit, while
  `openai/gpt-oss-120b` on Groq is the free option for drafts. Decided: inklecate compiles generated stories outside Unity.
  Decided: the generated story sits next to the demo story, chosen from a story menu.
