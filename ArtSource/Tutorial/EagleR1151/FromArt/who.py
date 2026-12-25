"""Which triangles are in a picture's box: who.py pose|eye|look|lens x0 y0 x1 y1 (in a 900x700 picture)"""
import sys; import where
import numpy as np, shots as T, quick2 as D, pose2 as P, rig2 as G
def ids(it,size=(900,700)):
    n,e,l,z=it.split('|'); fr=T.poses('/tmp/gp',n); at,body=fr['Body'][2],fr['Body'][1]; a=body@np.array([0,-1.,0]); a=np.arctan2(a[0],-a[1]); R=np.array([[np.cos(a),-np.sin(a),0],[np.sin(a),np.cos(a),0],[0,0,1]])
    f=lambda s: at+R@np.array([float(x) for x in s.split(',')]); eye,look=f(e),f(l); v,F,uv,nn=P.skin(fr); w,h=size
    fw=(look-eye)/np.linalg.norm(look-eye); rt=np.cross(fw,[0,0,1.]); rt/=np.linalg.norm(rt); up=np.cross(rt,fw); k=float(z)/36*w; q=v-eye; zz=q@fw
    p=np.stack([w/2+k*(q@rt)/np.maximum(zz,1e-6),h/2-k*(q@up)/np.maximum(zz,1e-6),np.where(zz>.05,1/np.maximum(zz,.05),0)],1)
    Z,I,B=np.zeros((h,w)),np.full((h,w),-1,np.int32),np.zeros((h,w,2),np.float32); D.raster(p,F,w,h,Z,I,B,False); return I,v,F
if __name__=='__main__':
    I,v,F=ids(sys.argv[1]); x0,y0,x1,y1=map(int,sys.argv[2:6]); b=P.bird(); t,c=np.unique(I[y0:y1,x0:x1],return_counts=True)
    for i,n in sorted(zip(t,c),key=lambda x:-x[1])[:24]:
        if i<0: continue
        W=b['W'][F[i]]; print(i,n,b['tags'][b['tag'][i]],'rest z',b['v'][F[i],2].round(3),'x',b['v'][F[i],0].round(2),[ (G.NAMES[j],round(float(W[:,j].mean()),2)) for j in np.argsort(-W.mean(0))[:3] if W[:,j].mean()>.02])
