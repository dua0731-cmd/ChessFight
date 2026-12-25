# Draws temporary sound takes with MOSS-SoundEffect v2.0 (Apache 2.0) on a local graphics card. See README.md.
#   python gen_moss.py <model folder> <sounds.json> <out folder> [--set samples | --only RrCraneUp,RwIronHiss] [--letters a]
#                      [--takes 4] [--solver 2m] [--steps 30] [--canvas 30] [--minutes 10] [--yield-to ChessFight.exe] [--wait]
# One FLAC per take: <out>/<sound>_<prompt letter><take>.flac (48 kHz, mono), one line per take in <out>/takes.jsonl, and what
# happened in <out>/log.txt. A take that is there is skipped, so the script can be stopped and started again at any point.
# It holds about 5 GB of the card and gives it back within a step (a second or two) when <out>/STOP appears, when --minutes
# (from the start of the program) are used up or when somebody starts a --yield-to program (Unity.exe! with the mark also when
# it works without a screen). With --wait it goes on by itself once that program is closed. Exit codes: 0 everything is drawn,
# and the ones below.
import argparse, gc, json, math, os, subprocess, sys, threading, time, zlib

START = time.time()
os.environ.setdefault('TORCHDYNAMO_DISABLE', '1')       # the pipeline's torch.compile needs Triton, which Windows lacks
os.environ.setdefault('HF_HUB_OFFLINE', '1')
os.environ.setdefault('TRANSFORMERS_OFFLINE', '1')

GAVE_WAY, STOPPED, TIME_UP, STUCK, NO_ROOM = 3, 4, 5, 6, 7
WHOLE = 30                  # s the model was trained to draw at once
STEPS = {'2m': 30, 'euler': 100}
NEGATIVE = 'human voice, speech, breathing, singing, music, melody, animal sounds, background noise, heavy reverb, distortion'
GB = 2 ** 30
QUIET = dict(capture_output=True, text=True, errors='replace', **({'creationflags': 0x08000000} if os.name == 'nt' else {}))     # no window


class Stop(Exception): pass


def running(names):
    """The first of the given programs that somebody is using. One started with -batchmode, a test without a screen, does not count,
    unless its name is given with a ! at the end: then only one started with -nographics, which leaves the card alone, does not."""
    if os.name != 'nt': return None
    listed = subprocess.run(['tasklist', '/NH', '/FO', 'CSV'], **QUIET).stdout.lower()
    for name in names:
        name, harmless = name.rstrip('!'), '-nographics' if name.endswith('!') else '-batchmode'
        if f'"{name.lower()}"' not in listed: continue
        query = f"Get-CimInstance Win32_Process -Filter \"Name='{name}'\" | ForEach-Object {{ 'cmd ' + $_.CommandLine }}"
        lines = subprocess.run(['powershell', '-NoProfile', '-NonInteractive', '-Command', query], **QUIET).stdout.splitlines()
        if any(line.startswith('cmd ') and harmless not in line.lower() for line in lines): return name
    return None


def room(torch):
    """Free GB on the card as the driver counts them; Windows itself promises every program more than there is."""
    try: return float(subprocess.run(['nvidia-smi', '--query-gpu=memory.free', '--format=csv,noheader,nounits'], **QUIET).stdout.split()[0]) / 1024
    except (OSError, IndexError, ValueError): return torch.cuda.mem_get_info()[0] / GB


class Watch(threading.Thread):
    """Knows when to stop. It looks every few seconds on its own, so that the drawing loop can ask after every step for nothing.
    If that loop hangs (a card whose memory is full can take hours for one step), it ends the whole program, which frees the card."""

    def __init__(self, out, minutes, programs, say):
        super().__init__(daemon=True)
        self.out, self.minutes, self.programs, self.say = out, minutes, programs, say
        self.why, self.beat, self.patience = None, time.time(), 300

    def look(self):
        if os.path.exists(os.path.join(self.out, 'STOP')): return STOPPED, 'there is a STOP file'
        if self.minutes and time.time() - START > self.minutes * 60: return TIME_UP, 'the time is up'
        name = running(self.programs)
        return (GAVE_WAY, f'{name} is running') if name else None

    def run(self):
        while True:
            time.sleep(3)
            self.why = self.why or self.look()
            still = time.time() - self.beat
            if still > (20 if self.why else self.patience):
                self.say(f"ended by force after {still:.0f} s without a step: {self.why[1] if self.why else 'something hangs'}")
                os._exit(self.why[0] if self.why else STUCK)

    def alive(self):
        """Called by the drawing loop at every step: still moving, and is there a reason to stop?"""
        self.beat = time.time()
        if self.why: raise Stop


