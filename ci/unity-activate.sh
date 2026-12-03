#!/usr/bin/env bash
# Activate a Unity Personal license inside a unityci/editor container.
# Needs masked + protected CI variables: UNITY_EMAIL, UNITY_PASSWORD, UNITY_SERIAL
# (UNITY_SERIAL is extracted from a Personal .ulf, see docs/CI.md).
set -euo pipefail
: "${UNITY_EMAIL:?missing}" "${UNITY_PASSWORD:?missing}" "${UNITY_SERIAL:?missing}"

for attempt in 1 2 3; do
  if unity-editor -batchmode -nographics -quit -logFile /dev/stdout \
       -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -serial "$UNITY_SERIAL" \
       > activation.log 2>&1; then
    echo "Unity license activated (attempt $attempt)"
    exit 0
  fi
  echo "Activation attempt $attempt failed, retrying in 15s"
  sleep 15
done
# Print only lines that cannot contain the credentials.
grep -E "\[Licensing::|LICENSE SYSTEM" activation.log | grep -vi -e password -e serial | tail -20 || true
exit 1
