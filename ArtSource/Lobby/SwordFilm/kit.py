# What both sword films share (R1146): the board and its room, the pieces' bodies, the game's effects worked out here, the light, the camera and the render.
# A film (fight.py, fight2.py) sets these, runs this file in its own names, adds its story and calls shoot():
#   FILM  the module with its times, poses and camera   SKIP  board squares (i, j) it draws itself, and 'near': no towers on the camera's side, for one that goes behind them   LIFT(piece, t)  how far a sword has left the hand, upwards
import bpy, sys, math, os
from mathutils import Vector, Matrix, Euler
HERE=os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--python')+1])).replace('\\','/'); ROOT=os.path.abspath(HERE+'/../../..').replace('\\','/'); R=ROOT+'/Assets/Resources/'; OUT=os.environ['SWORDFILM_OUT']
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
bpy.ops.wm.read_factory_settings(use_empty=True)
U=lambda x,y,z: Vector((x,z,y))        # Unity metres -> Blender
hexc=lambda h:[(int(h[i:i+2],16)/255)**2.2 for i in(1,3,5)]+[1]
def mat(name,col='#888888',rough=.5,metal=0,tex=None,scale=1,emit=0,tint=None):
    m=bpy.data.materials.new(name); m.use_nodes=True; n=m.node_tree; b=n.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value=hexc(col); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metal
    if tex:
        t=n.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(tex,check_existing=True); out=t.outputs[0]
        if tint:
            x=n.nodes.new('ShaderNodeMix'); x.data_type='RGBA'; x.blend_type='MULTIPLY'; x.inputs[0].default_value=1
            n.links.new(out,x.inputs[6]); x.inputs[7].default_value=hexc(tint); out=x.outputs[2]
        n.links.new(out,b.inputs['Base Color'])
        if emit: n.links.new(out,b.inputs['Emission Color'])
    if emit:
        if not tex: b.inputs['Emission Color'].default_value=hexc(col)
        b.inputs['Emission Strength'].default_value=emit
    return m
