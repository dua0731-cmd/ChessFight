"""The light bird's parts: the mouth slit open, the eyeballs, lids and rings, the inside of the beak, the collar. low1.npz -> low2.npz
A part: points v, triangles f, normals nn at the corners, the sheet's places uv at the corners (None: a chart of its own is made), what it is."""
import sys; import where
import numpy as np, sheet2 as S, rest, unbend as U, body1
from face_lines import eye, BALL, OPEN, LOOK
unit=lambda x:x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1e-12)
UP=np.array([0,0,1.])
PUPIL=np.array([.186,-.7745,.6475])                       # the painted pupil's middle (left)
CORNER=np.array([.188,-.797,.514]); HINGE=np.array([0,-.785,.515])
def gaze(sg): return unit(PUPIL*[sg,1,1]-eye(sg)[2])
def smooth_normals(v,f):
    a,b,c=v[f[:,0]],v[f[:,1]],v[f[:,2]]; n=np.cross(b-a,c-a); g=np.zeros_like(v); n1=unit(n)
    for i,(p,q,r) in enumerate(((a,b,c),(b,c,a),(c,a,b))): w=np.arccos(np.clip((unit(q-p)*unit(r-p)).sum(1),-1,1))[:,None]*n1; [np.add.at(g[:,k],f[:,i],w[:,k]) for k in range(3)]
    return unit(g)[f]
def slit(v,f,way):
    """Cuts the mesh open along a string of points (its ends stay whole): the triangles on the lower side get points of their own. Returns v, f, numbers of the lower twins (by the string), and which triangles touch it from below."""
    nx=dict(zip(way[:-1],way[1:])); edge={}
    for t,(a,b,c) in enumerate(f):
        for i,(x,y) in enumerate(((a,b),(b,c),(c,a))): edge[(x,y)]=t
    seedA=[edge[(a,b)] for a,b in nx.items()]; seedB=[edge[(b,a)] for a,b in nx.items()]; cz=v[f].mean(1)[:,2]; lowA=np.mean([cz[a]-cz[b] for a,b in zip(seedA,seedB)])<0; low=set(seedA if lowA else seedB); high=set(seedB if lowA else seedA); on={(a,b) for a,b in nx.items()}|{(b,a) for a,b in nx.items()}; twin={}; v=list(map(tuple,v)); f=f.copy()
    inc={}
    for t in range(len(f)):
        for x in f[t]: inc.setdefault(x,[]).append(t)
    below=set()
    for x in way[1:-1]:
        fan=inc[x]; side={t for t in fan if t in low}; todo=list(side)
        while todo:
            t=todo.pop(); tri=F0[t]
            for y in tri:
                if y==x or (x,y) in on: continue
                for s in fan:
                    if s!=t and s not in side and y in F0[s]: side.add(s); todo.append(s)
        assert not (side&{t for t in fan if t in high}),'the sides run together'
        twin[x]=len(v); v.append(v[x]); below|=side
        for t in side: f[t]=np.where(F0[t]==x,twin[x],f[t])
    return np.array(v),f,np.array([twin.get(x,x) for x in way]),np.array(sorted(below))
def ordered(edges,a,b):
    """Edges as a string of points from a to b."""
    nb={}
    for x,y in edges: nb.setdefault(x,[]).append(y); nb.setdefault(y,[]).append(x)
    w=[a]; prev=-1
    while w[-1]!=b: n=[y for y in nb[w[-1]] if y!=prev]; prev=w[-1]; w.append(n[0])
    return np.array(w)
def grid(P,T,closed=False,out=None):
    """Points (r, c, 3), places on the sheet (r, c or c+1, 2); out: a point inside, which the triangles look away from, or a direction."""
    r,c=P.shape[:2]; F,G=[],[]
    for i in range(r-1):
        for j in range(c if closed else c-1): k=(j+1)%c; F+=[(i*c+j,i*c+k,(i+1)*c+k),(i*c+j,(i+1)*c+k,(i+1)*c+j)]; G+=[(T[i,j],T[i,j+1],T[i+1,j+1]),(T[i,j],T[i+1,j+1],T[i+1,j])]
    F,G,v=np.array(F),np.array(G),P.reshape(-1,3); n=np.cross(v[F[:,1]]-v[F[:,0]],v[F[:,2]]-v[F[:,0]]); ok=np.linalg.norm(n,axis=1)>1e-12; F,G,n=F[ok],G[ok],n[ok]; m=v[F].mean(1); s=(n*(m-out)).sum() if np.linalg.norm(out)<50 else (n@(out/np.linalg.norm(out))).sum()
    if s<0: F,G=F[:,::-1],G[:,::-1]
    return v,F,G
