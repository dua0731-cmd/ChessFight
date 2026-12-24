"""One board: the new bird standing and flying, and its ten faces."""
import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, scene2 as S, pose2 as P
from PIL import Image, ImageDraw, ImageFont
from multiprocessing import Pool
FONT='/tmp/fonts/bhs.ttf'
NAMES=dict(calm='평소',keen='집중',happy='기쁨',angry='화남',surprised='놀람',displeased='못마땅',sleepy='졸림',sorry='미안',dazed='어질어질',wink='윙크')
def job(a):
    kind,x=a; T=S.D.Sheets('/tmp/b/sheet')
    if kind=='face': o=S.made(*S.stand(x)); m=x=='wink'; return S.view(o,((-1.5 if m else 1.5),-3.7,1.95),(0,-.60,1.68),112,(560,520),0.,T)
    if kind=='stand': o=S.made(*S.stand()); return S.view(o,*x,(940,860),0.,T)
    o=S.made(*S.fly(.12)); return S.view(o,*x,(940,860),None,T)
def main(out):
    jobs=[('stand',((3.0,-6.4,1.7),(0,0,1.05),66)),('stand',((-3.2,6.0,2.8),(0,.1,1.0),64)),('fly',((3.6,-6.4,-1.0),(0,0,.0),52))]+[('face',n) for n in NAMES]
    with Pool(4) as p: im=p.map(job,jobs,1)
    W=Image.new('RGB',(2820,860+2*520+12),(255,255,255)); d=ImageDraw.Draw(W); f=ImageFont.truetype(FONT,34)
    for i in range(3): W.paste(Image.fromarray(im[i]),(i*940,0))
    for i,n in enumerate(NAMES): x,y=i%5*564,866+i//5*524; W.paste(Image.fromarray(im[3+i]),(x,y)); d.rounded_rectangle((x+14,y+14,x+30+f.getlength(NAMES[n]),y+64),10,fill=(255,255,255)); d.text((x+22,y+39),NAMES[n],font=f,fill=(60,30,20),anchor='lm')
    W.save(out,quality=90); print(W.size)
if __name__=='__main__': main('/tmp/b/board4.jpg')
