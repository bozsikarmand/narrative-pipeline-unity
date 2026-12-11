**English** · [Magyar](DESIGN.hu.md)

# Design overview

High-level design of the pipeline: the problem, the goals, the architecture and the rules that hold it together.
Individual decisions, with the alternatives that were considered, are in [adr/](adr/README.md).
The step-by-step implementation order is in [PLAN.md](PLAN.md).

## Problem

In a text-heavy narrative game, the script is the content. It changes until late in production, it is translated
while it still changes, and a single line that overflows its box or loses a variable in translation breaks the game
for every player in that language. Typical failure modes:

- A writer edits a line and its translation silently disappears, or worse, stays attached to the old meaning.
- A translator works from a spreadsheet with no context: who speaks, to whom, in which scene, under what length limit.
- A translated line is longer than the source and overflows the dialogue box, but only at a larger text size.
- A branch is never played before release, so its dead end or missing key is found by players.

The project builds the text pipeline that prevents these, around a short playable demo story.

## Goals

1. **Writers write plain text.** The story is an Ink file; the pipeline adds what it needs (line keys) without
   asking the writer to manage identifiers.
2. **Translations survive editing.** Every line has a stable key. Changing a source line keeps its translation and
   marks it for review; removing a line retires its translation.
3. **Translators get standard tools and full context.** PO files open in Poedit; each entry carries the speaker,
   scene, previous line, choice flag and length limit.
4. **Problems are caught by machines, before players.** Keys, placeholders, rich-text tags, length limits, rendering
   at every text size in every language, and every branch of the story are checked automatically, locally and in CI.
5. **Accessible reading by default.** Text speed, text size, high contrast and full keyboard or controller play;
   the checks measure the text at the same sizes the player can choose.
6. **Every step runs from the command line.** No step needs a person to click through the editor.

## Non-goals

- A dialogue editor or node graph. Ink and its editor (Inky) already do this well.
- Voice-over, audio or lip-sync pipelines.
- Machine translation. The AI tool only reports problems; it never writes a translation.
- Cloud services. Everything, including the optional language model, can run offline.
- Graphics and music beyond a font; the demo exists to exercise the pipeline.

## Constraints

- **Unity 6 (6000.6), Built-in render pipeline**, with the Unity Localization package; WebGL must work, because the
  demo is meant to be played in a browser.
- **Ink is not on the Unity registry**, so the package depends on a git URL.
- **One Unity Personal licence in CI**, on free runners (GitHub Actions and GitLab CI). Jobs must not need a second
  licence activation at the same time.
- **Small team, small budget**: no paid tools, and the translation QA must run on a laptop (local Ollama) or a free
  hosted model.

## Architecture

```mermaid
flowchart TB
    subgraph Package["UPM package: dev.armands.narrative-pipeline"]
        subgraph Runtime["Runtime (player builds)"]
            session["DialogueSession<br/>engine-independent Ink stepping, keys, speaker"]
            runner["DialogueRunner / DialoguePresenter<br/>UI, input, text reveal, settings"]
            localizer["StringTableLineLocalizer<br/>key → translated text, fallback to source"]
            explorer["StoryExplorer<br/>visits every branch"]
            render["RenderCheck<br/>TMP measurement"]
        end
        subgraph Editor["Editor (batch mode, CI)"]
            tagger["InkLineTagger<br/>writes #id: keys"]
            po["PoDocument / PoCatalog<br/>export, merge, import"]
            checks["LocalizationChecks / PlaythroughChecks"]
        end
    end
    subgraph Tools["tools/translation-qa (Python, no Unity)"]
        qa["rule checks + optional LLM checks, eval"]
    end
    tagger --> po
    po --> checks
    checks --> render
    checks --> explorer
    explorer --> session
    runner --> session
    runner --> localizer
    po -. ".po files" .-> qa
```

Three parts, each usable on its own:

| Part | Runs where | Depends on |
|---|---|---|
| **Runtime** | player builds, PlayMode tests | Ink runtime, Unity Localization, TextMeshPro, Input System |
| **Editor** | Unity editor and batch mode | Runtime, Ink compiler |
| **translation-qa** | any machine with Python | standard library only; an OpenAI-compatible model is optional |

