"""skin.npz + the rig file -> the tiger with its mouth, the old teeth and tongue, the weights carried over"""
import sys,json,numpy as np; S=sys.argv[sys.argv.index('--')+1]; sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226'); sys.dont_write_bytecode=True
D=__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'
sys.path.insert(0,D)
import bpy,bmesh; from mathutils import Vector; from mathutils.bvhtree import BVHTree
import rm_anim_lib as L; import sculpt as K; from sdf import *
log=lambda *a:print(*a,flush=True)
SRC=D+'rm_anim_tiger.blend' if not __import__('os').path.exists(D+'rm_anim_tiger_before_1226.blend') else D+'rm_anim_tiger_before_1226.blend'
bpy.ops.wm.open_mainfile(filepath=SRC)
old,rig=bpy.data.objects['Tiger'],bpy.data.objects['Tiger rig']; sh=json.loads(bpy.context.scene['shape'])
G=K.load(); phi=lambda p:K.phi(G,np.asarray(p,np.float32))
def grad(p,e=.004):
    p=np.asarray(p,np.float32); g=np.stack([phi(p+np.float32(e)*v)-phi(p-np.float32(e)*v) for v in np.eye(3)],1); return g/np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-9)
# ---- the old tiger
om=old.data; O=L.vco(om); oskin,opart,ojaw=L.mouth_parts(om); names=[g.name for g in old.vertex_groups]; col={n:i for i,n in enumerate(names)}
OW=np.zeros((len(O),len(names)))
for v in om.vertices:
    for g in v.groups: OW[v.index,g.group]=g.weight
ends=np.flatnonzero(oskin&(ojaw>=0)&(np.abs(ojaw-.5)<1e-3)); cl=float(O[ends[O[ends,0]>0],1].max()); cr=float(O[ends[O[ends,0]<0],1].max())
E0=O[ends[O[ends,0]>0]],O[ends[O[ends,0]<0]]; log('old corners',cl,cr,'line corner',sh['corner'],[np.round(e,3).tolist() for e in E0])
lipn=int((oskin&(ojaw>=0)).sum())
# ---- the skin
z=dict(np.load(S+'/work/skin.npz')); v0=z['v'].copy()                     # laid on the sculpt as it is now (the paws were smoothed after the skin was)
for _ in range(4): z['v']=z['v']-grad(z['v'])*np.clip(phi(z['v']),-.004,.004)[:,None]
mv=np.linalg.norm(z['v']-v0,axis=1); log('skin laid on the sculpt: moved most %.4f'%mv.max(),'off it %.5f'%np.abs(phi(z['v'])).max()); me=bpy.data.meshes.new('Tiger'); me.from_pydata(z['v'],[],z['t']); ob=bpy.data.objects.new('Tiger new',me); bpy.context.scene.collection.objects.link(ob)
me.polygons.foreach_set('use_smooth',np.ones(len(me.polygons),bool))
# ---- the mouth: L.cut_mouth with each side's own corner, where the old cut ended
ly,lz=np.array(sh['lip_y']),np.array(sh['lip_z']); CX=(cl+.014,cr+.014)
class Side:                                                                   # y_corner that depends on the side of the edge asked about
    pass
import inspect,types
src=inspect.getsource(L.cut_mouth).replace("return v.co.y < y_corner and","return v.co.y < (y_corner[0] if v.co.x > 0 else y_corner[1]) and")
ns=dict(L.__dict__); exec(src,ns); cut=ns['cut_mouth']
# the lip line on: straight past its last point
XM,BD=float(.12*sh['scale']),float(.03*sh['scale'])
up,lo,nb=cut(ob,ly,lz,CX,XM,BD); P=L.vco(me); log('lips',len(up),'corners',np.round(P[up[0]],3),np.round(P[up[-1]],3),'old lip verts',lipn)
corner=sh['corner']; lzc=float(np.interp(corner,ly,lz)); throat=(0.0,corner+.035*sh['scale'],lzc-.004*sh['scale'])
L.build_pocket(ob,up,lo,throat,rings=4,reach=.93,dome=.04,dip=.03)
# ---- the old teeth and tongue, as they are
bm=bmesh.new(); bm.from_mesh(me); jl,pl,fl=bm.verts.layers.float['jaw'],bm.verts.layers.float['pal'],bm.faces.layers.int['part']
OT=O.copy(); tv=np.unique(np.concatenate([list(p.vertices) for p in om.polygons if opart[p.index] in(2,3)])); q=phi(O[tv]); b=q>-.003; OT[tv[b]]-=grad(O[tv[b]])*(q[b]+.003)[:,None]; log('tooth roots and tongue edge tucked in:',int(b.sum()),'verts by up to %.4f m'%(q[b]+.003).max() if b.any() else '')
opal=np.zeros(len(O)); om.attributes['pal'].data.foreach_get('value',opal); mp={}
for p in om.polygons:
    if opart[p.index] in(L.PART_TEETH,L.PART_TONGUE):
        vs=[]
        for i in p.vertices:
            if i not in mp: v=bm.verts.new(OT[i]); v[jl]=ojaw[i]; v[pl]=opal[i]; mp[i]=v
            vs.append(mp[i])
        f=bm.faces.new(vs); f[fl]=int(opart[p.index]); f.smooth=True
bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3],quad_method='SHORT_EDGE')
# a skin vertex the cut passed by a hair's breadth becomes the lip's own (or it stretches to a needle when the mouth opens)
wm={}
for v in bm.verts:
    if v[jl]<-.5 and v.link_faces and all(f[fl]==0 for f in v.link_faces):
        o=[(e.calc_length(),e.other_vert(v)) for e in v.link_edges if e.other_vert(v)[jl]>=0]
        if o:
            l,t=min(o,key=lambda x:x[0]); side_=[x for x in o if x[0]<.004]
            if l<.004: wm[v]=t
bmesh.ops.weld_verts(bm,targetmap=wm)
log('skin vertices let into the lip line',len(wm))
bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]); tw={}                      # two faces back to back in the pocket: neither is wanted
for f in bm.faces: tw.setdefault(frozenset(f.verts),[]).append(f)
tw=[f for v in tw.values() if len(v)>1 for f in v]; bmesh.ops.delete(bm,geom=tw,context='FACES_ONLY'); log('faces back to back taken out',len(tw))
bm.verts.index_update(); keep={i:v.index for i,v in mp.items()}; bm.to_mesh(me); bm.free(); me.update()
P=L.vco(me); skin,part,jaw=L.mouth_parts(me)
# outside the closed skin?  phi says it at once
pv=np.zeros(len(P),int)
for p in me.polygons: pv[list(p.vertices)]=np.maximum(pv[list(p.vertices)],part[p.index])
f=phi(P); 
for k,n in((1,'pocket'),(2,'teeth'),(3,'tongue')): m=(pv==k)&~skin; log(n,int(m.sum()),'verts, nearest to coming out: %.4f m inside'%(-f[m].max()))
# ---- weights: the nearest place on the old skin of the same lip side
ot=[list(p.vertices) for p in om.polygons if opart[p.index]==0]; ot=[[t[0],t[i],t[i+1]] for t in ot for i in range(1,len(t)-1)]
tree=BVHTree.FromPolygons([tuple(x) for x in O],ot); ot=np.array(ot); W=np.zeros((len(P),len(names))); far=np.zeros(len(P))
nn=grad(P)
on=np.cross(O[ot[:,1]]-O[ot[:,0]],O[ot[:,2]]-O[ot[:,0]]); on/=np.maximum(np.linalg.norm(on,axis=1,keepdims=True),1e-12)
for i in np.flatnonzero(skin):
    c,_,t,dist=tree.find_nearest(Vector(P[i]))
    if on[t]@nn[i]<.2:                                                       # the other side of a thin lock or ear: the nearest that faces the same way
        b=[x for x in tree.find_nearest_range(Vector(P[i]),dist+.05) if on[x[2]]@nn[i]>.35]
        if b: c,_,t,dist=min(b,key=lambda x:x[3])
    a,b,c3=O[ot[t]]; v0,v1,v2=b-a,c3-a,np.array(c)-a; d00,d01,d11,d20,d21=v0@v0,v0@v1,v1@v1,v2@v0,v2@v1; den=d00*d11-d01*d01
    y,w=((d11*d20-d01*d21)/den,(d00*d21-d01*d20)/den) if den>1e-16 else (0,0); W[i]=(1-y-w)*OW[ot[t][0]]+y*OW[ot[t][1]]+w*OW[ot[t][2]]; far[i]=dist
