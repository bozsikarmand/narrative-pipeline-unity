#!/usr/bin/env bash
# Translation QA without a model: the tool's unit tests, then the deterministic checks on every
# translated catalog. Reports go to artifacts/qa/. Exit code 1 on test failures or translation errors.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root/tools/translation-qa"

uv run --locked pytest -q

status=0
mkdir -p "$root/artifacts/qa"
for po in "$root"/localization/*.po "$root"/localization/ui/*.po; do
  [ -e "$po" ] || continue
  lang="$(basename "$po" .po)"
  name="$( [ "$(basename "$(dirname "$po")")" = ui ] && echo "ui-$lang" || echo "$lang" )"
  config="$root/localization/qa/$lang.toml"
  args=()
  [ -e "$config" ] && args+=(--config "$config")
  uv run --locked translation-qa check "$po" "${args[@]}" \
    --json "$root/artifacts/qa/$name.json" --markdown "$root/artifacts/qa/$name.md" || status=1
done
exit $status
