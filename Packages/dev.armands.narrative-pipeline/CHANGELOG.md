# Changelog

## [0.1.0] - unreleased
- Package skeleton, assembly definitions, smoke tests.
- Ink line keys: tagger (add/check), `DialogueSession`, `DialogueRunner`.
- Localization: string extraction, PO/POT with msgmerge-style merge, String Table import, XLIFF 1.2 export, runtime localizer.
- Checks: placeholders/tags/length (`TranslationChecks`), TextMeshPro render check (`RenderCheck`), `LocalizationChecks` CLI; `DialogueBoxView`.
- Playthrough: `StoryExplorer` (dead ends, loops without exit, unreachable content, endings), `PlaythroughChecks` CLI with per-locale render check and screenshots, `ViewCapture`, `DialogueBoxView.Show`. `RenderCheck` moved to the runtime assembly.
- UI: `DefaultDialogueUI`, `DialoguePresenter` (typewriter, keyboard/controller/mouse), `SettingsMenuView` with `OptionStepper` rows, `ReaderSettings`, high-contrast `DialogueTheme`, `SelectionOutline`, `LocalizedDialogue`; `ILineLocalizer`.
- Story workflow: `UiText` and a UI string catalog (menu, end screen, speaker names), `AddLanguage`, `InkStoryCompiler` (Compile Ink Stories, stale-JSON check), end screen with Play again, orphan values purged on import.
- `StoryMap`: scene-level branch map (scenes, the choices between them, endings) built during exploration; `playthrough.md` includes it as a Mermaid flowchart.
- Story menu: `StoryOption`, `DialoguePresenter.SetStories`, a menu in the dialogue box when there are two or more
  stories, *Choose another story* on the end screen; story titles from the global `# title:` tag exported as
  `story.title.<id>` UI strings; `DialogueRunner.StartAutomatically`.
- One PO catalog per story (`localization/<story>/<story>.pot` and `<lang>.po`), all filling one String Table
  collection; `InkStoryCompiler.StoryOfFiles` maps `INCLUDE`d files to their story; `-singleCatalog` keeps one catalog.
- Fix: the settings menu's rows link only to each other, so the arrow keys cannot reach the dialogue buttons behind it.
- Fix: after a language change in the settings menu, the dialogue box's first button gets the focus back when the
  menu closes (the redraw had destroyed the focused button, and the keyboard had nothing to act on).
- Fix: switching language in a player build threw a `NullReferenceException` (the previous locale's tables are unloaded); `StringTableLineLocalizer.IsAlive`, and `LocalizedDialogue` applies the UI table together with the dialogue table.
