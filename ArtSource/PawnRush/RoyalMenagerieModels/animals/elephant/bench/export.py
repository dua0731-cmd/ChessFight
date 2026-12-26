import bpy, sys, os, struct, math
import numpy as np
from mathutils import Matrix, Vector
args = sys.argv[sys.argv.index("--")+1:]
fbx, tex, out = args
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx, automatic_bone_orientation=False, use_anim=True)
bpy.context.scene.render.fps = 30
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
print("ARM", arm.name, arm.matrix_world, [(m.name, len(m.data.vertices)) for m in meshes])
for a in bpy.data.actions: print("ACTION", a.name, tuple(a.frame_range))
S = Matrix(((-1,0,0,0),(0,0,1,0),(0,-1,0,0),(0,0,0,1)))
F = Matrix.Diagonal((-1,1,1,1))
def U(m):   # Blender world matrix of a bone -> Unity world matrix (scale off)
    l,r,s = m.decompose()
    return S @ (Matrix.Translation(l) @ r.to_matrix().to_4x4()) @ F
bones = list(arm.data.bones)
idx = {b.name:i for i,b in enumerate(bones)}
f = open(out,'wb')
def s_(x): b=x.encode(); f.write(struct.pack('<i',len(b))); f.write(b)
def mat(m):
    f.write(struct.pack('<12f', *[m[r][c] for r in range(3) for c in range(4)]))
f.write(struct.pack('<i',len(bones)))
rest=[]
for b in bones:
    m = U(arm.matrix_world @ b.matrix_local); rest.append(m)
    s_(b.name); f.write(struct.pack('<i', idx[b.parent.name] if b.parent else -1)); mat(m)
    t=m.to_translation(); print("BONE %-12s %-12s (%.3f %.3f %.3f)"%(b.name,b.parent.name if b.parent else '-',t.x,t.y,t.z))
me = max(meshes,key=lambda o:len(o.data.vertices)); d=me.data
img = bpy.data.images.load(tex); W,H=img.size; px=np.array(img.pixels[:],dtype=np.float32).reshape(H,W,4)
col=np.zeros((len(d.vertices),3)); cnt=np.zeros(len(d.vertices)); uv=d.uv_layers.active.data
for lp in d.loops:
    u,v=uv[lp.index].uv; x=int(u%1*(W-1)); y=int(v%1*(H-1)); col[lp.vertex_index]+=px[y,x,:3]; cnt[lp.vertex_index]+=1
col/=np.maximum(cnt,1)[:,None]
f.write(struct.pack('<i',len(d.vertices)))
gn={g.index:g.name for g in me.vertex_groups}
for v in d.vertices:
    p = S @ (me.matrix_world @ v.co)
    gs = sorted([(g.weight, idx[gn[g.group]]) for g in v.groups if gn[g.group] in idx and g.weight>0],reverse=True)[:4]
    tot=sum(g[0] for g in gs) or 1; gs=[(w/tot,i) for w,i in gs]+[(0,0)]*(4-len(gs))
    f.write(struct.pack('<3f',*p)); f.write(struct.pack('<4i',*[g[1] for g in gs])); f.write(struct.pack('<4f',*[g[0] for g in gs])); f.write(struct.pack('<3f',*col[v.index]))
d.calc_loop_triangles()
f.write(struct.pack('<i',len(d.loop_triangles)))
for t in d.loop_triangles:
    a,b_,c=t.vertices; f.write(struct.pack('<3i',a,c,b_))
acts=[a for a in bpy.data.actions if 'AN_Elephant' in a.name]
f.write(struct.pack('<i',len(acts)))
sc=bpy.context.scene
for a in acts:
    arm.animation_data_create(); arm.animation_data.action=a
    if hasattr(arm.animation_data,'action_slot') and a.slots: arm.animation_data.action_slot=a.slots[0]
    f0,f1=a.frame_range; n=int(round(f1-f0))+1
    s_(a.name.split('|')[-1]); f.write(struct.pack('<i',n))
    for k in range(n):
        sc.frame_set(int(f0)+k)
        W_=[U(arm.matrix_world @ arm.pose.bones[b.name].matrix) for b in bones]
        for i,b in enumerate(bones):
            L = (W_[idx[b.parent.name]].inverted() @ W_[i]) if b.parent else W_[i]
            l,q,_=L.decompose(); f.write(struct.pack('<7f',l.x,l.y,l.z,q.x,q.y,q.z,q.w))
f.close(); print("WROTE",out,os.path.getsize(out))
