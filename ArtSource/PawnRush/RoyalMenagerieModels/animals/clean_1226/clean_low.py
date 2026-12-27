"""The clean kangaroo / elephant (R1121, 2026-12-26), step 1: the Tripo original's surface cleaned, and a denser game mesh from it.
    blender -b --factory-startup --python clean_low.py -- kangaroo|elephant <work folder>"""
import sys,os,math,json,bpy,bmesh,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; which,d=a[0],a[1]+'/'; sys.argv=sys.argv[:1]; roo=which=='kangaroo'; sys.dont_write_bytecode=True
R=os.environ.get('RM_ANIMALS',os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..')))+'/'
bpy.context.preferences.filepaths.save_version=0
def act(o):
    bpy.ops.object.select_all(action='DESELECT'); o.hide_set(False); o.select_set(True); bpy.context.view_layer.objects.active=o
def ss(x,p,q): t=np.clip((x-p)/(q-p),0,1); return t*t*(3-2*t)
# ---- the original, placed as the rig has it (the animals' own scripts)
os.makedirs(d,exist_ok=True)
if roo:
    sys.path.insert(0,R+'kangaroo'); import rm_anim_kangaroo as A
    A.STILLS=A.TEXTURES=A.WORK=d; A.fresh(); hi,fbx=A.load_source(); A.wire(hi,'hi',A.maps(fbx))
else:
    sys.path.insert(0,R+'elephant'); import rm_anim_elephant as A
    A.STILLS=A.TEXDIR=A.WORK=d; A.stage_prep(); hi=bpy.data.objects['elephant hi']; A.wire(hi,'hi elephant',A.load_maps())
me=hi.data; act(hi); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.0004); bpy.ops.object.mode_set(mode='OBJECT')
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
# ---- the kangaroo's old pouch out of the original, the belly closed over it in one smooth skin
if roo:
    gf=R+'kangaroo/rm_anim_kangaroo_before_1226.blend'; gf=gf if os.path.exists(gf) else R+'kangaroo/rm_anim_kangaroo.blend'
    with bpy.data.libraries.load(gf) as (f,t): t.meshes=['Kangaroo'] if 'Kangaroo' in f.meshes else f.meshes[:1]
    g=t.meshes[0]; bm=bmesh.new(); bm.from_mesh(g); K=sys.modules.get('rm_kangaroo_pouch') or __import__('rm_kangaroo_pouch'); K.keep_biggest(bm); body=BVHTree.FromBMesh(bm); bm.free()
    bm=bmesh.new(); bm.from_mesh(me); kill=[]
    for f in bm.faces:
        c=f.calc_center_median()
        if .85<c.z<2.2 and abs(c.x)<.8 and c.y<.95 and body.find_nearest(c)[3]>.03: kill.append(f)
    for _ in range(4): kill=list({q for f in kill for v in f.verts for q in v.link_faces if .85<v.co.z<2.25 and abs(v.co.x)<.8})
    kill=list(set(kill)|{f for f in bm.faces for c in [f.calc_center_median()] if 1.8<c.z<2.09 and abs(c.x)<.46 and c.y<.3})   # the chest's lower edge, even
    print('POUCH faces out',len(kill)); bmesh.ops.delete(bm,geom=kill,context='FACES')
    for _ in range(12):
        c=[f for f in bm.faces if sum(len(e.link_faces)==1 for e in f.edges)>=2]
        if not c: break
        bmesh.ops.delete(bm,geom=c,context='FACES')
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); K.keep_biggest(bm)
    fl=bm.verts.layers.float.new('fill')
    loops=K.edge_loops(bm); print('LOOPS',[len(l) for l in loops])
    for l in loops[:-1]:
        if len(l)>2:
            for q in bmesh.ops.triangulate(bm,faces=[bm.faces.new(l)])['faces']: pass
    hole=loops[-1]; n=len(hole)
    for _ in range(30):
        now=[v.co.copy() for v in hole]
        for i,v in enumerate(hole): v.co=now[i].lerp((now[i-1]+now[(i+1)%n])*.5,.5)
    M=11; edge=np.array([v.co[:] for v in hole]); mid=edge.mean(0); rings=[hole]
    for r in range(1,M):
        k=1-r/M; rings.append([bm.verts.new(mid+(edge[i]-mid)*k) for i in range(n)])
    cen=bm.verts.new(mid); new=[]
    for r in range(M-1): new+=[bm.faces.new((rings[r][i],rings[r][(i+1)%n],rings[r+1][(i+1)%n],rings[r+1][i])) for i in range(n)]
    new+=[bm.faces.new((rings[-1][i],rings[-1][(i+1)%n],cen)) for i in range(n)]
    dep={v for q_ in rings[1:] for v in q_}|{cen}
    # one sheet (a stiff skin under tension, cotangent weights) through the new skin, the cut's edge and three rings of the old round it,
    # so the chest and the thighs run on into it; kept behind the sack's room
    w=set(dep)|set(hole); front=set(hole)
    for r in range(3): front={e.other_vert(v) for v in front for e in v.link_edges}-w; w|=front
    fix=set()
    for r in range(2): front={e.other_vert(v) for v in front for e in v.link_edges}-w-fix; fix|=front
    bmesh.ops.triangulate(bm,faces=new); V=list(w); m=len(V); allv=V+list(fix); ix={v:i for i,v in enumerate(allv)}; N=len(allv)
    X=np.array([v.co[:] for v in allv]); T=np.array([[ix[v] for v in f.verts] for f in bm.faces if all(v in ix for v in f.verts)]); inner=np.array([v in dep for v in V])
    adj=[(ix[v],ix[e.other_vert(v)]) for v in V for e in v.link_edges]; I,J=np.array(adj).T; c=np.bincount(I,minlength=m)[:,None]
    for _ in range(400): X[:m][inner]=(np.stack([np.bincount(I,X[J,k],minlength=m) for k in range(3)],1)/c)[inner]     # a first guess
    hold=np.zeros(m,bool)
    for it in range(2):
        E_i,E_j,E_w,A_=[],[],[],np.full(N,1e-9)
        for k in range(3):
            i,j,o=T[:,k],T[:,(k+1)%3],T[:,(k+2)%3]; u,v_=X[i]-X[o],X[j]-X[o]; cr=np.linalg.norm(np.cross(u,v_),axis=1); ct=np.clip((u*v_).sum(1)/np.maximum(cr,1e-9),.02,20)*.5
            E_i+=[i,j]; E_j+=[j,i]; E_w+=[ct,ct]; np.add.at(A_,i,cr/6)
        A_=np.maximum(A_,np.median(A_)*.05); E_i,E_j,E_w=map(np.concatenate,(E_i,E_j,E_w)); dg=np.bincount(E_i,E_w,minlength=N)
        def lapl(f): return np.bincount(E_i,E_w*f[E_j],minlength=N)-dg*f
        def Q(f): g_=lapl(f); return .15**2*lapl(g_/A_)-g_          # stiff within 0.15 m of the old skin, a drawn sheet beyond
        pre=1/(.15**2*(dg*dg/A_+np.bincount(E_i,E_w*E_w/A_[E_j],minlength=N))+dg)
        def plate(f,free):          # conjugate gradients, the fixed ones left where they are
            f=f.copy(); r_=-Q(f)*free; z_=pre*r_; d_=z_.copy(); rz=r_@z_; r0=np.abs(r_).max()+1e-30
            for q_ in range(2500):
                Ad=Q(d_)*free; al=rz/max(d_@Ad,1e-30); f+=al*d_; r_-=al*Ad
                if np.abs(r_).max()<1e-5*r0: break
                z_=pre*r_; rn=r_@z_; d_=z_+rn/rz*d_; rz=rn
            return f
        free=np.zeros(N); free[:m]=1; Y=np.stack([plate(X[:,0],free),X[:,1],plate(X[:,2],free)],1)
        lim=np.where((Y[:m,2]<2.0)&(Y[:m,2]>1.0)&(np.abs(Y[:m,0])<.62),.05+.20*ss(2.0-Y[:m,2],0,.3)*(1-ss(np.abs(Y[:m,0]),.25,.55)),-9)
        for q_ in range(3):
            f=free.copy(); f[:m][hold]=0; y0=Y[:,1].copy(); y0[:m][hold]=lim[hold]; Y[:,1]=plate(y0,f); more=(Y[:m,1]<lim-1e-3)&~hold
            if not more.any(): break
            hold|=more
        X[:m]=Y[:m]; print('  round',it,'held',int(hold.sum()),flush=True)
    print('SHEET',m,'held off the sack',int(hold.sum()),'old skin moved',round(float(max((Vector(X[ix[v]])-v.co).length for v in V if v not in dep and v not in set(hole))),3))
    for v,x in zip(V,X): v.co=x
    for v in dep: v[fl]=1.
    for v in hole: v[fl]=1.
    front=set(hole)
    for _ in range(3):
        front={e.other_vert(v) for v in front for e in v.link_edges}
        for v in front: v[fl]=1.
    for f in bm.faces: f.smooth=True
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]); bm.to_mesh(me); bm.free(); me.update(); print('FILLED',n,len(me.polygons))
# ---- smoothing
n=len(me.vertices); co=np.empty(n*3); me.vertices.foreach_get('co',co); co=co.reshape(-1,3); src=co.copy(); nr=np.empty(n*3); me.vertices.foreach_get('normal',nr); nr=nr.reshape(-1,3)
ed=np.empty(len(me.edges)*2,np.int64); me.edges.foreach_get('vertices',ed); ed=ed.reshape(-1,2); p,q=ed.T
cnt=np.maximum(np.bincount(p,minlength=n)+np.bincount(q,minlength=n),1)
def nb(f): return (np.bincount(p,f[q],minlength=n)+np.bincount(q,f[p],minlength=n))/cnt
def lap(c): return np.stack([nb(c[:,k]) for k in range(3)],1)-c
def soft(f,it,keep=None):
    b=f.copy()
    for _ in range(it):
        f=.5*f+.5*nb(f)
        if keep is not None: f=np.where(keep,b,f)
    return f
