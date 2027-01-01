import sys,glob,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from sound import *
for p in sorted(sum((glob.glob(a) for a in sys.argv[1:]),[])):
    r=load(p); x=trim(r); lo,ce=spec(x); c,b=coin(x),boing(x)
    print(f"{os.path.basename(p)[:-4]:18s} {len(x)/SR:4.2f}s pk{peak(x):5.2f} raw{loud(r):6.1f} low{lo:4.0f}% mid{ce:6.0f} {'COIN%d '%c if c>=90 else ''}{'BOING%d'%b if b>=120 else ''}")
