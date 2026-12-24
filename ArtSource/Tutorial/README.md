# 첫 실행 튜토리얼 맵 — 왕궁 훈련장 (R834)

컨셉: `Docs/Player/ConceptArt/R834_Tutorial/TU_1_palace_drill_yard.png`. 에셋 시트: `Docs/Player/ConceptArt/R834_Tutorial/AssetRefs/TU_assets_0N_*.png`.

**상태: Blender 맵 1차. Unity에는 아직 넣지 않았고 사람이 본 적 없음.**

## 다시 만드는 법

```
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --python tu_textures_v1.py
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --python tu_map_v1.py -- --inspect --render --save
```

| 파일 | 하는 일 |
|---|---|
| `tu_textures_v1.py` | 새로 만든 기하에 쓰는 이음매 없는 텍스처 6장(`Materials/Textures/TU_*`), numpy로 생성, 고정 시드 |
| `tu_kit_common.py` | Tripo GLB 읽기·나누기·검사·수리·렌더 공용 함수 |
| `tu_map_v1.py` | 부품 정리 + 새 부품 모델링 + 맵 조립. `--inspect` 부품 검사 사진, `--render` 맵 사진(Cycles), `--save` `TU_Map_v1.blend`, `--views=a,b` `--samples=N` |
| `tu_kit_split_v1.py` | `--probe`: GLB를 나눈 그대로(수리 전) 보는 사진 |
| `tu_kit_report.json` | 부품별 검사 수치(수리 전·후, 면 수, 크기) |
| `Renders/inspect_*.png` | 부품 검사 사진(앞·뒤). **뒷면을 자홍색으로 칠해서** 구멍이나 뒤집힌 면이 있으면 바로 보이게 함 |
| `Renders/map_*.png` | 맵 사진 9장 |

좌표: Blender (x, y, z) = Unity (x, z, y). 게임이 판정하는 숫자(`LabLayout`·`TutorialLayout`·`RagdollLabBuilder.BuildGeometry`)는 그대로 썼다 — 콜라이더 상자마다 같은 크기의 꾸민 메시. 콜라이더는 하나도 더하거나 바꾸지 않았다.

## 부품표

Tripo 원본(`Source/`): A1 = 시트 01, A2 = 시트 02, A3 = 시트 03. 시트 04·05는 GLB가 없어 Blender로 만듦. **A3에는 낮은 턱과 림보가 빠져 있어** 둘도 Blender로 만듦.

