#!/bin/bash
# tools/build.sh <Piece> ...: game models, one Blender at a time (two at once ran out of memory for Set2)
cd "$(dirname "$0")/.."
for p in "$@"; do "/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --python-exit-code 1 --python build_skin3.py -- $p > $p/work/build.log 2>&1; echo "$p exit $?"; grep -aE '^HIGH|^UV|^triangles|^baked|^COVER|^FIT|^BUILT|Error|, line ' $p/work/build.log; done
