**English** · [Magyar](0001-ink-as-script-format.hu.md)

# 0001. Ink as the script format

- **Status:** Accepted
- **Decided:** 2026-12-03 (`758ed46`, project skeleton)
- **Recorded:** 2026-12-05

**In short:** The story is written in Ink; the pipeline adds the localization layer Ink lacks.

## Context

The demo is a short branching story, written by one writer and translated into at least one language. The script
format decides how the writer works, how changes show up in version control, and how much of the localization layer
has to be built.

Requirements:

- plain text that diffs and merges cleanly in git;
- branching, variables and conditionals without code;
- a runtime that works in Unity player builds, including WebGL;
- an engine-independent runtime, so the story can be played and checked outside a scene;
- free and open source.

## Options considered

| Option | For | Against |
|---|---|---|
| **Ink** (inkle) | Plain text, writer-friendly syntax; Inky editor for writing and testing; compiler and runtime are MIT and run in Unity, including WebGL; the runtime is plain C# with no scene dependency. | No line IDs and no localization support of its own; not on the Unity package registry. |
| **Yarn Spinner** | Unity-first; has line IDs and a localization workflow built in. | Much of the pipeline this project is about would be configuration rather than design. |
| Visual node editors (Articy:draft, Dialogue System for Unity) | Familiar to many narrative designers; rich metadata. | Paid; binary or tool-specific project files that diff poorly; heavier than a short demo needs. |
| A custom format (JSON, YAML, CSV) | Full control. | A parser, a writing tool and branching logic to build and maintain, for a worse writing experience. |

## Decision

Use Ink for the script, with the official Unity integration as a git dependency
(`https://github.com/inkle/ink-unity-integration.git#upm`).

The missing pieces (stable line keys, PO export and import, checks) are what the package adds. That gap is the reason
for the choice: Yarn Spinner would have solved the localization part out of the box, and the project exists to design
and test that layer.

## Consequences

- Line keys are added by the pipeline as Ink tags ([ADR 0002](0002-stable-line-keys-in-source.md)).
- Ink allows constructions that do not map to one translatable string per line (inline alternatives, text before a
  divert). The writing conventions in the package README rule these out, the tagger warns about them, and the
  playthrough checks report any line that ends up with no key or several keys.
- `DialogueSession` and `StoryExplorer` work on the Ink runtime alone, so the same branch traversal runs in editor
  checks, PlayMode tests and the player.
- Installing the package needs two git URLs in `manifest.json` (see the root README).
- Batch mode does not compile Ink on save the way the editor does, so the package has its own compile command with a
  stale-file check.