| 부품 | 출처 | 지금 면 수(원본 → 손질 후) | 게임 쓰임 | 판정 | 깨짐 |
|---|---|---|---|---|---|
| CastleWall | A1 | 9,424 → 2,600 | 둘레 성벽 4 m 모듈(약 90번 반복) | 줄이기 | 없음 |
| CastleCorner | A1 | 11,378 → 3,000 | 예비(모서리는 탑) | 줄이기 | 없음 |
| CastleTower | A1 | 20,868 → 9,000 | 모서리·변 가운데 탑 7개, 높이 10 m | 줄이기 | 없음 |
| CastlePilaster | A1 | 6,076 → 1,600 | 성벽 3칸마다 | 줄이기 | 없음 |
| Gatehouse | A2 | 16,674 → 9,000 | 북쪽 정문, 폭 10 m | 줄이기 | 없음(열린 가장자리 8개는 바닥 안쪽, 사진에 안 보임) |
| WallNiche | A2 | 8,052 → 2,400 | 동·서 성벽 벽감 4개 | 줄이기 | 없음(뒷면은 벽에 붙음) |
| KnightStatue | A2 | 6,208 → 4,500 | 벽감·정문 옆, 높이 2.6 m | 줄이기 | 없음 |
| BishopStatue | A2 | 4,790 → 3,500 | 벽감·정문 옆, 높이 2.6 m | 줄이기 | 없음 |
| StoneSteps | A2 | 7,971 → 2,400 | **안 씀**: 정문 앞에 둘 자리가 없음(해자 위로 뜸) | 줄이기 | 없음 |
| ClimbBlock | A3 | 9,814 → 3,000 | **안 씀**: 2·3·4 m 벽은 5 × 6 m 정확한 상자여야 함 | 줄이기 | 없음 |
| Ramp | A3 | 14,548 → 3,000 | **안 씀**: 경사로는 7 ~ 19 m | 줄이기 | 없음 |
| Tunnel | A3 | 7,488 → 2,400 | **안 씀**: 게임 터널은 천장이 평평한 0.65 m | 줄이기 | 없음 |
| 훈련 벽 2·3·4 m | Blender | 1,512 / 1,944 / 2,808 | 동쪽 벽(5 × 6 m), 금 손잡이·금 테 | 새로 | 없음 |
| 낮은 턱 | Blender | 216 | 수업 2 턱 0.3 × 0.45 × 5 m | 새로 | 없음 |
| 림보 | Blender | 8,920 | 기둥 0.3 × 0.6, 봉 4 × 0.6 × 0.25(틈 0.55 m) | 새로 | 없음 |
| 터널 | Blender | 358 | 틈 0.65 m, 길이 3 m, 위는 낮은 둥근 지붕 | 새로 | 없음 |
| 회전 봉 | Blender | 3,716 | 13 m, 높이 0.45 m, 반지름 0.2 m(돌아가는 물체의 겉모습) | 새로 | 없음 |
| 외나무다리 | Blender | 324 | 0.6 × 0.5 × 16 m 호두나무, 끝 금 죔쇠 | 새로 | 없음 |
| 졸업 문 | Blender | 6,072 | 착지대 위, 커튼은 Unity 코드 몫 | 새로 | 없음 |
| 난간·난간 기둥 | Blender | 2,372 / 1,000 | 바깥 테두리(놀이 바닥에서 10 m 이상) | 새로 | 없음 |
| 화분·측백 | 재사용 | — | `Early/Export/D_FlowerPot`·`A_Cypress` | 그대로 | — |

판정 근거: Tripo 원본은 시트 전체 31,850 ~ 47,746 삼각형으로, 반복해 쓰는 성벽·기둥은 한 개에 2,000 안팎이 알맞다. 정문·탑은 가까이서 보여 9,000까지 둔다. 원본의 열린 가장자리(시트마다 5,000 ~ 8,000개)는 UV 이음매에서 갈라진 점이었고, 0.4 cm 안의 점을 합치자 대부분 0이 됐다.

## 맵 구성

- 놀이 바닥(높이 0): 가운데 30 × 30 m는 2.5 m 체스판(크림·호두색 대리석), 회전 봉 바닥 16 × 16 m와 착지대 6 × 6 m는 2 m 체스판, 나머지는 크림 판석. 바깥 가장자리마다 금 테.
- 놀이 바닥 둘레는 **마른 해자**: 벽이 높이 0에서 −10 m까지 내려가고(6 m마다 부벽), 바닥은 −10 m. 낙사 구역 꼭대기(−8 m) 아래라 떨어진 폰이 해자 바닥에 살아서 서는 일은 없다.
- 해자 바깥 6 m 폭의 테두리 길에 난간, 화분·측백, 그 바깥에 성벽·탑·정문·벽감 조각상.
- 깃발·커튼·불빛·금빛 목표 칸은 넣지 않음(Unity 코드 몫).

## Unity

```
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b TU_Map_v1.blend --python tu_export_unity_v1.py
```

