# The fourth film: the bishop (white) against the king (black). Times, poses and camera; the way they are joined up is motion.py's.
#  0.0 the stare, three thrusts   2.1 the king's blow on the lifted blade   2.8 thrown back
#  3.7 King Walk (Q): he grows, and three steps send three crowns of light over the board   5.6 the bishop at the edge
#  6.4 his Diagonal Slide (E), square to square: through once   7.8 and once more under the sweep   8.4 his back to him   9.0 the X opens
import motion as M
from motion import *
__all__=['FPS','END','SEAM','film','FR','KEYS','camera','shown','WHITE']
M.END=END=10.95
M.STOPS=[(1.04,.6),(1.32,.55),(1.58,.55),(2.10,.8),(2.80,.5),(4.24,.5),(4.72,.5),(5.20,.55),(7.07,.7),(8.03,.75),(9.02,.85)]; M.SLOW=[(2.18,2.58,.75),(6.06,6.38,.6),(8.44,8.98,.6)]
WHITE=[(9.025,.24)]
film=[0.]; t=0.; n=0
while t<END:
    t+=rate(t)*h; n+=1
    if n%int(2400/FPS)==0: film.append(t)
FR=len(film); M.film=film; M.FR=FR
Y=lambda *k:[[a,b,e,0] for a,b,e in ((0,0,'lin'),)+k]
GB=dict(hy=-8,hp=0,by=-6,bp=16,oy=150,op=28)                          # the bishop on guard: the point always at him
GK=dict(hy=-6,hp=-22,by=8,bp=-34,oy=150,op=-10)                       # the king: the blade's point on the board, unhurried
B=A(x=-1.8,**GB); K=A(x=1.85,face=180,big=1,**GK)
# -- 1 three thrusts, turned aside one by one
B(.42,sq=.98,bp=20); B(.78,'io',sq=.82,x=-2.05,lean=-9,hy=42,hp=0,by=12,bp=4); B(1.04,'in',x=-.74,lean=28,hy=-2,hp=8,by=0,bp=4,sq=1.02,op=45); B(1.17,'out',x=-1.02,lean=6,hy=22)
B(1.32,'in',x=-.64,hy=6,hp=20,by=4,bp=14,lean=22); B(1.43,'io',x=-.88,hy=28,hp=-8,lean=4); B(1.58,'in',x=-.42,hp=-10,hy=-4,bp=-4,by=0,lean=28,sq=.94)
K(.50,x=1.70); K(.84,'io',hp=6,bp=40,by=46,hy=10,sq=.97); K(1.04,'snap',hy=26,hp=10,by=50,bp=70,lean=-6,x=1.22); K(1.18,'io',by=20,hy=10); K(1.31,'snap',hy=-14,hp=16,by=-30,bp=82,lean=-8,x=1.32); K(1.42,'io',by=0,hy=5); K(1.57,'snap',hy=20,hp=-8,by=38,bp=60,lean=-11,x=1.48)
# -- 2 the blow from above, blade on blade, thrown back
K(1.88,'io',hp=86,bp=156,by=0,hy=0,lean=-18,sq=1.06,x=1.30); K(2.10,'in',hp=16,bp=24,lean=30,x=.60,sq=.98); K(2.24,lean=32); K(2.60,'io',lean=40,x=.48,hp=10,bp=18); K(2.68,'io',lean=24,hy=30,by=70); K(2.80,'in',lean=18,hp=4,hy=-10,by=-55,bp=14,x=.36); K(2.96,'out',by=-80,lean=8)
B(1.82,'out',x=-.60,lean=2,hp=0,hy=10); B(2.02,'io',hp=50,hy=10,by=74,bp=8,sq=.90,op=50,oy=60); B(2.10,'lin',sq=.86); B(2.22,'out',sq=.68,lean=-14,x=-.64); B(2.60,'io',sq=.62,lean=-18,x=-.70); B(2.80,'lin',sq=.70,hp=30); B(3.30,x=(-3.25,'out'),lean=(-14,'out'),sq=.86,hp=20,by=30,bp=40,oy=150,op=20); B(3.56,'io',sq=.98,lean=4,**GB)
# -- 3 King Walk: the sword to the sky, then three steps
K(3.16,'io',x=.95,lean=0,**GK); K(3.36,'io',sq=.88,x=1.35,hp=-14,bp=20); K(3.66,'back',hp=86,bp=90,by=0,hy=0,sq=1.10,op=62,oy=70,lean=-7,big=1.28,x=1.45); K(3.92,sq=1.04)
K(4.08,'io',hp=16,bp=70,hy=18,by=18,op=-10,oy=150,sq=1.02,lean=2,x=1.30)
for s,x in((4.24,.95),(4.72,.45),(5.20,0.)):
    K(s,'in',x=x,sq=1.0,lean=10,roll=0); K(s+.05,'out',sq=.86,lean=13); K(s+.24,'io',sq=1.05,lean=0,roll=(7 if x!=.45 else -7),bp=78)
