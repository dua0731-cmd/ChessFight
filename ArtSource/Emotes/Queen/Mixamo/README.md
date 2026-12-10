# 퀸 감정표현 — 믹사모 원본 조각 (R942)

대본: [퀸 동작 대본](../../../../Docs/Project/EMOTE_SCRIPTS_QUEEN.md) §3. 2026-11-29 mixamo.com에서 받음(사용자 계정 로그인, 앱 안 브라우저, 사용자 허락 "fbx 파일은 알아서 너가 받아주고").
이 파일들은 **원본 조각**이다. 퀸은 치마부터 왕관까지 통짜라, 조각에서 쓰는 것은 **팔(허리에 달린 짧은 토막 + 공 손)의 연기**와 골반 높이 · 몸 기울기의 박자뿐이다. 미끄러짐 · 회전 · 인사의 몸은 스크립트에서 직접 잡는다.
읽는 법: `../queen_common.py`의 `Clip` — `rc.Clip("Bow_QuickFormal").hands(f)` / `.bounce(f)` / `.lean(f)`. `Clip`은 이 폴더 → `../../Knight/Mixamo` → `../../Pawn/Mixamo` 순서로 찾는다.

받은 설정(공통): FBX Binary · Without Skin · 30fps · Keyframe Reduction none · 캐릭터는 계정의 기본 캐릭터.

| 파일 | 믹사모 이름 (설명) | 길이 | 대본에서 |
|---|---|---|---|
| `Bow_QuickFormal.fbx` | Quick Formal Bow | 83프레임 · 2.7초 | 기본 3 인사 · 춤 4 깊은 인사 (팔이 벌어지는 박자. 허리 숙임은 퀸이 못 하므로 몸 낮춤 + 작은 기울기로) |
| `RaiseHand_Cast1H.fbx` | Standing 1H Cast Spell 01 (One Handed Casting Spell Upwards) | 69프레임 · 2.3초 | 손가락 딱(한 손 들기: 도발 1 · 춤 시작 · 당황 2) · 분노 2 한 손을 위로 뻗어 홀 받기 |
| `Surprised_LookRight.fbx` | Reacting (Being Surprised And Looking Right) | 111프레임 · 3.7초 | 당황 1 화들짝 두 손 번쩍 · 당황 2 좌우 눈치 · 분노 5 깨지는 소리에 움찔 |
| `LookDown_Away.fbx` | Looking Down (Looking Down And Away) | 144프레임 · 4.8초 | 도발 2 위에서 아래로 훑어봄(몸 기울기 곡선) |
| `PointForward_LookDown.fbx` | Pointing Forward (Looking Down Then Pointing Forward) | 141프레임 · 4.7초 | 도발 3 부채로 융단 끝을 가리킴 · 춤 4 한 손을 관객 쪽으로 |
| `Stumble_EdgeSlip.fbx` | Edge Slip (Slipping Off An Edge Then Regaining Balance) | 74프레임 · 2.4초 | 도발 4 융단 끝에 걸려 휘청 → 수습(팔 휘젓기 · 기울기) |
| `SlamDown_Cast2HGround.fbx` | Standing 2H Magic Area Attack 01 (Two Handed Casting Spell Towards Ground) | 89프레임 · 2.9초 | 분노 3 홀을 치켜들었다 바닥에 내리찍기 |
| `Throw_Object.fbx` | Throw (Throwing An Object From A Standard Pose) | 66프레임 · 2.2초 | 분노 5 홀을 뒤로 휙 던짐 · 당황 5 부채로 분첩을 툭 쳐서 날림 |
| `ClapPullUp_Cast2H.fbx` | Standing 2H Magic Attack 05 (Two Handed Casting Spell Pull Up And Clap Hands) | 107프레임 · 3.5초 | 분노 1 부채를 두 손으로 쥐고 뚝 부러뜨림(두 손이 모였다 벌어짐) · 기본 1 두 손 모으기 |

믹사모에 **없는 것**(검색 결과 없음 → 스크립트에서 직접): 왈츠 · 볼룸 댄스 · 커트시(여자 인사) · 부채 펴기/접기 · 손가락 딱 · 물건 부러뜨리기.

다시 쓰는 다른 기물의 조각: `../../Pawn/Mixamo/` — `Salute`(꼿꼿이 선 자세) · `LookAround_Nervously`(눈치) · `StartleJump_JumpingJacks`(화들짝) · `HopSpin_InPlace`(회전의 팔). `../../Knight/Mixamo/` — `ReachingOut`(손 내밀기) · `ShakeItOff`(수습 · 몸 털기) · `Dizzy_Idle`(휘청).

## 퀸 모델에 입힐 때

팔은 허리(높이 0.80)에서 옆으로 나온 0.15 m 토막 + 공 손이다. `Clip.hands()`는 사람 팔의 방향과 뻗은 정도만 옮기므로, 사람 손이 가슴 · 얼굴 앞에 오는 자세는 퀸의 몸속에 묻힌다 — 정지 그림으로 확인하고 `rc.clear_body()`로 밀어내거나 직접 잡는다. 손은 목 깃(약 1.0)보다 높이 못 간다.

## 약관

믹사모 동작은 판매용 게임 안에 넣어 쓸 수 있다(EMOTE_SCRIPTS §5.3). **동작 파일 자체를 따로 나눠 주거나 파는 것은 금지.**
저장소를 공개로 돌리기 전에 이 폴더(원본 FBX)를 어떻게 둘지 정한다.

## 지운 조각 (R955, 2026-11-29)

받았지만 어느 미리 보기도 읽지 않는 것은 휴지통으로 보냈다: `Beckoning_Seated`, `BlowKiss`, `Twirl_SalsaDouble`, `Waving`. 필요하면 mixamo.com에서 같은 설정으로 다시 받는다.
