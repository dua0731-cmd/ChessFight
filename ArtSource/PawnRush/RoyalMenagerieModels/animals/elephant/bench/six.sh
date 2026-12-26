#!/bin/bash
# six.sh <build> [seeds]: six crossing the board, posed, many times: the worst of each number and where
n=$1; k=${2:-16}; for s in $(seq 1 $k); do bash run.sh $n s=six seed=$s clock=$((1000 + s * 137)) dur=22 out=o/six_${s}_$n > o/six_${s}_$n.txt 2>&1 & [ $((s % 8)) = 0 ] && wait; done; wait
"/c/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" - $n $k <<'PY'
import sys,re
n,k=sys.argv[1],int(sys.argv[2]); w={}; tips=[]
for s in range(1,k+1):
    t=open(f'o/six_{s}_{n}.txt',encoding='utf-8').read()
    for key,rx in (('bone',r'bone ([\d.]+) m/s \[(.*?)\]\n'),('spin',r'spin ([\d.]+) \[(.*?)\]\n'),('kick',r'kick ([\d.]+) \[(.*?)\]\n'),('foot',r'foot mean ([\d.]+)( most [\d.]+)'),('miss',r'miss ([\d.]+)(.*)')):
        for m in re.finditer(rx,t):
            v=float(m.group(1))
            if key=='bone': tips.append(v)
            if v>w.get(key,(0,))[0]: w[key]=(v,s,m.group(2)[:210])
print(n); [print('  ',a,*b) for a,b in w.items()]; tips.sort(); print('   bone over 14:',sum(v>14 for v in tips),'over 16:',sum(v>16 for v in tips),'of',len(tips))
PY
