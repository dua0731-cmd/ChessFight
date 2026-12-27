import bpy,sys,numpy as np; S=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.open_mainfile(filepath=S+'/work/tiger_uv.blend'); me=bpy.data.objects['Tiger'].data; part=np.zeros(len(me.polygons),int); me.attributes['part'].data.foreach_get('value',part); jaw=np.zeros(len(me.vertices)); me.attributes['jaw'].data.foreach_get('value',jaw)
from collections import defaultdict; d=defaultdict(list)
for p in me.polygons: d[tuple(sorted(p.vertices))].append(p.index)
for k,v in d.items():
    if len(v)>1 or len(set(k))<3: print('double',k,v,[part[i] for i in v],[me.polygons[i].area for i in v],[tuple(round(c,3) for c in me.vertices[i].co) for i in k],[jaw[i] for i in k])
e=defaultdict(int)
for p in me.polygons:
    for k in p.edge_keys: e[k]+=1
print('edges used by >2',[(k,n,[round(c,3) for c in me.vertices[k[0]].co]) for k,n in e.items() if n>2][:10],'open',sum(1 for n in e.values() if n==1),'tiny faces',[(p.index,part[p.index],p.area) for p in me.polygons if p.area<2e-8][:10])
print(len(me.polygons)); import copy; m=me.copy(); print('validate',m.validate(verbose=True),len(m.polygons))
