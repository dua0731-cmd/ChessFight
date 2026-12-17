"""Index of the five new Pawn Rush maps' materials, for anyone who builds on those maps later - an easy way course, a
new piece, a fix (R1060, 2026-12-14; the user: "다른 기획자가 이 맵들에서 쉬운길 코스를 기획하고 모델링 할 때 재질을 자동으로
읽을 수 있도록 메모해줘").

It reads only what is in git under Assets/ (the .mat files, their textures' .meta GUIDs and each map's slot table in
C#), so it works on any PC after a pull - the art sources under ArtSource/ are not in git (R1098). Writes:

  Docs/PawnRush/NEW_MAP_MATERIALS.json   every material: Resources key, shader, textures, tiling, colour, smoothness,
                                         metallic, cutout / transparent, and the model slot names that land on it
  Docs/PawnRush/NEW_MAP_MATERIALS.md     the summary table between the AUTO markers (the rest of the page is by hand)

Plain Python 3, no packages:  python Tools/PawnRush/new_map_materials.py
(On the PC whose `python` is the Store stub, Blender's own: "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I ...)
Run it again after a map's materials change. Blender side: Tools/PawnRush/map_materials_blender.py reads the JSON.

12-17 (the user: "쉬운 길 기획자가 맵 벽 재질이랑 다른 재질을 써야 해서 … 벽 재질이 그때랑 달라졌어 조사 하고 쉬운 길 기획자가
기획을 할 때 자동으로 읽히게 최신화를 해줘"): the stables and the flag yard no longer wear their walls as one world-tiled
material - code lays stones over the grey box's wall boxes (KnightStablesDressing.Walls, FlagDrillYardDressing.Walls +
FlagDrillYardStones). So each map now also carries, by hand in MAPS below, how its walls are made ("walls": which grey-box
boxes get dressed and with what), the materials it borrows from another map ("borrows"), the pictures code loads by
name ("runtime_textures") and the shaders code builds its effects from ("code_shaders": not materials to reuse). The
stables' own materials folder (KnightStables/Materials: KS_CastleStone, KS_CastleMortar) and the grey-box wall marker
PR_CreamAshlar are read too, and PR_WorldTiled's wall settings (_HeightAO, _Parallax, _RowShift, _Patches, _UseTop,
_TopTileSize) go into "world_tiled".
"""
import glob
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT_JSON = os.path.join(ROOT, "Docs", "PawnRush", "NEW_MAP_MATERIALS.json")
OUT_MD = os.path.join(ROOT, "Docs", "PawnRush", "NEW_MAP_MATERIALS.md")

