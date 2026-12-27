"""charts by the way the skin faces, unwrapped, the face denser, packed"""
import sys,time,heapq,numpy as np; S=sys.argv[sys.argv.index('--')+1]; sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226'); sys.dont_write_bytecode=True
D=__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'; sys.path.insert(0,D)
import bpy,bmesh; import rm_anim_lib as L
t0=time.time(); log=lambda *a:print('%.0fs'%(time.time()-t0),*a,flush=True)
bpy.ops.wm.open_mainfile(filepath=S+'/work/tiger_mesh.blend')
ob=bpy.data.objects['Tiger']; me=ob.data; P=L.vco(me); skin,part,jaw=L.mouth_parts(me); names=[g.name for g in ob.vertex_groups]; W=np.zeros((len(P),len(names)))
for v in me.vertices:
    for g in v.groups: W[v.index,g.group]=g.weight
col={n:i for i,n in enumerate(names)}
fs=[p.index for p in me.polygons if part[p.index]==0]; F=np.array([me.polygons[i].vertices[:] for i in fs]); C=P[F].mean(1); nr=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); A=np.linalg.norm(nr,axis=1)/2; Nn=nr/(2*A[:,None])
w=W[F].mean(1); g=lambda *n:sum(w[:,col[k]] for k in n)
x,y,zc=C.T
# classes: 0 trunk, 1 face, 2 ears, 3 ruff and neck front, 4.. legs by limb, 8.. paws, 12 tail
cls=np.zeros(len(F),int); edge=np.where(x>0,-1.285,-1.385)
cls[(y<edge)&(zc>.95)]=1; cls[(y>=edge)&(y<-1.06)&(zc>.78)&(np.hypot(x,zc-1.40)>-1)&((Nn[:,2]<.75))&(zc<1.56)]=3; cls[g('ear_l','ear_r')>.45]=2
for k,(a,b) in enumerate((('upperarm_l','forearm_l'),('upperarm_r','forearm_r'),('thigh_l','shin_l'),('thigh_r','shin_r'))):
    s='_'+a[-1]; paws=('hand','finger') if k<2 else ('foot','toe'); m=(zc<.66)&(g(a,b,*(q+s for q in paws))>.5)&(x*(1 if s=='_l' else -1)>0); cls[m]=4+k; cls[m&(zc<.20)]=8+k
cls[(y>1.27)&(zc>.95)]=12
eyes=[((.153,-1.607,1.432),(.40,-.915,-.05)),((-.131,-1.558,1.440),(-.54,-.84,-.03))]          # the eyes and the nose get texels of their own
for k,(e,d) in enumerate(eyes): cls[(np.linalg.norm(C-np.array(e),axis=1)<.082)&(Nn@np.array(d)>-.1)]=13+k
cls[(y<-1.62)&(np.abs(x+.0)<.13)&(zc>1.17)&(zc<1.335)&(Nn[:,1]<-.15)]=15
DENS={13:3.4,14:3.4,15:2.3,0:1,1:1.75,2:1.2,3:1.2,12:1.05}; dens=np.array([DENS.get(c,1.0 if c<8 else 1.25) for c in cls])
K={13:1,14:1,15:1,0:14,1:7,2:6,3:12,4:4,5:4,6:4,7:4,8:6,9:6,10:6,11:6,12:3}
# neighbours
ek={}; nb=[[] for _ in F]
for i,t in enumerate(F):
    for a in range(3):
        k=(min(t[a],t[(a+1)%3]),max(t[a],t[(a+1)%3]))
        if k in ek: j=ek[k]; nb[i].append(j); nb[j].append(i)
        else: ek[k]=i
rng=np.random.default_rng(4); lab=-np.ones(len(F),int); base=0
for c in range(16):
    idx=np.flatnonzero(cls==c)
    if not len(idx): continue
    n=K[c]; seeds=[int(rng.choice(idx))]; X=np.c_[C[idx]*2.2,Nn[idx]]                 # far apart in place and facing
    for _ in range(n-1): d=np.min([np.linalg.norm(X-np.r_[C[s]*2.2,Nn[s]],axis=1) for s in seeds],0); seeds.append(int(idx[d.argmax()]))
    ax=[Nn[s] for s in seeds]; ce=[C[s] for s in seeds]
    for it in range(14):
        l={}; h=[(0.0,s,q) for q,s in enumerate(seeds)]; heapq.heapify(h)
        while h:
            e,i,q=heapq.heappop(h)
            if i in l: continue
            l[i]=q
            for j in nb[i]:
                if j not in l and cls[j]==c: heapq.heappush(h,(e*.35+(1-Nn[j]@ax[q])+.10*np.linalg.norm(C[j]-ce[q]),j,q))
        L_=np.array([l.get(i,-1) for i in idx]); seeds=[]
        for q in range(n):
            m=idx[L_==q]
            if len(m)==0: d=(1-(Nn[idx]*np.array(ax)[np.maximum(L_,0)]).sum(1)); seeds.append(int(idx[d.argmax()])); ax[q]=Nn[seeds[-1]]; ce[q]=C[seeds[-1]]; continue
            v=(Nn[m]*A[m][:,None]).sum(0); ax[q]=v/np.linalg.norm(v); ce[q]=(C[m]*A[m][:,None]).sum(0)/A[m].sum(); seeds.append(int(m[((1-Nn[m]@ax[q])+.15*np.linalg.norm(C[m]-ce[q],axis=1)).argmin()]))
    lab[idx]=np.where(L_>=0,base+L_,-1); base+=n
