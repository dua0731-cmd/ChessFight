# The wardrobe's fork, 12-27: scene of the proposal "two meetings" (scratch, outside the repository).
import math, json, sys
import rw
from rw import Y, LANE
from ldu import Scene, measure
TRAY=(0,41.2,4.4); CUSH=(0,61.4,3.0)
PW=[(-5.60,37.70)]                      # west in
PE=[(7.3,35.2),(5.75,37.85)]            # east in
OE=[(-x,82.4-z) for x,z in PW]          # east out  (point symmetric about the tray)
OW=[(-x,82.4-z) for x,z in PE]          # west out
CW=[(-4.55,63.95),(-6.6,65.7)]           # cushion -> crown chest
CE=[(5.03,62.7)]                        # cushion -> trunk porch
ALL=PW+PE+OE+OW+CW+CE
def hatbox(s,x,z):
    s.cyl(x,z,.8,Y-.22,Y,'cream',n='hat box lid'); s.cyl(x,z,.72,Y-1.02,Y-.22,'tan',n='hat box'); s.cyl(x,z,.25,0,Y-1.02,'stone',n='stand')
def disc(s,c,col,rim,h=.6,foot=1.2):
    x,z,r=c
    s.cyl(x,z,r,Y-h,Y-.02,rim); s.cyl(x,z,r-.35,Y-.02,Y,col); s.cyl(x,z,foot,0,Y-h,'gold')
def atom(s,x,z,yaw,puff=True):
    """a perfume bottle with its bulb, spraying along yaw (deg from +z to +x)"""
    r=math.radians(yaw); dx,dz=math.sin(r),math.cos(r)
    s.cyl(x,z,.55,Y,Y+.9,'violet',.85); s.cyl(x,z,.2,Y+.9,Y+1.25,'gold')
    s.ramp((x,Y+1.25,z),(x+dx*.7,Y+1.25,z+dz*.7),.16,.16,'gold')
    s._node('sphere',[.8,0,0],[0,.6,0],[0,0,.8],[x-dx*1.15,Y+.34,z-dz*1.15],'red',1,False,'bulb')
    s.ramp((x-dx*.8,Y+.5,z-dz*.8),(x,Y+1.1,z),.1,.1,'gold')
    if puff:
        for i in range(9):
            d=1.1+i*.62; w=.35+.17*i
            s._node('sphere',[w*2,0,0],[0,w*1.5,0],[0,0,w*2],[x+dx*d,Y+1.1-.03*i,z+dz*d],[.86,.72,.95],.34,False,'mist')
def pw(s,x,z,c,y=Y,tilt=0):
    col=[.97,.96,.92] if c=='w' else [.16,.15,.18]
    if tilt:
        r=math.radians(tilt); dx,dz=math.sin(r),math.cos(r)
        s.ramp((x-dx*.5,y+.42,z-dz*.5),(x+dx*.3,y+.42,z+dz*.3),.3,.3,col); s._node('sphere',[.4,0,0],[0,.4,0],[0,0,.4],[x+dx*.45,y+.35,z+dz*.45],col,1,False,'p'); return
    s.cyl(x,z,.27,y,y+.16,col); s.cyl(x,z,.15,y+.16,y+.72,col); s.cyl(x,z,.2,y+.66,y+.72,col)
    s._node('sphere',[.38,0,0],[0,.38,0],[0,0,.38],[x,y+.86,z],col,1,False,'p')
def rolls(s):
    for a,b in (((-7.5,57.9),CUSH),((7.5,56.4),CUSH)):
        dx,dz=b[0]-a[0],b[1]-a[1]; L=math.hypot(dx,dz); u=(dx/L,dz/L); e=L-CUSH[2]-.05
        s.wall(a,(a[0]+u[0]*e,a[1]+u[1]*e),Y-1.25,Y+.25,1.5,'gold',n='scepter')
