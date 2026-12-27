B=${BLENDER:-blender}; PY=${PY:-python}; cd $LOOK3_WORK
"$B" -b --factory-startup --python $LOOK3_WORK/shade.py > log_shade.txt 2>&1 &
"$B" -b --factory-startup --python $LOOK3_WORK/light.py 2>&1 | grep -E "@@|Error|line " | cut -c1-200
"$PY" -X utf8 e_pack.py > log_pack.txt 2>&1 & "$PY" -X utf8 field.py > log_field.txt 2>&1 & wait
grep -E "Error|line " log_pack.txt log_field.txt log_shade.txt; tail -3 log_pack.txt | cut -c1-300; tail -2 log_field.txt | cut -c1-200; grep "@@" log_shade.txt | tail -2 | cut -c1-200; "$PY" -X utf8 rays.py; date
