# One skill's drafts, each number the WHOLE skill on its film (user 12-28: "점프 밟기는 듣기 페이지를 이런식으로 전체 들릴 수 있게 ... 앞으로도"), and one game set of clips.
#   skill_page.py <this folder> <frames folder> <out.html> <skill, a file of drafts/>
# drafts/<skill>.py gives TITLE, T0, T1, KINDS [(key, name, note, [draft 1, 2 ..])], EXTRA [(name, note, draft)] (a draft there with None for its layers = the clips the game has now); a draft is [(moment's clip, time on the film, level in the game, layers of game_cut.py)].
# <skill>_drafts.json keeps every number's layers, to bake the picked one (bake_game.py).
import sys, os, io, json, base64, numpy as np
from PIL import Image
S, FR, OUT_HTML, SKILL = sys.argv[1:5]
src = open(S + '/bake.py', encoding='utf-8').read().split('\nMETA =')[0]; sys.argv = ['x', S, '.']; exec(src); exec(open(S + '/game_cut.py', encoding='utf-8').read())
def L(k, n, low=170, longest=.7, pitch=1, gain=0, wait=0): return (k, n, low, longest, pitch, gain, wait)
exec(open(f'{S}/drafts/{SKILL}.py', encoding='utf-8').read())
memo = {}
def clip(ls):
    k = json.dumps(ls)
    if k not in memo: memo[k] = layers(ls)
    return memo[k]
def whole(draft):
    y = np.zeros(int((T1 - T0) * SR))
    for name, at, lvl, ls in draft:
        q = clip(ls); a = int((at - T0) * SR); q = q[:len(y) - a]; y[a:a + len(q)] += q * lvl
    return y
def old(draft):    # (as the game has it now)
    y = np.zeros(int((T1 - T0) * SR))
    for name, at, lvl, _ in draft:
        g = f'Assets/Resources/PawnRushSkillRealSfx/{name}'; w = wave.open(g + ('.wav' if os.path.exists(g + '.wav') else '0.wav')); q = np.frombuffer(w.readframes(w.getnframes()), '<i2') / 32768; a = int((at - T0) * SR); q = q[:len(y) - a]; y[a:a + len(q)] += q * lvl
    return y
def low(y): P = np.abs(np.fft.rfft(y)) ** 2; f = np.fft.rfftfreq(len(y), 1 / SR); return 100 * P[f < 200].sum() / P.sum()
def b64(y):
    b = io.BytesIO(); w = wave.open(b, 'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes()); w.close(); return base64.b64encode(b.getvalue()).decode()
snd = {}; keep = {}
def add(key, y): snd[key] = b64(y); print(key, f'peak {np.abs(y).max():.2f} loud {loudest(y):.1f} low<200 {low(y):.0f}%')
rows = ''
def row(name, note, btns): return f'<div class="r"><div><b>{name}</b><p>{note}</p></div><div>' + ''.join(f'<button data-k="{k}">{t}</button>' for k, t in btns) + '</div></div>'
for key, name, note, drafts in KINDS:
    for i, d in enumerate(drafts, 1): add(f'{key}{i}', whole(d)); keep[f'{key}{i}'] = d
    rows += row(f'{key}. {name}', note, [(f'{key}{i}', i) for i in range(1, len(drafts) + 1)])
for i, (name, note, d) in enumerate(EXTRA): add(f'x{i}', old(d) if d[0][3] is None else whole(d)); keep[f'x{i}'] = d; rows += row(name, note, [(f'x{i}', '듣기')])
json.dump(keep, open(f'{S}/{SKILL}_drafts.json', 'w'), indent=1)
fr = []
for i in range(round(T0 * 30), round(T1 * 30)):
    b = io.BytesIO(); Image.open(f'{FR}/f_{i:04d}.jpg').save(b, 'JPEG', quality=80); fr.append(base64.b64encode(b.getvalue()).decode())
h = f'<!DOCTYPE html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>{TITLE}</title>' + '''<style>body{font:16px "Malgun Gothic",sans-serif;background:#17181c;color:#eee;margin:20px auto;max-width:860px;padding:0 16px}#f{position:sticky;top:0;background:#17181c;padding-bottom:8px}canvas{width:100%;max-height:52vh;object-fit:contain;aspect-ratio:16/9;border-radius:10px;background:#000;display:block}h1{font-size:24px;margin:0 0 12px}.r{border-top:1px solid #34363e;padding:14px 0;display:flex;gap:16px;align-items:center;flex-wrap:wrap}.r div:first-child{flex:1 1 320px}.r b{font-size:18px;color:#e9c46a}.r p{margin:4px 0 0;color:#c4c6ce}button{font:inherit;min-width:52px;padding:10px 14px;margin-right:6px;border:1px solid #555;border-radius:8px;background:#2a2c33;color:#eee;cursor:pointer}button.on{background:#e9c46a;color:#222;border-color:#e9c46a;font-weight:700}button:focus-visible{outline:3px solid #7ab8ff}</style>'''
h += f'<h1>{TITLE}</h1><div id="f"><canvas id="c" width="960" height="540"></canvas></div><p>번호를 누르면 스킬 전체가 장면과 함께 들립니다. "A 2번"처럼 말해 주세요. 섞어도 됩니다.</p>' + rows
h += '<script>const S=' + json.dumps(snd) + ',F=' + json.dumps(fr) + '''.map(d=>{const i=new Image();i.src="data:image/jpeg;base64,"+d;return i}),c=document.getElementById("c").getContext("2d");let a,t;
F[8].onload=()=>c.drawImage(F[8],0,0,960,540);
function step(){const i=Math.min(F.length-1,Math.floor(a.currentTime*30));c.drawImage(F[i],0,0,960,540);if(!a.ended&&!a.paused)t=requestAnimationFrame(step)}
document.querySelectorAll("button").forEach(b=>b.onclick=()=>{if(a)a.pause();cancelAnimationFrame(t);document.querySelectorAll("button").forEach(x=>x.classList.toggle("on",x===b));a=new Audio("data:audio/wav;base64,"+S[b.dataset.k]);a.play().then(step)})</script></html>'''
open(OUT_HTML, 'w', encoding='utf-8').write(h); print(os.path.getsize(OUT_HTML) // 1000, 'KB')
