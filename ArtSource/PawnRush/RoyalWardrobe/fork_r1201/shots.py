import rwm,rw,json,subprocess
def go(s,free=(),shots=(),drop=('wall','lintel','balcony','step','north','gate','crown chain')):
    k=s.key
    if free: s.nodes=[n for n in s.nodes if not any(d in n['n'] for d in ('hall wall','chamber','balcony','south wall','entry lintel','crown chain','lid')) or n['n']=='hat box lid']
    s.export()
    job=dict(scene=k,out='/tmp/work/out/s',dpr=1.5,shadows=True,sky='#e9e2d4',free=free,shots=shots); json.dump(job,open('/tmp/work/j.json','w'))
    r=subprocess.run(['node','/tmp/viewer/run.js','/tmp/work/j.json'],capture_output=True,text=True,cwd='/tmp/viewer'); print(r.stdout[-600:],r.stderr[-500:])
bird=dict(eye=[-34,44,22],tgt=[0,6,50],fov=46)

from rw import Y
base=[(-7.0,28,'b'),(8,29.6,'w'),(-7.5,44,'w'),(7.5,38.4,'b'),(-6.6,75.4,'w'),(6.4,48.6,'w'),(7.5,61,'b'),(-7.5,64,'b')]
def put(s,l):
    for x,z,c in l: rwm.pw(s,x,z,c,y=Y+(.25 if z in(61,64) else 0))
n=rw.v2('w'); n.key='now_bird'; put(n,base); go(n,[dict(name='now',**bird)])
g=rw.v2('w'); g.key='ga_bird'; put(g,base+[(-6.1,34.2,'b')])
import math
def yaw(a,b): return math.degrees(math.atan2(b[0]-a[0],b[1]-a[1]))
for i,(a,b) in enumerate([((-5,34.6),(7.5,38.4)),((5,32.2),(-7.5,40.9)),((-5,57.6),(7.5,61)),((5,56.2),(-7.5,63))]):
    k=len(g.nodes); rwm.atom(g,*a,yaw(a,b),i in(0,3))
    # a long throw: stretch the mist
    if i in(0,3):
        L=math.dist(a,b)
        r=math.radians(yaw(a,b))
        for j in range(9,20):
            d=1.1+j*.62; w=.35+.12*9+.05*(j-9)
            if d<L: g._node('sphere',[w*2,0,0],[0,w*1.4,0],[0,0,w*2],[a[0]+math.sin(r)*d,Y+.95,a[1]+math.cos(r)*d],[.86,.72,.95],.3,False,'mist')
go(g,[dict(name='ga',**bird)])
d=rw.v2('e'); d.key='da_bird'
keep=[]
for q in d.nodes:
    x,z=q['m'][3],q['m'][11]
    if 17.2<z<80.99 and q['n'] not in('hall wall','rail','storey base','pile housing') and abs(x)<14.9 and q['m'][10]<60:
        if x<3: continue
        q['m'][3]-=7.5
    keep.append(q)
d.nodes=keep; put(d,[(-1,28,'b'),(.5,29.2,'w'),(1.2,28.6,'b'),(0,38.4,'b'),(0,41.5,'w'),(0,61,'b'),(-1,48.6,'w'),(-.6,49.4,'b'),(1.5,66.2,'w')]); go(d,[dict(name='da',**bird)])
m=rwm.meet('w',True,'meet_bird')
go(m,[dict(name='meet',**bird),dict(name='tray',eye=[-9.5,14.6,31.5],tgt=[-.4,6.6,42.2],fov=48),dict(name='cush',eye=[-9,14.5,53],tgt=[.3,6.6,62],fov=48)])
m=rwm.meet('w',True,'meet_game'); 
L=[]; import itertools
go(m,[],[dict(name='game1',d=x,opt=dict(line=False,ahead=1)) for x in (56,)]+[dict(name='g%d'%x,d=x,opt=dict(line=False)) for x in (50,53,60,64)])
