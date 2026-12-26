"""The clean kangaroo / elephant (R1121, 2026-12-26), step 2: on clean_low.py's meshes, the old skin's weights, fresh UVs and maps
baked from the cleaned original (the colours from the shape they were painted on), the kangaroo's sack rounder; the rig, its FBX.
    blender -b --factory-startup --python clean_maps.py -- kangaroo|elephant <work folder> <folder the animal's files go to>"""
import sys,os,math,bpy,bmesh,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; which,d,OUT=a[0],a[1]+'/',a[2]+'/'; sys.argv=sys.argv[:1]; roo=which=='kangaroo'; sys.dont_write_bytecode=True
R=os.environ.get('RM_ANIMALS',os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..')))+'/'
sys.path[:0]=[R+'elephant',R+'kangaroo']; import rm_anim_elephant as E, rm_kangaroo_pouch as K
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import clean_weights as CW
bpy.context.preferences.filepaths.save_version=0
NAME='Kangaroo' if roo else 'Elephant'; TEX=OUT+'textures/'; os.makedirs(TEX,exist_ok=True); SEG=64
for f in os.listdir(TEX):
    if f.endswith('_before_1225.png'): os.remove(TEX+f)      # (K.old_map keeps the maps without the sack there)
E.NAME=NAME; E.PREFIX='RM_'+NAME; E.TEXDIR=TEX
if roo: E.SRC_DIR=os.path.join(E.MODELS,'tripo','kangaroo')
rf=R+which+'/rm_anim_%s'%which; bpy.ops.wm.open_mainfile(filepath=rf+'_before_1226.blend' if os.path.exists(rf+'_before_1226.blend') else rf+'.blend')
old=bpy.data.objects[NAME]; arm=next(m.object for m in old.modifiers if m.type=='ARMATURE')
with bpy.data.libraries.load(d+'low.blend') as (f,t): t.objects=[NAME,'Kangaroo hi' if roo else 'elephant hi']
low,hi=t.objects; S=bpy.context.scene
for o in (low,hi): S.collection.objects.link(o)
# ---- weights: from the skin that lies there now
names=[g.name for g in old.vertex_groups]; om=old.data; P=np.array([v.co[:] for v in om.vertices]); W=np.zeros((len(P),len(names)))
for v in om.vertices:
    for g in v.groups: W[v.index,g.group]=g.weight
om.calc_loop_triangles(); T=np.array([t.vertices[:] for t in om.loop_triangles])
body=np.ones(len(P),bool)
if roo:       # the sack is a closed piece of its own
    par=np.arange(len(P))
    while True:
        n=par.copy(); m=n[T].min(1)
        for k in range(3): np.minimum.at(n,T[:,k],m)
        if (n==par).all(): break
        par=n
    ids,c=np.unique(par,return_counts=True); body=par==ids[c.argmax()]
    seg0=(np.sum(~body)-2)//17; assert seg0*17+2==np.sum(~body),np.sum(~body)
BT=T[body[T].all(1)]; bv=BVHTree.FromPolygons([tuple(p) for p in P],[tuple(map(int,q)) for q in BT])
me=low.data; co=E.coords(me); nr=E.normals(me); NW=np.zeros((len(co),len(names))); far=np.zeros(len(co))
for i in range(len(co)):
    p,n=Vector(co[i]),Vector(nr[i]); q,fn,fi,dist=bv.find_nearest(p); far[i]=dist
    if fn.dot(n)<.3:
        c=[(h[3]+.12*(1-h[1].dot(n)),h) for h in bv.find_nearest_range(p,max(.12,dist*1.6))]
        if c: q,fn,fi,dist=min(c,key=lambda x:x[0])[1]
    a_,b_,c_=P[BT[fi]]; v0,v1,v2=b_-a_,c_-a_,np.array(q)-a_
    d00,d01,d11,d20,d21=v0@v0,v0@v1,v1@v1,v2@v0,v2@v1; den=max(d00*d11-d01*d01,1e-14); u=(d11*d20-d01*d21)/den; w=(d00*d21-d01*d20)/den
    k=np.clip([1-u-w,u,w],0,1); NW[i]=(k/k.sum())@W[BT[fi]]
print('WEIGHTS from the old skin: furthest %.3f m, 99%% %.3f, over 2 cm %d of %d'%(far.max(),np.percentile(far,99),(far>.02).sum(),len(far)))
hc=names.index('head'); NW/=NW.sum(1,keepdims=True); ed=E.edges(me); tr=[i for i,n in enumerate(names) if n.startswith('trunk')]; still=(NW[:,hc]>.995)|(NW[:,tr].sum(1)>.05)|(NW[:,[i for i,n in enumerate(names) if n.startswith(('toe','hand','ear','ball'))]].sum(1)>.02)|(co[:,2]<.45)
mo=np.load(d+'motion.npz'); mn=list(mo['names']); MO=np.tile(np.eye(4),(len(mo['M']),len(names),1,1))
for i,n in enumerate(names):
    if n in mn: MO[:,i]=mo['M'][:,mn.index(n)]
q_=max(float(np.linalg.norm(np.array(arm.matrix_world@arm.data.bones[n].head_local)-mo['rest'][mn.index(n)])) for n in mn); assert q_<1e-3,q_
still=(NW[:,hc]>.995)|(NW[:,tr].sum(1)>.05)|(NW[:,[i for i,n in enumerate(names) if n.startswith(('toe','hand','ear','ball'))]].sum(1)>.02)|(co[:,2]<(.75 if roo else 1.1))
NW=CW.smooth(NW,co,ed,8 if roo else 4,still)      # (the old skin's coarse steps of weight show on a finer one)
NW=CW.fit4(NW,co,MO,ed,6 if roo else 8); E.write_weights(low,names,NW)
pk=lambda w:{n:round(float(w[:,i].max()),2) for i,n in enumerate(names)}; po,pn=pk(W),pk(NW); print('WEAKEST',[(n,po[n],pn[n]) for n in names if pn[n]<.4 or pn[n]<po[n]-.15])
# ---- maps
while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
me.uv_layers.new(name='UVMap'); E.activate(low); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.004,area_weight=0.,correct_aspect=True,scale_to_bounds=False); bpy.ops.object.mode_set(mode='OBJECT')
E.fix_uv_overlaps(low); L=me.uv_layers.active.data; uv=np.empty(len(me.loops)*2,np.float32); L.foreach_get('uv',uv); uv=uv.reshape(-1,2)
if roo: uv*=.8/uv.max(); L.foreach_set('uv',uv.ravel())       # a strip kept free for the sack
old.hide_render=True; low.hide_render=False; hi.hide_render=False
sc=S; sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=8; bk=sc.render.bake; bk.use_selected_to_active=True; bk.use_cage=True; bk.cage_extrusion=0.; bk.max_ray_distance=0.; bk.margin=16; bk.margin_type='EXTEND'; bk.use_clear=True
_,hn=E.wire(hi,'hi',E.load_maps()); nt=hi.data.materials[0].node_tree; N=nt.nodes.new; ln=nt.links.new; emit=N('ShaderNodeEmission')
def attr(n):
    q=N('ShaderNodeAttribute'); q.attribute_name=n; return q.outputs['Fac']
