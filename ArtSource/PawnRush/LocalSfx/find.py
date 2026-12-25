# Finds where in the raw takes a kind of sound is clearest, by YAMNet's own words for sounds: the parts for mix.py. Runs anywhere.
#   python -I find.py <this folder> <takes folder> <yamnet.tflite> "Creak;Squeak" [--in RwTrunkCreak,RrKnightTurn] [--long 0.7] [--step 0.1]
# Prints the best places of all takes (or of the sounds named): how sure it is, the take, the second it begins at, and its first
# three words for that place. The words are in yamnet_label_list.txt inside the .tflite file (it is a zip).
import argparse, glob, multiprocessing, os, sys
import numpy as np, soundfile


def ready(o):
    """Once in every worker."""
    global options, listener, words, cut
    options = o
    sys.path.insert(0, o.here)
    import cut
    from pick import Listener
    listener, words = Listener(o.yamnet), o.words.split(';')


def search(file):
    x, sr = soundfile.read(file)
    x = cut.highpass(cut.clean(x, sr), sr)
    top, n, found = cut.curve(x, sr, .1).max(), int(options.long * sr), []
    for i in range(0, max(1, len(x) - n + 1), int(options.step * sr)):
        y = x[i:i + n]
        if cut.loudest(y, sr) < top - 25: continue
        sure = listener.words(y, sr)
        found.append((max(sure[w] for w in words), os.path.basename(file)[:-5], round(i / sr, 2), ', '.join(f'{w} {sure[w]:.2f}' for w in sorted(sure, key=sure.get)[:-4:-1])))
    best = []
    for f in sorted(found, reverse=True):
        if all(abs(f[2] - b[2]) > .7 * options.long for b in best): best.append(f)
    return best[:4]


def main():
    a = argparse.ArgumentParser()
    a.add_argument('here'); a.add_argument('takes'); a.add_argument('yamnet'); a.add_argument('words')
    a.add_argument('--in', dest='names', default=''); a.add_argument('--long', type=float, default=.7); a.add_argument('--step', type=float, default=.1)
    o = a.parse_args()
    files = sorted(f for n in o.names.split(',') for f in glob.glob(os.path.join(o.takes, (n + '_' if n else '') + '*.flac')))
    with multiprocessing.Pool(initializer=ready, initargs=(o,)) as workers: found = [f for best in workers.imap_unordered(search, files) for f in best]
    for sure, take, start, heard in sorted(found, reverse=True)[:16]: print(f'{sure:.2f} {take} @{start} | {heard}')


if __name__ == '__main__': main()
