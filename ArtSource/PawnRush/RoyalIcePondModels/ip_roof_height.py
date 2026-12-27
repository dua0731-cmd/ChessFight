# Top-down height of the pavilion's roof as the model draws it (roof, crown snow, eave snow - not the rails, sleepers,
# finial), 320 x 320 cells of 4 cm over 12.8 m round its middle: unsigned 16 bit, 0 .. 8 m over the ice; 0 = nothing there.
import bpy, sys, struct
from mathutils import Vector
from mathutils.bvhtree import BVHTree
root=sys.argv[sys.argv.index('--')+1]; out=sys.argv[sys.argv.index('--')+2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=root+'/Assets/Resources/RoyalIcePond/Models/Z2/ip_z2_pavilion.fbx')
vs=[];fs=[]
for o in bpy.data.objects:
    if o.type!='MESH' or not any(k in o.name for k in ('pavilion roof','crown snow','eave snow')): continue
    n=len(vs); vs+=[o.matrix_world@v.co for v in o.data.vertices]; fs+=[[n+i for i in p.vertices] for p in o.data.polygons]
t=BVHTree.FromPolygons(vs,fs); N=320; d=12.8/N; b=bytearray(); hit=0; prof={}
for j in range(N):
    for i in range(N):
        x=-6.4+(i+.5)*d; y=-6.4+(j+.5)*d
        h=t.ray_cast(Vector((x,64+y,9)),Vector((0,0,-1)))[0]
        z=h.z if h else 0; hit+=bool(h)
        b+=struct.pack('<H',int(max(0,min(65535,round(z/8*65535)))))
        r=(x*x+y*y)**.5
        if h: prof.setdefault(int(r*10),[]).append(z)
open(out,'wb').write(b); print('HITS',hit)
for k in sorted(prof): print('R',k/10,round(min(prof[k]),3),round(sum(prof[k])/len(prof[k]),3),round(max(prof[k]),3),len(prof[k]))
