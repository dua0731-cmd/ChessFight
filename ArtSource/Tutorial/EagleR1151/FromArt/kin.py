"""The new wing's bones: the arm's three, straight one behind the other along the wing, and the eight moving lines of long feathers.
What a pose asks for (the numbers of EagleBody.Bird) -> every bone's place, turn and stretch. Left wing, the game's model: x out along
the wing, y back, z up; metres. The right one is its mirror image. EagleBody.Wing does the same."""
import sys; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151']
import work, numpy as np, gen3, wing as W0
import pose as Q
sw=Q.swing; F,U,L=Q.FWD,Q.UP,Q.LEFT
S=.0011125*1.20; X0,Y0,ZW=.40,-.585,.10
def at(x,y,z=0.0): return np.stack(np.broadcast_arrays(X0+(np.asarray(x,float)-85)*S,Y0+(np.asarray(y,float)-700)*S,ZW-np.asarray(z,float)*S),-1)
# the joints on the wing's page, one line
SHOULDER,ELBOW,WRIST=at(200,768),at(610,748),at(985,730); HANDEND=at(1290,715)
FEATHERS=9; CLOSED=W0.CLOSED; ANG=np.array([a for _,a in CLOSED])
SEEN=np.array(gen3.SEEN,float); SEEN[0]=780.
PIVOT=[np.array([1168.,703.])]+[gen3.B.Frame(CLOSED[i][0],CLOSED[i][1]).page(np.array(-SEEN[i]-(62. if i>=7 else 95.)),np.array(0.)) for i in range(1,9)]
def st(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def share(X): f,h=st(470,740,X),st(780,1230,X); return 1-f,f-h,h
NUM=dict(squash=.40,squash_beat=.16,bend=.30,firm=.25,fold_ang=(-1.5,-1.3,-.5,1.5,5.,10.,17.,25.,33.),lift=(-3.,-2.,-1.,0.,1.,2.,3.,4.,5.),slide=(40.,54.,68.,82.,95.,95.,85.,60.,35.),drop=12.,length=.86,spread=(.10,1.15),late=.10,even=.30,shingle=.5)
EDGE=[SEEN_ for SEEN_ in (62.,95.,95.,95.,95.,95.,95.,62.,62.)]      # (how far a long feather's joint lies under the coverts' edge, points)
REACH=60.
def frames(b,s='L',N=NUM):
    """{bone: (J, A, P)}: a point p of the bone at rest goes to P + A (p - J)."""
    g=lambda k:b[k]+b[k+s]; shut=float(np.clip(b['fold']+b['fold'+s],0,1)); r=b['raise'+s]; Sh=g('sweep'); el=g('elbow'); hs=g('handSweep'); tw=g('twist')
    # the wing drawn in: how far the hand comes back against the arm shortens the wing more than it bends it (the arm and its coverts are one board)
    flex=np.clip((abs(el)+max(hs,0))/92.,0,1)*(1-shut); k=1-N['squash']*st(0,1,shut)-N['squash_beat']*flex; back=(el+hs)*N['bend']*(1-shut)+shut*2.
    sweep=Sh*(1-shut)+shut*Sh; o=L
    turn=lambda r_,s_,t_: sw(o,U,r_)@sw(o,-F,s_)@sw(F,-U,t_); St=np.diag([k,1,1]); out={}
    qh=turn(r,sweep,tw); Jh,Je,Jw=SHOULDER,ELBOW,WRIST; Ph=Jh.copy(); out['Humerus']=(Jh,qh@St,Ph)
    qf=qh@turn(b['elbowRaise'],back*N['firm'],0); Pe=Ph+qh@St@(Je-Jh); out['Forearm']=(Je,qf@St,Pe)
    q3=qf@turn(b['handRaise'+s],back*(1-N['firm']),b['handTwist']); Pw=Pe+qf@St@(Jw-Je); out['Hand']=(Jw,q3@St,Pw)
    t=st(0,1,shut)
    bones=(out['Humerus'],out['Forearm'],out['Hand'])
    def sheet(x,y): p=at(x,y); return sum(wk*(c[2]+c[1]@(p-c[0])) for wk,c in zip(share(x),bones))      # (where the arm's own board carries a point of the page)
    # how the board lies where each feather comes out from under it: along the arm, its upper side; a little evened out from feather to feather
    AX,UP=[],[]
    for i in range(FEATHERS):
        X,Y=PIVOT[i]+G_dir(ANG[i])[:2]*EDGE[i]; ax=sheet(X+REACH,Y)-sheet(X-REACH,Y); ay=sheet(X,Y+REACH)-sheet(X,Y-REACH); ax/=np.linalg.norm(ax); up=np.cross(ax,ay); AX.append(ax); UP.append(up/np.linalg.norm(up))
    even=lambda v,i:v[max(i-1,0)]*N['even']+v[i]*(1-2*N['even'])+v[min(i+1,FEATHERS-1)]*N['even']
    F1=[]
    for i in range(FEATHERS):
        a0=ANG[i]; d0=G_dir(a0); far=i/(FEATHERS-1); up=even(UP,i); up/=np.linalg.norm(up); ax=even(AX,i); ax-=up*(ax@up); ax/=np.linalg.norm(ax); qa=np.stack([ax,np.cross(up,ax),up],1)
        # the feather on it: closed like a fan as the wing shuts, spread a little by the air; what the air bends turns it about the coverts' edge
        a=a0+(N['fold_ang'][i]-a0)*t-b['spread']*(N['spread'][1]*(1-far)+N['spread'][0]*far)*.9+flex*(a0*(-.22)); fx=b['flex'+s][i] if isinstance(b['flex'+s],dict) else 0.
        q1=qa@sw(o,-F,a-a0)@sw(d0,U,fx*(N['late'] if i else 0.)+N['lift'][i]*t); X=sheet(*(PIVOT[i]+d0[:2]*EDGE[i])); mid=X+q1@d0*(SEEN[i]*.42*S)+q1@sw(d0,U,fx)@d0*(SEEN[i]*.10*S); F1.append((q1,X,mid,fx,up,d0))
    for i in range(FEATHERS):
        q1,X,_,fx,up,d0=F1[i]; J=at(*PIVOT[i]); d=q1@d0; e=q1@np.cross(U,d0); c=F1[min(i+1,FEATHERS-1)][2]-F1[max(i-1,0)][2]
        # rolled about its own length so that it lies on its neighbours like a shingle, whatever the hand does
        ro=np.degrees(np.arctan2(c@(q1@U),c@e)); q1=sw_about(d,float(np.clip(ro,-28,28))*N['shingle']*(1-t))@q1
        ln=1-(1-N['length'])*t; St_=np.eye(3)+(ln-1)*np.outer(d0,d0); A=q1@St_; P=X-up*(N['drop']*S*t)-q1@d0*((EDGE[i]*ln+N['slide'][i]*t)*S); out[f'F{i+1}']=(J,A,P)
        T=J+d0*(SEEN[i]*.42)*S; q2=q1@sw(d0,U,fx); out[f'F{i+1}t']=(T,q2@St_,P+A@(T-J))
    return out
def sw_about(axis,deg):
    a=np.radians(deg); x,y,z=axis/np.linalg.norm(axis); K_=np.array([[0,-z,y],[z,0,-x],[-y,x,0]]); return np.eye(3)+np.sin(a)*K_+(1-np.cos(a))*(K_@K_)
def G_dir(deg): a=np.radians(deg); return np.array([np.cos(a),np.sin(a),0.])
MIR=np.array([-1.,1,1])
def bend(parts,fr,v,nn,f,part,page):
    """The wing's points and corners' normals in a pose. part: each point's part (0..8 the feathers, 9 the arm's sheet); page: its place on the page at rest."""
    o=np.zeros_like(v); M=np.zeros((len(v),3,3))
    def add(name,w,m):
        J,A,P=fr[name]; o[m]+=w[:,None]*((v[m]-J)@A.T+P); M[m]+=w[:,None,None]*A
    m=part==9; w=share(page[m,0])
    for n,wk in zip(('Humerus','Forearm','Hand'),w): add(n,wk,m)
    for i in range(FEATHERS):
        m=part==i; d=G_dir(ANG[i]); a=((v[m]-(at(*PIVOT[i])))@d)/S/SEEN[i]; t=st(.18,.72,a); add(f'F{i+1}',1-t,m); add(f'F{i+1}t',t,m)
    n=np.einsum('mkij,mkj->mki',M[f],nn); return o,n/np.maximum(np.linalg.norm(n,axis=2,keepdims=True),1e-9)
def load(path='/tmp/new/wing_made.npz'):
    z=np.load(path); q=z['v']; v=at(q[:,0],q[:,1],q[:,2]); n=z['nn']*np.array([1,1,-1.]); return v,z['f'][:,::-1],z['uv'][:,::-1],n[:,::-1],z['part'],q[:,:2],z['C'].astype(np.float32)      # (the page is seen from below: turned over)
def named(name):
    b=Q.Bird()
    if name!='rest': Q.glide(b)
    if name.startswith('beat'): Q.beat(b,float(name[4:]),1.0)
    if name.startswith('fold'):
        x=float(name[4:]); p,r=float(Q.smooth(0,.85,x)),float(Q.smooth(.35,1,x))
        for s in 'LR': b['raise'+s]=b['raise'+s]*(1-r)+FOLD['raise']*r; b['handRaise'+s]*=(1-p)
        for k in ('sweep','elbow','handSweep','twist','elbowRaise','handTwist'): b[k]=b[k]*(1-p)+FOLD.get(k,0)*p
        b['fold']=x
    for s in 'LR': b['flex'+s]={i:-b['load']*(25-20*i/8) for i in range(9)}
    return b
FOLD=dict(sweep=84,raise_=-70); FOLD['raise']=-74
