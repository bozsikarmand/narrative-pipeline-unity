#!/usr/bin/env bash
# Run one Unity test platform. Usage: ci/unity-test.sh EditMode|PlayMode
set -uo pipefail
PLATFORM="$1"
mkdir -p artifacts
unity-editor -batchmode -nographics -logFile /dev/stdout \
  -projectPath "$CI_PROJECT_DIR" \
  -runTests -testPlatform "$PLATFORM" \
  -testResults "$CI_PROJECT_DIR/artifacts/$PLATFORM.xml"
code=$?
case $code in
  0) echo "$PLATFORM tests passed" ;;
  2) echo "$PLATFORM tests FAILED (see artifacts/$PLATFORM.xml)" ;;
  3) echo "$PLATFORM test run error" ;;
  *) echo "Unexpected exit code $code" ;;
esac
exit $code
