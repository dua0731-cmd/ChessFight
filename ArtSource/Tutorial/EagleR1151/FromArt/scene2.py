"""Poses of the whole new bird as pictures. scene2.py out pose:view ..."""
import sys; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import numpy as np, quick2 as D, pose2 as P, pose as Q, kin as KN
from shapes import turn, lerp, smooth
from PIL import Image
def folded(b,x=1.):
    p,r=float(smooth(0,.85,x)),float(smooth(.35,1,x))
    for s in 'LR': b['raise'+s]=b['raise'+s]*(1-r)+KN.FOLD['raise']*r; b['handRaise'+s]*=(1-p)
    for k in ('sweep','elbow','handSweep','twist','elbowRaise','handTwist'): b[k]=b[k]*(1-p)+KN.FOLD.get(k,0)*p
    b['fold']=x; b['tailSpread']=b['tailSpread']*(1-p); b['tailCup']*=(1-p)
def flexed(b):
    for s in 'LR': b['flex'+s]={i:-b['load']*(25-20*i/8) for i in range(9)}
def stand(face='calm',look=0.,neck=None,nose=P.LEAN,**k):
    b=Q.Bird(); Q.glide(b); folded(b); body,at=P.plant(b,nose); b['neckPitch']=-nose if neck is None else neck; b['neckYaw']=look; b['tailPitch']=4; P.show(b,face); b.update(k); flexed(b); return b,body,at
def fly(phase=None,face='calm',nose=0.,legs='tucked',**k):
    b=Q.Bird(); Q.glide(b); b['load']=-.22; b['tailSpread']=3.4; b['tailCup']=2.
    if phase is not None: Q.beat(b,phase,1.); b['tailSpread']=1.2
    P.legs(b,legs); b['toes']=14.; b['neckPitch']=-nose; P.show(b,face); b.update(k); flexed(b); return b,turn(Q.LEFT,nose),np.zeros(3)
def made(b,body,at): return P.skin(P.solve(b,body,at))
def view(o,eye,look,zoom,size,floor=None,s=None): return D.picture(size,(eye,look,zoom),*o,s or D.Sheets('/tmp/b/sheet'),D.Light(floor=floor))
def sheet(ims,cols,out,q=90):
    h,w=ims[0].shape[:2]; r=(len(ims)+cols-1)//cols; I=Image.new('RGB',(cols*w,r*h)); [I.paste(Image.fromarray(m),(i%cols*w,i//cols*h)) for i,m in enumerate(ims)]; I.save(out,quality=q)
if __name__=='__main__':
    S=D.Sheets('/tmp/b/sheet'); Z=(1000,760); ims=[]
    o=made(*stand()); ims+=[view(o,(3.2,-6.6,1.9),(0,0,1.0),58,Z,0.,S),view(o,(8,0,1.2),(0,0,1.0),60,Z,0.,S),view(o,(-3.,6.,2.6),(0,0,1.0),58,Z,0.,S)]
    o=made(*fly()); ims+=[view(o,(3.4,-6.2,-1.9),(0,0,0),46,Z,None,S),view(o,(8,0,-.5),(0,.1,0),50,Z,None,S),view(o,(1.5,-4.5,-4.),(0,0,-.1),50,Z,None,S)]
    sheet(ims,3,sys.argv[1] if len(sys.argv)>1 else '/tmp/b/p1.jpg')
