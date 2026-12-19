# 왕실 초상화 회랑 — 소리가 필요한 곳 (R1083, 2026-12-19)

사용자: "왕실 시계탑 초상화 회랑 왕궁 주방도 세션 띄어서 이런 아주 디테일한 상호작용 사운드까지 찾아줘 연무뜰은 아직"(본보기는 [나이트 마구간 소리 목록](PAWN_RUSH_KNIGHT_STABLES_SFX.md)).

- **이 문서는 목록이다.** 소리 파일 · 코드는 아직 없다. 회랑에는 지금 **소리가 하나도 없다**(`PortraitGallery*.cs`에 AudioSource · 효과음 호출 0개).
- 시간은 전부 코드의 값이다: 장치 시계 `PortraitGalleryTimes`(`Assets/Scripts/PawnRush/PortraitGalleryMovers.cs`), 사람이 바꾸는 문 · 시소 · 그림방 `PortraitGalleryState.cs`, 연출 `PortraitGalleryDressing.FxG12.cs`(액자 · 문 · 종 · 회랑지기) · `.FxAir.cs`(시소 · 철망 · 들보 일꾼) · `.FxTop.cs`(그림방 · 덧살), 사람 동작 `.Motion.cs` · `.MotionAir.cs`. 장치 시계를 읽어 내면 모든 PC가 같은 순간에 듣는다(대연회장 · 천문대 방식, 보내는 것 없음). 아래 "초"는 그 장치 주기 안의 초다.
- 크기 기준은 [경기 오디오 0절](PAWN_RUSH_AUDIO.md): 위험 큰 타격 −18 dB · 보통 한 번 −21 · 작은 소리 −24 · 반복음 RMS −30 · 발소리 −26. 공간음은 대연회장 · 마구간처럼 RMS −34 안팎.
- 본보기: [대연회장 소리 설계](PAWN_RUSH_BANQUET_HALL_SFX.md)(R843 · R844), [나이트 마구간 소리 목록](PAWN_RUSH_KNIGHT_STABLES_SFX.md). 소리는 ElevenLabs 테이크를 사용자가 귀로 고른다(코드로 합성한 소리 없음).

## 한눈에

| 갈래 | 수 | 무엇 |
|---|---|---|
| A. 장치 신호음 (1순위) | 9 | 맞기 전에 귀로 알려 주는 소리 — 액자 나르는 발소리 · 문틀 종 · 눈구멍 덮개 열림 · 덮개 닫힘 · 판 끝 맞춤 · 창고 갈고리 · 오르는 철망 걸쇠 · 들보 판 갈고리 · 덧살 손잡이 걸쇠 |
| B. 장치 동작 · 맞음 (2순위) | 39 | 장치가 실제로 움직이고 부딪히는 소리 |
| C. 재질별 발소리 · 착지 · 오르기 (2순위) | 새 발소리 0(있는 나무 `WoodFloor` 표시만) + 착지 1 + 오르기 2 | 회랑 · 현관 · 그림방은 돌(기본), 계단 · 다리 · 판 · 덧살은 나무 / 나무 바닥 털썩 / 나무 사다리 · 쇠 철망 오르기 |
| D. 공간음 · 분위기 (3순위) | 7 | 큰 회랑 · 벽 속 통로 · 그림 창고 · 높은 다리와 천창 · 그림방과 아래 통로 · 회랑지기 등불 · 새 왕 초상화의 사슬 |
| E. 이미 있는 공용 소리 | — | 점프 · 다이빙 · 잡기 · 착지 · 낙하 · 복귀 · 체크포인트 · 돌벽 오르기 · 나무 발소리 — 새로 만들지 않는다 |

- 비트 ⑦(그림 뒤의 문)에는 **판정 전 소리가 없다** — 두 그림은 몸이 테 선을 넘기 전까지 겉모습도 소리도 똑같아야 정답이 새지 않는다(설계서 여덟 질문 1 · 2, PLAN 1-1). 판정이 난 뒤의 소리(찢김 · 열림)는 달라도 된다 — 그때는 이미 보인다.
- **사람 목소리 · 기합은 넣지 않는다**(일꾼 · 회랑지기 · 복원가 · 창고지기 모두 체스 기물, R841 폰 반응도 목소리 없음). 설계서의 '일꾼의 구령("들어!")'은 발소리와 액자 삐걱임(A1)으로 바꾼다.
- **하인은 보이지 않는다**(12-16 사용자 "이 기물은 안 쓸 거야", `Servants = false`). 문을 되미는 것 · 들킨 폰을 내려놓는 것 · 덧살 손잡이는 그대로 일어나므로 **그 물건의 소리만** 낸다(문짝 '쿵' · 손잡이 톱니) — 하인의 발소리 · 숨소리는 없다.

## A. 장치 신호음 — 꼭 필요한 것 (1순위)

판정을 읽는 데 필요한 소리. 벽 속 · 공중이라 화면 밖 장치가 많으니 **음색이 서로 다르게** 잡는다 — 무거운 발과 금박 테 삐걱 · 놋쇠 손종 · 나무 덮개 미끄러짐 · 판 끝 '톡' · 쇠 갈고리 · 쇠 걸쇠 · 나무 판 갈고리 · 톱니 걸쇠.

| # | 파일(안) | 비트 · 장치 | 언제(장치 시계) | 어디 · 거리 | 크기 | 왜 |
|---|---|---|---|---|---|---|
| A1 | `PgFrameCarry` 반복 3초 | ① 빈 액자 9개(길 셋 × 셋) · 길마다 6초에 하나, 길 위상 0 · 2 · 4초(`FrameAt`), 18초 주기 | 액자가 서쪽 창고 문(x −10.6)을 나와 동쪽 거는 자리(x 10.6)에 닿는 17.67초 동안(`FrameX`, 초당 1.2 m) — 일꾼 둘의 무거운 걸음(걸음 클립 `carry_walk`, 한 걸음 약 0.35 m · 초당 약 3.4걸음) + 세워 든 금박 액자의 삐걱 · 흔들림 | 그 액자 가운데 · 2 ~ 16 m(가까운 셋만 켬) | RMS −28 | 액자가 길을 꽉 채운다 — 어느 쪽에서 얼마나 가까이 오는지 귀로. 설계서의 '구령'을 대신하는 예고 |
| A2 | `PgDoorBell` 3초 | ①→② 빙글 도는 초상화 문 · 10초 주기(`ServantEvery`) | 7.0초에 첫 타 — 1초 동안 세게 흔듦(`ServantWarn`), 8.0 ~ 10.0초(하인이 거꾸로 미는 동안) 가볍게 계속, 10.0초 뒤 0.9초 잦아듦(`FxG12` 종 흔들림 `BellOut`과 같음) | 문틀 위 종(`PG door bell model`) · 3 ~ 22 m | −20 | 1초 뒤 문이 거꾸로 돈다. 회랑 쪽 칸에 들어가지 말라는 신호(설계서 '문틀의 작은 종'). 첫 타에 먼지가 떨어지는 순간과 같다 |
| A3 | `PgEyeOpen` 1.2초 | ② 눈구멍 다섯 · 6초 주기, 위상 0 · 3 · 1.5 · 4.5 · 0.75초(`EyeAt`) — 계단 넷(z 51.5 · 55.5 · 59.5 · 63.5) · 사다리 하나(z 69.6) | 5.6 ~ 6.8초(= 다음 주기 −0.4 ~ 0.8초) — 회랑지기가 등불을 들며 몸을 기울이고(`LeanIn` 0.4) 초상화 눈의 덮개를 **'스르륵' 밀어 열어** 0.8초에 **'딸깍'** 끝까지(이때 빛줄기가 켜짐, `EyeWarn`) | 그 눈구멍(통로 쪽) · 2 ~ 14 m | −21 | 0.8초 뒤 빛 안에서 움직이면 들킨다. 계단을 오르며 위를 보는 사이에도 귀로 '딸깍' = 얼음 |
| A4 | `PgEyeShut` 0.3초 | ② 같은 눈 다섯 | 2.8초(빛 2초 `EyeLit`이 끝남) — 덮개가 닫히는 짧은 '탁' | 그 눈구멍 · 2 ~ 14 m | −24 | '이제 움직여도 된다'. 다음 눈이 엇갈려 곧 열리니 탁 → 다음 딸깍 사이가 오를 시간 |
| A5 | `PgPlankEven` 0.2초 × 2 | ③ 시소 판자(10.4 m, 12°까지) | 판 끝이 고정 판과 0.6 m 안으로 **들어올 때 '톡'(낮게) · 나갈 때 '틱'(높게)** — 기울기 6.6°를 지나는 순간. 복원가 혼자일 때 들어옴 약 4.8 · 17.7초, 나감 약 10.6 · 23.5초(25.8초 주기 `SeeCycle`), 사람이 타면 그만큼 바뀜(동기된 기울기를 모든 PC가 읽음) | 그 판 끝 · 3 ~ 18 m | −26 | 설계서에 없는 귀 신호(정할 것 7). 오르내릴 수 있는 창이 열리고 닫히는 때 — 판 끝이 발밑이라 눈으로 재기 어렵다 |
| A6 | `PgHookCatch` 0.4초 | ④ 닫는 철망 둘 · 12초 주기, 위상 0 · 4초(`GateAt`) | 3.7초(철망 0) · 7.7초(철망 1) — 창고지기의 갈고리 장대가 철망 대차에 **'철컥'** 걸림(나오기 0.3초 전, 창고지기 `pull` 시작) | 그 철망 대차 · 2 ~ 16 m | −21 | 설계서 '예고는 갈고리가 레일에 걸리는 소리'. 이어서 2초 동안 굴러 나와 통로를 막는다(B18) |
| A7 | `PgRackLatch` 0.4초 | ④ 오르는 철망(단 앞면 z 94.9) · 14초 주기 | 7.4초 — 철망 칸 안의 걸쇠가 풀리는 쇠 '딸깍 · 덜컥'(들어가기 0.6초 전. 8.0초부터 들어가며 매달린 폰을 긁어 떨굼) | 오르는 철망 위 레일 · 2 ~ 14 m | −22 | 그림 예고가 없는 자리(창고지기는 닫는 철망만 다룬다). 철망에 매달려 위를 보는 사람에게 |
| A8 | `PgBoardGrip` 0.6초 | ⑤ 들보 판 14장 · 일꾼 조 셋, 조마다 2.5초에 판 하나(`BoardStep`), 조 위상 0 · 11.67 · 23.33초(35초 주기 `GapCycle`) | 한 판의 0 ~ 0.6초(`BoardWarn`) — 갈고리 장대가 판 가장자리를 밑에서 **'탁'** 물고 판이 브래킷에서 한 번 덜컥 | 잡힌 판 · 2 ~ 18 m | −22 | 0.6초 뒤 그 판이 들린다 — 위에 서 있으면 14 m 아래. 판이 붉게 물드는 예고(`PortraitGalleryWarnLook`)와 같은 순간 |
| A9 | `PgLouverWind` 0.5초 | ⑥ 덧살 21장 · 6초마다 띠 하나(`BandEvery`) | 5.5 ~ 6.0초 — 동쪽 끝 손잡이 톱니가 감기는 '끼리릭' → 6.0초(= 0초)에 걸쇠 **'철컥'**, 동쪽 첫 살이 눕기 시작 | 천창 통로 동쪽 끝 손잡이(`PG louver crank`) · 3 ~ 20 m | −22 | 설계서 '예고는 손잡이가 돌아가는 소리'. 동쪽 끝에서 기다리다 새 띠에 오르는 때 |

