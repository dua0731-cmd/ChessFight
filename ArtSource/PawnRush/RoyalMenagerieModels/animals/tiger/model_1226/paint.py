"""the tiger's skin painted anew: the old colours' slow drift, the markings as clean curves. -- S out [N]"""
import sys,json,time,importlib,numpy as np; S,OUT=sys.argv[sys.argv.index('--')+1:][:2]; sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226'); sys.dont_write_bytecode=True; N=2048
import bpy; from mathutils import Vector; from mathutils.bvhtree import BVHTree
import rm_paint_lib as Q, strokes as M; import os
t0=time.time(); log=lambda *a:print('%.0fs'%(time.time()-t0),*a,flush=True)
ease=lambda x:np.clip(x,0,1)**2*(3-2*np.clip(x,0,1)); gate=lambda x,a,b:ease((x-a)/(b-a))
z=np.load(S+f'/work/texels_{N}.npz'); X={k:z[k] for k in z.files}; row,col=X['row'].astype(int),X['col'].astype(int); q,n,sz=X['q'],X['n'],X['size']
d=np.load(S+'/work/dense.npz'); DV,DT=d['v'].astype(float),d['t']; vn=np.load(S+'/work/fields0.npz')['vn']; tree=BVHTree.FromPolygons(DV.tolist(),DT.tolist()); log('loaded')
def hit(k,u,v):
    o,r=M.place(k,u,v); h=tree.ray_cast(Vector(o),Vector(r))
    if h[0] is not None: return np.array(h[0])
    ax=[i for i in range(3) if abs(r[i])<.5]; m=np.abs(vn@np.array(r))<2; c=np.linalg.norm(DV[:,ax]-np.array(o)[ax],axis=1); 
    if k=='N': c=c+np.where(DV[:,0]<.02,9,0)
    return DV[c.argmin()]
def snap(p):
    c,m,_,_=tree.find_nearest(Vector(p)); return np.array(c),np.array(m)
# mirror, bone by bone (the way of rm_tiger_stripes.py, the other way round)
J=json.load(open(S+'/shape.json'))['bones']; lo=np.load(S+'/low.npz',allow_pickle=True); names=list(lo['names']); LW=lo['W'].astype(float); LP=lo['v']; from mathutils.kdtree import KDTree
skn=np.unique(lo['t'][lo['part'][lo['tp']]==0]); kd=KDTree(len(skn)); [kd.insert(LP[i],int(i)) for i in skn]; kd.balance()
fl=lambda v:Vector((-v[0],v[1],v[2])); TW={}
for b in J:
    if b.endswith('_l') and b[:-1]+'r' in J and not b.startswith('ear') and b in names:
        l,r=J[b],J[b[:-1]+'r']; a,c=fl(np.subtract(l['t'],l['h'])),Vector(np.subtract(r['t'],r['h'])); TW[b]=(np.array(fl(l['h'])),np.array(a.rotation_difference(c).to_matrix())*(c.length/a.length),np.array(r['h']))
def mirror(p):
    near=kd.find_n(Vector(p),6); w=np.zeros(len(names))
    for _,i,r in near: w+=LW[i]/(r+.01)
    w/=w.sum(); plain=np.array([-p[0],p[1],p[2]]); m=np.zeros(3)
    for i,k in enumerate(names):
        if w[i]>1e-4: m+=w[i]*((lambda h,R,o:R@(plain-h)+o)(*TW[k]) if k in TW else plain)
    return plain+(m-plain)*ease((abs(p[0])-.03)/.21)
def curve(pts,mir=False):
    C=[]
    for k,u,v,h in pts:
        p=hit(k,u,v); h=h*M.SCALE[k]
        if mir and k=='N': g=tree.ray_cast(Vector((-.02,p[1],p[2])),Vector((-1.,0,0)))[0]; p=np.array(g)
        elif mir and k in 'RW':                                                       # the front of its other foreleg: as far across it, at its twin's height
            a=mirror(p)[2]; x=-.255-(p[0]-.205)*(.235/.275); g=tree.ray_cast(Vector((x,-3.,a)),Vector((0,1.,0)))[0]; p=np.array(g) if g is not None else mirror(p)
        elif mir and k!='S': p=mirror(p)
        C.append([*p,h])
    return np.array(C)
