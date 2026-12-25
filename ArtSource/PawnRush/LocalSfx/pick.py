# Sorts the pieces of the raw takes and writes the best few of each sound, finished, for listening. Runs anywhere (no graphics card).
#   python -I pick.py <this folder> <takes folder> <yamnet.tflite> <out folder> [--best 4]
# <takes folder> holds gen_moss.py's FLACs and match_clap.py's match.json. YAMNet (Google, Apache 2.0) is the MediaPipe file
# https://storage.googleapis.com/mediapipe-models/audio_classifier/yamnet/float32/1/yamnet.tflite ; it hears voices and music.
# Writes <out>/<sound>_<n>.wav (n = 1 the best by the numbers) and <out>/report.json. An AI cannot listen: this only shortens
# the list, a person picks.
import argparse, glob, json, multiprocessing, os, sys, wave, zipfile
import numpy as np, soundfile
from ai_edge_litert.interpreter import Interpreter
from scipy.signal import resample_poly

VOICE = {'Speech', 'Child speech, kid speaking', 'Conversation', 'Narration, monologue', 'Babbling', 'Shout', 'Yell', 'Screaming', 'Whispering', 'Laughter',
         'Singing', 'Choir', 'Humming', 'Groan', 'Grunt', 'Breathing', 'Gasp', 'Cough', 'Sigh', 'Pant', 'Wheeze', 'Snort'}
MUSIC = {'Music', 'Musical instrument', 'Synthesizer', 'Electronic music', 'Video game music', 'Drum machine', 'Guitar', 'Piano', 'Orchestra', 'Theremin'}
BEAST = {'Animal', 'Horse', 'Clip-clop', 'Neigh, whinny', 'Dog', 'Bark', 'Livestock, farm animals, working animals', 'Cat', 'Roaring cats (lions, tigers)', 'Roar'}
JOKE = {'Fart', 'Burping, eructation', 'Cartoon', 'Boing'}      # a creak can sound like one


