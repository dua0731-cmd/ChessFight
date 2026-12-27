# Gathers every still part of the hall as triangles: the approved scene's parts plus the game's own later additions.
# out: hall_raw.npz  P (T,3,3) N (T,3,3) in Unity axes, UV (T,3,2), M material id, S source object id, I slab/piece seed, G grain (T,3,3)
import bpy, json, numpy as np, re, sys
MOCK=__import__('os').environ['LOOK3_SCENE']
bpy.ops.wm.open_mainfile(filepath=MOCK)
dg=bpy.context.evaluated_depsgraph_get()
mats=[]; objs=[]; out=dict(P=[],N=[],UV=[],M=[],S=[],I=[],G=[])
def mid(n):
    if n not in mats: mats.append(n)
    return mats.index(n)
def put(name,P,N,UV,M,I=None,G=None):
    t=len(P); objs.append(name); out['P'].append(P.astype('f4')); out['N'].append(N.astype('f4')); out['UV'].append(UV.astype('f4')); out['M'].append(M.astype('i2')); out['S'].append(np.full(t,len(objs)-1,'i4'))
    out['I'].append(np.zeros(t,'f4') if I is None else I.astype('f4')); out['G'].append(np.zeros((t,3,3),'f4') if G is None else G.astype('f4'))
def soup(o):
    e=o.evaluated_get(dg); me=e.to_mesh(); me.calc_loop_triangles(); t=len(me.loop_triangles); L=np.empty(t*3,'i4'); me.loop_triangles.foreach_get('loops',L); mi=np.empty(t,'i4'); me.loop_triangles.foreach_get('material_index',mi)
    nl=len(me.loops); vi=np.empty(nl,'i4'); me.loops.foreach_get('vertex_index',vi); co=np.empty(len(me.vertices)*3,'f4'); me.vertices.foreach_get('co',co); co=co.reshape(-1,3); cn=np.empty(nl*3,'f4'); me.corner_normals.foreach_get('vector',cn); cn=cn.reshape(-1,3)
    M4=np.array(o.matrix_world); R=M4[:3,:3]; Ni=np.linalg.inv(R).T; P=(co[vi[L]]@R.T+M4[:3,3]).reshape(-1,3,3); N=(cn[L]@Ni.T); N/=np.linalg.norm(N,axis=1,keepdims=True)+1e-20; N=N.reshape(-1,3,3)
    UV=np.zeros((nl,2),'f4')
    if me.uv_layers.active: me.uv_layers.active.data.foreach_get('uv',UV.ravel()) if False else None; 
    if me.uv_layers.active:
        u=np.empty(nl*2,'f4'); me.uv_layers.active.data.foreach_get('uv',u); UV=u.reshape(-1,2)
    I=None; G=None
    if 'iid' in me.attributes: a=np.empty(len(me.vertices),'f4'); me.attributes['iid'].data.foreach_get('value',a); I=a[vi[L]].reshape(-1,3)[:,0]
    if 'grain' in me.attributes: a=np.empty(len(me.vertices)*3,'f4'); me.attributes['grain'].data.foreach_get('vector',a); G=a.reshape(-1,3)[vi[L]].reshape(-1,3,3)
    names=[s.material.name if s.material else 'M3_Stone' for s in o.material_slots] or ['M3_Stone']; ids=np.array([mid(n) for n in names]); m=ids[np.clip(mi,0,len(ids)-1)]
    if np.linalg.det(R)<0: P=P[:,::-1]; N=N[:,::-1]; UVt=UV[L].reshape(-1,3,2)[:,::-1]; G=None if G is None else G[:,::-1]
    else: UVt=UV[L].reshape(-1,3,2)
    e.to_mesh_clear()
    # Blender (x,y,z) -> Unity (x,z,y): the mirror turns the winding, so two corners swap
    s=[0,2,1]; return P[...,s][:,s],N[...,s][:,s],UVt[:,s],m,I,(None if G is None else G[:,s])
SKIP_COL={'Pawns','LookDev','B5_RoyalDais_glass'}
def skip(o):
    n=o.name
    if o.users_collection[0].name in SKIP_COL: return True
    if '_roll' in n or 'Glass_square' in n or n.startswith(('Chandelier_','Hub_chandelier','Lower_floor','Royal dais tower','RoyalStair_light','Pawn','Knight.','Queen.','Rook')) or n in('Knight','Queen','Rook','Balcony portal'): return True
    return False