def eyeball(sg):
    e,n,k=eye(sg); g=gaze(sg); rt=unit(np.cross(UP,g)); up=np.cross(g,rt); A=np.array([0,5,10.5,15.5,20.5,25,31,38,46,56,68.]); m=24; a=np.arange(m+1)/m*2*np.pi      # rt: to the bird's right of the look... turned to its left below
    lf=-rt; P=np.array([[k+BALL*(np.cos(x)*g+np.sin(x)*(np.cos(t)*up+np.sin(t)*lf)) for t in a[:-1]] for x in np.radians(A)]); T=S.eye_at(A[:,None],np.degrees(a)[None]*np.ones((len(A),1)),sg<0); v,f,u=grid(P,T,True,k); return dict(name='Eye',side=sg,v=v,f=f,uv=u,nn=unit(v[f]-k),kind='eye')
# where the lids' edges lie at rest, degrees over the look, how far their shells go on from there, how far over the ball
LID=dict(up=(42.,150.,.0032),lo=(-43.,-140.,.0020))
def lid(sg,which):
    a0,a1,over=LID[which]; e,n,k=eye(sg); g=gaze(sg); ax=unit(np.cross(UP,g)); up=np.cross(g,ax); s=1 if a1>a0 else -1; L=np.radians(np.linspace(-86,86,19)); o=np.array([.6,0,1,5,17,32,47,62,77,92,abs(a1-a0)]); E=a0+s*o      # (never over 16 degrees apart, or the ball would come through the flats between two rows)
    R=BALL+np.r_[-.002,over*.7,over+.0008,over+.0005,np.full(len(o)-4,over)]; t=np.r_[0,.01,np.interp(o[2:],(1,4,11,22,38,60,84,97),(.05,.16,.32,.5,.65,.78,.9,1.))]; P=np.array([[k+r*(np.cos(l)*(np.cos(b)*g+np.sin(b)*up)+np.sin(l)*ax) for l in L] for b,r in zip(np.radians(E),R)]); T=S.at('lid',t[:,None],np.linspace(.08,.92,len(L))[None]); v,f,u=grid(P,T,False,k); return dict(name='Lid'+which,side=sg,v=v,f=f,uv=u,nn=smooth_normals(v,f),kind='lid')
def ring(sg,p,ids):
    """The dark line round the opening: from the skin's edge a little in, then down behind the ball."""
    e,n,k=eye(sg); q=p-k; flat=q-(q@n)[:,None]*n; w=unit(flat); a=p-w*.0052-n*.0022; h=a-k; ang=np.arccos(np.clip(unit(h)@n,-1,1)); b=k+(BALL-.010)*(np.cos(ang+.05)[:,None]*n+np.sin(ang+.05)[:,None]*w); a=np.where((np.linalg.norm(q,axis=1)<BALL+.001)[:,None],p-n*.004,a); P=np.stack([p,a,b]); m=len(p); T=S.at('ring',np.array([0,.45,1.])[:,None],(np.arange(m+1)/m*4%1.)[None]); v,f,u=grid(P,T,True,n*100.); return dict(name='Ring',side=sg,v=v,f=f,uv=u,nn=smooth_normals(v,f),kind='ring',skin=np.tile(ids,3),row=np.repeat([0,1,2],m))
def socket(r):
    """The socket's roof: from the ring's inner edge, which goes with the skin, to the ball's back, which does not. Folded away inside the ball at rest; a ridge that rises off its eye draws it out,
    or one would look past the eye into the empty head (from below above all)."""
    m=len(r['v'])//3; e,n,k=eye(r['side']); b=r['v'][2*m:]; q=b-k; w=unit(q-(q@n)[:,None]*n); c=k+(BALL-.012)*(np.cos(1.80)*n+np.sin(1.80)*w); v,f,u=grid(np.stack([b,c]),S.at('lid',np.array([.45,.12])[:,None],np.full(m+1,.5)[None]),True,k); f,u=f[:,::-1],u[:,::-1]      # (it is seen from the eye's side)
    look=unit(.6*n-.8*w); return dict(name='Socket',side=r['side'],v=v,f=f,uv=u,nn=np.concatenate([look,look])[f],kind='skin',skin=r['skin'][:m],row=np.repeat([0,1],m))
