# 나이트 마구간 — 소리가 필요한 곳 (R1072, 2026-12-19)

사용자: "나이트 마구간 사운드 작업 하려는데 사운드 필요한 곳 자세하게 찾아줘 그리고 나이트 출정 나이트 건초 바닥에 걸을 때 사운드 이런 재질 사운드 모든 상호작용 사운드 다 찾아서 사운드에 넣을거야 디테일한 사운드 까지 찾아서 필요한 곳 알려줘".

- **이 문서는 목록이다.** 소리 파일 · 코드는 아직 없다. 마구간에는 지금 **소리가 하나도 없다**(마구간 코드 `KnightStables*.cs`에 AudioSource · 효과음 호출 0개).
- 시간은 전부 코드의 값이다(`KnightStablesTimes` — `Assets/Scripts/PawnRush/KnightStablesMovers.cs`, 사람 `KnightStablesPeople*` · 마부 `KnightStablesDressing.Groom.cs` · 출정 나이트 `KnightStablesBucking.cs` · 효과 `KnightStablesFx*.cs`). 장치 시계를 읽어 내면 모든 PC가 같은 순간에 듣는다(대연회장 `GrandBanquetHallSound` · 천문대 방식, 보내는 것 없음).
- 크기 기준은 [경기 오디오 0절](PAWN_RUSH_AUDIO.md): 위험 큰 타격 −18 dB · 보통 한 번 −21 · 작은 소리 −24 · 반복음 RMS −30 · 발소리 −26. 공간음은 대연회장처럼 RMS −34 안팎.
- 본보기: [대연회장 소리 설계](PAWN_RUSH_BANQUET_HALL_SFX.md)(R843 · R844). 연출 기획 [FxPlan](ConceptArt/KnightStablesAssets/FxPlan/README.md) 1절의 "소리는 ElevenLabs 테이크를 사용자가 귀로 고른다"를 따른다.

## 한눈에

| 갈래 | 수 | 무엇 |
|---|---|---|
| A. 장치 신호음 (1순위) | 8 | 맞기 전에 귀로 알려 주는 소리 — 콧김 · 건초 드는 소리 · 뚜껑 덜컹 · 빗자루 당김 · 깃발 '탁' · 착지 다가옴 · 풀무 쌕쌕 · 마구 방울 |
| B. 장치 동작 · 맞음 (2순위) | 41 | 장치가 실제로 움직이고 부딪히는 소리 |
| C. 재질별 발소리 · 착지 · 오르기 (2순위) | 새 발소리 4 + 착지 3 + 오르기 2 (+ 있는 나무 · 물 발소리 표시) | 짚 · 건초 · 모래 · 가죽(말 등), 다락 판자 · 물길은 있는 나무 · 물 소리 / 건초 더미 · 짚 · 모래에 털썩 / 나무 사다리 · 가죽 마구 오르기 |
| D. 공간음 · 분위기 (3순위) | 13 | 마방 안 · 다락 · 안마당 · 대장간 · 물길 · 탑과 다리의 바람 · 깃발 · 등불 · 말 대기 소리 |
| E. 이미 있는 공용 소리 | — | 점프 · 다이빙 · 잡기 · 착지 · 낙하 · 복귀 · 체크포인트 · 돌벽 오르기 · 도랑 물보라 — 새로 만들지 않는다 |

- 비트 ⑥(날뛰는 출정 나이트)에는 **신호음이 없다** — 누가 안장을 밟기 전까지 열 마리가 똑같아야 정답이 새지 않는다(설계서 여덟 질문 1 · FxPlan 1절). 대기 소리도 열 마리가 같아야 한다(아래 B-⑥).
- **사람 목소리 · 기합은 넣지 않는다**(일꾼 · 마부 · 조련사 · 말 주인 모두 체스 기물, R841 폰 반응도 목소리 없음). 말 울음(히힝 · 콧김)은 동물 소리라 넣는다.

## A. 장치 신호음 — 꼭 필요한 것 (1순위)

판정을 읽는 데 필요한 소리. 화면 밖 장치의 박자도 귀로 읽히게 **음색이 서로 다르게** 잡는다 — 말 콧김 · 건초 바스락 · 나무 덜컹 · 빗자루 끌림 · 천 '탁' · 바람 가르는 소리 · 풀무 숨 · 쇠 방울.

| # | 파일(안) | 비트 · 장치 | 언제(장치 시계) | 어디 · 거리 | 크기 | 왜 |
|---|---|---|---|---|---|---|
| A1 | `KsSnort` 0.9초 | ① 목 빼는 나이트 6칸 · 7초 주기(위상 0 · 3.5 · 1.2 · 4.7 · 2.4 · 5.9) | 0 ~ 0.9초 — 귀를 젖히고 고개를 쳐들며 **콧김 두 번** + 앞발로 바닥 긁기 | 그 말의 코 · 3 ~ 22 m | −21 | 설계서부터 '콧김 소리 — 예고'. 통로에서 여섯이 엇갈려 다음 칸이 언제 나오는지 귀로 |
| A2 | `KsBaleRaise` 0.8초 | ①→② 건초 계단 · 15초 주기(아래 더미 0 · 위 더미 7.5초 어긋남) | 10.5 · 11.7 · 12.9초 — 일꾼이 건초 단을 들어 올려 그 자리 위에서 버티는 0.8초(던짐 예고) | 들린 건초 단 · 3 ~ 18 m | −24 | 들고 있는 동안이 피할 시간. 바스락 + 쇠스랑 끝 긁힘 |
| A3 | `KsLidRattle` 0.6초 | ② 건초 구멍 뚜껑 4 · 6초 주기(0 · 1.5 · 3 · 4.5초) | 0 ~ 0.6초 — 뚜껑이 걸쇠에서 **점점 세게 덜컹**(12-18 사용자 "예고를 다른 실사로") | 그 뚜껑 · 3 ~ 18 m | −21 | 열리기 직전. 다락이 어둑해 눈보다 귀가 빠르다 |
| A4 | `KsBroomWindup` 0.3초 | ② 빗자루 일꾼 4 | 1.2 · 2.4초 쓸기 바로 전 — 빗자루를 0.35 m 뒤로 당겨 드는 짧은 '스윽'(12-18 `KnightStablesTimes.Broom`) | 빗자루 머리 · 2 ~ 12 m | −26 | 쓸기 예고가 붉은 칸에서 이 동작으로 바뀜. 작게 |
| A5 | `KsFlagSnap` 0.5초 | ③ 조련사 깃발 · 나이트가 떠나는 순간마다 | 깃발 단계 시작에 0.28초 장대를 달려 오르는 줄 '쉭' → 꼭대기에서 진홍 군기가 채찍처럼 **'탁'** 펼쳐짐(`KnightStablesTimes.Flag`의 `snap` 0) | 그 깃발 · 5 ~ 40 m | −20 | 0.8초 뒤 도약 — 탄 사람 · 등 밑에 선 사람 모두 |
| A6 | `KsStompIncoming` 0.8초 | ③ 착지 그림자 · 내려앉기 0.8초 전 | 도약의 마지막 0.8초(`StompShadow`) — 커지는 바람 가르는 소리 + 말의 숨 | 내려앉을 발판(남쪽 · 북쪽 · 떠돈 자리) · 3 ~ 25 m | −22 | 그림자 밑 반지름 1.9 m에 서 있으면 밟힘. 그림자를 못 본 사람에게 |
| A7 | `KsBellowsWheeze` 0.6초 | ④ 굴뚝 3 · 풀무 A(굴뚝 1 · 3, 3.2초) · B(굴뚝 2, 4.0초), 위상 0 · 1 · 1.6 | 0 ~ 0.6초 — 풀무가 **쌕쌕** 빨아들이고 옆구리 구멍이 달아오르며 '후웅' | 그 굴뚝 구멍 · 3 ~ 25 m | −21 | 설계서부터 '빨갛게 · 쌕쌕 소리 — 예고'. 굴뚝 사이 9 m 동안 다음 굴뚝의 박자를 읽는다 |
| A8 | `KsTackJingle` 0.7초 | ⑤ 마구 벽 15고리 · 1.75초마다 하나 | 0 ~ 0.7초 — 장대 갈고리가 마구 윗고리를 걸어 흔듦: **방울 · 버클 짤랑**(설계서 '방울 소리') | 그 마구 · 2 ~ 16 m | −21 | 그 마구를 잡고 있으면 0.7초 뒤 떨어짐. 벽에 붙어 위를 못 보는 동안 |

## B. 장치 동작 · 맞는 소리 (2순위)

### B-정문 · 입구 마당

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B1 | `KsHornDistant` 2초 | 출정 날 먼 나팔(설계서 정문 장면 "출정 날 아침의 마방, 나팔 소리") | 경기 출발 4초 뒤 한 번, 그 뒤 40 ~ 60초마다 한 번. 마구간에 있는 사람은 모두 같은 때 듣는다(R1194, 12-26: PC마다 따로 정하던 것을 구간의 시작 시각에서 센다) | 2D · 멀리 | −30 |

출발 소리(`sfx_start_go`)와 겹치지 않게 구간 들머리에서만(정할 것 3).

### B-① 목 빼는 나이트 (마방 통로)

