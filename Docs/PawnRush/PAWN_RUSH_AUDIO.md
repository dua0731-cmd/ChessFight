# 폰러시 경기 오디오

2026-11-14 · R652. 경기 음악과 폰의 움직임 소리를 다룬다. 모두 사용자가 ElevenLabs로 만든 테이크이며, 프롬프트는 같은 날 채팅에서 썼고 다이빙 · 잡기 · 점프는 사용자 화면 녹화를 참고했다. numpy 스크립트로 다듬었다. **사용자 청취 · 플레이 확인 전**이며, 확인할 항목은 [VALIDATION](../Network/VALIDATION.md) 맨 위에 있다. 로비 음악은 [UI · 로비 음악](../Architecture/UI.md)에 따로 있다. 대계단 · 유리 · 킹 잡기 소리는 R653이 넣었다(§5).

## 0. 음량 기준 (R654)

사용자 "현재 폰러시 BGM의 음량이 제일 적합한 것 같은데 이걸 기준으로 모든 음량을 적절하게 맞춰줘". 소리 파일 241개를 모두 재고(파일 크기 · 100 ms · 400 ms 크기, 타격 위치) 코드가 곱하는 값을 따라 **기본 설정(음악 0.7 · 효과음 0.8) · 가까운 거리**에서 들리는 크기를 계산해 맞췄다. 귀로 들은 것이 아니므로 듣고 고칠 때는 아래 값을 바꾼다.

| 종류 | 들리는 크기 | 해당 |
|---|---|---|
| 음악 | RMS −28 dB | 경기 음악(기준) · 로비(`LobbyMusic.Gain` .3983, 전 −26) · 코스 공개(`MusicGain` .319, 전 −28.9) · 소드 파이트 입장(`SwordMusicGain` .1621, 전 −26.8, 끝의 부풀기는 그대로) · 로고(`LogoIntro.LogoLevel` .8, −27) |
| 위험 큰 타격 | 400 ms −18 dB | 작전 회의실 포탑 착탄(무거움 .26 · 옆 .31, 전 −2 / −8 dB로 잘림) |
| 보통 한 번 | −21 dB | 포탑 발사(.39 / .55) · 충전(.41 / .46), 서고 공기 대포 충전 .45 · 발사 .41, 컨베이어 덜컹 .62, 정원 물 튐(.25 ~ .56), 회전 막대 타격(.45 ~ .75), 쇠살문 열림(.5 / .41 / .39) · 걸음(.5 / .43), 다이빙 −21 |
| 작은 소리 | −24 dB | 칠하기 붓질 .6, 대계단 유리 1.4(대계단 0.55를 지나 −24, 전 −29). 점프 · 착지 · 잡기는 R656에 1.5배로 −20 ~ −21 |
| 반복음 | RMS −30 dB | 회전 막대 축(.27 · 큰 막대 .45, 전 −21 / −24) |
| 발소리 | −26 dB (R656, 전 −30) | `PawnRushStepSfx` |

- **효과음 설정:** 구간 소리(정원 · 서고 · 미니게임 · 대계단 · 작전 회의실 · 마차뜰)는 `SectionSoundGate`가 한 번 곱한다. 전에는 대계단에서만 곱해 나머지는 효과음 막대를 무시하고 2 dB 컸다. 직접 곱하던 체크메이트 효과 · 마차 · 쾅 상자는 뺐다(두 번 곱하지 않게). 대계단의 0.55(R653)는 그대로다. 로비 화로 소리도 효과음 크기를 따른다.
- **스킬 · 움직임 소리:** 원래 기준(가장 큰 0.3초를 −21 dB, Level × 효과음)이 이미 −20 ~ −25 dB라 그대로 두었다.
- **소리가 바로 나오게:** Unity 오디오 버퍼를 1024 → 512로 낮췄다(`ProjectSettings/AudioManager.asset`, 누른 뒤 소리까지 약 85 → 43 ms). 움직임 소리와 발소리는 타격 2 ms 앞에서 시작하게 다시 잘랐다(`bake_moves.py`의 `opening`). 점프의 첫 30 ms는 몸통 크기로 올렸다.

## 1. 경기 음악

| 항목 | 내용 |
|---|---|
| 곡 | 150 BPM · F장조 · 128초. "우당탕탕 우스꽝스러운 브라스 밴드 추격" 프롬프트로 만든 테이크. 원본은 `ArtSource/PawnRush/Music/raw/PawnRushRace_2026-11-14.wav` |
| 자르기 | `ArtSource/PawnRush/Music/bake.py`가 두 파일로 자른다. `Resources/PawnRushMusic/RaceMusic.wav` = 0 ~ 28.40초(한 번), `RaceMusicLoop.wav` = 그 뒤 89.6초(56마디, 반복). 117.98초가 28.38초와 같은 음악이라 이어진다(드럼 타격 일치 0.90, 이음새 앞뒤 파형 닮음 0.88 · 0.91). 후보 여섯 개를 `--try`로 재서 가장 긴 것을 골랐다 |
| 재생 | `PawnRush/PawnRushRoundMusic.cs`, 라운드를 지을 때(`PawnRushRound.Build`) 붙는다. 입장 화면이 닫히면 오디오 시계에 처음 부분과 루프를 이어 걸고 1초 페이드 인, 승리가 정해지면 1초 페이드 아웃 후 멈춘다. 구간 시험 장면도 같은 라운드라 같은 음악이 나온다 |
| 크기 | `GameSettings.Music` × 0.3687(`RACE_GAIN`). 기본 음악 크기에서 RMS −28 dBFS. R654부터 모든 음악의 기준(§0) |
| 가져오기 | 압축해 메모리에 둠, Vorbis 0.8, 48 kHz |

## 2. 움직임 소리 (한 번씩 나는 소리)

| 소리 | 클립 (`Resources/PawnRushSkillSfx/`) | 나는 때 | 크기 (`PawnRushSkillSfx.Level`) |
|---|---|---|---|
| 다이빙 '휙' | `CourseDive` 0.15초. 원본의 오른쪽 채널만 씀(두 채널이 거의 반대라 합치면 소리가 얇아짐) | 좌클릭 다이빙이 시작될 때 | 0.62 (R656, 전 0.41) |
| 잡기 '햡' | `CourseGrab` 0.12초 | 손이 폰 · 물건 · 벽 · 밧줄을 처음 잡을 때(양손이 동시에 잡아도 한 번) | 0.48 (R656, 전 0.32) |
| 점프 '퐁' | `CourseJump` 0.17초 | 바닥에서 점프할 때. 턱을 잡고 넘을 때는 1반음 높게 0.8배 크기 | 0.62 (R656, 전 0.41) |
| 착지 '톡' | `CourseLandLight` 0.2초 | 서서 착지: 0.18초 넘게 떠 있다가 2.2 m/s 넘는 속도로 내려왔을 때 | 0.5 × 속도(2.2 → 6 m/s일 때 0.6 → 1) (R656, 전 0.33) |
| 착지 '털썩' | `CourseLandFlop` 0.41초 | 늘어진 몸(다이빙 끝 · 넘어짐 · 구르기)의 엉덩이 · 가슴 · 머리가 바닥(면이 수평에서 약 53° 안)에 0.7 m/s 넘게 닿을 때(R656: 물리 접촉으로, R652의 '엉덩이가 서 있는 높이의 3/4 아래'는 엎어진 폰이 거의 닿지 않아 소리가 안 났다. R658: 닿은 순간의 콜백에서 바로 내고, 미끄러지며 약하게 닿는 첫 접촉도 잡게 1.2 → 0.7 m/s), 또는 서서 7 m/s 넘게 착지했을 때 | 1 × 충격(0.7 → 5 m/s일 때 0.8 → 1) (R656, 전 0.53) |

- **모서리 잡기 '톡탁' (2026-11-25, R841에 경기에 연결):** `CourseLedgeGrab` 0.07초 — 위 소리들과 같은 결(목소리 없는 짧은 나무 장난감 소리). 사용자가 고른 테이크 21(`ArtSource/PawnRush/Sfx/takes_ledge/`, 프롬프트는 `bake_ledge.py` 맨 위)의 가장 큰 '톡'을 `bake_moves.py`와 같은 규칙으로 자름(Prepare 뒤 −19.5 dB). 손이 벽 윗모서리를 처음 잡을 때(`PawnHand.HoldingLedge`) `RagdollPawn.SoundGrab`이 잡기 '햡'에 더해 `SkillFxKind.CourseGrab` **count 2**를 올리고 모든 PC가 `CourseLedgeGrab`으로 낸다(`Level` 0.48). 사용자 Unity · 온라인 확인 전.
- **반응 소리 (2026-11-25, 경기에 연결, 사람 목소리 없음):** 튜토리얼에서 만들고 사용자 "이건 실제 인게임에서도 플레이어들끼리 작동이 되야해 단 플레이 연타 같은 건 자기 화면에만 나타나게"로 경기에 넣음. ① **잡힌 폰 '뿍'** `CourseGrabbed` 0.07초(테이크 82, 코르크 '뿍'): 손이 다른 폰을 처음 잡은 순간 몸을 시뮬레이션하는 PC(오프라인은 그 PC, 온라인은 방장)의 `RagdollPawn.SoundGrab`이 잡기 '햡'에 더해 `SkillFxKind.CourseGrab` **count 1**을 잡힌 폰 위치로 하나 더 올리고, 다른 효과처럼 모든 PC로 가서 `PawnRushSkillSfx`가 `CourseGrabbed`로 낸다(크기 `Level` 0.51 — Prepare 뒤 −13 dB → 잡기와 같은 −19 dB). 새 효과 종류를 만들지 않아 프로토콜 번호는 그대로이고, 이 변경 전 빌드는 두 번째 잡기 소리로 낸다. 경기 기록의 잡기 횟수(`SteamPawnRushLink`)는 count 1을 세지 않는다. ② **연타 '탁' + 화면 흔들림 — 자기 화면만** `CourseMash0` ~ `5` 각 0.07초(테이크 77의 '탁'을 하나씩 잘라 번갈아, 같은 것 두 번 연속 없음, `Level` 0.6 → 약 −25 dB 발소리 크기): 이 PC의 폰이 잡혀 있는 동안 버둥대기 키(`GameKey.Shove`, 좌클릭)를 누를 때마다 `PawnRushCourseSkills.Mash`가 바로 내고(방장 응답을 기다리지 않음) 시야를 짧게 흔든다(`PawnRushSkillFx.ShakeView` 0.06 m · 0.6°, 0.14초, 설정의 카메라 흔들림을 따름). 아무것도 보내지 않아 다른 사람은 듣지도 보지도 못한다. 넘어짐 소리(테이크 74)는 "넘어짐 소리는 빼주고"로 뺌(파일 없음, 테이크만 남김). 테이크 · 프롬프트는 `takes_reaction/` · `bake_reactions.py` 맨 위. **사용자 Unity · 온라인 확인 전.**
- **바닥 재질과 겹치는 착지:** 재질 표시(`CourseSurfaceSound.land`)가 있는 바닥에서는 '톡' 대신 그 재질의 착지음이 나고, '털썩'에는 재질음이 `flopGain`(기본 0.7)만큼 밑에 깔린다. 1-6 얼음 연못은 0이라 '털썩'만 난다(사용자 2026-12-27 "다이빙 할 때 바닥과 나는 사운드는 공용 사운드로 해줘", R1120).
- **안 나는 때:** 벽 · 턱 · 밧줄 · 갈고리 · 물에 있을 때, 계단을 내려갈 때(기준 미만), 2.5초 넘게 떨어진 뒤(부활), 같은 폰의 앞 착지에서 0.2초(털썩은 0.4초) 이내일 때.
- **재생:** `PawnRushSkillSfx`가 낸다(코스 스킬 `PawnRushCourseSkills`와 같이 붙음). 매번 음높이를 ±0.35반음 흔들고, 같은 프레임에 같은 소리가 여럿이어도 폰마다 따로 낸다. 코스 구간의 거리 규칙(`CourseSoundPlace`)을 따른다.
- **온라인:** 소리가 나는 순간은 몸을 시뮬레이션하는 PC(오프라인은 그 PC, 온라인은 방장)에서 `RagdollLab/RagdollPawn.CourseSounds.cs`가 `SkillFxKind.CourseDive · CourseGrab · CourseJump · CourseLand`로 올린다. 방장의 효과 이벤트 흐름(스킬과 같은 것)이 이를 참가자에게 보내고, 참가자는 화면의 폰과 같은 시각에 재생한다.
  - 이벤트 하나는 32바이트이고, 12인 기준 방장 업로드가 약 7% 늘 것으로 추정한다(측정 아님).
  - 모르는 효과 종류는 무시하므로 프로토콜 번호는 그대로 두었다([DECISIONS R652](../Project/DECISIONS.md)).
- **크기 기준:** 로드할 때 정규화된다(`Prepare`: 가장 큰 0.3초를 −21 dB로, 최대 8배). 그 뒤 50 ms 크기로 재면 폰 대시가 −22 dB, 스킬 타격이 −15 ~ −17 dB다. 움직임 소리는 그 아래로 맞췄다가 R656에 사용자 "1.5배는 키워도 돼"로 올렸다: 다이빙 −17.5, 잡기 −19.5, 점프 −20.5, 톡 −19.5, 털썩 −13.5 dB.

## 3. 발소리

| 항목 | 내용 |
|---|---|
| 클립 | `Resources/PawnRushStepSfx/Walk0` ~ `Walk5`(걷기 테이크에서 한 걸음씩 6개, 0.12초)와 `Run0` ~ `Run5`(달리기 테이크, 0.09초; R657에 빨라진 박자에 맞춰 짧게, 전 0.16 · 0.11초). 걸음마다 같은 크기로 맞췄다 |
| 재생 | `RagdollLab/PawnRushSkills/PawnRushStepSfx.cs`, 코스 스킬과 같이 붙는다. 모든 PC가 화면에 보이는 폰마다 걸음 박자를 센다(아래 조건). 같은 클립이 연속으로 나오지 않고, 음높이를 ±0.5반음 흔든다 |
| 크기 | 걷기 0.44 · 달리기 0.32(R656 1.5배, 전 0.29 · 0.21) × 속도(0.75 ~ 1) × 효과음 설정 × 구간 거리 규칙 × 카메라 거리(6 m부터 줄어 26 m에서 0). 대략 걷기 −26 · 달리기 −24 dB |
| 네트워크 | 보내지 않는다(폰마다 초당 3번). 각 PC가 화면의 움직임에서 만든다 |

박자를 세는 조건:
- **발로 서 있을 것.** 그 PC가 시뮬레이션하는 몸은 Grounded이고, 서 있고, 다이빙 · 벽 · 물 · 밧줄이 아니어야 한다. 참가자 화면의 폰은 엉덩이 아래 바닥이 서 있는 높이에 있고, 위아래 속도가 1 m/s 미만이어야 한다.
- **다리가 움직일 것.** 그 PC가 시뮬레이션하는 몸은 다리 위상(`RagdollPawn.GaitAngle`)이 돌 때. 참가자 화면의 폰은 바닥 기준으로 0.7 m/s 넘게 움직일 때.
- **박자 (R657).** 발이 실제로 디딜 때마다. 다리는 한 주기(걷기 1.8 · 달리기 2.6 · 전력질주 3.3회/초) 안에 두 발이 번갈아 디디므로 달리기 초당 5.2걸음, 전력질주 6.6걸음이다. 시뮬레이션하는 몸은 다리가 앞에 닿을 때마다(주기의 π/2 · 3π/2), 참가자 화면의 폰은 다리와 같은 공식으로 속도에서 (`StepsPerSecond`). R652는 주기당 한 번(2.9 · 3.5)이라 발보다 느렸다.
- **클립 고르기.** 전력질주(Shift, 참가자 화면에서는 3.05 m/s 초과)면 Run, 아니면 Walk.

## 4. 바꾸는 법

- **원본 바꾸기:** `raw/`의 파일을 바꾸고 저장소 루트에서 스크립트를 다시 돌린다. 이 PC에서는 Blender 파이썬으로 실행한다.
  - 움직임 소리: `"C:/Program Files/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe" -I ArtSource/PawnRush/Sfx/bake_moves.py`
  - 미니게임 소리(R675): 같은 파이썬으로 `ArtSource/PawnRush/Sfx/bake_minigame.py`. 원본은 `raw/MiniGame/`, 자르는 곳 · 크기는 파일 맨 위 표(§8).
  - 음악: `ArtSource/PawnRush/Music/bake.py`. `--try 시작 끝`으로 이음새를 잰 뒤 `START`·`END`를 고치고, 출력된 `RACE_GAIN`을 `PawnRushRoundMusic.Gain`에 넣는다.