def ramp(x,p,q):
    m=N('ShaderNodeMapRange'); m.interpolation_type='SMOOTHSTEP'; ln(x,m.inputs['Value']); m.inputs['From Min'].default_value=p; m.inputs['From Max'].default_value=q; return m.outputs[0]
def mix(f,a,b):
    m=N('ShaderNodeMix'); m.data_type='RGBA'; ln(f,m.inputs[0]); ln(a,m.inputs[6]) if hasattr(a,'links') else setattr(m.inputs[6],'default_value',a); ln(b,m.inputs[7]) if hasattr(b,'links') else setattr(m.inputs[7],'default_value',b); return m.outputs[2]
lin=lambda c:tuple((x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4) for x in c)+(1.,)
CREAM,BROWN,ROUGH=np.array([.941,.690,.408]),np.array([.639,.318,.118]),.969       # the old pouch's (K.old_look)
sub=N('ShaderNodeMath'); sub.operation='SUBTRACT'; sub.inputs[0].default_value=1.; ln(attr('calm'),sub.inputs[1]); nm=next(n for n in nt.nodes if n.type=='NORMAL_MAP'); ln(sub.outputs[0],nm.inputs['Strength'])
col,rgh=hn['tex']['basecolor'].outputs[0],hn['tex']['roughness'].outputs[0]
hc=E.coords(hi.data); hx,hy,hz=hc.T; rgb=E.vertex_rgb(hi.data,E.source_maps()['basecolor']); ov=np.empty(len(hc),np.float32); hi.data.attributes['over'].data.foreach_get('value',ov)
if roo:
    ORANGE=np.median(rgb[(np.abs(hx)>.48)&(np.abs(hx)<.7)&(hz>1.3)&(hz<1.85)&(hy<.35)&(ov<.02)],0); print('THIGH',ORANGE.round(3))
    k=ramp(attr('over'),.12,.34); col=mix(k,col,mix(ramp(attr('side'),-.010,.010),lin(CREAM),lin(ORANGE))); rgh=mix(k,rgh,(ROUGH,)*3+(1.,))