K(5.70,'io',roll=0,sq=1.0,lean=0,x=0.); K(6.10,'io',**{k:v for k,v in GK.items() if k in('oy','op')},hp=6,bp=30,by=20,hy=6)
B(4.06,lean=6); B(4.42,'io',sq=.74,lean=12); B(4.56,'out',sq=1.08,tuck=.8,lean=0); B(4.84,'in',x=(-2.95,'io'),tuck=0,sq=.92,lean=10)
B(4.98,'io',hp=34,hy=6,by=64,bp=30,sq=.84,lean=10,oy=40,op=30); B(5.07,'lin',lean=2); B(5.36,x=(-4.35,'out'),lean=(-16,'out'),sq=.90); B(5.50,'io',lean=6,sq=.86)
B(5.62,'lin',lean=-8,tuck=.3); B(6.02,x=(-6.95,'lin'),tuck=(0,'in'),flip=(-360,'io'),hp=20,bp=40,by=20,op=60,oy=90,lean=8); B(6.08,'out',sq=.66,lean=20)
# -- 4 the diagonals: (x, z) square to square; through him behind, then before him
B(6.38,'io',sq=.72,lean=26,hy=62,hp=-16,by=128,bp=2,oy=30,op=10,face=45)
LEGS=[(6.42,-6.95,0),(6.62,-5,2),(6.80,-3,0),(6.98,-1,2),(7.16,1,0),(7.34,3,2)]; BACK=[(7.80,3.25,2.15),(7.98,1,0),(8.16,-1,-1.7),(8.38,-3.0,0)]
for i,(s,x,z) in enumerate(LEGS): B(s,'lin',x=x,z=z)
for s,f in((6.58,45),(6.66,-45),(6.76,-45),(6.84,45),(6.94,45),(7.02,-45),(7.12,-45),(7.20,45)): B(s,'lin',face=f)
B(6.50,'io',sq=.86,lean=30); B(6.98,lean=30,by=120); B(7.09,'in',hy=-16,hp=2,by=-60,bp=2); B(7.24,'out',by=-90,hy=-30); B(7.34,lean=24); B(7.56,'out',x=3.25,z=2.15,lean=-10,sq=.78); B(7.36,'lin',face=45); B(7.66,'io',face=225)
B(7.78,'io',sq=.70,lean=26,hy=-50,by=-122,bp=0,hp=-12)
for s,x,z in BACK: B(s,'lin',x=x,z=z)
for s,f in((8.10,225),(8.24,135)): B(s,'lin',face=f)
B(7.88,'io',sq=.80,lean=32); B(7.96,by=-120); B(8.05,'in',hy=30,hp=0,by=64,bp=0); B(8.20,'out',hy=52,by=92); B(8.38,lean=26); B(8.66,'out',x=-3.35,lean=12,sq=.80,face=180,hp=-6,bp=-8)
K(6.62,'io',hp=54,bp=128,by=40,hy=30,lean=-6,sq=.97); K(6.90,'io',hp=60,by=70); K(7.06,'in',hp=0,by=-40,hy=-20,bp=6,lean=20); K(7.10,'lin',roll=-3); K(7.24,'out',roll=12,lean=-10,x=.10,by=-70,sq=.95); K(7.30,big=1.28)
K(7.62,'io',face=360,roll=0,lean=6,sq=.86,hy=64,by=150,bp=4,hp=-2); K(7.84,by=154); K(8.04,'in',hy=-30,by=-88,bp=0,sq=1.0,lean=16,x=.05); K(8.18,'out',by=-125,lean=10); K(8.24,'lin',roll=0); K(8.52,'io',lean=4,roll=4,by=-118,bp=-10); K(8.98,'io',lean=-3,roll=-3,sq=.97)
# -- 5 a breath; then it opens
K(9.03,'lin',lean=8,sq=1.10,op=70); K(9.40,big=1.08,hp=(80,'out'),bp=(120,'out'),op=(84,'out'),tuck=(.6,'out'),by=(0,'out'),x=(3.3,'lin'),lean=(110,'out'),sq=1.0); K(10.30,x=(9.2,'lin'),lean=(330,'lin'),roll=30)
B(9.00,lean=10,sq=.80); B(9.12,'out',lean=16,sq=.76); B(9.42,'io',sq=.90,lean=2,hy=20,hp=36,by=20,bp=92); B(9.62,'in',hy=48,hp=-22,by=84,bp=-34,sq=1.0,lean=6)
B(9.98,'io',face=360,hy=0,hp=40,by=0,bp=90,lean=-6,sq=1.03,op=-10); B(10.24,lean=-6); B(10.68,'io',sq=1.0,lean=0,**GB)
B.k['y']=Y((4.46,0,'lin'),(4.66,.80,'up'),(4.86,0,'down'),(5.58,0,'lin'),(5.78,.70,'up'),(6.03,0,'down'))
K.k['y']=Y(*[q for s in(4.24,4.72,5.20) for q in((s-.22,0,'lin'),(s-.10,.20,'up'),(s,0,'down'))],(9.03,0,'lin'),(9.48,1.55,'up'),(10.30,-1.6,'down'),(10.9,-7.,'lin'))
def clean(s):                                           # keys in time order, one at a time
    for n,k in s.k.items():
        k.sort(key=lambda a:a[0]); s.k[n]=[a for i,a in enumerate(k) if i+1==len(k) or k[i+1][0]-a[0]>1e-4]
    return s
