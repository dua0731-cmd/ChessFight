# 왕실 초상화 회랑 컨셉 아트 (R1083, 2026-12-11)

사용자: "왕실 초상화 회랑 컨셉 아트랑 에셋 시트 전체 받아주고 … 모델링 시작할거야". 모델링 계획 [`ArtSource/PawnRush/PortraitGalleryModels/PLAN.md`](../../../../ArtSource/PawnRush/PortraitGalleryModels/PLAN.md)의 목표 그림이다. 모두 Codex 그림 생성(`codex exec`, 그림만).

- **PG_C0 분위기** — 회랑의 아트 방향(배치는 아님): 진홍 천 벽 · 크림 돌 벽기둥 · 호두나무 징두리 · 살롱식 금 액자 초상화(기물 왕족) · 유리 천창과 나무 덧살 · 꿀색 나무 궤짝 · 비계 · 쇠 들보 · 기물 일꾼(비숍 · 룩 · 나이트, 폰 아님). 화풍 시트(`ref1_style_sheet.jpg`, 연무뜰 · 마구간과 같은 것)와 궁의 실내 결(`ref2_palace_interior.webp` = 대연회장 R787 컨셉)을 붙임. 프롬프트 `PROMPT_0_mood.md`.
- **PG_C1 ~ C9 회색 상자 덧칠** — R1068 회색 상자 사진(`gb_*.png`, `Tools/Run-PortraitGallery.ps1`이 찍은 16장 가운데 9장)을 같은 카메라로 덧칠, C0의 재질로. 프롬프트 `_common_zone.md` + `PROMPT_1_floor.md` · `PROMPT_2_middle.md` · `PROMPT_3_top.md`(실제로 보낸 글 `full_*.md`), 기록 `codex_log_*.txt`.

| 그림 | 회색 상자 | 구역 |
|---|---|---|
| [PG_C0 분위기](PG_C0_gallery_mood.png) | — | 전체(아트 방향) |
| [PG_C1 작업장 · 빈 액자](PG_C1_workshop_frames.png) | gb_02 | G1 |
| [PG_C2 빙글 도는 초상화 문](PG_C2_portrait_door.png) | gb_04 | G2 |
| [PG_C3 회랑지기 · 눈구멍 초상화](PG_C3_servants_stair_eyes.png) | gb_06 | G2 · G8 |
| [PG_C4 시소 비계](PG_C4_scaffold_seesaw.png) | gb_07 | G3 |
| [PG_C5 그림 창고 철망](PG_C5_picture_store_racks.png) | gb_09 | G4 |
| [PG_C6 액자 들보](PG_C6_frame_beam.png) | gb_10 | G5 |
| [PG_C7 천창 덧살](PG_C7_skylight_louvers.png) | gb_12 | G6 |
| [PG_C8 그림방](PG_C8_portrait_rooms.png) | gb_14 | G7 |
| [PG_C9 기마 초상화 출구](PG_C9_equestrian_exit.png) | gb_16 | G7 |

**배치는 회색 상자가 기준, 재질 · 색 · 사람 모습은 그림이 기준.** 그림이 회색 상자와 다른 곳(본 것 · Codex가 스스로 적은 것):
- C1: 궤짝 줄 옆에 회색 상자에 없는 나무 난간(공 머리 기둥)이 생겼다 — 만들지 않는다. 나르는 액자가 세로로 작게 그려졌다 — 게임은 가로 3.6 × 1.6 m(구멍 0.18 ~ 1.48 m).
- C4: 복원가가 한 명 더 그려졌다(게임은 한 명). C5: 창고 통로에 붉은 벽 · 액자가 들어갔다(벽 속은 회반죽 — PLAN 2-2). C6: 일꾼 · 초상화 자리가 회색 상자와 다르다.
- C8: 숨은 문 하나가 열린 모습(누가 지나간 뒤의 상태). 두 그림은 닫혀 있을 때 똑같아야 한다.
- C7 · C8 · C9: Codex가 화면을 1536 × 1024로 맞추며 회색 상자와 가로세로 비율이 조금 다르다.

PNG는 저장소의 다른 컨셉 폴더처럼 이 폴더에 둔다(커밋은 사용자 말이 있을 때 — 게임 파일만 커밋하는 규칙이라 보통 커밋하지 않는다).
