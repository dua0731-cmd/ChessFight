# 왕실 시계탑 — 소리가 필요한 곳 (R1098, 2026-12-19)

사용자: "왕실 시계탑 초상화 회랑 왕궁 주방도 세션 띄어서 이런 아주 디테일한 상호작용 사운드까지 찾아줘 연무뜰은 아직"(나이트 마구간 소리 목록 다음).

- **이 문서는 목록이다.** 소리 파일 · 코드는 아직 없다. 시계탑에는 지금 **소리가 하나도 없다**(시계탑 코드 `RoyalClockTower*.cs`에 AudioSource · 효과음 호출 0개). [경기 오디오 20절](PAWN_RUSH_AUDIO.md)의 "왕실 시계탑 장치 소리는 회색 상자를 벗어난 뒤에 만든다"의 차례가 왔다(R1098 모델 · 연출이 들어감).
- 시간은 전부 코드의 값이다: 박자 · 주기 `RoyalClockTowerTimes`(`Assets/Scripts/PawnRush/RoyalClockTowerMovers.cs`), 정오 종 망치 `ChimeHammers`(`RoyalClockTowerHammers.cs`), 자리 `RoyalClockTowerBuilder*.cs`, 연출이 나는 순간 `RoyalClockTowerFx.cs`(연출이 나는 순간이 곧 소리 자리). 아래 '초'는 장치 시계(`ObstacleClock`)의 값이다. 시계를 읽어 내면 모든 PC가 같은 순간에 듣는다(천문대 · 대연회장 방식, 보내는 것 없음).
- **이 탑의 규칙: 탑 전체가 진자 하나로 똑딱인다.** 째깍 `Tick` 2.5초마다 시계 장치가 `Step` 0.4초 동안 한 칸 움직이고 멈춘다. 사람(시계공 · 견습생 · 종지기 아이)만 제 박자다. 그래서 소리의 바탕은 **째깍**이고, 장치 소리 대부분이 째깍 뒤 0 ~ 0.4초에 몰린다 — 서로 묻히지 않게 음색과 자리를 나눈다.
- 크기 기준은 [경기 오디오 0절](PAWN_RUSH_AUDIO.md): 위험 큰 타격 −18 dB · 보통 한 번 −21 · 작은 소리 −24 · 반복음 RMS −30 · 발소리 −26. 공간음은 대연회장 · 마구간처럼 RMS −34 안팎.
- 본보기: [나이트 마구간 소리 목록](PAWN_RUSH_KNIGHT_STABLES_SFX.md)(R1072, 같은 날) · [대연회장 소리 설계](PAWN_RUSH_BANQUET_HALL_SFX.md)(R843 · R844). 소리는 ElevenLabs 테이크를 사용자가 귀로 고른다(코드 합성 소리 없음).
- 자리는 구간 좌표(x 동 · y 위 · z 북, 입구 (0, 0, 0))다.

## 한눈에

| 갈래 | 수 | 무엇 |
|---|---|---|
| A. 장치 신호음 (1순위) | 6 (테이크 8) | 맞기 전에 귀로 알려 주는 소리 — 탑의 '똑' · '딱' · 크랭크 고쳐 잡는 '철컥' · 견습생이 사다리에 오르는 삐걱 · 큰 종 망치를 당기는 톱니 두 번 · 덧살 줄 당김 · 분침의 '경고' 걸림 |
| B. 장치 동작 · 맞음 (2순위) | 27 | 장치가 실제로 움직이고 부딪히는 소리 — 큰 종 '댕' · 종틀 떨림 · 정오 종 다섯 음 · 렌즈 바람 · 드럼 감기 · 덧살 여닫힘 · 분침 걸음과 삽 긁힘 등 |
| C. 재질별 발소리 · 착지 · 오르기 (2순위) | 새 발소리 1 (+ 드럼 통 고르기 1) + 착지 4 + 미끄러짐 1 + 오르기 3 (+ 있는 나무 발소리 표시) | 놋쇠 베어링 뚜껑 / 참나무 계단 · 덱 · 들보 · 자루는 있는 나무 소리 / 모래 · 그물 · 놋쇠 · 드럼 등 착지 / 슬레이트 종 지붕 미끄러짐 / 나무 사다리 · 덧살 · 들보 옆 |
| D. 공간음 · 분위기 (3순위) | 8 (+ 나중 2) | 1층 진자 구덩이 · 기계실 · 탈진기 · 종루 · 꼭대기 종각 · 시계 마당 · 문자판 밖 · 윗궁 다리 (+ 등불 · 축제 깃발은 Unity에 들어오면) |
| E. 이미 있는 공용 소리 | — | 점프 · 다이빙 · 잡기 · 착지 · 낙하(8 m 규칙) · 복귀 · 체크포인트 · 돌벽 오르기 — 새로 만들지 않는다 |

- 비트 ④(정오 종 망치)에는 **신호음이 없다** — 자루 둘의 겉모습이 같듯 **소리도 같아야** 정답이 새지 않는다(설계서 여덟 물음 1 · 2). 밟을 때의 삐걱(B20)도 두 자루가 같고, 다른 소리는 걸쇠가 빠진 뒤(B21 ~)부터다. 틀린 소리가 '댕'으로 탑 전체에 남는 것은 설계 그대로다(물음 4).
- **사람 목소리 · 기합은 넣지 않는다**(시계공 · 견습생 · 종지기 · 종지기 아이 · 바늘 맞추는 시계공 모두 체스 기물, R841 폰 반응도 목소리 없음).
- **공간음에 규칙적인 째깍을 넣지 않는다.** 째깍(A1)은 진짜 박자를 읽는 신호라 공간음의 째깍과 섞이면 박자가 흐려진다.

## A. 장치 신호음 — 꼭 필요한 것 (1순위)

판정을 읽는 데 필요한 소리. 째깍 뒤에 장치 소리가 몰리므로 **음색과 높이를 서로 다르게** 잡는다 — 탈진기의 나무 · 놋쇠 '똑딱', 쇠 멈춤쇠 '철컥', 나무 사다리 삐걱 + 기름통 출렁, 치는 바퀴의 톱니 드르륵, 밧줄 도르래 끼익, 문자판 뒤 큰 톱니 '끼릭'.