def lay(C,per=14,joined=False):
    # even places along it, back on the skin, the widths carried
    P=Q.spline(C,per); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P[:,:3],axis=0),axis=1))]; m=max(12,int(L[-1]/.006)); s=np.linspace(0,L[-1],m); P=np.stack([np.interp(s,L,P[:,i]) for i in range(4)],1)
    if joined:                                                                         # placed from two views: the join evened out, its course and its width
        for _ in range(26): R=P.copy(); R[1:-1]=(P[:-2]+2*P[1:-1]+P[2:])/4; P=R
    for _ in range(3):
        for i in range(m): P[i,:3]=snap(P[i,:3])[0]
        R=P.copy(); R[1:-1,:3]=(P[:-2,:3]+2*P[1:-1,:3]+P[2:,:3])/4; P=R
    nn=np.zeros((m,3))
    for i in range(m): P[i,:3],nn[i]=snap(P[i,:3])
    return P[:,:3],np.clip(P[:,3],0,None),nn
dark=np.zeros(len(q),np.float32); MI=X['side']<0; qq=np.where(MI[:,None],X['twin'],q); nq=np.where(MI[:,None],n*np.array([-1,1,1],np.float32),n)
def aa(r,s,soft=1.0): return np.clip(.5-r/(2*soft*np.maximum(s,.0006)),0,1)
def ink(mask,C,soft=1.0,q=q,n=n,joined=False):
    P,W,nn=lay(C,joined=joined); m=W.max()+.012; b=((q>P.min(0)-m)&(q<P.max(0)+m)).all(1); i=np.flatnonzero(b)
    if not len(i): return
    r,k=Q.dist_stroke(q[i],P.astype(np.float32),W.astype(np.float32)); ok=(n[i]*nn[k]).sum(1)>-.05; np.maximum.at(mask,i[ok],aa(r[ok],sz[i[ok]],soft))
for left,sp in M.SPINE:
    a=curve(left); mid=curve(sp); ink(dark,np.concatenate([a,mid,a[::-1]*[-1,1,1,1]]),1.0,qq,nq)
LEG=MI&(q[:,1]<-.50)&(q[:,1]>-1.3)
for j,s in enumerate(M.SIDE):
    two=len({k[0] for k in s})>1
    if j<M.FORELEG or s[0][0]=='N':
        t=np.zeros(len(q),np.float32); ink(t,curve(s),joined=two); dark=np.maximum(dark,t*~MI)
        if s[0][0]=='N': t=np.zeros(len(q),np.float32); ink(t,curve(s,True)); dark=np.maximum(dark,t*MI)
    else: ink(dark,curve(s),1.0,qq,nq,two)
for s in M.RIGHT: t=np.zeros(len(q),np.float32); ink(t,curve(s),joined=len({k[0] for k in s})>1); dark=np.maximum(dark,t*LEG)
for s in M.FACE: ink(dark,curve(s))
log('stripes')
# ---- the tail's rings
tb=[J[k] for k in sorted(k for k in J if k.startswith('tail'))]; ax=np.array([b['h'] for b in tb]+[tb[-1]['t']]); AX=Q.spline(ax,20); AL=np.r_[0,np.cumsum(np.linalg.norm(np.diff(AX,axis=0),axis=1))]
on=(q[:,1]>1.12)&(q[:,2]>.9); i=np.flatnonzero(on); best=np.full(len(i),9.,np.float32); sl=np.zeros(len(i),np.float32)
for k in range(len(AX)-1):
    a,e=AX[k],AX[k+1]-AX[k]; t=((q[i]-a)@e)/(e@e); t=np.clip(t,0 if k else -9,1 if k<len(AX)-2 else 9); r=np.linalg.norm(q[i]-a-t[:,None]*e,axis=1); m=r<best; best[m]=r[m]; sl[m]=AL[k]+t[m]*np.linalg.norm(e)