else:
    skin,brown=[np.median(rgb[(ov>p)&(ov<q)],0) for p,q in ((-.32,-.16),(.12,.45))]; print('TAIL skin',skin.round(3),'tuft',brown.round(3))
    o=attr('over'); col=mix(ramp(o,-.32,-.14),col,mix(ramp(o,-.008,.008),lin(skin),mix(ramp(o,.10,.18),lin(brown),col)))
lm=bpy.data.materials.new('bake'); lm.use_nodes=True; tg=lm.node_tree.nodes.new('ShaderNodeTexImage'); lm.node_tree.nodes.active=tg; me.materials.clear(); me.materials.append(lm)
spot=np.where(hz>3.3,hy<-.82,1.) if roo else np.where((hz>3.05)&(hy<-2.2),0.,1.)      # where stray texels are taken out: not at the eyes and the brows
if roo:
    dk=(hz<.35)&(hy<.4)&(rgb.mean(1)<.5); yb=np.percentile(hy[dk],50); print('TOES dark to y',np.percentile(hy[dk],[5,50,95]).round(2)); toe=(hz<.35)&(hy<yb)
if roo:       # the cream that shows between the toes
    ta=hi.data.attributes.new('toe','FLOAT','POINT'); ta.data.foreach_set('value',toe.astype(np.float32)); bw=N('ShaderNodeRGBToBW'); ln(col,bw.inputs[0]); mu=N('ShaderNodeMath'); mu.operation='MULTIPLY'; ln(attr('toe'),mu.inputs[0]); ln(ramp(bw.outputs[0],.14,.22),mu.inputs[1]); col=mix(mu.outputs[0],col,lin(np.median(rgb[dk],0)))
sa=hi.data.attributes.new('spot','FLOAT','POINT'); sa.data.foreach_set('value',spot.astype(np.float32)); spt=attr('spot')
clean=E.coords(hi.data); raw=np.empty(len(clean)*3,np.float32); hi.data.attributes['raw'].data.foreach_get('vector',raw); raw=raw.reshape(-1,3); baked={}
def arr(im):
    A=np.empty(im.size[0]*im.size[1]*4,np.float32); im.pixels.foreach_get(A); return A.reshape(im.size[1],im.size[0],4)
