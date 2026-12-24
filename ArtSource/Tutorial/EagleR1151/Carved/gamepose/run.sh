#!/usr/bin/env bash
# The game's own pose code on the third royal eagle's bones, without Unity: writes <work>/gamepose/out.json and meta.txt, then holds the
# result against pose.py. Needs the .NET SDK (csc) and mono, as Tools/run-tests-linux.sh does.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../../../../.." && pwd)
out=${EAGLE_WORK:-/tmp/eagle_carved}/gamepose
m=/usr/lib/mono/4.5
mkdir -p "$out"
python3 "$here/skel.py"
dotnet "$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)" -nologo -noconfig -nostdlib+ -langversion:9 -nowarn:414,649,169,8632 \
  -r:$m/mscorlib.dll -r:$m/System.dll -r:$m/System.Core.dll "$here"/Shim.cs "$here"/Harness.cs "$here"/Film.cs "$repo"/Assets/Scripts/Gameplay/EagleBody*.cs -out:"$out/h.exe"
mono "$out/h.exe" "$out"
mono "$out/h.exe" "$out" film.json
python3 "$here/compare.py"
