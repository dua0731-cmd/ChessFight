"""The E1 yard corner with a wall built from the four generated wall modules by modkit.wall (2026-11-26).

  blender -b --factory-startup --python C:\\cf-art\\blender\\study\\modules_corner.py -- [--views corner,joint,arch,back]
          [--samples 96] [--wide_samples 128] [--out C:/cf-art/gen/study/modules] [--bays ABBA] [--merlons 3] [--pawns 1]
          [--tone 1] [--double 1] [--size 1600x900] [--suffix ''] [--save x.blend]

Same camera 'wide', sun and sky as e1b.py; the generated scaffold and tool crate in e1b's places; e1b's painted paving
patch tiled as the floor. The hoist frame of e1b is left out (it stood in front of the wall and would hide it).
--views none builds the scene and writes the modkit log only.
"""
import glob
import json
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import common as C  # noqa: E402
import modkit as MK  # noqa: E402

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
opt = {'views': 'corner,joint,arch,back', 'samples': '96', 'wide_samples': '128', 'out': 'C:/cf-art/gen/study/modules',
       'bays': 'ABBA', 'merlons': '2', 'pawns': '1', 'tone': '1', 'size': '1600x900', 'suffix': '', 'save': '',
       'props_tone': 'Paving:0.85:0.95:-0.018,aa3e6635:0.9:1.04', 'double': '1', 'tone_shift': '-0.002:0.72:1.05', 'sky_fill': '0.85',
       'top': '1', 'turns': '0,1,3,2,1', 'clean': '1', 'dark': '0.96', 'lift': '1.0', 'gold': '1',
       'pits': '1', 'pit_depth': '0.004', 'pit_area': '0.02', 'nmap': '0.3',
       'pitch': '4.34', 'pier_plan': '0.92', 'pier_proud': '0.40', 'corbels': '0', 'mirror': '1',
       'light': 'concept', 'facets': '1', 'flat': '0.9', 'glaze': '1', 'dabs': '1',
       'paint': '', 'paint_n': '1.0', 'paint_r': '0.25', 'paint_t': '1.0', 'paint_tile': '2.4', 'paint_ab': '1',
       'rough_scale': '1.0', 'rough_to': '0.68', 'sun': '0.62,0.5,-0.6', 'sun_strength': '4.9'}
i = 0
while i < len(args):
    opt[args[i].lstrip('-')] = args[i + 1]
    i += 2

P1 = 'C:/cf-art/gen/models/p1/'
SRC = 'C:/cf-art/gen/study/p1/'
scene = C.reset()
arch = C.collection('COL_Arch')
props = C.collection('COL_Props')
env = C.collection('COL_Env')
src = C.collection('COL_ModSource')


def painted(job, module, col, name):
    """As e1b.painted: a painted module put back into its own frame."""
    path = glob.glob(P1 + job + '/tripo-out/*/model.glb')[0]
    box = json.load(open(SRC + module + '_bbox.json'))
    lo0, hi0 = Vector(box['lo']), Vector(box['hi'])
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new(name, None)
    col.objects.link(root)
    for o in new:
        C.move_to(o, col)
        if o.parent is None:
            o.parent = root
    bpy.context.view_layer.update()
    meshes = [o for o in new if o.type == 'MESH']
    lo, hi = C.bounds(meshes)
    k = max(hi0 - lo0) / max(hi - lo)
    root.scale = (k, k, k)
    bpy.context.view_layer.update()
    lo, hi = C.bounds(meshes)
    root.location = lo0 - lo
    holder = bpy.data.objects.new(name + '_at', None)
    col.objects.link(holder)
    root.parent = holder
    return holder, meshes


def copy_of(holder, col, name):
    def dup(o, parent):
        n = o.copy()
        col.objects.link(n)
        n.parent = parent
        for c in o.children:
            dup(c, n)
        return n
    n = dup(holder, None)
    n.name = name
    return n


