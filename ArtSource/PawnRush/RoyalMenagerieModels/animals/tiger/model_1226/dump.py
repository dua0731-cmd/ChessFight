import bpy,sys,json,numpy as np
S=sys.argv[sys.argv.index('--')+1]
D=__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'
def dump(o,name):
    me=o.data; me.calc_loop_triangles()
    v=np.array([o.matrix_world@x.co for x in me.vertices]); t=np.array([x.vertices for x in me.loop_triangles]); tl=np.array([x.loops for x in me.loop_triangles])
    d=dict(v=v,t=t,n=np.array([x.vector for x in me.corner_normals])[tl],tp=np.array([x.polygon_index for x in me.loop_triangles]))
    if me.uv_layers: d['uv']=np.array([x.uv for x in me.uv_layers[0].data])[tl]
    for a in me.attributes:
        if a.name in('part','jaw','pal'):
            z=np.zeros(len(a.data)); a.data.foreach_get('value',z); d[a.name]=z; print(a.name,a.domain,np.unique(z)[:12])
    if o.vertex_groups:
        W=np.zeros((len(v),len(o.vertex_groups)),np.float32)
        for x in me.vertices:
            for g in x.groups: W[x.index,g.group]=g.weight
        d['W']=W; d['names']=np.array([g.name for g in o.vertex_groups])
    np.savez(S+'/'+name,**d); print(name,len(v),len(t))
bpy.ops.wm.open_mainfile(filepath=D+('rm_anim_tiger_before_1226.blend' if __import__('os').path.exists(D+'rm_anim_tiger_before_1226.blend') else 'rm_anim_tiger.blend'))
low=bpy.data.objects['Tiger']; rig=bpy.data.objects['Tiger rig']
print('attrs',[(a.name,a.domain,a.data_type) for a in low.data.attributes],[m.name for m in low.data.materials],[(m.name,m.type) for m in low.modifiers],low.parent)
print('imgs',[(i.name,i.size[:],i.filepath) for i in bpy.data.images])
sh=json.loads(bpy.context.scene['shape']); J=json.loads(bpy.context.scene['joints'])
B={b.name:dict(h=list(b.head_local),t=list(b.tail_local),p=b.parent.name if b.parent else None,d=b.use_deform) for b in rig.data.bones}
json.dump(dict(shape=sh,joints=J,bones=B),open(S+'/shape.json','w'))
print({k:(v if not isinstance(v,list) else '..') for k,v in sh.items()})
for k,b in B.items(): print(k,[round(x,3) for x in b['h']],[round(x,3) for x in b['t']])
dump(low,'low.npz')
bpy.ops.wm.open_mainfile(filepath=S+'/work/tiger_shape.blend')
hi=bpy.data.objects['Tiger hi']; dump(hi,'hi.npz')
