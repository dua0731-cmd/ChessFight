#!/bin/bash
# run.sh <out folder> held <json> | film <bin> <giraffe> <from> <seconds> <fps> | look
o=$1; shift; "/c/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data/NetCoreRuntime/dotnet.exe" "$(cygpath -m "$o")/g.dll" "$@"
