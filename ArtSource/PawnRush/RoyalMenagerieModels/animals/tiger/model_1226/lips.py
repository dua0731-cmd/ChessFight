import bpy,sys,numpy as np; S=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.open_mainfile(filepath=S+'/work/tiger_uv.blend'); me=bpy.data.objects['Tiger'].data; j=np.zeros(len(me.vertices)); me.attributes['jaw'].data.foreach_get('value',j); part=np.zeros(len(me.polygons),int); me.attributes['part'].data.foreach_get('value',part)
sk=np.zeros(len(j),bool)
for p in me.polygons:
    if part[p.index]==0: sk[list(p.vertices)]=True
up=[v for v in range(len(j)) if sk[v] and (abs(j[v])<1e-4 or abs(j[v]-.5)<1e-3)]; U=set(up); nb={v:[] for v in up}
for e in me.edges:
    a,b=e.vertices
    if a in U and b in U: nb[a].append(b); nb[b].append(a)
st=[v for v in up if abs(j[v]-.5)<1e-3]; print('corners',st,[len(nb[v]) for v in st]); ch=[max(st,key=lambda v:me.vertices[v].co.x)]; seen=set(ch)
while True:
    c=[v for v in nb[ch[-1]] if v not in seen]
    if not c: break
    c.sort(key=lambda v:(me.vertices[v].co-me.vertices[ch[-1]].co).length); ch.append(c[0]); seen.add(c[0])
P=np.array([me.vertices[v].co for v in ch]); print(len(ch),P[0],P[-1]); np.save(S+'/work/lips.npy',P)
