"""A route file read to its last byte before it goes into the public repository (R1152).

  python check_book.py <course>.bytes [...] [--texts]

The format CFR2 as Assets/Scripts/BotPlay/RouteBook.cs reads it. Fails when a byte is left over or missing, a piece goes on
to one that is not there, or a text is anything but the path or the type of an object of the course: the file has room for
no person, match or time, and this shows that nothing else is in it. --texts prints every text.
"""
import argparse, re, struct, sys

PATH = re.compile(r"[A-Za-z0-9_ .,()\[\]/#+:&'|\u2460-\u2473-]*")     # (the menagerie numbers its groups in circles)
TYPE = re.compile(r"[A-Za-z][A-Za-z0-9_.+]*")
KINDS = ["ground", "mover", "air", "dive", "up", "climb", "loose"]


class Reader:
    def __init__(self, data):
        self.d, self.i = data, 0

    def take(self, form):
        n = struct.calcsize("<" + form)
        if self.i + n > len(self.d):
            raise ValueError(f"the file ends at {len(self.d)}, {self.i + n} is asked for")
        v = struct.unpack_from("<" + form, self.d, self.i)
        self.i += n
        return v[0] if len(v) == 1 else v

    def text(self):
        n = self.take("H")
        t = self.d[self.i:self.i + n]
        if len(t) < n:
            raise ValueError("a text runs past the end")
        self.i += n
        return t.decode("utf-8")


def look(file, texts):
    data = open(file, "rb").read()
    r = Reader(data)
    if r.d[:4] != b"CFR2":
        raise ValueError("no CFR2 file")
    r.i = 4
    stand, exit_z = r.take("ff")
    parts = [(r.text(), r.text()) for _ in range(r.take("H"))]
    odd = [t for path, kind in parts for t, form in ((path, PATH), (kind, TYPE)) if not form.fullmatch(t)]
    count, rows, goals, links = r.take("I"), 0, 0, []
    kinds = [0] * len(KINDS)
    for _ in range(count):
        n, togo, behind, goal, nexts = r.take("HffBB")
        goals += goal != 0
        links += [r.take("HB")[0] for _ in range(nexts)]
        r.take("f")
        rows += n
        for _ in range(n):
            x = r.take("hhhBBbbBhBB")
            kinds[x[3]] += 1
            if x[9] > len(parts) or x[10] > len(parts):
                raise ValueError("a look on a part that is not in the list")
            if x[3] == 1:
                r.take("hhh")
    if r.i != len(data):
        raise ValueError(f"{len(data) - r.i} bytes left over")
    if any(k >= count for k in links):
        raise ValueError("a piece goes on to one that is not there")
    print(f"{file}: {len(data)} bytes, {count} pieces ({goals} through the exit), {rows} looks "
          f"({', '.join(f'{k} {n}' for k, n in zip(KINDS, kinds) if n)}), {len(parts)} parts, stands {stand:.2f} m, exit {exit_z:.1f} m")
    if texts:
        for path, kind in parts:
            print("   ", kind, "|", path)
    if odd:
        raise ValueError("texts that are no object's path or type: " + ", ".join(repr(t) for t in odd[:8]))


def main():
    a = argparse.ArgumentParser()
    a.add_argument("files", nargs="+")
    a.add_argument("--texts", action="store_true")
    a = a.parse_args()
    bad = 0
    for f in a.files:
        try:
            look(f, a.texts)
        except (ValueError, struct.error, UnicodeDecodeError) as e:
            print(f"{f}: {e}")
            bad += 1
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
