"""Royal portrait gallery (R1083 set-up, pg-floor): cut each part out of its Codex sheet into stills/g<zone>/ref/<part>.png,
the picture each part's compare still is set against (PLAN.md 0 and 4).

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python pg_crop_refs.py -- [g0 g1 g2]

Blender's own image API (its bundled python has no PIL). Each part is a rough box in the sheet as fractions of its width and
height (read off the 1536 x 1024 sheets); with trim=True the box is shrunk to the non-white pixels in it plus a margin (the
sheets are white-backed), so a rough box is enough. Concept crops and the material swatches keep their box (trim=False).
Other zones may import cut() with their own table.
"""
import os, sys
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SHEETS = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "PortraitGalleryAssets", "AssetRefs")
CONCEPT = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "PortraitGalleryConcept")
W0, H0 = 1536.0, 1024.0   # the frame the boxes below were read in


def B(x0, y0, x1, y1):
    return (x0 / W0, y0 / H0, x1 / W0, y1 / H0)


# zone -> [(part name, source file, box, trim)]
PARTS = {
    "g0": [
        # PG_T1 material swatches: four by three, read left to right, top to bottom (PLAN 2-2 slot names).
        *[(f"T1_{name}", "PG_T1_material_swatches.png",
           B(128 + 323 * (i % 4) + 6, 18 + 331 * (i // 4) + 6, 438 + 323 * (i % 4) - 6, 338 + 331 * (i // 4) - 6), False)
          for i, name in enumerate(["fabric", "stone", "walnut", "wood", "gold", "iron",
                                    "mesh", "plaster", "floor", "carpet", "ivory", "ebony"])],
        # PG_A03 frames: the gilt profile and its carvings every frame in the gallery shares.
        ("A03_frame_large_ornate", "PG_A03_frames_portraits.png", B(5, 285, 428, 695), True),
        ("A03_frame_medium_plain", "PG_A03_frames_portraits.png", B(432, 325, 664, 690), True),
        ("A03_frame_oval", "PG_A03_frames_portraits.png", B(662, 330, 868, 690), True),
        ("A03_frame_narrow", "PG_A03_frames_portraits.png", B(868, 355, 1026, 675), True),
        ("A03_frame_back_empty", "PG_A03_frames_portraits.png", B(1026, 300, 1348, 690), True),
        ("A03_moulding_section", "PG_A03_frames_portraits.png", B(1350, 420, 1532, 665), True),
        # PG_A01 wall bay: the walnut wainscot and the cream stone cornice (the common mouldings; the bay itself is G8's).
        ("A01_wall_bay_wainscot_cornice", "PG_A01_hall_wall_bays.png", B(12, 225, 240, 835), True),
        ("A01_corner_wainscot_cornice", "PG_A01_hall_wall_bays.png", B(1230, 500, 1520, 825), True),
        # PG_A13 people (the sheet's): left to right.
        ("A13_frame_worker_rook", "PG_A13_gallery_people.png", B(25, 290, 268, 820), True),
        ("A13_worker_knight", "PG_A13_gallery_people.png", B(268, 295, 498, 820), True),
        ("A13_keeper_bishop_black", "PG_A13_gallery_people.png", B(500, 260, 755, 820), True),
        ("A13_restorer_bishop", "PG_A13_gallery_people.png", B(758, 280, 1005, 820), True),
        ("A13_storekeeper_rook_black", "PG_A13_gallery_people.png", B(1005, 290, 1278, 820), True),
        ("A13_servant_knight_black", "PG_A13_gallery_people.png", B(1280, 300, 1510, 820), True),
        # The concept's people (chess-piece bodies with round faces) - the other answer to the A13 question.
        ("C0_people_bishop_worker", "PG_C0_gallery_mood.png", B(300, 740, 450, 1020), False),
        ("C0_people_keeper", "PG_C0_gallery_mood.png", B(955, 770, 1085, 1020), False),
        ("C0_people_knight_frame_carriers", "PG_C0_gallery_mood.png", B(565, 690, 850, 925), False),
        ("C1_people_frame_carriers", "PG_C1_workshop_frames.png", B(950, 680, 1230, 905), False),
        ("C2_people_rook_pushing", "PG_C2_portrait_door.png", B(640, 495, 850, 755), False),
        ("C3_people_keeper_lamp", "PG_C3_servants_stair_eyes.png", B(1010, 640, 1150, 880), False),
    ],
    "g1": [
        ("A01_foyer_arch", "PG_A01_hall_wall_bays.png", B(380, 255, 905, 830), True),
        ("A04_crate_long", "PG_A04_workshop_crates.png", B(15, 600, 435, 808), True),
        ("A04_crate_end", "PG_A04_workshop_crates.png", B(455, 600, 628, 808), True),
        ("A04_shavings_pile", "PG_A04_workshop_crates.png", B(640, 680, 820, 795), True),
        ("A04_workbench", "PG_A04_workshop_crates.png", B(805, 540, 1165, 815), True),
        ("A04_easel_portrait", "PG_A04_workshop_crates.png", B(1180, 105, 1515, 815), True),
        ("A05_carried_frame_front", "PG_A05_carried_frame.png", B(55, 240, 812, 725), True),
        ("A05_carried_frame_side", "PG_A05_carried_frame.png", B(845, 245, 930, 725), True),
        ("A05_handle_bracket", "PG_A05_carried_frame.png", B(995, 400, 1195, 630), True),
        ("A05_support_pad", "PG_A05_carried_frame.png", B(1215, 515, 1435, 690), True),
        ("C1_crate_rows", "PG_C1_workshop_frames.png", B(200, 560, 1130, 905), False),
        ("C1_carried_frames", "PG_C1_workshop_frames.png", B(510, 410, 1060, 670), False),
        ("C1_whole", "PG_C1_workshop_frames.png", B(0, 80, 1536, 945), False),
    ],
    "g2": [
        ("A06_revolving_door", "PG_A06_portrait_door.png", B(5, 220, 515, 810), True),
        ("A06_door_wing", "PG_A06_portrait_door.png", B(530, 250, 730, 705), True),
        ("A06_axis_post", "PG_A06_portrait_door.png", B(760, 220, 920, 755), True),
        ("A06_niche_arch", "PG_A06_portrait_door.png", B(925, 250, 1305, 725), True),
        ("A06_bell", "PG_A06_portrait_door.png", B(1325, 285, 1525, 695), True),
        ("A07_passage_wall", "PG_A07_servants_passage.png", B(10, 360, 492, 770), True),
        ("A07_wooden_stair", "PG_A07_servants_passage.png", B(440, 385, 762, 775), True),
        ("A07_ladder", "PG_A07_servants_passage.png", B(752, 270, 935, 805), True),
        ("A07_eyehole_portrait_back", "PG_A07_servants_passage.png", B(955, 250, 1220, 775), True),
        ("A07_low_door", "PG_A07_servants_passage.png", B(1230, 400, 1520, 775), True),
        ("C2_whole", "PG_C2_portrait_door.png", B(0, 80, 1536, 945), False),
        ("C2_door_niche", "PG_C2_portrait_door.png", B(330, 80, 1205, 810), False),
        ("C3_whole", "PG_C3_servants_stair_eyes.png", B(0, 80, 1536, 945), False),
        ("C3_keeper_portraits", "PG_C3_servants_stair_eyes.png", B(480, 190, 1330, 900), False),
    ],
}


def load(path):
    img = bpy.data.images.load(path, check_existing=True)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    return img, px.reshape(h, w, 4)[::-1]   # top row first


def save(rgba, path):
    h, w = rgba.shape[:2]
    out = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    out.pixels.foreach_set(np.ascontiguousarray(rgba[::-1]).ravel())
    out.filepath_raw = path
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(out)


def _part_mask(ink, step=3, grow=2):
    """The connected ink nearest the box's centre (so a neighbour's edge inside a rough box is left out): flood fill on a
    coarse grid (step px a cell, grown by `grow` cells so a part's thin light edges stay joined)."""
    h, w = ink.shape
    gh, gw = (h + step - 1) // step, (w + step - 1) // step
    pad = np.zeros((gh * step, gw * step), bool)
    pad[:h, :w] = ink
    g = pad.reshape(gh, step, gw, step).any(axis=(1, 3))
    for _ in range(grow):
        d = g.copy()
        d[1:] |= g[:-1]; d[:-1] |= g[1:]; d[:, 1:] |= g[:, :-1]; d[:, :-1] |= g[:, 1:]
        g = d
    ys, xs = np.nonzero(g)
    if not len(ys):
        return ink
    k = np.argmin((ys - gh / 2.0) ** 2 + (xs - gw / 2.0) ** 2)
    seen = np.zeros_like(g)
    stack = [(ys[k], xs[k])]
    seen[ys[k], xs[k]] = True
    while stack:
        y, x = stack.pop()
        for ny, nx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
            if 0 <= ny < gh and 0 <= nx < gw and g[ny, nx] and not seen[ny, nx]:
                seen[ny, nx] = True
                stack.append((ny, nx))
    keep = np.repeat(np.repeat(seen, step, 0), step, 1)[:h, :w]
    return ink & keep


def cut(name, src, box, trim, folder, cache, margin=14, white=.93):
    path = os.path.join(SHEETS, src)
    if not os.path.exists(path):
        path = os.path.join(CONCEPT, src)
    if path not in cache:
        cache[path] = load(path)[1]
    a = cache[path]
    h, w = a.shape[:2]
    x0, y0, x1, y1 = int(box[0] * w), int(box[1] * h), int(box[2] * w), int(box[3] * h)
    if trim:
        sub = a[y0:y1, x0:x1, :3]
        ink = np.where(_part_mask(sub.min(axis=2) < white))
        if len(ink[0]):
            y0, y1 = y0 + max(0, ink[0].min() - margin), y0 + min(sub.shape[0], ink[0].max() + 1 + margin)
            x0, x1 = x0 + max(0, ink[1].min() - margin), x0 + min(sub.shape[1], ink[1].max() + 1 + margin)
    os.makedirs(folder, exist_ok=True)
    dst = os.path.join(folder, name + ".png")
    save(a[y0:y1, x0:x1].copy(), dst)
    return dst, (x1 - x0, y1 - y0)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    zones = argv or list(PARTS)
    cache = {}
    for z in zones:
        folder = os.path.join(HERE, "stills", z, "ref")
        for name, src, box, trim in PARTS[z]:
            dst, size = cut(name, src, box, trim, folder, cache)
            print(f"{z}  {name:36s} {size[0]:5d} x {size[1]:<5d} {os.path.relpath(dst, HERE)}")


if __name__ == "__main__":
    main()
