"""First look at the generated body: what colour each point has, where the pieces meet."""
import sys; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']; import work
import numpy as np, tone as TN
from PIL import Image
z=np.load('/tmp/new/body_v.npz'); v=z['v']*1.645/.98120*1.36; f=z['f']; uv=z['uv']; n=z['n']
T=np.asarray(Image.open('/tmp/new/body/tex0.jpg').convert('RGB')); H=T.shape[0]; x=np.clip((uv[:,0]*H).astype(int),0,H-1); y=np.clip((uv[:,1]*H).astype(int),0,H-1); c=T[y,x].astype(float)
b,g,r=TN.kinds(c); k=np.argmax(np.stack([b,g,r,np.full(len(b),.3)],1),1)
np.savez('/tmp/new/body_k.npz',v=v,c=c.astype(np.uint8),k=k)
for i,nm in enumerate(('brown','gold','cream','other')):
    m=k==i; print(nm,m.sum(),v[m].min(0).round(2),v[m].max(0).round(2))
# side, front, back, top, bottom maps of the kinds
S=260; I=Image.new('RGB',(5*640,700),'white'); a=np.asarray(I).copy(); col=np.array([[150,70,25],[235,160,30],[245,215,170],[40,40,200]])
import quick as K
def draw(ox,px,py,d):
    P=np.stack([px*S+320,350-py*S,d+100],1); Z=np.zeros((700,640)); T_=np.full((700,640),-1,np.int32); B=np.zeros((700,640,2),np.float32); K.raster(P,f,640,700,Z,T_,B,True); m=T_>=0; t=T_[m]; w=np.stack([B[m][:,0],B[m][:,1],1-B[m].sum(1)],1); cc=(c[f[t]]*w[...,None]).sum(1); nn=(n[f[t]]*w[...,None]).sum(1); L=np.array([-.4,-.5,.75]) if d is not None else 0; sh=.55+.45*np.clip(nn@L/np.linalg.norm(L),-1,1); q=a[:,ox:ox+640]; q[m]=np.clip(cc*sh[:,None]*1.15,0,255)
draw(0,v[:,1],v[:,2],v[:,0]); draw(640,v[:,0],v[:,2],-v[:,1]); draw(1280,-v[:,0],v[:,2],v[:,1]); draw(1920,v[:,0],-v[:,1],v[:,2]); draw(2560,v[:,0],v[:,1],-v[:,2])
Image.fromarray(a).save('/tmp/new/kinds.jpg',quality=88)
