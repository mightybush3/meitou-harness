#!/bin/sh
# Phase 0 checks, headless. Copies the save to a fresh work folder, then runs mod-check twice: the plain mod set, then with the
# scripted spike mod. Reads the game and Steam folders only.
#
#   tools/spike/run.sh <work folder>
set -eu

H=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
command -v cygpath >/dev/null && H=$(cygpath -m "$H")
WORK=${1:?usage: run.sh <work folder>}
MOUNTS="$H/../Meitou-Mounts"
# MEITOU_GAME_DIR: the Meitou version folder (0.46.2). KENSHI_RIDE_DIR: the Steam Workshop folder for Kenshi Ride (3857112386).
TOOLS=${MEITOU_GAME_DIR:?set MEITOU_GAME_DIR to the Meitou version folder (0.46.2)}/meitou-tools.exe
KR=${KENSHI_RIDE_DIR:?set KENSHI_RIDE_DIR to the Steam Workshop folder for Kenshi Ride (3857112386)}

mkdir -p "$WORK"
rm -rf "$WORK/save-ride"
cp -r "$MOUNTS/testdata/save-ride" "$WORK/save-ride"
dotnet build "$H/tools/spike/HarnessSpike.csproj" -c Release --nologo -v q

set -- --mod "$KR" --mod "$H/upstream-build/VehicleFramework" --mod "$H/upstream-build/MadBeep" --mod "$MOUNTS/out/MeitouMounts"
"$TOOLS" mod-check "$WORK/save-ride" --ticks 2000 "$@" >"$WORK/mc-base.log" 2>&1
"$TOOLS" mod-check "$WORK/save-ride" --ticks 2000 "$@" --mod "$H/tools/spike/out" >"$WORK/mc-spike.log" 2>&1
grep -E 'loaded from|^PASS|^FAIL|^ok' "$WORK/mc-base.log"
grep -E 'harness-spike|VehicleFramework:|^PASS|^FAIL|^ok' "$WORK/mc-spike.log"
