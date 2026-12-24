import numpy as np, sys
from PIL import Image, ImageDraw
from scipy import ndimage as nd
import page as PG
D='/tmp/mv/tripo/'
def load():
    f=np.asarray(Image.open(D+'fan_front.png').convert('RGB')); b=np.asarray(Image.open(D+'fan_back.png').convert('RGB'))[:,::-1]
    m=lambda a:nd.binary_opening((a.min(2)<228)|((a.max(2).astype(int)-a.min(2))>18),iterations=1)
    return f,b,m(f),m(b)
def poly(pts,shape=(2048,2048),z=4):
    im=Image.new('L',(shape[1]*z//1,shape[0]*z//1) if z==1 else (shape[1],shape[0]),0); ImageDraw.Draw(im).polygon([tuple(map(float,p)) for p in pts],fill=255); return np.asarray(im)>0
def free(mask):
    """[(label mask, tip, unit axis, free length)] of the long feathers' parts outside the coverts, from the leading one in."""
    cov=np.zeros(mask.shape,bool)
    for k,(a,o) in PG.COVERTS.items(): cov|=poly(o)
    arm=poly(PG.ARM_HEM+[(1240,560),(60,560),(60,800)])
    g=nd.binary_dilation(cov|arm,iterations=3)
    # (the strip between two coverts' lips near the hem belongs to the feathers: cut by the line of the gaps' tops)
    line=poly([(60,560),(60,1044),(213,1042),(310,1053),(418,1052),(539,1061),(661,1034),(808,1026),(955,991),(1110,934),(1304,868),(1316,776),(1262,640),(1262,560)])
    r=mask&~g&~line
    lab,n=nd.label(r); out=[]
    for i in range(1,n+1):
        y,x=np.nonzero(lab==i)
        if len(y)<4000: continue
        P=np.stack([x,y],1).astype(float); c=P.mean(0); t=np.linalg.svd(P-c,full_matrices=False)[2][0]
        if t@(c-np.array([500,700]))<0: t=-t
        a=(P-c)@t; out.append((lab==i,c+t*a.max(),t,np.ptp(a),c))
    return sorted(out,key=lambda q:np.arctan2(q[2][1],q[2][0]))
if __name__=='__main__':
    f,b,mf,mb=load(); F=free(mf)
    for i,(m,tip,t,l,c) in enumerate(F):
        n=np.array([-t[1],t[0]]); y,x=np.nonzero(m); d=(np.stack([x,y],1)-c); w=np.ptp(d@n)
        print(i+1,tip.round(),'%.1f'%np.degrees(np.arctan2(t[1],t[0])),'free %.0f'%l,'width %.0f'%w)
    im=Image.fromarray(f); d=ImageDraw.Draw(im)
    for k,(a,o) in PG.COVERTS.items(): d.line(o+[o[0]],fill=(0,60,255),width=2)
    d.line(PG.ARM_HEM,fill=(0,160,0),width=2)
    im=np.asarray(im).copy()
    for i,(m,*_) in enumerate(F): e=m&~nd.binary_erosion(m,iterations=2); im[e]=(255,0,200) if i%2 else (0,220,255)
    Image.fromarray(im[590:1450]).resize((1536,645)).save('pieces.jpg',quality=88)
