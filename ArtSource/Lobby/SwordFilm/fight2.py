# The second film: the rook's E breaks the board's edge from under the bishop. See fight.py for how to run it; the pictures go to OUT/film3 the same way.
import os, sys
FILM='motion2'; SKIP={(7,3),(7,4)}; LIFT=lambda n,t:0
_k=os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--python')+1])),'kit.py'); exec(compile(open(_k,encoding='utf-8').read(),_k,'exec'))
import bmesh
from mathutils import Quaternion
BOD={'R':Body('Rook',False),'B':Body('Bishop',True)}
EMB,ECORE=LIGHT['R']; BLUE,BCORE=LIGHT['B']; STEEL=PALE*.6+BCORE*.4
CUT,DROP,THROW,CROSS,BACK=6.18,6.86,3.76,4.06,4.44
MOTE=[(random.Random(i).uniform(-6,11),random.Random(i+500).uniform(.1,5),random.Random(i+900).uniform(-3,9),random.Random(i+77).uniform(.5,1.4)) for i in range(150)]
# ---------------------------------------------------------------- the bishop's second sword, and both of them thrown
off=bpy.data.objects.new('Bishop second',BOD['B'].sword.data); bpy.context.collection.objects.link(off); off.rotation_mode='QUATERNION'
def hands(t): b=BOD['B']; k=KEYS['B'].at(t); R_,h,o,d,g=b.solve(k,t); return (np.array(g),np.array(d)),(np.array(b.left[0]),np.array(b.left[1]))
H0,H1=hands(THROW),hands(BACK); XAT=u(-1.0,.92,0)
def flight(i,t):                                         # the middle of the thrown sword: out in an arc, across the other at the rook, back to the hand
    s=1 if i==0 else -1; ar=u(0,1.7,3.4)*s; way=u(-12,0,0); vx=way*.9-ar*1.05
    if t<CROSS: a,b,va,vb,T,q=H0[i][0]+H0[i][1]*.35,XAT,way+ar*1.5,vx,CROSS-THROW,(t-THROW)/(CROSS-THROW)
    else: a,b,va,vb,T,q=XAT,H1[i][0]+H1[i][1]*.35,vx,u(11,0,0)+ar*.9,BACK-CROSS,(t-CROSS)/(BACK-CROSS)
    return (2*q**3-3*q*q+1)*a+(q**3-2*q*q+q)*T*va+(3*q*q-2*q**3)*b+(q**3-q*q)*T*vb
def spun(i,t): return (1 if i==0 else -1)*.35-(t-THROW)*2*math.pi*4.4
def thrown(i,t):                                         # guard, blade
    a=spun(i,t); d=V(math.sin(a),(.30 if i==0 else -.30)*math.cos(a),math.cos(a)); d/=np.linalg.norm(d); return flight(i,t)-d*.35,d
Zup=Vector((0,0,1)); sw={}
def swords(f,t):
    b=BOD['B']
    for i,o in((0,b.sword),(1,off)):
        g,d=hands(t)[i]; q=Zup.rotation_difference(Vector(d)); l=Vector(g)+Vector(d)*.10; grow=1. if i==0 else max(.02,smooth(.36,.74,t))
        k=smooth(THROW,THROW+.05,t)*(1-smooth(BACK-.05,BACK,t))
        if k>0:
            a=spun(i,t); turn=Quaternion((0,1,0),a)@Quaternion((1,0,0),(-.30 if i==0 else .30)); p=Vector(flight(i,t))-(turn@Zup)*.35; l=l.lerp(p,k); r=turn
            if q.dot(r)<0: r=-r
            q=q.slerp(r,k)
        b.key(o,'sword%d'%i,l,q,Vector((1.12,1.12,1.12*grow)),f)
