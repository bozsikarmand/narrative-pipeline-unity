**English** · [Magyar](0005-separate-keys-per-form-of-address.hu.md)

# 0005. Separate keys when a line needs two forms of address

- **Status:** Accepted
- **Decided:** 2026-12 (while writing the demo story)
- **Recorded:** 2026-12-05

**In short:** When one English line needs an informal and a formal translation, the script branches and each branch gets its own key.

## Context

English has one *you*. Hungarian, like German, French and many other languages, chooses between an informal and a
formal form of address, and the choice changes the verb forms, not just a pronoun. In the demo story the same caller
speaks the same English line either to someone she knows (informal) or to a stranger (formal), depending on an
earlier choice. One key gives one translation, so one key cannot hold both.

## Options considered

| Option | For | Against |
|---|---|---|
| One key, a neutral translation | No extra keys. | Hungarian often has no natural neutral form; the line sounds stiff, or the register breaks mid-scene. |
| One key, both forms in one string, chosen at runtime (Smart Strings, a `{formal}` selector) | The writer writes the line once. | The selector is invisible in English, so the writer does not know it is needed; translators must write a mini-program; the checks and the PO context cannot show which form applies when. |
| Plural forms (`msgid_plural`) used as a switch | Supported by PO tools. | Misuses plurals; Unity's PO import would not map it; confusing for translators. |
| **Two keys, chosen by the story** | Each key has one meaning and one translation; the branch is visible in the script, the PO context and the playthrough report. | The English text is duplicated in the source. |

## Decision

When a line needs different translations depending on story state, the script branches and each branch has its own
line and key, even if the English text is the same. A comment in the `.ink` says why:

```ink
// Two keys for the same English text: the caller speaks to {caller_name} (informal) or to a stranger (formal).
{ played_along:
    Do something for me. ... #speaker:caller #id:the_request_001
- else:
    Do something for me. ... #speaker:caller #id:the_request_011
}
```

## Consequences

- The translator sees two entries with the same `msgid` but different keys (`msgctxt`) and scenes, and translates
  each in its own register. The playthrough checks reach both through their branches.
- The writer has to know where a translation needs this. That knowledge comes from the translator; the workflow is to
  add the branch when the translator asks for it, and keep the comment so it is not merged back later.
- `translation-qa` can check the result: the model labels each line's form of address, and a rule compares the label
  with the register configured per speaker and scene in `localization/qa/<lang>.toml`.
- Duplicated English text is a maintenance cost: an edit has to be made in both branches. The Export merge marks both
  translations *fuzzy*, so a one-sided edit is at least visible in review.