| # | 파일(안) | 무엇 | 언제(7초 주기) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B2 | `KsHalfDoorBang` 0.4초 | 반문 홈을 말 가슴이 치고 나가는 나무 '쾅' + 경첩 덜컹 | 0.9초(뛰쳐나오기 시작) | 그 반문 · 3 ~ 22 m | −21 |
| B3 | `KsLungeHooves` 1.2초 | 앞발을 접어 올리는 **두 번의 도약** — 짚 깔린 다진 흙에 발굽 네 번 쿵쿵 + 짚 튐 | 0.9 ~ 2.1초 | 그 말 · 3 ~ 22 m | −20 |
| B4 | `KsHorseBump` 0.5초 | 말 몸에 받혀 넘어지는 폰: 둔탁한 몸 '퍽' + 나무 장난감 굴러감 | 뛰쳐나오는 1.2초 동안 폰을 넘어뜨린 순간(방장 판정 → 효과 순간, 아래 5절) | 맞은 폰 · 3 ~ 24 m | −18 |
| B5 | `KsHorseHold` 0.6초 | 통로에 서서 버틸 때 콧바람 '푸르륵' 한 번 | 2.1초 | 그 말의 코 · 3 ~ 16 m | −26 |
| B6 | `KsBackSteps` 3.3초 | 뒷걸음 — 대각 두 발씩 짚 위 발굽 걸음(약 열 걸음, 처음 빠르고 끝 느림) | 2.7 ~ 6.0초 | 그 말 · 3 ~ 16 m | −26 |

### B-①→② 건초 더미 계단

| # | 파일(안) | 무엇 | 언제(15초 주기, 더미마다) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B7 | `KsBaleTake` 0.6초 | 일꾼이 맨 아래 단을 쇠스랑으로 들어 수레 · 옆으로 옮김: 바스락 + 묵직한 '툭' | 6 · 7.5 · 9초 | 그 단 · 3 ~ 18 m | −24 |
| B8 | `KsBaleFall` 0.6초 | 던진 건초 단이 떨어지며 '슈웅' | 11.3 · 12.5 · 13.7초(드는 0.8초 뒤) | 떨어질 자리 · 3 ~ 20 m | −22 |
| B9 | `KsBaleLand` 0.5초 | 제자리에 내려앉음: 둔탁한 건초 '퍽' + 짚 폭발(효과와 같은 순간) | 11.9 · 13.1 · 14.3초 | 그 단 · 3 ~ 22 m | −19 |
| B10 | `KsBaleHit` 0.4초 | 그 자리에 서 있던 폰이 건초에 맞아 넘어짐: 푹신한 '퍽' | B9와 같은 순간, 맞은 폰이 있을 때(방장 판정) | 맞은 폰 · 3 ~ 22 m | −20 |

### B-② 다락 건초 구멍

| # | 파일(안) | 무엇 | 언제(6초 주기, 뚜껑마다) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B11 | `KsLidOpen` 0.4초 | 뚜껑이 들려 열림: 나무 판자 '덜컥' + 경첩 삐걱 | 0.6초 | 그 뚜껑 · 3 ~ 20 m | −21 |
| B12 | `KsBroomSweep` 0.5초 | 비질: 판자 위 짚을 빗자루로 쓸어 '쓰윽' | 1.2 · 2.4초(0.5초씩) | 빗자루 머리 · 3 ~ 16 m | −23 |
| B13 | `KsHayDrop` 1.0초 | 쓸린 건초 · 겨가 구멍으로 쏟아져 아래 마방 건초 더미에 떨어지는 바스락 | 1.4 · 2.6초(쓸기 끝무렵) | 구멍 · 3 ~ 16 m | −26 |
| B14 | `KsLidShut` 0.4초 | 뚜껑이 내려와 닫힘: 묵직한 나무 '쿵' | 3.6초 | 그 뚜껑 · 3 ~ 20 m | −21 |
| B15 | `KsBroomPush` 0.3초 | 비에 쓸린 폰이 구멍 쪽으로 밀림: 빗자루 털 '팍' | 쓸기가 폰을 민 순간(방장 판정) | 그 폰 · 3 ~ 18 m | −22 |
| B16 | `KsHayHeapFall` 0.6초 | 구멍으로 떨어진 폰이 마방 건초 더미에 '푹' 박힘 + 건초 튐(`KnightStablesHayHeap` 짚 폭발과 같은 순간 — 빠를수록 크게) | 조각이 2.5 m/s 넘게 더미에 떨어질 때(각 PC가 제 화면) | 더미 · 3 ~ 20 m | −20 |

### B-③ L자로 뛰는 나이트 (조련장)

나이트는 누가 0.4초 타야 떠난다(`KnMount`) → 깃발 0.8 → 도약 3 → 남쪽 3 → 깃발 0.8 → 돌아오는 도약 3 → 쉼 1초.

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B17 | `KsKnightReady` 0.6초 | 탄 사람을 느낀 말이 발을 구르고 콧김 — 곧 간다 | 탄 지 0.4초(깃발과 같이) | 그 말 · 3 ~ 18 m | −24 |
| B18 | `KsLeapPush` 0.5초 | 돌 발판을 박차는 발굽 '쿵' + 모래 튐 | 도약 시작(가는 길 · 돌아오는 길) | 떠나는 발판 · 4 ~ 30 m | −20 |
| B19 | `KsLeapAir` 3초 | 높이 2.5 m로 나는 3초 — 바람 '휘이' + 마구 짤랑 + 갈기 펄럭(탄 사람에게 들리는 소리) | 도약 중 | 그 말을 따라 · 3 ~ 20 m | RMS −30 |
| B20 | `KsStomp` 0.6초 | 내려앉음: 무거운 발굽 '쿵' + 돌 판 울림 + 모래 고리(효과와 같은 순간) | 도약 끝 | 내려앉은 발판 · 4 ~ 35 m | −18 |
| B21 | `KsStomped` 0.4초 | 밟힌 폰: 둔탁한 '퍽' | B20 순간에 밟힌 폰이 있을 때(방장 판정) | 그 폰 · 3 ~ 24 m | −19 |
| B22 | `KsFlagLower` 0.9초 | 깃발이 내려가며 늘어지는 천 펄럭 + 줄 풀림 | 도약 첫 0.9초(`FlagFall`) | 그 깃발 · 4 ~ 20 m | −28 |
| B23 | `KsStrayBuck` 0.6초 | 떠돈 나이트(셋 중 하나, 씨앗)가 엉뚱한 자리에서 흔들며 **세 번** 뒷발질: 히힝 + 발굽 쾅 | 떠돈 자리에 선 뒤 0.5 · 1.3 · 2.1초(`ShakeKicks`) | 그 말 · 4 ~ 30 m | −20 |
| B24 | `KsStrayRock` 3초 | 떠돈 나이트가 서 있는 3초 내내 흔들리는 발 구름(2.5 Hz) | 떠돈 자리 3초 | 그 말 · 3 ~ 20 m | RMS −30 |

### B-④ 대장간 굴뚝 불티 (동쪽 날개 지붕)

| # | 파일(안) | 무엇 | 언제(굴뚝마다) | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B25 | `KsSparkGust` 0.7초 | 옆구리 구멍에서 불티가 '화악' 뿜어지는 불바람 + 타닥 | 0.6 ~ 1.3초 | 그 굴뚝 구멍 → 서쪽 3 m · 4 ~ 30 m | −19 |
| B26 | `KsSparkHit` 0.4초 | 불티에 맞은 폰: 지글 '치익' + 불씨 튐(맞은 부위가 1.6초 그을림 — `KnightStablesFx.Hit`) | 불티 판정에 맞은 순간(방장 판정) | 그 폰 · 3 ~ 22 m | −19 |
| B27 | `KsEmberSizzle` 1.6초 | 그을린 부위가 식는 잔잔한 지글거림 | B26 뒤 1.6초 | 그 폰을 따라 · 2 ~ 10 m | −30 |
| B28 | `KsChimneyPuff` 0.5초 | 굴뚝 꼭대기 연기 한 덩이 '훅'(풀무가 불 때 짙게) | 불티와 같이(0.6초) | 굴뚝 꼭대기 · 4 ~ 30 m | −28 |
| B29 | `KsRoofSlide` 1.0초 | 불티에 넘어져 30° 지붕을 미끄러져 홈통으로: 기와 · 판자 긁힘 | 넘어진 폰이 지붕 면에서 미끄러지는 동안(각 PC가 제 화면) | 그 폰 · 3 ~ 22 m | −24 |
| B30 | `KsGutterThud` 0.4초 | 홈통 턱에 걸려 멈춤: 쇠 · 나무 '텅' | 홈통에 닿는 순간 | 그 폰 · 3 ~ 20 m | −22 |

### B-⑤ 마구를 걷는 벽 (날개 끝 탑)