K=R+'SwordFightMap/'
oak=mat('oak',rough=.45,tex=K+'T_SF_Oak.png'); wal=mat('wal',rough=.45,tex=K+'T_SF_Walnut.png'); brass=mat('brass','#b98a45',.3,1)
cache={}
RIM=mat('rim',rough=.28); _n=RIM.node_tree; _t=_n.nodes.new('ShaderNodeTexImage'); _t.image=bpy.data.images.load(K+'T_SF_Walnut.png',check_existing=True); _t.projection='BOX'; _t.projection_blend=.2
_c=_n.nodes.new('ShaderNodeNewGeometry'); _g=_n.nodes.new('ShaderNodeMapping'); _g.inputs['Scale'].default_value=(.35,.35,.35); _n.links.new(_c.outputs['Position'],_g.inputs[0]); _n.links.new(_g.outputs[0],_t.inputs[0])
_x=_n.nodes.new('ShaderNodeMix'); _x.data_type='RGBA'; _x.blend_type='MULTIPLY'; _x.inputs[0].default_value=1; _x.inputs[7].default_value=(.42,.34,.30,1); _n.links.new(_t.outputs[0],_x.inputs[6]); _n.links.new(_x.outputs[2],_n.nodes['Principled BSDF'].inputs['Base Color'])
def load(path,m=None):
    """meshes joined at the world's zero, their transform applied"""
    key=(path,m.name if m else '')
    if key in cache: return cache[key]
    before=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=path); new=[o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update(); meshes=[]
    for o in new:
        if o.type!='MESH': continue
        d=o.data.copy(); d.transform(o.matrix_world)
        if o.matrix_world.determinant()<0: d.flip_normals()
        if m: d.materials.clear(); d.materials.append(m)
        meshes.append(d)
    for o in new: bpy.data.objects.remove(o)
    cache[key]=meshes
    p=[v.co for d in meshes for v in d.vertices]
    print('SIZE',os.path.basename(path),[round(min(c[i] for c in p),2) for i in range(3)],[round(max(c[i] for c in p),2) for i in range(3)],[x.name for d in meshes for x in d.materials][:6])
    return meshes
def put(path,at,yaw=0,m=None,scale=(1,1,1),rot=None,height=None):
    ms=load(path,m)
    if height:
        p=[v.co.z for d in ms for v in d.vertices]; f=height/(max(p)-min(p)); scale=(f,f,f); at=at-Vector((0,0,min(p)*f))
    M=Matrix.Translation(at)@(rot if rot else Euler((0,0,-math.radians(yaw))).to_matrix().to_4x4())@Matrix.Diagonal((*scale,1))
    for d in ms:
        o=bpy.data.objects.new('o',d); o.matrix_world=M; bpy.context.collection.objects.link(o)
    return M
DESK=-6
drop=set(args[0].split(',')) if args and args[0]!='-' else set()
def square(i,j,at=None,rot=None):
    light=(i+j)%2==0
    put(K+('SF_Square_Light' if light else 'SF_Square_Dark')+'.fbx',at or U(-7+2*i,-.6,-7+2*j),90 if (i//2+j)%2 else 0,oak if light else wal,rot=rot)
FALL={(7,1):(-1.6,.35),(7,2):(-3.6,.9),(6,0):(-2.4,-.6),(7,0):(-5.0,1.4)}
fall='fall' in drop
for i in range(8):
    for j in range(8):
        if fall and (i,j) in FALL:
            dy,a=FALL[(i,j)]; square(i,j,U(-7+2*i+.4,-.6+dy,-7+2*j-.3),Euler((a,a*.7,.3)).to_matrix().to_4x4())
        elif (i,j) not in SKIP: square(i,j)
for n in range(8):
    c=-7+2*n
    for at,yaw,ij in((U(8,-.6,c),0,(7,n)),(U(-8,-.6,c),180,(0,n)),(U(c,-.6,8),-90,(n,7)),(U(c,-.6,-8),90,(n,0))):
        if fall and ij in FALL or ij in SKIP: continue
        put(K+'SF_Frame_2m.fbx',at,yaw,RIM)
for x in(-5,5):
    for z in(-5,5):
        if z>0 or 'near' not in SKIP: put(K+'SF_RookPedestal.fbx',U(x,0,z))
put(K+'SF_Desk.fbx',U(0,DESK-1,0),90)
for s,(x,z) in enumerate(((-6.2,-6.2),(6.2,-6.2),(-6.2,6.2),(6.2,6.2))): put(K+'SF_Prop_BookStack_'+'ABCD'[s]+'.fbx',U(x,DESK,z),0)
put(K+'SF_Prop_ChessClock.fbx',U(11,DESK,-11),-28.6)
lamp=put(K+'SF_Prop_Lamp.fbx',U(-12.5,DESK,10),110)
for s in(-1,1): put(K+'SF_Tray.fbx',U(s*12,DESK,.5),0)
put(K+'SF_Prop_Window.fbx',U(0,DESK-14,50),180)
NT=max(v.co.z for d in load(K+'SF_Prop_Window.fbx') for v in d.vertices)+DESK-14-1.2; print('NIGHT',NT)
# the night in the window
bpy.ops.mesh.primitive_plane_add(size=1,location=U(0,NT/2-15,50.6),rotation=(math.pi/2,0,0)); w=bpy.context.object; w.scale=(17,NT+30,1); w.data.materials.append(mat('night',tex=K+'T_SF_Night.png',emit=1.6))
# the two sides, their swords in hand
white='#fff2dc'; black='#5a4a42'; ST=R+'SwordFightStatues/'; SW=R+'SwordFightSwords/'
def piece(name,team,x,z):
    tint=white if team==0 else black; h={'King':2.0,'Queen':1.9,'Bishop':1.75,'Knight':1.65,'Rook':1.5}[name]
    if name=='Rook': put(K+'SF_Prop_Rook.fbx',U(x,0,z),0,oak if team==0 else wal,height=h)
    else: put(ST+name+'.fbx',U(x,0,z),0 if team==0 else 180,mat(name+str(team),rough=.35,tex=ST+name+'_Albedo.png',tint=tint),height=h)
    f=1 if team==0 else -1
    ms=load(SW+name+'.fbx'); p=[v.co for d in ms for v in d.vertices]; lo=[min(c[i] for c in p) for i in range(3)]; hi=[max(c[i] for c in p) for i in range(3)]
    ax=max(range(3),key=lambda i:hi[i]-lo[i]); size=1.35/(hi[ax]-lo[ax]); mid=Vector([(a+b)/2 for a,b in zip(lo,hi)])
    d=Vector((0,.62*f,.78)).normalized(); long_=Vector([1 if i==ax else 0 for i in range(3)])
    put(SW+name+'.fbx',Vector((0,0,0)),rot=Matrix.Translation(U(x+.62*f,1.15,z+.45*f))@long_.rotation_difference(d).to_matrix().to_4x4()@Matrix.Scale(size,4)@Matrix.Translation(-mid))
if 'empty' not in drop:
    for n,(name,x) in enumerate((('Bishop',-3),('Queen',-1),('King',1),('Knight',3))): piece(name,0,x,-2.4 if x in(-1,1) else -3.4); piece(name,1,-x,2.4 if x in(-1,1) else 3.4)
def light(kind,at,to,col,power,size=1,angle=70):
    d=bpy.data.lights.new('l',kind); d.color=hexc(col)[:3]; d.energy=power
    if kind=='SPOT': d.spot_size=math.radians(angle); d.spot_blend=.5; d.shadow_soft_size=size
    if kind=='SUN': d.angle=.05
    o=bpy.data.objects.new('l',d); bpy.context.collection.objects.link(o); o.location=at; o.rotation_euler=(to-at).to_track_quat('-Z','Y').to_euler()

for o in bpy.data.objects: o.location.y-=1
import numpy as np, json
from bisect import bisect_right
MODE=args[1]; sc=bpy.context.scene
sys.path.insert(0,HERE); exec('from %s import *'%FILM)
print('FRAMES',FR,FR/FPS); sc.render.fps=FPS
# ---------------------------------------------------------------- the bodies
def pbr(name,al,ms,emit=0):
    m=bpy.data.materials.new(name); m.use_nodes=True; n=m.node_tree; b=n.nodes['Principled BSDF']
    a=n.nodes.new('ShaderNodeTexImage'); a.image=bpy.data.images.load(al,check_existing=True); n.links.new(a.outputs[0],b.inputs['Base Color'])
    s=n.nodes.new('ShaderNodeTexImage'); s.image=bpy.data.images.load(ms,check_existing=True); s.image.colorspace_settings.name='Non-Color'
    p=n.nodes.new('ShaderNodeSeparateColor'); n.links.new(s.outputs[0],p.inputs[0]); n.links.new(p.outputs[0],b.inputs['Metallic'])
    i=n.nodes.new('ShaderNodeMath'); i.operation='SUBTRACT'; i.inputs[0].default_value=1.03; n.links.new(s.outputs[1],i.inputs[1]); n.links.new(i.outputs[0],b.inputs['Roughness'])
    if emit: n.links.new(a.outputs[0],b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value=emit
    return m
P=ROOT+'/Assets/Art/Pieces/'; TEAM=SW+'Team/'
ARM=[(side,['mixamorig:'+side+x for x in('Arm','ForeArm','Hand')]) for side in('Right','Left')]
class Body:
    def __init__(s,name,black):
        before=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=P+name+'/'+name+'_Rigged.fbx'); new=[o for o in bpy.data.objects if o not in before]
        s.arm=[o for o in new if o.type=='ARMATURE'][0]; s.mesh=[o for o in new if o.type=='MESH'][0]; s.arm.animation_data_clear(); s.zero=s.arm.matrix_world.copy(); s.arm.rotation_mode='QUATERNION'
        s.mesh.data.materials.clear(); s.mesh.data.materials.append(mat(name+'body',rough=.30,tex=P+name+'/'+name+('_Black_Albedo.png' if black else '_Albedo.png'),tint='#c9ccd8' if black else '#fff6ea'))
        t=TEAM+name+('_Black' if black else '_White'); q=load(SW+name+'.fbx',pbr(name+'sword',t+'_Albedo.png',t+'_MetalSmooth.png',.55 if black else .12))[0]
        s.sword=bpy.data.objects.new(name+' sword',q); bpy.context.collection.objects.link(s.sword); s.sword.rotation_mode='QUATERNION'
        p=np.array([v.co for v in q.vertices]); s.tip=float(p[:,2].max()); s.rest={b.name:b.matrix_local.copy() for b in s.arm.data.bones}; s.par={b.name:b.parent.name if b.parent else None for b in s.arm.data.bones}
        for b in s.arm.pose.bones: b.rotation_mode='QUATERNION'
        s.last={}
    def solve(s,k,t):
        breathe=math.sin(t*5.2+(2 if s.sword.name[0]=='K' else 0)); sq=k['sq']*(1+.008*breathe); big=k.get('big',1); f=math.radians(k['face'])
        R=Matrix.Translation(U(k['x'],k['y'],k['z']))@Matrix.Rotation(math.radians(90)+f,4,'Z')@Matrix.Translation((0,0,.8))@Matrix.Rotation(math.radians(k['flip']),4,'X')@Matrix.Translation((0,0,-.8))@Matrix.Rotation(math.radians(k['lean']+breathe*.7),4,'X')@Matrix.Rotation(math.radians(k['roll']),4,'Y')@Matrix.Diagonal((big*sq**-.5,big*sq**-.5,big*sq,1))
        d=lambda y,p:(lambda y,p:Vector((math.cos(p)*math.cos(y+f),math.cos(p)*math.sin(y+f),math.sin(p))))(math.radians(y),math.radians(p))
        tilt=Matrix.Rotation(math.radians(90)+f,3,'Z')@Matrix.Rotation(math.radians(k['flip']),3,'X')@Matrix.Rotation(math.radians(90)+f,3,'Z').inverted()
        hand=tilt@d(k['hy'],k['hp']); off=tilt@d(k['oy'],k['op']); blade=tilt@d(k['by'],k['bp']+2*breathe)
        grip=R@Vector((-.14,.02,.57))+hand*.27*big
        if 'cy' in k: s.left=(R@Vector((.14,.02,.57))+off*.27,tilt@d(k['cy'],k['cp']+2*breathe))     # a second sword in the free hand
        return R,hand,off,blade,grip
    def pose(s,k,t,frame):
        R,hand,off,blade,grip=s.solve(k,t); W=R@s.zero; inv=W.to_3x3().inverted()
        l,q,c=W.decompose(); s.key(s.arm,'arm',l,q,c,frame)
        done={}
        def aim(name,d):
            p=s.par[name]; mp=done.get(p,s.rest[p]); base=(mp@s.rest[p].inverted()@s.rest[name]); y=(inv@d).normalized(); m=base.to_3x3().normalized()
            r=m.col[1].rotation_difference(y).to_matrix()@m; full=r.to_4x4(); full.translation=base.translation; done[name]=full
            qb=(m.inverted()@r).to_quaternion(); b=s.arm.pose.bones[name]; o=s.last.get(name); 
            if o: qb.make_compatible(o)
            s.last[name]=qb; b.rotation_quaternion=qb; b.keyframe_insert('rotation_quaternion',frame=frame)
        for side,names in ARM:
            for x in names: aim(x,hand if side=='Right' else off)
        fw=R.to_3x3()@Vector((0,-1,0)); dn=R.to_3x3()@Vector((0,0,-1)); st=math.sin(k['x']*5.5)*.75*(1-k['tuck'])*(1 if k['y']<.05 else .3)
        for side,g in(('Right',1),('Left',-1)): aim('mixamorig:'+side+'UpLeg',dn+fw*(g*st+k['tuck']*.9))
        z=Vector((0,0,1)); qs=z.rotation_difference(blade); up=Vector((0,0,LIFT(s.sword.name[0],t))); s.key(s.sword,'sword',grip+blade*.10+up,qs,Vector((1.12,1.12,1.12))*k.get('big',1),frame)
        for o in(s.arm,s.mesh,s.sword): o.hide_render=o.hide_viewport=k['show']<.5
    def key(s,o,n,l,q,c,frame):
        w=s.last.get(n)
        if w: q=q.copy(); q.make_compatible(w)
        s.last[n]=q; o.location=l; o.rotation_quaternion=q; o.scale=c
        for x in('location','rotation_quaternion','scale'): o.keyframe_insert(x,frame=frame)

def grip(n,t):
    b=BOD[n]; R,h,o,d,g=b.solve(KEYS[n].at(t),t); return np.array(g),np.array(d)
# ---------------------------------------------------------------- the game's own effects, their shaders' sums done here
V=lambda *a:np.array(a,float)
sat=lambda x:np.clip(x,0,1)
def sstep(a,b,x): u=sat((x-a)/(b-a)); return u*u*(3-2*u)
smooth=lambda a,b,x:float(sstep(a,b,x))
hsh=lambda n:np.mod(np.sin(n*12.9898)*43758.5453,1)
GOLD,GCORE=V(.8,.52,.12),V(1,.957,.839)                     # M_King_*
AMB,ACORE,FOE,FCORE=V(.478,.243,.063),V(1,.851,.659),V(.761,.29,.255),V(1,.851,.812)   # M_Knight_ForkGrid
LIGHT={'K':(V(1,.5,.07),V(1,.72,.26)),'N':(V(1,.4,.08),V(1,.62,.26)),'R':(V(1,.27,.04),V(1,.52,.16)),'B':(V(.14,.4,1),V(.34,.64,1))}                    # SwordFightPawn.PieceLight
SILVER,PALE,HGOLD,HGLOW,BURN=V(.76,.79,.83),V(.9,.93,1),V(1,.77,.34),V(1,.7,.28),V(1,.16,.08)   # HdSilver .. HdBurn
WHITE,BLACK=V(1,1,1),V(.02,.02,.03)                         # SwordSlashTrail
def premul(name,tex=None):
    m=bpy.data.materials.new(name); m.use_nodes=True; n=m.node_tree; n.nodes.clear(); o=n.nodes.new('ShaderNodeOutputMaterial'); e=n.nodes.new('ShaderNodeEmission'); tr=n.nodes.new('ShaderNodeBsdfTransparent'); ad=n.nodes.new('ShaderNodeAddShader')
    if tex: a=n.nodes.new('ShaderNodeTexImage'); a.image=tex; a.extension='CLIP'; n.links.new(a.outputs[0],e.inputs[0])
    else:
        a=n.nodes.new('ShaderNodeAttribute'); a.attribute_name='c'; b=n.nodes.new('ShaderNodeAttribute'); b.attribute_name='h'; n.links.new(a.outputs['Color'],e.inputs[0]); q=n.nodes.new('ShaderNodeMath'); q.operation='SUBTRACT'; q.inputs[0].default_value=1; n.links.new(b.outputs['Fac'],q.inputs[1]); n.links.new(q.outputs[0],tr.inputs[0])
    n.links.new(e.outputs[0],ad.inputs[0]); n.links.new(tr.outputs[0],ad.inputs[1]); n.links.new(ad.outputs[0],o.inputs[0]); m.surface_render_method='BLENDED'; return m
class Sheet:                                                # light (and cover) on made-up faces, blend One OneMinusSrcAlpha
    def __init__(s): s.me=bpy.data.meshes.new('fx'); s.o=bpy.data.objects.new('fx',s.me); bpy.context.collection.objects.link(s.o); s.me.materials.append(premul('fx')); s.o.visible_shadow=False; s.clear()
    def clear(s): s.P=[]; s.C=[]; s.H=[]; s.F=[]; s.n=0
    def grid(s,P,C,H=None):                                 # P,C (a,b,3)
        a,b=P.shape[:2]; i=np.arange(a*b).reshape(a,b)+s.n; s.P.append(P.reshape(-1,3)); s.C.append(C.reshape(-1,3)); s.H.append((np.zeros(a*b) if H is None else H.reshape(-1))); s.F.append(np.stack([i[:-1,:-1],i[1:,:-1],i[1:,1:],i[:-1,1:]],-1).reshape(-1,4)); s.n+=a*b
    def line(s,p,q,w,col,eye,a0=1,a1=1):                    # soft across
        p,q=np.array(p),np.array(q); n=np.cross(q-p,eye-p); n=n/(np.linalg.norm(n)+1e-9)*w; x=V(-1,-.45,-.15,.15,.45,1); g=V(0,.22,1,1,.22,0)
        s.grid(np.stack([p+n*k for k in x])[None].repeat(2,0)+np.stack([np.zeros(3),q-p])[:,None],np.stack([col*k*a0 for k in g])[None].repeat(2,0)*np.array([1,a1/max(a0,1e-6)])[:,None,None])
    def dot(s,c,rad,col,eye,cover=0,n=16):                  # exp(-3.2 r2), the energy shader's glow
        c=np.array(c); d=eye-c; d/=np.linalg.norm(d); X=np.cross(d,V(0,0,1)); X/=np.linalg.norm(X); Y=np.cross(d,X); t=np.linspace(0,2*math.pi,n+1); R=np.linspace(0,1,13); g=np.exp(-R*R*3.2)*(1-R*R)**2
        P=c+rad*R[:,None,None]*(np.cos(t)[:,None]*X+np.sin(t)[:,None]*Y); s.grid(P,(g[:,None,None]*col).repeat(n+1,1),np.repeat(g[:,None]*cover,n+1,1))
    def ring(s,c,rad,w,col,n=72):
        t=np.linspace(0,2*math.pi,n+1); x=V(-1,-.3,-.1,.1,.3,1); g=V(0,.25,1,1,.25,0); D=np.stack([np.cos(t),np.sin(t),t*0],-1); s.grid(np.array(c)+(rad+x*w)[:,None,None]*D,(g[:,None,None]*col).repeat(n+1,1))
    def done(s):
        s.me.clear_geometry()
        if s.n:
            P=np.concatenate(s.P); F=np.concatenate(s.F); s.me.vertices.add(len(P)); s.me.vertices.foreach_set('co',P.ravel()); s.me.loops.add(F.size); s.me.loops.foreach_set('vertex_index',F.ravel()); s.me.polygons.add(len(F)); s.me.polygons.foreach_set('loop_start',np.arange(0,F.size,4)); s.me.update(calc_edges=True)
            C=np.concatenate(s.C); s.me.attributes.new('c','FLOAT_VECTOR','POINT').data.foreach_set('vector',C.ravel().astype('f')); s.me.attributes.new('h','FLOAT','POINT').data.foreach_set('value',np.concatenate(s.H).astype('f'))
        s.me.update(); s.clear()
fx=Sheet()
class Floor:                                                # a shader of the floor, worked out pixel by pixel
    def __init__(s,name,side,res=640):
        s.n=res; s.side=side; s.im=bpy.data.images.new(name,res,res,alpha=False,float_buffer=True); s.im.colorspace_settings.name='Non-Color'; bpy.ops.mesh.primitive_plane_add(size=side); s.o=bpy.context.object; s.o.data.materials.append(premul(name,s.im)); s.o.visible_shadow=False
        a=(np.arange(res)+.5)/res*side-side/2; s.x,s.z=np.meshgrid(a,a); s.o.hide_render=True
    def show(s,at,col):
        s.o.hide_render=col is None
        if col is not None: s.o.location=at; px=np.ones((s.n,s.n,4),'f'); px[...,:3]=col; s.im.pixels.foreach_set(px.ravel()); s.im.update()
def lit(d,hw,gw,glow,core,boost,aa=.008):
    return glow*np.exp(-np.maximum(d-hw,0)/gw)[...,None]+core*((1-sstep(hw-aa,hw+aa,d))*boost)[...,None]
MOVES=[(1,2),(2,1),(2,-1),(1,-2),(-1,-2),(-2,-1),(-2,1),(-1,2)]
def fork(x,z,arm,tee,squares,plate,foes,head,cell=1.25):    # VFX_ForkGridAdd
    ps,ss=.45*cell,.31*cell
    def box(cx,cz,h): dx,dz=abs(x-cx)-h,abs(z-cz)-h; return np.hypot(np.maximum(dx,0),np.maximum(dz,0))+np.minimum(np.maximum(dx,dz),0)
    def sq(cx,cz,h,foe): d=box(cx,cz,h); return lit(abs(d),.025*(1.8 if foe else 1),.05,FOE if foe else AMB,FCORE if foe else ACORE,3)+AMB*(.12*(d<0)*(.5+.5*np.exp(np.minimum(d,0)/.2)))[...,None]
    def seg(a,b): pa=(x-a[0],z-a[1]); ba=(b[0]-a[0],b[1]-a[1]); k=sat((pa[0]*ba[0]+pa[1]*ba[1])/max(ba[0]**2+ba[1]**2,1e-6)); return np.hypot(pa[0]-ba[0]*k,pa[1]-ba[1]*k)
    c=sq(0,0,ps,True)*(2*1.5*plate); dist=np.full(x.shape,1e4); heads=0
    for w,(i,j) in zip(((0,1),(1,0),(0,-1),(-1,0)),((7,0),(1,2),(3,4),(5,6))):
        a=np.array(w)*ps; m=np.array(w)*2*cell; h=a+(m-a)*arm; dist=np.minimum(dist,seg(a,h)); heads=heads+(arm<1)*np.exp(-np.hypot(x-h[0],z-h[1])/.12)
        for q in(i,j):
            t=np.array(MOVES[q])*cell; v=t-m; L=np.hypot(*v); e=m+v/L*((L-ss)*tee)
            if tee>0: dist=np.minimum(dist,seg(m,e))
            if squares>0: c=c+sq(t[0],t[1],ss,q in foes)*(squares*2*(1.5 if q in foes else 1))
    return c+lit(dist,.025,.05,AMB,ACORE,3)*2*plate+ACORE*(heads*head)[...,None] if np.ndim(heads) else c
def guard(x,z,reveal,own,phase,cell=2.,glow=GOLD,core=GCORE,lw=.03,gw=.04):                     # VFX_SquareGridAdd
    q,p=x/cell,z/cell
    def lines(a,b):
        if own: return np.where(abs(b)<=.53,abs(a-np.where(a<0,-.5,.5))*cell,1e4),1.
        at=np.clip(np.floor(a)+.5,-1.5,1.5); past=np.maximum(abs(b)-1.5,0); return np.where(past<=.3,abs(a-at)*cell,1e4),1-sat(past/.3)
    (d0,r0),(d1,r1)=lines(p,q),lines(q,p); g=np.maximum(lit(d0,lw/2,gw,glow,core,1.5)*np.expand_dims(r0,-1) if np.ndim(r0) else lit(d0,lw/2,gw,glow,core,1.5),lit(d1,lw/2,gw,glow,core,1.5)*np.expand_dims(r1,-1) if np.ndim(r1) else lit(d1,lw/2,gw,glow,core,1.5))
    sx,sz=np.round(q),np.round(p); ring=np.maximum(abs(sx),abs(sz)); inside=(.5-np.maximum(abs(q-sx),abs(p-sz)))*cell; fill=(.0 if own else .05)*((ring>.5)&(ring<1.5))*(.35+.65*np.exp(-inside/.12))
    far=np.maximum(abs(q),abs(p)); shown=1-sstep(reveal-.06,reveal,far); build=1-smooth(1.8,1.9,reveal); head=build*np.exp(-abs(reveal-far)/.2); band=(.5+.5*np.cos(np.arctan2(p,q)-phase))**6*.35
    return (g*(1+head*3+band)[...,None]+glow*(fill*(1+band))[...,None])*shown[...,None]
# the blade's afterimage (SwordSlash.shader over SwordSlashTrail's ribbon)
def ribbon(n,a,b,t,tint,side):
    T=np.linspace(max(a,t-.15),min(b,t),40)
    if t<=a or t-.15>=b: return
    J=np.linspace(0,1,13); P=[];C=[];H=[]
    for u in T:
        g,d=grip(n,u); age=sat((t-u)/.15); al=side*.62*(1-age)**2*sstep(.1,.95,J)**1.8*(1-sstep(.95,1,J)); e=sstep(.75,.95,J)*(1-age)*.5*max(tint.max(),.3); rgb=(tint+(1-tint)*e[:,None])*SHOW; P.append(g+d*(.22+(.95-.22)*J[:,None])*1.12); C.append(rgb*al[:,None]); H.append(al)
    fx.grid(np.array(P),np.array(C),np.array(H))
SHOW=1.5
# the charged cut's band of light (SwordChargeLook.Sweep, VFX_TrailAdd as Make sets it up)
def sweep(n,a,b,t,life=.34,inner=.58,outer=.30,light=1.5,col=None,cuts=40):
    if t<=a or t-life>=b: return
    glow,core=col or LIGHT[n]; core=glow+(core-glow)*.6; T=np.linspace(max(a,t-life),min(b,t),cuts); v=np.linspace(0,1,56); P=[];C=[]
    across=abs(v*2-1); gl=sat(1-across)**.9; co=1-sstep(.08,.16,across); k=v*11; i=np.floor(k); br=hsh(i+3); re=1-.6*hsh(i+11); st=np.sin((k-i)*math.pi)**5
    for u in T:
        g,d=grip(n,u); w=1-sat((t-u)/life); body=w**1.25; along=sat((w-(1-re))/re)**1.25; sk=body+(st*(.45+.55*br)*along*1.6-body)*.72; hd=(1-(smooth(.94,1,w) if t<=b else 0))*(.0+smooth(a,a+.45*(b-a),u))
        tip=1.10; P.append(g+d*((tip-inner)+(inner+outer)*v[:,None])); C.append((glow*(gl*sk)[:,None]+core*(co*body)[:,None])*light*hd*SHOW)
    fx.grid(np.array(P),np.array(C))
def near(at,eye,m): d=eye-at; return at+d/np.linalg.norm(d)*m
def across(eye,to): X=np.cross(to-eye,V(0,0,1)); X/=np.linalg.norm(X); return X
def clash(t0,at,power,t,eye,look):                          # ClashFlash: a white flash, two cold streaks, no sparks
    a=(t-t0)*60
    if not 0<=a<8: return
    c=near(at,eye,.15); X=across(eye,look); k=sat(a/4); fx.dot(c,(.8+.35*k)*power*.55,V(1,.97,.92)*2.4*(1-k)**2,eye)
    k=sat(a/7)
    for L,w,al,m in((2.8,.05,.55,2.2),(1.4,.022,1,3.6)):
        L*=power*(.8+.2*k)*.5; w*=(1-.7*k); q=V(.88,.94,1)*m*al*(1-k); fx.line(c-X*L,c,w,q,eye,0.001,1); fx.line(c,c+X*L,w,q,eye,1,.001)
def bite(t0,at,way,t,eye):                                  # CutSlash: two thin bright lines along the cut
    a=(t-t0)*60
    if not 0<=a<9: return
    way=np.array(way)/np.linalg.norm(way); o=sat(a/2); k=sat((a-1)/8); c=near(at,eye,.12)+way*.08*o
    for L,w,q,al in((1.3,.08,V(1,.86,.62)*1.8,.6),(.95,.026,V(1,.97,.9)*3.4,1)): L*=(.35+.65*o)*.8; w*=1-.8*k; q=q*al*(1-k)**2; fx.line(c-way*L,c,w,q,eye,.001,1); fx.line(c,c+way*L,w,q,eye,1,.001)
def star(t0,at,size,t,eye,look,life=.2,glow=GOLD,core=GCORE):    # VFX_StarFlashAdd: core, rays, one long streak
    a=(t-t0)/life
    if not 0<=a<1: return
    c=near(at,eye,.15); X=across(eye,look); d=eye-c; Y=np.cross(d/np.linalg.norm(d),X); f=(1-a)**2; s=size*(.75+.25*min(1,a*5)); fx.dot(c,s*.45,core*4*f,eye); fx.dot(c,s*1.1,glow*.8*f,eye)
    for i in range(22): h=hsh(i*1.7+t0); w=(i+h)*2*math.pi/22; L=s*(.3+.7*hsh(i+5.3)); e=X*math.cos(w)+Y*math.sin(w); fx.line(c,c+e*L,.022*s,(glow+core)*.9*f*(.5+.5*h),eye,1,0.001)
    for g in(-1,1): fx.line(c,c+X*g*s*1.9,.03*s,(glow*.5+core)*1.6*(1-a),eye,1,.001)
import random
CHIP={}
def chipmat(name,h):
    CHIP[name]=[]; m=mat('chip'+name,h,.6)
    for i in range(16):
        bpy.ops.mesh.primitive_cube_add(size=1); o=bpy.context.object; o.data.materials.append(m); o.hide_render=True; CHIP[name].append(o)
chipmat('w','#e6d6b4'); chipmat('b','#2b2a30'); chipmat('oak','#a8743c')
class Chips:                                                # WallChips: bits of the wood, thrown and fallen
    def __init__(s,t,at,way,n,kind,speed=2.6,size=(.02,.06),seed=1,floor=0):
        r=random.Random(seed); s.t,s.at,s.kind,s.floor=t,np.array(at),kind,floor; way=np.array(way)/np.linalg.norm(way); s.p=[]
        for i in range(n): d=way+V(r.gauss(0,.45),r.gauss(0,.45),r.gauss(0,.45)); s.p.append((d/np.linalg.norm(d)*speed*r.uniform(.5,1.1),r.uniform(*size),V(r.random(),r.random(),r.random())*6,V(r.uniform(-12,12),r.uniform(-12,12),r.uniform(-12,12)),(1,r.uniform(.4,.8),r.uniform(.55,1))))
    def draw(s,t):
        a=t-s.t
        if not 0<=a<1.3: return
        for (v,z,e,w,sc),o in zip(s.p,CHIP[s.kind]):
            p=s.at+v*a-V(0,0,4.9*a*a)
            if p[2]<s.floor and s.floor>-5: p[2]=s.floor+z*.2; w=w*0
            f=1-sat((a-1.05)/.25); o.hide_render=False; o.location=p; o.rotation_euler=e+w*a; o.scale=[z*f*k for k in sc]
u=lambda x,y,z:V(x,z,y)
# ---------------------------------------------------------------- effects the later films share
def plane(c,eye): d=np.array(eye)-c; d=d/np.linalg.norm(d); x=np.cross(d,V(0,0,1)); x/=np.linalg.norm(x); return x,np.cross(d,x)*-1
def vring(c,rad,w,col,eye,n=72):                         # a ring that faces the camera
    X,Y_=plane(c,eye); a=np.linspace(0,2*math.pi,n+1); x=V(-1,-.3,-.1,.1,.3,1); g=V(0,.25,1,1,.25,0); D=np.cos(a)[:,None]*X+np.sin(a)[:,None]*Y_; fx.grid(np.array(c)+(rad+x*w)[:,None,None]*D,(g[:,None,None]*col).repeat(n+1,1))
def streak(p,q,w,col,eye,tail=False):                    # a line that thins and fades to its ends: brightest near q (a spark), or from p outwards (tail)
    p,q=np.array(p),np.array(q); n=np.cross(q-p,eye-p); n=n/(np.linalg.norm(n)+1e-9); z=np.linspace(0,1,12); x=V(-1,-.45,-.15,.15,.45,1); g=V(0,.22,1,1,.22,0)
    wd=(1-z)**.55 if tail else np.clip(z/.75,0,1)**.8*np.clip((1-z)/.25,0,1)**.5; al=(1-z)**.8 if tail else np.clip(z/.75,0,1)**1.2*np.clip((1-z)/.18,0,1)**.7
    fx.grid(p+(q-p)*z[:,None,None]+n*(x[None,:]*wd[:,None]*w+x[None,:]*1e-4)[...,None],col*(al[:,None]*g[None,:])[...,None])
def sparks(a,b,n,at,way,speed,spread,col,t,eye,life=(.25,.55),size=.014,seed=0,g=4.9,floor=None):  # bright short lines, thrown and falling
    for i in range(n):
        h1,h2,h3,h4,h5=[float(hsh(i*7.13+seed*3.7+q)) for q in(1,2.3,3.1,4.7,5.9)]; s=a+(b-a)*h1; L=life[0]+(life[1]-life[0])*h2; q=t-s
        if not 0<=q<L: continue
        p0=np.array(at(s) if callable(at) else at); v=np.array(way(s) if callable(way) else way)*speed*(.4+.8*h3)+V(h4-.5,h5-.5,h2*1.3-.5)*2*spread; f=lambda q:p0+v*(1-math.exp(-1.8*q))/1.8-V(0,0,g*q*q)
        c,d=f(max(0,q-.05)),f(q); m=np.linalg.norm(d-c)+1e-9; c=d-(d-c)*max(1,.09/m)
        if floor is not None and d[2]<floor: continue
        streak(c,d+(d-c)*.15,size*(.80-.4*q/L),col*(2.6*(1-q/L)),eye)
def star2(c,s,k,glow,core,eye,look,rays=26,seed=0):
    X=across(eye,look); Y_=plane(c,eye)[1]; fx.dot(c,s*.26,core*3.4*k,eye); fx.dot(c,s*1.0,glow*.55*k,eye)
    for i in range(rays): h=float(hsh(i*1.7+seed)); w=(i+h)*2*math.pi/rays; L=s*(.35+.75*float(hsh(i+5.3+seed))); streak(c,c+(X*math.cos(w)+Y_*math.sin(w))*L*1.1,.026*s,(glow+core)*.8*k*(.5+.5*h),eye,True)
    for g in(-1,1): streak(c,c+X*g*s*2.1,.040*s,(glow*.5+core)*1.6*k,eye,True)
def dust(s,at,rad,seed,t,eye,n=26,col=V(.62,.50,.38),life=.8,rise=.22):
    a=(t-s)/life
    if not 0<=a<1: return
    r=random.Random(seed); at=np.array(at); inn=smooth(0,.06,a)
    for i in range(n): w=r.uniform(0,6.28); d=r.uniform(.5,1)*rad*(1-(1-a)**3); h=.34*(1-a)**1.5*inn; fx.dot(at+V(math.cos(w)*d,math.sin(w)*d,.10+rise*a*r.random()),.13+.40*a*rad**.5,col*h*.8,eye,h,10)
def blade(n,t,col,k,eye):                                # light standing on a blade
    g,d=grip(n,t); fx.line(g+d*.10,g+d*1.02,.13,col[0]*1.1*k,eye,.35,1); fx.line(g+d*.10,g+d*1.02,.03,col[1]*1.6*k,eye,.3,1)
def cracks(c,t0,t,reach=2.4,col=V(1,.3,.05),core=V(.98,.88,.7),ways=6,seed=3,hold=.6):          # glowing cracks out of a blow on the board
    a=t-t0
    if not 0<=a<hold: return
    r=random.Random(seed); L0=reach*(1-(1-sat(a/.12))**2); heat=1-smooth(.12*hold,hold,a)
    for q in range(ways):
        for br in range(2):
            w=q*2*math.pi/ways+r.uniform(-.25,.25)+(0,.45)[br]; p=np.array(c)+V(0,0,.03); m=(11,6)[br]; L=L0*(1,.55)[br]*r.uniform(.7,1.1); step=reach/11
            for i in range(m):
                d=w+r.uniform(-.28,.28); e=p+V(math.cos(d),math.sin(d),0)*step
                if np.hypot(*(e-c)[:2])<L: th=.05*(1-i/m)+.012; fx.line(p,e,th*3.2,col*1.1*heat,p+V(0,0,5)); fx.line(p,e,th,core*2.4*heat,p+V(0,0,5))
                p=e
def rise(way,a,b,t,col,core,eye,life=.24,w=.24):         # the way a leap went, drawn in light: way(t) its middle
    if not a<t<b+life: return
    T=np.linspace(max(a,t-life),min(b,t),24)
    if T[-1]<=T[0]: return
    P=[way(q) for q in T]; al=np.clip(1-(t-T)/life,0,1)**1.5*np.clip((T-a)/.08,0,1)
    for p,q,x in zip(P,P[1:],al): fx.line(p,q,w*x+.004,col*.6*x,eye); fx.line(p,q,w*.2*x+.004,core*x,eye)
# ---------------------------------------------------------------- the room's light
light('SUN',U(-9,20,-8),U(0,0,0),'#fff1dc',1.9); light('SPOT',U(-7,14.7,8),U(-1,0,1),'#ffcf8a',17000,.6,95); light('SPOT',U(0,14,46),U(0,-2,0),'#8fb0ff',30000,3,60)
fl=bpy.data.lights.new('flash','POINT'); fl.shadow_soft_size=.3; flo=bpy.data.objects.new('flash',fl); bpy.context.collection.objects.link(flo)
wd=bpy.data.worlds.new('w'); sc.world=wd; wd.use_nodes=True; n=wd.node_tree; bg=n.nodes['Background']; bg.inputs[0].default_value=(.30,.26,.30,1); bg.inputs[1].default_value=.30
b2=n.nodes.new('ShaderNodeBackground'); b2.inputs[0].default_value=(.004,.003,.003,1); b2.inputs[1].default_value=1; lp=n.nodes.new('ShaderNodeLightPath'); mx=n.nodes.new('ShaderNodeMixShader'); n.links.new(lp.outputs['Is Camera Ray'],mx.inputs[0]); n.links.new(bg.outputs[0],mx.inputs[1]); n.links.new(b2.outputs[0],mx.inputs[2]); n.links.new(mx.outputs[0],n.nodes['World Output'].inputs[0])
wl=mat('wall','#000000',1,tex=HERE+'/library.png',emit=1.05)
for at,ry,sz in((U(0,16,56),0,64),(U(62,16,-6),-math.pi/2,64),(U(-62,16,-6),math.pi/2,64)):
    bpy.ops.mesh.primitive_plane_add(size=2,location=at,rotation=(math.pi/2,0,ry)); q=bpy.context.object; q.scale=(sz,sz*.5,1); q.data.materials.append(wl); q.visible_shadow=False
MOTE=[(random.Random(i).uniform(-11,5),random.Random(i+500).uniform(.1,5),random.Random(i+900).uniform(-3,9),random.Random(i+77).uniform(.5,1.4)) for i in range(150)]
# ---------------------------------------------------------------- the camera: (from, to, at0, look0, at1, look1, fov0, fov1, roll0, roll1, ease)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam); sc.camera=cam; cam.data.sensor_fit='VERTICAL'; cam.data.clip_end=300; cam.rotation_mode='QUATERNION'
sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=1920; sc.render.resolution_y=960; sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.view_settings.exposure=.75
sc.eevee.taa_render_samples=12 if MODE=='look' else 24; sc.render.motion_blur_shutter=.6
try: sc.eevee.use_shadows=True; sc.eevee.shadow_pool_size='1024'
except Exception: pass
try:
    sc.eevee.use_raytracing=True; sc.eevee.ray_tracing_options.resolution_scale='2'; sc.eevee.use_fast_gi=True; sc.eevee.fast_gi_distance=3
except Exception as e: print('RT',e)
import time; _t0=time.time()
if MODE=='still': frames=[int(x) for x in args[2].split(',')]
elif MODE=='look': sc.render.resolution_percentage=20; frames=range(0,FR,int(args[2]))
else: a,b=map(int,args[2].split('-')); frames=range(a,min(b,FR))
part=int(args[3]) if len(args)>3 else 0; of=int(args[4]) if len(args)>4 else 1
frames=[f for i,f in enumerate(frames) if i%of==part] if MODE=='look' else list(frames)
def shoot(keyed,draw,name='film3'):                          # keyed(f,t): what else has keys; draw(t,eye,look): the frame's effects; FLASH lights the scene
    global lastq
    need=sorted({g for f in frames for g in(f-1,f,f+1) if 0<=g<FR}); lastq=None
    for f in need:
        t=film[f]
        for n in KEYS: BOD[n].pose(KEYS[n].at(t),t,f)
        at,to,fov,roll=camera(f/FPS); at,to=U(*at),U(*to); q=((to-at).to_track_quat('-Z','Y').to_matrix().to_4x4()@Matrix.Rotation(math.radians(roll),4,'Z')).to_quaternion()
        if lastq: q.make_compatible(lastq)
        lastq=q; cam.location=at; cam.rotation_quaternion=q; cam.data.angle_y=math.radians(fov); cam.keyframe_insert('location',frame=f); cam.keyframe_insert('rotation_quaternion',frame=f); cam.data.keyframe_insert('lens',frame=f)
        keyed(f,t)
    for f in frames:
        t=film[f]; sc.frame_set(f); sc.render.use_motion_blur= MODE!='look'
        for n in KEYS:
            v=KEYS[n].at(t)['show']<.5
            for o in(BOD[n].arm,BOD[n].mesh,BOD[n].sword): o.hide_render=v
        draw(t,cam.matrix_world.translation,cam.matrix_world@Vector((0,0,-4)))
        fl.energy=0
        for s,at,p,col in FLASH:
            a=(t-s)/.16
            if 0<=a<1: fl.energy=150*p*p*(1-a)**2; fl.color=col; flo.location=Vector(at)+Vector((0,-.35,.2))
        sc.render.filepath=OUT+('/look2/' if MODE=='look' else '/still/' if MODE=='still' else '/'+name+'/')+'%04d.png'%f; bpy.ops.render.render(write_still=True); print('DREW',f,round(time.time()-_t0,1),flush=True)
