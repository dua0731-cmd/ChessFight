"""The body's half of the sheet from the fine meshes: colour, normals (as Unity reads them, tangents by MikkTSpace), metal and smoothness. low3.npy, head3.npz, high2.npz -> /tmp/b/sheet/*.png"""
import sys,time,os; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import numpy as np, numba as nb, sheet2 as S, tone as TN, embreex.rtcore_scene as rtcs
from embreex.mesh_construction import TriangleMesh
from PIL import Image
from scipy import ndimage as nd
from bodyset import st
unit=lambda x:x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1e-12)
t0=time.time(); say=lambda *a: print(round(time.time()-t0,1),*a,flush=True)
@nb.njit(cache=True)
def texels(q,w,h):
    """q: corner places in pixels. Which triangle covers each texel's middle, and where in it (a little beyond the edges as well)."""
    T=np.full((h,w),-1,np.int32); B=np.zeros((h,w,3),np.float32); D=np.full((h,w),-9.,np.float32)
    for i in range(len(q)):
        xa,ya,xb,yb,xc,yc=q[i,0,0]-.5,q[i,0,1]-.5,q[i,1,0]-.5,q[i,1,1]-.5,q[i,2,0]-.5,q[i,2,1]-.5; d=(yb-yc)*(xa-xc)+(xc-xb)*(ya-yc)
        if abs(d)<1e-9: continue
        la=((xb-xc)**2+(yb-yc)**2)**.5/abs(d); lb=((xa-xc)**2+(ya-yc)**2)**.5/abs(d); lc=((xb-xa)**2+(yb-ya)**2)**.5/abs(d)
        for y in range(max(0,int(np.floor(min(ya,yb,yc))-1)),min(h-1,int(np.ceil(max(ya,yb,yc))+1))+1):
            for x in range(max(0,int(np.floor(min(xa,xb,xc))-1)),min(w-1,int(np.ceil(max(xa,xb,xc))+1))+1):
                p=((yb-yc)*(x-xc)+(xc-xb)*(y-yc))/d; r=((yc-ya)*(x-xc)+(xa-xc)*(y-yc))/d; s=1-p-r; m=min(p/la,r/lb,s/lc)       # how many pixels inside
                if m>-1.5 and m>D[y,x]: D[y,x]=m; T[y,x]=i; B[y,x,0]=p; B[y,x,1]=r; B[y,x,2]=s
    return T,B,D
def tangents(v,f,uv,nn):
    """MikkTSpace, as Blender makes it: tangent (m,3,3) and sign (m,3)."""
    import bpy; me=bpy.data.meshes.new('t'); me.from_pydata(v.tolist(),[],f.tolist()); l=me.uv_layers.new(name='u'); l.data.foreach_set('uv',uv.reshape(-1).astype(np.float32)); me.normals_split_custom_set(nn.reshape(-1,3).tolist()); me.calc_tangents(uvmap='u'); n=len(f)*3; t=np.empty(n*3,np.float32); s=np.empty(n,np.float32); me.loops.foreach_get('tangent',t); me.loops.foreach_get('bitangent_sign',s); bpy.data.meshes.remove(me); return t.reshape(-1,3,3).astype(float),s.reshape(-1,3).astype(float)
def scene(V,F): s=rtcs.EmbreeScene(); TriangleMesh(s,V[F].astype(np.float32)); return s
def cast(s,o,d,far):
    r=s.run(o.astype(np.float32),d.astype(np.float32),dists=np.full(len(o),far,np.float32),output=1); return r
def nearest(s,p,n,back=.045,front=.045):
    """The fine surface next to p along the normal, looked for outward and inward."""
    best=np.full(len(p),9.); tri=np.full(len(p),-1); uv=np.zeros((len(p),2))
    for sg,far in ((1,front),(-1,back)):
        o=p-sg*n*.0004; r=cast(s,o,n*sg,far); ok=(r['primID']>=0)&(r['tfar']<best); best=np.where(ok,r['tfar'],best); tri=np.where(ok,r['primID'],tri); uv[ok]=np.stack([r['u'],r['v']],1)[ok]
    return tri,uv,best