# How each map paints its models. "prefix": a model's material named "<prefix> | <slot>" (or "<prefix>_<slot>") in the
# FBX is swapped in Play for the slot's library material by that map's dressing component.
MAPS = [
    {"id": "clock_tower", "name": "2-2 왕실 시계탑", "r": "R1098", "prefix": "CT",
     "dressing": "RoyalClockTowerDressing", "slots": "Assets/Scripts/PawnRush/RoyalClockTowerDressing.Slots.cs",
     "materials": ["Assets/Resources/RoyalClockTower/Materials/*.mat"],
     "textures": "Assets/Art/RoyalClockTower/Textures", "models": "Assets/Resources/RoyalClockTower/Models",
     "maker": "ArtSource/PawnRush/RoyalClockTowerModels/ct_unity_materials.py",
     "walls": {"how": "models (kit pieces in CT | stone over CT | mortar), no code dressing of grey-box walls",
               "grey_box": "a wall the grey box shows stays grey: hang a kit model over it (Hang.covers)"}},
    {"id": "kitchen", "name": "2-5 왕궁 주방", "r": "R1097", "prefix": "RK",
     "dressing": "RoyalKitchenDressing", "slots": "Assets/Scripts/PawnRush/RoyalKitchenDressing.Slots.cs",
     "materials": ["Assets/Resources/RoyalKitchen/Materials/*.mat"],
     "textures": "Assets/Art/RoyalKitchen", "models": "Assets/Resources/RoyalKitchen/Models",
     "maker": "ArtSource/PawnRush/RoyalKitchenModels/rk_unity_materials.py",
     "walls": {"how": "models (RK | brick, RK | plaster, RK | stone ...), no code dressing of grey-box walls",
               "grey_box": "a wall the grey box shows stays grey: hang a kit model over it (Hang.covers)"},
     "code_shaders": ["Assets/Resources/RoyalKitchenFx/*.shader"]},
    {"id": "portrait_gallery", "name": "2-2 왕실 초상화 회랑", "r": "R1083", "prefix": "PG",
     "dressing": "PortraitGalleryDressing", "slots": "Assets/Scripts/PawnRush/PortraitGalleryDressing.cs",
     "materials": ["Assets/Resources/PortraitGallery/Materials/*.mat"],
     "textures": "Assets/Art/PortraitGallery", "models": "Assets/Resources/PortraitGallery/Models",
     "maker": "ArtSource/PawnRush/PortraitGalleryModels/pg_unity_materials.py",
     "walls": {"how": "models (PG | wall, PG | wall_cloth, PG | plaster, PG | stone ...), no code dressing of grey-box walls",
               "grey_box": "a wall the grey box shows stays grey: hang a kit model over it (Hang.covers)"}},
    {"id": "knight_stables", "name": "1-4 나이트 마구간", "r": "R1072", "prefix": None,
     "dressing": "KnightStablesDressing", "slots": None,
     "materials": ["Assets/Art/PawnRushMap/Resources/PR_KS_*.mat", "Assets/Art/PawnRushMap/Resources/PR_CreamAshlar.mat",
                   "Assets/Resources/KnightStables/Materials/*.mat"],
     "textures": "Assets/Resources/KnightStables/Models", "models": "Assets/Resources/KnightStables/Models",
     "maker": None,
     "walls": {"how": "code (KnightStablesDressing.Walls, 12-16): every grey-box stone box still drawn after the models "
                      "are laid gets courses of separate stones built over it - 0.62 m courses, stones 0.62 - 1.0 m wide, "
                      "chamfered, at most 5 cm proud, never over a top - in KS_CastleStone over KS_CastleMortar joints; a "
                      "plinth course on tall walls, a coping course and a thin CT_Gold band on walls 3.5 m or taller, flush "
                      "slabs on narrow tops (a wide top keeps its floor). Collider, size and NoClimb stay the builder's.",
               "grey_box": "KnightStablesBuilder.Stone(b, name, x0, x1, y0, y1, z0, z1): a NoClimb box in PR_CreamAshlar. "
                           "It must be axis-aligned (a turned or sloped box is left plain) and not moving.",
               "model_stone": "z1_simple_stone on the models is tinted to the castle walls in Play (StoneTone, 12-17): "
                              "a model in z1_simple_stone matches the walls without any setting",
               "switch": "KnightStablesDressing.CastleWalls (false: the old flat PR_CreamAshlar)"},
     "borrows": ["Assets/Resources/RoyalClockTower/Materials/CT_Gold.mat (the coping band)",
                 "Assets/Resources/RoyalClockTower/Materials/CT_Stone.mat, CT_Mortar.mat (only if KS_Castle* are missing)"],
     "code_shaders": ["Assets/Resources/KnightStables/Water/*.shader"]},
    {"id": "flag_drill_yard", "name": "1-3 깃발 연무뜰", "r": "R1080", "prefix": None,
     "dressing": "FlagDrillYardDressing", "slots": None,
     "materials": ["Assets/Resources/FlagDrillYard/*.mat", "Assets/Resources/FlagDrillYard/*/*.mat"],
     "textures": "Assets/Resources/FlagDrillYard/Models", "models": "Assets/Resources/FlagDrillYard/Models",
     "maker": None,
     "walls": {"how": "code (FlagDrillYardDressing.Walls, 12-12 / 12-17): every grey-box Cube in M_ClockNoClimb at least "
                      "0.6 m tall, still drawn after the models are laid, wears FDY_Wall (the panel's stone, world-tiled "
                      "8.351 x 2 m, rows slid, parallax) with its tops in 1.6 m slabs (_UseTop: FDY_WallTop_*, 6.4 m tile), "
                      "and FlagDrillYardStones lays rounded cap stones along open top edges and quoins up open corners "
                      "(atlas FDY_Stone_Albedo, 4 x 2 stones) - only where no other box is just above or outside. Collider, "
                      "size and NoClimb stay the builder's. Cylinders, slopes and anything under 0.6 m keep the slate.",
               "grey_box": "a box in Look.NoClimb (YardKit.Span(..., Look.NoClimb, YardKit.Solid.NoClimb), "
                           "FlagDrillYardBuilder's Block)"},
     "borrows": ["Assets/Art/PawnRushMap/Resources/PR_KS_Floor_YardPaving.mat", "Assets/Art/PawnRushMap/Resources/PR_KS_Floor_LoftPlanks.mat"],
     "runtime_textures": ["Assets/Resources/FlagDrillYard/FDY_Stone_Albedo.png", "Assets/Resources/FlagDrillYard/FDY_WallTop_Albedo.png",
                          "Assets/Resources/FlagDrillYard/FDY_WallTop_Normal.png"]},
]

