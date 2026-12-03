#!/usr/bin/env bash
# Return the license seat so the next job can activate. Never fails the job.
set -uo pipefail
unity-editor -batchmode -nographics -quit -logFile /dev/null \
  -username "${UNITY_EMAIL:-}" -password "${UNITY_PASSWORD:-}" -returnlicense || true