- **크기 조절:** `PawnRushSkillSfx.Level`의 `Course*` 값, `PawnRushStepSfx.WalkGain` · `RunGain`. 미니게임 소리는 `bake_minigame.py`의 `heard`(들리는 크기)를 고쳐 다시 굽거나, 부르는 곳(`ArenaFx.Sfx` · `Hold`)의 volume을 낮춘다.
- **벽타기 소리:** ~~프롬프트만 있고 파일이 없어 아직 연결하지 않았다.~~ **R1020에 들어감** — 오르는 동안 도는 반복음 `sfx_climb_loop`(`PawnRushClimbSfx`, §20).

## 5. 대계단 · 유리 · 킹 잡기 (R653)

R653("폰러시 플레이테스트 후속")이 넣은 소리다. 유리 파손에는 프로젝트의 유리음을 짧게 편집해 넣었다. 새 소리는 아래 파일명으로 기존 WAV를 덮어쓰면 되고, 원래의 `.meta`는 유지한다. 모노 PCM WAV, 44.1 또는 48 kHz로 내보내고 첫 동작 앞의 무음을 잘라낸다.

| 재생 순간 | `Assets/Resources/` 아래 파일 | ElevenLabs에 넣을 프롬프트 |
|---|---|---|
| 대계단 징검다리에서 약한 유리판이 깨질 때 | `PawnRushHallSfx/BridgeGlassBreak.wav` | One thick glass footbridge pane suddenly cracks underfoot. Crisp snap followed by a few light falling shards, 0.7 seconds, close and dry, no explosion, room echo, voice or music. |

킹 잡기 H의 교체 파일은 `PawnRushMiniGameSfx/`에 둔다. 이동 `sfx_king_hop`, 체크 `sfx_check`, 메이트 `sfx_mate`, 잡기 `sfx_king_capture`, 마지막 잡기 `sfx_king_sweep`, 쟁반 착지 `sfx_ep_tray`, 탈출 `sfx_stalemate`, 구출 `sfx_rescue` 순으로 각 동작에 연결된다. [킹 잡기 프롬프트와 시험 방법](PAWN_RUSH_MINIGAME_SECTIONS.md)

- **대계단 장애물**은 원래 거리 감쇠에 홀 게인 0.55와 효과음 설정을 곱한다. 돌 홀 잔향은 0.4초다. 낙하 기사 착지는 A1 원음의 첫 충격 0.8초만 한 소스로 재생한다. 대리석과 카펫의 착지음, 경고의 박자와 방향은 각각의 기존 클립을 따른다.
- **유리**는 방장과 각 참가자가 판이 새로 깨지는 순간 재생하고, 중간 입장 때 이미 깨진 판은 조용히 상태만 맞춘다.
- **나무 발소리(11-25, 튜토리얼 외나무다리):** 바닥 콜라이더에 `Gameplay/WoodFloor`가 있으면 `PawnRushStepSfx`가 `Resources/PawnRushStepSfx/WoodWalk0` · `WoodRun0`(테이크 하나에서 한 걸음, `ArtSource/PawnRush/Sfx/bake_wood.py` — `bake_glass.py`의 자르는 코드를 그대로 씀)을 낸다. 크기 `WoodGain` 0.3(마른 발소리 −26 dB쯤), 클립이 하나라 음높이를 ±1.2반음 흔듦(`WoodWobble`). 지금은 튜토리얼 다리에만 붙어 있다(`TutorialCourse.MarkBridge`).
- **유리 발소리(R805, 11-23):** 사용자 "대계단 코스에서 유리 밟을 때 나는 소리 넣어줘". `GuessBridge.OnSection`이 판마다 `Gameplay/GlassFloor` 표시를 붙이고(이미 지은 프리팹을 다시 짓지 않아도 됨), `PawnRushStepSfx`가 엉덩이 밑 바닥이 `GlassFloor`이면 `Resources/PawnRushStepSfx/GlassWalk0~5`(0.1초 안팎) · `GlassRun0~5`를 낸다(크기 `GlassGain` 0.6 — 마른 발소리 −26 / −24 dB쯤). 판 사이가 1.05 m라 대부분 뛰어 건너므로, 0.15초 넘게 떴다가 유리판에 내려앉으면 바로 한 번(`GlassLandGain` 0.8). 소리 원본: ElevenLabs flow "대계단 유리 발소리"(taIwcW5WbzmoZtzcjVbx, eleven_text_to_sound_v2), `ArtSource/PawnRush/Sfx/takes_glass/`, 자르기 `bake_glass.py`(프롬프트는 파일 맨 위; Blender 5.2 `blender.exe -b --factory-startup --python …`). 네트워크로 보내지 않는다(발소리와 같음). 사용자 Unity 확인(11-23 "확인"), 두 PC는 미확인.

Unity에서 대계단 낙하 기사와 예고음을 들은 뒤, 유리판이 깨지는 순간 및 안전한 판 위에 머무를 때를 비교한다. 두 PC에서는 다이빙과 잡기의 위치, 같은 판의 파손음이 한 번씩 들리는지 확인한다. 직접 청취 결과는 아직 기록되지 않았다.

## 6. 이전 기록

R646(11-14, "폰러시 테스트 후속")이 다이빙 · 잡기 소리와 코드로 만든 경기 음악을 넣었다. 하지만 커밋 전에 작업 폴더가 되돌려져서 main에 들어가지 않았고, 30e235f7 "제발 돼라" 커밋에만 남아 있다. 같은 날 밤 그 작업은 R653으로 다시 커밋됐고, 그 커밋이 같은 폴더에서 동시에 진행되던 R652의 경기 음악 · 다이빙 · 잡기 파일과 `PawnRushRoundMusic`을 먼저 담았다. 점프 · 착지 · 발소리, 움직임 소리의 크기와 음높이 흔들기, 로비 음악은 R652 커밋에 있다.

## 7. 파일이 없는 소리와 ElevenLabs 프롬프트 (R673)

사용자 "미니게임들의 효과음이 비어있는 부분이 많아 … 자리는 있는데 파일이 없어서 효과음이 없는 것들의 리스트" → "프롬프트 만들어줘". 코드가 부르는 소리 262곳을 파일과 대조한 결과(2026-11-15 main `aac81ee6`) 없는 것들이다. 아래 파일 이름 그대로 넣으면 코드 수정 없이 재생된다(`.meta`는 새로 만든다). 생성 설정: Prompt influence 0.6 ~ 0.7, 반복음(🔁)은 **Loop 켜기 · 3초**, 나머지는 적힌 길이(0.5초 미만이면 0.5초로 만들고 잘라 씀), 프롬프트마다 3 ~ 4개 생성해서 고른다.

**R675에 들어온 것(§8):** 7.1의 `sfx_mg_complete` · `sfx_mg_quarter`, 7.2 · 7.3 전부(13개). 아직 없는 것: `sfx_gate_open`, 7.4 ~ 7.7.

### 7.1 모든 미니게임 공통 — `Resources/PawnRushMiniGameSfx/`

| 파일 | 나는 때 | 프롬프트 |
|---|---|---|
| `sfx_mg_complete` | 미니게임 완료(우리 팀 크게, 상대 작게, 2D) | A short bright royal success flourish: a quick rising three-note brass and glockenspiel sting ending on a warm major chord, cheerful and playful, about 1.2 seconds, clean and close, no voice. |
| `sfx_gate_open` | 완료 뒤 팀 문이 열림 | A heavy ornate palace door unlocking and swinging open: one solid iron latch clunk, then a deep wooden door groan and a soft stone rumble, about 1.5 seconds, a little hall reverb, no voice, no music. |
| `sfx_mg_quarter` | 승격 발판(기물 고르기)이 열림(코드가 1.5배 높게 재생) | A soft magical pedestal waking up: a gentle rising shimmer with one soft chime, about 0.5 seconds, clean, no voice, no music. |
| `sfx_promo_charge` | 승격 발판에 2초 서 있는 동안(11-22, 3D, 내려서면 끊김) | 테이크 없이 합성: `ArtSource/PawnRush/Sfx/bake_promotion.py`(v2 — 사용자 "청량하게 우리 게임 컨셉에 맞는걸로": 글로켄슈필 · 첼레스타 같은 맑은 종이 장조 펜타토닉으로 C5 → E7, 램프 두 개마다 한 음씩 12음 · 사이사이 작은 반짝임 · 가벼운 숨결 · 짧은 밝은 울림, 2.0초, 0.7 음량에 −23 dB. v1의 낮게 오르는 화음은 버림. **v3**(사용자 "저 소리보다는 좀 더 청량하지 않게"): 같은 펜타토닉을 한 옥타브 낮게 C4 → E6, 금속 배음을 줄인 부드러운 말렛 · 오르골 소리, 반짝임은 끝에 몇 개만, 숨결 없음, 어두운 짧은 울림, 전체 약 4.5 kHz 저역 통과) |
| `sfx_promo_ready` | 충전이 끝나 승격 카드가 뜸(11-22, 2D, `PromotionChooser`; 전에는 `sfx_mg_quarter` 1.5배) | 같은 스크립트로 합성: 충전과 같은 말렛 음색, C5 · E5 · G5 · C6를 25 ms씩 굴린 화음, 1.0초, −24 dB |
| `sfx_promo_change` | 기물을 골라 바뀜(11-22, 2D, `PromotionChooser`; 전에는 `sfx_mg_complete` 0.6) | 같은 스크립트로 합성: 펜타토닉 8음을 0.24초에 쓸어 올라 C4 · E4 · G4 · C5 화음과 낮은 울림에 착지, 1.3초, −21 dB |

### 7.2 F 대무도회장 — 태엽 인형 무용수 석상 · 쪽마루 레인 (`MgEnPassant`)

| 파일 | 나는 때 | 프롬프트 |
|---|---|---|
| `sfx_ep_ready` | 석상이 전진하기 직전 0.5초 들썩임 | A tiny wind-up clockwork toy about to move: a quick rattling whir of a small key and spring, light and mechanical, about 0.5 seconds, close and dry, no voice, no music. |
| `sfx_ep_step` | 석상이 한 칸 내딛음(두 칸 전진이라 두 번) | One quick step of a small wooden clockwork dancer doll sliding forward on a polished parquet floor: a soft wooden clack with a short gear click, about 0.2 seconds, close and dry, no voice, no music. |
| `sfx_ep_window` | 잡을 수 있는 1.2초가 열림 | A bright short music-box cue meaning "now": one clear high bell note with a tiny sparkle, about 0.4 seconds, clean, no voice, no long tail. |
| `sfx_ep_clank` | 창이 아닐 때 부딪혀 튕겨 나옴 | A small clockwork doll bumped too early: a dull hollow metal-and-wood clank with a short rattle of loose gears, about 0.3 seconds, close and dry, no voice, no music. |
| `sfx_ep_capture` | 석상을 잡아 쓰러뜨림(I 침실에서도 씀) | A wooden chess pawn knocked over and captured: a crisp wooden topple clack and a quick tumble onto a wooden floor, satisfying and playful, about 0.5 seconds, close and dry, no voice, no music. |

### 7.3 G 왕의 행차 회랑 — 킹 썰매 호송 · 모래 칸 · 룩 탑 캐슬링 (`MgKingEscort`)

| 파일 | 나는 때 | 프롬프트 |
|---|---|---|
| `sfx_sled_drag` 🔁 | 썰매를 끄는 동안(속도에 따라 음높이 0.8 ~ 1.2) | Seamless loop of a heavy walnut sled with wooden runners dragged slowly over a polished wooden floor: a steady low scraping rumble with soft rope creaks, even and continuous, close and dry, no voice, no music. |
| `sfx_sand_crunch` 🔁 | 모래 칸 위를 끄는 동안 | Seamless loop of sled runners crunching slowly through coarse sand: a steady granular crunch and hiss, even and continuous, close and dry, no voice, no music. |
| `sfx_stone_drag` 🔁 | 룩 석상이 움직이는 동안 | Seamless loop of a large stone chess rook tower sliding slowly across a stone floor: a deep steady grinding scrape, even and continuous, close, no voice, no music. |
| `sfx_sled_blocked` | 썰매가 막혀 멈춤 | A wooden sled jolting to a stop against a block: one dull wooden thunk with a short rattle of the statue on top, about 0.35 seconds, close and dry, no voice, no music. |
| `sfx_latch` | 정지 칸에서 걸쇠가 걸림 | A brass latch snapping shut as a sled locks into place: one crisp metallic click-clack, about 0.25 seconds, close and dry, no voice, no music. |
| `sfx_castle_land` | 도착 — 룩 탑이 킹을 뛰어넘어 착지(캐슬링) | A big stone chess rook tower hopping over and landing: a heavy satisfying stone thud with a little dust crumble, about 0.8 seconds, close, no voice, no music. |

### 7.4 H 국왕 체스 홀 — 킹 잡기 (`MgCheckmate`)

지금은 다른 소리를 대신 튼다. 프롬프트는 R653이 쓴 것을 그대로 둔다([미니게임 구간](PAWN_RUSH_MINIGAME_SECTIONS.md) 맨 위 표): `sfx_check` · `sfx_mate` · `sfx_king_capture` · `sfx_king_sweep` · `sfx_rescue` · `sfx_stalemate` · `sfx_king_hop` · `sfx_ep_tray`(F 쟁반에서도 씀).

### 7.5 I 국왕 침실 — 체크 막기 (`MgCheckBlock`)

| 파일 | 나는 때 | 프롬프트 |
|---|---|---|
| `sfx_cart_roll` 🔁 | 킹 카트를 옮기는 동안 | Seamless loop of a small wooden cart with brass wheels rolling slowly across a marble floor: a soft steady wheel rumble with faint creaks, even and continuous, close, no voice, no music. |
| `sfx_beam_hum` 🔁 | 체크 빛줄기가 켜져 있는 동안(작게 재생) | Seamless loop of a soft magical energy beam humming: a warm low hum with a faint shimmering overtone, steady and continuous, never harsh, no voice, no music. |
| `sfx_shield_lock` | 방패를 끼워 공격선을 막음 | A brass shield sliding into a rail and locking: a quick metal slide followed by a firm click-clunk, about 0.5 seconds, close and dry, no voice, no music. |
| `sfx_piece_fall` | 공격하던 나이트를 쓰러뜨림 | A tall wooden chess knight toppling onto a wooden board: a short wobble and a hollow wooden clatter as it falls, about 0.6 seconds, close and dry, no voice, no music. |
| `sfx_double_check` | 이중 체크 경고 | A short urgent double warning chime: two quick sharp bell strikes, slightly dissonant, alarming but not harsh, about 0.6 seconds, clean, no voice, no music. |
| `sfx_resolve` | 체크 하나를 풂 | A relieved resolving chime: a soft rising two-note glockenspiel phrase, about 0.5 seconds, clean, no voice. |
| `sfx_ep_capture` | 그 밖의 공격 기물을 잡음 | (F와 같은 파일) |

### 7.6 J 왕궁 세탁장 — 물 위 섬 · 나이트 도약대 · 비눗물 (`MgKnightPads` · `MgWaterReturn`)

| 파일 | 나는 때 | 프롬프트 |
|---|---|---|
| `sfx_pad_launch` (R1020에 들어감, §20) | 도약대가 폰을 ㄱ자로 튕겨 올림 | A springy wooden launch pad flinging a small toy figure into the air: a quick taut spring twang with a soft wooden thump and a short whoosh, about 0.4 seconds, playful, close and dry, no voice, no music. |
| `sfx_splash` | 물에 빠짐 | A small toy figure falling into a tub of soapy laundry water: a medium splash with bubbly foam fizz, about 0.8 seconds, close, no voice, no music. |

### 7.7 소드 파이트 스킬 — `Resources/SwordFightSkillSfx/`

