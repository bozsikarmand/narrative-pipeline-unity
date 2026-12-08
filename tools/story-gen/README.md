# story-gen

Generates an Ink story from a brief with a language model. Code checks every step, and the story records how it was
made. Design and alternatives: [ADR 0010](../../docs/adr/0010-story-generator-gated-by-the-pipeline.md).

**Status:** outline, scenes, review, Ink output and the repair loop work and are tested with a fake model. The
written story is compiled with inklecate, and its most distinctive clauses can be searched on the web. *Night Ferry*
went through the whole pipeline, from brief to the deployed WebGL build. Trial runs and their results: [ADR 0010](../../docs/adr/0010-story-generator-gated-by-the-pipeline.md#first-slice-2026-12-07).

## How it works

1. **Brief** (TOML, see [briefs/sample.toml](briefs/sample.toml)): premise, tone, the beats the story must show,
   characters, how many scenes, choice points and endings, line limits, themes and stock phrases to avoid.
   An optional `secret` says what is really going on; [briefs/night-ferry.toml](briefs/night-ferry.toml) uses one.
2. **Story bible** (only when the brief has a `secret`): before any planning, the model writes the facts every later
   step must agree with: the truth in plain words, 3 to 8 concrete clues the player can see or hear, what each
   character wants, knows and hides, and what each ending means. Code checks it (every character of the brief, one
   distinct meaning per ending, clues that are sentences and not repeated). Without it each scene is written from the
   outline and the previous scene only, and the model fills the gaps with hints that never add up.
3. **Outline:** the model proposes a scene graph as JSON. Code checks it before any prose is written: valid ids,
   exactly one exit per scene (choices, next scene or ending), every scene reachable, every path ends, the requested
   number of choice points (scenes whose choices lead to at least two different scenes; a single choice, or choices
   that all lead to the same scene, are allowed but do not count)
   and endings, choice texts within the length limit, and every beat of the brief listed by at least one scene.
   With a bible, every scene also needs a purpose (what it changes for the player), every clue is assigned to a scene,
   and every ending scene names which ending meaning it carries, each meaning used once. The bible is saved in the
   outline JSON, so `write --outline` reuses it; a saved outline without one is refused when the brief has a secret.
4. **Scenes:** written one at a time, in story order, with the outline and the end of the previous scene as context;
   with a bible, also the bible, the scene's purpose, its clues (to be shown, not explained) and, for an ending, what
   it means and what the other endings mean, so that each ending shows its own outcome.
   The model returns plain lines with a speaker as JSON; it never writes Ink syntax. Code checks each line: known
   speaker, length, no characters Ink would read as syntax, a full sentence ending in `. ! ?` or `…`, at least
   `min_words` words, no repeat of a line in the same or an earlier scene, no stock phrases, and no character line
   that reads as narration (opens with he/she/his/her/they/their and has no I, me, you, we or the like), and no
   narrator line in the first person outside quoted speech (the narrator speaks to the player as "you"). A repeat is the same
   words (case and punctuation ignored) or, for lines of five or more words, an earlier line that has at least
   `max_overlap` of the shorter line's content words (default 0.8; function words such as "the" or "you" are left
   out, and words are stemmed, so "speaks" matches "speaking"), or a phrase of six words in a row taken over.
5. **Review:** after a scene passes the code checks, a second call to the same model reads it and reports two kinds
   of problem code cannot see: a line that does not fit its speaker (narration given to a character, a character
   speaking of themselves in the third person) and an event shown again that already happened on the way to the
   scene. With a bible it reports a third kind: a line that contradicts the bible or the story so far; in an
   ending scene, a fourth: the scene does not show what its ending means, or could as well be another ending. Each problem must quote its line; code drops a problem whose quote is not that line. Its problems go into
   the repair loop like any other. The reviewer advises but does not gate: if only its
   problems are left after the last round, the last version that passed the code checks is kept and the problems are
   printed as warnings. An unreadable review is a warning too. `--no-review` skips the step;
   `--review-reasoning-effort` gives the reviewer its own reasoning effort (on reasoning models a low effort writes
   well but reviews poorly), and `--review-max-tokens` (default 6000) leaves it room to think and still answer. On
   Groq's free tier the prompt and this limit together must stay under 8000 tokens per minute.
6. **Repair loop:** when a check fails, the problems go back to the model with its last answer, up to `--rounds`
   attempts per step (default 3). A step that still fails stops the run and prints the problems.
