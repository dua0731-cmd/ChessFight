"""Map art of the rooks' rampart that must look like JY's two sheets, and nothing more (fifth wording, 2026-12-03).

  python -u concept_same_sheet.py <out dir> <view> [--tag <suffix>] [--base <dir of grey-box renders>]
  python -u concept_same_sheet.py <out dir> --revise <draft picture> <name in REVISIONS>

JY on my fourth wording (concept_handoff.py: rook guards, twelve workers, banners, shields, a tent, a gold collar ring,
the older six-map sheet as the art-direction reference): "아니, 컨셉아트 더 이상해졌는데? 색은 누르스름하고, 불필요한
장식도 너무 많고, 텍스처도 구리고, 애초에 이제 뽑는건 맵 아트인만큼 캐릭터는 안넣어도 되는데 왜 넣는지 모르겠고.
그냥 이 이미지들처럼 나오면 되는데 그게 안돼?", with the sheets "1페이즈 · 오프닝" and "1페이즈 · 궁전 입구 근처 실외 A".
So: those two sheets are the ONLY style references (four of their panels, cut large); no characters; hardly any
decoration; the stone, colour and light named by what the sheets show and by measured colours; few words, because
every extra word became an extra thing in the picture. Image 5 is the grey box without figures (layout only).
"""
import os
import subprocess
import sys

REF = r'C:\cf-art\gen\rampart\style\ref'
STYLE = [(os.path.join(REF, 'p1_03_drillyard.png'), 'JY sheet 1페이즈 · 오프닝, panel 03 깃발 연무뜰'),
         (os.path.join(REF, 'p1_02_carriage.png'), 'JY sheet 1페이즈 · 오프닝, panel 02 왕실 마차뜰'),
         (os.path.join(REF, 'jyA_05_wall_2x.png'), 'JY sheet 1페이즈 · 궁전 입구 근처 실외 A, panel 05 성벽'),
         (os.path.join(REF, 'jyA_02_yard_2x.png'), 'JY sheet 1페이즈 · 궁전 입구 근처 실외 A, panel 02 수련장')]
# For repaints: the castle-wall panel first, and without the carriage yard (its pink paving and leaf shadows were
# copied into the first picture of this wording).
STYLE_REVISE = [STYLE[2], STYLE[0], STYLE[3]]
BASE = r'C:\cf-art\gen\rampart\b6'

HEAD = """Images 1, 2, 3 and 4 are panels from the approved concept-art sheets of a game: places of one royal castle. Image 5 is a rough untextured blockout of another place of the same castle.

Paint ONE new panel for those same sheets: the place of image 5, rendered EXACTLY like images 1 to 4. The same clean stylized 3D look, the same stone, wood, plants and sky, the same clear daylight, the same colours and the same amount of detail. It must look as if the same artist made it on the same day for the same sheet. One full-frame landscape picture, 3:2, no caption, no border, no text.
"""

RULES = """
RULES
- No characters at all: no pawns, no chess pieces, no people, no animals. This is map art.
- Hardly any decoration. Nothing that is not named above: no tents, carts, shields, barrels, crates, lanterns, flower beds, gold trim or emblems on the stone.
- Stone exactly as in images 1 to 4: big smooth pale cream blocks with wide soft bevels and soft joints, and gentle tone differences from block to block. Not small bricks, no dark outlines, no pattern on the faces.
- Wood exactly as in images 1 to 4: thick plain beams with soft broad grain and a few dark iron bands.
- Colour and light exactly as in images 1 to 4: clear neutral daylight, pale cream-white stone (about #E9D3C0 where the sun hits it), soft shadows, a clean blue sky with a few white clouds. No yellow, orange or sepia cast anywhere.
- Simple, calm and clean, like images 1 to 4. If in doubt, leave it out."""

