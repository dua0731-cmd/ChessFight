import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, scene2 as S, pose2 as P
D=S.D; T=D.Sheets('/tmp/b/sheet'); Z=(700,600); ims=[]
def one(face='calm',yaw=0,look=0,roll=0): b,body,at=S.stand(face); b['neckYaw']=yaw*.8; b['headYaw']=yaw*.2; b['neckPitch']=36+look*.35; b['headPitch']=look*.25; b['headRoll']+=roll; return S.made(b,body,at)
C=[dict(yaw=80),dict(yaw=-45,look=30),dict(look=35),dict(look=-25),dict(face='sorry'),dict(face='sleepy',roll=5)]
for v in (((.9,-4.4,2.0),(0,-.45,1.5),84),((-3.0,3.6,2.4),(0,-.3,1.5),84)):
    for c in C: ims.append(S.view(one(**c),*v,Z,0.,T))
S.sheet(ims,6,'/tmp/b/h1.jpg')
