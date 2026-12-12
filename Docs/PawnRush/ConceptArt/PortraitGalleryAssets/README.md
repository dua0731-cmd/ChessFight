# 왕실 초상화 회랑 모델링 에셋 시트 (R1083, 2026-12-11)

사용자: "왕실 초상화 회랑 컨셉 아트랑 에셋 시트 전체 받아주고 jy 절차적이 아닌 내가 하는 방식으로 해서 모델링 시작할거야" · "대연회장 때 기물 다시 재사용 하지마". 계획 [`ArtSource/PawnRush/PortraitGalleryModels/PLAN.md`](../../../../ArtSource/PawnRush/PortraitGalleryModels/PLAN.md)의 G0 ~ G8 구역에 들어갈 것을 Codex 시트 14장(부품 13 · 재질 1)으로 뽑았다.
형식은 대연회장 R836과 같다: 흰 바탕 한 줄, 같은 3/4 시점, 글자 · 불꽃 · 빛나는 유리 · 흔들리는 천 없음(등은 빈 등갓 — 빛은 Unity 코드). 첨부: 형식 `ref1_sheet_format.webp`(R836 것), 재질 · 결 [PG_C0](../PortraitGalleryConcept/PG_C0_gallery_mood.png), 시트마다 그 구역의 컨셉 덧칠 셋. 프롬프트 `AssetRefs/PROMPT_1 ~ 4.md`(+ 공통 `_common.md`, 실제로 보낸 글 `full_*.md`), 기록 `codex_log_*.txt`.

**만드는 길:** 대연회장 · 금고실처럼 **부품 하나씩 Blender 스크립트로 정밀하게, 시트 칸과 나란히 비교 사진을 만들어** 같아질 때까지(PLAN 맨 위). 사람(A13)도 새로 — 대연회장 기물 사람(`bh_figures`)은 쓰지 않는다.
**Tripo 권장 면 수(시트 전체, Tripo로 돌릴 때만):** A01 약 45,000 · A02 약 40,000 · A03 약 40,000 · A04 약 35,000 · A05 약 30,000 · A06 약 45,000 · A07 약 35,000 · A08 약 40,000 · A09 약 40,000 · A10 약 45,000 · A11 약 35,000 · A12 약 50,000 · A13 약 60,000 (T1은 텍스처). 시트의 부품 수와 게임 속 반복 수로, 손질 뒤 목표의 3 ~ 5배로 잡았다.

