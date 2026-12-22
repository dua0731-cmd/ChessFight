#!/bin/bash
# tools/go.sh <Piece> [views]: paint one piece and print only what matters
cd "$(dirname "$0")/.."; "/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --python-exit-code 1 --python paint_skin3.py -- "$@" > $1/work/paint.log 2>&1; echo "$1 exit $?"; grep -E 'PAINTED|CAL|OUTLINE|Error|, line ' $1/work/paint.log | tail -${TAIL:-40}
