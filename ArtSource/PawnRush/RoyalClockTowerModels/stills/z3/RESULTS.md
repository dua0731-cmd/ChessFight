# Z3 (ct-upper) results — R1098, 2026-12-14

Bell loft ③ to the exit, modelled in Blender 5.2 headless against sheets A06–A09 and concept A. Nothing is in Unity
yet (user rule 12-14: assemble in Blender first; no FBX, nothing under `Assets/`). Not seen by the user in Unity.

Every Z3 collection is in builder coordinates (`ct_kit.at`): `ct_z3_zone.py` appends them into one scene
(`ct_z3_all.blend`) without moving anything. Collider faces, walk tops, held faces and moving pivots are the grey
box's; models only add pictures, outward from the colliders.

Finals: `stills/z3/final/` — every part's `*_compare.png` (sheet cell | final), the architecture's `*_3way.png`
(sheet cell | concept A part | final), `zone_se.png` (Z3 alone, south-east above), `zone_concept_compare.png`
(concept A | the same side as a cutaway with ct-shell's Z1 and ct-lower's Z2 as context), `zone_north.png`.

## Parts

Z3 total: 88 objects, 448 722 tris (`ct_z3_all.blend`); 443 186 after lightening, LOD1 236 048 (see below).

| Part | Script | Tris | Judgement differences (on purpose) | Still differs from the sheet |
|---|---|---|---|---|
| Great bell + clapper (A06) | ct_z3_bell.py | 6 524 | Bronze slot (the sheet's bell reads brighter orange-gold) | Shoulder bands a little thinner than the sheet |
| Bell frame / headstock (A06) | ct_z3_bell.py | 4 796 | Trestle only at the north end on the north housing; the south end hangs from the south walk's joists by gold stirrups (a south trestle would stand on the walk) | Sheet draws two trestles |
| Seven walked beams + scarfs (A06) | ct_z3_bell.py | 9 940 | Gold scarf plates (the sheet's), tops flat = the walk | — |
| Iron-capped beams (A06) | ct_z3_bell.py | 26 320 | Drawn as the sheet's rounded riveted brass box, no 45° ridge cap (the builder's cap is a picture) | — |
| Struts + louvre bracket (A06) | ct_z3_bell.py | 2 424 | — | — |
| Great bell's hammer + striking train | ct_z3_bell.py | 1 252 | Pivot empty "Z3 great bell's hammer (pivot)" at the builder's pivot | — |
| Louvres, 7 slats + jambs (A06) | ct_z3_louvres.py | 3 884 | Jambs widened outward to 0.55 m; no arched head (climbers go over the top at 22) | Sheet's arched frame and stone sill (the sill/bay is ct-shell's) |
| Top walks (A02 floor) | ct_z3_hammers.py | 12 956 | — | — |
| Row beams, hinges, hangers (A07 rope beam) | ct_z3_hammers.py | 10 344 | — | Sheet's knuckles stand higher over the beam |
| Well kerbs + rails (A02 rail) | ct_z3_hammers.py | 38 528 | — | — |
| Net + net frame (A07) | ct_z3_hammers.py | 4 144 | Slot `net` (cutout, dithered) | — |
| Noon levers ×12, catches, chime bells (A07) | ct_z3_hammers.py | 44 400 (lever 2 060, catch 352, bell 2 028) | Chime bells gold (A07), not the slot list's bronze; bells lowered/shortened to 19.05–19.85 so the struck lever's drum lands on the crown (builder picture 19.75, 1.1 high); catches iron slot (sheet silver) | — |
| Dial face, rim, stone drum (A08) | ct_z3_dial.py | 17 808 | Face on the ivory slot (cream as the sheet; one clean part of the tile, no repeated glaze blobs), a low dome with a soft step; thick rounded gold rim (section r 0.28) with a deep gold flank and a thin inner gold ring; a stone drum R 7.95–8.5 standing 0.85 off the wall under the rim. Drum and rims cut at x ±1.15 over XII (the way out), gold caps on the ends | Drum reads thinner than the sheet's (inside ct-shell's flat R 8.4) |
| Numeral marks (A08) | ct_z3_dial.py | 4 032 | Gold studs as the sheet (PLAN said gold bars); no lettering | — |
| Numeral ledges ×6 (A08) | ct_z3_dial.py | 8 544 | Tops exactly the builder's ledges | — |
| Hour hand + boss (A08) | ct_z3_dial.py | 2 184 | Boss as A08: a wide gold plate (r 1.32) with a rolled edge round a dome, in front of the minute hand's hub (a picture over the pivot) | — |
| Minute hand + spade (A08) | ct_z3_dial.py | 4 128 | Arbor empty "Z3 minute hand's arbor (pivot)"; spade inside the builder's box, a tilted dustpan blade | Sheet's neck rivets read bigger |
| Porch (A09) | ct_z3_bridge.py | 10 436 | Sides boarded above the low walls (the builder's porch walls are 2 m colliders: open sides would be invisible walls); the deck on stepped corbels | Sheet's porch is open-sided and deeper (builder: 2 × 1.5 m) |
| Gate tower (A09) | ct_z3_bridge.py | 96 810 | Round open arch on the north face (r 4.2 over exactly the builder's 8.4 m opening, springing 11.5: its head is open, nobody reaches it), the same ring blind on the south face; base course, impost band all round, string course, corbel table, slotted parapet and cap raised over the collider's 16.5 (pictures to 18.8); pyramid roof to 23.4 over the gable collider with a three-step gold collar and tall finial; corner finials; side faces plain as the sheet; inside walls and the beamed ceiling raised to 16.2 | Sheet's tower is slender with thick jambs; the builder's is 9.5 × 3 m with an 8.4 m opening, so the jambs stay 0.55 m |
| Bridge deck, parapets, side faces, vaults (A09) | ct_z3_bridge.py | 44 014 | Parapets 0.45 thick outward of the rail faces; the builder's carpet stays the builder's picture over the paving | Sheet's parapet posts and finials are chunkier |
| Piers ×2 + end abutment (A09) | ct_z3_bridge.py | 63 844 | Down to z −9 as the builder's pier pictures (no colliders), 2.2 m thick (builder 1.6; pictures only); stepped base of two courses, the upper chamfered; low cutwaters with pyramid caps (A09); a two-course capital (the upper chamfered, 0.32 out) under each arch; every arch's crown at 6; the end abutment as wide as the exit gate | Sheet's piers are short over water; ours keep the builder's −9 foot, so the arches sit high on tall shafts. Water / ground under the bridge is no one's part yet |
| Exit gate (A09) | ct_z3_bridge.py | 22 410 | Piers 2.6 m wide outside the rails (two chamfered plinth steps that stop at the walk, courses, a corbelled two-course cap, gold onion finials); round arch r 4.4 springing 12.8 with a keystone standing out 0.3; seven corbels under the cornice, an attic with two dark slots, the raised middle block and a tall onion finial; leaves 4.7 m high with the free top corner rounded (r 1.5), two gold strap hinges with round ends and 3 studs each, edge studs, ring pull; open flat against the parapets | Leaves stand 0.10 m into the walk (pictures, no collider); the sheet's leaves are open at ~60° (that would block the walk). The builder's gate posts and lintel are pictures inside the walk; this gate replaces them |

## 경량화 · LOD (R1098, 2026-12-14)

The user: "모델이 바뀌지 않는 선에 경량화 진행해주고 LOD 적용 시켜". PLAN.md section 5 steps, `ct_lighten.py` (the main chat's).
Result: `ct_z3_all_lite.blend`, with the hidden collection "z3 LOD1" holding a half copy `<name>_LOD1` of every object
over 1 500 tris; switch distance 32 m. `ct_z3_all.blend` and the scripts are unchanged by the tool.

| Part (collection) | Before | After the tool | LOD1 (far level) |
|---|---:|---:|---:|
| Bell loft | 51 256 | 51 256 | 31 224 |
| Top walks, kerbs, rails, net, levers, chime bells | 110 372 | 105 490 | 54 952 |
| Louvres | 3 884 | 3 884 | 2 954 |
| North dial | 36 696 | 36 672 | 23 932 |
| Porch | 10 436 | 10 436 | 5 218 |
| Gate tower | 96 810 | 96 810 | 48 401 |
| Bridge (deck, parapets, sides, vaults) | 53 014 | 53 014 | 26 557 |
| Piers + end abutment | 63 844 | 63 844 | 31 920 |
| Exit gate | 22 410 | 21 780 | 10 890 |
| **Z3** | **448 722** | **443 186** | **236 048** |

ct-shell tried a lightened `ct_walls.py` (12-14): unrounded back edges, no slate undersides, 2-step slate corners. It
reverted every one of those changes once the fixed tool's close-ups showed them, so Z3 is built on the full walls
again: same positions, UVs and slots.

The tool passes were re-checked with the fixed `ct_lighten.py` (12-14). Its near shots now aim at the three densest
1.5 m cells, from two sides at 2.4 m, and every near view must pass. What passed (`ct_z3_light.json`):
- Kerbs and rails: ratio 0.9 plus small pieces, 38 528 → 34 574 (0.8 passed the old views).
- Small pieces only: row beams 10 344 → 9 424, exit gate 22 410 → 21 780, numeral studs 4 032 → 4 008, net frame
  3 248 → 3 240.
- Dropped, they now show: dial rim 0.9 and great bell small pieces. Numeral studs at 0.8 is also out.

Before | after pairs: `stills/lighten/z3/<part>_pair_{far,near,near2}.png`. LOD0 | LOD1 at 32 m:
`stills/lighten/z3/lod_ct_z3_all.png`, 1.2 % of pixels changed (on the full walls).

Left as they were, and why:
- **Stone (gate tower faces and inside, piers, abutment, bridge sides):** a script test built them with the stone round at 1 segment instead of 2 (on the lightened walls), which halves them (gate tower north face 13 692 → 6 276, pier 15 162 → 6 782). Same-place stills changed up to 7.3 % near (most views 1.3–7.3 %) and 0.1–4.4 % far, against the limits 0.4 % / 0.2 %. The rounded edges turn into flat chamfers, so they keep 2 segments. Hidden-joint culling was not used either: ct-shell measured 0.7–1 % on Z1's piers.
- **Parapets, gate tower roof, porch:** the tool showed a difference at its first step.
- **Capped beams, top walks, headstock, struts, west beams:** the small-piece step took nothing off, and the ratio steps showed.
- **Chime levers, chime bells, minute hand, numeral ledges:** the tool's first step showed. These are moving parts or walk tops, so nothing more was forced.
- **Kept everywhere:** positions, pivots (the hammers', the louvres', the minute hand's arbor), UVs, material slots, object names, collections. Colliders are the grey box's and untouched.

## Unity (R1098, 2026-12-14)

Exported by `ct_z3_export.py` from `ct_z3_all_lite.blend`: 15 FBX in `Assets/Resources/RoyalClockTower/Models/z3/`, plus
LOD1 for 10 of them. Hung by `Assets/Scripts/PawnRush/RoyalClockTowerDressing.Z3.cs`.

| FBX | tris | LOD1 | hung on |
|---|---:|---:|---|
| z3_bell_loft | 40 588 | 20 032 | the bell loft |
| z3_walked_beams | 9 940 | — | the 7 walked beams (warns with their tops) |
| z3_bell_hammer | 728 | — | the great bell's hammer (turns, warns with its head) |
| z3_top | 81 370 | 40 236 | the top: walks, row beams, kerbs, rails, net, chime bells |
| z3_chime_lever | 2 060 | 1 030 | each of the 10 levers (turns) |
| z3_chime_catch | 352 | — | each of the 10 catches (gold when crossed) |
| z3_louvre_frame | 1 952 | 930 | the louvre frame |
| z3_louvre_slat | 276 | — | each of the 7 slats (tilts; warning look while red) |
| z3_dial | 32 544 | 10 908 | the dial, rim, ledges, hour hand, boss |
| z3_minute_hand | 3 664 | 1 832 | the minute hand's arbor (turns) |
| z3_minute_spade | 464 | — | the arbor (warns with the spade) |
| z3_porch | 10 436 | 5 218 | the porch |
| z3_gate_tower | 96 810 | 48 401 | the gate tower |
| z3_bridge | 116 858 | 58 477 | the bridge deck, rails, piers |
| z3_exit_gate | 21 780 | 10 890 | the exit gate |

`Tools/Run-RoyalClockTower.ps1 -Shots -Pick z3` (and `-Grey`) on the test copy, 22:08:
- Unity log: 65 models, 658 grey pieces covered, no missing FBX; far LOD on 121 parts (whole tower 1 661 782 → 830 672
  tris past ~32 m); 61 small parts culled far away.
- Pictures: `stills/z3/unity/ct_13 … ct_25, ct_01, ct_out_*` (dressed) and `*_grey.png` (grey box). The first run on
  the lightened walls is in `stills/z3/unity/first/`.
- Movers follow: the hammer, levers, minute hand and slats turn with the builder; the slats show the warning look
  while about to shut (ct_17); the catches sit on the levers.
- No grey piece left in the Z3 pictures. Still the builder's on purpose: the numeral signs on the face, the people,
  the bridge carpet, the course markers, the bell roofs and outer walls (Z1's).
- Drawn per picture (whole tower dressed, near views): 0.3 M (louvres) to 1.42 M tris (down the dial), 31–291
  renderers. With ct-shell's lightened walls the same views were 0.06–0.74 M; most of the rise is the full walls coming
  back (Z1 and Z3). Renderers and submeshes stay low; the main chat decides whether that is too heavy.

The catches' gold and the slats' warning are followed by `Z3Follow` (in the .Z3.cs file, run through the core's
AfterDress fields) because `Hang.warn` compares with the material at Start. The slats' warning shows in the Play
picture ct_17; the gold catch has no picture. The user has not seen either in Unity yet.

## Open questions for the main chat

- Roman numerals: the sheet has none, so the dial has gold studs only.
- Chime bells gold instead of bronze; catches iron instead of silver (slot colours).
- The water / garden under the bridge (concept A) is not in any zone's list.
