# Wall modules for image-to-3D generation (A, B, C, D)

Four modules that are set end to end by the assembly tool. Together they build:

- the statue-yard **arcade wall**: B, D, B, D, ... with C on top;
- a plain **curtain wall**: A, D, A, D, ... with C on top.

Rules behind every number are in `reference_analysis.md`, section 10. Scale is set by the pawn (1.1 m).

## Coordinates and shared grid

- **x** runs along the wall, **y** is depth (y = 0 is the back face, +y points to the front, toward the player), **z** is up.
- Module origin is at the back-left-bottom corner.
- **Bay pitch: 4.0 m.** A and B have the same bounding box, so either can follow the other.
- Shared horizontal lines (so that A and B courses and bands line up):

| z (m) | Line |
|---|---|
| 0.0–0.6 | plinth course; it projects to y = 0.90 |
| 0.6–3.9 | wall field of six 0.55 m courses; front face at y = 0.80 |
| 1.70–1.90 | impost band (B only; it projects to y = 0.86) |
| 3.55–3.90 | corbels, 0.35 m cubes with rounded undersides, centred at **x = 1.0 and x = 3.0**; they project to y = 0.98 |
| 3.9–4.5 | cornice band, 0.6 m tall; projects to y = 1.00, with a rounded lower edge and a flat top |
| 4.5 | top face of the wall = the walkway; C sits here |

- Wall body thickness is 0.8 m, so the module depth is **1.0 m** including the cornice.
- The front face is the only designed face.
  - The back face (y = 0) is a flat cut joint face.
  - For a wall seen from both sides, the tool places two modules back to back, giving a 2.0 m thick double-faced wall.
- Blocks are 0.55 m courses, 0.9–1.4 m long, in running bond, with bevels of about 5 cm and joints of 1–2 cm.
  - The block pattern does not need to match across a joint, because D hides every joint.
- **After generation, the tool must:**
  - scale each mesh to its box below, non-uniformly if needed, but by no more than ±8 % on any axis; regenerate if more is needed;
  - planar-trim every cut face listed below to an exact plane, because generators round them off.

---

## A. Wall bay (plain wall segment)

**Outer size:** 4.0 m (x) × 1.0 m (y) × 4.5 m (z).

**Cut joint faces (flat, plain, vertical, no bevel on the outer edge):**
- left end x = 0
- right end x = 4.0
- back y = 0
- top z = 4.5 (flat walkway surface; plain slab joints are allowed)
- bottom z = 0

**Front:**
- plinth course (one row of big blocks with a chamfered top edge)
- six courses of big cream ashlar in running bond
- two chunky corbels at x = 1.0 and 3.0, directly under the cornice
- a rounded cornice band along the top

There are no openings and no carving.

**Neighbours:**
- A or B on both ends, with ends butting at the 4.0 m pitch.
- D is placed centred on each end joint and covers x ± 0.55.
- C sits on top, flush at the front and back.
- The plinth, the cornice and the course lines meet B's at the same heights.

**Prompt:**

> A single isolated straight segment of castle wall as a game asset, shown on a plain white background, three-quarter front view from slightly above, even soft studio light, no cast shadow. The segment is a wide, chunky rectangular slab of wall, a little shorter than it is wide (width 4 to height 4.5), and thick. It is built from big clean cream limestone blocks in neat running bond, six even courses, each block a long soap-bar shape with wide soft rounded bevels and very tight thin joints. At the bottom is a projecting plinth course with a chamfered top. At the top is a bold rounded cornice band resting on two chunky square corbels. The faces are smooth with a few tiny pits, with no cracks, moss or damage. Both short ends of the segment are cut perfectly flat and vertical, showing a plain smooth cream cross-section, like a slice through the wall. The top is a flat paved walkway surface. The style matches the reference images: stylized hand-painted look with physically based shading, toy-like, cute fairytale castle, warm ivory colour. No text, no people, no props.

---

## B. Arched opening bay (arcade arch or doorway)

**Outer size:** 4.0 m × 1.0 m × 4.5 m. This is identical to A, including the plinth, the cornice line and the corbels at x = 1.0 and 3.0.

**Opening:**
- clear width 2.2 m, centred (x 0.9–3.1), running the full depth (y 0–1.0)
- open at the floor, with no threshold
- straight quoined jambs from z = 0 to the springing at z = 1.9
- a semicircular arch, radius 1.1 m, centre at z = 1.9, so the crown of the opening is at **z = 3.0** (clear height 3.0 m, nearly three pawns)

