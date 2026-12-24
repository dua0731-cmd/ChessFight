"""The new eagle posed from numbers as the game does it (EagleBody.Apply): every bone's turn about the model's own axes from the rest pose, a child's
on top of its parent's; the wings by kin.py. A point p of a bone at rest goes to P + A (p - J)."""
import sys; import where
import numpy as np, kin as KN, rig2 as G, low2
import pose as Q
from shapes import turn, lerp, smooth
sw=Q.swing; F,U,L=Q.FWD,Q.UP,Q.LEFT; V=G.V; unit=G.unit
# EagleBody's numbers for this model
STAND,AHEAD,SOLE,LEAN=.99,.14,.244,-36.                    # standing: the middle over the ground, the feet ahead of it, their joints over the ground, the body's lean
NECK=(.36,.34,.22,.43); LID_GAIN,UNDER_GAIN=1.15,1.2; EYE_GAIN=.72; EYE_MAX=(19.,13.)
RIDGE_IN,RIDGE_OUT,RIDGE_STEP,RIDGE_TILT=100.,95.,140.,.8     # how far aside of the ridge's middle its ends lie, how far along it (mm); how much of an end's own slope its bone takes
TAIL_SHUT,TAIL_STEP,TAIL_MOST=-42.,9.,8.
LEGS=dict(tucked=(-36.,-52.,-8.),reach=(52.,-22.,-26.),stand=(20.,-50.,22.),rest=(0.,0.,0.),hang=(22.,-50.,4.))
# The faces (EagleBody.Face.cs has the same rows). The ridges at rest slope like a cross brow; brow about 25 lays one level.
FACES=dict(calm={},keen=dict(lid=22,under=17,brow=-12,lift=-12,crest=12,slant=-6),
    happy=dict(lid=6,under=28,brow=22,lift=30,browIn=-8,browOut=-14,corner=18,jaw=15,crest=8,headPitch=-5,headRoll=-6,slant=6),
    angry=dict(lid=26,under=12,brow=-8,lift=-26,pad=.6,corner=-8,jaw=27,crest=28,headPitch=-9,slant=-16),
    surprised=dict(lid=-20,under=-9,brow=18,lift=50,browIn=-8,browOut=-14,jaw=24,crest=34,headPitch=-4),
    sleepy=dict(lid=45,under=8,brow=28,lift=-10,browOut=-16,eyePitch=10,headPitch=7,headRoll=9,slant=12),
    sorry=dict(lid=26,under=4,brow=36,lift=16,browIn=6,browOut=-24,corner=-18,crest=-6,eyePitch=-14,headPitch=7,headRoll=8,slant=30),
    dazed=dict(lid=20,under=12,brow=20,lift=6,browOut=-10,liftL=22,browL=-6,browInL=-10,browOutL=-10,corner=-6,jaw=11,crest=16,eyeYaw=15,eyePitch=-11,lidR=10),
    wink=dict(lidL=-4,lidR=58,underR=16,brow=16,browR=-4,liftL=26,liftR=-10,browInL=-8,browOutL=-12,corner=16,jaw=8,headRoll=-8))
# The displeased one (dy 12-24: "못마땅한 표정", "눈이 웃기다기보단 무서워. 좀 더 열리고 양쪽 눈썹의 모양이 다르게") in three strengths: its right ridge swollen and low on the eye, the left one, as swollen, climbing;
# both eyes open and on you, the beak's corners down, the head tipping over. The last is the face; the glare goes through all three.
GLARE=[dict(eyeYaw=-7,eyePitch=-2,headYaw=9,headPitch=5,headRoll=-4,pad=1,cornerR=-44,cornerL=-38,lidR=15,browR=22,liftR=-5,lidL=-4,browL=17,liftL=36,browInL=-8,browOutL=-12),
    dict(eyeYaw=-7,eyePitch=-2,headYaw=9,headPitch=5,headRoll=-8,pad=1,cornerR=-48,cornerL=-34,lidR=17,browR=24,liftR=-11,browOutR=-4,lidL=-10,browL=19,liftL=58,browInL=-16,browOutL=-22),
    dict(eyeYaw=-9,eyePitch=-2,headYaw=11,headPitch=5,headRoll=-13,pad=1,cornerR=-52,cornerL=-28,lidR=19,browR=29,liftR=-15,browOutR=-10,lidL=-16,browL=21,liftL=82,browInL=-26,browOutL=-38)]
FACES['displeased']=GLARE[-1]
# How the slow glare comes: which part goes from what it was to the first strength between which seconds; then the whole face on to the second and to the third; then one long blink: when, down, shut, up.
GLARE_COMES=dict(eye=(.0,.45),head=(.35,1.45),lid=(1.2,2.2),under=(1.2,2.2),slant=(1.2,2.2),corner=(1.8,2.8)); GLARE_REST=(1.3,2.4); GLARE_ON=((3.1,3.5),(4.1,4.55)); GLARE_BLINK=(5.5,.30,.22,.50)
def glare(t):
    """The face so many seconds into the slow glare, and how far the blink has shut it (0..1)."""
    go=lambda a,b: float(smooth(a,b,t)); keys=set(k for g in GLARE for k in g); o={}
    for k in keys:
        x=go(*next((w for n,w in GLARE_COMES.items() if k.startswith(n)),GLARE_REST))*GLARE[0].get(k,0)
        for (a,b),p,q in zip(GLARE_ON,GLARE,GLARE[1:]): x+=go(a,b)*(q.get(k,0)-p.get(k,0))
        o[k]=x
    a,d,h,u=GLARE_BLINK; return o,go(a,a+d)*(1-go(a+d+h,a+d+h+u))