def taubin(c,it,w,l=.5,m=-.525):
    w=np.broadcast_to(np.asarray(w,float),(n,))[:,None]
    for _ in range(it): c=c+l*w*lap(c); c=c+m*w*lap(c)
    return c
x,y,z=src.T; calm=np.zeros(n); over=np.zeros(n); side=np.zeros(n)
if roo:
    eye=ss(z,3.28,3.40)*(1-ss(z,3.96,4.06))*ss(y,-.86,-.78)*(1-ss(y,-.35,-.2)); co=taubin(co,12,1-eye);        # the eyes and their lids as they are: smoothed, the lids slid over the pupils
    f=np.empty(n,np.float32); me.attributes['fill'].data.foreach_get('value',f); f=f.astype(float)
    over=soft(f,14,f>.5); calm=ss(over,.1,.5); over=soft(f,25); print('OVER inside at least %.2f'%over[f>.5].min())
    side=np.abs(co[:,0])-np.interp(co[:,2],[1.0,1.5,1.85,2.1,2.35,2.6],[.52,.37,.37,.43,.39,.30])       # the filled skin: the belly's cream inside this, the thighs' orange outside
else:
    J=json.load(open(d+'prep.json')); L=np.array(J['tail_line_new'])
    s,dl=A.project_polyline(src,L); tail=(dl<.6)&(y>1.9)
    eye=ss(z,3.02,3.14)*(1-ss(z,4.1,4.2))*(1-ss(y,-2.6,-2.4))*ss(np.abs(x),.18,.28); co=taubin(co,7,(.25+.75*ss(z,.4,.7))*(1-eye))
    dd=np.min([np.linalg.norm(co-(L[i]*(1-t)+L[i+1]*t),axis=1) for i in range(3) for t in np.linspace(0,1,6)],0)
    w=(1-ss(dd,.45,.8))*(y>1.5)                    # the rump round the tail's root, creased when the tail was hung down
    for _ in range(90): co=co+.5*w[:,None]*lap(co)
    calm=np.maximum(calm,w)
    w=ss(-x,.45,.7)*ss(-y,.5,.8)*(1-ss(-y,2.2,2.6))*ss(z,.8,1.2)*(1-ss(z,3.2,3.6)); co=taubin(co,150,w); calm=np.maximum(calm,w)   # the right shoulder's blotches
    w=soft((1-ss(z,2.2,2.6))*ss(-y,2.75,2.95)*ss(z,.75,.95)*ss(nr[:,1],.0,.4),6); co=taubin(co,60,w)                               # the back of the trunk
    rgb=A.vertex_rgb(me,A.source_maps()['basecolor']); br=rgb.mean(1); H=[(t,np.median(br[tail&(np.abs(s-t)<.03)])) for t in np.arange(.8,2.8,.03) if (tail&(np.abs(s-t)<.03)).sum()>5]
    s0=next(t for t,b in H if b<.40); print('TUFT from',round(s0,3),'z',z[tail&(np.abs(s-s0)<.03)].mean())
    tu=tail&(s>s0-.02); w=soft(tu.astype(float),4)*(1-ss(s,2.70,2.82) if s.max()>2.7 else 1); ax=np.stack([np.interp(s,A.polyline_param(L),L[:,k]) for k in range(3)],1)
    # the tuft: a clean drop - each ring round its middle, the rings' middles one smooth line
    b=np.arange(s0,s[tu].max()+.02,.04); C=[]; Rr=[]
    for t in b:
        mm=tu&(np.abs(s-t)<.035); c_=co[mm].mean(0) if mm.sum()>4 else C[-1]; C.append(c_); Rr.append(np.percentile(np.linalg.norm((co[mm]-c_)[:,:2],axis=1),70) if mm.sum()>4 else Rr[-1]*.5)
    C,Rr=np.array(C),np.array(Rr)
    for _ in range(4): C[1:-1]=(C[:-2]+2*C[1:-1]+C[2:])/4; Rr[1:-1]=(Rr[:-2]+2*Rr[1:-1]+Rr[2:])/4
    print('TUFT radii',np.round(Rr,2)); mid=np.stack([np.interp(s,b,C[:,k]) for k in range(3)],1); rr=np.interp(s,b,Rr); v=co-mid; h=np.linalg.norm(v[:,:2],axis=1)
    k=.65*w*ss(s,s0+.02,s0+.14)*(1-ss(s,b[-1]-.12,b[-1]-.02)); co[:,:2]+=(v[:,:2]*((rr/np.maximum(h,.02))-1)[:,None])*k[:,None]*(tu[:,None]); co=taubin(co,40,w*(1-ss(s,b[-1]-.1,b[-1])))
    calm=np.maximum(calm,tail*(1-ss(np.abs(s-s0),.14,.26))); over=np.where(tail,s-s0,-9.)      # metres past the tuft's joint