| 파일 | 나는 때 | 프롬프트 |
|---|---|---|
| `EdgeCast` | E 스킬 시전(킹 · 퀸 · 룩) | A sword ability powering up: a quick metallic blade ring with a short rising whoosh of energy, about 0.4 seconds, crisp, no voice, no music. |
| `RookBreak` | 룩 E로 바닥이 부서짐 | A heavy stone floor cracking under a mighty blow: a deep crunching crack with small debris, about 0.7 seconds, punchy, no voice, no music. |
| `KingRepel` | 킹이 막기로 공격자를 튕겨냄 | A blocked attacker thrown back: a solid metallic deflect clang followed by a short whoosh, about 0.4 seconds, crisp, no voice, no music. |
| `CastPawn` | 폰이 스킬을 시전 | A small piece readying a quick move: a short light sword shing with a soft whoosh, about 0.3 seconds, crisp, no voice, no music. |
| `PawnStep` | 폰 스킬 스텝 | A quick light dash step: a short sharp whoosh with a soft foot scuff, about 0.25 seconds, close and dry, no voice, no music. |
| `PawnHit` | 폰이 대각선으로 들이받아 맞힘 | A small body checking another: a punchy soft thump with a cloth rustle, about 0.3 seconds, close and dry, no voice, no music. |
| `PawnBounce` | 정면으로 부딪혀 튕김 | A head-on bump that bounces back: a soft rubbery bonk with a tiny rebound, about 0.3 seconds, playful, close and dry, no voice, no music. |

빠진 게 아닌 것: `KingLandHit` · `KingDrop`은 다른 소리를 빌려 쓰고(별칭), `EdgeCancel` · `BishopDrop`은 일부러 소리를 끊는다. `BishopFire` · `BishopSlow` · `BishopPin`은 10-27부터 쓰지 않는 옛 비숍 기술이라, `sfx_mg_install`은 궁전 미니게임에서 재생되지 않는 옛 자리라 프롬프트를 쓰지 않았다.

## 8. 미니게임 소리 적용 (R675)

2026-11-15 사용자 "지금까지 뽑은 효과음들이야 전부 적용시키고 푸시해줘" — §7 프롬프트로 만든 테이크 13개. 파일 이름이 §7의 '나는 때' 문구로 왔고, F의 첫 파일은 구간 이름 "대무도회장 (태엽 인형 무용수)"으로 와서 표 첫 줄 `sfx_ep_ready`로 넣었다(0.5초 · 태엽 따르륵 6번이라 프롬프트와 맞음). 원본은 `ArtSource/PawnRush/Sfx/raw/MiniGame/<파일 이름>.wav`, `ArtSource/PawnRush/Sfx/bake_minigame.py`가 `Resources/PawnRushMiniGameSfx/`에 굽는다. 코드가 이미 이 이름들을 부르고 있어 파일만 넣으면 난다. **사용자 청취 · 플레이 확인 전.**

| 파일 | 원본에서 쓴 곳 | 길이 | 들리는 크기 400 ms / 100 ms (dB) | 다듬은 것 |
|---|---|---|---|---|
| `sfx_mg_complete` | 0.032 ~ 1.0초 | 0.97초 | −18.5 / −15.8 | 왼쪽 채널만(두 채널이 반쯤 반대라 합치면 얇아짐), 끝 0.15초 페이드 |
| `sfx_mg_quarter` | 0 ~ 0.45초 | 0.45초(코드가 1.5배 높여 0.3초) | −24.0 / −20.4 | 250 Hz 아래 웅웅거림 깎음, 오르는 반짝임은 그대로 |
| `sfx_ep_ready` | 0.09 ~ 0.45초 | 0.36초 | −26.6 / −24.7 (×0.6) | 첫 따르륵부터, 피크 8 dB 누름 |
| `sfx_ep_step` | 0.31 ~ 0.45초 | 0.14초 | −25.3 / −23.9 | 원본은 0.3초 미끄러진 뒤 '탁' → 0.15초 간격 두 번이라 미끄러짐 36 ms + '탁'만, 피크 6.5 dB |
| `sfx_ep_window` | 0 ~ 0.486초 | 0.49초 | −21.0 / −17.7 (×0.8) | 왼쪽 채널, 300 Hz 아래 깎음, 끝 0.12초 페이드(원본이 울리다 잘림) |
| `sfx_ep_clank` | 0.934 ~ 1.18초 | 0.25초 | −23.8 / −21.6 | 원본은 2초 동안 태엽이 18번 딸깍임 → 가장 큰 딸깍부터 셋, 피크 8 dB |
| `sfx_ep_capture` | 0.016 ~ 0.45초 | 0.43초 | −27.8 / −22.6 | 첫 '딱'이 몸통보다 20 dB 커서 피크 12 dB 누름. 그래도 400 ms 기준(−20)보다 작다 |
| `sfx_sled_blocked` | 0.504 ~ 0.95초 | 0.45초 | −21.0 / −17.1 | 앞 0.5초 웅웅거림 자름 |
| `sfx_latch` | 0.076 ~ 0.25초 | 0.17초 | −25.3 / −22.9 | 앞 76 ms 빈소리 자름, 피크 8 dB |
| `sfx_castle_land` | 0.028 ~ 0.8초 | 0.77초 | −23.6 / −18.9 | 첫 쾅 피크 12 dB |
| `sfx_sled_drag` 🔁 | 20.6초부터 7.37초 | 7.37초 | RMS −30 (×0.6) | 30초 테이크에서 시작과 끝이 가장 닮은 구간(0.4초 스펙트럼 차 2.9 dB · 앞뒤 3초 크기 차 1.9 dB), 끝을 처음에 0.4초 겹쳐 이음, 피크 2.5 dB |
| `sfx_sand_crunch` 🔁 | 15.4초부터 10.0초 | 10.0초 | RMS −31 (×0.6) | 같은 방법(2.7 · 1.2 dB). 썰매 소리 위에 겹쳐 1 dB 작게 |
| `sfx_stone_drag` 🔁 | 3.05초부터 7.94초 | 7.94초 | RMS −30 (×0.6) | 같은 방법(2.6 · 2.1 dB) |

- **공통:** 모노 48 kHz, 1 ms 페이드 인, 피크 −1 dBFS. 두 채널이 닮으면 합치고(L/R 닮음 0.2 이상) 아니면 큰 쪽 하나. `.meta`는 메모리에 PCM으로 풀어 두고 미리 읽는다(첫 재생 지연 없음). **가져올 때 정규화는 끔** — 이 폴더의 예전 파일들은 켜져 있지만 여기서 맞춘 크기를 지키려고.
- **크기:** §0(R654)의 기준에 부르는 곳의 volume과 기본 효과음 0.8을 넣어 맞춤(괄호의 ×값이 volume). 짧게 '딱' 하는 소리는 400 ms 대부분이 조용해서 400 ms 기준에 맞추려면 피크를 15 ~ 25 dB 눌러야 해 소리가 뭉개진다 → 피크 누름은 8 dB(쓰러뜨림 · 캐슬링 12 dB)까지만 하고 100 ms 크기를 같이 적었다(다른 효과음은 100 ms가 400 ms보다 4 ~ 6 dB 큼). 그래서 쓰러뜨림(`sfx_ep_capture`) · 걸쇠 · 딸깍이 400 ms 표보다 2 ~ 8 dB 작다. 들어 보고 작으면 그 줄의 `most`(누름 한도)를 올린다.
- **반복음이 끊김 없이 돎 (코드):** `ArenaFx.Hold`에 `loop`를 더함 — 전에는 클립이 끝나면 다음 프레임에 처음부터 다시 틀어 이음새마다 한 프레임 비었다. 행차 회랑 세 반복음과, 파일은 아직 없는 I 침실의 `sfx_cart_roll` · `sfx_beam_hum`이 `loop: true`. 반복음은 잘라야 멈추므로 두 게임이 꺼질 때(`OnDisable`) 자른다. 모래 · 룩 반복음도 썰매 · 움직이는 룩을 따라간다(전엔 처음 튼 자리에 남았다). 굽고 나서 잰 이음새의 샘플 튐은 평소 파형 변화보다 작다(썰매 0.0009 / 0.012, 모래 0.008 / 0.033, 룩 0.005 / 0.005).
- **같은 파일이 나는 다른 곳:** `sfx_ep_capture`는 I 침실(공격 기물 잡기)과 J 세탁장(나이트 도약대 발판, 진행에 따라 높아짐)에서도 난다 — 이번에 처음 소리가 난다. `sfx_mg_complete`는 승격 발판을 고를 때도 0.6으로 난다.
- **아직 없음:** `sfx_gate_open`(팀 문 열림), §7.4 ~ 7.7. (R771에 `sfx_ep_tray`가 들어옴 — §8-1)

## 8-1. 미니게임 빈 소리 정리 · F 대무도회장 (R771, 2026-11-22)

사용자 "거인 체스 제외 하고 코스 구간 사운드 빈 곳 알려줘" → "그럼 미니게임 부터 다시 정리 해봐" → "무도회장 부터 시작". 코드가 부르는 소리 이름을 모두 `Resources` 파일과 대조한 결과(11-22 main `cd57ea3b` + 작업 트리):

| 게임 | 상태 |
|---|---|
| A · B · C · D · E | 빈 곳 없음(문 열림도 각 방 전용) |
| F 대무도회장 | **R771에 채움**: 쟁반 착지 · 거울 문(아래) |
| G 왕의 행차 회랑 | 문 열림 무음(공용 `sfx_gate_open` 없음) |
| H 국왕 체스 홀 | 문 열림 무음, 8개 대체음(§7.4). 쟁반 `sfx_ep_tray`는 R771부터 진짜 파일 |
| I 국왕 침실 | 7곳 무음(§7.5 여섯 + 문 열림) |
| J 왕궁 세탁장 | 문 열림은 소리 코드 자체가 없음(`MiniGameLaundryFx.Opened`), 도약대 · 빠짐은 정원 물 튐 대체음(§7.6) |

25 · 50 · 75 % 진행 소리는 빈 곳이 아니다(11-07 사용자가 뺌).

**F에 넣은 것.** ElevenLabs flow `F 대무도회장 빈 소리`(`xHQF1q4D6Ks0S9PfZ3jX`, eleven_text_to_sound_v2, influence 0.6, 2가지 × 4). 받은 테이크는 `ArtSource/PawnRush/Sfx/raw/MiniGame/takes_R771/`, 고른 것을 `raw/MiniGame/<이름>.wav`로 풀어 `bake_minigame.py` 표에 더함(기존 파일은 다시 구워도 바이트 그대로). 테이크는 숫자로만 골랐다(귀로 들은 것 아님).

| 파일 | 나는 때 | 프롬프트 | 고른 테이크 · 결과 |
|---|---|---|---|
| `sfx_ep_tray` | 잡은 석상이 날아가 쟁반 벤치에 떨어짐(`MgEnPassant`, 1.0). H 쟁반(`MgCheckmate`, .34)도 이 파일 — 전에는 래칫 대체음 | A small wooden clockwork dancer doll tossed through the air lands flat across a wooden bench: one light hollow wooden clatter as it drops onto the boards, a quick tiny rattle of loose brass gears inside it, then still. Close and dry, playful, no reverb tail. No music, no voice. (1 s) | 1번: 0.05 s의 '탁' 하나와 0.35 s까지 달그락, 넷 중 가장 덜 쉿쉿거림(중심 3.3 kHz, 나머지 5 ~ 6 kHz). 0.4 s, 들리는 크기 −22 / −17.7 dB(400 / 100 ms), 피크 누름 3.5 dB |
| `sfx_ballroom_gate` | F 거울 문이 오름(4.6 m를 1.2 s, `MiniGameDoorGateFx.GateSound` — F만. I는 공용 `sfx_gate_open`) | A tall mirrored ballroom door in a brass frame sliding straight up in its grooves: a smooth quick rising brass rail glide with a soft clockwork counterweight whir and a faint glassy shimmer, ending at the top in one soft solid brass clunk. About 1.5 seconds, light hall reverb. No music, no voice. (1.8 s) | 3번: 몸통이 1.0 s 이어지고 높은 대역이 차츰 올라감(다른 셋은 0.5 ~ 0.75 s에 끝남) — 문 움직임과 길이가 가장 맞음. 1.6 s(끝 0.4 s 페이드), −21 dB |

코드: `MiniGameGateMoment.GateSound`(가상, 기본 `sfx_gate_open`). 방 전용 소리 파일이 없으면 공용으로 넘어간다(`fallbackPath`). 사용자 확인(11-22 "확인").

## 8-2. G 왕의 행차 회랑 문 · H 국왕 체스 홀 (R772, 2026-11-22)

사용자 "확인 G랑 H 시작". ElevenLabs flow `G · H 미니게임 빈 소리`(`4D8axxzwyD2J4mVnWgVN`, eleven_text_to_sound_v2, influence 0.6, 11가지 × 4). 테이크는 `ArtSource/PawnRush/Sfx/raw/MiniGame/takes_R772/`, 숫자로만 골랐다(크기 · 쉿 소리 비율 · 타격 시각 · 음높이; 귀로 들은 것 아님). 넷 중 셋이 12 dB 넘게 조용하거나 쉿 소리뿐인 종류도 있어 그런 것은 뺐다.

**문 소리 — 방마다 따로, 연출 박자에 맞춰 합침.** 문 하나를 통째로 만들면 연출과 박자가 어긋나므로 조각 넷을 만들어 `ArtSource/PawnRush/Sfx/compose_gates.py`가 연출 코드의 시각에 놓는다(→ `raw/MiniGame/<이름>.wav` → `bake_minigame.py`, 0부터 자름). 각 조각은 가장 큰 100 ms로 맞춘 뒤 상대 크기로 섞는다.

| 조각 | 프롬프트 | 고른 테이크 |
|---|---|---|
| `gate_wood_rise` | A tall carved wooden palace door hauled straight up into the wall by hidden counterweights: a smooth heavy wooden slide with a soft low rumble and a faint chain rattle, about one second, ending in a soft muffled wooden thud at the top. Light stone hall reverb. No music, no voice. (1.8 s) | 1(가장 낮고 매끄러움) |
| `g_banner_drop` | A ceremonial brass banner rod snapping up into place with a bright metallic clack, and a heavy embroidered cloth banner instantly unfurling and dropping open with one sharp full whoosh-flap, then a little settling flutter. About 0.8 seconds, close and dry. No music, no voice. (1.2 s) | 3(펄럭임이 0.12 s에 가장 큼 — G 천이 펼쳐지는 때) |
| `h_square_flip` | One flat wooden chessboard square flipping over quickly and slapping down onto a wooden floor: a short airy flick then one crisp hollow wooden clack. About 0.25 seconds, close and dry. No music, no voice. (0.6 s) | 3(나무 '탁' 하나, 넷 중 가장 나무다움) |
| `h_brass_edge` | A long brass edging strip slamming down flat onto a wooden floor all at once: one bright solid brass clang-thud with a short metallic ring. About 0.5 seconds, close, light room. No music, no voice. (0.8 s) | 3(유일하게 밝음, 나머지는 20 dB 작은 둔탁음) |

| 파일 | 붙는 곳 | 합친 시각 | 결과 |
|---|---|---|---|
| `sfx_procession_gate` | `MiniGameProcessionGateFx.GateSound` | 문 0 s(−3 dB) + 깃발 가장 큰 곳 0.12 s(막대는 0.09 s까지 솟고 천은 0.04 ~ 0.2 s에 떨어짐) | 1.8 s, −21 dB |
| `sfx_chesshall_gate` | `MiniGameChessHallGateFx.GateSound` | 문 0 s(−5 dB) + 칸 네 줄 '탁' 0.25 · 0.35 · 0.45 · 0.55 s(`FirstRow` .08 + 줄 × `RowGap` .1 + `Flip` .17; 가장자리 칸은 25 ms 뒤 작게) + 놋쇠 테두리 0.62 s(`edgeAt` .59부터 `Slam`) | 1.8 s, −21 dB. 잰 시작점 0.24 · 0.34 · 0.44 · 0.54 s |

**H 대체음 7개 → 진짜 파일**(프롬프트는 R653 [미니게임 구간](PAWN_RUSH_MINIGAME_SECTIONS.md) 표 + "No music, no voice", 0.5 s 미만은 0.5 s로 만들어 자름. 쟁반 `sfx_ep_tray`는 R771):

| 파일 | 고른 테이크 | 결과(들리는 크기 400 / 100 ms) |
|---|---|---|
| `sfx_check` | 3: '틱' 하나(나머지는 둘 · 셋) | 0.22 s, −24.8 / −21.4 |
| `sfx_mate` | ~~4의 첫 두 음(A → E 말렛)~~ → **R776**: 사용자에게 '뿡'으로 들려 새 노드 `sfx_mate v2`("A small polished ivory chess king snapping still and locking in place: one crisp bright wooden click with a short clear brass ting on top, tight and dry, about 0.3 seconds, no low thump, no boom. No music, no voice.", influence 0.7)의 3(`takes_R776/`): 딸깍 뒤 2.45 kHz 띵, 넷 중 쉿 소리가 가장 적음. 볼륨 .65 → 1 | 0.25 s, −23.2 / −19.3 |
| `sfx_king_capture` | 2: 쉿 소리가 가장 적음 | 0.38 s, −22.7 / −16.9 |
| `sfx_king_sweep` | 2: E · G · B · E로 오르는 아르페지오 | 0.9 s, −19 / −16.8 |
| `sfx_rescue` | 2: 0.28 s 간격 '딸깍' 둘 | 0.45 s, −26.9 / −21.9 |
| `sfx_stalemate` | 1: 바람 '휙' 하나 | 0.41 s, −24 / −21.5 |
| `sfx_king_hop` | 1: 유일하게 12 dB 넘게 조용하지 않은 '톡' | 0.15 s, −26.5 / −24.8 |

