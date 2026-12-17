# K3 (north zone) modelling results — rk-north, R1097, 2026-12-13

Blender only: nothing in `Assets/`, no FBX, not in Unity yet. Nothing here has been seen in Unity.
Pictures: `final/` — each part as sheet cell | render (walls and the hearth bay: sheet cell | concept C part | render),
and `final/zone_concept_view.png` (+ `zone_concept_compare.png`) for the whole zone from concept C's side.
Run any script with `blender.exe -b --factory-startup --python <script> -- stills`.

## Parts

| Part | Script (.blend) | Tris | Compare(s) in `final/` |
|---|---|---|---|
| Great hearth: chimney breast (with an east return over the cheek), mantel in pieces + S-scroll corbels, firebox with brick arch, fire dogs, east cheek, pot shelf + copper pots, landing pier | `rk_k3_hearth.py` | 84 633 (breast 41 395; shelf pots 12 432) | `hearth_compare`, `hearth_bay_compare` |
| Spit forks (10, on the mantel pieces' edges, gaps kept 6 m) | same | 11 200 | `spit_rack_compare` |
| Roasts (10, at the builder's pivots; 2 shown flipped, pale underside): own painted texture (`textures/k3/RK_K3_Roast_*`: smooth glossy browned crust), cord twine | `rk_k3_roast.py` (built by `rk_k3_hearth.py`) | 5 628 each, 56 280 (9 060 before the 12-14 lightening) | `roast_compare`, `roast_flipped_compare` |
| Spit crank | same | 2 872 | `spit_crank_compare` |
| Pot stair (8 upturned pots + stone pier) | `rk_k3_serving.py` | 21 754 | `pot_stair_compare` |
| Serving gallery (A02 plaster panels between big quoin columns, base course, ledge, flagstone top, rails) | same | 28 708 | `serving_gallery_compare`, `serving_rail_compare` |
| Serving lift (A08: footings, open sides, riveted iron plates, double pulleys, cage, crank) | same | 13 496 | `serving_lift_compare` |
| Serving counter + cloches | same | 7 018 | `serving_counter_compare` |
| Exit arch (two rings + keystone, quoined jambs) + open oak doors (tops cut to the arch, spear hinges) | same | 9 040 | `exit_arch_compare`, `walls_exit_compare` |
| Cooks ×11 (rook plate washer, knight pot scrubber, rook pump hand, 4 bishop choppers, 2 bishop board carriers, queen saucier, king hearth keeper) | `rk_k3_cooks.py` | ≈ 9 600 each, 96 576 | `cooks_compare`, `cook_*_compare` (6) |
| Brick groin vault (24 → 32), stone arch ribs, lunettes, corbels | `rk_k3_vault.py` | 44 184 | `vault_compare` |
| Iron-banded stone columns ×9 | same | 8 418 each (one mesh, 9 copies) | `column_compare` |
| North wall W (round the exit), north wall E (over the cheek), north-west wall (over the gallery) | `rk_k3_walls.py` (rk-west's `rk_walls.py`) | 6 886 (unique meshes) | `walls_exit_compare`, `walls_north_east_compare`, `walls_north_west_compare` |
| Whole zone | `rk_k3_zone.py` | 458 409 (every copy counted; 492 729 before the lighter roast, 430 979 in the `_lite` copies) | `zone_concept_view`, `zone_concept_compare` |

Shared helpers: `rk_k3_common.py` (builder constants, cook places, block / courses / arch tools), `rk_k3_crops.py`
(the 34 sheet and concept crops in `ref/`).

## Picture vs judgment (README differences kept)

- The hearth is the builder's 60 m chimney breast with a 4 m deep mantel in five pieces, not the sheet's small fireplace;
  the firebox is empty (no fire, smoke or glow: Unity adds them).
- Pot stair: upturned pots set straight on the builder's 0.55 m × 1.25 m steps (rounded-square, so every tread matches
  its step collider), not the sheet's leaning stack of round pans.
- Cooks: the A10 common piece body (round barrel bodies, ~9.3 m to the hat top), not the sheet's slimmer figures; no rig.
  The user (12-13) will give the pieces from Tripo: these cooks are placeholders for size and place only.

## Decisions taken here (no builder answer)

- Spit crank stands on the floor at (31, 97.9), in front of the landing pier: the builder has no crank.
- The copper pots stand on a corbelled pot shelf on the breast at 18.4 (concept C's row of pots), not on the walkable mantel.
- The firebox back is recessed 1.3 m behind the collider face (the smoke area nobody reaches).
- The serving counter has no collider: a picture against the west wall, off the way.
- Exit doors open outward (north), as the sheet shows them; they may meet the next section's geometry (inward would hit the
  lift at x -38 .. -33). The exit arch over 21.2 is picture only (the builder's wall collider starts there); its rise is
  3.9 with two rings (0.5 + 0.85) so the outer ring and keystone stay under the wall top (24).
- The north wall W is built from `rk_walls` pieces (brick, coping, core), not `wall_run`/`door_bay`: the builder's 12 × 5 m
  opening with a wall top at 24 leaves no room for `door_bay`'s lintel and relieving arch, and the arch passes through
  the coping's height — the coping stops either side of it.
- Hands drawn by devices are left as stubs on the cooks (pump hand, board carriers, choppers' knife arm); the pot scrubber
  has no brush (rk-west's device), the choppers no cleavers (rk-mid's knives).
- The ceiling: the builder has none; a brick groin vault from the wall top 24 to 32 over bays at x -38 / -15.5 / 5.5 / 26.6
  / 52 and y 0 / 26 / 52 / 78 / 112, stone ribs on every bay line; nine columns on the inside crossings.
- Not built here: the east wall over the cheek (x 52, y 96 .. 112), the east wall's owner (rk-mid); the kitchen floor
  (the zone picture uses a plain flagstone plane, not saved with any part).

## Still different from the sheets (for the user's pass)

- Hearth: the soot slot reads grey-beige under the studio light, lighter than concept C's dark sooty breast; the firebox
  bricks are clean red (no soot).
- Roasts: the builder's joint is 5 × 2 m, longer and thinner than the sheet's barrel-shaped roast; the cord is a plain colour.
- Exit: the builder's opening is wide and low (12 × 5 m), so the arch is flatter than the sheet's tall door, and the
  leaves' hinge edges are only 2.3 m tall (two straps a leaf, not three). The doors open away from the room (north): from
  the room one sees their inner sides (battens), not the hinges the sheet shows.
- Serving lift: the oak reads red-brown next to the sheet's warm honey oak (the library's oak tile); its proportions are
  the builder's 5 × 6 m footprint (squatter than the sheet's tall box).
- Columns: slimmer than A01's (radius 1.45 on a 24 m shaft); the capital is a cushion, the sheet's a round moulded cap.
- Vault: ribs are dressed stone (sheet A02), the webs brick drawn at the library tile's scale (smaller bricks than A02).
- Cooks: no props where devices hold them (see above); faces are two eyes only.

## Material slots requested (not added: `rk_kit.py` / `rk_textures.py` are not mine)

- `RK | roast`: the roast's own material, made in `rk_k3_roast.py` from `textures/k3/RK_K3_Roast_Albedo.png` (alpha =
  smoothness) and `RK_K3_Roast_Normal.png` on the roast's 0..1 UVs (not a metre tile).
- `RK | twine`: the roast's cord, colour only (#CDB68A-ish, rough).
- Maybe a darker `soot` tile (or a soot-stained brick) for the breast and the firebox, to reach concept C's dark hearth.

## Second pass (user, 12-13: "기물은 내가 트리포에서 줄게 고기는 고기 재질 다시 맞춰서 실사 느낌이 나게 해주고 사진 보이는 거 시트처럼 다시 다듬어")

- Roast: new `rk_k3_roast.py` - a 1024 texture baked with numpy, six cord ties and two strings lying on the surface.
  Its first look (a cracked, flecked crust and lumpy outline) read as skin; the user, 12-13: "고기가 좀 너무 징그러워
  고기답게". Now a smooth, glossy, evenly browned crust (soft swells, shallow wrinkles, a few caramelised patches), a
  gentle outline (relief of a few cm), and on the pale side a band of cooked meat with its grain, then cream fat in
  soft wavy layers.
- Serving lift (A08): rebuilt - stone footings and a flagstone floor, open sides, riveted iron angle plates at the feet and
  under the top frame, small iron corner caps, a plank roof, planked back, the axle on side beams with two double brass
  pulleys, heavier chains, a cage with plank floor, rails, uprights and riveted corner plates, the crank on the front east
  post on a riveted bearing plate; 7.2 m tall (was 6.6).
- Exit (A01): two rings (an inner band through the wall, a proud outer ring of 13 big voussoirs) and a keystone, big and
  small jamb quoins on a plinth stone, the doors' planks cut to the arch with a frame, spear-ended strap hinges, rivets.
  The north wall W follows (brick behind both rings, the coping clear of the outer ring).
- Gallery faces (A02 plaster cell): a 2.4 m base course of big stones, quoin columns of 2.4 / 1.65 m stones by turns
  (turning the south-east corner), plaster panels about 8 m wide set back between them.
- Fixed in passing: the light slit beside the landing pier (a soot block behind it).
- Not touched: the cooks (Tripo pieces to come), vault, columns, hearth breast, pot stair.

## Lightening and LOD (12-14; the user: "넣기 전에 왕궁 주방 전체 삼각형 수 알려주고 경량화 작업 이어가 사진과 비교해 가면서
모델이 달라지지 않는 정도에서 진행 해주고 LOD 적용 해"; PLAN.md 5)

The main chat's `rk_lighten.py` (`many 2 rk_k3_jobs.json` -> `rk_k3_jobs.json.results.json`; values in
`rk_k3_light.json`; `lite k3` -> `rk_k3_*_lite.blend`, the zone's own blends and scripts untouched). Each value is the
last step before the same far and near pictures change (`stills/lighten/k3/<part>_pair_far|near|near2.png`); the
roast was lightened in its own script instead (`stills/lighten/k3/roast_script_pair.png`, 9 060 -> 5 628 each).

| Part | Before | After | Step |
|---|---:|---:|---|
| Roasts x10 (`rk_k3_roast.py`: 44 x 32 grid, ties 22 points, strings 33, cords 5 sides; were 64 x 40, 28, 45, 6) | 90 600 | 56 280 | script |
| Chimney breast | 41 395 | 37 242 | ratio .9 |
| Spit forks | 11 200 | 10 080 | ratio .9 |
| Firebox | 4 464 | 3 570 | ratio .8 |
| Pot shelf | 3 084 | 2 774 | ratio .9 |
| Mantel corbels | 2 328 | 1 862 | ratio .8 |
| Shelf pots, east cheek, landing pier, mantel, spit crank, fire dogs | 36 234 | 36 234 | kept (any step shows) |
| **Hearth blend** | **189 305** | **148 042** |  |
| Vault shell | 12 544 | 6 272 | ratio .5 |
| Columns x9 (one mesh) | 75 762 | 68 094 | ratio .9 |
| Vault corbels | 5 184 | 4 664 | ratio .9 |
| Vault ribs, lunettes | 26 456 | 26 456 | kept |
| **Vault blend** | **119 946** | **105 486** |  |
| Serving rails | 18 600 | 14 928 | small pieces .04 |
| Serving lift | 13 496 | 12 850 | small pieces .04 |
| Gallery faces | 10 096 | 9 086 | ratio .9 |
| Exit arch | 6 664 | 5 996 | ratio .9 |
| Exit doors | 2 376 | 2 360 | small pieces .04 |
| Pot stair pots and pier, counter, gallery floor | 28 784 | 28 784 | kept |
| **Serving blend** | **80 016** | **74 004** |  |
| North and west walls | 6 886 | 6 871 | small pieces .04 |
| Cooks (placeholders for the user's Tripo pieces) | 96 576 | 96 576 | not lightened, no LOD |
| **K3 zone** | **492 729** | **430 979** | -61 750 (-12.5 %) |

- Far level (LOD1, collapse x0.5 of every lightened object over 1 500 triangles, in the collection `k3 LOD1` of each
  `_lite.blend`): hearth 148 042 -> 74 016, vault 104 990 -> 52 486, serving 73 992 -> 36 992, north wall E bay
  3 785 -> 1 891; K3 without the cooks from 32 m: about 169 000 (334 403 near). Pictures from 32 m, LOD0 | LOD1:
  `stills/lighten/k3/lod_rk_k3_{hearth,vault,serving,walls}.png` (changed 0.3 %, 2.7 %, 2.7 %, 0.0 % of the pixels).
- `rk_k3_zone.blend` rebuilt with the lighter roast: 458 409 (the zone blend is the scripts' full detail; the light
  copies are the `_lite.blend` files).
- Nothing went to Unity: no FBX, nothing under `Assets/`.