| # | 파일(안) | 비트 · 장치 | 언제(장치 시계) | 어디 · 거리 | 크기 | 왜 |
|---|---|---|---|---|---|---|
| A1 | `CtTick` · `CtTock` 각 0.3초 | 탑 전체 · 탈진기와 진자 | **모든 째깍**(t = 2.5k). 짝수 째깍(k 짝수)은 '똑' — 렌즈가 맨 아래를 지나 **동쪽으로** 간다: 그 0.06초 뒤부터 2.44초까지 동쪽 둑길(x 3)이 막히고 서쪽이 열린다. 홀수 째깍은 '딱' — 그 반대(`PendulumAngle` · `PendulumGoing`) | 탈진기 바퀴(4, 9.7, 36)에서 탑 안 전체로 3 ~ 60 m, 1층 진자 구덩이에서는 진자 매단 곳(0, 8, 36)에서도 한 겹 | −20 (탑 밖 마당 · 다리에서 −30쯤으로 줄게) | 설계서 '탑 전체의 똑딱' · "똑에 가고 딱에 간다". ①의 둑길, ③ 큰 종(두 칸 당기고 셋째 째깍에 '댕'), ⑤ 분침(째깍마다 한 칸)을 모두 이 박자로 센다. 똑 · 딱의 높이가 달라야 어느 둑길이 열렸는지 귀로 안다 |
| A2 | `CtCrankGrip` 0.6초 | ② 감는 드럼 셋 · 감기 4초 · 쉬기 2초, 드럼마다 2초 엇갈림(`WindAt` 0 · 2 · 4) | 감기 0.6초 전(`CrankWarn`, 크랭크 손잡이가 빨강) — 드럼 1은 t mod 6 = 5.4, 드럼 2는 1.4, 드럼 3은 3.4. 시계공이 크랭크를 고쳐 잡고 **멈춤쇠를 '철컥' 들어 올리는** 소리 + 손잡이 쇠 삐걱 | 그 크랭크(x −1.1, y 8.5, z 20.5 · 31.3 · 42.1) · 3 ~ 20 m | −22 | 0.6초 뒤 드럼 윗면이 동쪽으로 1.8 m/s 흐르기 시작한다. 쇠 받침에서 다음 드럼으로 뛸 때를 귀로 |
| A3 | `CtOilerLadder` 0.7초 | ②→③ 기름칠 견습생 · 한 바퀴 10.1초(`OilerLoop`) | 사다리에 발을 올리는 두 순간 — 0초(사다리 1 머리에서 내려오기 시작, z 52) · 3.7초(사다리 2 발치에서 오르기 시작, z 53.4). 가로대 '삐걱' + 기름통 출렁 · 놋쇠 손잡이 '달그락' | 그 사다리(x −9.85, z 52 · 53.4) · 2 ~ 16 m | −23 | 그가 있는 사다리가 위험하다(내려오는 2.2초 · 오르는 2.9초 동안 밀어냄). 사다리 앞에서 위를 못 보고 오르는 사람에게 '저쪽에 왔다'를 |
| A4 | `CtHammerNotch1` · `CtHammerNotch2` 각 0.9초 | ③ 큰 종 · 7.5초마다(`StrikeEvery` 3 째깍) | 치는 바퀴가 망치를 한 칸씩 당기는 두 째깍 — t = 7.5k(한 칸) · 7.5k + 2.5(두 칸, 망치 머리 빨강). 톱니가 0.9초 드르륵 돌고(`HammerRise`) 멈춤쇠가 '철컥' 걸림(`HammerSettle`). **둘째는 더 팽팽하고 높게** — 다음 째깍에 '댕' | 동쪽 들보의 치는 바퀴(−3, 20.9, 31)와 망치 굴대(−3.95, 19, 31) · 3 ~ 40 m | −21 | 설계서의 예고가 '한 칸씩 올라가는 망치 · 똑딱'. 둘째 철컥을 들으면 2.9초 안에 들보 옆에 매달려야 한다 — 진짜 탑시계의 '경고(warning)'와 같은 구실 |
| A5 | `CtLouvreCord` 0.8초 | ③→④ 덧살 창 · 열림 5초 · 닫힘 3초(종지기 아이 제 박자, 8초 주기) | 닫히기 0.8초 전(`LouvreWarn`, 살이 빨강) — t mod 8 = 4.2: 아이가 줄을 당겨 **도르래가 끼익**, 살 일곱이 걸쇠에서 '달각달각' 떨림 | 덧살 창(x 4 ~ 8, y 18.5 ~ 22, z 18.2) · 2 ~ 18 m | −22 | 0.8초 뒤 닫히며 붙어 있던 폰을 놓게 친다. 오르는 동안 창을 보고 있어 살 색을 못 볼 때가 많다 |
| A6 | `CtHandWarn` 0.6초 | ⑤ 분침 · 째깍마다 숫자 한 칸, 30초 한 바퀴 | 움직이기 0.6초 전(`HandWarn`, 삽이 빨강) — 째깍 뒤 1.9초. 문자판 뒤 큰 톱니가 걸리는 **'끼릭'**(탑시계의 경고 걸림). 바늘이 다음에 숫자 턱(I ~ V, 또는 XI → XII)으로 갈 때만 — t mod 30이 27.5 ~ 30 · 0 ~ 12.5인 째깍의 1.9초 | 바늘 축(0, 14, 55)과 다음 턱 사이 · 4 ~ 40 m | −21 | 0.6초 뒤 바늘이 내려와 그 턱의 폰을 쓸어낸다(삽은 째깍 0.2초 뒤부터). 뛰어내리는 동안 위를 못 본다 |

## B. 장치 동작 · 맞는 소리 (2순위)

### B-① 진자 구덩이 (1층)

한 번 흔들림 2.5초(±45°, 렌즈 지름 3.6 m), 째깍마다 맨 아래, 1.25 · 3.75초에 양 끝.

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B1 | `CtLensSwoosh` 1.2초 | 놋쇠 렌즈가 맨 아래를 지나는 무거운 바람 '후우웅'(가장 빠른 곳이 한가운데) | 째깍 0.6초 전부터 0.6초 뒤 — 시계 함수라 미리 낸다 | 렌즈를 따라(진자 끝, 바닥 위 1.6 m) · 3 ~ 22 m | −24 |
| B2 | `CtSandDraught` 0.8초 | 렌즈 바람이 모래를 쓸어 '사아아' + 모래알 튐(연출 `OnTick`의 모래 먼지와 같은 순간) | 째깍 | 렌즈 밑 모래(x 0, y −1.35, z 36) · 2 ~ 12 m | −28 |
| B3 | `CtLensHit` 0.4초 | 렌즈에 맞은 폰: 무거운 놋쇠 원판 '퉁' + 나무 장난감 날아감(가는 쪽 4.5 + 위 1.5 m/s, 0.6초 넘어짐) | 렌즈 판정에 맞은 순간(방장 판정 — 아래 5절), 한 흔들림에 한 번 | 맞은 폰 · 3 ~ 24 m | −18 |
| B4 | `CtSuspensionCreak` 0.4초 | 매단 곳의 쇠 굴대가 끝에서 돌아설 때의 아주 작은 '끽' — 렌즈가 '멈칫'하는 순간 | 1.25 · 3.75초(양 끝) | 매단 들보(0, 8.3, 36) · 2 ~ 10 m | −32 |

### B-② 감는 드럼 (기계실)

드럼마다 6초: 0 ~ 4 감기(윗면 동쪽 1.8 m/s, 추 3.76 m 오름) → 4 ~ 6 쉬기(쉬는 동안 째깍이 오면 0.3초 되감김, 추가 내려옴). 드럼 1 · 2 · 3은 t mod 6이 0 · 2 · 4에 감기 시작.

| # | 파일(안) | 무엇 | 언제(드럼마다) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B5 | `CtDrumWind` 4초 | 감는 4초: 크랭크 멈춤쇠 '드르륵'(크라운 톱니 48 — 초당 약 9번) + 나무 드럼이 구르는 낮은 웅 + 밧줄이 감기며 삐걱 | 감기 0 ~ 4초 | 그 드럼 축(−6, 8.5, 25 · 35.8 · 46.6) · 3 ~ 20 m | RMS −28 |
| B6 | `CtDrumStop` 0.4초 | 감기 끝: 크랭크를 놓아 멈춤쇠가 '딱' 걸리고 드럼이 멈추며 덜컹 | 4초 | 그 드럼 · 3 ~ 18 m | −24 |
| B7 | `CtDrumJolt` 0.3초 | 쉬는 드럼이 째깍에 한 칸 되감김: 톱니 하나 '덜컥' + 나무 통 울림(연출의 등 먼지와 같은 순간) | 쉬는 2초 안에 째깍이 오면 그 째깍(`DrumSide`의 `Jolt` 0.3초) | 그 드럼 · 3 ~ 18 m | −23 |
| B8 | `CtWeightRise` 4초 | 우물 속 쇠 추가 올라감: 추 위 도르래 '끼이익' + 밧줄 팽팽 + 추 흔들림(1층에서 보이고 들림) | 감기 0 ~ 4초 | 그 추(x −7.9, y 0.2 → 4.0, z 28.3 · 39.1 · 43.3) · 3 ~ 16 m | RMS −32 |
| B9 | `CtWeightLower` 2초 | 쉬는 동안 시계 통이 줄을 풀어 추가 내려옴: 시계 통 '사르륵' + 도르래 | 쉬기 4 ~ 6초 | 시계 통(x −8.6, y 8.7)과 추 · 3 ~ 14 m | RMS −34 |

드럼에 실려 우물로 떨어지는 것은 공용 낙하(8 m 규칙)가 낸다.

### B-②→③ 기름칠 사다리

| # | 파일(안) | 무엇 | 언제(10.1초 주기) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B10 | `CtOilerClimb` 반복 3초 | 견습생이 사다리를 오르내리는 가로대 삐걱 · 통 출렁(A3 다음) | 0 ~ 2.2초(사다리 1 내려옴) · 3.7 ~ 6.6초(사다리 2 오름) | 그를 따라 · 2 ~ 14 m | RMS −30 |
| B11 | `CtOilerKnock` 0.4초 | 견습생에 밟히거나 어깨에 밀려 사다리에서 떨어지는 폰: 나무 '딱' + 기름통 '텅'(동쪽 2.5 m/s, 지나갈 때 한 번) | 밀어낸 순간(방장 판정) | 그 폰 · 2 ~ 18 m | −20 |
| B12 | `CtOilDrip` 0.15초 ×4 | 기름통에서 떨어진 방울이 바닥에 '똑'(연출 `Drip`이 닿는 순간 — 각 PC가 제 화면) | 0.6 ~ 1.1초마다, 지붕 위 기다리는 동안은 없음 | 닿은 곳 · 1 ~ 5 m | −34 |

### B-③ 큰 종 울림 (종루)

