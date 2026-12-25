"""What a pose must not show, square on the arm's sheet from its top and its underside: a long feather breaking through the sheet (poke), a feather's hidden end, sky between pieces (hole). Square centimetres."""
import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, time, kin as KN, quick as K
from scipy import ndimage as nd
POSES=['rest','glide']+[f'beat{x:.3f}' for x in np.arange(0,1,.125)]+['fold0.15','fold0.3','fold0.45','fold0.6','fold0.8','fold1']
RES=3.5e-3
def view(o,f,z,x,c,res=RES):
    y=np.cross(z,x); q=np.stack([(o-c)@x,(o-c)@y],1); q0=q.min(0)-.05; w,h=((q.max(0)-q0+.05)/res).astype(int)+2; P=np.stack([(q[:,0]-q0[0])/res,h-1-(q[:,1]-q0[1])/res,np.exp((o-c)@z)],1)
    def r(F):
        Z,T,B=np.zeros((h,w)),np.full((h,w),-1,np.int32),np.zeros((h,w,2),np.float32); K.raster(P,F,w,h,Z,T,B,False); return T,Z
    return r
def one(name,w,N=KN.NUM,full=False):
    v,f,u,n,part,page,tex=w; fr=KN.frames(KN.named(name),N=N); o=KN.points(fr,v,part,page) if hasattr(KN,'points') else KN.bend(None,fr,v,n,f,part,page)[0]; pf=part[f[:,0]]; s=pf==9; c=o[part==9].mean(0); a=np.linalg.svd(o[part==9]-c,full_matrices=False)[2]; z=a[2]
    if z[2]<0 or (abs(z[2])<.3 and z[0]<0): z=-z
    ang=np.array([(((v-KN.at(*KN.PIVOT[i]))@KN.G_dir(KN.ANG[i]))/KN.S) for i in range(9)]); al=np.where(part<9,ang[np.minimum(part,8),np.arange(len(v))],0); hid=np.where(pf==9,1e9,al[f].max(1)+np.where(pf==0,150,0))      # (how far a triangle reaches from its feather's joint)
    out=[]; pics=[]
    for zz in (z,-z):
        r=view(o,f,zz,a[0],c); T,Z=r(f); Ts,Zs=r(f[s]); inner=nd.binary_erosion(Ts>=0,iterations=3); fe=(T>=0)&(pf[np.maximum(T,0)]<9); poke=inner&fe; ends=(T>=0)&(pf[np.maximum(T,0)]<9)&(hid[np.maximum(T,0)]<28); fill=nd.binary_closing(np.pad(T>=0,14),iterations=5)[14:-14,14:-14]; hole=nd.binary_fill_holes(fill)&(T<0)&nd.binary_dilation(Ts>=0,iterations=12)&~nd.binary_dilation(T<0,iterations=1,mask=None if False else np.zeros_like(fill))
        lab,k=nd.label((T<0)); edge=np.unique(np.concatenate([lab[0],lab[-1],lab[:,0],lab[:,-1]])); closed=(T<0)&~np.isin(lab,edge)
        out+= [poke.sum(),ends.sum(),closed.sum()]
        if full: pics.append((T,pf,poke,ends,closed))
    k=RES*RES*1e4; res=[round(x*k,1) for x in out]; return (res,pics) if full else res
if __name__=='__main__':
    from multiprocessing import Pool
    t=time.time(); w=KN.load(); print('%-10s top: poke  ends  hole | below: poke  ends  hole (cm2)'%'')
    global W; W=w
    def go(q): return one(q,W)
    one('rest',w)
    with Pool(4) as p: R=p.map(go,POSES)
    for q,r in zip(POSES,R): print('%-10s'%q,r)
    print('sum',np.array(R).sum(0).round(1),round(time.time()-t,1),'s')
