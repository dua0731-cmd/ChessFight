# From the raw bakes (bake_keep/) to the light the game gets. blender -b --factory-startup --python light.py
#   corners   what ends inside a wall or under another piece was baked black, and dragged its visible part into the dark: it takes the
#             light of the nearest visible corner that faces the same way. -> vx_*.npy, st_*.npy (statues)
#   picture   the same for the texels under a frame or a foot, and for those half under it; then the noise is taken out -> out/Hall3_Light.exr, lm_sun, lm_ao
import bpy, numpy as np, json, time, os
from mathutils import kdtree
import OpenImageIO as oiio
H=__import__('os').environ['LOOK3_WORK']; K=H+'bake_keep/'; t0=time.time(); say=lambda *x: print('@@ %5.1f'%(time.time()-t0),*x,flush=True)
z=np.load(H+'hall_mesh.npz'); J=json.load(open(H+'hall_mesh.json')); P=z['P'].astype('f8'); N=z['N'].astype('f4'); name=np.array(J['mats'])[z['M'].astype(int)]
fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); area=np.linalg.norm(fn,axis=1)/2
# ---- corners
def ids(*cols):
    h=np.zeros(len(cols[0]),np.uint64); r=np.random.default_rng(5)
    for c in cols:
        c=c.reshape(len(c),-1).astype(np.int64).astype(np.uint64)
        for k in range(c.shape[1]): h=(h^(c[:,k]*np.uint64(r.integers(1,2**62)*2+1)))*np.uint64(0x9E3779B97F4A7C15); h^=h>>np.uint64(29)
    return h
def corners(pre,folder):
    vx=np.load(folder+pre+'_index.npy'); B={k:np.load(folder+pre+'_%s.npy'%k).astype('f4') for k in('bounce','first','sun','ao')}
    # a dark corner first takes what its own triangle sees nearly half way in: a bar whose ends stick in the frame is lit between them
    V=np.concatenate([B[k] for k in('bounce','first','sun','ao')],2); sees=lambda v: (v[...,9]>.10)&((v[...,:3]+v[...,3:6]).mean(-1)>.05); lit3=sees(V)
    di=np.load(K+'dp_index.npy'); DV=np.concatenate([np.load(K+'dp_%s.npy'%k).astype('f4') for k in('bounce','first','sun','ao')],2); where=np.full(len(P),-1); where[di]=np.arange(len(di)); row=where[vx]; has=row>=0; d3=DV[row[has]]; good=sees(d3); m3=(d3*good[...,None]).sum(1)/np.maximum(good.sum(1),1)[:,None]; d3=np.where(good[...,None],d3,m3[:,None]); d3[...,:9]*=.94; any_=good.any(1)
    use=np.zeros(lit3.shape,bool); use[has]=any_[:,None]&~lit3[has]; full=np.zeros_like(V); full[has]=d3; V=np.where(use[...,None],full,V); trust=np.where(lit3,1.,np.where(use,.35,1e-4)); say(pre,'corners',lit3.size,'dark',int((~lit3).sum()),'lit further in',int(use.sum()))
    p=P[vx].reshape(-1,3); n=N[vx].reshape(-1,3); q=ids(np.round(p*4000),np.round(n*8)); _,first,inv=np.unique(q,return_index=True,return_inverse=True); inv=inv.ravel(); w=np.repeat(np.sqrt(np.maximum(area[vx],1e-10)),3)*trust.ravel(); W=np.bincount(inv,w); V=V.reshape(-1,12); U=np.stack([np.bincount(inv,V[:,i]*w)/W for i in range(12)],1); X=p[first]; Y=n[first]; Y/=np.linalg.norm(Y,axis=1,keepdims=True)+1e-9; ao=U[:,9]; lit=np.zeros(len(X),bool); lit[inv[(lit3|use).ravel()]]=True
    # rounds along the mesh: a dark corner takes from the visible ones it is joined to
    tri=inv.reshape(-1,3); e=np.concatenate([tri[:,[0,1]],tri[:,[1,2]],tri[:,[2,0]]]); e=np.concatenate([e,e[:,::-1]]); done=lit.copy(); dark=~lit; say(pre,'points',len(X),'inside something',int(dark.sum()))
    # points of the same place that face another way are joined too (a hard edge)
    for r in range(3):
        m=done[e[:,1]]&~done[e[:,0]]; a,b=e[m].T; dn=(Y[a]*Y[b]).sum(1); d=np.linalg.norm(X[a]-X[b],axis=1); g=(dn>.6)&(d<.6); a,b,dn,d=a[g],b[g],dn[g],d[g]; w_=dn**2/(d+.02); s=np.bincount(a,w_,len(X)); ok=s>0
        for i in range(12): U[ok,i]=(np.bincount(a,U[b,i]*w_,len(X))[ok]/s[ok])*(1 if i>8 else .88)
        U[ok,9:]=np.maximum(U[ok,9:],.3); done|=ok
    left=np.nonzero(~done)[0]; g=np.nonzero(lit&(ao>.35))[0]; t=kdtree.KDTree(len(g)); S=np.concatenate([X[g],Y[g]*.5],1)
    # place and facing in one: two trees would be needed for six numbers, so the facing is asked for among the nearest
    for i,j in enumerate(g): t.insert(X[j],i)
    t.balance(); got=0
    for i in left:
        s=0; v=np.zeros(12)
        for co,k,d in t.find_n(X[i],40):
            if d>3: break
            j=g[k]; f=float(Y[i]@Y[j])
            if f>.35: w1=f*f/(d+.05)**2; v+=U[j]*w1; s+=w1
        if s>0: v/=s; v[:9]*=.88; v[9:]=np.maximum(v[9:],.3); U[i]=v; got+=1
    say(pre,'taken along the mesh',int((done&dark).sum()),'from near by',got,'left dark',len(left)-got); V=U[inv].reshape(-1,3,12).astype('f2')
    for c,k in enumerate(('bounce','first','sun','ao')): np.save(H+pre+'_%s.npy'%k,V[...,c*3:c*3+3])
    np.save(H+pre+'_index.npy',vx)
