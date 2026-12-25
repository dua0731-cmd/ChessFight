"""Pieces taken out of a route file where the course has changed under them (R1175).

  python cut_routes.py <course>.bytes --box x0 x1 z0 z1 [--box ...] [--out <file>]

A piece is dropped when any of its looks is inside one of the boxes (the course's frame, metres: the floor is a pond now, a
wall stands there); the other pieces keep their order, and what they went on to is renumbered. Where nothing is left the bots
go on with the live way planner. A course changed for good wants new ways from new runs (README.md): this only keeps the old
ones from walking bots into what was not there when they were made.
"""
import argparse, struct


def main():
    a = argparse.ArgumentParser()
    a.add_argument("file")
    a.add_argument("--box", nargs=4, type=float, action="append", required=True)
    a.add_argument("--out")
    a = a.parse_args()
    d = open(a.file, "rb").read()
    if d[:4] != b"CFR2":
        raise SystemExit("no CFR2 file")
    i = 12
    parts, = struct.unpack_from("<H", d, i)
    i += 2
    for _ in range(parts * 2):
        n, = struct.unpack_from("<H", d, i)
        i += 2 + n
    head = d[:i]
    count, = struct.unpack_from("<I", d, i)
    i += 4
    clips = []
    for _ in range(count):
        first = struct.unpack_from("<HffBB", d, i)
        i += 12
        nexts = [struct.unpack_from("<HB", d, i + 3 * k) for k in range(first[4])]
        i += 3 * first[4]
        more, = struct.unpack_from("<f", d, i)
        i += 4
        start, inside = i, False
        for _ in range(first[0]):
            x, _, z, kind = struct.unpack_from("<hhhB", d, i)
            i += struct.calcsize("<hhhBBbbBhBB") + (6 if kind == 1 else 0)
            inside |= any(b[0] <= x * .01 <= b[1] and b[2] <= z * .01 <= b[3] for b in a.box)
        clips.append((first, nexts, more, d[start:i], inside))
    if i != len(d):
        raise SystemExit("bytes left over")
    new = {}
    for k, c in enumerate(clips):
        if not c[4]:
            new[k] = len(new)
    out = bytearray(head) + struct.pack("<I", len(new))
    for k, (first, nexts, more, rows, _) in enumerate(clips):
        if k not in new:
            continue
        kept = [(new[n], link) for n, link in nexts if n in new]
        out += struct.pack("<HffBB", *first[:4], len(kept))
        for n, link in kept:
            out += struct.pack("<HB", n, link)
        out += struct.pack("<f", more) + rows
    open(a.out or a.file, "wb").write(out)
    print(f"{len(clips)} pieces, {len(clips) - len(new)} dropped, {len(new)} kept, {len(d)} -> {len(out)} bytes")


if __name__ == "__main__":
    main()