## B. 장치 동작 · 맞는 소리 (2순위)

### B-① 빈 액자 나르기 (회랑 바닥 작업장)

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B1 | `PgFrameBump` 0.5초 | 액자에 몸이 닿음: 금박 테 '덜컥' + 나무 기둥 '퉁' + 일꾼이 휘청이는 발 끌림 | 폰이 액자에 처음 닿은 순간(`FxG12` 움찔 `joltAt` — 모든 PC가 제 화면의 폰으로, 0.4초에 한 번) | 그 액자 · 2 ~ 16 m | −22 |
| B2 | `PgFrameShove` 0.4초 | 마주 오는 액자가 길에 선 폰을 뒤로 밀어냄: 둔탁한 나무 '툭' + 나무 장난감 밀림 | 밀린 순간(일꾼은 멈추지 않는다 — 방장 판정이면 맞은 소리 길, 아래 5절) | 밀린 폰 · 2 ~ 16 m | −21 |
| B3 | `PgFrameHang` 0.3초 | 액자가 동쪽 벽 거는 자리 브래킷에 닿는 가벼운 '탁'(0.33초 뒤 다시 서쪽 창고에서 나온다) | 17.67초(`FrameSpan`) — 길마다 6초에 하나 | 동쪽 거는 자리(x 10.6) · 2 ~ 12 m | −28 |

### B-①→② 빙글 도는 초상화 문

문은 사람이 미는 상태(`RevolvingDoor`, 2바이트로 모든 PC에 같음) + 10초마다 하인. 한 사람 ¼바퀴 2.0초 · 둘 1.3 · 셋 1.0초(`DoorTurn`).

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B4 | `PgDoorTurn` 반복 4초 | 날개 넷이 도는 동안: 무거운 축의 낮은 삐걱 + 날개 끝 펠트가 돌 바닥 고리를 쓰는 '스으' + 초상화 테 떨림 | 돌아가는 동안, 크기 × 도는 빠르기(초당 90°에 1 — 셋이 밀 때. 혼자 미는 초당 45°는 0.5). 모든 PC가 보이는 문의 각도에서(`FxG12`가 이미 각도 변화로 떨림 · 먼지를 냄) | 문 축 · 3 ~ 22 m | RMS −27 |
| B5 | `PgDoorSettle` 0.4초 | 아무도 밀지 않아 가까운 ¼에 멈춤: 멈춤쇠에 '쿵' + 짧은 걸쇠 '딸깍' | 멈춘 순간(초당 30°로 가까운 ¼로 가 섬, `settle`) | 문 축 · 3 ~ 18 m | −24 |
| B6 | `PgDoorShove` 0.5초 | 하인이 통로 쪽에서 날개를 거꾸로 '쿵' 밀어붙임(하인은 안 보임 — 문짝 소리만) + 축이 거꾸로 걸리는 삐걱 | 8.0초(`ServantEvery − ServantTurn`) | 통로 쪽 날개 · 3 ~ 20 m | −21 |
| B7 | `PgDoorDark` 0.4초 | 되밀려 어두운 칸에 갇힘: 날개가 벽감 벽에 닿는 먹먹한 '퉁' | 하인이 이겨 ¼ 거꾸로 돈 끝(10.0초 무렵, 문이 그 자리에 선 순간) | 문 축 · 2 ~ 12 m | −26 |

### B-② 눈구멍의 회랑지기 (동쪽 벽 속 하인 계단)

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B8 | `PgCaughtRattle` 0.9초 | 들킴: 회랑지기가 흔드는 나무 딱따기(야경꾼 래틀) '드르륵' — 설계서의 '종을 친다'를 문틀 종과 헷갈리지 않는 음색으로(정할 것 3) | 들킨 폰이 계단 밑(사다리면 사다리 밑)에 옮겨진 순간 — 모든 PC가 그 폰이 몇 m를 한 번에 옮겨진 것을 보고(`FxG12.Caught`, 회랑지기가 움찔하는 같은 순간) | 그 눈구멍 · 3 ~ 24 m | −19 |
| B9 | `PgSetDown` 0.5초 | 내려놓인 폰: 나무 바닥에 '털썩' + 붉은 불티가 튀는 작은 '파삭'(그 순간의 바닥 먼지 · 불티 효과) | B8과 같은 순간, 2초 눕는 동안(`CarryDown`) | 내려놓인 자리 · 2 ~ 16 m | −22 |
| B10 | `PgKeeperLantern` 0.4초 | 회랑지기가 등불을 내리며 몸을 펴는 손잡이 삐걱 | 2.8 ~ 3.4초(`LeanOut` 0.6) | 그 회랑지기(회랑 쪽) · 2 ~ 10 m | −30 |

### B-③ 물감통 시소 비계 (9.5 m)

