"""the tiger's clean shape: phi(p) from three kinds of grids -> one dense mesh"""
import sys,numpy as np,time
S=sys.argv[sys.argv.index('--')+1]; sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226')
from sdf import *
ARG=sys.argv[sys.argv.index('--')+2:]
d=np.load(S+'/hi.npz'); V,T=d['v'].astype(np.float32),d['t']
t0=time.time(); log=lambda *a:print('%.0fs'%(time.time()-t0),*a,flush=True)
norm=lambda x:np.asarray(x,float)/np.linalg.norm(x)

# ---------------------------------------------------------------- body
def body():
    h=.0075; lo=(-85*h,-150*h,-6*h); dims=(171,498,222); B=.045
    a=level(V,T,lo,dims,h,B); X,Y,Z=grid(lo,dims,h)
    hole=redist(redist(a-.022,lo,h,B)+.022,lo,h,B)                  # pits and scratches filled: out by 2.2 cm and back
    s1=blur(hole,.019/h); s2=blur(s1,.019/h)                        # 1.9 cm, 2.7 cm
    w=gate(Z,.45,.75)                                               # the legs a little crisper than the trunk
    return s1*(1-w)+s2*w,lo,h

# ---------------------------------------------------------------- paws
PAWS=dict(fl=dict(c=(.31,-.82),toes=(-.165,.186),front=-1.085,fan=.35),fr=dict(c=(-.36,-.78),toes=(-.18,.175),front=-.92,fan=.35),
          hl=dict(c=(.40,1.05),toes=(-.185,.195),front=.80,fan=.35),hr=dict(c=(-.37,.70),toes=(-.18,.18),front=.49,fan=.35))
def paw(n):
    q=PAWS[n]; h=.004; cx,cy=q['c']; side=1 if cx>0 else -1
    lo=(round((cx-.27)/h)*h,round((q['front']-.09)/h)*h,-13*h); dims=(136,170,105); B=.075
    a=level(V,T,lo,dims,h,B); X,Y,Z=grid(lo,dims,h)
    m=redist(redist(a-.045,lo,h,B)+.045,lo,h,B)                     # the clefts and the spike's notch filled
    m=redist(redist(m+.02,lo,h,B)-.02,lo,h,B)                       # the spike off
    m=blur(m,.010/h); g=blur(m,.022/h)                              # and everything but the toes as smooth as the leg over it
    # four toes: the mitten pushed in between them, a round section across each
    u0,u1=q['toes']; back=q['front']+.42                            # the clefts spread from a point behind the paw
    k=(back-Y)/.36; k=1+q['fan']*(np.clip(k,.2,1.3)-1)
    x=((X-cx)*side-(u0+u1)/2)/k; w=(u1-u0)/4
    s=x/w+2; i=np.clip(np.floor(s),0,3); u=(s-i)*2-1; u=np.clip(u,-1,1)
    prof=1-np.sqrt(np.clip(1-u*u*.985,0,1)); edge=((i==0)&(u<0))|((i==3)&(u>0)); prof=np.where(edge,0,prof)
    m2=gate(Y,q['front']+.215,q['front']+.13)*gate(Z,.25,.16)*gate(Z,-.005,.03)
    r=m*m2+g*(1-m2)-.004*m2+.030*prof*m2
    r=blur(r,.0065/h)
    r=smax(r,(.003 if n[0]=='f' else 0.0)-Z,.012)                    # the flat sole where it was
    return r,lo,h

