# The frames of fight.py (fight2.py to fight4.py: "finish.py 2" to "finish.py 4") -> glow, vignette, the last 36 dissolved into the first 36, 1920 x 960 (see fight.py).
import sys,json
import numpy as np
from PIL import Image
import cv2; cv2.setNumThreads(1)
from multiprocessing import Pool
import os; S=os.environ['SWORDFILM_OUT'].rstrip('/\\')+'/'
import importlib; M=importlib.import_module('motion'+next((a for a in sys.argv[1:] if a in('2','3','4')),''))      # "finish.py 2": the second film; and "ends": only its first and last Q
film=M.film; N=M.FR; Q=M.SEAM; W,H=1920,960; yy,xx=np.mgrid[0:H,0:W]; vig=(1-.36*np.clip(np.hypot((xx-W/2)/(W/2),(yy-H/2)/(H/2))-.6,0,1)**1.5)[...,None].astype('f')
def look(f):
    t=film[f]; im=Image.open(S+'film3/%04d.png'%f).convert('RGB'); a=np.asarray(im).astype('f')/255
    sm=np.clip(np.asarray(im.resize((W//4,H//4),4)).astype('f')/255-.74,0,1)*2.2; g=0
    for r,k in((2.5,.32),(8,.28),(22,.26)): g=g+cv2.GaussianBlur(sm,(0,0),r)*k
    g=np.stack([np.asarray(Image.fromarray(g[...,c]).resize((W,H),3)) for c in range(3)],-1)
    a=(1-(1-a)*(1-np.clip(g,0,1)))*vig; fl=sum(k*np.exp(-((t-s)/.05)**2) for s,k in M.WHITE); return a+(np.array([1,.985,.95],'f')-a)*fl
def one(k):                                            # out k is film Q+k; its last Q dissolve into the film's first Q
    f=Q+k; a=look(f)
    if f>=N-Q: u=(f-(N-Q)+1)/(Q+1); u=u*u*(3-2*u); a=a*(1-u)+look(f-(N-Q))*u
    n=np.random.default_rng(k).random((H,W,1),'f')-.5; Image.fromarray((np.clip(a+n/255,0,1)*255+.5).astype('uint8')).save(S+'out3/%04d.png'%k,compress_level=1)
def end(f): n=np.random.default_rng(f).random((H,W,1),'f')-.5; Image.fromarray((np.clip(look(f)+n/255,0,1)*255+.5).astype('uint8')).save(S+'ends/%04d.png'%f,compress_level=1)
if __name__=='__main__':
    os.makedirs(S+'ends',exist_ok=True)                 # the first Q and the last Q as they are: band.py dissolves one film into the other with them
    with Pool(4) as p: p.map(end,[*range(Q),*range(N-Q,N)],chunksize=4)
    if 'ends' in sys.argv: sys.exit()
    os.makedirs(S+'out3',exist_ok=True)
    with Pool(6) as p: p.map(one,range(N-Q),chunksize=8)
    print(N-Q)
