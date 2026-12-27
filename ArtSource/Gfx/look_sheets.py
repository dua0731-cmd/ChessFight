"""Sheets and numbers of GfxShots' and YardLookShots' pictures: one place in every look beside each other.

    python look_sheets.py <folder with the .png> [<folder for the sheets>] [--width 800] [--columns 2]

For each place <section>_<spot>.jpg, every look with its name on it, and numbers.csv / numbers.txt: brightness (CIE L*, 0 to 100: mean, and the
darkest and brightest twentieth), spread (its standard deviation), colour (mean chroma), warmth (mean b*: yellow over 0, blue under it), and how
much of the picture is nearly black (L* under 12) or burnt out (over 97).
"""
import argparse
import csv
import re
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

SECTION = re.compile(r"^(?P<place>.+)_(?P<spot>\d|0wide|pcb|pcf)_(?P<tag>[a-z]+)_(?P<look>\w+)$")
YARD = re.compile(r"^(?P<place>PracticeYard|Tutorial)_(?P<spot>[a-z]+)_(?P<look>\w+)$")
COLUMNS = ("place", "spot", "look", "mean", "dark5", "bright5", "spread", "colour", "warmth", "black_pct", "burnt_pct")


def lab(rgb: np.ndarray) -> np.ndarray:
    """sRGB bytes to CIE L*a*b* (D65)."""
    c = rgb.astype(np.float32) / 255
    c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    m = np.array([[.4124, .3576, .1805], [.2126, .7152, .0722], [.0193, .1192, .9505]], np.float32)
    xyz = c @ m.T / np.array([.9505, 1., 1.089], np.float32)
    f = np.where(xyz > .008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def numbers(picture: Image.Image) -> list[float]:
    v = lab(np.asarray(picture.resize((800, round(800 * picture.height / picture.width)), Image.Resampling.BOX)))
    light, chroma = v[..., 0], np.hypot(v[..., 1], v[..., 2])
    return [light.mean(), np.percentile(light, 5), np.percentile(light, 95), light.std(), chroma.mean(), v[..., 2].mean(),
            100 * (light < 12).mean(), 100 * (light > 97).mean()]


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("folder", type=Path)
    parser.add_argument("out", type=Path, nargs="?")
    parser.add_argument("--width", type=int, default=800)
    parser.add_argument("--columns", type=int, default=2)
    args = parser.parse_args()
    out = args.out or args.folder / "sheets"
    out.mkdir(parents=True, exist_ok=True)
    places: dict[tuple[str, str], list[tuple[str, Path]]] = {}
    for path in sorted(args.folder.glob("*.png"), key=lambda p: p.stat().st_mtime):
        found = SECTION.match(path.stem) or YARD.match(path.stem)
        if found:
            places.setdefault((found["place"], found["spot"]), []).append((found["look"], path))
    rows = []
    font = ImageFont.load_default(size=max(16, args.width // 32))
    for (place, spot), looks in places.items():
        cells = []
        for look, path in looks:
            with Image.open(path) as source:
                picture = source.convert("RGB")
            rows.append([place, spot, look] + [round(float(v), 1) for v in numbers(picture)])
            cell = picture.resize((args.width, round(args.width * picture.height / picture.width)), Image.Resampling.LANCZOS)
            draw = ImageDraw.Draw(cell)
            box = draw.textbbox((12, 8), look, font=font)
            draw.rectangle((0, 0, box[2] + 12, box[3] + 10), fill=(0, 0, 0))
            draw.text((12, 8), look, font=font, fill=(255, 255, 255))
            cells.append(cell)
        columns = min(args.columns, len(cells))
        height = cells[0].height
        sheet = Image.new("RGB", (columns * args.width + (columns - 1) * 6, -(-len(cells) // columns) * (height + 6) - 6), (24, 24, 24))
        for i, cell in enumerate(cells):
            sheet.paste(cell, (i % columns * (args.width + 6), i // columns * (height + 6)))
        sheet.save(out / f"{place}_{spot}.jpg", quality=88)
    with open(out / "numbers.csv", "w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f)
        writer.writerow(COLUMNS)
        writer.writerows(rows)
    lines = [f"{'place':<26}{'spot':<7}{'look':<11}" + "".join(f"{c:>10}" for c in COLUMNS[3:])]
    lines += [f"{r[0]:<26}{r[1]:<7}{r[2]:<11}" + "".join(f"{v:>10.1f}" for v in r[3:]) for r in rows]
    (out / "numbers.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"{len(rows)} pictures of {len(places)} places: {out}")


if __name__ == "__main__":
    main()