마부가 1.75초마다 한 마구: 0 ~ 0.7 갈고리로 흔듦(A8) → 0.7 ~ 1.15 고리에서 들어 올림 → 1.15 ~ 1.65 장대에서 털어 탁자 더미로 → 4.7초에 다시 걸림.

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B31 | `KsTackLift` 0.5초 | 마구가 벽 고리에서 빠짐: 쇠고리 긁힘 + 가죽 삐걱 | 0.7초 | 그 마구 · 2 ~ 16 m | −23 |
| B32 | `KsTackLetGo` 0.3초 | 그 마구를 잡고 있던 폰이 놓침(떨어지는 휘익은 공용 낙하) — 가죽 끈이 손에서 빠지는 '휙' | 0.7초, 잡은 폰이 있을 때 | 그 폰 · 2 ~ 16 m | −22 |
| B33 | `KsTackHeap` 0.5초 | 장대에서 털린 마구가 탁자 더미에 떨어짐: 가죽 '툭' + 쇠 버클 짤랑 | 1.15 ~ 1.65초 사이 떨어지는 순간 | 마부 탁자 · 3 ~ 18 m | −25 |
| B34 | `KsTackHang` 0.3초 | 4초 뒤 마구가 다시 걸림: 가벼운 쇠고리 '찰칵' | 4.7초 | 그 고리 · 2 ~ 12 m | −28 |
| B35 | `KsPoleSwing` 0.4초 | 장대가 다음 마구로 옮겨 갈 때 긴 나무 장대 '휭' | 1.15 ~ 1.75초 | 장대 끝 · 3 ~ 14 m | −30 |

### B-⑥ 날뛰는 출정 나이트 (문루 다리) — 정답이 새지 않게

| # | 파일(안) | 무엇 | 언제 | 어디 · 거리 | 크기 |
|---|---|---|---|---|---|
| B36 | `KsSaddleStep` 0.25초 | 안장에 올라섬: 가죽 안장 삐걱 | 누가 안장에 선 순간 — **두 말 모두 같은 소리** | 그 말 · 2 ~ 12 m | −26 |
| B37 | `KsBuck` 1.0초 | 날뛰는 쪽: 성난 히힝 + 엉덩이 들며 뒷발 '쾅' + 짚 폭발 + 던져진 폰 '휘익'(효과 `BuckingKnights.ThrewAt`과 같은 순간) | 안장에 선 지 0.25초(`KickSettle`) | 그 말 · 4 ~ 35 m | −18 |
| B38 | `KsThrownLand` 0.5초 | 내던져진 폰이 약 6 m 뒤 고르는 자리 짚 위에 '털썩' | 떨어지는 순간(공용 털썩 대신 짚 착지 C-착지로 갈음 가능) | 그 폰 · 3 ~ 22 m | −20 |
| B39 | `KsFret` 3초 | 한 번 날뛴 말: 귀 젖히고 발 구르며 거친 숨(판 내내 — 틀린 흔적) | 던진 뒤부터, 3초마다 다시 뒷발질(`KickRearAgain`) 사이 | 그 말 · 3 ~ 18 m | RMS −30 |
| B40 | `KsRearAgain` 0.8초 | 성난 말이 3초마다 다시 뒷발질: 발굽 '쾅' + 짚 | 던진 순간부터 3초마다 | 그 말 · 4 ~ 30 m | −21 |
| B41 | `KsCalmBow` 0.8초 | 얌전한 쪽이 누가 넘어간 뒤 고개를 숙임: 부드러운 '흐흥' 콧소리 | 처음 넘어간 순간 | 그 말 · 2 ~ 12 m | −28 |

- **대기 소리(D11)는 열 마리가 같아야 한다**: 같은 소리 묶음을 말마다 씨앗이 다른 박자로(연출 기획 '나이트마다 씨앗이 다른 박자'). 날뛸 말만 다른 숨소리를 내면 안 된다.
- 판자 · 난간 · 쇠막대 줄은 소리가 없어도 된다(폰이 부딪히는 소리는 공용 털썩이 낸다).

## C. 재질별 발소리 · 착지 · 오르기

공용 발소리 `PawnRushStepSfx`(`Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushStepSfx.cs`)는 엉덩이 밑 바닥 콜라이더의 표시로 재질을 고른다. 지금 있는 재질은 **기본(마른 걸음) · 물(`WetFloor`) · 유리(`GlassFloor`) · 나무(`WoodFloor`) · 초콜릿(`ChocolateFloor`)** 다섯뿐이다. 마구간 바닥에는 아직 표시가 하나도 없다(전부 기본 걸음).

### C-1. 걷는 바닥과 재질 (모든 걷는 면)

| 자리(조각 이름) | 보이는 바닥 | 발소리 | 새로? |
|---|---|---|---|
| 입구 마당 `KS forecourt` · 안마당 `KS yard south` · `north` · `north end` | 마당 판석(`Z2_F4_yard_paving`) | 기본(마른 돌) | 그대로 |
| 마방 통로 `KS stall aisle floor` | 짙은 짚 바닥 + 3D 짚 가닥(`PR_KS_Floor_AisleStraw`, `Z1_B14_aisle_straw`) | **짚(얕게 깔린)** — 바스락 + 밑의 다진 흙 | **새 `StrawFloor`** |
| 건초 단 계단 `KS bale course` · 받이 단 `KS hay landing`(+ 위 더미) | 건초 단 · 두꺼운 짚 깔개 | **건초 단(푹신하고 탄력)** — 압축된 건초 '푹' | **새 `HayFloor`**(짚과 한 묶음으로 해도 됨 — 정할 것 2) |
| 다락 `KS loft landing` · `walkway` · `… by a ladder hole` · `passage to the hay door` · 뚜껑 `KS hatch lid floor` | 꿀색 판자(`PR_KS_Floor_LoftPlanks`) + 짚 몇 가닥 | **헛간 판자** — 속 빈 나무 '통' + 삐걱 | 나무(`WoodFloor`)를 붙이면 됨. 튜토리얼 외나무다리 소리라 더 '헛간'이길 원하면 새 테이크 |
| 내리막 물길 `KS loft ramp` | 물이 흐르는 나무 홈통(`Z1_B09c_ramp_flume`, `KnightStablesFlume`) | **얕은 물 흐르는 판자** — 찰박 + 나무 | 물(`WetFloor`, 정원 갑문의 '물 헤치기')을 붙이면 됨, 또는 새 '찰박' 테이크 |
| 조련장 링 모래 `Z2_R14_ring_floor` (+ `KS sheet ring sand` 띠) | 훈련장 모래 | **모래** — 사각 '사박' | **`SandFloor` 넣음(12-19)** — 마당 바닥 `KS yard south` · `north` 콜라이더에 붙이고 링 원(중심 0, 50 · 반지름 20 m) 안만 모래 |
| 나이트 돌 발판 `KS knight pad N/S` | 돌판 2 × 2 | 기본 | 그대로 |
| 훈련 나이트 등 `KS training knight top` · 출정 나이트 등 · 안장(말 콜라이더 `KnightStablesHorse.Solidify`의 등 · 안장) | 말 등 · 가죽 안장 | **가죽 · 말 등** — 둔탁하고 부드러운 '툭' + 안장 삐걱 | **새 `SaddleFloor`** |
| 대장간 계단 `KS forge stair`(모델 `Z2_R09_forge_stair`) · 지붕 착지대 `KS roof landing` | 돌 포석 · 탑 위 판석 | 기본 | 그대로 |
| 용마루 통로 `KS ridge catwalk` | 지붕 통로 판자(모델) | 나무(`WoodFloor`) | 표시만 |
| 홈통 `KS gutter wall` · `KS gutter lip` | 납 · 나무 홈통 | 걷는 일은 드묾(B29 · B30이 미끄러짐 · 멈춤) | — |
| 탑 위 `KS wing-end tower` · 문루 위 · 다리 바닥 `KS gatehouse bridge`(지푸라기 밖) · 돌계단 `KS bucking stalls stone step` | 판석(`Z3_F1` · `F2` · `F4`) | 기본 | 그대로 |
| 다리 지푸라기 `KS bucking stalls straw`(입자 짚 `KnightStablesStraw` — 폰이 앉으면 들어감) | 두꺼운 마방 짚 | **짚(두껍게)** — 깊은 바스락 | `StrawFloor`(통로와 같은 소리, 조금 낮게) |
| 마방 건초 더미 `KS stall hay heap` (구멍으로 떨어진 곳) | 건초 더미 | 건초(`HayFloor`) | 위와 같음 |

발소리 테이크 수: 기존처럼 걷기 · 달리기 한 걸음씩 6개씩(유리 R805 방식). 새 재질 넷(짚 · 건초 · 모래 · 가죽) × 걷기 / 달리기 = 테이크 8개 묶음.

### C-2. 착지 · 털썩 — 재질별

공용 착지 '톡'(`CourseLandLight`) · '털썩'(`CourseLandFlop`)은 재질을 안 가린다. 마구간에서 많이 떨어지는 세 곳은 재질 착지가 있으면 좋다(유리 착지 `GlassLandGain`과 같은 방식).

| # | 파일(안) | 어디 | 무엇 |
|---|---|---|---|
| C1 | `HayLand0 ~ 2` | 건초 단 · 받이 단 · 마방 건초 더미 | 건초에 '푹' 박힘(다락에서 떨어진 4.2 m — B16과 같은 순간이면 B16 하나만) |
| C2 | `StrawLand0 ~ 2` | 마방 통로 · 다리 지푸라기(⑥에서 내던져진 폰이 많이 떨어짐) | 짚 위 '털썩' + 바스락 |
| C3 | `SandLand0 ~ 2` | 조련장 모래(③에서 등에서 밀려 떨어짐 · 남쪽 발판에서 뛰어내림) | 모래 '퍽' + 모래알 흩어짐 |