for key,size,cs in (('basecolor',2048,'sRGB'),('roughness',1024,'Non-Color'),('normal',2048,'Non-Color'),('spot',1024,'Non-Color')):
    E.set_coords(hi.data,clean if key=='normal' else raw); hi.data.update(); cage=E.bake_cage(hi,low); bk.cage_object=cage
    im=bpy.data.images.new('RM_%s %s'%(NAME,key),size,size,alpha=False,float_buffer=key=='spot'); im.colorspace_settings.name=cs; tg.image=im
    if key=='normal': ln(hn['bsdf'].outputs[0],hn['out'].inputs['Surface'])
    else: ln({'basecolor':col,'roughness':rgh,'spot':spt}[key],emit.inputs['Color']); ln(emit.outputs[0],hn['out'].inputs['Surface'])
    E.activate(low,hi); bpy.ops.object.bake(type='NORMAL' if key=='normal' else 'EMIT',normal_space='TANGENT'); baked[key]=im; bpy.data.objects.remove(cage)
# specks: texels far darker than the middle of those round them (rays that ended in a fold), and rays that met nothing
A_=arr(baked['basecolor']); lum=A_[...,:3].mean(2); lu8=(lum*255).astype(np.uint8); st=np.stack([np.roll(lu8,(y*5,x*5),(0,1)) for y in range(-3,4) for x in range(-3,4)]); st.partition(24,axis=0); med=st[24]/255.; del st
sp_=np.repeat(np.repeat(arr(baked['spot'])[...,0],2,0),2,1); print('SPOT attr 0:',int((spot<.5).sum()),'of',len(spot),'map 0 share %.3f'%(sp_<.5).mean(),np.unique(sp_.round(1),return_counts=True)); bad=(med>.05)&(lum<med*.62)&(sp_>.5); g=bad.copy()
for _ in range(2): g|=np.roll(g,1,0)|np.roll(g,-1,0)|np.roll(g,1,1)|np.roll(g,-1,1)
B_=A_.copy(); w=(~g).astype(np.float32)
for q in range(60):       # filled in from round it
    if not (g&(w==0)).any(): break
    s_=sum(np.roll(B_*w[...,None],s,ax) for s,ax in ((1,0),(-1,0),(1,1),(-1,1))); c=sum(np.roll(w,s,ax) for s,ax in ((1,0),(-1,0),(1,1),(-1,1))); new=(w==0)&(c>0); B_[new]=s_[new]/c[new][:,None]; w[new]=1
np.save(d+'albedo_raw.npy',(A_[...,:3]*255).astype(np.uint8)); print('SPECKS',int(bad.sum()),'texels, filled',int(g.sum())); B_[...,3]=1; np.save(d+'specks.npy',g); baked['basecolor'].pixels.foreach_set(B_.ravel())
for key,kind in (('basecolor','Albedo'),('roughness','Roughness'),('normal','Normal')):
    im=baked[key]; im.filepath_raw=TEX+'RM_%s_%s.png'%(NAME,kind); im.file_format='PNG'; im.save(); im.name='RM_%s_%s'%(NAME,kind)
