"""Straight-on pictures with a grid, to read places off: the head's colours and shape."""
import sys; import where
import numpy as np, quick as K
from PIL import Image, ImageDraw
def ortho(P,F,c,u,v,box,px,grid=.05,light=(-.4,-.5,.75)):
    """u,v: axes (3,) for right and up in the picture; box (u0,u1,v0,v1)."""
    u,v=np.array(u,float),np.array(v,float); w=np.cross(u,v); a,b=P@u,P@v; d=P@w; W=int((box[1]-box[0])*px); H=int((box[3]-box[2])*px); Q=np.stack([(a-box[0])*px,(box[3]-b)*px,d-d.min()+1],1); Z,T,B=np.zeros((H,W)),np.full((H,W),-1,np.int32),np.zeros((H,W,2),np.float32); K.raster(Q,F,W,H,Z,T,B,True)
    n=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); N=np.stack([np.bincount(F.ravel(),np.repeat(n[:,i],3),len(P)) for i in range(3)],1); N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-12); s=T>=0; t=T[s]; bb=B[s]; q=np.stack([bb[:,0],bb[:,1],1-bb.sum(1)],1); nn=(N[F[t]]*q[...,None]).sum(1); L=np.array(light)@np.stack([u,v,w]) if False else light[0]*u+light[1]*v*0+.6*v+light[2]*w; L=L/np.linalg.norm(L); g=.45+.65*np.clip(nn@L,0,1); col=(c[F[t]]*q[...,None]).sum(1)*g[:,None]; I=np.full((H,W,3),255,np.uint8); I[s]=np.clip(col,0,255); I=Image.fromarray(I); D=ImageDraw.Draw(I)
    for x in np.arange(np.ceil(box[0]/grid)*grid,box[1],grid): X=(x-box[0])*px; D.line([(X,0),(X,H)],fill=(60,60,200)); D.text((X+2,2),'%.2f'%x,fill=(0,0,0))
    for y in np.arange(np.ceil(box[2]/grid)*grid,box[3],grid): Y=(box[3]-y)*px; D.line([(0,Y),(W,Y)],fill=(60,60,200)); D.text((2,Y),'%.2f'%y,fill=(0,0,0))
    return I,Z,T,B
if __name__=='__main__':
    d=np.load('/tmp/b/high2.npz'); P,F,C=d['Ph'],d['Fh'],d['Ch']; T=np.asarray(Image.open('/tmp/new/body/tex0.jpg').convert('RGB')).astype(np.float32); c=np.zeros((len(P),3),np.float32)+[246,205,150]; ok=C[...,0]>=0; u=C[ok]; c[F[ok]]=T[np.clip((u[:,1]*4096).astype(int),0,4095),np.clip((u[:,0]*4096).astype(int),0,4095)]; np.savez('/tmp/b/headcol2.npz',c=c)
    A,_,_,_=ortho(P,F,c,(0,1,0),(0,0,1),(-1.20,-.45,.12,.80),1300); B,_,_,_=ortho(P,F,c,(1,0,0),(0,0,1),(-.36,.36,.12,.80),1300); E,_,_,_=ortho(P,F,c,(-1,0,0),(0,-1,0),(-.36,.36,.45,1.20),1300) if False else ortho(P,F,c,(1,0,0),(0,1,0),(-.36,.36,-1.2,-.45),1300)
    # from below: up in the picture = forward
    G,_,_,_=ortho(P,F,c,(-1,0,0),(0,-1,0)[0:3],(-.36,.36,.45,1.20),1300) if False else (None,)*4
    A.save('/tmp/b/oa.png'); B.save('/tmp/b/ob.png')
    W=Image.new('RGB',(A.width+B.width,max(A.height,B.height)),(255,255,255)); W.paste(A,(0,0)); W.paste(B,(A.width,0)); W.save('/tmp/b/o1.jpg',quality=90); print(W.size)