def keep_going(o):
    """--wait: runs this script as often as it takes, each time when nobody is playing. The waiting part holds none of the card."""
    rest = [x for x in sys.argv[1:] if x != '--wait']
    while True:
        while running(o.yield_to):
            if os.path.exists(os.path.join(o.out, 'STOP')): return STOPPED
            time.sleep(20)
        code = subprocess.call([sys.executable, os.path.abspath(__file__), *rest])
        if code != GAVE_WAY: return code
        time.sleep(60)      # a closed game is often opened again at once


def jobs_of(sounds, names, letters):
    """(sound, prompt letter, prompt) in the order they should be drawn: every sound's first prompt, then the second ones."""
    by_name = {s['name']: s for s in sounds}
    unknown = [n for n in names if n not in by_name]
    if unknown: sys.exit('no such sound: ' + ', '.join(unknown))
    picked = [by_name[n] for n in names] if names else sounds
    depth = max((len(s['prompts']) for s in picked), default=0)
    return [(s, 'abcdefgh'[i], s['prompts'][i]) for i in range(depth) for s in picked
            if i < len(s['prompts']) and (not letters or 'abcdefgh'[i] in letters)]


def seed_of(sound, letter, tag, k): return zlib.crc32(f"{sound['name']}/{letter}{tag}/{k + 1}".encode()) % 2 ** 31


def teller(out):
    """say(text): one line with the time, on the screen and in <out>/log.txt."""
    log = open(os.path.join(out, 'log.txt'), 'a', encoding='utf-8')
    if sys.stdout is None: sys.stdout = sys.stderr = log        # pythonw has no console

    def say(text):
        for f in {sys.stdout, log}: print(time.strftime('%H:%M:%S ') + text, file=f, flush=True)

    return say


def ready(out, minutes, programs, cap, say):
    """Starts the watch and looks at the card. Ends the program if this is not the moment to use it."""
    watch = Watch(out, minutes, programs, say)
    watch.why = watch.look()
    if watch.why:
        say('not started: ' + watch.why[1])
        sys.exit(watch.why[0])
    watch.start()
    import torch
    free, total = room(torch), torch.cuda.mem_get_info()[1] / GB
    say(f'{torch.cuda.get_device_name()}: {free:.1f} of {total:.1f} GB free')
    if free < 7:
        say('not started: less than 7 GB of the card are free')
        sys.exit(NO_ROOM)
    torch.cuda.set_per_process_memory_fraction(min(1.0, cap / total))      # an error instead of slow borrowed memory
    return watch, torch


def every_text(table): return ['', NEGATIVE] + [text_of(p) for s in table['sounds'] for p in s['prompts']]


def text_of(prompt):
    """What the model reads: the pipeline's own way of telling it the wanted length."""
    return f"{prompt['text'].strip()} duration: {round(float(prompt['seconds']), 1):.1f}s"


def short_path(plain, torch):
    """The `2m` solver: DPM-Solver++ (2M) in place of the pipeline's plain steps, and three finer steps at the very end, where its
    own grid jumps from a tenth of noise to none. On problems with a known answer 30 such steps come as close as 100 plain ones."""
    class ShortPath(type(plain)):
        tail = .55, .28, .12

        def set_timesteps(self, n, *a, **k):
            super().set_timesteps(n - len(self.tail), *a, **k)
            self.sigmas = torch.cat([self.sigmas, self.sigmas[-1] * torch.tensor(self.tail)])
            self.timesteps, self.last = self.sigmas * self.num_train_timesteps, None

        def step(self, v, timestep, x, **_):
            i = int(torch.argmin((self.timesteps - timestep.cpu()).abs()))
            now, then = float(self.sigmas[i]), float(self.sigmas[i + 1]) if i + 1 < len(self.sigmas) else 0.0
            clean = x - now * v             # the finished sound as the model sees it from here
            if not then: return clean
            depth = lambda s: math.log((1 - s) / s) if s < 1 else -math.inf
            k = depth(then) - depth(now)
            trend = k / self.last[0] / 2 if self.last else 0        # nothing after the first step: it comes from infinitely far
            way = clean + trend * (clean - self.last[1]) if trend else clean
            self.last = k, clean
            return then / now * x + (1 - then / now) * way

    return ShortPath(shift=plain.shift, sigma_min=plain.sigma_min, extra_one_step=plain.extra_one_step)


