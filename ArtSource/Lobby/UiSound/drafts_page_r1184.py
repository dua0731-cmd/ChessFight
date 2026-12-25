# R1184: builds the listening page of the drafts (drafts_r1184.py) into drafts_R1184/index.html, every clip inside it.
import io, os, re, sys, json, wave, base64, numpy as np
S, ROOT = sys.argv[1], sys.argv[2]
D = os.path.join(S, 'drafts_R1184')
rep = json.load(open(os.path.join(D, 'report.json'), encoding='utf-8'))
SOUNDS = [  # kind, group, name, where
 ('hover', 1, '마우스 올림', '켜진 버튼 위에 마우스가 올라올 때. 가장 자주 나는 소리라 아주 작게.'),
 ('click', 1, '클릭', '따로 정하지 않은 모든 버튼'),
 ('tab', 1, '탭', '위쪽 메뉴, 설정 창의 탭, 로비로 돌아올 때'),
 ('open', 1, '창 열기', '파티, 친구, 모드 화면, 설정 창, 크게 보기'),
 ('close', 1, '창 닫기', '창을 닫을 때, 매칭 취소, 질문의 취소'),
 ('toggle', 1, '토글', '켬과 끔, 백과 흑, 인원, 슬라이더 한 칸'),
 ('confirm', 1, '확정', '방 만들기, 경기 시작, 참가, 초대 수락'),
 ('item', 1, '물건 고르기', '상점의 물건, 도전과제 줄'),
 ('land', 1, '매칭 메달 착지', '매칭을 시작한 메달이 자리에 내려앉을 때, 취소해서 돌아와 앉을 때'),
 ('page', 1, '쪽 넘김', '전적과 순위, 친구 목록, 상점의 쪽'),
 ('message', 1, '메시지', '채팅이 닫혀 있을 때 온 말, 1:1 대화 알림'),
 ('invite', 1, '파티 초대', '초대 카드가 뜰 때'),
 ('startnet', 2, '폰 러쉬 시작의 그물', '매칭 시작을 누르면 체크무늬 그물이 퍼지는 1초'),
 ('startsword', 2, '소드 파이트 시작의 두 칼', '매칭 시작을 누르면 칼 두 자루가 엇갈려 베고 부딪침. 3번과 4번은 베는 소리 둘과 부딪는 소리를 연출 시간에 맞춰 겹친 것.'),
 ('flight', 2, '메달이 날아감', '매칭 카드가 메달로 접혀 날아가는 0.6초. 끝에 메달 착지가 이어짐.'),
 ('modestamp', 2, '모드 도장', '모드를 바꾸고 로비로 오면 새 메달이 크게 찍힐 때'),
 ('partyjoin', 2, '파티원이 들어옴', '새 폰이 체스판에 떨어져 설 때'),
 ('partyleave', 2, '파티원이 나감', '폰이 사라질 때'),
 ('buy', 2, '구매 완료', '상점에서 "획득"이 뜰 때'),
 ('wear', 2, '장착과 해제', '칼 스킨, 탈것, 스프레이를 끼우거나 뺄 때'),
 ('error', 2, '안 되는 일 알림', '붉은 안내가 뜰 때'),
 ('gamestart', 0, '게임 시작', '인트로의 "클릭해서 시작"을 눌렀을 때. 0.3초 뒤에 조용한 화면 전환이 시작됨.')]
UI, REV = 'Assets/Resources/UiSound/', 'Assets/Resources/Loading/CourseReveal/Sound/'
REFS = [('MenuMatchStart', UI, '매칭 시작', 1), ('MenuMatchFound', UI, '매칭 성사', 1), ('MenuPiece', UI, '기물 고르기', 1),
        ('RevealOpen', REV, '매칭 화면 열림', .5), ('RevealTick0', REV, '구간 뽑기의 틱', .5), ('RevealSlam', REV, '구간이 꽂힘', .5),
        ('RevealCount', REV, '카운트다운', .5)]
SEQS = [('인트로에서 게임 시작 (로비 음악과 함께)', [('music', 0, .465), ('gamestart', 1.2, 1)]),
        ('버튼 위에 올리고 누르기', [('hover', 0, 1), ('hover', .35, 1), ('hover', .7, 1), ('click', 1.0, 1), ('hover', 1.7, 1), ('tab', 2.0, 1), ('hover', 2.7, 1), ('open', 3.0, 1)]),
        ('폰 러쉬 매칭 시작', [('MenuMatchStart', 0, 1), ('startnet', 0, .75), ('flight', .36, 1), ('land', .94, 1)]),
        ('소드 파이트 매칭 시작', [('MenuMatchStart', 0, 1), ('startsword', 0, .75), ('flight', .36, 1), ('land', 1.06, 1)]),
        ('매칭 취소', [('close', 0, 1), ('flight', 0, 1), ('land', .46, 1)]),
        ('모드 바꾸기', [('open', 0, 1), ('toggle', .8, 1), ('close', 1.5, 1), ('modestamp', 1.66, 1)]),
        ('구매하고 장착', [('item', 0, 1), ('confirm', .6, 1), ('buy', 1.4, 1), ('wear', 2.6, 1)]),
        ('메뉴 돌아다니기', [('hover', 0, 1), ('click', .25, 1), ('hover', .7, 1), ('tab', .95, 1), ('page', 1.6, 1), ('hover', 2.1, 1), ('item', 2.35, 1)])]