- `Assets/Art/Tutorial/Models/TU_Map.fbx`(TU_Course 13,770면 · TU_Castle 376,517면 · TU_Grounds)와 `TU_Sweeper.fbx`, 텍스처 `Assets/Art/Tutorial/Textures`.
- `RagdollLabBuilder.TutorialDress.cs`: 튜토리얼 씬을 지을 때(`Rebuild Tutorial Scene`) 회색 상자는 콜라이더를 남기고 그리기만 끔, 맵 FBX를 원점에, 회전 봉 겉모습을 `Spinning Bar` 아래에. 재질 `Assets/Art/Tutorial/Materials/TU_*.mat`(URP Lit)을 만들어 FBX에 다시 연결. 화분·측백은 `Resources/PawnRushMiniGames/Materials`의 기존 재질. 위치 점검 로그 "[Tutorial] 맵 겉모습 위치 맞음". `-tutorialNoDress` 인자로 회색 상자 그대로 지을 수 있음.
- **`TU_Map_v1.blend`에서 맵을 다시 내보내면 성벽의 틈이 다시 생긴다.** 내보낸 뒤 아래 "성벽 이음새"의 스크립트를 한 번 돌린다.
- 사본 검사(`Tools/Run-Tutorial.ps1`, 11-25): 위치 맞음, 수업 1 ~ 6 · 10 통과, Play 오류 0. 수업 7 봇 검사(B2 · L7-2 · B10)는 다른 세션 작업 — 맵을 얹은 뒤 두 번 실패, `-tutorialNoDress`(맵 없이)로도 같은 셋이 실패 → 맵 때문이 아님.
- **사람이 Unity에서 본 적 없음.**

## 성벽 이음새 (R1173, 2026-12-24)

둘레 성벽은 성 키트의 4 m 벽 하나를 99번 늘어놓은 것이다. 조각끼리 금띠에서만 닿고 그 아래 돌은 양 끝에서 8 ~ 9 cm 모자라, 이음매마다 17 cm 틈이 벽을 꿰뚫고 있었다. `tu_castle_seams_v1.py`가 끝 돌만 늘려 91곳을 막는다. 사용자(dy)가 정한 것은 "지금 버전에서 이음새만"이라, 돌의 그림과 재질, 높이, 벽기둥, 탑, 성문은 그대로 둔다.

```
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python tu_castle_seams_v1.py                      (TU_Map.fbx를 고쳐 그 자리에 씀)
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python tu_castle_seams_v1.py -- --check <전> <후>   (벽 조각 말고는 같은지)
powershell -ExecutionPolicy Bypass -File tu_map_try.ps1 -New <새 TU_Map.fbx> -Copy <시험 사본>                                          (Unity에서 시험)
```

| 파일 | 하는 일 |
|---|---|
| `tu_castle_seams_v1.py` | (지금 파일은 Blender 5.3.1로 만듦. 5.2로 만든 것과 면 하나까지 같음) 끝 돌을 옆 조각까지 늘림. 두 줄은 돌 하나로 잇고, 나머지 줄에는 벽에 원래 있는 것과 같은 줄눈을 서로 어긋나게 둠. 금띠를 잇고, 성가퀴 사이에 낮은 돌을 넣음. 이미 붙인 파일에 돌리면 벽 조각을 못 찾아 멈춤 |
| `tu_map_try.ps1` | 새 `TU_Map.fbx`를 시험 사본에 잠깐 넣어 같은 자리의 전후 사진을 Play에서 찍고 연습장과 튜토리얼 점검을 돌린 뒤, 사본의 원래 파일로 되돌림 |
| `tu_yard_shots.cs` | 위에서 쓰는 촬영 코드(게임의 카메라, 하늘, 색보정 그대로). 게임에 들어가지 않게 `Assets` 밖에 둠 |

충돌체는 모델과 따로인 상자라 달라지지 않는다. 이음매마다 성가퀴 둘이 조금 가까이 서 있는 것은 전부터 그랬고 그대로 두었다.

## 하늘 · 공기 (11-25)

- 구름 하늘: `tu_sky_v1.py`(Cycles 부피 적운 파노라마, 해는 장면 Directional Light 방향, `volume_biased` = 네모 잘림 없음) → `tu_sky_grade_v1.py`(밝은 부분을 눌러 지평선이 하얗게 날지 않게) → `TU_SkyClouds.exr`, Unity `Skybox/Panoramic`(노출 0.72).
- `TutorialClearAir`(RagdollLab): 안개 900 m 밖, 블룸 약하게, 비네트 없음, 대비 · 채도 30. JY-gfx 패키지는 튜토리얼에 쓰지 않음(사용자 11-25).

