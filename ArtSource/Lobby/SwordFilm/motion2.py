# The second film: the rook (white) against the bishop (black). Times, poses and camera; the way they are joined up is motion.py's.
#  0.0 the stare, the bishop's second sword   0.8 the rook's leap onto the crossed blades   1.6 the bishop's flurry   2.8 back over the rook's sweep
#  3.7 his two swords thrown, crossing on the rook (F)   4.6 the rook's charged sweep, to the board's edge   6.2 the rook's E: the edge breaks off
#  7.4 up the falling pieces   8.3 the meeting in the air   8.9 the rook cuts through   9.5 the landing
import motion as M
from motion import *
__all__=['FPS','END','SEAM','film','FR','KEYS','camera','shown','WHITE']      # what kit.py takes from here
M.END=END=10.95
M.STOPS=[(1.27,.72),(1.90,.55),(2.14,.55),(2.56,.65),(4.06,.6),(5.12,.8),(6.18,.75),(8.28,.7),(8.90,.8)]; M.SLOW=[(3.84,4.14,.55),(6.80,7.22,.5),(8.12,8.62,.5),(8.88,9.12,.55)]
WHITE=[(6.19,.10),(8.905,.20)]
film=[0.]; t=0.; n=0
while t<END:
    t+=rate(t)*h; n+=1
    if n%int(2400/FPS)==0: film.append(t)
