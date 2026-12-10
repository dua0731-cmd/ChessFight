# Wall module assembly report (2026-11-26)

Tool: `C:/cf-art/blender/modkit.py` (load, plan, trim, wall, match_tone). Scene: `C:/cf-art/blender/study/modules_corner.py`.
Pictures: `C:/cf-art/gen/study/modules/` corner.png, joint.png, arch.png, back.png, sheet_compare.jpg. The *_t1 and *_t2 files are check renders. back_t1.png is the single-sided back. Numbers are in modkit_log.json. 13 of the 16 allowed renders were used.

## Orientation
Front and up were found from the shape, not from the file's axes. In every module the front is raw +x and up is raw +z.
- **A and B:** the profile of the +x side varies (A 0.034, B 0.016), while the other side is flat (0.003, 0.010). The cornice end projects further than the plinth end. B is open at the bottom of its centre column and closed at the top.
- **C:** the merlons are flush with raw +x, so +x is the front. The picture had the merlons set back from the other side.
- **D:** square in plan. The gold ring is the most saturated band, at 85 % of the height, so +z is up. Its front was picked arbitrarily.

## Scale
The design box is not reachable within the limits. The bays came out wider than designed: at a 4.0 m pitch they would stand 3.4 m tall, and reaching 4.5 m would need a 32 % vertical stretch. So the height (4.5 m, which sets the scale against the pawn) and B's shape were kept.

**Pitch: 4.964 m.**

| Module | x | y | z | Per-axis change from uniform |
|---|---|---|---|---|
| A | 4.991 | 4.392 | 5.589 | +0.5 / −11.6 / +12.5 % |
| B | 5.094 | 5.094 | 5.020 | +0.5 / +0.5 / −1.0 % |
| C | 5.279 | 5.279 | 5.279 | uniform |
| D | 3.960 | 3.960 | 4.500 | −4.2 / −4.2 / +8.9 % |

- **A** sinks 0.27 m into the floor, so its plinth top (0.525 m) and its top (4.5 m) match B's.
- **B** has a clear opening of about 2.0 × 3.1 m, about 2.8 pawns tall.
- **Wall thickness:** 0.90 m per side. The scene uses a back-to-back double wall, 1.8 m thick.

## Trim
**A:**
- Ends: 1.3 cm off the plinth and the cornice, 0.1 cm off the field.

**B:**
- Ends: 6.5 cm off the plinth, 1 cm off the field. The cornice set the cut plane.

**A and B together:**
- No corbel was cut through, and the trimmed ends are under the piers.
- For the double wall, the backs were cut on y = 0.899. This shaved off the tips of B's back relief, which is now hidden inside the wall.

**C:**
- C was cut into one merlon unit, 1.655 m long: a 0.98 m merlon with a 0.67 m crenel. Three units per bay give an even rhythm, with a crenel centred over every pier.
- Where two units meet, the seam falls mid-block.

All cuts are capped.

## Reading of the pictures
**corner:** It reads as one wall. The piers hide every joint, the parapet runs level and continuous, and the scale against the pawn and the scaffold works.

**joint:** A and B do not share a cornice. A has a big roll and a slab starting at 3.6 m, B a thin slab at 4.1 m. A also has 5 tall courses against B's 7, and its end corbels stick out as stubs beside each pier. Each bay reads as a different wall type stapled together by a pier.

**arch:** The arch is good, but the fat D piers (1.05 m shaft, 1.42 m cap) crowd it. The impost nearly touches the pier.

**back:** The double wall looks good. The single-sided back of A is a blank smooth slab (back_t1.png).

**Other faults:**
- D's grey-lilac blocks read as patchwork.
- The tone correction dulled the gold ring.
- The stone is still slightly pinker than e1c's wall: hue 0.068 against 0.083, saturation 0.27 against about 0.31.

## Regenerate
- **A:** from B's own picture with the opening filled by courses. Keep the same thin cornice, the corbels away from the ends, and 7 courses.
- **D:** slimmer (shaft about 1/5 of the height), all one stone colour, with a vivid gold ring.
- **C (optional):** a single-merlon unit with a block joint at both ends.
