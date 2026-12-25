"""Which bone each point of the new light bird follows."""
import sys; import where
import numpy as np, low2
from bodyset import st
from scipy.spatial import cKDTree
def head_colours(p): h=np.load('/tmp/b/head3.npz'); return h['oc'][p['old']]
def jaw(p):
    """0..1: how far a point of the head's skin goes with the lower beak."""
    v=p['v']; c=head_colours(p); gold=np.clip((125-c[:,2])/45,0,1); C=low2.CORNER; y,z=v[:,1]-C[1],v[:,2]-C[2]; up=p['upper'][1:-1]; lo=p['lower'][1:-1]
    # which side of the mouth: round the corner from the slit through the lower side (0 at the slit, 180 behind, 360 the upper side)
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import dijkstra
    f=p['f']; E=np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); E=np.unique(np.sort(E,1),axis=0); ln=np.linalg.norm(v[E[:,0]]-v[E[:,1]],axis=1); G=coo_matrix((np.r_[ln,ln],(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(len(v),len(v))).tocsr(); dl=dijkstra(G,indices=lo,min_only=True); du=dijkstra(G,indices=up,min_only=True)      # along the skin
    side=np.clip(.5+(du-dl)/.075,0,1)              # 1 below, 0 above, a soft step round the corners
    below=st(.0,1.,side); q=below*gold
    # the feathers under the chin give way a little
    gl=v[(gold>.6)&(below>.9)]; d=cKDTree(gl).query(v)[0]; cream=(1-gold)*.38*(1-st(0,.085,d))*st(.55,1.,side)
    # nothing over the corners of the mouth: the crease round the upper beak is as far from the one lip as from the other along the skin, and came up over the beak as it opened
    return np.maximum(q,cream)*(1-st(-.005,.03,z))
