<!-- R1080 (12-16): A-pose remakes of four flag drill yard people. Tripo 권장 면 수: 사람 한 명(한 장)마다 약 30,000 — 게임에서 8,000으로 줄임(가까이 보이고 리깅해서 움직임). -->

You are making reference pictures for a 3D modeler: each set of pictures will be turned into ONE rigged 3D character by an image-to-3D tool (multi-view: front, left side, back, three-quarter). Use your image generation tool; do NOT write code. Generate exactly SIXTEEN images, each a square picture at whatever square size the built-in image tool returns (1024 px or larger is right; do NOT use any CLI or API fallback and do not ask about the size), and save each generated PNG into the current working directory under the exact name given below. Never resize, crop or convert a result.

This prompt is complete: read no other file in the repository and change nothing else. Call the image tool at most twice per image (regenerate once only if a rule below is broken, and keep the better one). Make them in the order listed. After saving, reply with the sixteen paths and one short line each.

## Attach to every image

- The person's reference sheet (named under each person below): four renders of the SAME character as it is in the game now - front, side, back, three-quarter. Copy the character exactly: head, face, hat, coat colour, buttons, belts, epaulettes, trousers, boots, proportions, colours. Only the POSE changes.
- From the second picture of a person on: that person's first finished picture (<name>_apose_3q.png), so the four views are clearly the same model.

## The pose (the whole reason for these pictures)

The old models have their arms fused to the body (fists pressed on the chest, sleeves merged with the coat sides). The new ones must stand in a clean A-pose for rigging:
- standing upright, feet a little apart (about a foot's width between the boots), legs straight and clearly separated from each other all the way down, with visible empty space between them;
- both arms hanging down and out to the sides at about 30 degrees from the body, elbows only very slightly bent, a clear gap of empty white background between each arm and the body from armpit to hand;
- hands loosely closed into a fist with a small round hole through it (as if lightly holding a pole), thumbs on top, palms facing the body, not touching the body or the clothes;
- head straight, looking forward;
- the coat's sleeves narrow at the wrist; nothing hanging between arm and body.

## Every picture must be (the 3D tool fails otherwise)

- ONE person only, the whole figure from the top of the hat to the soles, centred, nothing cut off, an empty margin of about a tenth of the picture on every side. Same scale and same height in the picture for all four views of a person.
- Plain pure white background. No ground, no floor, no cast shadow, no contact shadow, no other objects.
- Soft, even, neutral studio light; no hard shadows, no coloured light, no rim glow.
- Big clean shapes, smooth faces without noise; clothes as big smooth shapes with few folds; chunky toy-like proportions exactly like the reference (big head, short limbs), simple friendly face with painted dot eyes.
- No text, letters, numbers, logos, emblems, flags, ropes, weapons, staffs, sabres or anything in the hands (the game adds those). No loose hanging cloth: sashes and tassels short and tight against the body.
- Views: "front" = straight from the front at eye level; "side" = straight from the person's left side; "back" = straight from behind; "3q" = three-quarter from the front-left, seen from slightly above (about 15 degrees).

STYLE (the same for all sixteen): stylized PBR game character in the bright, cute style of the reference renders - chunky proportions, softly rounded shapes, simple clear colours, clean and new.

## The four people (four images each)

Reference sheet Z1_A14_hoister_ref.png - the flag hoister: a guardsman in a dark navy-blue coat with gold buttons, gold epaulettes and white cuff stripes, a white belt, dark brown-black trousers, black boots, a tall black bearskin cap. 2.3 m tall to the top of the bearskin.
1. Z1_A14_hoister_apose_3q.png
2. Z1_A14_hoister_apose_front.png
3. Z1_A14_hoister_apose_side.png
4. Z1_A14_hoister_apose_back.png

Reference sheet Z1_A15_drill_instructor_ref.png - the drill instructor: an officer in a dark navy-blue officer's coat with gold trim, gold epaulettes and gold buttons, a red sash across the chest from the right shoulder to the left hip with a SHORT tight red knot at the hip, a white belt with a gold buckle, white breeches, white gloves, black boots, a black bicorne hat with gold trim and a gold cockade. NO staffs in the hands (the reference holds two - leave them out; empty gloved fists). 1.75 m tall to the top of the hat.
5. Z1_A15_drill_instructor_apose_3q.png
6. Z1_A15_drill_instructor_apose_front.png
7. Z1_A15_drill_instructor_apose_side.png
8. Z1_A15_drill_instructor_apose_back.png

Reference sheet Z3_A01_royal_guard_ref.png - the royal guard: a guardsman in a bright red coat with gold buttons, gold epaulettes, white cuffs with gold buttons, a white belt with a gold buckle, black trousers, black boots, a tall black bearskin cap. 2.3 m tall to the top of the bearskin.
9. Z3_A01_royal_guard_apose_3q.png
10. Z3_A01_royal_guard_apose_front.png
11. Z3_A01_royal_guard_apose_side.png
12. Z3_A01_royal_guard_apose_back.png

Reference sheet Z3_A02_sabre_officer_ref.png - the sabre officer: an officer in a dark navy-blue coat with gold buttons, gold epaulettes and gold cuff bands, a broad gold belt with a gold buckle, dark navy trousers, black boots, a dark navy peaked cap with a gold band and a black visor. No sabre (empty fists). 1.8 m tall to the top of the cap.
13. Z3_A02_sabre_officer_apose_3q.png
14. Z3_A02_sabre_officer_apose_front.png
15. Z3_A02_sabre_officer_apose_side.png
16. Z3_A02_sabre_officer_apose_back.png
