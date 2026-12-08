"""Compiles a story with inklecate, the Ink command-line compiler, without Unity.

The code checks cannot see everything the Ink compiler rejects, so a generated story is compiled before it is handed
to the pipeline. inklecate is found through --inklecate, the INKLECATE environment variable or the PATH; without it the
compile step is skipped with a note, so the tool still works where only the model is set up.
"""

from __future__ import annotations

import os
import shutil
import subprocess
import tempfile
from dataclasses import dataclass, field
from pathlib import Path


class CompilerNotFound(RuntimeError):
    pass


@dataclass
class CompileResult:
    ok: bool
    errors: list[str] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)
    json: str | None = None


def find_inklecate(explicit: str | None = None) -> str | None:
    """Path of the inklecate binary: the given one, $INKLECATE, or the first on the PATH."""
    for candidate in (explicit, os.environ.get("INKLECATE")):
        if candidate:
            return candidate if Path(candidate).is_file() else None
    return shutil.which("inklecate")


def parse_output(output: str) -> tuple[list[str], list[str]]:
    """inklecate's ERROR: and WARNING: lines. Other output (TODO notes, progress) is ignored."""
    errors, warnings = [], []
    for line in output.splitlines():
        line = line.strip()
        if line.startswith("ERROR:"):
            errors.append(line[len("ERROR:"):].strip())
        elif line.startswith("WARNING:"):
            warnings.append(line[len("WARNING:"):].strip())
    return errors, warnings


def compile_ink(source: str, inklecate: str, name: str = "story.ink", timeout: float = 120.0) -> CompileResult:
    """Compiles ``source`` in a temporary directory and returns the errors, the warnings and the compiled JSON."""
    with tempfile.TemporaryDirectory(prefix="story-gen-") as tmp:
        ink = Path(tmp) / name
        out = ink.with_suffix(".json")
        ink.write_text(source, encoding="utf-8")
        proc = subprocess.run([inklecate, "-o", str(out), str(ink)], cwd=tmp, capture_output=True, text=True,
                              timeout=timeout, check=False)  # errors are parsed from the output
        errors, warnings = parse_output(proc.stdout + "\n" + proc.stderr)
        if proc.returncode != 0 and not errors:
            errors = [f"inklecate exited with {proc.returncode}: {(proc.stderr or proc.stdout).strip()[:500]}"]
        json = out.read_text(encoding="utf-8-sig") if out.exists() and not errors else None
        return CompileResult(ok=not errors, errors=errors, warnings=warnings, json=json)
