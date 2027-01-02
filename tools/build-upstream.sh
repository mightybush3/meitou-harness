#!/bin/sh
# Builds Meitou Vehicle Framework and Mad Beep against Meitou.References 0.60.0 into upstream-build/<id>/ (ready for --mod).
# Sources are exported from the clones in upstream/ at the pinned commits; the clones are not modified. Nothing is installed.
#
#   tools/build-upstream.sh            pins below: VF v0.6.0, what Steam installs (meitou.json accepts 0.5.0 and later), and Mad Beep v0.4.3
#   VF_COMMIT=v0.5.4 tools/build-upstream.sh   to re-check another commit (the version label is read from that commit's mod/meitou.json)
#   VF_CLONE=<path> MB_CLONE=<path> tools/build-upstream.sh   clones kept elsewhere (a new git worktree has no upstream/ folder)
#   v0.6.0 was VF ebde80b (2027-01-01) and v0.4.3 Mad Beep 5999313 (2026-12-26) when pinned: tags can move, so check `git rev-parse v0.6.0^{commit}`.
set -eu

ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
# MSBuild needs a drive path under Git Bash.
command -v cygpath >/dev/null && ROOT=$(cygpath -m "$ROOT")

VF_CLONE=${VF_CLONE:-$ROOT/upstream/VehicleFramework}
MB_CLONE=${MB_CLONE:-$ROOT/upstream/MadBeep}
VF_COMMIT=${VF_COMMIT:-v0.6.0}
MB_COMMIT=${MB_COMMIT:-v0.4.3}
REF=${MEITOU_GAME_DIR:-${USERPROFILE:-$HOME}/.nuget/packages/meitou.references/0.60.0/assemblies/net11.0/ref}
OUT="$ROOT/upstream-build"

# pinned <clone> <commit> <its variables>: stops here when the clone does not have the commit. Asked of both clones before anything
# is deleted, so a clone that was not fetched costs no build that is already there.
pinned() {
    git -C "$1" rev-parse --verify -q "$2^{commit}" >/dev/null 2>&1 && return 0
    echo "build-upstream: no commit '$2' in the clone '$1', or no clone there." >&2
    echo "  Fetch its tags (git -C \"$1\" fetch --tags), or name another clone or commit with $3. Nothing was deleted." >&2
    exit 1
}

# version_of <clone> <commit>: the "version" in that commit's mod/meitou.json, so the build is labelled with what it is.
version_of() {
    git -C "$1" show "$2:mod/meitou.json" | sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' | head -n 1
}

# build <clone> <id> <commit> <version> [msbuild args...]
build() {
    clone=$1 id=$2 commit=$3 version=$4
    shift 4
    src="$OUT/src/$id"
    rm -rf "$src" "${OUT:?}/$id"
    mkdir -p "$src" "$OUT/$id"
    git -C "$clone" archive "$commit" | tar -x -C "$src"
    # From the source folder, where global.json selects the SDK.
    (cd "$src" && dotnet build "src/$id/$id.csproj" -c Release --nologo -v q -p:MeitouGameDir="$REF" -p:Version="$version" "$@")
    cp -r "$src/mod/." "$OUT/$id/"
    cp "$src/src/$id/bin/Release/net11.0/$id.dll" "$src/src/$id/bin/Release/net11.0/$id.pdb" "$src/LICENSE" "$OUT/$id/"
    echo "built $id $version from $clone@$commit"
}

pinned "$VF_CLONE" "$VF_COMMIT" "VF_CLONE and VF_COMMIT"
pinned "$MB_CLONE" "$MB_COMMIT" "MB_CLONE and MB_COMMIT"

build "$VF_CLONE" VehicleFramework "$VF_COMMIT" "$(version_of "$VF_CLONE" "$VF_COMMIT")"
build "$MB_CLONE" MadBeep "$MB_COMMIT" "$(version_of "$MB_CLONE" "$MB_COMMIT")" \
    -p:VehicleFrameworkDll="$OUT/src/VehicleFramework/src/VehicleFramework/bin/Release/net11.0/VehicleFramework.dll"
