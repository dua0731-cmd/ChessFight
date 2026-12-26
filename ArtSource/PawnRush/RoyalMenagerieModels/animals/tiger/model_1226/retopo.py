"""dense -> an even, curvature-sized triangle skin lying on phi = 0"""
import sys,time,numpy as np; S=sys.argv[sys.argv.index('--')+1]; sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226')
import bpy,bmesh; from mathutils import Vector
sys.argv_keep=list(sys.argv)
import sculpt as K; from sdf import *
A=sys.argv[sys.argv.index('--')+2:]; WANT=int(A[0]) if A else 17300
t0=time.time(); log=lambda *a:print('%.0fs'%(time.time()-t0),*a,flush=True)
G=K.load(); phi=lambda p:K.phi(G,np.asarray(p,np.float32))
def grad(p,e=.006):
    p=np.asarray(p,np.float32); g=np.stack([phi(p+np.float32(e)*v)-phi(p-np.float32(e)*v) for v in np.eye(3)],1); return g/np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-9)
def onto(p,n=4):
    for _ in range(n): p=p-np.clip(phi(p),-.02,.02)[:,None]*grad(p,.005)
    return p
def curvature(p,e=.009):
    n=grad(p,.005); a=np.cross(n,np.where(np.abs(n[:,2:3])<.8,[[0,0,1.]],[[1.,0,0]])); a/=np.linalg.norm(a,axis=1,keepdims=True); b=np.cross(n,a); k=0
    for t in np.linspace(0,np.pi,6,endpoint=False):
        d=a*np.cos(t)+b*np.sin(t); k=np.maximum(k,np.linalg.norm(grad(p+d*e,.005)-grad(p-d*e,.005),axis=1)/(2*e))
    return k
def region(p):
    """finer (<1) where the eye goes: the face; coarser under the belly and inside the legs"""
    x,y,z=p.T; f=np.ones(len(p)); f=np.where(y<-1.40,.80,f); f=np.where((y<-1.10)&(z>1.02)&(y>=-1.40),.92,f)
    return f
def size(p,eps): return np.clip(np.sqrt(8*eps/np.maximum(curvature(p),.5)),.0105,.062)*region(p)
z=np.load(S+'/work/dense.npz'); me=bpy.data.meshes.new('d'); me.from_pydata(z['v'],[],z['t']); ob=bpy.data.objects.new('d',me); bpy.context.scene.collection.objects.link(ob)
m=ob.modifiers.new('d','DECIMATE'); m.ratio=WANT*1.05/len(z['t']); dg=bpy.context.evaluated_depsgraph_get(); me=bpy.data.meshes.new_from_object(ob.evaluated_get(dg)); log('decimated',len(me.polygons))
bpy.data.objects.remove(ob)
bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm,faces=bm.faces[:])
# only the biggest shell
seen=set(); best=[]
for v in bm.verts:
    if v in seen: continue
    st=[v]; seen.add(v); c=[]
    while st:
        x=st.pop(); c.append(x)
        for e in x.link_edges:
            o=e.other_vert(x)
            if o not in seen: seen.add(o); st.append(o)
    if len(c)>len(best):
        if best: bmesh.ops.delete(bm,geom=best,context='VERTS')
        best=c
    else: bmesh.ops.delete(bm,geom=c,context='VERTS')
def coords(): bm.verts.ensure_lookup_table(); bm.verts.index_update(); return np.array([v.co for v in bm.verts],np.float64)
def edges(): return np.array([(e.verts[0].index,e.verts[1].index) for e in bm.edges])
def fieldL(eps):
    p=coords(); L=size(p,eps); E=edges(); d=np.linalg.norm(p[E[:,0]]-p[E[:,1]],axis=1)
    for _ in range(12):                                         # no sudden steps in size
        q=L.copy(); np.minimum.at(q,E[:,0],L[E[:,1]]+.35*d); np.minimum.at(q,E[:,1],L[E[:,0]]+.35*d)
        if np.abs(q-L).max()<1e-4: break
        L=q
    return L
def areaN(eps):
    L=fieldL(eps); p=coords(); F=np.array([[v.index for v in f.verts] for f in bm.faces]); ar=np.linalg.norm(np.cross(p[F[:,1]]-p[F[:,0]],p[F[:,2]]-p[F[:,0]]),axis=1)/2; l=L[F].mean(1)*1.0
    return (ar/(l*l*.433)).sum()
def split(L):
    p=coords(); E=edges(); d=np.linalg.norm(p[E[:,0]]-p[E[:,1]],axis=1); l=(L[E[:,0]]+L[E[:,1]])/2; bm.edges.ensure_lookup_table()
    es=[bm.edges[i] for i in np.nonzero(d>1.38*l)[0]]
    if es: bmesh.ops.subdivide_edges(bm,edges=es,cuts=1); bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3],quad_method='SHORT_EDGE',ngon_method='BEAUTY')
    return len(es)