## 남은 일

- 시험용 레인 둘(역경사·곡면, `[3b]`)은 시험장 모양 그대로 돌 무늬만 입힘 — 튜토리얼에서 뺄지 사용자 결정.

## 독수리 (R839, 시작 연출)

`tu_eagle_v1.py` (`-- --render --save --export`): 컨셉 `Docs/Player/ConceptArt/R839_TutorialEagle/`. 전부 Blender로 만듦(깃털 한 장씩). 결과 `TU_Eagle_v1.blend` · `Renders/eagle_*.png` · `Assets/Art/Tutorial/Models/TU_Eagle.fbx` · `Assets/Art/Tutorial/Textures/TU_EagleFeather_BaseColor/Normal.png`. 약 8만 4천 삼각형, LOD 없음. 부품이 따로(원점 = 관절): Body · Head · Tail · Wing_L/R > WingTip_L/R · Leg_L/R — Unity의 `TutorialIntro.cs`가 리그 없이 돌림. **R1105부터 게임의 `TU_Eagle.fbx`는 아래 v2** — v1로 되돌리려면 이 스크립트로 다시 내보내고 fbx.meta의 재질 잇기를 v1 재질로.

## 독수리 v2 (R1105, 한 덩어리 — 시작 연출 · 연습장 독수리 셋; R1151부터 아래 v3가 대신함)

사용자 "덕지덕지 붙여 놓은 느낌" → R839 컨셉 그대로 한 덩어리로. Codex 그림 3장(`EagleRemodel/AssetRefs/`, 프롬프트 `PROMPT.md`) → 사용자가 Tripo로 만든 모델(`EagleRemodel/Source/TU_EagleTripo_raw.fbx` + `_basecolor.jpg`, 49,941점 · 4096²).

```
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --python tu_eagle_v2.py -- --stage=all --render --export
```

`EagleRemodel/tu_eagle_v2.py` — 단계마다 `%TEMP%/ChessFight_EagleRemodel/eagle_<단계>.blend`를 남겨 다음 단계가 읽음. `--stage=pose|texture|low|rig|view`(view: 저장된 리그로 그림 · 내보내기만), `--render --views=a,b --samples=N`(`Renders/eagle_v2_*.png`), `--export`(`Assets/Art/Tutorial/Models/TU_Eagle.fbx` + `Textures/TU_EagleCarved_*.png`).

| 단계 | 하는 일 |
|---|---|
| `pose` | 버리는 뼈로 v1 자세에 맞춤(날개 펴고 다리 접음), ×4.6 · 등 위를 v1 안장 자리(0, 0.05, 0.53)에. 금 정강이를 16 cm 늘림(`LEG_EXT`, 발목 · 발가락 높이는 `eagle_legs`로 남김). 부위 표시(머리 · 목걸이 · 부리 · 눈 · 다리 · 날개 · 꼬리)를 점마다 저장 |
| `texture` | Tripo 색을 금 · 크림 · 갈색 · 검정 넷으로 나눠, 섞인 이음매 · 튄 화소를 그 갈래 색으로 |
| `low` | 30,000 삼각형. UV: 면마다 가까운 6방향 → 12번 이웃 투표 → 150면 미만 조각은 이웃에 붙임 → 조각 경계에 이음매(큰 조각 31개; 두 눈 둘레 0.13 m는 한 조각 — 이음매가 눈을 가르면 홍채 둘레 검은 선이 끊김) → 펼친 뒤 제 위에 겹친 면(가슴이 메달 텍셀을 같이 쓰면 금 긁힘이 찍힘)을 둘레 3줄과 함께 떼어 다시 펼침, 최대 7번(`uv_overlaps`, 눈 둘레는 안 뗌; 지금 281조각, 남은 9면은 같은 색끼리). Normal은 높은 모델에서 굽고 너무 기운 노멀은 위로 누그러뜨림. BaseColor · MetalSmooth(R 금속, A 매끈함)는 `paint_low`: 텍셀마다 높은 모델의 **가장 가까운 면**에서 색 · AO를 가져와(굽기 광선은 눈구멍 · 부리 밑 · 목걸이 홈에서 엉뚱한 면을 맞힘) 색을 다섯 갈래(금 · 크림 · 갈색 · 검정 · 홍채)로 나누고, 경계를 주변 다수로 고른 뒤 3D 거리로 열어(`open_classes` — 금 1.2 · 크림 1.0 · 갈색 0.7 cm보다 얇은 띠 · 점은 이웃 색으로, 검정은 콧구멍만) 경계 3텍셀 안은 안쪽 색으로, 가장자리는 부드럽게. 홍채(동공에서 금 · 갈색으로 이어진 0.105 m 안)는 금속 아님 · 매끈함 0.72, 둘레에 검은 선 2.5텍셀 |
| `rig` | v1과 같은 이름의 뼈 17개, 자동 무게 뒤 목 · 목걸이를 따로(아래), 점마다 뼈 4개 · 합 1, 모든 뼈에 무게가 있는지 검사(없으면 Unity가 뼈를 지워 `EagleRig`가 안 돎), 서기 · 쪼그리기 · 활공의 가장 낮은 점 |

