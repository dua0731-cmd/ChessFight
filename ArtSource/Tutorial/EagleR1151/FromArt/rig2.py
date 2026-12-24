"""The new eagle's skeleton and which bone each point follows. low3.npy, wing_made.npz -> bird2.npz
Rest: the game's model in Blender's axes, x the bird's left, y back, z up, its origin the body's middle, metres. The left side; the right one mirrored."""
import sys; import where
import numpy as np, low2, body1, ridge, pad, sheet2 as S, kin as KN, weights2 as W2, unbend as U
from bodyset import st
from face_lines import eye
V=lambda *a: np.array(a,float)
unit=lambda v: np.asarray(v,float)/np.linalg.norm(v)
NECK=V(0,-.46,.07); HIP=V(.355,.039,-.26); KNEE=V(.306,-.048,-.572); ANKLE=V(.313,.022,-.775)
FOOT=V(.322,.030,-.88)                                                   # the middle of the foot, seen from above
# the toes: which way each points (degrees from ahead, + outward), its root and its claw's joint from the foot's middle (m)
TOES=((4.,.130,.235),(180.,.075,.140),(47.,.125,.225),(-33.,.125,.230))   # ahead, behind, the outer side, the inner side
TAIL=V(0,.516,.087); TAILS=V(.30,.50,.03)
BROW=V(.205,-.800,.735); BROW_IN,BROW_OUT=V(.104,-.880,.668),V(.300,-.680,.760); CREST=V(0,-.56,.86); MEDAL=V(0,-.735,-.175); CHEST=V(0,-.28,-.12)
ARMS=(('Humerus',KN.SHOULDER),('Forearm',KN.ELBOW),('Hand',KN.WRIST))
def toe(k):
    a,r,c=TOES[k]; d=V(np.sin(np.radians(a)),-np.cos(np.radians(a)),0); return FOOT+d*r+V(0,0,.0),FOOT+d*c+V(0,0,.0),d
def bones():
    """{name: (head, tail, parent)}. The wing's bones lie along the way they stretch, straight on the body: their places are set by the game."""
    b={'Body':(V(0,0,0),V(0,.5,0),None),'Chest':(CHEST,CHEST+V(0,-.3,-.05),'Body'),'Neck1':(NECK,NECK+V(0,-.05,.12),'Body'),'Neck2':(NECK,NECK+V(0,-.05,.24),'Neck1'),'Head':(NECK,NECK+V(0,-.10,.50),'Neck2'),
       'Tail':(TAIL,TAIL+V(0,.55,0),'Body'),'Medal':(MEDAL,MEDAL+V(0,-.01,-.2),'Chest'),'Jaw':(low2.HINGE,low2.HINGE+V(0,-.24,-.07),'Head'),'CrestMid':(CREST,CREST+V(0,.3,.02),'Head')}
    L={'Thigh':(HIP,KNEE,'Body'),'Shank':(KNEE,ANKLE,'Thigh'),'Foot':(ANKLE,ANKLE+V(0,-.02,-.12),'Shank'),'TailS':(TAILS,TAILS+V(.35,.35,0),'Tail'),'Brow':(BROW,BROW+V(.10,.03,.02),'Head'),'BrowIn':(BROW_IN,BROW_IN+V(-.05,-.02,-.02),'Head'),'BrowOut':(BROW_OUT,BROW_OUT+V(.03,.06,0),'Head'),'Mouth':(low2.CORNER,low2.CORNER+V(.03,.05,0),'Head')}
    for i in range(4): r,c,d=toe(i); L[f'Toe{i+1}']=(r,c,'Foot'); L[f'Claw{i+1}']=(c,c+d*.09+V(0,0,-.05),f'Toe{i+1}')
    for n,j in ARMS: L[n]=(j,j+V(.3,0,0),'Body')
    for i in range(KN.FEATHERS):
        J=KN.at(*KN.PIVOT[i]); d=KN.G_dir(KN.ANG[i]); ln=KN.SEEN[i]*KN.S; L[f'F{i+1}']=(J,J+d*ln*.42,'Body'); L[f'F{i+1}t']=(J+d*ln*.42,J+d*ln,'Body')
    e,_,k=eye(1); g=low2.gaze(1); up=unit(V(0,0,1)-g*g[2])
    L['Eye']=(k,k+g*.15,'Head'); L['LidUp']=(k,k+g*.10+up*.10,'Head'); L['LidLo']=(k,k+g*.10-up*.10,'Head'); m=V(-1,1,1)
    for n,(h,t,p) in L.items():
        q=lambda s: p+s if p in L else p
        b[n+'_L']=(h,t,q('_L')); b[n+'_R']=(h*m,t*m,q('_R'))
    return b
