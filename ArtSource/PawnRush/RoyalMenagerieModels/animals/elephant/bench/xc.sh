#!/bin/bash
# xc.sh <builds…>: the catch rate of each, at once
for v in "$@"; do bash run.sh $v cross rounds=300 > o/x_$v.txt 2>&1 & done; wait; for v in "$@"; do echo "$v $(head -1 o/x_$v.txt)"; done
