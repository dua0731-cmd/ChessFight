# R1178: the few materials the courts need that no section has as an asset (the stair hall makes its own in code). Writes
# Assets/Resources/PawnRushCourts/Materials/<name>.mat and its .meta: plain URP Lit; and the king's flags' pictures.
#   python court_materials.py [name ...]   (plain_stone.py first: the flag yard's stone is its picture)
import math
import os
import re
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import court_kit as K

FOLDER = "Assets/Resources/PawnRushCourts/Materials"
TEMPLATE = "Assets/Resources/PawnRushCorridors/Materials/PR_Cor13_FrostGlass.mat"

PICTURES = "Assets/Art/PawnRushCourts/Textures"
DRILL = PICTURES + "/PRC_DrillStone_Albedo.png"
STABLES = "Assets/Resources/KnightStables/Models/"
WAR = "Assets/Resources/PawnRushLibrary/WarProps/"
ROBES = "Assets/Art/RoyalWardrobe/Textures/"

# name: base colour, smoothness, metallic, picture (a texture's path) and its repeats a metre, emission
TABLE = {
    # the grand stair hall's (Course01v4Builder.GrandStairHall*.cs: CeilingMaterial, MatteSilver, the stair's carpet)
    "PRC_SkyPane": ((.86, .93, 1.), .35, 0., None, 1., (.63, .714, .816)),
    "PRC_WindowSilver": ((.74, .75, .77), .22, .7, None, 1., None),
    "PRC_HallCarpet": ((1., 1., 1.), .12, 0., "Assets/Resources/PawnRushGrandStairHall/HallCarpet.png", .5, None),
    # the flag drill yard's: its walls' pale stone (FlagDrillYardStones), and the honey stone of its gateway, balustrades and
    # arcade, whose models have three plain colours (stone_a, _b, _c)
    "PRC_DrillStone": ((1., 1., 1.), .12, 0., DRILL, .4, None),
    "PRC_DrillHoney": ((.978, .946, .823), .12, 0., DRILL, .4, None),
    "PRC_DrillHoneyWarm": ((.916, .827, .631), .12, 0., DRILL, .4, None),
    "PRC_DrillHoneyDeep": ((.831, .709, .532), .12, 0., DRILL, .4, None),
    # the knight stables': its models' pictures (they have no materials of their own, KnightStablesDressing.Pictures)
    "PRC_StableTimber": ((1., 1., 1.), .25, 0., STABLES + "Z1/Z1_B03_stall_timber/z1_r1095_timber.png", .8, None),
    "PRC_StableBoards": ((1., 1., 1.), .25, 0., STABLES + "Z1/Z1_B01_stall_roofs/z1_r1095_boards.png", .8, None),
    "PRC_StablePlanks": ((1., 1., 1.), .25, 0., STABLES + "Z1/Z1_B05a_stall_partition/z1_r1095_planks.png", .8, None),
    "PRC_StableSlate": ((1., 1., 1.), .4, 0., STABLES + "Z1/Z1_B01_stall_roofs/z1_r1095_slate.png", 1., None),
    "PRC_StableRed": ((1., 1., 1.), .3, 0., PICTURES + "/PRC_StableRed_Albedo.png", .8, None),
    "PRC_Straw": ((1., 1., 1.), .15, 0., STABLES + "Z1/Z1_A01_hay_bale/z1_r1095_straw.png", 1., None),
    "PRC_StrawEnd": ((1., 1., 1.), .15, 0., STABLES + "Z1/Z1_A01_hay_bale/z1_r1095_straw_end.png", 1., None),
    "PRC_StableBanner": ((1., 1., 1.), .2, 0., STABLES + "Z3/Z3_B20_banner_lining/z3_flag_banner.png", 1., None),
    "PRC_RidingSand": ((1., 1., 1.), .08, 0., STABLES + "Z2/Z2_R14_ring_floor/z2_r1072_ring_sand.png", .3, None),
    # the rampart's: its flags are the castle stone in the colour of the rampart's own wall walks; its walls are tints of it in the layout
    "PRC_FortFlags": ((.87, 1.01, 1.07), .14, 0., PICTURES + "/PRC_CastleStone_Albedo.png", .33, None),
    "PRC_FortFlagsWarm": ((.93, 1.065, 1.13), .14, 0., PICTURES + "/PRC_CastleStone_Albedo.png", .33, None),
    "PRC_FortFlagsDeep": ((.765, .885, .94), .14, 0., PICTURES + "/PRC_CastleStone_Albedo.png", .33, None),
    # R1192, the passages (passage.py) into the late sections, whose own looks are made in code: the war room's stones, paint,
    # banner and map (Course01v4Builder.LibraryLooks), the king's cabinet's walls, carpet and papers (KingsCabinetBuilder)
    "PRC_WarStone": ((.945, .90, .855), .12, 0., WAR + "LibraryMarble.png", .33, None),
    "PRC_WarFloor": ((.88, .83, .80), .2, 0., WAR + "LibraryMarble.png", .33, None),
    "PRC_WarTeal": ((.30, .44, .47), .3, 0., None, 1., None),
    "PRC_WarCloth": ((.33, .56, .60), .06, 0., None, 1., None),
    "PRC_RookBanner": ((1., 1., 1.), .1, 0., WAR + "LibraryBanner.png", 1., None),
    "PRC_CampaignMap": ((1., 1., 1.), .1, 0., WAR + "LibraryCampaignMap.png", 1., None),
    "PRC_Globe": ((1., .95, .86), .6, 0., None, 1., (1.0, .84, .60)),
    "PRC_BookCloth": ((.35, .072, .078), .06, 0., None, 1., None),
    "PRC_CabinetWall": ((.337, .376, .455), .3, 0., None, 1., None),
    "PRC_CabinetFloor": ((.80, .785, .755), .25, 0., WAR + "LibraryMarble.png", .33, None),
    "PRC_CabinetCarpet": ((.62, .169, .169), .08, 0., None, 1., None),
    "PRC_SignGold": ((.95, .66, .20), .38, .35, None, 1., None),              # emblems lying flat: a course's own gold mirrors one dark spot of the room
    "PRC_CabinetPaper": ((.965, .945, .894), .1, 0., None, 1., None),
    # the chapel's colours where its passage is still in the court's light (its own look reads none: ChapelLook), its window
    "PRC_ChapelWall": ((.941, .898, .808), .12, 0., None, 1., None),
    "PRC_ChapelMarble": ((.98, .961, .918), .4, 0., None, 1., None),
    "PRC_ChapelBlue": ((.298, .439, .722), .3, 0., None, 1., None),
    "PRC_ChapelCloth": ((.247, .373, .651), .08, 0., None, 1., None),
    "PRC_ChapelGold": ((1., .80, .36), .55, .35, None, 1., None),
    "PRC_ChapelWater": ((.36, .80, .90), .85, 0., None, 1., (.12, .30, .34)),
    "PRC_GlassBlue": ((.16, .30, .78), .6, 0., None, 1., (.14, .30, .86)),
    "PRC_GlassAqua": ((.30, .72, .84), .6, 0., None, 1., (.26, .66, .80)),
    "PRC_GlassRose": ((.86, .34, .50), .6, 0., None, 1., (.80, .26, .42)),
    "PRC_GlassGold": ((1., .76, .30), .6, 0., None, 1., (.98, .66, .20)),
    "PRC_GlassPale": ((.88, .94, 1.), .6, 0., None, 1., (.74, .84, .96)),
    # the royal wardrobe's (R1154), its own pictures and tints on plain Lit: its pieces' shader reads the room's light, which
    # the passage has not. Its floor (doorway) lies thinner and thinner over the room's own, its blue marble alone is in the
    # chessboard.
    "PRC_WardrobeInk": ((.91, 1.10, 1.03), .4, 0., ROBES + "RW_Ink_Albedo.png", .5, None),
    "PRC_WardrobeWalnut": ((.97, 1.05, 1.03), .5, 0., ROBES + "RW_Walnut_Albedo.png", .5, None),
    "PRC_WardrobeWalnutDark": ((.52, .59, .65), .3, 0., ROBES + "RW_Walnut_Albedo.png", .5, None),
    "PRC_WardrobePlaster": ((.90, .84, .74), .12, 0., ROBES + "RW_Plaster_Albedo.png", .5, None),
    "PRC_WardrobePlasterDeep": ((.80, .72, .62), .12, 0., ROBES + "RW_Plaster_Albedo.png", .5, None),
    "PRC_WardrobeMarble": ((1.06, 1., .93), .5, 0., ROBES + "RW_MarbleCream_Albedo.png", .3, None),
    "PRC_WardrobeFloor": ((.91, .91, .94), .6, 0., PICTURES + "/PRC_WardrobeFloor_Albedo.png", 1., None),
    "PRC_WardrobeSlate": ((.91, .91, .94), .6, 0., PICTURES + "/PRC_WardrobeSlate_Albedo.png", .3037, None),
    "PRC_WardrobeVelvet": ((.93, .81, .92), .15, 0., ROBES + "RW_Claret_Albedo.png", .7, None),
    "PRC_WardrobePink": ((.72, .30, .42), .35, 0., None, 1., None),
    "PRC_WardrobeGarments": ((1., 1., 1.), 1., 1., ROBES + "RW_Rails_Albedo.png", 1., None),
    # the king's colours: the flag on a mast, the banner on a wall
    "PRC_KingsStandard": ((1., 1., 1.), .1, 0., PICTURES + "/PRC_KingsStandard.png", 1., None),
    "PRC_KingsBanner": ((1., 1., 1.), .1, 0., PICTURES + "/PRC_KingsBanner.png", 1., None),
}

