# 나이트 감정표현 — 믹사모 원본 조각 (R940)

대본: [나이트 동작 대본](../../../../Docs/Project/EMOTE_SCRIPTS_KNIGHT.md) §3, 후보 표 §5.1. 2026-11-29 mixamo.com에서 받음(사용자 계정 로그인, 앱 안 브라우저, 사용자 허락 "예비까지 21개 받아").
이 파일들은 **원본 조각**이다. 나이트는 몸이 머리 뼈 하나에 묶인 통짜라, 조각에서 쓰는 것은 **팔(짧은 토막 + 공 손)의 연기와 골반의 박자**뿐이다.
읽는 법: `../knight_common.py`의 `Clip` — `rc.Clip("Treadmill_Running").hands(f)` / `.bounce(f)` / `.lean(f)`.

받은 설정(공통): FBX Binary · Without Skin · 30fps · Keyframe Reduction none · 캐릭터 X Bot. 걷기 · 달리기 계열은 In Place.

| 파일 | 믹사모 이름 (설명) | 대본에서 | 추천 / 예비 |
|---|---|---|---|
| `Treadmill_Running.fbx` | Treadmill Running (Running On A Treadmill From Slow To Fast) | 도발 2 막대 말 타고 달리는 시늉 · 분노 3 제자리 질주 | 추천 |
| `SpearStab_Bayonet.fbx` | Bayonet Stab (Advancing And Stabbing With Rifle Bayonet Or Spear) | 도발 3 창 찌르기 | 추천 |
| `HitFromBack_Small.fbx` | Standing React Small From Back | 도발 4 뒤통수를 맞음 | 추천 |
| `Dizzy_Idle.fbx` | Dizzy Idle (Rocking Back And Forth As If Dizzy) | 도발 4 투구에 눈이 가려 휘청 | 추천 |
| `ShakeItOff.fbx` | Shaking It Off (In Relief) | 도발 4 · 당황 5 몸 털기 | 추천 |
| `Shuffling_Dance.fbx` | Shuffling (Doing The Shuffling Dance) | 기쁨 잔걸음 탭 (믹사모에 탭댄스 없음) | 추천 |
| `Flailing_Floating.fbx` | Floating (Floating In Air Flailing Arms) | 기쁨 · 분노 앞발 들기 팔 휘젓기 | 추천 |
| `WalkBackwards_InPlace.fbx` | Walking Backwards (Male Walk Backwards), In Place | 당황 2 뒷걸음질 | 추천 |
| `DiveRoll_Standing.fbx` | Dive Roll (Dive Roll From Standing) | 당황 3 짚더미에 머리부터 (앞부분) | 추천 |
| `KickingOut_Sitting.fbx` | Kicking Out (Kicking While Sitting On Ground) | 당황 3 거꾸로 꽂혀 발 버둥 | 추천 |
| `ReachingOut.fbx` | Reaching Out (Reaching Out Gesture) | 당황 4 당근을 따라 나옴 | 추천 |
| `Roar.fbx` | Roar (Belting Out A Load Roar) | 분노 2 앞발 들고 히힝 | 추천 |
| `Headbutt_Step.fbx` | Headbutt (Illegal Headbutt With Step) | 분노 4 담을 들이받음 | 추천 |
| `HeadHit_Light.fbx` | Head Hit (Receiving A Light Hit To The Head From A Straight Punch) | 분노 5 편자가 머리에 깡 | 추천 |

다시 쓰는 폰 조각(`../../Pawn/Mixamo/`): `HighKneesWalk_InPlace` · `HopJump_InPlace` · `Stomping` · `StartleJump_JumpingJacks` · `LookAround_Nervously`. `rc.Clip`이 두 폴더를 다 찾는다.

## 약관

믹사모 동작은 판매용 게임 안에 넣어 쓸 수 있다(EMOTE_SCRIPTS §5.3). **동작 파일 자체를 따로 나눠 주거나 파는 것은 금지.**
저장소를 공개로 돌리기 전에 이 폴더(원본 FBX)를 어떻게 둘지 정한다.

## 지운 조각 (R955, 2026-11-29)

받았지만 어느 미리 보기도 읽지 않는 것은 휴지통으로 보냈다: `Charge_PointOnward`, `Charleston_Swing`, `DiveForward_Bow`, `GoofyRun_InPlace`, `RunningMan_Dance`, `SneakForward_InPlace`, `Yell_LeanBack`. 필요하면 mixamo.com에서 같은 설정으로 다시 받는다.
