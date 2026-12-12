You are making reference pictures for a 3D modeler: each picture will be turned into ONE 3D model by an image-to-3D tool. Use your image generation tool; do NOT write code. Generate exactly FIFTEEN images, each a square picture at whatever square size the built-in image tool returns (1024 px or larger is right; do NOT use any CLI or API fallback and do not ask about the size), and save each generated PNG into the current working directory under the exact name given below (Z1_A01_hay_bale.png ... Z1_A15_aisle_gateway.png). Never resize, crop or convert a result.

This prompt is complete: read no other file in the repository and change nothing else. Call the image tool at most twice per image (regenerate once only if a rule below is broken, and keep the better one). Make them in the order listed. After saving, reply with the fifteen paths and one short line each.

## Attach to EVERY image, in this order

- Image 1: ref1_style_sheet.jpg - the team's approved concept-art sheet (panel "04" is the stables). It sets the style.
- Image 2: ref2_KSX_1_stall_aisle.png - the approved concept panel of this place: the stall aisle.
- Image 3: ref3_KSX_2_loft_barn.png - the approved concept panel of this place: the hay barn and its loft ramp.
- Image 4 (from the second picture on): Z1_A01_hay_bale.png, the first finished picture of this set, so every picture of the set looks made by the same artist on the same day.

