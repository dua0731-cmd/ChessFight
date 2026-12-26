import numpy as np
def raster(uv,size):
    rows,cols,tris,ws=[],[],[],[]; p=uv*size-.5
    for t in range(len(p)):
        a,b,c=p[t]; x0,x1=int(np.floor(min(a[0],b[0],c[0]))),int(np.ceil(max(a[0],b[0],c[0]))); y0,y1=int(np.floor(min(a[1],b[1],c[1]))),int(np.ceil(max(a[1],b[1],c[1]))); det=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
        if abs(det)<1e-9: continue
        gx,gy=np.meshgrid(np.arange(max(x0,0),min(x1,size-1)+1),np.arange(max(y0,0),min(y1,size-1)+1)); v=((gx-a[0])*(c[1]-a[1])-(c[0]-a[0])*(gy-a[1]))/det; w=((b[0]-a[0])*(gy-a[1])-(gx-a[0])*(b[1]-a[1]))/det
        e=1e-4+.75/max(1.0,np.sqrt(abs(det))); ok=(v>=-e)&(w>=-e)&(v+w<=1+e)
        if ok.any():
            v,w=np.clip(v[ok],0,1),np.clip(w[ok],0,1); s=np.maximum(v+w,1.0); v,w=v/s,w/s; rows.append(gy[ok]); cols.append(gx[ok]); tris.append(np.full(ok.sum(),t)); ws.append(np.stack([1-v-w,v,w],1))
    r,c,t,w=map(np.concatenate,(rows,cols,tris,ws)); _,i=np.unique(r.astype(np.int64)*size+c,return_index=True); return r[i],c[i],t[i],w[i]
def pad(out,done,n):
    done=done.copy()
    for _ in range(n):
        tot,cnt=np.zeros_like(out),np.zeros(out.shape[:2],np.float32)
        for dy,dx in((0,1),(0,-1),(1,0),(-1,0)): d,c=np.roll(done,(dy,dx),(0,1)),np.roll(out,(dy,dx),(0,1)); tot+=c*d[...,None]; cnt+=d
        e=~done&(cnt>0)
        if not e.any(): break
        out[e]=tot[e]/cnt[e][:,None]; done|=e
    return out
def spline(P,per=16,closed=False):
    """centripetal Catmull-Rom through the rows of P (place, then anything carried along)"""
    P=np.asarray(P,float); k=3 if P.shape[1]>3 else P.shape[1]
    if closed: P=np.concatenate([P[-1:],P,P[:2]])
    else: P=np.concatenate([2*P[:1]-P[1:2],P,2*P[-1:]-P[-2:-1]])
    out=[]
    for i in range(1,len(P)-2):
        a,b,c,d=P[i-1:i+3]; h=lambda u,v:max(np.linalg.norm((v-u)[:k])**.5,1e-6); t0=0; t1=h(a,b); t2=t1+h(b,c); t3=t2+h(c,d); t=np.linspace(t1,t2,per,endpoint=False)[:,None]
        A1=(t1-t)/(t1-t0)*a+(t-t0)/(t1-t0)*b; A2=(t2-t)/(t2-t1)*b+(t-t1)/(t2-t1)*c; A3=(t3-t)/(t3-t2)*c+(t-t2)/(t3-t2)*d; B1=(t2-t)/(t2-t0)*A1+(t-t0)/(t2-t0)*A2; B2=(t3-t)/(t3-t1)*A2+(t-t1)/(t3-t1)*A3; out.append((t2-t)/(t2-t1)*B1+(t-t1)/(t2-t1)*B2)
    if not closed: out.append(P[-2:-1])
    return np.concatenate(out)
def dist_poly(x,C):
    """signed distance in the plane to the closed curve C (inside < 0)"""
    r=np.full(len(x),1e9); ins=np.zeros(len(x),bool)
    for a,b in zip(C,np.roll(C,-1,0)):
        d=b-a; t=np.clip(((x-a)@d)/max(d@d,1e-12),0,1); r=np.minimum(r,np.linalg.norm(x-a-t[:,None]*d,axis=1)); c=(a[1]>x[:,1])!=(b[1]>x[:,1]); ins^=c&(x[:,0]<(b[0]-a[0])*(x[:,1]-a[1])/((b[1]-a[1]) or 1e-12)+a[0])
    return np.where(ins,-r,r)
def dist_stroke(x,C,W):
    """distance to the stroke with centre line C and half widths W, and the nearest place on it"""
    r=np.full(len(x),1e9,np.float32); k=np.zeros(len(x),np.int32)
    for i in range(len(C)-1):
        a,d=C[i],C[i+1]-C[i]; t=np.clip(((x-a)@d)/max(d@d,1e-12),0,1); q=np.linalg.norm(x-a-t[:,None]*d,axis=1)-(W[i]*(1-t)+W[i+1]*t); m=q<r; r[m]=q[m]; k[m]=i
    return r,k
