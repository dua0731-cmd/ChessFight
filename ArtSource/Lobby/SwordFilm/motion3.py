# The third film: the knight (white) against the rook (black). Times, poses and camera; the way they are joined up is motion.py's.
#  0.0 the stare, the clash, the rook's chop into the board   2.2 the knight's cuts   3.0 over the rook's sweep and up: Nightmare (Q)
#  3.9 the first stamp   4.7 the second, on the rook's head, and over him   6.0 the rook's charged sweep, to the board's edge
#  7.6 the knight's E: a somersault over the rook's last blow   8.3 both hind legs, and the rook is gone
import motion as M
from motion import *
__all__=['FPS','END','SEAM','film','FR','KEYS','camera','shown','WHITE']
M.END=END=10.95
M.STOPS=[(1.25,.72),(1.90,.5),(2.20,.55),(2.60,.65),(3.92,.7),(4.66,.75),(6.02,.8),(7.56,.6),(8.34,.85)]; M.SLOW=[(3.26,3.66,.5),(7.46,7.86,.45),(8.40,8.74,.5)]
WHITE=[(8.345,.20)]
film=[0.]; t=0.; n=0
while t<END:
    t+=rate(t)*h; n+=1
    if n%int(2400/FPS)==0: film.append(t)
FR=len(film); M.film=film; M.FR=FR
Y=lambda *k:[[a,b,e,0] for a,b,e in ((0,0,'lin'),)+k]
GR=dict(hy=-15,hp=20,by=152,bp=46,oy=55,op=-15)                       # the rook: the heavy blade on his shoulder
N=A(x=-1.75); R=A(x=1.75,face=180,**GR)
# -- 1 the stare, the clash, the chop that misses
N(.45,sq=.97,bp=56); N(.80,'io',sq=.74,lean=20,x=-1.95,hy=55,hp=-20,by=112,bp=4); N(1.24,'in',x=-.66,hy=2,hp=22,by=-6,bp=44,lean=24,sq=1.02); N(1.46,'out',x=-1.08,lean=-12,bp=74,hp=30)
R(.40,sq=.98); R(.84,'io',hy=0,hp=74,by=4,bp=146,lean=-15,sq=.95,x=1.6,oy=60,op=20); R(1.25,'in',hp=16,bp=40,by=0,lean=24,sq=1.02,x=.72); R(1.44,'out',x=.64,lean=14)
R(1.66,'io',hp=86,bp=156,lean=-16,sq=1.04,x=.58); R(1.90,'in',hp=-18,bp=-38,lean=34,sq=.88,x=.22); R(2.04,lean=30)
N(1.68,'io',sq=.80,lean=-6,by=30,hy=20); N(1.92,'out',x=-1.80,lean=-20,sq=1.0)
# -- 2 a cut, a spin; the sweep
N(2.02,'io',hy=62,by=126,bp=16,hp=0,lean=6,sq=.92); N(2.20,'in',x=-.95,hy=-8,by=-28,bp=10,lean=20,sq=1.0); R(2.19,'snap',hy=20,hp=6,by=32,bp=80,lean=-6,x=.52,sq=.97)
N(2.34,'io',sq=.84,face=20,hy=-20,hp=-20,by=-25,bp=-4,lean=6); N(2.60,'in',face=374,sq=1.0,x=-.74,lean=12,hy=10,by=8,bp=4); N(2.72,'out',face=360,lean=4)
R(2.44,'io',hy=10,by=16,bp=70,sq=.92); R(2.59,'snap',hy=22,hp=0,by=44,bp=66,lean=-12,x=.80,sq=.90)
R(2.84,'io',hy=62,by=150,bp=4,hp=-4,sq=.82,lean=8,x=.72); R(3.06,'in',hy=-30,by=-85,bp=0,sq=.98,lean=14,x=.20); R(3.24,'out',by=-122,lean=8); R(3.60,'io',hy=10,hp=28,by=30,bp=74,lean=-12,sq=.94,x=.30); R(3.92,'lin',lean=-14)
# -- 3 Nightmare: up, one stamp before him, one on his head, over him
N(2.88,'io',sq=.62,lean=14,hp=-28,by=-20,bp=-16,op=-30,x=-.86); N(3.00,'out',sq=1.14,lean=0); N(3.40,x=(-1.95,'out'),flip=(0,'io'),tuck=1,hp=(80,'io'),bp=(112,'io'),by=(0,'io'),op=(50,'io'),lean=-6,sq=1.0); N(3.62,'io',x=-1.75,lean=6)
N(3.92,'in',x=-.72,tuck=-.1,lean=10,sq=1.12,hp=40,bp=84); N(3.98,'out',sq=.60,lean=16,hp=10,bp=50); N(4.08,'out',sq=1.12,lean=0,tuck=.3); N(4.36,'io',x=.05,tuck=1,hp=84,bp=116,sq=1.0,op=55,lean=6)
N(4.66,'in',x=.92,tuck=-.1,lean=8,sq=1.10,hp=30,bp=70); N(4.72,'out',sq=.72); N(4.82,'out',sq=1.12); N(5.02,'io',x=2.25,tuck=1,lean=10,face=430,hp=70,bp=100); N(5.36,'in',x=3.30,tuck=0,face=540,lean=12,hp=-5,bp=10,sq=1.06)
N(5.44,'out',sq=.68,lean=20); N(5.70,'io',sq=1.0,lean=-2,**G)
N.k['flip']=[[0,0,'lin',0],[3.00,0,'lin',0],[3.42,-360,'io',0]]
R(3.95,'lin',lean=-10); R(4.12,'out',x=.62,lean=-22,sq=1.04,hp=44); R(4.32,'in',x=.92,sq=.84,lean=-4); R(4.50,'io',sq=1.0,lean=-14,hp=30,bp=40,by=60); R(4.66,'lin',x=.95,sq=.98)
R(4.73,'out',sq=.48,lean=6,roll=0,op=-50,hp=-20,bp=6); R(4.90,'io',sq=1.12); R(5.02,'io',sq=.90,roll=9); R(5.20,'io',sq=1.02,roll=-7,face=270); R(5.40,'io',face=360,roll=0,sq=.96)
# -- 4 the charged sweep, to the edge
R(5.62,'io',sq=.74,lean=24,hy=-70,hp=-10,by=-155,bp=-6,x=.82,oy=30); R(5.92,'in',x=1.80,lean=26,sq=1.0); R(5.92,by=-60); R(6.02,'lin',x=2.34,hy=5,by=0,bp=6,hp=5); R(6.14,'out',x=2.62,hy=45,by=95,bp=10,lean=12)
N(5.92,'io',sq=.84,lean=8,hy=-4,hp=24,by=42,bp=52); N(6.02,'lin',lean=-6); N(6.70,x=(7.22,'out'),lean=(14,'out'),sq=.80); N(6.92,'io',lean=-24,sq=1.0,hp=62,op=62,bp=104); N(7.12,'io',lean=6,sq=.90,hp=10,op=10,bp=56,by=10)
R(6.40,'io',x=2.95,lean=6,hy=-10,by=60,bp=60); R(6.70,'io',sq=.72,x=3.25,lean=18,by=20,bp=100); R(7.20,x=(5.20,'io'),sq=1.04,lean=-16,hp=88,bp=156,by=0,hy=0); R(7.56,'in',x=6.30,hp=-20,bp=-38,lean=38,sq=.88); R(7.74,'out',lean=42,sq=.84); R(8.00,'io',lean=30)
# -- 5 the somersault over him, both hind legs
N(7.26,'io',sq=.60,lean=18,hp=-20,op=-30,x=7.18); N(7.38,'out',sq=1.14,lean=0); N(7.62,x=(6.45,'lin'),tuck=1,hp=60,bp=90,op=50,sq=1.0); N(8.02,'io',x=5.00,tuck=.1,hp=0,bp=20,op=0,sq=1.04)
N(8.08,'out',sq=.64,lean=26,hp=-24,op=-34); N(8.20,'io',sq=.70,lean=36,tuck=.8,x=5.06); N(8.34,'in',lean=66,tuck=-2.0,sq=1.14,x=5.28,hp=-10,bp=10); N(8.56,'out',lean=54,tuck=-1.6,x=5.18); N(8.80,'in',lean=14,tuck=0,sq=.94,x=4.95); N(8.88,'out',sq=.70)
N.k['flip']+=[[7.36,-360,'lin',0],[7.96,0,'io',0]]
R(8.20,'io',lean=12,sq=.98,hp=16,bp=60,by=20); R(8.33,'lin',lean=8); R(8.38,'lin',x=6.55,lean=26,sq=1.10,op=70); R(8.90,x=(8.70,'lin'),lean=(110,'out'),hp=80,bp=120,op=80,tuck=.6,sq=1.0); R(9.90,'lin',x=10.0,lean=330,roll=30)
# -- 6 round, a flourish, the salute
N(9.16,'io',sq=1.0,lean=0,face=560,hy=40,hp=10,by=60,bp=40); N(9.44,'io',face=720,hy=20,hp=30,by=0,bp=30); N(9.74,'back',lean=-15,hp=84,bp=96,sq=1.07,op=40,oy=110); N(10.05,'io',lean=-10,sq=1.03); N(10.60,'io',lean=0,sq=1.0,**G)
N.k['y']=Y((2.94,0,'lin'),(3.44,1.90,'up'),(3.62,1.82,'io'),(3.92,0,'in'),(4.00,0,'lin'),(4.36,2.05,'up'),(4.66,1.42,'down'),(4.72,.72,'out'),(4.80,1.05,'lin'),(5.02,1.85,'up'),(5.36,0,'down'),(7.32,0,'lin'),(7.66,2.0,'up'),(8.02,0,'down'),(8.24,0,'lin'),(8.36,.34,'out'),(8.56,.44,'up'),(8.80,0,'down'))
R.k['y']=Y((3.92,0,'lin'),(4.12,.55,'up'),(4.32,0,'down'),(8.34,0,'lin'),(8.78,1.25,'up'),(9.90,-5.8,'down'))
def clean(s):                                           # keys in time order, one at a time
    for n,k in s.k.items():
        k.sort(key=lambda a:a[0]); s.k[n]=[a for i,a in enumerate(k) if i+1==len(k) or k[i+1][0]-a[0]>1e-4]
    return s
