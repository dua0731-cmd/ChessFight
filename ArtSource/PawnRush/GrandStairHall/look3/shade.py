# What keeps the sun off the residents: the hall's still parts as something cheap that only throws shadows. The picture's own
# surfaces have their sun baked; these stand a little inside the real shapes, so their hard shadows stay hidden in the baked ones.
#   below 25 m: the large flat faces, pushed into the stone, and the statues made coarse;
#   above 25 m (no one gets there): the whole roof as one mask on a plane square to the sun, far over the hall.
# blender -b --factory-startup --python shade.py -> out/Hall3_Shade.cfshade, out/Hall3_RoofMask.png
import bpy, numpy as np, json, struct, math, sys, time
from mathutils import Vector, Matrix
H=__import__('os').environ['LOOK3_WORK']; t0=time.time(); z=np.load(H+'hall_raw_sided.npz'); J=json.load(open(H+'hall_raw.json')); mats=J['mats']; objs=np.array(J['objs']); P=z['P'].astype('f8'); M=z['M'].astype(int); S=z['S']; name=np.array(mats)[M]
say=lambda *x: print('@@ %5.1f'%(time.time()-t0),*x,flush=True); SUN=np.array([-.441,-.792,-.421]); SUN/=np.linalg.norm(SUN); TOP=25.0
clear=np.isin(name,['M3_Pane','M3_PaneDome','M3_GlassStone','M3_Lamp','M3_Flame','M3_Banner']); c=P.mean(1); fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); L=np.linalg.norm(fn,axis=1); fn/=L[:,None]+1e-20; ar=L/2
# ---- the large flat faces: neighbours over an edge in one plane, as in b_build
# only those the sun strikes: a thin slab's underside, pushed in, would come out above it and shade it (the grate went dark so)
low=~clear&(c[:,1]<TOP)&(ar>1e-6)&(name!='M3_Statue')&((fn@-SUN)>.05); ix=np.nonzero(low)[0]; Q=P[ix]; n=fn[ix]; a=ar[ix]; m=M[ix]
k=np.round(Q.reshape(-1,3)*1024).astype(np.int64); k-=k.min(0); s=k.max(0)+1; W=np.unique((k[:,0]*s[1]+k[:,1])*s[2]+k[:,2],return_inverse=True)[1].reshape(-1,3); E=np.sort(np.concatenate([W[:,[0,1]],W[:,[1,2]],W[:,[2,0]]]),1); t=np.tile(np.arange(len(W)),3); key=E[:,0].astype(np.int64)*(W.max()+1)+E[:,1]; o=np.argsort(key,kind='stable'); same=np.nonzero(key[o][1:]==key[o][:-1])[0]; x,y=t[o[same]],t[o[same+1]]; ok=((n[x]*n[y]).sum(1)>.9995); x,y=x[ok],y[ok]; R=np.arange(len(Q))
while True:
    q=np.minimum(R[x],R[y]); old=R.copy(); np.minimum.at(R,R[x],q); np.minimum.at(R,R[y],q)
    while not (R[R]==R).all(): R=R[R]
    if (R==old).all(): break