목(게임 `EagleRig.Apply` · `TutorialIntro.Apply`와 한 짝, 스크립트 `neck_turns`): 이 몸은 목이 머리 덮개 속에 있어 Neck1을 금 목걸이 높이(머리 바로 밑 세로줄)에 두고 **좌우로 돌기만**, Neck2는 굽힘(neckPitch 0.65), Head는 끄덕임(0.35 + headPitch). 게임의 curl(v1의 S자 목)은 안 씀 — Neck2를 뒤로 · Head를 앞으로 돌리면 덮개 가장자리가 턱 밑에서 꺾임(R1105 2차). 부리 · 눈과 덮개 가장자리에서 `NECK_BAND` 0.2 m 넘는 곳은 Head로 단단히, 그 띠(앞 턱 깃 · 뒤 목덜미)는 Head → Neck2 → Neck1, 금 목걸이 · 메달(목 앞 금띠에서 금끼리 이어 찾은 701점)은 통째로 Neck1, 둘레 갈색은 `NECK_REACH` 0.4 m 안에서 가까울수록 **Neck1만** 따라 돎(끄덕임은 덮개만 — 둘레가 덮개 사슬 전부를 받으면 어깨가 고개와 함께 끄덕여 목걸이 옆이 찢어짐, R1105 3차). 둘레에 자동 무게가 준 Neck2 · Head 몫도 Neck1로, 날개 뼈 몫은 목걸이 · 덮개에서 `WING_CLEAR` 0.15 m에 걸쳐 0 → 전부(나머지 Body — 접은 날개가 목걸이 옆 줄을 끌어내지 않게). 부리는 Tripo 부위 상자 안에서 끝(가장 앞 점)부터 금끼리 이어진 점만(`beak_only` — 상자가 목걸이 앞까지 품음), 덮개 안에 갇힌 다른 색 조각(홍채 갈색)도 덮개로. 접은 날개는 `FOLD`(게임 `Fold`와 같은 값).

볼 때: 앉은 자세는 게임처럼 몸을 코 30° 위로 세워야 맞음(`perch` · `look` 그림은 그렇게) — 몸을 수평에 두고 목만 24° 숙이면 부리가 가슴에 묻혀 보임.

## 독수리 v3 (R1151, 2026-12-24 — 자연스러운 날갯짓 · 표정 · 몸짓)

> **12-24 낮에 모델을 셋째 안(`EagleR1151/Carved/`)으로 다시 바꿨다.** 사용자(dy)가 밤에 만든 둘을 보고: "독수리는 승규님이 처음 tirpo로 뽑았던 버전보다 너무 못생겨졌는데? 얼굴 퀄리티도 별로고", "내가 말한 잘생긴 버전은 저거 맞아 … 리깅이나 애니메이션은 너가 새로 만들어준게 진짜 자연스러웠는데, 승규님 버전도 그걸 잘 작업하면 조금 나아지지 않을까 싶어". 그래서 **v2(R1105, Tripo)의 메시와 텍스처를 그대로 쓰고**, 움직여야 하는 곳만 잘라 밤의 뼈대 · 움직임 · 표정을 얹었다. 첫째 · 둘째 안은 이제 쓰지 않는다(만드는 법은 아래에 남겨 둠).