FR=len(film); M.film=film; M.FR=FR
Y=lambda *k:[[a,b,e,0] for a,b,e in ((0,0,'lin'),)+k]
GR=dict(hy=-15,hp=20,by=152,bp=46,oy=55,op=-15)                       # the rook: the heavy blade on his shoulder
GB=dict(hy=-35,hp=5,by=-10,bp=68,oy=25,op=-5,cy=8,cp=26)              # the bishop: one sword up, one out
X=dict(hy=-4,hp=34,by=62,bp=42,oy=4,op=34,cy=-62,cp=42)               # the two crossed before him
R=A(x=-1.75,**{k:v for k,v in GR.items()}); B=A(x=1.7,face=180,cy=40,cp=30,**{k:v for k,v in GB.items() if k[0]!='c'})
# -- 1 the stare, the leap, the crossed blades
R(.45,sq=.97); R(.82,'io',sq=.76,lean=18,x=-1.9,hp=5); R(1.04,'io',x=-1.15,lean=-20,sq=1.05,hp=74,bp=150,by=8,hy=6,oy=30,op=30,tuck=.5)
R(1.27,'in',x=-.74,hp=16,bp=36,by=0,lean=30,sq=1.02,tuck=0); R(1.50,'out',x=-.62,lean=22,hp=10,bp=30,sq=.96)
B(.30,oy=95,op=-20,cy=60,cp=20,sq=.98); B(.66,'io',oy=30,op=18,cy=6,cp=74); B(.95,'io',lean=6,sq=.94,**GB); B(1.10,sq=.92); B(1.25,'snap',sq=.90,lean=-8,x=1.02,**X); B(1.50,'out',x=1.18,sq=.80,lean=-12)
# -- 2 thrown open; right, left, the spin
B(1.64,'in',sq=1.05,lean=16,x=1.0,hy=-55,by=-85,bp=18,hp=10,oy=58,cy=88,cp=18,op=10); R(1.66,'in',x=-1.05,lean=-18,hp=44,bp=100,by=20,sq=.98)
B(1.74,'io',lean=-4); B(1.90,'in',hy=30,by=58,bp=6,hp=4,x=.62,lean=14,roll=-8); R(1.88,'snap',hy=24,hp=6,by=34,bp=80,lean=-5,x=-1.12)
B(2.00,'io',by=90,oy=70,cy=100); B(2.14,'in',oy=-20,cy=-52,cp=4,op=2,x=.42,lean=14,roll=8); R(2.02,'io',by=0,hy=0); R(2.13,'snap',hy=-28,hp=2,by=-34,bp=78,lean=-7,x=-1.32)
B(2.24,'io',sq=.84,face=205,hy=-60,by=-95,bp=2,hp=0,oy=70,cy=90,cp=2,roll=0,lean=4); B(2.56,'in',face=540+18,sq=1.0,x=.22,hy=-20,by=-30,oy=-5,cy=10,lean=10)
R(2.38,'io',hy=10,by=20,bp=70,sq=.90); R(2.54,'snap',hy=22,hp=0,by=48,bp=60,lean=-12,x=-1.45,sq=.88); R(2.64,'out',x=-1.6,lean=-14)
B(2.68,'out',face=540)
# -- 3 the rook's wide sweep, the bishop back over it, his two swords thrown to cross
R(2.80,'io',hy=62,by=150,bp=6,hp=0,sq=.82,lean=6,x=-1.5); R(3.02,'in',hy=-30,by=-85,bp=2,sq=.98,lean=14,x=-.75); R(3.20,'out',by=-120,lean=8)
B(2.80,'io',sq=.66,lean=16,hp=-20,op=-20,bp=20,cp=20,by=-30,cy=30); B(3.02,x=1.25,flip=-120,tuck=1,sq=1.08,lean=0,hp=20,op=20); B(3.42,x=(3.35,'lin'),flip=(-360,'io'),tuck=(.1,'in'))
B(3.50,'out',sq=.68,lean=18); B(3.62,'io',sq=.96,lean=-14,hy=-38,hp=58,by=-168,bp=34,oy=38,op=58,cy=168,cp=34); B(3.76,'in',hy=8,hp=2,by=4,bp=2,oy=-8,op=2,cy=-4,cp=2,lean=26,sq=1.02,x=3.15)
B(3.95,'out',lean=16); B(4.30,'io',lean=0,hy=-12,hp=12,oy=12,op=12,bp=40,cp=40); B(4.44,'snap',lean=-12,x=3.4,sq=.95); B(4.80,'io',lean=4,sq=.92,**GB)
B.k['y']=Y((2.84,0,'lin'),(3.12,1.5,'up'),(3.42,0,'down'))
R(3.50,'io',x=-.95,lean=0,hy=-20,hp=10,by=-60,bp=40,sq=.98); R(3.88,'io',hy=20,hp=8,by=74,bp=30,sq=.84,lean=10,oy=30,op=10); R(4.05,lean=12); R(4.09,'lin',lean=2); R(4.46,x=(-2.7,'out'),lean=(-16,'out'),sq=.88)
# -- 4 the rook through the smoke: the charged sweep, and the bishop sliding to the edge
R(4.70,'io',sq=.74,lean=24,hy=-70,hp=-10,by=-155,bp=-6,x=-2.75); R(5.02,'in',x=1.9,lean=26,sq=1.0); R(5.12,'lin',x=2.42,hy=5,by=0,bp=6,hp=5); R(5.24,'out',x=2.75,hy=45,by=95,bp=10,lean=12); R(5.02,by=-60)
B(5.02,'io',sq=.84,lean=8,**X); B(5.12,'lin',lean=-6); B(5.74,x=(7.02,'out'),lean=(10,'out'),sq=.80,roll=0); B(5.92,'io',lean=-26,sq=1.0,hp=62,op=62,bp=100,cp=100,hy=-60,oy=60); B(6.14,'io',lean=8,sq=.88,hp=10,op=10,bp=50,cp=45)
# -- 5 the leap and the blow on the edge
R(5.46,'io',x=3.15,lean=6,hy=-10,by=60,bp=60); R(5.66,'io',x=3.6,sq=.68,lean=20,hy=0,by=20,bp=100,hp=20); R(5.94,'io',x=(4.35,'lin'),sq=1.1,lean=-26,hp=88,bp=158,by=0,tuck=.9,op=60,oy=40)
R(6.18,'in',x=5.0,hp=-22,bp=-36,lean=42,sq=.88,tuck=0,op=30); R(6.30,'out',sq=.78,lean=44); R(6.72,'io',lean=36,sq=.86); R(6.95,'out',x=4.75,lean=-10,hp=50,bp=112,by=20,sq=1.0); R(7.35,'io',lean=10,sq=.92,hp=15,bp=80,by=30,x=4.8)
B(6.34,sq=.80,lean=14); B(6.62,'io',sq=.92,lean=-4,hp=30,op=30); B(6.86,'io',sq=.78,lean=10); B(7.10,'out',lean=-22,hp=70,op=70,bp=110,cp=110,sq=1.08,roll=12)
# -- 6 down with it, and up the falling pieces
B(7.40,'io',x=7.1,lean=20,sq=.64,roll=0,hp=-20,op=-20,bp=10,cp=10,by=-120,cy=120); B(7.54,'out',sq=1.12,lean=8,tuck=.7); B(7.70,'io',x=7.72,sq=.66,lean=22,tuck=0)
B(7.80,'out',sq=1.14,lean=-4,x=7.68); B(8.06,'io',tuck=1,hp=78,op=78,by=-20,cy=20,bp=140,cp=140); B(8.28,'in',x=6.98,tuck=.3,lean=22,sq=1.0,**X); B.k['flip']+=[[7.80,-360,'lin',0],[8.20,0,'io',0]]
R(7.66,'io',sq=.64,lean=22,x=4.95,hp=-10,by=20,bp=60); R(7.80,'out',sq=1.12,lean=0,x=5.05); R(8.08,'io',tuck=1,hp=86,bp=158,by=0,lean=-22); R(8.28,'in',x=5.66,hp=18,bp=44,lean=28,sq=1.02,tuck=.4)
R(8.52,'io',lean=20,hp=12,bp=38,x=5.76); B(8.52,'io',lean=10,x=7.02,sq=.92)
# -- 7 the rook over in the air and through; the bishop gone; the landing
R(8.66,'io',hp=80,bp=150,lean=-6,tuck=1,x=5.8); R(8.90,'in',hp=-14,bp=-44,lean=26,tuck=.4,x=6.05); R(8.60,flip=0); R(8.88,flip=(360,'io')); R(8.98,flip=360); R(9.40,flip=(0,'io'))
R(9.14,'io',lean=4,tuck=.9,hp=20,bp=40,oy=80,op=50); R(9.46,'in',x=(4.15,'lin'),tuck=0,lean=18,hp=-12,bp=-24,by=-40,sq=1.05); R(9.56,'out',sq=.62,lean=32); R(9.98,'io',sq=.96,lean=8); R(10.6,'io',sq=1.0,lean=-3,**GR)
B(8.74,'io',lean=-6,hp=50,op=50); B(8.90,'in',lean=-14,hp=20,op=20); B(9.12,'out',lean=-80,x=7.3,hp=80,op=75,bp=120,cp=110,hy=-50,oy=55,tuck=.6); B(9.9,'lin',lean=-250,x=7.9,roll=30)
B.k['y']+=Y((6.86,0,'lin'),(7.40,-1.43,'down'),(7.44,-1.45,'lin'),(7.60,-.42,'up'),(7.70,-.60,'down'),(7.78,-.70,'lin'),(8.26,2.62,'up'),(8.62,2.50,'io'),(8.90,2.35,'io'),(9.86,-6.0,'in'))[1:]
R.k['y']=Y((.86,0,'lin'),(1.06,.55,'up'),(1.27,0,'down'),(5.68,0,'lin'),(5.95,1.45,'up'),(6.18,0,'down'),(7.72,0,'lin'),(8.24,2.45,'up'),(8.62,2.40,'io'),(8.90,2.30,'io'),(9.04,2.42,'up'),(9.46,0,'down'))
def clean(s):                                           # keys in time order, one at a time
    for n,k in s.k.items():
        k.sort(key=lambda a:a[0]); s.k[n]=[a for i,a in enumerate(k) if i+1==len(k) or k[i+1][0]-a[0]>1e-4]
    return s