복원가(무게 3)가 25.8초 주기: 동쪽 끝 0 ~ 2.5초 → 서쪽으로 걸음 2.5 ~ 12.9 → 서쪽 끝 12.9 ~ 15.4 → 동쪽으로 15.4 ~ 25.8(무게의 자리, `Restorer`). 그림 속 그녀는 끝에서 0.5 m 안에 서서 멈춤이 앞뒤로 0.5초씩 길다(`RestorerInset`, 멈춤 3.5초 — 동쪽 25.3 ~ 3.0, 서쪽 12.4 ~ 15.9초). 판은 무거운 쪽으로 초당 6°, 혼자 걸을 때 약 초당 2.3°.

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B11 | `PgPlankCreak` 반복 4초 | 기우는 동안 받침 축 · 판자의 긴 삐걱 | 판이 기우는 동안, 크기 × 기우는 빠르기(초당 6°에 1, 혼자 걸을 땐 약 0.4) — 모든 PC가 동기된 기울기에서 | 비계탑 받침(x 0) · 3 ~ 20 m | RMS −29 |
| B12 | `PgPlankJolt` 0.5초 | 판이 멈추거나 되돌 때 '덜컹' + 받침 축 먼지 | `FxAir` 덜컹과 같은 순간 — 초당 1.5° 넘게 기울다 멈추거나 거꾸로 갈 때, 0.6초에 한 번 | 비계탑 받침 · 3 ~ 22 m | −21 |
| B13 | `PgPaintSlosh` 0.6초 | 물감통 둘이 출렁이며 물감이 튀는 '철벅'(물감 방울 효과와 같은 순간) | B12와 같은 순간 | 판 양 끝의 물감통(노랑 동쪽 · 파랑 서쪽) · 2 ~ 14 m | −25 |
| B14 | `PgRestorerSteps` 반복 2초 | 판 위 복원가의 걸음: 부드러운 신발 '톡톡' + 판자 휘는 삐걱(무게가 옮겨 가는 소리) | 걷는 동안(3.0 ~ 12.4초 · 15.9 ~ 25.3초), 걸음 클립과 같은 박자(초당 1 m) | 복원가 · 2 ~ 12 m | −28 |
| B15 | `PgBrushDip` 0.5초 | 붓을 물감통에 담그는 '철퍽' | 끝에 멈춰 선 첫 순간(25.3초 · 12.4초) | 그 끝의 물감통 · 2 ~ 10 m | −28 |
| B16 | `PgBrushStroke` 반복 2초 | 이젤의 작업 캔버스에 붓질 '슥 · 슥' | 멈춰 칠하는 3.5초 동안(`paint_stop`) | 그 끝 · 2 ~ 10 m | −30 |
| B17 | `PgRestorerBump` 0.4초 | 복원가 몸(콜라이더)에 부딪힘: 두꺼운 앞치마 '퍽' + 물감 묻은 천 스침 | 폰이 그녀 몸 상자에 처음 닿은 순간(각 PC가 제 화면, 0.5초에 한 번) | 복원가 · 2 ~ 14 m | −23 |

- 판에서 밀려 떨어지면 공용 낙하 · 복귀(9.5 m, 8 m 규칙).

### B-④ 그림 걸이 철망 (서쪽 벽 속 그림 창고)

닫는 철망 0: 들어가 있음 0 ~ 4초 → 나옴 4 ~ 6 → 통로를 막고 6 ~ 10 → 들어감 10 ~ 12(12초 주기). 철망 1은 4초 늦게(나옴 8 ~ 10, 막음 10 ~ 2, 들어감 2 ~ 4). 오르는 철망: 나와 있음 0 ~ 8 → 들어감 8 ~ 10 → 들어가 있음 10 ~ 12 → 나옴 12 ~ 14(14초 주기).

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B18 | `PgRackRoll` 반복 2초 | 천장 레일 위 대차 바퀴가 구르는 쇠 '드르르' + 바퀴 끽끽(불티 효과) + 철망에 걸린 그림 액자들이 철망에 부딪는 달그락 | 철망이 움직이는 2초마다(닫는 철망 0: 4 ~ 6 · 10 ~ 12초, 1: 8 ~ 10 · 2 ~ 4초, 오르는 철망: 8 ~ 10 · 12 ~ 14초) | 그 철망 위 레일 · 3 ~ 20 m | RMS −27 |
| B19 | `PgRackStop` 0.8초 | 끝에 닿아 멈춤: 쇠 '철컹' + 불티 터짐 + 철망판이 레일에서 흔들리다 잦아드는 삐걱(`FxAir`의 흔들림 0.7초) | 닫는 철망 0: 6.0 · 12.0초, 1: 10.0 · 4.0초, 오르는 철망: 10.0 · 0.0초 | 그 철망 · 3 ~ 22 m | −21 |
| B20 | `PgHookPush` 0.4초 | 창고지기가 갈고리 장대로 철망을 밀어 넣으며 갈고리가 빠지는 '탕' | 닫는 철망 0: 9.7초, 1: 1.7초(창고지기 `push` 시작) | 그 대차 · 2 ~ 14 m | −25 |
| B21 | `PgRackSqueeze` 0.4초 | 닫히는 틈에 있던 폰이 통로로 밀려 나옴: 철망 '철렁' + 몸 '툭'(누르지 않는다) | 닫히는 2초의 끝 무렵 밀린 순간(`HangingRack.Squeeze`, 방장 판정 → 맞은 소리 길) | 밀린 폰 · 2 ~ 16 m | −21 |
| B22 | `PgRackFootScrape` 반복 2초 | 오르는 철망의 아랫단이 단 앞면 돌을 긁는 '끼이익' + 불티 · 모래(`FxAir` 발 불티) | 오르는 철망이 움직이는 동안(8 ~ 10 · 12 ~ 14초) | 오르는 철망 발치 · 2 ~ 14 m | RMS −30 |
| B23 | `PgRackScrapeOff` 0.5초 | 들어가는 철망에 매달린 폰이 철망 칸 벽 모서리에 긁혀 손을 놓침: 쇠그물이 돌 모서리를 긁는 '찌익' + 손 미끄러짐(3.5 m 아래 창고 바닥은 공용 착지 · C1) | 8 ~ 10초 중 긁힌 순간(`RampartShake.Off`, 방장 판정 → 맞은 소리 길) | 그 폰 · 2 ~ 16 m | −21 |

### B-⑤ 옮겨 까는 발판 (액자 들보 14 m)

한 판에 2.5초: 잡음 0 ~ 0.6(A8) → 듦 0.6 ~ 1.1 → 넘김 1.1 ~ 1.9 → 깖 1.9 ~ 2.5. 조 셋이 11.67초씩 엇갈려 판 소리는 약 0.8초마다 어딘가에서 난다 — 작게.

| # | 파일(안) | 무엇 | 언제(조의 한 판 안) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B24 | `PgBoardLift` 0.5초 | 판이 브래킷에서 비틀려 뽑힘: 나무 '끼익 · 뚝' + 쇠띠 덜컥 + 나무 부스러기 튐(먼지 · 부스러기 효과와 같은 순간) | 0.6초 | 들린 판 · 3 ~ 20 m | −21 |
| B25 | `PgBoardTip` 0.4초 | 들린 판 위에 있던 폰이 들보 밖으로 기울어 떨어짐: 판 끝 '툭' + 몸 미끄러짐(14 m 낙하는 공용 낙하) | 0.6초, 그 판에 폰이 있을 때(`BeamBoards.Tip`, 방장 판정 → 맞은 소리 길) | 그 폰 · 3 ~ 22 m | −19 |
| B26 | `PgBoardSwing` 0.8초 | 판이 장대에 걸려 틈 위로 넘어감: 넓은 판이 공기를 가르는 낮은 '휘웅' + 요람 쇠사슬 삐걱 | 1.1 ~ 1.9초 | 넘어가는 판 · 3 ~ 18 m | −27 |
| B27 | `PgBoardLay` 0.5초 | 판이 틈에 '쿵' 내려앉음 + 쇠띠 '창' + 먼지(효과 `Laid`와 같은 순간) | 2.48초 | 깔린 자리 · 3 ~ 22 m | −21 |
| B28 | `PgCradleGlide` 0.6초 | 일꾼 요람이 들보 옆 레일을 따라 다음 판으로 미끄러짐: 쇠바퀴 '드르륵' | 1.9 ~ 2.5초 | 그 조의 요람 · 3 ~ 16 m | −29 |
| B29 | `PgCradleSway` 1.4초 | 판을 깐 뒤 요람이 흔들리며 사슬 · 매단 쇠가 삐걱 · 짤랑(`FxAir` 흔들림 3초 중 처음) | 2.48초 | 그 조의 요람 · 2 ~ 12 m | −30 |
| B30 | `PgSpareStack` 0.5초 | 맨 동쪽 판을 동쪽 단의 여분 판 더미에 '턱' 얹음 · 맨 서쪽 빈 자리에 서쪽 더미의 판을 깖 | 조의 첫 판(step 0)이 사라지는 1.1초 | 동쪽 단 여분 판 더미 · 3 ~ 16 m | −27 |

### B-⑥ 빛 가림 덧살 (천창 통로 18.5 m)