### 셋째 안 — v2 그대로, 움직이는 곳만 자르기 (`EagleR1151/Carved/`)

삼각형 46,227 (v2 30,000) · 뼈 71 · 재질 1. 겉모습은 v2의 것이고, 새로 만든 것은 가만히 있을 때 안 보이거나 원래 그림이던 부분뿐이다.

| 부위 | 한 일 |
|---|---|
| 날개 | v2에 새겨진 깃 사이 골을 따라 자름: 날개마다 날개깃 8 · 덮깃 4. 깃마다 겉면 아래에 숨은 깃판을 하나씩 넣고 자른 자리를 안으로 접어, 날갯짓에 깃이 벌어져도 속이 안 보임 |
| 눈 | 그려져 있던 눈을 도려내고 그 자리에 눈알 · 위아래 눈꺼풀 · 검은 테두리. 크기 · 자리 · 보는 쪽은 그림에서 잰 값 |
| 부리 | 새겨진 입선을 따라 잘라 아랫부리가 열림. 입안과 혀는 새것 |
| 눈썹 · 입꼬리 · 머리깃 · 목 · 가슴 · 다리 · 발가락 · 꼬리 | 자르지 않고 무게만 다시 칠함. 목은 목깃의 테가 놓인 비스듬한 면을 따라 고르게(v2는 점마다 값이 튀어 목깃이 찢어졌음), 머리와 목의 큰 삼각형은 잘게 나눔 |
| 텍스처 | v2의 세 장 그대로. 비어 있던 오른쪽 끝 띠에 새 부분의 색을 칠하고, 눈가에 번져 있던 눈 그림 자국만 옆 깃털 색으로 덮음 |

```
python ArtSource/Tutorial/EagleR1151/Carved/build.py        (v2의 네 파일을 <작업 폴더>/source에 둔 다음. 꺼내는 법은 build.py 첫머리, 30초쯤 걸림)
```

| 파일 | 하는 일 |
|---|---|
| `load` · `lines` · `wings` | v2 읽기 · 깃 사이 경계 찾기(위아래 2 mm 지도, 왼 날개에서 찾아 오른 날개의 골에 맞춤) · 그 선대로 자르기 |
| `faces_cut` · `faces_build` | 눈과 입 자르기 · 눈알, 눈꺼풀, 입안, 혀 |
| `cores` · `wingset` | 숨은 깃판 · 자른 자리 막기 |
| `carved_gen` · `weights` · `bird` | 뼈의 자리 · 어느 점이 어느 뼈를 따르나 · 모두 합치기 |
| `sheet` · `export` | 텍스처 · 게임에 넣을 네 파일과 되읽어 확인 |
| `pictures` · `yard` · `holes` | 자세 · 표정 그림, 연습장 저녁 빛 그림(`main`이면 v2와 나란히), 구멍 찾기 |
| `quick` | Blender 없이 한 장을 0.3초에 그림(저녁 해와 그림자 · 노멀 · 금속 · 게임 색보정). 영상과 빠른 확인용 |
| `gamepose/run.sh` · `shots.py` | **게임의 `EagleBody` 코드를 Unity 없이 그대로 돌려** 이 독수리에 입힌 그림. `pose.py`와 같은지도 견줌(뼈 자리 0.01 mm) |
| `gamepose/Film.cs` · `film.py` | 같은 게임 코드로 25초를 움직인 영상(인사 · 이륙 · 날갯짓 · 활공 · 급강하 · 표정 · 착지). `run.sh` 다음 `python film.py <폴더> 1280x720 0 599`, 그다음 ffmpeg |

