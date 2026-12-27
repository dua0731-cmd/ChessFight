# Joins the mesh with its baked light and writes the game's file (.cfhall), the light picture and the mask picture.
# python e_pack.py            (needs hall_mesh.npz, lm_*.npy, vx_*.npy; light picture already cleaned as lm_light.npy if it is there)
import numpy as np, json, zlib, struct, os, time, sys
from PIL import Image
H=__import__('os').environ['LOOK3_WORK']; t0=time.time(); say=lambda *x: print('%5.1f'%(time.time()-t0),*x,flush=True)
OUT=sys.argv[1] if len(sys.argv)>1 else H+'out/'; os.makedirs(OUT,exist_ok=True)
z=np.load(H+'hall_mesh.npz'); J=json.load(open(H+'hall_mesh.json')); mats=J['mats']; P=z['P'].astype('f8'); N=z['N'].astype('f4'); UV=z['UV'].astype('f4'); M=z['M'].astype(int); I=z['I'].astype('f4'); G=z['G'].astype('f4'); LM=z['LM']; LUV=z['LUV']; RIM=z['RIM']
import extra
T0=len(P); hp,hn,hm,hi_=extra.hatches(); k=len(hp); P=np.concatenate([P,hp]); N=np.concatenate([N,hn.astype('f4')]); UV=np.concatenate([UV,np.zeros((k,3,2),'f4')]); M=np.concatenate([M,[mats.index(m) for m in hm]]); I=np.concatenate([I,hi_]); G=np.concatenate([G,hp.astype('f4')]); LM=np.concatenate([LM,np.zeros(k,bool)]); RIM=np.concatenate([RIM,np.zeros(k,bool)]); LUV=np.concatenate([LUV,np.zeros((k,3,2),'f4')]); objs=np.concatenate([np.array(J['objs'])[z['S'].astype(int)],['hatch']*k])
# the wall over the porch passage's ceiling, inside the entrance arch (the ceiling of 12-24 had one there): below it follows that ceiling's last beam
tp,tn=extra.over_the_passage(); T1=len(P); k=len(tp); P=np.concatenate([P,tp]); N=np.concatenate([N,tn.astype('f4')]); UV=np.concatenate([UV,np.zeros((k,3,2),'f4')]); M=np.concatenate([M,np.full(k,mats.index('M3_Stone'))]); I=np.concatenate([I,np.full(k,997,'f4')]); G=np.concatenate([G,tp.astype('f4')]); LM=np.concatenate([LM,np.zeros(k,bool)]); RIM=np.concatenate([RIM,np.zeros(k,bool)]); LUV=np.concatenate([LUV,np.zeros((k,3,2),'f4')]); objs=np.concatenate([objs,['over the passage']*k])
# the chess band on the gate's back is cut in half by the gallery's wall: there it is plain stone
q=(objs=='Gate_facade')&(P[...,2].mean(1)>128.97)&(P[...,1].mean(1)>23.2)&np.isin(np.array(mats)[M],['M3_Ebony','M3_Polished','M3_Gold']); M[q]=mats.index('M3_Stone'); say('the band on the gate\'s back, plain now',int(q.sum()))
# the world outside is never seen through a window or a crack: a sky shell round the hall, open at the way in and the way out
def shell(x=42.,y0=-9.,y1=47.,z0=-14.9,z1=158.305,door=(-7.,7.,-1.,9.6),out=(-7.33,7.33,14.4,26.4)):
    Q=[]; wall=lambda a,b,c,d: Q.append((a,b,c,d))
    def side(z,o,s):                                                      # a wall across the way with a hole in it; s: looks along +z or -z
        x0,x1,b,t=o
        for u0,u1,v0,v1 in((-x,x0,y0,y1),(x1,x,y0,y1),(x0,x1,y0,b),(x0,x1,t,y1)): q=[(u0,v0,z),(u0,v1,z),(u1,v1,z),(u1,v0,z)]; Q.append(q if s<0 else q[::-1])
    side(z0,door,1); side(z1,out,-1)
    for s in(-1,1): q=[(s*x,y0,z0),(s*x,y1,z0),(s*x,y1,z1),(s*x,y0,z1)]; Q.append(q if s>0 else q[::-1])
    q=[(-x,y1,z0),(x,y1,z0),(x,y1,z1),(-x,y1,z1)]; Q.append(q); Q.append([(a,y0,c) for a,_,c in q][::-1]); T_=np.array([[q[i] for i in t] for q in Q for t in((0,1,2),(0,2,3))]); n=np.cross(T_[:,1]-T_[:,0],T_[:,2]-T_[:,0]); n/=np.linalg.norm(n,axis=1,keepdims=True)
    mid_=np.array([0,18,72.]); f=((mid_-T_.mean(1))*n).sum(1)<0; T_[f]=T_[f][:,::-1]; n[f]*=-1; return T_,np.repeat(n[:,None],3,1)