띠 하나(누운 살 넷 · 4 m)가 초당 2 m로 서쪽으로. 살 i(동쪽 끝 0)는 띠가 생긴 지 약 0.25 + 0.5 i초에 다 눕고(0.4초 돌기 `SlatTurn`), 2.2초 뒤 다시 선다. 마지막 살(21번째)은 약 10.2초에 눕는다. 띠 둘이 늘 겹쳐 손잡이는 쉬지 않는다.

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B31 | `PgSlatFlat` 0.15초 × 4 | 살이 다 누워 받침에 닿는 나무 '탁' — 띠를 따라 서쪽으로 흐르는 '탁 · 탁 · 탁'(약 0.5초마다) | 살마다 다 누운 순간(`Slat` 값이 1이 될 때) | 그 살 · 2 ~ 16 m | −27 |
| B32 | `PgSlatStand` 0.15초 × 4 | 살이 다시 서며 위 멈춤에 닿는 가벼운 '톡'(더 높고 작게) — 띠 뒤가 닫히는 소리 | 살마다 다시 선 순간(0이 될 때) | 그 살 · 2 ~ 14 m | −30 |
| B33 | `PgCrankGears` 반복 4초 | 동쪽 끝 손잡이 · 톱니 · 연결 막대가 쉬지 않고 도는 나무 · 쇠 '딸깍딸깍'(하인은 안 보임) | 늘(`LouversFx.Turning`) | 손잡이 · 2 ~ 14 m | RMS −32 |

- 선 살 사이로 떨어지면 공용 낙하 · 복귀(18.5 m).

### B-⑦ 그림 뒤의 문 (끝 발코니 그림방 다섯 칸)

판정 뒤 상태(`PortraitRooms` 문 열림 · 캔버스 찢김, 2바이트로 모든 PC에 같음)를 `PortraitRoomsFx`가 모든 PC에서 같은 순간에 그린다 — 소리도 그 순간에. 찢김 · 열림은 칸마다 **판에 한 번**이다(그 뒤로 오는 사람은 이미 찢긴 구멍으로 떨어지거나 열린 문으로 지난다).

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B34 | `PgCanvasTear` 0.8초 | 캔버스가 0.24초 부풀어 팽팽해지는 '푹' → 아마천이 찢어지는 긴 '찌이익' + 금박 테 덜컹(테 흔들림 0.8초) | 그 칸의 찢김이 처음 켜진 순간(`Tear`, 부풂 `Belly` 0.24초 뒤 찢김) | 그 그림 · 3 ~ 24 m | −18 |
| B35 | `PgBoxFloorDrop` 0.6초 | 그림 뒤 상자 바닥이 앞 경첩에서 떨어져 78°로 매달림: 나무 '덜컹' + 되튐 '쾅'(`EaseOutBack`) | 0.24 ~ 0.79초(`FloorDrop`) | 그 상자 · 3 ~ 20 m | −20 |
| B36 | `PgShredsFall` 3초 | 찢긴 그림 조각 · 실이 펄럭이며 3.5 m 아래 통로 판자에 내려앉는 종이 바스락 | 찢긴 뒤 3 ~ 4초(조각 수명 3.2 ~ 4.2초) | 그 칸 아래 하인 통로 · 2 ~ 10 m | −32 |
| B37 | `PgChuteSlide` 1.4초 | 폰이 기운 상자 바닥 · 3.5 m 미끄럼판을 미끄러져 내려감: 나무 판 '드르르륵' | 폰이 찢긴 칸에 떨어질 때마다(처음 찢은 사람 · 뒤에 같은 구멍에 들어간 사람 모두, 각 PC가 제 화면) | 그 폰 · 2 ~ 16 m | −23 |
| B38 | `PgChuteLand` 0.4초 | 아래 하인 통로의 거친 판자에 '쿵'(넘어지지 않는 높이) | 미끄럼판 끝에 닿은 순간 | 그 폰 · 2 ~ 14 m | −22 |
| B39 | `PgHiddenDoor` 1.1초 | 숨은 문: 초상화가 경첩 쪽으로 0.28초 '딸깍 · 삐걱' 들어가고 뒤 문짝이 다음 칸으로 활짝 열려 멈춤쇠에 '톡'(`LeafSwing` 1.1초, 끝에 살짝 되튐) | 그 칸의 문 열림이 처음 켜진 순간 | 그 문 · 3 ~ 22 m | −21 |

- 뚜껑문은 뚜껑 없는 구멍이다(사다리로 올라옴) — 따로 소리 없음. 사다리는 C3.
- **판정 전에는 아무 소리도 없다.** 그림을 밀거나 몸을 들이밀어도 두 그림 모두 소리가 나지 않아야 한다(위 '한눈에').

## C. 재질별 발소리 · 착지 · 오르기

공용 발소리 `PawnRushStepSfx`(`Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushStepSfx.cs`)는 엉덩이 밑 바닥 콜라이더의 표시로 재질을 고른다. 있는 재질은 **기본(마른 걸음) · 물(`WetFloor`) · 유리(`GlassFloor`) · 나무(`WoodFloor` — 튜토리얼 외나무다리의 속 빈 나무 '통') · 초콜릿(`ChocolateFloor`)** 다섯. 회랑 바닥에는 아직 표시가 하나도 없다(전부 기본 걸음).

**회랑은 새 발소리 재질이 꼭 필요하지 않다** — 보이는 바닥이 돌 아니면 나무다. 돌은 기본, 나무는 `WoodFloor` 표시만 붙이면 된다.

### C-1. 걷는 바닥과 재질 (모든 걷는 면)

| 자리(조각 이름) | 보이는 바닥(모델) | 발소리 | 새로? |
|---|---|---|---|
| 현관 `PG foyer floor` · 회랑 바닥 `PG gallery floor`(①과 문 앞) | 크림 · 회색 1 m 바둑판 광낸 돌 + 금줄(`pg_g8_floor`), 현관 카펫(`PG foyer carpet` — 그림, 충돌 없음) | 기본(마른 돌) | 그대로. 카펫은 콜라이더가 없어 돌 소리가 난다(8 m 짧음 — 그대로 권함) |
| 회전문 바닥 고리(`pg_door_floor`) | 돌 고리 | 기본 | 그대로 |
| 하인 통로 아래 9 m(z 40 ~ 49) | 짙은 호두나무 판자(`PG passage floor foot`) — **콜라이더는 회랑 바닥(`PG gallery floor`) 그대로** | 나무가 맞음 | 회랑 바닥에 표시를 붙이면 회랑 전체가 나무가 됨 → 얇은 표시 상자를 따로 깔거나 그대로(정할 것 5) |
| 하인 계단 `PG servants' stair` · 계단 층계참 `PG stair landing` · 다리 문턱 `PG bridge doorstep E` · `… E ledge` | 나무 계단(챌판 · 둥근 코, `pg_g2_passage`) · 호두나무 판자 | 나무 | `WoodFloor` 표시만 |
| 비계 다리 고정 판 `PG scaffold boards` · 시소 판자 `PG seesaw plank board` | 비계 판자(`pg_g3_scaffold`) · 움직이는 판자 | 나무(속 빈 판 — 외나무다리 소리 그대로 어울림) | `WoodFloor` 표시만 |
| 창고 문턱 `PG bridge doorstep W` · `… W ledge` · 오르막 `PG store ramp` · 14 m 단 `PG store landing (14 m)` · `PG beam doorstep W ledge` | 꿀색 판자 통로 · 쇠 모서리판(`pg_g4_store` · `pg_g4_ledges`) | 나무 | `WoodFloor` 표시만 |
| 들보 판 `PG beam board 1 ~ 14` | 굵은 꿀색 판자 셋 + 리벳 쇠띠(`pg_g5_beam_board`) | 나무 | `WoodFloor` 표시만(14장 모두 — 판이 켜지고 꺼져도 표시는 그대로) |
| 동쪽 위층 `PG east upper floor` · 경사로 `PG east upper ramp` · `PG beam doorstep E ledge` · `PG skylight doorstep E` · `… E ledge` | 꿀색 판자(`pg_g5` 위층) | 나무 | `WoodFloor` 표시만 |
| 덧살 바닥 `PG louver floor 1 ~ 21` | 판자 셋 짜리 살, 끝에 쇠(`pg_g6_louvers`) | 나무 | `WoodFloor` 표시만 |
| 서쪽 턱 `PG skylight doorstep W ledge` · 서쪽 층계참 `PG west landing` | 판자 턱(`pg_g6_doorstep_W`) · 돌 판(`pg_g7_landing`) | 턱은 나무 · 층계참은 기본 | 턱만 표시 |
| 발코니 앞마루 `PG balcony apron` · 그림방 바닥 `PG portrait room 1 ~ 4 floor` · 출구 바닥 `PG exit floor` | 크림 돌 1 m 판(`pg_g7_floors`) | 기본 | 그대로 |
| 그림 상자 바닥 `PG portrait box floor`(그림을 지나는 0.85 m) | 상자 바닥 판(`pg_g7_box_floor`) | 나무 | 표시만(찢긴 칸은 바닥이 빠짐) |
| 아래 하인 통로 `PG servants' way floor` | 거친 판자(`pg_g7_way`) | 나무 | 표시만 |
| 철망 칸 바닥 `PG rack bay floor` | 판자 — 걷는 길 아님 | — | — |

