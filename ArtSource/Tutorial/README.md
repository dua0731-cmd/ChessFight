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
- 사본 검사(`Tools/Run-Tutorial.ps1`, 11-25): 위치 맞음, 수업 1 ~ 6 · 10 통과, Play 오류 0. 수업 7 봇 검사(B2 · L7-2 · B10)는 다른 세션 작업 — 맵을 얹은 뒤 두 번 실패, `-tutorialNoDress`(맵 없이)로도 같은 셋이 실패 → 맵 때문이 아님.
- **사람이 Unity에서 본 적 없음.**

## 하늘 · 공기 (11-25)

- 구름 하늘: `tu_sky_v1.py`(Cycles 부피 적운 파노라마, 해는 장면 Directional Light 방향, `volume_biased` = 네모 잘림 없음) → `tu_sky_grade_v1.py`(밝은 부분을 눌러 지평선이 하얗게 날지 않게) → `TU_SkyClouds.exr`, Unity `Skybox/Panoramic`(노출 0.72).
- `TutorialClearAir`(RagdollLab): 안개 900 m 밖, 블룸 약하게, 비네트 없음, 대비 · 채도 30. JY-gfx 패키지는 튜토리얼에 쓰지 않음(사용자 11-25).

## 남은 일

- 시험용 레인 둘(역경사·곡면, `[3b]`)은 시험장 모양 그대로 돌 무늬만 입힘 — 튜토리얼에서 뺄지 사용자 결정.

## 독수리 (R839, 시작 연출)

`tu_eagle_v1.py` (`-- --render --save --export`): 컨셉 `Docs/Player/ConceptArt/R839_TutorialEagle/`. 전부 Blender로 만듦(깃털 한 장씩). 결과 `TU_Eagle_v1.blend` · `Renders/eagle_*.png` · `Assets/Art/Tutorial/Models/TU_Eagle.fbx` · `Assets/Art/Tutorial/Textures/TU_EagleFeather_BaseColor/Normal.png`. 약 8만 4천 삼각형, LOD 없음. 부품이 따로(원점 = 관절): Body · Head · Tail · Wing_L/R > WingTip_L/R · Leg_L/R — Unity의 `TutorialIntro.cs`가 리그 없이 돌림. **R1105부터 게임의 `TU_Eagle.fbx`는 아래 v2** — v1로 되돌리려면 이 스크립트로 다시 내보내고 fbx.meta의 재질 잇기를 v1 재질로.

## 독수리 v2 (R1105, 한 덩어리 — 시작 연출 · 연습장 독수리 셋)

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
