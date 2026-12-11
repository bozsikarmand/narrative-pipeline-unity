**English** · [Magyar](0010-story-generator-gated-by-the-pipeline.hu.md)

# 0010. A story generator whose output is gated by the pipeline

- **Status:** Accepted
- **Decided:** 2026-12-07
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

## Decision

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

## First slice (2026-12-07)

What was built differs from the decision in four places:

- **The model never writes Ink.** It returns lines with a speaker as JSON; code renders the Ink. Invalid Ink syntax
  cannot occur, so the Ink compiler is not part of the repair loop. It runs once, on the finished story, as a gate:
  inklecate (the Ink command-line compiler, chosen over batch-mode Unity because it needs no licence and runs in
  seconds) fails the run on any error. CI downloads a pinned inklecate release and compiles every generated story
  in the demo.
- **More line checks in code:** full sentences, a minimum length, no repeated or nearly repeated line (stemmed word
  overlap, or a six-word phrase taken over), no character line that reads as narration, no narrator line in the first
  person. Each message names the way out, because small models otherwise oscillate between two failures.
- **A reviewer call** reads each scene for what code cannot see: a line that does not fit its speaker, an event shown
  twice. It advises but does not gate; what it still reports after the last round is printed as a warning.
- **Not yet built:** the web search for originality (step 5) and the end-to-end run through the pipeline (both
  built since; see below).

Trial runs with the sample brief: `qwen3:8b` (local) often could not follow a repair message, such as shortening a
103-character line, within five rounds. `openai/gpt-oss-120b` on Groq, writing at low and reviewing at high reasoning
effort, produced a complete story in which two or three lines of about 40 still needed a human edit. The Groq free
tier allows 200,000 tokens a day for that model, about three to five full runs with the reviewer.

## Story bible (2026-12-08)

The first *Night Ferry* passed every check and still did not add up: each scene was written from the outline and the
end of the previous scene, so the model invented hints that no later scene used, and the brief itself gave no truth
to agree with. Two changes followed:

- **An optional `secret` in the brief** and a **story bible** step before the outline: the truth, a few concrete
  clues, what each character wants, knows and hides, and what each ending means. Code checks it like any other answer.
  The outline gives every scene a purpose, assigns every clue to a scene and gives every ending one meaning; every
  scene is written with the bible in view, and the reviewer also reports lines that contradict it.
- **A richer brief** for the demo story (`briefs/night-ferry.toml`): three characters, five beats, three choice
  points and three endings.

The first run with the bible had a coherent middle but weak endings: two read alike, and one contradicted its own
meaning. An ending scene is now also told what the other endings mean, and the reviewer checks it against its
meaning (a fourth kind of problem, quoting the scene's last line).

Considered and not chosen: passing the whole story so far to every scene (more tokens on Groq's free tier, and it
does not give the model a truth to aim at); a final whole-story review pass (finds contradictions after the fact,
when the bible prevents most of them). Without a `secret` the outline prompt is unchanged (a test checks it), so a
brief without one plans as before.

## A second model behind the same interface (2026-12-08)

Groq's free tier allows about one full run a day, and a run that hits the limit halfway leaves a story half written.
`--llm anthropic` adds Claude through the official Anthropic SDK (an optional dependency, paid per token), and
`--fallback-llm` continues a run on it once the first server reports its limit. Every step, check and the cache stay
the same; only the client differs. The provenance header names every model that wrote part of the story.

Considered and not chosen: driving the Claude Code CLI with a Pro or Max subscription. Its sign-in is meant for
ordinary use of Claude Code, and a tool in a public repository has to run on the user's own API key anyway.

## Originality search (2026-12-08)

`story-gen originality` (and `write --originality-search brave`) searches a story's most distinctive clauses, six or
more words between punctuation, as exact phrases with the Brave Search API, and reports a page whose title or snippet
holds the same words in order. Their content words are also searched without quotes, and a snippet sentence that
shares most of the longer one's content words is reported as a rewording. A third check asks a model whether the plot
follows a known work in specific details (`--model`, or `write --plot-check`): text search cannot see a retold plot.
Every finding is a warning, not a gate: the author decides. A control story, a reworded line of Poe and *The Monkey's
Paw* retold in other words, was caught by both new checks. Brave was chosen because its
monthly credit covers about 1,000 searches, enough for dozens of stories, and it has its own index. Considered and
not chosen: Google's Custom Search JSON API (closed to new customers, discontinued on 2027-01-01), Bing's Search API
(retired), and plagiarism services such as Copyleaks or Winston AI, which also find paraphrases but have only small or
one-off free credits and keep the submitted text; they remain an option for a one-off check by hand.
