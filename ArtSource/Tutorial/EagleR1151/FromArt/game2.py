"""The new light bird with its sheet, drawn as the game draws it (quick2.py)."""
import sys,time; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import numpy as np, quick2 as Q, kin as KN, sheet2 as S
from PIL import Image
def body(): return list(np.load('/tmp/b/low3.npy',allow_pickle=True))
def wing(name='rest'):
    v,f,u,n,part,page,tex=KN.load(); fr=KN.frames(KN.named(name)); q,nn=KN.bend(None,fr,v,n,f,part,page); uv=np.stack([.5+u[...,0]*.5,1-u[...,1]],-1); return q,f,uv,nn
def whole(name='rest'):
    V,F,UV,N=[],[],[],[]; k=0
    for p in body(): V.append(p['v']); F.append(p['f']+k); UV.append(p['uv']); N.append(p['nn']); k+=len(p['v'])
    q,f,uv,nn=wing(name); V.append(q); F.append(f+k); UV.append(uv); N.append(nn); k+=len(q); m=np.array([-1.,1,1]); V.append(q*m); F.append(f[:,::-1]+k); UV.append(uv[:,::-1]); N.append((nn*m)[:,::-1]); return tuple(np.concatenate(a) for a in (V,F,UV,N))
VIEWS=dict(q=((3.4,-6.2,1.9),(0,0,.02),46),side=((8,0,.5),(0,.1,0),50),back=((-2.6,6,2.6),(0,.1,.05),46),front=((0,-8,.6),(0,0,.05),50),face=((1.25,-2.9,.85),(.02,-.80,.52),105),face2=((0,-3.4,.60),(0,-.8,.50),110),top=((-1.2,4.4,4.6),(0,.05,.1),50),rider=((0,4.2,2.0),(0,-.4,.35),50),below=((2.4,-4.4,-3.0),(0,0,0),46),faceside=((3.0,-1.3,.60),(.1,-.72,.48),100))
def pictures(o,views,size,out,cols=3,light=None):
    s=Q.Sheets('/tmp/b/sheet'); L=light or Q.Light(floor=None); ims=[Image.fromarray(Q.picture(size,VIEWS[k] if isinstance(k,str) else k,*o,s,L)) for k in views]; r=(len(ims)+cols-1)//cols; I=Image.new('RGB',(cols*size[0],r*size[1])); [I.paste(m,(i%cols*size[0],i//cols*size[1])) for i,m in enumerate(ims)]; I.save(out,quality=92)
if __name__=='__main__':
    t=time.time(); o=whole(); print('triangles',len(o[1]),round(time.time()-t,1)); pictures(o,sys.argv[2:] or ['q','side','back','front','face','face2'],(1000,760),sys.argv[1] if len(sys.argv)>1 else '/tmp/b/g1.jpg'); print(round(time.time()-t,1))
