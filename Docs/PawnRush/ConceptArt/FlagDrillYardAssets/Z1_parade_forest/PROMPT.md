You are making reference pictures for a 3D modeler: each picture will be turned into ONE 3D model by an image-to-3D tool. Use your image generation tool; do NOT write code. Generate exactly SIXTEEN images, each a square picture at whatever square size the built-in image tool returns (1024 px or larger is right; do NOT use any CLI or API fallback and do not ask about the size), and save each generated PNG into the current working directory under the exact name given below (Z1_A01_barracks_gate.png ... Z1_A16_drummer.png). Never resize, crop or convert a result.

This prompt is complete: read no other file in the repository and change nothing else. Call the image tool at most twice per image (regenerate once only if a rule below is broken, and keep the better one). Make them in the order listed. After saving, reply with the sixteen paths and one short line each.

## Attach to EVERY image, in this order

- Image 1: ref1_style_sheet.jpg - the team's approved concept-art sheet. It sets the style.
- Image 2: ref2_FDX_Z1_3_parade_from_above.png - the approved concept panel of this place: the parade ground of the guards' flag drill yard.
- Image 3: ref3_FDX_Z1_4_forest_aisle.png - the approved concept panel of this place: the flagpole forest.
- Image 4 (from the second picture on): Z1_A01_barracks_gate.png, the first finished picture of this set, so every picture of the set looks made by the same artist on the same day.