# A material's further pictures: its relief, its metal and shine.
MAPS = {"PRC_WardrobeGarments": {"_BumpMap": ROBES + "RW_Rails_Normal.png", "_MetallicGlossMap": ROBES + "RW_Rails_Metal.png"}}
WORDS = {"_BumpMap": "_NORMALMAP", "_MetallicGlossMap": "_METALLICSPECGLOSSMAP"}

# Laid thin over another surface, as much of it as its picture's alpha says; drawn before all that shines or smokes over it.
THIN = {"PRC_WardrobeFloor"}

# The royal wardrobe's floor before its doorway (metres in the courts' frame, p34_wardrobe.py `more`): how much of the room's
# picture a metre takes (its hall.fbx), half its width, where it begins, the doorway, how far it goes in under the room's.
DOORWAY = dict(laid=.80523849 / 15., half=6.1, start=42.81, door=46., under=.06)


def text(name, colour, smooth, metal, picture, tile, glow):
    t = open(os.path.join(K.ROOT, TEMPLATE), encoding="utf8").read()
    t = t.replace("m_Name: PR_Cor13_FrostGlass", "m_Name: " + name)
    if picture:
        g = re.search("guid: ([0-9a-f]+)", open(os.path.join(K.ROOT, picture + ".meta"), encoding="utf8").read()).group(1)
        for slot in ("_BaseMap", "_MainTex"):
            t = re.sub(r"(- %s:\n\s+m_Texture: )\{fileID: 0\}(\n\s+m_Scale: )\{x: 1, y: 1\}" % slot,
                       r"\g<1>{fileID: 2800000, guid: %s, type: 3}\g<2>{x: %g, y: %g}" % (g, tile, tile), t)
    colours = "r: %g, g: %g, b: %g, a: 1" % colour
    for slot in ("_BaseColor", "_Color"):
        t = re.sub(r"- %s: \{[^}]*\}" % slot, "- %s: {%s}" % (slot, colours), t)
    t = re.sub(r"- _Smoothness: [\d.]+", "- _Smoothness: %g" % smooth, t)
    t = re.sub(r"- _Metallic: [\d.]+", "- _Metallic: %g" % metal, t)
    if glow:
        t = re.sub(r"- _EmissionColor: \{[^}]*\}", "- _EmissionColor: {r: %g, g: %g, b: %g, a: 1}" % glow, t)
        t = t.replace("m_ValidKeywords: []", "m_ValidKeywords:\n  - _EMISSION")
        t = re.sub(r"m_LightmapFlags: \d+", "m_LightmapFlags: 2", t)
    maps = MAPS.get(name, {})
    for slot, more in maps.items():
        g = re.search("guid: ([0-9a-f]+)", open(os.path.join(K.ROOT, more + ".meta"), encoding="utf8").read()).group(1)
        t = re.sub(r"(- %s:\n\s+m_Texture: )\{fileID: 0\}" % slot, r"\g<1>{fileID: 2800000, guid: %s, type: 3}" % g, t)
    if maps:
        t = t.replace("m_ValidKeywords: []", "m_ValidKeywords:\n" + "\n".join("  - " + w for w in sorted(WORDS[slot] for slot in maps)))
        t = re.sub(r"- _GlossMapScale: [\d.]+", "- _GlossMapScale: 1", t)
    if name in THIN:
        t = t.replace("m_ValidKeywords: []", "m_ValidKeywords:\n  - _SURFACE_TYPE_TRANSPARENT").replace("RenderType: Opaque", "RenderType: Transparent")
        t = t.replace("m_CustomRenderQueue: -1", "m_CustomRenderQueue: 2950").replace("  - MOTIONVECTORS\n", "  - MOTIONVECTORS\n  - DepthOnly\n  - SHADOWCASTER\n")
        for slot, value in (("_Surface", 1), ("_SrcBlend", 5), ("_DstBlend", 10), ("_DstBlendAlpha", 10), ("_ZWrite", 0), ("_BlendModePreserveSpecular", 0), ("_QueueOffset", -50)):
            t, n = re.subn(r"- %s: -?[\d.]+" % slot, "- %s: %g" % (slot, value), t)
            assert n == 1, slot
    return t


