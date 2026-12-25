# Scores every piece of every raw take by how well it fits its description, with LAION's CLAP (larger_clap_general,
# Apache 2.0), on the PC where the takes were drawn. See README.md.
#   python match_clap.py <clap model folder> <sounds.json> <takes folder> [--only a,b] [--cpu]
# Writes <takes folder>/match.json: {file: [{start, end, own, rank, voice, music, animal, reads_as}]}, the pieces as cut.py finds
# them. own is the similarity to the sound's own texts, rank its place among all sounds' texts (1 = it reads as itself first).
# With --only the other sounds keep the scores they have.
import argparse, glob, json, os

os.environ.setdefault('HF_HUB_OFFLINE', '1')
os.environ.setdefault('TRANSFORMERS_OFFLINE', '1')
import numpy as np, soundfile, torch
from transformers import ClapModel, ClapProcessor
import cut

UNWANTED = {'voice': ['a person speaking', 'a human voice, breathing or grunting', 'people talking in a crowd'],
            'music': ['music playing', 'a synthesizer melody', 'a video game jingle'],
            'animal': ['a horse neighing', 'horse hooves on the ground', 'a dog barking']}
CUES = (', one at a time with pauses in between', ', again and again with a long pause after each strike', ' with pauses in between', ', one at a time',
        ', close-up', ', dry and close', ', dry', ', open air')


def short(text):
    """A prompt without the words that only steer the drawing."""
    for c in CUES: text = text.replace(c, '')
    return text


def main():
    a = argparse.ArgumentParser()
    a.add_argument('model'); a.add_argument('sounds'); a.add_argument('takes'); a.add_argument('--only', default=''); a.add_argument('--cpu', action='store_true')
    o = a.parse_args()
    device = 'cpu' if o.cpu or not torch.cuda.is_available() else 'cuda'
    model = ClapModel.from_pretrained(o.model).to(device).eval()
    reader = ClapProcessor.from_pretrained(o.model)
    with open(o.sounds, encoding='utf-8') as f: sounds = {s['name']: s for s in json.load(f)['sounds']}

    def of_texts(texts):
        with torch.no_grad(): v = model.get_text_features(**reader(text=texts, return_tensors='pt', padding=True).to(device))
        return torch.nn.functional.normalize(v, dim=-1).float().cpu().numpy()

    def of_sounds(clips):
        found = []
        for i in range(0, len(clips), 16):
            batch = reader(audio=[c[:480000].astype(np.float32) for c in clips[i:i + 16]], sampling_rate=48000, return_tensors='pt').to(device)
            with torch.no_grad(): found.append(torch.nn.functional.normalize(model.get_audio_features(**batch), dim=-1).float().cpu().numpy())
        return np.concatenate(found)

    names = list(sounds)
    own = {n: of_texts([short(p['text']) for p in sounds[n]['prompts']]) for n in names}
    bad = {k: of_texts(v) for k, v in UNWANTED.items()}
    only, written = [n for n in o.only.split(',') if n], os.path.join(o.takes, 'match.json')
    result = json.load(open(written, encoding='utf-8')) if only and os.path.exists(written) else {}
    for path in sorted(glob.glob(os.path.join(o.takes, '*.flac'))):
        file = os.path.basename(path)
        if only and file.split('_')[0] not in only: continue
        sound = sounds[file.split('_')[0]]
        x, rate = soundfile.read(path)
        x = cut.clean(x, rate)
        pieces = cut.candidates(x, rate, sound)[:10]
        if not pieces:
            result[file] = []
            continue
        clips = [cut.piece(x, rate, sound, c, level=False) for c in pieces]
        heard = of_sounds([c / max(np.abs(c).max(), 1e-6) * .7 for c in clips])
        rows = []
        for c, h in zip(pieces, heard):
            fit = {n: float((own[n] @ h).max()) for n in names}
            order = sorted(names, key=lambda n: -fit[n])
            rows.append(dict(start=c['start'], end=c['end'], own=round(fit[sound['name']], 4), rank=order.index(sound['name']) + 1, reads_as=order[:3],
                             **{k: round(float((v @ h).max()), 4) for k, v in bad.items()}))
        result[file] = rows
        best = max(rows, key=lambda r: r['own'])
        print(f"{file}: {len(rows)} pieces, best {best['own']:.2f} (place {best['rank']} of {len(names)})", flush=True)
    with open(written, 'w', encoding='utf-8') as f: json.dump(result, f, ensure_ascii=False, indent=0)
    print('wrote match.json,', sum(map(len, result.values())), 'pieces')


if __name__ == '__main__': main()