def ceiling(v,l):
    """A dark tent inside the head over its open underside: where the head comes up off the ball it sits on, tilted, one would look through it at the sky. v: the head's points, l: the open edge."""
    l=np.asarray(l)[::2]; m=len(l); top=v[l].mean(0)+UP*.15; p=np.concatenate([v[l],top[None]]); f=np.stack([np.arange(m),(np.arange(m)+1)%m,np.full(m,m)],1); n=np.cross(p[f[:,1]]-p[f[:,0]],p[f[:,2]]-p[f[:,0]])
    if n[:,2].sum()>0: f=f[:,::-1]
    return dict(name='Ceiling',v=p,f=f,uv=np.broadcast_to(S.at('hidden',.5,.5),(m,3,2)).copy(),nn=np.broadcast_to(-UP,(m,3,3)).astype(float).copy(),kind='skin',skin=l)
# --- the inside of the beak ---
def under(y): return np.interp(y,(-1.045,-1.035,-1.02,-1.0,-.95,-.90,-.85,-.80,-.70),(.376,.376,.386,.391,.395,.394,.387,.39,.40))      # the lower beak's own underside along its middle
def beak_inside(up_pts,lo_pts):
    """up_pts, lo_pts: the two sides of the slit (the same places), from the left corner round to the right one. A roof, a floor, a tongue."""
    from scipy.spatial import Delaunay, cKDTree
    Q=up_pts; n=len(Q); i=np.argsort(Q[:,1]); 
    def line(y):            # the mouth's height along the beak, both sides together
        o=np.argsort(Q[:,1]); yy,zz=Q[o,1],Q[o,2]; g=np.linspace(yy[0],yy[-1],60); z=np.array([np.average(zz,weights=np.exp(-((yy-t)/.006)**2)+1e-12) for t in g]); return np.interp(y,g,z)
    back=np.array([(-.172,-.768,.512),(-.140,-.742,.505),(-.095,-.722,.498),(-.045,-.712,.494),(0,-.709,.493),(.045,-.712,.494),(.095,-.722,.498),(.140,-.742,.505),(.172,-.768,.512)]); loop=np.concatenate([Q,back]); poly=loop[:,:2]; m=len(loop)
    from matplotlib.path import Path
    path=Path(poly); seg=np.roll(poly,-1,0)-poly; 
    def dist(p,lip_only=False):
        k=n-1 if lip_only else m; a=poly[:k]; d=seg[:k]; t=np.clip(((p[:,None]-a)*d).sum(2)/np.maximum((d*d).sum(1),1e-12),0,1); return np.linalg.norm(p[:,None]-(a+d*t[...,None]),axis=2).min(1)
    nrm=np.stack([seg[:,1],-seg[:,0]],1); nrm=nrm+np.roll(nrm,1,0); nrm/=np.maximum(np.linalg.norm(nrm,axis=1,keepdims=True),1e-9); s=1 if path.contains_point((poly+nrm*.004)[n//4]) else -1; inner=[]
    for off,step in ((.0055,1),(.012,1),(.022,2)):
        q=(poly+s*nrm*off)[:n:step]; ok=path.contains_points(q)&(dist(q)>off*.8); inner.append(q[ok])
    gx,gy=np.meshgrid(np.arange(-.16,.161,.032),np.arange(-1.02,-.70,.032)); g=np.c_[gx.ravel(),gy.ravel()]; g=g[path.contains_points(g)&(dist(g)>.030)]; pts=np.concatenate([poly,*inner,g]); 
    # points too near to one another left out
    keep=np.ones(len(pts),bool); tr=cKDTree(pts)
    for a,b in sorted(tr.query_pairs(.0045)): 
        if keep[a] and keep[b] and max(a,b)>=m: keep[max(a,b)]=False
    pts=pts[keep]; D=Delaunay(pts).simplices; D=D[path.contains_points(pts[D].mean(1))]; a,b,c=pts[D[:,0]],pts[D[:,1]],pts[D[:,2]]; cr=(b[:,0]-a[:,0])*(c[:,1]-a[:,1])-(b[:,1]-a[:,1])*(c[:,0]-a[:,0]); D=D[np.abs(cr)>1e-9]; cr=cr[np.abs(cr)>1e-9]; D=np.where((cr>0)[:,None],D,D[:,::-1])      # looking up
    d=dist(pts,True); y=pts[:,1]; base=line(np.clip(y,Q[:,1].min(),CORNER[1])); base=np.where(y>CORNER[1],np.interp(y,(-.797,-.709),(.514,.493)),base); shut=np.clip(1-(y+.79)/.075,0,1)*np.where(y>-.79,1,1); shut=np.where(y>-.79,np.clip((-.712-y)/.078,0,1),1.)
    # (across the beak the lip line is lower in the middle than at the sides where the beak curves: the base goes with the nearest lip)
    def deep(d,k): return np.interp(d,(0,.0055,.012,.022,.05,.09),(0,.0012,.0085,.0165,.026,.029))*k
    room=np.clip(base-under(y)-.010,.002,1); fl=base-np.minimum(deep(d,1.),room*.85)*shut; ro=base+deep(d,1.35)*shut; vf=np.c_[pts,fl]; vr=np.c_[pts,ro]; vf[:m,2]=np.r_[lo_pts[:,2],back[:,2]]; vf[:n]=lo_pts; vr[:n]=up_pts; vr[n:m]=back; vf[n:m]=back
    def paint(p,d,f,mirror):
        """gold on the lips, dark red inside, darker to the throat."""
        t=np.clip((d-.012)/.05,0,1)*.45+.55*np.clip((p[:,1]+1.0)/.27,0,1); red=S.at('mouth',np.clip(t,0.02,.98),np.clip(.5+p[:,0]*2.2,.05,.95)); gold=S.at('lip',np.clip(d/.0125,0,1),np.clip(.5+p[:,1]*0+((p[:,1]*9)%1-.5)*.8,.05,.95)); lip=(d[f]<.0126).all(1)&(p[f][:,:,1].max(1)<-.775); return np.where(lip[:,None,None],gold[f],red[f])
    out=[]; F=D; out.append(dict(name='Floor',v=vf,f=F,uv=paint(vf,d,F,0),nn=smooth_normals(vf,F),kind='mouth',lip=np.arange(n),back=np.arange(n,m),d=d)); R=D[:,::-1]; out.append(dict(name='Roof',v=vr,f=R,uv=paint(vr,d,R,0),nn=smooth_normals(vr,R),kind='mouth',lip=np.arange(n),back=np.arange(n,m),d=d))
    # the tongue lies on the floor
    ty=np.linspace(-.775,-.985,10); half=.040*np.sqrt(np.clip(1-np.clip((np.linspace(0,1,10)-.55)/.45,0,1)**2,0,1))*(1-.12*np.linspace(0,1,10)); half[-1]=.0004; fz=np.array([line(np.clip(q,-1.03,CORNER[1])) for q in ty]); fz=np.where(ty>CORNER[1],np.interp(ty,(-.797,-.709),(.514,.493)),fz)-np.minimum(.027,np.clip(fz-under(ty)-.010,.002,1)*.85); K=np.arange(13)/12*2*np.pi; P=np.zeros((10,12,3))
    for i,(q,h,z) in enumerate(zip(ty,half,fz)):
        th=.0125*min(1,h/.02)
        for j in range(12): x,w=np.cos(K[j]),np.sin(K[j]); P[i,j]=(h*x,q,z+.006+th*(w-(.45*(1-min(1,abs(x)*2.4)) if w>.3 else 0)))
    T=np.array([[S.at('tongue',.12+.8*(1-i/9),.5+.5*np.sin(k)) for k in K] for i in range(10)]); v,f,u=grid(P,T,True,P.reshape(-1,3).mean(0)); mid=np.repeat(P.mean(1),12,0); nr=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); 
    if ((v[f].mean(1)-mid[f].mean(1))*nr).sum()<0: f,u=f[:,::-1],u[:,::-1]
    out.append(dict(name='Tongue',v=v,f=f,uv=u,nn=smooth_normals(v,f),kind='tongue')); return out
def small_parts():
    d=np.load('/tmp/b/high2.npz'); out=[]
    v,f=rest.ball(rest.BALL,22,12); u,i=np.unique(v.round(9),axis=0,return_inverse=True); f=i.ravel()[f]; f=f[(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,0]!=f[:,2])]; u=u+U.PIVOT+U.MOVE; out.append(dict(name='Ball',v=u,f=f,uv=None,nn=unit(u[f]-(U.PIVOT+U.MOVE)),kind='ball'))
    P,F=d['Pc'],d['Fc']; ring=P.reshape(72,12,3)[::1]; mid=ring.mean(1); w=ring[::2][:,::1]; r,c=36,12; w=ring[::2][:,::2] if False else ring[np.arange(0,72,2)][:,np.arange(0,12,1)][:, ::1]; w=w[:, [0,1,3,4,6,7,9,10]] if False else ring[np.arange(0,72,2)]; k=np.arange(8)/8*12; a=np.floor(k).astype(int); t=(k-a)[None,:,None]; w=w[:,a]*(1-t)+w[:,(a+1)%12]*t; c0=mid[::2][:,None]; w=c0+(w-c0)/np.linalg.norm(w-c0,axis=2,keepdims=True)*rest.TUBE; T=np.zeros((37,9,2)); v,f,_=grid(np.concatenate([w,w[:1]]),T,True,mid.mean(0)); f=np.where(f>=36*8,f-36*8,f); v=v[:36*8]; cm=np.repeat(mid[::2],8,0); n=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); 
    s=((v[f].mean(1)-cm[f].mean(1))*n).sum(1); f=np.where((s<0)[:,None],f[:,::-1],f); out.append(dict(name='Collar',v=v,f=f,uv=None,nn=unit(v[f]-cm[f]),kind='gold'))
    v,f=d['Pm'],d['Fm']; out.append(dict(name='Medal',v=v,f=f,uv=None,nn=None,kind='gold')); return out
