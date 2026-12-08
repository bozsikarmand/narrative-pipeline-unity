#!/usr/bin/env bash
# Plays the WebGL build in a headless Chromium with the keyboard only: every ending of every story, in English and
# Hungarian, checking each line and choice on screen against the PO catalogs (ci/webgl_acceptance.py).
# Needs the playthrough report (PlaythroughChecks -out artifacts) and a WebGL build in builds/WebGL/NarrativePipelineDemo,
# or a URL: ci/webgl-acceptance.sh --url https://narrative.armands.dev/
# Screenshots go to artifacts/webgl/. Exit code 1 on a failure.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
uv run --script "$root/ci/webgl_acceptance.py" --install-browser >/dev/null
exec uv run --script "$root/ci/webgl_acceptance.py" "$@"
