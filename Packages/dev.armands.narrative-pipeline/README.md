# Narrative Pipeline (UPM package)

See the [repository README](../../README.md) for the pipeline overview, the command line and the credits.

Install via git URL. The Ink integration is not on the Unity registry, so add it to `Packages/manifest.json` too:

```json
"com.inkle.ink-unity-integration": "https://github.com/inkle/ink-unity-integration.git#upm",
"dev.armands.narrative-pipeline": "https://github.com/bozsikarmand/narrative-pipeline-unity.git?path=Packages/dev.armands.narrative-pipeline"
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

## Localization (PO round-trip)

```
.ink (keyed) ──Export──▶ localization/<story>/<story>.pot ──merge──▶ localization/<story>/<lang>.po ──(translate, e.g. Poedit)
                                                                                            │
Unity String Table Collection "Dialogue" ◀──────────Import──────────────────────────────────┘   (source locale filled from the .ink)
```

- **Export** (*Tools → Narrative Pipeline → Export Strings*, or `-executeMethod NarrativePipeline.Editor.LocalizationCommands.ExportFromCommandLine`):
  writes one `.pot` per story (a master `.ink` with its `INCLUDE`s; `-singleCatalog` for one `dialogue.pot`), all
  feeding one String Table collection (msgctxt = line key; `#.` comments: choice, speaker, scene, previous line, `#maxlen:`;
  `#:` source file and line) and merges it into every `<lang>.po` like `msgmerge`. A changed source text keeps
  the old translation but marks it `fuzzy` with the previous source text (`#| msgid`); removed keys become obsolete (`#~`).
  With `-check` nothing is written and the exit code is 1 if the files are out of date (for CI).
- **Import** (*Import Translations into String Tables*, or `...ImportFromCommandLine`): creates the Localization
  settings, locales and the `Dialogue` collection if needed, fills the source table from the `.ink`, and each
  `<lang>` table from `<lang>.po`. Untranslated and fuzzy entries are left out, so the source text is shown until
  a translator reviews them. Translator context is stored as a `Comment` on each key.
- **XLIFF 1.2** (*Export XLIFF 1.2*, or `...ExportXliffFromCommandLine`): the Localization package's exporter,
  with the context comments as `<note>`; for tools that prefer XLIFF over PO.
- **UI catalog:** a second catalog, `localization/ui/ui.pot` → `localization/ui/<lang>.po` → collection `UI`, holds the
  settings menu, the end screen and one `speaker.<id>` name per `#speaker:` id in the story (the narrator has none).
  Export and Import handle both catalogs. Keys that leave the source are removed from every locale table on import.
- **Add a language** (`...AddLanguageFromCommandLine -lang hu`): creates the locale, its tables and both empty `.po` files.
- Options: `-inkRoot Assets -poDir localization -collection Dialogue -tablesDir Assets/Demo/Localization -sourceLocale en`.

At runtime, `StringTableLineLocalizer` looks up a line or choice by key in a loaded `StringTable` and fills
`{variable}` placeholders from the Ink story's variables; a missing entry falls back to the Ink text and raises `MissingEntry`.

## Checks (CI)

`LocalizationChecks.Run` (*Tools → Narrative Pipeline → Run Localization Checks*, or
`-executeMethod NarrativePipeline.Editor.LocalizationChecks.RunFromCommandLine [-dialogueView Assets/Demo/UI/DialogueBox.prefab]`,
exit code 1 on errors) runs everything a translation can break:

- **Keys:** every line and choice has exactly one unique key (the tagger in check mode).
- **Files:** the `.pot` and every `.po` are up to date with the `.ink` (`Export -check`).
- **Compiled story:** every `.json` next to a master `.ink` is up to date (*Compile Ink Stories*, or
  `...InkStoryCompiler.CompileAllFromCommandLine [-check]`; the Ink package does not compile in batch mode).
- **Translations** (`TranslationChecks`): the same `{placeholders}` and rich-text tags as the source, properly nested,
  within `#maxlen:` (visible characters only); leading/trailing whitespace differences are warnings, untranslated and
  fuzzy counts are reported per locale.
