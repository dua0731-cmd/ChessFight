# The films of finish.py (out3 and ends, 1920 x 960) -> one that goes round through all four, in the band the lobby's mode card shows,
# 1280 x 368 (its picture's place is 3.5 : 1): game/f of SWORDFILM_OUT. The first film is SWORDFILM_OUT's, the others SWORDFILM_OUT2's to OUT4's; the
# last SEAM frames of each dissolve into the next one's first. The game may begin with any: their first frames are printed here (ModeFilm.Fights).
# SWORDFILM_KEEP, if set: the film as it was (a copy of ModeSwordFights.mp4) whose first frames are taken as they are, so that the first two films need only their ends drawn again.
# The mode's medallion stands over the card's film at MEDAL of its width: the band follows the two so that the white one is seen left of it
# and the black one right of it; where the two change sides (films 3 and 4), whichever stands left (the fourth value: how high on him the band's middle is). It moves slowly and comes round with its own film.
import os, sys, math, numpy as np
from PIL import Image
from multiprocessing import Pool
W,H=1280,368; PLACE=293.; WIDE=330.; MEDAL=(.60+.64)/2*PLACE; BACK=88.   # the card's units; BACK: the white one's middle, left of the medallion's
FW=1920/WIDE; CW,CH=PLACE*FW,PLACE*FW*H/W
def project(M,f,who,up):
    k=M.KEYS[who].at(M.film[f]); at,to,fov,roll=M.camera(f/M.FPS); at,to=np.array(at),np.array(to); z=to-at; z/=np.linalg.norm(z)
    x=np.cross([0,1,0],z); x/=np.linalg.norm(x); y=np.cross(z,x); r=math.radians(roll); d=np.array([k['x'],k['y']+up,k['z']])-at
    a,b,c=d@x,d@y,max(.2,d@z); a,b=a*math.cos(r)+b*math.sin(r),b*math.cos(r)-a*math.sin(r); t=480/math.tan(math.radians(fov)/2); return 960+a/c*t,480-b/c*t
def path(M,white,black,sides=0):
    n=M.FR-M.SEAM; X=np.empty(n); Y=np.empty(n)
    for k in range(n):
        f=M.SEAM+k; up=sides or .95; kx,ky=project(M,f,white,up); nx,ny=project(M,f,black,up)
        kx,ky,nx,ny=np.clip([kx,ky,nx,ny],[100,60,100,60],[1820,900,1820,900])
        low=.38*np.clip((860-ny)/160,0,1)                    # fallen off the board: the band stays with the one who stands
        if sides: kx=min(kx,nx); low*=1.2                    # more of the ground under a leap
        X[k]=kx-(MEDAL-BACK)*FW; Y[k]=((1-low)*ky+low*ny)-CH/2
    w=np.arange(-90,91); w=np.exp(-.5*(w/24.)**2); w/=w.sum(); go=lambda v:np.convolve(np.pad(v,90,'wrap'),w,'valid')
    return np.clip(go(X),0,1920-CW),np.clip(go(Y),0,960-CH)
GRADE=[round(255*(i/255)**.72) for i in range(256)]*3        # lighter: small, half under the words' dark, and dimmed while a match is looked for
def cut(file,x,y): return Image.open(file).convert('RGB').resize((W,H),Image.LANCZOS,box=(x,y,x+CW,y+CH))
def one(a):
    k,(file,x,y),other,u=a; im=cut(file,x,y)
    if other: im=Image.blend(im,cut(*other),u)
    im.point(GRADE).save(OUT+'f/%04d.png'%k,compress_level=1)
OUT=os.environ['SWORDFILM_OUT'].rstrip('/\\')+'/game/'
FILMS=(('motion','K','N',0,''),('motion2','R','B',0,'2'),('motion3','N','R',.78,'3'),('motion4','B','K',1.02,'4'))      # in this order: each alters motion
if __name__=='__main__':
    os.makedirs(OUT+'f',exist_ok=True); films=[]
    for name,white,black,sides,s in FILMS:
        M=__import__(name); X,Y=path(M,white,black,sides); films.append((os.environ['SWORDFILM_OUT'+s].rstrip('/\\')+'/',M.FR,M.SEAM,X,Y))
        print(name,len(X),'band',round(CW),round(CH),'x',X.min(),X.max(),'y',Y.min(),Y.max(),'fastest step',abs(np.diff(X,append=X[0])).max(),abs(np.diff(Y,append=Y[0])).max())
    jobs=[]; starts=[]
    for i,(S,N,Q,X,Y) in enumerate(films):
        S2,N2,Q2,X2,Y2=films[(i+1)%len(films)]; starts.append(len(jobs)); assert Q==Q2
        for k in range(N-Q):
            j=k-(N-2*Q)
            if j<0: jobs.append((len(jobs),(S+'out3/%04d.png'%k,X[k],Y[k]),None,0)); continue
            u=(j+1)/(Q+1); u=u*u*(3-2*u); jobs.append((len(jobs),(S+'ends/%04d.png'%(Q+k),X[k],Y[k]),(S2+'ends/%04d.png'%j,X2[N2-2*Q+j],Y2[N2-2*Q+j]),u))
    print('frames',len(jobs),'the films begin at',starts)
    kept=starts[2]-films[1][2] if os.environ.get('SWORDFILM_KEEP') else 0      # up to where the second film begins to go over into the third
    if kept:
        import cv2
        c=cv2.VideoCapture(os.environ['SWORDFILM_KEEP'])
        for k in range(kept): ok,f=c.read(); assert ok; cv2.imwrite(OUT+'f/%04d.png'%k,f,[cv2.IMWRITE_PNG_COMPRESSION,1])
    pick=[int(v) for v in sys.argv[1:]]
    with Pool(4) as p: p.map(one,[j for j in jobs[kept:] if not pick or j[0] in pick],chunksize=10)
    for i,k in enumerate(starts):
        if k>=kept: Image.open(OUT+'f/%04d.png'%k).save(OUT+'ModeSword%s.jpg'%('' if i==0 else i+1),quality=93,subsampling=0)
