"""high.npz -> high2.npz: the repairs of mend.py, the tail's rough root smoothed, and the colours filled in where the old collar and the seams had left stains."""
import sys,time; sys.path[:0]=['/tmp/w3']
import numpy as np, mend, body1 as B
from mend import around, st
from PIL import Image
from scipy.spatial import cKDTree
t0=time.time(); say=lambda *a: print(round(time.time()-t0,1),*a,flush=True)
def texcol(F,C,n,T,flat):
    c=np.zeros((n,3),np.float32)+flat; ok=C[...,0]>=0; u=C[ok]; c[F[ok]]=T[np.clip((u[:,1]*4096).astype(int),0,4095),np.clip((u[:,0]*4096).astype(int),0,4095)]; return c
def fill(c,mask,F,times=400):
    """The colours where mask is set, taken over evenly from round about."""
    c=c.copy(); touch=mask[F].any(1); ids=np.unique(F[touch]); r=np.full(len(c),-1); r[ids]=np.arange(len(ids)); A,deg=around(r[F[touch]],len(ids)); x=c[ids].astype(np.float64); m=mask[ids]; far=np.ones(len(ids),bool); val=~m
    # first a rough fill outward from the edge, then evened out
    y=np.where(val[:,None],x,0); w=val.astype(float)
    for _ in range(600):
        nw=(A@(w>0).astype(float)); new=(w==0)&(nw>0)
        if not new.any(): break
        y[new]=(A[new]@(y*(w>0)[:,None]))/nw[new,None]; w[new]=1
    x=np.where(m[:,None],y,x)
    for _ in range(times): x[m]=((A@x)/deg[:,None])[m]
    c[ids]=x; return c
def near(P,q,d): return cKDTree(q).query(P,distance_upper_bound=d)[0]<d
def main():
    d=dict(np.load('/tmp/b/high.npz')); T=np.asarray(Image.open('/tmp/new/body/tex0.jpg').convert('RGB')); own0=int(d['ownh'])
    # head
    own=(np.arange(len(d['Ph']))<own0).astype(float); Ph,Fh,Ch,(own,)=mend.finer2(d['Ph'],d['Fh'],d['Ch'],mend.by_nape,(own,),1); P0=Ph; Ph,on=mend.nape(Ph,Fh); c=texcol(Fh,Ch,len(Ph),T,(246,205,150)); lip=np.unique(Fh[(Ch[...,0]<0).any(1)]); lip=lip[own[lip]>.9]; under=Ph[:,2]<.32
    mask=(own<.95)|(near(Ph,Ph[lip],.034)&under&(np.hypot(Ph[:,0],Ph[:,1]+.95)>.13))
    grown=on>0; mask|=grown|near(Ph,Ph[grown],.012)
    # (the brown and gold specks further up on the skirt)
    speck=under&(Ph[:,2]<.30)&((c[:,2]<105)|(c.max(1)-c.min(1)>120)); mask|=near(Ph,Ph[speck],.010)&under if speck.any() else mask
    och=fill(c,mask,Fh); say('head',len(Fh),'filled in',mask.sum())
    # torso
    lab=(d['labt']==5).astype(float); leg=(d['labt']==3).astype(float); tl=(d['labt']==4).astype(float); Pt,Ft,Ct,(gt,lab,gw,tw,leg,tl)=mend.finer2(d['Pt'],d['Ft'],d['Ct'],mend.by_rims,(d['gt'],lab,d['gw'],d['tw'],leg,tl),2); Pt,w,h=mend.back(Pt,Ft,lab>.3); say('back',(w>0).sum(),len(Ft))
    c=texcol(Ft,Ct,len(Pt),T,(150,45,12)); A,deg=around(Ft,len(Pt)); cream=(c[:,2]>95)&(leg<.5); x,y,z=Pt.T
    # the tail's root on the underside: rough where the generator had to guess; evened out, most at the crease
    crease=np.nonzero(cream&(np.asarray(A@(~cream).astype(float)).ravel()>0)&(z<.02)&(y>.25)&(np.abs(x)<.60))[0]; far=cKDTree(Pt[crease]).query(Pt,distance_upper_bound=.25)[0]; far=np.where(np.isfinite(far),far,9); s=(1-st(.10,.20,far))*(z<.10)*(y>.25)*(leg<.3); ids=np.nonzero(s>0)[0]; sub=A[ids][:,:]; Q=Pt.copy()
    for k in range(60):
        for lam in (.6,-.62): Q[ids]+=lam*s[ids,None]*((sub@Q)/deg[ids,None]-Q[ids])
    for k in range(6): Q[ids]+=.5*s[ids,None]*((sub@Q)/deg[ids,None]-Q[ids])
    say('tail root evened',len(ids),'moved at most',np.linalg.norm(Q-Pt,axis=1).max().round(4)); Pt=Q
    mask=(gt>.3)|(lab>.3); mask=near(Pt,Pt[mask],.012); mask&=~((leg>.5)); dot=cream&(far<.25)&(c.max(1)<120); mask|=near(Pt,Pt[dot],.008) if dot.any() else mask; oct_=fill(c,mask,Ft); say('torso filled in',mask.sum())
    chest=(np.abs(x)<.3)&(y<-.5)&(z<.0)&(z>-.3)&~mask; print('the breast\'s colour',np.median(c[chest],0))
    d.update(Ph=Ph,Fh=Fh,Ch=Ch,onh=on,ownh=own,och=och,owh=(np.abs(och-texcol(Fh,Ch,len(Ph),T,(246,205,150))).max(1)>0),Pt=Pt,Ft=Ft,Ct=Ct,gt=gt,labt=np.where(lab>.3,5,np.where(leg>.5,3,np.where(tl>.5,4,0))),gw=gw,tw=tw,oct=oct_,owt=mask,ball=np.median(c[chest],0)); np.savez('/tmp/b/high2.npz',**d); say('saved')
if __name__=='__main__': main()
