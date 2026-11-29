# Turns the ElevenLabs takes in ArtSource/Emotes/Pawn/Sfx/<name>_<k>.mp3 into the game's clips
# Assets/Resources/Emotes/Sfx/<name>.wav (the names PawnEmotePlayer.Cues plays): mono 16-bit 44.1 kHz, no leading
# silence (the cue lands on the hit), one event only for single hits, peak 0.9 (loudness per cue is set in code).
#
#   blender -b --factory-startup --python process_sfx.py
#
# The AI cannot listen: the take is chosen by numbers (a strong, early, single event). To choose by ear, put the
# take number in picks.json ({"clap": 2}) and run again; Sfx/listen.html plays every take.
import aud, base64, glob, html, json, os, re, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(HERE, "Sfx")
DST = os.path.join(REPO, "Assets", "Resources", "Emotes", "Sfx")
PICKS = os.path.join(SRC, "picks.json")
PEAK = 0.9

# single hits: keep only the loudest event of the take
ONE = {"click", "drum", "stomp", "pop", "tick", "hop", "clap", "slap", "punch", "crack", "bonk", "boing", "bulge"}
# longest a clip may be, seconds (everything else: as long as the sound)
CAP = {"click": 0.25, "tick": 0.2, "clap": 0.3, "pop": 0.3, "drum": 0.4, "hop": 0.35, "slap": 0.3, "crack": 0.35,
       "punch": 0.4, "bonk": 0.4, "stomp": 0.5, "boing": 0.6, "bulge": 0.4, "aura": 1.2, "boom": 1.4,
       "kettle": 1.3, "confetti": 1.2, "dizzy": 1.2, "chime": 1.0}


def load(path):
    sound = aud.Sound(path)
    rate = int(sound.specs[0])
    data = np.asarray(sound.data(), dtype=np.float32)
    return data.mean(axis=1) if data.ndim == 2 else data, rate


def envelope(mono, rate):
    win = int(rate * 0.005)
    return win, np.array([np.abs(mono[i:i + win]).max() for i in range(0, len(mono), win)])


def events(env, peak):
    """Number of separate loud events (at least 60 ms of quiet between them)."""
    loud = env > peak * 0.25
    count, quiet = 0, 99
    for x in loud:
        if x:
            if quiet >= 12:
                count += 1
            quiet = 0
        else:
            quiet += 1
    return count


def cut(name, mono, rate):
    win, env = envelope(mono, rate)
    peak = max(float(env.max()), 1e-6)
    if name in ONE:
        top = int(np.argmax(env))
        gap = 12                                          # 60 ms of quiet separates two events
        a = top
        while a > 0 and env[max(0, a - gap):a].max() > peak * 0.08:
            a -= 1
        b = top
        while b < len(env) - 1 and env[b + 1:b + 1 + gap].max() > peak * 0.08:
            b += 1
        b = min(len(env), b + 24)                         # a little of the tail
    else:
        on = np.nonzero(env > peak * 0.08)[0]
        a = int(on[0])
        b = min(len(env), int(np.nonzero(env > peak * 0.025)[0][-1]) + 30)     # keep the ringing / debris tail
    start = max(0, a * win - int(rate * 0.003))
    end = min(len(mono), (b + 1) * win)
    if name in CAP:
        end = min(end, start + int(CAP[name] * rate))
    out = mono[start:end].copy()
    fade_in = min(len(out), int(rate * 0.002))
    fade_out = min(len(out), int(rate * (0.12 if name in CAP else 0.04)))
    out[:fade_in] *= np.linspace(0, 1, fade_in)
    out[-fade_out:] *= np.linspace(1, 0, fade_out)
    return out * (PEAK / max(1e-6, float(np.abs(out).max())))


def score(name, mono, rate):
    """Higher is better: loud enough (good signal), starts early, one event where one is wanted."""
    win, env = envelope(mono, rate)
    peak = float(env.max())
    first = np.argmax(env > peak * 0.15) * 0.005
    s = min(peak, 0.9) - first * 1.5
    if name in ONE:
        s -= 0.35 * max(events(env, peak) - 1, 0)
    else:
        sounding = np.nonzero(env > peak * 0.05)[0]
        s += (sounding[-1] - sounding[0]) * 0.005 / max(len(mono) / rate, 0.1)     # fills its time
    if peak < 0.15:
        s -= 5.0 - peak      # a near-silent take, raised, is mostly noise
    return s


def save(path, data, rate):
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(data, -1, 1) * 32767).astype("<i2").tobytes())


def listening_page(rows):
    """A self-contained page that plays every take (the trimmed version, as the game would)."""
    out = ["<!doctype html><meta charset='utf-8'><title>폰 감정표현 효과음 후보</title>",
           "<style>body{font-family:sans-serif;margin:16px;background:#1d2230;color:#eee}"
           "h2{margin:18px 0 6px}.t{display:inline-block;margin:0 14px 6px 0}.on{color:#ffd54a;font-weight:bold}"
           "audio{vertical-align:middle;height:28px}</style><h1>폰 감정표현 효과음 후보</h1>"
           "<p>노란 번호가 지금 게임에 들어간 것. 바꾸려면 “clap 2번”처럼 말해 주세요.</p>"]
    for name, pick, takes in rows:
        out.append("<h2>%s</h2>" % html.escape(name))
        for k, wav_bytes in takes:
            uri = "data:audio/wav;base64," + base64.b64encode(wav_bytes).decode()
            mark = "on" if k == pick else ""
            out.append("<span class='t'><span class='%s'>%d번</span> <audio controls src='%s'></audio></span>" % (mark, k, uri))
    with open(os.path.join(SRC, "listen.html"), "w", encoding="utf-8") as f:
        f.write("".join(out))


def main():
    picks = json.load(open(PICKS, encoding="utf-8")) if os.path.exists(PICKS) else {}
    names = {}
    for path in glob.glob(os.path.join(SRC, "*.mp3")):
        m = re.match(r"([a-z]+)_(\d+)\.mp3$", os.path.basename(path))
        if m:
            names.setdefault(m.group(1), []).append((int(m.group(2)), path))
    rows = []
    tmp = os.path.join(SRC, "_tmp.wav")
    for name in sorted(names):
        takes = sorted(names[name])
        loaded = [(k, load(p)) for k, p in takes]
        best = picks.get(name) or max(loaded, key=lambda t: score(name, *t[1]))[0]
        page = []
        for k, (mono, rate) in loaded:
            out = cut(name, mono, rate)
            save(tmp, out, rate)
            with open(tmp, "rb") as f:
                page.append((k, f.read()))
            if k == best:
                save(os.path.join(DST, name + ".wav"), out, rate)
                print("SFX %-9s take %d  %.2f s (raw %.2f s, peak %.2f)" %
                      (name, k, len(out) / rate, len(mono) / rate, float(np.abs(mono).max())))
        rows.append((name, best, page))
    if os.path.exists(tmp):
        os.remove(tmp)
    listening_page(rows)
    print("DONE", len(rows), "sounds")


main()