r=np.unique(R,return_inverse=True)[1].ravel(); A=np.bincount(r,a); big=(A[r]>3.0)&(a>.02); per=np.bincount(r); F=Q[big]-n[big][:,None]*.18; say('large faces',int((A>3).sum()),'triangles',len(F))
# ---- the statues, their corners drawn together on a coarse grid and a hand's breadth inside
st=(name=='M3_Statue')&(ar>1e-7); V=P[st].reshape(-1,3); vn=np.repeat(fn[st],3,0)*np.repeat(ar[st],3)[:,None]; g=.42; k=np.floor(V/g).astype(np.int64); k-=k.min(0); s=k.max(0)+1; u,inv=np.unique((k[:,0]*s[1]+k[:,1])*s[2]+k[:,2],return_inverse=True); inv=inv.ravel(); cnt=np.bincount(inv); mean=np.stack([np.bincount(inv,V[:,i])/cnt for i in range(3)],1); nn=np.stack([np.bincount(inv,vn[:,i]) for i in range(3)],1); nn/=np.linalg.norm(nn,axis=1,keepdims=True)+1e-12; mean-=nn*.12; T=inv.reshape(-1,3); T=T[(T[:,0]!=T[:,1])&(T[:,1]!=T[:,2])&(T[:,2]!=T[:,0])]; key=np.sort(T,1); _,f=np.unique(key[:,0]*len(u)**2+key[:,1]*len(u)+key[:,2],return_index=True); G=mean[T[f]]; say('statues',int(st.sum()),'->',len(G))
tri=np.concatenate([F,G]).astype('f4')
# ---- the roof seen from the sun
hi=~clear&(c[:,1]>=TOP)&(ar>1e-7); Rf=P[hi]; right=np.cross([0,1.,0],-SUN); right/=np.linalg.norm(right); up=np.cross(-SUN,right); up/=np.linalg.norm(up); U=Rf@right; Vv=Rf@up; lo=np.array([U.min(),Vv.min()])-1; hi2=np.array([U.max(),Vv.max()])+1; size=hi2-lo; PX=4096; w=PX; h=int(math.ceil(PX*size[1]/size[0]/4)*4) if size[0]>=size[1] else PX
if size[1]>size[0]: h=PX; w=int(math.ceil(PX*size[0]/size[1]/4)*4)
far=float((Rf@(-SUN)).max())+20; say('roof triangles',len(Rf),'mask',w,'x',h,'over',size.round(1),'m')
sc=bpy.context.scene
for o_ in list(bpy.data.objects): bpy.data.objects.remove(o_)
B=np.stack([U,Vv,Rf@(-SUN)],-1).reshape(-1,3).astype('f4'); me=bpy.data.meshes.new('roof'); me.vertices.add(len(B)); me.vertices.foreach_set('co',B.ravel()); me.loops.add(len(B)); me.loops.foreach_set('vertex_index',np.arange(len(B),dtype='i4')); me.polygons.add(len(Rf)); me.polygons.foreach_set('loop_start',np.arange(0,len(B),3,dtype='i4')); me.polygons.foreach_set('loop_total',np.full(len(Rf),3,'i4')); me.update(calc_edges=True); ob=bpy.data.objects.new('roof',me); sc.collection.objects.link(ob)
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; cam.ortho_scale=float(max(size)); cam.clip_end=1000; cam.clip_start=.1; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); co.location=(*((lo+hi2)/2),far); sc.camera=co; cam.sensor_fit='HORIZONTAL' if size[0]>=size[1] else 'VERTICAL'
sc.render.engine='CYCLES'; sc.cycles.samples=16; sc.cycles.use_denoising=False; sc.cycles.max_bounces=0; sc.render.film_transparent=True; sc.render.resolution_x=w; sc.render.resolution_y=h; sc.render.resolution_percentage=100; pr=bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type='OPTIX'; pr.get_devices()
for d in pr.devices: d.use=d.type=='OPTIX'
sc.cycles.device='GPU'; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; sc.render.filepath=H+'roof_alpha.png'; bpy.ops.render.render(write_still=True)
im=bpy.data.images.load(H+'roof_alpha.png'); al=np.empty(w*h*4,'f4'); im.pixels.foreach_get(al); al=al.reshape(h,w,4)[...,3]; px=float(max(size))/PX; e=max(1,int(round(.14/px))); er=al.copy()
for _ in range(e):                                                              # a hand's breadth smaller all round
    q=er.copy()
    for ax in(0,1):
        for d in(-1,1): q=np.minimum(q,np.roll(er,d,ax))
    er=q
say('covered',al.mean().round(3),'made smaller',er.mean().round(3),'pixel',round(px,3),'m')
o2=bpy.data.images.new('m',w,h,alpha=False); buf=np.ones((h,w,4),'f4'); buf[...,:3]=er[...,None]; o2.colorspace_settings.name='Non-Color'; o2.pixels.foreach_set(buf.ravel()); o2.filepath_raw=H+'out/Hall3_RoofMask.png'; o2.file_format='PNG'; o2.save()
corner=[lo[0]*right+lo[1]*up-SUN*far,hi2[0]*right+lo[1]*up-SUN*far,hi2[0]*right+hi2[1]*up-SUN*far,lo[0]*right+hi2[1]*up-SUN*far]
q=np.array(corner,'f4'); open(H+'out/Hall3_Shade.cfshade','wb').write(b'CFS1'+struct.pack('<i',len(tri))+q.tobytes()+tri.reshape(-1).tobytes()); say('written',len(tri),'triangles and the mask; centre of the mask',q.mean(0).round(1))
