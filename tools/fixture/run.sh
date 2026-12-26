#!/bin/sh
# Headless checks (2000 ticks plain, 2500 with the script): copies each save to a fresh work folder and runs mod-check with Kenshi Ride, the framework, the add-on and Meitou
# Mounts: plain mod-check, then the same with the data phase run and the scripted fixture mod (tools/runner). Reads the game and Steam folders only.
#
#   tools/fixture/run.sh <work folder> [save name under Meitou-Mounts/testdata ...]
set -eu

H=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
command -v cygpath >/dev/null && H=$(cygpath -m "$H")
WORK=${1:?usage: run.sh <work folder> [save ...]}
shift
[ $# -gt 0 ] || set -- save-ride save-cart
MOUNTS="$H/../Meitou-Mounts"
# MEITOU_GAME_DIR: the Meitou version folder. KENSHI_RIDE_DIR: the Steam Workshop folder for Kenshi Ride (3857112386).
GAME=${MEITOU_GAME_DIR:?set MEITOU_GAME_DIR to the Meitou version folder}
export MeitouGameDir="$GAME"
TOOLS="$GAME/meitou-tools.exe"
KR=${KENSHI_RIDE_DIR:?set KENSHI_RIDE_DIR to the Steam Workshop folder for Kenshi Ride (3857112386)}

dotnet build "$H/MeitouHarness.csproj" -c Release --nologo -v q
dotnet build "$H/tools/fixture/HarnessFixture.csproj" -c Release --nologo -v q
dotnet build "$H/tools/runner/DataCheck.csproj" -c Release --nologo -v q

mkdir -p "$WORK"
for save in "$@"; do
    rm -rf "${WORK:?}/$save"
    cp -r "$MOUNTS/testdata/$save" "$WORK/$save"
    # 1. The released tool, as is. It runs no data phase, so it proves loading and determinism, not the records.
    "$TOOLS" mod-check "$WORK/$save" --ticks 2000 --mod "$KR" --mod "$H/upstream-build/VehicleFramework" \
        --mod "$H/out/MeitouHarness" --mod "$MOUNTS/out/MeitouMounts" >"$WORK/$save-base.log" 2>&1 || true
    # 2. The same comparison with the data phase run first, and the scripted fixture mod.
    dotnet "$H/tools/runner/out/DataCheck.dll" "$WORK/$save" 2500 "$KR" "$H/upstream-build/VehicleFramework" \
        "$H/out/MeitouHarness" "$MOUNTS/out/MeitouMounts" "$H/tools/fixture/out" >"$WORK/$save-fixture.log" 2>&1 || true
    for run in base fixture; do
        echo "== $save ($run)"
        grep -E 'loaded from|data phase|meitou-harness|harness-fixture|VehicleFramework:|^PASS|^FAIL|^ok|rror|xception' "$WORK/$save-$run.log" | sort | uniq -c | sed 's/^ *1 //'
    done
done