# ---------------------------------------------------------------- the edge that breaks: two squares and their rim, split into pieces
raw=mat('raw','#c08a50',.8); dark=mat('rawdark','#5d3a22',.8); SH=[]; G=9.8; rnd=random.Random(12)
def shatter(ms,cx,cz,seeds,inner):
    for s0 in seeds:
        bm=bmesh.new(); bm.from_mesh(ms[0]); 
        for s1 in seeds:
            if s1==s0: continue
            a,b=Vector(s0),Vector(s1); m=(a+b)/2; n=(b-a).normalized()     # their middle plane: the pieces fill the square with nothing between
            r=bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=m,plane_no=n,clear_outer=True); e=[x for x in r['geom_cut'] if isinstance(x,bmesh.types.BMEdge)]
            if e:
                for q in bmesh.ops.holes_fill(bm,edges=e,sides=0)['faces']: q.material_index=1; q.smooth=False
        if not bm.verts: bm.free(); continue
        lo=[min(v.co[i] for v in bm.verts) for i in range(3)]; hi=[max(v.co[i] for v in bm.verts) for i in range(3)]; c=Vector([(p+q)/2 for p,q in zip(lo,hi)]); bmesh.ops.translate(bm,verts=bm.verts[:],vec=-c)
        me=bpy.data.meshes.new('shard'); bm.to_mesh(me); bm.free(); me.materials.append(ms[0].materials[0]); me.materials.append(inner); add(me,V(cx,cz-0.,-.6)+np.array(c),max(hi[i]-lo[i] for i in range(2)))
def add(me,p,size):
    o=bpy.data.objects.new('shard',me); bpy.context.collection.objects.link(o); o.rotation_mode='XYZ'; r=rnd; out=max(0,(p[0]-6)/2)
    SH.append(dict(o=o,p=p,d=DROP+r.uniform(.0,.16)+.10*(1-out),v=V(r.uniform(.1,.9),r.uniform(-.5,.5),0),w=V(r.uniform(-1,1),r.uniform(-1,1),r.uniform(-.5,.5))*2.6,kick=None,ph=r.uniform(0,6),s=size,late=0))
for j in(3,4):
    ms=load(K+('SF_Square_Light' if (7+j)%2==0 else 'SF_Square_Dark')+'.fbx',oak if (7+j)%2==0 else wal); cz=-8+2*j
    seeds=[]
    while len(seeds)<9:
        q=(rnd.uniform(-.95,.95),rnd.uniform(-.95,.95),.3+rnd.uniform(-.20,.20))
        if all(math.hypot(q[0]-a[0],q[1]-a[1])>.45 for a in seeds): seeds.append(q)
    shatter(ms,7,cz,seeds,raw if (7+j)%2==0 else dark)
    f=load(K+'SF_Frame_2m.fbx',RIM); shatter(f,8,cz,[(.07,-.62+rnd.uniform(-.1,.1),.40),(.07,.1+rnd.uniform(-.1,.1),.22),(.07,.75,.38)],dark)
def pick(x,z,but=None): return min((s for s in SH if s is not but and s['s']>.45),key=lambda s:math.hypot(s['p'][0]-x,s['p'][1]-z))
STEP=pick(7.08,0); STEP.update(d=DROP,v=V(0,0,0),kick=7.44,late=1); HOP=pick(7.72,.1,STEP); HOP.update(d=7.78-math.sqrt(2*.70/G)-.02,v=V(0,0,0),kick=7.78,late=1)
def shard(s,t):                                          # where, how turned
    q=smooth(CUT,DROP,t); j=.012*q*(1 if t<s['d'] else 0); p=s['p']+V(math.sin(t*61+s['ph']),math.sin(t*53+s['ph']*2),math.sin(t*67+s['ph']*3))*j; e=V(math.sin(t*47+s['ph']),math.sin(t*59+s['ph']),0)*.02*q*(1 if t<s['d'] else 0); p=p-V(0,0,.05*q*hsh(s['ph']))
    a=t-s['d']
    if a>0:
        y=.5*G*a*a; w=s['w']; sp=a
        if s['kick']:
            k=max(0,t-s['kick']); y+=4.2*k; sp=.12*a+k*1.6
        p=p+s['v']*a-V(0,0,y); e=e+w*sp; fl=DESK+.10
        if p[2]<fl:                                      # on the desk: a small hop, then still
            v=s['v']; T=math.sqrt(2*(s['p'][2]-fl)/G); b=min(1,max(0,(a-T)/.35)); p[2]=fl+.35*4*b*(1-b)*(hsh(s['ph'])>.3); e=w*min(sp,T+.25); p[:2]=(s['p']+v*min(a,T+.35))[:2]
    return p,e