망치: 7.5k에 한 칸 · 7.5k + 2.5에 두 칸 당김(A4) → 7.5k + 5.18에 용수철이 풀려 0.22초 → **7.5k + 5.4에 '댕'**(`StrikeTime`) → 두 번 작게 튐 → 1.2초 동안 종틀이 떤다(`RingShake`, 들보 윗면 빨강).

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B13 | `CtBellStrike` 7초 | 용수철 망치가 풀리는 '휙'(0.22초 앞) → 지름 5 m 청동 종 **'댕'** → 망치가 두 번 가볍게 튀는 '팅 팅' → 긴 울림이 다음 '댕'(7.5초) 전에 거의 사라짐. 종의 흔들림(`BellSway`)은 이 울림에 든다 | 7.5k + 5.18에 시작(때리는 순간이 5.4에 오게) | 큰 종(−8.5, 18, 31) · 5 ~ 90 m(탑 전체, 꼭대기 · 마당까지) | **−18** |
| B14 | `CtFrameShake` 1.2초 | 떠는 종틀: 들보 일곱이 웅웅 떨며 덜거덕, 금 이음판 짤랑, 들보 밑 부스러기 | 7.5k + 5.4 ~ 6.6 | 듣는 사람에게 가장 가까운 걷는 들보(`B.Beams`) · 3 ~ 25 m | −22 |
| B15 | `CtShakenOff` 0.4초 | 들보에 서 있다 떨려 떨어진 폰: 나무 들보 덜컹 + '퍽'(들보에 직각 3 + 위 1 m/s, 0.8초 넘어짐) | 떨림 판정에 걸린 순간(방장 판정), 타종마다 한 번 | 그 폰 · 3 ~ 24 m | −19 |
| B16 | `CtGritFall` 1.5초 | 들보 밑 · 종 머리에서 떨어지는 부스러기 '사르르'(연출 `BellStrikes`의 부스러기와 같은 순간) | 7.5k + 5.4 | 종 우물 · 3 ~ 14 m | −32 |

### B-③→④ 덧살 창

| # | 파일(안) | 무엇 | 언제(8초 주기) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B17 | `CtLouvreOpen` 0.5초 | 살 일곱이 60°로 들림: 나무 살 '드르륵 — 탁' + 줄이 풀림 | 0초(`LouvreTurn` 0.3초) | 덧살 창 · 2 ~ 18 m | −22 |
| B18 | `CtLouvreShut` 0.5초 | 살이 누우며 '탁탁탁탁' 연달아 닫히고 마지막 '착' + 창으로 먼지 훅(연출 `LouvresShut`과 같은 순간) | 5.0 ~ 5.3초 | 덧살 창 · 2 ~ 20 m | −21 |
| B19 | `CtLouvreDrop` 0.4초 | 닫힐 때 붙어 있던 폰이 놓여 살에 긁히며 '드르륵' 미끄러짐(북쪽 1.2 m/s) | 닫힌 동안 판정에 걸린 순간(방장 판정), 한 주기에 한 번 | 그 폰 · 2 ~ 16 m | −22 |

### B-④ 정오 종 망치 — 정답이 새지 않게

자루마다(5줄 × 2): 무게가 굴대에서 2.2 m(`LeverTrip`)를 지나 0.25초(`LeverSettle`) 있으면 헐거운 자루의 걸쇠가 빠짐(방장 판정 → 3바이트로 모든 PC) → 0.4초(`LeverSwing`) 동안 25° 내려쳐 종에 닿음 → 위의 폰은 그물(3.5초)로. 맞은 자루는 북쪽 끝 1.5 m를 밟으면 '건넘' — 걸쇠가 금빛.

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B20 | `CtLeverCreak` 0.4초 | 자루에 올라선 무게로 굴대 · 걸쇠가 '끼긱' — **열 자루 모두 같은 소리**(헐거운 쪽만 다른 소리를 내면 정답이 샘) | 폰이 자루에 처음 올라선 순간(각 PC가 제 화면의 폰), 2.2 m를 지날 때 한 번 더 같은 소리 | 그 자루 · 2 ~ 12 m | −26 |
| B21 | `CtCatchSlip` 0.25초 | 얕은 걸쇠가 빠지는 쇠 '철컥' — 틀린 것이 드러나는 순간 | 걸쇠가 빠진 순간(방장의 `struck`, 다른 PC는 바이트가 닿을 때 — 연출 `chimeWas`와 같은 자리) | 그 자루 굴대 · 3 ~ 25 m | −21 |
| B22 | `CtLeverSwing` 0.4초 | 망치 자루가 아래로 내려치는 묵직한 '휘익' | B21 ~ + 0.4초 | 그 자루 · 3 ~ 20 m | −23 |
| B23 | `CtChimeNote1` ~ `5` 각 6초 | 정오 종이 **'댕 ~'** — 줄마다 정오 노래의 다른 음(1줄 → 5줄), 친 망치가 엎어진 채 종이 '웅웅' 떨며 잦아듦(설계서 물음 4: "틀릴 때마다 '댕'이 탑 전체에") | B21 + 0.4초(연출 `ChimeRings`와 같은 순간) | 그 종(x ±1, y 19.75, z 27.1 + 6k) · 5 ~ 70 m | −19 |
| B24 | `CtCatchGold` 0.3초 | 맞은 자루를 끝까지 건너 놋쇠 걸쇠가 '딸깍' 걸리는 맑은 소리(금빛으로 바뀌는 순간) | `crossed`가 처음 켜질 때(방장 → 모든 PC) | 그 걸쇠 · 2 ~ 14 m | −26 |

- 그물에 떨어지는 소리는 C-2의 그물 착지(C2)가 낸다.
- 줄 사이 들보 · 걸쇠의 겉모습처럼 **자루에 서 있는 동안의 소리(발소리 · 삐걱)는 열 자루가 같다.** 소리 표를 고칠 때도 이것을 지킨다.

### B-⑤ 쫓아오는 바늘 (북쪽 문자판)

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B25 | `CtHandStep` 0.5초 | 7.6 m 분침이 한 칸(30°) 내려앉음: 큰 쇠 바늘 '쿵 — 철컥' + 문자판 뒤 톱니 | 모든 째깍(`Step` 0.4초에 걸쳐 움직임, 0.3초쯤 걸리는 소리) | 바늘 끝 삽 · 5 ~ 50 m | −21 |
| B26 | `CtSpadeScrape` 0.6초 | 바늘 끝 삽이 숫자 턱(크림 돌)을 쓸어 '스아악' + 부스러기가 북쪽으로 쏟아짐(연출 `HandSweeps`와 같은 순간) | 바늘이 XII ~ V 턱에 올 때(t mod 30 < 15)의 째깍 0.2 ~ 0.8초 | 그 턱 · 3 ~ 30 m | −22 |
| B27 | `CtHandSwept` 0.5초 | 쓸려 나간 폰: '퍽' + 골짜기 쪽으로 '휘익'(북쪽 3.5 + 위 2 m/s, 1초 넘어짐) | 쓸린 순간(방장 판정), 째깍마다 한 번 | 그 폰 · 3 ~ 30 m | −19 |

### B-⑥ 윗궁 다리

장치가 없다 — 공간음(D8)과 공용 소리만.

## C. 재질별 발소리 · 착지 · 오르기

공용 발소리 `PawnRushStepSfx`(`Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushStepSfx.cs`)는 엉덩이 밑 바닥 콜라이더의 표시로 재질을 고른다. 지금 있는 재질은 **기본(마른 걸음) · 물(`WetFloor`) · 유리(`GlassFloor`) · 나무(`WoodFloor`) · 초콜릿(`ChocolateFloor`)** 다섯뿐이다. 시계탑 바닥에는 아직 표시가 하나도 없다(전부 기본 걸음). 보이는 재질은 구역 모델(`ArtSource/PawnRush/RoyalClockTowerModels/ct_z*.py`, `stills/z*/RESULTS.md`)에서 읽었다.

### C-1. 걷는 바닥과 재질 (모든 걷는 면)

