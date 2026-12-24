"""The generated body out of the art's upright stance into the game's rest: level, the head as it was, the legs straight down.
Frame A: the generated bird, 1.36 times the art's size (2.24 m tall), x its left, y back, z up, its box's middle at the origin."""
import sys; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import work, numpy as np
K_BODY,K_WING=1.36,1.20
THETA=36.                                    # how far the body turns under the head
PIVOT=np.array([0,-.30,.20])                 # the middle of the neck's ball
HIP=np.array([.355,-.09,-.36])
TAIL=np.array([0,.50,-.36]); TAIL_UP=6.
MOVE=np.array([0,-.16,-.13])                 # frame A -> the game's model (its origin the body's middle)
def st(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def rot(p,c,deg):
    """About the axis x through c; + lifts what lies behind."""
    r=np.radians(deg); d=p-c; o=np.empty_like(p); o[:,0]=p[:,0]; o[:,1]=d[:,1]*np.cos(r)-d[:,2]*np.sin(r); o[:,2]=d[:,1]*np.sin(r)+d[:,2]*np.cos(r); o[:,1:]+=np.broadcast_to(c,p.shape)[:,1:] if np.ndim(c)>1 else c[1:]; return o
def legs(p): return st(-.24,-.62,p[:,2])*st(.06,.22,np.abs(p[:,0]))*(1-st(.30,.52,p[:,1]))
def tail(p): return st(.44,.60,p[:,1]*.72-p[:,2]*.69-.02)
def apply(p,head,theta=THETA,full=False):
    """head: 1 for points of the head (they stay). Returns places in the game's model and each point's turn (degrees)."""
    a=rot(p,PIVOT,np.where(head>.5,0,0)); w=legs(p)*(head<.5); t=tail(p)*(head<.5)
    q=rot(p,HIP,-theta*w); q=np.where((t>0)[:,None],rot(p,TAIL,TAIL_UP*t),q); q=rot(q,PIVOT,np.where(head>.5,0,theta)); ang=np.where(head>.5,0,theta-theta*w+TAIL_UP*t); return q+MOVE,ang
def place(q): return rot(np.atleast_2d(q),PIVOT,THETA)[0]+MOVE
if __name__=='__main__':
    for n,p in (('hip',HIP),('tail',TAIL),('pivot',PIVOT)): print(n,place(p).round(3))
