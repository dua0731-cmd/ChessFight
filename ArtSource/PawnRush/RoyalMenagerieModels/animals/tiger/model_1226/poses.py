"""old and new skin over every clip: soles, stretch, the mouth, how far apart"""
import bpy,sys,numpy as np; S=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.open_mainfile(filepath=S+'/work/clips_both.blend'); rig=bpy.data.objects['Tiger rig']; O,N=bpy.data.objects['Tiger old'],bpy.data.objects['Tiger']; sc=bpy.context.scene
def info(o):
    me=o.data; part=np.zeros(len(me.polygons),int); me.attributes['part'].data.foreach_get('value',part); names=[g.name for g in o.vertex_groups]; W=np.zeros((len(me.vertices),len(names)))
    for v in me.vertices:
        for g in v.groups: W[v.index,g.group]=g.weight
    P=np.array([v.co for v in me.vertices]); E=np.array([e.vertices[:] for e in me.edges]); sk=np.zeros(len(P),bool)
    for p in me.polygons:
        if part[p.index]==0: sk[list(p.vertices)]=True
    E=E[sk[E[:,0]]&sk[E[:,1]]]; T=np.array([p.vertices[:] for p in me.polygons if part[p.index]==0 and len(p.vertices)==3]); return dict(P=P,W=W,names=names,E=E,sk=sk,T=T,L=np.linalg.norm(P[E[:,0]]-P[E[:,1]],axis=1))
I={k:info(o) for k,o in (('old',O),('new',N))}
def skin(i,M): return sum(i['W'][:,j:j+1]*((np.c_[i['P'],np.ones(len(i['P']))]@M[n].T)[:,:3]) for j,n in enumerate(i['names']))
out={}
for t in rig.animation_data.nla_tracks: t.mute=True
for t in rig.animation_data.nla_tracks:
    t.mute=False; st=t.strips[0]; w=[]
    for f in range(int(st.frame_start),int(st.frame_end)+1,1 if st.frame_end<40 else 2):
        sc.frame_set(f); M={b.name:np.array(rig.pose.bones[b.name].matrix@b.matrix_local.inverted()) for b in rig.data.bones if b.use_deform}
        r=[f]
        for k in ('old','new'):
            i=I[k]; Q=skin(i,M); e=np.linalg.norm(Q[i['E'][:,0]]-Q[i['E'][:,1]],axis=1)/i['L']; a=lambda q:np.linalg.norm(np.cross(q[i['T'][:,1]]-q[i['T'][:,0]],q[i['T'][:,2]]-q[i['T'][:,0]]),axis=1); n0=np.cross(i['P'][i['T'][:,1]]-i['P'][i['T'][:,0]],i['P'][i['T'][:,2]]-i['P'][i['T'][:,0]])
            r+=[Q[i['sk'],2].min(),np.quantile(e,.999),e.max(),np.quantile(e,.001)]
        w.append(r)
    w=np.array(w); out[t.name]=w; print('%-22s lowest skin old %.4f new %.4f  biggest difference %.4f | stretch 99.9%% old %.2f new %.2f, most old %.2f new %.2f, least old %.2f new %.2f at %d'%(t.name,w[:,1].min(),w[:,5].min(),np.abs(w[:,1]-w[:,5]).max(),w[:,2].max(),w[:,6].max(),w[:,3].max(),w[:,7].max(),w[:,4].min(),w[:,8].min(),w[w[:,6].argmax(),0])); t.mute=True
np.savez(S+'/work/poses.npz',**out)
