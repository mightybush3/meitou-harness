#!/bin/sh
# Builds Meitou Vehicle Framework and Mad Beep against Meitou.References 0.47.1 into upstream-build/<id>/ (ready for --mod).
# Sources are exported from the clones in upstream/ at the pinned commits; the clones are not modified. Nothing is installed.
#
#   tools/build-upstream.sh            pins below (the v0.4.3 release tags of both, the versions on the Workshop for 0.47.x)
#   VF_COMMIT=v0.4.2 tools/build-upstream.sh   to re-check another commit (the version label is read from that commit's mod/meitou.json)
#   v0.4.3 was VF 6e5c5fc and Mad Beep 5999313 when pinned (2026-12-24): tags can move, so check `git rev-parse v0.4.3^{commit}`.
set -eu

ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
# MSBuild needs a drive path under Git Bash.
command -v cygpath >/dev/null && ROOT=$(cygpath -m "$ROOT")

VF_COMMIT=${VF_COMMIT:-v0.4.3}
MB_COMMIT=${MB_COMMIT:-v0.4.3}
REF=${MEITOU_GAME_DIR:-${USERPROFILE:-$HOME}/.nuget/packages/meitou.references/0.47.1/assemblies/net11.0/ref}
OUT="$ROOT/upstream-build"

# version_of <repo> <commit>: the "version" in that commit's mod/meitou.json, so the build is labelled with what it is.
version_of() {
    git -C "$ROOT/upstream/$1" show "$2:mod/meitou.json" | sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' | head -n 1
}

# build <repo> <id> <commit> <version> [msbuild args...]
build() {
    repo=$1 id=$2 commit=$3 version=$4
    shift 4
    src="$OUT/src/$id"
    rm -rf "$src" "${OUT:?}/$id"
    mkdir -p "$src" "$OUT/$id"
    git -C "$ROOT/upstream/$repo" archive "$commit" | tar -x -C "$src"
    # From the source folder, where global.json selects the SDK.
    (cd "$src" && dotnet build "src/$id/$id.csproj" -c Release --nologo -v q -p:MeitouGameDir="$REF" -p:Version="$version" "$@")
    cp -r "$src/mod/." "$OUT/$id/"
    cp "$src/src/$id/bin/Release/net11.0/$id.dll" "$src/src/$id/bin/Release/net11.0/$id.pdb" "$src/LICENSE" "$OUT/$id/"
    echo "built $id $version from $repo@$commit"
}

build VehicleFramework VehicleFramework "$VF_COMMIT" "$(version_of VehicleFramework "$VF_COMMIT")"
build MadBeep MadBeep "$MB_COMMIT" "$(version_of MadBeep "$MB_COMMIT")" \
    -p:VehicleFrameworkDll="$OUT/src/VehicleFramework/src/VehicleFramework/bin/Release/net11.0/VehicleFramework.dll"