| 자리(조각 이름) | 보이는 바닥 | 발소리 | 새로? |
|---|---|---|---|
| 시계 마당 `CT clock yard` · 탑 문 문턱 `CT tower door's sill` | 크림 판석 + 카펫 자리는 돌 상감 무늬(`ct_z1_yard.py` — 천이 아님) | 기본(마른 돌) | 그대로 |
| 1층 `CT ground floor (south)` · `(north)` · 둑길 `CT causeway (east)` · `(west)` | 판석 · 둥근 돌 연석(A02) | 기본 | 그대로 |
| 세 꺾음 계단 `CT stair flight 1` · `2` · `3` · 서쪽 벽 계단 `CT loft stair` | 크림 돌 단 위 꿀색 참나무 디딤판(`ct_z2_stair.py` `flight`) | **나무 계단** — 디딤판 '톡' + 밑의 돌 | 나무(`WoodFloor`)를 붙이면 됨 |
| 층계참 `CT stair landing A` · `CT machine room landing` · 드럼 남쪽 받침 `CT drums' south platform` · 북쪽 받침 `CT drums' north platform` · 다락 계단 머리 `CT loft stair's head` | 참나무 덱(판자 + 금 리벳 테) | 나무 | 표시만 |
| 시계공 바닥 `CT clockmakers' floor (*)` (내려서면 1.5초 체크포인트) | 참나무 판자 | 나무 | 표시만 |
| 기름 창고 지붕 `CT oil store` 윗면(13.5) | 덮개돌 테 안의 참나무 판자 | 나무 | 표시만 |
| **감는 드럼 등** `CT winding drum 1 ~ 3 body` (구르는 등, 지름 3 m) | 나무 통널 여덟 + 쇠 테(`z2_drum_staves`) | **속 빈 큰 통** — '둥 둥' 울리는 나무 + 통널 이음 | 나무로 시작. 더 '통'이길 원하면 새 `DrumFloor`(정할 것 2) → **12-20 사용자 "같이 만들기": 통 발소리 `CtDrumStep0 ~ 5`**(새 표시 없이 `CourseSurfaceSound.step`) |
| **쇠 받침** `CT bearing block 1` · `2` (드럼 사이 1.2 m 네모) | 돌 받침대 위 **놋쇠 뚜껑**(`ct_z2_machine.py` `bearing` — 윗면이 걷는 면) | **놋쇠 판** — 맑은 쇠 '탱' | **새 `MetalFloor`** → 12-20 놋쇠 발소리 `CtBrassStep0 ~ 5`(새 표시 없이 `CourseSurfaceSound.step`) |
| 종틀 걷는 들보 일곱 `CT bell frame west beam (*)` · `south beam (*)` · `tie beam (*)` | 꿀색 참나무 각재(폭 1.2 m) + 금 이음판 | 나무(통나무라 판자보다 둔탁) | 표시만(판자와 같은 소리로 충분) |
| 덧살 앞 받침 `CT louvres' bracket` | 참나무 판자 | 나무 | 표시만 |
| 창턱 `CT louvre window's sill` (22 m) | 돌 창턱(ct-shell) | 기본 | 그대로 |
| 꼭대기 걷는 길 `CT top south walk (*)` · `CT top north walk` · 줄 사이 들보 `CT row beam 1 ~ 4` | 참나무 판자(A02) · 경첩 | 나무 | 표시만 |
| **정오 망치 자루** `CT chime lever` ×10 | 참나무 자루 + 쇠 머리 | 나무 — **열 자루 모두 같은 표시**(B20 줄 참고) | 표시만 |
| 숫자 턱 `CT numeral ledge XII ~ V` | 크림 돌 두 줄 넷(A08) | 기본 | 그대로 |
| 다리 머리 `CT bridge porch` · 다리 `CT upper palace bridge` | 판석(A09). 가운데 3 m 카펫 `CT bridge carpet`은 **충돌체 없는 그림** | 기본 | 그대로(카펫 띠는 표시를 붙일 콜라이더가 없다 — 정할 것 7) |

발소리 테이크 수: 기존처럼 걷기 · 달리기 한 걸음씩 6개(유리 R805 방식). 새 재질은 놋쇠 하나(+ 고르면 드럼 통) × 걷기 / 달리기 = 테이크 2 ~ 4개 묶음. 나무는 있는 `WoodFloor`(튜토리얼 외나무다리 소리)를 쓴다.

### C-2. 착지 · 털썩 · 미끄러짐 — 재질별

공용 착지 '톡'(`CourseLandLight`) · '털썩'(`CourseLandFlop`)은 재질을 안 가린다. 시계탑에서 떨어지는 곳이 정해져 있어(떨어지면 돌아오는 곳 넷 — 깊은 바닥 · 모래 2초 · 그물 3.5초 · 시계공 바닥 1.5초) 그 자리의 착지가 있으면 좋다.

| # | 파일(안) | 어디 | 무엇 |
|---|---|---|---|
| C1 | `SandLand0 ~ 2` | 진자 모래 구덩이 `CT sand pit`(−1.5, 2초 뒤 둑길 머리로) — 렌즈에 맞거나 둑길에서 밀려 떨어짐 | 모래 '퍽' + 모래알 흩어짐 — **마구간 C3(조련장 모래)과 같은 테이크** |
| C2 | `NetLand0 ~ 2` | 그물 `CT net under the hammers`(19 m, 3.5초 뒤 방금 선 들보로) — 정오 망치 틀린 자루 | 밧줄 그물에 '출렁' 받히며 두세 번 튐 + 밧줄 삐걱 |
| C3 | `BrassLand0 ~ 2` | 쇠 받침 `CT bearing block 1` · `2` — 드럼에서 받침으로 뛰어 내려앉는 두 번(드럼 1 → 받침 1, 드럼 2 → 받침 2) | 놋쇠 뚜껑에 '탱' + 돌 받침 울림 |
| C4 | `DrumLand0 ~ 2` | 감는 드럼 등 — 받침에서 드럼으로 뛰어오름 | 속 빈 나무 통 '둥' + 쇠 테 '징'(드럼 표시를 따로 하면) |
| C5 | `CtRoofSlide` 1.0초 | 종 지붕 `CT bell roof (west)` · `(east)`(29°, 못 잡음 — 올라서면 우물로 미끄러짐) · 다리 머리 처마 | 슬레이트를 긁으며 미끄러지는 '드르륵' — 미끄러지는 동안(각 PC가 제 화면) |

### C-3. 오르기 — 재질별

공용 벽타기 반복음 `sfx_climb_loop`(R1020)은 '돌벽을 오르는 손 톡톡'이다. 시계탑에서 잡는 면(주황) 여섯은 돌벽이 아니다:

| # | 파일(안) | 어디 | 무엇 |
|---|---|---|---|
| C6 | `ClimbLadder` 반복 3초 | 기름칠 사다리 `CT oiler's ladder 1 (held)` · `2 (held)`(3.5 m) | 나무 사다리 가로대를 잡고 오르는 '톡 톡' + 삐걱 — **마구간 C4(`KsClimbLadder`)와 같은 테이크**로 하나만 만들기를 권함 |
| C7 | `CtClimbLouvre` 반복 3초 | 열린 덧살 `CT louvres (held while open)`(3.5 m, 살 일곱이 디딤) | 기울어진 나무 살을 잡을 때마다 살이 걸쇠에서 '달각' + 손 톡톡 — A5(줄 끼익)와 안 헷갈리게 도르래 소리 없이 |
| C8 | `CtClimbBeam` 반복 3초 | 종틀 들보 옆면(매달려 '댕'을 버티는 곳, 1 m 올라섬) | 두꺼운 참나무 각재를 손으로 짚는 둔탁한 '툭 툭' + 금 이음판 스침. 매달려 멈춰 있으면 조용(공용과 같이 골반 속도에 비례) |

## D. 공간음 · 분위기 (3순위)

구간 안에서만(`SectionSoundGate`), 카메라가 있는 곳에 따라 섞는다(조명이 쓰는 탑 안 비율 k와 같은 식이면 문 · 덧살 창 · 구간 끝에서 튀지 않는다 — 설계서 '조명' 절). 사람 목소리 없음, **규칙적인 째깍 없음**.