def collapse(L):
    p=coords(); E=edges(); d=np.linalg.norm(p[E[:,0]]-p[E[:,1]],axis=1); l=(L[E[:,0]]+L[E[:,1]])/2; bm.edges.ensure_lookup_table()
    lay=bm.edges[:]; used=set(); pick=[]
    for i in np.argsort(d/l):
        if d[i]>.72*l[i]: break
        e=lay[i]; a,b=e.verts
        if a in used or b in used: continue
        na={x.other_vert(a) for x in a.link_edges}; nb={x.other_vert(b) for x in b.link_edges}
        if len(na&nb)!=2 or len(na|nb)-2>9: continue
        mid=(a.co+b.co)/2; ok=True
        for v,o in((a,b),(b,a)):
            for f in v.link_faces:
                if o in f.verts: continue
                q=[x.co if x is not v else mid for x in f.verts]; n=(q[1]-q[0]).cross(q[2]-q[0])
                if n.dot(f.normal)<=.3*n.length: ok=False; break
            if not ok: break
        if not ok: continue
        pick.append(e); used|=na|nb
    if pick: bmesh.ops.collapse(bm,edges=pick,uvs=False)
    return len(pick)
def flip():
    n=0
    for _ in range(4):
        c=0
        for e in bm.edges[:]:
            if not e.is_valid or len(e.link_faces)!=2: continue
            f,g=e.link_faces; a,b=e.verts; x=next(v for v in f.verts if v not in e.verts); y=next(v for v in g.verts if v not in e.verts)
            if any(q.other_vert(x) is y for q in x.link_edges): continue
            ang=lambda o:(a.co-o.co).angle(b.co-o.co,0)
            if ang(x)+ang(y)<=np.pi+.02: continue
            if f.normal.dot(g.normal)<.80: continue
            n1=(b.co-x.co).cross(y.co-x.co) if False else None
            r=bmesh.utils.edge_rotate(e,True)
            if r is not None:
                c+=1
                for q in r.link_faces: q.normal_update()
        n+=c
        if not c: break
    return n
def relax(L,k=.5):
    p=coords(); E=edges(); w=(1/((L[E[:,0]]+L[E[:,1]])/2)); s=np.zeros_like(p); c=np.zeros(len(p))
    d=np.linalg.norm(p[E[:,0]]-p[E[:,1]],axis=1); w=w*d                                    # long edges pull more: even lengths against the wanted size
    np.add.at(s,E[:,0],p[E[:,1]]*w[:,None]); np.add.at(s,E[:,1],p[E[:,0]]*w[:,None]); np.add.at(c,E[:,0],w); np.add.at(c,E[:,1],w)
    m=s/c[:,None]-p; n=grad(p); m-=n*(m*n).sum(1,keepdims=True); q=onto(p+k*m,2)
    for v,x in zip(bm.verts,q): v.co=x
    bm.normal_update()
lo,hi=2e-4,6e-3
for _ in range(14):
    mid=np.sqrt(lo*hi); lo,hi=(lo,mid) if areaN(mid)<WANT else (mid,hi)
eps=np.sqrt(lo*hi); log('chord error',eps)
for it in range(9):
    L=fieldL(eps); a=split(L); L=fieldL(eps); b=collapse(L); c=flip(); L=fieldL(eps); relax(L); c+=flip(); L=fieldL(eps); relax(L,.6); log(it,'split',a,'collapse',b,'flip',c,'tris',len(bm.faces))
    if it in(3,5,7): eps*=(len(bm.faces)/WANT)**1.0
for _ in range(4): flip(); relax(fieldL(eps),.5)
flip()
p=coords(); F=np.array([[v.index for v in f.verts] for f in bm.faces]); r=phi(p); log('off the surface',np.abs(r).max())
e=np.stack([np.linalg.norm(p[F[:,i]]-p[F[:,(i+1)%3]],axis=1) for i in range(3)],1); ar=np.linalg.norm(np.cross(p[F[:,1]]-p[F[:,0]],p[F[:,2]]-p[F[:,0]]),axis=1)/2; q=4*np.sqrt(3)*ar/(e**2).sum(1)
log('verts',len(p),'tris',len(F),'open edges',sum(len(x.link_faces)!=2 for x in bm.edges),'quality min/1%/median',q.min(),np.quantile(q,.01),np.median(q),'euler',len(p)-len(bm.edges)+len(F))
np.savez(S+'/work/skin.npz',v=p,t=F,n=grad(p,.004)); to_blend([('skin',p,F)],S+'/work/skin.blend')
