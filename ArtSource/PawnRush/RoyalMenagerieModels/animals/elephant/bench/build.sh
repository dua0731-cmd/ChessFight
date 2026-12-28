#!/bin/bash
# build.sh <name> <source root>: compiles the real elephant sources with the stand-in into <name>.dll
H="$(cd "$(dirname "$0")" && pwd)"; U="/c/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data"; name=$1; src=${2:-$H/../../../../../..}; mkdir -p "$H/o"
FW="$U/NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21"; rsp="$H/$name.rsp"; : > "$rsp"
for d in System.Private.CoreLib System.Runtime System.Collections System.Linq System.Console System.Threading System.Threading.Tasks.Parallel System.IO.Compression System.Runtime.Extensions System.Threading.Thread System.Collections.Concurrent netstandard; do echo "-r:\"$(cygpath -m "$FW")/$d.dll\"" >> "$rsp"; done
echo "-nologo -noconfig -nostdlib+ -optimize+ -langversion:latest -nowarn:CS0649,CS0414,CS0169,CS0660,CS0661,CS8632,CS0108,CS0114,CS1701,CS0162 -target:exe -out:\"$(cygpath -m "$H")/$name.dll\"" >> "$rsp"
for f in "$H/Shim.cs" "$H/Main.cs" "$H/NetStub.cs" "$src"/Assets/Scripts/PawnRush/RoyalMenagerieTimes.Elephants.cs "$src"/Assets/Scripts/PawnRush/RoyalMenagerieMovers.Elephants.cs "$src"/Assets/Scripts/PawnRush/RoyalMenagerieDressing.Elephant*.cs; do echo "\"$(cygpath -m "$f")\"" >> "$rsp"; done
"$U/NetCoreRuntime/dotnet.exe" "$(cygpath -m "$U/DotNetSdkRoslyn/csc.dll")" @"$(cygpath -m "$rsp")" || exit 1
echo '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.21"},"configProperties":{"System.GC.Concurrent":false}}}' > "$H/$name.runtimeconfig.json"
echo built $name
