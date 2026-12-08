# translation-qa

Offline QA for the PO catalogs the Unity package exports. It reads each line with its translator context
(speaker, scene, previous line, choice, length limit), runs exact checks first, and can then ask a language model
to review what rules cannot see. It reports problems; it never rewrites a translation.

No runtime dependencies: Python 3.11+ standard library only.

## Usage

```bash
cd tools/translation-qa
uv run translation-qa check ../../localization/story/hu.po --config ../../localization/qa/hu.toml \
    --json ../../artifacts/qa/hu.json --markdown ../../artifacts/qa/hu.md
```

Exit code 1 when there are errors (`--fail-on warning|never` to change that), 2 on bad input.

### Deterministic checks (always on, run in CI)

| Category | Severity | What |
|---|---|---|
| `glossary` | error | An English glossary term is in the source but none of its Hungarian stems is in the translation. Matching allows English inflections (*radiators*, *knocked*) and Hungarian suffixes, including the lengthened final vowel (*Vera → Verát*). |
| `name` | error | A name that must stay unchanged is missing or altered. |
| `placeholder` | error | `{variable}` placeholders differ. |
| `length` | error | Visible length is over the line's `#maxlen:`. |
| `number` | warning | Digits differ. |
| `punctuation` | warning | A question or exclamation became a statement, or the other way round; or a `?`/`!` in the source is missing from the translation altogether. |
| `untranslated` | warning | The translation is identical to the source. |

Empty and fuzzy entries are counted, not checked: the game shows the source text for them.

### Model-assisted checks (`--llm`)

| Category | Severity | How |
|---|---|---|
| `address` | error | The model only **labels** each spoken line's form of address: *informal* (tegezés), *formal* (magázás) or *none*. A rule compares the label with the register configured for that speaker (and scene); without a configuration, with the speaker's usual form across the catalog. |
| `omission`, `addition`, `mistranslation`, `tone` | warning | The model reviews source/translation pairs scene by scene, up to 12 lines at a time so it sees the context, and explains each problem in one sentence. |

Any OpenAI-compatible endpoint works:

```bash
uv run translation-qa check hu.po --llm ollama --model qwen3:8b --reasoning-effort none   # local Ollama
GROQ_API_KEY=... uv run translation-qa check hu.po --llm groq --model <model>            # Groq free tier
uv run translation-qa check hu.po --llm openai --base-url http://localhost:1234/v1 --model <model>
```

- `--llm ollama` follows `OLLAMA_HOST` (as the `ollama` CLI does), so a server on another port needs no `--base-url`.
- `--reasoning-effort none` turns thinking off on reasoning models. On the test set `qwen3:8b` labelled
  everything the same with and without thinking, in 8 s instead of 64 s (Radeon RX 5500 XT, 8 GB, Vulkan).
- `--timeout` (default 300 s) is per request; raise it for large models on a CPU.

Requests use temperature 0, and every answer is cached on disk by a hash of the model, the prompt and the
reasoning setting (`--cache`, default `~/.cache/translation-qa`). A repeated run gives the same answers and makes
no requests.

## Configuration

One TOML file per language:

```toml
names = ["Vera"]

[[glossary]]
source = "radiator"
target = ["radiátor", "fűtőtest"]
note = "Not 'hősugárzó'."

[register]                         # informal = tegezés, formal = magázás
default = "informal"               # the narrator speaks to the player
speakers = { caller = "informal" }
scenes = { "caller@wrong_number" = "formal" }   # speaker@scene overrides speaker
keys = { request_011 = "formal" }  # one line overrides everything (same text, two branches)
```

## Measuring the checks

`translation-qa eval golden.jsonl --config hu.toml [--llm ...]` runs every check on a labelled golden set and
reports precision and recall per category. Each line of the set is one translation:

```json
{"id": "call_003#tv", "source": "...", "translation": "...", "speaker": "caller", "scene": "call", "labels": ["address"]}
```

`labels` lists every problem the line has; an empty list marks a correct translation, which measures false
alarms. An id of the form `key#variant` counts as `key` for a per-key register. Optional fields: `type` (`"choice"`), `max_length`.

The model checks see up to 12 lines of a scene per request. A golden set holds a correct line and its broken
variants side by side, and in one request a model would compare them with each other instead of with the source,
so `eval` sends the n-th variant of every line in the n-th round. The `--json` report also lists every missed
problem and false alarm per line (`mistakes`).

## Tests

```bash
uv run pytest
```

The tests need no model: model replies come from a fake client.
