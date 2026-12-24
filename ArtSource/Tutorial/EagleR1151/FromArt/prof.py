import numpy as np
from PIL import Image, ImageDraw
def section(v,f,x0):
    a=v[f][:,:,0]-x0; s=(a>0).sum(1); k=(s==1)|(s==2); F=f[k]; out=[]
    p=v[F]; d=p[:,:,0]-x0
    for i,j in ((0,1),(1,2),(2,0)):
        pass
    segs=[]
    for q,e in zip(p,d):
        pts=[]
        for i,j in ((0,1),(1,2),(2,0)):
            if (e[i]>0)!=(e[j]>0): t=e[i]/(e[i]-e[j]); pts.append(q[i]+(q[j]-q[i])*t)
        if len(pts)==2: segs.append((pts[0][1:],pts[1][1:]))
    return segs
old=np.load('/tmp/eagle_carved/bird.npz'); vo,fo=old['v'],old['f']
z=np.load('/tmp/new/body_v.npz'); g=1.645/.98120; vn=z['v']*g; fn=z['f']
print('old box',vo.min(0),vo.max(0)); print('new box',vn.min(0),vn.max(0))
W,H,S=1500,1100,360
I=Image.new('RGB',(W*2,H),'white'); d=ImageDraw.Draw(I)
def draw(segs,ox,oy,col,R=None):
    for a,b in segs:
        if R is not None: a,b=R@a,R@b
        d.line([(ox+a[0]*S,oy-a[1]*S),(ox+b[0]*S,oy-b[1]*S)],fill=col,width=2)
so=section(vo,fo,.02); sn=section(vn,fn,.02)
draw(so,500,560,(150,60,20)); draw(sn,W+500,560,(20,60,150))
for k in range(-3,5):
    for ox in (500,W+500): d.line([(ox+k*.5*S,0),(ox+k*.5*S,H)],fill=(225,225,225)); d.line([(ox-500,560-k*.5*S),(ox+1000,560-k*.5*S)],fill=(225,225,225)); d.text((ox+k*.5*S+3,540),'%.1f'%(k*.5),fill=(0,0,0)); d.text((ox-495,560-k*.5*S),'%.1f'%(k*.5),fill=(0,0,0))
I.save('/tmp/new/prof.jpg',quality=88)
