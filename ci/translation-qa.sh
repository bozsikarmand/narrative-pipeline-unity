#!/usr/bin/env bash
# Translation QA without a model: the tool's unit tests, then the deterministic checks on every
# translated catalog and the golden-set measurement. Reports go to artifacts/qa/. Exit code 1 on test failures or translation errors.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root/tools/translation-qa"

uv run --locked pytest -q

status=0
mkdir -p "$root/artifacts/qa"
# One catalog per story (localization/<story>/<lang>.po) and the UI catalog (localization/ui/<lang>.po).
for po in "$root"/localization/*/*.po; do
  [ -e "$po" ] || continue
  lang="$(basename "$po" .po)"
  name="$(basename "$(dirname "$po")")-$lang"
  config="$root/localization/qa/$lang.toml"
  args=()
  [ -e "$config" ] && args+=(--config "$config")
  uv run --locked translation-qa check "$po" "${args[@]}" \
    --json "$root/artifacts/qa/$name.json" --markdown "$root/artifacts/qa/$name.md" || status=1
done

# Golden sets: must match their catalog, then the deterministic checks are measured on them.
# Compared with a copy taken before the rebuild, not with git: the CI image has no git.
snapshot="$(mktemp -d)"
for golden in "$root"/localization/qa/*.golden.jsonl; do
  [ -e "$golden" ] && cp "$golden" "$snapshot/"
done
for maker in "$root"/localization/qa/make_golden*.py; do
  [ -e "$maker" ] || continue
  uv run --locked python "$maker"
done
for golden in "$root"/localization/qa/*.golden.jsonl; do
  [ -e "$golden" ] || continue
  cmp -s "$golden" "$snapshot/$(basename "$golden")" || { echo "$golden is out of date: run its make_golden script"; status=1; }
  lang="$(basename "$golden" .golden.jsonl)"
  uv run --locked translation-qa eval "$golden" --config "$root/localization/qa/$lang.toml" \
    --markdown "$root/artifacts/qa/$lang-golden.md" || status=1
done
exit $status