KEYS={'R':clean(R).bake(),'B':clean(B).bake()}
WAY=[(-.01,(1.2,.45,-3.5),(0,.85,0),44,3),(1.0,(.5,.50,-2.95),(0,.95,0),46,1),(1.9,(-.7,.75,-2.6),(-.2,.85,0),45,-3),(2.6,(-1.1,.80,-2.9),(-.55,.85,0),46,-2),(3.15,(.2,.50,-3.8),(1.1,1.1,0),54,0),(3.68,(1.3,.48,-3.6),(1.1,.90,0),54,2),
 (4.06,(.3,.58,-3.6),(.25,.90,0),56,2),(4.50,(-1.9,.48,-3.7),(-1.3,.80,0),54,-2),(4.78,(-1.1,.45,-3.6),(-.5,.80,0),54,-3),(5.12,(1.8,.45,-3.1),(2.85,.85,0),50,-4),(5.62,(4.5,.50,-3.8),(5.0,1.0,0),55,0),(5.94,(5.7,.55,-4.1),(5.5,1.35,0),57,1),(6.24,(7.0,.75,-3.8),(6.0,.75,0),50,2),(6.85,(8.3,1.20,-3.8),(6.3,.35,0),52,3),
 (7.40,(9.7,.45,-3.6),(6.6,-.30,0),56,2),(7.78,(9.9,.05,-3.7),(6.6,.35,0),60,0),(8.28,(8.4,1.6,-3.9),(6.35,2.9,0),54,-4),(8.62,(7.6,2.0,-3.4),(6.35,2.95,0),50,-5),(8.98,(7.0,1.8,-4.2),(6.3,2.45,0),60,-2),(9.22,(6.7,1.55,-4.2),(5.9,1.7,0),58,-1),(9.5,(6.3,1.2,-3.9),(5.1,.70,0),54,1),(10.95,(5.6,.75,-3.0),(4.7,.80,0),48,3)]
M.WAY=WAY; M.PT,M.PV=M.path()
M.SHAKE=[(shown(s),a) for s,a in((1.27,.03),(2.56,.02),(4.06,.03),(5.12,.05),(6.18,.08),(6.88,.05),(8.28,.06),(8.90,.09),(9.46,.05))]
