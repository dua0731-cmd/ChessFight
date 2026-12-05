# Repaints a Sword Fight skill icon's gold (its energy, trails, glows) in the piece's own skill colour, without asking
# Codex again (user 12-05: "실제 기물 스킬 색으로 바꿔 줄 수 있어? 따로 코덱스에 요청하지 말고").
# Gold pixels = warm hue, clearly saturated (the ivory pieces are warm but pale, so they stay); each is re-coloured by its
# own brightness along the piece's dark -> base -> light ramp, blended in by how gold it is, so edges stay soft.
# Colours are the game's (SwordFightSkillFx.Board / PawnRushSkillFx.Board, Docs/VFX/README.md):
#   king  antique gold #C9952F (light #F1D48A, dark #7C5517)    queen bright gold #F2B73F (#FFF2C4, #A8690E)
#   rook  beige #D3B596 (#ECDCC8, #A3876B)                       bishop silver #C2C9D3 (#FAFBFD, #7B8491)
#   knight amber #7A3E10 with core #FFD9A8 (R213, the knight's VFX)
# Usage: <blender python> -I recolor.py <in.png> <out.png> <king|queen|rook|bishop|knight>
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', 'Tools', 'SkillIcons'))
import pngio  # noqa: E402

RAMPS = {   # (dark, base, light)
    'king': ('#7C5517', '#C9952F', '#F1D48A'),
    'queen': ('#A8690E', '#F2B73F', '#FFF2C4'),
    'rook': ('#7A6249', '#D3B596', '#ECDCC8'),
    'bishop': ('#6A7380', '#C2C9D3', '#FAFBFD'),
    'knight': ('#7A3E10', '#D4741C', '#FFC27A'),
}


def hexc(h):
    return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255.0


def main(src, dst, piece):
    w, h, rows = pngio.read(src)
    img = np.frombuffer(b''.join(bytes(r) for r in rows), np.uint8).reshape(h, w, 4).astype(np.float32)
    rgb = img[..., :3] / 255.0
    mx, mn = rgb.max(-1), rgb.min(-1)
    sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    d = np.maximum(mx - mn, 1e-4)
    hue = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    # How gold a pixel is: warm yellow-orange hue (gold, not the crimson hits), clearly saturated, not too dark.
    hue_w = np.clip(1 - np.abs(hue - 44) / 20, 0, 1)
    sat_w = np.clip((sat - 0.32) / 0.2, 0, 1)
    val_w = np.clip((mx - 0.22) / 0.15, 0, 1)
    m = (hue_w * sat_w * val_w)[..., None]
    lum = rgb @ np.array([0.3, 0.59, 0.11], np.float32)
    dark, base, light = (hexc(c) for c in RAMPS[piece])
    t = lum[..., None]
    # dark at 0.25, base at 0.55, light at 0.85, white above.
    lo = dark + (base - dark) * np.clip((t - 0.25) / 0.30, 0, 1)
    hi = base + (light - base) * np.clip((t - 0.55) / 0.30, 0, 1)
    col = np.where(t < 0.55, lo, hi)
    col = col + (1 - col) * np.clip((t - 0.88) / 0.12, 0, 1)
    out = rgb * (1 - m) + col * m
    res = np.concatenate([np.clip(out * 255 + 0.5, 0, 255).astype(np.uint8), img[..., 3:4].astype(np.uint8)], -1)
    pngio.write(dst, w, h, [bytearray(res[y].tobytes()) for y in range(h)])


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], sys.argv[3])