def crown(d, cx, cy, w, gold, dark):
    """The king's crown as on the palace's arms (palace_front.crest), w across, its band's foot at cy."""
    h = w * .62
    band = w * .14
    foot, top = cy, cy - band
    spikes = [(-.5, .74), (-.25, .62), (0., 1.), (.25, .62), (.5, .74)]
    points = [(cx - w * .46, top)]
    for i, (x, k) in enumerate(spikes):
        points.append((cx + x * w * 1.04, top - (h - band) * k))
        if i < 4:
            points.append((cx + (x + .125) * w, top - (h - band) * .26))
    points.append((cx + w * .46, top))
    d.polygon(points, fill=gold)
    d.rectangle((cx - w * .46, top - 1, cx + w * .46, foot), fill=gold)
    for x, k in spikes:
        r = w * (.062 if x else .075)
        px, py = cx + x * w * 1.04, top - (h - band) * k - r * .5
        d.ellipse((px - r, py - r, px + r, py + r), fill=gold)
    d.rectangle((cx - w * .46, top + band * .12, cx + w * .46, top + band * .24), fill=dark)
    for i in range(5):
        r, px = w * .026, cx + (i - 2) * w * .19
        d.ellipse((px - r, foot - band * .42 - r, px + r, foot - band * .42 + r), fill=dark)