class Painter:
    """The model on the card, ready to draw, in about 3 GB instead of the 13 GB that the pipeline takes by itself."""

    def __init__(self, model, prompts, texts, alive, torch):
        """`prompts` is the file that keeps the texts the way the text encoder sees them, `alive` is called at every step."""
        self.torch, self.alive = torch, alive
        self.known = self.encoded(model, prompts, texts)
        from moss_soundeffect_v2 import MossSoundEffectPipeline
        from moss_soundeffect_v2.diffsynth.pipelines import wan_audio

        class NoEncoder(torch.nn.Module):
            dim = 0
            def __init__(self, *_, **__): super().__init__()

        wan_audio.Qwen3TextEncoder = NoEncoder
        self.pipe = pipe = MossSoundEffectPipeline.from_pretrained(model, torch_dtype=torch.bfloat16, device='cuda')
        # The file holds these weights in float32, but the pipeline computes with them in bfloat16 (autocast), and autocast would
        # keep its converted copy beside them. Converted once for all, the sound is the same to the last bit.
        pipe.transformer.requires_grad_(False)
        for m in pipe.transformer.blocks.modules():
            if isinstance(m, torch.nn.Linear): m.to(torch.bfloat16)
        torch.cuda.empty_cache()
        self.rate, self.hop, self.decode = pipe.sample_rate, int(pipe.vae.hop_length), pipe.vae.decode
        self.solvers = {'euler': pipe.scheduler, '2m': short_path(pipe.scheduler, torch)}
        pipe.prompter.encode_prompt, pipe.engine.generate_noise, pipe.vae.decode = self.prompt, self.noise, self.sound

    def encoded(self, model, path, texts):
        """The text encoder (4 GB) is needed once for all texts, and has left the card before the model that draws comes on."""
        torch = self.torch
        known = torch.load(path) if os.path.exists(path) else {}
        missing = [t for t in texts if t not in known]
        if missing:
            from moss_soundeffect_v2.diffsynth.models.qwen3_text_encoder import Qwen3TextEncoder
            from moss_soundeffect_v2.diffsynth.prompters import WanPrompter
            reader = WanPrompter(tokenizer_path=os.path.join(model, 'tokenizer'))
            reader.fetch_models(Qwen3TextEncoder(os.path.join(model, 'text_encoder'), torch_dtype=torch.bfloat16).to('cuda'))
            with torch.no_grad(), torch.autocast('cuda', dtype=torch.bfloat16):
                for t in missing:
                    self.alive()
                    v = reader.encode_prompt(t, device='cuda')[0]
                    known[t] = v[:int((v != 0).any(-1).sum())].cpu().clone()        # the rest, up to text_len, is zeros
            known['text_len'] = reader.text_len
            torch.save(known, path)
            del reader
            gc.collect()
            torch.cuda.empty_cache()
        return known

    def prompt(self, prompt, positive=True, device='cuda'):
        pad = self.torch.nn.functional.pad
        rows = [self.known[t] for t in ([prompt] if isinstance(prompt, str) else prompt)]
        return self.torch.stack([pad(v, (0, 0, 0, self.known['text_len'] - len(v))) for v in rows]).to(device)

    def noise(self, shape, **_):
        """Each take has a seed of its own and begins alike on every canvas, so that one take can be drawn again alone, or finer."""
        torch, size = self.torch, (shape[1], max(shape[2], WHOLE * self.rate // self.hop))
        rows = [torch.randn(size, generator=torch.Generator().manual_seed(seed))[:, :shape[2]] for seed in self.seeds]
        return torch.stack(rows).to('cuda', torch.bfloat16)

    def sound(self, z):
        """Only the wanted seconds are turned into sound, one take at a time: 30 s of four takes at once would need 8 GB more."""
        keep = int((self.seconds + .5) * self.rate / self.hop) + 1
        return self.torch.cat([self.decode(z[i:i + 1, :, :keep]) for i in range(len(z))])

    def steps(self, timesteps):
        for t in timesteps:
            self.torch.cuda.synchronize()
            self.alive()
            yield t

    def draw(self, text, seconds, seeds, steps, solver, canvas=WHOLE, cfg=4.0, shift=5.0, negative=''):
        """One take of `text` per seed, as an array [take, sample]."""
        self.seeds, self.seconds, self.pipe.engine.scheduler = seeds, seconds, self.solvers[solver]
        return self.pipe(prompt=[text] * len(seeds), append_duration_suffix=False, negative_prompt=negative, seconds=seconds, num_inference_steps=steps,
                         cfg_scale=cfg, sigma_shift=shift, max_inference_seconds=canvas, progress_bar_cmd=self.steps)[:, 0].float().cpu().numpy()


def main():
    a = argparse.ArgumentParser()
    a.add_argument('model'); a.add_argument('sounds'); a.add_argument('out')
    a.add_argument('--set', default=''); a.add_argument('--only', default=''); a.add_argument('--letters', default='')
    a.add_argument('--takes', type=int, default=4); a.add_argument('--batch', type=int, default=4)
    a.add_argument('--solver', choices=list(STEPS), default='2m'); a.add_argument('--steps', type=int, default=0)
    a.add_argument('--cfg', type=float, default=4.0); a.add_argument('--shift', type=float, default=5.0)
    a.add_argument('--canvas', type=int, default=WHOLE); a.add_argument('--negative', action='store_true')
    a.add_argument('--minutes', type=float, default=0); a.add_argument('--cap', type=float, default=9)
    a.add_argument('--yield-to', type=lambda t: [n for n in t.split(',') if n], default=['ChessFight.exe'])
    a.add_argument('--tag', default=''); a.add_argument('--wait', action='store_true')
    o = a.parse_args()
    o.steps = o.steps or STEPS[o.solver]
    os.makedirs(o.out, exist_ok=True)
    if o.wait: sys.exit(keep_going(o))
    say = teller(o.out)

    with open(o.sounds, encoding='utf-8') as f: table = json.load(f)
    path_of = lambda s, letter, k: os.path.join(o.out, f"{s['name']}_{letter}{o.tag}{k + 1}.flac")
    todo = []
    for s, letter, p in jobs_of(table['sounds'], table['sets'][o.set] if o.set else [n for n in o.only.split(',') if n], o.letters):
        missing = [k for k in range(o.takes) if not os.path.exists(path_of(s, letter, k))]
        if missing: todo.append((s, letter, p, missing))
    say(f'to draw: takes {sum(len(j[3]) for j in todo)}, prompts {len(todo)}')
    if not todo: return

    drawn, spent, late, began = 0, [], 0, None
    watch, torch = ready(o.out, o.minutes, o.yield_to, o.cap, say)
    import numpy as np, soundfile
    try:
        painter = Painter(o.model, os.path.join(o.out, 'prompts.pt'), every_text(table), watch.alive, torch)
        say(f'ready after {time.time() - START:.0f} s, {torch.cuda.memory_allocated() / GB:.1f} GB held')
        watch.patience, began, batch = 90, time.time(), max(1, o.batch)
        for s, letter, p, missing in todo:
            canvas = min(WHOLE, max(o.canvas, math.ceil(p['seconds'] + .5)))
            work = o.steps * canvas         # what a take costs, in units that the takes before it have measured
            pace = sum(t for t, _ in spent[-4:]) / sum(w for _, w in spent[-4:]) if spent else 0
            if o.minutes and time.time() - START + pace * work * len(missing) + 3 > o.minutes * 60:
                late += 1
                continue
            while missing:
                some, t = missing[:batch], time.time()
                seeds = [seed_of(s, letter, o.tag, k) for k in some]
                try: audio = painter.draw(text_of(p), p['seconds'], seeds, o.steps, o.solver, canvas, o.cfg, o.shift, NEGATIVE if o.negative else '')
                except torch.cuda.OutOfMemoryError:
                    if batch == 1: raise
                    batch //= 2
                    torch.cuda.empty_cache()
                    say(f'{len(some)} takes at once do not fit, trying {batch}')
                    continue
                spent.append((time.time() - t, work * len(some)))
                for k, x, seed in zip(some, audio, seeds):
                    top, path = float(np.abs(x).max()), path_of(s, letter, k)
                    soundfile.write(path, x if top <= 1 else x / top, painter.rate, format='FLAC', subtype='PCM_24')
                    with open(os.path.join(o.out, 'takes.jsonl'), 'a', encoding='utf-8') as f:
                        f.write(json.dumps(dict(file=os.path.basename(path), sound=s['name'], prompt=letter, take=k + 1, text=p['text'], seconds=p['seconds'],
                                                seed=seed, steps=o.steps, solver=o.solver, cfg=o.cfg, shift=o.shift, canvas=canvas, negative=o.negative,
                                                peak=round(top, 4), rms=round(float(np.sqrt((x * x).mean())), 5)), ensure_ascii=False) + '\n')
                drawn, missing = drawn + len(some), missing[len(some):]
                say(f"{s['name']}_{letter}{o.tag}: {len(some)} takes in {spent[-1][0]:.0f} s ({spent[-1][0] / o.steps:.2f} s a step, canvas {canvas} s), "
                    f"peaks {' '.join(f'{np.abs(x).max():.2f}' for x in audio)}, {torch.cuda.max_memory_reserved() / GB:.1f} GB at most")
    except Stop: pass
    code, text = watch.why or ((TIME_UP, f'no time for {late} prompts') if late else (0, 'everything is drawn'))
    say(f'{text}; takes drawn: {drawn}' + (f' in {(time.time() - began) / 60:.1f} min' if began else ''))
    sys.exit(code)


if __name__ == '__main__': main()