def keyed(f,t):
    swords(f,t)
    for s in SH:
        p,e=shard(s,t); s['o'].location=p; s['o'].rotation_euler=e; s['o'].scale=(1-.012*smooth(CUT,DROP,t),)*3
        for x in('location','rotation_euler','scale'): s['o'].keyframe_insert(x,frame=f)
# ---------------------------------------------------------------- this film's effects
def plane(c,eye): d=np.array(eye)-c; d=d/np.linalg.norm(d); x=np.cross(d,V(0,0,1)); x/=np.linalg.norm(x); return x,np.cross(d,x)*-1
def vring(c,rad,w,col,eye,n=72):                         # a ring that faces the camera
    X,Y_=plane(c,eye); a=np.linspace(0,2*math.pi,n+1); x=V(-1,-.3,-.1,.1,.3,1); g=V(0,.25,1,1,.25,0); D=np.cos(a)[:,None]*X+np.sin(a)[:,None]*Y_; fx.grid(np.array(c)+(rad+x*w)[:,None,None]*D,(g[:,None,None]*col).repeat(n+1,1))
def streak(p,q,w,col,eye,tail=False):                    # a line that thins and fades to its ends: brightest near q (a spark), or from p outwards (tail)
    p,q=np.array(p),np.array(q); n=np.cross(q-p,eye-p); n=n/(np.linalg.norm(n)+1e-9); z=np.linspace(0,1,12); x=V(-1,-.45,-.15,.15,.45,1); g=V(0,.22,1,1,.22,0)
    wd=(1-z)**.55 if tail else np.clip(z/.75,0,1)**.8*np.clip((1-z)/.25,0,1)**.5; al=(1-z)**.8 if tail else np.clip(z/.75,0,1)**1.2*np.clip((1-z)/.18,0,1)**.7
    fx.grid(p+(q-p)*z[:,None,None]+n*(x[None,:]*wd[:,None]*w+x[None,:]*1e-4)[...,None],col*(al[:,None]*g[None,:])[...,None])
def sparks(a,b,n,at,way,speed,spread,col,t,eye,life=(.25,.55),size=.014,seed=0,g=4.9,floor=None):  # bright short lines, thrown and falling
    for i in range(n):
        h1,h2,h3,h4,h5=[float(hsh(i*7.13+seed*3.7+q)) for q in(1,2.3,3.1,4.7,5.9)]; s=a+(b-a)*h1; L=life[0]+(life[1]-life[0])*h2; q=t-s
        if not 0<=q<L: continue
        p0=np.array(at(s) if callable(at) else at); v=np.array(way(s) if callable(way) else way)*speed*(.4+.8*h3)+V(h4-.5,h5-.5,h2*1.3-.5)*2*spread; f=lambda q:p0+v*(1-math.exp(-1.8*q))/1.8-V(0,0,g*q*q)
        c,d=f(max(0,q-.05)),f(q); m=np.linalg.norm(d-c)+1e-9; c=d-(d-c)*max(1,.09/m)
        if floor is not None and d[2]<floor: continue
        streak(c,d+(d-c)*.15,size*(.80-.4*q/L),col*(2.6*(1-q/L)),eye)
def star2(c,s,k,glow,core,eye,look,rays=26,seed=0):
    X=across(eye,look); Y_=plane(c,eye)[1]; fx.dot(c,s*.26,core*3.4*k,eye); fx.dot(c,s*1.0,glow*.55*k,eye)
    for i in range(rays): h=float(hsh(i*1.7+seed)); w=(i+h)*2*math.pi/rays; L=s*(.35+.75*float(hsh(i+5.3+seed))); streak(c,c+(X*math.cos(w)+Y_*math.sin(w))*L*1.1,.026*s,(glow+core)*.8*k*(.5+.5*h),eye,True)
    for g in(-1,1): streak(c,c+X*g*s*2.1,.040*s,(glow*.5+core)*1.6*k,eye,True)
def dust(s,at,rad,seed,t,eye,n=26,col=V(.62,.50,.38),life=.8,rise=.22):
    a=(t-s)/life
    if not 0<=a<1: return
    r=random.Random(seed); at=np.array(at); inn=smooth(0,.06,a)
    for i in range(n): w=r.uniform(0,6.28); d=r.uniform(.5,1)*rad*(1-(1-a)**3); h=.34*(1-a)**1.5*inn; fx.dot(at+V(math.cos(w)*d,math.sin(w)*d,.10+rise*a*r.random()),.13+.40*a*rad**.5,col*h*.8,eye,h,10)