BONES=bones(); NAMES=list(BONES)
# ---------------------------------------------------------------- the torso
def chest(p):
    x,y,z=p.T; return st(-.34,-.72,y)*(1-st(.0,.26,z))*(1-st(.24,.52,np.abs(x)))*.9
def torso(p):
    d=np.load('/tmp/b/high2.npz'); old=p['old']; v=p['v']; g,t,lab=d['gw'][old],d['tw'][old],d['labt'][old]; x,y,z=v.T; a=np.abs(x); w={}
    gold=lab==3; g=np.where(gold,1.,g); t=np.where(gold,0,t); t=t*(1-g)
    ang=np.degrees(np.arctan2(a,np.maximum(y-.35,1e-3))); side=np.clip((ang-6)/56,0,1)*st(.60,.95,t)*st(.05,.30,np.hypot(a,y-.35)-.12)
    w['Tail']=t*(1-side); w['TailS_L']=t*side*(x>0); w['TailS_R']=t*side*(x<=0)
    for s,on in (('_L',x>0),('_R',x<=0)):
        G=g*on; w['Thigh'+s]=G*~gold; foot=st(-.705,-.80,z); w['Shank'+s]=G*gold*(1-foot); ft=G*gold*foot; X,Y=a-FOOT[0],v[:,1]-FOOT[1]; f=np.hypot(X,Y); an=np.degrees(np.arctan2(X,-Y)); soft=lambda lo,hi: st(lo-4,lo+4,an)*(1-st(hi-4,hi+4,an)); own=np.zeros(len(v)); low=1-st(-.80,-.77,z)
        for k,on2 in enumerate((soft(-18,28),1-soft(-112,122),soft(28,122),soft(-112,-18))):
            _,r,c=TOES[k]; tt=st(r-.045,r+.045,f)*on2*low; cc=np.minimum(st(c-.016,c+.016,f)*on2*low,tt); w[f'Toe{k+1}{s}']=ft*(tt-cc); w[f'Claw{k+1}{s}']=ft*cc; own+=tt
        w['Foot'+s]=ft*np.clip(1-own,0,1)
    left=np.clip(1-g-t,0,1); c=chest(v); w['Chest']=left*c; w['Body']=left*(1-c); return w
# ---------------------------------------------------------------- the head
def crest(v): x,y,z=v.T; return st(-.56,-.24,y)*st(.70,.86,z)*.75
def head(p):
    v=p['v']; r,_=ridge.shares(v,p['f'],W2.head_colours(p)[:,2]<95); m=ridge.corners(p)*(1-r.sum(1))[:,None]; j=W2.jaw(p)*(1-m.sum(1)); w={'Jaw':j}; r=r*(1-j-m.sum(1))[:,None]; left=1-j-m.sum(1)-r.sum(1)
    for i,s in enumerate(('_L','_R')): w['BrowIn'+s],w['Brow'+s],w['BrowOut'+s]=r[:,3*i:3*i+3].T; w['Mouth'+s]=m[:,i]
    w['CrestMid']=left*crest(v); w['Head']=1-sum(w.values()); return w
def small(p,hw):
    n=len(p['v']); one=np.ones(n); s='' if 'side' not in p else ('_L' if p['side']>0 else '_R'); k=p['name']
    if k=='Ring': return {b:x[p['skin']] for b,x in hw.items()}
    if k=='Socket': up=p['row']==0; q={b:np.r_[x[p['skin']],np.zeros((~up).sum())] for b,x in hw.items()}; q['Head']=q['Head']+~up; return q
    if k=='Ceiling': q={b:np.r_[x[p['skin']],0.] for b,x in hw.items()}; q['Head'][-1]=1; return q
    if k=='Eye': return {'Eye'+s:one}
    if k=='Lidup': return {'LidUp'+s:one}
    if k=='Lidlo': return {'LidLo'+s:one}
    if k in('Floor','Roof'):
        w=np.ones(n) if k=='Floor' else np.zeros(n); w[p['back']]=.5; q={b:np.zeros(n) for b in hw}; q['Jaw']=w; q['Head']=1-w
        # the lips are the skin's own edge
        ids=HEAD['lower'] if k=='Floor' else HEAD['upper']; near=np.exp(-(p['d']/.012)**2); i=np.argmin(np.linalg.norm(p['v'][:,None]-p['v'][p['lip']][None],axis=2),1); near[p['back']]=0; near[p['lip']]=1
        return {b:q[b]*(1-near)+x[ids[i]]*near for b,x in hw.items()}
    if k=='Tongue': w=st(-.755,-.83,p['v'][:,1]); return {'Jaw':.35+.65*w,'Head':.65-.65*w}
    if k in('Ball','Collar'): c=chest(p['v']); return {'Chest':c,'Body':1-c}
    if k=='Medal': return {'Medal':one}
    raise KeyError(k)