Images 1 to 3 are scenes: take only their look (materials, colours, bevels, light) from them, never their layout. NOTE: the horses in this place are REAL horses (a real horse's body, legs, neck and head), NOT chess-knight heads on plinths as image 2 shows.

## Every picture must be (the 3D tool fails otherwise)

- ONE object only, the whole of it, centred, nothing cut off, an empty margin of about a tenth of the picture on every side.
- Plain pure white background. No ground, no floor, no cast shadow, no contact shadow, no other objects, no scenery.
- Three-quarter view: the front and one side both visible, seen from slightly above (about 15 degrees).
- Soft, even, neutral studio light; no hard shadows across the object, no coloured light, no rim glow.
- Big clean shapes with clear joints between parts; smooth faces without pores, pits, scratches, cracks or noise. Wood grain, stone texture and straw only as soft painted colour variation and a few broad shallow grooves, never as fine relief.
- No text, letters, numbers, logos, emblems, banners, flags, cloth, ropes thinner than a finger, glass, water, fire, smoke, people, pawns or chess pieces.

STYLE (word for word the same for all fifteen): stylized PBR game prop in the bright, cute style of images 1 to 3 - chunky proportions, softly rounded bevelled edges, simple clear colours: pale cream stone blocks of slightly different brightness, warm honey-brown timber, a few dark iron fittings with round rivets, golden straw, red-painted stable doors; clean and new, not dirty, not worn.

## The fifteen objects (sizes are the real game sizes, width x height x depth)

1. Z1_A01_hay_bale.png - one rectangular hay bale, 1.5 m long x 0.55 m high x 0.9 m deep: golden straw, slightly rounded corners and edges, two broad flat binding bands (as wide as a hand, dark golden-brown) around its short way. Straw shown as soft broad grooves along its length, not as single hairs. No loose straws sticking out.

2. Z1_A02_hay_rack.png - a wall-mounted wooden hay rack (manger) for a stall, 1.4 m wide x 1.0 m high x 0.4 m deep: a chunky honey-brown timber trough-basket with thick vertical slats and two dark iron brackets, flat back (it hangs on a wall), filled with a rounded heap of golden hay that rises a little above its rim.

3. Z1_A03_stall_half_door.png - one red stable half-door panel with its own frame, 1.5 m wide x 1.0 m high x 0.2 m deep: thick vertical red-painted planks with softly rounded edges, a honey-brown timber frame and a diagonal brace, two big dark iron strap hinges on the left, a dark iron ring handle on the right. Flat back. Seen standing upright.

4. Z1_A04_calm_horse.png - one friendly stylized REAL horse standing calmly on all four legs, side-on three-quarter view, head up looking forward. 2.6 m to the tips of its ears, about 2.6 m long nose to tail. Warm chestnut-brown coat, dark brown mane and tail as a few big smooth chunky locks (not hair strands), cream muzzle blaze, dark hooves. Simple painted eyes, no fine facial detail. No saddle, no bridle, no harness, no straps. Legs straight and clearly separated, tail close to the body.

5. Z1_A05_stretching_neck.png - the head and long neck of the same horse as Z1_A04, alone, stretched straight forward and LOW like a horse reaching for hay across an aisle: a long, very thick, almost horizontal neck 2.8 m long, 1.2 m wide and 1.0 m high, the head at its front end tilted a little down, ears up, mouth closed, the top of the ears about 1.75 m above the neck's underside. The back end of the neck is cut clean and flat (a flat oval face, coat colour). Mane as a row of big smooth chunky locks along the top. Same chestnut coat, cream blaze, painted eyes as Z1_A04.

6. Z1_A06_water_trough.png - a horse water trough, 3.0 m long x 0.9 m high x 1.0 m wide: a long box of thick honey-brown planks with two dark iron bands around it and rounded corner posts, standing on two low timber feet. EMPTY inside: the inside is plain dark wood, no water.

7. Z1_A07_mounting_block.png - a stone mounting block for getting onto a horse, 1.2 m x 0.8 m high x 1.2 m: two big chunky steps made of large pale cream stone blocks with soft bevels, each block a slightly different brightness.

8. Z1_A08_barrel.png - one wooden barrel standing upright, 0.8 m across x 1.0 m high: honey-brown staves, two broad dark iron hoops, a closed round lid of planks.

9. Z1_A09_crate.png - one wooden crate, a 0.9 m cube: thick honey-brown planks, a frame of broader planks on every edge, dark iron corner plates with round rivets.

10. Z1_A10_hay_heap.png - a big loose heap of hay to land in, 6.0 m long x 2.4 m high x 3.2 m deep: a soft rounded mound of golden hay made of large smooth clumps, flattish on top, with a flat bottom. No single straws, no stick-outs, no bales.

11. Z1_A11_stall_ladder.png - one straight wooden ladder standing upright, 0.8 m wide x 4.2 m high: two thick square honey-brown side rails, eleven thick round rungs, a dark iron band at each end of each rail. Chunky, not thin.

12. Z1_A12_loft_hay_door.png - the hay door of a barn loft as one piece: a chunky honey-brown timber door frame around an opening 3.0 m wide x 3.2 m high (the opening empty, see-through to the white background), a heavy lintel beam with a small timber hoist beam sticking out above it, and its two plank door leaves swung fully OPEN and lying flat back against the wall at the left and right of the frame, each leaf 1.5 m wide with dark iron strap hinges. The whole piece is about 6.4 m wide x 4.0 m high x 0.6 m deep. Flat back.

13. Z1_A13_knee_brace.png - one timber-frame joint: the top 1.2 m of a square honey-brown post (0.3 m thick) meeting a horizontal beam (1.6 m long, 0.3 m thick) that runs across its top, with two short diagonal knee braces from the post up to the beam at 45 degrees, left and right, and dark iron plates with round rivets on the joints. About 1.6 m wide x 1.2 m high x 0.3 m deep. The post's bottom end and the beam's two ends are cut flat and square.

14. Z1_A14_merlon.png - one merlon (a crenellation block on a castle wall top), 1.0 m wide x 0.7 m high x 0.5 m deep: two or three large pale cream stone blocks with soft bevels, slightly different brightness, a softly rounded top, a flat bottom and flat sides.

15. Z1_A15_aisle_gateway.png - the stable's entrance gateway as one piece: a rectangular opening 6.0 m wide x 4.5 m high (empty, see-through to the white background) in a short stretch of thick wall of large pale cream stone blocks with soft bevels, the whole piece 7.6 m wide x 6.2 m high x 0.9 m deep; a massive honey-brown timber lintel beam over the opening resting on big cream stone corbels, dark iron straps and round rivets on the lintel, the jambs of larger cream stone blocks, a row of crenellation merlons along the top. No door leaves, no banner, no sign. Flat top of the wall between the merlons, flat back, flat cut sides.