| 시트 | 구역 | 든 것 (왼쪽부터) |
|---|---|---|
| [PG_A01_hall_wall_bays](AssetRefs/PG_A01_hall_wall_bays.png) | G8 | 붉은 천 벽 칸 · 크림 돌 벽기둥 · 현관 아치 · 북쪽 끝 벽(출구 구멍) · 처마 안 모서리 |
| [PG_A02_ceiling_skylight](AssetRefs/PG_A02_ceiling_skylight.png) | G8 | 천창 볼트 칸(쇠 갈비 · 유리) · 천장 가장자리 띠 · 천창 아래 들보 · 처마 띠 · 회랑 바닥 돌 |
| [PG_A03_frames_portraits](AssetRefs/PG_A03_frames_portraits.png) | G0 · G8 · G7 | 큰 · 중간 · 타원 · 좁은 금 액자(기물 왕족 그림) · 빈 액자 뒷면 · 몰딩 단면 |
| [PG_A04_workshop_crates](AssetRefs/PG_A04_workshop_crates.png) | G1 | 그림 궤짝 모듈(손잡이 없음) · 줄 끝 · 대팻밥 더미 · 작업대 · 이젤에 세운 큰 초상화 |
| [PG_A05_carried_frame](AssetRefs/PG_A05_carried_frame.png) | G1 | 나르는 빈 금 액자(정면 · 옆) · 손잡이 쇠 · 받침 덧대 |
| [PG_A06_portrait_door](AssetRefs/PG_A06_portrait_door.png) | G2 | 네 날개 회전 초상화 문 · 날개 하나 · 축 기둥 · 벽감 아치 · 작은 종 |
| [PG_A07_servants_passage](AssetRefs/PG_A07_servants_passage.png) | G2 | 하인 통로 벽 모듈 · 나무 계단 · 사다리 · 눈구멍 초상화 뒷면 · 낮은 문 |
| [PG_A08_scaffold_seesaw](AssetRefs/PG_A08_scaffold_seesaw.png) | G3 | 비계탑 · 시소 판자 · 고정 판 · 물감통 둘과 긴 붓 · 팔레트와 걸상 |
| [PG_A09_picture_store_racks](AssetRefs/PG_A09_picture_store_racks.png) | G4 | 철망판(정면 · 옆) · 천장 레일 · 갈고리 장대 · 14 m 단 앞면 |
| [PG_A10_frame_beam](AssetRefs/PG_A10_frame_beam.png) | G5 | 쇠 들보 칸 · 발판 · 사슬 갈고리 · 새 왕의 초상화 · 위층 창 |
| [PG_A11_skylight_louvers](AssetRefs/PG_A11_skylight_louvers.png) | G6 | 덧살 하나 · 덧살 여섯 틀 · 손잡이 기계 · 통로 문턱 · 돌 턱 |
| [PG_A12_portrait_rooms_exit](AssetRefs/PG_A12_portrait_rooms_exit.png) | G7 | 칸막이(그림 둘) · 열린 숨은 문 · 찢긴 캔버스 · 뚜껑문 · 발코니 난간 · 기마 초상화 |
| [PG_A13_gallery_people](AssetRefs/PG_A13_gallery_people.png) | G0 공통 몸 · 전 구역 | 액자 일꾼(룩) · 일꾼(나이트) · 회랑지기(흑 비숍, 빈 등) · 복원가(비숍, 물감통) · 창고지기(흑 룩, 장대) · 하인(흑 나이트, 만 그림) |
| [PG_T1_material_swatches](AssetRefs/PG_T1_material_swatches.png) | G0 | 붉은 천 · 크림 돌 · 호두나무 · 꿀색 나무 · 금 문양 · 쇠 · 쇠 그물 · 회반죽 · 바닥 돌 · 카펫 · 상아 · 흑단 |

**볼 것 — 그림이 컨셉 · 판정과 다른 곳:**
- **A13 사람:** 룩 · 나이트 · 비숍 '모자'를 쓴 **사람 얼굴(머리카락 · 눈)** 로 나왔다. 컨셉 C0 · C1의 사람은 기물 몸에 둥근 얼굴이다 — 어느 쪽으로 만들지 사용자가 정한다(다시 뽑을 수 있다). 나이트 둘은 말 머리 그대로.
- **A06 문 날개 · A03 일부 그림:** 캔버스 속 왕 · 왕비가 사람으로 그려졌다(컨셉의 초상화는 기물 왕족). 캔버스는 G0 아틀라스로 따로 그리니 모델 모양에는 상관없다.
- A05 나르는 액자는 크기 · 구멍이 판정대로(가로 3.6 × 1.6 m, 구멍 0.18 ~ 1.48 m) — 그림 비례가 다르면 판정을 따른다.
- A08 시소 판자 · A10 발판 · A11 덧살: 길이 · 폭 · 두께는 빌더 수치, 난간 없음.
- A12 숨은 문과 찢기는 캔버스는 닫혀 있을 때 **모델 · 재질이 똑같아야** 한다(열림 · 찢김은 상태 모델).

> **R1091(클라우드 세션, 12-12)의 애셋 · 규칙 나누기 표는 [`README_R1091_procedural.md`](README_R1091_procedural.md)로 옮겼다.** JY 절차적 순서(AI 3D + 규칙)용 계획이라, 사용자가 고른 방식(부품별 Blender 정밀 모델링, R1083 · R1094)과 다르다. 지금 회랑 모델링은 이 README와 `ArtSource/PawnRush/PortraitGalleryModels/PLAN.md`를 따른다.
