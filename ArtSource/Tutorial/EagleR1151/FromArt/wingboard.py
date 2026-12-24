"""Stills of the new wing for dy: open, half folded, folded; and close to where the feathers meet."""
import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, kin as KN, cmp as C, see_kin as SK, wingfilm as WF, time
from PIL import Image, ImageDraw, ImageFont
from multiprocessing import Pool
FONT='/tmp/fonts/bhs.ttf'; W=WF.W
def fit(o,eye,at,size,fill=.90):
    """The same direction and distance, aimed and zoomed so that the points fill the picture."""
    eye,at=np.array(eye,float),np.array(at,float)
    for _ in range(4):
        fw=at-eye; D=np.linalg.norm(fw); fw/=D; rt=np.cross(fw,[0,0,1.]); rt/=np.linalg.norm(rt); up=np.cross(rt,fw); q=o-eye; z=q@fw; x,y=(q@rt)/z,(q@up)/z; mv=rt*(x.max()+x.min())/2*D+up*(y.max()+y.min())/2*D; eye,at=eye+mv,at+mv
    return tuple(eye),tuple(at),36*fill*min(1/(x.max()-x.min()),size[1]/size[0]/(y.max()-y.min()))
def cell(a):
    name,V,size,zoom,on=a; v,f,u,n,part,page,tex=W; o,nn=KN.bend(None,KN.frames(KN.named(name)),v,n,f,part,page); eye,at,lens=fit(o,V[0],V[1],size)
    if zoom>1: c=o[on(part,page)].mean(0); eye,at,lens=tuple(np.array(eye)+c-np.array(at)),tuple(c),lens*zoom
    return Image.fromarray(C.shot([(o,f,u,nn,tex)],eye,at,lens,size,finer=2,floor=False,expo=1.0,bg=.945))
def tips(part,page): return (part==2)|(part==3)
def inner(part,page): return (part==5)|(part==6)
S=(1000,560); top=((1.95,1.6,5.2),(1.66,-.02,.03)); half=((3.5,3.6,2.8),(1.30,.25,.02)); fold=((4.6,3.0,1.35),(.62,.55,-.30))
J=[('rest',top,S,1,None),('fold0.42',half,S,1,None),('fold1',fold,S,1,None),('rest',((3.0,2.4,2.3),(1.66,-.02,.03)),S,2.1,tips),('beat0.750',((3.6,3.5,2.6),(1.62,.12,.02)),S,1,None),('fold1',((3.6,3.2,1.2),(.62,.55,-.30)),S,1.8,inner)]
T=['다 폈을 때 (위에서)','반쯤 접었을 때','다 접었을 때','다 편 깃털 끝, 가까이','날개를 들어 올리는 중','다 접은 깃털, 가까이']
if __name__=='__main__':
    t=time.time()
    with Pool(3) as p: ims=p.map(cell,J)
    pad,bar=16,64; w,h=1000,560; I=Image.new('RGB',(3*w+4*pad,2*(h+bar)+3*pad+96),(255,255,255)); d=ImageDraw.Draw(I); f1,f2=ImageFont.truetype(FONT,46),ImageFont.truetype(FONT,34)
    d.text((pad+8,22),'새 날개: 큰 깃털이 한 장씩 따로 움직입니다',font=f1,fill=(40,28,20))
    for i,m in enumerate(ims): x,y=pad+(i%3)*(w+pad),96+pad+(i//3)*(h+bar+pad); I.paste(m,(x,y)); d.text((x+10,y+h+10),T[i],font=f2,fill=(70,52,40))
    I.save('/tmp/new/wing_board.jpg',quality=90); print(I.size,round(time.time()-t,1))
