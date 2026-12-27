# Which of the places lie in the hall's open air: air is filled in from a few spots known to be open, and stops at every surface (glass too).
# python a4_air.py -> places_air.bin, and sheet.bin all ones (no place is inside anything any more, so every back that is seen counts)
import numpy as np, json, time
H=__import__('os').environ['LOOK3_WORK']; t0=time.time(); say=lambda *x: print('%5.1f'%(time.time()-t0),*x,flush=True)
P=np.load(H+'hall_raw.npz')['P'].astype('f4'); lo=np.array([-37,-6,-18],'f4'); hi=np.array([37,48,164],'f4'); q=.3; n=np.ceil((hi-lo)/q).astype(int); wall=np.zeros(n,bool); say('grid',n,len(P))
e=np.maximum(np.maximum(np.linalg.norm(P[:,1]-P[:,0],axis=1),np.linalg.norm(P[:,2]-P[:,0],axis=1)),np.linalg.norm(P[:,2]-P[:,1],axis=1)); k=np.maximum(1,np.ceil(e/.14).astype(int)); cnt=0
def put(X):
    i=np.floor((X-lo)/q).astype(int); ok=((i>=0)&(i<n)).all(1); i=i[ok]; wall[i[:,0],i[:,1],i[:,2]]=True
for m in np.unique(k):
    t=np.nonzero(k==m)[0]; a=np.array([(x,y) for x in range(m+1) for y in range(m+1-x)],'f4')/m; b=np.concatenate([1-a.sum(1,keepdims=True),a],1)
    for s in range(0,len(t),max(1,4000000//len(b))): put((b[None,:,:,None]*P[t[s:s+max(1,4000000//len(b))]][:,None]).sum(2).reshape(-1,3)); 
say('walls',int(wall.sum()))
iz=int((-13.2-lo[2])/q); wall[:,:int((-.3-lo[1])/q),iz:iz+3]=True                  # nobody gets under the entrance from outside
air=np.zeros(n,bool)
for s in((0,3,10),(0,12,62),(0,19,100),(0,18,143),(18,0,60),(-18,0,60),(0,30,75)):
    i=np.floor((np.array(s)-lo)/q).astype(int); assert not wall[tuple(i)],s; air[tuple(i)]=True
def grow(X):
    for ax in range(3):
        a=np.roll(X,1,ax); b=np.roll(X,-1,ax); i=[slice(None)]*3; i[ax]=0; a[tuple(i)]=False; i[ax]=-1; b[tuple(i)]=False; X=X|a|b
    return X
free=~grow(wall); it=0; last=0                                             # only through openings a resident fits through (.9 m)
say('spots kept',int((free&air).sum()),'of',int(air.sum())); air&=free
while True:
    for ax in range(3):
        for d in(1,-1):
            r=np.roll(air,d,ax); ix=[slice(None)]*3; ix[ax]=0 if d==1 else -1; r[tuple(ix)]=False; air|=r&free
    it+=1
    if it%8==0:
        c=int(air.sum())
        if c==last: break
        last=c
say('air',last,'rounds',it)
for k_ in range(2): air=grow(air)&~wall                                     # and up to the surfaces again
say('up to the surfaces',int(air.sum()))
p=np.fromfile(H+'places.bin','f4').reshape(-1,3); i=np.floor((p-lo)/q).astype(int); ok=((i>=0)&(i<n)).all(1); good=np.zeros(len(p),bool); good[ok]=air[tuple(i[ok].T)]; say('places',len(p),'in the air',int(good.sum()))
x,y,zz=np.abs(p[:,0]),p[:,1],p[:,2]                                        # and inside the hall's walls, room by room
plan=((x<7.4)&(zz>-13.4)&(zz<0)&(y>0)&(y<10.7))|((x<19.6)&(zz>-2.8)&(zz<14)&(y>0)&(y<12.8))|((x<33.9)&(zz>-13.5)&(zz<66)&(y>13.3))|((x<33.9)&(zz>10.3)&(zz<66)&(y>-4))|(np.hypot(x,zz-92.06)<31)|((x<7.5)&(zz>118)&(zz<129.5)&(y>16))|((x<6.3)&(zz>129)&(zz<158.2)&(y>16))
plan&=~((y<.05)&(x<20.6)&(zz<14.4))&~((x<8.3)&(zz>13)&(zz<52)&(y<(zz-14)*8/38))&~((x<14.2)&(zz>50.5)&(zz<66.2)&(y<8))&~((zz>120.7)&(y<16)&(x<10.8))&~((np.hypot(x,zz-92)<8.1)&(y<16)&(y>-4))   # not under the foyer, the stair, the landing, the gallery, the dais
good&=plan; say('inside the walls',int(good.sum()))
b=p[~good]; say('left out by height',np.histogram(b[:,1],bins=[-6,-4,-2,0,2,4,8,12,16,20,30,50]))
for y in(-2.,3.):
    j=int((y-lo[1])/q); row=[]
    for x in range(0,n[0],4): row.append(''.join('#' if wall[x:x+4,j,zz:zz+4].any() else('.' if air[x:x+4,j,zz:zz+4].mean()>.5 else ' ') for zz in range(0,340,4)))
    print('y',y); print('\n'.join(row))
p[good].astype('f4').tofile(H+'places_air.bin'); np.ones(len(P),np.uint8).tofile(H+'sheet.bin'); say('done')
