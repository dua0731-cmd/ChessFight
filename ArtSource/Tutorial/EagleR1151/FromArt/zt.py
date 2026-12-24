import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, kin as KN, cmp as C, see_kin as SK
from PIL import Image
w=KN.load(); P=lambda x,y:KN.at(x,y)
def near(x,y,up=.5,back=.45,lens=60,side=0.):
    a=KN.at(x,y); return (tuple(a+np.array([side,back,up])),tuple(a),lens)
SK.V.update(t1=near(897+0,940),t2=near(745+60,1015),t3=near(1142,760),t4=near(1290,776,up=-.5,back=.1))
q=sys.argv[1:] or ['rest:t1','rest:t2','rest:t3','rest:t4']
ims=[SK.shot(*k.split(':'),wing=w,size=(900,640)) for k in q]; I=Image.new('RGB',(1800,1280)); [I.paste(m,((i%2)*900,i//2*640)) for i,m in enumerate(ims)]; I.save('/tmp/new/zt.jpg',quality=90)