| # | 파일(안) | 어디 | 무엇 | 크기 |
|---|---|---|---|---|
| D1 | `CtPitTone` 반복 12초 | 1층 진자 구덩이(비트 ①) | 큰 돌 방의 낮은 울림, 모래 사각거림, 위층 기계가 바닥 너머로 먹먹하게, 추 밧줄의 가는 삐걱 | RMS −34 |
| D2 | `CtMachineTone` 반복 12초 | 기계실 · 시계공 바닥 · 추 우물(비트 ②) | 기름 먹은 나무 기계의 잔잔한 숨: 굴대 삐걱, 멀리 톱니 구름(박자 없이), 우물의 빈 공기 | RMS −34 |
| D3 | `CtGoingTrain` 반복 6초 | 탈진기 틀(4 ~ 6.4, 9.6, 28 ~ 44)의 톱니 셋 | 가는 바퀴들의 아주 작은 쉼 없는 윙윙(째깍 사이를 메우는 기계 숨, 째깍 자체는 A1) | 3D 2 ~ 12 m, RMS −36 |
| D4 | `CtLoftTone` 반복 12초 | 종루(비트 ③ · 덧살 앞) | 어둡고 높은 방: 덧살 틈으로 드는 바람 휘파람, 큰 종의 아주 낮은 잔향 웅, 들보 삐걱 | RMS −34 |
| D5 | `CtBelfryWind` 반복 12초 | 꼭대기 열린 종각(22 m, 비트 ④) | 하늘 아래 바람, 정오 종 열 개가 바람에 아주 작게 웅, 비둘기 날갯짓 몇 | RMS −32 |
| D6 | `CtYardTone` 반복 15초 | 시계 마당(입구) · 윗궁 다리 쪽에서도 멀리 | 축제날 맑은 한낮(컨셉 A): 새소리, 먼 축제 북 · 나팔 · 종(목소리 없음), 마당 담 너머 바람 | RMS −34 |
| D7 | `CtDialWind` 반복 12초 | 북쪽 문자판 · 탑 밖 허공(22 → 8 m, 비트 ⑤) | 높은 곳의 센 바람, 아래 골짜기의 빈 울림, 문자판 금 테에 스치는 바람 | RMS −32 |
| D8 | `CtBridgeTone` 반복 15초 | 다리 머리 · 문루 · 윗궁 다리(비트 ⑥) | 다리 위 바람 + 문루 아치의 울림 + 먼 축제(D6과 같은 결) | RMS −34 |

나중 둘(지금은 게임에 없다 — `PLAN.md` 7절 "Unity 코드로 넣을 것"):

- 돌벽 등불(빛이 들어오면) — 작은 불꽃 타닥(마구간 D13 `KsLantern`과 같은 테이크).
- 축제 깃발 · 천 — 천 펄럭(마구간 D12 `KsBannerFlap`과 같은 테이크).
- 지붕 위 까마귀(12-19 메모, 사용자 "1로 해서 메모만 해" — `ArtSource/PawnRush/RoyalClockTowerModels/PLAN.md` 17절) — '까악' 한 마리 3 ~ 4개 · 무리 날아오름 · 앉음 · 종종걸음, 탑 시계에 맞춰 모든 PC가 같은 순간에. 그때 D5 `CtBelfryWind`는 까마귀가 안 들어간 테이크로 다시 고른다(지금 들리는 까마귀는 그 테이크에 섞인 것으로 보임).
  - 12-20 만듦(사용자 "시작해"): `CtCrowCaw0 - 3`(울음 한 마리 네 테이크, 우는 까마귀 자리에서 3D 6 ~ 75 m), `CtCrowTakeOff`(첫 까마귀 자리, 5 ~ 60 m), `CtCrowLand`(앉는 자리마다, 3 ~ 35 m) — `RoyalClockTowerCrows`가 탑 시계로 냄. D5 `CtBelfryWind`는 새 없는 테이크(2번)로 바꿈. 숫자로 골랐고 아무도 안 들음.

## E. 이미 있는 공용 소리 — 새로 만들지 않는다

| 무엇 | 소리 | 시계탑에서 나는 곳 |
|---|---|---|
| 점프 '퐁' · 다이빙 '휙' · 잡기 '햡' · 모서리 잡기 · 잡힌 폰 '뿍' · 연타 | `PawnRushSkillSfx` | 드럼 사이 점프 다섯, 창턱에서 1 m 뛰기, 들보 틈 넷, 숫자 턱 뛰어내리기, 들보 옆 매달리기 잡기, 밀치기 · 떨구기 |
| 착지 '톡' · '털썩' | `CourseLandLight` · `CourseLandFlop` | 모든 바닥(C-2를 만들면 그 자리만 재질 소리로) — 숫자 턱 사이 4.1 m 아래 내려뛰기 포함 |
| 기본 발소리 | `PawnRushStepSfx` Walk · Run | 마당 · 1층 · 둑길 · 창턱 · 숫자 턱 · 다리 |
| 나무 발소리 | `PawnRushStepSfx` 나무(`WoodFloor`) | 계단 · 덱 · 들보 · 자루(표시를 붙이면) |
| 벽타기 반복음 | `sfx_climb_loop` | 지금은 사다리 · 덧살 · 들보 옆에도 이 돌벽 소리가 남(C-3을 만들면 갈음) |
| 낙하 '휘익' · 복귀 차임 | `sfx_fall` · `sfx_respawn` | 8 m 규칙(`FallDistanceRespawn` — 시계탑만 등록, 추 우물 · 종 우물 · 골짜기 · 꼭대기 → 다리), 깊은 바닥, 모래 · 그물 · 시계공 바닥의 지연 뒤 복귀 |
| 체크포인트 · 출발 · 경기 음악 | `sfx_checkpoint` · `sfx_start_go` · `PawnRushRoundMusic` | 구간 공통(체크포인트 열여덟) |

## 넣지 않는 것

- 사람 목소리 · 기합 · 종지기의 외침(체스 기물, R841).
- 시계공 · 종지기 · 바늘 맞추는 시계공의 발소리 · 연장 소리(늘 제자리에서 일한다 — 시끄럽기만 함). 견습생도 지붕 위 걸음은 없다(사다리 삐걱 A3 · B10은 판정이 걸린 장치라 넣음).
- 정오 망치의 예고음, 헐거운 자루만 다른 삐걱 · 발소리(정답이 샘).
- 공간음 속 규칙적인 째깍 · 시계 소리(A1과 섞여 박자를 흐림).
- 먼지 · 꽃잎 · 빛줄기 · 렌즈 반짝임 · 소리 고리(연출의 그림) · 바닥 금빛 갈매기표의 소리.
- 경고색이 켜지는 소리(예고는 위 A의 실제 동작 소리로) — 사용자 12-18 "예고 … 금빛 효과는 넣지마"의 결을 소리에서도 따른다: 진짜 기계가 내는 소리만.
- 째깍마다 위층에서 먼지가 내려오는 연출의 소리(너무 잦다).

## 5. 만드는 법 (구현할 때)

- **코드 한 파일** `Assets/Scripts/PawnRush/RoyalClockTowerSound.cs`(대연회장 `GrandBanquetHallSound` · 마구간 계획과 같이). `RoyalClockTowerBuilder` 끝에서 Content에 붙인다 — 회색 상자에서도 모델을 입힌 판에서도 같게(연출 `RoyalClockTowerFx`는 입히기에 붙어 회색 상자에선 없다 — 소리는 그쪽에 붙이지 않는다).
- **장치 시계만 읽는다**(`RoyalClockTowerTimes`: `TickOf` · `InTick` · `PendulumGoing` · `DrumWinding` · `DrumWarn` · `Oiler` · `StrikeTime` · `Ringing` · `HammerNotch` · `LouvresOpen` · `LouvresWarn` · `LouvreRound` · `HandAt`). 이 PC가 "그 순간을 막 지났는지"로 낸다. 한 걸음이 0.5초보다 길면(첫 프레임 · 끊김 · 늦게 들어옴) 내지 않는다(연출 `Update`의 `started`와 같은 법). **시계는 double로 읽는다**(온라인 장치 시계는 유닉스 초 — float로 줄이면 128초마다 멈췄다 튐, PITFALLS 158 · R1118; 분침 · 드럼이 12-18에 실제로 그랬다). 보내는 것 없음, 프로토콜 그대로.
- **미리 내는 소리 둘:** 렌즈 바람(B1)은 째깍 0.6초 전, 큰 종(B13)은 '댕' 0.22초 전에 시작한다 — 시계 함수라 다가올 순간을 알 수 있다. 다른 소리는 순간에 낸다.
- **정오 망치(B21 ~ B24)는 장치 상태**를 읽는다(`ChimeHammers.Struck` · `Crossed` — 방장이 보내는 3바이트, 연출이 이미 이렇게 읽음). 다른 PC는 바이트가 닿는 만큼 늦게 듣는다(연출과 같은 순간).
- **맞은 소리(B3 · B11 · B15 · B19 · B27)**는 방장(혼자 할 땐 이 PC)이 판정한 순간이다(`TowerPendulum.Hits` · `TowerOiler.Hits` · `BellRing.Shaken` · `LouvreWindow.Dropped` · `MinuteHand.Swept`가 그 자리). 두 길 중 하나: ① 공용 효과 순간(`SkillFxKind`)에 새 종류를 올려 모든 PC로(점프 · 잡기 소리와 같은 길 — 모르는 종류는 무시돼 프로토콜 그대로) ② 각 PC가 제 화면의 폰이 넘어지는 것을 보고. 정할 것 5 — 마구간 정할 것 4와 같은 답으로.
- **자루 밟는 소리(B20)**는 각 PC가 제 화면의 폰 발 위치로(`ChimeHammers.On`과 같은 상자) — 열 자루가 같은 소리라 PC마다 조금 달라도 정답이 새지 않는다.
- **발소리 재질**: `Gameplay/MetalFloor` 표시를 새로 만들고(고르면 `DrumFloor`도) `PawnRushStepSfx`에 클립 묶음을 더한다(유리 · 나무와 같은 길). 시계탑 쪽은 빌더가 위 C-1 표의 조각(`Deck` · `Flight` · `Beam` · 드럼 몸 · 자루)에 `WoodFloor` / `MetalFloor`를 붙인다. 판정 · 콜라이더는 그대로.
- 모든 소리는 `SectionSoundGate`를 거친다(구간 안에서만, 효과음 설정을 따름). 큰 종(B13)과 정오 종(B23)은 탑 밖(마당 · 다리)까지 들려야 하니 거리 끝을 길게.
- 반복음 동시 수: 드럼 감기 둘(셋 가운데 감는 것은 늘 둘) · 추 둘 · 공간 1 ~ 2 · 탈진기 1 · 견습생 1 · 오르기 몇. 한 번 나는 소리는 목소리 14개를 돌려 씀(천문대 · 대연회장과 같은 수). 째깍 뒤 0.4초에 소리가 겹치니(째깍 · 분침 · 드럼 되감김 · 망치 당김) 한 번 나는 소리의 목소리가 모자라지 않은지 본다.
- 원본 · 프롬프트 · 굽는 스크립트는 `ArtSource/PawnRush/RoyalClockTower/Sound/`(`prompts.md` · `bake.py` · `picks.json`), 게임 파일 `Assets/Resources/RoyalClockTowerSfx/`. 마구간과 같이 쓰는 테이크(모래 착지 · 나무 사다리)는 한 곳(공용 폴더)에 둔다.