발소리 테이크 수: **새로 0**. 원하면 나중에 실내 판자를 '속 빈 다리'와 다르게 — 계단 · 통로 · 위층의 단단한 마루용 `BoardWalk/Run` 6개씩(정할 것 5).

### C-2. 착지 · 털썩 — 재질별

공용 착지 '톡'(`CourseLandLight`) · '털썩'(`CourseLandFlop`)은 재질을 안 가린다. 회랑에서 떨어지는 곳은 높은 다리 셋(9.5 · 14 · 18.5 m — 8 m 규칙으로 닿기 전에 복귀, 착지 없음)과 벽 속의 3.5 m 남짓 몇 곳이다.

| # | 파일(안) | 어디 | 무엇 |
|---|---|---|---|
| C1 | `WoodLand0 ~ 2` | 철망에서 긁혀 떨어진 창고 판자(3.5 m) · 닫힌 철망을 넘다 떨어짐(3.6 m) · 사다리에서 떨어진 계단 층계참 · 위층 판자(3.5 m) | 판자 바닥에 '쿵' + 판 울림. 미끄럼판 끝은 B38 하나만. 마구간 다락(C 나무)과 같이 쓸 수 있음 |

### C-3. 오르기 — 재질별

공용 벽타기 반복음 `sfx_climb_loop`(R1020)은 '돌벽을 오르는 손 톡톡'이다. 회랑에서 오르는 것은 돌벽이 아니다(돌 면은 모두 못 잡는 면):

| # | 파일(안) | 어디 | 무엇 |
|---|---|---|---|
| C2 | `ClimbLadder` 반복 3초 | 계단 위 사다리 `PG stair ladder`(3.5 m, 눈구멍 하나) · 위층 사다리 `PG upper ladder`(3.5 m) · 그림방 아래 통로 사다리 `PG servants' way ladder 1 ~ 5`(뚜껑 구멍으로) | 나무 사다리 가로대를 잡고 오르는 '톡 톡' + 삐걱. **마구간 `KsClimbLadder`와 같은 소리 — 공용 하나로**(정할 것 6). 사다리에 매달려 멈추면(빛 피하기) 반복음이 멈춤 — 골반 속도 규칙 그대로 |
| C3 | `PgClimbMesh` 반복 3초 | 오르는 철망 `PG climbing rack mesh` · `… bar`(3.5 m, 14 m 단으로 가는 단 하나의 길) · 닫힌 철망 `PG rack mesh` 넘기(3.6 m) | 쇠그물을 손발로 잡는 '찰랑 · 칭' + 그물 흔들림 + 걸린 그림 테가 그물에 '달그락'. A7 걸쇠 · B19 철컹보다 작고 고르게 |

## D. 공간음 · 분위기 (3순위)

구간 안에서만(`SectionSoundGate`), 카메라가 있는 곳에 따라 섞는다. 사람 목소리 없음.

| # | 파일(안) | 어디 | 무엇 | 크기 |
|---|---|---|---|---|
| D1 | `PgHallTone` 반복 15초 | 회랑 바닥 · 현관(①, 문 앞) — 폭 20 · 길이 152 · 천장 24 m의 큰 돌 방 | 새 왕의 초상화를 거는 날 아침: 멀리 액자 고리를 박는 망치 '똑 똑' · 궤짝 뚜껑 여는 쇠지레 삐걱 · 대패질 · 먼 돌바닥 발소리, 긴 돌 울림 | RMS −34 |
| D2 | `PgPassageTone` 반복 12초 | 동쪽 벽 속 하인 통로(②) · 동쪽 위층(숨 돌림) | 좁은 목조 · 회반죽 통로: 들보 삐걱 · 벽 너머로 먹먹한 회랑 소리 · 아주 작은 등불 쉿 소리 | RMS −34 |
| D3 | `PgStoreTone` 반복 12초 | 서쪽 벽 속 그림 창고(④) | 먼지 낀 창고: 철망판들이 레일에서 가끔 '똑' · 캔버스 천 스침 · 쇠 레일 식는 소리 | RMS −34 |
| D4 | `PgHighAir` 반복 12초 | 비계 다리 · 액자 들보 · 천창 통로(9.5 · 14 · 18.5 m) | 높은 회랑의 빈 공기 · 천창 유리에 스치는 바람 · 아래 무리와 일꾼 소리가 멀리 · 덧살 나무 바스락 | RMS −34 |
| D5 | `PgRoomsTone` 반복 10초 | 끝 발코니 · 그림방 다섯 칸 · 아래 하인 통로 | 작은 호두나무 방들: 조용하고 먹먹함 · 바닥 밑 통로의 바람 · 출구 쪽 하늘에서 드는 바람 | RMS −36 |
| D6 | `PgLantern` 반복 4초 | 회랑지기 등불 다섯(`PG keeper's lamp`, 코드 불빛 `PortraitGalleryLighting.Lanterns`) | 작은 기름 등불 불꽃 타닥 · 손잡이 쇠고리 짤랑 | 3D 1 ~ 6 m, RMS −38 |
| D7 | `PgKingChains` 반복 8초 | 들보 밑에 사슬로 매달린 새 왕의 초상화(`PG the new king's portrait`) | 큰 금 액자가 천천히 흔들리는 사슬 삐걱 · 쇠고리 '찰칵' | 3D 3 ~ 20 m, RMS −34 |

## E. 이미 있는 공용 소리 — 새로 만들지 않는다

| 무엇 | 소리 | 회랑에서 나는 곳 |
|---|---|---|
| 점프 '퐁' · 다이빙 '휙' · 잡기 '햡' · 모서리 잡기 · 잡힌 폰 '뿍' · 연타 | `PawnRushSkillSfx` | ① 액자 구멍 다이빙, ①→② 날개 잡기(우클릭), ⑤ 틈 뛰어넘기, 밀치기 · 룩 사슬 |
| 착지 '톡' · '털썩' | `CourseLandLight` · `CourseLandFlop` | 모든 바닥(C1을 만들면 벽 속 판자 바닥만 나무 소리로) |
| 기본 발소리 | `PawnRushStepSfx` Walk · Run | 회랑 · 현관 · 그림방 · 서쪽 층계참의 돌 |
| 나무 발소리 | `PawnRushStepSfx` `WoodWalk0` · `WoodRun0`(튜토리얼 외나무다리) | C-1의 나무 바닥 전부(표시만 붙이면) |
| 벽타기 반복음 | `sfx_climb_loop` | 지금은 사다리 · 철망에도 이 돌벽 소리가 남(C-3을 만들면 갈음) |
| 낙하 '휘익' · 복귀 차임 | `sfx_fall` · `sfx_respawn` | 비계 다리(9.5 m) · 들보(14 m) · 덧살(18.5 m)에서 떨어짐(`FallDistanceRespawn` · `PG kill volume (deep)`) |
| 체크포인트 · 출발 · 경기 음악 | `sfx_checkpoint` · `sfx_start_go` · `PawnRushRoundMusic` | 구간 공통(체크포인트 여덟) |
| 맞은 소리를 모든 PC로 보내는 길 | `YardKit.ReportHit` → `HitGiven` → `Gameplay.CourseHitSound`(마차뜰 R686 소리 9, `SkillFxKind.CourseHit`) | 눈구멍 들킴은 이미 `ReportHit`를 부른다. 나머지는 아래 5절 |
| 밀어 여는 문의 반복음(참고) | 마차뜰 최종 성문 `GatePush`(§16, 속도 비율로 크기) | 같은 '잡고 밀기'지만 돌로 된 성문 소리라 회전문(B4)은 새로 만든다 — 크기를 빠르기에 맞추는 방식만 따름 |

## 넣지 않는 것

- 사람 목소리 · 기합 · 일꾼의 구령("들어!") · 회랑지기의 외침(체스 기물, R841). 구령은 A1 발소리로 갈음.
- 하인의 발소리 · 숨소리(하인은 안 보인다 — 12-16). 문짝 · 손잡이 소리만.
- 회랑지기 · 창고지기 · 복원가 외 서 있는 일꾼의 발소리. 복원가 걸음(B14)만 넣는다 — 판의 무게가 옮겨 가는 소리라서.
- ⑦ 판정 전에 두 그림에서 서로 다른 소리(정답이 샘). 그림을 밀거나 스칠 때 소리를 넣는다면 두 그림이 완전히 같아야 한다 — 권하는 답은 '넣지 않음'.
- 문의 무게 줄다리기(양쪽이 같아 멈춤)의 버티는 소리 — 미는 사람 수 · 무게는 방장만 알아 참가자 PC가 낼 수 없다.
- 빛줄기 · 눈의 빛 · 예고 물들임(`PortraitGalleryWarnLook`) · 바닥 길 안내 데칼 · 먼지 · 문틈 빛이 커지는 것 같은 그림 효과의 소리(빛 소리는 정할 것 2).
- 공개식 나팔 · 의장 음악 같은 음악 소리(경기 음악과 겹침).
- 덧살 띠 하나하나의 '휘익' — 살 '탁'(B31)이 이미 띠를 따라 흐른다.

