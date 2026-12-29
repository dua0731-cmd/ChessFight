# The game-like cut (user 12-28: "게임스킬 4번 좋다 이런식으로"): a take with its low rumble taken off, trimmed, evened. exec'd after bake.py's functions.
def piece(k, n, longest, low=90):
    x = hp(load(f'{S}/raw/{k}_{n}.mp3'), low, 6); e = env(x); top = e.max(); h = int(np.argmax(e)); on = max(0, int(np.where(e > top * .1)[0][0]) - int(.002 * SR))
    b = min(len(x), ends(e, h, top * 10 ** (-40 / 20)) + int(.01 * SR), on + int(longest * SR)); y = x[on:b].copy()
    fi = int(.002 * SR); y[:fi] *= np.linspace(0, 1, fi); fo = min(len(y) // 2, int(.09 * SR)); y[-fo:] *= np.cos(np.linspace(0, np.pi / 2, fo)) ** 2
    y = y / np.abs(y).max() * .5
    for _ in range(3): y = limited(y, min(9.0, LOUD - loudest(y)))
    return y
def layers(ls):
    # each: (source, take, low cut Hz, longest s, pitch, gain dB, wait s)
    out = np.zeros(int(2 * SR)); end = 0
    for k, n, low, longest, pitch, gain, wait in ls:
        y = piece(k, n, longest, low); y = np.interp(np.arange(0, len(y) - 1, pitch), np.arange(len(y)), y) * 10 ** (gain / 20); a = int(wait * SR); out[a:a + len(y)] += y; end = max(end, a + len(y))
    y = out[:end]; y = y / np.abs(y).max() * .5
    for _ in range(3): y = limited(y, min(9.0, LOUD - loudest(y)))
    return y
