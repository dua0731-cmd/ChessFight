"""Edge collapse by quadric error, with a weight at every point and with lines that stay: points on a line only move along it."""
import numpy as np, numba as nb
@nb.njit(cache=True)
def _push(H,K,n,c,a,b,va,vb):
    i=n; H[i]=c; K[i,0]=a; K[i,1]=b; K[i,2]=va; K[i,3]=vb
    while i>0:
        p=(i-1)>>1
        if H[p]<=H[i]: break
        H[p],H[i]=H[i],H[p]
        for q in range(4): K[p,q],K[i,q]=K[i,q],K[p,q]
        i=p
    return n+1
@nb.njit(cache=True)
def _pop(H,K,n):
    n-=1; H[0]=H[n]; K[0]=K[n]; i=0
    while True:
        l=2*i+1
        if l>=n: break
        if l+1<n and H[l+1]<H[l]: l+=1
        if H[i]<=H[l]: break
        H[l],H[i]=H[i],H[l]
        for q in range(4): K[l,q],K[i,q]=K[i,q],K[l,q]
        i=l
    return n
@nb.njit(cache=True)
def _err(q,x,y,z): return q[0]*x*x+2*q[1]*x*y+2*q[2]*x*z+2*q[3]*x+q[4]*y*y+2*q[5]*y*z+2*q[6]*y+q[7]*z*z+2*q[8]*z+q[9]
@nb.njit(cache=True)
def _best(V,Q,L,a,b,out,onedge):
    """The place and the cost of joining a and b; cost < 0: not allowed."""
    q=Q[a]+Q[b]; la,lb=L[a],L[b]
    if la==0 and lb==0:
        A,B,C,D,E,F=q[0],q[1],q[2],q[4],q[5],q[7]; det=A*(D*F-E*E)-B*(B*F-C*E)+C*(B*E-C*D); s=(A+D+F)/3
        if abs(det)>1e-7*s*s*s:
            r0,r1,r2=-q[3],-q[6],-q[8]; out[0]=(r0*(D*F-E*E)-B*(r1*F-r2*E)+C*(r1*E-r2*D))/det; out[1]=(A*(r1*F-r2*E)-r0*(B*F-C*E)+C*(B*r2-C*r1))/det; out[2]=(A*(D*r2-E*r1)-B*(B*r2-C*r1)+r0*(B*E-C*D))/det
            ex=V[b,0]-V[a,0]; ey=V[b,1]-V[a,1]; ez=V[b,2]-V[a,2]; l2=ex*ex+ey*ey+ez*ez; mx=(V[a,0]+V[b,0])/2-out[0]; my=(V[a,1]+V[b,1])/2-out[1]; mz=(V[a,2]+V[b,2])/2-out[2]
            if mx*mx+my*my+mz*mz<2.0*l2: return max(_err(q,out[0],out[1],out[2]),0.)
        best=1e300
        for t in (0.,.5,1.):
            x,y,z=V[a,0]+(V[b,0]-V[a,0])*t,V[a,1]+(V[b,1]-V[a,1])*t,V[a,2]+(V[b,2]-V[a,2])*t; e=_err(q,x,y,z)
            if e<best: best=e; out[0]=x; out[1]=y; out[2]=z
        return max(best,0.)
    if la>0 and lb>0 and not onedge: return -1.
    if la==2 and lb==2: return -1.
    ea,eb=_err(q,V[a,0],V[a,1],V[a,2]),_err(q,V[b,0],V[b,1],V[b,2])
    ta=(la>0 and lb==0) or la==2 or (la==1 and lb==1 and ea<=eb)
    if lb==2: ta=False
    k=a if ta else b; out[0]=V[k,0]; out[1]=V[k,1]; out[2]=V[k,2]; return max(ea if ta else eb,0.)
