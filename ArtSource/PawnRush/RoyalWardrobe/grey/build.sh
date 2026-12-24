#!/usr/bin/env bash
# Builds the wardrobe's grey box without Unity (its builder compiled against the stand-ins beside this file) and writes it down, for ../join/grey.py.
#   build.sh OUT [TIME]      OUT/objects.jsonl and OUT/meshes.bin; TIME: the obstacle clock the machines stand at (seconds, 0 by itself)
# Needs dotnet (its C# compiler) and mono.
set -e
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
scripts="$here/../../../../Assets/Scripts"
rush="$scripts/PawnRush"
refs=/usr/lib/mono/4.5
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
roslyn="$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)"
csc() { dotnet "$roslyn" -nologo -noconfig -nostdlib+ -langversion:preview -nowarn:414,649,169,8632,0618,0108,0109,0660,0661 -r:$refs/mscorlib.dll -r:$refs/System.dll -r:$refs/System.Core.dll "$@"; }
csc -target:library -out:"$work/ChessFight.Network.Core.dll" "$scripts"/Core/*.cs
csc -target:exe -r:"$work/ChessFight.Network.Core.dll" -out:"$work/dump.exe" "$here"/Engine.cs "$here"/Project.cs "$here"/Dump.cs \
  "$rush"/RoyalWardrobeBuilder*.cs "$rush"/RoyalVaultLook.cs "$rush"/CourseBuilder.cs "$rush"/YardKit.cs
mono "$work/dump.exe" "$1" "${2:-0}"
