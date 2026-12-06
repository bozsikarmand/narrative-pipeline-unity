"""Per-language QA settings, read from TOML.

```toml
names = ["Vera"]                 # must appear unchanged (inflected forms allowed)

[[glossary]]
source = "radiator"              # English term (simple plural/verb endings match too)
target = ["radiátor", "fűtőtest"] # accepted Hungarian stems
note = "Not 'hősugárzó'."

[register]                       # how each speaker addresses the listener
default = "informal"             # informal = tegezés, formal = magázás
speakers = { caller = "informal" }
scenes = { "caller@wrong_number" = "formal" }   # speaker@scene overrides the speaker
```
"""

from __future__ import annotations

import tomllib
from dataclasses import dataclass, field
from pathlib import Path

REGISTERS = ("informal", "formal")


@dataclass(frozen=True)
class GlossaryTerm:
    source: str
    targets: tuple[str, ...]
    note: str = ""


@dataclass
class QaConfig:
    glossary: list[GlossaryTerm] = field(default_factory=list)
    names: list[str] = field(default_factory=list)
    register_default: str = ""
    register_speakers: dict[str, str] = field(default_factory=dict)
    register_scenes: dict[str, str] = field(default_factory=dict)
    register_keys: dict[str, str] = field(default_factory=dict)

    def expected_register(self, speaker: str, scene: str, key: str = "") -> str:
        """The configured register for one line, or "" when none is configured.

        Most specific first: the line's key, speaker@scene, the speaker, the default. A golden-set id
        ("the_request_011#tv") counts as its key."""
        return (
            self.register_keys.get(key.split("#", 1)[0])
            or self.register_scenes.get(f"{speaker}@{scene}")
            or self.register_speakers.get(speaker)
            or self.register_default
        )

    @property
    def has_register(self) -> bool:
        return bool(self.register_default or self.register_speakers or self.register_scenes or self.register_keys)


def _register(value: str, where: str) -> str:
    if value not in REGISTERS:
        raise ValueError(f"{where}: register must be one of {REGISTERS}, got {value!r}")
    return value


def parse_config(data: dict, where: str = "config") -> QaConfig:
    glossary = []
    for i, term in enumerate(data.get("glossary", [])):
        targets = term.get("target", [])
        if isinstance(targets, str):
            targets = [targets]
        if not term.get("source") or not targets:
            raise ValueError(f"{where}: glossary[{i}] needs 'source' and 'target'")
        glossary.append(GlossaryTerm(term["source"], tuple(targets), term.get("note", "")))
    register = data.get("register", {})
    return QaConfig(
        glossary=glossary,
        names=list(data.get("names", [])),
        register_default=_register(register["default"], where) if register.get("default") else "",
        register_speakers={k: _register(v, where) for k, v in register.get("speakers", {}).items()},
        register_scenes={k: _register(v, where) for k, v in register.get("scenes", {}).items()},
        register_keys={k: _register(v, where) for k, v in register.get("keys", {}).items()},
    )


def load_config(path: str | Path | None) -> QaConfig:
    if path is None:
        return QaConfig()
    path = Path(path)
    with path.open("rb") as f:
        return parse_config(tomllib.load(f), str(path))
