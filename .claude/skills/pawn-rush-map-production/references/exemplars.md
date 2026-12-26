# 본보기 — 새 맵 다섯은 어떻게 만들어졌나

읽은 날짜: 2026-12-18. 숫자 · 파일 이름은 코드가 바뀌면 틀린다. 바탕 자료는 `Docs/PawnRush/MAP_PRODUCTION_SKILL_MATERIALS.md`.

## 한눈에

| 맵 | R | 모델링 | 삼각형(LOD0 → LOD1) | 연출 | 효과 · 조명 | 사용자가 본 것 |
|---|---|---|---|---|---|---|
| 1-4 나이트 마구간 `Early_1-4_KnightStables` | R1072 | 갈래 A: 로컬 3D 키트(TRELLIS · Pixal) + Blender 규칙 · 직접(`r1095/b01 ~ b16`) | 구역 1 154만 → 112만(경량화) | 일꾼(회랑 리그 재사용) · 말 27뼈 클립 5 · 말 주인(사용자 Tripo) · 깃발 천 · 데칼 2 m | 실사 예고 · 먼지 · 불티(몸 판정) · GPU 짚 10만 가닥 · `KS_StableLight` | 스크린샷으로 고칠 것만 |
| 1-3 깃발 연무뜰 `Early_1-3_FlagDrillYard` | R1080 | 갈래 A: TRELLIS 사람 · 북 · 궤 + Blender 돌 · 건물 | 훈련병 8,091 → 2,426 → 808(LOD 3단) | 훈련병 189 · 게양병 줄 IK · 교관 · 북잡이 · 데칼 5 m | 실사 예고 · 모래 · 칼 반짝임 · `FDY_YardLit` | 12-12 일부(훈련병 · 벽 · z-fighting) |
| 2-6 초상화 회랑 `Mid_2-6_PortraitGallery` | R1083 | 갈래 B(부품마다 "확정") + 사람 · 액자만 Tripo | 393만 → 297만, LOD1 109만 | 기물 일꾼 6몸 · 시계 함수로만 · 그림 찢김 · 데칼 2 m | 예고 테두리 빛 · 먼지 · G9 조명 · 25 fps 목표 | 12-12 문 · 액자, 12-13 조명 · 예고 화면 |
| 2-5 왕궁 주방 `Mid_2-5_RoyalKitchen` | R1097 | 갈래 B(3세션) + 요리사만 Tripo | 171만 → 146만, LOD1 78.5만 | 요리사 11(역할 7) · 클립을 장치 시계로 샘플 · 데칼 | 볼륨 불 · 국물 · 김 · 칼 반짝임 · 선광원 조명 | 12-14 Play 사진으로 고칠 것 |
| 2-2 왕실 시계탑 `Mid_2-2_RoyalClockTower` | R1098 | 갈래 B(4세션), AI 3D 없음 | 172만 → 170만, LOD1 83만 | 데칼 5 m · 장치 모델 · 용수철 종 망치 | 순간 효과(금빛 · 예고 없음) · 빛줄기 광선 행진 | **12-14 모델 자리 · 평균 40 fps 이상** |
| 1-6 왕실 얼음 연못 `Early_1-6_RoyalIcePond` | R1120 | 갈래 B(Blender 직접, 구역 Z1 ~ Z4를 네 세션이 동시에, 부품마다 "확정"), AI 3D 없음 | 모델 143만(장터 부품을 다 깔면 +352만) → 반쪽 대상 115만 → 54만, 화면 −34 ~ −60 %(12-22 읽음) | 데칼 흐름(회랑처럼) · 얼음 조각 모델이 물에 출렁임 | 천수방정식 물 · 입자 25만(GPU 약 2.6 ms) · 눈 셰이더 | 사용자 Unity 확인 전(Blender · 사본 사진만, 12-22) |
| 2-8 왕실 세공실 `Mid_2-8_RoyalJewelWorkshop` | R1123 | 갈래 B(Blender 직접, 한 세션이 시트 A01 ~ A06을 끝까지), 왕관만 사용자 Tripo(대기) | 191만 → 가까운 158만 · 먼 51만(서 있는 것, 12-22 읽음) | — (사용자가 봄) | — (사용자가 봄) | Blender 사진("확인 했고", 12-22) · 사용자 Unity 확인 전 |
| 3-3 국왕 집무실 `Late_3-5_KingsCabinet` | (제작 R 없음) | 아직 — 컨셉 E 진홍 대관식 황혼 · 구도 6장 | 0 | — | — | — |

모델 FBX 수(12-18): 마구간 95 · 연무뜰 46 · 회랑 142 · 주방 70 · 시계탑 67. 다섯 곳 모두 소리는 없다(이 스킬 밖).

## 맵마다 배울 것