**`MgCheckmate` 호출 바꿈:** 대체음을 휘던 음높이(메이트 .85 · 구출 1.18 · 탈출 1.12 · 이동 .82)를 1로. 체크(.90 + .14 × 체크 수)와 잡기(.92 + .04 × 잡은 수)의 오름은 그대로. 볼륨은 대체음을 줄이던 값이라 짧은 '딸깍'에는 너무 작아(파일을 피크까지 올려도 −31 ~ −35 dB) 잡기 .68 · 구출 .38 · 탈출 .31 → 1, 이동 .24 → .5로 올림. 체크 .48 · 메이트 .65 · 마무리 .82 · 쟁반 .34는 그대로.

남은 미니게임 빈 곳: I 7곳(§7.5 여섯 + 문), J 문(`MiniGameLaundryFx.Opened`에 소리 코드 없음) · 도약대 · 빠짐 대체음.

## 8-3. H 공격 칸 판이 켜지는 소리 (R773, 2026-11-22)

사용자가 H의 파란 공격 칸 판(우리 폰 주위 3 × 3) 그림과 함께 "여기 움직일 때 나는 소리도 해". 판에는 소리가 없었다.

- **나는 때:** `MgCheckmate.PlateStep` — 우리 팀 서 있는 폰(판이 세는 폰과 같음)이 새 칸에 서거나 판 밖 · 쓰러짐에서 다시 칸에 서면 그 칸 위에서 `sfx_attack_squares`(볼륨 .5, 3D). 판처럼 각 PC가 그리는 폰에서 계산하고 보내는 것은 없다. 여러 폰이 같이 옮겨도 0.06 s에 한 번.
- **소리:** ElevenLabs flow `G · H 미니게임 빈 소리`. 첫 프롬프트 "A few squares of soft blue light switching on across a polished wooden chessboard … airy swish with a faint clean glassy hum …"의 넷은 250 Hz 아래 웅웅거림이거나 30 dB 넘게 조용해 버림. 두 번째 "A quick soft brush of fingertips across a small row of tiny glass wind chimes, a light airy shimmer that swells in and fades fast, gentle and clean, close, about 0.3 seconds. No music, no voice."(influence 0.7)의 3번: 넷 중 유일하게 커졌다 작아지는 모양(0.45 s에 끝남). 0 ~ 0.42 s, 끝 0.15 s 페이드, 들리는 크기 −28 / −24.9 dB(400 / 100 ms) — 걸을 때마다 나므로 발소리(−26) 아래.
- **바꾸는 법:** 시끄러우면 `bake_minigame.py`의 `sfx_attack_squares` `heard`를 낮추거나 `PlateStep`의 .5를 줄인다. 다른 테이크는 `raw/MiniGame/takes_R773/`.

## 8-4. I 국왕 침실 (R774, 2026-11-22)

사용자 "확인 다음"(R772 · R773 확인). ElevenLabs flow `I 국왕 침실 빈 소리`(`3PGmVTsMBVB9HcMuDFOw`, eleven_text_to_sound_v2, influence 0.6, 6가지 × 4). 프롬프트는 §7.5 그대로(반복음은 Loop 켜기 6 s). 테이크 `raw/MiniGame/takes_R774/`, 숫자로만 골랐다.

| 파일 | 나는 때(`MgCheckBlock`, 볼륨) | 고른 테이크 | 결과 |
|---|---|---|---|
| `sfx_shield_lock` | 방패 카트가 막는 칸에 들어감(1) | 3: 0.03 s 미끄러짐 · 0.24 s '철컥', 쉿 소리가 가장 적음 | 0.52 s, −21.2 / −18.2 dB |
| `sfx_piece_fall` | 나이트를 끌어내 쓰러뜨림(1) | 1: 흔들림 뒤 나무 와르르, 넷 중 가장 낮음 | 0.7 s, −21.5 / −15.9 |
| `sfx_double_check` | 숨은 이중 체크가 솟음(1) | 2: 종 두 번(0.12 · 0.38 s), 1027 / 987 Hz로 맥놀이 | 0.75 s, −20 / −18.4 |
| `sfx_resolve` | 킹을 안전한 칸으로 옮겨 이중 체크를 풂(1) | 1: D6 → F6 두 음(넷 다 −40 dB대로 작게 나와 가장 많이 키움) | 0.6 s, −22 / −19.1 |
| `sfx_cart_roll` 🔁 | 방패 카트를 미는 동안(.6) | 3: 넷 중 덜컥임이 가장 적음 | 6 s 통째, RMS −30 |
| `sfx_beam_hum` 🔁 | 체크 빛줄기가 살아 있는 동안 줄마다(.35, 이중 체크까지 7개) | 2: 유일하게 250 Hz 위에 소리가 있음(나머지는 노트북이 못 내는 초저음) | 6 s 통째, RMS −33 |
| `sfx_gate_open` | I 문 열림(`MiniGameDoorGateFx` 공용) · 전용 IGateFx가 없는 방의 대체 | R772 `gate_wood_rise` 1(I 문도 G · H와 같은 `G_TeamGateDoor`) | 1.7 s, −21 |

- **반복음 통째로:** ElevenLabs 반복 모드 테이크는 끝이 처음으로 이어지게 나온다. `loop()`는 앞뒤 1.5 s 여유가 필요해 6 s 테이크에서 구간을 못 찾으므로 `LOOPS`에 `whole`을 더해 그대로 쓴다. 구운 파일 이음새 튐: 카트 0.0004 · 빛줄기 0.0003(평소 0.0039 · 0.0030), 앞뒤 50 ms 크기 차 1 dB 이하.
- **코드:** 카트 굴림 반복음이 킹 자리(레일이 없는 곳)에서 나던 것을 움직이는 카트 위치로, 매 프레임 따라감.

남은 미니게임 빈 곳: J 문(`MiniGameLaundryFx.Opened`에 소리 코드 없음) · 도약대 · 빠짐 대체음.

## 8-5. J 왕궁 세탁장 — 미니게임 빈 소리 끝 (R777, 2026-11-22)

사용자 "확인 j 세탁장"(R776 확인). ElevenLabs flow `J 왕궁 세탁장 빈 소리`(`nIjEy6DLNDaqpXbkTc6R`, influence 0.6, 3가지 × 4), 테이크 `raw/MiniGame/takes_R777/`, 숫자로만 골랐다.

| 파일 | 나는 때(볼륨) | 프롬프트 | 고른 테이크 · 결과 |
|---|---|---|---|
| `sfx_laundry_gate` | 완료 뒤 수문이 오르고 비눗물이 2.5 s 쏟아짐(`MiniGameLaundryFx.Opened`, 1, 수문 자리 — **새 코드**: J는 자기 IGateFx라 공용 문소리가 닿지 않아 무음이었다) | A heavy wooden sluice gate in a palace laundry hauled up with a short wooden creak and a chain rattle, then soapy water gushing out from under it in a strong foaming rush that slowly calms with fizzing suds, about 2.5 seconds, close, light room. No music, no voice. (3 s) | 4: 조용히 시작해 0.5 ~ 0.9 s에 가장 크고 3 s까지 잦아듦. 2.9 s(끝 0.8 s 페이드), −21 dB |
| `sfx_pad_launch` | 도약대 노즐이 폰을 튕김(`MgKnightPads`, .8) — 전에는 정원 `PadSplash` | A brass nozzle suddenly shooting a short powerful jet of soapy water straight up, flinging a small wooden toy figure into the air: a quick pressurized water spurt with a light springy whoosh, playful, about 0.5 seconds, close and dry. No music, no voice. (0.8 s) | 3: 넷 중 가장 꽉 차고 덜 날카로움(중심 1.8 kHz). **뺌** — 사용자 "세탁장 전에 있던 점프 했을 때 물방울 소리가 더 나아": 파일을 지워 정원 `PadSplash`가 그대로 난다(테이크는 `takes_R777/`에 남김) |
| `sfx_splash` | 비눗물에 빠짐(`MgWaterReturn` 1 · 기물 `MgKnightPads` .6) — 전에는 정원 `GardenSplash` 셋 중 하나 | §7.6 그대로(1.2 s) | 1: 밝은 넷 중 쉿 소리가 가장 적음. 1.04 s, −20 / −18.3 |

**미니게임 A ~ J 끝:** 코드가 부르는 미니게임 소리 중 파일이 없거나 대체음으로 나는 곳은 J 도약대(사용자가 정원 물방울 소리를 고름)뿐이다. 남은 공용 빈 곳은 미니게임 밖: 낙하 `sfx_fall` · 복귀 `sfx_respawn`(대체음), 승리 · 패배 결과 음악(§9).

## 9. 낙하 · 복귀 소리와 승리 · 패배 음악 (R679)

사용자(6 대 6 시험 뒤) "낙하 시 유저피드백 확실히" · "승리,패배 BGM 추가". 코드 자리는 들어갔고 **파일은 아직 없다.**

| 자리 | 파일 | 지금 | 부르는 곳 |
|---|---|---|---|
| 내 폰이 떨어짐 · 물에 빠짐 | `Assets/Resources/PawnRushMiniGameSfx/sfx_fall.wav` | 없음 → `PawnRushSkillSfx/SkillFail`이 대신 | `PawnRushFallNotice.Begin`(2D, 내 폰만) |
| 체크포인트로 돌아옴 | `Assets/Resources/PawnRushMiniGameSfx/sfx_respawn.wav` | 없음 → `sfx_mg_quarter`(승격 발판 차임)가 대신 | `PawnRushFallNotice.Back`(2D, 내 폰만) |
| 이긴 팀 결과 음악 | `Assets/Resources/ResultMusic/Victory.wav` | 없음 → 무음 | `ResultMusic.Play`(폰 러쉬 승리 장면 · 소드 파이트 결과) |
| 진 팀 결과 음악 | `Assets/Resources/ResultMusic/Defeat.wav` | 없음 → 무음 | `ResultMusic.Play`(폰 러쉬 패배 장면 · 소드 파이트 결과) |

결과 음악은 굽는 단계가 필요 없다: 불러올 때 앞 30초의 RMS를 재서 다른 음악과 같은 크기(기본 음악 음량에서 −28 dBFS)로 맞추고 한 번만 재생한다(반복 없음). 폰 러쉬 결과 장면은 12초 뒤 로비로 가므로 **10 ~ 14초** 길이가 맞다. 효과음 둘은 받으면 `ArtSource/PawnRush/Sfx/bake_minigame.py` 방식으로 앞 빈소리를 자르고 크기를 맞춰 넣는다.

ElevenLabs 프롬프트:

- **sfx_fall** (Sound Effects, 0.7초): `Short cartoon falling whistle: a quick descending slide-whistle "pew-oo" ending in a soft muffled thud, light and comedic, a small wooden chess piece tumbling off a ledge, dry, close, no reverb tail, no music, no voice`
- **sfx_respawn** (Sound Effects, 0.5초): `Short bright magical pop with a tiny rising two-note chime, a wooden chess piece popping back onto a board, playful, clean attack, dry, no reverb tail, no music, no voice`
- **Victory** (Music v2.5, 12초): `Triumphant comedic brass band victory fanfare, 150 BPM, F major, the same marching band as a playful chase theme: bright trumpets and trombones, tuba, snare roll into a big held final chord with a cymbal crash, joyful and a little silly, about 12 seconds, a clear ending, instrumental only`
- **Defeat** (Music v2.5, 10초): `Gentle comedic "better luck next time" brass band sting, slow, F minor resolving to a warm major chord, a muted trumpet wah-wah falling phrase answered by tuba, soft brushed snare, light-hearted and not sad, about 10 seconds, a clear ending, instrumental only`

귀로 들은 것 없음 — 임시 대체음(스킬 실패음 · 승격 차임)이 어울리는지도 사용자 확인 전.

**R778(11-22) 낙하 · 복귀 파일 들어감.** 사용자 "낙하 · 복귀 시작". ElevenLabs flow `공용 낙하 · 복귀 소리`(`DRKko7Y2IUGNbouzEKmz`, 2가지 × 4), 테이크 `ArtSource/PawnRush/Sfx/raw/MiniGame/takes_R778/`, `bake_minigame.py`로 굽기. 숫자로만 골랐다.
- `sfx_fall`: 위 프롬프트에서 끝의 "ending in a soft muffled thud"를 "fading away downward … no thud at the end"로(물에 빠질 때도 같은 소리라). 넷 다 깨끗한 미끄럼 휘슬, 4번 = 가장 빨리 내려감(1.8 → 0.83 kHz, 0.5 s). 0.62 s, 들리는 크기 −21 dB(볼륨 .8).
- `sfx_respawn`: 위 프롬프트 그대로. 4번 = 유일하게 두 번 오르는 차임(1.5 → 1.7 → 2.0 kHz), 34 dB 작게 나와 가장 많이 키움. 0.45 s, −22 / −16.1 dB(볼륨 .7).
- 남은 것: 승리 · 패배 결과 음악(`ResultMusic/Victory` · `Defeat`). → **R1020(12-05)에 들어감**(§20).

## 10. 마차뜰 말 마차 소리 (R686 소리 1, 2026-11-17, seoungtest)

승규 "사운드 알아서 채우지 말고 하나하나 할거야" — 마차뜰 소리는 목록에서 하나씩 골라 넣는다. 첫 번째 "1번 말 마차"에서 말발굽 · 조준 예고음 · 부딪힘을 골랐고, "너가 만들어 일레븐랩스 mcp 연결해서"라 AI가 ElevenLabs MCP(효과음 `eleven_text_to_sound_v2`, Prompt influence 0.3 기본값, 프롬프트마다 4개)로 만들었다. 바퀴 구르는 소리 · 채찍은 고르지 않아 코드로 만든 소리(`YardKit.RumbleSound` · `CrackSound`) 그대로다. **AI는 소리를 듣지 못해 파형(타격 위치 · 끝 감쇠) · 음높이(자기상관) 숫자로만 골랐다. 사용자 청취 전.**

| 파일 (`Resources/PawnRushCarriageYardSfx/`) | 원본 (`ArtSource/PawnRush/Sfx/raw/CarriageYard/`) | 나는 때 | 들리는 크기 |
|---|---|---|---|
| `HoofLight0` ~ `5` (0.14초) | `hoof_light_1` ~ `4`에서 따로 떨어진 타격 26개 중 끝이 깨끗한 6개 | 걷기 · 속보에서 발굽이 닿을 때 | 한 번 −26 dB (× 0.55 ~ 1) |
| `HoofHeavy0` ~ `5` (0.17초) | `hoof_heavy_1` · `3`의 30개 중 6개 | 반 질주부터 | 한 번 −24 dB (× 0.55 ~ 1) |
| `HorseSnort0` · `1` (1.0 · 1.2초) | `snort_1` · `snort_4`(음높이 없는 콧김) | 조준 시작(빨간 등, 돌진 0.6 ~ 1.2초 전) | 400 ms −21 dB |
| `HorseNeigh0` · `1` (1.6 · 1.4초) | `neigh_3` · `neigh_4`(울음, 기본음 500 ~ 700 Hz) | 조준 시작 | 400 ms −20 dB |
| `CarriageHit0` · `1` (0.35 · 0.5초) | `hit_3` · `hit_1` | 마차 · 말 껍질이 폰을 넉백 | 400 ms −19 dB (넘어지지 않은 밀림 × 0.6) |

프롬프트(영어 그대로, 길이는 효과음 도구가 1 ~ 3초로 정함):
- 발굽 가벼움: Single steel-shod horse hooves striking dry cobblestones one at a time, each strike clearly separated by about half a second of silence, a crisp hard clop with a little grit, close and dry, outdoors, no reverb, no voice, no music. 5 seconds.
- 발굽 무거움: Single heavy steel-shod horse hooves slamming down on cobblestones one at a time during a hard gallop, each strike separated by about half a second of silence, a deep thudding clop with scattered grit, punchy, close and dry, outdoors, no reverb, no voice, no music. 5 seconds.
- 콧김: A powerful carriage horse about to bolt: one sharp nervous snort through the nostrils and a hoof pawing the cobblestones once, about 0.7 seconds, close and dry, outdoors, no reverb, no voice, no music.
- 울음: A spirited royal carriage horse rearing to charge: a short loud high-pitched whinny ending in a snort, about 1.2 seconds, close, outdoors, no reverb, no voice, no music.
- 부딪힘: A heavy wooden royal carriage ramming a small wooden toy figure out of the way: one solid hollow wooden thud with a quick clatter, punchy and a little comical, about 0.5 seconds, close and dry, outdoors, no voice, no music.