### C-3. 오르기 — 재질별

공용 벽타기 반복음 `sfx_climb_loop`(R1020)은 '돌벽을 오르는 손 톡톡'이다. 마구간에서 오르는 것은 돌벽이 아니라:

| # | 파일(안) | 어디 | 무엇 |
|---|---|---|---|
| C4 | `KsClimbLadder` 반복 3초 | 마방 사다리 `KS stall ladder`(구멍에서 떨어진 뒤) · 굴뚝 청소부 사다리 `KS sweep's ladder`(홈통에서) | 나무 사다리 가로대를 잡고 오르는 '톡 톡' + 삐걱 |
| C5 | `KsClimbTack` 반복 3초 | ⑤ 마구 벽(마구만 잡힘) | 가죽 끈 삐걱 + 버클 · 방울 잘랑(A8 신호음보다 작고 고르게 — 헷갈리지 않게) |

## D. 공간음 · 분위기 (3순위)

구간 안에서만(`SectionSoundGate`), 카메라가 있는 곳에 따라 섞는다. 사람 목소리 없음.

| # | 파일(안) | 어디 | 무엇 | 크기 |
|---|---|---|---|---|
| D1 | `KsAisleTone` 반복 12초 | 마방 통로 · 정문 안(비트 ①) | 실내 마구간: 말이 건초 씹는 소리 · 꼬리 휘두름 · 발 옮김 · 가끔 먼 히힝, 나무 칸막이 삐걱 | RMS −34 |
| D2 | `KsStallHorse` 0.5 ~ 1.5초 × 6 | 장치 아닌 말 13마리(통로 대기 말 — `KnightStablesHorse` idle) | 말마다 자기 박자로 가끔: 콧바람 · 발 구르기 · 칸막이에 몸 비빔 · 짧은 히힝 | 3D 3 ~ 14 m, −30 |
| D3 | `KsLoftTone` 반복 12초 | 다락(비트 ②) | 닫힌 헛간 다락: 들보 삐걱 · 짚 사각거림 · 지붕 위 먹먹한 바람 · 아래층 말 소리가 판자 너머로 | RMS −34 |
| D4 | `KsFlumeLoop` 반복 4초 ×3 | 내리막 물길(`KnightStablesFlume` — 25만 입자) | ① 윗머리 구멍에서 물이 솟는 콸콸 ② 19° 판자를 흘러내리는 얕은 급류(가운데) ③ 아래 격자로 떨어지는 꾸르륵 | 3D 각 3 ~ 25 m, RMS −28 |
| D5 | `KsYardTone` 반복 15초 | 안마당 · 조련장 · 대장간 계단(비트 ③) | 밝은 아침 야외: 새소리 몇 · 먼 대장간 망치 · 먼 말 울음 · 바람 약하게 | RMS −34 |
| D6 | `KsDitchWater` 반복 6초 | 도약 훈련 도랑(물 −0.5 m) | 판자 벽에 찰싹이는 잔물결 | 3D 3 ~ 15 m, RMS −34 |
| D7 | `KsTrough` 반복 6초 | 입구 마당 물통 `KS forecourt trough` · 마당 물통 `KS yard trough` | 물통에 똑똑 떨어지는 물 · 잔잔한 물 | 3D 2 ~ 8 m, RMS −36 |
| D8 | `KsForgeLoop` 반복 8초 | 대장간 마당 문(`KnightStablesLighting.HearthDoor`) · 모루 | 화덕 불 '후우' · 풀무 낮은 숨 · 가끔 모루 망치 '땅 땅'(대장간 안 — 보이지 않음) | 3D 4 ~ 30 m, RMS −30 |
| D9 | `KsRoofWind` 반복 12초 | 동쪽 날개 지붕 · 굴뚝(7 m, 비트 ④) | 지붕 위 바람 + 굴뚝 불 웅웅 + 연기 | RMS −32 |
| D10 | `KsHighWind` 반복 12초 | 날개 끝 탑 · 문루 다리 · 문루 위(11.5 m, 비트 ⑤ · ⑥) | 높은 곳의 바람 + 깃발 · 삼각기 펄럭(`KnightStablesClothZ3`) | RMS −32 |
| D11 | `KsBuckIdle` 0.5 ~ 1.5초 × 6 | 출정 나이트 열 마리 대기(⑥) | 귀 털기 · 꼬리 · 콧김 · 짚 위 발 긁기 · 마구 짤랑 — **열 마리 같은 묶음, 씨앗이 다른 박자**(R1194, 12-26: 말마다 공통 시계로 정해 방장과 참가자가 같은 때 같은 소리를 듣는다. 칸막이 말의 잔소리도 같음) | 3D 3 ~ 14 m, −30 |
| D12 | `KsBannerFlap` 반복 6초 | 통로 양 끝 깃발(`KnightStablesCloth`) · 벽 · 문 깃발 | 무거운 천 깃발이 천천히 부푸는 펄럭 | 3D 2 ~ 10 m, RMS −36 |
| D13 | `KsLantern` 반복 4초 | 문루 등불 4개(`KnightStablesFx` 불꽃) | 작은 불꽃 타닥 | 3D 1 ~ 6 m, RMS −38 |

## E. 이미 있는 공용 소리 — 새로 만들지 않는다

| 무엇 | 소리 | 마구간에서 나는 곳 |
|---|---|---|
| 점프 '퐁' · 다이빙 '휙' · 잡기 '햡' · 모서리 잡기 · 잡힌 폰 '뿍' · 연타 | `PawnRushSkillSfx` | 건초 단 오르기, 나이트 등 오르기, 마구 잡기, 밀치기 |
| 착지 '톡' · '털썩' | `CourseLandLight` · `CourseLandFlop` | 모든 바닥(C-2를 만들면 그 세 곳만 재질 소리로 바뀜) |
| 기본 발소리 | `PawnRushStepSfx` Walk · Run | 판석 · 돌 발판 · 돌계단 |
| 벽타기 반복음 | `sfx_climb_loop` | 지금은 사다리 · 마구 벽에도 이 돌벽 소리가 남(C-3을 만들면 갈음) |
| 도랑 물에 빠짐 — 물보라 · 풍덩 | `GardenSplashPool` → `GardenSplashFx`(정원 물보라 소리, R1072 12-17에 도랑에 붙음) | 도랑 물 |
| 낙하 '휘익' · 복귀 차임 | `sfx_fall` · `sfx_respawn` | 도랑 탈락(`KillVolume`), 8 m 낙하 |
| 체크포인트 · 출발 · 경기 음악 | `sfx_checkpoint` · `sfx_start_go` · `PawnRushRoundMusic` | 구간 공통 |

## 넣지 않는 것

- 사람 목소리 · 기합 · 말 주인의 외침(체스 기물, R841).
- 일꾼 · 마부의 발소리(늘 서서 일한다 — 시끄럽기만 함).
- 날뛸 나이트만 다른 대기 소리(정답이 샘).
- 먼지 · 티끌 · 빛줄기 · 열린 구멍 빛 같은 그림 효과의 소리.
- 회색 상자 경고색이 켜지는 소리(예고는 위 A의 실제 동작 소리로).

## 5. 만드는 법 (구현할 때)

- **코드 한 파일** `Assets/Scripts/PawnRush/KnightStablesSound.cs`(대연회장 `GrandBanquetHallSound` 본뜸). `KnightStablesBuilder` 끝에서 Content에 붙인다 — 회색 상자에서도 모델을 입힌 판에서도 같게.
- **장치 시계만 읽는다**(①②④⑤와 건초 계단: `KnightStablesTimes.Neck` · `HayColumn` · `Hatch` · `Broom` · `Chimney` · `Tack`). 이 PC가 "그 순간을 막 지났는지"로 낸다. 한 걸음이 0.5초보다 길면(첫 프레임 · 끊김 · 늦게 들어옴) 내지 않는다. **시계는 double로 읽는다**(온라인 장치 시계는 유닉스 초 — float로 줄이면 128초마다 멈췄다 튐, PITFALLS 158 · R1118). 보내는 것 없음, 프로토콜 그대로.
- **③ · ⑥은 장치 상태**를 읽는다(누가 탔는지 · 날뛰었는지 — 훈련 나이트의 `Ride` 단계 · `BuckingKnights.ThrewAt`). 이미 모든 PC가 같은 그림을 그리는 값이라 소리도 같이 따라간다.
- **맞은 소리(B4 · B10 · B15 · B21 · B26 · B32)**는 방장(혼자 할 땐 이 PC)이 판정한 순간이다. 두 길 중 하나: ① 공용 효과 순간(`SkillFxKind`)에 새 종류를 올려 모든 PC로(점프 · 잡기 소리와 같은 길 — 모르는 종류는 무시돼 프로토콜 그대로) ② 각 PC가 제 화면의 폰이 넘어지는 것을 보고(천문대 광선 맞음처럼 드물게 PC끼리 다를 수 있음). 정할 것 4.
- **발소리 재질**: `Gameplay/StrawFloor` · `HayFloor` · `SandFloor` · `SaddleFloor` 표시 넷을 새로 만들고 `PawnRushStepSfx`에 클립 묶음을 더한다(유리 · 나무와 같은 길). 마구간 쪽은 위 C-1 표의 조각 · 말 콜라이더에 표시만 붙인다(빌더가 `WoodFloor`/`WetFloor`도 같이).
- 모든 소리는 `SectionSoundGate`를 거친다(구간 안에서만, 효과음 설정을 따름).
- 반복음 동시 수: 물길 3 · 공간 1 ~ 2 · 대장간 1 · 깃발 · 등불 몇 · 가까운 말 대기 셋 정도. 한 번 나는 소리는 목소리 14개를 돌려 씀(천문대 · 대연회장과 같은 수).
- 원본 · 프롬프트 · 굽는 스크립트는 `ArtSource/PawnRush/KnightStables/Sound/`(`prompts.md` · `bake.py` · `picks.json`), 게임 파일 `Assets/Resources/KnightStablesSfx/`.

