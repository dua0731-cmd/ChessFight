# 왕궁 주방 — 소리가 필요한 곳 (R1097, 2026-12-19)

사용자: "왕실 시계탑 초상화 회랑 왕궁 주방도 세션 띄어서 이런 아주 디테일한 상호작용 사운드까지 찾아줘 연무뜰은 아직" — 본보기는 같은 날의 [나이트 마구간 소리 목록](PAWN_RUSH_KNIGHT_STABLES_SFX.md).

- **이 문서는 목록이다.** 소리 파일 · 코드는 아직 없다. 주방에는 지금 **소리가 하나도 없다**(주방 코드 `RoyalKitchen*.cs`에 AudioSource · 효과음 호출 0개, 걷는 면에 재질 표시도 0개).
- 시간은 전부 코드의 값이다 — 장치 `RoyalKitchenTimes`(`Assets/Scripts/PawnRush/RoyalKitchenMovers.cs`), 통구이 `LooseRoasts`(`RoyalKitchenRoasts.cs`), 효과 `RoyalKitchenFx.cs`, 요리사 `KitchenCook`(`RoyalKitchenDressing.Cooks.cs` — 설거지 4초 · 화덕지기 4.8초 고리, 동작은 `ArtSource/PawnRush/RoyalKitchenModels/rk_k3_cook_roles.py`). 장치 시계를 읽어 내면 모든 PC가 같은 순간에 듣는다(대연회장 `GrandBanquetHallSound` · 천문대 방식, 보내는 것 없음).
- 크기 기준은 [경기 오디오 0절](PAWN_RUSH_AUDIO.md): 위험 큰 타격 −18 dB · 보통 한 번 −21 · 작은 소리 −24 · 반복음 RMS −30 · 발소리 −26. 공간음은 대연회장처럼 RMS −34 안팎.
- 본보기: [대연회장 소리 설계](PAWN_RUSH_BANQUET_HALL_SFX.md)(R843 · R844), [나이트 마구간 소리 목록](PAWN_RUSH_KNIGHT_STABLES_SFX.md). 설계서 [분위기](PAWN_RUSH_ROYAL_KITCHEN_DESIGN_v0.1.md#분위기)의 "칼 소리 · 지글거림 · 펌프의 끼익 소리"와 회랑 장면 "김, 칼 소리, 화덕의 불빛"이 이 목록의 뼈대다.
- 장소의 높이는 설계서처럼 **주방 바닥을 0**으로 적는다(구간 틀은 10 m 아래). 칸 번호는 남쪽(입구 쪽)부터.

## 한눈에

| 갈래 | 수 | 무엇 |
|---|---|---|
| A. 장치 신호음 (1순위) | 8 | 맞기 전에 귀로 알려 주는 소리 — 젖은 접시 물방울 · 접시 기대는 '덜컥' · 크랭크 손 바꿈 · 솔 들어오는 '휙' · 펌프 손잡이 바닥 '철컥' · 칼날 '스르릉' · 도마 잡는 손 · 팬 기름 끓어오름 |
| B. 장치 동작 · 맞음 (2순위) | 46 | 장치가 실제로 움직이고 부딪히는 소리, 떨어지는 곳(재 · 화구 · 국솥 · 연기) |
| C. 재질별 발소리 · 착지 · 오르기 (2순위) | 새 발소리 4 + 착지 4 + 오르기 1 (+ 있는 나무 발소리 표시 5곳) | 통 속 젖은 나무 · 쇠판(화구 띠 · 팬) · 구운 고기 · 구리 냄비 / 쇠판 · 도마 · 고기 · 통 속 착지 / 쇠 물관 오르기 |
| D. 공간음 · 분위기 (3순위) | 12 | 지하 주방 전체 · 큰 화덕 불 · 불똥 · 기름 떨어짐 · 아궁이 도랑 · 국솥 · 개수대 물 · 설거지 담당 · 화덕지기 · 화구 열기 · 배식 승강기 · 위층 연회장 |
| E. 이미 있는 공용 소리 | — | 점프 · 다이빙 · 잡기 · 착지 · 낙하 · 복귀 · 체크포인트 · 돌벽 오르기 — 새로 만들지 않는다 |

- 비트 ⑤(헐거운 통구이)에는 **신호음이 없다** — 누가 한가운데를 밟기 전까지 두 고기가 똑같아야 정답이 새지 않는다(설계서 여덟 질문 1). 기름 떨어지는 소리(D4)도 두 고기가 같아야 한다.
- **사람 목소리 · 기합은 넣지 않는다**(요리사 열한 명 모두 체스 기물, R841 폰 반응도 목소리 없음). 요리사가 내는 소리는 손에 든 물건의 소리만(칼 · 솔 · 부지깽이 · 팬 · 밧줄).
- **눕힌 솥은 나무 통이다.** 설계서는 '구리 찜통'이라 적었지만 모델(`rk_k1_scullery.py` `drum()`)은 **참나무 통 살 40장 + 쇠테 셋**이다 — 소리도 젖은 나무 통으로 잡는다(정할 것 3).

## A. 장치 신호음 — 꼭 필요한 것 (1순위)

판정을 읽는 데 필요한 소리. 화면 밖 장치의 박자도 귀로 읽히게 **음색이 서로 다르게** 잡는다 — 물방울 · 도자기 덜컥 · 나무 손잡이와 톱니 · 젖은 솔 휙 · 쇠 펌프 철컥 · 칼날 쇳소리 · 나무 도마 삐걱 · 기름 지글.

| # | 파일(안) | 비트 · 장치 | 언제(장치 시계) | 어디 · 거리 | 크기 | 왜 |
|---|---|---|---|---|---|---|
| A1 | `RkWetPlateDrip` 0.6초 | ① 접시 꽂이 · 줄마다 6초 주기(1줄 0 · 2줄 1.5 · 3줄 3초 엇갈림, `RackAt`), 한 줄의 두 틈(서 x −32.5 · 동 x −29.5)이 3초씩 번갈아 | 틈이 열린 지 2.4 ~ 3.0초(`RackOpen` ~ `RackWarn`) — 물이 뚝뚝 떨어지는 젖은 접시가 틈 위에 들려 있음(효과 `RoyalKitchenFx.Racks` 물방울과 같은 때): **물 뚝뚝 + 젖은 도자기 끼익** | 그 틈 · 2 ~ 14 m | −24 | 0.6초 뒤 접시가 꽂히며 틈 안의 폰을 민다. 틈을 고르는 동안 위를 못 보는 사람에게 |
| A2 | `RkPlateLean` 0.3초 | ① 접시 연쇄(R1079) — 1 · 2줄에서 떨어진 한 움큼이 아랫줄 꽂이에 기댐 | 그 줄의 틈이 열린 지 0.9초(`ChainFall` + `ChainRoll`) — 굴러온 접시가 아랫줄 꽂이에 **'덜컥'** 기댐 | 아랫줄 꽂이 · 2 ~ 14 m | −22 | 0.6초 뒤(1.5초) 그 아래 틈이 열린다 — 바로 뒤따라 세 단을 이어 내려가는 박자 |
| A3 | `RkCrankSwap` 0.8초 | ② 눕힌 통 다섯 · 14초 주기(동쪽 0 ~ 6.4 · 서쪽 7 ~ 13.4) | 5.6 ~ 6.4 · 12.6 ~ 13.4초(`DrumWarn`) — 솥 닦는 담당이 크랭크 바퀴 테를 손 바꿔 잡음: **나무 손잡이 '탁' + 톱니 멈춤쇠 딸깍딸깍**, 통이 느려지는 삐걱 | 칸막이 너머 크랭크 받침(솥 닦는 담당 x −23.9 · z 39.5 앞) · 3 ~ 30 m | −21 | 0.8초 뒤 통이 멈췄다(0.6초) 반대로 돈다 — 통 안에서는 크랭크가 안 보인다 |
| A4 | `RkBrushSwing` 0.5초 | ② 긴 솔 넷 · 9.6초 주기, 틈 2 → 4 → 1 → 3 차례로 2.4초씩(`BrushOrder`) | 문지르기 0.5초 전(`Brush` 단계 1) — 솔이 칸막이 위(4.6 m)에서 틈으로 내려와 들어옴: **젖은 솔 털 '휙' + 물 털림** — 틈 2 9.1 · 틈 4 1.9 · 틈 1 4.3 · 틈 3 6.7초 | 그 틈 · 2 ~ 16 m | −23 | 솔은 4 m 안쪽(사람이 오는 쪽)으로 문지른다. 통 속에서 어느 틈의 솔이 오는지 소리 자리로 |
| A5 | `RkPumpLow` 0.4초 | ②→③ 펌프 손잡이 · 4.4초 주기 | 3.6초 — 내려오던 손잡이가 바닥 멈춤에 **'철컥'** + 물 기둥이 빨려 내려가는 꾸르륵(펌프 담당 손이 붉어지는 3.0 ~ 4.4초 안) | 펌프 고리(x −31, z 57) · 3 ~ 18 m | −21 | 고리를 잡을 수 있는 때(1.2초 — 3.6 ~ 4.4 + 다음 들어 올림 시작)가 막 열린다 |
| A6 | `RkKnifeRing` 0.7초 | ③ 칼잡이 넷(x −20 · −8 · 4 · 16) · 3.6초 주기, 0.9초씩 엇갈림(`ChopAt` 0 · 0.9 · 1.8 · 2.7) | 멈춤의 마지막 0.7초(2.9 ~ 3.6초 — 효과의 칼날 반짝임 `KnifeCues`와 같은 때) — 2.6 m에 든 칼이 처음 자리로 내려오며 **'스르릉'** 쇳소리 | 그 칼날 · 3 ~ 22 m | −22 | 그다음 '통'(B22)부터 1.8초 동안 썬다. 넷이 엇갈려 다음 칼잡이 박자를 귀로 |
| A7 | `RkBoardGrip` 0.6초 | ③→④ 나르는 도마 둘 · 11.2초 주기, 5.6초 엇갈림(`BoardAt`) | 1.4 ~ 2.0초(칼잡이 손이 붉어지는 때의 앞 0.6초) — 칼잡이가 도마 끝을 잡음: **두꺼운 참나무 판 삐걱 + 도마 칼을 '탁' 내려놓음** | 그 도마(x 23.5, z 63 · 67) · 3 ~ 20 m | −24 | 0.6초 뒤 든다 — 그때까지 올라타야 한다 |
| A8 | `RkPanBuild` 1.7초 | ④ 팬 셋 · 4.8초 주기, 팬 1(z 77) 0 · 팬 3(z 88) 1.6 · 팬 2(z 82.5) 3.2초(`TossOrder`) | 예고 1.2초 전부터 예고 끝까지(−1.2 ~ 0.5초) — 효과의 불이 서서히 커지고(`PanBuild` 1.2 · 예고 0.5) 팬이 화구 위에서 덜그럭: **기름이 점점 세게 지글 · 탁탁 튐 + 쇠 팬 덜그럭**, 끝에서 가장 셈 | 그 팬 · 3 ~ 24 m | −21 | 0.5초 뒤 뒤집혀 안의 폰을 3.5 m 던진다. 쇠판 2.1 m에서 다음 팬의 박자를 읽는다 — 이 구간 난이도 4 |

- A8은 12-17 사용자 "팬 뒤집기 구간 불길이 갑자기 확 나게 하지말고 서서히 확나게 해줘"에 맞춘 불의 커짐(1.7초)을 그대로 따른다 — 소리도 갑자기가 아니라 부풀어 오른다.

## B. 장치 동작 · 맞는 소리 (2순위)

### B-① 접시 꽂이 (그릇장 세 단, 10 · 6.7 · 3.4 m)

한 줄의 6초(그 줄의 `RackAt`부터): 서쪽 틈 0초에 열림 → 2.4 ~ 3.0 젖은 접시 예고(A1) → 3.0 ~ 3.25 꽂힘 / 동쪽 틈 3초에 열림 → 5.4 ~ 6.0 예고 → 6.0 ~ 6.25 꽂힘. 열린 자리의 마른 한 움큼은 0 ~ 0.55초 아랫단으로 떨어지고 0.55 ~ 0.9초 북쪽으로 굴러 아랫줄 꽂이에 기대(A2), 1.5초에 아랫줄 한 움큼을 쳐낸다. 3줄의 한 움큼은 세척장 바닥에 떨어져 0.55 ~ 1.25초 첫 통 입구로 굴러가 사라진다.

| # | 파일(안) | 무엇 | 언제(줄의 시계) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B1 | `RkHandfulPull` 0.5초 | 1줄: 설거지 담당이 마른 접시 열 장을 한 움큼 빼 감 — 도자기 겹쳐 '달그락' | 틈이 열리는 0초(1줄만) | 그 틈 · 3 ~ 20 m | −23 |
| B2 | `RkHandfulKnock` 0.4초 | 2 · 3줄: 기대 있던 윗줄 접시가 이 줄 한 움큼을 쳐냄 — 도자기끼리 '쨍' 부딪힘 | 이 줄의 틈이 열리는 0초(= 윗줄 1.5초) | 그 틈 · 3 ~ 20 m | −21 |
| B3 | `RkPlateCrash` 0.5초 | 떨어진 한 움큼이 아랫단 참나무 판자에 '와르르'(깨지지 않음 — 두꺼운 큰 접시) | 0.55초(`ChainFall`) — 1 · 2줄은 판자, 3줄은 세척장 판석 | 내려앉은 자리 · 3 ~ 22 m | −20 |
| B4 | `RkPlateRoll` 0.35 / 0.7초 | 접시 테로 굴러감 '드르르르' — 1 · 2줄은 판자 위 0.35초(끝은 A2 '덜컥'), 3줄은 판석 위 0.7초(끝에 통 입구로 사라짐, 끝소리 없음) | 0.55 ~ 0.9초 · 3줄 0.55 ~ 1.25초 | 접시를 따라 · 2 ~ 16 m | −24 |
| B5 | `RkPlateHit` 0.4초 | 굴러가는 접시에 맞아 북쪽으로 넘어지는 폰(0.9초): 단단한 도자기 '퍽' + 나무 장난감 굴러감 | 0.3 ~ 0.9초 안 맞은 순간(방장 판정 `PlateRacks.Roll`) | 맞은 폰 · 3 ~ 22 m | −19 |
| B6 | `RkWetPlateIn` 0.3초 | 젖은 접시가 꽂이에 미끄러져 꽂힘 '착' + 물 튐(효과 물방울 40개와 같은 순간) | 예고 끝 3.0 · 6.0초(0.25초 `RackDrop`) | 그 틈 · 2 ~ 16 m | −21 |
| B7 | `RkWetPlatePush` 0.3초 | 틈 안의 폰이 젖은 접시에 단 위로 밀려남(넘어지지 않음): 젖은 '철썩' | B6 순간에 틈 안에 폰이 있을 때(방장 판정 `PlateRacks.Push`) | 그 폰 · 2 ~ 16 m | −22 |

- 접시 꽂이에 몸이 부딪히는 소리는 따로 두지 않는다(공용 털썩 · 발소리가 낸다).

### B-② 눕힌 통 굴 (세척장, 통 다섯 z 24 ~ 55)

14초: 0 ~ 6.4 속 바닥이 동쪽으로 초당 1.5 m → 5.6 ~ 6.4 손 바꿈(A3) → 6.4 ~ 7.0 멈춤 → 7.0 ~ 13.4 서쪽 → 12.6 ~ 13.4 손 바꿈 → 13.4 ~ 14 멈춤. 통마다 밑에 참나무 굴림대 둘(R1097 12-17)이 통의 쇠테를 받아 약 10배로 돈다. 솔은 9.6초에 틈 하나씩(A4).

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B8 | `RkDrumRoll` 반복 4초 ×5 | 도는 통: 젖은 참나무 통 살이 우르르 · 쇠테가 굴림대 쇠 고리 위를 구르는 낮은 갈림 · 통 안 물기 찰랑 | 0 ~ 6.4 · 7.0 ~ 13.4초(멈춤 동안 끔, 빠르기는 `DrumSpin`) | 그 통 · 2 ~ 20 m | RMS −30 |
| B9 | `RkDrumStop` 0.5초 | 통이 서는 '덜컹' + 쇠테 끼익 멎음 | 6.4 · 13.4초 | 통 다섯 가운데(소리 하나) · 3 ~ 22 m | −22 |
| B10 | `RkDrumStart` 0.6초 | 반대로 도는 첫 '삐걱 — 우르릉' 출렁임(폰이 휘청이는 순간) | 7.0 · 0(14)초 | 통 다섯 가운데 · 3 ~ 22 m | −21 |
| B11 | `RkCrankGear` 반복 3초 | 칸막이 너머 크랭크 바퀴 · 톱니 · 굴대가 도는 덜거덕(통과 같이 돌고 같이 멈춤 — `CrankWheel`) | B8과 같은 때 | 크랭크 받침 · 3 ~ 25 m | RMS −32 |
| B12 | `RkBrushScrub` 1.2초(12-20부터 한 번 쓸기 0.8초 × 3) | (12-20부터 솔은 틈과 양쪽 통 입구를 남 · 북 · 남으로 1.1 m씩 문지른다 — 쓸 때마다 한 번, 0 · 0.8 · 1.6초) 솔이 통 안을 4 m 문질러 들어옴: 뻣뻣한 젖은 솔 털이 나무를 '쓱싹쓱싹' + 비눗물 튐(효과 `Brushes`의 물 · 거품) | 그 솔의 0 ~ 1.2초(틈 2 0 · 틈 4 2.4 · 틈 1 4.8 · 틈 3 7.2초) | 솔 머리를 따라 · 2 ~ 16 m | −22 |
| B13 | `RkBrushBack` 1.2초 — 12-20부터 없음(B12의 북쪽 쓸기가 그 자리) | 솔을 빼며 가볍게 '쓰윽' | 그 솔의 1.2 ~ 2.4초 | 솔 머리 · 2 ~ 14 m | −26 |
| B14 | `RkBrushOut` 0.5초 | 솔이 칸막이 위로 들려 나감: 긴 막대 '휭' + 물방울 뚝뚝 | 그 솔의 2.4 ~ 2.9초 | 솔 머리 · 3 ~ 14 m | −28 |
| B15 | `RkBrushHit` 0.4초 | 솔 머리에 넘어진 폰(1초): 젖은 솔 '철퍽' + 나무 장난감 굴러감. 들어오며 틈에서 미는 것(넘어지지 않음)은 같은 소리를 작게(−26) | 맞은 순간(방장 판정 `DrumBrush`) | 맞은 폰 · 3 ~ 22 m | −19 |

### B-②→③ 펌프 손잡이 (x −31, 축 6.8 m)

4.4초: 들어 올림 0 ~ 2.0 → 위 2.0 ~ 2.6(2.0에 매달린 사람을 북쪽 작업대로 던짐) → 내려옴 2.6 ~ 3.6 → 아래 3.6 ~ 4.4(A5). 펌프 담당은 펌프 축의 밧줄 드럼을 손으로 당긴다(그림).

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B16 | `RkPumpUp` 2.0초 | 손잡이가 오르는 긴 쇠 '끼이이익' + 밧줄 드럼 감기는 삐걱 + 펌프 몸통에서 물 차오르는 꿀렁 | 0 ~ 2.0초 | 펌프 축 · 3 ~ 25 m | −22 |
| B17 | `RkPumpSpout` 2.6초 | 꼭지에서 돌 개수대로 쏟아지는 물줄기 '콸콸' → 2.0 ~ 2.6초 졸졸(효과 `Pump`의 물줄기 세기와 같게) | 0 ~ 2.6초 | 펌프 꼭지 · 개수대 · 2 ~ 18 m | −24 |
| B18 | `RkPumpTop` 0.5초 | 손잡이가 위 멈춤을 치는 쇠 **'깡'** | 2.0초 | 펌프 축 · 3 ~ 28 m | −19 |
| B19 | `RkPumpThrow` 0.4초 | 매달렸던 폰이 북쪽으로 던져짐 '휙'(0.7초 뒤 도마 줄에 착지 — C2) | 2.0초, 매달린 폰이 있을 때(방장 판정 `PumpHandle.Thrown`) | 그 폰 · 3 ~ 20 m | −22 |
| B20 | `RkPumpDown` 1.0초 | 손잡이가 내려오는 짧은 삐걱(오를 때보다 가볍고 빠름) + 밧줄 풀림 | 2.6 ~ 3.6초 | 펌프 축 · 3 ~ 20 m | −25 |
| B21 | `RkRingStrap` 0.3초 | 고리를 잡을 때 쇠고리가 가죽 끈에 매달려 '찰캉' 흔들림(공용 잡기 '햡' 위에) | 폰이 고리를 잡은 순간(공용 잡기 소리와 같이) | 고리 · 2 ~ 12 m | −26 |

### B-③ 송송 써는 칼 (큰 작업대 도마 줄, 4.4 m)

3.6초(그 칼잡이의 `ChopAt`부터): 0 · 0.45 · 0.9 · 1.35초에 썰기 시작(날이 0.06초에 도마에 닿음, 한 번에 0.6 m씩 서쪽으로) → 1.8초 멈춤: 2.34초까지 칼을 2.6 m로 들고, 3.06 ~ 3.6초 처음 자리로 내림(A6).

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B22 | `RkChop` 0.3초 ×4 테이크 | 큰 칼이 대파를 지나 마구리 도마에 **'통'** + 대파 아삭(효과 대파 조각 16개와 같은 순간) — 네 번이 '통통통통'으로 들리게 테이크를 돌려 씀 | 0.06 · 0.51 · 0.96 · 1.41초 | 그 칼날 · 3 ~ 30 m | −20 |
| B23 | `RkKnifeLift` 0.5초 | 칼을 높이 드는 '휭' | 1.8 ~ 2.34초 | 그 칼날 · 3 ~ 14 m | −28 |
| B24 | `RkLeekSweep` 0.7초 | 칼 옆면으로 썬 대파를 그릇에 쓸어 담음: 도마 위 '사악' + 대파 고리가 그릇에 후드득 | 1.9 ~ 2.6초(설계서 "멈춰 썬 대파를 그릇에 쓸어 담고") | 대파 그릇 · 3 ~ 14 m | −27 |
| B25 | `RkKnifeGraze` 0.4초 | 칼날에 스쳐 서쪽으로 넘어지는 폰(1.2초): 쇠 '팅' + 나무 '퍽' | 썰기가 닿은 순간, 칼날 0.25 ~ 약 0.6 m 안(방장 판정 `ChopperKnife.Hits`) | 그 폰 · 3 ~ 24 m | −19 |
| B26 | `RkKnifeWedge` 0.5초 | 칼날이 폰 한가운데에 박혀 끼임(R1073): 칼이 나무에 '턱' 박히는 소리 — 그 뒤 남은 '통'은 B22가 그대로 냄 | 썰기가 폰 허리 0.25 m 안에 떨어진 순간(방장 판정 `Wedged`) | 그 폰 · 3 ~ 24 m | −19 |
| B27 | `RkKnifeShake` 0.4초 | 멈춤 꼭대기에서 끼였던 폰을 서쪽으로 털어 냄: 칼 '휙' + 빠지는 '톡' | 약 2.34초(칼이 2.6 m에 닿는 때, `ShakenOff`) | 그 폰 · 3 ~ 20 m | −22 |

### B-③→④ 도마째 솥으로 (작업대 동쪽 끝 → 화구)

11.2초(도마 1은 0, 도마 2는 5.6초부터): 작업대 0 ~ 2.0 → 들기 2.0 ~ 3.0(1 m) → 아궁이 도랑 위로 나르기 3.0 ~ 6.2 → 화구 띠 위 1.3 m 6.2 ~ 7.2(뛰어내릴 때) → 국솥 테로 올리기 7.2 ~ 8.0 → 기울이기 8.0 ~ 9.0 → 돌아오기 9.0 ~ 11.2.

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B28 | `RkBoardLift` 1.0초 | 두꺼운 참나무 도마를 대파째 듦: 판이 휘는 삐걱 + 대파 무더기 쏠림 + 도마 칼 덜그럭 | 2.0 ~ 3.0초 | 그 도마 · 3 ~ 20 m | −22 |
| B29 | `RkBoardCarry` 3.2초 | 도랑 위로 나르는 동안 고른 삐걱 + 밑의 잉걸불에서 올라오는 뜨거운 바람(위에 탄 사람에게 들리는 소리) | 3.0 ~ 6.2초 | 도마를 따라 · 2 ~ 16 m | RMS −30 |
| B30 | `RkBoardRise` 0.8초 | 국솥 테(12 m)로 들어 올림 — '늦었다'의 소리: 삐걱 + 도마가 기울기 시작하는 나무 끙 | 7.2 ~ 8.0초 | 그 도마 · 3 ~ 22 m | −23 |
| B31 | `RkBoardTip` 1.0초 | 칼로 쓸어 넣으며 기울임: 대파가 도마 위를 미끄러지는 '스르륵' + 칼 긁힘 | 8.0 ~ 9.0초 | 국솥 테(x 40.2, z 60 · 72) · 3 ~ 22 m | −23 |
| B32 | `RkSoupSplash` 0.8초 | 대파가 큰 국솥에 쏟아짐: 묵직한 국물 '철퍼덕' + 김 '쉬이'(효과 국물 70방울 · 김 22덩이와 같은 순간) | 8.0초 | 그 국솥 · 4 ~ 30 m | −20 |
| B33 | `RkPotFall` 0.6초 | 국솥에 빠진 폰: 깊은 국물 '풍덩' + 김 치익(되살아나기 1.5초) | 기울 때 쏟아진 폰(방장 판정 `CarryBoard.Tipped`) · 국솥 상자(`RK stock pot n (1.5 s)`)에 든 순간 | 그 국솥 · 3 ~ 24 m | −19 |
| B34 | `RkBoardSetDown` 0.4초 | 돌아온 도마를 제 받침에 내려놓는 '쿵' | 11.2초(= 0) | 작업대 끝 · 3 ~ 18 m | −24 |

### B-④ 팬 뒤집기 (화구 앞 띠, 7.4 m)

4.8초(팬 1 0 · 팬 3 1.6 · 팬 2 3.2초부터): 불 커짐 −1.2 ~ 0 · 예고 0 ~ 0.5(A8) → 뒤집기 0.5 ~ 1.2(안의 폰은 0.5 ~ 0.745초에 3.5 m 던져짐) → 가만히 1.2 ~ 4.8. 소스 담당은 제 작은 팬을 1.6초마다 같은 박자로 뒤집는다(그림).

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B35 | `RkPanFlick` 0.7초 | 큰 쇠 팬이 휙 들리며 뒤집힘: 쇠 '덜컹' + 기름 '촤악' + 김 한 줄기 확(효과 김 26덩이) | 0.5초 | 그 팬 · 3 ~ 30 m | −19 |
| B36 | `RkPanLand` 0.3초 | 팬이 화구 위에 도로 내려앉는 쇠 '텅' | 1.2초 | 그 팬 · 3 ~ 20 m | −23 |
| B37 | `RkPanToss` 0.5초 | 팬에서 튀어 오르는 폰: 뜨거운 기름 '치익' + 솟구치는 '휙' | 0.5 ~ 0.745초 안 던져진 순간(방장 판정 `FlipPan.Tossed`) | 그 폰 · 3 ~ 24 m | −19 |
| B38 | `RkPanSimmer` 반복 4초 ×3 | 가만히 있는 팬의 낮은 기름 지글(A8이 이 위로 부풀어 오름) | 1.2 ~ 3.6초(다음 불 커짐 전까지) | 그 팬 · 2 ~ 14 m | RMS −32 |
| B39 | `RkSaucierPan` 0.5초 | 소스 담당의 작은 팬: 지글 + 음식 던져 올림 '착' → 받음 '톡' | 1.6초 고리의 0.62 · 1.14초(`KitchenCook` 소스 담당 · `rk_k3_cook_roles.saucier`) | 소스 담당(x 24, z 84) · 3 ~ 14 m | −30 |

### B-⑤ 헐거운 통구이 (맨틀 11.8 m) — 정답이 새지 않게

밟는 순간 상태라 시계가 없다. 헐거운 고기는 한가운데 4 m에 0.05초 서면 꼬치를 축으로 0.4초 돌고(충돌 1초 없음), 위의 사람을 왼쪽(남쪽) 요리사 바닥으로 던진다(`RoastThrow`). 돈 횟수 · 건넌 표시는 이미 모든 PC로 간다(`LooseRoasts` 4바이트) — 효과의 불길 솟음(`RoyalKitchenFx.Roasts`)처럼 소리도 `Turns(gap, lane)`이 바뀐 순간에 낸다.

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B40 | `RkRoastSwing` 0.6초 | 헐거운 고기가 휙 돎: 쇠 꼬치가 갈퀴 받침에서 **끼익** + 무거운 고기가 뒤집히는 '쿵 · 출렁' + 탄 끈 끝 '툭' | `Turns`가 바뀐 순간(첫 번 반 바퀴, 뒤에 다시 타면 한 바퀴 — 같은 소리) | 그 칸(x `RoastX`, z 101 · 103) · 4 ~ 40 m | −18 |
| B41 | `RkRoastThrow` 0.4초 | 위에 섰던 폰이 남쪽으로 내던져지는 '휙'(앞줄 위 3 · 남 4.5 m/s, 뒷줄 4 · 7.5 m/s) | 돈 순간, 던져진 폰마다(방장 판정 · 빠지면 B40만) | 그 폰 · 3 ~ 24 m | −22 |
| B42 | `RkFireFlare` 1.4초 | 돈 고기 밑의 불이 확 치솟음: 불길 '화르륵' + 기름이 불에 쏟아져 '치이익' + 불똥 타닥(효과 `Flare` 1.4초 · 불똥 70개) | B40과 같은 순간 | 그 칸의 화덕 불 · 4 ~ 40 m | −20 |
| B43 | `RkRoastBaste` 0.6초 | 건너진 좋은 고기가 윤이 남: 기름이 껍질에서 지글 '치익' 한 번(뒤따르는 사람에게 '여기는 건넜다'의 소리 — 흔적은 보여도 되는 것) | `Crossed(gap, lane)`이 처음 켜진 순간 | 그 고기 · 3 ~ 18 m | −26 |

- **돌기 전에는 두 고기에 다른 소리가 없어야 한다**: 기름 떨어지는 소리(D4) · 불 소리(D2)는 칸마다 같게, 헐거운 쪽에 끈이 타는 소리를 넣지 않는다.
- 던져진 폰이 11 m 아래 요리사 바닥에 떨어지는 소리는 공용 털썩 · 낙하가 낸다(받는 상자 5초 동안 바닥에 누움).

### B-떨어지는 곳 (되살아나는 상자)

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B44 | `RkAshPitFall` 0.6초 | 아궁이 도랑(−4 m)의 잿불에 빠짐: 재 '푹' + 잉걸 치익 + 불똥 튐(도마 · 팬에서 떨어진 사람, 되살아나기 1.5초) | `RK ash pit (1.5 s)`에 든 순간 | 그 폰 · 3 ~ 24 m | −19 |
| B45 | `RkBurnerFall` 0.5초 | 띠 동쪽 화구 불 위로 넘어감: 불 '훅' + 쇠판에 지글 | `RK burners behind the strip (1.5 s)`에 든 순간 | 그 폰 · 3 ~ 20 m | −20 |
| B46 | `RkSmokeFall` 0.6초 | 화덕 위 연기 층 · 칸 앞 받는 상자에 듦(되살아나기 2초, 12-20 사용자 "2초로 바꿔"): 짙은 연기 속 먹먹한 '훅' + 불 소리가 가까워짐 | `RK smoke over the hearth's fire (2 s)` · `RK in front of spit rack n (2 s)`에 든 순간 | 그 폰 · 3 ~ 22 m | −22 |

- 국솥은 B33, 요리사 바닥(`RK the cooks' floor … (1.5 s)`)은 공용 털썩으로 충분하다.
- 맞은 소리 · 떨어진 소리를 내는 PC는 아래 5절 · 정할 것 4.

## C. 재질별 발소리 · 착지 · 오르기

공용 발소리 `PawnRushStepSfx`(`Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushStepSfx.cs`)는 엉덩이 밑 바닥 콜라이더의 표시로 재질을 고른다. 지금 있는 재질은 **기본(마른 걸음) · 물(`WetFloor`) · 유리(`GlassFloor`) · 나무(`WoodFloor`) · 초콜릿(`ChocolateFloor`)** 다섯뿐이다. 주방 바닥에는 아직 표시가 하나도 없다(전부 기본 걸음).

### C-1. 걷는 바닥과 재질 (모든 걷는 면)

| 자리(조각 이름) | 보이는 바닥(모델) | 발소리 | 새로? |
|---|---|---|---|
| 시종 회랑 `RK servants' gallery` | 판석(`rk_k1_gallery.py` "the gallery's walk: flagstone") | 기본(마른 돌) | 그대로 |
| 그릇장 세 단 `RK dresser tier 1 ~ 3` | 참나무 판자(`rk_k1_dresser.py` `tiers` — 판자가 x 방향) | 나무 | `WoodFloor` 표시만 |
| 세척장 통로 `RK kitchen floor (west)`(z 20 ~ 61, 통 사이 틈 · 앞뒤) | 판석 + 배수 격자(`rk_k2_floor.py`), 솔 · 펌프 물이 튐 | 기본, 또는 **젖은 판석** — 얕은 물기 '찰박'(물 헤치기보다 얕게) | 정할 것 2 — 권하는 답은 기본 그대로 |
| 눕힌 통 속 `RK pot drum 1 ~ 5`(안쪽 면) | 젖은 참나무 통 살 + 쇠테 띠 + 비눗물 | **통 속 젖은 나무** — 속 빈 통이 울리는 '퉁' + 물기 | **새 `BarrelFloor`** |
| 받침 굴림대 `RK cradle roller 1 ~ 10` | 참나무 굴림대 | 기댈 때뿐(걷는 일 드묾) | `WoodFloor` 표시만 |
| 작업대 도마 줄 `RK worktable (its front not held)` 윗면 | 마구리 참나무 도마를 이어 깐 줄(`rk_k2_worktable.py` `chopping_board` — 깊은 홈) + 대파 조각 | 단단한 나무 '톡' | `WoodFloor` 표시만(대파 밟는 소리는 넣지 않음 — 넣지 않는 것) |
| 나르는 도마 `RK carried board 1 · 2` | 참나무 도마 + 대파 무더기 | 나무 | `WoodFloor` 표시만 |
| 화구 앞 띠 `RK range (its front hot, not held)` 윗면 · `RK front strip's plate` | 리벳 박은 쇠판(`rk_k2_range.py` "the front strip's plate (the way: flush, 2 cm), riveted plates") | **쇠판** — 둔탁한 쇠 '텅' + 리벳 | **새 `IronFloor`** |
| 팬 셋 `RK pan bottom` · `RK pan rim` | 기름 두른 쇠 팬 | 쇠판과 같은 소리(기름 지글은 B38이 팬에서 늘 남) | `IronFloor` 표시 |
| 땔감 더미 계단 `RK firewood step 1 ~ 8` | 장작 통나무(껍질 · 마구리, `rk_k2_firewood.py` `log`) | 나무 — 통나무가 살짝 구르는 '덜그럭'을 원하면 새 테이크 | `WoodFloor` 표시만(정할 것 2) |
| 맨틀 `RK mantel landing` · `RK mantel piece 1 ~ 4` · `RK mantel west end` | 돌 블록 두 단 + 그을음(`rk_k3_hearth.py` `mantel`) | 기본 | 그대로 |
| 통구이 등 `RK roast …`(고기 콜라이더) | 구운 고기 껍질 · 기름 | **구운 고기** — 바삭한 껍질이 눌리는 '빠삭' + 질척한 기름 | **새 `RoastFloor`**(두 고기 모두 같게 — 정답이 새지 않게) |
| 냄비 계단 `RK pot stair step 1 ~ 8` | 엎어 쌓은 구리 냄비 바닥(`rk_k3_serving.py` `pot_stair`) | **구리 냄비** — 속 빈 금속 '둥' 울림 | **새 `CopperFloor`** |
| 배식대 `RK serving gallery` | 판석("K3 serving gallery floor") | 기본 | 그대로 |
| 요리사 바닥 · 아궁이 도랑 바닥 | 판석 · 재와 잉걸 | 떨어진 뒤 되살아나기까지만 | — (B44 · 공용 털썩) |

발소리 테이크 수: 기존처럼 걷기 · 달리기 한 걸음씩 6개씩(유리 R805 방식). 새 재질 넷(통 속 · 쇠판 · 고기 · 구리) × 걷기 / 달리기 = 테이크 8개 묶음.

### C-2. 착지 · 털썩 — 재질별

공용 착지 '톡'(`CourseLandLight`) · '털썩'(`CourseLandFlop`)은 재질을 안 가린다. 주방에서 많이 내려앉는 네 곳은 재질 착지가 있으면 좋다(유리 착지 `GlassLandGain`과 같은 방식).

| # | 파일(안) | 어디 | 무엇 |
|---|---|---|---|
| C1 | `IronLand0 ~ 2` | 화구 앞 띠 · 팬(도마에서 1.3 m 뛰어내림 — 모든 사람이 지나는 곳, 팬에서 3.5 m 튀어 떨어짐) | 쇠판에 '텅' + 리벳 울림 |
| C2 | `BoardLand0 ~ 2` | 작업대 도마 줄(펌프가 던져 0.7초 뒤 내려섬) · 나르는 도마(올라탐) | 두꺼운 도마에 '턱' |
| C3 | `RoastLand0 ~ 2` | 통구이 등(맨틀 토막에서 0.3 m 올라섬) | 고기에 '퍽' + 기름 질척 |
| C4 | `BarrelLand0 ~ 2` | 통 속(통로보다 0.4 m 높은 속 바닥에 뛰어듦, 휩쓸려 통 벽을 타고 미끄러져 구름) | 젖은 나무 통 '퉁' + 물기 |

### C-3. 오르기 — 재질별

공용 벽타기 반복음 `sfx_climb_loop`(R1020)은 '돌벽을 오르는 손 톡톡'이다. 주방에서 오르는 곳은 하나다(설계서 '스테미나': 꼭 올라야 하는 벽이 없다).

| # | 파일(안) | 어디 | 무엇 |
|---|---|---|---|
| C5 | `RkClimbPipe` 반복 3초 | 물관 `RK riser pipe (held)`(펌프 고리를 놓친 사람, 4.4 m) | 쇠 물관을 잡고 오르는 '탕 탕' 속 빈 쇳소리 + 관 속 물 울림 |

## D. 공간음 · 분위기 (3순위)

구간 안에서만(`SectionSoundGate`), 카메라가 있는 곳에 따라 섞는다. 사람 목소리 없음. 큰 화덕 · 아궁이 도랑은 길게 늘어선 불이라 점 하나가 아니라 **선을 따라 가장 가까운 점**에 소리를 둔다(조명 `RoyalKitchenLighting.Fires`가 불을 선 광원으로 쓰는 것과 같게).

| # | 파일(안) | 어디 | 무엇 | 크기 |
|---|---|---|---|---|
| D1 | `RkKitchenTone` 반복 15초 | 주방 전체(회랑 10 m에서는 넓게 · 바닥에서는 가깝게) | 벽돌 둥근 천장 지하실의 넓은 울림, 먼 냄비 · 국자 달그락, 장작 타는 낮은 숨 — 목소리 없음 | RMS −34 |
| D2 | `RkHearthRoar` 반복 8초 | 큰 화덕(북쪽 벽 x −12 ~ 30, 41 m 불 — 선) | 큰 장작불이 낮게 '우르르' 타오름 · 바람 빨려 들어가는 굴뚝 소리 | 3D 4 ~ 40 m, RMS −28 |
| D3 | `RkHearthPop` 0.3초 ×6 | 큰 화덕(선 위 아무 곳) | 장작이 '탁' 튀며 불똥 한 줌(효과 `Hearth`의 0.4 ~ 1.1초마다 불똥 14개 — 그 순간에) | 3D 3 ~ 30 m, −26 |
| D4 | `RkFatDrip` 반복 6초 | 맨틀 밑 꼬치걸이 다섯 칸 | 고기에서 떨어진 기름이 불에 '치익 · 치익'(효과 초당 6방울) — **칸마다 같게** | 3D 3 ~ 20 m, RMS −32 |
| D5 | `RkAshPitLoop` 반복 8초 | 아궁이 도랑(x 28 ~ 34, z 56 ~ 96 — 선) | 낮은 잉걸불 숨 + 작은 불똥 타닥(효과 초당 17개) | 3D 3 ~ 25 m, RMS −32 |
| D6 | `RkStockPot` 반복 6초 ×2 | 국솥 둘(x 44, z 60 · 72) | 큰 국솥이 뭉근히 끓음: 굵은 거품 '보글 · 퍽' + 김 | 3D 3 ~ 25 m, RMS −30 |
| D7 | `RkSinkWater` 반복 8초 | 서쪽 돌 개수대(z 20 ~ 61) | 개수대 물 찰랑 · 꼭지에서 똑똑(펌프 물줄기 B17이 이 위로) | 3D 2 ~ 12 m, RMS −34 |
| D8 | `RkWasher` 4초 고리(시계) | 설거지 담당의 통(x −23, z 15) | 0 ~ 1.6초 솔로 접시를 원 그리며 '뽀득뽀득' → 2.35 ~ 3.25초 통에 헹굼 '첨벙 · 찰랑' → 3.6초 솔 다시 대기(`KitchenCook` `WasherLoop` 4초 · `rk_k3_cook_roles.washer`) | 3D 3 ~ 18 m, −30 |
| D9 | `RkKeeperRake` 4.8초 고리(시계) | 화덕지기(x 20, z 97) | 0 ~ 0.8초 부지깽이를 잉걸에 밀어 넣는 '스륵' → 0.8 ~ 2.4초 두 번 긁음(잉걸 바스락 · 타닥) → 2.8초 잉걸을 뒤집어 불똥 확 → 3.1 ~ 3.8초 빼냄 → 4.8초까지 쉼(`KeeperLoop` 4.8초 · `rk_k3_cook_roles.keeper`) | 3D 3 ~ 20 m, −28 |
| D10 | `RkRangeHeat` 반복 6초 | 화구(띠 동쪽 불구멍 · 화구 가드 뒤) | 달군 쇠판이 '틱 틱' 늘어나는 소리 + 화구 불 낮은 웅웅 | 3D 2 ~ 14 m, RMS −34 |
| D11 | `RkServingLift` 2초 | 배식 승강기(x −35.5, z 109 — 그림) | 20 ~ 40초마다 한 번: 도르래 밧줄 감김 + 위층에서 작은 종 '땡'(연회장으로 음식이 올라감) — 출구 앞 배식대에서만 | 3D 3 ~ 18 m, −30 |
| D12 | `RkBanquetAbove` 반복 15초 | 배식대 · 큰 화덕 위(천장 너머) | 위층 대연회장의 먹먹한 발소리 · 식기 소리(음악 · 목소리 없음) | 2D, RMS −40 |

## E. 이미 있는 공용 소리 — 새로 만들지 않는다

| 무엇 | 소리 | 주방에서 나는 곳 |
|---|---|---|
| 점프 '퐁' · 다이빙 '휙' · 잡기 '햡' · 모서리 잡기 · 잡힌 폰 '뿍' · 연타 | `PawnRushSkillSfx` | 틈으로 내려뛰기, 통 속 뛰어들기 · 솔 넘기, 펌프 고리 잡기, 칼 밑 다이빙, 도마 · 팬 · 장작 · 고기 · 냄비 뛰어오르기, 밀치기 |
| 착지 '톡' · '털썩' | `CourseLandLight` · `CourseLandFlop` | 모든 바닥(C-2를 만들면 그 네 곳만 재질 소리로 바뀜), 요리사 바닥 · 통구이에서 던져진 폰 |
| 기본 발소리 | `PawnRushStepSfx` Walk · Run | 회랑 · 세척장 판석 · 맨틀 · 배식대 |
| 벽타기 반복음 | `sfx_climb_loop` | 지금은 쇠 물관에도 이 돌벽 소리가 남(C5를 만들면 갈음) |
| 낙하 '휘익' · 복귀 차임 | `sfx_fall` · `sfx_respawn` | 회랑 난간 너머(10 m) · 맨틀 남쪽(11.8 m) · 냄비 계단에서의 8 m 규칙, 되살아나는 상자 모두 |
| 체크포인트 · 출발 · 경기 음악 | `sfx_checkpoint` · `sfx_start_go` · `PawnRushRoundMusic` | 구간 공통(체크포인트 열: 작업대 양끝 · 화구 띠 · 맨틀 토막) |

## 넣지 않는 것

- 사람 목소리 · 기합 · 요리사의 외침(체스 기물, R841).
- 요리사들의 발소리(늘 제자리에서 일한다 — 시끄럽기만 함).
- **국솥 뚜껑 달그락** — 뚜껑은 솥 동쪽에 기대 놓여 있고(`rk_k2_range.py` "the lid leaning on the east side") 솥은 열려 끓는다. 뚜껑 소리를 내면 없는 동작을 듣게 된다.
- 헐거운 통구이에만 있는 소리(끈 타는 소리 · 다른 기름 소리) — 정답이 샘.
- 작업대 위 대파 조각을 밟는 소리, 접시 꽂이에 몸이 스치는 소리(공용 발소리 · 털썩으로 충분).
- 길 안내 데칼의 반짝임, 칼날 반짝임 그림 자체, 높은 창 빛, 김 · 연기 그림 효과의 소리(칼날은 내려오는 움직임의 쇳소리 A6만).
- 회색 상자 경고색(붉은 크랭크 · 손 · 테)이 켜지는 소리(예고는 위 A의 실제 동작 소리로).
- 가운데 요리사 자리의 햄 걸이 · 마늘 · 밀가루 자루(길에서 닿지 않음).

## 5. 만드는 법 (구현할 때)

- **코드 한 파일** `Assets/Scripts/PawnRush/RoyalKitchenSound.cs`(대연회장 `GrandBanquetHallSound` 본뜸). `RoyalKitchenBuilder` 끝에서 주방 묶음(구간 안 10 m 아래, 주방 좌표)에 붙인다 — 회색 상자에서도 모델을 입힌 판에서도 같게.
- **장치 시계만 읽는다**(①②③④ · 펌프 · 도마: `RoyalKitchenTimes.RackGap` · `HandfulTrip` · `DrumSpin` · `DrumWarn` · `Brush` · `PumpRaise` · `PumpAtTop` · `Knife` · `Board` · `Pan` · `PanUntilWarn`, 요리사 고리는 `KitchenCook`의 4 · 4.8 · 1.6초). 이 PC가 "그 순간을 막 지났는지"로 낸다(효과 `RoyalKitchenFx`가 `rackWas` · `boardWas` · `panWas` · `knifeHit`로 순간을 잡는 것과 같은 길). 한 걸음이 0.5초보다 길면(첫 프레임 · 끊김 · 늦게 들어옴) 내지 않는다. **시계는 double로 읽는다**(온라인 장치 시계는 유닉스 초 — float로 줄이면 128초마다 멈췄다 튐, PITFALLS 158 · R1118, 주방의 젖은 접시 · 팬 흔들림도 12-18에 이것으로 고침). 보내는 것 없음, 프로토콜 그대로.
- **⑤는 통구이 상태**를 읽는다(`LooseRoasts.Turns(gap, lane)` · `Crossed(gap, lane)` — 이미 모든 PC가 같은 그림을 그리는 값, 4바이트). 판이 처음 보일 때는 내지 않는다(효과의 `warm`과 같게).
- **맞은 소리(B5 · B7 · B15 · B19 · B25 ~ B27 · B33 · B37 · B41)**는 방장(혼자 할 땐 이 PC)이 판정한 순간이다. 두 길 중 하나: ① 공용 효과 순간(`SkillFxKind`)에 새 종류를 올려 모든 PC로(점프 · 잡기 소리와 같은 길 — 모르는 종류는 무시돼 프로토콜 그대로) ② 각 PC가 제 화면의 폰이 넘어지는 것을 보고. 정할 것 4(마구간과 같은 답으로).
- **떨어진 소리(B44 ~ B46 · B33의 상자)**는 각 PC가 제 화면의 폰이 그 상자에 든 것을 보고 낸다(상자는 모든 PC에 있다).
- **발소리 재질**: `Gameplay/BarrelFloor` · `IronFloor` · `RoastFloor` · `CopperFloor` 표시 넷을 새로 만들고 `PawnRushStepSfx`에 클립 묶음을 더한다(유리 · 나무와 같은 길). 주방 쪽은 위 C-1 표의 조각에 표시만 붙인다(빌더가 `WoodFloor`도 같이). 통 속은 통 콜라이더(고리 모양 상자들)에, 고기는 헐거운 · 좋은 고기 모두에.
- 모든 소리는 `SectionSoundGate`를 거친다(구간 안에서만, 효과음 설정을 따름).
- 반복음 동시 수: 통 다섯 중 가까운 둘 · 크랭크 1 · 팬 셋 · 국솥 둘 · 화덕 1 · 도랑 1 · 기름 1 · 공간 1 정도. 한 번 나는 소리는 목소리 14개를 돌려 씀(천문대 · 대연회장과 같은 수). 칼 넷 × 1.8초 동안 네 번(B22)이 가장 촘촘하다 — 가까운 칼 둘만 크게, 나머지는 −6 dB.
- 원본 · 프롬프트 · 굽는 스크립트는 `ArtSource/PawnRush/RoyalKitchen/Sound/`(`prompts.md` · `bake.py` · `picks.json`), 게임 파일 `Assets/Resources/RoyalKitchenSfx/`.

## 6. 먼저 정할 것

| # | 정할 것 | 권하는 답 | 이유 |
|---|---|---|---|
| 1 | 어디까지 만들까 | A 8 + B 46 + C(발소리 넷 · 착지 넷 · 오르기 하나) + D 12 — 1순위 A부터 | A가 없으면 귀로 박자를 못 읽는다. 주방은 장치 일곱이 모두 박자라 A의 값이 특히 크다. D는 마지막 |
| 2 | 발소리 재질을 몇 개 새로 | 넷(통 속 · 쇠판 · 고기 · 구리). 세척장 젖은 판석 · 장작은 지금 소리(기본 · 나무)로 | 넷은 지금 있는 다섯과 확실히 다르다. 젖은 판석은 대부분 통 속을 달려 밟는 일이 적고, 장작은 나무 소리로 읽힌다 — 들어 보고 모자라면 더함 |
| 3 | 눕힌 통의 소리 | 젖은 참나무 통(모델 그대로) | 설계서는 '구리 찜통', 모델은 참나무 통 살 + 쇠테. 보이는 대로 들려야 한다 |
| 4 | 맞은 소리를 어떻게 모든 PC에 | 효과 순간(`SkillFxKind`)에 새 종류 — 프로토콜 그대로 | 방장 판정과 같은 순간이 모든 PC에. 옛 빌드는 무시. 마구간 정할 것 4와 같은 길로 한 번에 |
| 5 | 팬 예고(A8)를 1.7초로 | 그대로 1.7초(불이 커지는 1.2초 + 예고 0.5초) | 12-17 사용자 "서서히 확나게" — 불과 소리가 같이 부풀어야 한다. 0.5초만이면 불보다 늦게 들린다 |
| 6 | 위층 연회장 소리(D12) | 넣지 않거나 아주 작게(−40) | 경기 음악과 겹친다. 넣으면 배식대(출구 앞)에서만 |
| 7 | 테이크 고르기 | A 여덟과 발소리 넷은 사용자가 번호로 듣고, 나머지는 AI가 파형 숫자로 | 대연회장 R844 · 마구간과 같음 |
| 8 | 출구 통과 연출 | 코스 공통을 따름 | 주방만 따로 만들지 않음 |

## 7. ElevenLabs 프롬프트 초안

모두 끝에 `close, dry, no reverb tail, no music, no human voice`를 붙인다. 반복음은 `seamless loop`. 게임의 결: **거인의 주방**(요리사 약 9 m, 물건 다섯 배)이라 물건 소리는 실제보다 크고 무겁게, 폰이 맞는 소리는 나무 장난감 결로(기존 털썩 · 점프와 맞춤).

| 파일 | 길이 | 프롬프트 |
|---|---|---|
| `RkWetPlateDrip` | 0.6 s | a stack of big wet ceramic plates held in the air, water dripping off them in quick heavy drops, a faint wet porcelain squeak |
| `RkPlateLean` | 0.3 s | a stack of large heavy plates rolling to a stop against a wooden rack, one solid wooden clunk with a porcelain clink |
| `RkCrankSwap` | 0.8 s | a giant wooden crank wheel's grip changing hands: a hand slapping a worn oak handle, an iron ratchet pawl clicking three times, the wheel creaking as it slows |
| `RkBrushSwing` | 0.5 s | a long soaking wet scrubbing brush swung down through the air into a barrel, quick bristle whoosh with water flicking off |
| `RkPumpLow` | 0.4 s | a heavy iron water pump handle hitting its bottom stop: a metal clunk and a short gurgle of water sinking in the pipe |
| `RkKnifeRing` | 0.7 s | a huge steel cleaver lowered slowly through the air, a thin rising metallic shing of the blade |
| `RkBoardGrip` | 0.6 s | a huge thick oak chopping board gripped by its end and strained: deep wood creak and a knife set down on it with a tap |
| `RkPanBuild` | 1.7 s | oil in a huge iron frying pan heating up fast on a fire: sizzling growing louder and louder with popping spits, the heavy pan rattling on its burner faster, ending at its peak |
| `RkHandfulPull` | 0.5 s | a handful of ten large ceramic plates pulled out of a wooden plate rack: stacked porcelain clinking and rattling |
| `RkHandfulKnock` | 0.4 s | heavy ceramic plates knocked out of a rack by other plates: sharp porcelain clash and rattle, nothing breaks |
| `RkPlateCrash` | 0.5 s | a stack of thick heavy plates dropping a short way onto wooden planks: a loud ceramic clatter, nothing breaks |
| `RkPlateRoll` | 0.35 s / 0.7 s | big ceramic plates rolling on their rims across wooden planks (and a stone floor): a fast rumbling porcelain rattle |
| `RkPlateHit` | 0.4 s | a small wooden toy figure knocked over by rolling heavy plates: hard porcelain thump then a light wooden tumble |
| `RkWetPlateIn` | 0.3 s | wet ceramic plates sliding down into a wooden rack slot: a wet clack with a small water splash |
| `RkWetPlatePush` | 0.3 s | a small wooden figure shoved back by wet plates: a short wet slap |
| `RkDrumRoll` | loop 4 s | a huge wet oak barrel turning on its side on wooden rollers: rumbling staves, iron hoops grinding over iron collars, water sloshing inside |
| `RkDrumStop` | 0.5 s | a huge rolling wooden barrel jolting to a stop: a deep wooden thunk and a short iron squeal |
| `RkDrumStart` | 0.6 s | a huge wooden barrel starting to roll the other way: a lurching creak and a low wooden rumble starting |
| `RkCrankGear` | loop 3 s | a large wooden crank wheel and iron gears turning steadily behind a wall: rhythmic gear teeth clatter and shaft creak |
| `RkBrushScrub` | 1.2 s | a stiff wet scrubbing brush scrubbing hard inside a wooden barrel, fast scratchy strokes with soapy water splashing |
| `RkBrushBack` | 1.2 s | a wet brush drawn slowly back along wet wood, a light soft scrape |
| `RkBrushOut` | 0.5 s | a long wooden brush pole lifted out and swung aside, low airy whoosh, water dripping |
| `RkBrushHit` | 0.4 s | a small wooden toy figure swatted by a big wet scrubbing brush: a wet bristle slap and a light wooden tumble |
| `RkPumpUp` | 2.0 s | a giant iron hand pump handle hauled up slowly: a long rising iron creak, a rope winding on a wooden drum, water rising in the pipe |
| `RkPumpSpout` | 2.6 s | water gushing from an iron pump spout into a stone sink, strong at first then trailing off to a trickle |
| `RkPumpTop` | 0.5 s | a heavy iron pump handle slamming into its top stop: a loud metallic clang |
| `RkPumpThrow` | 0.4 s | a small object flung off a swinging handle, quick airy whoosh |
| `RkPumpDown` | 1.0 s | an iron pump handle swinging back down, a short lighter creak and a rope running out |
| `RkRingStrap` | 0.3 s | a heavy iron ring on a leather strap grabbed and swinging: a metal clank and leather creak |
| `RkChop` | 0.3 s ×4 | a huge cleaver chopping through a thick leek onto an end-grain wooden block: a deep solid wooden thock with a crisp vegetable crunch |
| `RkKnifeLift` | 0.5 s | a huge cleaver lifted high quickly, a low whoosh |
| `RkLeekSweep` | 0.7 s | the flat of a cleaver sweeping chopped leeks across a wooden board into a bowl: a scraping swish and pieces pattering into the bowl |
| `RkKnifeGraze` | 0.4 s | a small wooden toy figure clipped by a falling steel cleaver: a metallic tink and a hollow wooden knock |
| `RkKnifeWedge` | 0.5 s | a cleaver biting deep into wood and sticking: a heavy wooden chunk |
| `RkKnifeShake` | 0.4 s | something flicked off a raised cleaver: quick whoosh and a light wooden release tok |
| `RkBoardLift` | 1.0 s | a huge oak chopping board heaped with leeks lifted off a table: deep wood creak, the vegetables shifting, a knife rattling on it |
| `RkBoardCarry` | 3.2 s | riding on a big wooden board carried over a pit of hot embers: steady slow wood creaking and a rising rush of hot air from below |
| `RkBoardRise` | 0.8 s | a heavy wooden board lifted higher and starting to tilt, a strained creak |
| `RkBoardTip` | 1.0 s | chopped leeks slid off a tilted wooden board with the flat of a knife: a long sliding rustle and a blade scrape |
| `RkSoupSplash` | 0.8 s | a heap of vegetables dumped into a giant pot of simmering soup: a heavy broth splash and a burst of hissing steam |
| `RkPotFall` | 0.6 s | a small object falling into a deep giant pot of hot soup: a deep plop and a steam hiss |
| `RkBoardSetDown` | 0.4 s | a huge wooden board set down on a wooden block, a solid dull thud |
| `RkPanFlick` | 0.7 s | a giant iron frying pan jerked up and flipped: a heavy iron clunk, a big splash of sizzling oil and a gust of steam |
| `RkPanLand` | 0.3 s | a giant iron pan set back down on an iron stove, a short metallic clank |
| `RkPanToss` | 0.5 s | a small wooden figure tossed out of a hot oily pan: a sharp oil sizzle and an upward whoosh |
| `RkPanSimmer` | loop 4 s | oil gently sizzling in a large iron pan on a low fire, steady soft crackle |
| `RkSaucierPan` | 0.5 s | a small frying pan sizzling, food flipped up and caught again, a light toss and soft tap |
| `RkRoastSwing` | 0.6 s | a huge roast on an iron spit suddenly swinging round: an iron spit squealing in its fork, a heavy meaty whump turning over, a burnt string snapping |
| `RkRoastThrow` | 0.4 s | a small object thrown off a spinning roast, quick whoosh |
| `RkFireFlare` | 1.4 s | fat pouring into a big open fire: the flames flaring up with a roaring whoosh, loud sizzling and crackling sparks |
| `RkRoastBaste` | 0.6 s | hot fat glazing over the crisp skin of a roast, one short bright sizzle |
| `RkAshPitFall` | 0.6 s | a small wooden figure dropping into a pit of hot ash and embers: a soft ashy whump, embers hissing, sparks crackling |
| `RkBurnerFall` | 0.5 s | a small wooden figure tumbling onto a stove's open fire: a fiery whoosh and sizzle on hot iron |
| `RkSmokeFall` | 0.6 s | falling into thick hot smoke over a big fire: a muffled whoomp with the fire's roar swelling close |
| `BarrelWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure inside a big wet wooden barrel, a hollow wooden thump with a little water |
| `IronWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure on a thick riveted iron plate, a dull metallic tonk |
| `RoastWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure on the crisp greasy skin of a huge roast, a crackly squelch |
| `CopperWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure on the bottom of a large upturned copper pot, a hollow metallic bong |
| `IronLand` | 0.4 s ×3 | a small wooden figure landing on a thick iron plate, a heavy metallic tonk with a short ring |
| `BoardLand` | 0.4 s ×3 | a small wooden figure landing on a thick wooden chopping board, a solid wooden thock |
| `RoastLand` | 0.4 s ×3 | a small wooden figure landing on a huge greasy roast, a soft meaty thump with a squelch |
| `BarrelLand` | 0.4 s ×3 | a small wooden figure landing inside a big wet wooden barrel, a hollow boomy thud with a splash |
| `RkClimbPipe` | loop 3 s | a small wooden figure climbing a thick iron water pipe quickly: light hollow metal taps and a faint water resonance inside the pipe, even and steady |
| `RkKitchenTone` | loop 15 s | inside a huge vaulted brick cellar kitchen on a feast day: wide echoing room tone, distant pots and ladles clinking, a low fire breathing, no voices |
| `RkHearthRoar` | loop 8 s | a very long open hearth fire burning strongly under a great chimney, a deep steady roar with air drawn up the flue |
| `RkHearthPop` | 0.3 s ×6 | one log popping in a big fire with a little shower of sparks |
| `RkFatDrip` | loop 6 s | drops of fat dripping into a big fire, scattered short sizzles |
| `RkAshPitLoop` | loop 8 s | a long low bed of glowing embers breathing, faint crackles and ticking sparks |
| `RkStockPot` | loop 6 s | a giant copper pot of soup simmering, thick slow bubbles bursting and steam rising |
| `RkSinkWater` | loop 8 s | water in a long stone sink, gentle lapping and slow drips |
| `RkWasher` | 4.0 s | a big plate scrubbed in circles with a brush (squeaky), then dunked and rinsed in a wooden tub of water with a slosh |
| `RkKeeperRake` | 4.8 s | a long iron poker pushed into hot embers, raked across them twice with crackles, the embers turned up in a burst of sparks, then drawn back out |
| `RkRangeHeat` | loop 6 s | a hot iron kitchen range ticking as the metal expands, a low fire hum under it |
| `RkServingLift` | 2.0 s | a small dumbwaiter rope running over a wooden pulley, then a small bell ringing once far above |
| `RkBanquetAbove` | loop 15 s | heard through a thick stone ceiling: a busy banquet hall above, muffled footsteps and faint clinking dishes, no music, no voices |

## 8. 확인 상태

목록만 만들었다(2026-12-19). 시간 · 자리는 main의 코드(`RoyalKitchenTimes` · `LooseRoasts` · `RoyalKitchenFx` · `KitchenCook`)와 모델 스크립트(`ArtSource/PawnRush/RoyalKitchenModels/`)에서 읽었고, 모델 · 요리사 · 효과는 코드와 문서로만 봤다(Unity에서 본 것 아님). 소리 파일 · 코드 없음, 아무도 들어 보지 않았다.

**12-19, ① 접시 꽂이를 만들었다**(사용자 "나이트 마구간이랑 왕실 초상화 사운드 작업이랑 같이 1번 부터 시작"). A1 · A2 · B1 ~ B7(B3 · B4는 나무 판자 · 세척장 판석 둘로 나눠 11개)을 ElevenLabs에서 4테이크씩 만들어 숫자로 골랐고(`ArtSource/PawnRush/RoyalKitchen/Sound/prompts.md` · `bake.py`, 게임 파일 `Assets/Resources/RoyalKitchenSfx/`), 코드 `Assets/Scripts/PawnRush/RoyalKitchenSound.cs`가 장치 시계로 모든 PC에서 같은 때에 낸다. 맞음 B5 · B7은 방장이 판정한 순간 코스 맞음 소리(종류 80 · 81)로 모든 PC에 보낸다(마구간과 같은 길 — 정할 것 4는 이 답으로). 그릇장 세 단은 나무 발소리(`WoodFloor`) + 회랑의 판자 착지(`PgWoodLand`, 테이크 같이 씀). **아무도 들어 보지 않았다** — A1 · A2는 사용자가 `takes/`에서 귀로 고를 것.

**12-19, ① 접시 꽂이 연출을 다시 만들었다**(사용자 "접시 꽃이는 연출 애니메이션 부터 다시 만들어야 해 지금 너무 부자연스러워" — 고른 답: "설거지 담당의 큰 손", "같이 틈으로 쏟아짐"). 그림만 바뀌고 판정 · 시간(`RackGap` · `HandfulTrip` 충돌)은 그대로다. 젖은 접시는 설거지 담당의 큰 손(새 모델 `rk_k1_hand`, `ArtSource/PawnRush/RoyalKitchenModels/rk_k1_hand.py`)이 위 · 동쪽에서 들고 와(1.8초) 틈 북쪽 낭떠러지 위에 물을 떨구며 들고 있다가(2.4초) 3초에 틈으로 밀어 넣고 놓은 뒤 물러난다. 1줄의 마른 한 움큼은 같은 손이 5.45초부터 위를 걸어 잡아 0초에 북쪽으로 홱 뽑는다. 떨어지는 마른 접시는 한 장씩(새 모델 `rk_k1_plate`, 움직이는 접시 120장) 단 끝에서 아랫단으로 떨어져 튀고, 흔들리며 굴러 아랫줄 꽂이에 기대 선다(0.9초) — 아랫줄 틈이 열리면 그 한 움큼과 함께 다시 쏟아지고, 3줄에서는 세척장 바닥을 굴러 첫 드럼 안으로 들어간다. 코드: `PlateRacks.PosePicture`(`RoyalKitchenMovers.cs`) · 빌더 `Racks()` · 입히기 K1 · 효과 물방울 자리. 소리 시각(0 · 0.55 · 0.9 · 2.4 · 3초)은 새 그림과 맞아 그대로, A1 물소리 자리만 손이 드는 곳으로 옮겼다. Unity 검사 `Run-RoyalKitchen.ps1 -Play` ALL PASS, 연속 장면 `-Shots -Pick rk_seq_racks`(네 방향, 0.15초 간격)로 확인했다. **사용자는 아직 Unity에서 보지 않았다.**

**12-19, 손 다듬기**(사용자가 자유 카메라 사진과 함께 "여기 부분 자연스럽게"). 소매가 6.6 m에서 끝나 위에서 보면 열린 끝이 종이 고깔처럼 보였다 — 소매를 21 m로 늘려 끝을 둥글게 닫고, 손목 위에 부드러운 주름을 넣었다. 손가락 · 엄지는 위 줄만 집어 아래 줄 접시가 허공에 떠 있었다 — 둘 다 선반 줄 아래 아래 줄까지 내려 열 장을 같이 쥐게 했고(엄지는 넓적하게), 모델은 5,200 삼각형. 회색 상자의 소매 막대도 21 m. `-Play` ALL PASS, 그 사진 쪽 장면 `rk_seq_racks_e`로 확인. **사용자는 아직 Unity에서 보지 않았다.**

**12-19, 손을 도르래 바구니로 바꿨다**(사용자 "아니 뭔 고무고무냐? ㅋㅋ" — 하늘에서 21 m 팔이 내려오는 손 — 고른 답 "도르래 바구니"). 손 모델 `rk_k1_hand`(과 스크립트)는 지웠다. 새 모델 `ArtSource/PawnRush/RoyalKitchenModels/rk_k1_hoist.py`: 철망 접시 바구니 `rk_k1_basket`(참나무 바닥 · 가운데 선반, 남쪽이 열림), 1줄 바구니의 갈고리 `rk_k1_hook`, 밧줄 `rk_k1_rope`(코드가 도르래에서 고리까지 늘림), 줄마다 들보 `rk_k1_hoist_1 ~ 3`(서쪽 벽에서 동쪽 판자 위 기둥까지 21 m 높이, 틈마다 도르래), 접시 `rk_k1_plate`. 움직임(`PlateRacks.Basket`): 1.1초 젖은 접시를 담고 내려와 2.4초부터 틈 북쪽 낭떠러지 위, 폰 머리 위(바닥 3 m)에 매달려 물을 떨구고, 2.75초에 내려와 남쪽으로 기울며 랙에 붙어 접시를 틈으로 밀어 넣고(2.95 ~ 3.15), 다시 나가 도르래까지 올라간다(4.6). 1줄 바구니는 5초에 빈 채로 내려와 갈고리를 위 접시 북쪽 테두리에 걸고 0초에 북쪽 위로 당겨 마른 접시를 뽑는다. 젖은 접시는 바구니가 위에 걸려 있을 때 채워진다(보이는 곳에서 따로 채우는 장면은 없음). `-Play` ALL PASS, 연속 장면 다섯 방향으로 확인. 도르래 · 밧줄 소리는 아직 없다. **사용자는 아직 Unity에서 보지 않았다.**

**12-19, 마지막 접시는 바닥에서 깨진다**(사용자 "최종 밑은 깨지게 해줘" — 3줄에서 떨어진 접시가 세척장 바닥에 선 채 첫 드럼으로 굴러 들어갔다). 셋째 단에서 떨어진 접시는 바닥 돌에 닿는 순간 다섯 조각(`rk_k1_shard_1 ~ 5`, `rk_k1_hoist.py`)으로 깨진다. 조각은 접시가 오던 북쪽으로 튀어 납작하게 떨어지고, 미끄러져 멈춘 뒤 1.45 ~ 1.8초에 작아지며 사라진다(`PlateRacks.Shard`). 판정(굴러오는 한 움큼에 넘어짐)은 그대로다. 소리: B3의 3줄은 `RkPlateCrashStone` 대신 새 테이크 `RkPlateShatterStone`(깨짐 + 조각 구르는 소리, ElevenLabs 4개 중 숫자로 4번)을 내고, 3줄의 구르는 소리 `RkPlateRollStone`은 이제 쓰지 않는다(파일은 남김). 연속 장면 f(세척장 바닥 위)로 확인, `-Play` ALL PASS. **사용자는 아직 Unity에서 보지도 듣지도 않았다.**

**12-19, 깨진 조각 다시**(사용자 "왤케 대충 하는 거야 종이가 찢어져 보이잖아 유리가 깨져 보이게 해야지 이 기술 알아와서 연출해" — 다섯 쪽 부채꼴이 잘린 자리가 뚫린 채라 종이처럼 보였다). 게임에서 쓰는 방식을 찾아 그대로 했다: 미리 깨 둔 조각(보로노이 칸으로 접시를 잘라 낸 것)마다 깨진 면을 막고 유약 없는 속살(`plaster` 슬롯, 무광)을 입혔고, 깨진 면은 비스듬하다. 부딪힌 점(테두리의 가장 낮은 곳) 둘레는 잘게, 먼 쪽은 크게 깨진다 — 한 장에 8조각, 깨지는 모양 3가지를 접시마다 번갈아(`rk_k1_shard_<모양>_<조각>`, 24개, `rk_k1_hoist.py`). 움직임(`PlateRacks.Shard`): 작은 조각일수록 빠르고 높게 튀며 세게 돌고, 접시 면을 따라 그리고 옆으로 퍼지며, 바닥에서 두 번 튀고 미끄러져 멈춘 뒤 1.6 ~ 1.95초에 작아지며 사라진다(벽 안쪽, 드럼 앞까지). 깨지는 순간 부스러기와 금박 조각, 먼지가 튄다(`RoyalKitchenFx.Shatter`, `PlateRacks.Broke`). 참고: [Real-Time Brittle Fracture](https://jclucas.github.io/shatter/info.html), [Houdini Shatter](https://www.sidefx.com/docs/houdini/dyno/shatter), [Blender Cell Fracture](https://docs.blender.org/manual/en/4.0/addons/object/cell_fracture.html). 연속 장면 g(바닥 가까이)로 확인, `-Play` ALL PASS. **사용자는 아직 Unity에서 보지 않았다.**

**12-20, 솔 연출을 다시 만들었다**(사용자 "확인 청소도구 움직임 경로를 원통과 원통 사이에 들어가서 위에 부분을 약고정 시킨 뒤 좌우로 움직이게 연출 해", 이어서 "그것도 고쳐줘" — 고른 답 "틈 근처만 쓸기"). 솔은 칸막이 위로 넘어와 틈에 들어온 뒤, 막대 위 끝을 칸막이 너머에 느슨하게 잡은 채 틈과 양쪽 통 입구를 남 · 북 · 남으로 1.1 m씩 문지른다(2.4초, 남쪽으로 쓸 때만 넘어뜨림). 솔 머리는 막대를 따라 돌고, 막대는 늘 틈으로 지나가 통 벽을 뚫지 않는다(`RoyalKitchenTimes.Brush` · `DrumBrush`, 설계서 ② 솔 연출). 연속 장면 `-Shots -Pick rk_seq_brush`(칸막이 너머 · 통 속), `-Play` ALL PASS. **사용자는 아직 Unity에서 보지 않았다.**

**12-20, ② 눕힌 통 굴 소리를 만들었다**(사용자 "확인 다음 사운드"). A3 · A4 · B8 ~ B12 · B14 · B15, 통 속 발소리(C-1 `BarrelFloor`) · 착지(C4)를 ElevenLabs에서 4테이크씩 만들어 숫자로 골랐다(`prompts.md` · `bake.py` — 긴 테이크는 가장 큰 순간 둘레만 잘라 씀). B13(솔 빼기)은 솔이 문지르는 방식이 바뀌어 B12의 쓸기 하나가 됐다. 코드 `RoyalKitchenSound.cs`: 통 다섯이 도는 동안 통마다 반복음(귀에 가장 가까운 축 위의 점에서) + 크랭크 톱니 반복음, 멈추면 0.15초에 꺼짐. 손 바꿈(5.6 · 12.6초), 멈춤 '덜컹'(6.4 · 13.4초), 반대로 출발(7 · 0초). 솔마다 들어오기 0.5초 전 '휙', 쓸 때마다 '쓱싹'(세 번), 빠질 때 '휭'. 솔에 넘어진 폰은 방장 판정 순간 코스 맞음 소리(종류 82, 새 `DrumBrush.Struck`)로 모든 PC에, 틈에서 밀리기만 하면 7 dB 작게. 바닥: 통 속(통 고리 콜라이더 120개)은 속 빈 젖은 통 발소리 `RkBarrelStep0 ~ 5` · 착지 `RkBarrelLand0 ~ 2`, 굴림대는 나무 발소리. 통 속 발소리는 맵 전용 새 표시 대신 공용 `CourseSurfaceSound`에 `step`(발소리 파일 이름)을 더해 `PawnRushStepSfx`가 읽게 했다 — 다른 맵도 표시 클래스 없이 바닥 발소리를 붙일 수 있다. Unity 검사 `-Play`(통 5 · 솔 4 · 크랭크 1, 빠진 파일 없음) · 편집 검사 ALL PASS. **아무도 들어 보지 않았다** — A3 · A4는 사용자가 `takes/`에서 귀로 고를 것(정할 것 7).

**12-20, 솔 쓸기 소리를 한 번 쓸기로 바꿨다**(사용자 "솔로 닦을 때 사운드가 안맞아 1번 닦을 때 사운드는 여러번 슥삭슥삭 거려"). 넣었던 `RkBrushScrub`은 0.8초 안에 '슥삭'이 네 번 들어 있었다(파형으로 세어 확인). 솔이 한 번 쓸 때 한 번만 나도록 '한 번 길게 쓰는 소리'를 1초짜리로 8개 새로 만들어, 쓸기 횟수를 세어 한 번인 것 중에서 골랐다(5번 — 가장 큰 때가 0.4초, 솔이 가장 빠른 쓸기 한가운데와 맞음). 파일 이름 · 나는 때(쓸 때마다 0 · 0.8 · 1.6초)는 그대로. `-Play` ALL PASS. **사용자는 아직 듣지 않았다.**

**12-19 사용자 "지금까지 한 건 다 확인 했어"** — 여기까지 넣은 것 모두 사용자 확인. 게임 소리(`Assets/Resources`) · 굽는 스크립트 · 이 문서는 main에 커밋 · 푸시, ElevenLabs 테이크(`raw` · `takes`)는 이 PC에만(git 밖).

**12-20, ②→③ 펌프 손잡이 소리를 만들었다**(사용자 "확인 다음 사운드"). A5 · B16 ~ B21을 ElevenLabs에서 4테이크씩, 길이를 장치 구간에 맞춰(오름 2초 · 물줄기 2.6초 · 내림 1초) 만들어 숫자로 골랐다(`prompts.md` · `bake.py`). 물줄기 B17만 `picks.json`으로 3번 — 숫자로 고른 4번은 끝에서 가장 세게 쏟아져, 처음 세고 졸졸 줄어드는 3번으로. 코드 `RoyalKitchenSound.cs`가 손잡이 4.4초 시계로 낸다: 0초 끼이익 오름(펌프 축) + 꼭지 물줄기(꼭지), 2.0초 위 멈춤 '깡', 2.6초 내려오는 삐걱(축), 3.6초 바닥 멈춤 '철컥' + 꾸르륵(A5, 손잡이 가운데). 고리를 잡은 폰(B21 '찰캉')과 위에서 던져진 폰(B19 '휙')은 방장이 판정한 순간(`PumpHandle.Gripped` · `Threw`, 새 이벤트) 코스 맞음 소리로 모든 PC에. **맞음 종류를 바꿨다**: 주방의 80 · 81 · 82가 시계탑(80 ~ 84)과 겹쳐서 주방을 90부터로 옮김 — 90 접시 구름 · 91 젖은 접시 밀림 · 92 솔 · 93 펌프 던짐 · 94 고리(프로토콜 그대로, 바이트 값만). C2(도마 줄 착지)는 ③→④ 도마와 함께. **아무도 들어 보지 않았고 Unity에서 보지 않았다** — A5 `RkPumpLow`는 사용자가 `takes/pump_low_1 ~ 4`에서 귀로 고를 것(정할 것 7).

**12-20, ③ 송송 써는 칼 소리를 만들었다**(사용자 "확인 다음 사운드"). A6 · B22 ~ B27과 작업대 도마 착지 C2를 ElevenLabs에서 4테이크씩(썰기는 프롬프트 둘로 8테이크) 만들어 숫자로 골랐다(`prompts.md` · `bake.py`). 코드 `RoyalKitchenSound.cs`가 칼잡이마다 3.6초 시계로 낸다: 썰기 '통'(0.06 · 0.51 · 0.96 · 1.41초, 테이크 넷 `RkChop0 ~ 3`을 돌려 써 '통통통통'), 1.8초 칼 드는 '휭', 1.9초 대파를 그릇에 쓸어 담는 '사악'(그릇에서), 2.88초 칼날 '스르릉'(A6, 칼날 반짝임과 같은 때). 칼 넷이 0.9초씩 엇갈려 겹치므로 귀에 가까운 칼 둘만 제 크기, 나머지는 −6 dB. 스침(B25) · 끼임(B26) · 털어 냄(B27)은 방장 판정 순간(`ChopperKnife.Struck`, 새 이벤트) 코스 맞음 95 · 96 · 97로 모든 PC에. 바닥: 작업대 도마 줄은 나무 발소리(`WoodFloor`) + 착지 `RkBoardLand0 ~ 2`(펌프에 던져져 내려서는 곳). 나르는 도마의 바닥은 ③→④에서. **아무도 들어 보지 않았고 Unity에서 보지 않았다** — A6 `RkKnifeRing`은 사용자가 `takes/knife_ring_1 ~ 4`에서 귀로 고를 것.

**12-20, ③→④ 도마째 솥으로 소리를 만들었다**(사용자 "확인 다음 사운드"). A7 · B28 ~ B34를 ElevenLabs에서 4테이크씩 만들어 숫자로 골랐다(`prompts.md` · `bake.py`). 코드 `RoyalKitchenSound.cs`가 도마마다 11.2초 시계로 낸다: 1.4초 도마 끝 잡음(A7, 칼잡이 손이 붉어질 때), 2.0초 듦, 3.0 ~ 6.2초 도랑 위 삐걱 + 뜨거운 바람(도마마다 제 소리통이 도마를 따라감), 7.2초 국솥 테로 올림, 8.0초 칼로 쓸어 넣음(국솥 테) + 국솥 '철퍼덕'(국물), 11.2초 받침에 내려놓는 '쿵'. 국솥에 빠진 폰(B33)은 모든 PC가 보는 낙하(`KillVolume.Entered`, 상자 이름 `RK stock pot`)라 보내지 않고 그 자리에서. 바닥: 나르는 도마 `RK board`도 나무 발소리 + 도마 착지 `RkBoardLand0 ~ 2`(C2 끝). 국솥 철퍼덕 B32 · 올림 B30 테이크가 목록보다 짧다(0.35 · 0.41초). **아무도 들어 보지 않았고 Unity에서 보지 않았다** — A7 `RkBoardGrip`은 사용자가 `takes/board_grip_1 ~ 4`에서 귀로 고를 것.

**12-20, ④ 팬 뒤집기 소리를 만들었다**(사용자 "확인 다음 사운드"). A8 · B35 ~ B39와 화구 앞 쇠판 C-1 `IronFloor` · C1을 ElevenLabs에서 4테이크씩 만들어 숫자로 골랐다(`prompts.md` · `bake.py`). 코드 `RoyalKitchenSound.cs`가 팬마다 4.8초 시계로 낸다: 3.6초 불이 커지기 시작할 때 기름 지글이 부풀어 0.5초 뒤집힐 때 가장 셈(A8, 1.7초 — 12-17 "서서히 확"과 같은 모양), 0.5초 뒤집힘 '덜컹 촤악'(B35), 1.2초 도로 내려앉는 '텅'(B36), 가만히 있는 1.2 ~ 3.6초엔 팬마다 낮은 지글 반복(B38, 0.3초에 걸쳐 커지고 작아짐). 소스 담당 작은 팬(B39)은 1.6초 박자의 0.62초. 팬에 던져진 폰(B37)은 방장 판정 순간(`FlipPan.Flung`, 새 이벤트) 코스 맞음 98로 모든 PC에. 바닥: 화구 앞 띠(`RK range (its front hot, not held)`)와 팬은 `CourseSurfaceSound`의 쇠 발소리 `RkIronStep0 ~ 5`(통 발소리처럼 테이크에서 걸음을 잘라 냄, 공용 코드 그대로) + 착지 `RkIronLand0 ~ 2`. 사용자 "확인"(12-20) — A8 `RkPanBuild`는 사용자가 `takes/pan_build_1 ~ 4`에서 귀로 고를 것.

**12-20, ⑤ 헐거운 통구이 소리를 만들었다**(사용자 "확인 다음 사운드"). B40 ~ B43과 고기 등 C-1 `RoastFloor` · C3을 ElevenLabs에서 4테이크씩 만들어 숫자로 골랐다(`prompts.md` · `bake.py`). **신호음은 없다** — 누가 한가운데를 밟기 전까지 한 칸의 두 고기는 소리가 똑같다(발소리 · 착지도 두 고기 같은 `RkRoastStep0 ~ 5` · `RkRoastLand0 ~ 2`, 끈 타는 소리 없음). 코드 `RoyalKitchenSound.cs`가 시계가 아니라 통구이 상태(`LooseRoasts.Turns` · `Crossed`, 이미 모든 PC로 가는 4바이트)를 매 프레임 읽는다: 고기의 돈 횟수가 는 순간 그 꼬치에서 '끼익 · 쿵'(B40)과 그 밑 화덕 불이 '화르륵 치이익'(B42, 효과 `Flare`와 같은 순간), 좋은 고기가 처음 건너진 순간 그 서쪽 끝에서 '치익' 한 번(B43). 판이 처음 보일 때는 그때의 값을 받아 두기만 하고, 새 판(횟수가 줆)도 소리 없음. 돈 고기에서 던져진 폰(B41)은 방장 판정 순간(`LooseRoasts.Flung`, 새 이벤트) 코스 맞음 99로 모든 PC에. B40은 테이크가 작아 음량 1로도 목표(−18 dB)보다 약 5 dB 작다. 기름 떨어지는 소리(D4) · 불 소리(D2)는 D 공간음 차례. **아무도 들어 보지 않았고 Unity에서 보지 않았다.**

**12-20, 고기 발소리를 바꿨다**(사용자 "고기 밟았을 떄 풀 소리가 나"). `RkRoastStep0 ~ 5`(`roast_walk` 테이크에서 자른 '빠삭' 걸음)는 소리 힘의 37 ~ 60 %가 4 kHz 위 — 쉭쉭하는 바스락이라 풀로 들렸다. 다시 뽑은 `roast_slap` 4테이크는 몸통 대역이 비어 쓰지 않았고, 사용자가 확인한 통 발소리처럼 80 ~ 300 Hz가 대부분인 고기 착지 테이크(`roast_land` 1 ~ 4)의 첫 0.16초 '퍽'을 걸음으로 잘라 `RkRoastStep0 ~ 3`으로 바꿨다(80 ~ 300 Hz 56 ~ 92 %, 4 kHz 위 1 % 밑; `bake.py` `cut_heads`). 코드는 걸음 수만 4로. 굽는 스크립트는 바뀌지 않은 wav를 다시 쓰지 않는다(열린 Unity가 파일을 잡아 쓰기가 막혔음). **아무도 들어 보지 않았다.**

**12-20, 떨어지는 곳 B44 ~ B46 넣음**(사용자 "확인 다음 사운드", 통구이 · 되살아나기 2초 확인 뒤). ElevenLabs 4테이크씩(`ash_fall` · `burner_fall` · `smoke_fall`), 숫자로 고름: 아궁이 도랑 `RkAshPitFall`(테이크 1, 0.49초 — 재 '푹' + 잉걸 치익), 화구 `RkBurnerFall`(테이크 3, 0.8초 — 불 '훅' + 지글), 연기 · 칸 앞 상자 `RkSmokeFall`(테이크 3, 0.72초 — 먹먹한 '훅'). 코드: `RoyalKitchenSound.Fell`이 국솥(B33)과 같은 길로 상자 이름을 보고 고른다(각 PC가 제 화면에서, 보내는 것 없음). 요리사 바닥 · 깊은 상자는 공용 소리 그대로. 컴파일 · 코어 180 · `-Play` ALL PASS. 사용자 "확인 다음 사운드"(12-20).

**12-20, C 바닥 남은 것 넣음**(사용자 "확인 다음 사운드", B44 ~ B46 확인 뒤). ① 땔감 계단 `RK firewood step 1 ~ 8`: `WoodFloor`(나무 걸음) + 그릇장 단과 같은 판자 착지(초상화 갤러리 `PgWoodLand0 ~ 2`) — 정할 것 2의 권한 답(새 테이크 없음). ② 구리 냄비 계단 `RK pot stair step 1 ~ 8`: 새 `RkCopperStep0 ~ 5`(`copper_walk` 4테이크에서 자름, 속 빈 금속 '둥') · `RkCopperLand0 ~ 2`(`copper_land`). ③ 물관 오르기(C5) `RkClimbPipe` 3초 반복(`pipe_climb` 테이크 3, 쇠 '탕 탕' + 관 속 물) — 공용 벽타기 대신 `CourseSurfaceSound.climb`(공용 코드는 안 고침). 세척장 통로는 정할 것 2의 권한 답대로 기본 돌 그대로. 컴파일 · 코어 180 · `-Play` ALL PASS(로그 "땔감" 포함 나무 21 · 구리 냄비 계단 8 · 물관 1). 사용자 "확인 다음 사운드"(12-20).

**12-20, D 공간음 D1 ~ D12 넣음**(사용자 "확인 다음 사운드", C 바닥 확인 뒤). 새 `RoyalKitchenAmbience.cs`(빌더가 Play에서 붙임): 주방 울림(D1)과 위층 연회장(D12, 화덕 · 배식대 쪽에서만)은 2D, 큰 화덕 · 아궁이 도랑 · 개수대 · 화구는 **선 위 가장 가까운 점**에 소리를 둠, 꼬치걸이 다섯 칸 기름 · 국솥 둘은 제자리. 장작 '탁'(D3)은 효과가 불똥 한 줌을 튀기는 순간 그 자리에서(`RoyalKitchenFx.HearthPopped`, 효과 파일에 이벤트 한 줄), 설거지 담당(D8) · 화덕지기(D9)는 애니메이션과 같은 시계 고리(4초 · 4.8초) 처음마다, 배식 승강기(D11)는 20 ~ 40초마다. ElevenLabs 4테이크씩 숫자로 고름(prompts.md). 컴파일 · 코어 180 · `-Play` ALL PASS(로그 "선 4 · 고정 7 · 빠진 파일 0"). 사용자 "확인 다음 사운드"(12-20).

**12-20, 설거지 소리를 몸짓에 맞춤**(사용자 "설거지 하는 행동이랑 사운드가 안맞아"). 전에는 3.7초짜리 한 테이크를 4초 고리 처음에 틀어, 접시를 들어 보는 동안에도 문지르는 소리가 나고 통에 담그는 순간(2.35초)과 헹굼 소리가 어긋났다. 애니메이션(`rk_k3_cook_roles.washer`) 시간표대로 둘로 나눔: `RkWasherScrub`(1.84초) — 솔이 접시에 닿는 3.6초에 시작해 다음 고리 1.65초까지, `RkWasherRinse`(1.12초) — 통에 담그는 2.35초에. ElevenLabs 4테이크씩 숫자로 고름(문지름 4 · 헹굼 4), 옛 `RkWasher` 지움. 컴파일 · `-Play` ALL PASS. 사용자 "확인"(12-20).

**12-20 사용자 "이 세션 전부 확인 했고 main에 커밋 푸쉬 해"** — 12-20에 넣은 것 모두 사용자 확인. 게임 파일(`Assets`) · 굽는 스크립트 · 메모 · 이 문서는 main에 커밋 · 푸시, ElevenLabs 테이크(`raw` · `takes`)는 이 PC에만(git 밖).
