# 룩 성벽길 — 소리 (R1153, 2026-12-25)

dy: "그리고 그 사운드 같은 것도 같이 작업해야 되는데" · "그러면은 유로로(유료로) 가는 게 맞는데 그거 팀원분께 맡겨야 되고 우리가 할 때는 임시로 무료로 구현해서 넣어도 되겠다. 근데 무료여도 괜찮은 로컬 AI 같은 거 다운받으면은 꽤 퀄리티 좋게 나오지 않을까?"(12-25).

- **지금:** 소리 36가지가 장치마다 나는 코드가 들어 있다(`Assets/Scripts/PawnRush/RookRampartSound.cs`). 새로 뽑을 23가지(파일 27개)는 모두 무료 로컬 AI(MOSS-SoundEffect v2.0, Apache 2.0)로 뽑은 **임시 소리**이고(표에 굵게 적음, 마지막 여섯은 12-26에 넣음), 나머지 13가지는 다른 맵의 소리를 빌려 쓴다. 12-25 22:28에 모두 빌린 소리로 dy의 PC에서 게임이 내는 소리를 그대로 담은 영상(아홉 장면, 1분)을 찍어 쟀다: 여섯 장치의 예고와 움직임 소리가 모두 표의 때에 나고, 크기는 표의 값(카메라까지의 거리만큼 줄인 것)과 5 dB 안쪽, 깨지는 곳은 없다. 23:14에는 임시 소리로 봇이 달리는 영상(2분 17초)을 찍었다: 한 번씩 나는 임시 소리 열한 가지가 모두 났다. 두 영상을 dy에게 보냈다. **사람이 듣고 한 말은 아직 없다.**
- **다음:** 최종 소리는 팀원이 유료 도구로 만든다. 아래 '바꾸는 법'대로 파일만 넣으면 된다. **먼저 바꿀 임시 소리 넷(12-26 새벽에 다시 뽑음, 아직 게임에 안 넣음):** `RrLadderFall`(가운데의 "턱"이 없어짐), `RrCraneUp`, `RrCraneDown`, `RrCraneTurn`. 지금 들어 있는 기중기 셋은 소리를 알아듣는 프로그램이 문 여닫는 소리, 말발굽, 자동차로 들었다. 이 맵에 말발굽은 넣지 않으므로 `RrCraneDown`은 꼭 바꾼다. 새 파일은 프로젝트 파일 `rook_rampart/sounds/temp/`에 같은 이름과 같은 길이로 있고, dy의 PC가 켜지면 넣는다(소리 파일은 그 PC에서만 저장소에 올라간다).
- **귀에 들리는 크기도 본다(12-26).** 게임은 높은 소리와 낮은 소리를 똑같이 재서 크기를 맞추지만, 사람의 귀는 낮은 소리를 훨씬 작게 듣는다. 처음 넣은 깃발 예고(`RrBannerWarn`)는 힘의 98 %가 120 Hz 아래에 있어, 숫자는 맞는데 귀에는 25 dB 작게 들렸다(거의 안 들림). 그래서 다섯 가지(`RrBannerWarn` · `RrBannerGust` · `RrHighWind` · `RrClimbCloth` · `RrKnightLeap`)와 착지 소리 둘을 새로 골라 모두 11 dB 안쪽이 되었고, `sound/pack.py`는 13 dB를 넘는 파일을 돌려보낸다. 최종 소리를 만들 때도 같다: **예고 소리는 낮은 울림만으로 만들지 않는다.**
- 사람 목소리, 기합, 음악, 말 울음은 넣지 않는다. 나이트는 나무로 만든 체스 말이라 말발굽 소리도 없다. 코드로 합성한 소리는 쓰지 않는다.
- 크기 기준은 [경기 오디오 0절](PAWN_RUSH_AUDIO.md): 위험 큰 타격 −18 dB · 보통 한 번 −21 · 작은 소리 −24 · 반복음 RMS −30 · 공간음 RMS −34 안팎(밖의 바람 −32). 효과음 설정 0.8일 때 가까이에서 들리는 크기다.
- 시간은 모두 `RookRampartTimes`(`RookRampartMovers.cs`)의 값이고, 장치 시계(`ObstacleClock`)를 읽어 낸다. 그래서 모든 PC가 같은 순간에 듣고 보내는 것이 없다. 폰이 맞은 소리만 맞은 PC가 알린다(`CourseHitSound`, 종류 110 사다리 · 111 룩 · 112 깃발).

