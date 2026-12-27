#!/usr/bin/env bash
# The reception's still parts as numbers for bake.py, from the game's own code: still.sh still.bin (needs the dotnet SDK and mono)
set -e
root="$(cd "$(dirname "$0")/../../../.." && pwd)"
core="$root/Assets/Scripts/Core"
mono_lib=/usr/lib/mono/4.5
csc="$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)"
exe="$(mktemp -d)/Still.exe"
dotnet "$csc" -nologo -noconfig -nostdlib+ -langversion:9 -r:$mono_lib/mscorlib.dll -r:$mono_lib/System.dll -r:$mono_lib/System.Core.dll \
  -out:"$exe" "$root/ArtSource/PawnRush/GrandStairHall/regalia/Still.cs" "$core"/StairHall*.cs "$core"/HallMason*.cs "$core"/HallRope.cs
mono "$exe" "$1"
