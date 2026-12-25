# Draws temporary sound takes with MOSS-SoundEffect v2.0 (Apache 2.0) on a local graphics card. See README.md.
#   python gen_moss.py <model folder> <sounds.json> <out folder> [--set samples] [--only RrCraneUp,RwIronHiss]
#                      [--takes 4] [--steps 100] [--minutes 15] [--yield-to ChessFight.exe,Unity.exe] [--canvas 30]
# One FLAC per take: <out>/<sound>_<prompt letter><take>.flac (48 kHz, mono), one line per take in <out>/takes.jsonl.
# A prompt whose takes are all there is skipped, so the script can be stopped and started again at any point. It stops
# by itself between two prompts when <out>/STOP exists, when --minutes are used up, or when a --yield-to program runs.
import argparse, json, os, subprocess, sys, time, zlib

os.environ.setdefault('TORCHDYNAMO_DISABLE', '1')       # the pipeline's torch.compile needs Triton, which Windows lacks
os.environ.setdefault('HF_HUB_OFFLINE', '1')
os.environ.setdefault('TRANSFORMERS_OFFLINE', '1')

NEGATIVE = 'human voice, speech, breathing, singing, music, melody, animal sounds, background noise, heavy reverb, distortion'


def running(names):
    """The first of the given programs that somebody is using (one started with -batchmode, a test without a screen, does not count)."""
    if not names or os.name != 'nt': return None
    query = "Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -notmatch '-batchmode' } | ForEach-Object { $_.Name }"
    listing = subprocess.run(['powershell', '-NoProfile', '-NonInteractive', '-Command', query], capture_output=True, text=True,
                             errors='replace', creationflags=0x08000000).stdout.lower().split('\n')      # 0x08000000: no window
    alive = {line.strip() for line in listing}
    return next((n for n in names if n.lower() in alive), None)


def jobs_of(sounds, names):
    """(sound, prompt letter, prompt) in the order they should be drawn: every sound's first prompt, then the second ones."""
    by_name = {s['name']: s for s in sounds}
    unknown = [n for n in names if n not in by_name]
    if unknown: sys.exit('no such sound: ' + ', '.join(unknown))
    picked = [by_name[n] for n in names] if names else sounds
    depth = max((len(s['prompts']) for s in picked), default=0)
    return [(s, 'abcdefgh'[i], s['prompts'][i]) for i in range(depth) for s in picked if i < len(s['prompts'])]


def main():
    a = argparse.ArgumentParser()
    a.add_argument('model'); a.add_argument('sounds'); a.add_argument('out')
    a.add_argument('--set', default=''); a.add_argument('--only', default='')
    a.add_argument('--takes', type=int, default=4); a.add_argument('--steps', type=int, default=100)
    a.add_argument('--cfg', type=float, default=4.0); a.add_argument('--shift', type=float, default=5.0)
    a.add_argument('--canvas', type=int, default=0); a.add_argument('--minutes', type=float, default=0)
    a.add_argument('--yield-to', default='ChessFight.exe'); a.add_argument('--no-negative', action='store_true')
    a.add_argument('--tag', default='')
    o = a.parse_args()

    with open(o.sounds, encoding='utf-8') as f: table = json.load(f)
    names = table['sets'][o.set] if o.set else [n for n in o.only.split(',') if n]
    os.makedirs(o.out, exist_ok=True)
    name_of = lambda s, letter, k: os.path.join(o.out, f"{s['name']}_{letter}{o.tag}{k + 1}.flac")
    todo = [j for j in jobs_of(table['sounds'], names) if not all(os.path.exists(name_of(j[0], j[1], k)) for k in range(o.takes))]
    print(f'{len(todo)} prompts to draw, {o.takes} takes each', flush=True)
    if not todo: return

    def why_stop():
        if os.path.exists(os.path.join(o.out, 'STOP')): return 'STOP file'
        other = running([n for n in o.yield_to.split(',') if n])
        return f'{other} is running' if other else None

    reason = why_stop()
    if reason: sys.exit('not started: ' + reason)

    import numpy as np, soundfile, torch
    from moss_soundeffect_v2 import MossSoundEffectPipeline
    began = time.time()
    pipe = MossSoundEffectPipeline.from_pretrained(o.model, torch_dtype=torch.bfloat16, device='cuda')
    rate, vae, whole = pipe.sample_rate, pipe.vae, pipe.vae.decode
    print(f'model ready in {time.time() - began:.0f} s, hop {vae.hop_length}, {torch.cuda.memory_allocated() / 2 ** 30:.1f} GB held', flush=True)

    began, times = time.time(), []
    for s, letter, p in todo:
        reason = why_stop()
        if not reason and o.minutes and time.time() - began + (max(times[-3:]) if times else 0) > o.minutes * 60: reason = 'time is up'
        if reason:
            print('stopped: ' + reason, flush=True)
            break
        # The model always draws the whole canvas; only the wanted seconds are turned into sound, one take at a time,
        # because decoding 30 s of four takes at once would need several GB more.
        keep = int((p['seconds'] + .5) * rate / vae.hop_length) + 1
        vae.decode = lambda z: torch.cat([whole(z[i:i + 1, :, :keep]) for i in range(z.shape[0])])
        seed = zlib.crc32(f"{s['name']}/{letter}{o.tag}".encode()) % 2 ** 31
        t = time.time()
        audio = pipe(prompt=[p['text']] * o.takes, seconds=p['seconds'], num_inference_steps=o.steps, cfg_scale=o.cfg,
                     sigma_shift=o.shift, seed=seed, negative_prompt='' if o.no_negative else NEGATIVE,
                     max_inference_seconds=o.canvas or None, progress_bar_cmd=lambda steps: steps)
        audio = audio[:, 0].float().cpu().numpy()
        times.append(time.time() - t)
        for k, x in enumerate(audio):
            top = float(np.abs(x).max())
            path = name_of(s, letter, k)
            soundfile.write(path, x if top <= 1 else x / top, rate, format='FLAC', subtype='PCM_24')
            with open(os.path.join(o.out, 'takes.jsonl'), 'a', encoding='utf-8') as f:
                f.write(json.dumps(dict(file=os.path.basename(path), sound=s['name'], prompt=letter, take=k + 1, text=p['text'],
                                        seconds=p['seconds'], seed=seed, steps=o.steps, cfg=o.cfg, canvas=o.canvas or 30, batch=o.takes,
                                        negative=not o.no_negative, peak=round(top, 4),
                                        rms=round(float(np.sqrt((x * x).mean())), 5)), ensure_ascii=False) + '\n')
        print(f"{s['name']}_{letter}{o.tag}: {times[-1]:.0f} s, peaks {' '.join(f'{np.abs(x).max():.2f}' for x in audio)}, "
              f"{torch.cuda.max_memory_allocated() / 2 ** 30:.1f} GB at most", flush=True)
    print(f'drew {len(times)} of {len(todo)} prompts in {(time.time() - began) / 60:.1f} min', flush=True)


if __name__ == '__main__': main()