## 바꾸는 법

1. 이름이 같은 파일을 `Assets/Resources/RookRampartSfx/`에 넣는다(폴더가 없으면 만든다). 예: `RrLidShut.wav`.
2. 같은 소리를 여러 벌 넣으려면 이름 뒤에 1, 2, 3을 붙인다: `RrLidShut1.wav`, `RrLidShut2.wav`. 번갈아 난다.
3. 그것으로 끝이다. **크기는 맞추지 않아도 된다**: 게임이 파일을 불러올 때 재서 아래 표의 크기로 낸다. 부딪히는 소리는 가장 큰 순간을 찾아, 그 순간이 장치가 닿는 때에 오도록 미리 튼다.
4. 파일은 모노 WAV(48 kHz 또는 44.1 kHz), 울림 없이 가까이서 난 소리, 앞에 빈 곳 없이. 반복음은 끝과 처음이 이어져야 한다. 가져오기 설정은 Decompress On Load · PCM · Force To Mono · Normalize 끔(다른 맵의 `.meta`와 같게).
5. 되돌리려면 그 파일을 지운다. 빌린 소리로 돌아간다.

이 맵을 Play하면 콘솔에 `[룩 성벽길 소리] 소리 36가지 가운데 제 파일 N · 빌린 소리 M`이 한 줄 나온다.

## 장치 소리

**예고**라고 적은 것은 맞기 전에 귀로 알려 주는 소리다. 시간은 그 장치가 한 바퀴 도는 동안의 초다.

### ① 공성 사다리 여섯 (한 바퀴 12초, 사다리마다 2초씩 어긋남)

| 이름 | 언제 | 어디 · 거리 | 크기(dB) | 새로 뽑을 길이 | 지금 나는 소리 |
|---|---|---|---|---|---|
| `RrPole` | 0초: 벽 위의 장대가 사다리로 내려옴(**예고**) | 장대 · 2 ~ 18 m | −25 | 그대로 씀 | `KsPoleSwing` |
| `RrPoleCatch` | 0.6초: 장대 끝이 사다리를 뭄(**예고**) | 사다리 머리 · 2 ~ 22 m | −22 | 그대로 씀 | `PgHookCatch` |
| `RrLadderFall` | 0.6초: 사다리가 1초 동안 뒤로 넘어감 | 사다리 발치 · 3 ~ 28 m | −21 | 1초 | **임시 파일**(전에는 `CtLeverSwing`) |
| `RrLadderLand` | 1.6초: 흙 둔덕에 떨어짐 | 둔덕 위 · 4 ~ 40 m | −19 | 0.8초 × 2 | **임시 파일**(전에는 `StackSet0` · `StackSet1`) |
| `RrLadderLean` | 3.8초: 도로 벽에 기댐 | 사다리 머리 · 2 ~ 20 m | −23 | 그대로 씀 | `PgBoardLay` |
| `RrShakenOff` | 매달려 있던 폰이 떨어져 나간 순간(모든 PC) | 그 폰 · 3 ~ 28 m | −19 | 그대로 씀 | `CtShakenOff` |

### ② 바닥 함정문 (한 바퀴 5.6초, 어두운 문은 2.8초 늦게)

| 이름 | 언제 | 어디 · 거리 | 크기(dB) | 새로 뽑을 길이 | 지금 나는 소리 |
|---|---|---|---|---|---|
| `RrLidRattle` | 0초: 문이 덜컹거림(**예고**) | 그 색의 문 가운데 가장 가까운 것 · 2 ~ 18 m | −24 | 0.6초 | **임시 파일**(전에는 `KsLidRattle`) |
| `RrLidOpen` | 0.5초: 두 짝이 아래로 열림 | 〃 · 3 ~ 26 m | −21 | 0.5초 × 2 | **임시 파일**(전에는 `KsLidOpen`) |
| `RrLidShut` | 2.0초: 닫힘 | 〃 · 3 ~ 28 m | −20 | 0.5초 × 2 | **임시 파일**(전에는 `KsLidShut`) |

같은 색의 문은 한꺼번에 움직이므로 듣는 사람에게 가장 가까운 문 하나만 낸다.

### ③ 공성탑 둘 (한 바퀴 31.6초, 둘째는 15.8초 늦게)