KEYS={'B':clean(B).bake(),'K':clean(K).bake()}
WAY=[(-.01,(-1.1,.45,-4.2),(0,.95,0),45,-3),(.95,(-.4,.60,-3.8),(.15,1.0,0),46,0),(1.60,(.5,.75,-3.8),(.3,1.0,0),46,3),(2.10,(.2,.55,-4.0),(0,1.05,0),48,-3),(2.60,(-.3,.45,-3.6),(-.05,1.0,0),46,-1),(3.00,(-1.6,.50,-4.6),(-1.0,.95,0),53,2),
 (3.66,(-1.2,.45,-5.5),(-.9,1.35,0),56,0),(4.24,(-1.4,.50,-5.4),(-1.0,1.1,0),55,-2),(4.72,(-1.8,.55,-5.3),(-1.3,1.05,0),55,2),(5.20,(-2.6,.55,-5.5),(-2.1,1.0,0),56,-1),(5.75,(-4.2,.60,-6.2),(-3.6,1.05,0),57,1),(6.10,(-5.2,.70,-6.0),(-4.0,.80,0),56,2),(6.42,(-4.9,.85,-5.9),(-3.6,.75,.4),56,0),
 (6.80,(-2.6,.85,-5.6),(-1.7,.85,.6),56,-3),(7.07,(-.6,.75,-5.4),(.1,.95,.4),54,-3),(7.40,(1.0,.65,-5.4),(1.5,.95,.4),54,1),(7.80,(1.6,.60,-5.5),(1.5,.95,.3),53,2),(8.05,(.4,.60,-5.6),(.2,.95,0),54,3),(8.40,(-1.6,.60,-5.5),(-1.5,.95,0),54,0),(8.95,(-2.2,.55,-5.0),(-1.6,1.0,0),52,-2),
 (9.20,(-2.3,.55,-5.0),(-1.4,1.1,0),55,-1),(9.80,(-2.7,.60,-4.1),(-2.3,1.05,0),52,1),(10.95,(-2.9,.60,-3.1),(-2.75,1.0,0),47,3)]
M.WAY=WAY; M.PT,M.PV=M.path()
M.SHAKE=[(shown(s),a) for s,a in((1.04,.015),(1.58,.02),(2.10,.06),(2.80,.03),(4.24,.06),(4.72,.06),(5.20,.08),(7.07,.05),(8.03,.06),(9.02,.10))]