# ---------------------------------------------------------------- head
def leaf(P,A,B_,n,lo,h,dims,out,k,rnd=.35,steps=34):
    """a thick lock of fur: ellipsoids strung along the curve P0 P1 P2 (root, bend, tip), half width A, half thickness B_, n = its flat face's normal"""
    P=np.asarray(P,float); t=np.linspace(0,1,steps); C=((1-t)**2)[:,None]*P[0]+(2*t*(1-t))[:,None]*P[1]+(t*t)[:,None]*P[2]
    L=np.linalg.norm(np.diff(C,axis=0),axis=1).sum()
    # wide by a third of the way, then an ogive to a small round tip
    e=np.clip((t-rnd)/(1-rnd),0,1); f=np.where(t<rnd,.72+.28*np.sin(np.pi/2*t/rnd),1-(.875*e)**1.9)
    mi=np.floor((C.min(0)-A-.04-np.asarray(lo))/h).astype(int); ma=np.ceil((C.max(0)+A+.04-np.asarray(lo))/h).astype(int)
    mi=np.clip(mi,0,np.array(dims)-1); ma=np.clip(ma,1,np.array(dims)); sl=tuple(slice(a,b) for a,b in zip(mi,ma))
    X,Y,Z=grid(np.asarray(lo)+mi*h,ma-mi,h); best=np.full(ma-mi,.2,np.float32); n=norm(n)
    for i in range(steps):
        tg=norm(C[min(i+1,steps-1)]-C[max(i-1,0)]); w=norm(np.cross(n,tg)); nn=np.cross(tg,w)
        a,b=A*f[i],B_*(f[i]**.8); c=max(L/steps*2.2,b*.7)
        dx,dy,dz=X-C[i][0],Y-C[i][1],Z-C[i][2]
        e=lambda v:np.float32(v[0])*dx+np.float32(v[1])*dy+np.float32(v[2])*dz
        p,q,r=e(w)/a,e(nn)/b,e(tg)/c; g=np.sqrt(p*p+q*q+r*r)+1e-6; gg=np.sqrt((p/a)**2+(q/b)**2+(r/c)**2)+1e-6
        best=np.minimum(best,g*(g-1)/gg)
    sub=out[sl]; out[sl]=smin(sub,best,k) if k>0 else np.minimum(sub,best)
def head():
    h=.005; lo=(-110*h,-370*h,140*h); dims=(221,226,226); B=.075
    a=level(V,T,lo,dims,h,B); X,Y,Z=grid(lo,dims,h)
    # the torn nostril (+x) from the clean one (-x), mirrored about the muzzle's own plane
    q=(-.0252,-.0103,-.0034,-.1664); pv=np.array([.0869,-1.7105,1.2774]); c,s=np.cos(q[3]),np.sin(q[3])
    m=gate(np.sqrt((X-.055)**2+((Y+1.755)*1.0)**2+((Z-1.285)*1.15)**2),.075,.05)*gate(X,.0,.02)
    m=np.maximum(m,gate(np.sqrt((X-.10)**2+(Y+1.72)**2+(Z-1.29)**2),.055,.035))
    ii=np.nonzero(m>0); P=np.stack([X.ravel()[ii[0]],Y.ravel()[ii[1]],Z.ravel()[ii[2]]],1)-np.array(q[:3])-pv
    P=np.stack([P[:,0]*c+P[:,1]*s,-P[:,0]*s+P[:,1]*c,P[:,2]],1)+pv; P[:,0]*=-1
    a[ii]=a[ii]*(1-m[ii])+sample(a,lo,h,P)*m[ii]; log('nostril',len(P))
    s4,s8=blur(a,.0045/h),blur(a,.009/h); s14=blur(s8,.013/h)
    ball=lambda c,r0,r1:gate(np.sqrt((X-c[0])**2+(Y-c[1])**2+(Z-c[2])**2),r1,r0)
    fine=np.maximum.reduce([ball((.155,-1.61,1.44),.075,.115),ball((-.13,-1.55,1.44),.075,.115),ball((-.01,-1.74,1.26),.10,.16),ball((0,-1.66,1.18),.10,.15)])
    ear=np.maximum(ball((.235,-1.25,1.67),.13,.17),ball((-.185,-1.34,1.68),.13,.17))
    mid=np.maximum(ear,gate(Y,-1.50,-1.58))*(1-fine)
    s24=blur(s14,.018/h); soft=gate(Y,-1.62,-1.54)*(1-ball((.155,-1.61,1.47),.11,.16)*gate(Y,-1.47,-1.55))*(1-ball((-.13,-1.55,1.47),.11,.16)*gate(Y,-1.42,-1.50))   # cheeks, brow, neck
    p=s4*fine+s8*mid+(s14*(1-soft)+s24*soft)*(1-fine-mid); del s14,s24
    # under the ruff and the bib: the thin torn locks taken off (opening), the collar left smooth
    e,f=mesh(a,lo,h,-.055); o=blur(level(e,f,lo,dims,h,.13)-.055,.022/h); del e,f
    r=np.sqrt(X*X+((Z-1.33)*1.0)**2)
    cut=np.where(X>0,-1.285,-1.385)+np.clip(1.30-Z,0,.3)*.0         # the face disc's back edge
    ruff=gate(Y,cut-.03,cut+.015)*gate(Y,-1.08,-1.14)*gate(Z,1.02,1.08)*gate(Z,1.56,1.50)*gate(np.abs(X),.14,.20)
    bib=gate(Y,-1.42,-1.34)*gate(Y,-1.02,-1.08)*gate(Z,.76,.82)*gate(Z,1.14,1.08)*gate(np.abs(X),.34,.27)
    jowl=gate(Y,np.where(X>0,-1.43,-1.47),np.where(X>0,-1.38,-1.42))*gate(Y,-1.10,-1.2)*gate(Z,1.06,1.10)*gate(Z,1.30,1.26)*gate(np.abs(X),.13,.19)
    k=np.maximum(np.maximum(ruff,jowl),bib)*(1-ear); log('ruff',float(k.max()))
    p=p*(1-k)+np.maximum(p,o)*k
    p=redist(p,lo,h,B)
    for q in EYES: p=eye(p,lo,h,dims,*q)
    p=redist(p,lo,h,B)
    # the new locks: +x, then -x; (root, bend, tip), half width, half thickness, the face they show
    for loc in LOCKS[:8]: leaf(*loc,lo,h,dims,p,.012)
    bibf=np.full(p.shape,.2,np.float32)                             # the bib is one soft apron, only its three tips apart
    for loc in LOCKS[8:]: leaf(*loc,lo,h,dims,bibf,.050)
    p=smin(p,bibf,.022)
    log('locks'); p=blur(p,.0035/h)
    return p,lo,h