## 6. 먼저 정할 것

| # | 정할 것 | 권하는 답 | 이유 |
|---|---|---|---|
| 1 | 어디까지 만들까 | A 6(테이크 8) + B 27 + C(놋쇠 발소리 · 착지 넷 · 미끄러짐 · 오르기 셋) + D 8 — 1순위 A부터, 그 가운데 **째깍(A1)과 큰 종(B13)** 먼저 | 탑의 모든 박자가 째깍에 걸려 있고, '댕'이 가장 큰 위험이다. D는 마지막 |
| 2 | 드럼 등을 따로 '통' 소리로 할까 | 처음엔 나무(`WoodFloor`)로, 들어 보고 부족하면 `DrumFloor` | 드럼 위는 12초 남짓이고 비스듬히 버티며 달리는 곳 — 판자 소리로도 읽힐 수 있다 |
| 3 | 째깍을 어디서 얼마나 크게 | 탈진기 자리에서 탑 안 전체로(−20), 탑 밖(마당 · 문자판 · 다리)에서는 −30쯤 | 탑 안은 어디서든 박자를 세야 하고, 문자판에서는 분침 걸음(B25)이 같은 박자를 맡는다 |
| 4 | 정오 종 다섯 음 | ElevenLabs 테이크 하나를 다섯 높이로(`AudioSource.pitch`) — 녹음을 높낮이만 바꾸는 것이라 코드로 소리를 만드는 것은 아니다. 싫으면 다섯 테이크 | 다섯 테이크는 음색이 서로 달라져 한 벌의 종으로 안 들린다 |
| 5 | 맞은 소리를 어떻게 모든 PC에 | 효과 순간(`SkillFxKind`)에 새 종류 — 프로토콜 그대로(마구간 정할 것 4와 같은 답) | 방장 판정과 같은 순간이 모든 PC에. 옛 빌드는 무시 |
| 6 | 마구간과 같이 쓸 테이크 | 모래 착지(C1)와 나무 사다리 오르기(C6)는 한 벌로 | 같은 재질 · 같은 동작이다. 크레딧도 아낀다 |
| 7 | 다리 카펫 띠 발소리 | 그대로 돌(기본) | 카펫은 충돌체 없는 그림이라 표시를 붙일 곳이 없다. 넣으려면 카펫 자리에 얇은 콜라이더가 필요(판정을 건드림) |
| 8 | 다리 밑 · 축제 소리 | 다리 밑 물 · 정원은 사용자 결정(`PLAN.md` 7절 "다리 밑 물 · 정원") 뒤에. 지금은 바람만, 축제는 목소리 없는 먼 북 · 나팔 · 종 | 아직 정하지 않은 그림에 소리를 먼저 달지 않는다 |
| 9 | 테이크 고르기 | A 여덟 · 큰 종 · 정오 종 · 놋쇠 발소리는 사용자가 번호로 듣고, 나머지는 AI가 파형 숫자로 | 대연회장 R844 · 마구간과 같음 |

## 7. ElevenLabs 프롬프트 초안

모두 끝에 `close, dry, no reverb tail, no music, no human voice`를 붙인다(큰 종 · 정오 종 · 공간음은 `no reverb tail`을 빼고 `natural ring-out`). 반복음은 `seamless loop`. 게임의 결: **폰의 세상에 시계만 크다** — 시계 장치는 진짜 탑시계의 무게(놋쇠 · 참나무 · 쇠 · 청동)로, 폰이 맞는 소리는 나무 장난감 결로(기존 털썩 · 점프와 맞춤).

