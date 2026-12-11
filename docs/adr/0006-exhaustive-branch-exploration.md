**English** · [Magyar](0006-exhaustive-branch-exploration.hu.md)

# 0006. Exhaustive branch exploration instead of scripted playthroughs

- **Status:** Accepted
- **Decided:** 2026-12-03 (`2cf7aba`, step 5)
- **Recorded:** 2026-12-05

**In short:** An explorer plays every choice of the story on every push, instead of hand-written test paths.

## Context

A branching story has more paths than anyone replays before a release, and the rarely chosen branches are where dead
ends, broken conditions and untranslated lines hide. The Ink compiler catches syntax and missing diverts, but not a
branch whose condition can never be true, a loop with no way out, or a line that is only wrong in one language.

## Options considered

| Option | For | Against |
|---|---|---|
| Manual playthroughs | Finds problems of feel and pacing. | Slow; coverage depends on discipline; not repeatable per push. |
| Scripted test paths (a list of choices per test) | Simple; documents important routes. | Each path is written by hand and goes stale when the story changes; covers only what someone thought of. |
| Random play (monkey testing) | Cheap; finds crashes. | Coverage is probabilistic; failures are hard to reproduce. |
| **Systematic exploration of every choice** | Every reachable line and choice is visited, in every locale, on every push; no test to maintain per path. | Path count can explode; needs loop protection. Says nothing about feel. |

## Decision

`StoryExplorer` walks the story depth-first. At each choice point it saves the Ink state (`state.ToJson()`), follows
one choice, and restores the state for the next. It reports:

- dead ends (no choices and no `END`), Ink runtime errors, empty text, and lines or choices with no key or several keys;
- loops with no way out (a state graph with backward reachability from the endings);
- lines and choices that exist in the source but are never reached;
- every ending (`#ending:` tag) with how many paths reach it and the shortest one.

Visited states are identified by the offered choices and the variable values, with depth and state limits, so a story
that returns to the same situation is not explored twice.

`PlaythroughChecks` runs the explorer in the editor, localizes every reached line in every locale and passes it to
the render check ([ADR 0004](0004-render-check-with-real-ui.md)). It writes `artifacts/playthrough.md` and a
screenshot per locale for lines tagged `#screenshot`.

On top of this, one scripted PlayMode test plays the real Boot scene to every ending with the keyboard only and
switches the language through the menu: it tests the UI and input, which the explorer does not touch.

## Consequences

- No per-path tests to maintain: a new branch is covered on the next run.
- The explorer is engine-independent (Ink runtime only), so the same code runs in EditMode, PlayMode and the player.
  The project-level check is an EditMode test because it needs editor APIs (String Table collection, prefab, compiler).
- Screenshots need a graphics device: under `-nographics` the picture is skipped; CI renders them on OpenGLCore
  (GameCI on GitHub, `xvfb-run` on GitLab).
- Large stories may hit the state limit; the report then says so instead of passing.
- Exploration proves that every line is reachable, keyed and fits. It does not prove that the story is good: that is
  still a person's job.