**Front:**
- **Piers:** each side of the opening is 0.9 m wide, built of the same ashlar. The plinth wraps around them, and their jamb edges alternate long and short quoin blocks.
- **Impost band:** z 1.7–1.9, projecting 6 cm, running across both pier faces and returning into the reveal.
- **Voussoir ring:** 9 equal wedge voussoirs, 0.5 m deep radially (extrados at z = 3.5), standing 6 cm proud of the wall face, with joints pointing to the arch centre.
- **Keystone:** at x = 2.0, 1.2 times the ring depth, a further 3 cm proud, and running up to touch the underside of the cornice (z 3.4–3.9). It takes the place of the middle corbel.
- **Reveal or soffit:** the smooth, coursed full thickness of the wall.

**Cut joint faces:** the same as A (x = 0, x = 4.0, y = 0, z = 4.5, z = 0). The opening's reveal is finished, not cut.

**Neighbours:**
- The same as A.
- Placing B back to back makes a 2 m deep arcade passage with continuous soffits.
- **Door variant B2:** the same bay, with a closed double plank door set 0.35 m back from the front face. The door is warm brown, with two dark iron straps per leaf, gold ring knockers and a small gold crown emblem. The archivolt gets an extra rounded moulding roll outside the voussoirs.

**Prompt:**

> A single isolated castle wall section with one big round arched opening, as a game asset, shown on a plain white background, three-quarter front view from slightly above, even soft studio light, no cast shadow. The section is a chunky rectangular slab (width 4, height 4.5, thick), built from big clean cream limestone blocks in neat running bond with wide soft rounded bevels and very tight joints. In its centre is a tall semicircular archway, about half the slab's width, open right through: the white background is clearly visible through it, and the thick smooth inner reveal of the wall is visible. The arch is a ring of nine equal wedge-shaped stones standing slightly proud of the wall, with a larger keystone at the top that touches the cornice. The arch springs from a projecting impost band on two square stone piers with straight quoined edges. At the bottom is a projecting plinth; at the top is a bold rounded cornice band with two chunky corbels. Both short ends are cut perfectly flat and vertical with a plain cross-section. Stylized hand-painted look with physically based shading, toy-like, cute fairytale castle, warm ivory. No text, no door, no props.

(For B2, replace "open right through ... visible" with "closed by a set-back double door of vertical brown planks with dark iron straps, round gold ring knockers and a small gold crown on each leaf", and add "a rounded moulding roll around the arch".)

---

## C. Wall top (crenellated parapet run)

**Outer size:** 4.0 m (x) × 1.0 m (y) × 1.45 m (z). It sits on A or B at z = 4.5, with the same footprint.

