# 모델링

## 1. 방식 고르기 (관문)

| | 갈래 A: AI 3D + 규칙 | 갈래 B: Blender 키트 정밀 |
|---|---|---|
| 본보기 | 나이트 마구간 · 깃발 연무뜰 | 초상화 회랑 · 왕궁 주방 · 왕실 시계탑 |
| 출발 | 팀원 JY의 절차적 맵 순서(`Docs/절차적맵/CLAUDE_인수인계.md` 2-4 · 3-1절) | 대연회장 `bh_kit` 방식 |
| 3D | 로컬 3D 키트(`C:\local3d`, TRELLIS.2 · Pixal3D, RTX 2070 8 GB, `--res 1024`, 한 장 약 30분, 약 8천 삼각형) — **이 PC(Iris Xe)에서는 못 돌림** | 부품마다 헤드리스 Blender 스크립트 `<접두>_z<n>_<부품>.py -- stills / -- export` |
| 반복 · 넓은 면 | 규칙 스크립트 `Rules/Zn/zn_rules.py` — 치수는 C# 상수를 실행 때마다 읽음(마구간 자리표 1,052곳) | 공용 벽 모듈 · 인스턴스 · 메시 공유 |
| 사람 · 동물 | AI 3D 또는 사용자 Tripo | 사용자 Tripo만 |
| 장단 | 빠르지만 돌 · 건물이 망가짐(연무뜰 문루 · 군기실은 Blender로 다시), 얇은 것이 얇음 | 시트와 가장 닮지만 오래 걸림 |

나누는 기준(JY 3-1절): 하나뿐인 조각 → AI 3D / 반복되고 치수가 맞아야 하는 것 → 조각은 AI, 놓는 것은 규칙 / 넓고 평평한 면 → 형태는 규칙, 표면은 이어지는 텍스처 / 플레이에 닿는 장치 → 판정 그대로 두고 겉만 씌움.

권하는 기본: 건축 · 장치 = Blender, 사람 = 사용자 Tripo. 그래도 매번 묻는다 — 사용자의 고른 말이 맵마다 달랐다("jy 절차적이 아닌 내가 하는 방식", "간단한 건 블렌더 복잡한건 3d로", "아니 기물 모델 말고 구조적 모델링 할 거 … 직접 블렌더에서 만들어", "빠른 길로 픽셀 3D는 하지 말고").

## 2. 키트 (갈래 B)
계보: `bh_kit`(대연회장) → `pg_kit`(회랑) → `rk_kit`(주방) → `ct_kit`(시계탑). 새 맵은 `ct_kit.py`를 복사해 접두만 바꿔 시작한다.

들어 있는 것: `lathe · prism · sweep · bevel · join`, 미터 UV `surface_uvs`(U = 긴 축 = 나뭇결), `still_setup`, `neutral_light`(흰 스튜디오 — 비교 사진은 반드시 이 빛으로), `sheet()` · `crop()` · `compare()` · `tris()`, `at()`(Unity (x,y,z) → Blender (x,z,y)), `preview_materials`, `export(컬렉션, 모델, 구역, pivot)`.

Blender는 5.2 번들 python(`python` 명령은 Store 껍데기라 아무것도 안 돈다). 스크립트는 헤드리스로: `blender -b <장면>.blend -P <스크립트>.py -- stills`.

## 3. 부품 하나의 순서
1. 시트 칸을 잘라 `stills/z<n>/ref/`에.
2. `<접두>_z<n>_<부품>.py`로 짓고 `.blend` 저장.
3. `preview_materials`로 구운 재질을 입혀 3/4 렌더.
4. **시트 칸 | 렌더 비교** → 실루엣 → 비례 → 큰 디테일 → 베벨 → 색 순서로 고친다(뒤의 것을 먼저 고치면 앞의 것을 고칠 때 다시 깨진다).
5. 회색 상자 참고(`<접두>_z<n>_ref.py`)와 겹쳐 판정이 그대로인지 본다. 10 cm 넘게 튀어나온 곳은 PLAN에.
6. `stills/z<n>/RESULTS.md`에 한 줄: 삼각형 수, 판정과 다른 곳, 시트와 아직 다른 곳.
7. 사용자 "확정"을 받고 다음 부품. 끝낼 때 `final/`에 시트 | 최종, 건축은 세 쪽(A01 | 컨셉 | 최종), 컨셉과 같은 방향의 단면 사진.

처음 한 점은 **시험 한 점**으로 Unity Play까지 가져가 사용자에게 보인다(회랑 G0: 궤짝 하나 + 나르는 액자 하나 → "이 정도"). 크기감 · 색온도 · 재질 결이 여기서 정해진다.

