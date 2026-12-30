# TH_Stair.fbx, three faults (R1234): the gold ring round the crown platform was inside out (its under face, baked black,
# lay on the stone's own height and its top was not drawn), the last step's top lay on the platform's, and at the
# two back corners of the balustrade a second, lower post stood 20 cm inside the corner's own, its sides on the same planes.
#   blender -b --factory-startup --python fix_th_stair.py -- <the stair as th_build.py wrote it> <out>
# The file is read and written element by element: everything else keeps its bytes' values.
import bpy,sys,os,math,array,collections
sys.path.insert(0,os.path.join(bpy.utils.resource_path('LOCAL'),'scripts','addons_core'))
from io_scene_fbx import parse_fbx,encode_bin
src,dst=sys.argv[sys.argv.index('--')+1:][:2]
root,ver=parse_fbx.parse(src)
class N:
    def __init__(s,e): s.id=e.id; s.t=[chr(t) if isinstance(t,int) else t.decode() if isinstance(t,bytes) else t for t in e.props_type]; s.p=list(e.props); s.c=[N(x) for x in e.elems]
    def get(s,i): return next(x for x in s.c if x.id==i)
    def all(s,i): return [x for x in s.c if x.id==i]
rootn=[N(e) for e in root.elems]
objs=next(e for e in rootn if e.id==b'Objects')
geo={g.p[1].split(b'\0')[0].decode():g for g in objs.all(b'Geometry')}
print('GEO',list(geo))
stone=geo['SM_Stair.001']; gold=geo['SM_StairGold.001']
def verts(g): v=g.get(b'Vertices').p[0]; return [tuple(v[i:i+3]) for i in range(0,len(v),3)]
def polys(g):
    out=[];cur=[]
    for k,i in enumerate(g.get(b'PolygonVertexIndex').p[0]):
        cur.append((k,i if i>=0 else ~i))
        if i<0: out.append(cur);cur=[]
    return out
def box(vs): return [min(v[i] for v in vs) for i in range(3)],[max(v[i] for v in vs) for i in range(3)]
for n,g in (('stone',stone),('gold',gold)): print('BOX',n,box(verts(g)))
def layers(g):
    r=[]
    for l in g.c:
        if l.id==b'LayerElementNormal': r.append((l,b'Normals',b'NormalsIndex',3))
        elif l.id==b'LayerElementColor': r.append((l,b'Colors',b'ColorIndex',4))
        elif l.id==b'LayerElementUV': r.append((l,b'UV',b'UVIndex',2))
        elif l.id in (b'LayerElementTangent',b'LayerElementBinormal'): raise SystemExit('tangents')
    return r
def corner(g,l,k):
    e,d,ix,n=l; i=e.get(ix).p[0][k]; return tuple(e.get(d).p[0][i*n:i*n+n])
def normal(V,p):
    n=[0,0,0]
    for a in range(len(p)):
        u,v=V[p[a][1]],V[p[(a+1)%len(p)][1]]
        n[0]+=(u[1]-v[1])*(u[2]+v[2]); n[1]+=(u[2]-v[2])*(u[0]+v[0]); n[2]+=(u[0]-v[0])*(u[1]+v[1])
    m=math.sqrt(sum(x*x for x in n)) or 1; return [x/m for x in n],m/2
