# proc: a room from one spec, by rule (from 2026-12-02)

JY asked for PROCEDURAL generation of stylized-PBR scenes: modelling, materials and the whole scene, not hand placement.
This folder is that system. First test: the royal banquet hall of the concept sheet `concept/measure/sheet_01.jpg`.

Run:  `blender -b --factory-startup --python build_room.py -- --spec specs/banquet.json --out <dir> --name <name>`
      `[--res 2400x1020] [--samples 512] [--clay 1] [--save 1] [--set hall.bays=7 --set seed=3 ...]`
A room builds in about 5 s; 2400x1020 at 512 samples renders in about 40 s on the RTX 4080.

- `pg_core.py`   pieces: closed solids from a few numbers (box, prism, lathe, tube, band, sheet), one wide bevel + weighted
                 normals, and the attributes materials read: tone (one step per piece), var (which colour), edge, cav.
- `pg_arch.py`   wall space (u along the wall, z up, room on -y): wall face with openings, reveals, stone surrounds with
                 equal wedge stones / keystone / imposts, sills, window bars, pilasters, entablature with dentils, courses, door.
- `pg_furn.py`   table (gabled posts, cloth with folds, runner with emblem, places, centre line), chair, carpet, tile floors.
- `pg_props.py`  plate, goblet, candelabra, flowers, vase, fruit bowl, chandelier, banner, wall lantern, pedestal, the game's pawn.
- `pg_mats.py`   the master material `toy` (tone / var / edge / cav), `ashlar` (walling drawn on the wall's own metres),
                 `cloth` (mask image = gold thread), glow, backdrop, world.
- `pg_tex.py`    masks drawn by signed distances (fleur-de-lis, chess king, banner and carpet borders) and the window view.
- `pg_room.py`   the grammar: Hall -> walls (bay = pier + opening) + far wall (door, mirrored pairs) + floor + tables
                 (rows along the hall or ribs across it) + chandeliers + light + camera. FINISH = bevel per material key.
- `pg_render.py` Cycles, camera (lens shift), sun, post (bloom, contrast through ffmpeg), picture statistics.
- `specs/`       `banquet.json` and four variants written by `make_variants.py` (longer hall, navy + king emblem,
                 tables across the hall, small room): only numbers change, no code.
- `patch_c1.py`, `patch_c1_room.py`, `patch_c2.py`, `patch_c3.py`: what each critic round changed and why (already applied).
- `t_*.py`       small test scenes and `t_stats.py` (colour statistics of boxes in a picture).

Lessons of the first test:
- Design rules first: everything on the 0.6 m course; true arches; one bevel language; thick timber; toy scale (tables x1.25).
- The concept panel is not a consistent 3D scene (pawn and furniture imply different cameras): match motifs, not pixels.
  Camera that worked: 1.9 m high, level, lens 18 mm (90 degrees), vertical shift -0.078, 1.3 m right of the axis, turned
  a little toward the window wall (four windows in view).
- Light: Khronos PBR Neutral; sun 13 at 25 degrees, angle 0.6 (crisp window shapes); sky 2.2; a neutral ceiling fill of
  about 600 W balances the warm bounce (without it wood and walls go orange; with 2600 W the room washes out);
  the sun's blockers leave out chairs and tables (`sun_skips`), so pools stay clean window shapes.
- Floor: real tiles with a hair of tilt, roughness 0.085, coat 0.6; two tones about 12 luma apart or the joints read as cracks.
- A purple carpet in direct sun turns hot pink unless its albedo is dark (#5e2a80).
- A strict critic agent (three passes on one agent, about 280k tokens in all) moved materials 5 -> 7 and forms 7 -> 8.
- Results: `gen/proc/final` (render, clay, .blend), `gen/proc/var`, critic texts `gen/proc/r2|r3|r4/critic*.md`.
- For JY: `chess3333/아트스타일-연구/절차적-씬` (research table, one-page plan, result notes, sheets A and B).
Not done: nothing is in Unity yet (URP has no SSR; floors need a box-projected probe), 635k triangles are not reduced,
cloth is stiff, no wood grain or marble figure, only one room.