sp,sn_=shell(); mats.append('M3_Outside'); k=len(sp); P=np.concatenate([P,sp]); N=np.concatenate([N,sn_.astype('f4')]); UV=np.concatenate([UV,np.zeros((k,3,2),'f4')]); M=np.concatenate([M,np.full(k,len(mats)-1)]); I=np.concatenate([I,np.zeros(k,'f4')]); G=np.concatenate([G,np.zeros((k,3,3),'f4')]); LM=np.concatenate([LM,np.zeros(k,bool)]); RIM=np.concatenate([RIM,np.zeros(k,bool)]); LUV=np.concatenate([LUV,np.zeros((k,3,2),'f4')]); objs=np.concatenate([objs,['sky']*k]); T=len(P)
name=np.array(mats)[M]; SUN=10.5/np.pi
# ---- light at the corners of what has no place in the picture
vx=np.load(H+'vx_index.npy'); g=lambda k: np.load(H+'vx_%s.npy'%k).astype('f4'); L=np.zeros((T,3,4),'f4'); L[vx,:,:3]=np.maximum(g('bounce')+g('first'),0); L[vx,:,3]=np.clip(g('sun')[...,0]/SUN,0,1); AO=np.ones((T,3),'f4'); AO[vx]=np.clip(g('ao')[...,0],0,1) if os.path.exists(H+'vx_ao.npy') else 1
st=np.load(H+'st_index.npy'); LM[st]=False; g=lambda k: np.load(H+'st_%s.npy'%k).astype('f4'); L[st]=0; L[st,:,:3]=np.maximum(g('bounce')+g('first'),0); L[st,:,3]=np.clip(g('sun')[...,0]/SUN,0,1); AO[st]=np.clip(g('ao')[...,0],0,1)      # statues: light at every corner of their fine mesh
fn0=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); fn0/=np.linalg.norm(fn0,axis=1,keepdims=True)+1e-20
fl_=np.nonzero((name=='M3_Floor')&LM&(fn0[:,1]>.985)&(np.abs(P[...,1].mean(1)-8)<.05)&(np.abs(P[...,2].mean(1)-51.5)<1.5))[0]; pic=np.load(H+'bake_keep/lm_bounce.npy').astype('f4')+np.load(H+'bake_keep/lm_first.npy').astype('f4'); L[T0:T0+len(hp)],AO[T0:T0+len(hp)]=extra.floor_light(hp,hn,fl_,P,LUV,pic,np.clip(np.load(H+'lm_sun.npy')[...,0].astype('f4')/SUN,0,1)); say('hatches',len(hp),'light',L[T0:T0+len(hp)].mean((0,1)).round(3)); q=(objs=='EntranceV46_arch')&(name=='M3_Stone')&LM&(fn0[:,1]<-.6)&(P[...,2].mean(1)<-11.6); t=np.clip((LUV[q].mean(1)*pic.shape[0]).astype(int),0,pic.shape[0]-1); L[T1:T1+len(tp),:,:3]=np.median(pic[t[:,1],t[:,0]],0); L[T1:T1+len(tp),:,3]=0; AO[T1:T1+len(tp)]=.8; say('over the passage',len(tp),'light',L[T1,0].round(3),'from',int(q.sum())); del pic
good=np.load(H+'lm_good.npy'); LM,L,AO,un_=extra.under(P,name,LM,LUV,L,AO,fn0,good,say); name[un_]='M3_Under'; M[un_]=mats.index('M3_Under')          # and is no mirror
LM,RIM,LUV=extra.small(P,name,LM,RIM,LUV,I,fn0,good,say)
say('triangles',T,'corner light',L[vx].mean((0,1)).round(3))
def ids(*cols):                                                     # one number for each different row
    h=np.zeros(len(cols[0]),np.uint64); r=np.random.default_rng(5)
    for c in cols:
        c=c.reshape(len(c),-1).astype(np.int64).astype(np.uint64)
        for k in range(c.shape[1]): h=(h^(c[:,k]*np.uint64(r.integers(1,2**62)*2+1)))*np.uint64(0x9E3779B97F4A7C15); h^=h>>np.uint64(29)
    return h