## 6. 먼저 정할 것

| # | 정할 것 | 권하는 답 | 이유 |
|---|---|---|---|
| 1 | 어디까지 만들까 | A 8 + B 41 + C(발소리 넷 · 착지 셋 · 오르기 둘) + D 13 — 1순위 A부터 | A가 없으면 귀로 박자를 못 읽는다. D는 마지막 |
| 2 | 짚과 건초를 한 소리로 할까 | 둘로(통로 · 다리의 얕은 짚 = 바스락, 건초 단 · 더미 = 푹신한 '푹') | 사용자 "건초 바닥에 걸을 때" — 건초 단 위는 밟는 느낌이 다르다 |
| 3 | 먼 나팔(B1) | 구간 들머리에서 한 번 + 40 ~ 60초마다 작게 | 설계서 정문 장면. 출발 나팔과 겹치지 않게 첫 번은 입장 뒤 3초 |
| 4 | 맞은 소리를 어떻게 모든 PC에 | **정함(사용자 12-19 "맞는 소리는 모든 pc 에 내고")** — 효과 순간의 코스 맞음(`SkillFxKind.CourseHit` · `Gameplay.CourseHitSound`, 차고 마당 · 금고와 같은 길)에 마구간 종류 번호 60번대, 프로토콜 그대로 | 방장 판정과 같은 순간이 모든 PC에. 옛 빌드는 모르는 번호를 무시 |
| 5 | 테이크 고르기 | A 여덟과 발소리 넷은 사용자가 번호로 듣고, 나머지는 AI가 파형 숫자로 | 대연회장 R844와 같음 |
| 6 | 출구 통과 연출(삼각기 · 손짓 · 첫 통과 나팔) | 코스 공통을 따름(FxPlan 7절 3 — 12-17 권한 안에서 공통으로 정함) | 마구간만 따로 만들지 않음 |
| 7 | 다른 맵과 겹치는 소리 | **정함(사용자 12-19 "겹치는 테이크는 맵끼리 하나를 같이 써")** — 나무 사다리 오르기 · 모래 착지 등은 한 테이크를 맵끼리 같이 쓴다(먼저 만든 맵의 것을 다음 맵이 씀) | 같은 재질이 맵마다 다르게 들리지 않게, 크레딧도 아낌 |

## 7. ElevenLabs 프롬프트 초안

모두 끝에 `close, dry, no reverb tail, no music, no human voice`를 붙인다. 반복음은 `seamless loop`. 게임의 결: 살아 있는 말이 아니라 **나무로 깎은 체스 나이트지만 진짜 말처럼 움직인다** — 말 소리는 실사로, 폰이 맞는 소리는 나무 장난감 결로(기존 털썩 · 점프와 맞춤).

| 파일 | 길이 | 프롬프트 |
|---|---|---|
| `KsSnort` | 0.9 s | a stabled warhorse getting agitated: two sharp forceful snorts through the nostrils with a hoof scraping straw-covered packed earth once |
| `KsBaleRaise` | 0.8 s | a heavy hay bale lifted overhead on a pitchfork and held: dry hay rustling and crackling, a faint metal tine scrape |
| `KsLidRattle` | 0.6 s | a wooden barn floor hatch lid rattling against its iron latch, three knocks growing louder and faster |
| `KsBroomWindup` | 0.3 s | a stiff straw broom drawn back quickly over wooden planks, short dry swish |
| `KsFlagSnap` | 0.5 s | a rope zipping through a small pulley up a flagpole, then a heavy crimson banner cracking open in the wind like a whip |
| `KsStompIncoming` | 0.8 s | a large horse falling from a jump: rising air whoosh and a heavy breath, getting closer, ending just before impact |
| `KsBellowsWheeze` | 0.6 s | a large leather blacksmith bellows drawing in with a wheezing hiss and a fire vent glowing hotter with a low rising whoomp |
| `KsTackJingle` | 0.7 s | a hook on a long wooden pole shaking a hanging leather horse harness: small bells and brass buckles jingling briskly |
| `KsHornDistant` | 2.0 s | a distant castle horn call across a courtyard on the morning knights ride out, two notes, far away and airy |
| `KsHalfDoorBang` | 0.4 s | a horse barging out through a wooden stable half door: wooden bang and a rattling hinge |
| `KsLungeHooves` | 1.2 s | a horse bolting two big strides out of a stall: four heavy hoof thuds on straw over packed earth, straw scattering |
| `KsHorseBump` | 0.5 s | a small wooden toy figure knocked over by a horse's chest: dull body thump then a light wooden tumble |
| `KsHorseHold` | 0.6 s | a horse standing still blowing out through its lips, soft fluttering snort |
| `KsBackSteps` | 3.3 s | a horse backing slowly into its stall on straw: about ten unhurried hoof steps in diagonal pairs, slowing at the end |
| `KsBaleTake` | 0.6 s | a hay bale pulled off a stack with a pitchfork and set down: rustle and a soft heavy thump |
| `KsBaleFall` | 0.6 s | a hay bale tossed through the air: short airy whoosh with loose hay fluttering |
| `KsBaleLand` | 0.5 s | a hay bale landing hard on a stack: deep soft thud and a burst of crackling straw |
| `KsBaleHit` | 0.4 s | a small wooden toy figure hit by a falling hay bale: muffled soft thump |
| `KsLidOpen` | 0.4 s | a heavy wooden floor hatch lid lifted open: wooden clunk and a short hinge creak |
| `KsBroomSweep` | 0.5 s | one firm stroke of a stiff straw broom sweeping hay across wooden loft planks |
| `KsHayDrop` | 1.0 s | loose hay and chaff swept through a hole falling onto a hay pile below, soft rustling cascade |
| `KsLidShut` | 0.4 s | a heavy wooden floor hatch lid dropping shut: solid hollow wooden thud |
| `KsBroomPush` | 0.3 s | a small wooden toy figure swept by a broom: brisk bristle swat |
| `KsHayHeapFall` | 0.6 s | something small falling into a deep loose hay pile: soft muffled whump and straw spraying out |
| `KsKnightReady` | 0.6 s | a horse shifting its weight eagerly: two quick hoof stamps on stone and a short snort |
| `KsLeapPush` | 0.5 s | a horse pushing off a stone block into a big jump: heavy hoof strike on stone with sand spraying |
| `KsLeapAir` | 3.0 s | riding a leaping horse through the air: steady wind rush, light harness jingle, mane flapping |
| `KsStomp` | 0.6 s | a heavy horse landing from a big jump on a stone pad: deep hoof impact with a stone thud and sand burst |
| `KsStomped` | 0.4 s | a small wooden toy figure stomped flat by a hoof: dull heavy thump |
| `KsFlagLower` | 0.9 s | a banner sliding down a flagpole, cloth flapping limply, rope running loose |
| `KsStrayBuck` | 0.6 s | an upset horse bucking once: angry squeal-whinny and a hard double hind hoof kick |
| `KsStrayRock` | 3.0 s | a restless horse rocking and stamping in place on cobblestones, quick uneven hoof stamps |
| `KsSparkGust` | 0.7 s | a burst of hot embers blasted sideways out of a chimney vent: fiery whoosh with crackling sparks |
| `KsSparkHit` | 0.4 s | hot sparks striking a small wooden figure: sharp sizzle and crackle |
| `KsEmberSizzle` | 1.6 s | small embers cooling on scorched wood, faint fading sizzle |
| `KsChimneyPuff` | 0.5 s | a puff of thick smoke pushed out of a chimney top: soft low whoomp |
| `KsRoofSlide` | 1.0 s | a small wooden figure sliding down a steep tiled roof: rattling tile scrape |
| `KsGutterThud` | 0.4 s | a small wooden figure stopping against a metal roof gutter edge: hollow metallic thunk |
| `KsTackLift` | 0.5 s | a leather harness lifted off an iron wall hook: metal scrape and leather creak |
| `KsTackLetGo` | 0.3 s | a leather strap yanked out of a grip, quick slithering whip |
| `KsTackHeap` | 0.5 s | a leather harness flicked off a pole onto a pile on a wooden table: soft leather slap with brass buckles clinking |
| `KsTackHang` | 0.3 s | a harness ring dropped back onto an iron hook: light metal clack |
| `KsPoleSwing` | 0.4 s | a long wooden pole swung through the air, low airy whoosh |
| `KsSaddleStep` | 0.25 s | stepping onto a leather saddle: soft leather creak |
| `KsBuck` | 1.0 s | a warhorse bucking violently: angry whinny, rump lifting with a hard hind hoof kick, straw bursting, a small object flung away with a whoosh |
| `KsThrownLand` | 0.5 s | a small wooden figure landing hard in thick straw: soft crunching flop |
| `KsFret` | loop 3 s | an upset tethered horse fretting: rough breathing, ears flicking, restless hoof stamps on straw |
| `KsRearAgain` | 0.8 s | an angry horse kicking out behind again: hind hooves striking the air then thudding down in straw |
| `KsCalmBow` | 0.8 s | a calm horse lowering its head with a soft low nicker |
| `StrawWalk/Run` | 0.12 s ×6 | single light footsteps of a small wooden figure on a thin layer of straw over packed earth, dry rustle |
| `HayWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure on a firm hay bale, springy compressed hay crunch |
| `SandWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure on soft riding-arena sand, gritty shuffle |
| `SaddleWalk/Run` | 0.12 s ×6 | single footsteps of a small wooden figure on a horse's leather saddle and back, soft muted thump and creak |
| `HayLand` | 0.4 s ×3 | a small wooden figure dropping into loose hay, soft whump |
| `StrawLand` | 0.4 s ×3 | a small wooden figure flopping onto thick straw, crunchy flop |
| `SandLand` | 0.4 s ×3 | a small wooden figure landing on arena sand, dull thud with sand scattering |
| `KsClimbLadder` | loop 3 s | a small wooden figure climbing a wooden barn ladder quickly: light hand taps on rungs and creaks |
| `KsClimbTack` | loop 3 s | a small wooden figure climbing hanging leather straps: leather creaking and faint buckle jingle, even and steady |
| `KsAisleTone` | loop 12 s | inside a royal horse stable: horses chewing hay, tails swishing, a hoof shifting, wooden stall boards creaking, a distant whinny |
| `KsStallHorse` | 0.5–1.5 s ×6 | single idle sounds of a stabled horse: a soft snort / a hoof stamp / rubbing on a wooden partition / a short whinny |
| `KsLoftTone` | loop 12 s | inside a closed hay loft: old beams creaking, straw rustling, muffled wind over the roof, horses below the floor |
| `KsFlumeLoop` | loop 4 s ×3 | (1) water welling up out of a slot into a wooden flume, gushing (2) a shallow fast sheet of water racing down a steep wooden chute (3) water pouring through an iron grate into a pit, gurgling |
| `KsYardTone` | loop 15 s | a bright castle stable yard in the morning: a few birds, a distant blacksmith hammer, a far horse whinny, light breeze |
| `KsDitchWater` | loop 6 s | small ripples lapping against the wooden plank walls of a water ditch |
| `KsTrough` | loop 6 s | slow drips into a stone water trough, calm water |
| `KsForgeLoop` | loop 8 s | a royal forge heard through its door: roaring hearth fire, slow bellows breathing, an occasional anvil hammer ring |
| `KsRoofWind` | loop 12 s | wind on a high barn roof beside hot chimneys, a low fire hum and drifting smoke |
| `KsHighWind` | loop 12 s | strong high wind on a castle gatehouse wall, pennants and banners flapping |
| `KsBuckIdle` | 0.5–1.5 s ×6 | single idle sounds of a saddled tethered horse: ear flick / tail swish / short snort / hoof scraping straw / harness jingle |
| `KsBannerFlap` | loop 6 s | a heavy cloth banner slowly billowing and flapping against a stone wall |
| `KsLantern` | loop 4 s | a small lantern flame flickering, faint crackle |

