# R1028: the listening page for the Sword Fight ultimate's common sounds (raw/<A-E>_<1-4>.mp3, prompts.md). Each take
# is embedded as MP3 data and played through Web Audio at the same peak (-3 dB); "궁극기 한 번 듣기" plays the picked
# take of every clip on the game's timeline (the key blast, the night's four drops at 0 / 0.27 / 0.54 / 0.9 s, the aura
# loop and its pressure wave every 1.1 s while the show plays, the night lifting at the end) under a stage that darkens
# the same way.
#   "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I page.py <this folder> <out.html>
import os, sys, json, base64

S, OUT = sys.argv[1], sys.argv[2]
CLIPS = [
    # Round 18 (user 12-09 "나이트 전용 사운드 넣어줘"): the knight's own (나이트메어, PawnRushSkillFx.Nightmare.cs, NkSound).
    ('NMA', 'KnightUltRear', '나이트 — 시작, 검은 군마가 앞발을 듦', '나이트가 궁극기 키를 누를 때 한 번 (공통 시작 소리 위에). 말 울음 · 쇠발굽 쿵 · 갑옷. 지금 게임에는 시안 1.'),
    ('NMB', 'KnightUltLeap', '나이트 — 도약', '좌클릭으로 뛰어오를 때마다 (밟을수록 조금씩 높게, 전에 나던 나이트 도약 소리 대신). 시안 1 · 2는 3초에 앞이 비어 있어서 지금 게임에는 시안 3, 박차는 순간을 맨 앞으로 당김.'),
    ('NMC', 'KnightUltDive', '나이트 — 내리꽂히는 바람', '날아가다 내려올 때 점점 커져서 착지하는 순간에 끝나요. 네 시안 중 점점 커지는 건 시안 2뿐이라 지금 게임에는 시안 2 (가장 큰 곳 바로 뒤에서 자름). 여기서 듣는 건 원본.'),
    ('NMD', 'KnightUltStomp', '나이트 — 머리 밟기 (쇠발굽이 투구를)', '적 머리를 밟아 날려 보낼 때마다 (적 하나에 한 번, 음이 조금씩 달라요, 전에 나던 밟기 소리 · 차임 대신). 지금 게임에는 시안 1.'),
    ('NME', 'KnightUltLand', '나이트 — 착지 쾅 (판이 갈라짐)', '적을 밟고 내려앉을 때 (판이 나이트 길 따라 갈라지는 그 순간). 지금 게임에는 시안 1, 쾅을 맨 앞으로 당김.'),
    ('NMF', 'KnightUltFork', '나이트 — 포크!', '둘 이상을 한 번에 밟은 착지 때 착지 쾅 위에 (갑옷이 흩어지고 말 울음). 지금 게임에는 시안 1.'),
    ('NMG', 'KnightUltMiss', '나이트 — 빈 착지', '아무도 못 밟고 빈 칸에 내릴 때 (쇠발굽 미끄러짐 · 콧김). 시안 1 ~ 3은 3 ~ 5초로 길어서 지금 게임에는 시안 4.'),
    # Round 16 (user 12-09 "룩 궁극기 소리 작업 시작해"): the rook's own (룩앤롤, PawnRushSkillFx.RookRoll.cs, RrSound).
    # Take 1 of each is in the game until the user picks.
    ('RRA', 'RookUltTopple', '룩 — 시작, 탑이 옆으로 쓰러짐', '룩이 궁극기 키를 누르고 탑이 옆으로 쾅 쓰러져 구르기 시작할 때 한 번 (공통 시작 소리 위에). 지금 게임에는 시안 1.'),
    ('RRB', 'RookUltRoll', '룩 — 구르는 소리 (반복)', '구르는 동안 계속 깔리는 돌기둥 굉음 · 바닥 긁힘. 빠를수록 크고 조금 높게, 뜨면 작게. 반복 재생돼요. 지금 게임에는 시안 1.'),
    ('RRC', 'RookUltJump', '룩 — 룩 리프트 (크게 튀어 오름)', '점프 키로 기둥이 크게 튀어 오를 때. 지금 게임에는 시안 1.'),
    ('RRD', 'RookUltLand', '룩 — 내려와 쾅 떨어짐', '튀어 올랐다 (또는 턱에서 떨어졌다) 바닥에 내려찍힐 때. 지금 게임에는 시안 1.'),
    ('RRE', 'RookUltHit', '룩 — 상대를 들이받음', '구르는 기둥에 상대가 맞아 날아갈 때마다 (음이 조금씩 달라요). 네 시안 모두 0.2초쯤 커지다 터져서, 게임에는 터지는 순간이 맞는 순간에 오게 앞을 잘랐어요. 여기서 듣는 건 원본.'),
    ('RRF', 'RookUltStrike', '룩 — 스트라이크!', '짧은 사이에 셋을 연달아 쓰러뜨려 스트라이크가 될 때. 지금 게임에는 시안 1.'),
    ('RRG', 'RookUltWall', '룩 — 벽에 부딪쳐 튕김', '벽이나 너무 높은 턱에 부딪쳐 되튕길 때 (전에 나던 폰 러쉬 룩 벽 소리 대신). 지금 게임에는 시안 1.'),
    ('RRH', 'RookUltStand', '룩 — 끝에 탑이 다시 섬', '시간이 다 돼 탑이 다시 일어설 때. 지금 게임에는 시안 1.'),
    # Round 15 (user 12-09 "비숍 사운드 넣어줘 기존에 있는 내려 찍기 사운드도 교체 해주고"): the bishop's own (성검 소환,
    # PawnRushSkillFx.HolyDescent.cs, HdSound). Take 1 of each is in the game until the user picks.
    ('YA', 'BishopUltRise', '비숍 — 시작, 떠오름', '비숍이 궁극기 키를 누르고 공중으로 떠오를 때 한 번 (공통 시작 소리 위에). 지금 게임에는 시안 1.'),
    ('YB', 'BishopUltWinch', '비숍 — 권양기가 솟아오름', '판 가운데 해치가 열리고 쇠사슬 권양기가 올라와 쿵 내려앉을 때 (쿵이 올라온 순간에 맞춰짐). 지금 게임에는 시안 1.'),
    ('YC', 'BishopUltChain', '비숍 — 사슬이 날아가 감김', '사슬이 적마다 날아가 몸에 감길 때 (적 하나에 한 번, 음이 조금씩 달라요). 지금 게임에는 시안 1.'),
    ('YD', 'BishopUltHeave', '비숍 — 권양기 한 번 감기 (덜컹)', '끌어오는 동안 다섯 번, 북이 한 바퀴 돌 때마다 (갈수록 음이 조금 높아요). 지금 게임에는 시안 1.'),
    ('YE', 'BishopUltReel', '비숍 — 사슬 감는 소리 (반복)', '끌어오는 2.6초 동안 계속 깔리는 사슬 · 톱니 · 끌리는 소리, 위에 덜컹이 겹쳐요. 반복 재생돼요. 지금 게임에는 시안 1.'),
    ('YF', 'BishopUltGate', '비숍 — 칼이 하늘로, 하늘 문이 열림', '비숍 칼이 하늘로 날아오르고 구름 속에 빛의 문이 열릴 때. 지금 게임에는 시안 1.'),
    ('YG', 'BishopUltDescend', '비숍 — 거대 성검이 내려옴', '성검이 3.2초 동안 내려오는 동안. 네 시안 모두 앞이 크고 잦아드는 소리라 게임에는 시안 1을 거꾸로 돌려 넣었어요 (꽂히기 직전에 가장 큼, 꽂히는 순간 끊김). 여기서 듣는 건 원본.'),
    ('YH', 'BishopUltBlow', '비숍 — 내려찍기 (성검이 꽂힘)', '성검이 꽂히는 순간 (전에 나던 나무 두드리는 듯한 타격음 대신). 굉음이 꽂히는 순간에 오게 앞의 휙 소리를 조금 잘랐어요. 지금 게임에는 시안 1.'),
    ('YI', 'BishopUltDust', '비숍 — 칼이 먼지로 부서짐', '꽂히고 0.8초 뒤 칼이 먼지로 부서지기 시작할 때. 지금 게임에는 시안 1.'),
    ('YJ', 'BishopUltDown', '비숍 — 끝에 내려섬', '궁극기가 끝나 비숍이 내려서고 해치가 닫힐 때. 지금 게임에는 시안 1.'),
    # R1033 ② 다듬기 7 (user 12-09 "사운드 추가해줘"): what the blow throws out, played under the blow.
    ('YK', 'BishopUltWave', '비숍 — 꽂힐 때 먼지 충격파', '꽂히는 굉음 바로 뒤, 먼지 충격 고리가 판을 따라 멀리 퍼져 나갈 때. 지금 게임에는 시안 1.'),
    ('YL', 'BishopUltSkid', '비숍 — 꽂힐 때 사방으로 튀는 불꽃', '꽂히는 굉음 바로 뒤, 불꽃이 판을 따라 낮게 튀어 미끄러지고 튕길 때. 지금 게임에는 시안 1.'),
    ('YM', 'BishopUltScatter', '비숍 — 꽂힐 때 흩어지는 빛 알갱이', '꽂히는 굉음 바로 뒤, 빛 알갱이 · 큰 빛 조각이 판 위로 넓게 흩어져 떠다닐 때. 지금 게임에는 시안 1.'),
    # R1028 (user 12-09 "공통작업 밤화면에 오로라도 실제로 멋있게 … 사운드도"): the aurora over every ultimate's night
    # (PawnRushSkillFx.SwordAurora.cs). Raw takes AUR_* / AUB_* (XA / XB are the queen's).
    ('AUR', 'AuroraBloom', '공통 — 오로라가 피어남', '밤이 다 내려앉은 뒤(0.9초) 방 둘레에 오로라 커튼이 아래에서부터 피어오를 때 한 번. 지금 게임에는 시안 1.'),
    ('AUB', 'AuroraBed', '공통 — 오로라가 떠 있는 동안 (반복)', '오로라가 떠 있는 동안 조용히 깔리는 반짝이는 웅웅 소리, 오로라와 함께 커지고 잦아들어요. 반복 재생돼요. 지금 게임에는 시안 1.'),
    # Round 12 (user 12-09 "퀸 사운드 넣어"): the queen's own (여왕 강림, PawnRushSkillFx.QueenDescent.cs, QdSound). Take 1 of
    # each is in the game until the user picks (XC played backwards: see process_board.py).
    ('XA', 'QueenUltRise', '퀸 — 시작, 하늘로 솟구침', '퀸이 궁극기 키를 누르고 하늘로 솟아오를 때 한 번 (공통 시작 소리 위에). 지금 게임에는 시안 1.'),
    ('XB', 'QueenUltWind', '퀸 — 나는 동안 바람 (반복)', '날고 있는 동안 계속 깔리는 바람 · 불씨 소리, 내리꽂을 때 조금 커져요. 반복 재생돼요. 지금 게임에는 시안 1.'),
    ('XC', 'QueenUltDive', '퀸 — 내리꽂기 (유성)', '좌클릭으로 내리꽂는 1초 동안. 네 시안 모두 앞이 크고 잦아드는 소리라 게임에는 시안 1을 거꾸로 돌려 넣었어요 (착지 직전 0.8초에 가장 큼). 여기서 듣는 건 원본.'),
    ('XD', 'QueenUltImpact', '퀸 — 내리꽂기 착지 충격', '땅에 닿는 순간 (섬광 · 균열 · 파편과 같이). 지금 게임에는 시안 1.'),
    ('XE', 'QueenUltHit', '퀸 — 맞은 상대가 날아감', '내리꽂기에 맞은 상대마다. 지금 게임에는 시안 1.'),
    ('XF', 'QueenUltLift', '퀸 — 착지 뒤 다시 솟음', '내리꽂고 0.45초 서 있다가 다시 날아오를 때. 지금 게임에는 시안 1.'),
    ('XG', 'QueenUltSacrifice', '퀸 — 퀸 희생 폭발', '우클릭 퀸 희생으로 떨어져 터질 때 (보통 착지 충격 대신). 지금 게임에는 시안 1.'),
    ('XH', 'QueenUltDown', '퀸 — 끝에 내려섬', '궁극기가 끝나 판 위로 내려설 때. 지금 게임에는 시안 1.'),
    ('XI', 'QueenUltHolo', '퀸 — 홀로그램 켜짐', '궁극기 시작에 홀로그램 거인이 될 때. 지금 게임에는 시안 1.'),
    ('XJ', 'QueenUltHoloHum', '퀸 — 홀로그램 윙윙(반복)', '홀로그램으로 날아다니는 동안 계속 깔림. 지금 게임에는 시안 1.'),
    ('XK', 'QueenUltSolid', '퀸 — 실체로 돌아옴', '내려설 때 홀로그램이 발부터 실체로 돌아올 때. 지금 게임에는 시안 1.'),
    # Round 11 (user 12-09 "그 소리 대체 할 만한 사운드 넣어"): the push going on, in place of the pawn's bump.
    ('WL', 'KingUltPush', '킹 — 계속 밀고 나감 (새로 만듦)', '거인 킹이 적에게 붙어 밀고 나가는 동안 0.2초마다 작게 (뿅뿅 들리던 폰 부딪힘 소리 대신), 칠 때마다 음이 조금씩 달라요. 여기선 다섯 번. 빠짐 — 사용자 "그냥 계속 때리기": 지금 게임은 WK를 0.2초마다 다시 틀어요.'),
    # Round 10 (user 12-09 "그냥 밀칠 때 뿅뿅뿅 소리나는 거 교체 해"): the walk's shove again, a body slam with no watery bloops.
    ('WK', 'KingUltShove', '킹 — 걷다가 적을 밀침 (새로 만듦)', 'WJ(잉크 물결 소리)가 뿅뿅뿅 들려서 바꾼 것: 묵직하게 몸으로 들이받는 소리, 물소리 없음. 커진 킹이 걷다가 길을 막은 적을 처음 밀칠 때. 지금 게임에는 시안 1.'),
    # Round 9 (user 12-08 "이제 킹 개인 사운드 적용 시키자"): the king's own (킹 워크, PawnRushSkillFx.KingWalk.cs, KwSound).
    # Take 1 of each is in the game until the user picks; "킹 워크 한 번 듣기" plays them on one walk's timeline.
    ('WA', 'KingUltRise', '킹 — 시작, 금빛 홀로그램 거인', '킹이 궁극기 키를 누르고 금빛 홀로그램 거인으로 커질 때 한 번 (공통 시작 소리 위에). 지금 게임에는 시안 1.'),
    ('WB', 'KingUltPull', '킹 — 같은 편이 끌려옴', '같은 편이 카펫 길에 들어와 킹 쪽으로 끌려올 때. 지금 게임에는 시안 1.'),
    ('WC', 'KingUltJoin', '킹 — 행렬 합류', '끌려온 같은 편이 행렬에 들어설 때, 행렬이 길어질수록 한 단계씩 음이 올라가요. 여기선 세 명이 차례로 합류. 지금 게임에는 시안 1.'),
    ('WD', 'KingUltMarch', '킹 — 발맞춤 행진', '행렬이 있는 동안 0.5초마다 한 걸음 (작게 깔려요). 여기선 네 걸음. 지금 게임에는 시안 1.'),
    ('WE', 'KingUltMajority', '킹 — 과반, 더 커짐', '행렬이 과반이 되어 킹이 한 번 더 커질 때 한 번. 지금 게임에는 시안 1.'),
    ('WF', 'KingUltFall', '킹 — 행렬에서 떨어짐', '행렬에 있던 같은 편이 맞아서 떨어져 나갈 때. 지금 게임에는 시안 1.'),
    ('WG', 'KingUltGather', '킹 — 충격파 모으기', '충격파 0.4초 전, 부채꼴에 금빛이 차오르며 먼지가 빨려 들 때 (가장 센 곳이 0.38초, 발사 직전). 지금 게임에는 시안 2 (사용자 고름).'),
    ('WH', 'KingUltWave', '킹 — 충격파 발사', '왕관에서 충격파가 부채꼴로 터져 나갈 때 (공용 충격 소리 대신). 지금 게임에는 시안 1.'),
    ('WI', 'KingUltHit', '킹 — 충격파에 맞아 날아감', '충격파에 맞은 적이 날아갈 때마다 (공용 잡기 소리와 같이). 지금 게임에는 시안 1.'),
    ('WJ', 'KingUltShove', '킹 — 걷다가 적을 밀침', '커진 킹이 걷다가 길을 막은 적을 잉크 물결과 함께 밀쳐낼 때, 처음 부딪힐 때만. 뿅뿅 들려서 빠짐 — 지금 게임에는 WK.'),
    # Round 8 (user 12-08 "1 2 3 넣어줘"): the common moments that went quiet with the code-made sounds - the judgement
    # by grade (UltBrilliantJudge), each capture and the check (UltBrilliantStrike), the !! stamped 0.7 s after the key
    # (UltKeyStamp). Take 1 of each is in the game until the user picks.
    ('H', 'UltJudgeBrilliant', '판정 !! 최고', '궁극기 판정이 !!일 때 한 번 (밤 걷힘 · 판 떠오름과 같이 울려요). 지금 게임에는 시안 1이 들어가 있어요.'),
    ('I', 'UltJudgeGreat', '판정 ! 좋음', '판정이 !일 때 한 번. 지금 게임에는 시안 1.'),
    ('J', 'UltJudgePlain', '판정 무난', '판정이 무난(기호 없음)일 때 한 번. 지금 게임에는 시안 1.'),
    ('L', 'UltJudgeBad', '판정 ?! · ?? 나쁨', '판정이 ?!일 때 그대로, ??일 때 음을 조금 낮춰 한 번. 지금 게임에는 시안 1.'),
    ('K', 'UltCapture', '적을 잡을 때마다', '궁극기로 적을 맞힐 때마다, 몇 명째인지에 따라 한 단계씩 음이 올라가요. 여기선 네 번 연달아 틉니다. 지금 게임에는 시안 1.'),
    ('M', 'UltCheck', '체크 (킹이 맞을 때)', '맞은 적이 킹이면 잡기 소리 위에 한 번 더. 지금 게임에는 시안 1.'),
    ('N', 'UltKeyStamp', '!! 도장 (키 0.7초 뒤)', '키를 누르고 0.7초 뒤 화면이 멈추며 !!가 찍힐 때, 시전자 화면에서 크게 · 같은 편은 절반. 지금 게임에는 시안 1.'),
    # Round 7 (user 12-08 "궁극기가 끝 날 때 판이 떠서 제자리로 오는 사운드도 공용으로 해서 시안 만들어줘"): UltShatter
    # (PawnRushSkillFx.PrevizLook.cs) at the judgement - the floor's tiles pop up in a wave out from the blow (0.25 s), float
    # 1.6-2.4 s, and settle back home over 0.9 s.
    ('U', 'BoardLift', '판이 떠오름', '궁극기가 끝나는 판정 순간, 바닥 칸들이 가운데서 바깥으로 물결처럼 뜯겨 떠오를 때 한 번 (밤 걷힘 E와 같이 울려요).'),
    ('V', 'BoardSettle', '판이 제자리로', '떠 있던 칸들이 약 2초 뒤 내려와 제자리에 끼워질 때 한 번 (첫 시안 — 돌칸이 하나씩 탁탁 — 은 교체해서 뺐어요). "궁극기 한 번 듣기"에서는 판정 뒤 2.25초에 틉니다.'),
    # Round 5 (user 12-08 "지금 있는 소리를 일레븐 랩스에 넣어서 연결해봐 / 좀 멋있게"): the takes stitched into one
    # 9.5 s cue by the flow's sandbox node (ost_mix.sh), played once with the stage moving on the same timeline.
    ('O', 'UltCommonCue', 'OST처럼 이어 붙인 판', '기존 소리를 일레븐랩스 안에서 궁극기 시간표대로 겹쳐 이어 붙인 9.5초짜리 한 곡입니다. 시전 폭발 + 밤 네 칸 (음 올라감) → 오라 바탕과 점점 높아지는 압력파·심장 둥 → 6초 직전 거꾸로 빨려 드는 소리 → 6초 큰 한 방과 밤 걷힘, 전체에 큰 방 울림. 누르면 무대도 같이 움직여요.'),
    ('D', 'UltCastBlast', '시전 발밑 폭발', '궁극기 키를 누른 순간, 시전자 발밑에서 먼지·불꽃이 터질 때 한 번.'),
    # Round 6 (user 12-08 "공통으로 칸이 칠해지는 사운드도 만들어줘 일레븐 랩스에서"): BoardUnfold (PawnRushSkillFx.Brilliant.cs)
    # opens the board round the caster's square in rings 1-7 at 0.06 + 0.07·i s and turns each enemy's square red as its
    # ring reaches it (six at most, each a step higher) - its code-made tick is off in Sword Fight since ⑦.
    ('P', 'BoardUnfold', '칸이 퍼지며 칠해짐', '궁극기 키를 누른 순간, 시전자 칸에서 판이 고리 일곱 겹으로 0.5초 동안 퍼지며 칠해질 때 한 번.'),
    ('Q', 'BoardMarkRed', '적 칸이 빨갛게 찍힘', '퍼지는 고리가 적이 선 칸에 닿아 그 칸이 빨개질 때마다 (최대 6번, 갈수록 음이 올라감). 여기선 적 네 명이 고리 2·3·5·6번째에 있는 것처럼 0.20 · 0.27 · 0.41 · 0.48초에 틉니다.'),
    ('A', 'NightDrop', '밤이 한 칸 떨어짐', '밤이 네 번에 나눠 떨어질 때마다 한 번씩 (0 · 0.27 · 0.54 · 0.9초), 칸마다 음이 올라가게 (팡팡팡). "통째로" 시안은 팡팡팡이 한 소리에 들어 있어 한 번만 틉니다.'),
    ('B', 'UltAuraLoop', '오라 바탕 (반복)', '궁극기가 도는 동안 시전자 둘레에 깔리는 낮은 울림 + 불씨 타닥임. 끊김 없이 반복되는지 들어 보세요.'),
    ('C', 'UltAuraPulse', '발밑 압력파', '오라가 도는 동안 1.1초마다 발밑에서 퍼지는 먼지 고리. 자주 나오니 작고 둥글어야 해요.'),
    ('E', 'UltNightLift', '밤이 걷힘', '궁극기가 끝나고 밤이 걷힐 때 한 번.'),
]
# Round 4 (user 12-08 "너무 실사야 ... 게임요소가 섞인 뭔가 팡과 둥둥의 사이"): A4 / A5 one stylized game hit pitched up on
# each drop, S2 the whole rising 둥둥팡 in one take.
ROWS = {'O': [('OST', '5차 — 일레븐랩스에서 이어 붙임 (1 = 게임풍 팡 네 번 음 올라감, 2 = 게임풍 둥둥팡 통째로)', 'OST')],
        'A': [('A4', '4차 — 게임풍 팡+둥 한 방 (밤 칸마다 음 올려 4번)', '4차 팡둥'),
              ('A5', '4차 — 게임풍 둥근 둥 (밤 칸마다 음 올려 4번)', '4차 둥'),
              ('S2', '4차 — 게임풍 둥둥팡 통째로 (한 번만 재생)', '4차 통째'),
              ('A3', '3차 — 동굴 한 방 (밤 칸마다 음 올려 4번)', '3차 동굴'),
              ('S', '3차 — 동굴 팡팡팡 통째로 (한 번만 재생)', '3차 통째')],
        # Round 7b (user 12-08 "v 다른 소리로 교체"): the first V (stone clacks one by one) is off the page.
        'V': [('VB', '2차 — 자석처럼 착 붙음 (빨려 들었다 둥 + 반짝)', '2차 착'),
              ('VC', '2차 — 판 전체가 한 번에 쿵 내려앉음', '2차 쿵')]}
