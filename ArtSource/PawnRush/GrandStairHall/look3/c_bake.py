# Bakes the light of the approved scene onto the game's mesh. blender -b --python c_bake.py -- [samples] [passes]
# light at corners: a copy of those triangles, each a little smaller and a hair above the surface, unseen by the rays;
# (-- 384 all M3_Statue : only that material's corners, kept as st_*.npy) light picture: the mesh itself. Three passes each: bounce (all lights), first light without the sun, the sun alone; and AO.
import bpy, sys, os, json, math, time, numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []; SPP=int(a[0]) if a else 256; ONLY=a[1].split(',') if len(a)>1 and a[1]!='all' else ['bounce','first','sun','ao']; PART=a[2] if len(a)>2 else None; H=__import__('os').environ['LOOK3_WORK']; TO=os.environ.get('OUT',H+'bake_keep/'); os.makedirs(TO,exist_ok=True); t0=time.time()
say=lambda *x: print('@@ %5.1f'%(time.time()-t0),*x,flush=True)
bpy.ops.wm.open_mainfile(filepath=__import__('os').environ['LOOK3_SCENE']); sc=bpy.context.scene
for o in list(bpy.data.objects):
    if o.type=='MESH' or o.name.startswith('cfill'): bpy.data.objects.remove(o)
z=np.load(H+'hall_mesh.npz'); J=json.load(open(H+'hall_mesh.json')); raw=np.load(H+'hall_raw.npz'); RJ=json.load(open(H+'hall_raw.json')); mats=J['mats']; ATLAS=J['atlas']; s=[0,2,1]
def grey(name,c):
    m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=.8; return m
way=grey('way',(.33,.315,.295)); SAME={'M3_PaneDome':'M3_Pane'}; low=grey('low carpet',(.34,.20,.19))       # the respawn floor's red would tint every wall: the picture had plain stone there
def tri(name,P,N,M=None,uv=None):
    T=len(P); V=P[:,s][...,s].reshape(-1,3).astype('f4'); me=bpy.data.meshes.new(name); me.vertices.add(T*3); me.vertices.foreach_set('co',V.ravel()); me.loops.add(T*3); me.loops.foreach_set('vertex_index',np.arange(T*3,dtype='i4')); me.polygons.add(T); me.polygons.foreach_set('loop_start',np.arange(0,T*3,3,dtype='i4')); me.polygons.foreach_set('loop_total',np.full(T,3,'i4'))
    if M is not None:
        for n in mats: me.materials.append(bpy.data.materials.get(SAME.get(n,n)) or way)
        me.materials.append(low); me.polygons.foreach_set('material_index',M.astype('i4'))
    if uv is not None: u=me.uv_layers.new(name='UVMap'); u.data.foreach_set('uv',uv[:,s].astype('f4').ravel())
    me.update(calc_edges=True); me.polygons.foreach_set('use_smooth',np.ones(T,'?')); me.normals_split_custom_set(N[:,s][...,s].reshape(-1,3).astype('f4')); o=bpy.data.objects.new(name,me); sc.collection.objects.link(o); return o
