"""The rigged animals into Unity, without the editor (R1121, 2026-12-21, the user: "동물도 유니티에 넣어").

    blender -b --factory-startup --python rm_unity_animals.py

From animals/<animal>/ (the four rigging sessions' output, PLAN.md 11): <Animal>_rig.fbx and textures/*_{Albedo,Normal,
Roughness}.png. Writes, GUIDs fixed by the path (rm_unity_materials.py's writer):
  Assets/Resources/RoyalMenagerie/Animals/RM_A_<Animal>.fbx  (Unity makes its .meta; RoyalMenagerieDressing.Animals loads it)
  Assets/Art/RoyalMenagerie/Animals/RM_A_<Animal>_Albedo.png (alpha = 1 - roughness: URP Lit's smoothness) / _Normal.png
  Assets/Resources/RoyalMenagerie/Materials/RM_A_<Animal>.mat (URP Lit)
  the crab's five flat colours (no textures): RM_A_Crab<Part>.mat
"""
import os, shutil, sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_unity_materials as um   # noqa: E402
import rm_kit as k                # noqa: E402

ru = um.ru
ROOT = um.ROOT
ANIMALS = os.path.join(HERE, "animals")
FBX_REL = um.RES_REL + "/Animals"
ART_REL = um.ART_REL + "/Animals"
SIZE = 2048

# folder -> (Unity name, texture file prefix)
TEXTURED = {"tiger": ("Tiger", "Tiger"), "crocodile": ("Crocodile", "Crocodile"), "elephant": ("Elephant", "RM_Elephant"),
            "giraffe": ("Giraffe", "RM_Giraffe"), "kangaroo": ("Kangaroo", "RM_Kangaroo"), "orangutan": ("Orangutan", "RM_Orangutan")}
# the crab's slots (animals/crab/rm_anim_crab.py SLOTS: colour, roughness)
CRAB = {"Shell": ("#D8532E", .5), "Cream": ("#F4C380", .6), "Eye": ("#FBF3E4", .25), "Pupil": ("#1E0F0A", .15),
        "Mouth": ("#3A1410", .7)}


def load(path):
    img = bpy.data.images.load(path)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], img.channels)
    return img, px


def packed_albedo(src_albedo, src_rough, dst):
    """The albedo with alpha = 1 - roughness, same size (2048)."""
    a, ap = load(src_albedo)
    r, rp = load(src_rough)
    if rp.shape[:2] != ap.shape[:2]:
        r.scale(a.size[0], a.size[1])
        rp = np.array(r.pixels[:], dtype=np.float32).reshape(a.size[1], a.size[0], r.channels)
    out = np.ones((a.size[1], a.size[0], 4), dtype=np.float32)
    out[..., :3] = ap[..., :3]
    out[..., 3] = 1.0 - rp[..., 0]
    img = bpy.data.images.new("packed", a.size[0], a.size[1], alpha=True)
    img.colorspace_settings.name = "sRGB"
    img.pixels[:] = out.ravel()
    img.filepath_raw = dst
    img.file_format = "PNG"
    img.save()


def texture_meta(rel, normal):
    meta = os.path.join(ROOT, rel + ".meta")
    if os.path.exists(meta):
        with open(meta, encoding="utf-8") as f:
            return f.read().split("\n")[1].split()[1]
    g = ru.guid(rel)
    ru.write(rel + ".meta", ru.texture_meta(g, normal, SIZE))
    return g


def main():
    for rel in (FBX_REL, ART_REL):
        os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
        ru.folder_meta(rel)
    for folder in ("tiger", "crocodile", "elephant", "giraffe", "kangaroo", "orangutan", "crab"):
        d = os.path.join(ANIMALS, folder)
        fbx = [f for f in os.listdir(d) if f.endswith("_rig.fbx")][0]
        name = TEXTURED[folder][0] if folder in TEXTURED else "Crab"
        shutil.copyfile(os.path.join(d, fbx), os.path.join(ROOT, FBX_REL, "RM_A_%s.fbx" % name))
        print("RM_ANIMAL fbx", fbx, "->", "%s/RM_A_%s.fbx" % (FBX_REL, name))
        if folder not in TEXTURED:
            continue
        pre = TEXTURED[folder][1]
        tex = os.path.join(d, "textures")
        a_rel = "%s/RM_A_%s_Albedo.png" % (ART_REL, name)
        n_rel = "%s/RM_A_%s_Normal.png" % (ART_REL, name)
        packed_albedo(os.path.join(tex, pre + "_Albedo.png"), os.path.join(tex, pre + "_Roughness.png"), os.path.join(ROOT, a_rel))
        shutil.copyfile(os.path.join(tex, pre + "_Normal.png"), os.path.join(ROOT, n_rel))
        ga, gn = texture_meta(a_rel, False), texture_meta(n_rel, True)
        mat = "%s/RM_A_%s.mat" % (um.MAT_REL, name)
        ru.write(mat, ru.material("RM_A_" + name, ga, gn, 1.0, 0.0))
        um.mat_meta(mat)
        print("RM_ANIMAL material", mat)
    for part, (hexa, rough) in CRAB.items():
        um.colour_only("crab " + part.lower(), "RM_A_Crab" + part, k._lin(hexa), 0.0, rough)


main()
