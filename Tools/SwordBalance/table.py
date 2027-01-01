# The table of Tools/Run-SwordBalance.ps1: python table.py <folder> [folder ...] (the folders are counted together).
import sys,glob,json,collections,os,math
P=['King','Queen','Rook','Bishop','Knight'];KO=dict(King='킹',Queen='퀸',Rook='룩',Bishop='비숍',Knight='나이트')
def load(names):
    M=[]
    for n in names:
        for f in sorted(glob.glob(os.path.join(n,'s*.jsonl'))):
            for l in open(f,encoding='utf-8'):
                d=json.loads(l)
                if 'error' in d: print('ERROR',d); continue
                if len(d['seats'])==8: M.append(d)
    return M
C=collections.Counter
def kills(s): return sum(v for k,v in s.items() if k.startswith('kill:'))
def main(names):
    M=load(names);n=len(M)
    if not n: print('no matches');return
    tot=C();self_=0;falls=0;per={p:C() for p in P};seats=C();push=collections.defaultdict(list);win=C();wn=C()
    sq={p:[] for p in P}
    for m in M:
        d=m['w']-m['b'];cw=C(s['p'] for s in m['seats'] if s['t']==0);cb=C(s['p'] for s in m['seats'] if s['t']==1)
        for p in P:
            if cw[p]!=cb[p]: wn[p]+=1; win[p]+=(.5 if d==0 else float((d>0)==(cw[p]>cb[p])))
        for s in m['seats']:
            p=s['p'];seats[p]+=1;falls+=s['falls'];self_+=s['self']
            for k,v in s.items():
                if k not in('p','t'): per[p][k]+=v
            for k,v in s.items():
                if k.startswith('kill:'): tot[k[5:]]+=v
            sq[p].append((kills(s),s['falls'],kills(s)-s['falls']))
        for k,v in m['push'].items(): push[k]+=v
    cred=sum(tot.values());wall=sum(m['wall'] for m in M)/n
    print(f"판 {n}  분당 점수 {sum(m['w']+m['b'] for m in M)/n/4:.1f}  점수 {sum(m['w']+m['b'] for m in M)/n:.1f}  판당 실제 {wall:.0f}초")
    grp={'칼':tot['Sword'],'스킬':tot['Skill']+tot['Edge']+tot['Collapse']+tot['Third'],'궁극기':tot['Ultimate']}
    print('처치 가운데',{k:f'{v/cred*100:.0f}%' for k,v in grp.items()},' 떨어짐 가운데 스스로 %.0f%%'%(self_/falls*100),'| F %.0f E %.0f(바닥 %.0f) 셋째 %.0f'%tuple(100*tot[k]/cred for k in('Skill','Edge','Collapse','Third')))
    K=sum(kills(s) for m in M for s in m['seats'])/sum(seats.values())
    print('기물     자리 처치 ±   떨어짐(스스로) 차   | 칼   F    E    셋째 궁 | 스킬합 | 이긴 몫')
    for p in P:
        a=per[p];N=seats[p];q=sq[p];k=sum(x[0] for x in q)/N;sd=(sum((x[0]-k)**2 for x in q)/(N-1))**.5/N**.5
        df=[x[2] for x in q];dm=sum(df)/N;ds=(sum((x-dm)**2 for x in df)/(N-1))**.5/N**.5
        g=lambda *c:sum(a['kill:'+x] for x in c)/N
        sk=g('Skill','Edge','Collapse','Third')
        print(f"{KO[p]:4} {N:4} {k:5.2f}±{sd:.2f} {a['falls']/N:5.2f}({a['self']/N:.2f}) {dm:+5.2f}±{ds:.2f} | {g('Sword'):.2f} {g('Skill'):.2f} {g('Edge','Collapse'):.2f} {g('Third'):.2f} {g('Ultimate'):.2f} | {sk:.2f} | {win[p]/max(1,wn[p])*100:.0f}% ({wn[p]})")
    try:
        import numpy as np
        X=np.array([[sum(1 for s in m['seats'] if s['t']==0 and s['p']==p)-sum(1 for s in m['seats'] if s['t']==1 and s['p']==p) for p in P] for m in M],float)
        y=np.array([m['w']-m['b'] for m in M],float)
        A=np.vstack([X,np.ones((1,5))*3]);b=np.append(y,0)   # centred: the five add to nought
        c,_,_,_=np.linalg.lstsq(A,b,rcond=None);res=y-X@c;s2=(res@res)/max(1,n-4);se=np.sqrt(np.diag(np.linalg.pinv(A.T@A))*s2)
        print('한 명이 점수 차에 더하는 몫:',' '.join(f'{KO[p]} {c[i]:+.1f}±{se[i]:.1f}' for i,p in enumerate(P)),' (승점 차의 흔들림 %.1f)'%y.std())
    except ImportError: pass
    print('스킬마다: 한 판에 쓴 수, 한 번에 맞힘, 한 번에 떨어뜨림, 떨어뜨림/맞힘')
    U={'F':('use:Cast','Skill'),'E':('use:EdgeCast','Edge'),'셋째':('use:ThirdCast','Third')}
    HIT={'King':{'F':['KingCounterHit','KingRepel'],'E':['KingLandHit'],'셋째':['KingDecreeHit']},'Queen':{'F':['QueenCrownHit'],'E':['QueenDarkHit'],'셋째':['QueenChainHit']},
         'Rook':{'F':['RookHit'],'E':[],'셋째':['RookKeepHit']},'Bishop':{'F':['BishopHit'],'E':['BishopSlideHit'],'셋째':['BishopShadeHit']},'Knight':{'F':['KnightHit'],'E':['KnightKickHit'],'셋째':['KnightMoonHit']}}
    for p in P:
        a=per[p];N=seats[p];o=[]
        for k,(u,c) in U.items():
            uses=a['use:QueenCrownCast'] if p=='Queen' and k=='F' else a[u];ki=a['kill:'+c]+(a['kill:Collapse'] if k=='E' else 0);h=sum(a['hit:'+x] for x in HIT[p][k])
            o.append(f"{k}: {uses/N:.1f}번 맞힘 {h/max(1,uses):.2f} 떨어뜨림 {ki/max(1,uses):.3f} ({ki/max(1,h)*100:.0f}%)")
        o.append(f"궁: {a['ults']/N:.2f}번 {a['kill:Ultimate']/max(1,a['ults']):.2f}명"); o.append(f"칼 맞힘 {a['hit:Sword']/N:.1f} ({a['kill:Sword']/max(1,a['hit:Sword'])*100:.1f}%)")
        print(KO[p],' | '.join(o))
        if a['use:QueenCrownCast'] or a['use:BishopSlide'] or a['use:KingParry']: print('    ',{k:round(a[k]/N,2) for k in('use:QueenCrownCast','use:BishopSlide','use:KingParry','use:Interrupted')})
    print('밀림 m (1초 뒤, 떨어지지 않은 것만):',{k:(round(sorted(v)[len(v)//2],2),len(v)) for k,v in sorted(push.items())})
if __name__=='__main__': main(sys.argv[1:])
