# After a2_finish: what the walk through the hall still showed. The rail the landing no longer has goes; the bands between a floor and the
# moulding below it, and the gap before the gallery, are closed; and every face is asked whether there is open air behind it (a wall one sheet
# thick, to be drawn from both sides) or the inside of something. blender -b --factory-startup --python a3_open.py   -> hall_raw.npz/.json, tris.bin, sheet.bin
import bpy, numpy as np, json, time
from mathutils.bvhtree import BVHTree
from mathutils import Vector
H=__import__('os').environ['LOOK3_WORK']; t0=time.time(); say=lambda *x: print('@@ %5.1f'%(time.time()-t0),*x,flush=True)
z=np.load(H+'hall_raw_r14.npz'); A={k:z[k].copy() for k in z.files}; J=json.load(open(H+'hall_raw_r14.json')); mats=J['mats']; objs=J['objs']; P,N,M,S=(A[k] for k in('P','N','M','S')); say({k:(v.shape,str(v.dtype)) for k,v in A.items()})
on=np.array(objs)[S]; mn=np.array(mats)[M]; c=P.mean(1)
gone=(on=='Balustrades')&(c[:,1]>7.9)&(c[:,1]<9.6)&(c[:,2]>64.5)&(c[:,2]<67.5)&(np.abs(c[:,0])<16); say('rail that is not there any more',int(gone.sum()))
A={k:v[~gone] for k,v in A.items()}; P,N,M,S=(A[k] for k in('P','N','M','S')); on=np.array(objs)[S]; mn=np.array(mats)[M]
# The way's foot was shortened since the approved scene was built (GrandStairHallBuilder.SpiralFootNorth): beyond it one falls. Its floor of
# slabs ends there too, the old foot's moulding goes (the game's own two runs are there), and so does the plain top that lay on the slabs.
NORTH=68.39
def cut(A,sel,at):
    z_=A['P'][:,:,2]; whole=~sel|(z_.max(1)<=at+1e-4); cross=np.nonzero(sel&(z_.min(1)<at-1e-4)&(z_.max(1)>at+1e-4))[0]; add={k:[] for k in A}
    per=[k for k in A if A[k].ndim>=2 and A[k].shape[1]==3]
    for t in cross:
        poly=[]
        for i in range(3):
            j=(i+1)%3; a,b=z_[t,i],z_[t,j]
            if a<=at: poly.append((i,i,0.))
            if (a<=at)!=(b<=at): poly.append((i,j,(at-a)/(b-a)))
        for q in range(1,len(poly)-1):
            for k in A: add[k].append(np.stack([A[k][t,i]*(1-w)+A[k][t,j]*w for i,j,w in(poly[0],poly[q],poly[q+1])]) if k in per else A[k][t])
    out={k:np.concatenate([v[whole],np.array(add[k]).astype(v.dtype).reshape((-1,)+v.shape[1:])]) for k,v in A.items()}; return out,whole,len(add['P'])
n_=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); n_/=np.linalg.norm(n_,axis=1,keepdims=True)+1e-20; c=P.mean(1)
off=(on=='Spiral_foot moulding')|((on=='game:Spiral foot')&(n_[:,1]>.9)&(c[:,1]>7.9)); sel=(on=='B3_Spiral/Marble_floor')&(P[:,:,0].max(1)<15.7)&(P[:,:,1].min(1)>7.5)&(P[:,:,1].max(1)<8.3)&(P[:,:,2].min(1)>63); say('old foot: moulding and plain top',int(off.sum()),'slab faces',int(sel.sum()))
seen_=np.fromfile(H+'seen_r14.bin',np.uint8)[~gone][~off]; A={k:v[~off] for k,v in A.items()}; A,whole,k_=cut(A,sel[~off],NORTH); seen_=np.concatenate([seen_[whole],np.full(k_,1,np.uint8)]); say('left after the cut',len(A['P']),'cut faces',k_)
P,N,M,S=(A[k] for k in('P','N','M','S')); on=np.array(objs)[S]; mn=np.array(mats)[M]
fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); ar=np.linalg.norm(fn,axis=1); fn/=ar[:,None]+1e-20; ar/=2
new=[]                                                                     # (4 corners, normal, material, name)
u=np.nonzero((mn=='M3_Under')&(np.abs(fn[:,1])<.2)&(ar>1e-4))[0]; k=0
for t in u:
    p=P[t]; top=p[:,1].max(); e=np.nonzero(p[:,1]>top-.004)[0]
    if len(e)!=2: continue
    a,b=p[e[0]],p[e[1]]; d=b-a; w=np.hypot(d[0],d[2])
    if w<.02 or top-p[:,1].min()<.05: continue
    n=np.array([fn[t][0],0,fn[t][2]]); n/=np.linalg.norm(n); o=n*.004; hi,lo=top+.027,max(top-.16,p[:,1].min())
    q=[np.array([a[0],lo,a[2]])+o,np.array([b[0],lo,b[2]])+o,np.array([b[0],hi,b[2]])+o,np.array([a[0],hi,a[2]])+o]
    if np.cross(q[1]-q[0],q[2]-q[0])@n<0: q=q[::-1]
    new.append((q,n,'M3_Stone','Floor band')); k+=1