KNOWN_SHADERS = {
    "933532a4fcc9baf4fa0491de14d08ed7": "Universal Render Pipeline/Lit",
    "650dd9526735d5b46b79224bc6e94025": "Universal Render Pipeline/Unlit",
    "8d2bb70cbf9db8d4da26e15b26e74248": "Universal Render Pipeline/Simple Lit",
}


def rel(p):
    return os.path.relpath(p, ROOT).replace("\\", "/")


def guid_index():
    out = {}
    for meta in glob.glob(os.path.join(ROOT, "Assets", "**", "*.meta"), recursive=True):
        try:
            with open(meta, encoding="utf-8", errors="ignore") as f:
                for line in f:
                    if line.startswith("guid:"):
                        out[line.split()[1]] = rel(meta[:-5])
                        break
        except OSError:
            pass
    return out


def resources_key(path):
    """The string for Resources.Load: the part after the last Resources/ folder, without the extension."""
    i = path.rfind("/Resources/")
    return os.path.splitext(path[i + len("/Resources/"):])[0] if i >= 0 else None


def parse_mat(path, guids):
    text = open(os.path.join(ROOT, path), encoding="utf-8", errors="ignore").read()
    name = [n.strip() for n in re.findall(r"^  m_Name: (.*)$", text, re.M) if n.strip()]
    shader = re.search(r"m_Shader: \{fileID: \d+, guid: ([0-9a-f]{32})", text)
    sg = shader.group(1) if shader else None
    tex = {}
    for m in re.finditer(r"- (_\w+):\n\s+m_Texture: \{fileID: (\d+)(?:, guid: ([0-9a-f]{32}))?[^}]*\}\n\s+m_Scale: \{x: ([-\d.e]+), y: ([-\d.e]+)\}\n\s+m_Offset: \{x: ([-\d.e]+), y: ([-\d.e]+)\}", text):
        prop, fid, g = m.group(1), m.group(2), m.group(3)
        if fid == "0" or not g:
            continue
        tex[prop] = {"path": guids.get(g, "guid " + g), "tiling": [float(m.group(4)), float(m.group(5))],
                     "offset": [float(m.group(6)), float(m.group(7))]}
    floats = {k: float(v) for k, v in re.findall(r"^    - (_\w+): ([-\d.e]+)\s*$", text, re.M)}
    colors = {k: [float(r), float(g), float(b), float(a)] for k, r, g, b, a in
              re.findall(r"^    - (_\w+): \{r: ([-\d.e]+), g: ([-\d.e]+), b: ([-\d.e]+), a: ([-\d.e]+)\}", text, re.M)}
    base = tex.get("_BaseMap") or tex.get("_MainTex")
    normal = tex.get("_BumpMap") or tex.get("_NormalMap")
    world = colors.get("_TileSize")   # PR_WorldTiled: the texture repeats every x m along, y m up, whatever the UVs
    # PR_WorldTiled's wall settings (R1080 12-15 / 12-17): all 0 = the plain tiled look
    wt = {k: floats[k] for k in ("_HeightAO", "_Parallax", "_RowShift", "_Patches", "_UseTop") if k in floats}
    if "_TopTileSize" in colors:
        wt["_TopTileSize"] = colors["_TopTileSize"][:2]
    surface = "transparent" if floats.get("_Surface", 0) == 1 else ("cutout" if floats.get("_AlphaClip", 0) == 1 else "opaque")
    return {
        "name": name[0] if name else os.path.splitext(os.path.basename(path))[0],
        "path": path,
        "resources_key": resources_key(path),
        "shader": KNOWN_SHADERS.get(sg, guids.get(sg, sg)),
        "base_map": base["path"] if base else None,
        "tiling": base["tiling"] if base else None,
        "world_tile_m": world[:2] if world else None,
        "world_tiled": wt if world and any(v for v in wt.values() if not isinstance(v, list)) else None,
        "normal_map": normal["path"] if normal else None,
        "normal_strength": floats.get("_BumpScale", floats.get("_NormalStrength")),
        "base_color": colors.get("_BaseColor") or colors.get("_Color") or colors.get("_Tint"),
        "smoothness": floats.get("_Smoothness", floats.get("_Glossiness")),
        "smoothness_from_base_alpha": floats.get("_SmoothnessTextureChannel") == 1,
        "metallic": floats.get("_Metallic"),
        "surface": surface,
        "cutoff": floats.get("_Cutoff") if surface == "cutout" else None,
        "emission": colors.get("_EmissionColor") if floats.get("_EmissionEnabled", 0) or "_EMISSION" in text else None,
        "other_textures": {k: v["path"] for k, v in tex.items() if k not in ("_BaseMap", "_MainTex", "_BumpMap", "_NormalMap")},
        "slots": [],
    }