**Parts:**
- **Walkway slab:** z 0–0.15, the full footprint, four big square paving slabs with soft bevels.
- **Breastwork:** a parapet wall at the front edge, y 0.5–1.0 (0.5 m thick), flush with the cornice front below. It runs the full length, z 0.15–0.75 (0.6 m above the walkway, so a pawn's head shows over it).
- **Two whole merlons:** each 1.0 m wide × 0.7 m tall (z 0.75–1.45) × 0.5 m thick, at x 0.5–1.5 and 2.5–3.5.
  - Each is a single big near-cubic block with a pillowed, softly bevelled top. No pointed tops.
  - **Gaps (crenels) are 1.0 m.** The module ends fall at the centre of a gap: half gaps of 0.5 m at x 0–0.5 and 3.5–4.0.
  - So the merlons sit exactly over the corbels at x = 1.0 and 3.0, and a gap sits over each pier (D).
- **Back face of the breastwork** (the walkway side) is finished ashlar, because it is seen from the walkway.

**Cut joint faces:**
- ends x = 0 and x = 4.0: only the slab plus breastwork cross-section, 0.75 m tall;
- back y = 0 (slab edge only, 0.15 m tall);
- bottom z = 0.

**Neighbours:**
- Its ends butt against the next C at a gap centre. The seam reads as an ordinary block joint in the breastwork, so the breastwork must have a block joint drawn at each end.
- It is flush with the front of A or B's cornice.
- D's cap projects 0.25 m in front of C under the gap and is not attached to C.

**Prompt:**

> A single isolated straight crenellated parapet section for the top of a castle wall, as a game asset, shown on a plain white background, three-quarter front view from slightly above, even soft studio light, no cast shadow. A long low piece, about three times as wide as it is tall. At the bottom is a flat walkway of four big square cream paving slabs. Along the front edge is a low thick parapet wall of big cream limestone blocks, and on it sit exactly two crenellation merlons: chunky, nearly cube-shaped single stone blocks with soft pillowy bevelled tops, as wide as the gap between them. Both ends of the piece end halfway through a gap, so each end shows only the low parapet wall, cut perfectly flat and vertical with a plain cross-section. Wide soft rounded bevels, very tight joints, smooth clean surfaces with a few tiny pits, no damage. Stylized hand-painted look with physically based shading, toy-like, cute fairytale castle, warm ivory colour. No text, no flags, no people, no props.

---

## D. Pier or pilaster (joint cover)

**Outer size:** 1.1 m (x) × 0.8 m (y) × 4.5 m (z).

**Placement:**
- Its x centre goes on a bay joint.
- Its back face sits inside the wall at y = 0.45 (bay coordinates), so 0.35 m is buried and the front reaches y = 1.25, which is 0.45 m in front of the wall face.

**Parts (square in plan, never round):**
- **Base:** z 0–0.6, 1.1 m wide, front at y = 1.25; a stepped, two-tier plinth with a chamfered top. Its top lines up with the bay plinth.
- **Shaft:** z 0.6–3.9, 0.9 m wide, front at y = 1.15 (that is, 0.35 m proud of the wall face); built of the same big ashlar in alternating long and short courses of 0.55 m.
- **Cap:** z 3.9–4.5, 1.1 m wide, front at y = 1.25. It is a projecting cap block level with the cornice, with a rounded lower moulding and a **thin gold ring** at the shaft-cap junction (0.06 m), as in the d20 palace pilasters. The ring is optional on rough outer walls.

**Cut joint faces:**
- back y = 0, the buried face: flat, plain, vertical;
- bottom z = 0;
- top z = 4.5, flat, level with the walkway.

The sides and front are finished, because they are visible beside the bays.

**Neighbours:**
- It covers x ± 0.55 of the two bays it touches, including the ends of their plinth, impost band and cornice. The bands die into the pier's sides.
- For back-to-back walls, place a second D on the back.
- At the wall's end, a D centred on the last edge hides the cut end only from the front; the open side end needs an end cap or a tower. That is not specified here.

**Prompt:**

> A single isolated square stone pilaster pier for a castle wall, as a game asset, shown on a plain white background, three-quarter front view from slightly above, even soft studio light, no cast shadow. A tall chunky square pillar, about four times as tall as it is wide, built from big clean cream limestone blocks in alternating long and short courses, with wide soft rounded bevels and very tight joints. At the bottom is a wider stepped two-tier base with a chamfered top. At the top is a wider projecting square cap block with a rounded lower moulding and a thin gold ring where the shaft meets the cap. It is square in plan, not round, and not a column. The back face is cut perfectly flat and vertical and plain, as if the pier was sliced off a wall. Smooth clean surfaces with a few tiny pits, no damage. Stylized hand-painted look with physically based shading, toy-like, cute fairytale castle, warm ivory colour. No text, no banners, no lanterns, no props.

---

## Risks for image-to-3D and how the prompts reduce them

| Risk | Where | Mitigation |
|---|---|---|
| **Open arch gets filled** with a membrane, a dark plane or a door | B | The prompt says "open right through, white background clearly visible through it" and asks to show the thick reveal. If it still fails, generate **B2** (closed door, safe) and, for the arcade, cut the door plane out in Blender, keeping the reveal. A last resort is to rebuild the arch hole by boolean in the tool, keeping the generated ring and piers. |
| **Arch ring irregular or wrong count** (lightwall_v2 problem) | B | The prompt says "nine equal wedge-shaped stones", "larger keystone", "springs from an impost band". Check the ring on the preview before paying for the mesh. Accept 7–11 stones if they are equal and symmetric. |
| **Repeated merlons:** wrong count, uneven spacing, melted together | C | Only **two** whole merlons, named as "exactly two", described as single cube blocks "as wide as the gap". If spacing fails, generate a 2.0 m single-merlon unit (one merlon centred, half gaps at both ends) and tile it twice. A second fallback is to generate the breastwork alone and place merlons as separate single-block props. |
| **Thin parts** (impost band, corbels, gold ring, joints) lost or noisy | A, B, D | Every part is at least 15 cm and projects at least 6 cm. The prompts say "bold", "chunky", "projecting". The gold ring is optional. If it comes out broken, paint it in the texture or add it as a separate torus in the tool. |
| **Cut ends rounded or bevelled** (generators love closed rounded objects) | all | The prompts say "cut perfectly flat and vertical, plain cross-section, like a slice through". The tool then planar-trims every listed cut face at its bounding-box plane and caps it, so a slight rounding is acceptable. |
| **Back face invented** (the generator never sees it) | A, B, C | The back is a cut face by design and is planar-trimmed. Double-sided walls are made back to back. |
| **Proportions drift** (the slab comes out square or too thin) | A, B | The prompt gives the width-to-height ratio in words. Reject the result if more than 8 % scaling is needed on any axis. |
| **Baked lighting or shadows in the texture** | all | "Even soft studio light, no cast shadow" in the prompt. Reject results with a dark side baked in. |
| **Pier read as a round column** | D | "Square in plan, not round, and not a column". |

**Order to generate:**
1. D (simplest, and it checks the art style)
2. A
3. C
4. B (riskiest)

Look at each image-model picture against `concept/cand2/3_carving.jpg` and rules 1–10 before turning it into 3D.
