#!/bin/sh
# The REAL compile + edit-mode smoke test, on a throwaway copy of the project.
# Slower than run.sh (a few minutes: Unity imports the copy from scratch) but
# it is the only check that uses Unity's own compilers (scripts and shaders)
# and builds real GameObjects.
#
# Never runs in the live project (the editor may hold its lock), never touches
# the game's PlayerPrefs (the copy gets its own product name).
# Usage:  Tools/headless/smoke.sh
set -e
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
U="${UNITY_CONTENTS:-/Applications/Unity/Hub/Editor/2020.3.16f1/Unity.app/Contents}"
WORK="${SMOKE_DIR:-$(mktemp -d)}"
echo "scratch copy: $WORK"
mkdir -p "$WORK/proj"
# Mirror only what changed, and keep the copy's Library: with SMOKE_DIR set, a
# second run skips the import. (Scripts still recompile whenever they change.)
rsync -rlt --delete "$ROOT/Assets" "$ROOT/Packages" "$ROOT/ProjectSettings" "$WORK/proj/"
mkdir -p "$WORK/proj/Assets/Editor"
cp "$ROOT/Tools/headless/SmokeTest.cs" "$WORK/proj/Assets/Editor/SmokeTest.cs"

# A separate product name so PlayerPrefs stay out of the real game's.
python3 - "$WORK/proj/ProjectSettings/ProjectSettings.asset" <<'PY'
import sys
p = sys.argv[1]
s = open(p).read()
s = s.replace('  productName: Starship Craft\n', '  productName: Starship Craft SmokeTest\n', 1)
open(p, 'w').write(s)
PY

LOG="$WORK/smoke.log"
set +e
(cd "$WORK/proj" && "$U/MacOS/Unity" -batchmode -nographics -projectPath "$WORK/proj" \
    -buildTarget StandaloneOSX -executeMethod SmokeTest.Run -logFile "$LOG")
CODE=$?
set -e
grep "error CS\|Shader error" "$LOG" | sort -u | head -40 || true
grep "SMOKE FAIL\|SMOKE EXCEPTION\|SMOKE info\|SMOKE ALL OK\|FAILURES" "$LOG" || true
echo "passed checks: $(grep -c 'SMOKE ok' "$LOG" || true)   unity exit: $CODE   log: $LOG"
exit $CODE
