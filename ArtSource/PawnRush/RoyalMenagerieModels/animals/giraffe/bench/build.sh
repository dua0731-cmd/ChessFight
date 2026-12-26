#!/bin/bash
# build.sh [folder of the two giraffe sources] [out folder]: the bench (Main.cs, the elephant bench's stand-in for Unity and the
# game's own two giraffe files) compiled with Unity's own compiler
H="$(cd "$(dirname "$0")" && pwd)"; U="/c/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data"
src=${1:-$H/../../../../../../Assets/Scripts/PawnRush}; out=${2:-$H/o}; mkdir -p "$out"
FW="$U/NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21"; rsp="$out/g.rsp"; : > "$rsp"
for d in System.Private.CoreLib System.Runtime System.Collections System.Linq System.Console System.Threading System.Runtime.Extensions System.Collections.Concurrent netstandard; do
  echo "-r:\"$(cygpath -m "$FW")/$d.dll\"" >> "$rsp"; done
echo "-nologo -noconfig -nostdlib+ -optimize+ -langversion:9 -nowarn:CS0649,CS0414,CS0169,CS0660,CS0661,CS8632,CS0108,CS0114,CS1701,CS0162 -target:exe -out:\"$(cygpath -m "$out")/g.dll\"" >> "$rsp"
for f in "$H/../../elephant/bench/Shim.cs" "$H/Main.cs" "$src/RoyalMenagerieTimes.Giraffes.cs" "$src/RoyalMenagerieTimes.GiraffeRig.cs"; do echo "\"$(cygpath -m "$f")\"" >> "$rsp"; done
"$U/NetCoreRuntime/dotnet.exe" "$(cygpath -m "$U/DotNetSdkRoslyn/csc.dll")" @"$(cygpath -m "$rsp")" || exit 1
echo '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.21"}}}' > "$out/g.runtimeconfig.json"