sys.path.insert(0,__import__('os').environ['LOOK3_WORK']); sys.dont_write_bytecode=True; import south_end; south_end.build(); south_end.north(); bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get()
rail=None
def hole(r):
    """the dome opens where the barrel over the gate begins: triangles on its edge are cut small, the ones inside go"""
    P,N,UV,M,I,G=r
    for _ in range(4):
        c=(P[...,2]>100)&south_end.opening(P[...,0],P[...,1]); k=c.sum(1); mid=(P[:,:,:]+np.roll(P,-1,1))/2; km=((mid[...,2]>100)&south_end.opening(mid[...,0],mid[...,1])).sum(1); e=((k>0)&(k<3))|((k==0)&(km>0))|((k==3)&(km<3)); e&=np.linalg.norm(P-np.roll(P,1,1),axis=2).max(1)>.12
        if not e.any(): break
        def four(X): a,b,c_=X[e][:,0],X[e][:,1],X[e][:,2]; ab,bc,ca=(a+b)/2,(b+c_)/2,(c_+a)/2; return np.concatenate([X[~e]]+[np.stack(t,1) for t in((a,ab,ca),(ab,b,bc),(ca,bc,c_),(ab,bc,ca))])
        M=np.concatenate([M[~e]]+[M[e]]*4); P,N,UV=four(P),four(N),four(UV)
    c=P.mean(1); k=~((c[:,2]>100)&south_end.opening(c[:,0],c[:,1])); return P[k],N[k],UV[k],M[k],None,None
for o in sorted(bpy.data.objects,key=lambda o:o.name):
    if o.type!='MESH' or o.hide_render or skip(o): continue
    r=soup(o)
    if len(r[0])==0: continue
    if o.name=='Balustrades': rail=r; continue
    if o.name.startswith(('Dome_glass','Dome_mullions','Lamella')): r=hole(r)
    put(o.name,*r)
# ---- the game's own parts
F=__import__('os').environ['LOOK3_MAP']; B=np.memmap(F+'.bin',dtype=np.uint8,mode='r'); d=json.load(open(F+'.json',encoding='utf8'))
def game(o):
    m=d['meshes'][o['mesh']]; n=m['v']; at=m['at']; V=np.frombuffer(B[at:at+n*12],'<f4').reshape(-1,3); at+=n*12; N=None; U=np.zeros((n,2),'f4')
    if m['nor']: N=np.frombuffer(B[at:at+n*12],'<f4').reshape(-1,3); at+=n*12
    if m['uv']: U=np.frombuffer(B[at:at+n*8],'<f4').reshape(-1,2); at+=n*8
    M4=np.array(o['m']).reshape(4,4); R=M4[:3,:3]; W=V@R.T+M4[:3,3]; Ni=np.linalg.inv(R).T; Ps=[];Ns=[];Us=[];Ms=[]
    for s,b in enumerate(m['subs']):
        if b['kind']!='Triangles' or not b['count']: continue
        ix=np.frombuffer(B[b['at']:b['at']+b['count']*4],'<i4').reshape(-1,3); q=o['mats'][min(s,len(o['mats'])-1)]; p=W[ix]; fn=np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0])
        nn=(N[ix]@Ni.T) if N is not None else np.repeat(fn[:,None],3,1); nn=nn/(np.linalg.norm(nn,axis=2,keepdims=True)+1e-20)
        if np.linalg.det(R)<0: p=p[:,::-1]; nn=nn[:,::-1]
        Ps.append(p);Ns.append(nn);Us.append(U[ix]);Ms+= [d['mats'][q]['n']]*len(ix)
    return np.concatenate(Ps),np.concatenate(Ns),np.concatenate(Us),Ms
def gm(n):
    if n.startswith('Figure LDBA') or 'gilding' in n: return 'M3_Gold'
    return {'PR_PalaceStone':'M3_Stone','Royal stair Marble':'M3_StepMarble','Hall carpet':'M3_Carpet','Hall ceiling web (limestone, deeper)':'M3_Rib','Window bars (matte silver)':'M3_Mullion','Hall ceiling pane':'M3_Pane','PR_FloorMoulding':'M3_Stone','PR_DaisTowerTrim':'M3_Stone','BoardDark':'M3_Iron','Trim_Black':'M3_Iron'}.get(n,'M3_Iron' if n.startswith('Figure L8F9199') else 'X_'+n)
