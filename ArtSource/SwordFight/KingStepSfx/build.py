"""2027-01-01, the king's ultimate (킹 워크): three drafts of his footsteps (silent when he walks alone) and of a teammate joining, mixed over what the game
really plays in the filmed scene. Run: build.py <film folder: report.txt + steps_*.jpg> <out>. Times are real seconds after the key, from the film's report
(a probe laid over the test copy: STEP = a step splits the board, EV DriveState 1/2/3 = pulled in / joined / majority, SND = a sound the game played)."""
import sys,os,glob,json,base64
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,os.path.join(HERE,'..','ReworkSfx'))
import numpy as np, lameenc
from PIL import Image
from sound import *
FILM,OUT=sys.argv[1:3]; os.makedirs(OUT,exist_ok=True)
RES=os.path.join(HERE,'..','..','..','Assets','Resources'); EFFECTS=.8; GAP=.30
def P(f,**k): return dict(f=f,**k)
# A draft: step (by turns left, right), troop = laid on the step while someone walks behind him, join, land = the foot that comes down as he has grown.
# low = dB off the sub-180 Hz part (the player dislikes heavy lows), x = speed, db = against the other parts, n = seconds kept.
DRAFTS=[
 dict(name='판을 깨는 거인', step=[[P('a1b',low=12),P('a2d',x=.8,db=-7)],[P('a1c',low=12,x=.95),P('a2c',x=.76,db=-8)]], troop=[P('a2b',x=.9),P('a2d',x=1.1,at=.018,db=-3)],
      join=[P('a3b',low=8),P('a2d',x=.7,db=-9,at=.03)], land=[P('a1d',low=8,x=.85),P('a2c',x=.6,db=-8)]),
 dict(name='황금 왕의 걸음', step=[[P('b1b',low=12),P('b2b',db=-5,at=.0)],[P('b1a',low=12),P('b2a',db=-5,x=.94)]], troop=[P('b2d',db=-3),P('a2b',x=1.15,db=-5)],
      join=[P('b3d',low=8),P('b2b',db=-10,at=.12)], land=[P('b1d',low=10,x=.9),P('b2b',x=.8,db=-7)]),
 dict(name='왕의 전쟁북', step=[[P('c1b',low=12)],[P('c1a',low=12,x=1.05)]], troop=[P('c2b'),P('c2c',at=.012,db=-4)],
      join=[P('c3b',low=6),P('c1b',low=10,db=-6)], land=[P('c1d',low=10,x=.88),P('c1b',low=10,db=-5)]),
]
LV=dict(step=.72,troop=.42,join=1.15,land=.85)
def lean(x,db):
    n=len(x); f=np.fft.rfftfreq(2*n,1/SR); return np.fft.irfft(np.fft.rfft(x,2*n)*10**(-db/20/(1+(f/180)**4)),2*n)[:n]
def one(ps):
    got=[]
    for p in ps:
        x=load(f"{HERE}/takes/{p['f']}.mp3"); r=p.get('x',1)
        if r!=1: x=np.interp(np.arange(0,len(x)-1,r),np.arange(len(x)),x)
        x=trim(lean(x-x.mean(),p.get('low',8))); x=fade(x[:int(p.get('n',9)*SR)],.002,.08)
        got.append((p.get('at',0),x*10**((-21-loud(x)+p.get('db',0))/20)))
    y=np.zeros(max(int(a*SR)+len(x) for a,x in got)+1)
    for a,x in got: i=int(a*SR); y[i:i+len(x)]+=x
    return level(y)
def speed(x,r): return x if abs(r-1)<.004 else np.interp(np.arange(0,len(x)-1,r),np.arange(len(x)),x)
def put(m,x,t):
    i=int(t*SR); e=min(len(m),i+len(x)); 
    if e>i: m[i:e]+=x[:e-i]
def mp3(x,name):
    e=lameenc.Encoder(); e.set_bit_rate(128); e.set_in_sample_rate(SR); e.set_channels(1); e.set_quality(2)
    open(f'{OUT}/{name}.mp3','wb').write(e.encode((np.clip(x,-1,1)*32767).astype('<i2').tobytes())+e.flush())
