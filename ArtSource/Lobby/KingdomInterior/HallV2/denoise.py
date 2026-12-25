"""Open Image Denoise, the library inside Blender, called from numpy (R1136): smooths the sampling noise out of the hall's
light maps. clean(light, normal, albedo): float32 H x W x 3 each; the guides are free of noise and keep every edge."""
import ctypes as C
import os

import numpy as np

_lib = _dev = None


def _open():
    global _lib, _dev
    if _lib:
        return
    root = os.environ.get("BLENDER_SHARED", r"C:\Program Files\Blender Foundation\Blender 5.2\blender.shared")
    os.add_dll_directory(root)
    os.environ["PATH"] = root + os.pathsep + os.environ["PATH"]      # its processor part looks for its own helpers there
    _lib = C.CDLL(os.path.join(root, "OpenImageDenoise.dll"))
    P = C.c_void_p
    for name, res, args in (
            ("oidnNewDevice", P, [C.c_int]), ("oidnCommitDevice", None, [P]), ("oidnNewFilter", P, [P, C.c_char_p]),
            ("oidnSetSharedFilterImage", None, [P, C.c_char_p, P, C.c_int] + [C.c_size_t] * 5),
            ("oidnSetFilterBool", None, [P, C.c_char_p, C.c_bool]), ("oidnSetFilterInt", None, [P, C.c_char_p, C.c_int]), ("oidnCommitFilter", None, [P]),
            ("oidnExecuteFilter", None, [P]), ("oidnReleaseFilter", None, [P]),
            ("oidnGetDeviceError", C.c_int, [P, C.POINTER(C.c_char_p)])):
        f = getattr(_lib, name)
        f.restype, f.argtypes = res, args
    _dev = _lib.oidnNewDevice(1)                                     # the processor
    _lib.oidnCommitDevice(_dev)
    _check()


def _check():
    text = C.c_char_p()
    if _lib.oidnGetDeviceError(_dev, C.byref(text)):
        raise RuntimeError("OIDN: " + (text.value or b"?").decode())


def clean(light, normal=None, albedo=None, kind="RT"):
    _open()
    h, w = light.shape[:2]
    keep = []

    def image(f, name, a):
        a = np.ascontiguousarray(a, np.float32)
        keep.append(a)
        _lib.oidnSetSharedFilterImage(f, name, a.ctypes.data, 3, w, h, 0, 0, 0)   # 3: three floats
        return a

    f = _lib.oidnNewFilter(_dev, kind.encode())
    _check()
    out = np.zeros((h, w, 3), np.float32)
    image(f, b"color", light)
    if albedo is not None:
        image(f, b"albedo", albedo)
        if normal is not None:
            image(f, b"normal", normal)
        _lib.oidnSetFilterBool(f, b"cleanAux", True)
    out = image(f, b"output", out)
    if kind == "RT":
        _lib.oidnSetFilterBool(f, b"hdr", True)
    _lib.oidnSetFilterInt(f, b"maxMemoryMB", 700)                    # in tiles: the whole map at once ran a 16 GB PC out of memory
    _lib.oidnCommitFilter(f)
    _check()
    _lib.oidnExecuteFilter(f)
    _check()
    _lib.oidnReleaseFilter(f)
    return out


if __name__ == "__main__":                                          # a check: noisy squares come out flat, their edges stay
    r = np.random.default_rng(1)
    true = np.kron(r.uniform(.1, 2, (8, 8)), np.ones((64, 64)))[..., None].repeat(3, 2).astype(np.float32)
    seen = (true * r.gamma(4, .25, true.shape[:2] + (1,))).astype(np.float32)
    tint = np.kron(r.uniform(.1, 1, (8, 8, 3)), np.ones((64, 64, 1))).astype(np.float32)
    for kind, guide in (("RT", tint), ("RT", None), ("RTLightmap", None)):
        try:
            got = clean(seen, None, guide, kind)
            print(kind, "guided" if guide is not None else "", "error %.4f -> %.4f" % (np.abs(seen / true - 1).mean(), np.abs(got / true - 1).mean()))
        except RuntimeError as e:
            print(kind, e)
