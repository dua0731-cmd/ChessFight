# everything from the raw parts to the finished files in out/ (14 minutes; the Unity bench must be ready)
B=${BLENDER:-blender}; PY=${PY:-python}; cd $LOOK3_WORK; set -e
[ -n "$SKIP" ] || "$B" -b --factory-startup --python $LOOK3_WORK/a3_open.py 2>&1 | grep -E "@@|Error|line " | cut -c1-260
"$PY" -X utf8 a4_air.py | tail -4 | cut -c1-200
bash $LOOK3_BENCH/bench.sh do "visible $LOOK3_WORK/tris.bin $LOOK3_WORK/places_air.bin $LOOK3_WORK/seen_air.bin 512" 900
"$PY" -X utf8 a5_sides.py | tail -5 | cut -c1-240
"$PY" -X utf8 b_build.py 4096 | tail -5 | cut -c1-240
bash bake_all.sh > bake_all.log 2>&1; grep -E "Error|line " bake_all.log || true
bash after_bake.sh
