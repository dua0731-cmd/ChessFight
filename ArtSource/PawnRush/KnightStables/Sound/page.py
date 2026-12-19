# R1072 12-19 (the user: "콧소리 마음에 안들어 시안 보여줘고 앞발 긁기도 시안만들어서 3개 보여줘"): a listening page for
# drafts - each raw take (raw/<kind>_<n>.mp3) with only its silent head and tail cut (a two-snort take keeps both),
# embedded as 22 kHz WAV data with its waveform, and the clip the game plays now for comparison.
#   uv run --no-project --python <uv Python 3.12> --with miniaudio --with numpy python -I page.py <this folder> <project root> <out.html>
import os, sys, io, wave, base64, html, numpy as np, miniaudio

S, ROOT, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
SR = 22050
GROUPS = [
    # 12-19 (the user: "확인 6번 사운드"): beat ⑥'s clips as the game plays them
    ('⑥ 날뛰는 출정 나이트 — 게임에 넣은 소리', '숫자로 고른 테이크입니다. 안장 삐걱과 대기 소리는 두 말이 똑같아 정답이 새지 않습니다. 아직 아무도 들어 보지 않았습니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsSaddleStep.wav', '안장 삐걱', '누가 어느 말 등에든 올라설 때 (두 말 같음)'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBuck.wav', '성난 히힝 · 뒷발 쾅 → 숨으로 잦아듦 (새 테이크)', '0.25초 뒤 날뛰는 말이 던질 때마다 한 번'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsThrown.wav', '폰 휘익', '던져진 폰이 날아갈 때 (같은 순간)'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsCalmBow.wav', '얌전한 말 흐흥', '처음 건너졌을 때 고개 숙이며'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBuckIdleBlow.wav', '대기: 콧김', '열 마리 모두, 4 ~ 10초 무작위'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBuckIdleShuffle.wav', '대기: 발 고쳐 딛기', '열 마리 모두'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBuckIdleShake.wav', '대기: 고개 털기', '열 마리 모두'),
    ]),
    ('⑥ 성난 뒷발질 새 테이크 넷 — 숨으로 잦아들게', '먼저 것(맨 아래)은 히힝 중간에 끊겼습니다. 새 테이크는 히힝 뒤 거친 숨 두 번으로 끝납니다.', [
        ('g', 'takes/buckend_1.wav', '1번', ''),
        ('g', 'takes/buckend_2.wav', '2번', ''),
        ('g', 'takes/buckend_3.wav', '3번', ''),
        ('g', 'takes/buckend_4.wav', '4번 (게임)', ''),
        ('g', 'takes/buck_1.wav', '먼저 것 (끊김)', ''),
    ]),
    # 12-19 (the user: "확인 했고 남은 사운드"): the rest of the list, C (floors, landings, climbing) and D (the places)
    ('남은 소리 — 바닥 · 착지 · 오르기', '숫자로 고른 테이크입니다. 아직 아무도 들어 보지 않았습니다.', [
        ('g', 'Assets/Resources/PawnRushStepSfx/SandLand0.wav', '조련장 모래에 털썩 1', '0.35초 넘게 떠 있다 모래로 내려올 때'),
        ('g', 'Assets/Resources/PawnRushStepSfx/SandLand1.wav', '조련장 모래에 털썩 2', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/SaddleWalk0.wav', '말 등 · 안장 발소리 1', '출정 나이트 등 · 말 등'),
        ('g', 'Assets/Resources/PawnRushStepSfx/SaddleWalk1.wav', '말 등 · 안장 발소리 2', ''),
        ('g', 'Assets/Resources/KnightStablesSfx/KsClimbTack.wav', '마구 벽 오르기 (반복)', '가죽 끈 삐걱 + 버클 · 짤랑 예고보다 작고 고르게'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsClimbHay.wav', '건초 계단 오르기 (반복, 새로)', '건초 단 · 건초 층계참을 오를 때 — 짚 바스락 + 끈 긁힘'),
        ('g', 'Assets/Resources/PortraitGallerySfx/PgClimbLadder.wav', '사다리 오르기 (반복, 회랑과 같이 씀)', '마방 사다리 · 굴뚝 청소부 사다리'),
        ('g', 'Assets/Resources/PortraitGallerySfx/PgWoodLand0.wav', '판자에 착지 (회랑과 같이 씀)', '다락 판자 · 뚜껑 · 용마루 통로 · 디딤대 · 훈련 나이트 위'),
    ]),
    ('남은 소리 — 공간음', '듣는 사람이 있는 곳에 따라 섞이는 바탕 소리와 제자리 반복음입니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsAisleTone.wav', '마방 통로 바탕', '①'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsLoftTone.wav', '건초 단 · 다락 바탕', '②'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsYardTone.wav', '안마당 · 입구 마당 바탕', '③'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsRoofWind.wav', '동쪽 지붕 바람', '④'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsHighWind.wav', '탑 · 다리 · 문루 높은 바람', '⑤ ⑥'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsDitchWater.wav', '도랑 잔물결', '도랑 세 곳'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsTrough.wav', '물통 물방울', '물통 두 개'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsForgeLoop.wav', '대장간 화덕 · 망치', '대장간 문'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBannerFlap.wav', '깃발 펄럭', '통로 양 끝 · 문루 깃발'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsLantern.wav', '등불 타닥', '문루 등불'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsHornDistant.wav', '먼 나팔 (B1, 새로)', '마구간에 들어온 지 4초 뒤 한 번, 그 뒤 40~60초마다 · 내 화면만'),
    ]),
    ('짚 · 건초 바닥 발소리', '마방 통로 · 다리 지푸라기 · 건초 단 계단 · 받이 단. 걷기 · 달리기는 걸음마다 여섯 개 중 하나, 떨어져 내리면 털썩.', [
        ('g', 'Assets/Resources/PawnRushStepSfx/StrawWalk0.wav', '걷기 1', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/StrawWalk1.wav', '걷기 2', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/StrawRun0.wav', '달리기 1', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/StrawRun1.wav', '달리기 2', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/StrawLand0.wav', '짚에 털썩 1', '0.35초 넘게 떠 있다 내려올 때'),
        ('g', 'Assets/Resources/PawnRushStepSfx/StrawLand1.wav', '짚에 털썩 2', ''),
    ]),
    # 12-19 (the sound doc's decision 2, "짚과 건초를 둘로"): the bales' own steps and landing
    ('건초 단 발소리 (새로)', '건초 단 계단 · 받이 단 · 마방 건초 더미 — 눌린 건초의 탄력 있는 \'푹\'. 위 짚 소리는 이제 마방 통로 · 다리 지푸라기에서만 납니다. 숫자로 고른 테이크입니다.', [
        ('g', 'Assets/Resources/PawnRushStepSfx/HayWalk0.wav', '걷기 1', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/HayWalk1.wav', '걷기 2', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/HayRun0.wav', '달리기 1', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/HayRun1.wav', '달리기 2', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/HayLand0.wav', '건초에 털썩 1', '0.35초 넘게 떠 있다 건초 단에 내려올 때'),
        ('g', 'Assets/Resources/PawnRushStepSfx/HayLand1.wav', '건초에 털썩 2', ''),
    ]),
    # 12-19 (the user: "확인  5번 사운드"): beat ⑤'s clips as the game plays them, and the jingle warning's takes
    ('⑤ 마구를 걷는 벽 — 게임에 넣은 소리', '숫자로 고른 테이크입니다. 마구 하나마다 짤랑(예고) → 0.7초 빠짐 → 장대 휭 → 더미 툭 → 4초 뒤 다시 걸림. 아직 아무도 들어 보지 않았습니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsTackJingle.wav', '방울 · 버클 짤랑 (예고)', '장대 갈고리가 마구를 흔들 때'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsTackLift.wav', '고리에서 빠짐', '0.7초, 마구가 들려 나갈 때'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsTackLetGo.wav', '놓친 폰 휙', '그 마구를 잡고 있다 놓칠 때'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsPoleSwing.wav', '장대 휭', '1.15초, 마구를 달고 돌아갈 때'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsTackHeap.wav', '탁자 더미 툭', '1.65초, 털린 마구가 떨어질 때'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsTackHang.wav', '다시 걸림 찰칵', '4초 뒤 고리에 다시 걸릴 때'),
    ]),
    ('⑤ 짤랑 예고 테이크 넷', '예고 소리라 귀로 골라 주시면 좋습니다.', [
        ('g', 'takes/tack_jingle_1.wav', '짤랑 1번', ''),
        ('g', 'takes/tack_jingle_2.wav', '짤랑 2번', ''),
        ('g', 'takes/tack_jingle_3.wav', '짤랑 3번', ''),
        ('g', 'takes/tack_jingle_4.wav', '짤랑 4번 (게임)', ''),
    ]),
    # 12-19 (the user: "다 확인 4번 진행"): beat ④'s clips as the game plays them, and the bellows warning's takes
    ('④ 대장간 굴뚝 불티 — 게임에 넣은 소리', '숫자로 고른 테이크입니다. 굴뚝마다 풀무가 쌕쌕(예고) → 0.6초 뒤 불티 화악 + 연기 훅. 아직 아무도 들어 보지 않았습니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsBellowsWheeze.wav', '풀무 (예고, 시안 A 3번)', '구멍이 빨갛게 달아오르는 순간'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsSparkGust.wav', '불티 화악', '0.6초 뒤, 3 m 통로를 쓸고 지나감'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsChimneyPuff.wav', '굴뚝 연기 훅', '불티와 같은 순간, 굴뚝 꼭대기'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsSparkHit.wav', '맞은 폰 치익', '불티에 맞은 부위'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsEmberSizzle.wav', '그을린 부위 지글', '맞은 뒤 그 부위를 따라감'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsRoofSlide.wav', '지붕 미끄러짐 (반복음)', '60° 지붕을 미끄러지는 동안'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsGutterThud.wav', '홈통 텅', '지붕 발치 홈통에 닿는 순간'),
    ]),
    # 12-19 (the user: "풀무 썍썍 예고음이 사람 숨소리음 같이 들려"): two new directions, no breath in either
    ('④ 풀무 예고 시안 — 숨소리 없이', '처음 것이 사람 숨소리처럼 들려서 새로 만들었습니다. 게임에는 A 3번을 넣어 두었습니다. 마음에 드는 번호를 알려 주세요.', [
        ('g', 'takes/bellowsv_1.wav', 'A 1번 — 풀무 손잡이: 나무 삐걱 + 바람 + 불', ''),
        ('g', 'takes/bellowsv_2.wav', 'A 2번', ''),
        ('g', 'takes/bellowsv_3.wav', 'A 3번 (지금 게임)', ''),
        ('g', 'takes/bellowsv_4.wav', 'A 4번', ''),
        ('g', 'takes/flarev_1.wav', 'B 1번 — 숯불이 확 일어남: 불길 + 탁탁', ''),
        ('g', 'takes/flarev_2.wav', 'B 2번', ''),
        ('g', 'takes/flarev_3.wav', 'B 3번', ''),
        ('g', 'takes/flarev_4.wav', 'B 4번', ''),
        ('g', 'takes/bellows_wheeze_3.wav', '처음 것 (숨소리 같다고 하신 것)', ''),
    ]),
    ('조련장 모래 발소리', '조련장 둥근 모래 안을 걸으면 사각사각 모래 발소리, 둘레 판석으로 나가면 원래 마른 발소리입니다. 걷기 · 달리기 여섯 개씩 중 둘씩.', [
        ('g', 'Assets/Resources/PawnRushStepSfx/SandWalk0.wav', '걷기 1', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/SandWalk1.wav', '걷기 2', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/SandRun0.wav', '달리기 1', ''),
        ('g', 'Assets/Resources/PawnRushStepSfx/SandRun2.wav', '달리기 2', ''),
    ]),
    # 12-19 (the user, a picture of the loft ramp's water: "물 사운드 넣어줘 ... 그 사운드가 자연스럽게 나게")
    ('내리막 물길 — 물 소리 (반복음)', '물은 늘 흐르므로 네 소리가 계속 납니다. 흐르는 물은 물길에서 듣는 사람과 가장 가까운 곳에서 들려 20 m 물길 전체가 소리 줄처럼 들립니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsFlumeWell.wav', '윗머리 · 솟는 물', '판자 틈에서 물이 계속 솟아 퍼짐'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsFlumeRush.wav', '흘러내리는 얕은 물', '19° 판자를 빠르게 미끄러지는 얇은 물, 잔물결 찰싹'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsFlumeGrate.wav', '아래 격자 · 떨어지는 물', '쇠 격자 사이로 구덩이에 쏟아져 꾸르륵 울림'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsFlumeWade.wav', '발 둘레 물', '물에 서 있는 폰 발 둘레로 물이 갈라지며 철벅 — 들어서면 커지고 나가면 줄어듦'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsFlumeDive.wav', '다이빙 · 철퍽', '물길에 몸을 던져 엎어지는 순간, 빠를수록 크게'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsFlumeSlide.wav', '배로 미끄러져 내려감 (반복음)', '엎드린 채 물을 가르며 미끄러지는 동안, 빠를수록 크고 높게'),
    ]),
    # 12-19 (the user: "L자 말이 ... 뛸 때 착지 할 때 사운드가 마음에 안들어 ... 먼지 효과나 이런 뛸 때 사운드 팡 하는 소리 시안 보여줘")
    ('③ 도약 · 착지 — 시안 A로 바꿈', '"도약 A, 착지 A"로 게임 소리를 바꿨습니다. 맨 앞 두 개가 지금 게임에 들어간 소리, 나머지는 비교용 시안입니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsLeapPush.wav', '게임 · 도약 (시안 A)', '1.0초, 팡 + 모래 · 먼지'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsStomp.wav', '게임 · 착지 (시안 A)', '1.5초, 쾅 + 먼지 고리'),
        ('A', 'takes/leapv_1.wav', '도약 시안 A · 팡 + 모래 폭발', '터지는 발굽 "팡", 모래 · 먼지가 확 퍼지고 짧은 바람'),
        ('B', 'takes/leapv_2.wav', '도약 시안 B · 묵직한 쿵 + 먼지 구름', '깊은 쿵과 돌 깨지는 소리, 두꺼운 먼지가 퍼져 흩어짐'),
        ('C', 'takes/leapv_3.wav', '도약 시안 C · 게임식 펑', '작은 공기포 같은 "펑", 솟는 바람, 모래알이 후두둑'),
        ('A', 'takes/landv_1.wav', '착지 시안 A · 크게 쾅 + 먼지 고리', '땅이 울리는 큰 "쾅", 먼지가 둥글게 퍼지고 모래가 쏟아짐'),
        ('B', 'takes/landv_2.wav', '착지 시안 B · 갑옷 말 와작', '네 발굽이 거의 함께 묵직하게 와작, 마구 철컥, 먼지가 가라앉음'),
        ('C', 'takes/landv_3.wav', '착지 시안 C · 게임식 팡', '낮게 울리는 "팡", 짧은 충격파 바람, 먼지와 자갈이 튐'),
    ]),
    # 12-19 (the user: "확인 3번"): beat ③'s clips and every take of its two warnings
    ('③ L자로 뛰는 나이트 — 게임에 넣은 소리', '숫자로 고른 테이크입니다. 말이 떠난 순간부터 잰 때에 맞춰 납니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsKnightReady.wav', '올라탄 나이트 들썩 (나무 쿵쿵, 말 소리 뺌)', '탄 지 0.4초, 곧 떠남'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsFlagSnap.wav', '깃발 올라가 탁 — 신호음', '0.8초 뒤 도약'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsLeapPush.wav', '발판 박차기', '도약 시작'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsLeapAir.wav', '나는 동안 바람', '3초, 말을 따라감'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsFlagLower.wav', '깃발 내려감', '도약 첫 0.9초'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsStompIncoming.wav', '떨어지는 소리 — 신호음 (바람만, 숨소리 뺌)', '내려앉기 0.8초 전'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsStomp.wav', '내려앉음', '발판에 쿵'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsStomped.wav', '밟힌 폰', '모든 PC에 남'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsStrayBuck.wav', '떠돈 나이트 들썩 (나무 쾅, 히힝 뺌)', '세 번(0.5 · 1.3 · 2.1초)'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsStrayRock.wav', '떠돈 나이트 흔들림 (나무 덜컹, 발굽 뺌)', '서 있는 3초'),
    ]),
    ('③ 신호음 테이크 넷씩', '깃발 · 떨어지는 소리도 귀로 골라 주세요.', [
        ('g', 'takes/flag_snap_1.wav', '깃발 탁 1번', ''),
        ('g', 'takes/flag_snap_2.wav', '깃발 탁 2번', ''),
        ('g', 'takes/flag_snap_3.wav', '깃발 탁 3번', ''),
        ('g', 'takes/flag_snap_4.wav', '깃발 탁 4번', ''),
        ('g', 'takes/stomp_incoming_1.wav', '떨어지는 소리 1번', ''),
        ('g', 'takes/stomp_incoming_2.wav', '떨어지는 소리 2번', ''),
        ('g', 'takes/stomp_incoming_3.wav', '떨어지는 소리 3번', ''),
        ('g', 'takes/stomp_incoming_4.wav', '떨어지는 소리 4번', ''),
    ]),
    # 12-19 (the user: "다음 2번 사운드"): beat ②'s clips as the game plays them, and every take of its three warnings
    ('② 건초 계단 · 다락 — 게임에 넣은 소리', '숫자로 고른 테이크입니다. 아직 아무도 들어 보지 않았습니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsBaleTake.wav', '건초 단 치우기', '일꾼이 맨 아래 단을 들어 옮김 (6 · 7.5 · 9초)'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBaleRaise.wav', '건초 단 들어 올리기 — 신호음', '던지기 전 0.8초 버팀'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBaleFall.wav', '건초 단 날아감', '던진 단이 날아가는 0.6초'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBaleLand.wav', '건초 단 내려앉음', '제자리에 퍽'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBaleHit.wav', '건초에 맞은 폰', '모든 PC에 남'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsLidRattle.wav', '뚜껑 덜컹 — 신호음', '열리기 전 0.6초, 점점 세게'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsLidOpen.wav', '뚜껑 열림', '덜컥 + 경첩'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBroomWindup.wav', '빗자루 당기기 — 신호음', '쓸기 0.3초 전'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBroomSweep.wav', '비질', '한 번 쓸기'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsHayDrop.wav', '구멍으로 떨어지는 건초', '쓸기 끝무렵, 아래 마방으로'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsLidShut.wav', '뚜껑 닫힘', '쿵'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBroomPush.wav', '빗자루에 밀린 폰', '모든 PC에 남'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsHayHeapFall.wav', '건초 더미에 떨어진 폰', '빠를수록 크게'),
    ]),
    ('② 신호음 테이크 넷씩', '신호음은 귀로 고르는 게 좋습니다(소리 목록 6절 5). 마음에 드는 번호를 알려 주세요.', [
        ('g', 'takes/bale_raise_1.wav', '건초 단 들어 올리기 1번', ''),
        ('g', 'takes/bale_raise_2.wav', '건초 단 들어 올리기 2번', ''),
        ('g', 'takes/bale_raise_3.wav', '건초 단 들어 올리기 3번', ''),
        ('g', 'takes/bale_raise_4.wav', '건초 단 들어 올리기 4번', ''),
        ('g', 'takes/lid_rattle_1.wav', '뚜껑 덜컹 1번', ''),
        ('g', 'takes/lid_rattle_2.wav', '뚜껑 덜컹 2번', ''),
        ('g', 'takes/lid_rattle_3.wav', '뚜껑 덜컹 3번', ''),
        ('g', 'takes/lid_rattle_4.wav', '뚜껑 덜컹 4번', ''),
        ('g', 'takes/broom_windup_1.wav', '빗자루 당기기 1번', ''),
        ('g', 'takes/broom_windup_2.wav', '빗자루 당기기 2번', ''),
        ('g', 'takes/broom_windup_3.wav', '빗자루 당기기 3번', ''),
        ('g', 'takes/broom_windup_4.wav', '빗자루 당기기 4번', ''),
    ]),
    # 12-19 (the user: "아 뒷걸음이네 뒷걸음 소리 시안 보여줘 바닥 건초 밟는 소리가 너무 커"): backing drafts with less
    # straw; the share of each one's sound above 3 kHz (the rustle) measured with numpy
    ('뒷걸음 시안', '말이 마방으로 물러나는 3.3초 동안 나는 소리입니다. 괄호 안은 3 kHz 위 바스락 소리의 몫(잰 값)입니다.', [
        ('now', 'Assets/Resources/KnightStablesSfx/KsBackSteps.wav', '지금 게임에 들어간 것 (바스락 41 %)', '짚 위 발굽 걸음 — 바닥 짚 소리가 큼'),
        ('A', 'raw/backv_1.mp3', '시안 A · 다진 흙 (바스락 3 %)', '다진 흙바닥에 둔하고 무거운 발굽 여덟 걸음, 짚 없음'),
        ('B', 'raw/backv_2.mp3', '시안 B · 돌바닥 (바스락 1 %)', '돌 마방 바닥에 또각또각 속 빈 발굽 소리, 짚 없음'),
        ('C', 'raw/backv_3.mp3', '시안 C · 부드럽게 (바스락 9 %)', '흙 위 먹먹하고 낮은 발굽, 짚은 아주 조금'),
    ]),
    # 12-19 (the user: "근데 지푸라기 들리는 소리는 뭐야?" ... "그거 사운드 보여줘봐"): the game's clips with straw in them
    ('짚 소리가 섞인 게임 소리', '지금 게임에 들어 있는 그대로입니다. 짚 바스락이 섞인 것은 이 셋입니다.', [
        ('g', 'Assets/Resources/KnightStablesSfx/KsSnort.wav', '콧김 (1 · 4번 마방)', '뛰쳐나오기 직전 0.9초 — 콧김 끝에 앞발로 짚 긁는 소리'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsLungeHooves.wav', '두 번 도약', '뛰쳐나가는 1.2초 — 발굽 넷 + 짚 튐'),
        ('g', 'Assets/Resources/KnightStablesSfx/KsBackSteps.wav', '뒷걸음', '마방으로 물러나는 3.3초 — 짚 위 발굽 걸음'),
    ]),
    ('콧김', '말이 뛰쳐나오기 전 0.9초 동안 나는 신호음입니다. 마음에 드는 하나를 골라 주세요.', [
        ('now', 'Assets/Resources/KnightStablesSfx/KsSnort.wav', '지금 게임에 들어간 것', '처음 고른 테이크(콧김 + 긁기가 섞임)'),
        ('A', 'raw/snortv_1.mp3', '시안 A · 크고 묵직하게', '큰 말이 빠르게 두 번, 깊고 젖은 콧김'),
        ('B', 'raw/snortv_2.mp3', '시안 B · 성난 수말', '짧고 날카롭게 한 번, 이어 길게 푸르륵'),
        ('C', 'raw/snortv_3.mp3', '시안 C · 또렷한 신호', '짧게 펑펑 두 번, 경고로 잘 들리게'),
    ]),
    ('앞발 긁기', '콧김과 같은 0.9초 안에, 따로 겹쳐 내는 소리입니다.', [
        ('A', 'raw/paw_1.mp3', '시안 A · 짚 위 두 번', '앞발로 짚 깔린 흙바닥을 두 번 끌어 긁기'),
        ('B', 'raw/paw_2.mp3', '시안 B · 나무 바닥 한 번', '무거운 발굽이 건초 흩어진 나무 바닥을 세게 긁고 탁'),
        ('C', 'raw/paw_3.mp3', '시안 C · 빠르게 세 번', '흙과 짚을 차며 리듬 있게 세 번 파기'),
    ]),
]


