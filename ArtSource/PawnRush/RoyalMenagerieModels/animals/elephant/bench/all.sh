#!/bin/bash
# all.sh <build> [cols]: every scenario with several start clocks, one line each
n=$1; for s in rest follow behind across miss; do for c in 1000 1511.3 2207.7; do bash run.sh $n s=$s clock=$c dur=26 out=o/${s}_${c}_$n > o/${s}_${c}_$n.txt 2>&1 & done; done; wait
"/c/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" sum.py $n $2
