"""recipe.py's chosen drafts -> Assets/Resources/SwordFightSkillSfx: one clip a moment (the parts laid together, the lows turned down),
the loops as seamless wavs. Prints how long after (before: -) its moment each must start in the game: SwordFightSkillSfx.Trio.cs, Late.
Run: build.py's own --with list, export.py <out folder>"""
import sys,os
DEST=os.path.abspath(sys.argv[1]); HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
sys.argv=['build.py','x','x',os.path.join(HERE,'game_check')]
src=open(os.path.join(HERE,'build.py'),encoding='utf-8').read().split('\ndata=[]\n')[0]
HERE_FILE=os.path.join(HERE,'build.py'); exec(compile(src.replace('__file__','HERE_FILE'),'build.py','exec'),globals())
NAMES={('dark',0):'QueenDarkCast',('dark',1):'QueenDarkHold',('dark',4):'QueenDarkCut',('rook',0):'ThirdRook',('rook',1):'RookKeepPart',('rook',2):'RookKeepDone',
 ('rook',3):'RookKeepSweep',('rook',4):'RookKeepHit',('rook',5):'RookKeepFall',('king',0):'ThirdKing',('king',1):'KingDecreeStrike',('king',2):'KingDecreePlant',('knight',0):'KnightMoonHop',
 ('knight',1):'KnightMoonRise',('knight',2):'KnightMoonCut',('bishop',0):'BishopShadeDive',('bishop',1):'BishopShadeUnder',('bishop',2):'BishopShadeLock',
 ('bishop',3):'BishopShadeRise',('crown',0):'QueenCrownCast',('crown',1):'QueenCrownTurn',('crown',2):'QueenCrownParry',('crown',3):'QueenCrownBurst',
 ('rose',0):'QueenChainThrow',('rose',1):'QueenChainCatch',('rose',2):'QueenChainHit',('miss',1):'QueenChainMiss'}
def lead(x):
    """What SwordFightSkillSfx.Prepare cuts off the front."""
    a=np.abs(x); return max(0,int(np.argmax(a>a.max()/16))-SR//200)/SR
HOT=4.3
def hold(x):
    """The peaks turned down (2 ms ahead, 40 ms back) until the clip can be made HOT dB louder than -21 dB without going over 0.98."""
    for _ in range(4):
        top=.98*10**(-HOT/20)*10**((loud(x)+21)/20); a=np.abs(x)
        if a.max()<=top: break
        need=np.minimum(1,top/np.maximum(a,1e-9)); w=int(.002*SR); pad=np.pad(need,w,mode='edge'); need=np.lib.stride_tricks.sliding_window_view(pad,2*w+1).min(1); g=np.empty_like(need); v=1.; k=np.exp(-1/(.04*SR))
        for n,d in enumerate(need): v=min(d,1-(1-v)*k); g[n]=v
        g=np.convolve(np.pad(g,w//2,mode='edge'),np.ones(w//2*2+1)/(w//2*2+1),'valid'); x=x*g[:len(x)]
    return x
def save(x,name):
    x=hold(x)
    e=lameenc.Encoder(); e.set_bit_rate(192); e.set_in_sample_rate(SR); e.set_channels(1); e.set_quality(2)
    open(os.path.join(DEST,name+'.mp3'),'wb').write(e.encode((np.clip(x*.98/np.abs(x).max()*.8,-1,1)*32767).astype('<i2').tobytes())+e.flush())
def loop(x):
    k=int(.35*SR); w=np.linspace(0,1,k); y=x[k:].copy(); y[-k:]=y[-k:]*np.sqrt(1-w)+x[:k]*np.sqrt(w); return y
for s in S:
    i=s['pick']-1
    for j,(nm,ev,t,lv,tk) in enumerate(s['m']):
        name=NAMES.get((s['id'],j))
        if name is None: continue
        if isinstance(t,list):
            x=hold(loop(one(tk[i],t[0],True)[1])); x=x*10**((-21-loud(x))/20); open(os.path.join(DEST,name+'.wav'),'wb').write(wav(x)); print(f"{name:18s} loop {len(x)/SR:.2f} s, level {lv}"); continue
        at=t if isinstance(t,tuple) else (t,)
        got=seq(tk[i]['seq'],at) if isinstance(tk[i],dict) else [one(tk[i],at[0])]
        for n,(a,x) in enumerate(got):
            nn=name+(str(n+1) if len(got)>1 else ''); save(x,nn)
            print(f"{nn:18s} late {a+lead(x)-at[n]:+.3f} loudest {a+peak(x)-at[n]:+.3f} len {len(x)/SR:.2f} level {lv*(.72+.28*n/(len(got)-1) if len(got)>1 else 1):.2f}")