say('bands under floors',k,'tops at',sorted({round(float(q[0][2][1]),2) for q in new}))
g=[np.array(v,float) for v in((-8.02,15.80,120.992),(8.02,15.80,120.992),(8.02,15.972,120.992),(-8.02,15.972,120.992))]; n=np.array([0,0,-1.]); g=g if np.cross(g[1]-g[0],g[2]-g[0])@n>0 else g[::-1]; new.append((g,n,'M3_Gold','Floor band'))
# the steps down at the exit have faces to the north, seen by whoever turns round in the court; and the slot before the porch is closed
for zz,lo,hi in((152.3,15.75,15.996),(152.8,15.5,15.746),(153.3,15.25,15.496),(153.8,15.0,15.246)):
    q=[np.array(v,float) for v in((-6,lo,zz),(6,lo,zz),(6,hi,zz),(-6,hi,zz))]; n=np.array([0,0,1.]); q=q if np.cross(q[1]-q[0],q[2]-q[0])@n>0 else q[::-1]; new.append((q,n,'M3_Stone','Exit risers'))
for x0,x1 in((-20.,-6.),(6.,20.)):
    q=[np.array(v,float) for v in((x0,0,-.004),(x1,0,-.004),(x1,0,.066),(x0,0,.066))]; n=np.array([0,1.,0]); q=q if np.cross(q[1]-q[0],q[2]-q[0])@n>0 else q[::-1]; new.append((q,n,'M3_Polished','Porch sill'))
# marble between the gratings at the top of the stair, and the slots of 2 to 8 cm where the dark plate showed between two floors
strips=[]
for i,x in enumerate((-4.,0.,4.)): strips.append((x-.2,x+.2,50.998,52.046,7.9994,'M3_Floor','Stair top strips',.137+.31*i))
for x0,x1,z0,z1,y in((-7.,7.,12.08,12.15,-.004),(-7.8,7.8,51.995,52.06,7.996),(-6.2,6.2,128.93,129.01,15.996)): strips.append((x0,x1,z0,z1,y,'M3_Polished','Floor slots',0.))
for x0,x1,z0,z1,y,m,o,i in strips:
    q=[np.array(v,float) for v in((x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1))]; n=np.array([0,1.,0]); q=q if np.cross(q[1]-q[0],q[2]-q[0])@n>0 else q[::-1]; new.append((q,n,m,o,i))
for name in('Floor band','Exit risers','Porch sill','Stair top strips','Floor slots'):
    if name not in objs: objs.append(name)
X=[]; 
for q,n,m,o,*i_ in new:
    for t in((0,1,2),(0,2,3)): X.append((np.array([q[i] for i in t]),n,mats.index(m),objs.index(o),i_[0] if i_ else 0.))
K=len(X); add=dict(P=np.array([x[0] for x in X]),N=np.repeat(np.array([x[1] for x in X])[:,None],3,1),M=np.array([x[2] for x in X]),S=np.array([x[3] for x in X]),I=np.array([x[4] for x in X]))
for k_,v in A.items():
    q=add.get(k_); 
    if q is None: q=add['P'] if k_=='G' else np.zeros((K,)+v.shape[1:])
    A[k_]=np.concatenate([v,q.astype(v.dtype)])
P,N,M,S=(A[k] for k in('P','N','M','S')); T=len(P); mn=np.array(mats)[M]; say('triangles',T)
# ---- open air behind it?
me=bpy.data.meshes.new('h'); me.vertices.add(T*3); me.vertices.foreach_set('co',P.astype('f4').ravel()); me.loops.add(T*3); me.loops.foreach_set('vertex_index',np.arange(T*3,dtype='i4')); me.polygons.add(T); me.polygons.foreach_set('loop_start',np.arange(0,T*3,3,dtype='i4')); me.update(calc_edges=True)
ob=bpy.data.objects.new('h',me); bpy.context.scene.collection.objects.link(ob); dg=bpy.context.evaluated_depsgraph_get(); tree=BVHTree.FromObject(ob,dg); say('tree')
fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); ar=np.linalg.norm(fn,axis=1); fn/=ar[:,None]+1e-20; ar/=2; clear=np.isin(mn,['M3_Pane','M3_PaneDome','M3_GlassStone'])
seen=np.concatenate([seen_,np.full(K,1,np.uint8)]); ask=np.nonzero(((ar>.004)|((seen>=2)&(ar>2e-5)))&~clear)[0]; say('asked',len(ask))
r=np.random.default_rng(1); D=r.normal(size=(9,3)); D/=np.linalg.norm(D,axis=1,keepdims=True); share=np.zeros(T,'f4'); cen=P.mean(1)
for t in ask:
    n=-fn[t]; o=cen[t]+n*.004; good=0
    for d in D:
        v=n*1.15+d; v/=np.linalg.norm(v); q=Vector(o); w=Vector(v)
        for hop in range(4):                                               # through glass
            h=tree.ray_cast(q,w,120.)
            if h[0] is None or not clear[h[2]]: break
            q=h[0]+w*.003
        if h[0] is None: good+=1
        elif float(fn[h[2]]@v)<0: good+=1
    share[t]=good/len(D)
sheet=share>.6; say('sheets',int(sheet.sum()),'area %.0f'%ar[sheet].sum())
a=np.bincount(S[sheet],ar[sheet],len(objs)); c=np.bincount(S[sheet],minlength=len(objs)); say(' | '.join('%s %d %.0f'%(objs[i],c[i],a[i]) for i in np.argsort(-a)[:60]))
np.savez(H+'hall_raw.npz',**A); json.dump(J,open(H+'hall_raw.json','w')); P.astype('f4').tofile(H+'tris.bin'); sheet.astype(np.uint8).tofile(H+'sheet.bin'); np.save(H+'sheet_share.npy',share); say('done')
