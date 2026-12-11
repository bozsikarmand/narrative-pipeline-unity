**English** · [Magyar](0008-localizer-tolerates-unloaded-tables.hu.md)

# 0008. Localization survives unloaded String Tables in player builds

- **Status:** Accepted
- **Decided:** 2026-12-03 (`af7e56f`, step 9)
- **Recorded:** 2026-12-05

**In short:** An unloaded String Table falls back to the source text, and the UI and dialogue tables switch language together.

## Context

The first WebGL build threw a `NullReferenceException` when the player switched language. In a player build Unity
Localization unloads the previous locale's String Tables when the locale changes; the editor never does, so every
PlayMode test passed. The two tables loaded asynchronously: the `UI` table arrived first, the menu redrew the current
line, and the line was looked up in the `Dialogue` table that had just been unloaded.

## Options considered

| Option | For | Against |
|---|---|---|
| Keep every locale's tables loaded | No unloaded state at all. | Works against the Localization package's memory model; grows with every language. |
| Load tables synchronously | Simple ordering. | Not possible on WebGL, which has no blocking loads. |
| Catch the exception in the UI | Small change. | Hides the cause; other callers would still fail. |
| **The localizer checks that its table is alive and falls back; the UI waits for the dialogue table** | Correct in every order of arrival; no blank or wrong-language frames. | Two small rules to keep in mind when adding tables. |

## Decision

- `StringTableLineLocalizer` treats an unloaded table as missing and returns the source text, the same fallback as
  for a missing entry.
- `LocalizedDialogue` applies a new `UI` table only after the new `Dialogue` table has arrived, so the menu and the
  dialogue switch language together.

## Consequences

- A regression test reproduces the unloaded-table case in the editor, which otherwise never unloads.
- The rule "the player degrades, the checks fail" ([DESIGN.md](../DESIGN.md)) applies here too: a player sees source
  text for at most a frame, never an exception.
- The lesson is recorded in the plan: localization has to be tried in a real player build before a release, because
  the editor hides this class of bug.
