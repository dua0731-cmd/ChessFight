"""high2.npz -> head3.npz: the head with the eyes' openings and the mouth's line put into it as edges.
eye: a circle round the painted eye, over it the crease under the brow. mouth: the way along the bottom of the groove between the beaks, corner to corner."""
import sys,time; sys.path[:0]=['/tmp/w3']
import numpy as np, mend
from mend import around, along
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components as CC, dijkstra
unit=lambda x:x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1e-12)
EYE=np.array([.1828,-.751,.665]); LOOK=unit(np.array([.674,-.735,.073])); OPEN=.0985       # the left one; the right one mirrored
BALL=.154; DEEP=.125                                                                     # the eyeball's size, how far its middle lies behind the opening
def eye(sg): m=np.array([sg,1,1.]); return EYE*m,LOOK*m,EYE*m-LOOK*m*DEEP
def normals(P,F): n=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); return n,unit(np.stack([np.bincount(F.ravel(),np.repeat(n[:,i],3),len(P)) for i in range(3)],1))
def loop_of(F,keep):
    """The border of a set of triangles as closed strings of points."""
    import body1; return body1.loops(F[keep])
def main():
    t0=time.time(); d=np.load('/tmp/b/high2.npz'); P,F,C=d['Ph'],d['Fh'],d['Ch']; ex=[d['och'].astype(float),d['owh'].astype(float),d['ownh'].astype(float)]; lines={}
    inside=np.zeros(0)
    tag=np.zeros(len(F),int)
    for sg in (1,-1):
        e,n,k=eye(sg); q=P-e; h=q@n; r=np.linalg.norm(q-h[:,None]*n,axis=1); fn,_=normals(P,F); face=unit(fn)@n; r_=r-OPEN; mask=(np.abs(r_)<.03)&(np.abs(h)<.045)&(P[:,1]<-.6); P,F,C,phi,ex=along(P,F,C,r_,mask,ex)
        q=P-e; h=q@n; r=np.linalg.norm(q-h[:,None]*n,axis=1); fn,_=normals(P,F); face=unit(fn)@n; c=P[F].mean(1); rc=np.linalg.norm((c-e)-((c-e)@n)[:,None]*n,axis=1); hc=(c-e)@n; A=(rc<OPEN)&(np.abs(hc)<.06)&(face>.28); tr=np.nonzero(A)[0]
        # connected over edges
        E=np.sort(np.stack([F[tr][:,[0,1]],F[tr][:,[1,2]],F[tr][:,[2,0]]],1).reshape(-1,2),1); key=E[:,0].astype(np.int64)*(1<<32)+E[:,1]; o=np.argsort(key); s=key[o][1:]==key[o][:-1]; i,j=o[1:][s]//3,o[:-1][s]//3; _,l=CC(coo_matrix((np.ones(len(i)),(i,j)),(len(tr),len(tr))),False); st=np.argmin(np.linalg.norm(c[tr]-(e+n*.02),axis=1)); g=np.zeros(len(F),bool); g[tr[l==l[st]]]=True
        # lone triangles left out inside, and thin tongues: filled and cut
        for _ in range(12):
            V=np.zeros(len(P)); cnt=np.bincount(F.ravel(),np.repeat(g.astype(float),3),len(P))/np.bincount(F.ravel(),minlength=len(P)); f=cnt[F].mean(1); near=(rc<OPEN)&(np.abs(hc)<.06); g=np.where(near&~g&(f>.62),True,np.where(g&(f<.38),False,g))
        L=loop_of(F,g); print('eye',sg,'triangles',g.sum(),'borders',[len(x) for x in L][:4],round(time.time()-t0,1)); L=L[0]; tag=np.r_[tag,np.zeros(len(F)-len(tag),int)] if len(tag)<len(F) else tag; lines[sg]=L
        # the crease part of the border made even
        Q=P[L].copy(); on=np.abs(np.linalg.norm((Q-e)-((Q-e)@n)[:,None]*n,axis=1)-OPEN)<1e-4; R=Q.copy()
        for _ in range(6): R=np.where(on[:,None],R,(R+(np.roll(R,1,0)+np.roll(R,-1,0))/2)/2)
        P[L]=R; print('   on the circle',on.sum(),'in the crease',(~on).sum(),'heights there',((R[~on]-e)@n).min().round(3),((R[~on]-e)@n).max().round(3)); 
    # the mouth: the least way along the groove
    fn,N=normals(P,F); m=(P[:,1]<-.76)&(P[:,2]>.33)&(P[:,2]<.57)&(np.abs(P[:,0])<.235); E=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); E=np.unique(np.sort(E,1),axis=0); E=E[m[E].all(1)]; a,b=E.T; dv=P[b]-P[a]; ln=np.linalg.norm(dv,axis=1)
    A,deg=around(F,len(P)); mean=(A@P)/deg[:,None]; near=np.unique(E); hol=((mean-P)*N).sum(1)      # + in a hollow
    for _ in range(1): hol=(hol+(A@hol)/deg)/2
    print('hollow',np.percentile(hol[near],[5,50,95,99.5]).round(5)); k=np.clip((hol[a]+hol[b])/2,0,.004)/.0015; cost=ln/(.03+k**2); G=coo_matrix((np.r_[cost,cost],(np.r_[a,b],np.r_[b,a])),(len(P),len(P))).tocsr()
    pick=lambda q,rad: (lambda i:i[np.argmax(hol[i]-.02*np.linalg.norm(P[i]-q,axis=1))])(near[np.linalg.norm(P[near]-q,axis=1)<rad]); pts=[pick(np.array(q),.014) for q in ((.2005,-.796,.5185),(.11,-.885,.460),(.04,-1.028,.407),(0,-1.040,.378),(-.04,-1.028,.407),(-.11,-.885,.460),(-.2005,-.796,.5185))]; way=[]
    for s,t in zip(pts[:-1],pts[1:]):
        dist,pr=dijkstra(G,True,s,return_predecessors=True); w=[t]
        while w[-1]!=s: w.append(pr[w[-1]])
        way+=w[::-1][:-1]
    way.append(pts[-1]); way=np.array(way); print('mouth',len(way),'points, ends',P[way[0]].round(3),P[way[-1]].round(3)); R=P[way].copy()
    for _ in range(4): R[1:-1]=R[1:-1]*.5+(R[2:]+R[:-2])*.25
    P[way]=R
    # the smears of the painted eyes' outline on the skin round the openings: the feathers' cream instead
    from mend_run import fill, near, texcol
    from PIL import Image
    T=np.asarray(Image.open('/tmp/new/body/tex0.jpg').convert('RGB')); oc,ow=ex[0],ex[1]; raw=np.where((ow>.5)[:,None],oc,texcol(F,C,len(P),T,(246,205,150))); hole=np.zeros(len(F),bool)
    from low1 import inside_of
    for sg in (1,-1): e,n,k=eye(sg); hole|=inside_of(F,lines[sg],P,e+n*.025)
    skin=np.zeros(len(P),bool); skin[np.unique(F[~hole])]=True; mask=np.zeros(len(P),bool)
    for sg in (1,-1): mask|=near(P,P[lines[sg]],.0215)
    gold=(raw[:,2]<100)&(raw[:,0]>170)&(~mask); beak=near(P,P[gold&skin&(P[:,1]<-.80)&(P[:,2]<.70)],.010); mask&=skin&~beak; new=fill(raw,mask,F[~hole]); ex[0]=np.where(mask[:,None],new,oc); ex[1]=np.maximum(ow,mask.astype(float)); print('smears filled in',mask.sum())
    np.savez('/tmp/b/head3.npz',P=P,F=F,C=C,oc=ex[0],ow=ex[1],own=ex[2],eyeL=lines[1],eyeR=lines[-1],mouth=way); print('saved',len(P),len(F),round(time.time()-t0,1)); print('mouth line',[tuple(x) for x in P[way][::12].round(3)])
if __name__=='__main__': main()
