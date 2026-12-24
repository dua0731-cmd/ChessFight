import sys; sys.path.insert(0,'/tmp/w3')
import look as LK, studio as ST, numpy as np
from PIL import Image
d='/tmp/new/body'; v,f,uv,n=LK.load(d); print(v.min(0),v.max(0))
# GLB: front +X, up Y. here: x the bird's left, y back, z up  (bird faces -y): forward +X -> -y ; up Y -> z ; its left = forward x ... 
T=np.array([[0,0,-1.],[-1,0,0],[0,1,0]]); print('det',np.linalg.det(T)); v=v@T.T; n=n@T.T; v-=(v.max(0)+v.min(0))/2; tex=np.asarray(Image.open(d+'/tex0.jpg').convert('RGB')).astype(np.float32); np.savez('/tmp/new/body_v.npz',v=v,f=f,uv=uv,n=n)
V=[((0,-3.2,.0),(0,0,.0),105),((3.2,0,0),(0,0,0),105),((0,3.2,0),(0,0,0),105),((1.9,-2.5,.35),(0,0,.0),105),((-2.0,2.4,.7),(0,0,0),105),((.55,-2.2,.42),(.0,-.1,.30),190)]
ims=[Image.fromarray(ST.shot(v,f,uv,n,tex,*q,(900,900))) for q in V]
ST.captioned(ims,['앞','왼쪽','뒤','비스듬히 앞','비스듬히 뒤','얼굴'],3,'/tmp/new/body_board.jpg')
