import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, kin as KN, cmp as C, see_kin as SK
from PIL import Image
SK.V.update(ztop=((2.2,-.4,2.2),(2.2,-.33,.1),60),zund=((2.2,-.4,-2.2),(2.2,-.33,.1),60),ztop2=((2.1,.9,1.6),(1.9,-.25,.1),50))
w=KN.load(); ims=[SK.shot(*q.split(':'),wing=w,size=(1000,700)) for q in ('rest:ztop','rest:zund','rest:ztop2','fold0.5:close')]
I=Image.new('RGB',(2000,1400)); [I.paste(m,((i%2)*1000,i//2*700)) for i,m in enumerate(ims)]; I.save('/tmp/new/zoomw.jpg',quality=90)
