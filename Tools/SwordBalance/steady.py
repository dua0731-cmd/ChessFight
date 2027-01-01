# python steady.py <folder,folder,...: every run there is, for the curve> [folder ...: those to show]
# falls a seat by each skill, steadied: hits a seat (many) x the chance of a fall at that push (one curve for every skill and
# every run) x how much better or worse than the curve that skill's hits are (every run together).
import sys,os,collections
import table as an
import numpy as np
C=collections.Counter
HIT={'King':('KingCounterHit','KingLandHit','KingDecreeHit'),'Queen':('QueenCrownHit','QueenDarkHit','QueenChainHit'),'Rook':('RookHit','RookBreak','RookKeepHit'),'Bishop':('BishopHit','BishopSlideHit','BishopShadeHit'),'Knight':('KnightHit','KnightKickHit','KnightMoonHit')}
KC=('Skill','Edge','Third');FLAT={'QueenChainHit','KnightKickHit','RookBreak','KingLandHit'}   # not a push's: by use or hit alone
def rows(n):
    M=an.load([n]);per={p:C() for p in an.P};push=collections.defaultdict(list)
    for m in M:
        for s in m['seats']:
            for k,v in s.items():
                if k not in('p','t'): per[s['p']][k]+=v
            per[s['p']]['N']+=1
        for k,v in m['push'].items(): push[k]+=v
    out={}
    for p in an.P:
        for h,c in zip(HIT[p],KC):
            hits=per[p]['hit:'+h] if h!='RookBreak' else per[p]['use:EdgeCast']
            d=push.get(p+':'+h,[]);out[p,h]=(hits,per[p]['kill:'+c]+(per[p]['kill:Collapse'] if c=='Edge' else 0),float(np.median(d)) if d else 0.)
        out[p,'Sword']=(per[p]['hit:Sword'],per[p]['kill:Sword'],float(np.median(push[p+':Sword'])))
    return len(M),per,out
if __name__=='__main__':
    pool=sys.argv[1].split(',');show=sys.argv[2:] or pool
    D={n:rows(n) for n in dict.fromkeys(pool+show)}
    X=[(d,h,k) for n in pool for (p,s),(h,k,d) in D[n][2].items() if s not in FLAT and s!='QueenCrownHit' and h]
    x,h,k=map(np.array,zip(*[(float(a),float(b),float(c)) for a,b,c in X]))
    A=np.stack([x,x*x],1)*np.sqrt(h)[:,None];c,*_=np.linalg.lstsq(A,(k/h)*np.sqrt(h),rcond=None)
    f=lambda d:max(0.,c[0]*d+c[1]*d*d)
    fac={}
    for p in an.P:
        for s in HIT[p]:
            hh=[D[n][2][p,s] for n in pool];e=sum(a*(1. if s in FLAT else f(d)) for a,b,d in hh);kk=sum(b for a,b,d in hh)
            fac[s]=(kk+(0 if s in FLAT else 6))/max(1e-9,e+(0 if s in FLAT else 6))
    print('chance of a fall a hit:',' '.join(f'{d:.1f}m {100*f(d):.0f}%' for d in(1.3,1.7,2.1,2.5,2.9,3.3,3.7)),'| skill x curve:',' '.join(f'{s} {v:.2f}' for s,v in fac.items() if s not in FLAT))
    for n in show:
        m,per,o=D[n];print(f'== {os.path.basename(os.path.normpath(n))} ({m} matches)');T=[]
        for p in an.P:
            N=per[p]['N'];e=[o[p,s][0]/N*fac[s]*(1. if s in FLAT else f(o[p,s][2])) for s in HIT[p]];real=(sum(per[p]['kill:'+c] for c in('Skill','Edge','Third','Collapse')))/N
            sw=o[p,'Sword'][0]/N*f(o[p,'Sword'][2]);ult=per[p]['kill:Ultimate']/N;T.append((p,e,sum(e),real,sw,ult,sum(e)+sw+ult,(per[p]['falls']-per[p]['self'])/N))
        ms=sum(t[2] for t in T)/5;mt=sum(t[6] for t in T)/5
        for p,e,se,real,sw,ult,tot,fl in T: print(f"  {an.KO[p]:4} F {e[0]:.2f} E {e[1]:.2f} third {e[2]:.2f} = skills {se:.2f} ({100*(se/ms-1):+.0f}%; counted {real:.2f}) | sword {sw:.2f} ult {ult:.2f} | all {tot:.2f} ({100*(tot/mt-1):+.0f}%) | felled by foes {fl:.2f}")
        print(f"  skills' share {100*sum(t[2] for t in T)/sum(t[6] for t in T):.0f}%")
