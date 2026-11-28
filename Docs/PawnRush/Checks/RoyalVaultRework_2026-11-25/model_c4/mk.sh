#!/bin/sh
# mk.sh Main.cs  -- compile the Rules copy + Model.cs + H1.cs (helpers) + the main file, run it
U="C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data"
OUT=${1%.cs}.dll
EXTRA=""
[ "$1" != "H1.cs" ] && EXTRA="-main:${1%.cs}"
"$U/NetCoreRuntime/dotnet.exe" "$U/DotNetSdkRoslyn/csc.dll" -nologo -noconfig -nostdlib+ -target:exe -langversion:9 -optimize+ -nowarn:CS0219 $EXTRA \
  "-r:$U/NetStandard/ref/2.1.0/netstandard.dll" -out:$OUT ${RULES:-RoyalVaultRules.cs} SortingYardRules.cs ChessPieces.cs Model.cs H1.cs "$@" || exit 1
cp -f Harness.runtimeconfig.json ${OUT%.dll}.runtimeconfig.json
"$U/NetCoreRuntime/dotnet.exe" $OUT