- **굽기:** MP3를 Blender(`aud`)로 WAV로 푼 뒤 `"C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I ArtSource/PawnRush/Sfx/bake_carriage_yard.py`. 모노(두 채널이 닮으면 합침), 1 ms 페이드 인 · 코사인 페이드 아웃, 피크 −1 dBFS(누름 8 dB까지), `.meta`는 R675와 같은 설정(PCM · 미리 읽음 · 정규화 끔). 쓸 테이크 · 크기는 파일 맨 위 표. `RCY_SFX_ROOT`를 주면 다른 폴더에 시험으로 굽는다.
- **발굽 (코드):** `YardHorse.Pose`가 다리마다 걸음 위치가 0을 지나는 순간(발굽이 땅에 닿음, 다리당 0.12초에 한 번까지) `Footfall(다리, 질주 정도, 움직임)`을 부른다 — 그림의 다리와 같은 박자라 모든 PC가 같다. `RoamingCarriage.Sound.cs`가 말 머리 쪽 소리(3 ~ 30 m)에서 한 번씩 낸다: 질주 0.5 이상이면 무거운 소리, 크기는 질주에 따라 0.55 ~ 1, 뒷발 0.85. 같은 파일이 연달아 나오지 않음. 질주하면 말 두 마리가 1초에 약 24번이라 겹쳐서 한 번보다 크게 들린다.
- **조준 예고 (코드):** 조준이 시작되는 프레임에 콧김 · 울음 4개 중 하나(조준 시작 시각으로 골라 모든 PC 같음), 조준에 0.3초 넘게 늦게 들어온 PC는 건너뜀. 소리 자리는 말 머리(5 ~ 40 m).
- **부딪힘 (코드):** 마차 · 말 껍질의 넉백. R686 소리 9부터 다른 타격과 함께 `YardSoundscape.Hits.cs`가 내고 효과 이벤트로 참가자 PC에도 간다(§18). 처음(R686 소리 1)에는 `RoamingCarriage.Sound.cs`가 방장 · 오프라인에서만 냈다.
- 모든 소리는 `SectionSoundGate`를 거친다(구간 밖 무음, 효과음 설정).
- **Unity에서 들을 것:** 마차뜰(맵 시험 또는 구간 라운드)에서 ① 걷는 · 질주하는 발굽이 다리와 맞는지, 너무 시끄럽거나 따닥거리지 않는지(줄일 때 `bake_carriage_yard.py`의 `heard`), ② 빨간 등이 켜지고 돌진하기 전 콧김 · 울음이 들리는지 · 다섯 대가 같은 소리로 느껴지지 않는지, ③ 마차에 맞을 때 '쿵'이 어울리는지(나무 '톡' 같은 소리라 가벼우면 다시 만듦), ④ 바퀴 · 채찍 코드 소리와 같이 들을 때.

## 11. 마차뜰 거대 짐 소리 (R686 소리 2, 2026-11-17, seoungtest)

승규 "6번 거대 짐"에서 "쿵 교체 + 충격파"와 "사슬 내림 · 들어 올림"을 골랐다(크레인 옮김 · 멈춤 예고음은 고르지 않음). §10과 같이 AI가 ElevenLabs MCP로 만들고 숫자로만 골랐다. **사용자 청취 전.** 한 번은 10.4초: 옮김 2.4 → 멈춤 1.0 → 사슬로 내림 1.1 → 놓여 있음 4.5 → 들어 올림 1.4.

| 파일 | 원본 | 나는 때 | 들리는 크기 |
|---|---|---|---|
| `SlamThud0` · `1` (1.3 · 1.2초) | `slam_thud_1` · `4`(무게 중심 660 ~ 730 Hz) | 궤짝이 바닥에 닿는 순간(충격파 시작) | 400 ms −18 dB(위험 큰 타격) |
| `SlamShock0` · `1` (1.6 · 1.4초) | `slam_shock_4` · `2` | 같은 순간, 쿵 밑에 겹침 | 400 ms −24 dB |
| `ChainLower0` · `1` (1.1 · 0.9초) | `chain_lower_4` · `3` | 사슬로 내리기 시작(1.1초) | 400 ms −24 dB |
| `ChainHoist0` · `1` (1.4초) | `chain_hoist_1` · `2` | 들어 올리기 시작(1.4초) | 400 ms −24 dB |

프롬프트:
- 쿵: A huge iron-bound wooden royal chest the size of a cart set down hard on cobblestones: one massive deep wooden boom with a heavy iron clank and a crunch of stone, about 1 second, close, outdoors, no reverb, no voice, no music.
- 충격파: A shockwave rolling across a stone courtyard floor after a giant heavy impact: a deep low rumbling ground tremor with rattling small stones and dust, swelling quickly then fading, about 1.5 seconds, outdoors, no voice, no music.
- 사슬 내림: A heavy iron chain paying out from a wooden crane winch, lowering a huge load: a steady fast metallic chain rattle with a creaking wooden drum and ratchet clicks, about 1.2 seconds, close, outdoors, no reverb, no voice, no music.
- 사슬 감기: A heavy iron chain being wound up onto a wooden crane winch, slowly lifting a huge load: a straining slower metallic chain clatter with a groaning wooden drum and rhythmic ratchet clicks, about 1.5 seconds, close, outdoors, no reverb, no voice, no music.

- **코드:** `SlamChest.Sound.cs`. 닿는 순간은 전과 같은 자리(`LateUpdate`, 한 번에 한 번)에서 쿵 + 울림을 내고, 파일이 없으면 예전 코드 쿵(`ThudSound`). 사슬은 내림(`CargoSlam.Lowered`일 때만) · 들어 올림이 시작될 때 한 소스에서, 0.4초 넘게 늦게 본 PC는 건너뛰고 그 안이면 늦은 만큼 앞을 건너뛰고 튼다. 두 테이크는 번 번호로 번갈아(모든 PC 같음). 소리 자리는 궤짝(쿵 6 ~ 60 m, 사슬 4 ~ 40 m), `SectionSoundGate`를 거침. 거대 짐은 둘(G1 · G2)이고 2.6초 어긋나 번갈아 쿵.
- **Unity에서 들을 것:** ① 닿는 순간과 쿵이 맞는지, 충분히 무거운지 · 너무 큰지, ② 울림이 쿵을 흐리지 않는지, ③ 사슬 소리가 내리는 · 들어 올리는 움직임과 길이가 맞는지.

## 12. 마차뜰 짐더미 줄 소리 (R686 소리 3, 2026-11-17, seoungtest)

승규 "8번 짐더미 줄"에서 "내려놓는 쿵"과 "들기 · 옮기기"를 골랐다(틈 닫힘 예고음 · 밀려남 소리는 고르지 않음). §10과 같이 AI가 ElevenLabs MCP로 만들고 숫자로만 골랐다. **사용자 청취 전.** 짐더미 줄 2개 × 양쪽 절반 = 크레인 4대, 한 번 약 2.5초: 틈 열림 1.1 ~ 1.4 → 들기 0.35 → 옮기기 0.7 → 내려놓기 0.35.

| 파일 | 원본 | 나는 때 | 들리는 크기 |
|---|---|---|---|
| `StackSet0` · `1` (0.55 · 0.6초) | `stack_set_1` · `3` | 짐더미가 새 칸에 놓일 때(다음 번 시작, 먼지 효과와 같은 순간) | 400 ms −22 dB |
| `StackMove0` · `1` (0.9 · 1.4초) | `stack_move_3` · `2` | 틈 열림이 끝나 들기 시작할 때부터 | 400 ms −27 dB |

프롬프트:
- 쿵: A stack of two heavy wooden cargo crates set down by a crane onto cobblestones: one solid dull wooden thump with a short creak and rattle of the crates settling, about 0.6 seconds, close, outdoors, no reverb, no voice, no music.
- 들기 · 옮기기: A small overhead crane trolley lifting a stack of wooden crates on hemp ropes and rolling it sideways along a wooden beam: ropes pulling taut with a creak, a rumble of iron trolley wheels rolling on the rail, the crates swaying, about 1.2 seconds, close, outdoors, no reverb, no voice, no music.

- **코드:** `StackRow.Sound.cs`(`StackRow.LateUpdate` 끝에서 `RowSounds`). 절반마다 트롤리를 따라가는 소리 자리(바닥 위 1.2 m, 옮기기 3 ~ 30 m, 쿵 4 ~ 35 m). 들기는 0.3초 넘게 늦게 본 PC는 건너뜀. 처음 본 순간에는 쿵을 내지 않음. `SectionSoundGate`를 거침.
- **Unity에서 들을 것:** ① 놓이는 순간과 쿵이 맞는지, ② 4대가 계속 움직여 시끄럽거나 지겹지 않은지(줄일 때 `bake_carriage_yard.py`의 `heard`), ③ 옮기기 소리가 트롤리 움직임과 어울리는지.

## 13. 마차뜰 컨베이어 소리 (R686 소리 4, 2026-11-17, seoungtest)

승규 "7번 컨베이어"에서 "벨트 반복음"(ElevenLabs로 새로)과 "짐 덜컥"을 골랐다(창구 들고 남 · 밀려남 소리는 고르지 않음). AI가 ElevenLabs MCP로 만들고 숫자로만 골랐다. **사용자 청취 전.**

| 파일 | 원본 | 나는 때 | 들리는 크기 |
|---|---|---|---|
| `ConveyorBelt` 🔁 (6.6초) | `belt_1` ~ `4`를 이어 붙임 | 항상, 벨트에서 듣는 사람에게 가장 가까운 점에서(4 ~ 30 m) | RMS −30 dB |
| `ConveyorRide` 🔁 (5.0초) | `ride_1` · `3` · `2`를 이어 붙임 | 짐이 벨트 위에 있는 동안 짐마다(2.5 ~ 22 m) | RMS −31 dB |

프롬프트:
- 벨트: Seamless loop of an old wooden roller conveyor running steadily outdoors: many wooden rollers turning on iron axles with a soft continuous rumble, light rhythmic clacking of belt slats and gentle creaks, even and continuous, no motor whine, close, no reverb, no voice, no music. 10 seconds.
- 짐: Seamless loop of a heavy wooden crate riding along a wooden roller conveyor: a steady bumpy rattle and knock as the crate rolls over roller after roller, fast even rhythm, close and dry, outdoors, no voice, no music. 8 seconds.

- **반복음 만들기:** MCP의 효과음 도구는 길이 · 반복 설정을 받지 않아 테이크가 1 ~ 2초다. 그래서 `bake_carriage_yard.py`의 `LOOPS`가 테이크 몇 개를 앞뒤 0.05초 다듬어 0.25초 등전력 크로스페이드로 잇고, 끝을 처음에 같은 방법으로 겹쳐 닫는다(2초마다 같은 소리가 되풀이되지 않게). 이음새 샘플 튐 0.001 · 0.007.
- **코드:** `CargoConveyor.Sound.cs`(`CargoConveyor.Build` 끝에서 `BeltSounds`, 자기 `LateUpdate`). 짐 소리는 짐 오브젝트에 붙어 같이 움직이고, 짐이 벨트 위로 그려질 때 초당 6배 속도로 커지고 바닥 밑(보이지 않는 곳)으로 가면 줄어 멈춘다. 짐마다 반복음 시작 자리를 달리해 함께 웅웅거리지 않게. 모두 `SectionSoundGate`를 거침, 그림에서 읽으므로 모든 PC 같음.
- **Unity에서 들을 것:** ① 벨트 소리가 계속 들리는 게 거슬리지 않는지(크기), ② 짐 덜컥이 짐 속도(3.6 m/s)와 어울리는지 · 짐이 여럿일 때 시끄럽지 않은지, ③ 반복 이음새가 튀지 않는지.

## 14. 마차뜰 물레방아 · 물 소리 (R686 소리 5, 2026-11-17, seoungtest)

승규 "4·5번 물레방아·물"에서 "물레방아 도는 소리", "쏟아지는 물 · 폭포", "흐르는 물"을 골랐다(바퀴살 휙 · 맞음은 고르지 않음). AI가 ElevenLabs MCP로 만들고 숫자로만 골랐다. 테이크가 1 ~ 2초라 §13처럼 이어 붙여 반복음으로 만들었다. **사용자 청취 전.**

| 파일 | 원본 | 나는 곳 | 들리는 크기 |
|---|---|---|---|
| `WheelTurn` 🔁 (5.6초) | `wheel_1` · `3` · `2` · `4` | 거대 물레방아(7 ~ 45 m) · 세로 물레방아(5 ~ 35 m)의 축 | RMS −29 dB × 회전 속도 비율 |
| `WaterPour` 🔁 (4.6초) | `pour_1` · `3` · `4` · `2` | 물이 떨어지는 곳마다(거대 물레방아 버킷, 세로 물레방아 · 절벽, 수문 둘), 그 물 그림의 밑(5 ~ 40 m) | RMS −28 dB × 0.7 = 약 −31 dB (승규 "물 소리가 30퍼 줄여") |
| `WaterFlow` 🔁 (5.6초) | `flow_1` · `2` · `4` · `3` | 운하 · 연못 수면에서 듣는 사람에게 가장 가까운 점(3 ~ 22 m) | RMS −33 dB × 0.7 = 약 −36 dB |

프롬프트:
- 물레방아: Seamless loop of a giant old wooden waterwheel turning slowly: a deep groaning creak of a heavy wooden axle in its bearings, a low wooden rumble, water dripping off the paddles, even and continuous, close, outdoors, no voice, no music. 10 seconds.
- 쏟아지는 물: Seamless loop of water pouring steadily from a wooden waterwheel and a stone sluice into a canal a few metres below: a full continuous splashing waterfall roar with bubbling, even and continuous, close, outdoors, no voice, no music. 10 seconds.
- 흐르는 물: Seamless loop of calm water in a stone canal: gentle flowing water lapping softly against stone walls, small ripples and soft gurgles, even and continuous, close, outdoors, no voice, no music. 10 seconds.

- **코드:** `RoyalCarriageYard.Sound.cs`가 Awake 끝(효과 다음)에 "Yard sounds" 오브젝트와 `YardSoundscape.cs`를 만든다(끄면 이 소리만 꺼짐). 물레방아는 transform 회전을 재서 크기 · 음높이(0.85 ~ 1)를 정해 멈추면 조용해진다. 떨어지는 물 자리는 1초마다 그 `YardWaterfall` 렌더러 범위의 밑 0.5 m. 반복음마다 시작 자리를 달리함. 모두 `SectionSoundGate`를 거치고, 그림에서 읽으므로 모든 PC 같음.
- **크기 조절 (11-17):** 승규 "물 소리가 30퍼 줄여" → 쏟아지는 물 · 흐르는 물만 `YardSoundscape.WaterVolume` 0.7(코드, 파일은 그대로). 물레방아 도는 소리 · 빠질 때 첨벙(정원 소리)은 그대로.
- **Unity에서 들을 것:** ① 물레방아 소리가 바퀴 크기 · 속도와 어울리는지, ② 쏟아지는 물이 버킷 · 폭포 자리에서 들리는지 · 너무 크지 않은지(연못 쪽은 세 곳이 겹침), ③ 흐르는 물이 운하 · 연못 가에서만 은은하게 들리는지, ④ 반복 이음새(쏟아지는 물의 이음새 샘플 튐 0.034는 다른 것보다 큼).

## 15. 마차뜰 목재 크레인 · 다락 승강대 소리 (R686 소리 6, 2026-11-17, seoungtest)

승규 "9·10번 크레인·승강대"에서 "크레인 도는 소리"와 "승강대 오르내림"을 골랐다(종 · 래칫 교체, 목재 휙은 고르지 않음 — 코드로 만든 종 3번 · 래칫 딸깍은 그대로). AI가 ElevenLabs MCP로 만들고 숫자로만 골랐다. **사용자 청취 전.**