at=lambda y:float(np.interp(y,AX[:,1],AL)); ph=np.arctan2(q[i,0]-np.interp(q[i,1],AX[:,1],AX[:,0]),q[i,2]-np.interp(q[i,1],AX[:,1],AX[:,2]))
for j,(y,h) in enumerate(M.TAIL):
    r=np.abs(sl-at(y)-.012*np.cos(ph))-h*(1+.10*np.cos(ph)); np.maximum.at(dark,i,aa(r,sz[i]))
r=at(M.TIP)+.012*np.cos(ph)-sl; np.maximum.at(dark,i,aa(r,sz[i])); log('tail')
# ---- cream over orange
head=X['head']; f=M.F; face_xy=np.stack([(q[:,0]+.425)/.0005,(1.85-q[:,2])/.0005],1)
edge=np.where(head>.5,.0035,.006); own=gate(q[:,1],-.52,-.60); lvl=(X['cream_t']*(1-own)+X['cream_b']*own)*(1-head)+X['cream_f']*head
w_=gate(np.abs(q[:,2]-.755),.085,.045)*gate(q[:,1],-.78,-.84)*gate(q[:,1],-1.10,-1.05)*(q[:,0]<-.2); lvl=lvl*(1-w_)+w_*gate(q[:,0],-.302,-.242)      # a nick in the right foreleg's line
# how fast the level changes across the skin sets the edge's softness: a fixed width in metres
upper=gate(q[:,2],1.335,1.35)*gate(q[:,1],-1.38,-1.42)*(np.abs(face_xy[:,0]-850)<640)*(X['ear']<.5)      # over the cheeks only the brows are light, and they are drawn
lvl=lvl*(1-upper)
import sculpt_locks as LK
ear_=X['ear']; isl=gate(X['lock'],.0290,.0245)*gate(q[:,2],.80,.84)
side_=np.where(q[:,0]>0,gate(q[:,1],-1.30,-1.27),gate(q[:,1],-1.40,-1.37)); nape=side_*gate(q[:,2],1.17,1.20)*gate(np.abs(q[:,0]),.10,.14)*(ear_<.5); lvl=lvl*(1-nape*(1-isl))
cream=np.maximum(gate(lvl,.44+.02*head,.56-.02*head),isl)
ear=X['ear']; ce=gate(X['cream_s'],.44,.56); de=gate(X['dark_s'],.44,.56)*gate(q[:,2],1.515,1.54); cream=np.maximum(cream*(1-ear)+ce*ear*(1-de),isl)
dark=np.maximum(dark,de*gate(ear,.35,.6))*(1-isl)
O,Cc,Dk=X['col_o'],X['col_c'],X['col_d']; Cc=Cc*(1-ear[:,None])+X['col_e']*ear[:,None]; rgb=O*(1-cream[:,None])+Cc*cream[:,None]
rough=X['rough'].copy()
over=lambda m,c:rgb.__setitem__(slice(None),rgb*(1-m[:,None])+np.asarray(c,np.float32)*m[:,None])
# ---- the brows and the light rims under the eyes
F2=lambda c:Q.spline(np.array(c,float),10,True)
def poly(c,region,xy=None,steep=None):
    xy=face_xy if xy is None else xy; steep=-n[:,1] if steep is None else steep
    i=np.flatnonzero(region); r=np.full(len(q),1e3,np.float32); C=F2(c); lo_,hi_=C.min(0)-60,C.max(0)+60; b=((xy[i]>lo_)&(xy[i]<hi_)).all(1); i=i[b]; r[i]=Q.dist_poly(xy[i].astype(float),C)/np.maximum(steep[i],.35); return r
