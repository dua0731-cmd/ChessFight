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
def lean(x,db):
    n=len(x); f=np.fft.rfftfreq(2*n,1/SR); return np.fft.irfft(np.fft.rfft(x,2*n)*10**(-db/20/(1+(f/180)**4)),2*n)[:n]
def dull(x,db):
    """The ring of the steel turned down: db less over about 3 kHz."""
    n=len(x); f=np.fft.rfftfreq(2*n,1/SR); k=(f/3000)**4; return np.fft.irfft(np.fft.rfft(x,2*n)*10**(-db/20*k/(1+k)),2*n)[:n]
def one(t,t0,loop=False,sp=1.):
    """-> (real time it starts, sound at -21 dB)"""
    got=[]; beds=[]
    for p in ([dict(f=t)] if isinstance(t,str) else t):
        x=load(next(q for q in (f"{HERE}/takes5/{p['f']}.mp3",f"{HERE}/takes4/{p['f']}.mp3",f"{HERE}/takes3/{p['f']}.mp3",f"{HERE}/takes2/{p['f']}.mp3") if os.path.exists(q))); r=p.get('x',1)*sp
        if r!=1: x=np.interp(np.arange(0,len(x)-1,r),np.arange(len(x)),x)
        if p.get('rev'): x=trim(x)[::-1]
        x=lean(x-x.mean(),p.get('low',8)); x=dull(x,p['hi']) if 'hi' in p else x
        if p.get('even'): n=int(.3*SR); e=np.sqrt(np.convolve(np.pad(x**2,n//2,mode='edge'),np.ones(n)/n,'valid')[:len(x)])+1e-5; x=x*(np.median(e)/e)**.85
        if loop: beds.append(x*10**((-21-loud(x)+p.get('db',0))/20)); continue
        x=trim(x); c=p.get('cut',0); x=x[int(c*SR):][:int(p.get('n',9)*SR)]; x=fade(x,.012 if c else .004,.15 if 'n' in p else .05)
        got.append((p['pk']-peak(x) if 'pk' in p else t0+p.get('at',0),x*10**((-21-loud(x)+p.get('db',0))/20)))
    if loop: k=max(map(len,beds)); return t0,sum(np.resize(b,k) for b in beds)
    s=max(0,min(g[0] for g in got)); y=np.zeros(max(int((g[0]-s)*SR)+len(g[1]) for g in got)+1)
    for g,x in got: i=max(0,int((g-s)*SR)); y[i:i+len(x)]+=x
    return s,level(y)
def seq(beats,at):
    """One hit a beat, each with its loudest point ON the beat, growing: the parts of the rook's sword."""
    out=[]
    for n,(ps,a) in enumerate(zip(beats,at)):
        s,y=one([dict(p,pk=a+p.get('at',0)) for p in ps],a); out.append((s,y*(.72+.28*n/(len(at)-1))))
    return out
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
    if s.get('open'): s=dict(s,pick=None)
    row=dict(id=s['id'],name=s['name'],key=s['key'],len=s['len'],d=s['d'],pick=s.get('pick'),nums=s.get('nums',[1,2,3]),m=[]); use=[s['pick']-1] if s.get('pick') else range(len(s['d'])); mixes=[np.zeros(int(s['len']*SR)) for _ in range(3)]
    for j,(nm,ev,t,lv,tk) in enumerate(s['m']):
        old=isinstance(tk,str); loop=isinstance(t,list); at=list(t) if isinstance(t,tuple) else [t[0] if loop else t]
        for i in use:
            got=[(a,game(tk[1:])) for a in at] if old else seq(tk[i]['seq'],at) if isinstance(tk[i],dict) and 'seq' in tk[i] else [one(tk[i],a,loop,1+.12*n) for n,a in enumerate(at)]
            if loop: b=bed(got[0][1],t[1]-t[0]); up=0 if isinstance(tk[i],str) else tk[i][0].get('up',0); got=[(at[0],b*10**((-21+up-loud(b))/20))]
            z=np.zeros(int(6*SR)); a0=got[0][0]
            for a,x in got: put(mixes[i],x*lv*EFFECTS,a); put(z,x,a-a0)
            z=z[:int((got[-1][0]-a0)*SR)+len(got[-1][1])]
            if not old: mp3(z*min(lv*EFFECTS*1.3,1),f"{s['id']}_{j}_{i+1}.mp3")
            lo,mid=spec(z); print(f"{s['id']:7s}{j} {i+1} {'game' if old else 'new '} {got[0][0]:.2f} ~ {got[0][0]+len(z)/SR:.2f} loudest {got[0][0]+peak(z):.2f} (moment {at[0]:.2f}) rms{loud(z)+20*np.log10(lv*EFFECTS):.1f} low{lo:3.0f}% mid{mid:5.0f} ring{0 if loop else coin(z):4.0f}")
        row['m'].append(dict(n=nm,e=ev,t=at,to=t[1] if loop else None,old=old))
    for i,m in ((i,mixes[i]) for i in use):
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