class Listener:
    def __init__(self, model):
        self.names = zipfile.ZipFile(model).read('yamnet_label_list.txt').decode().split('\n')
        self.net = Interpreter(model)
        self.net.allocate_tensors()
        self.i, self.o = self.net.get_input_details()[0]['index'], self.net.get_output_details()[0]['index']

    def listen(self, x, sr):
        """How sure YAMNet is of each of its words, over the whole of x."""
        y = resample_poly(x, 1, sr // 16000).astype(np.float32)
        y = y / max(np.abs(y).max(), 1e-6) * .7
        n, found = 15600, []
        y = np.pad(y, (0, max(0, n - len(y))))
        for s in range(0, len(y) - n + 1, n // 2):
            self.net.set_tensor(self.i, y[s:s + n])
            self.net.invoke()
            found.append(self.net.get_tensor(self.o)[0].copy())
        return np.max(found, 0)

    def words(self, x, sr): return dict(zip(self.names, self.listen(x, sr).tolist()))

    def __call__(self, x, sr, birds=False):
        m = self.listen(x, sr)
        of = lambda names: round(float(max(m[k] for k, n in enumerate(self.names) if n in names)), 3)
        return dict(hears=[f'{self.names[k]} {m[k]:.2f}' for k in np.argsort(-m)[:5]], voice=of(VOICE), music=of(MUSIC),
                    beast=of(BEAST - {'Animal'} if birds else BEAST), joke=of(JOKE))     # YAMNet calls every bird an animal too


def write_wav(path, y, sr):
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((np.clip(y, -1, 1) * 32767).round().astype('<i2').tobytes())


def ready(o):
    """Once in every worker."""
    global options, listener, match, cut
    options = o
    sys.path.insert(0, o.here)
    import cut
    path = os.path.join(o.takes, 'match.json')
    match = json.load(open(path, encoding='utf-8')) if os.path.exists(path) else {}
    listener = Listener(o.yamnet)


def sort(sound):
    """All pieces of one sound's takes, the best few written: (name, what the report says) or nothing if it was not drawn."""
    o, rows = options, []
    for file in sorted(glob.glob(os.path.join(o.takes, sound['name'] + '_*.flac'))):
        x, sr = soundfile.read(file)
        x, scored = cut.ready(x, sr, sound), match.get(os.path.basename(file), [])
        for c in cut.candidates(x, sr, sound)[:10]:
            y = cut.piece(x, sr, sound, c)
            r = dict(take=os.path.basename(file)[:-5], start=round(c['start'], 4), cut=c['penalty'], **listener(y, sr, sound.get('birds', False)))
            r['numbers'] = {k: round(float(v), 2) for k, v in c.items() if k not in ('start', 'end', 'penalty')}      # with `dull`, from piece()
            r['peak_db'], r['loudest_db'] = round(float(cut.db(np.abs(y).max())), 1), round(cut.loudest(y, sr), 1)
            # how far the finished file stays under the list's loudness with the game's volume all the way up: a click that is only a spike
            r['short_db'] = 0.0 if sound['loop'] else round(max(0.0, float(cut.db(cut.volume(cut.filed(y, sr, sound), sr, sound)))), 1)
            m = min(scored, key=lambda m: abs(m['start'] - c['start']), default=None)      # cut.py may have changed since: then the nearest
            if m: r.update(own=m['own'], rank=m['rank'], reads_as=m['reads_as'], clap={k: m[k] for k in ('voice', 'music', 'animal')})
            rows.append((r, y, sr))
    if not rows: return None
    fits = [r['own'] for r, _, _ in rows if 'own' in r]
    for r, _, _ in rows:
        s = min(r['cut'], 25) + .8 * max(0, r['numbers']['dull'] - 10) + .5 * max(0, r['short_db'] - 3)
        s += 14 * max(0, r['voice'] - .15) + 10 * max(0, r['music'] - .35) + 10 * max(0, r['beast'] - .25) + 25 * max(0, r['joke'] - .2)
        if 'own' in r: s += 40 * (max(fits) - r['own']) + 25 * max(0, max(r['clap'].values()) - r['own'] + .05) + .15 * (r['rank'] - 1)
        r['score'] = round(s, 2)
    rows.sort(key=lambda t: t[0]['score'])
    # not the same take twice while others wait
    order, seen = [], {}
    for t in rows:
        k = t[0]['take']
        order.append((seen.get(k, 0), t[0]['score'], t))
        seen[k] = seen.get(k, 0) + 1
    first = sound.get('first')                              # "d3@0.2": this one was chosen by eye, from the spectrograms
    chosen = lambda r: first and r['take'].endswith('_' + first.split('@')[0]) and abs(r['start'] - float(first.split('@')[1])) < .11
    order.sort(key=lambda t: (not chosen(t[2][0]), min(t[0], 2) * 4 + t[1]))
    if first and not chosen(order[0][2][0]): print(f"{sound['name']}: {first} is not among the pieces", flush=True)
    best = [t for _, _, t in order[:o.best]]
    for n, (r, y, sr) in enumerate(best, 1):
        r['file'] = f"{sound['name']}_{n}.wav"
        write_wav(os.path.join(o.out, r['file']), y, sr)
    print(f"{sound['name']}: {len(rows)} pieces -> " + ' | '.join(f"{r['take'].split('_')[1]}@{r['start']:.2f} {r['score']:.1f} {r['hears'][0]}" for r, _, _ in best), flush=True)
    return sound['name'], dict(pieces=len(rows), best=[r for r, _, _ in best], rest=[r for r, _, _ in rows if 'file' not in r][:30])


def main():
    a = argparse.ArgumentParser()
    a.add_argument('here'); a.add_argument('takes'); a.add_argument('yamnet'); a.add_argument('out'); a.add_argument('--best', type=int, default=4)
    o = a.parse_args()
    with open(os.path.join(o.here, 'sounds.json'), encoding='utf-8') as f: sounds = json.load(f)['sounds']
    os.makedirs(o.out, exist_ok=True)
    with multiprocessing.Pool(initializer=ready, initargs=(o,)) as workers: report = dict(filter(None, workers.imap(sort, sounds)))
    with open(os.path.join(o.out, 'report.json'), 'w', encoding='utf-8') as f: json.dump(report, f, ensure_ascii=False, indent=1)


if __name__ == '__main__': main()