EYES=[((.153,-1.607,1.432),(.40,-.915,-.05)),((-.131,-1.558,1.440),(-.54,-.84,-.03))]     # where the ball shows, which way it looks
def eye(p,lo,h,dims,at,n,R=.068,ra=.053,rb=.050):
    n=norm(n); up=norm(np.array([0,0,1.])-n[2]*n); r=np.cross(up,n); at=np.asarray(at)+n*.006; c=at-n*R
    X,Y,Z=grid(lo,dims,h); f=np.float32
    dx,dy,dz=X-f(at[0]),Y-f(at[1]),Z-f(at[2]); e=lambda v:f(v[0])*dx+f(v[1])*dy+f(v[2])*dz
    a,b,d=e(r),e(up),e(n)
    sock=np.sqrt((a/(ra+.006))**2+(b/(rb+.006))**2+(d/.030)**2); p=smax(p,-(sock-1)*.03,.010)                 # a clean socket
    ang=np.linspace(0,2*np.pi,49)[:-1]; ring=[]                                                                # the lids: a soft roll round the ball
    for t in ang:
        o=r*np.cos(t)*ra+up*np.sin(t)*rb; w=at+o-c; ring.append((c+w/np.linalg.norm(w)*(R-.0005),.0055+.003*max(np.sin(t),0)))
    lid=np.full(p.shape,.2,np.float32)
    for q,k in ring: lid=np.minimum(lid,np.sqrt((X-f(q[0]))**2+(Y-f(q[1]))**2+(Z-f(q[2]))**2)-f(k))
    p=smin(p,lid,.010)
    ball=np.sqrt((X-f(c[0]))**2+(Y-f(c[1]))**2+(Z-f(c[2]))**2)-f(R); return np.where(d>-.05,np.minimum(p,ball),p)