def tune(rules):
    """e1b's saturation/value per painted set, for the floor and props (matched on material name)."""
    table = []
    for r in rules.split(','):
        if r.strip():
            f = r.split(':')
            table.append((f[0], float(f[1]), float(f[2]), float(f[3]) if len(f) > 3 else 0.0))
    for m in bpy.data.materials:
        if not m.use_nodes:
            continue
        nt = m.node_tree
        b = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        hit = next((r for r in table if r[0] in m.name), None)
        if not b or not hit or not b.inputs['Base Color'].is_linked:
            continue
        s = b.inputs['Base Color']
        h = nt.nodes.new('ShaderNodeHueSaturation')
        h.inputs['Saturation'].default_value = hit[1]
        h.inputs['Value'].default_value = hit[2]
        h.inputs['Hue'].default_value = 0.5 + hit[3]
        nt.links.new(s.links[0].from_socket, h.inputs['Color'])
        nt.links.new(h.outputs['Color'], s)


# the wall: four bays where the old wall stood (along x, front face at y = 3.4, centred on x = 0)
merlons = int(opt['merlons'])
double = opt['double'] == '1'
MK.DESIGN['pier_plan'] = float(opt['pier_plan'])
MK.DESIGN['pier_proud'] = float(opt['pier_proud'])
MK.kit(src, merlons=merlons, back=double, pitch=float(opt['pitch']) if float(opt['pitch']) > 0 else None)
if opt['pits'] == '1':
    MK.fill_pits(depth=float(opt['pit_depth']), max_area=float(opt['pit_area']))
def deepen(me, gain, d0=0.0008, limit=0.025, iters=14):
    """Push what lies below a smoothed copy of the surface further in: the local models cut joints shallower than Tripo's."""
    import numpy as np
    n = len(me.vertices)
    co = np.empty(n * 3)
    me.vertices.foreach_get('co', co)
    co = co.reshape(-1, 3)
    nr = np.empty(n * 3)
    me.vertices.foreach_get('normal', nr)
    nr = nr.reshape(-1, 3)
    ed = np.empty(len(me.edges) * 2, dtype=np.int64)
    me.edges.foreach_get('vertices', ed)
    a_, b_ = ed[0::2], ed[1::2]
    deg = np.bincount(np.concatenate([a_, b_]), minlength=n).astype('f8')
    sm = co.copy()
    for _ in range(iters):
        acc = np.zeros_like(sm)
        np.add.at(acc, a_, sm[b_])
        np.add.at(acc, b_, sm[a_])
        sm = 0.5 * sm + 0.5 * acc / np.maximum(deg, 1)[:, None]
    d = ((sm - co) * nr).sum(1)
    mv = np.clip(np.maximum(0.0, d - d0) * gain, 0, limit)
    co2 = co - nr * mv[:, None]
    me.vertices.foreach_set('co', co2.ravel())
    me.update()
    return float((mv > 0).mean()), float(np.percentile(mv[mv > 0], 95)) if (mv > 0).any() else 0.0


for _k in 'ABCD':
    _g = os.environ.get('MK_DEEP_' + _k)
    if _g and _k in MK._mods:
        share, p95 = deepen(MK._mods[_k].mesh, float(_g))
        print('MODULES deepened %s: %.3f of the vertices, 95%% of the moves under %.4f m' % (_k, share, p95))
if opt['paint'] and opt['facets'] == '1':
    import paintmesh as PM
    for k in list(MK._mods.keys()):
        st = PM.mesh_attrs(MK._mods[k].mesh, opt['paint'], tile_m=float(opt['paint_tile']),
                           flat=float(opt['flat']) if opt['dabs'] == '1' else 0.0)
        print('MODULES paint normals %s: %s' % (k, {a: (round(b, 3) if isinstance(b, float) else b) for a, b in st.items()}))
if opt['top'] == '1':
    MK.share_top(corbels=opt['corbels'] == '1')          # one cornice for every bay
turns = [int(v) for v in opt['turns'].split(',')] if opt['turns'] not in ('', '0') else None
wall = MK.wall(arch, at=(0, 3.4, 0), yaw=0, bays=opt['bays'], merlons=merlons, double=double, pier_turns=turns,
               mirror=opt['mirror'] == '1')
P = MK._plan['P']
MK.describe_materials()
if opt['clean'] == '1':
    MK.clean_albedo(dark=float(opt['dark']), lift=float(opt['lift']))
if opt['tone'] == '1':
    # the four meet at their mean; then e1b's own wall rule (sat 0.8, value 1.06) and a little toward yellow ivory,
    # measured: modules read hue 0.065 sat 0.37 in the picture, e1c's wall hue 0.083 sat 0.31
    MK.match_tone(shift=tuple(float(v) for v in opt['tone_shift'].split(':')))