def blade(n,t,col,k,eye):                                # light standing on a blade
    g,d=grip(n,t); fx.line(g+d*.10,g+d*1.02,.13,col[0]*1.1*k,eye,.35,1); fx.line(g+d*.10,g+d*1.02,.03,col[1]*1.6*k,eye,.3,1)
LEFT=lambda t:hands(t)[1]
def ribbon2(a,b,t,side=.92):                             # the second sword's afterimage: kit.py's ribbon for the free hand
    global grip; keep=grip; grip=lambda n,q:LEFT(q); ribbon('B',a,b,t,BLACK,side); grip=keep
CH=[Chips(5.13,u(3.4,.8,0),u(1,.5,-.3),14,'b',3.6,seed=2),Chips(CUT,u(6.0,.05,-.1),u(.1,1,-.3),16,'oak',4.2,(.03,.09),3,-99),Chips(DROP+.02,u(6.05,.0,-1.2),u(.3,1,-.2),16,'oak',3.2,(.04,.13),7,-99),Chips(8.91,u(6.9,2.5,0),u(.6,.2,-.4),16,'b',4.6,(.03,.08),4,-99)]
W_=V(.92,.95,1); O_=V(1,.62,.30)
FLASH=[(1.27,u(0,1.2,0),1.2,W_),(1.90,u(-.3,1.0,0),.7,W_),(2.14,u(-.5,1.0,0),.7,W_),(2.56,u(-1.0,.92,-.15),1.0,W_),(CROSS,u(-.8,1.0,0),1.2,V(.7,.82,1)),(5.12,u(3.1,.9,0),1.3,O_),(CUT,u(6.3,.4,-.3),1.4,O_),(DROP,u(6.4,.3,-1),1.6,O_),(8.28,u(6.35,3.0,0),1.5,V(1,.9,.8)),(8.90,u(6.6,2.6,0),1.7,O_)]
RIB=[('B',1.72,1.92),('B',2.34,2.60),('B',3.62,3.78),('R',5.90,6.20)]; RIB2=[(1.98,2.17),(2.34,2.60),(3.62,3.78)]
SWP=[('R',1.08,1.30),('R',2.84,3.08),('R',5.00,5.20),('R',6.00,6.20),('R',8.64,8.93)]
def draw(t,eye,look):
    eye,look=np.array(eye),np.array(look); off.hide_render=t<.36
    for v in CHIP.values():
        for o in v: o.hide_render=True
    for c in CH: c.draw(t)
    for i,(x,y,z,k) in enumerate(MOTE): fx.dot(u(x+.25*math.sin(t*.5+i),y+.15*math.sin(t*.7*k+i*2),z),.03*k,V(1,.72,.42)*.24*k,eye,0,6)
    for s,at,rad,seed in((.90,u(-1.8,.03,0),.7,5),(1.29,u(.9,.03,0),.7,6),(3.42,u(3.3,.03,0),.8,7),(4.10,u(-1.5,.03,0),1.0,8),(4.80,u(-2.6,.03,0),1.1,9),(5.70,u(3.6,.03,0),.7,10),(CUT,u(5.9,.03,0),1.9,11),(CUT+.05,u(6,.03,-1),1.3,12),(7.44,u(7.1,-1.5,0),.6,13),(7.78,u(7.7,-.7,0),.6,14),(7.76,u(5,.03,0),.7,15),(9.46,u(4.2,.03,0),1.5,16)): dust(s,at,rad,seed,t,eye)
    dust(DROP,u(7,-.3,-1),2.0,21,t,eye,60,life=1.3,rise=1.1); dust(7.95,u(7,DESK,-1),3.4,22,t,eye,60,life=1.6,rise=1.6)
    for n,a,b in RIB: ribbon(n,a,b,t,BLACK if n=='B' else WHITE,.92)
    for a,b in RIB2: ribbon2(a,b,t)
    for n,a,b in SWP:
        sweep(n,a,b,t,life=.17 if a>8 else .30,cuts=120)
        sparks(a,b,26,lambda s,n=n:(lambda g,d:g+d*1.05)(*grip(n,s)),lambda s,n=n:(lambda p,q:(p-q)/.01)(sum(np.array(x)*w for x,w in zip(grip(n,s),(1,1.05))),sum(np.array(x)*w for x,w in zip(grip(n,s-.01),(1,1.05)))),.16,.6,EMB+ECORE,t,eye,seed=a)
    for i in(0,1,2,3): clash(FLASH[i][0],FLASH[i][1],FLASH[i][2],t,eye,look)
    for s,at,n in((1.27,u(0,1.2,0),26),(1.90,u(-.3,1.0,0),12),(2.14,u(-.5,1.0,0),12),(2.56,u(-1.0,.92,-.15),20)): sparks(s,s+.03,n,at,u(0,.5,-.3),2.5,2.2,V(1,.62,.25),t,eye,seed=s)
    # the second sword: silver shards into the free hand, then along the blade as it forms
    if .05<t<1.0:
        g,d=LEFT(t); k=smooth(.36,.74,t); q=k*(1-smooth(.74,.98,t))
        for i in range(34):
            s=.05+.6*float(hsh(i+.7)); a=(t-s)/.26
            if 0<=a<1:
                w=i*2.4; h=float(hsh(i+4.4)); src=g+d*(.1+.95*h)+V(math.cos(w),math.sin(w),.4*math.sin(w*2))*(.9*(1-a)**1.6); e=g+d*(.1+.95*h*k)+V(math.cos(w),math.sin(w),.4*math.sin(w*2))*(.9*(1-min(1,a+.12))**1.6); streak(src,e,.024,PALE*2.6*math.sin(a*math.pi),eye)
        if q>0: fx.line(g,g+d*(.1+1.0*k),.12,BLUE*.9*q,eye); fx.line(g,g+d*(.1+1.0*k),.035,STEEL*2.6*q,eye); fx.dot(g+d*(.1+1.0*k),.20,STEEL*2.6*q,eye)
    # thrown: light up the two blades, their way through the air, the X where they cross
    w=smooth(3.44,3.70,t)*(1-smooth(3.76,3.95,t))
    if w>0:
        for g,d in hands(t) if t<THROW else [thrown(0,t),thrown(1,t)]: fx.line(g+d*.05,g+d*1.05,.12,BLUE*1.0*w,eye,.3,1); fx.line(g+d*.05,g+d*1.05,.03,STEEL*2.4*w,eye,.3,1)
    if THROW<t<BACK+.22:
        for i in(0,1):
            T=np.linspace(max(THROW,t-.20),min(BACK,t),26); T=T[T<=BACK]
            if len(T)>1 and T[-1]>T[0]:
                P=np.array([flight(i,q) for q in T]); a=np.clip(1-(t-T)/.20,0,1)**1.3
                for p,q,x,y in zip(P,P[1:],a,a[1:]): fx.line(p,q,.22,BLUE*.85*x,eye); fx.line(p,q,.045,STEEL*2.2*x,eye)
            if t<BACK:                                   # the blade's own blur, a fan behind it
                T=np.linspace(max(THROW,t-.05),t,12); E=[thrown(i,q) for q in T]; a=(np.clip(1-(t-T)/.05,0,1)**1.2)[:,None]; J=np.linspace(0,1,8); P=np.array([[g+d*(.15+.90*j) for j in J] for g,d in E]); C=(STEEL*.55)[None,None]*(a[...,None]*(J**1.4)[None,:,None])*(min(1,(BACK-t)/.05)); fx.grid(P,C)
    a=t-CROSS
    if 0<=a<.6:
        c=near(XAT+u(0,.05,0),eye,.45); X_,Y_=plane(c,eye); k=(1-smooth(.10,.60,a)); gr=1-(1-sat(a/.07))**3; L=1.55*gr
        for s in(-1,1):
            d=X_*math.cos(math.radians(38))*s+Y_*math.sin(math.radians(38)); th=(1-smooth(.12,.6,a))
            for m in(-1,1): streak(c,c+d*L*1.12*m,.30*th,BLUE*1.5*k,eye,True); streak(c,c+d*L*1.12*m,.085*th,(PALE*.6+BCORE*.5)*3.4*k,eye,True)
        star2(c,1.0,(1-sat(a/.22))**2,BLUE,PALE,eye,look,22,1); vring(c,.25+1.4*(1-(1-sat(a/.45))**2.4),.11*(1-.6*sat(a/.45)),BLUE*1.3*(1-sat(a/.45))**2,eye)
    sparks(CROSS,CROSS+.05,40,u(-.9,1,0),u(-1,.5,-.2),4.0,3.0,STEEL,t,eye,seed=4)
    if CROSS<t<4.55: x=KEYS['R'].at(t); sparks(CROSS+.02,4.40,46,lambda s:u(KEYS['R'].at(s)['x']+.2,.04,-.05),u(1,.35,-.1),2.2,.7,V(1,.6,.24),t,eye,(.12,.3),.010,seed=9,floor=0)
    # the charge: the ember on the heavy blade, and what it leaves behind
    for a,b,c in((4.55,5.10,5.35),(5.72,CUT,6.45),(7.95,8.90,9.10)):
        k=smooth(a,a+.22,t)*(1-smooth(b,c,t))
        if k>0:
            blade('R',t,LIGHT['R'],k,eye)
    sparks(4.60,5.12,60,lambda s:(lambda g,d:g+d*(.2+.8*float(hsh(s*91))))(*grip('R',s)),u(-.4,.3,0),1.5,.9,EMB+ECORE*.6,t,eye,(.25,.6),.013,seed=11,g=.6)
    if 4.80<t<5.4:
        for i in range(14):
            s=4.84+.20*float(hsh(i+.2)); a=(t-s)/.24
            if 0<=a<1: y,z=.15+1.2*float(hsh(i+3.3)),-.7+1.2*float(hsh(i+8.1)); x=KEYS['R'].at(s)['x']; streak(u(x-1.4,y,z),u(x+.2,y,z),.014,(EMB*.4+PALE*.35)*1.1*(1-a),eye)
    a=(t-5.12)/.34
    if 0<=a<1: c=near(u(3.05,.92,0),eye,.4); star2(c,1.1,.75*(1-a)**2.4,EMB,V(1,.86,.62),eye,look,26,2); vring(c,.25+1.4*(1-(1-a)**2.4),.11*(1-.6*a),EMB*1.4*(1-a)**1.8,eye)
    clash(5.12,u(3.05,.92,0),1.1,t,eye,look); sparks(5.12,5.16,46,u(3.1,.9,0),u(1,.3,-.2),5.0,3.0,EMB*.6+V(1,.7,.35)*.6,t,eye,(.25,.7),seed=5,floor=0)
    if 5.12<t<6.2:                                       # his heels dig in, all the way to the edge
        sparks(5.16,5.70,90,lambda s:u(KEYS['B'].at(s)['x']-.15,.03,-.08+.16*(int(s*999)%2)),u(-1,.42,-.15),2.6,.8,V(1,.6,.24),t,eye,(.12,.34),.010,seed=14,floor=0)
        for i in range(16): s=5.16+.034*i; dust(s,u(KEYS['B'].at(s)['x'],.02,0),.34,40+i,t,eye,5,life=.6,rise=.35)
    # E: the blow on the edge, a ring, the flame off it, the line of light where it will break, and the pieces going
    a=t-CUT; c=u(6.02,.05,0)
    if 0<=a<.6:
        star2(near(c+u(0,.1,0),eye,.3),1.2,(1-sat(a/.30))**2,EMB,V(1,.86,.62),eye,look,30,3)
        for i in range(3):
            b=(a-.05*i)/.5
            if 0<b<1: fx.ring(c+V(0,0,.01*i),.3+(1.75-.35*i)*(1-(1-b)**2.6),.12,(EMB*1.3+ECORE*.5)*(1-b)**1.4)
        for i in range(26): b=(a-.10*float(hsh(i+.4)))/(.28+.2*float(hsh(i+2.4))); w=i*.2417*2; h=.9*float(hsh(i+7.)); 0<b<1 and fx.line(c+V(math.cos(w)*.25,math.sin(w)*.25,0)*(1+2*b),c+V(math.cos(w)*(.3+.5*b),math.sin(w)*(.3+.5*b),(.35+h)*math.sin(min(1,b*1.4)*math.pi/2)),.10*(1-b),EMB*1.5*(1-b)**1.2,eye,1,.02)
    clash(CUT,u(6.0,.35,0),.8,t,eye,look); sparks(CUT,CUT+.06,80,c,u(.1,1,-.15),4.6,3.0,EMB*.7+ECORE*.6,t,eye,(.35,.9),.016,seed=6,floor=0)
    if 0<=a<1.25:
        k=(1-smooth(DROP-CUT,DROP-CUT+.25,a))*(.75+.25*math.sin(t*40))*(1+1.6*smooth(.45,DROP-CUT,a)); r=smooth(.0,.42,a)*4.9; pts=[]; rr=random.Random(8)
        for s in(1,-1):                                  # out of the blow both ways along the seam, then to the rim
            p=u(6.0,.02,0); left=r; path_=[u(6.0,.02,s*1.0 if s>0 else -3.0),u(8.16,.02,1.0 if s>0 else -3.0)]
            for q in path_:
                q=np.array(q); L=np.linalg.norm(q-p); m=max(3,int(L/.16)); A0=p
                for i in range(m):
                    if left<=0: break
                    j=V(rr.gauss(0,.022),rr.gauss(0,.022),0)*(i<m-1); B0=p+(q-p)*(i+1)/m+j; fx.line(A0,B0,.15,EMB*1.0*k,eye); fx.line(A0,B0,.028,(ECORE*.6+V(1,.86,.6)*.6)*2.4*k,eye); fx.line(A0,A0+V(0,0,.30*k*(.5+.5*math.sin(i*2.1+t*17))),.09,EMB*.45*k,eye,1,.001); left-=L/m; A0=B0
                p=q
                if left<=0: break
    sparks(DROP-.02,DROP+.10,70,lambda s:u(6.0+2.1*float(hsh(s*71)),0,-3+4*float(hsh(s*37))),u(0,1,0),2.4,1.4,EMB*.6+ECORE*.6,t,eye,(.4,1.0),.015,seed=16)
    if DROP<t<DROP+1.7:                                  # crumbs of light, falling after it
        for i in range(70):
            s=DROP+.5*float(hsh(i+.1)); q=t-s; L=.8+.4*float(hsh(i+.6))
            if 0<=q<L: p=u(6.02+2.1*float(hsh(i+3.)),-.05,-3+4*float(hsh(i+5.))); p=p+V(.15*math.sin(q*5+i),0,-.5*G*.55*q*q); fx.dot(p,.045,(EMB+ECORE*.6)*1.5*(1-q/L),eye,0,12)
    # up the falling pieces: a push off each
    for s,at in((7.44,u(7.1,-1.40,0)),(7.78,u(7.7,-.66,0))):
        a=(t-s)/.4
        if 0<=a<1: fx.ring(at,.25+1.1*(1-(1-a)**2.5),.10,(BLUE+PALE*.5)*1.3*(1-a)**1.4)
        sparks(s,s+.03,16,at,u(0,-1,0),2.0,2.0,STEEL,t,eye,seed=s,g=2)
    if 7.44<t<8.5:                                       # his way up, drawn in silver blue
        T=np.linspace(max(7.44,t-.22),min(8.28,t),22)
        if T[-1]>T[0]:
            P=[(lambda k:u(k['x'],k['y']+.55,0))(KEYS['B'].at(q)) for q in T]; a=np.clip(1-(t-T)/.22,0,1)**1.5
            w=np.clip((t-T)/.05,0,1)*np.clip((T-7.44)/.12,0,1)
            for p,q,x,y in zip(P,P[1:],a,w): fx.line(p,q,.24*x*y+.004,BLUE*.5*x*y,eye); fx.line(p,q,.045*x*y+.004,STEEL*.8*x*y,eye)
    # the meeting in the air
    a=t-8.28; g,d=grip('R',min(max(t,8.28),8.62)); c=g+d*.68       # where the blades cross
    if 0<=a<.75:
        n=near(c,eye,.45); star2(n,1.35,.75*(1-sat(a/.24))**2,V(.85,.52,.26),V(1,.95,.88),eye,look,34,5)
        for i,(q,w) in enumerate(((EMB*.7,.16),)):
            b=(a-.07*i)/.42
            if 0<b<1: vring(n,.2+.95*(1-(1-b)**2.6),w*.5*(1-.6*b),q*1.1*(1-b)**2.2,eye)
    k=smooth(8.28,8.32,t)*(1-smooth(8.56,8.68,t))        # blade on blade
    if k>0: n=near(c,eye,.3); f=.8+.2*math.sin(t*90)*math.sin(t*61); fx.dot(n,.16,V(1,.9,.75)*4*k*f,eye); fx.dot(n,.75,V(1,.52,.20)*.8*k*f,eye)
    clash(8.28,c,1.3,t,eye,look); sparks(8.28,8.32,70,c,u(0,.3,-.4),3.0,4.2,V(1,.62,.28),t,eye,(.3,.8),.016,seed=7); sparks(8.30,8.62,130,c,u(.2,.1,-.5),3.4,2.6,V(1,.62,.28),t,eye,(.16,.42),.012,seed=8)
    # through him
    a=t-8.90; c=u(6.75,2.55,0)
    if 0<=a<.6:
        n=near(c,eye,.45); star2(n,1.5,.8*(1-sat(a/.26))**2,EMB,V(1,.9,.72),eye,look,34,6); b=a/.6; vring(n,.25+1.2*(1-(1-b)**2.6),.10*(1-.6*b),EMB*1.2*(1-b)**2.2,eye)
        X_,Y_=plane(n,eye); d=X_*.55-Y_*.83; d=d if d[2]<0 else -d; q=(1-smooth(.04,.26,a)); L=1.7*(1-(1-sat(a/.08))**3)
        for m in(-1,1): streak(n,n+d*L*1.1*m,.34*q,EMB*1.6*q,eye,True); streak(n,n+d*L*1.1*m,.09*q,V(1,.88,.66)*3.4*q,eye,True)
    clash(8.90,c,1.4,t,eye,look); sparks(8.90,8.95,64,c,u(.4,-.6,.1),4.0,2.8,EMB*.6+V(1,.7,.35)*.6,t,eye,(.28,.65),.015,seed=12)
    if 8.92<t<10.3:                                      # he goes down trailing embers
        sparks(8.92,9.75,110,lambda s:(lambda k:u(k['x']+.5*(float(hsh(s*83))-.5),k['y']+.8+.5*(float(hsh(s*57))-.5),0))(KEYS['B'].at(s)),u(0,1,0),.8,.7,EMB+ECORE*.5,t,eye,(.3,.75),.013,seed=13,g=.4)
    dust(9.84,u(7.8,DESK,0),2.6,23,t,eye,50,life=1.4,rise=2.0)
    a=(t-9.46)/.5
    if 0<=a<1:
        for i in range(2): b=a*1.2-.2*i; 0<b<1 and fx.ring(u(4.2,.03,0),.3+1.7*(1-(1-b)**2.5),.10,(EMB+ECORE*.4)*1.2*(1-b)**1.4)
    sparks(9.46,9.49,30,u(4.4,.05,0),u(.3,.8,-.2),2.4,2.0,EMB*.6+ECORE*.6,t,eye,(.3,.7),seed=15,floor=0)
    k=smooth(8.9,9.6,t)                                  # embers drifting up out of the gap at the end
    if k>0:
        for i in range(46): f=(t*(.22+.25*float(hsh(i+.9)))+float(hsh(i+3.3)))%1; fx.dot(u(6.0+2.2*float(hsh(i+1.1))+.2*math.sin(t*1.3+i),-1.6+3.6*f,-1.8+2.8*float(hsh(i+2.2))),.035,(EMB+ECORE*.5)*1.3*k*math.sin(f*math.pi),eye,0,12)
    fx.done()
light('SPOT',U(-3,5,7),U(2,.8,0),'#6f9cff',3600,.5,70); light('SPOT',U(13,5,6),U(6,1.0,0),'#6f9cff',3400,.5,70); light('SPOT',U(10,6.5,-9),U(5.5,1.2,0),'#ffd9a4',3400,.8,64); light('SPOT',U(0,6,-9),U(0,.8,0),'#ffd9a4',1500,.8,60)
sc.eevee.motion_blur_steps=12                             # with one, a blade that turns this fast stands as a row of blades
shoot(keyed,draw)
