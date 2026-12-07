#!/usr/bin/env bash
# Deploys the WebGL build to narrative.armands.dev (Cloudflare Workers static assets).
# Needs a WebGL build in builds/WebGL/NarrativePipelineDemo and a wrangler login
# (or CLOUDFLARE_API_TOKEN). WRANGLER overrides the command (default: npx wrangler@4).
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
build="$root/builds/WebGL/NarrativePipelineDemo"
[ -f "$build/index.html" ] || { echo "No WebGL build in $build; build it first." >&2; exit 2; }
read -r -a wrangler <<< "${WRANGLER:-npx --yes wrangler@4}"
"${wrangler[@]}" deploy --config "$root/deploy/web/wrangler.toml"
