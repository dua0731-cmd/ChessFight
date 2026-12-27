"""Run by Blender after export.py on the PC (rampart_make.ps1): packs what it wrote under RR_REPO into one zip for rampart_pass.ps1.

... --python export.py --python pack.py -- pieces.npz models <the zip to write>
"""

import os
import sys
import zipfile


def pack(root, to):
    n = 0
    with zipfile.ZipFile(to, "w", zipfile.ZIP_DEFLATED, compresslevel=4) as z:
        for d, _, files in os.walk(os.path.join(root, "Assets")):
            for f in sorted(files):
                p = os.path.join(d, f)
                z.write(p, os.path.relpath(p, root).replace(os.sep, "/"))
                n += 1
    print("packed", n, "files,", round(os.path.getsize(to) / 1e6, 1), "MB", flush=True)


if __name__ == "__main__":
    pack(os.environ["RR_REPO"], sys.argv[sys.argv.index("--") + 3])
