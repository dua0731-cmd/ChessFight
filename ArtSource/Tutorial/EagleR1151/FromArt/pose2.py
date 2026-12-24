"""The new eagle posed from numbers as the game does it (EagleBody.Apply): every bone's turn about the model's own axes from the rest pose, a child's
on top of its parent's; the wings by kin.py. A point p of a bone at rest goes to P + A (p - J)."""
import sys; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151']
import numpy as np, kin as KN, rig2 as G, low2
import pose as Q
from shapes import turn, lerp, smooth
sw=Q.swing; F,U,L=Q.FWD,Q.UP,Q.LEFT; V=G.V; unit=G.unit
# EagleBody's numbers for this model
STAND,AHEAD,SOLE,LEAN=.99,.14,.244,-36.                    # standing: the middle over the ground, the feet ahead of it, their joints over the ground, the body's lean
NECK=(.36,.34,.22,.43); LID_GAIN,UNDER_GAIN=1.15,1.2; EYE_GAIN=.72; EYE_MAX=(19.,13.)
TAIL_SHUT,TAIL_STEP,TAIL_MOST=-42.,9.,8.
LEGS=dict(tucked=(-36.,-52.,-8.),reach=(52.,-22.,-26.),stand=(20.,-50.,22.),rest=(0.,0.,0.),hang=(22.,-50.,4.))
FACES=dict(calm={},keen=dict(lid=22,under=17,brow=-12,lift=-12,crest=12,slant=-6),
    happy=dict(lid=6,under=26,brow=15,lift=24,corner=18,jaw=15,crest=8,headPitch=-5,headRoll=-6,slant=6),
    angry=dict(lid=26,under=12,brow=-16,lift=-24,corner=-8,jaw=27,crest=28,headPitch=-9,slant=-16),
    surprised=dict(lid=-20,under=-9,brow=13,lift=46,jaw=24,crest=34,headPitch=-4),
    displeased=dict(lid=34,under=16,brow=-16,lift=-14,corner=-20,eyeYaw=-24,eyePitch=4,headYaw=16,headPitch=5,headRoll=7,slant=-8),
    sleepy=dict(lid=44,under=8,brow=10,lift=-8,eyePitch=10,headPitch=7,headRoll=9,slant=8),
    sorry=dict(lid=26,under=4,brow=26,lift=24,corner=-18,crest=-6,eyePitch=-14,headPitch=7,headRoll=8,slant=30),
    dazed=dict(lid=20,under=12,brow=16,lift=12,corner=-6,jaw=11,crest=16,eyeYaw=15,eyePitch=-11,lidR=10),
    wink=dict(lidL=-4,lidR=58,underR=16,browR=-4,liftL=18,liftR=-8,corner=16,jaw=8,headRoll=-8))
def show(b,name,w=1.):
    for k,x in FACES[name].items(): b['f_'+k]+=x*w
def legs(b,name,x=None,other=None):
    a=LEGS[name] if x is None else tuple(lerp(p,q,x) for p,q in zip(LEGS[name],LEGS[other]))
    for k,v in zip(('thigh','shank','foot'),a): b[k+'L']=b[k+'R']=v
