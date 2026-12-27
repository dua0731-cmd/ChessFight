import sys,time,numpy as np; S=sys.argv[sys.argv.index('--')+1]+'/work/'
t0=time.time(); log=lambda *a:print('%.0fs'%(time.time()-t0),*a,flush=True)
z=np.load(S+'fields0.npz'); C,R,vn=z['C'].astype(np.float32),z['rough'].astype(np.float32),z['vn']; d=np.load(S+'dense.npz'); V,T=d['v'].astype(float),d['t']
E=np.unique(np.sort(np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),axis=1),axis=0); log('edges',len(E)); a,b=E.T; dg=1+np.bincount(E.ravel(),minlength=len(V)).astype(np.float32); step=np.sqrt((np.linalg.norm(V[a]-V[b],axis=1)**2).mean()/2)*.93
def diff(f,sig):
    n=max(1,int(round((sig/step)**2))); f=f.astype(np.float32); o=f if f.ndim==2 else f[:,None]
    for _ in range(n): o=np.stack([(o[:,c]+np.bincount(a,o[b,c],len(V))+np.bincount(b,o[a,c],len(V)))/dg for c in range(o.shape[1])],1).astype(np.float32)
    return o if f.ndim==2 else o[:,0]
_a,_b,_c=V[T[:,0]],V[T[:,1]],V[T[:,2]]; _n=np.cross(_b-_a,_c-_a); _q=np.maximum((_n**2).sum(1),1e-24)[:,None]; _g=(np.cross(_n,_c-_b)/_q,np.cross(_n,_a-_c)/_q,np.cross(_n,_b-_a)/_q); _w=np.sqrt(_q[:,0])
OFF=np.stack([(V[:,k]+np.bincount(a,V[b,k],len(V))+np.bincount(b,V[a,k],len(V)))/dg-V[:,k] for k in range(3)],1)
def steady(f):
    '''the neighbours do not lie evenly round a vertex, so each averaging also slides the field a little: that slide taken out'''
    for _ in range(2):
        g=(f[T[:,0]][:,None]*_g[0]+f[T[:,1]][:,None]*_g[1]+f[T[:,2]][:,None]*_g[2]); num=np.stack([sum(np.bincount(T[:,c],g[:,k]*_w,len(V)) for c in range(3)) for k in range(3)],1); den=sum(np.bincount(T[:,c],_w,len(V)) for c in range(3))[:,None]; gv=num/np.maximum(den,1e-24)
        gv=diff(gv,step*2); f0=f if _==0 else f0; f=f0-(gv*OFF).sum(1)
    return f
ease=lambda x:np.clip(x,0,1)**2*(3-2*np.clip(x,0,1)); gate=lambda x,p,q:ease((x-p)/(q-p))
r,g,bl=C.T; X,Y,Z=V.T
eyes=[(.153,-1.607,1.432),(-.131,-1.558,1.440)]; ex=np.min([np.linalg.norm(V-np.array(e),axis=1) for e in eyes],0); nose=np.linalg.norm((V-[-.012,-1.775,1.275])/[1,1,.8],axis=1)
keep=gate(ex,.055,.075)*gate(nose,.085,.105)*gate(Z,.012,.03); chroma=r-bl
dark=1-gate(r,.45,.72); wo=gate(r,.72,.80)*(1-gate(bl,.12,.22))*keep; wc=gate(r,.84,.90)*gate(bl,.36,.44)*keep; wd=(1-gate(r,.36,.42))*gate(r,.27,.31)*keep
head=gate(Y,-1.12,-1.2)*gate(Z,.95,1.05)
# creamness: the light paint only, evened wide on the body and narrow on the face
def norm(num,w,s,base=None):
    q=diff(np.concatenate([num*w[:,None],w[:,None]],1),s); return q[:,:-1]/np.maximum(q[:,-1:],1e-5),q[:,-1]
wl=gate(r,.72,.85)*keep; cr=gate(bl,.17,.38)
c1,w1=norm(cr[:,None],wl,.021); c1=np.where(w1[:,None]>.02,c1,norm(cr[:,None],wl,.045)[0]); c2,_=norm(cr[:,None],wl,.034); log('creamness')
cream_f,cream_b=steady(c1[:,0]),steady(c2[:,0])
out=dict(cream_f=cream_f,cream_b=cream_b,head=head)
MEAN=dict(o=(.851,.455,.051),c=(.937,.729,.484),d=(.353,.232,.158))
for k,w in (('o',wo),('c',wc),('d',wd)):
    m=np.array(MEAN[k],np.float32); q=diff(np.concatenate([(C-m)*w[:,None],w[:,None]],1),.045); out['col_'+k]=m+q[:,:3]/(q[:,3:]+.02); log('colour',k,np.round(np.quantile(out['col_'+k],[.02,.5,.98],axis=0),3).tolist())
out['rough']=diff(R,.02); 
np.savez(S+'fields.npz',**{k:v.astype(np.float32) for k,v in out.items()}); log('saved')
