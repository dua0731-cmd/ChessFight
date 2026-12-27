# The south end of the glazed hall, which the approved picture looks away from: a fan of glass over a windowed stone wall,
# the walls over the foyer's sides, and the flat roofs between. Coordinates below are the game's (x, y up, z); Blender gets (x, z, y).
import bpy, math, numpy as np
A,Y0,H=34.4,26.0,17.0; ZS=-14.0
def mesh(name,V,F,mat,bevel=0.0,smooth=False):
    me=bpy.data.meshes.new(name); me.from_pydata([(v[0],v[2],v[1]) for v in V],[],[tuple(reversed(f)) for f in F]); me.update(); o=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(o); me.materials.append(bpy.data.materials[mat])
    if smooth:
        for p in me.polygons: p.use_smooth=True
    if bevel:
        b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=2; b.limit_method='ANGLE'; b.angle_limit=math.radians(40); w=o.modifiers.new('w','WEIGHTED_NORMAL'); w.keep_sharp=False
        for p in me.polygons: p.use_smooth=True
    return o
class Set:
    def __init__(s): s.V=[]; s.F=[]
    def box(s,x0,y0,z0,x1,y1,z1):
        n=len(s.V); s.V+=[(x,y,z) for x in(x0,x1) for y in(y0,y1) for z in(z0,z1)]; s.F+=[tuple(n+i for i in f) for f in((0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3))]
    def sweep(s,C,closed=False):
        """C: rings of four corners each, in order along the way"""
        n=len(s.V); k=len(C); [s.V.extend(c) for c in C]
        for i in range(k if closed else k-1):
            a=n+4*i; b=n+4*((i+1)%k)
            for j in range(4): s.F.append((a+j,a+(j+1)%4,b+(j+1)%4,b+j))
        if not closed: s.F+= [(n+3,n+2,n+1,n),(n+4*(k-1),n+4*(k-1)+1,n+4*(k-1)+2,n+4*(k-1)+3)]
    def poly(s,P): n=len(s.V); s.V+=P; s.F.append(tuple(range(n,n+len(P))))
def ell(t,k=1.0,off=0.0):
    """a point of the vault's own arch, k times as large, moved off metres along its outward normal"""
    x,y=A*k*math.cos(t),H*k*math.sin(t); nx,ny=math.cos(t)/(A),math.sin(t)/(H); l=math.hypot(nx,ny); return x+nx/l*off,Y0+y+ny/l*off
def arch_ring(S,k,off0,off1,z0,z1,n=96,t0=0.0,t1=math.pi):
    S.sweep([[(*ell(t,k,off0),z0),(*ell(t,k,off1),z0),(*ell(t,k,off1),z1),(*ell(t,k,off0),z1)] for t in np.linspace(t0,t1,n+1)])
def radial(S,t,k0,k1,w,z0,z1):
    a,b=ell(t,k0),ell(t,k1); d=(b[0]-a[0],b[1]-a[1]); l=math.hypot(*d); n=(-d[1]/l*w/2,d[0]/l*w/2)
    S.sweep([[(p[0]-n[0],p[1]-n[1],z0),(p[0]+n[0],p[1]+n[1],z0),(p[0]+n[0],p[1]+n[1],z1),(p[0]-n[0],p[1]-n[1],z1)] for p in(a,b)])
