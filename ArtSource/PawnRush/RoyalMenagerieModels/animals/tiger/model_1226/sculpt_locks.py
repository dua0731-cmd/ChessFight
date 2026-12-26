import re,numpy as np,os
_s=open(os.path.join(os.path.dirname(__file__),'sculpt.py')).read(); LOCKS=eval(_s[_s.index('LOCKS=[')+6:_s.index('\n]',_s.index('LOCKS=['))+2])
nm=lambda x:np.asarray(x,float)/np.linalg.norm(x)
def near(q,rnd=.35,steps=34):
    """distance to the nearest lock of fur (sculpt.leaf's own shape)"""
    out=np.full(len(q),.2,np.float32); G=np.zeros((len(q),3),np.float32)
    for P,A,B_,n in LOCKS:
        P=np.asarray(P,float); t=np.linspace(0,1,steps); C=((1-t)**2)[:,None]*P[0]+(2*t*(1-t))[:,None]*P[1]+(t*t)[:,None]*P[2]; L=np.linalg.norm(np.diff(C,axis=0),axis=1).sum(); e=np.clip((t-rnd)/(1-rnd),0,1); f=np.where(t<rnd,.72+.28*np.sin(np.pi/2*t/rnd),1-(.875*e)**1.9)
        i=np.flatnonzero(((q>C.min(0)-A-.03)&(q<C.max(0)+A+.03)).all(1)); x=q[i]; n=nm(n)
        for j in range(steps):
            tg=nm(C[min(j+1,steps-1)]-C[max(j-1,0)]); w=nm(np.cross(n,tg)); nn=np.cross(tg,w); a,b_=A*f[j],B_*(f[j]**.8); c=max(L/steps*2.2,b_*.7); dd=x-C[j]; p,r,s=dd@w/a,dd@nn/b_,dd@tg/c; g=np.sqrt(p*p+r*r+s*s)+1e-6; gg=np.sqrt((p/a)**2+(r/b_)**2+(s/c)**2)+1e-6; v=g*(g-1)/gg; b=v<out[i]; out[i[b]]=v[b]; G[i[b]]=((p/a)[:,None]*w+(r/b_)[:,None]*nn+(s/c)[:,None]*tg)[b]/gg[b][:,None]
    return out,G
