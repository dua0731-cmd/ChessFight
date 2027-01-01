"""recipe.py -> page/: a mix and the single clips as mp3, the filmed frames as one sheet a skill, data.js. Run: build.py <game sfx folder> <frames folder> <out>"""
import sys,os,json,glob
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np, lameenc
from PIL import Image
from sound import *
from recipe import S
HERE=os.path.dirname(os.path.abspath(__file__)); GAME,FR,OUT=sys.argv[1:4]; os.makedirs(OUT,exist_ok=True); EFFECTS=.8
def mp3(x,name):
    e=lameenc.Encoder(); e.set_bit_rate(128); e.set_in_sample_rate(SR); e.set_channels(1); e.set_quality(2)
    x=np.concatenate([np.zeros(int(.01*SR)),x]); open(os.path.join(OUT,name),'wb').write(e.encode((np.clip(x,-1,1)*32767).astype('<i2').tobytes())+e.flush())
def one(t,loop=False):
    if isinstance(t,list):
        n=0; parts=[(int(o*SR),trim(load(f'{HERE}/takes/{f}.mp3'))) for f,o in t]; y=np.zeros(max(o+len(p) for o,p in parts))
        for o,p in parts: y[o:o+len(p)]+=p*10**((-21-loud(p))/20)
        return level(fade(y))
    f,c=t if isinstance(t,tuple) else (t,0); x=load(f'{HERE}/takes/{f}.mp3')
    if isinstance(c,str): r=float(c[1:]); x=np.interp(np.arange(0,len(x)-1,r),np.arange(len(x)),x); c=0
    if loop: x=x-x.mean(); return x*10**((-21-loud(x))/20)
    x=trim(x); return level(fade(x[int(c*SR):],.012 if c else .004))
def game(n):
    p=[g for g in glob.glob(f'{GAME}/{n}.*') if not g.endswith('.meta')][0]; return level(trim(load(p)))
def bed(x,sec):
    k=int(.2*SR); y=x.copy(); n=int(sec*SR)
    while len(y)<n+k: w=np.linspace(0,1,k); y=np.concatenate([y[:-k],y[-k:]*np.sqrt(1-w)+x[:k]*np.sqrt(w),x[k:]])
    return fade(y[:n],.15,.2)
def put(m,x,t):
    i=int(t*SR); e=min(len(m),i+len(x)); m[i:e]+=x[:e-i]
data=[]
for s in S:
    row=dict(id=s['id'],name=s['name'],key=s['key'],len=s['len'],m=[]); mixes=[np.zeros(int(s['len']*SR)) for _ in range(3)]
    for j,(nm,ev,t,lv,tk) in enumerate(s['m']):
        old=isinstance(tk,str); loop=isinstance(t,list); at=list(t) if isinstance(t,tuple) else [t[0] if loop else t]
        for i in range(3):
            x=game(tk[1:]) if old else one(tk[i],loop)
            if loop: x=bed(x,t[1]-t[0])
            x=x*lv*EFFECTS
            for a in at: put(mixes[i],x,a)
            if not old: mp3(x/(lv*EFFECTS)*min(lv*EFFECTS*1.3,1),f"{s['id']}_{j}_{i+1}.mp3")
            print(f"{s['id']:7s}{nm[:12]:14s}{i+1} {'game' if old else tk[i]} len{len(x)/SR:.2f} loud{loud(x):.1f} peak at {at[0]+(peak(x) if not loop else 0):.2f}")
        row['m'].append(dict(n=nm,e=ev,t=at,to=t[1] if loop else None,old=old))
    for i,m in enumerate(mixes):
        p=np.abs(m).max(); m=np.tanh(m*1.0) if p>.95 else m; mp3(m,f"{s['id']}_{i+1}.mp3"); print('  mix',s['id'],i+1,f'peak {p:.2f}')
    d=FR if s['id'] not in('rose','miss') else FR+'/../l3'; log=[f for f in glob.glob(d+'/log_*.txt') if s['id'] in open(f,encoding='utf-8').read()]
    log=max(log,key=os.path.getmtime); T=[]
    for l in open(log,encoding='utf-8'):
        q=l.split()
        if q and q[0]=='SHOT' and q[1]==s['id'] and float(q[3])<=s['len']+.05: T.append((int(q[2]),float(q[3])))
    W,H,C=640,360,6; sh=Image.new('RGB',(W*C,H*(-(-len(T)//C))))
    for i,(k,_) in enumerate(T): sh.paste(Image.open(f"{d}/{s['id']}_{k:03}.jpg"),(i%C*W,i//C*H))
    sh.save(f"{OUT}/{s['id']}.jpg",quality=74); row['f']=[round(t,3) for _,t in T]; data.append(row)
open(f'{OUT}/data.js','w',encoding='utf-8').write('const DATA='+json.dumps(data,ensure_ascii=False,indent=1)+';\n')
import base64
open(f'{OUT}/audio.js','w').write('const SND={\n'+',\n'.join(f'"{os.path.basename(p)[:-4]}":"{base64.b64encode(open(p,"rb").read()).decode()}"' for p in sorted(glob.glob(f'{OUT}/*.mp3')))+'};\n')
