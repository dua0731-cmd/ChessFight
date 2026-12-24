#!/usr/bin/env bash
# The game's own eagle code on the model's bones, without Unity: run.sh <folder> [film | answers] writes <folder>/poses.json (and film.json and intro.json, or answers.json) and holds the plain
# poses against pose2.py. Needs the .NET SDK (csc) and mono, as Tools/run-tests-linux.sh does.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../../../../.." && pwd)
out=$1
m=/usr/lib/mono/4.5
mkdir -p "$out/gen"
python3 "$here/cut.py" "$out/gen"
[ -f "$out/skel.txt" ] || python3 "$here/game.py" skel "$out"
dotnet "$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)" -nologo -noconfig -nostdlib+ -langversion:9 -nowarn:414,649,169,8632,219 \
  -r:$m/mscorlib.dll -r:$m/System.dll -r:$m/System.Core.dll "$here"/*.cs "$out"/gen/*.cs "$repo"/Assets/Scripts/Gameplay/EagleBody*.cs -out:"$out/h.exe"
mono "$out/h.exe" "$out" "${@:2}"
python3 "$here/compare.py" "$out"
