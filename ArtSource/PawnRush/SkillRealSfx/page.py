# The listening page: every take of every moment, as it is cut for the game, the ones in the game marked. python -I page.py <this folder> <out.html>
import sys, json, os, base64, glob
S, OUT = sys.argv[1:3]; rep = json.load(open(S + '/report.json'))
N = [('나이트', [('kn_ready','도약 준비'),('kn_jump','뛰어오름'),('kn_dive','내리꽂음'),('kn_stomp','밟기'),('kn_fork','포크 고리'),('kn_shackle','족쇄'),('kn_land','빈 땅 착지'),('kn_flatpress','납작에서 풀려고 누를 때'),('kn_unflat','납작에서 뽁 펴짐'),('kn_scrape','뒷발 긁기'),('kn_snort','콧김'),('kn_kick_hit','뒷발차기 맞음'),('kn_kick_miss','뒷발차기 빗나감')]),
 ('비숍', [('bp_throw','밧줄 던짐'),('bp_hook','밧줄 걸림'),('bp_strain','밧줄 팽팽함'),('bp_reel','밧줄 당김'),('bp_release','밧줄 놓음'),('bp_snap','밧줄 끊어짐'),('bp_flask_throw','성수병 던짐'),('bp_splash','성수병 깨짐'),('bp_slip','미끄러짐'),('bp_step','웅덩이 걸음')]),
 ('룩', [('rk_grow','힘세지기 커짐'),('rk_ready','힘세지기 쿵'),('rk_step','무거운 걸음'),('rk_lift','들어 올림'),('rk_letgo','빠져나감'),('rk_throw','던짐'),('rk_crash','떨어짐'),('rk_shrink','원래대로'),('rk_build_start','성벽 시작'),('rk_brick','벽돌'),('rk_trap','가둠'),('rk_done','성벽 완성'),('rk_fail','성벽 실패'),('rk_crumble','성벽 무너짐')]),
 ('퀸', [('qn_breath','무엄하다 숨'),('qn_shout','무엄하다 외침'),('qn_pop','밀려남'),('qn_windup','팔방 밀치기 준비'),('qn_blast','팔방 밀치기 펑'),('qn_hit','맞는 소리')]),
 ('함께 쓰는 소리', [('cc_flop','넘어짐'),('cc_dizzy','어질어질'),('cc_tired','지침'),('cc_tiny','작아짐'),('feel_press','스킬 누름'),('feel_miss','빗나감'),('feel_aw','빗나간 뒤 아쉬움')])]
h = ['<!DOCTYPE html><html lang="ko"><meta charset="utf-8"><title>스킬 소리 듣기</title><style>body{font:16px "Malgun Gothic",sans-serif;background:#17181c;color:#eee;margin:24px auto;max-width:900px;padding:0 16px}h2{margin:28px 0 8px;color:#e9c46a}.r{display:flex;flex-wrap:wrap;gap:8px;align-items:center;padding:8px 0;border-top:1px solid #333}.r b{width:210px}button{font:inherit;min-width:52px;padding:8px 12px;border:1px solid #555;border-radius:8px;background:#2a2c33;color:#eee;cursor:pointer}button.on{background:#e9c46a;color:#222;border-color:#e9c46a;font-weight:700}button:focus-visible{outline:3px solid #7ab8ff}</style><h1>스킬 소리 듣기</h1><p>노란 번호가 지금 게임에 들어간 소리입니다. 여러 개가 노란색이면 번갈아 나옵니다. 바꾸고 싶으면 "성벽 완성 3번"처럼 말해 주세요.</p>']
for who, rows in N:
    h.append(f'<h2>{who}</h2>')
    for k, name in rows:
        on = {c['take'] for c in rep[k]['clips']}; h.append(f'<div class="r"><b>{name}</b>')
        for n in sorted(map(int, rep[k]['takes'])):
            d = base64.b64encode(open(f'{S}/takes/{k}_{n}.wav', 'rb').read()).decode()
            h.append(f'<button class="{"on" if n in on else ""}" onclick="p(this)" data-s="{d}">{n}</button>')
        h.append('</div>')
h.append('<script>let a;function p(b){if(a)a.pause();a=new Audio("data:audio/wav;base64,"+b.dataset.s);a.play()}</script></html>')
open(OUT, 'w', encoding='utf-8').write('\n'.join(h)); print(sum(len(r) for _, r in N), 'moments', os.path.getsize(OUT) // 1000, 'KB', set(rep) - {k for _, r in N for k, _ in r})