LOCKS=[
 # +x cheek, from the ear down
 (((.25,-1.235,1.52),(.315,-1.215,1.515),(.365,-1.195,1.455)),.052,.030,(.50,-.55,.55)),
 (((.285,-1.245,1.46),(.365,-1.225,1.40),(.405,-1.205,1.275)),.075,.040,(.75,-.60,.25)),
 (((.265,-1.255,1.36),(.335,-1.235,1.27),(.325,-1.215,1.14)),.080,.042,(.80,-.60,.0)),
 (((.185,-1.345,1.28),(.258,-1.335,1.20),(.246,-1.315,1.085)),.078,.042,(.80,-.58,-.05)),
 # -x cheek
 (((-.25,-1.33,1.53),(-.325,-1.31,1.535),(-.385,-1.29,1.485)),.052,.030,(-.50,-.55,.55)),
 (((-.285,-1.345,1.475),(-.375,-1.325,1.445),(-.432,-1.305,1.34)),.075,.040,(-.75,-.60,.25)),
 (((-.265,-1.35,1.38),(-.355,-1.33,1.31),(-.355,-1.31,1.195)),.080,.042,(-.80,-.60,.0)),
 (((-.185,-1.415,1.28),(-.262,-1.405,1.21),(-.248,-1.385,1.10)),.078,.042,(-.80,-.58,-.05)),
 # the bib: the two sides, then the middle one over them
 (((.105,-1.180,1.12),(.140,-1.205,1.02),(.118,-1.150,.925)),.085,.038,(.35,-.92,-.15)),
 (((-.115,-1.190,1.12),(-.165,-1.213,1.02),(-.145,-1.155,.905)),.092,.038,(-.35,-.92,-.15)),
 (((-.008,-1.215,1.10),(-.008,-1.240,.95),(-.004,-1.160,.815)),.105,.040,(0,-.96,-.28)),
]
# ---------------------------------------------------------------- all in one
def load():
    z=np.load(S+'/work/phi.npz'); return {k:(z[k],z[k+'_lo'][:3],float(z[k+'_lo'][3])) for k in ('body','head','fl','fr','hl','hr')}
def build(parts):
    G=load() if len(parts)<6 else {}
    for k in parts: G[k]=body() if k=='body' else head() if k=='head' else paw(k); log(k)
    np.savez(S+'/work/phi.npz',**{k:np.asarray(g[0],np.float32) for k,g in G.items()},**{k+'_lo':np.array(list(g[1])+[g[2]]) for k,g in G.items()})
    return G
def phi(G,p):
    r=sample(*G['body'],p)
    w=np.minimum(gate(p[:,1],-.80,-.90),np.minimum(gate(p[:,2],.73,.80),gate(np.abs(p[:,0]),.545,.51))); i=w>0
    if i.any(): r[i]=r[i]*(1-w[i])+sample(*G['head'],p[i])*w[i]
    for n,q in PAWS.items():
        a,lo,h=G[n]; hi=np.asarray(lo)+(np.array(a.shape)-1)*h
        e=np.minimum(p-np.asarray(lo),hi-p); w=gate(e[:,0],0,.02)*gate(p[:,2],.30,.22)*gate(hi[1]-p[:,1],0,.10)*gate(p[:,1]-lo[1],0,.01); i=w>0
        if i.any(): r[i]=r[i]*(1-w[i])+sample(a,lo,h,p[i])*w[i]
    return r
def dense(G,h=.005):
    import openvdb as vdb
    B=3*h; g=vdb.FloatGrid(B); g.transform=vdb.createLinearTransform(voxelSize=h); g.gridClass=vdb.GridClass.LEVEL_SET
    i0=np.round(np.array([-.62,-1.84,-.03])/h).astype(int); i1=np.round(np.array([.62,2.54,1.80])/h).astype(int); step=40
    for j in range(i0[1],i1[1],step):
        I,J,K=np.meshgrid(np.arange(i0[0],i1[0]),np.arange(j,min(j+step,i1[1])),np.arange(i0[2],i1[2]),indexing='ij'); P=np.stack([I,J,K],-1).reshape(-1,3)*np.float32(h)
        a=np.clip(phi(G,P.astype(np.float32)),-B,B).reshape(I.shape).astype(np.float32); g.copyFromArray(np.ascontiguousarray(a),ijk=(int(i0[0]),int(j),int(i0[2])),tolerance=1e-7)
    p,t,q=g.convertToPolygons(isovalue=0.0,adaptivity=0.0); q=np.array(q,np.int64).reshape(-1,4); t=np.array(t,np.int64).reshape(-1,3)
    return np.array(p,np.float32),np.concatenate([t,q[:,[0,1,2]],q[:,[0,2,3]]])[:,::-1]
if __name__=='__main__':
    G=build(ARG[0].split(',') if ARG else ['body','head','fl','fr','hl','hr']); p,t=dense(G,.006); log('dense',len(p),len(t))
    # one shell only
    np.savez(S+'/work/dense.npz',v=p,t=t); to_blend([('dense',p,t)],S+'/work/dense.blend'); log('saved')