front=(q[:,1]<-1.30)&(n[:,1]<.15)&(q[:,2]>1.1)
frontb=(q[:,1]<-1.30)&(n[:,1]<.6)&(q[:,2]>1.1)
for c in M.BROW: over(aa(poly(c,frontb)*.0005,sz,1.3)*(X['ear']<.5),(.955,.765,.535))
over(dark,Dk)
for at_,g,sd in M.EYES:
    c,g=np.array(at_),np.array(g); g=g/np.linalg.norm(g); uh=np.cross([0,0,1.],g); uh/=np.linalg.norm(uh); vh=np.cross(g,uh); d=q-c; reg=front&(np.linalg.norm(d,axis=1)<.13)&((n@g)>-.1); st=n@g
    img=np.stack([d@uh,-(d@vh)],1)/.0005; xy=img*[sd,1]                                    # img: as the viewer sees it; xy: outward from the nose
    P=lambda c_:poly(c_,reg,xy,st)*.0005
    over(aa(P(M.RIM),sz,1.6),(1.0,.93,.80)); l=P(M.LINER); h=P(M.HOLE); over(aa(l,sz,1.1),(.075,.04,.025))
    cx,cy,rx,ry=M.IRIS; rr=np.sqrt(((xy[:,0]-cx)/rx)**2+((xy[:,1]-cy)/ry)**2); up=gate(xy[:,1],cy-.1*ry,cy-1.0*ry)
    ir=np.array([.955,.56,.07])*(1-.30*gate(rr,.62,1.05))[:,None]*(1-.42*up)[:,None]+np.array([.10,.09,.0])*(gate(xy[:,1],cy+.15*ry,cy+.8*ry)*gate(rr,1.0,.7))[:,None]
    m=aa(h,sz,1.1); rgb[:]=rgb*(1-m[:,None])+ir.astype(np.float32)*m[:,None]
    px,py,prx,pry=M.PUPIL; pr=(np.sqrt(((xy[:,0]-px)/prx)**2+((xy[:,1]-py)/pry)**2)-1)*min(prx,pry)*.0005; over(aa(pr,sz,1.1)*m,(.06,.03,.015))
    pu=px*sd
    for (hx,hy,hr),k,cc in((M.LIGHT,1.,(1,.98,.95)),(M.GLINT,.7,(1,.9,.72))): over(k*aa((np.linalg.norm(img-[pu+hx,py+hy+6],axis=1)-hr)*.0005,sz,1.1)*reg,cc)
    rough=rough*(1-aa(l,sz))+.38*aa(l,sz)
# ---- nose, nostrils, the line down to the mouth and the lips
nr=front&(q[:,1]<-1.62); m=aa(poly(M.NOSE,nr)*.0005,sz,1.3); t=gate(face_xy[:,1],1070,1240); nc=np.array([.735,.335,.165])*(1-t)[:,None]+np.array([.655,.265,.10])*t[:,None]; rgb[:]=rgb*(1-m[:,None])+nc.astype(np.float32)*m[:,None]; rough=rough*(1-m)+.62*m
for c in M.NOSTRIL: over(aa(poly(c,nr)*.0005,sz,2.0),(.22,.075,.035))
line=np.zeros(len(q),np.float32); L=np.load(S+'/work/lips.npy')
def even(P,step=.004):
    s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; return np.stack([np.interp(np.linspace(0,s[-1],int(s[-1]/step)),s,P[:,i]) for i in range(P.shape[1])],1)
near_=lambda c:int(np.linalg.norm(L-np.array(c),axis=1).argmin()); mid=L[near_(M.SMILE[1][0]):near_(M.SMILE[0][-1])+1][::-1]       # the cut itself between the two ends of the smile
P=even(np.concatenate([M.SMILE[0][:-1],mid[2:-2],M.SMILE[1][1:]]))
for _ in range(5):
    for _ in range(6): P[1:-1]=(P[:-2]+2*P[1:-1]+P[2:])/4
    P=np.array([snap(x)[0] for x in P])