SMOOTH=re.compile(r'HallV15_B3_Spiral__.*\(smooth\)')
gr=None; seen={}
for o in d['objects']:
    n=o['n']; p=o['p']
    if 'Section court' in p or o['off']: continue
    if n=='HallV15_Balustrades': gr=game(o); continue
    ok=False; ghost=False
    if n in('Spiral foot','Landing parapet','Landing parapet gilding','Hall floor (respawn)','Gold line','Ceiling mount','Gold fillet') or n.startswith(('Spiral foot moulding','Hammer_Beam','Hammer_Col','Hammer_Hanger','Wind vent ledge','Wind vent console')) or n=='HallV15_Royal dais tower (arch)': ok=True
    if 'Masonry' in n: ok=True
    if SMOOTH.match(n): ok=True; ghost=True
    if not ok: continue
    P,N,U,Mn=game(o)
    if n.startswith('Hall end walls') or n.startswith('Hall attic'):   # the approved roof runs over the foyer: only the north's closing walls stay
        k=P.mean(1)[:,2]>100; P,N,U=P[k],N[k],U[k]; Mn=[x for x,q in zip(Mn,k) if q]
        if len(P)==0: continue
    m=np.array([mid(('GHOST_' if ghost else '')+gm(x)) for x in Mn]); seen[re.sub(r'\d+','#',n)]=seen.get(re.sub(r'\d+','#',n),0)+len(P); put('game:'+n,P,N,U,m)
print('@@ game parts',seen)
# ---- the walnut rails: what the game still has of them, and the approved picture's own on the stair
P,N,U,m,I,G=rail; c=P.mean(1); key=lambda c: set(map(tuple,np.round(c*50).astype(int)))
gk=key(gr[0].mean(1)); rk_=np.round(c*50).astype(int); inside=np.array([tuple(x) in gk for x in rk_]); stair=(np.abs(c[:,0])<8.75)&(c[:,2]>13.2)&(c[:,2]<51.75)&(c[:,1]<10.8)
print('@@ rails mock',len(P),'game',len(gr[0]),'matched',int(inside.sum()),'stair',int((stair&~inside).sum()))
# the game's rails are the same rails with fewer sides here and there: keep every approved face that has one of them close by
g=gr[0]; w=np.random.default_rng(3).random((len(g),40,2)); f=w.sum(2)>1; w[f]=1-w[f]; q=g[:,None,0]+w[...,:1]*(g[:,None,1]-g[:,None,0])+w[...,1:]*(g[:,None,2]-g[:,None,0]); q=np.concatenate([q.reshape(-1,3),g.reshape(-1,3)])
vx=lambda a: np.floor(a/.16).astype(int); base=np.unique(vx(q),axis=0); vox=set()
for dx in(-1,0,1):
    for dy in(-1,0,1):
        for dz in(-1,0,1): vox|=set(map(tuple,base+np.array([dx,dy,dz])))
close=np.array([tuple(x) in vox for x in vx(c)]); near=inside|stair|close; print('@@ rails kept',int(near.sum()),'close',int((close&~inside&~stair).sum()),'left out',int((~near).sum()))
put('Balustrades',P[near],N[near],U[near],m[near],I[near],G[near])
R={k:np.concatenate(v) for k,v in out.items()}
np.savez((__import__('os').environ['LOOK3_WORK']+'hall_raw.npz'),**R); json.dump(dict(mats=mats,objs=objs),open((__import__('os').environ['LOOK3_WORK']+'hall_raw.json'),'w'))
T=len(R['P']); print('@@ triangles',T,'objects',len(objs))
for i,n in enumerate(mats): print('@@  ',n,int((R['M']==i).sum()))
fn=np.cross(R['P'][:,1]-R['P'][:,0],R['P'][:,2]-R['P'][:,0]); dot=(fn*R['N'].mean(1)).sum(1); print('@@ winding against normals',int((dot<0).sum()),'area total',round(float(np.linalg.norm(fn,axis=1).sum()/2)))