def arch_pts(cx,y0,w,ys,n=20): return [(cx+w/2*math.cos(t),ys+w/2*math.sin(t)) for t in np.linspace(0,math.pi,n+1)]
def windowed_wall(name,u0,u1,y0,y1,centres,w,sill,spring,at,thick,axis,out):
    """a wall from u0 to u1 with round-headed windows. axis 'x': u is x and the wall stands at z=at; 'z': u is z at x=at. out: +1/-1, the room's side"""
    W,G,B,T=Set(),Set(),Set(),Set(); hl=w/2
    P=(lambda u,y,d:(u,y,at+out*d)) if axis=='x' else (lambda u,y,d:(at+out*d,y,u))
    def q(S,pts,d): 
        r=[P(u,y,d) for u,y in pts]; S.poly(r)
    xs=[u0]+[c for c in centres]+[u1]
    # the face: strips between the windows, over and under them
    edges=[u0]+sum([[c-hl,c+hl] for c in centres],[])+[u1]
    for i in range(0,len(edges),2): q(W,[(edges[i],y0),(edges[i+1],y0),(edges[i+1],y1),(edges[i],y1)],0)
    for c in centres:
        q(W,[(c-hl,y0),(c+hl,y0),(c+hl,sill),(c-hl,sill)],0); ar=arch_pts(c,sill,w,spring)
        for a,b in zip(ar[:-1],ar[1:]): q(W,[(a[0],a[1]),(a[0],y1),(b[0],y1),(b[0],b[1])],0)
        ring=[(c+hl,sill)]+ar+[(c-hl,sill)]
        for a,b in zip(ring[:-1],ring[1:]): W.poly([P(a[0],a[1],0),P(b[0],b[1],0),P(b[0],b[1],-thick),P(a[0],a[1],-thick)])
        W.poly([P(c-hl,sill,0),P(c+hl,sill,0),P(c+hl,sill,-thick),P(c-hl,sill,-thick)])
        q(G,ring,-thick*.72)
        for k in(1,2,3): x=c-hl+w*k/4; h=spring+math.sqrt(max(0,hl*hl-(x-c)**2)); T.sweep([[P(x-.05,yy,-thick*.72),P(x+.05,yy,-thick*.72),P(x+.05,yy,-thick*.72+.14),P(x-.05,yy,-thick*.72+.14)] for yy in(sill,h)])
        yy=sill+1.6
        while yy<spring+hl-.4:
            r=hl if yy<=spring else math.sqrt(max(.01,hl*hl-(yy-spring)**2)); T.sweep([[P(xx,yy-.045,-thick*.72),P(xx,yy+.045,-thick*.72),P(xx,yy+.045,-thick*.72+.12),P(xx,yy-.045,-thick*.72+.12)] for xx in(c-r,c+r)]); yy+=1.6
        # the surround and the sill
        o1=[(c+hl+.42,sill)]+arch_pts(c,sill,w+.84,spring)+[(c-hl-.42,sill)]
        B.sweep([[P(a[0],a[1],0),P(b[0],b[1],0),P(b[0],b[1],.16),P(a[0],a[1],.16)] for a,b in zip(ring,o1)])
        B.sweep([[P(c+s*(hl+.62),sill-.34,0),P(c+s*(hl+.62),sill,0),P(c+s*(hl+.62),sill,.30),P(c+s*(hl+.62),sill-.34,.30)] for s in(-1,1)])
    return [mesh(name+' wall',W.V,W.F,'M3_Wall'),mesh(name+' glass',G.V,G.F,'M3_Pane'),mesh(name+' bars',T.V,T.F,'M3_Mullion',.012),mesh(name+' surrounds',B.V,B.F,'M3_Stone',.03)]
