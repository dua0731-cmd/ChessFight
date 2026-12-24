import math, numpy as np
from bisect import bisect_right
FPS=60; END=11.45; SEAM=36          # the last SEAM frames dissolve into the first ones
WHITE=[(10.215,.32)]                 # finish.py: when the whole picture whitens, and how far
# hits: time only dips, it never stands; slow moments come and go softly
STOPS=[(1.25,.72),(1.86,.55),(2.36,.6),(2.92,.8),(4.62,.8),(5.62,.65),(7.62,.8)]; SLOW=[(3.85,4.42,.55),(6.34,6.80,.6),(9.95,10.26,.6)]
st=lambda u:(lambda u:u*u*(3-2*u))(min(1,max(0,u)))
def rate(t):
    r=1.
    for s,d in STOPS: r*=1-d*math.exp(-((t-s-.012)/.030)**2)
    for a,b,k in SLOW: r*=1+(k-1)*st((t-a)/.16)*st((b-t)/.16)
    return r
film=[0.]; t=0.; h=1/2400; n=0
while t<END:
    t+=rate(t)*h; n+=1
    if n%int(2400/FPS)==0: film.append(t)
FR=len(film)
def shown(t): return float(np.interp(t,film,np.arange(FR)/FPS))      # story time -> film time
class Track:
    def __init__(s,**d): s.last=0.; s.k={n:[[0.,v,'lin',0]] for n,v in d.items()}
    def __call__(s,t,ease='io',**d):
        for n,v in d.items():
            e=ease
            if isinstance(v,tuple): v,e=v
            k=s.k[n]
            if t-.0001>s.last>k[-1][0]: k.append([s.last,k[-1][1],'lin',1])
            k.append([t,v,e,0])
        s.last=max(s.last,t); return s
    HZ=480; PRE=.5
    SIG=dict(x=.034,z=.034,y=.014,face=.034,lean=.040,roll=.045,flip=.03,sq=.028,hy=.024,hp=.024,by=.022,bp=.022,oy=.03,op=.03,cy=.022,cp=.022,tuck=.035,big=.05)
    def bake(s):
        T=np.arange(-s.PRE,END+s.PRE,1/s.HZ); s.T=T; s.b={}
        for n,k in s.k.items():
            k=[tuple(x) for x in k]
            if n=='show': s.b[n]=np.array([[v for a,v,*_ in k if a<=max(t,0)][-1] for t in T],float); continue
            # a hold drifts on towards what comes next instead of standing
            if n in('lean','sq','hy','hp','by','bp','oy','op','cy','cp'):
                k=[(a,v+(.22*(k[i+1][1]-v) if h and i+1<len(k) else 0),e,h) for i,(a,v,e,h) in enumerate(k)]
            t=np.array([a[0] for a in k],float); v=np.array([a[1] for a in k],float); keep=np.r_[True,np.diff(t)>1e-6]; t,v=t[keep],v[keep]; ez=[a[2] for a,q in zip(k,keep) if q]
            m=len(t)
            if m==1: s.b[n]=np.full(len(T),v[0]); continue
            d=np.diff(v)/np.diff(t); g=np.zeros(m)
            for i in range(1,m-1):
                if d[i-1]*d[i]>0: w1=2*(t[i+1]-t[i])+t[i]-t[i-1]; w2=t[i+1]-t[i]+2*(t[i]-t[i-1]); g[i]=(w1+w2)/(w1/d[i-1]+w2/d[i])     # flows through a key on the way
            o=np.empty(len(T)); o[T<=t[0]]=v[0]; o[T>=t[-1]]=v[-1]
            for i in range(m-1):
                e=ez[i+1]; a,b={'io':(g[i],g[i+1]),'lin':(d[i],d[i]),'in':(0,2.4*d[i]),'down':(0,2*d[i]),'out':(2.4*d[i],g[i+1]),'up':(2*d[i],0),'snap':(2.8*d[i],0),'back':(3*d[i],-.5*d[i]),'hold':(0,0)}[e]
                q=(T>=t[i])&(T<=t[i+1]); H=t[i+1]-t[i]; u=(T[q]-t[i])/H
                if e=='hold': o[q]=np.where(u<.02,v[i],v[i+1]); continue
                o[q]=(2*u**3-3*u*u+1)*v[i]+(u**3-2*u*u+u)*H*a+(3*u*u-2*u**3)*v[i+1]+(u**3-u*u)*H*b
            sg=s.SIG[n]*s.HZ; w=np.arange(-int(3*sg)-1,int(3*sg)+2); w=np.exp(-.5*(w/sg)**2); w/=w.sum(); o=np.convolve(np.pad(o,len(w)//2,'edge'),w,'valid')
            if n in('oy','op') and 'cy' not in s.k:              # the free arm swings after the body
                p,c=o[0],0.; f,z=2*math.pi*3.4,.62; r=np.empty_like(o)
                for i,x in enumerate(o): c+=(f*f*(x-p)-2*z*f*c)/s.HZ; p+=c/s.HZ; r[i]=p
                o=r
            s.b[n]=o
        # weight: into the way he goes, and back as he stops
        ps=np.gradient(s.b['x'],1/s.HZ)*np.cos(np.radians(s.b['face'])); sg=.05*s.HZ; w=np.arange(-int(3*sg),int(3*sg)+1); w=np.exp(-.5*(w/sg)**2); w/=w.sum(); ps=np.convolve(np.pad(ps,len(w)//2,'edge'),w,'valid')
        s.b['lean']=s.b['lean']+np.clip(ps*1.4,-9,9)*(1-np.clip(s.b['y']*3,0,1))
        s.names=list(s.b); s.M=np.stack([s.b[n] for n in s.names]); return s
    def at(s,t):
        i=(t+s.PRE)*s.HZ; i=min(max(i,0),s.M.shape[1]-1.001); j=int(i); return dict(zip(s.names,(s.M[:,j]+(s.M[:,j+1]-s.M[:,j])*(i-j)).tolist()))
A=lambda **d:Track(**{**dict(x=0,y=0,z=0,face=0,lean=0,roll=0,flip=0,sq=1,hy=10,hp=-10,by=5,bp=50,oy=150,op=10,tuck=0,show=1),**d})
K=A(x=-1.45); N=A(x=1.45,face=180); B=A(x=-3.1,z=1.3,show=0,face=-36)
G=dict(hy=10,hp=-10,by=5,bp=50,oy=150,op=10)
# -- 1 the stare, the rush, the first clash
for P,s in((K,-1),(N,1)):
    P(.45,sq=.97,bp=56); P(.75,sq=1.0,bp=48); P(1.02,sq=.80,lean=-20,hp=60,bp=128,x=s*1.55,op=-20)
    P(1.25,'in',sq=1.06,lean=22,hp=25,bp=58,x=s*.80,oy=170); P(1.27,lean=22,bp=58)
    P(1.42,'out',x=s*1.02,lean=-6,sq=.96,bp=80,hp=35)
# -- a flurry: the knight's side cut, the king's spin, a high meeting
N(1.60,hy=70,by=140,bp=15,hp=0,lean=-10); N(1.86,'in',hy=-15,by=-35,bp=5,lean=18,x=.82)
K(1.62,lean=-10); K(1.84,'snap',hy=30,hp=-5,by=30,bp=75,lean=4,x=-.95); 
N(2.02,'out',by=-95,bp=10,lean=4,x=1.0)
K(1.98,sq=.84,face=20,hy=-20,hp=-20,by=-25,bp=-4,lean=6); K(2.36,'in',face=360+14,sq=1.0,x=-.70,lean=12,hy=10,by=8,bp=4)
N(2.18,sq=.93); N(2.34,'snap',hy=20,hp=-15,by=25,bp=82,lean=-8); N(2.52,'out',x=1.5,lean=-16,by=30,bp=95)
K(2.50,'out',face=360,lean=2,by=25,bp=20); K(2.70,hp=62,bp=150,sq=.84,lean=-20,x=-1.0,by=0,hy=8)
N(2.72,hp=62,bp=150,sq=.84,lean=-20,x=1.35,by=0,hy=8)
K(2.92,'in',hp=20,bp=52,sq=1.08,lean=26,x=-.72); N(2.92,'in',hp=20,bp=52,sq=1.08,lean=26,x=.78)
K(3.18,'out',x=-1.75,lean=-14,sq=.94,bp=70); N(3.18,'out',x=1.75,lean=-14,sq=.94,bp=70)
K(3.45,'io',x=-1.75,**{k:v for k,v in G.items()},lean=4,sq=1)
# -- 2 the knight's fork: crouch, over the moon, down on the king
N(3.55,'io',sq=.62,lean=16,hp=-35,bp=-30,by=-20,op=-30,tuck=0,x=1.8); N(3.62,sq=.62)
N(4.12,y=(3.05,'up'),x=(.55,'lin'),sq=(1.12,'out'),tuck=(1,'out'),flip=(-360,'io'),hp=(78,'out'),bp=(120,'io'),by=(0,'io'),lean=(-8,'io'))
N(4.30,'io',y=2.95,x=.25,hp=88,bp=138,lean=-20,tuck=.8,sq=1.0); N(4.62,'in',y=0,x=-1.05,hp=-5,bp=-42,lean=38,tuck=0,sq=1.12)
N(4.70,'out',sq=.70,lean=30); N(5.0,'io',sq=1.0,lean=4,**G)
K(4.10,lean=-10,bp=78,hp=30,sq=.95); K(4.55,'io',lean=-16,hp=48,bp=20,by=60,sq=.88); K(4.62,'lin',hp=40)
# -- 3 thrown off the board; the sword in its side; up again
K(4.64,'lin',x=-1.75); K(5.42,x=(-8.75,'out'),y=(.15,'lin'),lean=(-70,'out'),flip=(0,'lin'),hp=(70,'io'),bp=(110,'io'),op=(60,'io'),tuck=(.8,'io'),sq=1)
K.k['y'][-1:]=[[4.66,0,'lin',0],[5.05,1.25,'up',0],[5.42,-.35,'down',0]]
K(5.62,'in',y=-.87,x=-9.12,lean=-4,hy=0,hp=0,by=0,bp=-6,op=-60,tuck=.1); K(5.66,'lin',y=-.875)
K(5.86,'io',y=-.93,lean=22,roll=16,op=-85,sq=1.06); K(6.08,'io',lean=-14,roll=-10,op=-50); K(6.26,'io',lean=12,roll=0,sq=.82,y=-.98,op=-80)
K(6.62,y=(2.35,'up'),x=(-8.4,'io'),flip=(200,'io'),sq=(1.14,'out'),hp=(60,'io'),bp=(80,'io'),tuck=1,lean=0,op=30)
K(6.98,y=(0,'down'),x=(-7.0,'lin'),flip=(360,'io'),sq=1.08,hp=(-10,'in'),bp=(-20,'in'),tuck=0,lean=20); K(7.05,'out',sq=.70,lean=26); K(7.28,'io',sq=1,lean=0,**G)
N(5.75,'io',x=-6.3,lean=8,bp=35); N(6.6,'io',x=-6.1,lean=-4,bp=70); N(6.98,'lin',lean=-6); N(7.18,'out',x=-5.2,lean=-22,sq=.94,op=60)
# -- 4 the king's counter
N(7.38,'io',lean=-22,hp=66,bp=150,sq=.82,x=-5.3); N(7.62,'in',lean=28,hp=22,bp=48,sq=1.08,x=-5.9,op=10)
K(7.48,'io',lean=8,hp=10,bp=-5,by=70,sq=.86); K(7.61,'snap',hp=30,bp=60,by=12,sq=1.08,lean=12,x=-6.95); K(7.95,'out',by=-70,bp=25,hp=15,lean=18); K(8.4,'io',lean=0,sq=1,**G)
N(7.64,'lin',x=-5.85); N(8.42,x=(-.2,'out'),z=(-1,'out'),lean=(-80,'out'),hp=70,bp=100,op=70,tuck=.6,sq=1)
N.k['y'][-1:]=N.k['y'][-1:]+[[7.64,0,'lin',0],[8.0,1.45,'up',0],[8.42,.12,'down',0]]; N(8.55,y=.32); N(8.68,y=(.10,'down'))
N(9.15,'io',lean=0,y=0,x=0,z=-1,sq=.92,hp=-20,bp=10,op=-20)
# -- 5 the holy sword: the white bishop calls it, chains hold the knight
B(7.7,'hold',show=1,x=-10.2,z=6.2,y=-1.); B(8.18,x=(-6.6,'lin'),z=(3.7,'lin'),y=(2.3,'up'),tuck=.8,lean=10); B(8.62,x=(-3.1,'lin'),z=(1.3,'lin'),y=(0,'down'),tuck=0,lean=0); B(8.74,'io',hp=-20,bp=20,sq=.84); B(9.0,'back',hp=84,bp=88,by=0,hy=0,sq=1.1,op=70,oy=60); B(9.95,'io',hp=88,bp=90,sq=1.03,lean=-8); B(10.2,'in',hp=-10,bp=-15,lean=26,sq=.94)
N(9.45,'back',y=.62,sq=1.12,lean=-12,hp=40,bp=120,op=45,oy=100,tuck=.3); N(9.7,'io',roll=8); N(9.95,'io',roll=-8,y=.7)
N(10.2,'lin',roll=0); N(10.72,x=(2.9,'out'),y=(1.95,'up'),z=(-1.9,'out'),lean=(-120,'out'),roll=20,op=80,tuck=.7,hp=80,bp=120); N(11.95,x=(6.4,'lin'),y=(-3.2,'down'),z=(-2.9,'lin'),lean=(-330,'lin'),roll=40)
KEYS={'K':K.bake(),'N':N.bake(),'B':B.bake()}
# one take: the camera never cuts. (story time, from, to, fov, roll)
WAY=[(-.01,(-1.2,.55,-4.1),(0,1.0,0),46,-4),(1.10,(-.3,.70,-3.2),(0,1.05,0),44,-1),(1.86,(.5,.95,-2.95),(0,1.08,0),44,4),(2.60,(.25,.95,-3.05),(.1,1.05,0),45,3),(3.35,(-.6,.75,-4.1),(0,1.1,0),47,-1),
 (4.12,(-1.4,.62,-4.8),(-.1,2.25,0),55,-3),(4.62,(-2.6,.62,-4.1),(-1.0,1.1,0),52,-4),(5.05,(-6.2,.75,-4.6),(-4.9,.95,0),53,-2),(5.55,(-10.4,.45,-4.5),(-8.4,.05,0),50,2),(6.20,(-11.1,-.05,-3.8),(-8.55,-.2,0),45,3),
 (6.56,(-10.8,.35,-4.7),(-8.4,1.75,0),58,1),(6.82,(-10.2,.6,-4.6),(-7.8,1.6,0),55,0),(7.15,(-9.0,.85,-4.0),(-6.8,1.0,0),48,-2),(7.62,(-7.6,.95,-3.3),(-6.3,1.1,0),47,1),(8.20,(-6.6,1.0,-4.0),(-4.5,1.1,0),51,0),(8.80,(-5.0,.75,-3.0),(-2.9,1.3,.7),50,-2),
 (9.35,(-3.6,.65,-4.6),(-1.5,1.5,0),54,0),(9.95,(-2.4,.58,-5.8),(-.4,2.2,-.7),58,1),(10.5,(-2.1,.55,-6.2),(-.2,2.4,-.8),60,0),(11.5,(-1.9,.6,-6.4),(-.1,2.1,-.8),59,-1)]
def path():
    t=np.array([shown(max(0,w[0]))+min(0,w[0]) for w in WAY]); V=np.array([[*w[1],*w[2],w[3],w[4]] for w in WAY],float); d=np.diff(V,axis=0)/np.diff(t)[:,None]; g=np.zeros_like(V)
    g[1:-1]=(d[:-1]*np.diff(t)[1:,None]+d[1:]*np.diff(t)[:-1,None])/(t[2:]-t[:-2])[:,None]
    T=np.arange(-1,FR/FPS+1,1/240); o=np.empty((len(T),8))
    for q,x in enumerate(T):
        i=int(np.clip(np.searchsorted(t,x)-1,0,len(t)-2)); H=t[i+1]-t[i]; u=np.clip((x-t[i])/H,0,1); o[q]=(2*u**3-3*u*u+1)*V[i]+(u**3-2*u*u+u)*H*g[i]+(3*u*u-2*u**3)*V[i+1]+(u**3-u*u)*H*g[i+1]
    sg=.10*240; w=np.arange(-int(3*sg),int(3*sg)+1); w=np.exp(-.5*(w/sg)**2); w/=w.sum()
    return T,np.stack([np.convolve(np.pad(o[:,c],len(w)//2,'edge'),w,'valid') for c in range(8)],1)
PT,PV=path()
SHAKE=[(shown(s),a) for s,a in((1.25,.02),(2.36,.015),(2.92,.035),(4.62,.05),(5.62,.03),(7.62,.045),(10.2,.09))]
def camera(ft):                                          # at, look (Unity's axes), fov, roll
    v=[float(np.interp(ft,PT,PV[:,c])) for c in range(8)]; sh=sum(a*math.exp(-(ft-s)*5)*st((ft-s)/.03) for s,a in SHAKE if ft>=s)
    j=[sh*math.sin(ft*k+p) for k,p in((31,0),(37,2),(27,4))]; return [v[i]+j[i] for i in range(3)],[v[3+i]+j[i]*.5 for i in range(3)],v[6],v[7]+sh*8*math.sin(ft*25)