# faces never reached (islands of a class) join a neighbour; ragged borders evened
for _ in range(60):
    ch=0
    for i in range(len(F)):
        ls=[lab[j] for j in nb[i]]
        if lab[i]<0:
            q=[l for l in ls if l>=0]
            if q: lab[i]=q[0]; ch+=1
        else:
            for l in set(ls):
                if l>=0 and l!=lab[i] and ls.count(l)>=2: lab[i]=l; ch+=1; break
    if not ch: break
# every chart one piece
def comps():
    s=-np.ones(len(F),int); n=0
    for i in range(len(F)):
        if s[i]>=0: continue
        st=[i]; s[i]=n
        while st:
            a=st.pop()
            for j in nb[a]:
                if s[j]<0 and lab[j]==lab[a]: s[j]=n; st.append(j)
        n+=1
    return s,n
for _ in range(6):
    s,n=comps(); cnt=np.bincount(s)
    for q in np.flatnonzero(cnt<30):
        m=np.flatnonzero(s==q); o=[lab[j] for i in m for j in nb[i] if s[j]!=q]
        if o: lab[m]=max(set(o),key=o.count)
s,n=comps(); lab=s; log('charts',n,'smallest',np.bincount(lab).min())
bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); fl=np.full(len(me.polygons),-1); fl[fs]=lab
uvl=bm.loops.layers.uv.get('UVMap') or bm.loops.layers.uv.new('UVMap')
for e in bm.edges: q=[fl[f.index] for f in e.link_faces]; e.seam=bool(len(q)!=2 or q[0]!=q[1])
for f in bm.faces: f.select=bool(fl[f.index]>=0)
bm.to_mesh(me); bm.free(); me.uv_layers.active=me.uv_layers['UVMap']
L.activate(ob); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_mode(type='FACE')
bpy.ops.object.mode_set(mode='OBJECT'); me.polygons.foreach_set('select',fl>=0); bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.uv.unwrap(method='MINIMUM_STRETCH',margin=0.0,fill_holes=False,no_flip=True,iterations=60); bpy.ops.object.mode_set(mode='OBJECT')
# each chart at its own density: metres to uv
U=np.empty(len(me.loops)*2); me.uv_layers['UVMap'].data.foreach_get('uv',U); U=U.reshape(-1,2); LP=np.array([me.polygons[i].loop_indices[:] for i in fs]); u=U[LP]
ar=((u[:,1,0]-u[:,0,0])*(u[:,2,1]-u[:,0,1])-(u[:,2,0]-u[:,0,0])*(u[:,1,1]-u[:,0,1]))/2
for q in range(n):
    m=lab==q; k=np.sqrt(A[m].sum()/max(np.abs(ar[m]).sum(),1e-12))*np.average(dens[m],weights=A[m])
    c0=u[m].reshape(-1,2).mean(0); U[LP[m]]=(u[m]-c0)*k*.1+[.02*q,0]
me.uv_layers['UVMap'].data.foreach_set('uv',U.ravel())
import pack; Hc=512; Wc=int(Hc*L.SKIN_UV); T=[U[LP[lab==q]] for q in range(n)]; sc,pl=pack.pack(T,Wc,Hc,gap=2,log=log)
for q in range(n):
    t,dx,dy=pl[q]; m=LP[lab==q].ravel(); m=np.unique(m); R=np.array([[np.cos(t),-np.sin(t)],[np.sin(t),np.cos(t)]]); U[m]=(U[m]*sc@R.T+[dx,dy])/Hc
fsm=fl>=0
U2=np.empty(len(me.loops)*2)
me.uv_layers['UVMap'].data.foreach_set('uv',U.ravel()); L.palette_uvs(me,part,half_width=.35)
me.uv_layers['UVMap'].data.foreach_get('uv',U2); U=U2.reshape(-1,2); u=U[LP]; ar=((u[:,1,0]-u[:,0,0])*(u[:,2,1]-u[:,0,1])-(u[:,2,0]-u[:,0,0])*(u[:,1,1]-u[:,0,1]))/2
e3=lambda q:np.linalg.norm(P[F[:,(q+1)%3]]-P[F[:,q]],axis=1); eu=lambda q:np.linalg.norm(u[:,(q+1)%3]-u[:,q],axis=1); r=np.stack([eu(q)/np.maximum(e3(q),1e-9) for q in range(3)],1)
bad=L.uv_overlaps(me,fsm); log('uv used %.1f%%'%(100*np.abs(ar).sum()),'overlapping faces',int(bad.sum()),'flipped',int((ar<0).sum()),'stretch (longest/shortest scale in a face) median %.2f 99%% %.2f'%(np.median(r.max(1)/r.min(1)),np.quantile(r.max(1)/r.min(1),.99)))
tx=np.sqrt(np.abs(ar)/A)*2048
for c in range(16): log('class',c,'texel %.2f mm'%(1000/np.average(tx[cls==c],weights=A[cls==c])))
np.savez(S+'/work/uv.npz',lab=lab,cls=cls,fs=np.array(fs))
bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=S+'/work/tiger_uv.blend')