# what roughness the generated maps carry (ORM: occlusion, roughness, metallic), and an optional scale on it
_orig = MK._base_image
MK._base_image = lambda mat: next((n.image for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image
                                   and n.image.name.startswith('ORM')), None)
rough_med = {}
for k in 'ABCD':
    orm, _ = MK._loop_colours(MK._mods[k].mesh, step=13)
    if orm is not None:
        import numpy as np
        rough_med[k] = float(np.median(orm[:, 1]))
        print('MODULES %s roughness pct 5/50/95 %s  metallic mean %.3f  occlusion mean %.3f' % (
            k, np.percentile(orm[:, 1], [5, 50, 95]).round(3).tolist(), orm[:, 2].mean(), orm[:, 0].mean()))
MK._base_image = _orig
if float(opt['nmap']) != 1.0:        # strength of the generated normal maps
    for k in 'ABCD':
        for n in MK._mods[k].mesh.materials[0].node_tree.nodes:
            if n.type == 'NORMAL_MAP':
                n.inputs['Strength'].default_value = float(opt['nmap'])
rough_to = float(opt['rough_to'])
for k in 'ABCD':
    scale = float(opt['rough_scale']) * (rough_to / rough_med[k] if rough_to > 0 and rough_med.get(k) else 1.0)
    if abs(scale - 1.0) < 1e-3:
        continue
    nt = MK._mods[k].mesh.materials[0].node_tree
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    s = b.inputs['Roughness']
    if s.is_linked:
        m = nt.nodes.new('ShaderNodeMath')
        m.operation = 'MULTIPLY'
        m.use_clamp = True
        m.inputs[1].default_value = scale
        nt.links.new(s.links[0].from_socket, m.inputs[0])
        nt.links.new(m.outputs[0], s)
        print('MODULES %s roughness x%.3f (median %.3f -> %.3f)' % (k, scale, rough_med[k], rough_med[k] * scale))
if opt['clean'] == '1' and opt['gold'] == '1':
    MK.keep_gold()


def add_paint():
    import paintlayer as PL
    for k in 'ABCD':
        if opt['facets'] == '1':
            import paintmesh as PM
            g = opt['glaze'] == '1'
            PM.material(MK._mods[k].mesh.materials[0], nmap=1.0,
                        edge_value=0.07 if g else 0.0, joint_value=(0.11 if os.environ.get('MK_JOINT_' + k) else 0.07) if g else 0.0,
                        edge_sat=0.12 if g else 0.0, joint_sat=0.10 if g else 0.0, edge_hue=0.006 if g else 0.0,
                        edge_polish=0.10 if g else 0.0, joint_rough=0.05 if g else 0.0,
                        **({'joint_mm': tuple(float(v) for v in os.environ['MK_JOINT_' + k].split(','))} if os.environ.get('MK_JOINT_' + k) else {}))
        if opt['dabs'] == '1':
            PL.add_layer(MK._mods[k].mesh.materials[0], opt['paint'], tile_m=float(opt['paint_tile']),
                         tint=float(opt['paint_t']), normal=float(opt['paint_n']), rough=float(opt['paint_r']))
    if opt['clean'] == '1' and opt['gold'] == '1':
        MK.keep_gold()                      # the gold back on top: dabs made it patchy
    print('MODULES paint layer on', opt['paint'])

