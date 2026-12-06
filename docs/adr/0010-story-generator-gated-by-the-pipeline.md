# 0010. A story generator whose output is gated by the pipeline

- **Status:** Proposed
- **Decided:** —
- **Recorded:** 2026-12-07

**In short:** A separate tool, `tools/story-gen`, writes an Ink story from a brief with a language model; the existing
checks gate every result, and the story records how it was made.

## Context

The demo story was written with an AI assistant under the author's direction, then edited and translated by the
author. Presenting it as the author's own writing would be inaccurate, and a mixed authorship is hard to state
precisely. The pipeline itself does not depend on who wrote the story: it needs an Ink file that follows its
conventions.

A generator makes the origin of the text explicit and repeatable. It also shows a second use of a language model in
the project, next to translation QA ([ADR 0007](0007-ai-translation-qa-reports-only.md)): there the model only
reports; here it writes, and machines check everything it writes.

## Options considered

| Option | For | Against |
|---|---|---|
| Keep the current story and describe its authorship | No new work. | The text is neither the author's writing nor reproducibly generated; the description stays vague. |
| The author writes a new story alone | Clear authorship. | Time; the project is about the pipeline, not the prose. |
| One-shot generation with a chat model | Fast. | No structure guarantees, no repeatability; the result is checked by hand or not at all. |
| **A generator with a structured process, gated by the pipeline's checks** | Repeatable from a brief; every result is compiled, explored and length-checked; provenance is recorded. | A new tool to build and maintain; quality depends on the model. |

## Decision (proposed)

Build `tools/story-gen`, a Python tool in the style of `translation-qa`: standard library only, any
OpenAI-compatible server, temperature and seed settings, an on-disk answer cache.

1. **Brief** (TOML): premise, tone, target length, characters and speaker ids, number of choices and endings, line
   length limits, and things to avoid (named works, clichés, stereotypes).
2. **Outline:** the model returns a scene graph as JSON. Code validates it before any prose is written: every scene
   reachable, every path ends, the requested number of choices and endings.
3. **Scenes:** written one at a time from the outline and the previous scene, as Ink in the pipeline's conventions
   (`#speaker:`, `#ending:`, `#maxlen:` on choices, one text per line, diverts on their own line). Line keys are
   still written by the tagger.
4. **Repair loop:** compiler errors, `StoryExplorer` issues (dead ends, unreachable lines, missing endings) and
   length overruns go back to the model, for a limited number of rounds. A story that still fails is rejected.
5. **Originality check:** distinctive sentences are searched as exact phrases on the web; a configurable list of
   stock phrases is rejected.
6. **Provenance:** the `.ink` header records the generator version, the model, the brief's hash and the date.

The Hungarian translation stays a human task; the translation QA checks it as before.

## Consequences

- Authorship can be stated exactly: the pipeline and the generator are the author's design; the story text is
  generated from the author's brief and, where edited, the edits are the author's.
- Purely machine-generated text may not be protected by copyright in many jurisdictions, which affects the story
  licence decision.
- The repair loop needs the Ink compiler outside Unity (inklecate) or a batch-mode Unity run; the first is faster,
  the second needs no extra download.
- Small local models wrote poor labels in the translation QA measurement; a usable story probably needs a larger
  model. The default backend is an open decision.
- The demo can show the whole chain: brief → generated story → keys → translation → checks → build.