## 8. 확인 상태

목록만 만들었다(2026-12-19). 시간 · 자리는 main의 코드에서 읽었고, 모델 · 사람 · 효과는 코드와 문서로만 봤다(Unity에서 본 것 아님). 소리 파일 · 코드 없음, 아무도 들어 보지 않았다.

**① 목 빼는 나이트 넣음(2026-12-19, 사용자 "1번 부터 일레븐랩스에 연결해서 소리 넣어줘"):** A1 `KsSnort` · B2 `KsHalfDoorBang` · B3 `KsLungeHooves` · B4 `KsHorseBump` · B5 `KsHorseHold` · B6 `KsBackSteps`. ElevenLabs flow `yy3kvXXflMuV3keq8vWi`(4테이크씩 24개) → [`ArtSource/PawnRush/KnightStables/Sound`](../../ArtSource/PawnRush/KnightStables/Sound/prompts.md)의 `bake.py`가 파형 숫자로 골라 `Assets/Resources/KnightStablesSfx/`에 씀. 코드 `KnightStablesSound.cs`(빌더가 Play에서 붙임): 각 마방의 시계(`StallNeck.Clock`)로 0.12초 콧김 · 0.9초 반문 쾅 + 두 번 도약 · 2.1초 콧바람 · 2.7초 뒷걸음, 모든 PC가 같은 순간에(보내는 것 없음). 폰이 말에 받히면 방장 PC에서 `StallNeck.Struck` → 코스 맞음 60번(`HitHorse`)으로 모든 PC에 `KsHorseBump`. **테이크는 숫자로 골랐고 아무도 들어 보지 않음 — 신호음 `KsSnort`는 사용자가 귀로 골라야 함(6절 5, `picks.json`). Unity · Steam에서 안 봄.** 같은 날 이어서(사용자 "콧김은 지금 A B 3개가 다 들어가게 말의 성격마다 다르게 해 그리고 콧김 소리는 좀 작게 해줘"): 콧김 셋 — 지금 것(`KsSnort`, 1 · 4번 마방) · 시안 A 크고 묵직한 것(`KsSnortBig`, 2 · 5번) · 시안 B 성난 수말(`KsSnortAngry`, 3 · 6번), 모두 앞 0.9초, 들리는 크기 −21 → −26 dB. 뒷걸음은 바닥 짚 소리가 너무 커서(사용자) 시안 셋 중 A(다진 흙, 짚 없음, 3 kHz 위 바스락 몫 41 % → 3 %)로 바꿈("시안 A로"). 앞발 긁기 시안 셋(듣기 페이지 https://claude.ai/artifact/LGnRKEh2kCsX3Y2PEerQZV)은 아직 안 고름.

**② 건초 계단 · 다락 넣음(2026-12-19, 사용자 "다음 2번 사운드"):** A2 `KsBaleRaise` · A3 `KsLidRattle` · A4 `KsBroomWindup` · B7 `KsBaleTake` · B8 `KsBaleFall` · B9 `KsBaleLand` · B10 `KsBaleHit` · B11 `KsLidOpen` · B12 `KsBroomSweep` · B13 `KsHayDrop` · B14 `KsLidShut` · B15 `KsBroomPush` · B16 `KsHayHeapFall`. 13가지 × 4테이크(52개), 숫자로 고름(뚜껑 테이크는 두세 번 덜컹 → 첫 덜컹만, 건초 단 치우기는 4 ~ 5초 바스락 → 가장 큰 순간 0.7초). 장치 시계로(`KnightStablesTimes.HayColumn` · `Hatch` · `Sweeps`): 건초 단 치우기 6 · 7.5 · 9초, 들어 올림 → 0.8초 뒤 날아감 → 0.6초 뒤 내려앉음; 뚜껑 0초 덜컹 · 0.6초 열림 · 0.9 · 2.1초 빗자루 당김 · 1.2 · 2.4초 비질 · 1.5 · 2.7초 건초 떨어짐 · 3.6초 닫힘. 맞음: 건초 단(`HayPiles.Struck`) 61번 · 빗자루(`HayHatches.Pushed`) 62번으로 모든 PC에. 건초 더미에 떨어짐은 각 PC가 제 화면의 짚 폭발과 같은 순간(`KnightStablesHayHeap.Fell`), 빠를수록 크게. 신호음 셋(A2 · A3 · A4)은 네 테이크를 듣기 페이지에 둠 — 귀로 고를 차례. **아무도 안 들어 봄, Unity · Steam에서 안 봄.** 사용자 "확인"(12-19 — ②를 듣고 넘어감).

**③ L자로 뛰는 나이트 넣음(2026-12-19, 사용자 "확인 3번"):** A5 `KsFlagSnap` · A6 `KsStompIncoming` · B17 `KsKnightReady` · B18 `KsLeapPush` · B19 `KsLeapAir` · B20 `KsStomp` · B21 `KsStomped` · B22 `KsFlagLower` · B23 `KsStrayBuck` · B24 `KsStrayRock`. 10가지 × 4테이크, 숫자로 고름(뒷발질은 가장 큰 순간 0.8초). 훈련 나이트는 장치 시계가 아니라 누가 타야 떠나서, 각 PC가 그 나이트의 떠난 때(`TrainingKnight.RideAt` — 손님 PC는 받은 값)부터 잰다: 0초 발 구름 + 북쪽 깃발 탁, 0.8초 박차기 + 나는 바람(말을 따라감) + 깃발 내려감, 3.0초 떨어지는 소리, 3.8초 내려앉음(떠돈 자리면 흔들림 + 4.3 · 5.1 · 5.9초 뒷발질), 6.8초 남쪽 깃발, 7.6초 돌아오는 도약, 9.8 · 10.6초 떨어짐 · 내려앉음. 어디까지 냈는지 나이트마다 기억해 네트워크로 떠난 때가 조금 밀려도 두 번 내지 않는다. 밟힌 폰은 `TrainingKnight.Stomped` → 63번으로 모든 PC. 신호음 둘(A5 · A6)은 네 테이크를 듣기 페이지에. **아무도 안 들어 봄, Unity · Steam에서 안 봄.** 이어서 사용자가 도약 · 착지를 더 세게, 먼지와 함께 원해 시안 3개씩 → "도약 A, 착지 A": `KsLeapPush` = 터지는 '팡' + 모래 · 먼지 폭발(1.0초), `KsStomp` = 큰 '쾅' + 먼지 고리 · 모래 쏟아짐(1.5초). 

**내리막 물길 물 소리 넣음(2026-12-19, 사용자 사진과 "물 사운드 넣어줘 ... 어떤 시스템인지 정확히 알고 그 사운드가 자연스럽게 나게"):** 물길(`KnightStablesFlume`)은 PC마다 혼자 푸는 천수방정식 그림이라 물이 늘 흐른다 — 윗머리 틈(1.55 ~ 1.67 m)에서 초당 100 L가 솟아 19° 판자 20 m를 1.4 cm 두께 · 초속 2.5 m로 흘러 물결을 일으키고 발치 앞 격자(발치에서 1.1 ~ 1.9 m)로 떨어진다. 그래서 D4를 자리마다 나눠 반복음 넷: `KsFlumeWell`(틈) · `KsFlumeRush`(흐르는 물 — 듣는 사람과 가장 가까운 물길 위 한 점으로 매 프레임 옮겨 물길 전체가 소리 줄처럼) · `KsFlumeGrate`(격자 0.4 m 아래) · `KsFlumeWade`(물에 선 발 — 물이 갈라지는 바로 그 발, 들어서면 0.33초에 커지고 나가면 0.8초에 줄어듦). 판자 콜라이더 `KS loft ramp`에 물이 만들어질 때 `WetFloor`를 붙여 공용 발소리가 물 헤치는 소리로 난다(정원 갑문과 같은 소리). 계산 셰이더 없는 기기는 물이 없어 소리도 없다. 4테이크씩 ElevenLabs 반복 모드, 숫자로 고름. 이어서 "이거 다이빙 할 때도 사운드 나게 해": 물길 위로 다이빙(또는 맞아 엎어짐)하면 엉덩이가 판자로 빠르게(초속 1 m 이상) 내려앉아 엎드리는 순간 `KsFlumeDive` '철퍽'(빠를수록 크게), 엎드린 채 초속 0.8 m 넘게 미끄러지는 동안 `KsFlumeSlide`가 그 몸을 따라감(듣는 사람에게 가까운 셋, 빠를수록 크고 높게). 다이빙 순간은 RagdollLab 쪽 신호라 폰 러쉬 코드에서 못 보므로, 정원 물웅덩이처럼 각 PC가 판자 위 몸(엉덩이)을 직접 읽는다 — 보낼 것 없음. 공용 '털썩'은 그 밑에 그대로 남. 이어서 "광장 쪽 이 재질을 걸을 때 나는 사운드추가 해"(조련장 모래 사진): 공용 발소리에 모래 재질을 새로 넣음 — 표시 `ChessFight.Gameplay.SandFloor`(원으로 일부만 모래로 할 수 있음), `PawnRushStepSfx`의 `SandWalk*` · `SandRun*` 여섯 개씩(`ArtSource/PawnRush/Sfx/bake_sand.py`, 테이크 `takes_sand/`, ×0.35로 마른 발소리 크기). 조련장 모래는 콜라이더 없는 그림이라 밑의 마당 판석 바닥 콜라이더에 붙이고 링 원 안만 모래로 침(`KnightStablesSound.MarkSand`, 각 PC). 나이트 돌 발판(5 m 네모 여섯, 그림) 위는 원래 마른 발소리("여기 바닥에서는 원래 바닥 소리가 나야지", `SandFloor.holes`). 여기까지 사용자 확인(12-19, "다 확인").

**④ 대장간 굴뚝 불티 넣음(2026-12-19, 사용자 "다 확인 4번 진행"):** A7 · B25 ~ B30 일곱 가지. 장치 시계(`KnightStablesTimes.Chimney`, 굴뚝마다 3.2 · 4.0 · 3.2초, 위상 0 · 1 · 1.6)로 — 구멍이 달아오르는 순간(0초) `KsBellowsWheeze` 풀무 '쌕쌕'(예고, 구멍 · 3 ~ 25 m), 0.6초 `KsSparkGust` 불티 '화악'(구멍에서 서쪽 1.5 m, 3 m 통로 한가운데 · 4 ~ 30 m) + `KsChimneyPuff` 꼭대기 연기 '훅'. 불티에 맞은 폰: 맞는 그림(`KnightStablesFx.Strike` — 각 PC가 제 화면의 장치 상자로 판정, 방장 판정과 같은 상자)에 새 정적 이벤트 `KnightStablesFx.Scorched`를 달아 `KsSparkHit` '치익'(맞은 부위) + `KsEmberSizzle` 지글거림(그 부위를 따라 1.8초). 지붕: 서쪽 지붕은 60°라 그 위에 있는 몸은 미끄러지는 중 — 엉덩이가 지붕 면 위에서 초속 1 m 넘게 움직이면 `KsRoofSlide` 반복음(듣는 사람에게 가까운 둘, 빠를수록 크고 높게), 홈통(지붕 발치 0.3 m 안 · 처마 위 1.6 m 아래)에 초속 1.5 m 넘게 들어오면 `KsGutterThud` '텅'. 지붕 · 홈통은 물길 다이빙처럼 각 PC가 몸을 직접 읽음. 보내는 것 없음, 프로토콜 그대로. 4테이크씩 숫자로 고름(풀무 3 · 불티 1 · 연기 1 · 치익 1 · 지글 2 · 지붕 3 · 홈통 4). 지붕 위 바람(D9)은 바탕소리 묶음 때. 풀무 예고가 사람 숨소리 같다는 말(12-19, "풀무 썍썍 예고음이 사람 숨소리음 같이 들려")에 숨소리 없는 시안 둘(A 풀무 손잡이 · B 숯불 확) × 4를 만들어 게임엔 A 3번을 임시로 넣음. 굴뚝 모델의 쇠 구멍을 불티 높이로 올리고("나오는 구멍 모델링 위치를 위로 해줘") 그 안쪽 네모가 예고 때 빨갛게("여기 네모에 예고를 만들어줘"). 여기까지 사용자 확인(12-19, "확인  5번 사운드").

**⑤ 마구를 걷는 벽 넣음(2026-12-19, 사용자 "확인  5번 사운드"):** A8 · B31 ~ B35 여섯 가지. 장치 시계(`KnightStablesTimes.Tack`, 마구 15개가 1.75초씩 정해진 순서)로 마구마다 제 차례부터 — 0초 `KsTackJingle` 장대 갈고리가 흔드는 방울 · 버클 짤랑(예고, 그 마구 · 2 ~ 16 m), 0.7초 `KsTackLift` 벽 고리에서 빠짐, 1.15초 `KsPoleSwing` 장대가 마구를 달고 휭(장대 끝), 1.65초 `KsTackHeap` 마부 탁자 더미에 툭 · 짤랑(`KnightStablesTackGroom`이 켜졌을 때 — 더미 그림이 있을 때만), 4.7초 `KsTackHang` 다시 걸림 찰칵. 잡고 있다 놓친 폰 '휙' `KsTackLetGo`: 방장이 판정하는 순간이라 `TackWall.LetGo` 새 이벤트(들어 올릴 때 · 빈 고리에서 놓칠 때) → 코스 맞음 64번(`CourseHitSound`, ①~③과 같은 길)으로 모든 PC. 프로토콜 그대로. 4테이크씩 숫자로 고름(짤랑 4 · 빠짐 3 · 놓침 2 · 더미 3 · 걸림 1 · 장대 4). 마구 오르기 반복음(C5)은 발소리 · 오르기 묶음 때. 사용자 확인(12-19, "사운드는 확인 했고"). 같은 날 마구 벽은 열 사이에 안 보이는 잡을 곳을 채워 옆으로도 옮겨 감("오케이 확인").

**⑥ 날뛰는 출정 나이트 넣음(2026-12-19, 사용자 "확인 6번 사운드"):** B36 · B37 · B39 ~ B41 · D11. `BuckingKnights`가 각 PC의 게임 시간으로 그리는 그대로 읽음(방장이 보낸 줄 상태: 언제 던졌나 · 얌전한 말이 건너졌나). 새로 던짐(방장은 그 순간, 클라이언트는 소식이 올 때, 0.6초 넘게 늦은 것은 안 냄) — `KsBuck` 성난 히힝 + 뒷발 쾅 + 짚(엉덩이 · 4 ~ 35 m)과 `KsThrown` 폰 휘익(등 위 · 3 ~ 22 m); 화난 동안 던진 때부터 3초마다 `KsRearAgain`(엉덩이 · 4 ~ 30 m), 매 뒷발질 1초 뒤 `KsFret` 1.6초 씩씩거림(머리 · 3 ~ 18 m); 얌전한 말이 처음 건너지면 `KsCalmBow` '흐흥'(머리 · 2 ~ 12 m). 대기 소리(D11) `KsBuckIdleBlow` · `KsBuckIdleShuffle` · `KsBuckIdleShake`: 화나지 않은 열 마리 모두 같은 셋 중 하나를 저마다 4 ~ 10초 무작위 박자로(→ R1194에 공통 시계의 박자로: PC마다 같은 때 같은 소리)(3 ~ 14 m, 듣는 사람 22 m 안에서만) — 날뛸 말만 다른 소리가 나지 않음. 안장 삐걱 `KsSaddleStep`(B36): 누가 올라섰는지는 방장만 판정 → `BuckingKnights.Mounted` 새 이벤트(두 말 똑같이) → 코스 맞음 65번으로 모든 PC. 프로토콜 그대로. B38 착지는 공용 털썩으로 갈음(만들지 않음). 4테이크씩 숫자로 고름.

**⑥ 고침 · 짚 바닥(같은 날, 사용자 "수정사항 1. 말은 플레이어가 올라가면 1번만 차면 돼 그 뒤로 플레이어가 올라가면 다시 차고 그런식으로 해 말 소리가 자연스럽지 않아 기존 말 소리에서 자연스럽게 끝에 이어지게 해 그리고 건초 바닥 소리가 없어 내가 이런 디테일 한 부분들 찾아서 넣으라고 했잖아"):** 화난 나이트는 이제 3초마다 저절로 차지 않고, 등에 올라 던질 때마다 한 번만 찬다(`KickRearAgain` 없앰) — 그래서 `KsRearAgain` · `KsFret`(B39 · B40)은 뺌. `KsBuck`은 히힝이 끝까지 가서 거친 숨 두 번으로 잦아드는 새 테이크(2.6초 · 4개 중 4번, 2.3초로 자름; 먼저 것은 1.25초에서 히힝이 끊겨 `KsBuckDraft1`로 남김), 찬 뒤 4초가 지나면 그 말도 다른 말과 같은 대기 소리로 돌아감. C-1 · C-2의 짚 · 건초: 새 `StrawFloor` — 마방 통로 `KS stall aisle floor` · 다리 지푸라기 `KS bucking stalls straw` · 건초 단 `KS hay pile …` · 받이 단 `KS hay landing`은 짚 발소리(StrawWalk · StrawRun 6개씩) + 0.35초 넘게 떠 있다 내려오면 짚 '털썩'(StrawLand 4개, 오래 떨어질수록 크게; 공용 털썩과 겹침); 마방 건초 더미 `KS stall hay heap`은 발소리만(떨어질 때는 B16 `KsHayHeapFall`). 정할 것 2는 짚 하나로 묶음. 이어서 사용자 "출정 나이트 사운드가 중간에 끝겨": 소리 목소리(14개)를 차례로 돌려 써서, 듣는 사람과 먼 장치 소리(마구 벽만 1초에 약 3개)가 3초 안에 같은 목소리를 다시 가져가 뒷발질이 도중에 다른 자리로 옮겨 갔음 → 듣는 거리 밖의 소리는 목소리를 안 쓰고, 새 소리는 끝난 목소리를 고름(20개). **아무도 안 들어 봄, Unity · Steam에서 안 봄.**

**C · D 나머지(같은 날, 사용자 "확인 했고 남은 사운드").** C-1: 다락 판자 · 뚜껑 · 용마루 통로 · 출정 나이트 디딤대 · 훈련 나이트 위 = `WoodFloor`(훈련 나이트는 나무 조각이라 가죽 대신 나무), 말 등(`KnightStablesHorse` 판정) · 출정 나이트 몸 = 새 `SaddleFloor`(`SaddleWalk0~5`, `ArtSource/PawnRush/Sfx/bake_saddle.py`, 걷기 · 달리기 같은 묶음). C-2: C1 건초 착지는 C2 짚 착지(`StrawLand`)와 한 묶음, C3 모래 착지 `SandLand0~3`(`bake_sand.py`, `PawnRushStepSfx`가 `SandFloor.Covers` 안에서만 — 돌판은 그대로), 판자 착지는 회랑 `PgWoodLand0~2`를 같이 씀(`CourseSurfaceSound`). C-3: C4 사다리 = 회랑 `PgClimbLadder`(같이 씀), C5 마구 벽(끈 + 틈 판정) = `KsClimbTack`. D: D1 · D3 · D5 · D9 · D10 = 바탕 소리 다섯, 평면, 듣는 사람 자리(구간 틀의 상자, 4 m에 걸쳐 섞임 — 지붕 · 실내 안에서는 마당 소리 줄임)로 섞임(`KnightStablesSound.Rooms`); D6 도랑 세 곳, D7 물통 두 개, D8 대장간 문(`HearthDoor`), D12 통로 양 끝 깃발 + 문루 `Z3_B20_banner_*`, D13 문루 등불 `Z3_A10_wall_lantern` = 제자리 반복음(`Places`); D2 장치 아닌 말 = ⑥ 대기 테이크 셋을 말마다 6 ~ 14초, 22 m 안에서만(`StallHorses`); D4 · D11은 앞서 넣음. 테이크(`raw/climb_tack_*` · `*_tone_*` · `ditch_water_*` · `trough_*` · `forge_loop_*` · `roof_wind_*` · `high_wind_*` · `banner_flap_*` · `lantern_*`) 각 둘, 숫자로 고름. **아무도 안 들어 봄, Unity · Steam에서 안 봄.**

**③ 말 소리 뺌(같은 날, 사용자 "L자로 뛰는 나이트 광장 구간은 말 소리 빼").** 훈련 나이트는 나무 체스 말이라 말 울음 · 숨 · 발굽을 뺌: `KsKnightReady` = 받침 위에서 들썩이는 나무 쿵쿵 둘, `KsStompIncoming` = 떨어지며 다가오는 바람(숨소리 없음, 신호음 자리 그대로), `KsStrayBuck` = 나무 몸이 들렸다 쾅, `KsStrayRock` = 모래 돌판 위 나무 덜컹, `KsYardTone` = 새소리 · 바람 · 먼 망치(히힝 없음). 마당(③ 상자) 안의 말은 D2 대기 소리를 안 냄. 도약 '팡' · 착지(사용자 "도약 A, 착지 A")는 그대로. 먼저 테이크는 `raw/horse_old/`. **아무도 안 들어 봄, Unity · Steam에서 안 봄.**

**남은 둘(같은 날, 사용자 "남은 마구간 사운드 작업").** 이 문서의 이름과 구워 둔 소리를 맞춰 보니 B1과 건초 계단 오르기가 비어 있었음. B1 `KsHornDistant` = 멀리서 한 번 부는 놋쇠 사냥 나팔(테이크 셋 중 숫자로 고름, 1.5초) — 마구간 상자 안에 들어온 지 4초 뒤(출발 소리와 안 겹치게) 한 번, 그 뒤 40~60초마다, 이 PC에만 · 2D · 로딩 화면이 떠 있으면 안 냄(→ R1194에 구간의 시작 시각에서 세도록 바꿈: 마구간에 있는 사람은 모두 같은 때 듣는다). `KsClimbHay` = 건초 단을 잡고 오르는 짚 바스락 + 끈 긁힘 반복 3초 — `KS hay pile * column *` · `KS hay landing`에 `CourseSurfaceSound.climb`로(전엔 공용 돌벽 오르기). 나머지 빈 이름은 다른 소리로 바뀜: D11 `KsBuckIdle` → `KsBuckIdleBlow` · `Shuffle` · `Shake`, D2 `KsStallHorse` → 말 모델 Idles, C4 `KsClimbLadder` → 회랑 공용 `PgClimbLadder`, D4 `KsFlumeLoop` → 물길 소리 여섯, B39 `KsFret` · B40 `KsRearAgain` → 사용자 "1번만 차면 돼"로 뺌, B38 `KsThrownLand` → 짚 바닥 착지. **아무도 안 들어 봄, Unity · Steam에서 안 봄.**

**다시 확인 · 건초 따로(같은 날, 사용자 "마구간이랑 황실 초상화 사운드 남은 작업 있는 지 한 번 더 확인 해 소리도 다 잘 들어갔는지 확인 하고").** 코드가 부르는 이름 70개 = `Resources/KnightStablesSfx` 파일 = .meta, 크기 값 = 굽기 결과(차이 없음), 공용 바닥 소리(나무 착지 · 사다리 · 안장 · 모래) 파일 있음. 남은 것은 6절 정할 것 2 하나 — 권한 답(둘로)대로 건초 단 · 받이 단 · 마방 건초 더미에 `StrawFloor.hay`를 켜고 `HayWalk0~5` · `HayRun0~5` · `HayLand0~2`(`ArtSource/PawnRush/Sfx/bake_hay.py`, 테이크 셋씩 숫자로)를 씀: 눌린 건초의 탄력 있는 '푹'. 걷기 · 달리기는 짚과 같은 크기로, 착지는 짚보다 2 dB 작게(`HayWalkGain .24` · `HayRunGain .49` · `HayLandGain .6`). 마방 건초 더미 착지는 전처럼 B16 하나만. **아무도 안 들어 봄, Unity · Steam에서 안 봄.**

**12-19 사용자 "지금까지 한 건 다 확인 했어"** — 나이트 마구간 끝(사용자 "이로써 나이트 마구간은 끝났어"). 게임 소리(`Assets/Resources`) · 굽는 스크립트 · 이 문서는 main에 커밋 · 푸시, ElevenLabs 테이크(`raw` · `takes`)는 이 PC에만(git 밖).
