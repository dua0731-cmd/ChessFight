"""Royal kitchen K1 (rk-west, R1097): the south wall (face z 0, x 52 -> -38, the servants' door in its middle) and the west
wall (face x -38, z 0 -> 96) from rk_walls.py. rk-north continues the west wall from z 96, rk-mid owns the south-east
corner (my run stops square on it, no pier).

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k1_room_walls.py

  - south, east of the door: x 52 -> 7.5, five bays (full height: the floor is 0 there; under the gallery, x < 8, hidden).
  - the door: x 7.5 -> -7.5, rk_walls.door_bay - the opening exactly the builder's (x -6..6, y 10..15), jamb piers
    1.5 m either side, the lintel, the brick relieving arch.
  - south, west of the door: x -7.5 -> -38, three bays standing on the gallery (z0 10, a two-course ashlar dado to 13.5).
  - west: z 0 -> 96, ten bays of 9.6 m, a pier on every bay line and at z 96 (where rk-north goes on).
Writes rk_k1_room_walls.blend, stills/k1/room_walls_*.png.
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402
import rk_walls as w   # noqa: E402
import rk_k1_ref as ref   # noqa: E402
import bpy   # noqa: E402

OUT = os.path.join(HERE, "stills", "k1")
REF = os.path.join(OUT, "ref")
GALLERY_BASE_TOP = 13.5   # over the gallery (10): two ashlar courses, then the string course


def build(collection=None):
    col = collection or bpy.data.collections.new("K1 walls")
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    objs = []
    objs += w.wall_run("RK south wall E", (52.0, 0.0), (7.5, 0.0), 5, last_pier=False, seed=10, collection=col)
    objs.append(w.door_bay("RK servants' door", 15.0, 2 * ref.DoorHalf, ref.GalleryY, ref.GalleryY + 5.0, seed=12,
                           collection=col, frame=w.run_frame((7.5, 0.0), (-7.5, 0.0))))
    objs += w.wall_run("RK south wall W", (-7.5, 0.0), (-38.0, 0.0), 3, z0=ref.GalleryY, base_top=GALLERY_BASE_TOP,
                       seed=20, collection=col)
    objs += w.wall_run("RK west wall", (-38.0, 0.0), (-38.0, 96.0), 10, last_pier="centre", seed=30, collection=col)
    return objs


def main():
    w.clear_scene()
    objs = build()
    ref.build(["wall", "gallery", "dresser west", "stone sinks"])
    uniq = {o.data.name: o for o in objs}
    print("[k1 room walls] %d objects, %d unique meshes, %d tris (unique)" % (len(objs), len(uniq), k.tris(uniq.values())))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rk_k1_room_walls.blend"))
    # the south-west corner from the room (concept C's side), one west wall bay close
    w.render(os.path.join(OUT, "room_walls_sw.png"), (-22.0, 20.0, 12.0), 135, 8, 75, size=(1400, 900), lens=35)
    bay = w.render(os.path.join(OUT, "room_walls_bay.png"), (-38.0, 43.2, 12.0), 75, 6, 60, size=(700, 1000), lens=50)
    w.compare3(os.path.join(REF, "A01_wall_bay.png"), os.path.join(REF, "C_wall_north.png"), bay,
               os.path.join(OUT, "room_walls_bay_compare.png"))
    door = w.render(os.path.join(OUT, "room_walls_door.png"), (0.0, 0.0, 15.0), 180, 8, 55, size=(1200, 900), lens=40)


if __name__ == "__main__":
    main()