## 4. 재질 · 텍스처
- **칸 이름 고정**: `<접두> | <역할>`(`PG | stone`, `RK | brick` 39칸, `CT | stone` 17칸). `<접두>_unity_materials.py`가 URP Lit `.mat` · 텍스처 · 칸 표(`<맵>Dressing.Slots.cs`)를 자동으로 쓴다 — 칸 표를 손으로 고치지 않는다. GUID는 경로로 고정.
- 폴더 방식(갈래 A): 모델 폴더마다 `*_BaseColor/_Normal/_MetallicSmoothness`로 Lit 하나.
- **굽는 법**(`ct_textures.py`, `pg_textures.py`, `rk_textures.py`): T1 칸을 직접 잘라 Moisan periodic split으로 이음매를 없앤 타일. 방식 다섯: tile · exact(금속 띠 유지) · mosaic(돌 · 슬레이트를 줄눈에서 잘라 다시 쌓기) · net(구멍) · rope. 타일 섞기가 줄눈을 깨는 벽돌 · 돌 · 판석은 직접 그린다(주방 5종).
- "재질부터 똑같이 구워" → 모델링보다 재질을 먼저. 원하면 재질만 Unity에 먼저 넣어 본다(주방).
- 넓은 바닥 · 벽: 월드 좌표 재질(`ChessFight/WorldTiled`, 마구간 `PR_CreamAshlar`, 바닥 한 장 4 m). 새 맵 공용 재질 목록 `Docs/PawnRush/NEW_MAP_MATERIALS.md/.json`(+ `Tools/PawnRush/new_map_materials.py`, Blender `map_materials_blender.py -- <map_id>`).
- 베이스 컬러에 그림자 · 빛을 그리지 않는다. 색 규칙(`PAWN_RUSH_ART_PHASES.md` §3): 기능 금 `#E2B23C`는 잡거나 밟는 곳만, 장식 금은 무광 황동 `#9C8354`, 빨강 `#E0483B`는 경고만.
- 사람 옷: 금속 지도가 옷을 금속처럼 빛나게 하던 일 → 연무뜰 `Rules/people_cloth.py`.

## 5. 벽 · 지붕
- **벽 돌의 기준 = 컨셉 개요 패널의 바랜 석회암**(12-17). 패널의 바깥벽을 잘라 비교 칸에 쓰고, 색상 · 채도 · 얼룩 크기를 잰다. 바랜 아이보리 · 회색 크림, 낮은 채도, 구름 같은 얼룩, 닳은 모서리, 줄눈은 옅은 그림자만. 도구: 연무뜰 `Rules/wall_from_swatch.py` · `arcade_sheet_stone.py`, 기록 `ConceptArt/FlagDrillYardAssets/WallStone/NOTES.md`.
- 텍스처를 붙인 납작한 벽이 되지 않게(12-15 "그냥 뭔가 텍스쳐를 붙여 놓은 느낌이야"): 줄눈을 홈으로(노멀 · 높이 · 시차), 한 장 반복은 줄마다 밀기 · 얼룩으로 깬다(`wall_relief.py`). 갓돌 · 띠돌까지 시트처럼("갓돌도 해주고 아직 안닮았는데?").
- 공용 벽 모듈 하나에서 탑 · 문루 · 다리 머리가 다 나오게(`ct_walls.py`, `rk_walls.py`). 시계탑은 벽 연구 `ct_wall_study.py`로 안 몇 개를 렌더해 사용자가 고름("(나)로 진행").
- 돌 하나하나 둥근 상자, 줄눈 1.8 cm, 띠 · 처마 앞모서리만 0.2 ~ 0.3 m 둥글림. 두께는 바깥으로만, 판정 벽 0.5 m는 그대로.
- 벽 모듈은 이어져야 한다(11-07 "벽은 특히 이어지는 느낌이어야 돼 지금 뛰엄뛰엄 있잖아") — 살짝 겹치고 남는 높이도 같은 재질로.
- 슬레이트 지붕은 한 장씩, 아랫면이 없으면 밑에서 구멍(뒷면 컬링). 박공널 · 처마널.
- 방 안쪽 면만 있으면 밖에서 안이 비친다 → 바깥 면을 더한다(주방: 30%로 줄여 뒤집고 1 cm 밖).
- "특히 얇은 건 두툼하게"(12-13) — 게임 거리에서 보이는 두께로.
- 마구간 벽은 12-16에 "왕의 시계탑에 있는 벽으로 교체" → `CT_Stone`을 코드가 쌓는다(`KnightStablesDressing.Walls.cs`). 다른 맵의 벽을 그대로 쓰는 것은 사용자가 이렇게 정할 때만.

## 6. 사람 · 동물 모델 받기
- 사람은 사용자가 Tripo로 준 FBX만. 우리가 Blender로 만든 사람은 넣지 않는다(12-13 "너가 블렌더에서 한 건 넣지마", "말 주인은 트리포로 해서 줄게").
- 받는 순서(주방 요리사): Tripo 3만 → 8천 tris로 줄임 → 새 UV에 4K 베이크(원래 색을 옮김) → 리깅(`references/staging.md` 1절) → 역할마다 FBX 하나. 도구 `rk_k3_tripo_cooks.py` · `rk_k3_cook_roles.py` · `rk_k3_cook_testbed.py`.
- Tripo를 줄이면 큰 삼각형이 옆 재질 색을 먹고(PITFALLS §41), 빈 속에 틈이 난다(§42) — 줄인 뒤 색과 틈을 사진으로 확인.
- 말은 마구간 `Rules/horses/ks_r1072_horse_rig.py`(27뼈). 사용자 "말 같은 경우는 실제 말을 사용 할거야 그러나 L자 전투말 광장 구간은 시트 처럼".

## 7. 이름 · 폴더
- 스크립트: `ArtSource/PawnRush/<맵>Models/`(갈래 B) 또는 `ArtSource/PawnRush/<맵>/Rules/`(갈래 A). 사진 `stills/z<n>/`, 결과 `stills/z<n>/RESULTS.md`, 계획 `PLAN.md`.
- Unity: `Assets/Resources/<맵>/Models/<구역>/` + `LOD/`.
- 마구간식 이름: `Z<구역>_A<nn>`(AI) · `B<nn>`(Blender) · `R<nn>`(규칙).
- FBX 오브젝트 이름이 파일 이름과 같으면 두 번 걸린다(PITFALLS §103).
- 커밋 범위는 사용자 말대로: 보통 게임 파일 + 그 맵의 스크립트 · json · 기록, 그림 · `.blend`는 빼는 일이 많다(메모리 "commit game files only"). 묻지 않고 커밋하지 않는다.
