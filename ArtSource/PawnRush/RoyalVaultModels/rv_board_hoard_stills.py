# Stills of the board hoard (rv_board_hoard_model.py) in the hall (rv_v9_hall.blend1), seen as a player sees it: from the
# chess trap board (game y 9.6) straight down its shaft, and from its south edge. The lights stand in for Unity code's.
#   & "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python ArtSource/PawnRush/RoyalVaultModels/rv_board_hoard_stills.py -- <tag>
# writes stills/board_hoard/<tag>_*.png
import bpy, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
HOARD = os.path.join(HERE, "rv_board_hoard.blend")
HALL = os.path.join(HERE, "rv_v9_hall.blend1")
OUTDIR = os.path.join(HERE, "stills", "board_hoard")
os.makedirs(OUTDIR, exist_ok=True)
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
TAG = argv[0] if argv else "v1"
# Blender here: x = game x, y = game z, z = game y. The shaft's floor middle:
AT = (0.0, 185.4, -9.0)
BOARD_Y = 9.6

bpy.ops.wm.open_mainfile(filepath=HALL)
scene = bpy.context.scene
for e in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try:
        scene.render.engine = e
        break
    except TypeError:
        pass
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
for attr, val in (("taa_render_samples", 64), ("use_raytracing", True)):
    if hasattr(scene.eevee, attr):
        setattr(scene.eevee, attr, val)

with bpy.data.libraries.load(HOARD, link=False) as (src, dst):
    dst.collections = [c for c in src.collections if c == "RVH board hoard"]
e = bpy.data.objects.new("RVH hoard", None)
e.instance_type = "COLLECTION"
e.instance_collection = dst.collections[0]
e.location = AT
scene.collection.objects.link(e)

w = scene.world or bpy.data.worlds.new("dim")
w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = (.03, .035, .07, 1)
bg.inputs["Strength"].default_value = .4
scene.world = w


def light(name, at, energy, colour, size):
    ld = bpy.data.lights.new(name, "POINT")
    ld.energy, ld.color, ld.shadow_soft_size = energy, colour, size
    ob = bpy.data.objects.new(name, ld)
    ob.location = at
    scene.collection.objects.link(ob)


# warm glows in the hoard and one cool light from the board above
for dx, dz, energy in [(0, 0, 1800), (-3.5, -3.5, 700), (3.5, 3.5, 700), (3.5, -3.5, 600), (-3.5, 3.5, 600)]:
    light("hoard glow", (AT[0] + dx, AT[1] + dz, AT[2] + 7.5), energy, (1, .68, .32), 1.0)
light("from the board", (AT[0], AT[1] - 3, BOARD_Y + 3), 1500, (.75, .8, 1), 3)

cd = bpy.data.cameras.new("still")
cam = bpy.data.objects.new("still", cd)
scene.collection.objects.link(cam)
scene.camera = cam


def shot(name, pos, target, lens):
    cd.lens = lens
    cam.location = Vector(pos)
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(OUTDIR, "%s_%s.png" % (TAG, name))
    bpy.ops.render.render(write_still=True)
    print("[RVH still]", scene.render.filepath)


# straight down from just over the board's middle (the user's picture), from its south edge, and from a corner of it
shot("down", (AT[0], AT[1] - .3, BOARD_Y + 1.7), (AT[0], AT[1] + .2, AT[2]), 20)
shot("from_edge", (AT[0], AT[1] - 6.5, BOARD_Y + 1.7), (AT[0], AT[1] + 1.5, AT[2] + 1), 20)
shot("from_corner", (AT[0] - 5, AT[1] - 5, BOARD_Y + 1.7), (AT[0] + 1, AT[1] + 1, AT[2] + 1.5), 22)