def rise(bend,roll): return min(.0055*max(0.,bend+LEAN)+.0050*abs(roll),.10)
def solve(b,body=None,at=None):
    """{bone: (J, A, P)}. body: the whole bird turned; at: its middle's place."""
    R0=np.eye(3) if body is None else body; O=np.zeros(3) if at is None else np.asarray(at,float); out={}
    def put(n,A,P=None):
        J,_,par=G.BONES[n]
        if P is None:
            if par is None: P=O
            else: Jp,Ap,Pp=out[par]; P=Pp+Ap@(J-Jp)
        out[n]=(J,A,P)
    put('Body',R0,O); f=lambda k: b['f_'+k]
    put('Chest',R0@sw(F,U,b['breath'])); put('Medal',b['medal'] if 'medal' in b else out['Chest'][1])
    # wings
    for s in 'LR':
        fr=KN.frames(b,s); m=np.diag([1.,1,1]) if s=='L' else np.diag([-1.,1,1])
        for n,(J,A,P) in fr.items(): out[f'{n}_{s}']=(m@J,R0@m@A@m,O+R0@(m@P))
    # legs
    for s in 'LR':
        t,k,ft=b['thigh'+s],b['shank'+s],b['foot'+s]; A=R0@turn(F,b['aside'+s])@sw(-U,F,t); put('Thigh_'+s,A); A=A@sw(-U,F,k); put('Shank_'+s,A); A=A@sw(-U,F,ft); A=b['flat'] if 'flat' in b else A; put('Foot_'+s,A); c=b['toes']+b['toes'+s]
        for i in range(4):
            d=G.BONES[f'Claw{i+1}_{s}'][0]-G.BONES[f'Toe{i+1}_{s}'][0]; d=unit(d*[1,1,0]); T=A@sw(d,-U,c*.55); put(f'Toe{i+1}_{s}',T); put(f'Claw{i+1}_{s}',T@sw(d,-U,c))
    # neck and head: bent about the middle of the neck's ball, then turned about its own upright, so that it looks round level however the body leans; it
    # rises a little as it bends down or aside, over the collar
    bend=b['neckPitch']; H=R0@sw(F,-U,bend); put('Neck1',H); H=H@sw(F,L,-(b['neckYaw']+b['headYaw']+f('headYaw'))); put('Neck2',H); nod,roll=b['headPitch']+f('headPitch'),b['headRoll']+f('headRoll')
    H=H@sw(F,-U,nod)@sw(U,L,roll); put('Head',H); J,A,X=out['Head']; out['Head']=(J,A,X+H@U*rise(bend+nod,roll))
    put('Jaw',H@sw(F,-U,f('jaw')+b['jaw'])); put('CrestMid',H@sw(-F,U,f('crest')+b['crest'])); J,A,P=out['Head']
    for s,m in (('L',1.),('R',-1.)):
        o=L*m; g=low2.gaze(int(m)); over=unit(U-g*(g@U)); aside=unit(o-g*(g@o)); lid=f('lid')+f('lid'+s)+b['lid']; under=f('under')+f('under'+s); br=f('brow')+f('brow'+s); lift=f('lift')+f('lift'+s)
        ey=np.clip((f('eyeYaw')+b['eyeYaw'])*EYE_GAIN,-EYE_MAX[0],EYE_MAX[0]); ep=np.clip((f('eyePitch')+b['eyePitch'])*EYE_GAIN,-EYE_MAX[1],EYE_MAX[1])
        put('Eye_'+s,H@sw(F,L,-ey)@sw(F,-U,ep)); put('LidUp_'+s,H@sw(aside,-over,f('slant')*np.clip((62-lid)/20,0,1))@sw(over,g,lid*LID_GAIN)); put('LidLo_'+s,H@sw(-over,g,under*UNDER_GAIN))
        put('Brow_'+s,H@sw(U,o,br)); J,A,P=out['Brow_'+s]; out['Brow_'+s]=(J,A,P+H@(U*lift*.001)); put('Mouth_'+s,H); J,A,P=out['Mouth_'+s]; out['Mouth_'+s]=(J,A,P+H@(U*f('corner')*.001))
    T=R0@sw(-F,-L,b['tailYaw'])@sw(-F,U,-b['tailPitch'])@sw(U,L,b['tailRoll']); put('Tail',T); op=min(TAIL_SHUT+TAIL_STEP*(b['tailSpread']+.11*max(0,b['tailPitch'])*(1-b['fold'])),TAIL_MOST)
    for s,m in (('L',1),('R',-1)): put('TailS_'+s,T@sw(-F,L,m*op)@sw(U,L,m*2.4*b['tailCup']))
    return out
BIRD=None
def bird():
    global BIRD
    if BIRD is None: d=np.load('/tmp/b/bird2.npz'); BIRD={k:d[k] for k in d.files}
    return BIRD
def skin(fr):
    """The points and the corners' normals as the bones bend them, the game's way."""
    B=bird(); W=B['W']; v=B['v']; A=np.stack([fr[n][1] for n in G.NAMES]); T=np.stack([fr[n][2]-fr[n][1]@fr[n][0] for n in G.NAMES]); M=np.einsum('pb,bij->pij',W,A); o=np.einsum('pij,pj->pi',M,v)+W@T; n=np.einsum('fkij,fkj->fki',M[B['f']],B['nn']); return o,B['f'],B['uv'],n/np.maximum(np.linalg.norm(n,axis=2,keepdims=True),1e-9)
def plant(b,nose=LEAN,lift=0.,lean=0.,step=(0,0)):
    """Both feet flat on the ground z = 0 (EagleBody.Stand). Returns the body's turn and its middle's place."""
    body=turn(L,nose)@np.eye(3) if not lean else turn(F,lean)@turn(L,nose); at=V(0,0,STAND+lift)
    for i,(s,m) in enumerate((('L',1.),('R',-1.))):
        hip,knee,ank=(G.BONES[n+'_'+s][0] for n in ('Thigh','Shank','Foot')); a,c=knee-hip,ank-knee; l1,l2=np.hypot(a@F,a@U),np.hypot(c@F,c@U); r1,r2=np.degrees(np.arctan2(a@F,-a@U)),np.degrees(np.arctan2(c@F,-c@U)); h=at+body@hip; asd=(ank-hip)@L
        foot=V((h+body@(L*asd))[0],-AHEAD,SOLE+step[i]); to=body.T@(foot-h); ahead,below,beside=to@F,-(to@U),to@L-asd; down=np.hypot(below,beside); far=np.clip(np.hypot(ahead,down),abs(l1-l2)+.01,l1+l2-.002); line=np.degrees(np.arctan2(ahead,down)); kn=np.degrees(np.arccos((l1*l1+far*far-l2*l2)/(2*l1*far))); an=np.degrees(np.arccos((l2*l2+far*far-l1*l1)/(2*l2*far)))
        t=line+kn-r1; b['thigh'+s]=t; b['shank'+s]=line-an-r2-t; b['aside'+s]=np.degrees(np.arctan2(beside,max(.05,below)))
    b['flat']=np.eye(3); return body,at