def legs_apart(p):
    """The torso and the two gold legs as pieces of their own: each leg's tube goes on up into the feathers' hem, the hem is shut from inside. Nothing of it
    shows while the bird stands; drawn up, the leg slides under the hem instead of tearing at it."""
    v,f,uv,nn,old=p['v'],p['f'],p['uv'],p['nn'],p['old']; lab=np.load('/tmp/b/high2.npz')['labt'][old]; w=torso(p); gold=(lab==3)[f].sum(1)>=2; out=[]
    def take(sel):
        ids,g=np.unique(f[sel],return_inverse=True); return ids,g.reshape(-1,3)
    ids,g=take(~gold); rv,ru,rn=v[ids],uv[~gold],nn[~gold]; rw={}
    for k,x in w.items():
        s=k[-2:]; rw[k]=x[ids]+(w['Shank'+s][ids] if k[:5]=='Thigh' else 0) if k[:5]!='Shank' else np.zeros(len(ids))
    pieces=[]; rv=rv.copy()
    for sg,s in ((1,'_L'),(-1,'_R')):
        r=np.linalg.norm(rv[:,:2]-[.305*sg,.030],axis=1); by=(r<.13)&(rv[:,2]<-.55); rv[by,2]=np.maximum(rv[by,2],-.600+.5*np.maximum(0,.112-r[by]))       # (no tip of the hem hangs down along the leg)
        L=max((l for l in body1.loops(g) if abs(rv[l].mean(0)[0]-.306*sg)<.08 and rv[l].mean(0)[2]<-.5),key=len); m=len(L); c=np.array([.306*sg,.028,-.535]); k=len(rv); up=rv[L]*.35+c*.65; up[:,2]=-.545; rv=np.concatenate([rv,up,c[None]]); a=np.arange(m); n=(a+1)%m; F=np.concatenate([np.stack([L[a],L[n],k+n],1),np.stack([L[a],k+n,k+a],1),np.stack([k+a,k+n,np.full(m,k+m)],1)]); q=np.cross(rv[F[0,1]]-rv[F[0,0]],rv[F[0,2]]-rv[F[0,0]]); F=orient(F,g,L); g=np.concatenate([g,F]); ru=np.concatenate([ru,np.broadcast_to(S.at('hidden',.5,.5),(len(F),3,2))]); rn=np.concatenate([rn,np.broadcast_to(np.array([0,0,-1.]),(len(F),3,3))]); near=np.r_[L,L[np.zeros(1,int)]]; rw={b:np.r_[x,x[near]] for b,x in rw.items()}
        t=gold&(v[f].mean(1)[:,0]*sg>0); i2,h=take(t); tv,tu,tn=v[i2],uv[t],nn[t]; tw={b:x[i2].copy() for b,x in w.items()}; tw['Shank'+s]=tw['Shank'+s]+tw['Thigh'+s]; tw['Thigh'+s]=0*tw['Thigh'+s]; tv=shaft(tv,sg); E=max(body1.loops(h),key=len); m=len(E); k=len(tv); mid=np.array([.306*sg,.028,0]); r1=mid+(tv[E]-mid)*[.95,.95,0]+[0,0,-.553]; r2=mid+(tv[E]-mid)*[.72,.72,0]+[0,0,-.541]; top=mid+[0,0,-.538]; tv=np.concatenate([tv,r1,r2,top[None]]); a=np.arange(m); n=(a+1)%m
        F=np.concatenate([np.stack([E[a],E[n],k+n],1),np.stack([E[a],k+n,k+a],1),np.stack([k+a,k+n,k+m+n],1),np.stack([k+a,k+m+n,k+m+a],1),np.stack([k+m+a,k+m+n,np.full(m,k+2*m)],1)]); F=orient(F,h,E); nr=unitrow((tv[F]-mid)*[1,1,0]+[0,0,1e-6]); h=np.concatenate([h,F]); tu=np.concatenate([tu,np.broadcast_to(S.at('lip',.15,.5),(len(F),3,2))]); tn=np.concatenate([tn,nr]); near=np.r_[E,E,E[:1]]; tw={b:np.r_[x,x[near]*0+(1. if b=='Shank'+s else 0.)] for b,x in tw.items()}; pieces.append((tv,h,tu,tn,tw,'Leg'+s[1]))
    return [(rv,g,ru,rn,rw,'Torso')]+pieces