7. **Ink:** code renders the story in the pipeline's conventions: `#speaker:`, `#ending:` on the last line of an
   ending, `#maxlen:` on choices, one text per line, diverts on their own line, and a global `# title:` tag (the
   title in the demo's story menu). `--knot-prefix` puts a prefix on every knot name, so the line keys the tagger
   derives from them cannot collide with another story's. The header records the generator
   version, the model, the brief's hash and the date. Line keys are left to the pipeline's tagger.
8. **Compile:** the written story is compiled with [inklecate](https://github.com/inkle/ink/releases), the Ink
   command-line compiler, so a story Ink rejects fails the run (exit code 1; the file is kept for inspection).
   inklecate is found through `--inklecate`, `$INKLECATE` or the `PATH`; without it the step is skipped with a note.
   The compile is a gate, not part of the repair loop: the model returns lines, not Ink, so a compile error would be
   a bug in the renderer, not something to send back to the model.

## Usage

```bash
cd tools/story-gen
uv run story-gen outline briefs/sample.toml -o outline.json --model qwen3:8b               # plan only
uv run story-gen write briefs/sample.toml -o story.ink --model qwen3:8b                    # whole story
uv run story-gen write briefs/sample.toml -o story.ink --outline outline.json --model ...  # keep an edited outline
uv run story-gen compile story.ink -o story.json                                          # compile check only

# Groq: keep the key in a file outside the repository (a line GROQ_API_KEY=...) and load it into the shell
set -a; . ~/.config/story-gen/groq.env; set +a
uv run story-gen write briefs/sample.toml -o story.ink --llm groq --model openai/gpt-oss-120b \
    --reasoning-effort low --review-reasoning-effort high

# Claude through the Anthropic API (paid; the SDK is an optional extra). Same pattern: a line ANTHROPIC_API_KEY=...
set -a; . ~/.config/story-gen/anthropic.env; set +a
uv run --extra anthropic story-gen write briefs/sample.toml -o story.ink --llm anthropic --model claude-opus-5-5 \
    --reasoning-effort medium

# Groq first; when it reports its daily limit, Claude writes the rest of the run
uv run --extra anthropic story-gen write briefs/sample.toml -o story.ink --llm groq --model openai/gpt-oss-120b \
    --reasoning-effort low --review-reasoning-effort high --fallback-llm anthropic
```

With `--fallback-llm`, a limit that asks for a longer wait than the client allows (Groq's daily limit) hands the rest
of the run to the fallback (default model for `anthropic`: `claude-opus-5-5`). The header then names both models, so
it stays clear which model wrote the story. On Claude, `--reasoning-effort` sets the API's effort (`none` becomes `low`),
the temperature and seed are not sent (current models take neither), and a refusal falls back server-side; a refusal
of the whole chain stops the step instead of becoming a line of the story.

The model client is the one in `translation-qa`, plus `--temperature` (default 0.7) and `--seed` (default 1).
Answers are cached on disk (`--cache`, default `~/.cache/story-gen`), so the same brief, model and settings give the
same story again without new requests. At the end of a run, story-gen prints the time it took and, per model, the
requests and tokens it sent (answers from the cache are free and not counted), so a run's cost can be measured. Exit code 1 when a step fails after its last round or the story does not
compile, 2 on bad input.

## Originality

```bash
# A line BRAVE_API_KEY=... in a file outside the repository, as for the model keys
set -a; . ~/.config/story-gen/brave.env; set +a
uv run story-gen originality ../../Assets/Demo/Story/night_ferry.ink                 # on the web only
uv run --extra anthropic story-gen originality story.ink --llm anthropic --model claude-opus-5-5   # and the plot
uv run story-gen write briefs/sample.toml -o story.ink ... --originality-search brave --plot-check  # after writing
```

Three checks, from the word to the plot. Each finding is a warning with its evidence; the author decides.
`originality` exits with 1 on a finding; in `write` the checks do not change the exit code.

1. **Word for word.** A model rarely copies a known text, but when it does, a run of uncommon words shows it. Code
   splits every line and choice into clauses at punctuation and Ink variables, keeps those of six or more words, and
   searches the `--originality-max` most distinctive (default 15; long, uncommon words first) as exact phrases with
   the [Brave Search API](https://brave.com/search/api/). Search engines treat quotes loosely, so a result counts only
   when its title or snippet holds the same words in the same order.
2. **Reworded.** The same clauses' content words are searched without quotes. A sentence of a result's snippets
   counts when the content words (stemmed) it shares with the clause are at least `--similarity` (default 0.7) of the
   longer one's, and both have five or more: a rewording keeps most of the words and about the length, while a long
   sentence that holds the clause's words among many others, or a short everyday one, is not a rewording.
3. **Plot.** A story can follow a known work without sharing a sentence with it. With `--model` (in `write`:
   `--plot-check`, on the reviewer's model), the model reads the whole story and names a published work it resembles
   in specific details, if any, with what both share. Genre conventions do not count. The model can be wrong in both
   directions, so this is a pointer, not proof.

Results from the demo's own site and repository are skipped (`--ignore` adds more). Answers are cached like the
model's, and the run prints the number of requests. Brave's Search plan comes with USD 5 of credit a month, about
1,000 searches, and a story takes about 30; with the spending limit set to that amount it costs nothing. A plagiarism
service would compare whole documents, but none has a lasting free API, and it would keep the text.

Checks of 2026-12-08:

| Story | Word for word | Reworded | Plot (`claude-opus-5-5`) |
|---|---|---|---|
| *Night Ferry* (generated) | none | none | none named |
| *The Sunday Caller* (the author's) | "something heavy is dragged across the floor", in an article about floor scratches: chance | none | none named |
| Control: a line of Poe reworded, and *The Monkey's Paw* retold in other words | (a short clause, by chance) | the Poe line (83%), on a quotation site | *The Monkey's Paw* (plot) and *The Tell-Tale Heart* (scene) |

A first measure of rewording, the share of the clause's words alone, flagged four everyday sentences in long
snippets (a stock-video description, a forum post about a chemical smell); measuring against the longer sentence and
asking for five content words removed them and kept the Poe line.

## Measured runs

*Night Ferry* (`briefs/night-ferry.toml`, with a story bible; 9 scenes, 77 lines, 3 endings), 2026-12-08:

| Model | Time | Requests | Cost |
|---|---|---|---|
| `claude-opus-5-5`, effort medium | about 5 min | about 30 | USD 1.04 for both Claude runs that day (Console total) |
| `openai/gpt-oss-120b` on Groq, free tier | | | free; 200,000 tokens a day, about one run with a bible and the reviewer |

The Claude figures come from the answer cache's timestamps and the Anthropic Console; runs since then print their own
time, requests and tokens. The Groq run reached the daily limit, which is why `--fallback-llm` exists.

## Tests

```bash
uv run pytest
```

The test that compiles a generated story with the real inklecate is skipped unless `$INKLECATE` or the `PATH` finds
it. `ci/story-gen.sh` downloads a pinned release (checked against its SHA-256), runs every test and compiles every
generated story in `Assets/Demo/Story/`.
