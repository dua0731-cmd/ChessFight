"""Guide pictures of single assets for image-to-3D (Tripo Studio MCP), in the look of the approved concept (2026-12-03).

  python -u concept_assets2.py <out dir> <asset> [<asset> ...]

Image 1 = the concept of the place they belong to (C:\\cf-art\\gen\\rampart\\c6\\q2_glacis_s4_tone.png), images 2 and 3 =
panels of JY's sheets (05 성벽, 03 깃발 연무뜰). One object a picture, alone on white: image-to-3D takes no words, so the
picture must carry everything. Kept from the wall-module study: perfectly smooth faces (pores in a guide picture come
back as craters in the mesh), flat cut ends on the piece that tiles, no thin loose parts, the whole object in frame.
"""
import os
import subprocess
import sys

CONCEPT = r'C:\cf-art\gen\rampart\c6\q2_glacis_s4_tone.png'
REF = r'C:\cf-art\gen\rampart\style\ref'
REFS = [CONCEPT, os.path.join(REF, 'jyA_05_wall_2x.png'), os.path.join(REF, 'p1_03_drillyard.png')]

HEAD = """Image 1 is finished concept art of a castle wall in a game. Images 2 and 3 are approved concept art of the same game.
Draw ONE game asset from that castle, alone on a plain white background: %s
Render it exactly like the same thing in image 1 and in the style of images 2 and 3: the same clean stylized 3D look, the same materials and colours. Three-quarter view from the front left, slightly from above. The whole object is inside the picture with a clear white margin all round. Soft even studio light. No cast shadow on the background, no ground plane, no text, no characters, nothing else in the picture. Surfaces are smooth and clean: no pores, no pits, no grit, no thin loose parts."""

ASSETS = {
    'wall_bay': 'one straight section of the outer wall, cut out of the wall like a slice of cake: 4 metres wide, 8.5 metres high and 3 metres deep. Big flat-faced cream-grey stone blocks with small crisp bevels, about eight courses; a slightly projecting plinth course at the foot; on top a parapet with ONE battlement block in the middle and a gap on each side of it, and behind the parapet a flat paved walkway. The left end and the right end are cut perfectly flat and vertical.',
    'round_tower': 'the round tower of the wall, whole: a plain drum about 12 metres across and 11 metres high of big flat-faced cream-grey stone blocks with small crisp bevels, a slightly wider foot course, three narrow arrow slits, and a ring of battlements on top round a flat roof.',
    'gatehouse': 'the gatehouse, whole: a massive rectangular block 15 metres wide, 8.5 metres high and 12 metres deep of big flat-faced cream-grey stone blocks with small crisp bevels; in the middle of its front a wide round arch of big wedge stones, closed by a dark iron portcullis with round studs; battlements along the top edge; plain side walls. No banners and no plants on it.',
    'siege_ladder': 'one wooden siege ladder, about 9 metres long, standing upright and leaning slightly back: two thick rails of warm brown timber, ten thick rungs, and a dark iron band with bolts at the top and at the foot of each rail.',
    'crane': 'one wooden crane: a sturdy cross-braced timber frame on a square base with a slanted jib arm, a big wooden winding drum, a chain with an iron hook, and a wooden crate hanging from the hook. Warm brown timber with dark iron bands.',
    'cone_tower': 'one slender round tower, about 7 metres across and 18 metres high, of big flat-faced cream-grey stone blocks, with battlements, a blue slate cone roof and a small red pennant on top.',
    'cypress': 'one tall slim cypress tree, about 6 metres high: a dense deep-green spindle of soft leafy clumps on a short brown trunk.',
    'planter': 'one stone planter: a square cream-grey stone tub on a small stepped foot, about 1.2 metres high, filled with a dome of pink and yellow flowers and green leaves.',
    'shrub': 'one round flowering shrub, about 1.5 metres across: a dense dome of green leafy clumps dotted with pink flowers.',
    # Added when the local generator could not make the whole gatehouse or the towers (too heavy for 16 GB): the block
    # and the drums are built from wall bays by rule, and only these two pieces are generated.
    'gate_arch': 'the front of the gatehouse as one flat slab cut out of the wall like a slice of cake: 9 metres wide, 8.5 metres high and 2 metres deep, of big flat-faced cream-grey stone blocks with small crisp bevels; in its middle a wide round arch of big wedge stones on two plain imposts, closed by a dark iron portcullis with round studs; on top a parapet with three battlement blocks. The left end and the right end are cut perfectly flat and vertical. No banners and no plants.',
    'cone_roof': 'one blue slate cone roof for a round tower, about 8 metres across and 7 metres high, of big flat blue-grey shingles in a few rows, with a small gold ball and a short red pennant on top. Only the roof, with a flat round underside.',
}


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for name in sys.argv[2:]:
        prompt = HEAD % ASSETS[name]
        dst = os.path.join(out, name + '.png')
        with open(os.path.join(out, name + '.prompt.txt'), 'w', encoding='utf-8') as f:
            f.write('REFERENCES, in order:\n' + '\n'.join(REFS) + '\n\nPROMPT:\n' + prompt + '\n')
        cmd = [sys.executable, r'C:\cf-art\tools\codeximg.py', '--prompt', prompt, '--out', dst]
        for r in REFS:
            cmd += ['--ref', r]
        r = subprocess.run(cmd, capture_output=True, text=True, encoding='utf-8', errors='replace')
        tail = (r.stdout or '').strip().splitlines()[-1:]
        print(name, 'exit', r.returncode, '|', ' / '.join(tail), flush=True)
        if r.returncode != 0:
            print((r.stderr or '')[-400:], flush=True)


main()