if not os.path.exists(K+'st_index.npy'):
    for k in('index','bounce','first','sun','ao'): os.replace(H+'st_%s.npy'%k,K+'st_%s.npy'%k)
corners('vx',K); corners('st',K)
# ---- the drum the dais stands on is a ring of flat strips two texels wide, each with its own noise: seen from the hall it was striped.
#      Its texels are gathered round it, smoothed there as one surface, and put back.
def drum(A):
    LUV=z['LUV']; c=P.mean(1); n=fn/(np.linalg.norm(fn,axis=1,keepdims=True)+1e-20); t=np.nonzero((name=='M3_Under')&(np.abs(n[:,1])<.2)&(np.abs(np.hypot(c[:,0],c[:,2]-92)-8)<.35)&z['LM'])[0]; Y_,X_,TH,HI=[],[],[],[]
    for i in t:
        q=LUV[i].astype('f8')*A-.5; lo=np.floor(q.min(0)-1.01).astype(int); hi=np.ceil(q.max(0)+1.01).astype(int); gx,gy=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1)); gx,gy=gx.ravel(),gy.ravel(); M_=np.array([q[1]-q[0],q[2]-q[0]]).T
        if abs(np.linalg.det(M_))<1e-9: continue
        uv=np.linalg.solve(M_,np.stack([gx-q[0,0],gy-q[0,1]])); w0=1-uv.sum(0); far=np.maximum(np.maximum(-uv[0],-uv[1]),-w0); r_=np.abs(np.linalg.det(M_)); ok=far*r_/max(np.linalg.norm(q[1]-q[0]),np.linalg.norm(q[2]-q[1]),np.linalg.norm(q[0]-q[2]))<1.3
        pp=P[i,0]+np.outer(uv[0],P[i,1]-P[i,0])+np.outer(uv[1],P[i,2]-P[i,0]); Y_.append(gy[ok]); X_.append(gx[ok]); TH.append(np.arctan2(pp[ok,0],pp[ok,2]-92)); HI.append(pp[ok,1])
    Y_,X_,TH,HI=(np.concatenate(v) for v in(Y_,X_,TH,HI)); ok=(Y_>=0)&(X_>=0)&(Y_<A)&(X_<A); say('drum',len(t),'triangles',int(ok.sum()),'texels'); return Y_[ok],X_[ok],TH[ok],HI[ok]
