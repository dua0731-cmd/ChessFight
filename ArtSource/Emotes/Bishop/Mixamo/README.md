# 비숍 감정표현 — 믹사모 원본 조각 (R952)

대본: [비숍 동작 대본](../../../../Docs/Project/EMOTE_SCRIPTS_BISHOP.md) §3. 2026-11-29 mixamo.com에서 받음(사용자 계정 로그인, 앱 안 브라우저, 사용자 지시 "비숍도 똑같이 진행").
이 파일들은 **원본 조각**이다. 비숍은 옷부터 꼭대기 구슬까지 통짜라, 조각에서 쓰는 것은 **긴 팔 + 공 손의 연기**와 골반 높이 · 몸 기울기의 박자뿐이다. 미끄러짐 · 기울기 · 눌림은 스크립트에서 직접 잡는다.
읽는 법: `../bishop_common.py`의 `Clip` — `bc.Clip("Plotting_RubHands").hands(f)` / `.bounce(f)` / `.lean(f)`. `Clip`은 이 폴더 → `../../Queen/Mixamo` → `../../Knight/Mixamo` → `../../Pawn/Mixamo` 순서로 찾는다.

받은 설정(공통): FBX Binary · Without Skin · 30fps · Keyframe Reduction none · 캐릭터는 계정의 기본 캐릭터. 뼈대 65개, 몸 없음.

| 파일 | 믹사모 이름 (설명) | 길이 | 대본에서 |
|---|---|---|---|
| `Plotting_RubHands.fbx` | Plotting (Evil Plotting) | 100프레임 · 3.3초 | 기본 4 손 비비기 · 도발 3 손 비비기 |
| `Sigh_Relieved.fbx` | Relieved Sigh (Sighing In Relief) | 91프레임 · 3.0초 | 당황 5 "휴" · 분노 5 긴 한숨 |
| `Electrocuted.fbx` | Being Electrocuted (Into Unconsciousness) | 243프레임 · 8.1초 | 분노 4 벼락 · 5 찌릿찌릿 떨기 (앞부분만) |
| `CastUp_2H.fbx` | Standing 2H Cast Spell 01 (Two Handed Casting Spell Upward Pull) | 66프레임 · 2.2초 | 분노 2 · 3 두 팔을 하늘로 |
| `Cocky_LeanBack.fbx` | Being Cocky (Cocky Lean Back) | 88프레임 · 2.9초 | 도발 2 손짓 · 4 위를 흘끗(뒤로 젖힘) |

다시 쓰는 다른 기물의 조각: `../../Queen/Mixamo/` — `PointForward_LookDown`(한 손을 내밀어 가리킴) · `Beckoning_Seated`(손짓) · `Surprised_LookRight`(화들짝 · 눈치) · `SlamDown_Cast2HGround`(책을 탁 덮기) · `Twirl_SalsaDouble`(한 바퀴의 팔 벌림) · `Waving`(종 흔드는 손목) · `RaiseHand_Cast1H`(한 손 앞으로) · `ClapPullUp_Cast2H`(두 종 맞부딪치기) · `BlowKiss`(후 불기). `../../Pawn/Mixamo/` — `StartleJump_JumpingJacks`(두 팔 번쩍) · `LookAround_Nervously` · `Tremble_Terrified`. `../../Knight/Mixamo/` — `Flailing_Floating`(아니라고 팔 휘젓기) · `ShakeItOff` · `HitFromBack_Small`.

믹사모에 **없는 것**(검색 결과 없음 → 스크립트에서 직접): 손종 흔들기 · 손끝 맞대기 · 물건 톡 튕기기 · 옷 밑으로 쓸어 넣기 · 구름 쫓기.

## 비숍 모델에 입힐 때

팔은 허리 위(높이 0.635, 좌우 0.08)에서 나온 긴 막대 + 공 손이고 정지 길이 0.25, 0.20 ~ 0.34까지 늘고 준다. 두 손은 가슴 앞에서 쉽게 만나고(약 좌우 0.083 · 앞 0.24 · 높이 0.60), 아래 얼굴 · 턱(높이 0.80)까지 닿는다. 눈(0.89)과 정수리에는 닿지 않는다. `Clip.hands()`는 사람 팔의 방향과 뻗은 정도만 옮기므로 정지 그림으로 확인하고, 묻히면 `bc.clear_body()`로 밀어내거나 직접 잡는다.

## 약관

믹사모 동작은 판매용 게임 안에 넣어 쓸 수 있다(EMOTE_SCRIPTS §5.3). **동작 파일 자체를 따로 나눠 주거나 파는 것은 금지.**
저장소를 공개로 돌리기 전에 이 폴더(원본 FBX)를 어떻게 둘지 정한다.

## 지운 조각 (R955, 2026-11-29)

받았지만 어느 미리 보기도 읽지 않는 다섯 개는 휴지통으로 보냈다: `Thinking`(Thinking_ChinTouch), `Lifting`(PickUp_Examine), `Laughing`(Laughing_Standing), `Disappointed`(Disappointed_AwShucks), `Sad Idle`(Sad_Standing). 필요하면 mixamo.com에서 같은 설정으로 다시 받는다. 대본 문서 §7의 "쓰지 않음" 설명은 이 조각들을 가리킨다.
