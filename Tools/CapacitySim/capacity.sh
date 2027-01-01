#!/usr/bin/env bash
# Linux (a cloud session): builds the crowd simulation with the .NET SDK - the game's own SteamSession and Core rules as they are - and
# runs a list of runs, a few at a time (on a PC: Run-CapacitySim.ps1).
#   bash Tools/CapacitySim/capacity.sh runs/reach.txt [out name] [how many at once] [only the lines with this in them]
#   bash Tools/CapacitySim/capacity.sh - name key=value ...      one run alone, its report on the screen
# Results: Temp/CapacitySim/out/<out name>/<run>.txt (the report), .jsonl (the numbers, one line for each time it was run).
set -eu
here=$(cd "$(dirname "$0")" && pwd); repo=$(cd "$here/../.." && pwd); bin=$repo/Temp/CapacitySim/linux
home=$(dirname "$(readlink -f "$(command -v dotnet)")")
csc=$(ls "$home"/sdk/*/Roslyn/bincore/csc.dll | tail -1); runtime=$(ls -d "$home"/shared/Microsoft.NETCore.App/* | tail -1)
mkdir -p "$bin"
refs=(); for dll in "$runtime"/System*.dll "$runtime"/mscorlib.dll "$runtime"/netstandard.dll; do case $dll in *Native*) ;; *) refs+=("-r:$dll");; esac; done
dotnet "$csc" -nologo -optimize+ -langversion:latest -nowarn:1701,1702,8632,649,414,169 -target:exe "-out:$bin/CrowdSim.dll" "${refs[@]}" \
  "$repo"/Assets/Scripts/Core/*.cs "$repo"/Assets/Prototype/PawnRush/Scripts/Core/*.cs "$repo"/Assets/Scripts/Network/SteamSession*.cs "$repo"/Assets/Scripts/Network/SteamRegion.cs \
  "$here"/SteamWorld.cs "$here"/World.cs "$here"/CrowdSim.cs
echo "{\"runtimeOptions\":{\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"$(basename "$runtime")\"},\"configProperties\":{\"System.GC.Concurrent\":false,\"System.GC.Server\":false,\"System.Globalization.Invariant\":true}}}" > "$bin/CrowdSim.runtimeconfig.json"
if [ "${1:--}" = - ]; then [ $# = 0 ] || shift; exec dotnet "$bin/CrowdSim.dll" "$@"; fi
list=$1; [ -f "$here/$1" ] && list=$here/$1
out=$repo/Temp/CapacitySim/out/${2:-$(basename "$list" .txt)}; mkdir -p "$out"
runs() { grep -v '^#' "$list" | grep -v '^[[:space:]]*$' | grep -e "${4:-}"; }
runs "$@" | xargs -P "${3:-$(nproc)}" -I{} bash -c 'name=${1%% *}; dotnet "$3" $1 "out=$2/$name.jsonl" > /dev/null 2> "$2/$name.err" || echo "$name: failed, see $2/$name.err"' run {} "$out" "$bin/CrowdSim.dll"
runs "$@" | while read -r name rest; do [ -f "$out/$name.txt" ] && cat "$out/$name.txt"; done