이 독수리에 맞춘 값: 다리는 통바지에서 나오는 관이라 `Tucked` · `Standing` 들을 새로 잼, 발가락은 앞 둘이 한 덩이라 셋(`Toe1` 앞 · `Toe2` 뒤 · `Toe3` 바깥). 접은 날개는 팔이 넓은 판이라 새의 Z 모양(52 · -82 · 118)으로 접으면 팔꿈치가 구겨진다 → 팔 전체를 옆구리로 눕힘(`FoldRaise` -64 · `FoldSweep` 95 · `FoldElbow` -10 · `FoldHand` 50). 날개 끝은 꼬리 밑으로 들어가고, 꼬리는 그걸 덮을 만큼만 열어 둔다(`FoldTail` 2, 앉은 `tailPitch` 4: 더 숙이면 깃 끝이 꼬리를 뚫고 나옴).

### 첫째 · 둘째 안 (12-24 밤, 쓰지 않음)

> 둘째 안의 네 파일(`TU_Eagle.fbx` · `TU_EagleCarved_*.png`)이 12-24 밤에 게임 자리에 들어갔다가 낮에 셋째 안으로 바뀌었다. 다시 만들면 git-lfs가 되는 PC에서 네 파일을 함께 바꾼다. 같은 날 게임 화면에서 본 흠 둘을 고침: 목걸이가 목깃보다 넓어 옆에서 떠 보이던 것 → 목깃과 가슴이 만나는 골을 따라 눕고 메달은 가슴에 닿음(`fold_round`), 입꼬리가 뾰족하게 튀어나오던 것 → 부리 끝에서 나와 뺨에 묻히는 낮은 단. 그날 밤 가까이서 찍은 그림에서 셋 더: 눈꺼풀이 눈 위에 얹은 널빤지처럼 보이던 것 → 눈가와 같은 색으로, 눈초리 쪽은 얇게, 눈을 부리 쪽으로 돌리면 테 밖에 검은 줄이 보이던 것 → 홍채 색이 끝까지 이어지게, 날개 밑 손목 쪽에 네모난 판이 층층이 보이던 것(손 깃 사이를 메우는 가운데 깃의 뿌리가 아래로 뚫고 나옴) → 그 깃은 뿌리를 내리지 않고 수평으로. 셋을 고친 네 파일이 지금 게임 자리에 있는 것이다(12-24 03:38). 게임 코드(`Gameplay/EagleBody`)와 한 짝이라, 옛 v2 모델로 되돌리면 날개가 틀리게 접힌다.

사용자(dy): 12-23 "자연스럽게 날아다니는 독수리 애니메이션을 구현하려면 그 모델링 자체를 프로시저럴로 가던지 암튼 똑똑하게 나눠가지고 리깅도 똑똑하게 해야 하는거 아냐? … 표정 기능도 있었으면 좋겠어 … 되면 걔도 감정표현도 넣으면 좋고", 12-24 첫째 안을 보고 "맘에 들긴 하거든. 애니메이션도 자연스럽고. 근데 … 모든 털 하나하나를 나눴더라고. … 얼굴이나 나머지 부위는 그냥 통째로 된 모델링이고 리깅으로 자연스럽게 움직이게 하면 될 것 같은데, 진짜 딱 필요한 부분만 나눠가지고".

v2의 생김새(조각한 나무 독수리, 컨셉 `R839_TutorialEagle`)는 그대로 두고 모양을 숫자로 다시 만들었다. 두 안을 만들어 같은 비행으로 나란히 날려 보고 **둘째 안**을 골랐다.

| | v2 (R1105) | 첫째 안 `EagleR1151/` | **둘째 안 `EagleR1151/Whole/`** |
|---|---|---|---|
| 나눈 방식 | 한 덩어리 | 깃털 · 머리깃 · 발가락 마디까지 따로, 391조각 | 머리와 목깃 · 몸통 · 꼬리 · 다리 · 날개가 저마다 통째. 따로인 것은 날개 끝의 긴 깃 다섯씩과 얼굴의 움직이는 부분(눈 · 눈꺼풀 · 부리 · 혀)뿐, 27조각 |
| 삼각형 | 30,000 | 32,876 | **22,098** |
| 뼈 | 17 | 98 | 67 |
| 재질 | 1 | 1 | 1 |