VIEWS = {
    'q2_glacis': """
THE PLACE (keep this layout from image 5): the outer wall of the castle, about six times as high as the small figures in images 1 to 4, seen diagonally from above the yard in front of it. A low mound of packed earth lies along the foot of the wall, with one continuous earth ramp across its whole width. Six big wooden siege ladders lean in a row from the mound to the top of the wall. A big round tower stands where the wall bends on the left. On the right a massive gatehouse stands forward of the wall; its arched gateway is closed by an iron portcullis. Higher walls and towers with blue cone roofs rise behind, with two wooden hoisting frames on them. A red carpet with gold arrows runs across the yard to the ramp. The yard is plain paving and grass.
The only decoration: two banners on the gatehouse like the banners in images 1 and 3, and a few cypress trees and low shrubs along the wall like those in image 1.""",
}

REVISE_HEAD = """Image 1 is a draft picture. Images 2, 3 and 4 are panels from the approved concept-art sheets of a game: places of one royal castle (image 2 a castle wall, image 3 a drill yard, image 4 a training ground).

Repaint image 1 as a panel for those same sheets, rendered EXACTLY like images 2 to 4: the same clean stylized 3D look, the same stone, wood, plants and sky, the same clear daylight, the same colours and the same amount of detail. Keep the camera, the composition and everything in image 1 that is not mentioned below. One full-frame landscape picture, 3:2, no caption, no text. Make only these changes:
"""

REVISIONS = {
    # s1 was clean, without characters and with little decoration, but pink (lit stone hue 59 against the sheets' 69 to
    # 74), flat (contrast 122 against 137 to 154) and its walls were a flat grid of thin lines, not chunky blocks.
    'q2_glacis_s2': """1. Stone: rebuild the wall, the round tower, the gatehouse and the towers behind from big chunky stone blocks exactly like the blocks of image 2: each block a thick separate chunk with wide bevelled edges that catch the light, clear tone differences from block to block and soft joints. The outer wall is only about eight courses high. Pale cream-white stone as in images 2 and 3, with no pink or peach tint.
2. Ground: replace the pink paving of the yard with pale trodden sand like the ground of image 3, with grass at the edges. No leaf-shadow pattern.
3. Light: clear strong sunlight from the upper right as in images 2 and 3, with definite soft-edged shadows: the gatehouse and the tower throw shadows on the wall and the mound, every ladder throws a shadow on the wall, the battlements are bright on top and shaded on their sides.
4. Colour as in images 2 and 3: deep honey-brown timber with dark iron bands, deep green cypress, a clean saturated blue sky, a full red for the carpet and the banners. Nothing yellowish, nothing pink.
5. Keep everything else: the camera, the six ladders, the one continuous earth ramp, the two carpets with gold arrows, the gatehouse with its arch, portcullis and two banners, the hoisting frames and cone-roofed towers behind, the cypress trees and shrubs. No characters, no added decoration, no text.""",
    # critic8 on s2 (sameness with 오프닝 4, with 실외 A 6, clean 8): puffy pillow-bevelled blocks with speckled pitted
    # mottling, a cobalt sky, orange lumpy sand, flat frontal light, 40 % of the frame bare sand, cloned dark ladders,
    # cranes left as grey-box frames.
    'q2_glacis_s3': """1. Stone: every block has a FLAT smooth face and a small crisp bevel, exactly as the blocks of image 2: no puffy pillow shapes, no speckles, no pits, no grit. Each block is shaded in two or three smooth tones and differs a little in tone from its neighbours. Warm light grey-cream, as in image 2.
2. Sky: a lighter, softer blue than now, fading paler toward the horizon, with a few soft white clouds, as in images 2 and 3. A little soft haze over the far towers and hills.
3. Ground: the sand becomes pale cream-beige and smooth, exactly like the sand of image 3: no orange, no lumps, no pocks.
4. Light: a warm sun from the right side, as in image 3: soft long shadows fall to the left from the gatehouse, the tower, the ladders, the trees and the battlements.
5. Framing: move the camera a little closer, so that the wall, the mound and the gatehouse fill more of the picture and the bare sand in front is no more than a quarter of it.
6. Wood: a warmer mid-brown, as the wood of images 3 and 4, with dark iron bands. The six ladders do not lean at exactly the same angle.
7. The two hoisting frames behind the wall become simple finished wooden cranes like the wooden structures of image 2: thick beams, one pulley and a rope each.
8. Keep everything else: six ladders, the one continuous earth ramp, the two red carpets with gold arrows, the gatehouse with its arch, portcullis and two banners, the round tower, the cone-roofed towers, the cypress trees and shrubs. No characters, no added decoration, no text.""",
    # critic9 on s3 (오프닝 5, 실외 A 6, clean 9): stone, sky and wood now right, but too bare and flat (45 % plain sand,
    # no growth, weak shadows) and the cranes read as gallows. The draft given to this pass is s3 cropped closer.
    'q2_glacis_s4': """1. Growth, as images 2 and 3 have it, and nothing else added: a stone planter with pink and yellow flowers on each side of the gateway; ivy on one corner of the gatehouse and on the round tower; a cluster of three cypress trees left of the round tower; flowering shrubs at both ends of the earth mound; deeper, richer greens.
2. Ground: along the near edge of the sand runs a low stone kerb with a strip of grass, a few grass tufts and small stones; the sand itself keeps a few soft footprints and wheel tracks, like the sand of image 3.
3. Light: a stronger warm sun from the right, as in image 3: every ladder casts a clear soft shadow on the wall, the battlements cast shadows, the gatehouse throws a long shadow across the right end of the mound, the trees throw shadows on the ground.
4. The two wooden machines behind the wall are clearly CRANES: each has a slanted jib arm on a sturdy frame and lifts a wooden crate on a hook. No post-and-crossbeam shape with a hanging rope.
5. The six ladders lean at slightly different angles, and one is a little shorter than the others.
6. Keep everything else exactly: the flat-faced stone blocks with crisp bevels, the soft blue sky, the warm brown wood, six ladders, the one continuous earth ramp, the two red carpets with gold arrows, the gatehouse with its arch, portcullis and two banners, the round tower, the cone-roofed towers. No characters, no other decoration, no text.""",
}


