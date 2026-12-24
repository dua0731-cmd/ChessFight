import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, scene2 as S, pose2 as P
D=S.D; T=D.Sheets('/tmp/b/sheet')
def main(names,view,size,cols,out,look=0.):
    ims=[]
    for n in names:
        o=S.made(*S.stand(n,look)); ims.append(S.view(o,*view,size,0.,T))
    S.sheet(ims,cols,out)
N=['calm','keen','happy','angry','surprised','displeased','sleepy','sorry','dazed','wink']
if __name__=='__main__': main(N,((1.7,-3.6,1.95),(.05,-.62,1.62),105),(600,560),5,'/tmp/b/f1.jpg')