fl=lambda a: a.reshape(T*3,-1); ar=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1)/2; Pq=np.round(fl(P)*5000); Nq=np.round(fl(N)*24)
nm=np.repeat(~LM|RIM,3); u,inv=np.unique(ids(Pq,Nq)[nm],return_inverse=True); w=np.repeat(np.sqrt(np.maximum(ar,1e-10)),3)[nm]; W=np.bincount(inv,w); Lf=L.reshape(-1,4); q=Lf[nm]; out=np.stack([np.bincount(inv,q[:,k]*w)/W for k in range(4)],1)[inv]; Lf[nm]=out; a=AO.reshape(-1); a[nm]=(np.bincount(inv,a[nm]*w)/W)[inv]; say('corner light joined at',len(u),'points')
# ---- worn edges, only where the mesh is fine
wp=np.unique(ids(Pq),return_inverse=True)[1].reshape(T,3); fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); fn/=np.linalg.norm(fn,axis=1,keepdims=True)+1e-20; c=P.mean(1); e=np.concatenate([wp[:,[0,1]],wp[:,[1,2]],wp[:,[2,0]]]); t=np.tile(np.arange(T),3); el=np.concatenate([np.linalg.norm(P[:,i]-P[:,(i+1)%3],axis=1) for i in range(3)]); k=np.sort(e,1); k=k[:,0]*(wp.max()+1)+k[:,1]; o=np.argsort(k,kind='stable'); s=np.nonzero(k[o][1:]==k[o][:-1])[0]; x,y=t[o[s]],t[o[s+1]]; ang=np.clip(1-(fn[x]*fn[y]).sum(1),0,1); convex=(fn[x]*(c[y]-c[x])).sum(1)<0; val=ang*convex*(el[o[s]]<.12); wear=np.zeros(wp.max()+1)
for j in range(2): np.maximum.at(wear,e[o[s]][:,j],val)
size=np.sqrt(ar*2); E=np.where((size<.10)[:,None],np.clip(wear[wp]*1.6,0,1),0).astype('f4'); iron=name=='M3_Iron'; thin_=2*ar/np.maximum(np.max([np.linalg.norm(P[:,i]-P[:,(i+1)%3],axis=1) for i in range(3)],0),1e-9)<.05; E[iron&thin_]=.8; say('worn corners',int((E>.2).sum()))
# ---- texture places: wood along its own grain, carpet along the way, banners as they were
wood=np.isin(name,['M3_Walnut','M3_WalnutP']); gn=np.abs(np.cross(G[wood][:,1]-G[wood][:,0],G[wood][:,2]-G[wood][:,0])); ax=gn.argmax(1); Q=G[wood]+0; i=I[wood][:,None]; U=np.where((ax==1)[:,None],Q[...,2],np.where((ax==2)[:,None],Q[...,1],Q[...,1])); V0=np.where((ax==0)[:,None],Q[...,2]*.5,Q[...,0]); UV[wood]=np.stack([V0/3.64+i*7.31,U/.727+i*3.77+ax[:,None]*.37],-1)
car=name=='M3_Carpet'; UV[car]=np.stack([P[car][...,0],P[car][...,2]+P[car][...,1]],-1).astype('f4'); UV=np.where(np.isfinite(UV),UV,0)
sh=np.floor(UV.min(1,keepdims=True)); UV=np.where((wood|car)[:,None,None],UV-sh,UV)                             # half numbers stay fine near nought
# ---- a glazing bar knows the pane behind it (its normal, and whether it is the dome's), for when it is thinner than a pixel
bars=np.nonzero(name=='M3_Mullion')[0]; pn=np.nonzero(np.isin(name,['M3_Pane','M3_PaneDome']))[0]; cb=P[bars].mean(1).astype('f4'); cp=np.concatenate([P[pn].mean(1),P[pn][:,0],P[pn][:,1],P[pn][:,2]]).astype('f4'); near=np.empty(len(bars),int)
kept=H+'bars_near.npz'; q=np.load(kept) if os.path.exists(kept) else None
if q is not None and len(q['near'])==len(bars) and len(q['cp'])==len(cp) and np.allclose(q['cb'],cb) and np.allclose(q['cp'],cp): near=q['near']
else:
    for part in np.array_split(np.arange(len(bars)),max(1,len(bars)//400)): near[part]=((cb[part][:,None]-cp[None])**2).sum(2).argmin(1)
    np.savez(kept,near=near,cb=cb,cp=cp)
near=pn[near%len(pn)]; q=N[near].mean(1); q/=np.abs(q).sum(1,keepdims=True)+1e-12; o=np.where((q[:,2:]<0),(1-np.abs(q[:,[1,0]]))*np.where(q[:,:2]>=0,1,-1),q[:,:2])*.5+.5; B3=np.zeros(T,'f4'); B3[bars]=o[:,0]; UV[bars,:,1]=(o[:,1]+2*(name[near]=='M3_PaneDome'))[:,None]; say('bars',len(bars),'on the dome',int((name[near]=='M3_PaneDome').sum()))
# ---- what a pixel is too coarse for: slab joints and thin strips, as numbers for the shaders (fine.py)
import fine
seen=AO.mean(1); q=np.nonzero(LM)[0]; o_=np.load(H+'bake_keep/lm_ao.npy',mmap_mode='r')[...,0]; t_=np.zeros(len(q)); w_=np.array([[1/3,1/3,1/3],[.6,.2,.2],[.2,.6,.2],[.2,.2,.6]])
for w in w_: c_=np.clip(((LUV[q]*w[:,None]).sum(1)*o_.shape[0]).astype(int),0,o_.shape[0]-1); t_+=o_[c_[:,1],c_[:,0]]/4
seen[q]=t_; a_=np.linalg.norm(np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]),axis=1)/2; P,under=extra.coplanar(P.astype('f8'),fn0,a_,np.unique(objs,return_inverse=True)[1].ravel(),seen,np.isin(name,['M3_Floor','M3_Way','M3_InlayNavy','M3_InlayViolet','M3_InlayBrass','M3_Pane','M3_PaneDome','M3_Outside','M3_Lamp','M3_Flame','M3_Mullion']),say)
P,D,drop=fine.floors(P,name,LM,RIM,I,say); q=(name=='M3_Gold')&np.char.endswith(objs.astype(str),'RoyalStair_Steps'); drop=drop|q; say('gold lines in the steps, drawn by the shader',int(q.sum())); q=(objs=='Gallery ends')&(P[...,2].mean(1)>158.2); drop=drop|q; say('the wall over the way out, gone: the next room stands open there',int(q.sum())); strip,half,push=fine.thin(P,name,say=say); Pq=np.round(fl(P)*5000); DL=np.zeros((T,3,4),'f4'); q=np.isin(name,['M3_Floor','M3_Way'])&LM; DL[LM]=1; DL[q]=D[q]; np.savez(H+'hall_fine.npz',P=P.astype('f4'),drop=drop,strip=strip); DL[strip,:]=0; DL[strip,:,:3]=push[strip]; UV[strip,:,0]=half[strip]; UV[strip,:,1]=0
for m in('M3_Gold','M3_Bronze','M3_Iron'):
    q=strip&(name==m)
    if q.any(): mats.append(m+'Thin'); M[q]=len(mats)-1