| 파일 | 길이 | 프롬프트 |
|---|---|---|
| `CtTick` | 0.3 s | a large antique tower clock escapement, one crisp bright "tick": a brass escape wheel tooth catching a steel pallet, with a small wooden knock of the case |
| `CtTock` | 0.3 s | a large antique tower clock escapement, one deeper "tock": the opposite pallet catching, lower and rounder than the tick, wooden case knock |
| `CtCrankGrip` | 0.6 s | a heavy iron winding crank on a tower clock gripped and set: a ratchet pawl lifted with one firm metallic clack and a short squeak of the iron handle |
| `CtOilerLadder` | 0.7 s | someone stepping onto an old wooden ladder with a brass oil can: one rung creaks under weight, oil sloshes inside the can, the can's handle rattles |
| `CtHammerNotch1` | 0.9 s | the striking train of a tower clock lifting a big bell hammer by one notch: short gear-wheel whirr then one iron pawl clack locking it |
| `CtHammerNotch2` | 0.9 s | the striking train of a tower clock drawing a big spring bell hammer back a second notch, under more tension: tighter higher gear whirr and a sharp strained pawl clack |
| `CtLouvreCord` | 0.8 s | a rope pulled through a small wooden pulley with a creak, a row of wooden window louvre slats rattling against their catches |
| `CtHandWarn` | 0.6 s | behind a huge clock dial, a heavy gear train catching its warning: a deep iron click-clunk and a short ratcheting creak, about to move |
| `CtLensSwoosh` | 1.2 s | a giant brass pendulum disc swinging past close overhead: a deep rising and falling air whoosh, heaviest in the middle |
| `CtSandDraught` | 0.8 s | a gust of air sweeping across a sand pit, fine sand hissing and a few grains pattering |
| `CtLensHit` | 0.4 s | a heavy brass pendulum disc knocking a small wooden toy figure away: one deep metallic bonk and a light wooden tumble |
| `CtSuspensionCreak` | 0.4 s | the iron pivot of a heavy pendulum turning at the end of its swing, one small dry creak |
| `CtDrumWind` | 4.0 s | a clockmaker winding a big wooden tower clock drum by crank: a steady ratchet click about nine times a second, the drum's low wooden rumble turning, a thick rope coiling on with creaks |
| `CtDrumStop` | 0.4 s | a winding crank let go: a ratchet pawl dropping into place with a solid clack and a big wooden drum stopping with a thud |
| `CtDrumJolt` | 0.3 s | a large wooden clock drum jerking back one tooth under its weight: a single gear clunk and a hollow wooden knock |
| `CtWeightRise` | 4.0 s | a heavy iron clock weight hauled up a shaft on a rope through a pulley block: a slow pulley squeal, the rope straining, the weight swaying slightly |
| `CtWeightLower` | 2.0 s | a rope paying out from an iron clock barrel, a weight sinking down a shaft: smooth rope hiss and a soft pulley turn |
| `CtOilerClimb` | loop 3 s | someone climbing an old wooden ladder steadily with a brass oil can: rung creaks and a soft oil slosh, even pace |
| `CtOilerKnock` | 0.4 s | a small wooden toy figure knocked off a ladder: sharp wooden clack and a hollow tin oil can bump |
| `CtOilDrip` | 0.15 s ×4 | single drops of thick oil falling onto a wooden floor, small soft drip |
| `CtBellStrike` | 7.0 s | a huge bronze tower bell struck by a spring-loaded iron hammer: a brief metallic snap of release, one enormous deep BONG, the hammer bouncing off twice with tiny ting-ting, a long rich ring-out fading away, natural ring-out |
| `CtFrameShake` | 1.2 s | a massive oak bell frame shaking right after its bell is struck: timbers humming and knocking, brass joint plates rattling, grit trickling |
| `CtShakenOff` | 0.4 s | a small wooden toy figure shaken off a vibrating oak beam: a wooden rattle and a dull thump |
| `CtGritFall` | 1.5 s | dust and small grit trickling down from old wooden beams, faint dry patter |
| `CtLouvreOpen` | 0.5 s | a row of seven wooden window louvre slats tilting open together on a cord: quick wooden ratchet rattle ending in one clack |
| `CtLouvreShut` | 0.5 s | a row of seven wooden louvre slats slapping shut one after another, fast clack-clack-clack-clack ending in one hard clap |
| `CtLouvreDrop` | 0.4 s | a small wooden toy figure sliding down closed wooden louvre slats, a quick bumpy wooden scrape |
| `CtLeverCreak` | 0.4 s | weight stepping onto a long wooden hammer lever on an iron axle: a short wooden groan and a faint iron catch tick |
| `CtCatchSlip` | 0.25 s | a shallow iron catch slipping free under weight, one sharp metallic clack |
| `CtLeverSwing` | 0.4 s | a heavy wooden hammer lever swinging down fast, a short weighty whoosh |
| `CtChimeNote` | 6.0 s | a medium bronze chime bell struck once by a wooden-shafted hammer that stays resting on it: a clear sweet noon chime note, then a long humming shimmer slowly dying away, natural ring-out |
| `CtCatchGold` | 0.3 s | a small polished brass latch snapping shut, one bright clean click |
| `CtHandStep` | 0.5 s | a giant iron minute hand on a tower clock face jumping forward one step: a heavy clunk with a metallic clatch of gears behind the dial |
| `CtSpadeScrape` | 0.6 s | a heavy iron blade sweeping across a cream stone ledge: rough stone scrape and grit spilling off the edge |
| `CtHandSwept` | 0.5 s | a small wooden toy figure swept off a high ledge by an iron blade: a dull knock then a short falling whoosh |
| `MetalWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure on a polished brass plate set on stone, light ringing tap |
| `DrumWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure on a big hollow wooden drum with iron hoops, boomy hollow knock |
| `SandLand` | 0.4 s ×3 | a small wooden figure landing on loose sand, dull thud with sand scattering (shared with the knight stables) |
| `NetLand` | 0.5 s ×3 | a small wooden figure dropping into a taut rope safety net: springy rope stretch, two small bounces, rope creak |
| `BrassLand` | 0.3 s ×3 | a small wooden figure landing on a brass-capped stone block, bright metallic clank |
| `DrumLand` | 0.3 s ×3 | a small wooden figure landing on a big rolling wooden drum, hollow boom with a faint iron hoop ring |
| `CtRoofSlide` | 1.0 s | a small wooden figure sliding down a steep slate roof, rattling slate scrape |
| `ClimbLadder` | loop 3 s | a small wooden figure climbing a wooden ladder quickly: light hand taps on rungs and creaks (shared with the knight stables) |
| `CtClimbLouvre` | loop 3 s | a small wooden figure climbing up tilted wooden louvre slats: light hand taps, each slat knocking lightly in its catch |
| `CtClimbBeam` | loop 3 s | a small wooden figure clambering up the side of a thick oak beam: dull hand thumps on solid timber, a faint brush of a brass plate |
| `CtPitTone` | loop 12 s | a tall stone room at the bottom of a clock tower: low hollow air, sand faintly shifting, muffled machinery through the ceiling, a thin rope creak, no ticking |
| `CtMachineTone` | loop 12 s | inside an old tower clock machine room: oiled wooden shafts creaking softly, distant smooth gear rumble without any regular ticking, hollow air of a deep weight shaft |
| `CtGoingTrain` | loop 6 s | close to a running brass clock gear train: a very soft continuous whir of small wheels turning, no ticking |
| `CtLoftTone` | loop 12 s | a dark high bell loft: wind whistling through wooden louvres, a very low lingering hum of a great bronze bell, old beams creaking |
| `CtBelfryWind` | loop 12 s | an open bell cote on top of a tower at noon: steady wind under open sky, small bronze bells faintly humming in the wind, a few pigeon wing flaps |
| `CtYardTone` | loop 15 s | a sunny castle courtyard on a festival day at noon: birdsong, distant festival drums and a far brass fanfare and bells, light breeze, no voices, no crowd |
| `CtDialWind` | loop 12 s | strong wind high on the outside of a clock tower over a deep valley, wind brushing a huge metal clock face |
| `CtBridgeTone` | loop 15 s | wind on a high stone bridge between palace towers, a hollow echo under a gate arch, distant festival drums and bells, no voices |

## 8. 확인 상태

목록만 만들었다(2026-12-19). 시간 · 자리는 main의 코드(`RoyalClockTowerTimes` · `ChimeHammers` · 빌더 · `RoyalClockTowerFx`)에서 읽었고, 보이는 재질은 구역 모델 스크립트 · `RESULTS.md`로만 봤다(Unity에서 본 것 아님). 소리 파일 · 코드 없음, 아무도 들어 보지 않았다.

①(1층 진자 구덩이) 들어감(2026-12-19, 사용자 "나이트 마구간이랑 왕실 초상화 사운드 작업이랑 같이 1번 부터 시작"): 째깍 · 딱(A1), 렌즈 바람 · 모래 바람 · 렌즈 맞음 · 매단 곳 삐걱(B1 ~ B4)을 ElevenLabs(흐름 `cDvFHH5DkelD3DAnCcSf`, 프롬프트마다 4 테이크)로 만들어 숫자로 골랐고(`ArtSource/PawnRush/RoyalClockTower/Sound` — `prompts.md` · `bake.py`), `RoyalClockTowerSound.cs`가 공용 시계로 모든 PC에서 같은 순간에 낸다. 렌즈 맞음은 방장 판정 → 코스 히트 80. 모래 구덩이 `CT sand pit`에 `SandFloor`(마구간 모래 테이크를 같이 씀, C1). **사용자가 아직 듣지 않음** — 째깍 · 딱은 귀로 골라야 한다(딱이 째깍보다 분명히 낮아야 함).

②(감는 드럼) 들어감(2026-12-19, 사용자 "확인 2번" — ①은 사용자가 확인): 크랭크 잡기(A2), 드럼 감기 · 멈춤 · 되감김, 추 오름 · 내림(B5 ~ B9). 바닥: 기계실 계단 · 층계참 · 드럼 받침 · 시계공 바닥에 `WoodFloor` + 초상화 회랑 나무 착지(`PgWoodLand`, 같이 씀), 드럼 등에 `WoodFloor` + 새 통 착지 `CtDrumLand0 ~ 2`(C4), 쇠 받침에 새 놋쇠 착지 `CtBrassLand0 ~ 2`(C3). 놋쇠 받침의 걷는 발소리(`MetalFloor`)는 아직 — 공용 발소리 코드를 고쳐야 해서 뺐다. **사용자가 아직 듣지 않음.**

③(기름칠 견습생 · 큰 종) 들어감(2026-12-19, 사용자 "확인 3번" — ②는 사용자가 확인): 견습생 사다리 디딤(A3) · 사다리 오르내림(B10) · 밀쳐 떨어뜨림(B11, 코스 타격 81) · 기름 방울(B12), 망치 두 칸(A4) · 큰 종 '댕'(B13) · 종틀 떨림(B14) · 들보에서 떨어짐(B15, 코스 타격 82) · 부스러기(B16). 바닥: 기름 창고 지붕 · 종루 계단 · 계단 머리 · 걷는 들보 일곱에 `WoodFloor` + 나무 착지(`PgWoodLand`), 들보 옆면 오르기 `CtClimbBeam`(C8), 기름칠 사다리 오르기는 초상화 회랑 `PgClimbLadder`(C6, 같이 씀 — 마구간도 씀), 종 지붕 착지 = 슬레이트 미끄러짐 `CtRoofSlide0`(C5). 그물(C2)은 ④ 정오 망치 몫이라 아직. **사용자가 아직 듣지 않음.**

