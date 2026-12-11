**English** · [Magyar](WRITING.hu.md)

# Writing and translating the demo story

The steps from an empty `.ink` file to a story that plays in every language. Each step has a menu
item under *Tools → Narrative Pipeline* and a batch-mode entry point for CI.

## 1. Write

Write the story in `Assets/Demo/Story/story.ink`. One `.ink` file is the master; others can be `INCLUDE`d.

```ink
-> harbour

== harbour ==
The fog has not lifted for three days. #speaker:narrator
You're late. #speaker:harbour_master #screenshot
* [Apologise]
    -> apology
* [Say nothing #maxlen:40]
    -> silence
```

- **Speaker:** `#speaker:<id>`, lower case with underscores. The id becomes a UI string (`speaker.harbour_master`,
  shown as "Harbour master" until it is translated). `narrator` has no name plate.
- **Endings:** reach `-> END`, and name the ending with `#ending:<name>` on its last line. The demo needs at least two.
- **Screenshots:** `#screenshot` on a line puts a picture of it, in every language, into `artifacts/screenshots/`.
- **Length limit:** `#maxlen:<n>` on a line, or inside a choice's brackets, when its translation must stay short.
- Follow the tagger's writing conventions in the package README (*Line keys*): one text per line, divert on its own line.

**More than one story.** Every master `.ink` in `Assets/Demo/Story/` is a story of its own. With two or more, the demo
opens with a story menu, and the end screen offers *Choose another story* next to *Play again*.

- **Title:** a global tag above the first line of content, `# title: The Sunday Caller`. It is the story's name in the
  menu and becomes a UI string, `story.title.<file name>`, so it is translated with the rest of the UI. A story
  without one is listed by its file name.
- **Knot names are project-wide:** line keys come from knot names, so two stories must not share a knot name. The
  story generator's `--knot-prefix ferry` gives every knot of a generated story the same prefix (`ferry_boarding`).

## 2. Key

*Add Missing Ink Line Keys* writes an `#id:<knot>_<nnn>` tag on every line and choice that has none.
Keys are never renumbered: rewriting a line keeps its key, so its translation is kept and marked for review.

## 3. Compile and wire

- *Compile Ink Stories* writes `story.json` next to the `.ink`. In the Editor the Ink package also does this on save,
  but batch mode needs the menu item.
- *Tools → Narrative Pipeline Demo → Rebuild Demo Assets* points the Boot scene at every compiled story,
  `story.json` first.

## 4. Export for translation

*Export Strings* writes one catalog per story and one for the UI, and merges them into the `.po` files:

| Catalog | Template | Translation | Contents |
|---|---|---|---|
| Story (one per master `.ink`) | `localization/<story>/<story>.pot` | `localization/<story>/<lang>.po` | every line and choice of that story, including its `INCLUDE`d files |
| UI | `localization/ui/ui.pot` | `localization/ui/<lang>.po` | settings menu, story menu and titles, end screen, speaker names |

A new language: `-executeMethod NarrativePipeline.Editor.LocalizationCommands.AddLanguageFromCommandLine -lang <code>`.
This creates the locale, its String Tables and an empty `.po` file for every catalog.

Each story is translated, reviewed and diffed on its own file; all of them still fill the one `Dialogue` String Table
collection, so the game does not change. `-singleCatalog` puts every story in `localization/dialogue.pot` instead.

## 5. Translate

Open each `<lang>.po` in Poedit (or any PO editor). The context column holds the line key. Translator comments show
the speaker, the scene, the previous line, whether the text is a choice, and any length limit.
Entries marked *fuzzy* (needs review) are not imported until the translator clears the mark.

## 6. Import and check

1. *Import Translations into String Tables* fills the `Dialogue` and `UI` collections from the `.po` files.
   Keys that left the story are removed from every table.
2. *Run Localization Checks* checks keys, up-to-date files, placeholders and tags, length limits, and that every string
   fits the dialogue box at every text size in every language.
3. *Run Playthrough Checks* plays every branch. It reports dead ends, loops with no way out and unreachable lines,
   then writes `artifacts/playthrough.md` and the screenshots.
4. The tests do the same in CI, and `BootScenePlaythroughTests` plays every ending of the Boot scene with the
   keyboard only, then switches the language through the settings menu and plays every ending again, checking that
   each line on screen is the Hungarian one.
