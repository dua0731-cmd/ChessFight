# 나이트 마구간 구역 1 바닥 그림 (R1095, 12-13)

- 왜: 사용자(구역 세션 경유) "남은 블록아웃으로 된 회색박스나 모델링 할 거 있으면 코덱스에 모델링 시트 요청해주고 바닥 재질 코덱스에 요청해서 받아와". 구역 1에서 시트(KSX_1 · KSX_2)에 보이는 바닥마다 위에서 본 이어 붙일 수 있는 그림을 Codex 내장 이미지 도구로 받음(R1087 벽 돌 `../../WallStone/` 방식).
- 첨부(순서대로): `ref1_KSX_1_stall_aisle.png` · `ref2_KSX_2_loft_barn.png`(시트 사본), `ref3_crop_aisle.png`(KSX_1 통로 바닥 확대), `ref4_crop_straw.png`(KSX_1 마방 아래 모서리 짚 확대), `ref5_crop_planks.png`(KSX_2 다락 판자 확대), `ref6_style_sheet.jpg`(화풍 시트). Codex는 도구 한도로 그림마다 다섯 장씩 붙였다고 답함.

| 그림 | 바닥 | 크기(그림 한 장) |
|---|---|---|
| `Z1_F1_aisle_sand.png` | 마구간 통로: 옅은 금빛 다진 모래, 잔자갈, 흩어진 짚(약 1/5) | 약 2 m |
| `Z1_F2_stall_straw.png` | 마방 안 짚 깔개: 흙이 안 보이게 덮은 짚 | 약 1.5 m |
| `Z1_F3_loft_planks.png` | 다락 판자 바닥: 꿀색 판자 0.2 m, 엇갈린 끝이음마다 못 둘, 짚 몇 가닥 | 약 2 m |

- 마당 · 입구 마당 판석은 구역 2가 받은 `../Z2/Z2_F4_yard_paving.png`를 같이 쓸 생각(같은 마당 판석이라 따로 받지 않음).
- 실행(12-13, 이 폴더): `codex exec --skip-git-repo-check --sandbox workspace-write -C <이 폴더> -i ref1 ... -i ref6 - < PROMPT.md > codex_log.txt`(codex.exe: `%LOCALAPPDATA%\OpenAI\Codex\bin\5449c1f0f26f1f98\`). 구역 2의 실행이 끝난 뒤 하나씩.
- 적용(12-13, 사용자 "바닥 적용해"): 벽 돌(R1087 `PR_CreamAshlar`)과 같은 세계 좌표 그림 셰이더 `ChessFight/WorldTiled`로 재질 셋을 만듦 — `Assets/Art/PawnRushMap/Resources/PR_KS_Floor_<AisleSand · LoftPlanks · YardPaving>.mat`, 그림 `Assets/Art/PawnRushMap/Textures/KS_<...>_Albedo.png` · `_Normal.png`(노멀은 그림 밝기에서 만듦, 세기 0.6).
  | 조각(코드 이름) | 재질 | 그림 한 장 |
  |---|---|---|
  | `KS stall aisle floor` | AisleSand (`Z1_F1`) | 2 m |
  | `KS loft landing` · `KS loft walkway` · `… by a ladder hole` · `KS loft passage to the hay door` | LoftPlanks (`Z1_F3`, 판자가 z 방향 = 통로 따라) | 2 m |
  | `KS forecourt`(입구 마당) | YardPaving (구역 2 `../Z2/Z2_F4_yard_paving.png`) | 3 m |
- 코드: `KnightStablesBuilder.FloorPic(name)`(Resources `PR_KS_Floor_<name>`, 없으면 회색 그대로), `Ground()`에 재질 인자, 위 조각들에 넘김. 상자 · 충돌 · CourseFloor는 그대로. `KnightStablesDressing.Keep`에 `"PR_KS_Floor"` 한 줄 — 걷는 바닥은 모델이 덮지 않음(회색 바닥과 같게). 구역 3도 같은 `FloorPic`을 씀(`PR_KS_Floor_Z3*`). 구역 2는 꾸밈 쪽 `Floors` 표로 따로 적용함.
- 이음매: 2 × 2로 이어 봄 — 모래 · 판자는 눈에 띄는 이음 없음. 판석은 왼쪽 · 오른쪽 끝이 돌 가운데를 잘라 색이 끊겨서, 끝 48 px를 맞은편과 섞어 색을 맞춤(줄눈은 원래 맞음).
- `Z1_F2_stall_straw.png`(마방 짚)는 안 씀: 구역 1에 걷는 마방 바닥이 없고(마방 안은 닫힌 상자), 구멍 아래 건초 더미는 이미 모델(A10)이 덮음.
- 검사(12-13 13:12 ~ 13:13, 테스트 사본, 잠금 규칙 그대로): `-Dressed` 모두 통과 · `-Play` 모두 통과(Play 오류 0), 덮인 회색 상자 1,329 그대로(목록 같음). 사본 사진 `unity_floor_aisle.png` · `unity_floor_loft.png` · `unity_floor_overview.png`. 사용자 Unity 확인 전.
- 바꿈(12-13, R1072, 사용자 "여기 바닥도 극 사실적인 건초 입혀줘"): `KS stall aisle floor`는 이제 `F2`(마방 짚)로 만든 짚 바닥 `PR_KS_Floor_AisleStraw`(4 m, 짙은 황토 금빛) + 그 위 3D 짚 가닥 `Z1_B14_aisle_straw` — `../../Z1_gate_stalls_loft/NOTES.md` §8-6. 모래(`F1`) 재질은 남아 있으나 쓰지 않음.