## 5. 만드는 법 (구현할 때)

- **코드 한 파일** `Assets/Scripts/PawnRush/PortraitGallerySound.cs`(대연회장 `GrandBanquetHallSound` 본뜸). 회랑 빌더 끝(또는 `PortraitGalleryDressing`의 다른 연출처럼 붙는 한 줄)에서 Content에 붙인다 — 회색 상자에서도 모델을 입힌 판에서도 같게.
- **장치 시계만 읽는다**(①②④⑤⑥과 종: `PortraitGalleryTimes.FrameX` · `Servant` · `Eye` · `Gate` · `Climb` · `Crew` · `Slat`). 이 PC가 "그 순간을 막 지났는지"로 낸다. 한 걸음이 0.5초보다 길면(첫 프레임 · 끊김 · 늦게 들어옴) 내지 않는다. **시계는 double로 읽는다**(온라인 장치 시계는 유닉스 초 — float로 줄이면 128초마다 멈췄다 튐, PITFALLS 158; 회랑의 종 · 걸음은 12-18에 이 일로 고쳤다). 보내는 것 없음, 프로토콜 그대로.
- **사람이 바꾸는 상태는 모든 PC가 받은 값을 읽는다:** 문 각도(`RevolvingDoor`, 참가자는 보이는 각도 — `FxG12.DoorYaw`처럼 회전자에서), 시소 기울기(`SeesawPlank.Angle`), 그림방(`PortraitRooms.Torn` · `Opened` — `PortraitRoomsFx`가 이미 모든 PC에서 순간을 잡음). 이 소리들은 그 연출이 나는 바로 그 자리에서 내면 된다.
- **모든 PC가 제 화면으로 보는 순간:** 액자 움찔(B1 — `FxG12`의 `joltAt`), 들킴(B8 · B9 — `FxG12.Caught`가 몇 m 옮겨진 폰을 봄), 미끄럼판 · 착지(B37 · B38), 복원가에 부딪힘(B17).
- **맞은 소리(B2 · B21 · B23 · B25)**는 방장(혼자 할 땐 이 PC)이 판정한 순간이다. 권하는 길: 그 판정 자리에서 `YardKit.ReportHit`를 부르고(눈구멍은 이미 부름), 회랑 소리 코드가 `HitGiven`을 받아 `CourseHitSound.Hit`(회랑 종류 번호)로 올리면 효과 순간(`SkillFxKind.CourseHit`)으로 모든 PC에 간다(마차뜰과 같은 길 — 모르는 종류는 무시돼 프로토콜 그대로). 정할 것 4.
- **발소리 재질**: 새 표시 없음. C-1 표의 나무 조각에 `Gameplay/WoodFloor`를 붙인다(빌더가 지을 때 — 시소 판자 · 들보 판 · 덧살은 움직이거나 켜지고 꺼지는 콜라이더라 그 콜라이더 자체에). 하인 통로 아래 9 m는 회랑 바닥과 한 콜라이더라 따로(정할 것 5).
- **오르기**: `PawnRushClimbSfx`가 잡은 면의 표시를 보고 반복음을 고르게 — 사다리(`ClimbLadder`) · 철망(`PgClimbMesh`). 마구간 사다리 · 마구 벽과 같은 길(공용 표시 하나씩).
- 모든 소리는 `SectionSoundGate`를 거친다(구간 안에서만, 효과음 설정을 따름).
- 반복음 동시 수: 액자 가까운 셋 · 문 1 · 시소 1 · 철망 둘 정도(움직이는 것만) · 손잡이 1 · 등불 가까운 둘 · 사슬 1 · 공간 1 ~ 2. 한 번 나는 소리는 목소리 14개를 돌려 씀(천문대 · 대연회장과 같은 수). 들보 판 · 덧살 살 소리는 잦으니 같은 소리가 0.2초 안에 겹치면 하나만.
- 원본 · 프롬프트 · 굽는 스크립트는 `ArtSource/PawnRush/PortraitGallery/Sound/`(`prompts.md` · `bake.py` · `picks.json`), 게임 파일 `Assets/Resources/PortraitGallerySfx/`.

## 6. 먼저 정할 것

| # | 정할 것 | 권하는 답 | 이유 |
|---|---|---|---|
| 1 | 어디까지 만들까 | A 9 + B 39 + C(착지 하나 · 오르기 둘, 나무 표시) + D 7 — 1순위 A부터 | A가 없으면 벽 속 · 공중 장치의 박자를 귀로 못 읽는다. D는 마지막 |
| 2 | ② 빛이 켜진 2초 동안 소리를 낼까(낮은 '웅' 반복음) | 내지 않는다 — 덮개 '딸깍'(A3)과 '탁'(A4)이 켜짐 · 꺼짐을 알린다 | 빛은 그림 효과라 소리가 어색하고, 다섯 눈이 엇갈려 늘 하나는 켜져 있어 웅웅거림이 쉬지 않는다 |
| 3 | 들킴 소리 | 회랑지기의 나무 딱따기(B8) | 설계서는 '종을 친다'지만, 바로 앞 구간의 문틀 종(A2)과 같은 음색이면 문 예고와 헷갈린다 |
| 4 | 맞은 소리를 어떻게 모든 PC에 | `YardKit.ReportHit` → `CourseHitSound` 효과 순간 — 프로토콜 그대로 | 방장 판정과 같은 순간이 모든 PC에. 눈구멍이 이미 이 길의 앞 절반을 쓴다 |
| 5 | 나무 바닥 소리 | 있는 `WoodFloor`로 시작, 하인 통로 아래 9 m는 그대로(돌 소리) | 새 테이크 없이 바로 됨. 들어 보고 실내 마루가 너무 '속 빈 다리'면 그때 `BoardWalk/Run` 6개씩 |
| 6 | 나무 사다리 오르기를 마구간과 같이 | 공용 `ClimbLadder` 하나 | 같은 물건 — 테이크 · 크레딧 절약 |
| 7 | 시소 판 끝 맞춤 '톡 · 틱'(A5) | 넣는다, 작게 | 설계서에 없는 귀 신호지만 판 끝은 발밑이라 눈으로 재기 어렵다. 판정은 그대로(소리만) |
| 8 | 테이크 고르기 | A 아홉과 오르기 둘은 사용자가 번호로 듣고, 나머지는 AI가 파형 숫자로 | 대연회장 R844 · 마구간과 같음 |
| 9 | 출구 통과 연출 | 코스 공통을 따름 | 회랑만 따로 만들지 않음 |

## 7. ElevenLabs 프롬프트 초안

모두 끝에 `close, dry, no reverb tail, no music, no human voice`를 붙인다(공간음 D는 `no reverb tail` 대신 그 방의 울림을 살린다). 반복음은 `seamless loop`. 게임의 결: 일하는 사람들은 **나무로 깎은 체스 기물이지만 진짜 사람처럼 일한다** — 물건 소리(액자 · 문 · 판 · 쇠)는 실사로, 폰이 맞는 소리는 나무 장난감 결로(기존 털썩 · 점프와 맞춤).