DROPPED = {('V', 'V')}   # (key, stem) rows replaced at the user's word
cards = []
# KEYS=<prefix> (environment): only the clips whose key starts with it (e.g. X = the queen's round 12).
KEYS = os.environ.get('KEYS', '')
for key, name, ko, note in CLIPS:
    if KEYS and not key.startswith(KEYS):
        continue
    takes = []
    # Round 1 = raw/<key>_<n>.mp3; round 2 (user 12-08 "뭔가 팡 터지는 듯한 걸로 / 지금은 좀 밋밋해") = raw/<key>2_<n>.mp3;
    # round 3, the night only (user 12-08 "동굴같은 거에 팡팡팡(사운드 올라감)"): A3 = one cave boom played on each drop,
    # pitched up each time; S = the whole rising 팡팡팡 in one take, played once.
    for stem, row, short in ROWS.get(key, []) + [(key + '2', '2차 — 팡 터지게', '2차'), (key, '1차', '1차')]:
        if (key, stem) in DROPPED:
            continue
        for n in range(1, 5):
            p = os.path.join(S, 'raw', f'{stem}_{n}.mp3')
            if os.path.exists(p):
                takes.append(dict(id=f'{stem}_{n}', row=row, short=f'{short} {n}', n=n,
                                  src='data:audio/mpeg;base64,' + base64.b64encode(open(p, 'rb').read()).decode()))
    cards.append(dict(key=key, name=name, ko=ko, note=note, takes=takes))

TEMPLATE = open(os.path.join(S, 'page_template.html'), encoding='utf-8').read()
open(OUT, 'w', encoding='utf-8').write(TEMPLATE.replace('/*DATA*/[]', json.dumps(cards, ensure_ascii=False)))
print('wrote', OUT, os.path.getsize(OUT) // 1024, 'KB')
