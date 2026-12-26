import csv,sys,math
f=sys.argv[1]; lim=float(sys.argv[2]) if len(sys.argv)>2 else 120
R={}
for r in csv.DictReader(open(f)): R.setdefault(int(r['e']),[]).append(r)
hits=[]
for e,rows in R.items():
    for n in ['fl','fr','hl','hr']:
        P=[tuple(float(r[n+c]) for c in 'xyz') for r in rows]; T=[float(r['t']) for r in rows]
        for i in range(2,len(P)):
            d1=[(P[i][k]-P[i-1][k])*60 for k in range(3)]; d0=[(P[i-1][k]-P[i-2][k])*60 for k in range(3)]
            a=math.dist(d1,d0)*60
            if a>lim: hits.append((round(a),e,n,T[i],[round(x,2) for x in d0],[round(x,2) for x in d1],[round(x,2) for x in P[i]],rows[i]['doing'],rows[i]['v'],rows[i]['w']))
hits.sort(reverse=True)
for h in hits[:int(sys.argv[3]) if len(sys.argv)>3 else 8]: print(h)