def band(name,x0,x1,y0,y1,z0,z1,mat='M3_Stone',b=.05): S=Set(); S.box(x0,y0,z0,x1,y1,z1); return mesh(name,S.V,S.F,mat,b)
def build():
    O=[]
    # ---- the glass fan
    R=Set(); arch_ring(R,1.0,-1.35,.15,ZS-.6,ZS+.55); O.append(mesh('South arch',R.V,R.F,'M3_Rib',.06))
    R=Set(); arch_ring(R,1.0,-1.47,-1.35,ZS+.30,ZS+.48); arch_ring(R,1.0,-.34,-.20,ZS+.55,ZS+.60); O.append(mesh('South arch gilding',R.V,R.F,'M3_Gold',.015))
    M=Set(); T=np.linspace(0,math.pi,19)[1:-1]
    for i,t in enumerate(T): radial(M,t,.30,.985,.30 if i%3==2 else .15,ZS-.10,ZS+(.30 if i%3==2 else .16))
    for k,w in((.30,.34),(.64,.20)): arch_ring(M,k,-w/2,w/2,ZS-.10,ZS+.32,n=72)
    for i in range(1,8): radial(M,math.pi*i/8,.06,.30,.10,ZS-.10,ZS+.14)
    O.append(mesh('South fan bars',M.V,M.F,'M3_Rib',.02))
    G=Set(); P=[(*ell(t,.99),ZS-.05) for t in np.linspace(0,math.pi,97)]; G.poly(P); O.append(mesh('South fan glass',G.V,G.F,'M3_Pane'))
    # ---- the wall under it, the walls over the foyer's sides, the flat roofs
    O+=windowed_wall('South wall',-34.6,34.6,9.8,25.2,[-28.5,-19,-9.5,0,9.5,19,28.5],5.2,14.6,19.4,ZS,1.1,'x',1)
    O.append(band('South cornice',-34.6,34.6,25.0,26.1,ZS-.4,ZS+.75)); O.append(band('South cornice gilding',-34.6,34.6,24.86,25.0,ZS+.1,ZS+.62,'M3_Gold',.02))
    for s in(-1,1):
        O+=windowed_wall('Side wall %+d'%s,-14.0,10.2,12.4,25.4,[-9.2,-1.6,6.0],4.6,15.2,20.0,s*34.4,1.1,'z',-s)
        x0,x1=sorted((s*20.2,s*34.6)); O.append(band('Foyer roof %+d'%s,x0,x1,12.9,13.25,-14.2,10.4,'M3_Stone',.03))
    O.append(band('Entrance roof',-21,21,10.75,10.95,-14.2,-9.4,'M3_Stone',.02))
    return O
# ---- over and behind the clock gate: a high glazed barrel that opens out of the dome, then a lower glazed gallery to the way out.
# The approved picture never showed it. The rescue eagles fly over the gate, so the barrel keeps the height they need.
BA,BY,BH=9.7,25.4,10.0; GA,GY,GH=6.62,22.2,3.6; ZM,ZE=141.8,158.3
def rd():
    v=[(q.co.x,q.co.y-92.0,q.co.z) for q in bpy.data.objects['Dome_glass'].data.vertices]; r={}
    for x,y,z in v: r.setdefault(round(z,2),[]).append(math.hypot(x,y))
    k=sorted(r); return lambda y: float(np.interp(y,k,[max(r[q]) for q in k]))
def opening(x,y): return (np.abs(x)<BA)&(y>23.8)&((y<BY)|((x/BA)**2+((y-BY)/BH)**2<1))
def barrel(name,a,y0,h,start,z1,ribs,step,rib=(.46,.30)):
    """start(t): where it begins along z at the angle t of its arch"""
    O=[]; el=lambda t,off=0.0: (a*math.cos(t)+math.cos(t)*off,y0+h*math.sin(t)+math.sin(t)*off); R,GO,G,M=Set(),Set(),Set(),Set(); T=np.linspace(0,math.pi,49)
    for z in ribs:
        ok=[t for t in T if start(t)<z+.05]
        if len(ok)<3: continue
        runs=[]; 
        for t in ok:
            if runs and t-runs[-1][-1]<.09: runs[-1].append(t)
            else: runs.append([t])
        for run in runs:
            if len(run)<2: continue
            R.sweep([[(*el(t,-rib[0]),z-rib[1]),(*el(t,.12),z-rib[1]),(*el(t,.12),z+rib[1]),(*el(t,-rib[0]),z+rib[1])] for t in run])
            for d in(-.55*rib[1],.55*rib[1]): GO.sweep([[(*el(t,-rib[0]-.05),z+d-.028),(*el(t,-rib[0]),z+d-.028),(*el(t,-rib[0]),z+d+.028),(*el(t,-rib[0]-.05),z+d+.028)] for t in run])
    for t,u in zip(T[:-1],T[1:]): G.poly([(*el(t),start(t)),(*el(u),start(u)),(*el(u),z1),(*el(t),z1)])
    nb=12 if a<8 else 16
    for i,t in enumerate(np.linspace(0,math.pi,nb+1)[1:-1]):
        big=i==nb//2-1; w=.12 if big else .05; n=(-math.sin(t)*w,math.cos(t)*w); c0,c1=el(t,-.26 if big else -.13),el(t,.04); (R if big else M).sweep([[(c0[0]-n[0],c0[1]-n[1],z),(c1[0]-n[0],c1[1]-n[1],z),(c1[0]+n[0],c1[1]+n[1],z),(c0[0]+n[0],c0[1]+n[1],z)] for z in(start(t),z1)])
    z=ribs[0]
    while z<z1:
        if min(abs(z-q) for q in ribs)>.4:
            ok=[t for t in T if start(t)<z]
            if len(ok)>2 and start(math.pi/2)<z and start(.1)<z: M.sweep([[(*el(t,-.11),z-.045),(*el(t,.04),z-.045),(*el(t,.04),z+.045),(*el(t,-.11),z+.045)] for t in T])
        z+=step
    O.append(mesh(name+' ribs',R.V,R.F,'M3_Rib',.035)); O.append(mesh(name+' rib gilding',GO.V,GO.F,'M3_Gold',.008)); O.append(mesh(name+' glass',G.V,G.F,'M3_Pane',0,True)); O.append(mesh(name+' bars',M.V,M.F,'M3_Mullion',.01)); return O