P,N,LM,LUV,M,RIM=z['P'],z['N'],z['LM'],z['LUV'],z['M'].astype(int).copy(),z['RIM']; carpet=mats.index('M3_Carpet'); M[(M==carpet)&(P[...,1].max(1)<-3.5)]=len(mats)
pane=np.isin(M,[mats.index(m) for m in('M3_Pane','M3_PaneDome','M3_Lamp','M3_Flame') if m in mats]); say('triangles',len(P),'flat',int(LM.sum()))
top=LM&~RIM; lay=np.isin(M,[mats.index(m) for m in('M3_InlayNavy','M3_InlayViolet','M3_InlayBrass') if m in mats]); q=top&~lay; flat=tri('flat',P[q],N[q],M[q],LUV[q]); q=~top&~lay; rest=tri('rest',P[q],N[q],M[q])
q=top&lay; inlay=tri('inlay',P[q],N[q],M[q],LUV[q])                          # a hair above the slab: seen by the rays it left a dark seam all round
# the corners' own copy
DEEP=PART=='deep'; PRE='vx' if PART is None else 'dp' if DEEP else 'st'
if DEEP: vx=np.concatenate([(lambda i,a_,l_: i[((a_<.12)|(l_<.06)).any(1)])(np.load(TO+p+'_index.npy'),np.load(TO+p+'_ao.npy')[...,0],np.load(TO+p+'_bounce.npy').astype('f4').mean(2)+np.load(TO+p+'_first.npy').astype('f4').mean(2)) for p in('vx','st')]); vx=np.unique(vx)
else: vx=np.nonzero(~top&~pane if PART is None else M==mats.index(PART))[0]
Q=P[vx]; c=Q.mean(1,keepdims=True); fn=np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); fn/=np.linalg.norm(fn,axis=1,keepdims=True)+1e-20; size=np.sqrt(np.maximum(np.linalg.norm(np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]),axis=1),1e-12))
Q2=Q+(c-Q)*(.45 if DEEP else .14)+(fn*np.clip(size*.02,.0004,.003)[:,None])[:,None]; cor=tri('corner',Q2,N[vx]); wm=bpy.data.materials.new('white'); wm.use_nodes=True; cor.data.materials.append(wm)
for k in('visible_camera','visible_diffuse','visible_glossy','visible_transmission','visible_volume_scatter','visible_shadow'): setattr(cor,k,False); setattr(inlay,k,False)
p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices()
for d in p.devices: d.use=d.type=='OPTIX'
sc.render.engine='CYCLES'; cy=sc.cycles; cy.device='GPU'; cy.use_denoising=False; cy.max_bounces=8; cy.diffuse_bounces=5; cy.glossy_bounces=3; cy.sample_clamp_indirect=6; cy.use_adaptive_sampling=False; sc.render.bake.use_selected_to_active=False; sc.render.bake.margin=0; sc.render.bake.use_clear=False; sc.render.bake.margin_type='EXTEND'; sc.render.use_persistent_data=True; cy.caustics_reflective=False; cy.caustics_refractive=False
sun=bpy.data.objects['sun']; others=[o for o in bpy.data.objects if o.type=='LIGHT' and o.name!='sun']; bg=[n for n in sc.world.node_tree.nodes if n.type=='BACKGROUND'][0]; e0=bg.inputs[1].default_value; say('lights',len(others),'sky',e0,'sun',sun.data.energy)
if sc.world.light_settings: sc.world.light_settings.distance=.30
imgs={}
def image(k):
    im=bpy.data.images.new('lm_'+k,ATLAS,ATLAS,alpha=False,float_buffer=True); im.colorspace_settings.name='Non-Color'; im.pixels.foreach_set(np.full(ATLAS*ATLAS*4,-1,'f4')); imgs[k]=im
    for m in list(bpy.data.materials):
        if not m.use_nodes or m.name=='white': continue
        nt=m.node_tree; n=nt.nodes.get('BAKE') or nt.nodes.new('ShaderNodeTexImage'); n.name='BAKE'; n.image=im
        for q in nt.nodes: q.select=False
        n.select=True; nt.nodes.active=n
    return im
def spread(a,n=5):                                                           # what is baked runs a few texels over its edge
    a=a.copy(); on=a[...,0]>=0; np.save(TO+'lm_mask.npy',on); say('covered',round(float(on.mean()),3)); a[~on]=0
    for _ in range(n):
        s=np.zeros_like(a); c=np.zeros(on.shape,'f4')
        for ax in(0,1):
            for d in(-1,1): m=np.roll(on,d,ax); s+=np.roll(a,d,ax)*m[...,None]; c+=m
        new=~on&(c>0); a[new]=s[new]/c[new][:,None]; on=on|new
    return a
def pick(o):
    for q in bpy.context.selected_objects: q.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active=o
def lights(k):
    sun.hide_render=k=='first'; bg.inputs[1].default_value=0 if k=='sun' else e0
    for o in others: o.hide_render=k=='sun'
SET={'bounce':dict(type='DIFFUSE',pass_filter={'INDIRECT'}),'first':dict(type='DIFFUSE',pass_filter={'DIRECT'}),'sun':dict(type='DIFFUSE',pass_filter={'DIRECT'}),'ao':dict(type='AO'),'near':dict(type='AO')}
MUL={'bounce':1.0,'first':1.0,'sun':.5,'ao':.5,'near':.25}; out={}
for k in ONLY:
    if sc.world.light_settings: sc.world.light_settings.distance=.035 if k=='near' else .30      # near: what touches it or lies over it
    lights(k); cy.samples=max(16,int(SPP*MUL[k])); im=image(k) if PART is None else None
    for o in(flat,inlay) if PART is None else (): pick(o); bpy.ops.object.bake(target='IMAGE_TEXTURES',use_clear=False,margin=0,**SET[k])
    say(k,'picture',cy.samples)
    if PART is None: px=np.empty(ATLAS*ATLAS*4,'f4'); im.pixels.foreach_get(px); np.save(TO+'lm_%s.npy'%k,spread(px.reshape(ATLAS,ATLAS,4)[...,:3]).astype('f2'))
    at=cor.data.color_attributes.new('b_'+k,'FLOAT_COLOR','CORNER'); cor.data.color_attributes.active_color=at; pick(cor); cy.samples*=2; bpy.ops.object.bake(target='VERTEX_COLORS',**SET[k]); v=np.empty(len(vx)*12,'f4'); cor.data.color_attributes['b_'+k].data.foreach_get('color',v); out[k]=v.reshape(-1,3,4)[:,s,:3].astype('f2'); say(k,'corners',cy.samples)
    np.save(TO+PRE+'_%s.npy'%k,out[k])
np.save(TO+PRE+'_index.npy',vx); say('done')
