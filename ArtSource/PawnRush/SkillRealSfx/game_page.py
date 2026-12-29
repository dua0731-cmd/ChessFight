# The listening page of rook_page.py and knight_page.py, exec'd after their M (moments), STYLE and SC (films) and TITLE, OPTIONS, OUT_HTML.
def b64wav(y):
    b = io.BytesIO(); w = wave.open(b, 'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes()); w.close(); return base64.b64encode(b.getvalue()).decode()
snd = {}; json.dump({k: dict(clip=v[1], options=v[2]) for k, v in M.items()}, open(S + OPTIONS, 'w'), indent=1)
for k, (_, clip, opts, _d) in M.items():
    snd[k] = [b64wav(layers(o)) for o in opts]
    P = [np.abs(np.fft.rfft(layers(o))) ** 2 for o in opts]; print(k, [f'{len(layers(o))/SR:.2f}s {loudest(layers(o)):.0f}dB' for o in opts])
    G = f'Assets/Resources/PawnRushSkillRealSfx/{clip}'; f = G + '.wav' if os.path.exists(G + '.wav') else G + '0.wav'; w = wave.open(f); snd[k].append(b64wav(np.frombuffer(w.readframes(w.getnframes()), '<i2') / 32768))
def frames(folder, t1):
    r = []
    for i in range(6, round(t1 * 30)):
        im = Image.open(f'{folder}/f_{i:04d}.jpg').resize((720, 405), Image.LANCZOS); b = io.BytesIO(); im.save(b, 'JPEG', quality=72); r.append(base64.b64encode(b.getvalue()).decode())
    return r
data = dict(style=STYLE, snd=snd, names={k: v[0] for k, v in M.items()}, first={k: v[3] for k, v in M.items()}, scenes=[dict(name=n, t0=.2, frames=frames(f, t1), line=l, rows=r) for n, f, t1, l, r in SC], rest=[k for k in M if not any(k in s[4] for s in SC)])
html = '''<!DOCTYPE html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>''' + TITLE + '''</title><style>body{font:16px "Malgun Gothic",sans-serif;background:#17181c;color:#eee;margin:20px auto 90px;max-width:820px;padding:0 16px}h1{font-size:24px}h2{color:#e9c46a;margin:34px 0 10px;font-size:20px}canvas{width:100%;aspect-ratio:16/9;border-radius:10px;background:#000;display:block;margin-bottom:10px}.r{display:flex;align-items:center;gap:8px;flex-wrap:wrap;border-top:1px solid #34363e;padding:9px 0}.r b{flex:0 0 190px}button{font:inherit;min-width:50px;padding:8px 13px;border:1px solid #555;border-radius:8px;background:#2a2c33;color:#eee;cursor:pointer}button.on{background:#e9c46a;color:#222;border-color:#e9c46a;font-weight:700}button.big{padding:10px 16px;margin:0 8px 8px 0}button:focus-visible{outline:3px solid #7ab8ff}#say{position:fixed;left:0;right:0;bottom:0;background:#23252c;border-top:1px solid #444;padding:12px 18px;font-size:15px}</style>
<h1>''' + TITLE + '''</h1><p>"가"와 "나"를 먼저 들어 보세요. 스킬 전체가 장면과 함께 나옵니다. 한 부분만 바꾸고 싶으면 번호를 누르고 "지금 고른 번호로"를 누르면 됩니다. 고른 번호는 맨 아래에 모입니다.</p><div id="m"></div><div id="say"></div><script>const D=''' + json.dumps(data, ensure_ascii=False) + ''';
const A=new AudioContext(),B={},pick={...D.first};let live=[],raf=0;
const ready=Promise.all(Object.entries(D.snd).map(async([k,v])=>{B[k]=await Promise.all(v.map(async s=>A.decodeAudioData(Uint8Array.from(atob(s),c=>c.charCodeAt(0)).buffer)))}));
function stop(){live.forEach(s=>{try{s.stop()}catch(e){}});live=[];cancelAnimationFrame(raf)}
function play(b,at,v,p){const s=A.createBufferSource(),g=A.createGain();s.buffer=b;s.playbackRate.value=p;g.gain.value=v;s.connect(g).connect(A.destination);s.start(at);live.push(s)}
const m=document.getElementById('m');
function say(){document.getElementById('say').textContent='지금 고른 것: '+Object.keys(D.names).map(k=>D.names[k]+' '+(pick[k]+1)).join(' · ')}
async function whole(sc,old){await ready;await A.resume();stop();const t=A.currentTime+.05;for(const[at,k,v,p]of sc.line)play(old?B[k].at(-1):B[k][pick[k]],t+at-sc.t0,v,p);
 const step=()=>{const i=Math.floor((A.currentTime-t)*30);if(i>=0)sc.c.drawImage(sc.img[Math.min(i,sc.img.length-1)],0,0,720,405);if(i<sc.img.length)raf=requestAnimationFrame(step)};step()}
function light(){document.querySelectorAll('[data-k]').forEach(b=>b.classList.toggle('on',b.dataset.k==b.dataset.m+pick[b.dataset.m]));say()}
function row(k,to){const r=document.createElement('div');r.className='r';r.innerHTML='<b>'+D.names[k]+'</b>';for(let i=0;i<D.snd[k].length-1;i++){const b=document.createElement('button');b.textContent=i+1;b.dataset.k=k+i;b.dataset.m=k;b.className=pick[k]==i?'on':'';b.onclick=async()=>{pick[k]=i;r.querySelectorAll('button').forEach(x=>x.classList.toggle('on',x===b));say();await ready;await A.resume();stop();play(B[k][i],A.currentTime+.02,.8,1)};r.append(b)}to.append(r)}
for(const sc of D.scenes){m.insertAdjacentHTML('beforeend','<h2>'+sc.name+'</h2>');const c=document.createElement('canvas');c.width=720;c.height=405;m.append(c);sc.c=c.getContext('2d');sc.img=sc.frames.map(d=>{const i=new Image();i.src='data:image/jpeg;base64,'+d;return i});sc.img[8].onload=()=>sc.c.drawImage(sc.img[8],0,0,720,405);
 for(const[n,o]of[['가 · 게임 스킬 느낌',0],['나 · 통통 바람 느낌',1],['지금 고른 번호로',2],['지금 게임 소리',3]]){const b=document.createElement('button');b.className='big';b.dataset.w=sc.name+o;b.textContent=n;b.onclick=()=>{if(o<2){sc.rows.forEach(k=>{pick[k]=D.style[o][k]});light()}whole(sc,o==3)};m.append(b)}m.insertAdjacentHTML('beforeend','<div style="height:10px"></div>');sc.rows.forEach(k=>row(k,m))}
m.insertAdjacentHTML('beforeend','<h2>장면에 안 나오는 소리</h2>');D.rest.forEach(k=>row(k,m));say()</script></html>'''
open(OUT_HTML, 'w', encoding='utf-8').write(html); print(os.path.getsize(OUT_HTML) // 1000, 'KB')
