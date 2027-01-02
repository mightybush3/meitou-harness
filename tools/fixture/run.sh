#!/bin/sh
# Headless checks (2000 ticks plain, 2500 with the script): copies each save to a fresh work folder and runs mod-check with Kenshi Ride, the framework, the add-on and Meitou
# Mounts: plain mod-check, then the same with the data phase run and the scripted fixture mod (tools/runner), then the save-and-reload
# scenario, then passengers and packing up, then the edge cases, then wrecks and the animal shops' stock. Reads the game and Steam folders only. VF names another framework folder (a copy of the
# Workshop one, in a folder called VehicleFramework). OLDSAVE names a save the 0.2.0 build made with two two-seat wagons, and
# EXPECT what it wrote of them (see OldLoadScript.cs); with them it is loaded and checked too. MEITOU_GAME_DIR (or GAME) and MOUNTS name other folders (a git worktree has no Meitou-Mounts beside it
# that it may build; any checkout with testdata/ and out/ will do). MOUNTS_MOD names another built Meitou Mounts folder, VF_BUILD the
# framework to compile against, RUNS some of the runs.
#
#   tools/fixture/run.sh <work folder> [save name under Meitou-Mounts/testdata ...]
set -eu

H=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
command -v cygpath >/dev/null && H=$(cygpath -m "$H")
WORK=${1:?usage: run.sh <work folder> [save ...]}
shift
[ $# -gt 0 ] || set -- save-ride save-cart
MOUNTS=${MOUNTS:-$H/../Meitou-Mounts}
GAME=${GAME:-${MEITOU_GAME_DIR:-}}
# MEITOU_GAME_DIR: the Meitou version folder. KENSHI_RIDE_DIR: the Steam Workshop folder for Kenshi Ride (3857112386).
GAME=${MEITOU_GAME_DIR:?set MEITOU_GAME_DIR to the Meitou version folder}
VF=${VF:-$H/upstream-build/VehicleFramework}
# The framework the mod and the fixture are compiled against: another one than VF checks that one DLL serves both.
VF_BUILD=${VF_BUILD:-$VF}
MOUNTS_MOD=${MOUNTS_MOD:-$MOUNTS/out/MeitouMounts}
RUNS=${RUNS:-base fixture persist crew jobs hitch edge wreck shops}
export MeitouGameDir="$GAME"
TOOLS="$GAME/meitou-tools.exe"
KR=${KENSHI_RIDE_DIR:?set KENSHI_RIDE_DIR to the Steam Workshop folder for Kenshi Ride (3857112386)}

dotnet build "$H/MeitouHarness.csproj" -c Release --nologo -v q -p:VehicleFrameworkDll="$VF_BUILD/VehicleFramework.dll"
dotnet build "$H/tools/fixture/HarnessFixture.csproj" -c Release --nologo -v q -p:VehicleFrameworkDll="$VF_BUILD/VehicleFramework.dll"
dotnet build "$H/tools/runner/DataCheck.csproj" -c Release --nologo -v q

mkdir -p "$WORK"
for save in "$@"; do
    rm -rf "${WORK:?}/$save" "${WORK:?}/$save-saved"
    cp -r "$MOUNTS/testdata/$save" "$WORK/$save"
    # scripted <run> <scenario> <ticks> [runner options]: the comparison with the data phase run first and the fixture mod.
    scripted() {
        run=$1 scenario=$2 ticks=$3
        shift 3
        case " $RUNS " in *" $run "*) ;; *) return 0 ;; esac
        HARNESS_SCENARIO=$scenario dotnet "$H/tools/runner/out/DataCheck.dll" "$WORK/$save" "$ticks" "$@" "$KR" "$VF" \
            "$H/out/MeitouHarness" "$MOUNTS_MOD" "$H/tools/fixture/out" >"$WORK/$save-$run.log" 2>&1 || true
    }
    # 1. The released tool, as is. It runs no data phase, so it proves loading and determinism, not the records.
    case " $RUNS " in *" base "*)
        "$TOOLS" mod-check "$WORK/$save" --ticks 2000 --mod "$KR" --mod "$VF" \
            --mod "$H/out/MeitouHarness" --mod "$MOUNTS_MOD" >"$WORK/$save-base.log" 2>&1 || true ;;
    esac
    # 2. The same comparison with the data phase run first, and the scripted fixture mod.
    scripted fixture "" 2500
    # 3. Played 130 ticks with a wagon under way, saved, and every run of the comparison loads that save.
    scripted persist persist 900 --save-after 130
    # 4. Passengers, what happens to them, and packing up.
    scripted crew crew 2000
    # 5. Seats given as jobs (Board with Shift held), and a crew called back to its seats.
    scripted jobs jobs 2200
    # 5a. Which animals are hitched on their way past empty shafts, and who Board with Shift held may move out of a seat.
    scripted hitch hitch 1150
    # 6. Somebody in a bed or paused by a horn, hitching from every side, packing up with an item on the mouse, and a fight with the coachman down.
    scripted edge edge 2350
    # 7. Carts and wagons wrecked standing and under way, with people in them and beside them.
    scripted wreck wreck 2850
    # 8. What the engine puts into every animal shop of the world, restocked 200 times each.
    scripted shops shops 1150
    for run in $RUNS; do
        echo "== $save ($run)"
        grep -E 'loaded from|data phase|meitou-harness|harness-fixture|VehicleFramework:|not made|stopped for this world|^save |^PASS|^FAIL|^ok|^DIFF|rror|xception' "$WORK/$save-$run.log" | sort | uniq -c | sed 's/^ *1 //'
    done
done

if [ -n "${OLDSAVE:-}" ]; then
    rm -rf "${WORK:?}/oldsave"
    cp -r "$OLDSAVE" "$WORK/oldsave"
    HARNESS_SCENARIO=oldload HARNESS_EXPECT=${EXPECT:?} dotnet "$H/tools/runner/out/DataCheck.dll" "$WORK/oldsave" 200 "$KR" "$VF" \
        "$H/out/MeitouHarness" "$MOUNTS_MOD" "$H/tools/fixture/out" >"$WORK/oldsave.log" 2>&1 || true
    echo "== save made by 0.2.0"
    grep -E 'loaded|meitou-harness|harness-fixture|not made|stopped for this world|^PASS|^FAIL|^ok|^DIFF|rror|xception' "$WORK/oldsave.log" | sort | uniq -c | sed 's/^ *1 //'
fi
