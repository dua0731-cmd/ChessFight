"""The light meshes of the head and the torso. head3.npz, high2.npz -> low1.npz"""
import sys,time; sys.path[:0]=['/tmp/w3']
import numpy as np, qem, body1
from bodyset import st
from face_lines import eye, OPEN
t0=time.time(); say=lambda *a: print(round(time.time()-t0,1),*a,flush=True)
def inside_of(F,loop,P,near):
    """The triangles on the inner side of a closed string of points (near: a point that lies inside)."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components as CC
    wall=set(zip(loop.tolist(),np.roll(loop,-1).tolist())); wall|={(b,a) for a,b in wall}; c=P[F].mean(1); m=np.nonzero(np.linalg.norm(c-near,axis=1)<.16)[0]; E=np.sort(np.stack([F[m][:,[0,1]],F[m][:,[1,2]],F[m][:,[2,0]]],1).reshape(-1,2),1); keep=np.array([(a,b) not in wall for a,b in E.tolist()]); key=E[:,0].astype(np.int64)*(1<<32)+E[:,1]; tri=np.repeat(np.arange(len(m)),3); key,tri=key[keep],tri[keep]; o=np.argsort(key,kind='stable'); s=key[o][1:]==key[o][:-1]; i,j=tri[o[1:][s]],tri[o[:-1][s]]; _,l=CC(coo_matrix((np.ones(len(i)),(i,j)),(len(m),len(m))),False); k=l[np.argmin(np.linalg.norm(c[m]-near,axis=1))]; g=np.zeros(len(F),bool); g[m[l==k]]=True; return g
def head(target):
    d=np.load('/tmp/b/head3.npz'); P,F,own=d['P'],d['F'],d['own']; cut=np.zeros(len(F),bool)
    for sg,k in ((1,'eyeL'),(-1,'eyeR')): e,n,_=eye(sg); g=inside_of(F,d[k],P,e+n*.025); say('eye',sg,'taken out',g.sum()); cut|=g
    F=F[~cut]; way=d['mouth']; x,y,z=P.T
    # how much an error counts: most in the face, least where nothing is seen
    r=np.linalg.norm((P-[0,-.90,.56])*[1.,1.,1.],axis=1); w=1+5*(1-st(.22,.42,r)); m=np.min([np.linalg.norm(P-eye(s)[0],axis=1) for s in (1,-1)],0); w+=5*(1-st(.10,.17,m)); w=np.where(own<.95,.03,w); nos=np.min([np.linalg.norm(P-np.array([q*.072,-.955,.600]),axis=1) for q in (1,-1)],0); w+=22*(1-st(.030,.055,nos)); lines=np.stack([way[:-1],way[1:]],1); fixed=[way[0],way[-1],way[len(way)//2]]
    V,G,old,le=qem.reduce(P,F,target,w,lines,fixed,line_w=1.); say('head',len(G),'triangles',len(V),'points, line edges',len(le)); return V,G,old,le,way
def torso(target):
    d=np.load('/tmp/b/high2.npz'); P,F,lab=d['Pt'],d['Ft'],d['labt']; x,y,z=P.T; w=np.ones(len(P)); w=np.where(lab==5,.02,w); feet=st(-.60,-.75,z); w=w+1.5*feet; w=np.where((z<-.985)&(lab==3),w*.5,w)
    V,G,old,le=qem.reduce(P,F,target,w); say('torso',len(G),'triangles'); return V,G,old
if __name__=='__main__':
    nh,nt=int(sys.argv[1]) if len(sys.argv)>1 else 8400,int(sys.argv[2]) if len(sys.argv)>2 else 14000
    from multiprocessing import Pool
    with Pool(2) as p: a=p.apply_async(head,(nh,)); b=p.apply_async(torso,(nt,)); V,G,old,le,way=a.get(); Vt,Gt,oldt=b.get()
    np.savez('/tmp/b/low1.npz',Vh=V,Fh=G,oldh=old,lineh=le,Vt=Vt,Ft=Gt,oldt=oldt,way=way); say('saved')