Design rules inside the package:

- **The story logic does not know about Unity.** `DialogueSession` and `StoryExplorer` work on the Ink runtime alone,
  so the same traversal runs in editor checks, PlayMode tests and the player.
- **One UI source.** `DefaultDialogueUI` builds the dialogue UI in code; the demo prefabs are generated from it and
  the render check measures that same prefab. A layout change cannot leave the check measuring a stale copy.
- **The player degrades, the checks fail.** At runtime a missing translation falls back to the source text and
  raises an event, so a player never sees a blank line. In the checks the same condition is an error.

## Data and sources of truth

Each piece of data has exactly one place where people edit it. Everything else is generated and checked for
freshness in CI.

| Data | Edited in | Generated from it | Freshness check |
|---|---|---|---|
| Source text, structure, speakers, limits | `Assets/Demo/Story/story.ink` (writer) | `story.json` (compiler) | `InkStoryCompiler -check` |
| Line keys | written once into `story.ink` (tagger) | — | `InkLineTagger -check` |
| Translation templates | — | `localization/<story>/<story>.pot`, `ui/ui.pot` (export) | `Export -check` |
| Translations | `localization/<lang>.po` (translator) | String Tables (import) | `LocalizationChecks` |
| UI strings (menu, speaker names) | `localization/ui/<lang>.po` | String Tables (import) | `LocalizationChecks` |
| QA rules (register, glossary) | `localization/qa/<lang>.toml` | — | `translation-qa check` |

Nobody edits a String Table by hand: the import overwrites it. See [ADR 0003](adr/0003-po-as-translation-source-of-truth.md).

## Quality gates

Each check runs as close as possible to where the problem is introduced, and all of them run in CI on every push.

| Check | Catches | Runs in |
|---|---|---|
| Tagger `-check` | lines without a key, duplicate keys across files | `LocalizationChecks` (EditMode test) |
| Compiler `-check` | `story.json` older than `story.ink` | `LocalizationChecks` |
| Export `-check` | `.pot`/`.po` not regenerated after a source change | `LocalizationChecks` |
| `TranslationChecks` | missing or extra `{variables}` and rich-text tags, bad tag nesting, `#maxlen:` overruns, untranslated and fuzzy counts | `LocalizationChecks` |
| `RenderCheck` | overflow at 1×, 1.25× and 1.5× text size, missing glyphs, empty text, in every locale | `LocalizationChecks`, `PlaythroughChecks` |
| `StoryExplorer` | dead ends, loops with no way out, unreachable lines, Ink runtime errors, unkeyed lines on any branch | `PlaythroughChecks` (EditMode test) |
| Boot scene playthrough | every ending of every story playable with the keyboard only, through the story menu; language switch through the menu | PlayMode test |
| `translation-qa` rules | glossary and name consistency (with Hungarian suffixes), numbers, punctuation, untranslated text | separate CI job, no Unity licence |
| `translation-qa` model checks | wrong form of address, omissions, additions, mistranslation, tone | on demand, measured on a golden set |

## Risks and known limitations

| Risk or limitation | Mitigation |
|---|---|
| Ink allows several texts on one source line (`{a\|b}`, text before a divert), which one key cannot cover. | Writing conventions in the package README; the tagger warns, and the explorer reports a line with several keys. |
| A placeholder cannot carry a Hungarian suffix (`{caller_name}` + *-t*). | Writing rule: translations put the name where it needs no suffix. A grammar-aware placeholder system is out of scope. |
| The render check measures `{variables}` with a sample value, not every possible value. | The sample is deliberately wide; variables with long values need their own `#maxlen:`. |
| Model-assisted QA is not deterministic and can raise false alarms. | Temperature 0, an on-disk answer cache, labels instead of free-form judgements where possible, and measured precision and recall per category. The model never edits text. |
| The editor never unloads String Tables, the player does, so some localization bugs only appear in builds. | Local WebGL trial before release; the bug found this way has a regression test. |
| Unity 6.6 is not an LTS release. | The move to 6.7 LTS is planned as a single commit (editor, project version, CI image). |

## Decision records

Decisions that shaped the design are recorded one per file in [adr/](adr/README.md), with the alternatives that were
considered and the consequences that followed.