③→④(덧살 창) · ④(정오 망치) 들어감(2026-12-19, 사용자 "확인 다음 사운드" — ③은 사용자가 확인): 덧살 열림(B17) · 종지기 줄 당김(A5, 경고 0.8초 전) · 덧살 닫힘(B18) · 덧살에서 미끄러짐(B19, 코스 타격 83 — `LouvreWindow.LetGo` 이벤트 새로), 지렛대 삐걱(B20, 밟을 때와 걸림 지점 넘을 때, 열 자루 모두 같은 소리 — 소리로 정답이 새지 않게) · 걸쇠 풀림(B21) · 지렛대 휘두름(B22) · 차임 한 음(B23, 한 테이크를 줄마다 다른 음높이 0 · +2 · +4 · +7 · +9 반음, 무작위 음높이 없음) · 금빛 걸쇠(B24). 바닥: 꼭대기 북 · 남 통로 넷 · 줄 들보 · 덧살 받침 · 지렛대에 `WoodFloor` + 나무 착지(`PgWoodLand`), 열린 덧살 오르기 `CtClimbLouvre`(C7), 망치 밑 그물 착지 `CtNetLand0 - 2`(C2). 종에 폰이 부딪치면 그 줄 음으로 작게(`CtChime` 0.3배 — 12-19 종이 굴대에서 흔들리게 고친 것과 함께, `RoyalClockTowerChimeBells`). 12-19 그물을 밧줄로 계산하게 바꾼 뒤(`RopeNet`)로는 그물 착지가 바닥 충돌체가 아니라 그물 계산에서 난다 — 빠르게 떨어질수록 크게, 온라인에서 다른 사람이 떨어져도(꼭두각시의 내려오는 빠르기로). **사용자가 아직 듣지 않음.**

⑤(쫓아오는 분침) 들어감(2026-12-19, 사용자 "확인 다음 사운드" — ③→④ · ④는 사용자가 확인): 문자판 뒤 톱니 경고 걸림(A6, 바늘이 숫자 턱 XII ~ V로 내려오기 0.6초 전에만), 바늘 한 칸 '쿵'(B25, 째깍마다, 걸음이 끝나는 0.4초에 맞춤), 삽이 턱을 긁음(B26, 가장 큰 순간을 쓸어내는 0.2초에 맞춤), 쓸려 나간 폰(B27, 코스 타격 84 — `MinuteHand.SweptOff` 이벤트 새로). 숫자 턱 · 다리 머리는 돌이라 기본 발소리 · 착지 그대로. 사본 Play(약 13초, XII ~ V): 경고 1.75 · 걸음 0.36 · 긁음 2.45(다음 째깍 0.2초에 가장 큼)초에 차례로 나고, 쓸린 폰 소리 3번 남, ALL PASS. V 다음 빈 반쪽(VI ~ XI)에서 경고 · 긁음이 안 나는 것은 코드로만 봄(검사가 그 전에 끝남). 문자판 밖 바람(D7)은 공간음 차례에. **사용자가 아직 듣지 않음.**

⑤ 분침 소리 다시 뽑음(2026-12-19, 사용자 "큰 시계침 소리가 맷돌 소리 같아 교체 해"): 바늘 한 칸(B25)의 톱니 덜컹과 삽이 턱을 긁는 소리(B26)가 맷돌 가는 소리처럼 들렸음 → 둘 다 가는 소리 없이 새로: B25는 탑시계 탈진기의 또렷한 쇠 '똑'과 짧은 울림, B26은 바늘이 지나가는 '휙'과 턱에 스치는 쇠 '챙' 한 번. 옛 소리는 `raw/replaced_1219/`. 사본 Play ALL PASS(새 소리 불러옴). **사용자가 아직 듣지 않음.**

D(공간음) 들어감(2026-12-19, 사용자 "확인 다음 사운드" — ⑤ 다음; ⑥ 윗궁 다리는 장치가 없어 공간음 D8만): D1 ~ D8 여덟 개를 ElevenLabs 반복 모드로 4개씩 만들어 숫자로 골랐다(기계실은 넷째가 덜 끝나 셋 중에서). `RoyalClockTowerAmbience`(새 파일, 빌더가 붙임): 카메라가 있는 곳의 공간음 하나만 2D로 틀고 나머지는 1.2초에 걸쳐 끈다 — 1층 진자 구덩이(높이 6.5 아래) · 기계실(6.5 ~ 13) · 종루(13 ~ 21.5) · 꼭대기 종각과 덧살 창턱(21.5 위) · 시계 마당(탑 남쪽) · 문자판 밖(탑 북쪽 12.8 위) · 다리 머리 · 문루 · 다리(탑 북쪽 그 아래). 탈진기 톱니 윙윙(D3)은 탈진기 바퀴 자리에서 3D로 2 ~ 12 m. 사본 Play ALL PASS, "공간음 7/7 · 탈진기 톱니 1". 구역이 바뀔 때 소리가 바뀌는 것은 코드로만 봄. 등불 · 축제 깃발(나중 둘)은 게임에 들어오면. **사용자가 아직 듣지 않음.**

**12-19 사용자 "지금까지 한 건 다 확인 했어"** — 여기까지 넣은 것 모두 사용자 확인. 게임 소리(`Assets/Resources`) · 굽는 스크립트 · 이 문서는 main에 커밋 · 푸시, ElevenLabs 테이크(`raw` · `takes`)는 이 PC에만(git 밖).

C-1 놋쇠 받침 · 드럼 등 발소리 들어감(2026-12-20, 놋쇠는 ②에서 뺀 것 — 왕궁 주방이 12-20 공용 `CourseSurfaceSound`에 `step`을 더해 공용 코드를 고치지 않고 됨; 드럼 등은 정할 것 2에 사용자 "같이 만들기"): 쇠 받침 `CT bearing block 1` · `2`에 놋쇠 발소리 `CtBrassStep0 ~ 5`, 감는 드럼 등 `CT winding drum 1 ~ 3 body`에 속 빈 통 발소리 `CtDrumStep0 ~ 5`(나무 표시보다 앞섬) — 걷기 · 달리기 같은 테이크, 착지는 있던 `CtBrassLand` · `CtDrumLand` 그대로(`RoyalClockTowerSound.MarkMachineRoom`). ElevenLabs 4초 걷기 테이크 넷씩에서 걸음을 잘라(주방 통 발소리와 같은 법, `bake.py … steps`) 숫자로 6개씩 골랐다. 이어서 목록 ↔ 코드 점검에서 빠진 것 하나: C5의 다리 머리 처마 `CT porch eave (west)` · `(east)` — 사용자 "붙이기"로 종 지붕과 같은 슬레이트 미끄러짐 착지(`CtRoofSlide0`). **아무도 안 들음, Unity에서 안 봄.**

목록 ↔ 코드 · 파일 점검(2026-12-20, 마구간 · 회랑과 같은 방식): A1 ~ A6 · B1 ~ B27 · C1 ~ C8 · D1 ~ D8이 모두 코드(`RoyalClockTowerSound` · `RoyalClockTowerAmbience`)에 있고, 코드가 부르는 이름 ↔ `Assets/Resources/RoyalClockTowerSfx` 파일 ↔ .meta가 빠짐없이 맞는다(이번 12개 포함 wav 67개, .meta 짝 없는 것 0). 같이 쓰는 것: 회랑 `PgWoodLand0 ~ 2` · `PgClimbLadder`, 공용 모래 `SandWalk` · `SandRun` · `SandLand`(`SandFloor`). 이름이 목록과 다른 것: B23 `CtChimeNote1 ~ 5` → 테이크 하나 `CtChime`을 다섯 음높이로(정할 것 4), C5 `CtRoofSlide` → `CtRoofSlide0`, C6 `ClimbLadder` → 회랑 `PgClimbLadder`, C1 → 공용 모래. 남은 것은 목록이 "게임에 들어오면"이라 한 등불 · 축제 깃발 공간음, 까마귀(PLAN §17, 메모만)뿐. 다리 카펫 띠(정할 것 7)는 권한 대로 기본 돌 발소리.

**12-20 사용자 "이 세션 전부 확인 했고 main에 커밋 푸쉬 해"** — 12-20에 넣은 것 모두 사용자 확인. 게임 파일(`Assets`) · 굽는 스크립트 · 메모 · 이 문서는 main에 커밋 · 푸시, ElevenLabs 테이크(`raw` · `takes`)는 이 PC에만(git 밖).