def fine(name):
    """The fine mesh of a part: points, triangles, normals at the points, the texture's places at the corners, over-colour and its weight."""
    if name=='Head':
        d=np.load('/tmp/b/head3.npz'); from low1 import inside_of; from face_lines import eye; P,F,C=d['P'],d['F'],d['C']; cut=np.zeros(len(F),bool)
        for sg,k in ((1,'eyeL'),(-1,'eyeR')): e,n,_=eye(sg); cut|=inside_of(F,d[k],P,e+n*.025)
        F,C=F[~cut],C[~cut]; oc,ow=d['oc'],d['ow']
    else: d=np.load('/tmp/b/high2.npz'); P,F,C=d['Pt'],d['Ft'],d['Ct']; oc,ow=d['oct'],d['owt'].astype(float)
    a,b,c=P[F[:,0]],P[F[:,1]],P[F[:,2]]; n=np.cross(b-a,c-a); N=unit(np.stack([np.bincount(F.ravel(),np.repeat(n[:,i],3),len(P)) for i in range(3)],1)); ow=np.maximum(ow,0); none=C[...,0].min(1)<0; return P,F,N,C,oc.astype(np.float32),ow.astype(np.float32),none
def sample(T,u,v):
    h,w=T.shape[:2]; x,y=np.clip(u*w-.5,0,w-1.001),np.clip(v*h-.5,0,h-1.001); i,j=x.astype(int),y.astype(int); a,b=(x-i)[:,None],(y-j)[:,None]; return (T[j,i]*(1-a)+T[j,i+1]*a)*(1-b)+(T[j+1,i]*(1-a)+T[j+1,i+1]*a)*b
def part(args):
    """One skin: colour (raw), normal in the tangent frame, open sky (0..1), what kind; for its texels."""
    name,res=args; parts=np.load('/tmp/b/low3.npy',allow_pickle=True); p=next(q for q in parts if q['name']==name); v,f,uv,nn=p['v'],p['f'],p['uv'],p['nn']; q=(uv*[S.W,-S.H]+[0,S.H])*res; T,B,D=texels(q,int(S.BODY*res),int(S.H*res)); ys,xs=np.nonzero(T>=0); t=T[ys,xs]; b=B[ys,xs].astype(float); b=np.clip(b,-.6,1.6); b/=b.sum(1,keepdims=True); P=(v[f[t]]*b[...,None]).sum(1); Nr=(nn[t]*b[...,None]).sum(1); N=unit(Nr)
    tg,sg=tangents(v,f,uv,nn); Tr=(tg[t]*b[...,None]).sum(1); Br=np.cross(Nr,Tr)*sg[t,0][:,None]
    out=dict(name=name,ys=ys,xs=xs,inside=D[ys,xs])
    if name in('Head','Torso'):
        PV,PF,PN,PC,oc,ow,none=fine(name); sc=scene(PV,PF); tri,h,dist=nearest(sc,P,N); miss=tri<0
        if miss.any():
            from scipy.spatial import cKDTree
            c=PV[PF].mean(1); near=cKDTree(c).query(P[miss])[1]; tri[miss]=near; h[miss]=1/3.
        w=np.stack([1-h.sum(1),h[:,0],h[:,1]],1); i=PF[tri]; hn=unit((PN[i]*w[...,None]).sum(1)); tex=np.asarray(Image.open('/tmp/new/body/tex0.jpg').convert('RGB')).astype(np.float32); C=(PC[tri]*w[...,None]).sum(1); col=sample(tex,C[:,0],C[:,1]); k=np.clip((ow[i]*w).sum(1),0,1); k=np.where(none[tri],1,k); col=col*(1-k[:,None])+(oc[i]*w[...,None]).sum(1)*k[:,None]; print(name,'texels',len(t),'without a hit',miss.sum(),'far',np.percentile(np.where(miss,0,dist),[50,95,99.5]).round(4),round(time.time()-t0,1),flush=True); hp=(PV[i]*w[...,None]).sum(1)
    else:
        hn=N; hp=P; ball=np.load('/tmp/b/high2.npz')['ball']; col=np.broadcast_to(ball if name=='Ball' else np.array([236,150,14.]),(len(t),3)).astype(np.float32).copy()
    if 'n1' in p:            # (the light mesh's normals were turned to suit the poses that are seen: the fine ones go with them)
        A=unit((p['n0'][f[t]]*b[...,None]).sum(1)); Z=unit((p['n1'][f[t]]*b[...,None]).sum(1)); x=np.cross(A,Z); c=(A*Z).sum(1,keepdims=True); hn=hn*c+np.cross(x,hn)+x*((x*hn).sum(1,keepdims=True)/np.maximum(1+c,.05)); hn=unit(hn)
    # into the tangent frame
    det=np.stack([(hn*Tr).sum(1),(hn*Br).sum(1),(hn*Nr).sum(1)],1); out['n']=unit(det).astype(np.float32); out['col']=col.astype(np.float32); out['hp']=hp; out['hn']=hn; return out