| 파일 | 길이 | 프롬프트 |
|---|---|---|
| `PgFrameCarry` | loop 3 s | two porters carrying a large empty gilded picture frame upright across a stone palace floor: heavy shuffling footsteps in step, the tall carved frame creaking and wobbling softly with each step |
| `PgDoorBell` | 3.0 s | a small brass bell on a bracket rung hard and fast for one second, then lighter swinging strokes, then ringing out |
| `PgEyeOpen` | 1.2 s | a lantern handle creaking as it is raised, then a small wooden peephole cover sliding open behind a painting, ending with a crisp latch click |
| `PgEyeShut` | 0.3 s | a small wooden peephole cover snapping shut, short dry tock |
| `PgPlankEven` | 0.2 s ×2 | (1) a low soft wooden knock of a plank end meeting a board (2) a light higher wooden tick |
| `PgHookCatch` | 0.4 s | an iron hook on a long pole catching on the iron frame of a hanging rack: a sharp metallic clack and short rattle |
| `PgRackLatch` | 0.4 s | an iron pawl latch releasing on an overhead rail: a dry click followed by a small heavy clunk |
| `PgBoardGrip` | 0.6 s | a hook pole biting the edge of a thick wooden plank from below: a hard wooden tock and the plank jerking once in its iron brackets |
| `PgLouverWind` | 0.5 s | a wooden crank winding a gear train with a quick ratchet, ending in a heavy iron pawl dropping into place |
| `PgFrameBump` | 0.5 s | a small wooden figure bumping into a large carried gilded frame: a hollow wooden knock, the frame rattling, the porters' feet scuffing |
| `PgFrameShove` | 0.4 s | a small wooden toy figure shoved backward by a moving wooden frame: dull wooden thump and a short slide |
| `PgFrameHang` | 0.3 s | a large picture frame set against an iron wall bracket, light wooden tap |
| `PgDoorTurn` | loop 4 s | a heavy revolving door of four back-to-back framed portraits turning on a creaking central pivot, felt edges sweeping a stone floor, frames trembling |
| `PgDoorSettle` | 0.4 s | a heavy revolving door stopping on its detent: solid wooden thud and a small latch click |
| `PgDoorShove` | 0.5 s | someone shoving a heavy revolving door the other way: a firm wooden thump and the pivot creaking in reverse |
| `PgDoorDark` | 0.4 s | a revolving door wing closing against a curved plaster wall, muffled hollow bump |
| `PgCaughtRattle` | 0.9 s | an old wooden watchman's rattle swung hard, loud clattering ratchet burst |
| `PgSetDown` | 0.5 s | a small wooden toy figure set down hard on wooden stairs: a flop and a small crackle of sparks |
| `PgKeeperLantern` | 0.4 s | an iron lantern lowered on its handle, a small creak and a faint metal clink |
| `PgPlankCreak` | loop 4 s | a long scaffold plank slowly tilting on a wooden trestle pivot: deep stretched wooden creaking |
| `PgPlankJolt` | 0.5 s | a seesaw scaffold plank stopping with a jolt on its trestle: wooden clunk and a puff of dust |
| `PgPaintSlosh` | 0.6 s | thick paint sloshing in a metal bucket and splashing over the rim |
| `PgRestorerSteps` | loop 2 s | slow soft shoe steps walking along a springy wooden scaffold plank, the plank flexing and creaking under the weight |
| `PgBrushDip` | 0.5 s | a wide paintbrush dipped into a pail of thick paint, wet plop |
| `PgBrushStroke` | loop 2 s | slow paintbrush strokes on a stretched canvas on an easel, soft bristle swishes |
| `PgRestorerBump` | 0.4 s | a small wooden figure bumping into a person in a heavy paint-stained apron, muffled cloth thud |
| `PgRackRoll` | loop 2 s | a tall iron mesh panel hung with framed paintings rolling along an overhead iron rail: wheels rumbling and squealing, frames rattling against the mesh |
| `PgRackStop` | 0.8 s | a heavy iron mesh rack slamming to a stop at the end of its rail: metallic clang, a burst of grinding sparks, the panel swinging and creaking to rest |
| `PgHookPush` | 0.4 s | an iron hook pole pushing a rack home and slipping free, short metallic tang |
| `PgRackSqueeze` | 0.4 s | a small wooden toy figure pushed aside by a closing iron mesh panel: mesh jangle and a soft wooden bump |
| `PgRackFootScrape` | loop 2 s | the iron foot of a sliding mesh rack dragging across a stone step: harsh grinding scrape with small sparks and grit |
| `PgRackScrapeOff` | 0.5 s | an iron mesh panel scraping past a stone wall edge and a small figure's grip slipping off it: harsh scrape and a quick slip |
| `PgBoardLift` | 0.5 s | a thick wooden plank wrenched up out of iron brackets: wooden creak and crack, iron strap rattle, splinters |
| `PgBoardTip` | 0.4 s | a small wooden toy figure tipped off a lifted plank: wooden knock and a quick slide off the edge |
| `PgBoardSwing` | 0.8 s | a wide wooden plank swung through the air on a pole, low airy whoosh, iron chains creaking on a hanging cradle |
| `PgBoardLay` | 0.5 s | a heavy wooden plank dropped into iron brackets on a beam: deep wooden thud, iron strap clank, a little dust |
| `PgCradleGlide` | 0.6 s | a hanging work cradle rolling a short way along an iron rail, iron wheels rumbling |
| `PgCradleSway` | 1.4 s | a hanging work cradle swaying on its chains, slow creaks and light chain jingles |
| `PgSpareStack` | 0.5 s | a wooden plank dropped onto a stack of loose planks, hollow clatter |
| `PgSlatFlat` | 0.15 s ×4 | a wooden louver slat swinging flat and hitting its stop, single crisp wooden tock |
| `PgSlatStand` | 0.15 s ×4 | a wooden louver slat swinging upright to its stop, light higher wooden tick |
| `PgCrankGears` | loop 4 s | a hand crank driving wooden gears and iron linkage rods under a skylight, steady clicking and turning |
| `PgCanvasTear` | 0.8 s | a stretched painted canvas pushed taut, then ripping open with a long linen tear, the gilded frame rattling |
| `PgBoxFloorDrop` | 0.6 s | a wooden trapdoor floor dropping open on its front hinge and bouncing once: wooden clunk then bang |
| `PgShredsFall` | 3.0 s | torn scraps of painted canvas fluttering down a narrow shaft and settling on wooden boards, soft papery rustle |
| `PgChuteSlide` | 1.4 s | a small wooden figure sliding down a short steep wooden chute, rattling rumble |
| `PgChuteLand` | 0.4 s | a small wooden figure landing on rough wooden floorboards at the bottom of a chute, solid thump |
| `PgHiddenDoor` | 1.1 s | a hidden door disguised as a framed portrait: a latch click, the painting swinging in on a creaking hinge, the door opening wide and bumping softly against its stop |
| `WoodLand` | 0.4 s ×3 | a small wooden figure dropping onto wooden floorboards, solid board thump |
| `ClimbLadder` | loop 3 s | a small wooden figure climbing a wooden ladder quickly: light hand taps on rungs and creaks |
| `PgClimbMesh` | loop 3 s | a small wooden figure climbing an iron wire mesh panel hung with framed paintings: light metallic jingles, mesh shaking, frames clicking against the wire, even and steady |
| `PgHallTone` | loop 15 s | a very long royal portrait gallery with a stone floor on a busy morning: distant hammering of picture hooks, a crowbar prying a crate lid, a plane shaving wood, far footsteps, long stone hall reverb, no voices |
| `PgPassageTone` | loop 12 s | inside a narrow timber and plaster servants' passage behind a palace wall: old beams creaking, muffled hall sounds through the wall, a faint lamp hiss |
| `PgStoreTone` | loop 12 s | a dusty picture storeroom with rows of iron mesh racks hung with paintings: occasional metal ticks, canvas brushing, quiet rail creaks |
| `PgHighAir` | loop 12 s | high up near a glass skylight in a huge palace gallery: airy empty space, wind brushing the glass, distant work noises far below, faint wooden louvers rustling |
| `PgRoomsTone` | loop 10 s | small quiet walnut-panelled rooms at the end of a palace gallery: muffled stillness, a soft draft under the floor, faint open air from a doorway |
| `PgLantern` | loop 4 s | a small oil lantern flame flickering, faint crackle, a tiny metal handle clink |
| `PgKingChains` | loop 8 s | a large gilded portrait hanging from iron chains under a beam, swaying slowly: chain creaks and occasional link clinks |

## 8. 확인 상태

목록만 만들었다(2026-12-19). 시간 · 자리는 main의 코드(`PortraitGalleryTimes` · `PortraitGalleryState` · 연출 `PortraitGalleryDressing.Fx*` · `.Motion*`)와 빌더 · 모델 스크립트에서 읽었고, 모델 · 사람 · 효과는 코드와 문서로만 봤다(Unity에서 본 것 아님). 소리 파일 · 코드 없음, 아무도 들어 보지 않았다.

**12-19 ① · 도는 문 넣음**(사용자 "나이트 마구간이 하는 사운드 방식으로 진행해"): A1 `PgFrameCarry` · B1 `PgFrameBump` · B3 `PgFrameHang` · A2 `PgDoorBell` · B4 `PgDoorTurn` · B5 `PgDoorSettle` · B6 `PgDoorShove` · B7 `PgDoorDark` — ElevenLabs 테이크(`ArtSource/PawnRush/PortraitGallery/Sound/prompts.md`), 코드 `Assets/Scripts/PawnRush/PortraitGallerySound.cs`. B2(액자에 밀림)는 판정 이벤트가 없어(액자는 단단한 몸으로 밀 뿐) B1 '덜컥'으로 갈음. 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄. 다음: ② 눈구멍.

**12-19 ② 눈구멍 넣음**(사용자 "2번 사운드다"): A3을 둘로 — `PgEyeSlide`(눈이 빛나기 시작할 때 덮개 스르륵) · `PgEyeLatch`(0.8초 빛줄기가 켜질 때 딸깍) — · A4 `PgEyeShut`(2.8초) · B10 `PgKeeperLantern`(2.95초) · B8 `PgCaughtRattle` · B9 `PgSetDown`(모든 PC가 제 화면에서 폰이 계단 밑으로 한 번에 옮겨지는 것을 보고, `FxG12.Caught`와 같은 수). 보내는 것 없음. 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄. 다음: ③ 시소 비계.