W=np.clip(W,0,None); W[skin]/=W[skin].sum(1,keepdims=True)
log('old skin to new: median %.4f 99%% %.4f max %.4f at %s'%(np.median(far[skin]),np.quantile(far[skin],.99),far[skin].max(),np.round(P[skin][far[skin].argmax()],2)))
lip=skin&(jaw>=0); side=L.gate(P[:,0],-.04,.04); jw=L.jaw_rule(P,sh['lip_y'],sh['lip_z'],cl)*side+L.jaw_rule(P,sh['lip_y'],sh['lip_z'],cr)*(1-side); cy=cl*side+cr*(1-side)
front=skin&(P[:,1]<cy-.03)&(P[:,2]>.75)
J,H=col['jaw'],col['head']
def rules(W):
    W[front]=0; W[front,J]=jw[front]; W[front,H]=1-jw[front]
    W[lip]=0; W[lip,J]=jaw[lip]; W[lip,H]=1-jaw[lip]
    return W
def limit(W): 
    np.put_along_axis(W,np.argsort(-W,axis=1)[:,4:],0,axis=1); W[W<.01]=0; return W/np.maximum(W.sum(1,keepdims=True),1e-9)
E=np.array([e.vertices[:] for e in me.edges]); E=E[skin[E[:,0]]&skin[E[:,1]]]
def smooth(W,k,n,fixed):
    dg=np.bincount(E.ravel(),minlength=len(W)).astype(float)
    for _ in range(n):
        s=np.zeros_like(W); np.add.at(s,E[:,0],W[E[:,1]]); np.add.at(s,E[:,1],W[E[:,0]]); w=W+k*(s/np.maximum(dg,1)[:,None]-W)*(dg>0)[:,None]; W=np.where(fixed[:,None],W,w)
    return W
W=rules(W); W=smooth(W,.5,3,~skin|lip|front); W=limit(W)
# the mouth's pieces: their own jaw value; the pocket behind the corner its nearest skin's share (as rm_anim_tiger.py does)
inner=~skin; jin=np.clip(jaw,0,1); sk=np.flatnonzero(skin); from mathutils.kdtree import KDTree
kd=KDTree(len(sk)); [kd.insert(P[i],int(i)) for i in sk]; kd.balance()
pk=np.flatnonzero(inner&(pv==1)); near=np.array([kd.find(P[i])[1] for i in pk]); g=L.gate(P[pk,1]-cy[pk],-.04,.02); jin[pk]=jin[pk]*(1-g)+W[near,J]*g
W[inner]=0; W[inner,J]=jin[inner]; W[inner,H]=1-jin[inner]
inv={v:k for k,v in keep.items()}; 
for n,o in inv.items(): W[n]=OW[o]
W=limit(W)
for i,n in enumerate(names): vg=ob.vertex_groups.new(name=n); [vg.add([int(j)],float(W[j,i]),'REPLACE') for j in np.flatnonzero(W[:,i]>0)]
log('weights: most bones',int((W>0).sum(1).max()),'sum',W.sum(1).min(),W.sum(1).max(),'bones without a vertex over .05:',[n for i,n in enumerate(names) if W[:,i].max()<.05])
# ---- normals: the sculpt's own on the skin (the closed lips one surface), the mouth's pieces their own
mn=np.zeros((len(P),3)); 
for p in me.polygons:
    if part[p.index]: 
        for v in p.vertices: mn[v]+=np.array(p.normal)*p.area
mn/=np.maximum(np.linalg.norm(mn,axis=1,keepdims=True),1e-12)
me.normals_split_custom_set([tuple(nn[v] if part[p.index]==0 else mn[v]) for p in me.polygons for v in p.vertices])
# ---- in the old one's place
ob.parent=rig; ob.matrix_parent_inverse=old.matrix_parent_inverse.copy(); m=ob.modifiers.new('Armature','ARMATURE'); m.object=rig; mat=om.materials[0]
bpy.data.objects.remove(old); ob.name='Tiger'; me.name='Tiger'; me.materials.append(mat)
log('tris',L.tris(me),'verts',len(me.vertices),'open edges',sum(1 for k in np.unique(np.sort(np.array([[p.vertices[i],p.vertices[(i+1)%len(p.vertices)]] for p in me.polygons for i in range(len(p.vertices))])),axis=0,return_counts=True)[1] if k==1) if False else '')
bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=S+'/work/tiger_mesh.blend')