steps=[];joins=[];pulls=[];major=[];snd=[];shots=[]
for l in open(f'{FILM}/report.txt',encoding='utf-8-sig'):
    q=l.split()
    if not q: continue
    if q[0]=='STEP': steps.append((float(q[1]),int(q[2])))
    elif q[0]=='SND': snd.append((float(q[1]),q[2],*map(float,q[3:6])))
    elif q[0]=='SHOT': shots.append((int(q[2]),float(q[3])))
    elif q[0]=='EV' and q[2]=='DriveState': {1:pulls,2:joins,3:major}.get(int(q[3]),[]).append(float(q[1]))
LEN=shots[-1][1]+.05; clips={}
def clip(n):
    if n not in clips:
        g=[p for p in glob.glob(f'{RES}/**/{n}.*',recursive=True) if not p.endswith('.meta')]; clips[n]=load(g[0]) if g else None
        if not g: print('no file for',n)
    return clips[n]
bed=np.zeros(int(LEN*SR)); now=bed.copy()
for t,n,v,p,d in snd:
    x=clip(n)
    if x is None: continue
    put(now if n in('KingUltMarch','KingUltJoin') else bed,speed(x,p)*v,t+d)
land=[t for t,n in steps if n<0]; walk=[]
for t,n in steps:
    if n>=0 and (not walk or t-walk[-1]>=GAP): walk.append(t)
print('steps',len([1 for s in steps if s[1]>=0]),'heard',len(walk),[round(b-a,2) for a,b in zip(walk,walk[1:])],'joins',joins,'majority',major,'land',land)
def save(x,name):
    p=np.abs(x).max(); mp3(np.tanh(x) if p>.95 else x,name); print(f'{name:8s} peak {p:.2f} loud {loud(x):.1f} low {spec(x)[0]:.0f}%')
save(bed+now,'0')
for k,D in enumerate(DRAFTS,1):
    st=[one(s) for s in D['step']]; tr=one(D['troop']); jo=one(D['join']); la=one(D['land']); m=np.zeros_like(bed)
    for t in land: put(m,la*LV['land']*EFFECTS,t)
    for i,t in enumerate(walk):
        k2=sum(j<=t for j in joins); g=1+.10*bool(major and t>=major[0])
        put(m,speed(st[i%2],[1,.97,1.03,.99][i%4]/(1.06 if g>1 else 1))*LV['step']*g*EFFECTS,t)
        if k2: put(m,speed(tr,[1,1.04,.97][i%3])*LV['troop']*(1+.2*(k2-1))*EFFECTS,t+.01)
    for n,t in enumerate(joins): put(m,speed(jo,1+.05*n)*LV['join']*EFFECTS,t)
    save(bed+m,str(k))
    a=np.zeros(int(2.6*SR))
    for i in range(4): put(a,st[i%2]*LV['step']*EFFECTS*1.4,.05+.5*i)
    save(a,f'{k}_step'); a=np.zeros(int(2.6*SR))
    for i in range(4): put(a,st[i%2]*LV['step']*EFFECTS*1.4,.05+.5*i); put(a,tr*LV['troop']*1.2*EFFECTS*1.4,.06+.5*i)
    save(a,f'{k}_troop'); a=np.zeros(int(3.6*SR))
    for n in range(3): put(a,speed(jo,1+.05*n)*LV['join']*EFFECTS,.05+1.05*n)
    save(a,f'{k}_join')
W,H,C=640,360,8; T=shots; sh=Image.new('RGB',(W*C,H*(-(-len(T)//C))))
for i,(k,_) in enumerate(T): sh.paste(Image.open(f'{FILM}/steps_{k:03}.jpg'),(i%C*W,i//C*H))
sh.save(f'{OUT}/scene.jpg',quality=70)
D=dict(len=LEN,cols=C,f=[round(t,3) for _,t in T],steps=walk,joins=joins,major=major,names=[d['name'] for d in DRAFTS])
b=lambda p:base64.b64encode(open(p,'rb').read()).decode()
t=open(f'{HERE}/template.html',encoding='utf-8').read()
t=t.replace('/*DATA*/','const D='+json.dumps(D,ensure_ascii=False)+',SND={'+','.join(f'"{os.path.basename(p)[:-4]}":"{b(p)}"' for p in sorted(glob.glob(f'{OUT}/*.mp3')))+'},IMG="data:image/jpeg;base64,'+b(f'{OUT}/scene.jpg')+'";')
open(f'{OUT}/킹궁극기소리.html','w',encoding='utf-8').write(t); print('page',len(t)//1024,'KB')