| 파일 | 원본 | 나는 때 | 들리는 크기 |
|---|---|---|---|
| `CraneSlew` 🔁 (4.6초) | `crane_4` · `1` · `3` · `2`를 이어 붙임 | 목재 크레인 기둥(5 ~ 35 m), 지브가 도는 동안 | RMS −29 dB × 도는 속도 비율(36°/초에 1) |
| `HoistMove0` · `1` (1.5초) | `hoist_move_1` · `3` | 승강대 짝이 바뀌기 시작할 때(오르내림 1.5초), 기둥 위 팔 높이(3 ~ 28 m) | 400 ms −25 dB |
| `HoistLand0` · `1` (0.5초) | `hoist_land_1` · `3` | 오르내림이 끝날 때 각 판자 자리: 바닥에 닿는 쪽 1, 다락에 닿는 쪽 0.5(3 ~ 25 m) | 400 ms −22 dB |

프롬프트:
- 크레인: Seamless loop of a big wooden jib crane slowly swinging round on its post with a timber load hanging from ropes: a deep groaning wooden creak of the turning post, straining hemp ropes and a low grinding of the iron pivot, even and continuous, close, outdoors, no voice, no music. 10 seconds.
- 승강대 오르내림: A wooden hoist platform being hauled up on hemp ropes through wooden pulleys: ropes running fast over squeaking pulley wheels with a creaking wooden frame, about 1.5 seconds, close, outdoors, no reverb, no voice, no music.
- 승강대 닿음: A heavy wooden pallet platform coming down on ropes and landing on a stone floor: one solid hollow wooden clunk with a short rattle of slack rope, about 0.5 seconds, close, outdoors, no reverb, no voice, no music.

- **코드:** `SlewCrane.Sound.cs`(`SlewCrane.LateUpdate` 끝 `SlewSound`, 방향 변화로 도는 속도를 재고 30° 넘게 튀면 컷으로 봄), `PalletHoist.Sound.cs`(`PalletHoist.LateUpdate` 끝 `HoistSounds`, 래칫과 같은 짝 바뀜 시각, 0.3초 넘게 늦게 본 PC는 건너뜀). 테이크는 짝 바뀜마다 번갈아. 모두 `SectionSoundGate`, 공유 시계라 모든 PC 같음.
- **Unity에서 들을 것:** ① 크레인이 돌 때만 삐걱이고 쉴 때 조용한지, ② 승강대 밧줄 소리가 오르내림과 길이가 맞는지 · 닿는 쿵이 판자가 멈추는 순간인지, ③ 종 · 래칫(코드 소리)과 같이 들을 때 어색하지 않은지.

## 16. 마차뜰 출발 성문 · 최종 성문 소리 (R686 소리 7, 2026-11-17, seoungtest)

승규 "2·12번 성문"에서 "출발 성문 열림"과 "최종 성문 밀림"을 골랐다(최종 성문 다 열림 쿵은 고르지 않음). AI가 ElevenLabs MCP로 만들고 숫자로만 골랐다. **사용자 청취 전.**

| 파일 | 원본 | 나는 때 | 들리는 크기 |
|---|---|---|---|
| `GateOpen0` · `1` (2.7 · 1.7초) | `gate_open_3` · `4` | 출발 성문이 열리기 시작할 때(2.5초 동안 열림), 문 가운데(6 ~ 45 m) | 400 ms −20 dB |
| `GatePush` 🔁 (5.6초) | `gate_push_1` · `4` · `2` · `3`을 이어 붙임 | 최종 성문이 밀려 열리는 동안, 문 가운데(5 ~ 40 m) | RMS −27 dB × 열리는 속도 비율(한 사람 속도에 거의 1) |

프롬프트:
- 출발 성문: A pair of huge iron-bound wooden castle gates unlocking and swinging open by themselves: one heavy iron bolt clunk, then a long deep creak of big iron hinges as the leaves swing slowly open, ending with a soft wooden thud, about 2.5 seconds, close, outdoors, no reverb, no voice, no music.
- 최종 성문: Seamless loop of a massive wooden castle gate being slowly pushed open by hand: a steady deep groaning creak of heavy iron hinges and the gate's foot scraping across stone, even and continuous, close, outdoors, no voice, no music. 10 seconds.

- **코드:** `TimedGate.Sound.cs`(`TimedGate.Update`에서 `GateSound`, 공유 시작 시각 `openAt`에 한 번, +x로 열리는 문짝만, 0.5초 넘게 늦게 본 PC는 건너뜀 · 그 안이면 늦은 만큼 앞을 건너뜀). `PushGate.Sound.cs`(자기 `LateUpdate`, 진행 값의 초당 변화를 0.3초쯤 부드럽게 해 크기 · 음높이 0.9 ~ 1.05, 참가자 PC는 방장이 보내는 진행 값으로 같음). 모두 `SectionSoundGate`.
- **Unity에서 들을 것:** ① 출발 문이 열릴 때 빗장 · 삐걱이 문 움직임과 맞는지(2.7초 테이크는 끝에 문 닫히는 쿵), ② 최종 문을 밀 때만 삐걱 · 끌림이 나고 손을 떼면 멈추는지, 여럿이 밀 때 커지는지.

## 17. 마차뜰 타격음 (R686 소리 8, 2026-11-17, seoungtest)

승규 "13번 타격음". 마차뜰 장애물이 폰을 쳐 낼 때(모든 `YardImpact`가 `YardKit.HitGiven`을 냄) 나는 소리. AI가 ElevenLabs MCP로 만들고 숫자로만 골랐다. **사용자 청취 전.**

| 파일 | 원본 | 나는 때 | 들리는 크기 |
|---|---|---|---|
| `HitBump0` ~ `2` (0.18 ~ 0.32초) | `hit_bump_1` · `2` · `3` | 컨베이어 짐 · 짐더미 · 승강대 판자 · 목재 크레인 짐에 맞음 | 400 ms −20 dB (밀림만 × 0.6) |
| `HitPaddle0` ~ `2` (0.14 ~ 0.69초) | `hit_paddle_1` · `3` · `4` | 거대 · 세로 물레방아 날개에 맞음 | 400 ms −20 dB (밀림만 × 0.6) |

프롬프트:
- 나무 쿵: A heavy wooden crate shoving a small wooden toy figure off its feet: one punchy hollow wooden bump with a quick clatter, slightly comical, about 0.4 seconds, close and dry, outdoors, no voice, no music.
- 날개 철썩: A big wet wooden waterwheel paddle swatting a small wooden toy figure aside: one strong hollow wooden whack with a splash of water drops, punchy and a little comical, about 0.5 seconds, close, outdoors, no voice, no music.

- **코드:** `YardSoundscape.Hits.cs`(마차뜰 "Yard sounds"의 `YardSoundscape`, 소리 4개를 돌려 써 가까운 타격끼리 끊지 않음). 맞은 폰의 엉덩이 자리(3 ~ 30 m), 음높이 ±6 %. 마차 · 말(`CarriageHit`, §10)도 여기서 낸다(R686 소리 9). 거대 짐(충격파의 쿵 · 울림)은 여기서 내지 않음. 마차뜰 밖(다른 맵의 같은 부품)은 무시. `SectionSoundGate`를 거침.
- **온라인 (R686 소리 9):** 넉백은 폰을 움직이는 PC(오프라인 · 방장)에서만 계산되므로 타격음은 효과 이벤트 `SkillFxKind.CourseHit`로 참가자 PC에 보낸다(§18). 처음에는 방장 · 오프라인에서만 들렸다.
- **Unity에서 들을 것:** ① 짐 · 짐더미 · 판자 · 목재에 맞을 때 쿵이 어울리는지, ② 물레방아 날개 철썩이 어울리는지, ③ 너무 자주 · 크게 나지 않는지.

## 18. 마차뜰 소리를 온라인 참가자 PC에서도 (R686 소리 9, 2026-11-17, seoungtest)

승규 "온라인 참가자 pc 에서도 다 들리게 해 main에 합칠거니까 / 지금은 합치지는 않을거야". 마차뜰 소리마다 참가자 PC에서 무엇으로 소리 낼 때를 아는지 따졌다. **두 PC로 들어 본 것 없음, main에 합치지 않음.**

| 소리 | 참가자 PC가 아는 것 | 결과 |
|---|---|---|
| 말발굽 · 콧김 · 울음, 바퀴 · 채찍(코드) | 마차 계획(공유 시계 + 시드, 패킷 없음)과 그려진 다리 | 전부터 들림 |
| 거대 짐 쿵 · 울림 · 사슬, 쿵(코드) | 공유 시계 | 전부터 들림 |
| 짐더미 줄, 목재 크레인 · 종(코드), 승강대 · 래칫(코드) | 공유 시계 | 전부터 들림 |
| 컨베이어, 물레방아, 쏟아지는 물 · 흐르는 물 | 그려진 짐 · 바퀴 · 물(공유 시계로 움직임) | 전부터 들림 |
| 출발 성문 | 라운드가 모든 PC에 주는 시작 시각(`StartAt`) | 전부터 들림 |
| 최종 성문 밀림 | 방장이 코스 상태로 보내는 진행 값(`PushGate`, R508) | 전부터 들림(진행 값이 패킷마다 계단처럼 와서 0.3초쯤 부드럽게 함) |
| 물에 빠짐(정원 첨벙) | 각 PC에서 움직이는 폰의 콜라이더가 물 판에 들어감(`GardenSplashPool`) | 전부터 들림 |
| **타격음(마차 · 말 쿵, 짐 · 짐더미 · 판자 · 목재 쿵, 물레방아 날개 철썩)** | 전에는 아무것도 몰랐다(넉백은 방장만 계산) | **이번에 고침: 효과 이벤트로 보냄** |

- **타격음을 보내는 길:** 방장(오프라인은 그 PC)에서 `YardImpact` 넉백 → `YardKit.HitGiven` → `YardSoundscape.Hits`가 종류(0 짐 쿵 · 1 물레방아 날개 · 2 마차)를 정해 `Gameplay.CourseHitSound.Hit` → 래그돌 쪽 `CourseHitRelay`가 맞은 폰의 효과 이벤트 `SkillFxKind.CourseHit`로 올림(`count` 종류, `size` 세기 1 / 0.6, `at` 엉덩이) → 방장의 효과 이벤트 흐름(`LabNetLink`, R652 움직임 소리와 같음)이 참가자에게 보냄 → 참가자는 그 폰을 그리는 시각에 다시 올림 → `CourseHitRelay`가 `CourseHitSound.Hear` → 그 PC의 `YardSoundscape`가 소리 냄. 방장은 올리는 순간 자기 화면에서 한 번, 참가자는 받은 때 한 번이라 두 번 나지 않는다.
- **어셈블리 경계:** `Gameplay`(`CourseHitSound`)는 래그돌 타입을 모르고 숫자 · 위치만 넘긴다. `PawnRush`(마차뜰)는 래그돌을 참조하지 않고, `RagdollLab`(`CourseHitRelay`)이 `Gameplay`의 다리를 채운다(`CourseSkills` · `CourseSoundPlace`와 같은 방식). 경계 검사(`run-tests-linux.sh`의 `check_boundaries`)를 Git Bash에서 돌려 PASS.
- **프로토콜:** 효과 이벤트에 새 종류 하나(`CourseHit`, 열거형 맨 끝)만 더해 패킷 구조 · 크기는 그대로다. 모르는 종류는 받는 쪽이 건너뛰므로(R652와 같음) `SteamSession.Protocol`은 올리지 않았다. 옛 빌드 방장 + 새 빌드 참가자면 타격음만 안 들린다.
- **main과:** 로컬 `main` · `origin/main`의 `SkillFxKind`도 `CourseLand`에서 끝나 `CourseHit`이 같은 번호를 받는다(fetch는 안 함 — 합치기 전에 다시 볼 것).
- **두 PC에서 들을 것:** 참가자 PC에서 ① 마차 · 말에 맞을 때 쿵, ② 컨베이어 짐 · 짐더미 · 승강대 판자 · 목재 짐에 맞을 때 쿵, ③ 물레방아 날개 철썩이 맞는 순간에 한 번씩 나는지(방장 화면과 같은 순간인지), 방장 PC에서도 한 번씩만 나는지. 그 밖의 마차뜰 소리도 참가자 PC에서 방장 PC와 같이 들리는지.

## 12. 왕실 천문대 장치 소리 자리 (R725 ro-vfx, 11-20)