def flags():
    """The king's colours, woven: a gold crown and border on navy; the banner's foot is fringed."""
    navy, deep, gold = (37, 62, 140), (26, 43, 100), (226, 172, 62)
    for name, (w, h), size, at in (("PRC_KingsStandard", (1024, 640), 400, (.5, .70)), ("PRC_KingsBanner", (448, 1024), 268, (.5, .47))):
        k = 2
        im = Image.new("RGB", (w * k, h * k), navy)
        d = ImageDraw.Draw(im)
        for inset, wide in ((22, 20), (56, 5)):
            d.rectangle([(inset + wide / 2) * k] * 2 + [(w - inset - wide / 2) * k, (h - inset - wide / 2) * k], outline=gold, width=wide * k)
        if name == "PRC_KingsBanner":
            y = int(h * .60) * k
            for i, u in enumerate((-1, 0, 1)):                     # three lozenges under the crown
                cx, cy, r = (w * .5 + u * w * .2) * k, y + (0 if u else 24 * k), 26 * k
                d.polygon([(cx, cy - r * 1.35), (cx + r, cy), (cx, cy + r * 1.35), (cx - r, cy)], fill=gold)
            f = int(h * .955) * k
            d.rectangle((0, f, w * k, h * k), fill=gold)
            for x in range(0, w * k, 11 * k):
                d.line((x, f + 6 * k, x, h * k), fill=(150, 106, 30), width=2 * k)
        crown(d, w * at[0] * k, h * at[1] * k, size * k, gold, deep)
        im = im.resize((w, h), Image.LANCZOS)
        a = np.asarray(im, np.float32)
        rng = np.random.default_rng(1178)
        yy, xx = np.mgrid[0:h, 0:w]
        weave = ((xx // 2 + yy // 2) % 2) * .035 - .0175
        cloud = np.asarray(Image.fromarray((rng.random((h // 64 + 1, w // 64 + 1)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255 - .5
        a = a * (1 + weave + cloud * .10 + (rng.random((h, w)) - .5) * .03)[..., None]
        rel = "%s/%s.png" % (PICTURES, name)
        done = Image.fromarray(np.clip(a + .5, 0, 255).astype(np.uint8))
        if name == "PRC_KingsBanner":
            done = done.transpose(Image.ROTATE_90)                     # FlagDrillYardFlags runs u down a banner, from its rod to its hem
        done.save(os.path.join(K.ROOT, rel))
        meta = open(os.path.join(K.ROOT, "Assets/Art/PawnRushMiniGames/Early/Textures/PR_A_CrownBanner_BaseColor.png.meta"), encoding="utf8").read()
        K.write(rel + ".meta", re.sub(r"guid: [0-9a-f]+", "guid: " + K.guid(rel), meta, count=1))
        print(rel)


def paint():
    """The stall doors' red, on boards: the stables' timber picture with its colour washed out (the doors' own is an atlas)."""
    like = STABLES + "Z1/Z1_B03_stall_timber/z1_r1095_timber.png"
    g = np.asarray(Image.open(os.path.join(K.ROOT, like)).convert("L"), np.float32)
    g = g / g.mean()
    a = np.array([193., 55., 37.]) * (1 + (g - 1) * .55)[..., None]
    rel = PICTURES + "/PRC_StableRed_Albedo.png"
    Image.fromarray(np.clip(a + .5, 0, 255).astype(np.uint8)).save(os.path.join(K.ROOT, rel))
    meta = open(os.path.join(K.ROOT, like + ".meta"), encoding="utf8").read()
    K.write(rel + ".meta", re.sub(r"guid: [0-9a-f]+", "guid: " + K.guid(rel), meta, count=1))
    print(rel)


def doorway():
    """The royal wardrobe's floor before its doorway, as the passage's light shows it: the room's picture where the room lays
    it, thinner and thinner toward the doorway. Under it lies the room's floor in the room's own light, which may be seven
    times darker: so the one goes over into the other on the way in and not on a line."""
    like, (w, h) = ROBES + "RW_Floor_Albedo.png", (2048, 512)
    src = np.asarray(Image.open(os.path.join(K.ROOT, like)).convert("RGB"), np.float32)
    at, size = DOORWAY, len(src)
    x = -at["half"] + 2 * at["half"] * (np.arange(w) + .5) / w
    z = (at["door"] + at["under"] - (at["door"] + at["under"] - at["start"]) * (np.arange(h) + .5) / h)[:, None]     # (its top row lies at the doorway)
    col, row = (at["laid"] * (x - (z - at["door"]))) * size - .5, (1 - at["laid"] * (-x - (z - at["door"]))) * size - .5
    i, j = np.floor(col).astype(int), np.floor(row).astype(int)
    def cubic(f):
        return np.stack([((-.5 * f + 1) * f - .5) * f, (1.5 * f - 2.5) * f * f + 1, ((-1.5 * f + 2) * f + .5) * f, (.5 * f - .5) * f * f], -1)
    a, b = cubic(col - i), cubic(row - j)
    out = sum((b[..., m] * a[..., n])[..., None] * src[(j + m - 1) % size, (i + n - 1) % size] for m in range(4) for n in range(4))
    # darker toward the walls: what lies thin over another surface takes none of the game's shade for corners
    out *= np.interp(np.abs(x), (4., 5., 5.5, 5.8, 6.1), (1., .95, .87, .8, .76))[None, :, None]
    # as much of it at every step as makes the way from light to dark look even
    s, dark = np.clip((z - at["start"]) / (at["door"] - at["start"]), 0, 1), .2
    thin = (dark ** s - dark) / (1 - dark) * 255 * np.ones((1, w))
    rel = PICTURES + "/PRC_WardrobeFloor_Albedo.png"
    Image.fromarray(np.clip(np.concatenate([out, thin[..., None]], -1) + .5, 0, 255).astype(np.uint8)).save(os.path.join(K.ROOT, rel))
    meta = open(os.path.join(K.ROOT, like + ".meta"), encoding="utf8").read()
    meta = re.sub(r"wrap([UV]): 0", r"wrap\1: 1", re.sub(r"guid: [0-9a-f]+", "guid: " + K.guid(rel), meta, count=1))
    K.write(rel + ".meta", meta)
    print(rel)


def sky():
    """The sky's wall (SectionCourtSky): the game's sky material on the wall's shader."""
    t = open(os.path.join(K.ROOT, "Assets/Resources/Gfx/GfxSky.mat"), encoding="utf8").read()
    shader = re.search("guid: ([0-9a-f]+)", open(os.path.join(K.ROOT, "Assets/Shaders/URP/GfxSkyWall.shader.meta"), encoding="utf8").read()).group(1)
    t = t.replace("m_Name: GfxSky", "m_Name: PRC_SkyWall")
    t = re.sub(r"(m_Shader: \{fileID: 4800000, guid: )[0-9a-f]+", r"\g<1>" + shader, t)
    rel = FOLDER + "/PRC_SkyWall.mat"
    K.write(rel, t)
    K.write(rel + ".meta", META % K.guid(rel))
    print(rel)


def marble():
    """R1203: the grand stair hall's white marble (JY's, Look3/Hall3_Stone.mat: its colour, clouds and veins) for the passage into it, on
    the stone the hall wore before: that one is lit like all else in a passage, the hall's own reads a light baked for the hall alone."""
    t = open(os.path.join(K.ROOT, "Assets/Art/PawnRushMap/Resources/PR_PalaceStone.mat"), encoding="utf8").read()
    hall = open(os.path.join(K.ROOT, "Assets/Resources/PawnRushGrandStairHall/Look3/Hall3_Stone.mat"), encoding="utf8").read()
    t = t.replace("m_Name: PR_PalaceStone", "m_Name: PRC_HallMarble")
    for slot, its in (("_BaseColor", "_Base"), ("_ShadeColor", "_Cool"), ("_VeinColor", "_Vein")):
        colour = re.search(r"- %s: (\{[^}]*\})" % its, hall).group(1)
        t = re.sub(r"- %s: \{[^}]*\}" % slot, "- %s: %s" % (slot, colour), t)
    for slot, value in (("_CloudScale", .36), ("_Glossiness", .5), ("_GrainScale", 1), ("_Variation", 1)):       # (polished: no grain of a sandstone's)
        t = re.sub(r"- %s: [\d.]+" % slot, "- %s: %g" % (slot, value), t)
    rel = FOLDER + "/PRC_HallMarble.mat"
    K.write(rel, t)
    K.write(rel + ".meta", META % K.guid(rel))
    print(rel)


META = """fileFormatVersion: 2
guid: %s
NativeFormatImporter:
  externalObjects: {}
  mainObjectFileID: 2100000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

if __name__ == "__main__":
    for f in (FOLDER, "Assets/Art/PawnRushCourts", PICTURES):
        K.folder(f)
    only = sys.argv[1:]
    if not only:
        flags()
        paint()
        sky()
    if not only or "PRC_WardrobeFloor" in only:
        doorway()
    if not only or "PRC_HallMarble" in only:
        marble()
    for name, row in TABLE.items():
        if only and name not in only:
            continue
        rel = "%s/%s.mat" % (FOLDER, name)
        K.write(rel, text(name, *row))
        K.write(rel + ".meta", META % K.guid(rel))
        print(rel)
