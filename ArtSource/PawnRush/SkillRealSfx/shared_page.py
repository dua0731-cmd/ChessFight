# Several shared sounds on one page, each part on its own film with what else is heard there; a number is one draft (skill_page.py is for one skill).
#   shared_page.py <this folder> <the folder of the films> <out.html> <a file of drafts/>
# <file>_drafts.json keeps every number's layers, to bake the picked one (bake_game.py).
import sys, os, io, json, base64, wave, numpy as np, miniaudio
from PIL import Image
S, FILMS, OUT_HTML, SKILL = sys.argv[1:5]
src = open(S + '/bake.py', encoding='utf-8').read().split('\nMETA =')[0]; sys.argv = ['x', S, '.']; exec(src); exec(open(S + '/game_cut.py', encoding='utf-8').read())
def L(k, n, low=170, longest=.7, pitch=1, gain=0, wait=0): return (k, n, low, longest, pitch, gain, wait)
exec(open(f'{S}/drafts/{SKILL}.py', encoding='utf-8').read())
def prepared(y):    # as PawnRushSkillSfx.Prepare evens a clip: the loudest .3 s at -21 dB, at most x8, peaks under .98
    w = min(len(y), int(SR * .3)); c = np.cumsum(np.concatenate([[0.0], y * y])); r = np.sqrt((c[w:] - c[:-w]).max() / w); return y * min(8, 10 ** (-21 / 20) / r, .98 / np.abs(y).max())