def b64(p): return base64.b64encode(open(p, 'rb').read()).decode()


def shape(p):
    w = wave.open(p); x = np.abs(np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(float)); n = 34
    v = [c.max() for c in np.array_split(x, n)]; m = max(v)
    return ''.join(f'M{(i + .5) * 100 / n:.1f} {15 - 14 * a / m:.1f}V{15.6 + 14 * a / m:.1f}' for i, a in enumerate(v))


# The user asked other drafts of these four (12-25): the new takes come first, at the top of the page, under what they are.
AGAIN = dict(open=dict(d='휙 미끄러져 쿵', e='딱 하고 바람', f='나무 미닫이'), land=dict(d='쇠 걸쇠 철컥', e='나무판에 탁', f='자석에 착'),
             message=dict(d='유리알 두 음', e='마림바 두 음', f='톡 튀는 방울'), invite=dict(d='맑은 두 음과 쿵', e='문 두드림과 종', f='하프 세 음'))
AGAIN = dict(hover=dict(m='말랑한 젤리 뽁', n='동그란 방울 퐁', o='푹신한 쿠션 툭'), gamestart=dict(a='크게 꽂히는 쿵', b='킹을 판에 쾅', c='성문 빗장 철컥'))   # 12-25, after hearing the picks in use
PICKS = {k: int(n) for k, n in re.findall(r"(\w+)=\('\w+', (\d+)\)", open(os.path.join(S, 'pick_r1184.py'), encoding='utf-8').read())}
assert len(PICKS) == len(SOUNDS) - 1   # gamestart is new
wav, sounds = {}, []
for k, g, name, where in SOUNDS:
    takes = []
    for t in rep[k]['takes']:
        p = os.path.join(D, f"{k}_{t['n']}.wav"); wav[f"{k}_{t['n']}"] = b64(p)
        takes.append(dict(w=shape(p), len=f"{t['length']:.2f}", kind='게임 화면' if t['ui'] else '나무와 쇠', flag=', '.join(t['flags'])))
    if k not in AGAIN: g = 1
    if k in PICKS: takes[PICKS[k] - 1]['tag'] = '지금 게임'
    if k in AGAIN:
        g = 0
        for row, t in zip(takes, rep[k]['takes']): row['kind'] = AGAIN[k].get(t['source'][0], '지난 시안'); row['old'] = t['source'][0] not in AGAIN[k]
    sounds.append(dict(k=k, g=g, name=name, where=where, best=rep[k]['best'] if k in AGAIN else PICKS[k], takes=takes))
sounds[[s['k'] for s in sounds].index('startsword')]['takes'][2]['kind'] = '겹쳐 만듦'
sounds[[s['k'] for s in sounds].index('startsword')]['takes'][3]['kind'] = '겹쳐 만듦'
for w, d, _, _ in REFS: wav[w] = b64(os.path.join(ROOT, d, w + '.wav'))
# 2.6 s of the title's music under 클릭해서 시작, half the rate, as loud as in the game (music .7 x Gain .3983 over the buttons' .6).
m = wave.open(os.path.join(ROOT, 'Assets/Resources/Lobby/Music/LobbyMusicLoop.wav')); rate = m.getframerate()
m.setpos(rate * 2); x = np.frombuffer(m.readframes(int(rate * 2.6)), '<i2').astype(float).reshape(-1, m.getnchannels()).mean(1)
x = x[:len(x) // 2 * 2].reshape(-1, 2).mean(1); fade = int(rate / 2 * .3); x[:fade] *= np.linspace(0, 1, fade); x[-fade:] *= np.linspace(1, 0, fade)
buf = io.BytesIO(); o = wave.open(buf, 'wb'); o.setnchannels(1); o.setsampwidth(2); o.setframerate(rate // 2); o.writeframes(x.astype('<i2').tobytes()); o.close()
wav['music'] = base64.b64encode(buf.getvalue()).decode()
data = dict(groups=[dict(id=0, name='지금 고를 소리 2개', note='마우스 올림은 13번부터 17번까지가 물렁한 새 시안입니다. 지난 시안은 뒤에 흐리게 남겨 두었습니다.'),
                    dict(id=1, name='이미 고르신 소리 20개', note='고르신 번호가 켜져 있고, 모두 게임에 들어가 있습니다.')],
            sounds=sounds, refs=[dict(w=w, name=n, g=g) for w, _, n, g in REFS],
            seqs=[dict(name=n, parts=p) for n, p in SEQS], wav=wav)
page = open(os.path.join(S, 'drafts_r1184.html'), encoding='utf-8').read()
assert '/*DATA*/null' in page
out = os.path.join(D, 'index.html')
open(out, 'w', encoding='utf-8', newline='\n').write(page.replace('/*DATA*/null', json.dumps(data, ensure_ascii=False)))
print(out, os.path.getsize(out), len(wav), sum(len(s['takes']) for s in sounds))