- **Rendering** (`RenderCheck`): every string, in every locale, is measured in the real `DialogueBoxView` prefab at each
  text-scale step; overflowing text, characters missing from the font (including fallbacks) and empty text are errors.
  Untranslated or fuzzy entries are measured with the source text, since that is what the player sees.

In this project the checks run as an EditMode test (`Assets/Tests/EditMode/DemoContentTests`), so CI covers them without
a second licence activation.

## Playthrough tests

`StoryExplorer.Explore(session)` (runtime, engine-independent) plays every branch depth-first, saving and restoring the Ink
state at each choice point. It reports:

- **dead ends:** the story stops without choices and without `-> END`/`-> DONE`, with the choice path that leads there;
- **loops with no way out:** choice points from which no ending is reachable;
- **Ink runtime errors**, empty keyed text, and lines or choices without exactly one key;
- **unreachable content:** `AddUnreached(lineKeys, choiceKeys)` compares against the keys in the source.

Endings are named by an `#ending:<name>` tag on the path, or else by the last line's key, with a playthrough count and the
shortest path. Loops are detected by a state key (offered choices + global variables), with depth and state limits.

`PlaythroughChecks.Run` (*Tools → Narrative Pipeline → Run Playthrough Checks*, or
`-executeMethod NarrativePipeline.Editor.PlaythroughChecks.RunFromCommandLine [-out artifacts]`):

1. Compiles every master `.ink` file (one that no other file `INCLUDE`s) from source.
2. Explores it.
3. Localizes every line and choice it reaches into every table of the String Table collection, with the real variable
   values filled in.
4. Render-checks all of them.
5. Writes `artifacts/playthrough.md` (endings, shortest paths and a Mermaid map of scenes, choices and endings), plus `artifacts/screenshots/<locale>/<key>.png` for lines tagged `#screenshot`.

Screenshots need a graphics device: under `-nographics` they are skipped with a warning. Use a virtual display
(`xvfb-run`) in CI to get them.

## Dialogue UI and reader settings

`DefaultDialogueUI.Build(canvas, font)` creates a text-first UI: a dialogue box with choices above it, a settings button,
a settings menu and a click-to-continue backdrop. `DialoguePresenter` connects it to a `DialogueRunner`:

| Action | Keyboard | Controller | Mouse |
|---|---|---|---|
| Continue (first press finishes the typewriter) | Space, Enter | A | click |
| Move between choices | arrows | d-pad, stick | hover |
| Pick a choice | Enter, 1–9 | A | click |
| Settings menu | Esc | Start | Settings button |
| Change a setting | ← → , Enter | d-pad, A | click (right click: back) |

Reader settings (`ReaderSettings`, saved in PlayerPrefs):

- **Text speed:** slow, normal, fast, or instant.
- **Text size:** the dialogue box's scale steps, the same ones the render check measures.
- **High contrast:** black and white, with a yellow focus frame.
- **Language.**

The focused control always has a thick frame (`SelectionOutline`). Mouse hover moves the focus, so keyboard and mouse
never disagree.

`LocalizedDialogue` connects the presenter to Unity Localization:

- lists the locales in the menu and applies the saved one;
- loads the `Dialogue` String Table asynchronously, which is safe on WebGL;
- takes the menu texts, the end screen and the speakers' names from the `UI` table (`UiText` holds the English defaults).

When the story ends, the box shows `story.end` and a *Play again* button (`story.restart`) that restarts the story.

**Several stories.** Give the presenter a list of `StoryOption`s (an id and a compiled story) with `SetStories`, or in
the Inspector. With two or more, the box opens with a story menu (`story.choose`, one button per story) instead of
starting a story, and the end screen adds *Choose another story* (`story.menu`). The menu is the dialogue box itself,
so it takes the same keyboard, controller, number-key and mouse input and the same theme. A story's title comes from
its global `# title:` tag; the extractor exports it as the UI string `story.title.<id>`, where the id is the
sanitized file name. Set `DialogueRunner.StartAutomatically` to false when the menu should start the story.