E.wire(low,'RM_'+NAME+'_new',baked)
# ---- the sack: as it was (rm_kangaroo_pouch.py), more round
if roo:
    for g_ in ('pouch','pouch_lip','pouch_l','pouch_r','pouch_floor'): assert g_ in names
    K.SEG=seg0; R0,_=K.sack(); kd=BVHTree  # the old sack's weights, ring by ring
    SV=np.nonzero(~body)[0]; SP=P[SV]; WR=np.zeros((17,seg0,len(names))); off=0.
    for r in range(17):
        D=np.linalg.norm(SP[None]-R0[r][:,None],axis=2); j=D.argmin(1); off=max(off,D.min(1).max()); WR[r]=W[SV[j]]
    print('SACK old rings found within %.4f m, segments'%off,seg0); K.SEG=SEG; Rn,kind=K.sack(); M=len(Rn); WN=np.zeros((M,SEG,len(names)))
    x=np.arange(SEG)*seg0/SEG; i0=x.astype(int); fr=(x-i0)[None,:,None]; WN=WR[:,i0%seg0]*(1-fr)+WR[:,(i0+1)%seg0]*fr
    WN=E.limit_normalize(WN.reshape(-1,len(names)),4).reshape(M,SEG,-1); wm=[W[SV[np.linalg.norm(SP-np.array(c),axis=1).argmin()]] for c in ((0,K.CY,K.FLOOR-K.WALL-.004),(0,K.CY,K.FLOOR))]
    x0,y0,w,h=block=K.free_block(uv.reshape(-1,3,2)); print('SACK block',np.round(np.array(block)*2048))
    s0=np.linalg.norm(Rn[0]-np.array([0,K.CY,K.FLOOR-K.WALL]),axis=1).mean(); s1=np.linalg.norm(Rn[-1]-np.array([0,K.CY,K.FLOOR]),axis=1).mean(); prof=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(Rn,axis=0),axis=2).mean(1))]); vv=(s0+prof)/(s0+prof[-1]+s1); pad=6/2048
    # round the rim by length, not by angle, on the map (its corners are not stretched)
    place=lambda j,v:(x0+pad+(w-2*pad)*j/SEG,y0+pad+(h-2*pad)*v)
    bm=bmesh.new(); bm.from_mesh(me); dl,ul=bm.verts.layers.deform.verify(),bm.loops.layers.uv.active
    def vert(p,ws):
        v=bm.verts.new(p)
        for i,x_ in enumerate(ws):
            if x_>.004: v[dl][i]=float(x_)
        return v
    sv=[[vert(Rn[r][j],WN[r][j]) for j in range(SEG)] for r in range(M)]; mo,mi=vert((0,K.CY,K.FLOOR-K.WALL-.004),wm[0]),vert((0,K.CY,K.FLOOR),wm[1])
    def face(vs,ps):
        f=bm.faces.new(vs); f.smooth=True
        for l,p in zip(f.loops,ps): l[ul].uv=p
    for j in range(SEG):
        jj=(j+1)%SEG
        for r in range(M-1): face((sv[r][j],sv[r][jj],sv[r+1][jj],sv[r+1][j]),(place(j,vv[r]),place(j+1,vv[r]),place(j+1,vv[r+1]),place(j,vv[r+1])))
        face((mo,sv[0][jj],sv[0][j]),(place(j+.5,0),place(j+1,vv[0]),place(j,vv[0]))); face((mi,sv[-1][j],sv[-1][jj]),(place(j+.5,1),place(j,vv[-1]),place(j+1,vv[-1])))
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]); bm.to_mesh(me); bm.free(); me.update()
# ---- in the old one's place
coll=old.users_collection[0]; par_=old.parent; mpi=old.matrix_parent_inverse.copy(); mw=old.matrix_world.copy()
bpy.data.objects.remove(old); bpy.data.meshes.remove(om); q=hi.data; bpy.data.objects.remove(hi); bpy.data.meshes.remove(q)
S.collection.objects.unlink(low); coll.objects.link(low); low.parent=par_; low.matrix_parent_inverse=mpi; low.matrix_world=mw
for m in list(low.modifiers): low.modifiers.remove(m)
m=low.modifiers.new('Armature','ARMATURE'); m.object=arm; low.name=low.data.name=NAME; nm_=low.data.materials[0]
for x_ in list(bpy.data.materials):
    if x_!=nm_: bpy.data.materials.remove(x_)
nm_.name='RM_'+NAME
for n in ('calm','over','side','raw','fill','spot','toe'):
    if n in me.attributes: me.attributes.remove(me.attributes[n])
bpy.data.orphans_purge(do_recursive=True)
if roo: K.TEX=TEX; K.paint(block,vv,kind,(CREAM,BROWN,ROUGH))
blend=OUT+'rm_anim_%s.blend'%which; print('RESULT',nm_.name,'tris',E.tris(low.data),'verts',len(me.vertices),'groups',len(low.vertex_groups),'most bones a vertex',max(len(v.groups) for v in me.vertices))
bpy.ops.wm.save_as_mainfile(filepath=blend,relative_remap=False)
if roo: K.NPZ=OUT+'roo_rig.npz'; K.FBX=OUT+'Kangaroo_rig.fbx'; K.dump(low,arm); K.export(low,arm)
else: E.HERE=OUT; E.stage_export()
print('SAVED')