# rebuild a geometry from polygons given as lists of (source corner, vertex, {layer: value} overrides)
def rebuild(g,new,smooth):
    L=layers(g); old=g.get(b'PolygonVertexIndex').p[0]
    # old edges by their two vertices, so the edge list can be written again
    start={};
    for p in polys(g):
        for a in range(len(p)): start[p[a][0]]=(p[a][1],p[(a+1)%len(p)][1])
    want=[tuple(sorted(start[k])) for k in g.get(b'Edges').p[0]]
    pvi=[];at={}
    idx=[[] for _ in L]; add=[[] for _ in L]; known=[{} for _ in L]
    count=[len(l[0].get(l[1]).p[0])//l[3] for l in L]
    for p in new:
        base=len(pvi)
        for a,(k,v,ov) in enumerate(p):
            pvi.append(v if a<len(p)-1 else ~v)
            at.setdefault(tuple(sorted((v,p[(a+1)%len(p)][1]))),base+a)
            for j,l in enumerate(L):
                if j in ov:
                    val=ov[j]
                    if val not in known[j]: known[j][val]=count[j]+len(add[j])//l[3]; add[j]+=val
                    idx[j].append(known[j][val])
                else: idx[j].append(l[0].get(l[2]).p[0][k])
    g.get(b'PolygonVertexIndex').p[0]=array.array('i',pvi)
    g.get(b'Edges').p[0]=array.array('i',[at[e] for e in want if e in at])
    for j,l in enumerate(L):
        l[0].get(l[2]).p[0]=array.array('i',idx[j])
        if add[j]: d=l[0].get(l[1]); d.p[0]=array.array('d',list(d.p[0])+add[j])
    g.get(b'LayerElementSmoothing').get(b'Smoothing').p[0]=array.array('i',smooth)
    print('REBUILT',g.p[1][:20],'polys',len(new),'corners',len(pvi),'edges',len(g.get(b'Edges').p[0]),'of',len(want))
up=1 if box(verts(stone))[1][1]>20 or box(verts(stone))[1][1]>2000 else 2
print('AXIS up',up)
def run():
    global stone,gold
    s=box(verts(stone)); unit=(s[1][0]-s[0][0])/14.6
    SV,GV=verts(stone),verts(gold); SP,GP=polys(stone),polys(gold)
    # frame: x, along (toward the throne), z up, in metres
    import itertools
    def F(v): return (v[0]/unit,v[AL]/unit*SG,v[UP]/unit)
    ext=[ (s[1][i]-s[0][i])/unit for i in range(3)]; print('EXT',ext,'unit',unit)
    UP=min((1,2),key=lambda i:abs(ext[i]-7.28)); AL=3-UP
    SG=1 if abs(s[1][AL]/unit-47.02)<.1 else -1
    print('UP',UP,'AL',AL,'SG',SG)
    # 1. the last step's top under the platform's: the island 12.48 m wide, z 37.98 .. 39.09 along
    par=list(range(len(SV)))
    def find(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for p in SP:
        for a in range(1,len(p)): par[find(p[0][1])]=find(p[a][1])
    isl=collections.defaultdict(list)
    for i,v in enumerate(SV): isl[find(i)].append(F(v))
    # 3. the balustrade's back corners: the lower post (1.2 m, at 46.02 along) inside the corner's (1.3 m, at 45.82), and its ball
    def spare(vs,up,size):
        a,b=box(vs); return abs(abs(a[0]+b[0])/2-6.7)<.01 and abs((a[1]+b[1])/2-46.02)<.01 and abs((a[2]+b[2])/2-up)<.01 and abs(b[0]-a[0]-size)<.02
    posts=set(r for r,vs in isl.items() if spare(vs,5.802,.69)); assert len(posts)==2,len(posts)
    step=[r for r,vs in isl.items() if abs(box(vs)[0][0]+6.24)<.01 and abs(box(vs)[1][2]-5.202)<.001 and abs(box(vs)[1][1]-39.09)<.02]
    print('STEP islands',len(step)); assert len(step)==1
    smooth=list(stone.get(b'LayerElementSmoothing').get(b'Smoothing').p[0]); keep=[];ks=[];cut=0;area=0;gone=0
    L=layers(stone); ci=next(i for i,l in enumerate(L) if l[0].id==b'LayerElementColor')
    for p,sm in zip(SP,smooth):
        pts=[F(SV[v]) for k,v in p]; n,a=normal(SV,p)
        if find(p[0][1]) in posts: gone+=1; continue
        if find(p[0][1])==step[0] and all(abs(q[2]-5.202)<1e-3 for q in pts):
            cut+=1; area+=a/unit/unit; last=corner(stone,L[ci],p[0][0]); continue
        keep.append([(k,v,{}) for k,v in p]); ks.append(sm)
    print('POST faces',gone); print('CUT step top faces',cut,'area',round(area,2),'its colour',last)
    # the platform's top at a place: colour's alpha and the baked channels, from the corner values of the stone square there
    tops=[]
    for p in SP:
        if find(p[0][1])==step[0]: continue
        pts=[F(SV[v]) for k,v in p]
        if len(p)==4 and all(abs(q[2]-5.202)<1e-3 for q in pts) and min(q[1] for q in pts)>38 : tops.append((p,pts))
    def light(x,y):
        best=None
        for p,pts in tops:
            x0,x1=min(q[0] for q in pts),max(q[0] for q in pts); y0,y1=min(q[1] for q in pts),max(q[1] for q in pts)
            if x0-1e-4<=x<=x1+1e-4 and y0-1e-4<=y<=y1+1e-4:
                w=[(1-abs(x-q[0])/(x1-x0))*(1-abs(y-q[1])/(y1-y0)) for q in pts]; t=sum(w)
                out={}
                for j,l in enumerate(L):
                    vals=[corner(stone,l,k) for k,v in p]
                    out[l[0].get(b'Name').p[0]]=tuple(sum(a*b[i] for a,b in zip(w,vals))/t for i in range(l[3]))
                return out
        raise SystemExit('no stone at %s %s'%(x,y))
    # 2. the ring
    G=layers(gold); smooth=list(gold.get(b'LayerElementSmoothing').get(b'Smoothing').p[0]); new=[];ns=[];caps=0;turned=0
    names=[l[0].get(b'Name').p[0] for l in G]; col=names.index(b'Col')
    ring=[]; gpar=list(range(len(GV))); gisl=collections.defaultdict(list); gone=0
    def gfind(a):
        while gpar[a]!=a: gpar[a]=gpar[gpar[a]]; a=gpar[a]
        return a
    for p in GP:
        for a in range(1,len(p)): gpar[gfind(p[0][1])]=gfind(p[a][1])
    for i,v in enumerate(GV): gisl[gfind(i)].append(F(v))
    balls=set(r for r,vs in gisl.items() if spare(vs,6.662,.4)); assert len(balls)==2,len(balls)
    for p,sm in zip(GP,smooth):
        if gfind(p[0][1]) in balls: gone+=1; continue
        pts=[F(GV[v]) for k,v in p]
        if not all(abs(math.hypot(q[0],q[1]-41.32)-2.15)<.1501 and 5.2<q[2]<5.24 for q in pts): new.append([(k,v,{}) for k,v in p]);ns.append(sm);continue
        if len(p)>8: caps+=1; continue
        turned+=1; poly=[]
        for k,v in reversed(p):
            q=F(GV[v]); at=light(q[0],q[1]); ov={}
            for j,l in enumerate(G):
                if l[0].id==b'LayerElementNormal': ov[j]=tuple(-c for c in corner(gold,l,k))
                elif j==col: ov[j]=corner(gold,l,k)[:3]+(at[b'Col'][3],)
                elif names[j]!=b'UV0': ov[j]=at[names[j]]
            poly.append((k,v,ov))
        new.append(poly); ns.append(sm); ring.append(poly)
    print('BALL faces',gone); print('RING caps taken out',caps,'faces turned',turned); assert caps==2 and turned==132
    print('SAMPLE',{names[j]:tuple(round(x,3) for x in val) for j,val in ring[0][0][2].items()})
    rebuild(stone,keep,ks); rebuild(gold,new,ns)
run()
add={'B':'add_bool','C':'add_char','Z':'add_int8','Y':'add_int16','I':'add_int32','L':'add_int64','F':'add_float32','D':'add_float64','R':'add_bytes','S':'add_string',
     'i':'add_int32_array','l':'add_int64_array','f':'add_float32_array','d':'add_float64_array','b':'add_bool_array','c':'add_byte_array'}
from io_scene_fbx import data_types as DT
want_code={'i':DT.ARRAY_INT32,'l':DT.ARRAY_INT64,'f':DT.ARRAY_FLOAT32,'d':DT.ARRAY_FLOAT64,'b':DT.ARRAY_BOOL,'c':DT.ARRAY_BYTE}
def out(n,parent):
    e=encode_bin.FBXElem(n.id)
    for t,p in zip(n.t,n.p):
        if t in want_code and p.typecode!=want_code[t]: p=array.array(want_code[t],p)
        getattr(e,add[t])(p)
    parent.elems.append(e)
    for c in n.c: out(c,e)
R=encode_bin.FBXElem(b'')
for n in rootn: out(n,R)
encode_bin.write(dst,R,ver)
print('WROTE',os.path.getsize(src),os.path.getsize(dst))
