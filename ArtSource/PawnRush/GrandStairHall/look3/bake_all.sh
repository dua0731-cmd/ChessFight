B=${BLENDER:-blender}; cd $LOOK3_WORK
"$B" -b --python $LOOK3_WORK/c_bake.py -- 384 bounce,first,sun,ao,near 2>&1 | grep -E "@@|Error|error" 
"$B" -b --python $LOOK3_WORK/c_bake.py -- 384 bounce,first,sun,ao,near M3_Statue 2>&1 | grep -E "@@|Error|error"
"$B" -b --python $LOOK3_WORK/c_bake.py -- 384 bounce,first,sun,ao deep 2>&1 | grep -E "@@|Error|error"
echo finished; date