| 이름 | 언제 | 어디 · 거리 | 크기(dB) | 새로 뽑을 길이 | 지금 나는 소리 |
|---|---|---|---|---|---|
| `RrTowerHorn` | 3초: 떠나기 1초 전(**예고**) | 탑 꼭대기 · 6 ~ 60 m | −23 | 그대로 씀 | `KsHornDistant` |
| `RrTowerRoll` | 4 ~ 16초 벽으로, 20.6 ~ 31.6초 물러남. 빠르기에 따라 크기와 높이가 바뀜 | 탑 바퀴 · 4 ~ 36 m | RMS −29 | 6초, 반복 | **임시 파일**(전에는 `sfx_cart_roll`) |
| `RrBridgeChain` | 16초 내려옴, 20초 올라감(조금 높게) | 다리의 경첩 · 3 ~ 28 m | −24 | 그대로 씀 | `ChainLower1` |
| `RrBridgeSlam` | 16.6초: 다리가 성벽에 닿음 | 성벽 턱 · 5 ~ 45 m | −18 | 그대로 씀 | `sfx_bridge_slam` |
| `RrBridgeRatchet` | 19초: 다리가 올라가기 1초 전(**예고**) | 다리의 경첩 · 3 ~ 26 m | −23 | 그대로 씀 | `PgLouverWind` |

### ④ 연습 마당의 돌 룩 넷 (5.88초마다 한 번 미끄러짐)

| 이름 | 언제 | 어디 · 거리 | 크기(dB) | 새로 뽑을 길이 | 지금 나는 소리 |
|---|---|---|---|---|---|
| `RrLineBell` | 2초: 줄이 주황으로 켜짐, 1초 뒤 출발(**예고**) | 그 줄에서 가장 가까운 자리 · 3 ~ 24 m | −23 | 0.8초 | **임시 파일**(전에는 `sfx_attack_squares`) |
| `RrRookSlide` | 3초부터 2.88초 동안 | 룩 · 3 ~ 26 m | RMS −28 | 4초, 반복 | **임시 파일**(전에는 `sfx_stone_drag`) |
| `RrRookStop` | 줄 끝에 멈춤 | 룩 · 3 ~ 28 m | −22 | 그대로 씀 | `sfx_castle_land` |
| `RrRookHit` | 룩에 치인 순간(모든 PC) | 그 폰 · 3 ~ 28 m | −18 | 그대로 씀 | `CarriageHit0` · `CarriageHit1` |

### ⑤ 기중기 둘 (룩 15.3초, 나이트는 4.3초마다 한 번 뜀)

| 이름 | 언제 | 어디 · 거리 | 크기(dB) | 새로 뽑을 길이 | 지금 나는 소리 |
|---|---|---|---|---|---|
| `RrCraneGrip` | 움직이기 1초 전, 갈 때와 올 때(**예고**) | 매달린 룩 · 3 ~ 24 m | −23 | 그대로 씀 | `CtCrankGrip` |
| `RrCraneUp` | 4초부터 2.4초 동안 오름 | 〃 · 4 ~ 32 m | −22 | 2.4초 | **임시 파일**(전에는 `ChainHoist0` · `ChainHoist1`) |
| `RrCraneTurn` | 6.4초와 11.4초: 1.5초 동안 옆으로 | 〃 · 4 ~ 28 m | −24 | 1.5초 | **임시 파일**(전에는 `StackMove0` · `StackMove1`) |
| `RrCraneDown` | 12.9초부터 2.4초 동안 내림 | 〃 · 4 ~ 32 m | −23 | 2.4초 | **임시 파일**(전에는 `ChainLower0` · `ChainLower1`) |
| `RrCraneStop` | 7.9초와 15.3초: 멈춤 | 〃 · 3 ~ 26 m | −23 | 그대로 씀 | `PgRackStop` |
| `RrTreadwheel` | 짐이 움직이는 동안, 빠르기에 따라 | 기중기마다 쳇바퀴 자리 · 3 ~ 20 m | RMS −31 | 4초, 반복 | **임시 파일**(전에는 `CraneSlew`) |
| `RrKnightTurn` | 0초: 뛰기 전에 도는 0.7초(**예고**) | 나이트 · 3 ~ 24 m | −24 | 0.7초 | **임시 파일**(전에는 `CtLeverCreak`) |
| `RrKnightLeap` | 0.7초부터 3.6초 동안 날아감 | 〃 · 4 ~ 36 m | −22 | 3.4초 | **임시 파일**(전에는 `KsLeapAir`) |
| `RrKnightLand` | 4.3초: 안쪽 성벽에 내려앉음(낮은 쪽 끝은 허공이라 소리 없음) | 내려앉는 판 · 4 ~ 40 m | −19 | 0.7초 × 2 | **임시 파일**(전에는 `KsStomp`) |

