"""Once, on a computer that can upload git-lfs files: puts the third royal eagle's four files into the game.

    python unpack.py <repository>

The model comes whole; the three textures are main's (commit 60c97d59) with the changed pixels added, so main's have to be asked of git-lfs first
(this does it). Everything is checked against what was made. This folder is deleted again once the files are in.
"""

import hashlib
import io
import lzma
import os
import subprocess
import sys

import numpy as np
from PIL import Image

FROM = "60c97d59"
MODEL = "8186b366c847da2eb43e42345f7409da3a2a8b6ac6dcf1977aa36b01d54831c7"
PIXELS = {
    "BaseColor": "3e6e17fe531a88a7377e9a34bccf591ca11bbee50bae742120fdb08b233cfacb",
    "MetalSmooth": "ca00d7000a7462066450325a89e9ec8c0a7883ad454056d1b082d95e74d2c5d7",
    "Normal": "6e56f1bbcdc74984846a70c3685a6f504a9a0dd919871e6b439cef009df49da4",
}


def main():
    here, repo = os.path.dirname(os.path.abspath(__file__)), os.path.abspath(sys.argv[1])
    model = lzma.decompress(open(os.path.join(here, "TU_Eagle.fbx.xz"), "rb").read())
    assert hashlib.sha256(model).hexdigest() == MODEL, "the model is not the one that was made"
    out = {"Assets/Art/Tutorial/Models/TU_Eagle.fbx": model}
    for name, sha in PIXELS.items():
        path = f"Assets/Art/Tutorial/Textures/TU_EagleCarved_{name}.png"
        pointer = subprocess.run(["git", "show", f"{FROM}:{path}"], cwd=repo, check=True, capture_output=True).stdout
        old = subprocess.run(["git", "lfs", "smudge"], cwd=repo, input=pointer, check=True, capture_output=True).stdout
        a = np.asarray(Image.open(io.BytesIO(old)))
        assert a.shape == (2048, 2048, 4) and a.dtype == np.uint8, (name, a.shape, a.dtype)
        change = np.frombuffer(lzma.decompress(open(os.path.join(here, f"{name}.xz"), "rb").read()), np.uint8).reshape(4, 2048, 2048)
        new = np.ascontiguousarray(a + change.transpose(1, 2, 0))
        assert hashlib.sha256(new.tobytes()).hexdigest() == sha, f"{name} did not come out as it was made"
        file = io.BytesIO()
        Image.fromarray(new, "RGBA").save(file, "PNG", optimize=True)
        out[path] = file.getvalue()
    for path, data in out.items():
        with open(os.path.join(repo, path), "wb") as f:
            f.write(data)
        print(path, len(data), hashlib.sha256(data).hexdigest())


if __name__ == "__main__":
    main()