Images 1 to 3 are scenes: take only their look (materials, colours, bevels, light, the people's outfits) from them, never their layout.

## Every picture must be (the 3D tool fails otherwise)

- ONE object only, the whole of it, centred, nothing cut off, an empty margin of about a tenth of the picture on every side.
- Plain pure white background. No ground, no floor, no cast shadow, no contact shadow, no other objects, no scenery.
- Three-quarter view: the front and one side both visible, seen from slightly above (about 15 degrees).
- Soft, even, neutral studio light; no hard shadows across the object, no coloured light, no rim glow.
- Big clean shapes with clear joints between parts; smooth faces without pores, pits, scratches, cracks or noise. Wood grain, stone texture, straw and fur only as soft painted colour variation and a few broad shallow grooves, never as fine relief.
- No text, letters, numbers, logos, emblems, banners, flags, cloth hanging loose, ropes thinner than a finger, glass, water, fire, smoke, pawns or chess pieces.
- People (pictures 13 to 16): one person alone, standing upright, the whole figure from head to feet, arms slightly away from the body so the arms, legs and body are clearly separated; chunky toy-like proportions (head about a fifth of the height), a simple friendly face with painted dot eyes and no fine facial detail; clothes as big smooth shapes with few folds; no weapon, flag or rope in the hands unless the item says so.

STYLE (word for word the same for all sixteen): stylized PBR game prop in the bright, cute style of images 1 to 3 - chunky proportions, softly rounded bevelled edges, simple clear colours: pale cream stone blocks of slightly different brightness, warm honey-brown timber, a few dark iron fittings with round rivets, dark bronze-brown planed poles with gilt brass, golden straw, red guards' coats and tall black bearskin caps; clean and new, not dirty, not worn.

## The sixteen objects (sizes are the real game sizes, width x height x depth)

1. Z1_A01_barracks_gate.png - the barracks gate as one piece: a stretch of thick wall of large pale cream stone blocks with soft bevels, 14.2 m wide x 8.0 m high x 1.2 m deep, with a wide rectangular passage 12.0 m wide x 6.0 m high through it (empty, see-through to the white background); over the passage a massive lintel of big cream stone voussoir blocks with a raised keystone in the middle; the jambs of larger cream stone blocks; a row of chunky crenellation merlons along the top. No door leaves, no banner, no sign. Flat top between the merlons, flat back, flat cut sides.

2. Z1_A02_arcade_pillar.png - one square stone arcade pillar, 0.6 m x 4.5 m high x 0.6 m: a shaft of large pale cream stone blocks with soft bevels, a simple wider square base block and a wider square capital block at the top; the top of the capital and the bottom of the base are cut flat.

3. Z1_A03_arcade_doorway.png - one barracks doorway as a piece of wall: a short stretch of cream stone block wall 6.0 m wide x 4.0 m high x 0.6 m deep with a round-arched doorway 4.4 m wide x 2.8 m high in it, framed by bigger cream stone voussoirs and a keystone; inside the doorway plain dark shadow (a flat dark wall 0.3 m behind, no door leaves). Flat back, flat cut sides and top.

4. Z1_A04_instructor_balcony.png - a small stone balcony hung on a wall: a cream stone slab 1.8 m out x 0.3 m thick x 2.6 m long resting on two big carved stone corbels underneath, a chunky cream stone balustrade 1.0 m high along its open front and two short ends; flat back (it sits against a wall). About 2.6 m wide x 1.8 m high x 1.8 m deep.

5. Z1_A05_archery_butt.png - one round archery butt on its stand: a thick round straw target 1.8 m across and 0.3 m thick, its front face painted cream with red rings and a red centre, bound round its edge by a dark golden band, leaning back slightly on a sturdy honey-brown timber A-frame easel stand with two legs at the front and one prop behind. About 1.8 m wide x 2.2 m high x 1.0 m deep.

6. Z1_A06_weapon_rack.png - one long timber weapon rack, 5.0 m long x 1.6 m high x 0.6 m deep: two honey-brown timber end frames with a chunky top rail and bottom rail with round notches, holding eight chunky wooden practice pikes standing upright side by side (each as thick as a wrist, blunt rounded tips with a dark iron cap), dark iron brackets with round rivets on the joints.

7. Z1_A07_drum.png - one big military parade drum on its short stand: a drum 1.1 m across and 0.8 m high, the shell red with a broad gold rim band at top and bottom, cream drumheads, chunky zig-zag cords painted as broad shallow gold-cream stripes on the shell (no thin strings); standing on a low honey-brown timber stand with three short legs. About 1.1 m wide x 1.2 m high x 1.1 m deep.

8. Z1_A08_mast_foot.png - the foot of one tall flagpole: the bottom 1.6 m of a smooth dark bronze-brown planed round pole 0.7 m thick, cut flat at the top, standing in a chunky square cream stone footing block 1.4 m x 0.5 m high x 1.4 m with bevelled edges, a broad dark iron collar ring with round rivets round the pole just above the stone, and a small dark iron cleat on the pole's side. About 1.4 m wide x 2.1 m high x 1.4 m deep.

9. Z1_A09_mast_finial.png - the top of one tall flagpole: the top 0.8 m of a smooth dark bronze-brown round pole 0.7 m thick, cut flat at the bottom, with a broad gilt brass collar ring, and on top a polished gilt brass ball 0.5 m across, with a small dark iron pulley wheel fixed at the side just under the ball. About 0.8 m wide x 1.4 m high x 0.8 m deep.

10. Z1_A10_halyard_block.png - one halyard pulley block for the foot of a flagpole: a chunky dark iron pulley block 0.3 m wide x 0.35 m high x 0.3 m, a thick honey-brown wooden sheave wheel visible in its open side, a heavy iron hook-plate at its back with round rivets (it bolts to the pole), no rope.

11. Z1_A11_flag_chest.png - one wooden flag chest: a long chest 2.2 m long x 1.2 m high x 1.4 m deep of thick honey-brown planks with a slightly domed closed lid, broad dark iron bands and corner plates with round rivets, two chunky iron side handles, a small round gold plaque on its front (plain, no emblem).

12. Z1_A12_locker_fence_bay.png - one 5.0 m bay of the flag-locker fence along the forest: a chunky square cream stone post 0.6 m x 2.2 m high x 0.6 m at the left end with a softly rounded cap, and three thick honey-brown timber rails (0.25 m thick) running 4.4 m to the right from it at 0.5 m, 1.2 m and 2.0 m height, their right ends cut flat and square (the next bay's post goes there); dark iron brackets where the rails meet the post. About 5.0 m wide x 2.2 m high x 0.6 m deep. Flat bottom.

13. Z1_A13_recruit.png - one recruit marching: a young soldier in a plain tan drill uniform (tan tunic with a broad tan belt, tan trousers, dark brown boots), a small round tan forage cap, a small boxy brown pack on his back with two straps, arms at his sides, standing upright mid-step. 1.7 m tall.

14. Z1_A14_hoister.png - one flag hoister of the guards: a guardsman in a dark navy-blue coat with gold buttons and a white belt, dark trousers, black boots, a tall black bearskin cap, standing with both hands held together in front of the chest at shoulder height as if gripping a rope (hands empty, no rope). 2.3 m tall to the top of the bearskin.

15. Z1_A15_drill_instructor.png - the drill instructor: an officer in a dark navy-blue officer's coat with gold epaulettes, gold buttons and a red sash, white gloves, black boots, a black bicorne hat with a gold cockade; his right arm raised straight up holding a short thick wooden flag staff 0.8 m long (staff only, no cloth), his left arm out to the side holding another short staff (no cloth). 1.75 m tall, about 2.4 m to the top of the raised staff.

16. Z1_A16_drummer.png - one drummer of the band: a guardsman in a bright red coat with gold buttons and a white cross-belt, dark navy trousers, black boots, a tall black bearskin cap, holding two chunky wooden drumsticks raised at chest height (no drum). 2.3 m tall to the top of the bearskin.
