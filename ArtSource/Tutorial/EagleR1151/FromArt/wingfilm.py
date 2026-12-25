"""The new wing alone, beating and folding, from above behind and from below in front; and a board of stills."""
import sys, os, subprocess, time; sys.path[:0]=['/tmp/w3']
import numpy as np, kin as KN, cmp as C, see_kin as SK, pose as Q
from PIL import Image, ImageDraw, ImageFont
from multiprocessing import Pool
W=KN.load(); FPS=24; FONT='/tmp/fonts/bhs.ttf'
VA=((3.75,3.75,3.1),(1.56,.07,.42),38.6); VB=((3.3,-3.6,-2.35),(1.45,.05,.56),38.6); SIZE=(960,540); LEN=6.6
def pose(t):
    """Seconds -> the wing's pose: two and a half beats, then it shuts, waits, opens."""
    b=Q.Bird(); Q.glide(b); ph=t/.95; w=1-float(Q.smooth(2.35,2.9,t))+float(Q.smooth(5.0,5.4,t)); Q.beat(b,ph,w); x=float(Q.smooth(2.5,3.6,t))-float(Q.smooth(4.3,5.2,t))
    if x>0:
        p,r=float(Q.smooth(0,.85,x)),float(Q.smooth(.35,1,x))
        for s in 'LR': b['raise'+s]=b['raise'+s]*(1-r)+KN.FOLD['raise']*r; b['handRaise'+s]*=(1-p)
        for k in ('sweep','elbow','handSweep','twist','elbowRaise','handTwist'): b[k]=b[k]*(1-p)+KN.FOLD.get(k,0)*p
        b['fold']=x; b['load']*=1-p
    for s in 'LR': b['flex'+s]={i:-b['load']*(25-20*i/8) for i in range(9)}
    return b
def draw(b,V,size,finer=2):
    v,f,u,n,part,page,tex=W; o,nn=KN.bend(None,KN.frames(b),v,n,f,part,page); return C.shot([(o,f,u,nn,tex)],*V,size,finer=finer,floor=False,expo=1.0,bg=.93)
def framed(V):
    """One camera that holds every pose of the film."""
    from wingboard import fit
    v,f,u,n,part,page,tex=W; P=np.concatenate([KN.bend(None,KN.frames(pose(k/8.)),v,n,f,part,page)[0][::23] for k in range(int(LEN*8))]); return fit(P,V[0],V[1],SIZE,.93)
def frame(i):
    n=int(LEN*FPS); return draw(pose((i%n)/FPS),CAM[0] if i<n else CAM[1],SIZE,2).tobytes()
if __name__=='__main__':
    t=time.time(); n=2*int(LEN*FPS); draw(pose(0),VA,(64,64)); CAM=[framed(VA),framed(VB)]; out=sys.argv[1]
    p=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s','%dx%d'%SIZE,'-r',str(FPS),'-i','-','-c:v','libx264','-crf','18','-pix_fmt','yuv420p','-movflags','+faststart',out],stdin=subprocess.PIPE)
    with Pool(3) as q:
        for fr in q.imap(frame,range(n),chunksize=4): p.stdin.write(fr)
    p.stdin.close(); p.wait(); print(n,'frames',round(time.time()-t,1),'s')
