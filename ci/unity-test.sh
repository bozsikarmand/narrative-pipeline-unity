#!/usr/bin/env bash
# Run one Unity test platform. Usage: ci/unity-test.sh EditMode|PlayMode
set -uo pipefail
PLATFORM="$1"
mkdir -p artifacts
# Screenshots need a graphics device: use a virtual display when the image has one, else run without graphics
# (the screenshot tests then skip themselves).
if command -v xvfb-run >/dev/null 2>&1; then
  RUN=(xvfb-run -a -s "-screen 0 1920x1080x24" unity-editor -batchmode); echo "Running with xvfb"
else
  RUN=(unity-editor -batchmode -nographics); echo "xvfb-run not found: running with -nographics"
fi
"${RUN[@]}" -logFile /dev/stdout \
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
