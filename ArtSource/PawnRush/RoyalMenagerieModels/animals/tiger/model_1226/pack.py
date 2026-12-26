import numpy as np
def raster(tri,n,off=(0,0),shape=None):
    m=np.zeros(shape,bool)
    for p in tri:
        lo=np.maximum(np.floor(p.min(0)-.5).astype(int),0); hi=np.minimum(np.ceil(p.max(0)+.5).astype(int),np.array(shape)[::-1]-1)
        if (hi<lo).any(): continue
        X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1)+.0,np.arange(lo[1],hi[1]+1)+.0); a,b,d=p; det=(b[0]-a[0])*(d[1]-a[1])-(d[0]-a[0])*(b[1]-a[1])
        if abs(det)<1e-9: continue
        v=((X+.5-a[0])*(d[1]-a[1])-(d[0]-a[0])*(Y+.5-a[1]))/det; w=((b[0]-a[0])*(Y+.5-a[1])-(X+.5-a[0])*(b[1]-a[1]))/det; e=1.0/max(1,np.sqrt(abs(det))); k=(v>=-e)&(w>=-e)&(v+w<=1+e); m[lo[1]:hi[1]+1,lo[0]:hi[0]+1]|=k
    return m
def dil(m,r):
    o=m.copy()
    for _ in range(r): q=o.copy(); q[1:]|=o[:-1]; q[:-1]|=o[1:]; q[:,1:]|=o[:,:-1]; q[:,:-1]|=o[:,1:]; o=q
    return o
def pack(charts,W,H,gap=3,rots=12,log=print):
    """charts: list of (k,3,2) triangles in metres-with-density; returns (scale, [(angle, dx, dy)]) in cells of a W x H board"""
    area=[np.abs((c[:,1,0]-c[:,0,0])*(c[:,2,1]-c[:,0,1])-(c[:,2,0]-c[:,0,0])*(c[:,1,1]-c[:,0,1])).sum()/2 for c in charts]; order=np.argsort(area)[::-1]
    FH,FW=H+0,W+0; sz=(2*FH,2*FW)
    def attempt(s):
        occ=np.zeros((H,W),np.float32); F=np.fft.rfft2(occ,sz); out=[None]*len(charts)
        for q in order:
            best=None; rs=rots if area[q]*s*s>60 else 8
            for r in range(rs):
                t=2*np.pi*r/rs; R=np.array([[np.cos(t),-np.sin(t)],[np.sin(t),np.cos(t)]]); c=charts[q]*s@R.T; o=c.reshape(-1,2).min(0)-gap-1; c=c-o; w,h=np.ceil(c.reshape(-1,2).max(0)+gap+1).astype(int)
                if w>W or h>H: continue
                m=dil(raster(c,0,shape=(h,w)),gap).astype(np.float32); cor=np.fft.irfft2(F*np.conj(np.fft.rfft2(m,sz)),sz)[:H-h+1,:W-w+1]; ok=cor<.5
                if not ok.any(): continue
                ys=np.flatnonzero(ok.any(1)); y=ys[0]; x=int(np.flatnonzero(ok[y])[0]); sc=(y+h,x+w)      # lowest top edge
                yy,xx=np.nonzero(ok); k=np.argmin((yy+h)*1.0+xx*.02); y,x=int(yy[k]),int(xx[k]); sc=y+h+.02*x
                if best is None or sc<best[0]: best=(sc,t,x,y,o,m)
            if best is None: return None
            _,t,x,y,o,m=best; u=raster((charts[q]*s@np.array([[np.cos(t),-np.sin(t)],[np.sin(t),np.cos(t)]]).T)-o,0,shape=m.shape); occ[y:y+m.shape[0],x:x+m.shape[1]]=np.maximum(occ[y:y+m.shape[0],x:x+m.shape[1]],u); F=np.fft.rfft2(occ,sz); out[q]=(t,x-o[0],y-o[1])
        return out
    lo=np.sqrt(.50*W*H/sum(area)); hi=np.sqrt(.86*W*H/sum(area)); best=(lo,attempt(lo))
    for _ in range(5):
        mid=(lo+hi)/2; r=attempt(mid); log('pack',round(mid*mid*sum(area)/W/H,3),r is not None)
        if r is None: hi=mid
        else: lo=mid; best=(mid,r)
    return best
