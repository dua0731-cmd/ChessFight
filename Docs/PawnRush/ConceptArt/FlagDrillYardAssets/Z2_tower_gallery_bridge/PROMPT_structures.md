<!-- Tripo 권장 면 수: 시트 1(그물탑 나무 뼈대 5조각) 약 30,000 · 시트 2(아치 회랑 3조각) 약 25,000.
     까닭: 시트 1은 벽판 둘(게임에서 30여 번 반복, 다듬은 뒤 각 1,000) · 기둥(20여 번, 400) · 보 띠(10여 번, 500) · 그물 위 문틀(한 번, 4,000) = 약 7,000의 4배쯤;
     시트 2는 아치 칸(24번쯤 반복, 2,000) · 모서리 기둥(4번, 1,000) · 처마 띠(24번쯤, 600) = 약 3,600의 6배쯤(아치 곡선이 뭉개지지 않게 넉넉히).
     R1080 12-13, 사용자 "시트 요청해" (구역 2 구조물: 그물탑을 컨셉 FD_C1의 나무 뼈대 탑으로, 서쪽 회랑을 아치 회랑으로). -->

You are making reference sheets for a 3D modeler: each sheet will be turned into 3D models by an image-to-3D tool, and the modeler then cuts the result apart by looking at it from straight above. Use your image generation tool; do NOT write code. Generate exactly TWO images, each a wide landscape picture at whatever size the built-in image tool returns for a 3:2 picture (do NOT use any CLI or API fallback and do not ask about the size), and save each generated PNG into the current working directory under the exact names Z2_S1_tower_frame_sheet.png and Z2_S2_arched_gallery_sheet.png. Never resize, crop or convert a result.

This prompt is complete: read no other file in the repository and change nothing else. Call the image tool at most twice per sheet (regenerate once only if a rule below is broken, and keep the better one). Make sheet 1 first. After saving, reply with the two paths and one short line each.

## Attach to BOTH sheets, in this order

- Image 1: ref1_style_sheet.jpg - the team's approved concept-art sheet. It sets the style.
- Image 2: ref_FD_C1_overview_v2.png - the approved concept of this place, a drill yard inside a castle: take the look of its timber net tower (top right) and its arched stone gallery (the long wall with round arches, middle).
- Image 3: ref_FD_C1_net_tower_crop.png - a close crop of that timber net tower: square honey-brown posts with dark iron bands, cross beams, braces.
- Image 4: ref_FD_C1_arcade_crop.png - a close crop of that arched gallery: pale cream stone blocks, a row of tall round-headed arches with dark insides, piers between them.
- Image 5 (for sheet 2 only): Z2_S1_tower_frame_sheet.png, the finished first sheet, so both sheets look made by the same artist on the same day.

Images 2 to 4 are scenes: take only their look (materials, colours, bevels, light) from them, never their layout. The nets in image 3 are NOT wanted: the nets are made separately.

## Every sheet must be (the 3D tool and the cutting fail otherwise)

- Several separate objects standing on an invisible floor, in one or two rows, each whole, with a wide gap of plain white between any two (at least a fifth of the smaller one's width): nothing touches, overlaps or hides another, nothing is cut off by the picture's edge.
- Plain pure white background. No ground, no floor line, no scenery; only a soft faint contact shadow under each object.
- Every object in the same three-quarter view: its front and its right side both visible, seen from slightly above (about 15 degrees), all at the same scale (their real sizes below relate to each other).
- Soft, even, neutral studio light; no hard shadows across the objects, no coloured light, no rim glow.
- Big clean shapes with clear joints between parts; smooth faces without pores, pits, scratches, cracks or noise. Wood grain and stone texture only as soft painted colour variation and a few broad shallow grooves, never as fine relief.
- No text, letters, numbers, labels, logos, emblems, arrows, banners, flags, cloth, nets, ropes thinner than a finger, glass, lamps, lanterns, candles, fire, smoke, water, people, pawns or chess pieces.

STYLE (word for word the same for both): stylized PBR game prop in the bright, cute style of images 1 to 4 - chunky proportions, softly rounded bevelled edges, simple clear colours: pale cream stone blocks of slightly different brightness, warm honey-brown timber, a few dark iron fittings with round rivets, plain gold; clean and new, not dirty, not worn.

## Sheet 1: Z2_S1_tower_frame_sheet.png - the timber net tower's kit (five objects, left to right)

The tower is a solid timber-framed block (people walk on its top, climb nets on its front); these parts dress its sides. Sizes are the real game sizes, width x height x depth.

1. A framed plank wall panel, 2.0 m wide x 4.2 m high x 0.25 m deep: horizontal honey-brown planks filling it, a thick timber rail along its top and its bottom, and on its front one big diagonal X brace of two square timbers, dark iron plates with round rivets where the brace meets the rails. NO posts at its sides: its left and right ends are cut flat and square so panels line up end to end and stack two high. Flat back.
2. A second framed plank wall panel, the same size and planks, with one thick horizontal middle rail across it instead of the X brace, small iron plates with rivets where the middle rail ends. Ends cut flat and square, flat back.
3. One square corner post, 0.35 m x 0.35 m and 4.4 m tall, honey-brown, softly chamfered edges, three dark iron bands with round rivets (near its foot, in its middle, near its top), a flat square cap on top.
4. A heavy gantry that stands over the top of a net: two square posts 2.6 m tall standing 10.4 m apart, joined at their tops by one thick crossbeam 10.8 m long, a short diagonal knee brace in each top corner, dark iron bands and plates with round rivets, and hanging from the middle of the crossbeam one chunky wooden pulley block with an iron strap (no rope). About 10.8 m wide x 2.8 m high x 0.4 m deep. Flat feet.
5. A straight edge beam that trims the edge of a timber platform: 4.0 m long x 0.35 m high x 0.3 m deep, honey-brown, two dark iron plates with round rivets on its front. Ends cut flat and square so beams line up end to end.

## Sheet 2: Z2_S2_arched_gallery_sheet.png - the arched stone gallery's kit (three objects, left to right)

The gallery is a solid stone block 9 m high (guards march on its top); these parts dress its long sides. Sizes are the real game sizes, width x height x depth.

1. One bay of the arcade wall, 4.0 m wide x 9.0 m high x 0.35 m deep (a thick slab: its back is flat): large pale cream stone blocks with soft bevels, each a slightly different brightness, a plain plinth course 0.6 m high along the bottom, in its middle one tall round-headed arch 2.4 m wide and 5.5 m high whose inside is a SHALLOW DARK RECESS (a flat dark shadow-brown back face set a little into the slab - NOT an opening, not see-through), a ring of wedge-shaped arch stones round it, a slightly proud string course across the bay at about 7 m, and at each side a HALF pier (so the next bay's half pier makes one whole pier with it). Left and right ends cut flat and square so bays line up end to end. Flat top, flat bottom, flat back.
2. One corner pier for the ends of the gallery, 1.2 m wide x 9.0 m high x 0.6 m deep: large pale cream stone blocks, stepped back twice as it rises (like a short buttress), a plain plinth at the foot, a flat stone cap on top. Flat back, flat bottom.
3. A straight crown cornice that runs along the top of the gallery wall, 4.0 m long x 0.5 m high x 0.5 m deep: pale cream stone, a row of chunky square corbels under a flat projecting top band with softly rounded edges. Ends cut flat and square so cornices line up end to end. Flat back.
