"""where every place of its right side has its twin on the left: across the middle line, the legs bone by bone, then settled on the skin"""
import sys; exec(open(__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226/fields2.py').read().split("r,g,bl=C.T; X,Y,Z=V.T")[0])
import json,bpy; from mathutils import Vector; from mathutils.bvhtree import BVHTree
bpy.ops.wm.open_mainfile(filepath=S+'tiger_uv.blend'); ob=bpy.data.objects['Tiger']; rig=bpy.data.objects['Tiger rig']; me=ob.data; part=np.zeros(len(me.polygons),int); me.attributes['part'].data.foreach_get('value',part); LP=np.array([v.co for v in me.vertices]); names=[g.name for g in ob.vertex_groups]; W=np.zeros((len(LP),len(names)))
for v in me.vertices:
    for q in v.groups: W[v.index,q.group]=q.weight
lt=np.array([p.vertices[:] for p in me.polygons if part[p.index]==0]); lt_=BVHTree.FromPolygons(LP.tolist(),lt.tolist()); DW=np.zeros((len(V),len(names)),np.float32)
for i,x in enumerate(V.tolist()):
    c,_,f,_=lt_.find_nearest(x); d=1/(np.linalg.norm(LP[lt[f]]-np.array(c),axis=1)+1e-4); DW[i]=(W[lt[f]]*(d/d.sum())[:,None]).sum(0)
DW=diff(DW,.02); log('weights')
B=rig.data.bones; fl=lambda v:Vector((-v.x,v.y,v.z)); tail=sorted((b for b in B if b.name.startswith('tail')),key=lambda b:b.head_local.y); ay=[b.head_local.y for b in tail]+[tail[-1].tail_local.y]; axx=[b.head_local.x for b in tail]+[tail[-1].tail_local.x]; mid=np.interp(V[:,1],[ay[0]-.01]+ay,[0.0]+axx); plain=np.stack([2*mid-V[:,0],V[:,1],V[:,2]],1)
Q=np.zeros_like(V); 
for i,k in enumerate(names):
    w=DW[:,i:i+1]
    if k.endswith('_r') and k[:-1]+'l' in names and not k.startswith('ear'):
        m,o=B[k],B[k[:-1]+'l']; d1,d2=fl(m.tail_local-m.head_local),o.tail_local-o.head_local; R_=np.array(d1.rotation_difference(d2).to_matrix())*(d2.length/d1.length); Q+=w*((plain-np.array(fl(m.head_local)))@R_.T+np.array(o.head_local))
    else: Q+=w*plain
side=V[:,0]-mid; Q=plain+(Q-plain)*ease((np.abs(side)-.03)/.21)[:,None] if 'ease' in globals() else plain+(Q-plain)*(np.clip((np.abs(side)-.03)/.21,0,1)**2*(3-2*np.clip((np.abs(side)-.03)/.21,0,1)))[:,None]
good=V[T][:,:,0].max(1)>-.03; gt=T[good]; tree=BVHTree.FromPolygons(V.tolist(),gt.tolist()); gn=np.cross(V[gt[:,1]]-V[gt[:,0]],V[gt[:,2]]-V[gt[:,0]]); gn/=np.maximum(np.linalg.norm(gn,axis=1,keepdims=True),1e-15); mn=vn*[-1,1,1]
idx=np.flatnonzero(side<0.0); move=np.zeros_like(V)
def onto(p,n):
    c,_,f,d=tree.find_nearest(Vector(p))
    if gn[f]@n<.3:
        b=[x for x in tree.find_nearest_range(Vector(p),d+.06) if gn[x[2]]@n>.45]
        if b: c,_,f,d=min(b,key=lambda x:x[3])
    return np.array(c),gn[f]@n,d
for lap in range(3):
    got=np.zeros_like(V); sure=np.full(len(V),1e-3)
    for i in idx[::3]:
        c,ag,_d=onto(Q[i]+move[i],mn[i]); got[i]=c-Q[i]; sure[i]=max(.02,ag)*np.exp(-(np.linalg.norm(got[i])/.08)**2)+1e-3
    sure[idx]=np.where(np.isin(idx,idx[::3]),sure[idx],0); s=diff(np.concatenate([got*sure[:,None],sure[:,None]],1),.05); move=s[:,:3]/np.maximum(s[:,3:],1e-6); log('lap',lap,'left to go',np.round(np.quantile([onto(Q[i]+move[i],mn[i])[2] for i in idx[::200]],[.5,.9,.99]),4).tolist())
Q=Q+move
for i in idx: Q[i]=onto(Q[i],mn[i])[0]
Q[side>=0]=V[side>=0]; q2=np.stack([steady(diff(Q[:,k],.030)) for k in range(3)],1); far=np.linalg.norm(np.diff(Q[np.stack([a,b],1)],axis=1)[:,0],axis=1)/np.maximum(np.linalg.norm(V[a]-V[b],axis=1),1e-5); log('stretch along the map',np.round(np.quantile(far[(side[a]<0)&(side[b]<0)],[.5,.9,.99,.999]),2))
off=np.maximum(0,1-np.abs(side)/.03)[:,None]; Q=np.where(side[:,None]<0,q2,Q)
f=dict(np.load(S+'fields.npz')); f['twin']=Q.astype(np.float32); f['mirrored']=(side<0).astype(np.float32); f['side']=side.astype(np.float32)
full=BVHTree.FromPolygons(V.tolist(),T.tolist()); cb=f['cream_b'].copy()
for i in idx:
    c,_,t,_=tree.find_nearest(Vector(Q[i])); t=gt[t]; A,B_,C_=V[t]; v0,v1,v2=B_-A,C_-A,np.array(c)-A; d00,d01,d11,d20,d21=v0@v0,v0@v1,v1@v1,v2@v0,v2@v1; de=max(d00*d11-d01*d01,1e-20); y=min(max((d11*d20-d01*d21)/de,0),1); z=min(max((d00*d21-d01*d20)/de,0),1); cb[i]=f['cream_b'][t[0]]*(1-y-z)+f['cream_b'][t[1]]*y+f['cream_b'][t[2]]*z
f['cream_t']=steady(diff(cb,.016)); np.savez(S+'fields.npz',**f); log('saved')