# the floor: e1b's patch tiled (a fourth row behind the wall for the back view)
tile, _ = painted('paving_img', 'paving', env, 'SM_Env_Paving_00')
k = 0
for iy, y in enumerate((-6.2, -1.0, 4.2, 9.4, -11.4, 14.6, 19.8)):
    for ix, x in enumerate((-12.9, -7.8, -2.6, 2.6, 7.8, 13.0, -18.1, -23.3, 18.2, 23.4)):
        t = tile if k == 0 else copy_of(tile, env, 'SM_Env_Paving_%02d' % k)
        t.location = (x, y, 0.0009 * ((ix + iy) % 2))            # a hair of height so overlapping edges do not fight
        t.rotation_euler = (0, 0, math.pi / 2 * ((ix * 7 + iy * 13 + ix * iy * 3 + (ix // 2)) % 4))   # no regular order
        t.scale = (1.004, 1.004, 1.0)                            # tiles overlap by a centimetre: no gaps
        k += 1

G = 'C:/cf-art/gen/models/carving/'
crate, cm = C.import_glb(G + 'crate_h31/tripo-out/crate-h31-69c5f5b6/model.glb', 'Prop_ToolCrate_Tripo', props)
C.fit_longest(crate, cm, 1.25)
crate.location = (-0.3, -2.0, 0)
crate.rotation_euler = (0, 0, math.radians(-64))
sc, sm = C.import_glb(G + 'scaffold_h31/tripo-out/scaffold-h31-67318747/model.glb', 'Prop_Scaffold_Tripo', props)
C.fit_height(sc, sm, 4.4)
sc.location = (5.6, 0.6, 0)
sc.rotation_euler = (0, 0, math.radians(-118))
tune(opt['props_tone'])

x0 = -len(opt['bays']) * P / 2
arch_bays = [i for i, b in enumerate(opt['bays']) if b == 'B']
ab = arch_bays[0] if arch_bays else 0
arch_cx = x0 + (ab + 0.5) * P                 # centre of the first arch bay
joint_x = x0 + ab * P                         # the joint left of it (A | B)
if opt['pawns'] == '1':
    import kit2_greens as G2
    people = C.collection('COL_People')
    G2.pawn({}, people, at=(arch_cx + 0.3, 2.2, 0), yaw=12, team='white', pose='stand', tools=False)
    G2.pawn({}, people, at=(1.45, -1.75, 0), yaw=22, team='black', pose='stand', tools=False)
    for m in bpy.data.materials:
        b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.use_nodes else None
        if b is not None and m.name.startswith('MAT_Pawn'):
            b.inputs['Roughness'].default_value = 0.9

CONCEPT = opt['light'] == 'concept'
C.sun('LGT_Key_Sun', tuple(float(v) for v in opt['sun'].split(',')), float(opt['sun_strength']) * (1.04 if CONCEPT else 1.0),
      colour=(1.0, 0.94, 0.79) if CONCEPT else (1.0, 0.91, 0.68), angle_deg=3.0)
world = bpy.data.worlds.new('WORLD_Sky')
scene.world = world
world.use_nodes = True
nt = world.node_tree
nt.nodes.clear()
o = nt.nodes.new('ShaderNodeOutputWorld')
bg = nt.nodes.new('ShaderNodeBackground')
bg.inputs['Strength'].default_value = 1.15 if CONCEPT else 1.3
co = nt.nodes.new('ShaderNodeTexCoord')
sp = nt.nodes.new('ShaderNodeSeparateXYZ')
ramp = nt.nodes.new('ShaderNodeValToRGB')
els = ramp.color_ramp.elements
if CONCEPT:
    # the concept sheet's morning: azure overhead, pale at the horizon, and a warm light coming back off sunlit ground
    els[0].position, els[0].color = 0.0, C.srgb('#f0dcbc')
    els[1].position, els[1].color = 0.47, C.srgb('#f0dcbc')
    for pos, hx in ((0.505, '#d6eafc'), (0.62, '#8fc8f8'), (1.0, '#3f90e8')):
        e = els.new(pos)
        e.color = C.srgb(hx)
else:
    els[0].position, els[0].color = 0.0, C.srgb('#aeb4e6')
    els[1].position, els[1].color = 0.5, C.srgb('#b9c0ff')
    e = els.new(1.0)
    e.color = C.srgb('#8e94f5')
mr = nt.nodes.new('ShaderNodeMapRange')
mr.inputs['From Min'].default_value = -1.0
mr.inputs['From Max'].default_value = 1.0
nt.links.new(co.outputs['Generated'], sp.inputs['Vector'])
nt.links.new(sp.outputs['Z'], mr.inputs['Value'])
nt.links.new(mr.outputs['Result'], ramp.inputs['Fac'])
nt.links.new(ramp.outputs['Color'], bg.inputs['Color'])
if CONCEPT:
    # the sky the camera sees keeps its brightness; the sky that lights the scene is dimmer, so shade has depth
    bg2 = nt.nodes.new('ShaderNodeBackground')
    bg2.inputs['Strength'].default_value = float(opt['sky_fill'])
    nt.links.new(ramp.outputs['Color'], bg2.inputs['Color'])
    lp = nt.nodes.new('ShaderNodeLightPath')
    mx = nt.nodes.new('ShaderNodeMixShader')
    # what the camera sees below the horizon: far lawn under a pale haze (not the warm light that stands for bounce)
    ramp_cam = nt.nodes.new('ShaderNodeValToRGB')
    ec = ramp_cam.color_ramp.elements
    ec[0].position, ec[0].color = 0.0, C.srgb('#8fb078')
    ec[1].position, ec[1].color = 0.488, C.srgb('#adc795')
    for pos, hx in ((0.502, '#eef6fc'), (0.62, '#8fc8f8'), (1.0, '#3f90e8')):
        e = ec.new(pos)
        e.color = C.srgb(hx)
    nt.links.new(mr.outputs['Result'], ramp_cam.inputs['Fac'])
    nt.links.new(ramp_cam.outputs['Color'], bg.inputs['Color'])
    nt.links.new(lp.outputs['Is Camera Ray'], mx.inputs['Fac'])
    nt.links.new(bg2.outputs['Background'], mx.inputs[1])
    nt.links.new(bg.outputs['Background'], mx.inputs[2])
    nt.links.new(mx.outputs['Shader'], o.inputs['Surface'])
else:
    nt.links.new(bg.outputs['Background'], o.inputs['Surface'])

cams = {
    'corner': ((-1.2, -9.6, 2.3), (0.9, 1.6, 2.5), 30.0),                               # e1b 'wide'
    'joint': ((joint_x + 2.6, -7.2, 2.6), (joint_x, 3.4, 2.95), 35.0),                    # a pier and the parapet above
    'arch': ((arch_cx + 1.6, -5.6, 1.9), (arch_cx, 3.4, 2.5), 32.0),
    'back': ((4.5, 15.5, 4.2), (0.0, 3.4, 2.4), 30.0),
    'close': ((joint_x - 3.7, -0.3, 1.6), (joint_x - 1.1, 3.4, 2.25), 40.0),              # stones a fifth of the frame
    'closearch': ((arch_cx - 2.9, 0.0, 1.5), (arch_cx - 0.6, 3.4, 2.5), 40.0),
}
MK.save_log(os.path.join(opt['out'], 'modkit_log.json'))
w, h = (int(v) for v in opt['size'].split('x'))
C.cycles(scene, w, h, samples=int(opt['samples']), view='Khronos PBR Neutral', exposure=-0.15 if CONCEPT else -0.3)
scene.cycles.max_bounces = 6 if CONCEPT else 3
scene.cycles.diffuse_bounces = 3 if CONCEPT else 1
scene.cycles.glossy_bounces = 2
if opt['save']:
    bpy.ops.wm.save_as_mainfile(filepath=opt['save'])
if opt.get('clay') == '1':      # diagnostic: the forms alone, no textures and no normal maps
    for k in 'ABCD':
        nt_ = MK._mods[k].mesh.materials[0].node_tree
        b_ = next(n for n in nt_.nodes if n.type == 'BSDF_PRINCIPLED')
        for nm in ('Base Color', 'Normal', 'Roughness', 'Metallic'):
            for l_ in list(b_.inputs[nm].links):
                nt_.links.remove(l_)
        b_.inputs['Base Color'].default_value = (0.6, 0.6, 0.6, 1)
        b_.inputs['Roughness'].default_value = 0.6
        b_.inputs['Metallic'].default_value = 0.0


def render_views(tag):
    for v in [s for s in opt['views'].split(',') if s and s != 'none']:
        loc, tgt, lens = cams[v]
        for ob in [ob for ob in bpy.data.objects if ob.name.startswith(('CAM_', 'EMPTY_CamTarget'))]:
            bpy.data.objects.remove(ob)
        C.camera('CAM_' + v.capitalize(), loc, tgt, lens=lens)
        scene.cycles.samples = int(opt['wide_samples'] if v == 'corner' else opt['samples'])
        C.render(os.path.join(opt['out'], v + opt['suffix'] + tag + '.png'))
        print('MODULES wrote', v + tag)


if opt['paint'] and opt['paint_ab'] == '1':
    render_views('_before')
    add_paint()
    render_views('_after')
else:
    if opt['paint']:
        add_paint()
    render_views('')
