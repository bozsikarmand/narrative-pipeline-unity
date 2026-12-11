**English** · [Magyar](0007-ai-translation-qa-reports-only.hu.md)

# 0007. AI translation QA that only reports, runs offline and is measured

- **Status:** Accepted
- **Decided:** 2026-12-03 (`a1422e4`, step 8)
- **Recorded:** 2026-12-05

**In short:** Rules check first; a language model only flags problems, never writes a translation, and its accuracy is measured.

## Context

Rule-based checks catch broken placeholders, names and numbers, but not a wrong form of address, a dropped clause or
a line whose tone does not match the scene. A language model can see some of these. It can also invent problems,
answer differently on each run, and, if allowed to edit, replace a translator's choices with its own.

## Options considered

| Option | For | Against |
|---|---|---|
| No model, rules only | Deterministic and free. | Misses meaning and register problems entirely. |
| Machine translation or model post-editing | Fast first drafts. | Replaces the translator's work; errors look fluent; authorship of the translation becomes unclear. |
| A hosted proprietary API as the only backend | Strongest models. | Cost, an account and network access in every run; script text leaves the machine. |
| **A model that only flags, behind rules, on any OpenAI-compatible server** | Keeps the translator in charge; runs on a local model (Ollama) or a free hosted one (Groq); the backend can be swapped. | Smaller local models are weaker; the value has to be measured, not assumed. |

## Decision

`tools/translation-qa` is a separate Python tool (standard library only) that reads the same `.po` files and context
comments as the Unity pipeline.

1. **Rules first.** Glossary and names (with English inflections and Hungarian suffixes), placeholders, length
   limits, numbers, question and exclamation marks, untranslated text. These run in CI on every push.
2. **The model only reports.** It reviews a scene at a time for omission, addition, mistranslation and tone, and
   gives a one-sentence reason. It never writes or rewrites a translation.
3. **Labels, not verdicts, where possible.** For the form of address the model only labels each line as informal,
   formal or none; a rule compares the label with the register configured per speaker and scene.
4. **Repeatable runs.** Temperature 0, and every answer is cached on disk by model, prompt and settings.
5. **Measured.** `translation-qa eval` runs the checks on a golden set of deliberately broken variants of the real
   translation, plus correct lines, and reports precision and recall per category and model.

## Consequences

- The model is never needed to build or test the game, and CI does not depend on a model server or an API key.
- Results from the model are a reviewer's hints, shown next to the source and the reason; the translator decides.
- The README's measurement table stays empty until the golden set is built from the final translation: numbers from a
  handful of fixture lines would not mean anything.
- The golden set needs care: a correct line and its broken variants must not be sent in the same request, or the model
  compares them with each other instead of with the source. `eval` sends them in separate rounds.
- Settings that matter on modest hardware (`--reasoning-effort none`, `--timeout`, `OLLAMA_HOST`) are options of the
  tool, found while testing it on a local GPU.