def load(rel):
    p = os.path.join(ROOT if rel.startswith('Assets') else S, rel)
    d = miniaudio.decode_file(p, output_format=miniaudio.SampleFormat.FLOAT32, nchannels=1, sample_rate=SR)
    return np.frombuffer(d.samples, dtype=np.float32).astype(np.float64)


def trimmed(x):
    n = max(1, int(SR * .005))
    e = np.sqrt(np.convolve(x * x, np.ones(n) / n, mode='same') + 1e-12)
    loud = np.where(e > e.max() * 10 ** (-45 / 20))[0]
    a = max(0, loud[0] - int(.005 * SR))
    b = min(len(x), loud[-1] + int(.06 * SR))
    y = x[a:b].copy()
    f = min(len(y), int(.04 * SR))
    y[-f:] *= np.cos(np.linspace(0, np.pi / 2, f))
    return y * (10 ** (-1 / 20) / max(np.abs(y).max(), 1e-9))


def uri(y):
    buf = io.BytesIO()
    with wave.open(buf, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())
    return 'data:audio/wav;base64,' + base64.b64encode(buf.getvalue()).decode()


def wave_path(y, bars=90):
    k = max(1, len(y) // bars)
    peaks = [float(np.abs(y[i:i + k]).max()) for i in range(0, k * bars, k)][:bars]
    return ''.join(f'<i style="height:{max(4, round(p * 100))}%"></i>' for p in peaks)


cards = []
for title, note, items in GROUPS:
    rows = []
    for key, rel, name, desc in items:
        y = trimmed(load(rel))
        rows.append(f'''<article class="card{' now' if key == 'now' else ''}">
<button class="play" data-src="{uri(y)}" aria-label="{html.escape(name)} 듣기"><span>▶</span></button>
<div class="txt"><h3>{html.escape(name)}</h3><p>{html.escape(desc)}</p><small>{len(y) / SR:.2f}초</small></div>
<div class="wave" aria-hidden="true">{wave_path(y)}</div></article>''')
    cards.append(f'<section><h2>{title}</h2><p class="note">{note}</p><div class="grid">{"".join(rows)}</div></section>')

page = f'''<!DOCTYPE html>
<html lang="ko"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>나이트 마구간 콧김 · 앞발 긁기 시안</title>
<meta name="claude:search" content="A listening page for game sound drafts: horse snort and hoof pawing options for a stable level. Each card plays a short sound effect and shows its waveform, so the listener can compare drafts A, B and C against the clip in the game now.">
<link rel="preconnect" href="https://fonts.googleapis.com"><link href="https://fonts.googleapis.com/css2?family=Gowun+Batang:wght@700&family=Noto+Sans+KR:wght@400;600&display=swap" rel="stylesheet">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#f3e6c4,#21170f);--ink:light-dark(#2b1b0e,#f3e6c4);--wood:light-dark(#6b4423,#3a2716);--card:light-dark(#fbf4e1,#2d2013);--straw:#e0b23c;--acc:#b8361f;--soft:light-dark(#7a6146,#c8b08a)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 "Noto Sans KR",system-ui,sans-serif;overflow-x:clip}}
header{{background:var(--wood);color:#f3e6c4;padding:40px 20px 34px;background-image:repeating-linear-gradient(90deg,transparent 0 118px,rgba(0,0,0,.18) 118px 122px)}}
header div,main{{max-width:1100px;margin:auto}}
h1{{font:700 clamp(32px,6vw,50px)/1.05 "Gowun Batang",serif;margin:0 0 10px}}
header p{{margin:0;max-width:62ch;color:#ead9b4}}
main{{padding:8px 20px 48px}}
h2{{font:700 30px/1.1 "Gowun Batang",serif;margin:34px 0 4px}}
.note{{margin:0 0 16px;color:var(--soft)}}
.grid{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,320px),1fr));gap:14px}}
.card{{display:grid;grid-template-columns:56px minmax(0,1fr);grid-template-rows:auto 58px;gap:10px 14px;background:var(--card);border-radius:14px;padding:16px;border:2px solid transparent}}
.card.now{{border-color:var(--soft);border-style:dashed}}
.card.playing{{border-color:var(--straw)}}
.play{{width:56px;height:56px;border-radius:50%;border:0;background:var(--acc);color:#fff;font-size:20px;cursor:pointer}}
.play:focus-visible{{outline:3px solid var(--straw);outline-offset:3px}}
.now .play{{background:var(--soft)}}
h3{{margin:0;font-size:17px;font-weight:600}}
.txt p{{margin:2px 0;font-size:15px}}
small{{color:var(--soft);font-size:13px}}
.wave{{grid-column:1/-1;display:flex;align-items:center;gap:2px;height:58px}}
.wave i{{flex:1;background:var(--straw);border-radius:2px;opacity:.85}}
footer{{max-width:1100px;margin:auto;padding:0 20px 40px;color:var(--soft);font-size:14px}}
</style></head><body>
<header><div><h1>나이트 마구간 ① · ② · ③ 소리</h1>
<p>맨 위는 내리막 물길 물 소리, 이어서 도약 · 착지(시안 A로 바꿈), ③ 훈련 나이트 소리와 신호음 테이크, 이어서 ② 건초 계단 · 다락 소리와 신호음 테이크, 그 아래는 ① 뒷걸음 시안 셋(A로 넣음), 지금 게임에 들어 있는 짚 소리가 섞인 세 소리와 콧김 · 앞발 긁기 시안입니다. 콧김은 지금 것 · A · B를 마방마다 나눠 넣었고(1 · 4번 지금 것, 2 · 5번 A, 3 · 6번 B), 앞발 긁기는 아직 고르기 전입니다.</p></div></header>
<main>{"".join(cards)}</main>
<footer>ElevenLabs 효과음(eleven_text_to_sound_v3)이고, 앞뒤 무음만 잘랐습니다. 게임에는 고르신 뒤 0.9초에 맞춰 다듬어 넣습니다.</footer>
<script>{{
const a=new Audio();let on=null;
document.querySelectorAll('.play').forEach(b=>b.addEventListener('click',()=>{{
  const c=b.closest('.card');
  if(on===c&&!a.paused){{a.pause();return}}
  document.querySelectorAll('.card').forEach(x=>{{x.classList.remove('playing');x.querySelector('.play span').textContent='▶'}});
  a.src=b.dataset.src;a.play().catch(()=>{{}});on=c;c.classList.add('playing');b.querySelector('span').textContent='❚❚';
}}));
const reset=()=>{{if(on){{on.classList.remove('playing');on.querySelector('.play span').textContent='▶'}}}};
a.addEventListener('ended',reset);a.addEventListener('pause',reset);
}}</script></body></html>'''
open(OUT, 'w', encoding='utf-8').write(page)
print(OUT, len(page) // 1024, 'KB')