@nb.njit(cache=True)
def _run(V,F,Q,L,LE,target,flip,maxlen,org):
    """L: 0 free, 1 on a line, 2 fixed. LE: at every corner c the edge corner->next is a line edge."""
    n=len(V); m=len(F); head=np.full(n,-1,np.int64); nxt=np.full(3*m,-1,np.int64); alive=np.ones(m,np.bool_); ver=np.zeros(n,np.int32); gone=np.zeros(n,np.bool_)
    for t in range(m):
        for i in range(3): c=3*t+i; v=F[t,i]; nxt[c]=head[v]; head[v]=c
    cap=max(3*m*4,1000); H=np.empty(cap,np.float64); K=np.empty((cap,4),np.int32); nh=0; out=np.empty(3); mark=np.zeros(n,np.int64); stamp=0
    for t in range(m):
        for i in range(3):
            a,b=F[t,i],F[t,(i+1)%3]
            if a<b or True:
                # (each inner edge comes twice, once from either side: the smaller number first only)
                if a<b:
                    c=_best(V,Q,L,a,b,out,LE[t,i])
                    if c>=0: nh=_push(H,K,nh,c,a,b,0,0)
                else:
                    # an open edge seen from one side only
                    twin=False; c2=head[b]
                    while c2>=0:
                        t2=c2//3
                        if alive[t2] and F[t2,(c2%3+1)%3]==a: twin=True; break
                        c2=nxt[c2]
                    if not twin:
                        c=_best(V,Q,L,a,b,out,LE[t,i])
                        if c>=0: nh=_push(H,K,nh,c,a,b,0,0)
    left=m; nb1=np.empty(4096,np.int64)
    while left>target and nh>0:
        cost=H[0]; a,b,va,vb=K[0,0],K[0,1],K[0,2],K[0,3]; nh=_pop(H,K,nh)
        if gone[a] or gone[b] or ver[a]!=va or ver[b]!=vb: continue
        # is it a line's edge?; the triangles on it
        onedge=False; shared=0; c=head[a]
        while c>=0:
            t=c//3; i=c%3
            if alive[t]:
                if F[t,(i+1)%3]==b: shared+=1; onedge|=LE[t,i]
                elif F[t,(i+2)%3]==b: shared+=1; onedge|=LE[t,(i+2)%3]
            c=nxt[c]
        if shared==0 or shared>2: continue
        cost=_best(V,Q,L,a,b,out,onedge)
        if cost<0: continue
        # points next to both: only those of the shared triangles
        stamp+=1; c=head[a]
        while c>=0:
            t=c//3; i=c%3
            if alive[t]: mark[F[t,(i+1)%3]]=stamp; mark[F[t,(i+2)%3]]=stamp
            c=nxt[c]
        both=0; stamp+=1; c=head[b]
        while c>=0:
            t=c//3; i=c%3
            if alive[t]:
                for j in (1,2):
                    v=F[t,(i+j)%3]
                    if mark[v]==stamp-1: both+=1; mark[v]=stamp
            c=nxt[c]
        if both!=shared: continue
        ok=True
        for e in (a,b):
            o=b if e==a else a; c=head[e]
            while c>=0 and ok:
                t=c//3; i=c%3
                if alive[t]:
                    p,q=F[t,(i+1)%3],F[t,(i+2)%3]
                    if p!=o and q!=o:
                        ux,uy,uz=V[p,0]-V[e,0],V[p,1]-V[e,1],V[p,2]-V[e,2]; wx,wy,wz=V[q,0]-V[e,0],V[q,1]-V[e,1],V[q,2]-V[e,2]; n0,n1,n2=uy*wz-uz*wy,uz*wx-ux*wz,ux*wy-uy*wx
                        ax,ay,az=V[p,0]-out[0],V[p,1]-out[1],V[p,2]-out[2]; bx,by,bz=V[q,0]-out[0],V[q,1]-out[1],V[q,2]-out[2]; m0,m1,m2=ay*bz-az*by,az*bx-ax*bz,ax*by-ay*bx
                        ln,lm=(n0*n0+n1*n1+n2*n2)**.5,(m0*m0+m1*m1+m2*m2)**.5; dx,dy,dz=V[q,0]-V[p,0],V[q,1]-V[p,1],V[q,2]-V[p,2]; e1,e2,e3=dx*dx+dy*dy+dz*dz,ax*ax+ay*ay+az*az,bx*bx+by*by+bz*bz; big=max(e1,e2,e3)
                        if ln>1e-14 and n0*m0+n1*m1+n2*m2<flip*ln*lm: ok=False
                        if lm<.045*big: # needle
                            od=max(e1,ux*ux+uy*uy+uz*uz,wx*wx+wy*wy+wz*wz)
                            if lm/big<ln/od: ok=False
                        if big>maxlen*maxlen: ok=False
                c=nxt[c]
        if not ok: continue
        # a stays, b goes
        if L[b]>L[a]: L[a]=L[b]; org[a]=org[b]
        elif L[a]==1 and L[b]==1 and out[0]==V[b,0] and out[1]==V[b,1] and out[2]==V[b,2]: org[a]=org[b]
        V[a,0]=out[0]; V[a,1]=out[1]; V[a,2]=out[2]; Q[a]+=Q[b]; gone[b]=True; ver[a]+=1
        # the line marks of the dying triangles go over to their neighbours
        c=head[b]; last=-1
        while c>=0:
            t=c//3; i=c%3; nx=nxt[c]
            if alive[t]:
                hit=F[t,(i+1)%3]==a or F[t,(i+2)%3]==a
                if hit:
                    alive[t]=False; left-=1
                    # third point r; its edge to b (dies) and to a (stays as one): marks join
                    r=F[t,(i+2)%3] if F[t,(i+1)%3]==a else F[t,(i+1)%3]; mk=False
                    for j in range(3):
                        x,y=F[t,j],F[t,(j+1)%3]
                        if (x==r or y==r) and LE[t,j]: mk=True
                    if mk:
                        c2=head[r]
                        while c2>=0:
                            t2=c2//3; i2=c2%3
                            if alive[t2]:
                                y=F[t2,(i2+1)%3]
                                if y==a or y==b: LE[t2,i2]=True
                                y=F[t2,(i2+2)%3]
                                if y==a or y==b: LE[t2,(i2+2)%3]=True
                            c2=nxt[c2]
                else:
                    F[t,i]=a; nxt[c]=head[a]; head[a]=c
            c=nx
        # a's list without the dead
        c=head[a]; prev=-1
        while c>=0:
            nx=nxt[c]
            if not alive[c//3]:
                if prev<0: head[a]=nx
                else: nxt[prev]=nx
            else: prev=c
            c=nx
        stamp+=1; c=head[a]
        while c>=0:
            t=c//3; i=c%3
            for j in (1,2):
                v=F[t,(i+j)%3]
                if mark[v]!=stamp:
                    mark[v]=stamp; le=LE[t,i] if j==1 else LE[t,(i+2)%3]; cc=_best(V,Q,L,a,v,out,le)
                    if cc>=0:
                        if nh>=cap-1:
                            # the heap is full of outdated entries: thrown out
                            k2=0
                            for q in range(nh):
                                x,y=K[q,0],K[q,1]
                                if not gone[x] and not gone[y] and ver[x]==K[q,2] and ver[y]==K[q,3]: H[k2]=H[q]; K[k2]=K[q]; k2+=1
                            o2=np.argsort(H[:k2]); H[:k2]=H[:k2][o2]; K[:k2]=K[:k2][o2]; nh=k2
                        nh=_push(H,K,nh,cc,a,v,ver[a],ver[v])
            c=nxt[c]
    return alive,left
def reduce(P,F,target,w=None,lines=None,fixed=None,even=2e-3,flip=.25,maxlen=9.,line_w=2.0):
    """P,F: the mesh; w: how much an error counts at every point; lines: (k,2) edges that stay, fixed: points that stay. Returns points, triangles, the old number of every point left, the line edges left."""
    P=np.asarray(P,float).copy(); F=np.asarray(F,np.int64).copy(); n=len(P); w=np.ones(n) if w is None else np.asarray(w,float); c0=P.mean(0); P-=c0
    a,b,c=P[F[:,0]],P[F[:,1]],P[F[:,2]]; N=np.cross(b-a,c-a); ar=np.linalg.norm(N,axis=1); N/=np.maximum(ar,1e-300)[:,None]; d=-(N*a).sum(1); tw=ar/6*w[F].mean(1); pl=np.stack([N[:,0]*N[:,0],N[:,0]*N[:,1],N[:,0]*N[:,2],N[:,0]*d,N[:,1]*N[:,1],N[:,1]*N[:,2],N[:,1]*d,N[:,2]*N[:,2],N[:,2]*d,d*d],1)*tw[:,None]; Q=np.zeros((n,10))
    for i in range(10): Q[:,i]=np.bincount(F.ravel(),np.repeat(pl[:,i],3),n)
    va=np.bincount(F.ravel(),np.repeat(tw,3),n)*even; o=np.ones(n)*va; Q[:,0]+=o; Q[:,4]+=o; Q[:,7]+=o; Q[:,3]-=o*P[:,0]; Q[:,6]-=o*P[:,1]; Q[:,8]-=o*P[:,2]; Q[:,9]+=o*(P**2).sum(1)
    L=np.zeros(n,np.int64); LE=np.zeros(F.shape,bool); key=lambda x,y:np.minimum(x,y).astype(np.int64)*(1<<32)+np.maximum(x,y); E=np.stack([key(F[:,i],F[:,(i+1)%3]) for i in range(3)],1); extra=[]
    u,cn=np.unique(E.ravel(),return_counts=True); opens=u[cn==1]; lk=opens if lines is None or not len(lines) else np.concatenate([opens,key(lines[:,0],lines[:,1])]); LE=np.isin(E,lk); t,i=np.nonzero(LE); x,y=F[t,i],F[t,(i+1)%3]; L[x]=1; L[y]=1
    e=P[y]-P[x]; m=np.cross(e,N[t]); ln=np.linalg.norm(m,axis=1); m/=np.maximum(ln,1e-300)[:,None]; dd=-(m*P[x]).sum(1); ww=(e**2).sum(1)*line_w*(w[x]+w[y])/2; pq=np.stack([m[:,0]*m[:,0],m[:,0]*m[:,1],m[:,0]*m[:,2],m[:,0]*dd,m[:,1]*m[:,1],m[:,1]*m[:,2],m[:,1]*dd,m[:,2]*m[:,2],m[:,2]*dd,dd*dd],1)*ww[:,None]
    for i in range(10): Q[:,i]+=np.bincount(x,pq[:,i],n)+np.bincount(y,pq[:,i],n)
    if fixed is not None and len(fixed): L[np.asarray(fixed)]=2
    org=np.arange(n); alive,left=_run(P,F,Q,L,LE,target,flip,maxlen,org); G=F[alive]; ge=LE[alive]; u,inv=np.unique(G,return_inverse=True); G2=inv.reshape(-1,3); t,i=np.nonzero(ge); le=np.stack([G2[t,i],G2[t,(i+1)%3]],1); return P[u]+c0,G2,org[u],np.unique(np.sort(le,1),axis=0) if len(le) else le
if __name__=='__main__':
    import time
    # a ball with a line round it
    import sys; sys.path[:0]=['/tmp/w3']; import rest
    v,f=rest.ball(1.,120,80); u,i=np.unique(v.round(9),axis=0,return_inverse=True); f=i.ravel()[f]; f=f[(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,0]!=f[:,2])]; e=np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); on=np.abs(u[e][:,:,1]).max(1)<1e-6; t=time.time(); p,g,old,le=reduce(u,f,1500,lines=e[on]); print(len(u),len(f),'->',len(p),len(g),'line',len(le),np.abs(p[le.ravel()][:,1]).max(),'radius',np.linalg.norm(p,axis=1).min().round(4),np.linalg.norm(p,axis=1).max().round(4),round(time.time()-t,1))