def clip_of(name, semis=0):    # 'old:X' = PawnRushSkillSfx's clip, 'real:X' = the real set's
    kind, n = name.split(':'); base = 'Assets/Resources/' + ('PawnRushSkillSfx/' if kind == 'old' else 'PawnRushSkillRealSfx/') + n; p = next(base + e for e in ('.wav', '.mp3') if os.path.exists(base + e))
    y = np.array(miniaudio.decode_file(p, nchannels=1, sample_rate=SR).samples, float) / 32768
    if kind == 'old':
        on = np.where(np.abs(y) > np.abs(y).max() / 16)[0][0]; y = prepared(y[max(0, on - SR // 200):])
    k = 2 ** (semis / 12); return np.interp(np.arange(0, len(y) - 1, k), np.arange(len(y)), y)
def put(y, q, at, T0): a = int((at - T0) * SR); q = q[:len(y) - a]; y[a:a + len(q)] += q
def low(y): P = np.abs(np.fft.rfft(y)) ** 2; f = np.fft.rfftfreq(len(y), 1 / SR); return 100 * P[f < 200].sum() / P.sum()
def b64(y):
    b = io.BytesIO(); w = wave.open(b, 'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes()); w.close(); return base64.b64encode(b.getvalue()).decode()
snd, keep, films, beds, body = {}, {}, {}, [], ''   # (a draft is kept without what else is heard there; the page plays the two together)
for pi, (key, title, note, film, T0, T1, bed, kinds, now) in enumerate(PARTS):
    under = np.zeros(int((T1 - T0) * SR))
    for n, at, lvl in bed: put(under, clip_of(n) * lvl, at, T0)
    beds.append(b64(under)); films[pi] = []
    for i in range(round(T0 * 30), round(T1 * 30)):
        b = io.BytesIO(); Image.open(f'{FILMS}/{film}/f_{i:04d}.jpg').save(b, 'JPEG', quality=72); films[pi].append(base64.b64encode(b.getvalue()).decode())
    def button(k, text, own): y = under + own; on = np.where(np.abs(own) > 1e-4)[0]; snd[k] = [round(on[0] / SR, 4), b64(own[on[0]:on[-1] + 1])]; print(k, f'peak {np.abs(y).max():.2f} own loud {loudest(own):.1f} own low<200 {low(own):.0f}%'); return f'<button data-p="{pi}" data-k="{k}">{text}</button>'
    rows = ''
    for letter, name, say, drafts in kinds:
        bs = ''
        for i, d in enumerate(drafts, 1):
            own = np.zeros(len(under))
            for slot, at, lvl, ls, evened in d: q = layers(ls); put(own, (prepared(q) if evened else q) * lvl, at, T0)
            keep[f'{key} {letter}{i}'] = d; bs += button(f'{key} {letter}{i}', i, own)
        rows += f'<div class="r"><div><b>{letter}. {name}</b><p>{say}</p></div><div>{bs}</div></div>'
    own = np.zeros(len(under))
    for n, at, lvl, semis in now: put(own, clip_of(n, semis) * lvl, at, T0)
    rows += f'<div class="r"><div><b>지금 게임에 있는 소리</b><p>비교용</p></div><div>{button(key + " 지금", "듣기", own)}</div></div>'
    body += f'<section><h2>{pi + 1}. {title}</h2><p>{note}</p><canvas id="c{pi}" width="960" height="540"></canvas>{rows}</section>'
json.dump(keep, open(f'{S}/{SKILL}_drafts.json', 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
h = '<!DOCTYPE html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>공용 소리 시안</title>' + '''<style>body{font:16px "Malgun Gothic",sans-serif;background:#17181c;color:#eee;margin:20px auto;max-width:860px;padding:0 16px}section{margin:0 0 56px}h2{font-size:22px;margin:0 0 4px}canvas{width:100%;max-height:46vh;position:sticky;top:0;z-index:1;object-fit:contain;aspect-ratio:16/9;border-radius:10px;background:#000;display:block}h1{font-size:24px;margin:0 0 12px}.r{border-top:1px solid #34363e;padding:14px 0;display:flex;gap:16px;align-items:center;flex-wrap:wrap}.r div:first-child{flex:1 1 320px}.r b{font-size:18px;color:#e9c46a}.r p{margin:4px 0 0;color:#c4c6ce}button{font:inherit;min-width:52px;padding:10px 14px;margin-right:6px;border:1px solid #555;border-radius:8px;background:#2a2c33;color:#eee;cursor:pointer}button.on{background:#e9c46a;color:#222;border-color:#e9c46a;font-weight:700}button:focus-visible{outline:3px solid #7ab8ff}</style>'''
h += '<h1>공용 소리 시안</h1><p>번호를 누르면 장면과 함께 들립니다. "빗나감 C2, 털썩 B1"처럼 말해 주세요.</p>' + body
h += '<script>const S=' + json.dumps(snd) + ',B=' + json.dumps(beds) + ',F=' + json.dumps([films[i] for i in films]) + '''.map((l,p)=>l.map((d,j)=>{const i=new Image();if(j==5)i.onload=()=>show(p,5);i.src="data:image/jpeg;base64,"+d;return i}));let x,on=[],t,begun=0,run=0;
function show(p,i){document.getElementById("c"+p).getContext("2d").drawImage(F[p][i],0,0,960,540)}
const read=d=>x.decodeAudioData(Uint8Array.from(atob(d),c=>c.charCodeAt(0)).buffer);
function start(b,at){const n=x.createBufferSource();n.buffer=b;n.connect(x.destination);n.start(at);on.push(n)}
function step(p){const i=Math.floor((x.currentTime-begun)*30);show(p,Math.max(0,Math.min(F[p].length-1,i)));if(i<F[p].length)t=requestAnimationFrame(()=>step(p))}
document.querySelectorAll("button").forEach(b=>b.onclick=async()=>{const me=++run;x=x||new AudioContext();x.resume();on.forEach(n=>n.stop());on=[];cancelAnimationFrame(t);document.querySelectorAll("button").forEach(y=>y.classList.toggle("on",y===b));const p=+b.dataset.p,s=S[b.dataset.k],[u,o]=await Promise.all([read(B[p]),read(s[1])]);if(me!=run)return;begun=x.currentTime+.05;start(u,begun);start(o,begun+s[0]);step(p)})</script></html>'''
open(OUT_HTML, 'w', encoding='utf-8').write(h); print(os.path.getsize(OUT_HTML) // 1000, 'KB')