def round_(V,D_,sa,sh,top=None):                                           # V: a picture (changed in place); sa degrees, sh metres
    y,x,th,hi=D_; na,dh=360,.2; h0=-4.4; nh=int((16.4-h0)/dh)+1; a_=(th/(2*np.pi)*na)%na; b_=np.clip((hi-h0)/dh,0,nh-1.001); v=V[y,x].astype('f8'); C=v.shape[1]; G_=np.zeros((na,nh,C)); W_=np.zeros((na,nh)); good=v.mean(1)>1e-4
    ia=np.round(a_).astype(int)%na; ib=np.round(b_).astype(int); np.add.at(G_,(ia[good],ib[good]),v[good]); np.add.at(W_,(ia[good],ib[good]),1.)
    def blur(Q,s,ax,wrap):
        r=int(np.ceil(s*3)); k=np.exp(-.5*(np.arange(-r,r+1)/s)**2); k/=k.sum(); out=np.zeros_like(Q)
        for d,w in zip(range(-r,r+1),k):
            q=np.roll(Q,d,ax)
            if not wrap and d: ix=[slice(None)]*Q.ndim; ix[ax]=slice(0,d) if d>0 else slice(d,None); q[tuple(ix)]=0
            out+=q*w
        return out
    g=blur(blur(G_,sa*na/360,0,True),sh/dh,1,False); w=blur(blur(W_,sa*na/360,0,True),sh/dh,1,False); g/=np.maximum(w,1e-9)[...,None]
    i0=np.floor(a_).astype(int)%na; j0=np.floor(b_).astype(int); fa,fb=(a_-np.floor(a_))[:,None],(b_-j0)[:,None]; i1=(i0+1)%na; j1=np.minimum(j0+1,nh-1); r=(g[i0,j0]*(1-fa)+g[i1,j0]*fa)*(1-fb)+(g[i0,j1]*(1-fa)+g[i1,j1]*fa)*fb; e=np.abs(v-r).mean(); V[y,x]=np.where(good[:,None]|True,r,v).astype(V.dtype); return e
# ---- the picture
L=np.load(K+'lm_bounce.npy').astype('f4')+np.load(K+'lm_first.npy').astype('f4'); S=np.load(K+'lm_sun.npy').astype('f4'); O=np.load(K+'lm_ao.npy').astype('f4')[...,:1]; F=np.load(K+'lm_near.npy').astype('f4')[...,0]; mask=np.load(K+'lm_mask.npy'); A=L.shape[0]; L=np.clip(L,0,40); V=np.concatenate([L,S,O],2); G=L.mean(2)
def shift(a,dy,dx): return np.roll(np.roll(a,dy,0),dx,1)
D=[(dy,dx,1. if dy==0 or dx==0 else .5) for dy in(-1,0,1) for dx in(-1,0,1) if dy or dx]
# how much of a texel is free: a frame's edge or a foot that runs through it makes it half black, and at 7 cm a texel that is a dark halo.
free=np.clip((F-.45)/.4,0,1); free=free*free*(3-2*free); free[(O[...,0]<.07)|(G<.012)|~mask]=0; say('picture: inside a slab',round(float(mask.mean()),3),'covered',round(float((mask&(free<=0)).mean()),4),'half covered',round(float((mask&(free>0)&(free<.9)).mean()),4))
# they take what lies beside them on the same slab; slabs do not touch in the picture, so nothing comes over from another one
W=free.copy(); X=V*W[...,None]; have=W>0
for it in range(14):
    s_=np.zeros_like(X); w_=np.zeros_like(W)
    for dy,dx,k in D: s_+=shift(X,dy,dx)*k; w_+=shift(W,dy,dx)*k
    if it==0: s_+=X; w_+=W; B=np.where((w_>1e-4)[...,None],s_/np.maximum(w_,1e-4)[...,None],0); new=mask&(w_>1e-4); got=new.copy(); X=np.where(new[...,None],V*free[...,None]+B*(1-free)[...,None]*np.array([.95]*6+[1],'f4'),0); W=new.astype('f4'); continue
    new=mask&~got&(w_>0); X[new]=s_[new]/w_[new][:,None]; W[new]=1; got|=new