off=np.array([np.linalg.norm(L-x,axis=1).min() for x in P]); sP=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; e_=np.minimum(sP,sP[-1]-sP); log('smile %.3f m, from the cut: middle %.4f, ends %.4f %.4f'%(sP[-1],off[len(off)//4:-len(off)//4].max(),off[0],off[-1]))
foot=int(np.abs(P[:,0]-curve(M.PHILTRUM)[-1,0]).argmin()); w=.0052*(.62+.38*np.clip(e_/.05,0,1))+.0024*np.exp(-((sP-sP[foot])/.012)**2)
i=np.flatnonzero(((q>P.min(0)-.02)&(q<P.max(0)+.02)).all(1)); r,k=Q.dist_stroke(q[i],P.astype(np.float32),w.astype(np.float32)); line[i]=np.maximum(line[i],aa(r,sz[i],1.3))
c_=curve(M.PHILTRUM); ink(line,np.concatenate([c_,[[*P[foot],.0062]]])); over(line,(.09,.03,.02)); log('face')
# ---- pads
pad=gate(X['pad'],.40,.58); over(pad*gate(n[:,2],-.35,-.6),(.44,.40,.40))
# ---- a breath of shade in the folds, warm
ao=np.clip(X['ao'],.25,1); k=1-.62*(1-ao)**1.15; tint=np.stack([k**.75,k**1.05,k**1.2],1); eyem=np.max([(np.linalg.norm(q-np.array(E[0]),axis=1)<.05) for E in M.EYES],0); tint=np.where(eyem[:,None],1,tint); rgb[:]=np.clip(rgb*tint,0,1); log('shade')
def img(a,done=None): return a
out=np.zeros((N,N,4),np.float32); done=np.zeros((N,N),bool); out[row,col,:3]=rgb; out[row,col,3]=1-rough; done[row,col]=True; out=Q.pad(out,done,24)
OLD=__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'textures/before_1226_'
def load(p,data=False):
    im=bpy.data.images.load(p); im.alpha_mode='CHANNEL_PACKED'; im.colorspace_settings.name='Non-Color' if data else 'sRGB'; a=np.empty(len(im.pixels),np.float32); im.pixels.foreach_get(a); return a.reshape(im.size[1],im.size[0],-1)
old=load(OLD+'RM_A_Tiger_Albedo.png'); u0=int(N*.9525); print('old',old.shape); out[:,u0:]=old[:,u0:]
e=~done&(out[...,:3].sum(2)==0); out[e]=[.85,.455,.05,.06]
def save(a,p,data=False):
    im=bpy.data.images.new('o',N,N,alpha=True); im.alpha_mode='CHANNEL_PACKED'; im.colorspace_settings.name='Non-Color' if data else 'sRGB'; im.pixels.foreach_set(a.ravel()); im.filepath_raw=p; im.file_format='PNG'; im.save()
os.makedirs(OUT,exist_ok=True); save(out,OUT+'/RM_A_Tiger_Albedo.png'); log('albedo saved')
# ---- normals: the sculpt's own seen from the game's mesh (MikkTSpace, as the game reads it)
if '--normal' in sys.argv or not os.path.exists(OUT+'/RM_A_Tiger_Normal.png'):
    n0,t_=X['n0'].astype(float),X['t0'].astype(float); b_=np.cross(n0,t_)*X['sg'][:,None]; A_=np.stack([t_,b_,n0],2); v=np.linalg.solve(A_,n.astype(float)[...,None])[...,0]; v/=np.linalg.norm(v,axis=1,keepdims=True); v[:,2]=np.maximum(v[:,2],.05); print('normal tilt median/99% deg',np.degrees(np.arccos(np.quantile(v[:,2],[.5,.01]))))
    oldn=load(OLD+'RM_A_Tiger_Normal.png',True); o=np.zeros((N,N,4),np.float32); o[...,:3]=[.5,.5,1]; o[...,3]=1; o[row,col,:3]=v*.5+.5; o=Q.pad(o,done,24); k=N//oldn.shape[0]; on=np.repeat(np.repeat(oldn,k,0),k,1) if k>=1 else oldn; o[:,u0:]=on[:,u0:]; o[...,3]=1; print('old normal',oldn.shape,oldn[...,3].min()); save(o,OUT+'/RM_A_Tiger_Normal.png',True); log('normal saved')