KEYS={'N':clean(N).bake(),'R':clean(R).bake()}
WAY=[(-.01,(1.0,.45,-3.7),(0,.95,0),45,3),(1.0,(.4,.50,-3.0),(0,1.0,0),46,0),(1.9,(-.9,.70,-3.0),(-.35,.90,0),47,-3),(2.6,(-.5,.80,-2.95),(0,.95,0),46,2),(3.10,(.1,.50,-4.7),(-.5,1.2,0),55,1),
 (3.48,(0,.62,-6.0),(-.6,1.7,0),58,2),(3.92,(.2,.62,-4.9),(0,1.1,0),55,-3),(4.36,(.5,.60,-5.5),(.5,1.6,0),57,0),(4.66,(1.2,.70,-4.7),(1.1,1.4,0),55,3),(5.05,(2.2,.60,-5.2),(1.9,1.4,0),56,0),(5.40,(2.6,.60,-4.0),(2.2,.90,0),52,-2),
 (5.75,(1.6,.45,-3.8),(1.9,.85,0),53,-3),(6.02,(2.6,.45,-3.4),(2.9,.90,0),51,-4),(6.60,(5.2,.50,-4.2),(5.0,1.0,0),56,0),(7.10,(6.6,.60,-4.2),(6.0,1.0,0),54,2),(7.48,(7.3,.55,-5.4),(6.4,1.5,0),57,3),(7.70,(7.1,.60,-5.6),(6.1,1.7,0),57,0),(8.05,(6.2,.70,-4.6),(5.6,1.1,0),55,-3),
 (8.34,(5.3,.55,-3.5),(5.7,.90,0),50,-5),(8.80,(5.0,.55,-4.1),(6.0,1.1,0),55,-1),(9.50,(4.9,.60,-3.6),(5.2,.95,0),50,1),(10.95,(4.6,.60,-3.0),(5.0,.95,0),47,3)]
M.WAY=WAY; M.PT,M.PV=M.path()
M.SHAKE=[(shown(s),a) for s,a in((1.25,.03),(1.90,.04),(2.60,.02),(3.92,.07),(4.66,.06),(6.02,.05),(7.56,.05),(8.34,.10))]