**R742(11-21): 천문대 소리 22종이 들어감**(`RoyalObservatorySound.cs`, `Resources/RoyalObservatorySfx`, ElevenLabs · AI가 숫자로만 고름, 사용자 청취 전 — [듣기 페이지](https://claude.ai/artifact/KrnWCdo5Qi12kB7fgpKvhd), [OBSERVATORY_SFX -1절](PAWN_RUSH_OBSERVATORY_SFX.md)). 아래는 R725에 쓴 처음 계획: 유성우 · 태양 플레어 · 초점 광선 · 조리개와 화면 테두리 섬광(본인만)에 소리를 붙일 순간 · 코드 자리 · 파일 이름 · 프롬프트: [PAWN_RUSH_OBSERVATORY_SFX.md](PAWN_RUSH_OBSERVATORY_SFX.md).

## 13. 대연회장 소리 설계 (R843, 11-26)

왕실 세공실(2-8, R1123)은 안내 표지 순서로 만드는 중이다. 1번 흔들 체 · 뽑기 집게와 2번 빛 타기는 들어갔고(12-26, `RoyalJewelWorkshopSound.cs` · `.Claws.cs` · `.Light.cs`, 사용자가 들어 보기 전) 나머지는 목록만 있다: [세공실 소리가 필요한 곳](PAWN_RUSH_ROYAL_JEWEL_WORKSHOP_SFX.md).

설계만 있다(소리 파일 · 코드 없음): [대연회장 소리 설계](PAWN_RUSH_BANQUET_HALL_SFX.md) — 신호음 6 · 장치 소리 12 · 다듬기 5, 천문대(위 12절)와 같은 방식으로 만든다.

## 19. 소드 파이트 경기 음악 · 입장 음악 고르기 (R863, 11-27)

사용자(일요일 11-29까지 다섯 작업 중 2번) "소드 파이트 인게임 BGM" · "매칭 BGM 교체(기존 것을 둘 수도 있게)". 전에는 입장 화면 음악(O1, `SwordMusicCarry`)이 3·2·1과 함께 사라지고 경기 중에는 음악이 없었다. 이번 세션의 ElevenLabs 연결은 음성 · 효과음 전용이라 음악을 만들 수 없었다(음악은 전체 연결 `https://api.elevenlabs.io/v1/mcp`, 설정 → 커넥터 → 사용자 지정 커넥터 추가). 파일이 없으면 예전과 똑같이 무음이다.

**경기 음악 파일 들어감(같은 날):** 사용자가 직접 만든 테이크 "Chessboard Corsairs"(`ArtSource/SwordFight/Music/raw/SwordFightMatch_ChessboardCorsairs_2026-11-27.wav`, 80초 · 48 kHz 스테레오, 잰 박자 **132 BPM** · 한 마디 1.818초 · 마디 줄 0.185초부터, 끝까지 세기 그대로 · 페이드 없음, 처음 14초가 조금 작음 −26 dB). `ArtSource/SwordFight/Music/bake.py`(폰 러쉬 `bake.py`와 같은 방법)가 자른다: `MatchMusic.wav` = 0 ~ 32.89초(한 번), `MatchMusicLoop.wav` = **18 → 42마디, 24마디 = 8마디 프레이즈 셋, 43.64초**(반복). 마디 쌍 전부를 마디 소리 그림(32 띠 × 32 칸)의 닮음으로 재서 4분 경기에 맞게 긴 것 중 프레이즈 자리가 같은 것을 골랐다(앞 두 마디 0.964 · 뒤 두 마디 0.964; 20마디 22 → 42가 0.969 · 0.972로 조금 더 닮았지만 프레이즈 중간에서 시작). 끝은 북 타격에 맞춰 +4 ms 옮김(타격 일치 0.55), 끝 15 ms를 시작 앞 15 ms로 섞어 이음새 계단은 보통 샘플 간격의 0.29배. 가져오기는 경기 음악과 같게(압축해 메모리, Vorbis 0.8, 48 kHz). 크기 `SwordFightMusic.Gain` .4833(굽기의 `GAIN`, 반복 부분 RMS −18.6 dBFS → 기본 음악 크기에서 −28 dB). **귀로 들은 것 없음** — 이음새 자리는 숫자로만 골랐다.

| 자리 | 파일 | 없으면 | 코드 |
|---|---|---|---|
| 경기 음악 처음(한 번, 선택) — **지금은 없음**(아래 '고침 2') | `Assets/Resources/SwordFightMusic/MatchMusic.wav` | 반복 부분만 처음부터 | `Game/SwordFightMusic` |
| 경기 음악 반복(필수) — **있음**(8마디 14.5초) | `Assets/Resources/SwordFightMusic/MatchMusicLoop.wav` | 경기 음악 없음(로그 한 줄) | `Game/SwordFightMusic` |
| 새 입장 음악 처음 — **있음** | `Assets/Resources/SwordFightMusic/EntranceMusic.wav` | 기존 O1 | `LoadingScreenView.SwordPickSound.SwordBedClip` |
| 새 입장 음악 반복 — **있음** | `Assets/Resources/SwordFightMusic/EntranceMusicLoop.wav` | 기존 O1 | 위와 같음 |

**입장(매칭) 음악 교체(같은 날, 사용자 "이건 매칭 bgm 교체"):** 사용자 테이크 "Queens Before Steel"(`ArtSource/SwordFight/Music/raw/SwordFightEntrance_QueensBeforeSteel_2026-11-27.wav`, 60초 · 48 kHz, **132 BPM** · 마디 줄 1.327초부터; 앞 30초는 조용히 쌓이고(−26 ~ −29 dB) 30초부터 커짐(−21), 끝 2초는 마무리). `bake.py entrance`가 자른다: `EntranceMusic.wav` = 0 ~ 32.24초(한 번), `EntranceMusicLoop.wav` = **17 → 29마디, 12마디, 21.82초**(큰 부분 안에서 반복; 앞 · 뒤 두 마디 닮음 0.979 · 0.981, 타격 일치 0.81, 끝 +0.8 ms). 입장 화면(고르기 → 닫힘 → 맞부딪힘 → 카메라 비행)이 보통 30초 안팎이라 곡이 커지는 때가 맞부딪힘 · 비행 무렵이다. 크기: 큰 반복 부분이 **−25 dB**(`NewEntranceGain` .7819) — 기존 O1이 고르기 끝의 부풀기(×1.4)로 닿던 크기. 곡이 스스로 커지므로 **새 곡에는 부풀기를 끄고**(O1은 그대로), 닫힘 뒤 0.85 · 맞부딪힘 덕킹 · `SwordMusicCarry` 이어받기는 같다. 앞부분은 기본 음악 크기에서 약 −29 ~ −33 dB로 O1(−28)보다 조금 작게 시작한다. 가져오기는 O1과 같게(PCM, 불러올 때 풀기). 기존 곡으로 돌리려면 두 파일(+ .meta)을 지운다. 굽기는 경기 · 입장 하나의 스크립트(`bake.py match` / `bake.py entrance`)이며 경기 음악을 다시 구워도 같은 파일이 나온다. **귀로 들은 것 없음** — 이음새는 숫자로만 골랐다.

- **언제 나오나(사용자가 들어 본 뒤 고침 — "매칭 bgm이 끝나고 … 소리가 줄어들고 다시 나오게 하지 말고 그대로 쭉 긴장감 있는 사운드로 시작"):** 입장 음악이 놓이는 순간(카메라 비행이 끝나고 3·2·1이 시작될 때, `SwordMusicCarry.Release`)에 경기 음악이 같이 들어와 1.2초 동안 엇갈려 넘어간다(들어오는 쪽은 등전력 곡선이라 가운데가 비지 않음). 경기 곡은 이미 큰 반복 부분의 첫머리부터 시작한다(아래 '고침 2'). 크기는 입장 음악의 최고조와 같은 −25 dB(+3 dB, `Boost` 1.413)로 시작해 30초(`BoostEase`)에 걸쳐 원래의 −28 dB로 천천히 내려온다(줄어드는 것으로 들리지 않게). 새 입장 곡도 닫힘 뒤에 0.85로 내리지 않고, 맞부딪힘 덕킹은 0.6까지만 잠깐 내렸다가 **원래 크기로** 돌아온다(O1은 전처럼 .3 → .75). 그래서 입장 최고조 → 비행 → 3·2·1 → 경기가 끊김 · 꺼짐 없이 이어진다. 서든데스까지 계속.
- **고침 2 — 구간 전환 없는 반복(사용자 "인게임도중에 구간 전환 구간이 있어서 뭔가 이어지는 느낌이 아니였어"):** 이 곡은 8마디마다 편곡이 바뀐다(마디마다 앞 두 마디와 다른 정도: 16마디 0.32 · 24마디 0.24 · 40마디 0.18 · 32마디 0.15, 나머지는 대개 0.03 ~ 0.09). 처음 고른 24마디 반복(18 → 42)과 15마디 시작에는 이 전환이 넷 들어 있었다(경기 시계 0:13 · 0:28 · 0:42 · 이음새 0:46, 그 뒤 43.6초마다). 곡 전체에서 전환이 없는 유일한 곳인 **32 → 40마디(8마디, 14.55초)** 만 반복하고 처음 부분 파일은 없앴다(`MatchMusic.wav` 지움, `bake.py match`가 다시 만들지 않음). 반복 안의 가장 큰 바뀜 0.075, 이음새 0.084, 타격 일치 0.80, `Gain` .4829. 대신 같은 14.5초가 4분 동안 약 16번 돈다 — 너무 단조로우면 다음 후보는 24 → 40마디(16마디 29.1초, 32마디의 0.15 전환 하나 포함).
- **고침 3 — 마디에 맞춰 넘기기(사용자 "매칭에서 인게임으로 넘어갈 때 … 이질감 없게 자연스럽게"):** 1.2초 엇갈림은 박자가 다른 두 곡이 1초 넘게 섞여 들렸다. 두 곡이 모두 132 BPM이라, 새 입장 곡일 때는 입장 화면이 곡의 0초가 오디오 시계 어디인지 기억해(`swordBedZeroDsp`) 마디 줄(1.327초부터 1.818초마다)과 함께 `SwordMusicCarry`에 넘긴다. 3·2·1 시작에 `Release`가 0.15초 뒤 이후의 **다음 마디 첫 박**(`HandOverDsp`)을 고르고, 경기 음악은 그 순간(제 첫 타격 3 ms 앞)에 오디오 시계로 정확히 **제 크기로** 시작하며, 입장 음악은 그 뒤 0.09초에 사라지고 오디오 시계가 멈춘다(`SetScheduledEndTime`). 그래서 같은 박자 위에서 마디 줄에서 곡이 바뀐다. 넘어가는 순간의 크기: 입장 −24.8 dB · 경기 −25.4 dB(미리 섞어 본 파일로 잼). 3·2·1 시작보다 최대 한 마디(1.8초) 늦게 바뀔 수 있다. 기존 O1(박자 정보 없음)이나 입장 화면 없이 시작한 판은 전처럼 1.2초 엇갈림.
- **고침 4 — 두 마디에 걸쳐 박자 맞춰 엇갈리기(사용자 "아직도 갑자기 메인 bgm이 갑자기 튀어나오는 느낌"):** 마디 첫 박에서 한 번에 바꾸면 음색이 달라 튀어 들렸다. 지금은 같은 첫 박에서 경기 곡이 **0에서 시작해 두 마디(3.64초, `SwordMusicCarry.HandBars` · `HandOverSeconds`)에 걸쳐 올라오고**(사인), 입장 곡은 같은 두 마디에 걸쳐 빠진다(코사인, 등전력). 둘 다 오디오 시계로 재므로 박이 맞은 채 겹친다. 미리 섞어 본 파일에서 1초마다의 크기: 넘기기 전 −23.5 ~ −25.8 dB, 넘기는 동안 −22.7 ~ −27.1 dB, 넘긴 뒤 −22.8 ~ −26.7 dB(곡 자체의 오르내림 범위 안). **결과**가 정해지면 1.2초 페이드 아웃하고 승리 · 패배 음악(`ResultMusic`, §9)이 이어받는다. 라운드가 다시 시작되면(골라 시작 · 3·2·1) 멈췄다가 다음 경기 시작에 처음부터. 결과의 슬로 모션 중에도 실제 시간으로 움직인다.
- **고침 5 — 박을 정말로 맞추고 고음은 서서히(R1016, 12-06, 사용자 "매칭 브금이랑 인게임 bgm이 겹쳐질 때 아직도 약간 부자연스러워"):** 고침 3 · 4의 '첫 박'은 `bake.py`가 반복 파일을 자른 첫 '타격'(3 ms, `LoopHit` .003)이었는데, 그 타격은 경기 곡의 실제 마디 줄(0.185초 + 32마디)보다 30 ms 앞이었다. 그래서 겹치는 두 마디 동안 경기 곡 북 · 하이햇이 입장 곡보다 약 24 ms 늦게 '따닥' 두 번씩 들렸다. 두 Resources 반복 파일을 게임처럼 섞어 입장 곡의 12마디 줄 모두에서 타격 상관을 재면 **27 ms**에서 가장 잘 맞는다(0.29, 전 −0.07) → `LoopHit` .027. 두 곡은 132 BPM · 중심음 G로 화음은 맞지만 입장 곡은 어둡고(스펙트럼 중심 314 Hz) 경기 곡은 밝아(774 Hz) 고음이 튀어 들어왔다. 사용자가 [듣기 페이지](https://claude.ai/artifact/WTz5L3iDLNjVUwwXUrfCVZ)의 A(전) · B(박 맞춤) · C(박 맞춤 + 네 마디) · D(박 맞춤 + 고음 서서히) 중 **D**를 골랐다: 경기 음악 소스를 자식 오브젝트로 옮겨 `AudioLowPassFilter`(Q 1)를 달고, 넘기는 두 마디 동안 차단 주파수를 500 Hz → 22 kHz로 로그 곡선을 따라 연다(오디오 시계, 엇갈림과 같은 시각). 다 넘어가면 필터를 끈다. 박자 정보가 없는 넘기기(O1 · 입장 화면 없는 판)는 전처럼 필터 없이 1.2초. 측정 · 미리 섞기는 `ArtSource/SwordFight/Music/handover.py`(`measure` · `preview OUT`); 두 테이크 중 하나를 다시 구우면 `measure`로 `LoopHit`을 다시 잰다. **게임에서 들은 것 없음** — 듣기 페이지는 같은 값으로 미리 섞은 파일.
- **덮이는 순간(덕킹):** 칼이 맞을 때 72 % · 0.2초(`SwordFightPawn.Cut`), 스킬이 맞을 때 65 % · 0.3초(`SwordFightSkills.Fx`의 맞힘 종류 — 반격 · 밀침 · 퀸 찌르기/베기 · 룩 충격/붕괴 · 비숍 · 나이트 · 폰 걸음 맞힘), **점수**가 날 때 45 % · 0.7초(흰 + 검은 점수가 오를 때). 빠르게(0.06초) 내려가 머물고 0.9초에 걸쳐 돌아온다. 값은 `SwordFightMatch.Music.cs`의 `DuckHit` · `DuckSkill` · `DuckPoint`.
- **모든 PC에서 같게:** 칼 맞음 · 스킬 효과는 모든 PC에서 일어나고, 점수와 단계는 방장 상태에서 온다. 각 PC가 자기 화면의 상태로 소리만 낸다 — 프로토콜 변경 없음.
- **크기:** 설정의 음악 크기를 따른다. 경기 음악은 굽기가 출력한 값(`Gain` .4833)을 쓴다. 새 입장 음악도 굽기가 출력한 값(`NewEntranceGain` .7819)을 쓴다(처음 넣은 코드의 '불러올 때 재기'는 두 곡 다 구워서 넣게 되어 뺐다). 다른 곡으로 바꾸면 `bake.py`의 `TAKES`를 고쳐 다시 굽고 출력된 GAIN을 코드에 넣는다.
- **입장 음악은 고르기:** `EntranceMusic` + `EntranceMusicLoop` 두 파일이 **둘 다** 있으면 새 곡, 하나라도 없으면 기존 O1(`Loading/SwordPick/Sound/SwordMusic` · `SwordMusicLoop`, 파일은 건드리지 않음). 되돌리려면 두 파일만 지운다. 마지막 5초의 부풀기 · 닫힘 뒤 0.85 · 맞부딪힘 덕킹 · 경기 시작 때 이어받기(`SwordMusicCarry`)는 새 곡에도 그대로다. 실행마다 한 번 고른다(Play를 다시 누르면 다시 고름).
- **반복 이음새:** ElevenLabs 테이크 하나를 받으면 폰 러쉬처럼(`ArtSource/PawnRush/Music/bake.py`) 처음 부분과 마디에 맞춘 반복 부분으로 자르는 것이 가장 좋다(원본은 `ArtSource/SwordFight/Music/raw/`에 둔다). 급하면 테이크 전체를 `MatchMusicLoop.wav`로만 넣어도 돌지만 끝 → 처음 이음새가 들릴 수 있다.

ElevenLabs Music 프롬프트(경기 음악 셋 중 고르기 · 입장 하나). 사용자가 들어 보기 전에는 아무 파일도 넣지 않는다.

- **M1 왕실 결투 북** (Music, 90초): `Energetic medieval sword duel battle music for a comedic chess fighting game, 140 BPM, D minor, driving frame drums and taiko, galloping low strings ostinato, bold brass stabs, a fiddle and hurdy-gurdy hook, steel sword clangs used as percussion on the beat, tense but playful, steady intensity from start to end with no big ending and no fade out, made to loop seamlessly, about 90 seconds, instrumental only`
- **M2 체스판 투기장 록** (Music, 75초): `Fast medieval folk-rock arena battle theme, 150 BPM, E minor, punchy rock drums, a gritty lute-like guitar riff with a shawm or bagpipe lead, pizzicato strings, crashing cymbals, heroic and cheeky, wooden chess pieces dueling with swords on a giant floating board, constant energy throughout, no slow intro and no ending, loopable, about 75 seconds, instrumental only`
- **M3 오케스트라 칼싸움** (Music, 80초): `Playful swashbuckling orchestral skirmish music, 132 BPM, G minor, staccato strings, marching snare and timpani, horn calls answered by trumpets, harpsichord and xylophone runs for a wooden chess-piece feel, light and adventurous, even energy for a four-minute match, loop-friendly with no ending, about 80 seconds, instrumental only`
- **E1 새 입장(매칭) 음악** (Music, 60초): `Tense matchmaking loop for a sword-fighting chess game, 120 BPM, A minor, ticking hi-hats, a deep sub-bass pulse on every beat, muted blade swishes and metallic shings as accents, low drone strings slowly building anticipation before a duel, no melodic climax and no ending, seamless loop, about 60 seconds, instrumental only`

**궁극기 동안 빠짐(R1044, 12-09):** 사용자 "소드 파이트 궁극기 쓸 때 자연스럽게 꺼지게 해주고 자연스럽게 다시 나오게 해줘". 궁극기 쇼가 이 화면에 하나라도 돌면(`MusicDuck.Level` < 1 — `PawnRushSkillFx.UltScreen`이 둠) 경기 음악이 `UltOut` 0.9초에 걸쳐 저역 필터(22 kHz → 500 Hz, 넘김의 그 필터)로 닫히며 0까지, 쇼가 끝나면 `UltBack` 2.4초에 걸쳐 열리며 돌아옴. 크기 곡선은 진행도², 반복 음악은 밑에서 계속 돌아 박자 그대로 돌아옴. 귀로 들은 사람 없음.

## 20. 빠진 소리 12개 — 사용자가 만든 ElevenLabs 소리 (R1020, 2026-12-05)

사용자 "아직 적용되지 않은 SFX나 BGM을 ElevenLabs를 이용해 제작해줘 … 하나 씩만 만들어서 나에게 알려주고, 추가로 더 있으면 좋을 SFX나 BGM같은 소리들이 있다면 나에게 알려줘". 이 클라우드 세션은 ElevenLabs에 닿지 못해(api.elevenlabs.io 403 · 커넥터 없음) AI가 아래 프롬프트를 주고 **사용자가 직접 만들어 올린 테이크 하나씩**을 썼다(여러 테이크에서 고르지 않음). 처음 넷은 하나씩, 나머지 여덟은 사용자 "한 번에 하자. 다음 추가하면 좋을 소리를 한 번에 다 알려줘"로 한꺼번에. 매칭 성사는 사용자 "둔탁한 소리는 UI 소리라서 안어울려"로 나무 소리 없는 차임으로 다시 썼다. **AI는 소리를 들을 수 없어 길이 · 크기 숫자로만 다듬었다** — 확인은 [VALIDATION R1020](../Network/VALIDATION.md).

| 소리 | 파일 (`Assets/Resources/…`) | 언제 · 누구에게 | 부르는 곳 | 길이 · 크기 |
|---|---|---|---|---|
| 승리 결과 음악 | `ResultMusic/Victory.wav` | 결과 화면(§9) | `ResultMusic.Play` | 11.4초. 불러올 때 −28 dB로 맞춤(게인 .53) |
| 패배 결과 음악 | `ResultMusic/Defeat.wav` | 결과 화면(§9) | `ResultMusic.Play` | 8.8초. 테이크가 −30 dB라 게인 한계 1.5로는 모자라 파일을 +7.9 dB(−22 dB RMS) → 게인 .72 |
| 룩 성벽 | `PawnRushSkillSfx/RookWall.wav` | 룩 구르다 부딪힘 · 궁극기 '좋음' 이상 · 룩 지원(다른 소리 위에, 코드가 0.7 ~ 0.8배 높이로도) | `PawnRushSkillSfx`(전부터) | 타격 2 ms 앞부터 0.8초, 끝 0.25초 페이드, 들리는 크기 −21.9 dB |
| 세탁장 도약대 | `PawnRushMiniGameSfx/sfx_pad_launch.wav` | 도약대 물줄기(§7.6) | `MgKnightPads`(전부터, 없으면 정원 `PadSplash`) | 0.56초, −21 dB(볼륨 .8) |
| 출발 | `PawnRushMiniGameSfx/sfx_start_go.wav` | 판이 지어지고 로딩 화면이 걷히는 순간(결승 뒤 다시 시작해도), 모든 PC · 2D | `PawnRushRaceSounds`(`PawnRushRound`가 붙임) | 테이크 0.35초부터 0.65초(막대 소리를 덜고 나팔이 0.3초쯤), −19 dB |
| 체크포인트 | `PawnRushMiniGameSfx/sfx_checkpoint.wav` | 내 폰이 지금까지보다 앞의 체크포인트(내 팀 것 · 공용)에 처음 닿을 때, 내 화면만 · 2D, 경주 중에만 | `PawnRushRaceSounds` | 0.61초, −21 dB(볼륨 .7) |
| 왕관 발판 | `PawnRushMiniGameSfx/sfx_crown_step.wav` | 내 폰이 왕관 발판에 처음 올라설 때(승부 전, 한 판에 한 번), 내 화면만 · 2D | `CrownFinish.Sound.cs` `HearSelfOn` | 0.8초, −20 dB(볼륨 .8) |
| 승리 팀 정해짐 | `PawnRushMiniGameSfx/sfx_race_won.wav` | 이긴 팀이 정해지는 순간, 모든 PC · 2D | `CrownFinish.Sound.cs` `HearWinner`(`Decide`) | 2.0초, 끝 0.4초 페이드, −18 dB |
| 벽타기 반복음 | `PawnRushMiniGameSfx/sfx_climb_loop.wav` | 폰이 벽에 붙어 있는 동안, 모든 PC · 폰 자리에서(거리 6 ~ 26 m로 줄고 좌우 ±.4) | `PawnRushClimbSfx`(`PawnRushCourseSkills`가 붙임) | 3초 통째(ElevenLabs Loop), −30 dB(볼륨 .5) × 골반 속도(0.12 → 0.7 m/s) |
| 매칭 성사 | `UiSound/MenuMatchFound.wav` | 로비 · 연습장에서 경기 장면을 불러오기 시작할 때 | `NetworkRuntime.FollowMatch` | 0.73초, 앞 100 ms −15 dB |
| 메시지 (R1184에 다른 소리로 바꿈, [UI §3-2](../Architecture/UI.md)) | `UiSound/MenuMessage.wav` | 경기 · 연습장 채팅이 닫혀 있을 때 남의 줄(0.6초에 한 번), 로비 1:1 대화 알림 | `ChatBox.HearNew` · `LobbyFriendChat.OnHeard` | 0.42초, −20 dB |
| 파티 초대 (R1184에 다른 소리로 바꿈, 같은 표) | `UiSound/MenuInvite.wav` | 초대 카드에 새 초대가 뜰 때 | `NetworkHudView.SetInvite` | 0.71초, −16 dB(L/R이 서로 상쇄돼 큰 L 채널만) |

- **크기:** 폰 러쉬 소리는 R654 '들리는 크기'(§0), 메뉴 소리는 버튼 소리 크기(설정 → 버튼 소리)를 따른다. 결과 음악은 음악 크기.
- **굽기:** 원본은 `ArtSource/ResultMusic/raw/` · `ArtSource/PawnRush/Sfx/raw/RookWall_2026-12-05.wav` · `ArtSource/PawnRush/Sfx/raw/MiniGame/<이름>.wav` · `ArtSource/Lobby/UiSound/raw_R1014/`. 스크립트는 `ArtSource/ResultMusic/bake.py`, `ArtSource/PawnRush/Sfx/bake_rook_wall.py`, `ArtSource/PawnRush/Sfx/bake_minigame.py <이름…>`(이름을 주면 그것만 — 다른 미니게임 소리를 다시 굽지 않게), `ArtSource/Lobby/UiSound/bake_notify.py`. 하나만 바꾸려면 raw 파일을 같은 이름으로 바꾸고 그 스크립트를 다시 돌린다.
- **온라인:** 출발 · 체크포인트 · 왕관 · 승리는 보내지 않고 각 PC가 제 화면의 상태로 낸다. 벽타기만 몸을 계산하는 PC가 시작 · 끝을 효과 순간 `SkillFxKind.CourseClimb`(맨 끝)로 알린다 — 프로토콜 그대로([DECISIONS R1020](../Project/DECISIONS.md)). 모든 PC에 같은 2D 소리는 구간 소리 문(`SectionSoundGate`)에 막히지 않게 듣는 사람 자리(`SectionSoundGate.EarOr`)에서 낸다.
- **되돌리기:** `sfx_pad_launch`는 11-22에 사용자가 "물방울 소리가 더 나아"라 해 뺐던 자리다 — 이 파일과 .meta를 지우면 정원 `PadSplash`로 돌아간다. 다른 새 소리는 파일을 지우면 그 소리만 없어진다.
- **남은 것:** 룩 성벽길 · 왕실 시계탑 장치 소리는 두 구간이 회색 상자를 벗어난 뒤에 만든다(크레딧 아끼기). → 룩 성벽길은 23절.

프롬프트(모두 ElevenLabs. 결과 음악 둘은 **Music**, 나머지는 **Sound Effects**):

- **Victory** (Music, 12초): §9의 프롬프트 그대로.
- **Defeat** (Music, 10초): §9의 프롬프트 그대로.
- **RookWall** (1초): `A heavy stone castle wall slamming into place: one deep punchy stone thud with a short crumble of small rocks and dust, solid and weighty but playful, about 0.8 seconds, close and dry, no reverb tail, no voice, no music`
- **sfx_pad_launch** (1초): `A springy wooden launch pad in a palace laundry shooting a small wooden toy figure up into the air on a jet of soapy water: a quick taut spring boing, a short gushing water spurt with fizzy soap bubbles, and a light upward whoosh, playful and bouncy, about 0.6 seconds, close and dry, no reverb tail, no voice, no music`
- **sfx_checkpoint** (1초): `A short bright checkpoint chime for a playful wooden chess game: a quick rising two-note glockenspiel ding with a soft wooden tock underneath and a tiny sparkle, cheerful and encouraging, about 0.6 seconds, clean attack, dry, no reverb tail, no voice, no music`
- **sfx_start_go** (1.5초): `A heavy wooden starting gate bar sliding down into a stone floor at the start of a race: a quick low wood-and-stone thunk, followed by one short bright brass horn blast meaning go, playful and energetic, about 1.2 seconds, close, dry, no voice`
- **sfx_crown_step** (1초): `A small wooden chess piece stepping onto a golden crown platform at the finish line: a bright magical shimmer swell with one warm bell ding and a soft wooden tap, triumphant but short, about 0.8 seconds, clean, no voice, no music`
- **sfx_race_won** (2.5초): `A royal palace bell ringing twice, then a short cheerful brass fanfare flourish announcing the winner of a race, celebratory and a little silly, about 2 seconds, light hall reverb, no voice`
- **sfx_climb_loop** (3초, Loop 켬): `Seamless loop of a small wooden toy figure scrambling quickly up a rough stone castle wall: rapid light wooden hand taps and short scrapes on stone, about six taps per second, even and continuous, close and dry, no voice, no music`
- **MenuMatchFound** (1초, 다시 쓴 것): `A bright clean match-found UI notification: a quick rising three-note glassy chime arpeggio with a soft shimmering sparkle on top, light and airy, crisp attack, uplifting and exciting, about 0.8 seconds, short natural ring-out, no thud, no wood, no low end, no voice, no music`
- **MenuMessage** (0.5초): `A soft short message notification ping: one gentle wooden marimba tap with a tiny glassy chime on top, friendly and unobtrusive, not alarming, about 0.3 seconds, dry, no voice, no music`
- **MenuInvite** (1초): `A friendly invitation notification: a quick two-note brass and bell flourish like a tiny royal herald, warm and inviting, about 0.7 seconds, clean, dry, no voice`

## 21. 도전과제 달성 소리 (R1142, 2026-12-23)

> **R1184(12-25): 다른 메뉴 소리를 바꿀 때도 이 소리는 그대로 둔다**(사용자 "도전과제 달성은 그대로 두고", [UI §3-2](../Architecture/UI.md)).

사용자 "일레븐 랩스에서 소리 시안 받을게". 로비의 훈장 배너가 올라올 때와 다음 훈장으로 뒤집힐 때 한 번씩 난다(버튼 소리 크기). 파일은 `UiSound/MenuGoal.wav`(1.6초, −15 dB).

사용자 "일레븐 랩스 mcp연결해서 시안 5개 뽑아"(12-23) → 다섯 방향을 하나씩 만들었다. ElevenLabs 흐름 `rRuSWHeGMUKKJvs7AHiX`("Achievement chime drafts"), Sound Effects v3, 2초, prompt influence 0.45, 합계 약 17크레딧. **사용자가 1번을 골랐다**("… 이 프롬포트 소리로"). 두 채널이 서로 달라(상관 −.06) 섞지 않고 큰 왼쪽만 썼다. AI는 소리를 들을 수 없어 크기 숫자로만 다듬었다.

| # | 시안 | 프롬프트 |
|---|---|---|
| **1 (씀)** | 오르는 종 | `Achievement unlocked chime, four bright bells rising quickly and landing on one warm golden bell, soft shimmering ring-out, elegant, clean, no voice` |
| 2 | 왕실 나팔 | `Tiny royal brass fanfare for an achievement, two quick short trumpet notes then one warm held brass chord, noble and cheerful, light hall reverb, no drums, no voice` |
| 3 | 기물과 반짝임 | `Wooden chess piece set down firmly on a wooden board, followed at once by a rising sparkle of small glassy bells, warm and satisfying, close-mic, no voice` |
| 4 | 금메달 | `Heavy gold medal coin flipped and landing, bright metallic ping blooming into a warm harmonic shimmer, rewarding game award sound, clean, no voice` |
| 5 | 하프 | `Harp glissando sweeping quickly upward into one soft celesta chord, gentle magical reward chime, smooth onset, airy ring-out, no voice` |

**바꾸는 법:** 다른 테이크를 WAV로 바꿔 `ArtSource/Lobby/UiSound/raw_R1142/MenuGoal.wav`에 덮어쓰고 `python ArtSource/Lobby/UiSound/bake_notify.py`. 앞뒤 빈 곳을 자르고 크기를 다른 메뉴 소리에 맞춘다(−15 dB).

## 22. 왕실 예배당의 새 코스들 — 코드로 만든 임시 소리 (R1186 v5 · v6 12-24, v8 · v9 12-25)

봉헌초 핀볼 · 오르간 건반의 규칙이 소리를 말하는데("소리 나는 건반은 내려온다") 소리가 없으면 다시 움직이는 상자로만 보여, 파일 없이 코드가 만드는 합성음을 넣었다(`RoyalChapelSound.cs`). **아무도 들어 보지 않았다** — 크기는 §0의 기준으로 셈한 것이다. 녹음(또는 ElevenLabs) 소리가 생기면 바꾼다.

| 소리 | 언제 | 크기 |
|---|---|---|
| 오르간 파이프(반복, 단마다 한 목소리) | 건반이 내려와 있는 동안, 그 건반의 음. 다장조 도 ~ 높은 도, 한 단 위는 한 옥타브 위 | RMS −25 / −26.5 / −28 dB |
| 나팔 | 2막의 나팔이 위의 폰을 날리는 순간(여섯이 팡파르의 여섯 음) | −23 dB |
| 유리 울림 | 누가 초에 닿아 튕기는 순간 | −22 dB |
| 물동이의 돌 소리 (v8) | 다 찬 물동이가 기울기 시작할 때 한 번. 서쪽 것은 조금 낮다 | −24 dB |
| 쏟아지는 물 (v8, 반복, 층계마다 한 목소리) | 물결이 층계를 내려오는 동안 그 앞머리를 따라감 — 조개 속에 숨은 사람은 물결이 잘 안 보인다 | −24 dB |
| 문의 물레방아 (v8) | 세 문 가운데 하나가 도는 1.6초 동안: 물소리와 톱니 소리. 문마다 높이가 조금 다르다 | −23 dB |
| 물벽의 물소리 (v9, 반복, 물벽마다 한 목소리) | 늘. 가까이 가면 들린다 | −31 dB |
| 소용돌이의 낮은 종 (v9) | 세 고리가 거꾸로 돌기 1.6초 전에 한 번(물 무늬가 떨리기 시작할 때) | −24 dB |
| 향로의 작은 종 (v8) | 이웃한 두 향로가 나란해지는 순간. 한 짝 건너 4도 높다(하나, 둘, 하나, 둘) | −26 dB |

v8에서 없앤 것: 끓는 촛농 · 흐르는 촛농(촛농 물결과 함께), 향로 요람의 사슬 소리와 '딱!'.

모두 `SectionSoundGate`를 지나 효과음 음량을 따르고, 시계와 판의 씨앗에서 나와 온라인으로 보내는 것이 없다. 끄려면 `RoyalChapelBuilder.Build`에서 `RoyalChapelSound`를 붙이는 줄을 뺀다. 예배당의 다른 구간(빛다리 · 제단)과 세례반의 접시 · 천사 분수에는 아직 소리가 없다.

## 23. 룩 성벽길 장치 소리 (R1153, 2026-12-25)

장치 여섯의 예고와 움직임, 발밑과 잡는 면, 바탕 소리를 합쳐 36가지가 나는 코드(`RookRampartSound.cs`)가 main에 있다(12-26에 합침, 승규 님 확인 전. 12-25에 게임이 내는 소리를 영상으로 담아 때와 크기를 쟀고, 사람이 들은 답은 아직 없음). 제 파일이 없는 동안은 다른 맵의 소리를 빌려 쓴다. dy의 말대로 최종은 팀원이 유료 도구로 만들고, 그 전까지는 무료 로컬 AI로 뽑은 임시 소리를 넣는다. **이름이 같은 파일을 `Assets/Resources/RookRampartSfx/`에 넣기만 하면 바뀐다**: 크기와 부딪히는 순간은 게임이 파일을 불러올 때 재서 맞춘다. 이름 · 때 · 크기 · 주문 글: [룩 성벽길 소리](PAWN_RUSH_ROOK_RAMPART_SFX.md).

## 24. 3 · 2 · 1과 "출발!" · "시작!" (R1234, 2026-12-30)

사용자(12-30) "폰 러쉬 소드 파이트  3 2 1 출발! 시작! 사운드 없음". 화면에 숫자를 띄우는 `Game/MatchCount.cs`가 두 모드 모두에서 낸다(2D, 효과음 크기, 네트워크로 보내지 않음).

| 때 | 파일 (`Assets/Resources/…`) | 크기 |
|---|---|---|
| 3 · 2 · 1 | `Loading/CourseReveal/Sound/RevealCount.wav`(쇠 소리, R594에서 사용자가 고른 D 세트) | `TickGain` .9 |
| "출발!" · "시작!" | `Loading/CourseReveal/Sound/RevealCountLast.wav`(깊은 쿵, 같은 세트) + `PawnRushMiniGameSfx/sfx_start_go.wav`(나팔, 20절) | `BoomGain` .8 · `HornGain` 1 |

- 숫자나 말이 뜬 지 0.25초가 넘어 처음 보이면(긴 멈춤, 막 닫은 설정 창) 그 소리는 내지 않는다.
- 숫자를 띄우지 않는 시작에서는 전처럼 `PawnRushRaceSounds`가 나팔만 낸다(`MatchCount.Counting`으로 겹침을 막음).
