import re,sys,glob
n=sys.argv[1]; det=len(sys.argv)>2
for s in ['rest','follow','behind','across','miss']:
    best={}; heads=[]
    for c in ['1000','1511.3','2207.7']:
        t=open(f'o/{s}_{c}_{n}.txt',encoding='utf-8',errors='replace').read()
        h=t.split('\n')[0]; mv=[float(x) for x in re.search(r'moved ([\d. ]+) m',h)[1].split()]; st=[float(x) for x in re.search(r'still ([\d. ]+) s',h)[1].split()]; lg=[float(x) for x in re.search(r'longest ([\d. ]+) \|',h)[1].split()]; sl=[float(x) for x in re.search(r'slide mean ([\d. ]+) max',h)[1].split()]; mx=float(re.search(r'max ([\d.]+) \(',h)[1]); mw=re.search(r'max [\d.]+ \(([^)]*)\)',h)[1]
        heads.append(f"moved {sum(mv)/4:.2f} still {sum(st)/4:.1f} longest {max(lg):.1f} slide {max(sl):.3f}/{mx:.2f} ({mw})")
        for k,pat in [('bone',r'bone ([\d.]+) m/s \[(.*)'),('spin',r'spin (\d+) \[(.*)'),('kick',r'kick (\d+) \[(.*)')]:
            for m in re.finditer(pat,t):
                if float(m[1])>best.get(k,(0,))[0]: best[k]=(float(m[1]),c,m[2])
    print('==',s,'| '.join(heads) if det else heads[0]+' ..')
    for k in best: print('   ',k,best[k][0],best[k][1],best[k][2][:230])
