"""closed wing page -> the whole bird's front page (similarity): where the wing sits on the body."""
import numpy as np
from PIL import Image
from scipy import ndimage as nd, optimize as op
c=np.asarray(Image.open('/tmp/mv/tripo/wing_front.png').convert('L')).astype(float); s=np.asarray(Image.open('/tmp/mv/set_b/eagle_front.png').convert('L')).astype(float)
g=lambda a,q: nd.gaussian_gradient_magnitude(a,q)
ys,xs=np.mgrid[850:1160:3,1230:2005:3].astype(float)
ref={q:g(s,q)[850:1160:3,1230:2005:3] for q in (6,3,1.5)}; mov={q:g(c,q*2.17) for q in (6,3,1.5)}
def cost(p,q):
    k,th,tx,ty=p; co,si=np.cos(th)*k,np.sin(th)*k; v=nd.map_coordinates(mov[q],[si*xs+co*ys+ty,co*xs-si*ys+tx],order=1,mode='nearest'); a=v-v.mean(); b=ref[q]-ref[q].mean(); return -(a*b).sum()/np.sqrt((a*a).sum()*(b*b).sum()+1e-9)
best=None
for k0 in (1.95,2.1,2.25):
    p=np.array([k0,0,1929-k0*1996,1000-k0*1000.]); r=op.minimize(cost,p,args=(6,),method='Nelder-Mead',options=dict(initial_simplex=p+np.array([[0,0,0,0],[.05,0,-90,-50],[0,.02,0,0],[0,0,40,0],[0,0,0,40]]),maxiter=400))
    if best is None or r.fun<best.fun: best=r
p=best.x; print(p,best.fun)
for q in (3,1.5):
    r=op.minimize(cost,p,args=(q,),method='Nelder-Mead',options=dict(initial_simplex=p+np.array([[0,0,0,0],[.01,0,-15,-10],[0,.01,0,0],[0,0,6,0],[0,0,0,6]]),maxiter=400)); p=r.x; print(q,p,r.fun)
np.save('/tmp/new/reg2.npy',p)
k,th,tx,ty=p; R=np.array([[np.cos(th),-np.sin(th)],[np.sin(th),np.cos(th)]]); inv=lambda t:R.T@((np.array(t)-[tx,ty])/k)
print('closed page corners on the bird page:',inv((117,730)),inv((1929,1317)))