def read_slots(cs_path):
    text = open(os.path.join(ROOT, cs_path), encoding="utf-8", errors="ignore").read()
    i = text.find("Slots")
    return dict(re.findall(r'\{\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\}', text[i:i + 20000])) if i >= 0 else {}


def texture_sets(folder):
    """For the maps whose models carry their own textures (stables, flag yard): per model folder, its maps."""
    out = {}
    for t in sorted(glob.glob(os.path.join(ROOT, folder, "**", "*.*"), recursive=True)):
        if t.endswith(".meta") or os.path.splitext(t)[1].lower() not in (".png", ".jpg", ".jpeg", ".tga"):
            continue
        out.setdefault(rel(os.path.dirname(t)), []).append(os.path.basename(t))
    return out


def main():
    guids = guid_index()
    maps = []
    for cfg in MAPS:
        mats = []
        for pat in cfg["materials"]:
            mats += [rel(p) for p in glob.glob(os.path.join(ROOT, pat))]
        rows = [parse_mat(p, guids) for p in sorted(set(mats))]
        slots = read_slots(cfg["slots"]) if cfg["slots"] else {}
        by_name = {r["name"]: r for r in rows}
        for slot, asset in sorted(slots.items()):
            if asset in by_name:
                by_name[asset]["slots"].append(slot)
        entry = dict(cfg)
        entry.pop("materials")
        entry["material_files"] = len(rows)
        entry["slot_table"] = slots
        entry["materials"] = rows
        if cfg["prefix"] is None:
            entry["model_texture_sets"] = texture_sets(cfg["textures"])
        if cfg.get("code_shaders"):
            entry["code_shaders"] = sorted(rel(p) for pat in cfg["code_shaders"] for p in glob.glob(os.path.join(ROOT, pat)))
        for key in ("runtime_textures", "borrows"):
            missing = [p for p in cfg.get(key, []) if not os.path.exists(os.path.join(ROOT, p.split(" ")[0].rstrip(",")))]
            if missing:
                print("warning: %s %s not found: %s" % (cfg["id"], key, ", ".join(missing)))
        maps.append(entry)
    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    with open(OUT_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"about": "Pawn Rush new maps' materials - written by Tools/PawnRush/new_map_materials.py; "
                            "how to use: Docs/PawnRush/NEW_MAP_MATERIALS.md",
                   "maps": maps}, f, ensure_ascii=False, indent=1)
    # the summary table inside the page
    lines = ["| 맵 | 재질 수 | 이름 규칙 (FBX 재질 이름 → Unity 재질) | 벽 | 재질 (칸 → 파일) |", "|---|---:|---|---|---|"]
    for m in maps:
        if m["prefix"]:
            # "\\|" keeps the markdown table cell whole
            rule = "`%s \\| <칸>` → `Resources/%s`" % (m["prefix"], os.path.dirname(m["materials"][0]["resources_key"]) + "/<파일>")
            items = ", ".join("%s → %s" % ("/".join(r["slots"]) or "(칸 없음)", r["name"]) for r in m["materials"])
        else:
            rule = "칸 없음 — 모델마다 자기 텍스처, 바닥 · 벽은 이름으로 `Resources.Load<Material>`"
            items = ", ".join("`%s`" % r["resources_key"] for r in m["materials"])
        walls = {"knight_stables": "코드가 돌을 쌓음 — `Stone()`(PR_CreamAshlar) 상자에 KS_CastleStone · KS_CastleMortar",
                 "flag_drill_yard": "코드가 입힘 — NoClimb 상자(0.6 m 이상)에 FDY_Wall + 판석 윗면 + 갓돌 · 모서리돌"}.get(
                     m["id"], "모델로 덮음 (회색 상자 벽은 그대로 회색)")
        lines.append("| %s (%s) | %d | %s | %s | %s |" % (m["name"], m["r"], m["material_files"], rule, walls, items))
    table = "\n".join(lines)
    if os.path.exists(OUT_MD):
        md = open(OUT_MD, encoding="utf-8", newline="").read()   # the repo's docs are CRLF: keep what the page has
        eol = "\r\n" if "\r\n" in md else "\n"
        a, b = "<!-- AUTO: new_map_materials.py -->", "<!-- /AUTO -->"
        if a in md and b in md:
            md = md[:md.index(a) + len(a)] + eol + table.replace("\n", eol) + eol + md[md.index(b):]
            with open(OUT_MD, "w", encoding="utf-8", newline="") as f:
                f.write(md)
    for m in maps:
        print("%-18s %3d materials, %2d slots%s" % (m["id"], m["material_files"], len(m["slot_table"]),
              "" if m["prefix"] else ", %d model texture folders" % len(m.get("model_texture_sets", {}))))
    print("wrote", rel(OUT_JSON))


if __name__ == "__main__":
    sys.exit(main())
