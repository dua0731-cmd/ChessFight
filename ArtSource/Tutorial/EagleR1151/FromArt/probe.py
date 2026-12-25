"""What is under a picture's pixel: probe(o, view, size, [(x,y)..])"""
import sys; import where
import numpy as np, quick2 as D, pose2 as P
from PIL import Image
def probe(o,view,size,pts,finer=2):
    v,f,uv,nn=o; eye,at,lens=np.array(view[0],float),np.array(view[1],float),view[2]; w,h=size[0]*finer,size[1]*finer; fw=(at-eye)/np.linalg.norm(at-eye); rt=np.cross(fw,[0,0,1.]); rt/=np.linalg.norm(rt); up,k=np.cross(rt,fw),lens/36*w; q=v-eye; z=q@fw; S=np.stack([w/2+k*(q@rt)/np.maximum(z,1e-6),h/2-k*(q@up)/np.maximum(z,1e-6),np.where(z>.05,1/np.maximum(z,.05),0)],1); Z,T,B=np.zeros((h,w)),np.full((h,w),-1,np.int32),np.zeros((h,w,2),np.float32); D.raster(S,f,w,h,Z,T,B,False); b=P.bird(); im={n:np.asarray(Image.open(f'/tmp/b/sheet/TU_EagleCarved_{n}.png')) for n in('BaseColor','Normal','MetalSmooth')}
    for x,y in pts:
        i=T[int(y*finer),int(x*finer)]
        if i<0: print((x,y),'nothing'); continue
        u,m=B[int(y*finer),int(x*finer)]; r=1-u-m; t=uv[i,0]*u+uv[i,1]*m+uv[i,2]*r; p=b['v'][f[i]]; p=p[0]*u+p[1]*m+p[2]*r; X,Y=int(t[0]*4096),int((1-t[1])*2048); W=b['W'][f[i]].mean(0); o2=np.argsort(-W)[:3]; print((x,y),b['tags'][b['tag'][i]],'rest',p.round(3),'px',(X,Y),'base',im['BaseColor'][Y,X],'n',im['Normal'][Y,X],'ms',im['MetalSmooth'][Y,X],[(str(b['bones'][j]),round(float(W[j]),2)) for j in o2],'nn',nn[i].mean(0).round(2))
if __name__=='__main__':
    import scene2 as S
    o=S.made(*S.stand()); probe(o,((.6,-3.4,.5),(0,-.05,.55),120),(1000,760),[(170,140),(330,270),(520,370),(640,120),(400,420),(430,440)]); probe(o,((2.6,-2.0,.3),(.2,0,.5),120),(1000,760),[(120,60),(670,340),(720,390),(1000-90,200)])
    o=S.made(*S.fly()); probe(o,((1.6,-3.0,-1.2),(.2,.1,-.5),110),(1000,760),[(500,390),(560,380),(460,400),(30,430)])
