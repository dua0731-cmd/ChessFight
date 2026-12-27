# After a_collect and the visibility run: turns the roof parts that were inside out, gives the game's spiral way its own materials,
# names the dome's panes, and notes how thin each glazing bar is. blender -b --factory-startup --python a2_finish.py -- [turn]
import numpy as np, json, sys, time
from mathutils.bvhtree import BVHTree
from mathutils import Vector
H=__import__('os').environ['LOOK3_WORK']; a=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []; t0=time.time()
z=np.load(H+'hall_raw.npz'); A={k:z[k].copy() for k in z.files}; J=json.load(open(H+'hall_raw.json')); mats=J['mats']; objs=np.array(J['objs']); P,N,UV,M,S,G=(A[k] for k in('P','N','UV','M','S','G'))
def mid(n):
    if n not in mats: mats.append(n)
    return mats.index(n)
if 'turn' in a:
    seen=np.fromfile(H+'seen.bin',dtype=np.uint8); roof=('Rib_a','RibGold','Vault_','Lun_','Crown_beam','Ridge','Dome_glass','Dome_mull','South','Side wall','Gallery','Gate barrel','Gate collar','Gable','Barrel','Clerestory','Foyer roof','Entrance roof','Lamella')
    f=(seen==2)&np.array([n.startswith(roof) for n in objs])[S]
    for k in('P','N','UV','G'): A[k][f]=A[k][f][:,::-1]*(-1 if k=='N' else 1)
    print('@@ turned',int(f.sum()))
fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); fn/=np.linalg.norm(fn,axis=1,keepdims=True)+1e-20
g=np.array([m.startswith('GHOST') for m in mats])[M]                          # the way: chessboard on top, gilt where its edge is rounded off, stone at its sides
M[g&(fn[:,1]>.985)]=mid('M3_Way'); M[g&(fn[:,1]>.02)&(fn[:,1]<=.985)]=mid('M3_Gold'); M[g&(fn[:,1]<=.02)]=mid('M3_Stone')
d=np.array([n=='Dome_glass' for n in objs])[S]; M[d]=mid('M3_PaneDome'); print('@@ way',int(g.sum()),'dome panes',int(d.sum()))
q=np.nonzero(M==mats.index('M3_Mullion'))[0]; V=P[q].reshape(-1,3); T=[(3*i,3*i+1,3*i+2) for i in range(len(q))]; tree=BVHTree.FromPolygons([tuple(v) for v in V],T); c=P[q].mean(1); w=np.full(len(q),.05,'f4')
for i in range(len(q)):
    n=Vector(fn[q[i]]); h=tree.ray_cast(Vector(c[i])-n*.0005,-n,.8)
    if h[0] is not None: w[i]=max(h[3]/2,.004)
UV[q,:,0]=w[:,None]; UV[q,:,1]=0; print('@@ bars',len(q),'half width',np.percentile(w,[5,25,50,75,95]).round(3))
np.savez(H+'hall_raw.npz',**A); J['mats']=mats; json.dump(J,open(H+'hall_raw.json','w')); print('@@ done %.1f s'%(time.time()-t0))
