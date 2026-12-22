# Sword skins Set2: the painted model, the game model and the game's copy (Assets/Art/SwordFightSkins) side by side.
#   blender -b --python-exit-code 1 --python tools/game_check2.py -- <out dir> <Piece> ...
# <Piece>_studio.png: front and two obliques, painted | game, in the sheets' studio light, and the front's mean difference.
# <Piece>_arena.png: the Assets copy under something like the skill arena's light (white sun 1.15, Unity's default sky,
# dark ground): the front, then lying as it is held, from above, on three sides; a ball stands for the piece's mitten.
import bpy, bmesh, os, sys, math, mathutils
import numpy as np
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); sys.path.insert(0, os.path.join(HERE, "tools"))
import view
from sheetlib import *
DST = os.path.abspath(os.path.join(HERE, *[".."] * 4, "Assets", "Art", "SwordFightSkins"))
NAME = {"King": "KingSkin_WhiteLion", "Queen": "QueenSkin_MorphoWing", "Rook": "RookSkin_PorcelainCitadel",
        "Bishop": "BishopSkin_AmethystMitre", "Knight": "KnightSkin_PegasusWing"}
HAND = {"King": -0.2904 + .095, "Queen": -0.3097 + .095, "Rook": -0.4477 + .14, "Bishop": -0.1429 + .095, "Knight": -0.1804 + .095}
MITTEN = {"King": .095 / 1.25, "Queen": .11 / .9, "Rook": .15 / .8, "Bishop": .107 / 1.2, "Knight": .117}      # across, on the model: measured in ../Set3/unity_held.png, over SwordFightPawn's model size
A = sys.argv[sys.argv.index("--") + 1:]; OUT = A[0]; os.makedirs(OUT, exist_ok=True)

def meshes(): return [o for o in bpy.data.objects if o.type == 'MESH']
def box(ob):
    c = np.array([[*map(float, o.matrix_world @ mathutils.Vector(p))] for o in ob for p in o.bound_box]); return c.min(0), c.max(0)
def bsdf(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")

def studio(P):
    rows = []; ref = None
    for kind in ("painted", "game"):
        bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, P, f"{P.lower()}_skin2_{kind}.blend")); ob = meshes(); lo, hi = box(ob)
        if kind == "painted": ref = lo, hi
        else:
            k = (ref[1][2] - ref[0][2]) / (hi[2] - lo[2]); o = ob[0]
            o.scale = (k,) * 3; o.location = (ref[1] + ref[0]) / 2 - k * (hi + lo) / 2; bpy.context.view_layer.update()
        cam = view.studio(); c = (float(ref[0][0] + ref[1][0]) / 2, 0, .5)
        rows.append([view.over_white(view.render(cam, d, 700, 1500, 1.04, c, 16)) for d in ("front", "q", "q2")])
    d = np.abs(rows[0][0] - rows[1][0]).mean(-1); ink = np.minimum(rows[0][0], rows[1][0]).min(-1) < .97
    print(f"GAMEDIFF {P} front {d[ink].mean():.4f} over .15: {(d[ink] > .15).mean():.1%}", flush=True)
    save(os.path.join(OUT, f"{P}_studio.png"), np.concatenate([np.concatenate([a, b], 1) for a, b in zip(*rows)], 1))

def arena(P):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(DST, NAME[P] + ".fbx")); o = meshes()[0]
    m = bpy.data.materials.new("m"); m.use_nodes = True; nt = m.node_tree; b = bsdf(m); L = nt.links.new
    def tex(t, lin):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(os.path.join(DST, NAME[P] + t)); n.image.alpha_mode = 'CHANNEL_PACKED'
        n.image.colorspace_settings.name = "Non-Color" if lin else "sRGB"; return n
    L(tex("_Albedo.png", False).outputs[0], b.inputs["Base Color"]); t = tex("_MetalSmooth.png", True); L(t.outputs[0], b.inputs["Metallic"])
    i = nt.nodes.new("ShaderNodeMath"); i.operation = 'SUBTRACT'; i.inputs[0].default_value = 1; L(t.outputs[1], i.inputs[1]); L(i.outputs[0], b.inputs["Roughness"])
    n = nt.nodes.new("ShaderNodeNormalMap"); L(tex("_Normal.png", True).outputs[0], n.inputs["Color"]); L(n.outputs[0], b.inputs["Normal"])
    o.data.materials.clear(); o.data.materials.append(m); lo, hi = box([o])
    sc = bpy.context.scene
    for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try: sc.render.engine = e; break
        except TypeError: pass
    sc.view_settings.view_transform = 'Standard'; w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; nt = w.node_tree
    bg = next(x for x in nt.nodes if x.type == 'BACKGROUND'); L = nt.links.new
    tc, sp, mr, cr = (nt.nodes.new("ShaderNode" + x) for x in ("TexCoord", "SeparateXYZ", "MapRange", "ValToRGB")); mr.inputs["From Min"].default_value = -1
    L(tc.outputs["Generated"], sp.inputs[0]); L(sp.outputs[2], mr.inputs[0]); L(mr.outputs[0], cr.inputs[0]); L(cr.outputs[0], bg.inputs[0])
    e = cr.color_ramp.elements; e[0].position, e[0].color = .47, (.11, .10, .095, 1); e[1].position, e[1].color = 1, (.07, .14, .30, 1)
    q = e.new(.51); q.color = (.62, .66, .70, 1); q = e.new(.70); q.color = (.20, .30, .48, 1)                    # Unity's default sky
    s = bpy.data.objects.new("s", bpy.data.lights.new("s", 'SUN')); sc.collection.objects.link(s); s.data.energy = 1.15 * math.pi
    s.rotation_euler = (math.radians(42), 0, math.radians(-30))
    cd = bpy.data.cameras.new("c"); cd.type = 'ORTHO'; cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
    zlo, zhi = float(lo[2]), float(hi[2]); H = zhi - zlo
    pics = [view.over_white(view.render(cam, "front", 700, 1500, H * 1.04, (float(lo[0] + hi[0]) / 2, 0, (zlo + zhi) / 2), 16))]
    me = bpy.data.meshes.new("hand"); bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=MITTEN[P] / 2); bm.to_mesh(me); bm.free()
    h = bpy.data.objects.new("hand", me); h.location = (0, 0, HAND[P]); sc.collection.objects.link(h)
    hm = bpy.data.materials.new("h"); hm.use_nodes = True; bsdf(hm).inputs["Base Color"].default_value = (.02, .02, .02, 1); me.materials.append(hm)
    piv = bpy.data.objects.new("p", None); sc.collection.objects.link(piv)
    bpy.context.view_layer.update()
    for x in (o, h): w_ = x.matrix_world.copy(); x.parent = piv; x.matrix_world = w_
    for roll in (0, 180, 90):
        r = mathutils.Matrix.Rotation(math.radians(90), 3, 'Y') @ mathutils.Matrix.Rotation(math.radians(roll), 3, 'Z')
        piv.rotation_euler = r.to_euler(); bpy.context.view_layer.update()
        pics.append(np.rot90(view.over_white(view.render(cam, (0, -.75, .66), 1500, 560, .56 / 1.5 * H * 1.04, ((zlo + zhi) / 2, 0, 0), 16)), 1))
    save(os.path.join(OUT, f"{P}_arena.png"), np.concatenate(pics, 1)); print("ARENA", P, flush=True)

for P in A[1:]:
    studio(P)
    if os.path.exists(os.path.join(DST, NAME[P] + ".fbx")): arena(P)
