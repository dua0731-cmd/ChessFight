#!/usr/bin/env bash
# Linux (a cloud session): builds NetSim with the .NET SDK and runs it. bash Tools/NetSim/netsim.sh runs/runon.txt seeds=100
set -eu
here=$(cd "$(dirname "$0")" && pwd); repo=$(cd "$here/../.." && pwd); bin=$repo/Temp/NetSim
csc=$(ls "$(dirname "$(readlink -f "$(command -v dotnet)")")"/sdk/*/Roslyn/bincore/csc.dll | tail -1)
runtime=$(ls -d "$(dirname "$(readlink -f "$(command -v dotnet)")")"/shared/Microsoft.NETCore.App/* | tail -1)
mkdir -p "$bin"
refs=(); for dll in "$runtime"/System*.dll "$runtime"/mscorlib.dll "$runtime"/netstandard.dll; do case $dll in *Native*) ;; *) refs+=("-r:$dll");; esac; done
dotnet "$csc" -nologo -optimize+ -langversion:latest -nowarn:1701,1702,8632,649,414,169 -target:exe "-out:$bin/NetSim.dll" "${refs[@]}" \
  "$repo"/Assets/Scripts/Core/*.cs "$repo"/Assets/Prototype/PawnRush/Scripts/Core/*.cs "$here"/*.cs
echo "{\"runtimeOptions\":{\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"$(basename "$runtime")\"},\"configProperties\":{\"System.Globalization.Invariant\":true}}}" > "$bin/NetSim.runtimeconfig.json"
[ $# -gt 0 ] && [ -f "$here/$1" ] && set -- "$here/$1" "${@:2}"
exec dotnet "$bin/NetSim.dll" "$@"
