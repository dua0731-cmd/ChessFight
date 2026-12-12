# 나이트 마구간 돌 벽 — 돌 표면 그림 (R1087)

- 왜: 사용자 "시트는 뭔가 진짜 돌 같은 느낌인데 이건 왤케 달라 보여" → "응, Codex로 해". 수식만으로 그린 벽 텍스처(`ArtSource/PawnRush/KnightStables/Rules/wall_texture.py`)는 면이 매끈하고 한 면 안의 색이 단조로워 비누 · 찰흙처럼 보임. 시트(KSX_1)의 돌은 정으로 쪼은 작은 면, 모래알 결, 여러 색 얼룩, 조금 깨진 모서리를 가짐.
- 그래서 돌 **면**만 이미지 AI(Codex 내장 이미지 도구, 컨셉 그림과 같은 방식)로 그리고, 블록 배치 · 크기 · 줄눈 · 모서리 · 칠한 빛은 코드가 정확히 맞춤. `wall_texture.py`가 `WS_1_stone_face.png`를 이어지게 다듬어 블록마다 다른 자리 · 방향으로 입히고, 그 밝기에서 쪼은 면의 높낮이(노멀)를 뽑음.
- 첨부: `ref1_KSX_1_stall_aisle.png`(시트 사본), `ref2_sheet_stone_closeup.png`(시트의 갓돌 · 끝벽 확대 두 장), `ref3_style_sheet.jpg`(화풍 시트).
- 결과: `WS_1_stone_face.png`(돌 면, 1 m 정사각, 그림자 없는 빛), `WS_2_wall_swatch.png`(같은 돌로 쌓은 벽 정면 — 모서리 · 줄눈 참고용, 게임에는 안 씀).

## 실행

- `codex exec -s workspace-write < PROMPT.md > codex_log.txt`(이 폴더에서), 12-12.

## 쓴 방식 (12-12)

- WS_1(면 무늬)을 블록마다 입힌 판(`wall_texture.py`의 `DETAIL`): 밝기로 뽑은 높낮이가 '갈라진 껍질'처럼 보여 안 씀.
- **WS_2를 씀** — `ArtSource/PawnRush/KnightStables/Rules/wall_from_swatch.py`: 다섯 켜(0.6 m = 249 px)를 줄눈 한가운데서 잘라 블록 20개, 4.8 × 2.4 m 한 장에 무작위 엇갈림으로 다시 놓음(켜끼리 세로 줄눈 0.15 m 이상 떨어짐, 블록마다 밝기 · 색 ±3.5 %, 줄눈 가운데 50 % 밝힘, 채도 ×0.85, 노멀은 밝기로). 통째로 이어 붙이면 3 m마다 세로 줄눈이 한 줄로 이어짐(그림 끝이 모두 블록 끝이라).
- WS_2는 켜 둘이 번갈아 같은 줄눈 자리(353 · 620 · 973 / 196 · 584 · 1010 px) — 다시 놓아야 하는 까닭.
- 비교: `ArtSource/PawnRush/KnightStables/Rules/wall_texture_lit_preview.png`(Blender, Unity 아님).
