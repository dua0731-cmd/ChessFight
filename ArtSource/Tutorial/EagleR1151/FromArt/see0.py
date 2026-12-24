import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, unbend as U, cmp as C, tone as TN, time
from PIL import Image
t=time.time(); z=np.load('/tmp/new/body_v.npz'); k=np.load('/tmp/new/body_k.npz'); v=k['v']; f=z['f']; b,g,r=TN.kinds(k['c'].astype(float))
kind=k['k']; head=((kind==2)|(v[:,2]>.45))&(v[:,1]<.35)&(v[:,2]>.0)&~((kind==0)&(v[:,2]<.55)); head|=(v[:,1]<-.55)&(v[:,2]>.35)
# (gold of the beak and the eyes belong to it, the collar does not)
gold=(kind==1)&(v[:,2]<.40)&(v[:,2]>-.2); head&=~gold
q,a=U.apply(v,head.astype(float)); np.savez('/tmp/new/body_flat0.npz',v=q,head=head,ang=a)
T=np.asarray(Image.open('/tmp/new/body/tex0.jpg').convert('RGB')).astype(np.float32); T=np.concatenate([TN.body(T[i:i+512]).astype(np.float32) for i in range(0,4096,512)])
N=z['n']; ra=np.radians(a); nn=np.stack([N[:,0],N[:,1]*np.cos(ra)-N[:,2]*np.sin(ra),N[:,1]*np.sin(ra)+N[:,2]*np.cos(ra)],1)
o=[(q,f,z['uv'][f],nn[f],T)]; V=dict(side=((8,.0,.4),(0,.05,.1),80),q=((3.6,-6,1.8),(0,0,.1),80),back=((-2.6,6,3.2),(0,.1,.1),80),front=((0,-8,.2),(0,0,.1),80),below=((2.5,-4,-3.5),(0,0,0),80),top=((0.01,.6,8),(0,.1,0),80))
ims=[Image.fromarray(C.shot(o,*V[n],(900,640),finer=1,floor=False,expo=1.0)) for n in V]; I=Image.new('RGB',(2700,1280)); [I.paste(m,((i%3)*900,i//3*640)) for i,m in enumerate(ims)]; I.save('/tmp/new/flat0.jpg',quality=86); print(round(time.time()-t,1))
