# 12-06: the listening page for the board drop sound takes (raw/, numbers from measure.py in report.json): each take
# embedded as MP3 data, played through Web Audio at the same peak (-3 dB), over a strip of the board that plays one
# pass with the game's timing (the warning sound 1.85 s before the drop: SwordFightMatch.Board HearBoard).
#   "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I page.py <this folder> <out.html>
import os, sys, json, base64

S, OUT = sys.argv[1], sys.argv[2]
report = json.load(open(os.path.join(S, 'report.json'), encoding='utf-8'))
GROUPS = [
    ('W', '예고 — 칸 흔들림', '칸이 빛나기 시작할 때부터 떨어질 때까지 1.5초 동안. 그보다 짧은 소리는 늦게 시작해 낙하 순간에 끝납니다.', 'WC_3', [
        ('WC', '2차 · 나무판 격하게 덜덜 + 땅울림 (지금 게임: WC3)', '무거운 나무 바닥이 격하게 흔들리며 덜컥덜컥, 아래로 지진 같은 낮은 울림이 차오름. 더 크고 무거운 쪽.'),
        ('WD', '2차 · 나무 블록 빠르게 덜덜덜', '두꺼운 나무 블록이 틀 안에서 점점 빠르고 크게 달그락거림. 긴장이 차오르는 쪽.'),
        ('WA', '유령 휙 + 낮은 울림', '으스스한 바람 소리가 차오르며 살짝 반짝이는 소리. 유령 기물 쪽.'),
        ('WB', '나무 삐걱 · 덜덜 (1차에 고른 것: WB2)', '두꺼운 나무판이 버티며 삐걱 · 덜덜 떨리고 낮은 울림이 커지는 소리. 흔들리는 칸 쪽.'),
    ]),
    ('D', '낙하 — 칸이 떨어지는 순간', '칸이 빠지는 그 순간. 바로 쳐야(침이 짧아야) 화면과 맞습니다.', 'DC_2', [
        ('DC', '2차 · 쩍 갈라짐 + 묵직한 쾅 (지금 게임: DC2)', '큰 나무 바닥이 쩍 쪼개지며 깊게 쾅, 파편이 휙 떨어져 나감. 웅장한 게임 쪽.'),
        ('DD', '2차 · 시네마틱 쾅 + 저음', '영화 예고편처럼 나무판이 부러지며 거대한 저음 쾅과 우르르 파편. 가장 극적인 쪽.'),
        ('DA', '나무 딱 + 휙', '나무 덩어리가 딱 하고 빠지며 짧게 휙 떨어지는 소리.'),
        ('DB', '나무 쿵 + 와르르 (1차에 고른 것: DB2)', '나무 바닥이 한꺼번에 꺼지는 묵직한 쿵에 덜컥거림. 파티 게임 느낌.'),
    ]),
]
data = []
for kind, title, note, first, dirs in GROUPS:
    out = []
    for key, name, dnote in dirs:
        takes = []
        for n in range(1, 5):
            k = f'{key}_{n}'
            p = os.path.join(S, 'raw', k + '.mp3')
            if not os.path.exists(p): continue
            m = report[k]
            flags = []
            if kind == 'D' and m['hit'] > .2: flags.append('늦게 침')
            if m['peak'] < -10: flags.append('작게 생성됨')
            if kind == 'W' and m['length'] < 1.5: flags.append('짧음 · 떨어지기 전에 끝남')
            if kind == 'D' and m['tail'] > .6: flags.append('길게 울림')
            takes.append(dict(id=k.replace('_', ''), src='data:audio/mpeg;base64,' + base64.b64encode(open(p, 'rb').read()).decode(),
                              peak=float(m['peak']), hit=int(round(m['hit'] * 1000)), tail=int(round(m['tail'] * 1000)),
                              length=float(m['length']), flags=flags))
        out.append(dict(key=key, name=name, note=dnote, takes=takes))
    data.append(dict(kind=kind, title=title, note=note, first=first.replace('_', ''), dirs=out))

TEMPLATE = open(os.path.join(S, 'page_template.html'), encoding='utf-8').read()
open(OUT, 'w', encoding='utf-8').write(TEMPLATE.replace('/*DATA*/[]', json.dumps(data, ensure_ascii=False)))
print('wrote', OUT, os.path.getsize(OUT) // 1024, 'KB')