dead=mask&~got; X[dead]=0; say('never lit',round(float(dead.mean()),4))
DR=drum(A); q=X[...,:3].copy(); say('drum light, noise taken out',round(float(round_(q,DR,2.8,.45)),3)); X[...,:3]=q; q=X[...,3:6].copy(); say('drum sun',round(float(round_(q,DR,1.2,.25)),3)); X[...,3:6]=q
on=got.copy()
for it in range(6):                                                       # over the slab's edge, for the filter
    s_=np.zeros_like(X); w_=np.zeros_like(W)
    for dy,dx,k in D: m=shift(on,dy,dx)*k; s_+=shift(X,dy,dx)*m[...,None]; w_+=m
    new=~on&(w_>0)&~dead; X[new]=s_[new]/w_[new][:,None]; on|=new
V=X; say('filled out to',round(float(on.mean()),3)); np.save(H+'lm_good.npy',got&(free>0)); np.save(H+'lm_sun.npy',V[...,3:6].astype('f2')); np.save(H+'lm_ao.npy',np.repeat(np.maximum(V[...,6:],.0),3,2).astype('f2')); L=V[...,:3]
def save(path,a,comp='zip'):
    o=oiio.ImageOutput.create(path); sp=oiio.ImageSpec(A,A,3,'half'); sp.attribute('compression',comp); o.open(path,sp); o.write_image(np.ascontiguousarray(a[::-1].astype('f2'))); o.close()
save(H+'lm_raw.exr',L)
sc=bpy.context.scene; sc.render.resolution_x=sc.render.resolution_y=A; sc.render.resolution_percentage=100; sc.view_settings.view_transform='Raw'
ng=bpy.data.node_groups.new('clean','CompositorNodeTree'); sc.compositing_node_group=ng; ng.interface.new_socket('Image',in_out='OUTPUT',socket_type='NodeSocketColor')
i=ng.nodes.new('CompositorNodeImage'); src=bpy.data.images.load(H+'lm_raw.exr'); src.colorspace_settings.name='Non-Color'; i.image=src; d=ng.nodes.new('CompositorNodeDenoise'); o=ng.nodes.new('NodeGroupOutput'); ng.links.new(i.outputs[0],d.inputs[0]); ng.links.new(d.outputs[0],o.inputs[0])
for s in d.inputs:
    if s.name=='HDR': s.default_value=True
im=sc.render.image_settings; im.file_format='OPEN_EXR'; im.color_mode='RGB'; im.color_depth='16'; im.exr_codec='DWAB'; im.quality=95; sc.render.filepath=H+'out/Hall3_Light.exr'; sc.render.use_compositing=True
if not sc.camera: c=bpy.data.cameras.new('c'); q=bpy.data.objects.new('c',c); sc.collection.objects.link(q); sc.camera=q
sc.render.engine='CYCLES'; sc.cycles.samples=1
for q in list(bpy.data.objects):
    if q.type=='MESH': bpy.data.objects.remove(q)
bpy.ops.render.render(write_still=True); r=oiio.ImageInput.open(H+'out/Hall3_Light.exr'); b=r.read_image('float')[::-1]; r.close(); b=b.copy(); before=b.copy(); say('drum again, after the noise filter',round(float(round_(b,DR,2.4,.4)),3)); save(H+'out/Hall3_Light.exr',b,'dwab:95'); say('light picture',b.shape,'mean before',L.mean((0,1)).round(4),'after',b.mean((0,1)).round(4))