name=np.array(mats)[M]; q=push/(np.abs(push).sum(2,keepdims=True)+1e-12); PU=(np.where(q[...,2:]<0,(1-np.abs(q[...,[1,0]]))*np.where(q[...,:2]>=0,1,-1),q[...,:2])*.5+.5).astype('f4'); PU[~strip]=0
LUV,ND,NR,nose=extra.nosing(P,name,objs=='RoyalStair_Steps',LM,LUV,fn0,say); h=np.floor(NR*1024)/1024; DL[nose]=np.concatenate([h[nose],((NR-h)*1024)[nose]],2)[...,[0,1,2,3]]; B3=np.repeat(B3[:,None],3,1); B3[nose]=np.clip(ND[nose]/.08,1.2/255,1)
# ---- cells along the hall, high and low apart
edges=np.array([10,24,38,53,68,84,100,116,131.]); cz=np.searchsorted(edges,c[:,2]); hi=(c[:,1]>23).astype(int); cell=cz*2+hi; cell[name=='M3_Outside']=20; order=np.lexsort((np.round(c[:,2]*2),M,cell)); order=order[~drop[order]]; names=['%02d%s'%(k//2,'high' if k&1 else 'low') for k in range(20)]+['sky outside']
sn=lambda a: np.round(np.clip(a,-1,1)*32767).astype('<i2'); un=lambda a,m,ty: np.round(np.clip(a,0,1)*m).astype(ty)
seed=np.repeat(np.mod(I*.6180339+.137,1),3); chunks=[]; blob=[]; at=0; tv=0
def put(a):
    global at
    b=np.ascontiguousarray(a); w=b.dtype.itemsize; raw=b.reshape(-1).view(np.uint8).reshape(-1,w).T.tobytes(); d=zlib.compress(raw,9)[2:-4]; blob.append(d); r=[at,len(d),len(raw),w]; at+=len(d); return r
for q in np.unique(cell):
    f=order[cell[order]==q]; ci=(f[:,None]*3+np.arange(3)).ravel(); lmf=np.repeat(LM[f],3); pos=fl(P)[ci]; nor=fl(N)[ci]; uv=fl(UV)[ci]; luv=np.where(lmf[:,None],fl(LUV)[ci],fl(PU)[ci]); li=np.where(lmf[:,None],fl(DL)[ci],Lf[ci]); mi=np.repeat(M[f],3); ao=np.where(lmf&~np.repeat(RIM[f],3),1,a[ci]); we=E.reshape(-1)[ci]; sd=seed[ci]; b3=B3[f].reshape(-1)
    key=ids(Pq[ci],np.round(nor*400),np.round(uv*2000),np.round(luv*65535),np.where(lmf[:,None],np.round(li*8000),0),np.round(b3*255)[:,None],np.round(sd*32767)[:,None],mi[:,None],lmf[:,None]); _,first,inv=np.unique(key,return_index=True,return_inverse=True); rk=np.empty(len(first),int); o=np.argsort(first); rk[o]=np.arange(len(first)); idx=rk[inv]; v=first[o]; n=len(v); tv+=n; subs=[]; b=0; m3=M[f]
    for m in np.unique(m3): k=int((m3==m).sum()); subs.append(dict(mat=mats[m],start=b*3,count=k*3)); b+=k
    org=pos.min(0); st=np.maximum(np.ptp(pos,axis=0).max(),1e-3)/4194303
    chunks.append(dict(name=names[q],verts=n,tris=len(f),subs=subs,origin=[float(x) for x in org],step=float(st),min=[float(x) for x in pos.min(0)],max=[float(x) for x in pos.max(0)],**dict(pos=put(np.round((pos[v]-org)/st).astype('<i4')),nor=put(np.concatenate([sn(nor[v]),sn(sd[v]*2-1)[:,None]],1)),col=put(np.stack([un(ao[v],255,'u1'),un(we[v],255,'u1'),un(b3[v],255,'u1'),np.where(lmf[v],255,0).astype('u1')],1)),uv=put(uv[v].astype('<f2')),luv=put(un(luv[v],65535,'<u2')),light=put(li[v].astype('<f2')),index=put(np.diff(idx,prepend=0).astype('<i4')))))
head=json.dumps(dict(version=1,chunks=chunks)).encode(); open(OUT+'Hall3.cfhall','wb').write(b'CFH1'+struct.pack('<i',len(head))+head+b''.join(blob)); T_=len(order); say('written',T_,'triangles',tv,'vertices in',len(chunks),'cells, file %.1f MB, in memory %.0f MB'%((at+len(head))/1e6,(tv*40+T_*12)/1e6),'draws',sum(len(k['subs']) for k in chunks))
# ---- pictures
A=J['atlas']; m=lambda k: np.load(H+'lm_%s.npy'%k).astype('f4')
S=np.sqrt(np.clip(m('sun')[...,0]/SUN,0,1)); ao=np.clip(m('ao')[...,0],0,1) if os.path.exists(H+'lm_ao.npy') else np.ones((A,A),'f4'); im=np.stack([S,ao,np.zeros_like(S)],-1)[::-1]; Image.fromarray(np.round(im*255).astype('u1')).save(OUT+'Hall3_SunMask.png',compress_level=6); say('mask picture')