def shaft(v,sg):
    """The leg's tube kept round where it goes up into the feathers (the edge it was cut along flares out under the hem)."""
    v=v.copy(); mid=np.array([.305*sg,.030]); d=v[:,:2]-mid; r=np.linalg.norm(d,axis=1); most=.092-.022*st(-.60,-.54,v[:,2]); k=st(-.645,-.62,v[:,2])*np.maximum(0,1-most/np.maximum(r,1e-6)); v[:,:2]-=d*k[:,None]; return v
def unitrow(x): return x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1e-9)
def orient(F,g,L):
    """New triangles along an open edge L of g turned the way g is."""
    have=set(map(tuple,np.concatenate([g[:,[0,1]],g[:,[1,2]],g[:,[2,0]]]).tolist())); return F[:,::-1] if (F[0,0],F[0,1]) in have else F
def wing():
    """Both wings: points, triangles, the sheet's places, normals, shares."""
    v,f,uv,nn,part,page,_=KN.load(); w={n+'_L':np.zeros(len(v)) for n,_ in ARMS}; m=part==9
    for (n,_),x in zip(ARMS,KN.share(page[:,0])): w[n+'_L']=np.where(m,x,0)
    for i in range(KN.FEATHERS):
        q=part==i; d=KN.G_dir(KN.ANG[i]); a=((v-KN.at(*KN.PIVOT[i]))@d)/KN.S/KN.SEEN[i]; t=st(.18,.72,a); w[f'F{i+1}_L']=np.where(q,1-t,0); w[f'F{i+1}t_L']=np.where(q,t,0)
    uv=np.stack([.5+uv[...,0]*.5,1-uv[...,1]],-1); m=V(-1,1,1); return [(v,f,uv,nn,w,'WingL'),(v*m,f[:,::-1],uv[:,::-1],(nn*m)[:,::-1],{k[:-1]+'R':x for k,x in w.items()},'WingR')]
def build():
    global HEAD
    parts=list(np.load('/tmp/b/low3.npy',allow_pickle=True)); HEAD=next(p for p in parts if p['name']=='Head'); hw=head(HEAD); out=[]; HEAD['nn'],HEAD['drawn']=ridge.raised(HEAD['v'],HEAD['f'],HEAD['nn'],np.stack([hw[n+s] for s in ('_L','_R') for n in ('BrowIn','Brow','BrowOut')],1),BROW); np.savez('/tmp/b/drawn.npz',fold=HEAD['drawn'],share=sum(hw[n+s] for s in ('_L','_R') for n in ('BrowIn','Brow','BrowOut')))
    for p in parts:
        if p['name']=='Torso': out+=legs_apart(p); continue
        w=hw if p is HEAD else small(p,hw); out.append((p['v'],p['f'],p['uv'],p['nn'],w,p['name']+('' if 'side' not in p else 'LR'[p['side']<0])))
    out+=wing(); VV,F,UV,N,W,T=[],[],[],[],[],[]; k=0; names=[]
    for i,(v,f,u,n,w,name) in enumerate(out):
        x=np.zeros((len(v),len(NAMES)),np.float32)
        for b,q in w.items(): x[:,NAMES.index(b)]+=np.broadcast_to(q,len(v))
        VV.append(v); F.append(f+k); UV.append(u); N.append(n); W.append(x); T.append(np.full(len(f),i)); names.append(name); k+=len(v)
    v,f,uv,nn,W,T=(np.concatenate(a) for a in (VV,F,UV,N,W,T)); s=W.sum(1); print(f'{len(v)} points {len(f)} triangles {len(NAMES)} bones, shares sum to {s.min():.4f}..{s.max():.4f}')
    W=np.clip(W,0,None); o=np.sort(W,1)[:,-4][:,None]; cut=np.where(W>=np.maximum(o,1e-4),W,0); print('dropped at most',(W.sum(1)-cut.sum(1)).max().round(4)); W=cut/cut.sum(1,keepdims=True)
    P=pad.shapes(v,f,T,names,nn); np.savez('/tmp/b/bird2.npz',v=v,f=f,uv=uv,nn=nn,W=W,tag=T,tags=np.array(names),bones=np.array(NAMES),**{f'pad{s}{k}':P[s][i] for s in 'LR' for i,k in enumerate(('','n'))}); return v,f,uv,nn,W
if __name__=='__main__': build()