### 왕실 시계탑 — 갈래 B의 가장 완성된 본보기
- 컨셉 다섯(CT_A ~ E) → 사용자 **A 정오 축제**. 시트 12장(A01 ~ A11 + T1, 1536×1024, 첨부 ref1 형식 · ref2 컨셉 A · ref3 사용자가 준 진자 렌즈 그림).
- "재질부터 똑같이 구워" → "다시 시트처럼 다듬어 완전 똑같이": `ct_textures.py`가 T1 칸을 잘라 타일 13종(tile · exact · mosaic · net · rope).
- 세션 넷: 메인(키트 · 재질 · 경량화 · 내보내기 · Unity 코어) + ct-shell Z1(벽 · 지붕 · 마당) · ct-lower Z2(진자 구덩이 · 계단 · 기계실) · ct-upper Z3(종 다락 · 망치 · 문자판 · 다리).
- 벽 연구 `ct_wall_study.py`에서 사용자가 안을 고름("(나)로 진행") → 공용 `ct_walls.py` 하나에서 탑 · 문루 · 다리 머리.
- 경량화는 −0.9%뿐(둥근 돌은 줄이면 보임) → LOD1 121개 부품 166만 → 83만. 사용자 PC 40 fps 이상.
- 12-16 기계 손질: 크랭크 톱니가 실제로 맞물리게, 추 도르래 · 밧줄이 늘어남.
- 12-18 연출 · 효과: 5 m 데칼 40개, 순간 효과(째깍 먼지 · 진자 모래 · 기름 방울 · 차가운 소리 고리), 용수철 종 망치(사용자 "뚝뚝 끊기면서 쳐 자연스럽게 팡").
- 결정 대기: 로마 숫자, 문자판 색, 작은 종, 다리 밑 물 · 정원, 렌즈 투명도, 마당 카펫 색, 정오 종 금색과 걸쇠 쇠색.
- 먼저 열 것: `ArtSource/PawnRush/RoyalClockTowerModels/PLAN.md`(7절 남은 일) · `stills/z1 ~ z3/RESULTS.md` · `ct_kit.py` · `Assets/Scripts/PawnRush/RoyalClockTowerDressing*.cs` · `RoyalClockTowerFx.cs` · `RoyalClockTowerLighting*.cs`.

### 왕궁 주방 — 요리사(Tripo 사람)와 실사 효과
- 사용자 "성격이 다른 컨셉아트 4장" → A 밝은 안뜰 · B 연회 러시 · **C 옛 지하 저장고** · D 파스텔 → "C로 해서 모든 에셋 시트 가져와". 마구간의 통 · 궤짝 · 벽등은 재사용.
- `rk_textures.py` 12종 중 벽돌 · 돌 · 판석 5종은 타일 블렌드가 줄눈을 깨서 직접 그렸다.
- 3세션(rk-west K1 · rk-mid K2 · rk-north K3): "아주 정밀하게 … 특히 벽 모델링을 컨셉시트랑 계속 비교 … 유니티에는 나중에" — Unity · FBX · Tripo · JY 방식 금지, `rk_kit.export`도 막아 둠. 벽 모듈 `rk_walls.py`는 rk-west가 먼저.
- 요리사: 사용자 Tripo 넷(A 자세 그림 `TripoCooks/RK_cook_<piece>_Apose.png`) → 3만 → 8천 tris, 새 UV에 4K 베이크, 역할마다 FBX 하나, 소품은 손 뼈에. 4/10 → "10점이면 보고". 도구 `rk_k3_tripo_cooks.py` · `rk_k3_cook_roles.py` · `rk_k3_cook_testbed.py`(12-18 stash에서 꺼냄).
- 효과: `KitchenFire.shader`(상자 레이마치 볼륨 불), `KitchenSoup.shader`, 칼 예고 `KitchenGlint` + `KitchenShade`. 조명 `KitchenLit.shader`(URP Lit 쌍둥이 재질, 선광원).
- 먼저 열 것: `ArtSource/PawnRush/RoyalKitchenModels/PLAN.md` · `stills/k1 ~ k3/RESULTS.md` · `rk_kit.py` · `rk_lighten.py` · `RoyalKitchenDressing*.cs` · `RoyalKitchenFx.cs`.

### 초상화 회랑 — 부품마다 "확정", 시험 한 점, 공용 예고 · 데칼의 출처
- 사용자 "jy 절차적이 아닌 내가 하는 방식", "구역 세션 3개", "대연회장 때 기물 다시 재사용 하지마".
- 블록아웃 덤프(`PortraitGalleryBlockoutDump` → `pg_blockout.json` → `pg_blockout.py`) → Codex 컨셉 C0 + C1 ~ C9(회색 상자 사진 덧칠) → 시트 14장 + 초상화 캔버스 10장(`pg_canvas.py` 4096 아틀라스) → 재질 `pg_textures.py`(Moisan periodic split) → 키트 `pg_kit.py` → **G0 시험 한 점을 Play로 "이 정도"** → 부품 반복.
- 세션: pg-floor · pg-air · pg-top, 나중에 pg-shell. 공통 파일은 pg-floor만 고침.
- 사람: 비숍 · 룩 · 나이트 몸, `pg_rig.py`(연무뜰 21뼈 리그), `Person()` + `Drive = t => …`.
- 공용이 된 것: `PortraitGalleryWarnLook`(예고 테두리 빛), `PortraitGalleryDust`, `PortraitGalleryWayDecals`(데칼 길 안내의 원형).
- 프레임: 모델 3,668개 그림자 끔, 덮인 회색 상자 654개가 그림자만 → 21.8 ~ 35.6 ms → 12.0 ~ 25.6 ms.
- 먼저 열 것: `ArtSource/PawnRush/PortraitGalleryModels/PLAN.md` · `pg_kit.py` · `pg_lighten.py` · `pg_lod.py` · `PortraitGalleryDressing*.cs`.

