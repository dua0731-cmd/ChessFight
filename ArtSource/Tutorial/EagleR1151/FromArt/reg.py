"""closed page -> spread page: a similarity that lays the closed wing's arm on the spread one's."""
import numpy as np
from PIL import Image
from scipy import ndimage as nd, optimize as op
c=np.asarray(Image.open('/tmp/mv/tripo/wing_front.png').convert('L')).astype(float)
s=np.asarray(Image.open('/tmp/mv/tripo/fan_front.png').convert('L')).astype(float)
print(c.shape,s.shape)
for n,a in (('closed',c),('spread',s)):
    m=a<235; y,x=np.nonzero(m); print(n,x.min(),x.max(),y.min(),y.max())
g=lambda a,q: nd.gaussian_gradient_magnitude(a,q)
ys,xs=np.mgrid[600:1050:4,90:1310:4].astype(float)
ref={q:g(s,q)[600:1050:4,90:1310:4] for q in (12,5,2.5)}
mov={q:g(c,q) for q in (12,5,2.5)}
# only the arm and the coverts
hem=np.interp(xs,[90,120,205,320,470,560,700,850,960,1100,1200,1310],[960,990,1030,1045,1045,1045,1020,985,980,905,900,880])
keep=ys<hem
def cost(p,q):
    k,th,tx,ty=p; co,si=np.cos(th)*k,np.sin(th)*k
    X=co*xs-si*ys+tx; Y=si*xs+co*ys+ty
    v=nd.map_coordinates(mov[q],[Y,X],order=1,mode='nearest')
    a,b=v[keep],ref[q][keep]; a=a-a.mean(); b=b-b.mean()
    return -(a@b)/np.sqrt((a@a)*(b@b)+1e-9)
best=None
for k0 in (0.98,1.02,1.06):
    for ty in (60,120,160):
        p=np.array([k0,0.0,0.0,ty]); r=op.minimize(cost,p,args=(12,),method='Nelder-Mead',options=dict(initial_simplex=p+np.array([[0,0,0,0],[.03,0,0,0],[0,.02,0,0],[0,0,30,0],[0,0,0,30]]),maxiter=300))
        if best is None or r.fun<best.fun: best=r
print('coarse',best.x,best.fun)
p=best.x
for q in (5,2.5):
    r=op.minimize(cost,p,args=(q,),method='Nelder-Mead',options=dict(initial_simplex=p+np.array([[0,0,0,0],[.01,0,0,0],[0,.01,0,0],[0,0,8,0],[0,0,0,8]]),maxiter=400)); p=r.x; print(q,p,r.fun)
np.save('/tmp/new/reg.npy',p)
T=[((1928,797),-2.2),((1919,924),0.5),((1829,1062),8.5),((1645,1196),16),((1356,1262),23.5),((1066,1275),30),((812,1275),35.5),((580,1267),40),((380,1257),44)]
k,th,tx,ty=p; R=np.array([[np.cos(th),-np.sin(th)],[np.sin(th),np.cos(th)]])
for t,a in T:
    q=R.T@((np.array(t)-[tx,ty])/k); print(np.round(q,1),round(a-np.degrees(th),1))
# overlay
yy,xx=np.mgrid[0:2048:2,0:2048:2].astype(float); X=k*(np.cos(th)*xx-np.sin(th)*yy)+tx; Y=k*(np.sin(th)*xx+np.cos(th)*yy)+ty
w=nd.map_coordinates(c,[Y,X],order=1,mode='constant',cval=255)
o=np.stack([s[::2,::2],w,(s[::2,::2]+w)/2],-1)[280:740]
Image.fromarray(o.astype(np.uint8)).resize((1536,690)).save('reg.jpg',quality=85)