def north():
    O=[]; f=rd(); z0=129.35; cs=[132.2,137.0,144.6,149.4,154.2]
    def zb(t): x,y=BA*math.cos(t),BY+BH*math.sin(t); return 92.0+math.sqrt(max(0,f(y)**2-x*x))-.05
    O+=barrel('Gate barrel',BA,BY,BH,zb,ZM,[124.6,129.7,133.7,137.7,141.5],1.35)
    C=Set(); C.sweep([[(*[(BA+o)*math.cos(t),BY+(BH+o)*math.sin(t)],zb(t)-.32),(*[(BA+q)*math.cos(t),BY+(BH+q)*math.sin(t)],zb(t)-.32),(*[(BA+q)*math.cos(t),BY+(BH+q)*math.sin(t)],zb(t)+.42),(*[(BA+o)*math.cos(t),BY+(BH+o)*math.sin(t)],zb(t)+.42)] for t in np.linspace(0,math.pi,61) for o,q in((-.55,.45),)])
    O.append(mesh('Gate collar',C.V,C.F,'M3_Rib',.05)); C=Set(); C.sweep([[((BA-.61)*math.cos(t),BY+(BH-.61)*math.sin(t),zb(t)-.22),((BA-.55)*math.cos(t),BY+(BH-.55)*math.sin(t),zb(t)-.22),((BA-.55)*math.cos(t),BY+(BH-.55)*math.sin(t),zb(t)-.12),((BA-.61)*math.cos(t),BY+(BH-.61)*math.sin(t),zb(t)-.12)] for t in np.linspace(0,math.pi,61)]); O.append(mesh('Gate collar gilding',C.V,C.F,'M3_Gold',.01))
    O+=barrel('Gallery',GA,GY,GH,lambda t:ZM,ZE,[142.1,147.0,151.8,156.4,158.0],1.2,(.40,.26))
    for s in(-1,1):
        O+=windowed_wall('Gallery wall %+d'%s,z0,ZE,8.0,GY,cs,2.9,17.95,19.85,s*GA,.7,'z',-s)
        x=sorted((s*6.10,s*6.75)); O.append(band('Gallery cornice %+d'%s,x[0],x[1],21.78,22.28,z0,ZE,'M3_Stone',.04)); x=sorted((s*6.06,s*6.3)); O.append(band('Gallery cornice gilding %+d'%s,x[0],x[1],21.68,21.78,z0,ZE,'M3_Gold',.02))
        O+=windowed_wall('Clerestory %+d'%s,z0,ZM,22.2,25.5,[131.7,135.7,139.7],2.6,22.75,23.65,s*BA,.6,'z',-s)
        x=sorted((s*GA,s*(BA+.1))); O.append(band('Gallery shelf %+d'%s,x[0],x[1],22.0,22.24,z0,ZM,'M3_Stone',.02)); x=sorted((s*(BA-.40),s*(BA+.2))); O.append(band('Barrel cornice %+d'%s,x[0],x[1],25.1,25.62,124.2,ZM,'M3_Stone',.04)); x=sorted((s*(BA-.44),s*(BA-.2))); O.append(band('Barrel cornice gilding %+d'%s,x[0],x[1],25.0,25.1,124.2,ZM,'M3_Gold',.02))
        P=Set(); [P.box(*(sorted((s*6.05,s*GA))[0],15.0,z-.34),*(sorted((s*6.05,s*GA))[1],21.8,z+.34)) for z in(129.75,134.6,140.8,147.0,151.8,157.9)]; O.append(mesh('Gallery piers %+d'%s,P.V,P.F,'M3_Rib',.04))
    # the gate's back, the glazed gable between the two barrels, the wall over the corridor's portal
    W,G,M=Set(),Set(),Set(); q=lambda S,P: S.poly([(x,y,z) for x,y,z in P]); z=129.36
    for s in(-1,1): P=[(s*4.12,15,z),(s*4.12,23.45,z),(s*8.0,23.45,z),(s*8.0,15,z)]; q(W,P if s>0 else P[::-1])
    q(W,[(8.0,23.45,z),(-8.0,23.45,z),(-8.0,24.85,z),(8.0,24.85,z)]); q(W,[(6.5,24.85,z),(-6.5,24.85,z),(0,28.1,z)])
    T=np.linspace(0,math.pi,49); E=lambda a,y,h,t:(a*math.cos(t),y+h*math.sin(t))
    q(G,[(*E(BA,BY,BH,t),ZM) for t in T][::-1]); A_=Set(); A_.sweep([[(*E(BA-.7,BY,BH-.7,t),ZM-.35),(*E(BA,BY,BH,t),ZM-.35),(*E(BA,BY,BH,t),ZM+.1),(*E(BA-.7,BY,BH-.7,t),ZM+.1)] for t in T]); A_.sweep([[(*E(GA-.55,GY,GH-.55,t),ZM-.4),(*E(GA+.35,GY,GH+.35,t),ZM-.4),(*E(GA+.35,GY,GH+.35,t),ZM+.3),(*E(GA-.55,GY,GH-.55,t),ZM+.3)] for t in T])
    for k in range(1,12): t=math.pi*k/12; a,b=E(GA+.3,GY,GH+.3,t),E(BA-.6,BY,BH-.6,t); d=math.hypot(b[0]-a[0],b[1]-a[1]); n=(-(b[1]-a[1])/d*.055,(b[0]-a[0])/d*.055); M.sweep([[(p[0]-n[0],p[1]-n[1],ZM-.14),(p[0]+n[0],p[1]+n[1],ZM-.14),(p[0]+n[0],p[1]+n[1],ZM+.04),(p[0]-n[0],p[1]-n[1],ZM+.04)] for p in(a,b)])
    for i,(t,u) in enumerate(zip(T[:-1],T[1:])):                                             # stone between the lower arch and the shelves
        a,b=E(GA+.1,GY,GH+.1,t),E(GA+.1,GY,GH+.1,u); q(W,[(b[0],b[1],ZM-.02),(b[0],max(BY,b[1]),ZM-.02),(a[0],max(BY,a[1]),ZM-.02),(a[0],a[1],ZM-.02)])
    for s in(-1,1): P=[(s*GA,22.2,ZM-.02),(s*BA,22.2,ZM-.02),(s*BA,BY,ZM-.02),(s*GA,BY,ZM-.02)]; q(W,P if s<0 else P[::-1])
    for t,u in zip(T[:-1],T[1:]):
        a,b=E(GA,GY,GH,t),E(GA,GY,GH,u); q(W,[(b[0],21.5,ZE-.02),(b[0],b[1],ZE-.02),(a[0],a[1],ZE-.02),(a[0],21.5,ZE-.02)])
    O+= [mesh('Gallery ends',W.V,W.F,'M3_Stone'),mesh('Gable glass',G.V,G.F,'M3_Pane'),mesh('Gable arches',A_.V,A_.F,'M3_Rib',.05),mesh('Gable bars',M.V,M.F,'M3_Mullion',.01)]
    return O
