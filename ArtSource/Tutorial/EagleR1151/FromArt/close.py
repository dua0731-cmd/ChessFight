"""Close looks: close.py out WxH cols pose|ex,ey,ez|lx,ly,lz|lens ..."""
import sys; import where
import numpy as np, shots as T, scene2 as S, pose2 as P
from PIL import Image, ImageDraw
out,size,cols=sys.argv[1],tuple(map(int,sys.argv[2].split('x'))),int(sys.argv[3]); sh=S.D.Sheets(sys.argv[4]) if sys.argv[4].startswith('/') else S.D.Sheets('/tmp/b/sheet'); ims=[]
for it in sys.argv[4:]:
    if it.startswith('/'): continue
    n,e,l,z=it.split('|'); fr=T.poses('/tmp/gp',n); at,body=fr['Body'][2],fr['Body'][1]; a=body@np.array([0,-1.,0]); a=np.arctan2(a[0],-a[1]); R=np.array([[np.cos(a),-np.sin(a),0],[np.sin(a),np.cos(a),0],[0,0,1]])
    f=lambda s: at+R@np.array([float(x) for x in s.split(',')])
    im=Image.fromarray(S.D.picture(size,(f(e),f(l),float(z)),*P.skin(fr),sh,S.D.Light(floor=None),dense=2000)); ImageDraw.Draw(im).text((8,6),it,fill=(255,255,255)); ims.append(np.asarray(im))
S.sheet(ims,cols,out,93)