**12-19 ③ 시소 비계 넣음**(사용자 "3번 시작"): A5 `PgPlankEven`(기울기 6.6°를 지날 때 두 판 끝에서, 들어올 때 낮게 · 나갈 때 높게 — 같은 테이크 음높이 0.85 · 1.2) · B11 `PgPlankCreak` · B12 `PgPlankJolt` · B13 `PgPaintSlosh`(두 물감통) · B14 `PgRestorerSteps` · B15 `PgBrushDip` · B16 `PgBrushStroke` · B17 `PgRestorerBump`. 시간은 코드 값(`T.Restorer`: 끝에서 2.5초 칠하고 10.4초 걸음, 25.8초 주기 — 걷기 2.5 ~ 12.9 · 15.4 ~ 25.8초, 붓 담금 0 · 12.9초)으로, 위 표의 3.0 · 12.4초 같은 옛 수가 아님. 동기된 기울기와 장치 시계만 읽어 보내는 것 없음. 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄. 다음: ④ 그림 창고.

**12-19 ② · ③ 사용자 확인**("2 3 확인 했고"), **④ 그림 걸이 철망 넣음**("4번 진행"): A6 `PgHookCatch`(3.7초) · B20 `PgHookPush`(9.7초) · A7 `PgRackLatch`(오르는 철망 7.4초) · B18 `PgRackRoll` · B19 `PgRackStop` · B22 `PgRackFootScrape` — 장치 시계(`HangingRack.Out`)로. B21 `PgRackSqueeze` · B23 `PgRackScrapeOff`는 방장 판정 순간: 새 `HangingRack.Struck` → `CourseHitSound.Hit`(종류 70 · 71, 마구간 60 ~ 63과 겹치지 않게) → 모든 PC(정할 것 4대로, 모르는 종류는 무시돼 프로토콜 그대로). ④ 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄 — `PgRackScrapeOff`는 네 테이크 모두 점수가 낮아 들어 볼 것. 다음: ⑤ 옮겨 까는 발판.

**12-19 ④ 사용자 확인**("확인 5번 작업"), **⑤ 옮겨 까는 발판 넣음**: 조 셋의 판마다 장치 시계로 A8 `PgBoardGrip`(0초) · B24 `PgBoardLift`(0.6초) · B26 `PgBoardSwing`(1.1초, 두 자리 사이) · B28 `PgCradleGlide`(1.9초, 요람) · B27 `PgBoardLay`(2.48초) · B29 `PgCradleSway`(2.48초, 요람) · B30 `PgSpareStack`(조의 첫 판 1.1초, 동쪽 여분 더미 — 서쪽 더미에서 판을 깖은 따로 소리 없음). B25 `PgBoardTip`은 방장 판정: 새 `BeamBoards.Struck` → `CourseHitSound.Hit` 종류 72 → 모든 PC(프로토콜 그대로). 요람 위치는 새 `BeamBoards.CrewFigure(c)`. ⑤ 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄 — `PgCradleGlide`(1.58초) · `PgCradleSway`(3.71초)는 네 테이크 모두 길게 나와 들어 볼 것. 다음: ⑥ 빛 가림 덧살.

**12-19 사용자: "사운드 다 확인 했고"** — ① ~ ⑤ 소리 모두 사용자가 들어 확인(⑤의 길게 나온 요람 두 소리 포함). ⑥ · ⑦은 아직 시작 전.

**12-19 ⑥ 빛 가림 덧살 넣음**("확인 했고 다음 사운드 진행" — 바닥 안내 글 · 갈매기표 5 m도 사용자 확인): 장치 시계로 A9 `PgLouverWind`(띠마다 6초, 테이크에서 가장 큰 딸깍(0.18초)이 띠 시작에 오게, 0.6초 통째) · B31 `PgSlatFlat`(살이 다 누울 때) · B32 `PgSlatStand`(다시 설 때) · B33 `PgCrankGears`(늘 도는 손잡이 반복음, `LouversFx.Turning`). 맞은 소리 없음(떨어짐은 공용 낙하). ⑥ 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄 — 살 소리가 띠 둘에서 0.5초마다 겹쳐 나니 들어 볼 것. 다음: ⑦ 그림 뒤의 문.

**12-19 ⑦ 그림 뒤의 문 넣음**("확인 다음 사운드" — ⑥ 사용자 확인): 판정 뒤 상태(`PortraitRooms.Torn` · `Opened`)가 처음 켜진 순간 모든 PC에서 B34 `PgCanvasTear` · 0.24초 뒤 B35 `PgBoxFloorDrop` · 0.6초 뒤 B36 `PgShredsFall`(아래 통로) · B39 `PgHiddenDoor`. B37 `PgChuteSlide` · B38 `PgChuteLand`는 찢긴 칸 아래로 떨어지는 폰마다(각 PC가 제 화면, 보내는 것 없음). 판 시작 상태 · 새 판 되돌림은 소리 없음. 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄. B 절 끝. 남은 것: C(나무 착지 · 사다리 · 철망 오르기, `WoodFloor` 표시) · D(공간음 일곱).

**12-19 C 발소리 · 착지 · 오르기 넣음**(사용자 "C 발소리 · 착지 · 오르기"): ⓐ C-1 표의 걷는 판자 모두에 `WoodFloor`(새 `PortraitGalleryBuilder.Surfaces`, 이름으로 — 하인 통로 아래 9 m는 돌 그대로, 정할 것 5). ⓑ 공용 새 표시 `Gameplay.CourseSurfaceSound`(그 면의 착지 · 오르기 소리 파일 경로; 각 PC가 그 순간 자리에서 스스로 찾음 — 보내는 것 없음): `PawnRushSkillSfx`의 착지 '톡'은 표시된 판 위면 C1 `PgWoodLand0 ~ 2`로, '털썩'은 그대로에 판 소리를 0.7로 겹침; `PawnRushClimbSfx`의 오르기 반복음은 잡은 면이 표시돼 있으면 그 반복음 — 사다리 일곱(C2 `PgClimbLadder`) · 철망 셋(닫는 철망 둘 · 오르는 철망, C3 `PgClimbMesh`). 미끄럼판 끝(하인 통로 바닥)은 B38 하나만이라 착지 표시 없음. 다른 맵은 표시가 없어 그대로(마구간이 같은 표시로 이 파일을 쓸 수 있음). 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄. 남은 것: D 공간음 일곱.

**12-19 D 공간음 넣음**(사용자 "D 공간음 진행"): 새 `PortraitGalleryAmbience` — D1 ~ D5는 카메라가 있는 곳(회랑 바닥 · 현관 / 동쪽 벽 속 통로 · 위층 / 서쪽 그림 창고 / 높은 다리 · 들보 · 천창 / 끝 발코니 · 그림방 · 아래 통로)의 반복음 하나만, 나머지는 1.2초에 걸쳐 바꿔 섞음(2D, 정원 공간음처럼 소리 자리를 회랑 안 가장 가까운 점에 두어 `SectionSoundGate`로 회랑 밖에선 안 들림). D6 `PgLantern`은 회랑지기 등불 다섯에 붙어 따라다님(1 ~ 6 m), D7 `PgKingChains`는 매달린 새 왕 초상화에(3 ~ 20 m). ElevenLabs 반복 모드로 목록 길이대로(15 · 12 · 12 · 12 · 10 · 5 · 8초) 만들어 통째로 씀(`bake.py` `NATIVE`). 모든 PC 같음, 보내는 것 없음. 테이크는 숫자로 골랐고 아무도 안 들음, Unity에서 안 봄. 이로써 목록의 A ~ D 모두 들어감.

**12-19 사용자가 소리 전부 확인**("사운드는 다 확인 했고").

**12-19 ⑤ 판 '툭' 더함**(사용자 "툭툭 두드리는 사운드랑 예고를 살짝만 넣어줘"): 예고가 판 빛에서 '두 번 덜컹'으로 바뀌어, 들썩마다 판이 내려앉을 때 `PgBoardKnock`(판 자리, 2 ~ 18 m). 테이크는 숫자로 골랐고 아무도 안 들음.

**12-19 사용자 "지금까지 한 건 다 확인 했어"** — 초상화 회랑 끝(사용자 "이로써 왕실 초상화는 끝났어~"). 게임 소리(`Assets/Resources`) · 굽는 스크립트 · 이 문서는 main에 커밋 · 푸시, ElevenLabs 테이크(`raw` · `takes`)는 이 PC에만(git 밖).