def main():
    global F0
    d=np.load('/tmp/b/low1.npz'); v,f,old,le,way=d['Vh'],d['Fh'],d['oldh'],d['lineh'],d['way']; new=np.full(old.max()+1,-1); new[old]=np.arange(len(old)); on=new[way[way<=old.max()]]; on=set(on[on>=0].tolist()); ed=[(a,b) for a,b in le.tolist() if a in on and b in on]; w=ordered(ed,new[way[0]],new[way[-1]]); F0=f.copy(); v2,f2,lower,below=slit(v,f,w); print('the slit:',len(w),'points; from below touch',len(below),'triangles')
    old2=np.r_[old,old[w[1:-1]]]; h=np.load('/tmp/b/head3.npz'); parts=[]
    head=dict(name='Head',v=v2,f=f2,uv=None,nn=smooth_normals(v2,f2),kind='skin',old=old2,upper=w,lower=lower); parts.append(head)
    tv,tf=d['Vt'],d['Ft']; parts.append(dict(name='Torso',v=tv,f=tf,uv=None,nn=smooth_normals(tv,tf),kind='skin',old=d['oldt']))
    L=[l for l in body1.loops(f2)]; print('open edges of the head',[len(l) for l in L])
    for sg in (1,-1):
        k=eye(sg)[0]; l=min(L,key=lambda l:np.linalg.norm(v2[l].mean(0)-k)); parts.append(ring(sg,v2[l],l)); parts.append(eyeball(sg)); parts+= [lid(sg,'up'),lid(sg,'lo')]
    parts+=beak_inside(v2[w],v2[lower]); parts+=small_parts(); parts+=[socket(p) for p in parts if p['name']=='Ring']; parts.append(ceiling(v2,max((l for l in L if v2[l][:,1].max()>-.2),key=len)))
    for p in parts:
        if p['nn'] is None: p['nn']=smooth_normals(p['v'],p['f'])
    print({p['name']+('' if 'side' not in p else 'LR'[p['side']<0]):len(p['f']) for p in parts},'all',sum(len(p['f']) for p in parts)); np.save('/tmp/b/low2.npy',np.array(parts,dtype=object),allow_pickle=True)
if __name__=='__main__': main()
