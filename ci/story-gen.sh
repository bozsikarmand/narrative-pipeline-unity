#!/usr/bin/env bash
# story-gen without a model: the tool's unit tests, with a fake model client. Exit code 1 on failures.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root/tools/story-gen"

uv run --locked pytest -q