def way(lane):
    p,b=rw_way(lane); m=-LANE if lane=='w' else LANE; q=[];done=0
    for pt in p:
        x,y,z=pt
        if abs(x-m)<.01 and pt[2] in rw.PADS[lane]:
            if not done:
                done=1; I,O=(PW,OW) if lane=='w' else (PE,OE)
                q+=[(a,Y,c) for a,c in I]+[(0,Y,41.2)]+[(a,Y,c) for a,c in (OW if lane=='w' else OE)]
            continue
        if y==Y+.25 and z>60:
            q+=[(0,Y,CUSH[1])]+[(a,Y,c) for a,c in (CW if lane=='w' else CE)]; continue
        q.append(pt)
    # beats index: find again
    nb=[]
    for i,l in b: nb.append((min(range(len(q)),key=lambda k:math.dist(q[k],p[i])),l))
    return q,nb
rw_way=rw.way
def meet(lane='w',people=True,key=None):
    sv=(rw.pads,rw.scepter,rw.way)
    rw.pads=lambda s,l:None; rw.scepter=lambda s,l,a,b:None; rw.way=way
    try: s=rw.build(key or 'rwm_'+lane,'','',lane,dict(rw.UPGRADE))
    finally: rw.pads,rw.scepter,rw.way=sv
    for x,z in ALL: hatbox(s,x,z)
    disc(s,TRAY,'white','gold'); s.cyl(0,41.2,.8,Y,Y+.3,'gold'); s.cyl(0,41.2,.5,Y+.3,Y+1.2,[.25,.5,.8])
    disc(s,CUSH,'red','gold',.8,.9)
    for sx in(-1,1):
        for sz in(-1,1): s._node('sphere',[.5,0,0],[0,.5,0],[0,0,.5],[sx*2.2,Y-.35,CUSH[1]+sz*2.2],'gold',1,False,'tassel')
    rolls(s)
    atom(s,-2.3,43.2,-66,people); atom(s,2.3,43.2,75,False)
    if people: crowd(s)
    return s
def crowd(s):
    for x,z,c,*t in [(-2.6,39.6,'w'),(-2.0,39.9,'b'),(2.6,41.6,'b'),(3.3,42.3,'w',40),(1.5,38.4,'w'),(2.2,38.8,'b'),(-1.0,42.2,'b',-66),(-5.6,37.7,'b'),(-5.75,44.55,'w',-80),(5.75,37.85,'w'),(-1.2,61.2,'w'),(-.5,61.6,'b'),(1.7,61.9,'b'),(1.2,60.6,'w'),(-7.0,28,'b'),(8,29.6,'w'),(-6.6,75.4,'w'),(-6.6,65.7,'b')]:
        pw(s,x,z,c,tilt=t[0] if t else 0)
if __name__=='__main__':
    def d(a,b): return math.dist(a,b)
    print('gaps west in ',PW[0][1]-.8-35.5, d(PW[0],TRAY[:2])-.8-4.4)
    print('gaps east in ',PE[0][1]-.8-33, d(*PE)-1.6, d(PE[1],TRAY[:2])-.8-4.4, 'skip b1:',PE[1][1]-.8-33)
    print('cushion west ',d(CW[0],CUSH[:2])-.8-3,d(*CW)-1.6,67.9-.8-CW[1][1],'east',d(CE[0],CUSH[:2])-3.8,64.9-.8-CE[0][1])
    print('scepters over drop',math.hypot(7.5,3)-3,math.hypot(7.5,4.5)-3)
    out={}
    for l in 'we':
        s=meet(l,False); s.export(); n=rw.v2(l); n.export()
        for k,t in ((s.key,s),(n.key,n)):
            m=measure(k,goal=t.goal); out[k]=dict(way=round(t.length(),1),A=m['in_view'],u10=m['under10'],C=m['nextbeat']); print(k,out[k])
    json.dump(out,open('/tmp/work/out/rwm.json','w'))