### ⑥ 왕의 깃발 (한 바퀴 8초)

| 이름 | 언제 | 어디 · 거리 | 크기(dB) | 새로 뽑을 길이 | 지금 나는 소리 |
|---|---|---|---|---|---|
| `RrBannerWarn` | 0초: 바람이 일기 시작, 1초 뒤 부풂(**예고**) | 깃발 두 폭 가운데 · 4 ~ 36 m | −23 | 1초 | **임시 파일**(전에는 `RvWindWarn`) |
| `RrBannerSnap` | 1.3초: 천이 펑 부풂 | 〃 · 5 ~ 42 m | −18 | 0.6초 | **임시 파일**(전에는 `KsFlagSnap`) |
| `RrBannerGust` | 부풀어 있는 동안, 부푼 만큼 | 〃 · 4 ~ 32 m | RMS −28 | 3초, 반복 | **임시 파일**(전에는 `RvWindBlow`) |
| `RrBannerFall` | 3.4초: 벽으로 돌아옴 | 〃 · 4 ~ 30 m | −23 | 1초 | **임시 파일**(전에는 `BhClothLay`) |
| `RrThrown` | 매달려 있던 폰이 튕겨 나간 순간(모든 PC) | 그 폰 · 3 ~ 28 m | −19 | 그대로 씀 | `KsThrown` |

## 바닥, 잡는 면, 바탕 소리

| 이름 | 어디서 | 거리 | 크기(dB) | 새로 뽑을 길이 | 지금 나는 소리 |
|---|---|---|---|---|---|
| `RrClimbCloth` | 왕의 깃발을 잡고 오르는 동안 | 벽타기 소리와 같게 | RMS −29 | 3초, 반복 | **임시 파일**(전에는 `KsClimbTack`) |
| `RrYardTone` | 성벽 아래 마당(높이 6.5 m 아래) | 이 구간 어디서나 | RMS −34 | 15초, 반복 | **임시 파일**(전에는 `GardenAmbience`(마구간의 `KsYardTone`은 대장간 망치와 말 울음이 예고보다 커서 바꿈)) |
| `RrWallWind` | 성벽 위(6.5 ~ 30.5 m) | 〃 | RMS −32 | 12초, 반복 | **임시 파일**(전에는 `KsRoofWind`) |
| `RrHighWind` | 문루 지붕과 본성 다리(30.5 m 위) | 〃 | RMS −32 | 12초, 반복 | **임시 파일**(전에는 `KsHighWind`) |

다른 맵과 한 소리를 같이 쓰는 것(새로 만들지 않는다): 함정문 · 공성탑의 바닥은 나무 발소리(`WoodFloor`)와 `PgWoodLand`, 사다리를 오르는 소리는 `PgClimbLadder`, 나이트의 갈기는 `CtClimbBeam`. 돌벽 오르기, 점프, 착지, 낙하, 체크포인트는 공용 소리가 이미 낸다.

- 바탕 소리는 셋 가운데 듣는 사람의 높이에 맞는 하나만 나고 1.5초에 걸쳐 바뀐다. 소리의 자리는 이 구간의 진행 상자 안에 둔다: 밖에 두면 다음 구간에서도 들린다(`SectionSoundGate`).
- 모든 소리는 `SectionSoundGate`를 지나므로 이 구간에서만 들리고 효과음 설정을 따른다. 한꺼번에 나는 소리는 스무 개까지이고, 모자라면 먼저 끝날 것을 바꾼다.
- 시계가 0.5초 넘게 건너뛴 때(늦게 들어옴, 끊김)에는 밀린 소리를 내지 않는다.
- 시계가 뒤로 간 때(시험 장면에서 F12로 켠 온라인 시계를 다시 껐을 때, 영상의 다음 장면)에는 그 시각부터 다시 낸다(12-25에 고침: 그 전에는 시계가 앞 시각을 따라잡을 때까지 장치 소리가 나지 않았다). 다른 맵의 소리 코드에는 옛 줄 `if (double.IsNaN(before) || step > 0) before = now;`가 남아 있다(대연회장 · 마구간 · 회랑 · 주방 · 시계탑 · 천문대 · 금고). 실제 경기에서는 시계가 뒤로 가지 않아 괜찮고, 시험 장면에서 F12를 켰다 끄면 그 맵의 장치 소리가 멎는다. 그 맵을 손댈 때 같이 고친다.