def run(prompt, dst, refs):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(os.path.splitext(dst)[0] + '.prompt.txt', 'w', encoding='utf-8') as f:
        f.write('REFERENCES, in order:\n' + '\n'.join('%d. %s  (%s)' % (i + 1, p, role) for i, (p, role) in enumerate(refs)))
        f.write('\n\nTOOL: Codex built-in image generation through C:/cf-art/tools/codeximg.py (no model, seed or size was set).\n\nPROMPT:\n' + prompt + '\n')
    cmd = [sys.executable, r'C:\cf-art\tools\codeximg.py', '--prompt', prompt, '--out', dst]
    for p, _ in refs:
        cmd += ['--ref', p]
    r = subprocess.run(cmd, capture_output=True, text=True, encoding='utf-8', errors='replace')
    tail = (r.stdout or '').strip().splitlines()[-2:]
    print(os.path.basename(dst), 'exit', r.returncode, '|', ' / '.join(tail), flush=True)
    if r.returncode != 0:
        print((r.stderr or '')[-600:], flush=True)


def main():
    args = sys.argv[1:]
    out = args.pop(0)
    tag, views, revise, base = '', [], None, BASE
    while args:
        a = args.pop(0)
        if a == '--tag':
            tag = args.pop(0)
        elif a == '--base':
            base = args.pop(0)
        elif a == '--revise':
            revise = (args.pop(0), args.pop(0))
        else:
            views.append(a)
    if revise:
        src, name = revise
        run(REVISE_HEAD + REVISIONS[name], os.path.join(out, name + '.png'), [(src, 'the draft to repaint')] + STYLE_REVISE)
        return
    for v in views:
        refs = STYLE + [(os.path.join(base, v + '.png'), 'grey box of this place without figures (layout only)')]
        run(HEAD + VIEWS[v] + RULES, os.path.join(out, v + tag + '.png'), refs)


main()
