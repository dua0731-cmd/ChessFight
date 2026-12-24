"""The new eagle's sheet, 4096 x 2048: the body on the left half, the wing on the right one; the moving parts of the face in a band at the foot of the body's half."""
import numpy as np
W,H=4096,2048; BODY=2048; BAND=1792          # the skin's charts lie above the row BAND
PLACES=dict(eye=(4,1796,252,2044),lid=(262,1796,322,2044),ring=(330,1796,362,2044),mouth=(370,1796,490,2044),tongue=(498,1796,558,2044),lip=(566,1796,626,2044),ball=(634,1796,754,2044),hidden=(762,1796,790,2044))   # px: left, top, right, bottom
def at(name,t,side=.5):
    """The sheet's (u, v) in a place: t 0..1 down it, side 0..1 across."""
    x0,y0,x1,y1=PLACES[name]; t,side=np.broadcast_arrays(np.asarray(t,float),np.asarray(side,float)); return np.stack([(x0+2+(x1-x0-4)*np.clip(side,0,1))/W,1-(y0+2+(y1-y0-4)*np.clip(t,0,1))/H],-1)
WIDE=((0,0.),(45,.80),(80,1.))               # the eye's picture: degrees from the pupil's middle -> how far out
def eye_at(deg,turn,mirror):
    """Where a point of the eyeball lies on the eye's picture: turn 0 up, 90 to the bird's left (the left eye's; the right one's mirrored)."""
    r=np.interp(deg,*np.array(WIDE).T); a=np.radians(turn); return at('eye',.5-.5*r*np.cos(a),.5+.5*r*np.sin(a)*(-1 if mirror else 1))