## 느낌과 주문 글 (새로 뽑을 23가지)

'새로 뽑을 길이'가 있는 소리다. 나머지 13가지는 빌린 소리가 이미 잘 맞아 그대로 써도 된다. 뽑는 사람을 위한 같은 목록(JSON)은 프로젝트 파일 `rook_rampart/sounds/룩성벽길_소리_목록.json`에 있다. 영어 글은 소리 만드는 AI에 그대로 넣을 수 있게 쓴 것이다. 모든 글 끝에 "close and dry, no reverb tail, no voice, no music"을 붙인다.

| 이름 | 느낌 | 주문 글(영어) |
|---|---|---|
| `RrTowerRoll` | 커다란 통나무 바퀴가 다져진 흙 위를 천천히 구르는 낮은 울림, 나무 축이 이따금 삐걱. 물소리와 자갈 튀는 소리는 없게 | a huge heavy wooden siege tower rolling slowly on thick wooden wheels over packed earth, deep low rumble, the wooden axle creaking now and then, steady |
| `RrRookSlide` | 무거운 돌이 매끈한 돌바닥을 낮게 긁으며 고르게 밀림. 끽끽거리는 높은 소리는 없게 | a heavy stone block the size of a man sliding over a smooth stone floor, steady low grinding scrape, no high squeal |
| `RrLidRattle` | 무거운 나무 뚜껑이 틀 안에서 두 번 '덜컹덜컹' | a heavy wooden trapdoor with iron hinges rattling twice in its frame, two short wooden knocks |
| `RrLidOpen` | 나무 뚜껑이 '덜컹' 꺼지고 쇠경첩이 '철컥' | a heavy wooden trapdoor dropping open downward, iron hinge clank and a short wooden bang |
| `RrLidShut` | 두꺼운 나무 뚜껑이 '쿵' 닫히고 걸쇠가 물림 | a heavy wooden trapdoor slamming shut, solid deep wooden thud with an iron latch |
| `RrCraneUp` | 굵은 쇠사슬이 나무 윈치에 천천히 감김, 고리가 묵직하게 '철컹철컹' | a thick iron chain being wound up on a wooden winch, slow steady heavy clinking links under load |
| `RrCraneDown` | 쇠사슬이 풀려 내려감, 감을 때보다 빠르고 느슨하게 | a thick iron chain paying out from a wooden winch, links clinking loosely and a little faster |
| `RrTreadwheel` | 큰 나무 바퀴가 천천히 돌며 고르게 '삐걱, 툭'. 발소리와 사람 소리는 없게 | a big wooden treadwheel of a medieval crane turning slowly, regular soft wooden creaks and knocks, no footsteps |
| `RrCraneTurn` | 긴 나무 팔이 짐을 달고 돌며 낮게 '끼이익' | a long wooden crane arm swinging sideways with a load, one slow deep timber creak |
| `RrKnightTurn` | 팽팽한 밧줄이 '끼익'. 말 울음, 말굽 소리는 절대 없게 | thick ropes under load creaking as a heavy hanging wooden figure turns, no animal sounds |
| `RrKnightLeap` | 아주 무거운 짐이 공중을 크게 가르는 낮은 '후우웅'이 커졌다 작아짐, 밧줄이 옅게 삐걱. 말 소리 없음 | a very heavy wooden load swinging through the air on ropes in one wide arc, low whoosh swelling and fading, faint rope creak, no animal sounds |
| `RrKnightLand` | 무거운 나무 덩어리가 돌 위에 '쿵', 뒤에 나무가 짧게 덜그럭 | a very heavy wooden figure set down hard on a stone wall, deep thud with a short timber rattle |
| `RrBannerWarn` | 바람이 일며 깃발 아랫단이 파르르 떨림, 끝으로 갈수록 커짐 | wind picking up, the lower edge of a huge heavy banner starts to flutter, gets louder towards the end |
| `RrBannerSnap` | 커다랗고 무거운 천이 '펑' 하고 한 번에 부풂 | a huge heavy cloth banner snapping full in a sudden gust, one deep loud cloth whump |
| `RrBannerGust` | 센 바람에 큰 깃발이 세차게 펄럭임 | a huge heavy banner flapping hard in a strong steady wind |
| `RrBannerFall` | 무거운 천이 돌벽에 넓게 '툭' 내려앉음 | a huge heavy cloth falling back flat against a stone wall, soft broad cloth thump |
| `RrClimbCloth` | 두꺼운 천을 번갈아 움켜쥐는 '스윽, 스윽', 1초에 두 번쯤. 숨소리 없음 | gripping and climbing a thick heavy cloth banner, regular short fabric grabs, about two per second, no breathing |
| `RrLadderFall` | 긴 나무 사다리가 '삐거억' 벽에서 떨어져 바람을 가르며 넘어감. 끝에 부딪히는 소리는 넣지 말 것 | a tall heavy wooden ladder tipping away from a wall and falling backwards, wooden creak then a whoosh, no impact at the end |
| `RrLadderLand` | 나무 사다리가 흙 위에 '우당탕', 아래로 둔한 '퍽' | a tall heavy wooden ladder crashing flat onto an earth bank, wooden clatter with a dull earthy thud |
| `RrLineBell` | 작은 청동 종을 한 번 '띵', 맑고 부드럽게, 짧은 여운 | one small bronze bell struck once, clear and soft, short ring |
| `RrWallWind` | 높은 돌 성벽 위로 지나가는 아침 바람, 이따금 작은 깃발이 파닥임. 새, 사람 소리 없음 | steady morning wind over the top of a high stone castle wall, small pennants fluttering now and then, open air, no birds |
| `RrYardTone` | 조용한 아침의 성 마당: 아주 옅은 바람, 멀리 작은 새 두어 번, 나무가 살짝 삐걱. 사람, 말, 물소리 없음 | a quiet castle yard in the early morning, very light breeze, a few small birds far away, a soft wooden creak now and then, no animals, no water |
| `RrHighWind` | 높은 탑을 감싸는 더 세고 넓은 바람, 휘파람 소리 없이 | strong clean wind around the top of a tall stone tower, low and wide, no whistling |

