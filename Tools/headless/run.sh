#!/bin/sh
# Headless checks: no Unity editor needed, a few seconds.
#   1. compile every gameplay script with Unity's bundled mcs
#   2. validate the campaign / cast / progression / contract tables
# Usage:  Tools/headless/run.sh        (from anywhere inside the repo)
#
# Anything that touches GameObjects needs smoke.sh instead.
set -e
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
U="${UNITY_CONTENTS:-/Applications/Unity/Hub/Editor/2020.3.16f1/Unity.app/Contents}"
MCS="$U/MonoBleedingEdge/bin/mcs"
MONO="$U/MonoBleedingEdge/bin/mono"
OUT="$(mktemp -d)"
trap 'rm -rf "$OUT"' EXIT
REFS=$(ls "$U"/Managed/UnityEngine/*.dll | paste -sd, -)

echo "== compile =="
"$MCS" -target:library -langversion:latest -nowarn:0649 -r:"$REFS" \
    -out:"$OUT/game.dll" "$ROOT"/Assets/Script/*.cs
cp "$U"/Managed/UnityEngine/*.dll "$OUT/"

echo "== validate tables =="
"$MCS" -langversion:latest -nowarn:0649 -r:"$REFS" -r:"$OUT/game.dll" \
    -out:"$OUT/validate.exe" "$ROOT/Tools/headless/Validate.cs"
(cd "$OUT" && MONO_PATH="$OUT" "$MONO" validate.exe "$ROOT")

echo "== all headless checks passed =="
