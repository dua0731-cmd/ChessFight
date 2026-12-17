# Wall module generation report (2026-11-26)

## Pictures (6 made, cap 6; about $0.39 in all, the tool's running OpenAI total is now $0.846 of $1.18)
- `C:/cf-art/gen/images/modules/mod_d_pier.png`: very good. Square pier, alternating long and short courses, two-tier base, cap with a gold ring.
- `C:/cf-art/gen/images/modules/mod_a_wall.png`: good. Plinth, running bond (5 courses, not 6), rounded cornice and two corbels (near the ends, not at x = 1 and 3), flat ends.
- `C:/cf-art/gen/images/modules/mod_b_arch.png`: good. True round arch, open through, 7 voussoirs (keystone included), symmetric, impost band; the keystone does not touch the cornice; little reveal depth shows.
- `C:/cf-art/gen/images/modules/mod_c_parapet.png` (third try): usable but off-spec. One row of deep blocks with two merlons, set back slightly from the front; no visible walkway slab.
  - Try 1 had a black ground with a glow (`mod_c_parapet_try1_black.png`).
  - Try 2 was a double block row (`mod_c_parapet_try2_doublerow.png`).

## Models (H3.1, detailed texture, PBR; 40 credits each; balance 820 before, 660 after)
| Module | Folder | Task id | Verdict |
|---|---|---|---|
| D | C:/cf-art/gen/models/modules/mod_d_pier/tripo-out/mod-d-pier-51f52625 | 51f52625-8f85-44dd-99eb-d97f18d8f69e | Matches the picture; one clean object; square; gold ring intact. Back face not seen in the preview. |
| A | C:/cf-art/gen/models/modules/mod_a_wall/tripo-out/mod-a-wall-28c3510b | 28c3510b-096d-4c70-afd3-532dda3eafcb | Matches; clean; ends read flat; corbels and cornice crisp. |
| B | C:/cf-art/gen/models/modules/mod_b_arch/tripo-out/mod-b-arch-e83c4d9d | e83c4d9d-a3a7-4694-9542-affad46d6a78 | Matches; the opening is clear (no membrane); a proper round arch with 7 even voussoirs. The model is fairly thin in depth, so check the reveal in Blender. |
| C | C:/cf-art/gen/models/modules/mod_c_parapet/tripo-out/mod-c-parapet-03d579b8 | 03d579b8-1acc-49a8-bfed-5ee680cc303a | Matches its picture; clean blocks. No walkway slab; the merlons are set back, not flush with the front; it fills only the bottom of the frame (very low and wide). |

All four tasks succeeded. There were no failures or redos. Ledger lines were appended.

## Weakest
C. The image model never drew the walkway slab and the flush merlons. The tool must add the slab and probably move the merlons, or use modules.md's fallback (place the merlons as separate single-block props).
