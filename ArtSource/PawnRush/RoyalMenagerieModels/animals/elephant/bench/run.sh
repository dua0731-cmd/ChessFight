#!/bin/bash
H="$(cd "$(dirname "$0")" && pwd)"; U="/c/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data"; n=$1; shift; cd "$H" && "$U/NetCoreRuntime/dotnet.exe" $n.dll "$@"