mv=np.linalg.norm(co-src,axis=1); print('CLEAN moved max %.3f p99 %.4f'%(mv.max(),np.percentile(mv,99)))
# the colours are baked from the shape they were painted on (smoothing slides the pictures' corners into waves)
raw=src+ss(calm,.0,.3)[:,None]*(co-src)
if not roo:
    k=ss(z,0,0+1e-6)*((tail&(s>s0-.05)).astype(float)); raw=raw*(1-k[:,None])+co*k[:,None]
for nme,val in (('calm',calm),('over',over),('side',side)):
    at=me.attributes.new(nme,'FLOAT','POINT'); at.data.foreach_set('value',val.astype(np.float32))
at=me.attributes.new('raw','FLOAT_VECTOR','POINT'); at.data.foreach_set('vector',raw.astype(np.float32).ravel())
me.vertices.foreach_set('co',co.ravel()); me.update()
# ---- the game mesh
low=hi.copy(); low.data=me.copy(); low.name=low.data.name='Kangaroo' if roo else 'Elephant'; bpy.context.scene.collection.objects.link(low); act(low)
def tris(m): return sum(len(p_.vertices)-2 for p_ in m.polygons)
def dec(ratio,group=None):
    m=low.modifiers.new('d','DECIMATE'); m.ratio=ratio; m.use_collapse_triangulate=True
    if group: m.vertex_group=group; m.invert_vertex_group=True
    ev=low.evaluated_get(bpy.context.evaluated_depsgraph_get()); t=tris(ev.to_mesh()); ev.to_mesh_clear(); return m,t
