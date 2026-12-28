#!/bin/bash
# sweep.sh <rounds> <builds...>: m = six of xc.sh's kinds, k = one each of six other kinds together, s = each of those alone; caught %, red rings, seconds
r=$1; shift; K=sprint,late,jump,dive,ldive,spam; i=0
for v in "$@"; do bash run.sh $v cross rounds=$r > o/m_$v.txt & bash run.sh $v cross rounds=$r kinds=$K > o/k_$v.txt & bash run.sh $v cross solo rounds=$((r*2)) kinds=$K > o/s_$v.txt & i=$((i+1)); [ $((i%4)) = 0 ] && wait; done; wait
for p in m k s; do echo "== $p"; for v in "$@"; do echo "$v: $(sed -E 's/, by elephant.*missed/ missed/; s/, stuck 0; two at least.*//; s/cross.*caught/caught/' o/${p}_$v.txt)"; done; done
