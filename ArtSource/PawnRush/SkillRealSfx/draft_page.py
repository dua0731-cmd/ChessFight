# The 무엄하다 drafts laid on the filmed skill (frames f_0000.jpg.. at 30/s): draft_page.py <this folder> <frames folder> <out.html>
import sys, os, json, base64, io, numpy as np
S, FR, OUT_HTML = sys.argv[1:4]
src = open(S + '/bake.py', encoding='utf-8').read().split('\nMETA =')[0]; sys.argv = ['x', S, '.']; exec(src)
T0, T1, HIT = .2, 2.6, .87          # the clip's piece of the film, and when the shout goes out (s of the film)
exec(open(S + '/game_cut.py', encoding='utf-8').read())
def mix(parts):
    y = np.zeros(int((T1 - T0) * SR))
    for p, at, db_ in parts:
        a = int((at - T0) * SR); q = p[:len(y) - a]; y[a:a + len(q)] += q * 10 ** (db_ / 20)
    return y
def before(p, gap=.01): return HIT - gap - len(p) / SR      # a lead-in that ends as the shout goes out
D = [('A', '여왕 목소리', '"헉!" 하고 숨을 들이쉬고 "하!" 하고 호통. 가장 웃기고 캐릭터가 사는 쪽.', 'dq_gasp', 'dq_hah', 90, .7),
     ('B', '왕실 나팔', '풍선처럼 부풀다가 나팔이 "빠밤!". 여왕의 위엄을 장난스럽게.', 'dq_balloon', 'dq_horn', 90, .7),
     ('C', '통통 바람', '부풀다가 "푸왕~" 하고 튕기는 바람. 가장 가볍고 쫀득한 쪽.', 'dq_balloon', 'dq_puff', 120, .6),
     ('D', '게임 스킬', '짧은 기 모으기 뒤에 "팡" 터지고 퍼지는 소리. 가장 무난한 게임 스킬 쪽.', 'dq_charge', 'dq_burst', 220, .6)]
def wav(y):
    b = io.BytesIO(); w = wave.open(b, 'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes()); w.close(); return base64.b64encode(b.getvalue()).decode()
snd, rows = {}, []
def low(y):
    P = np.abs(np.fft.rfft(y)) ** 2; f = np.fft.rfftfreq(len(y), 1 / SR); return 100 * P[f < 200].sum() / P.sum()
for key, name, note, lead, main, lo, longest in D:
    btn = []
    for n in range(1, 5):
        if not os.path.exists(f'{S}/raw/{main}_{n}.mp3'): continue
        ln = n if os.path.exists(f'{S}/raw/{lead}_{n}.mp3') else 1
        l = piece(lead, ln, .37, 120); m = piece(main, n, longest, lo); s = piece('dq_shrink', n, .45, 120)
        y = mix([(l, before(l), -5), (m, HIT, 0), (s, HIT + .13, -8)]); snd[key + str(n)] = wav(y); btn.append(n)
        print(key, n, f'lead {len(l)/SR:.2f}s main {len(m)/SR:.2f}s peak {np.abs(y).max():.2f} loud {loudest(y):.1f} low<200 {low(y):.0f}%')
    rows.append((key, name, note, btn))
def old(n):
    w = wave.open(f'Assets/Resources/PawnRushSkillRealSfx/{n}.wav'); return np.frombuffer(w.readframes(w.getnframes()), '<i2') / 32768
y = mix([(old('QnBreath'), .47, -4), (old('QnShout'), HIT, 0), (old('CcTiny'), HIT, -4)]); snd['now'] = wav(y); print('now', f'loud {loudest(y):.1f} low<200 {low(y):.0f}%')
fr = [base64.b64encode(open(f'{FR}/f_{i:04d}.jpg', 'rb').read()).decode() for i in range(round(T0 * 30), round(T1 * 30))]
h = '''<!DOCTYPE html><html lang="ko"><meta charset="utf-8"><title>무엄하다 소리 시안</title><style>body{font:16px "Malgun Gothic",sans-serif;background:#17181c;color:#eee;margin:20px auto;max-width:860px;padding:0 16px}canvas{width:100%;aspect-ratio:16/9;border-radius:10px;background:#000;display:block}h1{font-size:24px;margin:0 0 12px}.r{border-top:1px solid #34363e;padding:14px 0;display:flex;gap:16px;align-items:center;flex-wrap:wrap}.r div:first-child{flex:1 1 320px}.r b{font-size:18px;color:#e9c46a}.r p{margin:4px 0 0;color:#c4c6ce}button{font:inherit;min-width:52px;padding:10px 14px;margin-right:6px;border:1px solid #555;border-radius:8px;background:#2a2c33;color:#eee;cursor:pointer}button.on{background:#e9c46a;color:#222;border-color:#e9c46a;font-weight:700}button:focus-visible{outline:3px solid #7ab8ff}</style><h1>무엄하다 소리 시안</h1><canvas id="c" width="960" height="540"></canvas><p>번호를 누르면 스킬 장면과 함께 들립니다. "A 2번"처럼 말해 주세요. 섞어도 됩니다.</p>'''
for key, name, note, btn in rows: h += f'<div class="r"><div><b>{key}. {name}</b><p>{note}</p></div><div>' + ''.join(f'<button data-k="{key}{n}">{n}</button>' for n in btn) + '</div></div>'
h += '<div class="r"><div><b>지금 게임에 든 소리</b><p>비교용. 무겁다고 하신 소리.</p></div><div><button data-k="now">듣기</button></div></div>'
h += '<script>const S=' + json.dumps(snd) + ',F=' + json.dumps(fr) + '''.map(d=>{const i=new Image();i.src="data:image/jpeg;base64,"+d;return i}),c=document.getElementById("c").getContext("2d");let a,t;
F[8].onload=()=>c.drawImage(F[8],0,0,960,540);
function step(){const i=Math.min(F.length-1,Math.floor(a.currentTime*30));c.drawImage(F[i],0,0,960,540);if(!a.ended&&!a.paused)t=requestAnimationFrame(step)}
document.querySelectorAll("button").forEach(b=>b.onclick=()=>{if(a)a.pause();cancelAnimationFrame(t);document.querySelectorAll("button").forEach(x=>x.classList.toggle("on",x===b));a=new Audio("data:audio/wav;base64,"+S[b.dataset.k]);a.play().then(step)})</script></html>'''
open(OUT_HTML, 'w', encoding='utf-8').write(h); print(os.path.getsize(OUT_HTML) // 1000, 'KB')