def sky(args):
    """How open each place is: cosine rays of a set length against the light bird without its wings and lids."""
    p,n,seed,far,rays,names=args; parts=np.load('/tmp/b/low3.npy',allow_pickle=True); V,F=[],[]; k=0
    for q in parts:
        if q['name'] in names: V.append(q['v']); F.append(q['f']+k); k+=len(q['v'])
    s=scene(np.concatenate(V),np.concatenate(F)); rng=np.random.default_rng(seed); a=np.cross(n,np.where(np.abs(n[:,2:])<.9,[[0,0,1.]],[[1.,0,0]])); a=unit(a); b=np.cross(n,a); acc=np.zeros(len(p))
    for r in range(rays):
        u,w=(r+rng.random(len(p)))/rays,rng.random(len(p))*2*np.pi; z=np.sqrt(1-u*.97); m=np.sqrt(1-z*z); d=a*(m*np.cos(w))[:,None]+b*(m*np.sin(w))[:,None]+n*z[:,None]; h=cast(s,p+n*.004,d,far); acc+=np.where(h['primID']>=0,np.clip(1-h['tfar']/far,0,1)**.7,0)
    return 1-acc/rays
def main():
    from multiprocessing import Pool
    os.makedirs('/tmp/b/sheet',exist_ok=True); res=int(sys.argv[1]) if len(sys.argv)>1 else 1; names=['Torso','Head','Ball','Collar','Medal']
    with Pool(4) as pool:
        R=pool.map(part,[(n,res) for n in names],1); say('rays done'); o=[]
        # the open sky at half size
        jobs,back=[],[]
        for r in R:
            i=np.nonzero((r['ys']%(2*res)==0)&(r['xs']%(2*res)==0))[0]; occ=dict(Torso=['Torso','Collar','Medal'],Head=['Head','Floor'],Ball=['Head','Collar','Torso'],Collar=['Torso','Head','Medal'],Medal=['Torso','Collar'])[r['name']]
            for k,c in enumerate(np.array_split(i,8)): jobs.append((r['hp'][c],r['hn'][c],k,.30,40,occ)); back.append((r['name'],c))
        A=pool.map(sky,jobs,1); say('open sky done')
    N=int(S.BODY*res); C=np.zeros((N,N,3),np.float32); Nm=np.zeros((N,N,3),np.float32)+[0,0,1.]; n2=N//(2*res); sk=np.ones((n2,n2),np.float32); has=np.zeros((n2,n2),bool); got=np.full((N,N),-9.,np.float32); kind=np.zeros((N,N),np.uint8); by={r['name']:r for r in R}
    for (n,c),a in zip(back,A): r=by[n]; sk[r['ys'][c]//(2*res),r['xs'][c]//(2*res)]=a; has[r['ys'][c]//(2*res),r['xs'][c]//(2*res)]=True
    for j,r in enumerate(R):
        ok=r['inside']>got[r['ys'],r['xs']]; y,x=r['ys'][ok],r['xs'][ok]; got[y,x]=r['inside'][ok]; C[y,x]=r['col'][ok]; Nm[y,x]=r['n'][ok]; kind[y,x]=1+j
    i=nd.distance_transform_edt(~has,return_distances=False,return_indices=True); sk=sk[i[0],i[1]]; sk=np.asarray(Image.fromarray(sk).resize((N,N),Image.BILINEAR)); np.savez('/tmp/b/sheet/raw.npz',C=C.astype(np.float16),N=Nm.astype(np.float16),sky=sk.astype(np.float16),got=got.astype(np.float16),kind=kind); say('saved')
if __name__=='__main__': main()