def go(target,group=None):
    lo_,hi_=.02,1.
    for i in range(9):
        r=(lo_+hi_)/2; m,t=dec(r,group)
        if abs(t-target)<.01*target or i==8: break
        low.modifiers.remove(m); lo_,hi_=(r,hi_) if t<target else (lo_,r)
    bpy.ops.object.modifier_apply(modifier=m.name)
P1,P2=(36000,24500) if roo else (46000,25500)
go(P1); c=np.array([v.co[:] for v in low.data.vertices]); x,y,z=c.T
if roo: keep=((z>2.95)&(y<1.1))|((y<-.3)&(z>1.9)&(z<3.0)&(np.abs(x)>.30))|((z<.4)&(y<.35))
else: keep=((y<-2.75)&(z>2.2)&(z<4.05)&(np.abs(x)<1.0))|(z<.42)|((y<-2.95)&(z<.8)&(np.abs(x)<.6))
g=low.vertex_groups.new(name='keep'); g.add(np.where(keep)[0].tolist(),1.,'REPLACE'); print('KEEP',sum(all(keep[i] for i in f.vertices) for f in low.data.polygons)); go(P2,'keep'); low.vertex_groups.clear()
for p_ in low.data.polygons: p_.use_smooth=True
print('LOW',tris(low.data),len(low.data.vertices)); bpy.ops.wm.save_as_mainfile(filepath=d+'low.blend')
