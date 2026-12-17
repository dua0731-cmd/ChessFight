"""Colour statistics of a picture, to compare a render with the concept art by numbers.

  python C:/cf-art/tools/measure.py <image> [x0,y0,x1,y1 ...]

Without boxes: the whole picture. A box is in fractions of the picture (0-1, x from the left, y from the top), e.g.
0.40,0.50,0.48,0.66. For each: mean colour (hex, sRGB), mean luma (0-255), mean saturation (0-100, HSV), and for the
whole picture also the luma's 10th, 50th and 90th percentiles and the share of pixels that are vivid (saturation over 40
and luma over 80).
"""
import colorsys
import subprocess
import sys

FF = r'C:\Program Files\Krita (x64)\bin\ffmpeg.exe'
W, H = 382, 225


def load(path):
    raw = subprocess.run([FF, '-loglevel', 'error', '-i', path, '-vf', 'scale=%d:%d:flags=area,format=rgb24' % (W, H),
                          '-frames:v', '1', '-f', 'rawvideo', '-'], capture_output=True, check=True).stdout
    return raw


def stats(raw, box=None):
    x0, y0, x1, y1 = (0, 0, W, H) if box is None else (int(box[0] * W), int(box[1] * H), max(int(box[0] * W) + 1, int(box[2] * W)),
                                                         max(int(box[1] * H) + 1, int(box[3] * H)))
    lum, sat, n = [], 0.0, 0
    r = g = b = 0
    vivid = 0
    for y in range(y0, min(H, y1)):
        for x in range(x0, min(W, x1)):
            i = (y * W + x) * 3
            pr, pg, pb = raw[i], raw[i + 1], raw[i + 2]
            r += pr
            g += pg
            b += pb
            l = 0.2126 * pr + 0.7152 * pg + 0.0722 * pb
            lum.append(l)
            s = colorsys.rgb_to_hsv(pr / 255, pg / 255, pb / 255)[1] * 100
            sat += s
            if s > 40 and l > 80:
                vivid += 1
            n += 1
    lum.sort()
    return {'hex': '#%02x%02x%02x' % (round(r / n), round(g / n), round(b / n)), 'luma': sum(lum) / n, 'sat': sat / n,
            'p10': lum[int(n * 0.1)], 'p50': lum[n // 2], 'p90': lum[int(n * 0.9)], 'vivid': vivid / n * 100}


def main():
    path = sys.argv[1]
    raw = load(path)
    s = stats(raw)
    print('%s\n  whole: mean %s  luma %.0f (p10 %.0f, p50 %.0f, p90 %.0f)  saturation %.0f  vivid %.0f%%'
          % (path, s['hex'], s['luma'], s['p10'], s['p50'], s['p90'], s['sat'], s['vivid']))
    for a in sys.argv[2:]:
        box = [float(v) for v in a.split(',')]
        s = stats(raw, box)
        print('  box %s: mean %s  luma %.0f  saturation %.0f' % (a, s['hex'], s['luma'], s['sat']))


if __name__ == '__main__':
    main()