둘째 안을 고른 까닭: 가까이서 깨끗하고, 표정이 또렷하고, 더 가볍고, 날갯짓은 첫째 안과 같다. 첫째 안은 `eagle_build.py`로 언제든 다시 만들 수 있다(파일 이름이 같아서 네 파일만 바꾸면 게임에 들어간다. `EagleBody`가 두 뼈대를 모두 읽는 것은 아니니 그때는 뼈 이름을 맞춰야 한다).

```
pip install bpy numba scikit-image scipy xatlas
python ArtSource/Tutorial/EagleR1151/Whole/whole_build.py <폴더>          (둘째 안: blend · fbx · 텍스처 셋, 이름은 게임 것 그대로)
python ArtSource/Tutorial/EagleR1151/eagle_build.py <폴더>                (첫째 안)
python ArtSource/Tutorial/EagleR1151/fly.py <폴더> <그림 폴더> <처음> <끝> <간격> [fps] [whole]      (비행 영상 낱장)
```

| 파일 | 하는 일 |
|---|---|
| `Whole/forms.py` | 통째 모양을 거리 함수로: 몸통, 머리와 목깃, 발, 꼬리, 손목까지의 날개. 깃털은 그 위에 얕게 새긴 단 |
| `Whole/whole_gen.py` | 뼈의 자리, 새길 깃의 자리, 따로인 부분, 눈이 보는 쪽 |
| `Whole/whole_tex.py` | 얇게 줄인 메시에 원래 모양을 노멀맵으로 굽고, 나무결을 깃마다 따라 그림 |
| `Whole/whole_build.py` | 메시 · 뼈대 · 무게 · 텍스처 · FBX. 안 보이는 면은 뺌 |
| `pose.py` | 뼈를 숫자로 돌리는 법. **게임의 `Gameplay/EagleBody.cs`와 한 짝이라 둘을 같이 고친다**(차이 0.02 mm 이내로 확인) |
| `fly.py` · `look3.py` | 비행 낱장, 자세 그림 |

게임 코드: `Gameplay/EagleBody.cs`(뼈대 · 날갯짓 · 접은 날개 · 목 · 꼬리) · `.Face.cs`(표정 열 가지, 눈 깜박임 · 눈 돌림) · `.Gestures.cs`(몸짓 다섯). 전에는 연습장 `EagleRig` · 폰 러쉬 `CourseEagleRig` · 튜토리얼 `TutorialIntro`가 같은 계산을 따로 갖고 있었는데 이제 셋이 함께 쓴다.

앉은 자세에서 정해 둔 것:
- **발은 바닥에 붙는다.** 앉은 몸은 코를 30° 위로 세우므로 다리 각도를 그대로 쓰면 발끝이 들리고 뒤꿈치 발톱이 돌에 박힌다. 그래서 `Bird.stand`가 1이면 발이 있을 자리(몸 가운데에서 앞으로 0.08 m, 발목 높이 0.22 m)를 먼저 정하고 허벅지와 정강이를 거기에 맞춰 굽힌다(`EagleBody.Stand`, `pose.py`의 `plant`). 몸이 숨 쉬고 기울고 웅크려도 발은 그 자리에 있다. 춤출 때는 `stepL` · `stepR`만큼 한 발씩 든다.
- (둘째 안) **접은 날개의 각도**는 어깨 52° 뒤로 · 팔꿈치 82° 앞으로 · 손목 118° 뒤로(`FoldSweep` · `FoldElbow` · `FoldHand`, `pose.py`의 `FOLD`). 더 바짝 접으면(66 · 112 · 124) 팔꿈치 안쪽 겉면이 뒤집혀 구겨진다. 자세 915가지를 다섯 방향에서 그려, 뒤집힌 면이 가장 적게 보이는 쪽에서 골랐다.