### 나이트 마구간 — 갈래 A와 말
- JY 절차적 순서(`Docs/절차적맵/CLAUDE_인수인계.md` 2-4 · 3-1절): 컨셉 → 회색 상자와 비교 → 나누기 표 → 애셋 그림 32장 → 로컬 3D 키트(다른 PC) → 규칙 스크립트 `Rules/Zn/zn_rules.py`(자리표 1,052곳) → `ks_unity_export.py --zone Zn` → `KnightStablesDressing.cs`.
- 이 PC에 키트가 없어 남은 것은 Blender 스크립트(`Rules/Z1/r1095/b01 ~ b16`)로: "특히 얇은 건 두툼하게", 건초 · 짚 사실화, 밑에서 본 지붕 구멍.
- 사용자 "말 같은 경우는 실제 말을 사용 할거야 그러나 L자 전투말 광장 구간은 시트 처럼". 말 리그 `horses/ks_r1072_horse_rig.py`(27뼈, back · hold · idle · lunge · snort, 히트박스 json을 뼈에).
- 12-16 "벽 모양과 재질 텍스쳐를 왕의 시계탑에 있는 벽으로 교체" → 지금 벽은 `CT_Stone`을 코드가 쌓음(`Dressing.Walls.cs`).
- 12-18 실사 예고: `LungeBands` · `RedHatchWarnings` · `RedEarsOnHorse` = false, 콧김 · 해치 먼지.
- 먼저 열 것: `Docs/PawnRush/ConceptArt/KnightStablesAssets/{Z1_gate_stalls_loft,Z2_ring_forge,Z3_tack_bridge_gate}/NOTES.md` · `FxPlan/README.md` · `ArtSource/PawnRush/KnightStables/Rules/`.

### 깃발 연무뜰 — 사람 리그 코어와 돌벽
- 정밀 컨셉 13장, 애셋 그림 37장 → 겹친 것을 `DECISIONS.md`로 하나로 정해 33장(사용자 "추천안으로 정해 줘").
- TRELLIS 19장 → 13개 사용(사람 10 · 북 · 깃발 궤 · 깃대 꼭대기). 망가진 출구 문루 · 군기실 · 보관소는 Blender로.
- 리그 코어 `Rig/fdy_rig.py`(뼈 21, 30 fps, Legacy, 제자리 동작만 — 옮기고 도는 건 C#) → 회랑 · 마구간도 이 리그를 씀. 동작 `fdy_clips_z1 ~ z3.py`.
- 돌벽: 시트 무늬 → `wall_from_sheet.py` → 입체감 `wall_relief.py`(12-15 "그냥 뭔가 텍스쳐를 붙여 놓은 느낌이야") → 12-17 패널 돌. 사람 옷 재질 `people_cloth.py`(금속 지도가 옷을 금속처럼 빛나게 하던 것).
- 게양: 꼰 밧줄 관 · 도르래 · 두 뼈 IK, 깃발은 당긴 줄 길이만큼(`FlagDrillYardHoist.cs`).
- 보류: 게양병 · 교관을 팔이 몸에서 떨어진 A 자세 모델로 새로 받을지(Codex 시트 → Tripo).
- 먼저 열 것: `Docs/PawnRush/ConceptArt/FlagDrillYardAssets/{DECISIONS.md, Z1_parade_forest/NOTES.md, Z2_tower_gallery_bridge/NOTES.md, Z3_band_stand_terrace/NOTES.md}` · `ArtSource/PawnRush/FlagDrillYard/{Rig,Rules,APose}/`.

### 국왕 집무실 — 다음에 시작할 맵
- 회색 상자 R1111(`KingsCabinetBuilder(.Devices/.Course/.Roof)`, 코스 시험 15번째), 지붕 블록 아웃 `KC roof`, 컨셉 E, 구도 `Layout/KCE_01 ~ 06`.
- 규칙: 기물 없음(기계가 일함), 벽 · 창 · 천장은 E를 따라 새로.
- 계획(`ArtSource/PawnRush/KingsCabinetModels/PLAN.md`): 제작 R 받기 → 시트 A01 ~ A09 + A10 꾸밈 + T1 → **모델링 방식 묻기** → 구역 세션(예: Z1 마당 · 창구 / Z2 분류청 · 필경청 / Z3 회랑 ~ 국왕의 방 / Z4 지붕) → 경량화 · LOD1 → Unity → 연출 · 효과 · 조명.
- 물을 것: 왕관 탑이 마당 눈높이에서 안 보임, 띠 높이 1.6 m, 천장 아래가 어두움.
