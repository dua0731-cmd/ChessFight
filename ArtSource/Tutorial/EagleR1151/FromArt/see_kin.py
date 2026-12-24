import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, kin as KN, cmp as C, time
from PIL import Image
V=dict(top=((1.7,-.05,6.2),(1.7,.0,0),58),under=((1.7,-.05,-6.2),(1.7,0,0),58),back=((3.0,4.6,2.6),(1.4,.0,.1),58),side=((6.2,.5,.6),(.4,.6,-.1),70),bside=((4.2,3.6,1.9),(.5,.5,-.1),66),close=((2.6,2.0,1.6),(1.5,.0,.05),58))
def shot(name,view,size=(1000,620),wing=None,**k):
    v,f,u,n,part,page,tex=wing or KN.load(); fr=KN.frames(KN.named(name)); o,nn=KN.bend(None,fr,v,n,f,part,page); return Image.fromarray(C.shot([(o,f,u,nn,tex)],*V[view],size,floor=False,expo=1.0,**k))
if __name__=='__main__':
    t=time.time(); it=sys.argv[1:] or ['rest:top','rest:under','beat0.78:back','fold0.5:back','fold1:side','fold1:bside']; w=KN.load(); ims=[shot(*q.split(':'),wing=w) for q in it]; c=2; I=Image.new('RGB',(1000*c,620*((len(ims)+c-1)//c)),'white')
    for i,m in enumerate(ims): I.paste(m,((i%c)*1000,i//c*620))
    I.save('/tmp/new/kin.jpg',quality=87); print(round(time.time()-t,1))