def show(b,name,w=1.):
    for k,x in FACES[name].items(): b['f_'+k]+=x*w
def legs(b,name,x=None,other=None):
    a=LEGS[name] if x is None else tuple(lerp(p,q,x) for p,q in zip(LEGS[name],LEGS[other]))
    for k,v in zip(('thigh','shank','foot'),a): b[k+'L']=b[k+'R']=v
def rise(bend,roll): return min(.0055*max(0.,bend+LEAN)+.0050*abs(roll),.10)
def solve(b,body=None,at=None):
    """{bone: (J, A, P)}. body: the whole bird turned; at: its middle's place."""
    R0=np.eye(3) if body is None else body; O=np.zeros(3) if at is None else np.asarray(at,float); out={}
    PADS[:]=[b['f_pad']+b['f_pad'+k] for k in 'LR']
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
        # the ridge over the eye: three bones on it, its inner end, its middle, its outer end. brow tilts it as one (each only up or down: none moves aside, or the inner end would come out through the
        # forehead), browIn and browOut take an end further up or down, and each bone turns with the slope it lies on
        for n,side,own in (('BrowIn_',RIDGE_IN,'browIn'),('Brow_',0.,None),('BrowOut_',-RIDGE_OUT,'browOut')):
            x=0. if own is None else f(own)+f(own+s); tilt=br+np.sign(side)*np.degrees(np.arctan2(x,RIDGE_STEP))*RIDGE_TILT; put(n+s,H@sw(U,F,f('tip')+f('tip'+s))@sw(U,o,tilt)); J,A,P=out[n+s]; out[n+s]=(J,A,P+H@(U*(lift+x+side*np.sin(np.radians(br)))+F*(f('jut')+f('jut'+s)))*.001)
        put('Mouth_'+s,H); J,A,P=out['Mouth_'+s]; out['Mouth_'+s]=(J,A,P+H@(U*(f('corner')+f('corner'+s))*.001))
    T=R0@sw(-F,L,b['tailYaw'])@sw(-F,U,-b['tailPitch'])@sw(U,L,b['tailRoll']); put('Tail',T); op=min(TAIL_SHUT+TAIL_STEP*(b['tailSpread']+.11*max(0,b['tailPitch'])*(1-b['fold'])),TAIL_MOST)
    for s,m in (('L',1),('R',-1)): put('TailS_'+s,T@sw(-F,L,m*op)@sw(U,L,m*2.4*b['tailCup']))
    return out
BIRD=None; PADS=[0.,0.]
def bird():
    global BIRD
    if BIRD is None: d=np.load('/tmp/b/bird2.npz'); BIRD={k:d[k] for k in d.files}
    return BIRD
def skin(fr,pads=None):
    """The points and the corners' normals as the bones bend them, the game's way; pads: how far the ridges' pads are out, left and right (0..1; the last solve's face, unless given)."""
    B=bird(); W=B['W']; v,nn=B['v'],B['nn']
    for s,x in zip('LR',PADS if pads is None else pads):
        if x: v=v+x*B['pad'+s]; nn=nn+x*B['pad'+s+'n'][B['f']]
    if nn is not B['nn']: nn=nn/np.maximum(np.linalg.norm(nn,axis=2,keepdims=True),1e-9)
    A=np.stack([fr[n][1] for n in G.NAMES]); T=np.stack([fr[n][2]-fr[n][1]@fr[n][0] for n in G.NAMES]); M=np.einsum('pb,bij->pij',W,A); o=np.einsum('pij,pj->pi',M,v)+W@T; n=np.einsum('fkij,fkj->fki',M[B['f']],nn); return o,B['f'],B['uv'],n/np.maximum(np.linalg.norm(n,axis=2,keepdims=True),1e-9)
def plant(b,nose=LEAN,lift=0.,lean=0.,step=(0,0)):
    """Both feet flat on the ground z = 0 (EagleBody.Stand). Returns the body's turn and its middle's place."""
    body=turn(L,nose)@np.eye(3) if not lean else turn(F,lean)@turn(L,nose); at=V(0,0,STAND+lift)
    for i,(s,m) in enumerate((('L',1.),('R',-1.))):
        hip,knee,ank=(G.BONES[n+'_'+s][0] for n in ('Thigh','Shank','Foot')); a,c=knee-hip,ank-knee; l1,l2=np.hypot(a@F,a@U),np.hypot(c@F,c@U); r1,r2=np.degrees(np.arctan2(a@F,-a@U)),np.degrees(np.arctan2(c@F,-c@U)); h=at+body@hip; asd=(ank-hip)@L
        foot=V((h+body@(L*asd))[0],-AHEAD,SOLE+step[i]); to=body.T@(foot-h); ahead,below,beside=to@F,-(to@U),to@L-asd; down=np.hypot(below,beside); far=np.clip(np.hypot(ahead,down),abs(l1-l2)+.01,l1+l2-.002); line=np.degrees(np.arctan2(ahead,down)); kn=np.degrees(np.arccos((l1*l1+far*far-l2*l2)/(2*l1*far))); an=np.degrees(np.arccos((l2*l2+far*far-l1*l1)/(2*l2*far)))
        t=line+kn-r1; b['thigh'+s]=t; b['shank'+s]=line-an-r2-t; b['aside'+s]=np.degrees(np.arctan2(beside,max(.05,below)))
    b['flat']=np.eye(3); return body,at
