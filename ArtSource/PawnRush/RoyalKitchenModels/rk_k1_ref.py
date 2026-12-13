"""Royal kitchen K1 (rk-west, R1097): the west zone's grey box, read off RoyalKitchenBuilder(.Devices).cs and
RoyalKitchenTimes (RoyalKitchenMovers.cs), as see-through boxes in Blender - the models are checked against it (PLAN.md 3-4).
No Unity dump: the numbers are copied here (keep them in step with the builder).

    import rk_k1_ref as ref; ref.build()        # or run it: blender -b --python rk_k1_ref.py (writes rk_k1_ref.blend)

Every box is (x0, x1, y0, y1, z0, z1) in the builder's kitchen frame (Unity: y up, z north); Blender = (x, z, y).
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy   # noqa: E402

# ------------------------------------------------------------------ RoyalKitchenBuilder
GalleryY, TableY, WallTop, Wall, Rail = 10.0, 4.4, 24.0, .5, 1.2
TierY = (10.0, 6.7, 3.4, 0.0)
RoomX0, RoomX1, RoomZ1 = -38.0, 52.0, 112.0
GalleryX1, GalleryZ1, DoorHalf = 8.0, 8.0, 6.0
LaneX0, LaneX1, ScreenX1, DresserZ0, LaneZ0, LaneZ1 = -34.0, -28.0, -27.0, 8.0, 20.0, 61.0
TableX0, TableZ0, TableZ1 = -34.0, 61.0, 69.0
PipeX0, PipeX1, PipeZ0 = -33.8, -32.8, 60.6
# ------------------------------------------------------------------ RoyalKitchenTimes
RackZ = (12.0, 16.0, 20.0)
GapX = (-32.5, -29.5)
Plate, Slot, GapW, RackRows, RackShelf = 1.35, .3, 1.5, 2, .1
RackH = Plate * RackRows + RackShelf          # 2.8
HandfulPlates = 5 * RackRows
Drums, DrumD, DrumL, DrumGap, DrumZ0, DrumFloor, DrumX, Shell = 5, 5.0, 5.0, 1.5, 24.0, .4, -31.0, .2
DrumY = DrumFloor + DrumD * .5                # 2.9
BrushH, BrushW, BrushReach, BrushAway = .5, 2.4, 4.0, 6.0
PumpPivot = (DrumX, 6.8, 55.0)
HandleL, PumpLowDeg, RingW = 5.2, -64.7, 3.0


def DrumStart(i):
    return DrumZ0 + i * (DrumL + DrumGap)


def GapZ(k):
    return DrumStart(k) + DrumL + DrumGap * .5


def boxes():
    """name -> (x0, x1, y0, y1, z0, z1) (Unity kitchen frame)."""
    b = {
        "west wall": (RoomX0 - Wall, RoomX0, 0, WallTop, -Wall, RoomZ1 + Wall),
        "south wall W of door": (RoomX0, -DoorHalf, GalleryY, WallTop, -Wall, 0),
        "south wall E of door": (DoorHalf, RoomX1, 0, WallTop, -Wall, 0),
        "south wall over door": (-DoorHalf, DoorHalf, GalleryY + 5, WallTop, -Wall, 0),
        "gallery": (RoomX0, GalleryX1, 0, GalleryY, 0, GalleryZ1),
        "gallery rail": (LaneX1, GalleryX1, GalleryY, GalleryY + Rail, GalleryZ1 - .3, GalleryZ1),
        "gallery shut east end": (GalleryX1, GalleryX1 + Wall, GalleryY, GalleryY + 4, 0, GalleryZ1),
        "dresser west board": (RoomX0, LaneX0, 0, GalleryY + 4, DresserZ0, LaneZ0),
        "stone sinks": (RoomX0, LaneX0, 0, TableY, LaneZ0, LaneZ1),
        "tiled screen": (LaneX1, ScreenX1, 0, TableY, LaneZ0, LaneZ1),
        "sink end by worktable": (RoomX0, TableX0, 0, 8, LaneZ1, TableZ1),
        "riser pipe": (PipeX0, PipeX1, 0, TableY, PipeZ0, TableZ0),
        "pump column": (-36.7, -35.3, TableY, PumpPivot[1] + .6, PumpPivot[2] - .7, PumpPivot[2] + .7),
    }
    z = DresserZ0
    for r in range(3):
        z1, top = RackZ[r], TierY[r]
        b["dresser tier %d" % (r + 1)] = (LaneX0, LaneX1, 0, top, z, z1)
        b["dresser east board %d" % (r + 1)] = (LaneX1, LaneX1 + Wall, 0, top + 4, z, z1)
        b["rack %d" % (r + 1)] = (LaneX0, LaneX1, top, top + RackH, z1 - Plate, z1)
        if r > 0:
            b["cubby front %d" % (r + 1)] = (LaneX0, LaneX1, top + RackH, TierY[r - 1] + RackH, z1 - Plate, z1)
        z = z1
    for i in range(Drums):
        z0 = DrumStart(i)
        r = DrumD * .5 + Shell
        b["drum %d" % (i + 1)] = (DrumX - r, DrumX + r, DrumY - r, DrumY + r, z0, z0 + DrumL)
    for k in range(Drums - 1):
        b["brush %d" % (k + 1)] = (DrumX - BrushW * .5, DrumX + BrushW * .5, DrumFloor, DrumFloor + BrushH, GapZ(k) - .3, GapZ(k) + .3)
    px, py, pz = PumpPivot
    b["pump handle (level)"] = (px - .2, px + .2, py - .2, py + .2, pz, pz + HandleL)
    b["pump ring"] = (px - RingW * .5, px + RingW * .5, py - .5, py + .1, pz + HandleL - .3, pz + HandleL + .3)
    return b


def to_blender(bx):
    x0, x1, y0, y1, z0, z1 = bx
    return (x0, x1, z0, z1, y0, y1)   # Blender x, y(=Unity z), z(=Unity y)


def build(names=None, collection_name="K1 grey box"):
    col = bpy.data.collections.get(collection_name) or bpy.data.collections.new(collection_name)
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    mat = bpy.data.materials.get("K1 ref") or bpy.data.materials.new("K1 ref")
    mat.diffuse_color = (.2, .6, 1.0, .25)
    objs = []
    for name, bx in boxes().items():
        if names and not any(n in name for n in names):
            continue
        x0, x1, y0, y1, z0, z1 = to_blender(bx)
        me = bpy.data.meshes.new("ref " + name)
        vs = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
        fs = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        me.from_pydata(vs, [], fs)
        me.materials.append(mat)
        ob = bpy.data.objects.new("ref " + name, me)
        ob.display_type = "WIRE"
        ob.hide_render = True
        col.objects.link(ob)
        objs.append(ob)
    return objs


if __name__ == "__main__":
    build()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_ref.blend"))