## 들어 보는 법

- Unity 메뉴 ChessFight → Pawn Rush → **Play the Rook Rampart**. F1로 날아다니며 장치 가까이 가면 들린다.
- Unity를 열지 않고: `-executeMethod ChessFight.PawnRush.Editor.RookRampartPlayShots.RunBatch -rrFilm`이 장치마다 한 장면씩, 게임이 실제로 내는 소리를 그대로 담은 영상 아홉 개(모두 1분쯤)를 `Logs/RookRampartShots/film_*.mp4`에 만든다. `shots.txt`에 장면마다 소리의 크기를 적고, 소리가 없으면 `SILENT`라고 적는다. PC 스크립트로는 `rampart_pass.ps1 -Run film`.
- 달리면서 들리는 대로: `rampart_pass.ps1 -Run bots`가 봇 열둘을 실제 경기 장면에서 달리게 하고 그중 하나를 게임 카메라와 게임 소리로 찍는다(5분). `run.txt`에 한 번씩 나는 소리가 몇 번 났는지 파일 이름으로 적는다.
- 임시 소리 파일은 프로젝트 파일 `rook_rampart/sounds/temp/`에 있다. 받은 것을 게임에 넣을 묶음으로 만드는 것은 `ArtSource/PawnRush/RookRampartModels/sound/pack.py`.

## 확인할 것

| # | 볼 것 | 상태 |
|---|---|---|
| 1 | 여섯 장치의 예고 소리(표의 '예고')를 듣고 피할 수 있는지 | 미확인(영상에서 제때 나는 것은 잼) |
| 2 | 부딪히는 소리가 화면에서 닿는 순간과 맞는지(함정문, 공성탑 다리, 나이트) | 미확인(장치 시계와는 0.1초 안쪽으로 맞음) |
| 3 | 여러 장치가 겹치는 연습 마당과 기중기 자리에서 시끄럽지 않은지 | 미확인 |
| 4 | 성벽 아래에서 위로, 다음 구간으로 넘어갈 때 바탕 소리가 자연스럽게 바뀌는지 | 미확인 |
| 5 | Steam 두 PC: 같은 순간에 들리고, 남의 폰이 떨어지는 소리도 들리는지 | 미확인 |
