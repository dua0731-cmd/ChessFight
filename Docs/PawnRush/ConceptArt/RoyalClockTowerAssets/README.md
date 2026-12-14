# 왕실 시계탑 모델링 에셋 시트 (R1098, 2026-12-14)

사용자: "왕실 시계답 성격이 다른 컨셉아트 5장 가져와" → 5장(`../RoyalClockTowerConcept/CT_A ~ E`) 중 **A 정오 축제**("A로 해서 모든 에셋 시트 받아주고 1층 링 시트는 이걸로 해줘" + 유리 렌즈 진자 그림). 회색 상자 R1060(옛 R1082, `Mid_2-2_RoyalClockTower`)의 길 · 장치에 들어갈 것을 Codex 시트 12장(부품 11 · 재질 1)으로 뽑았다.
형식은 주방 R1097과 같다: 흰 바탕 한 줄, 같은 3/4 시점, 글자 · 숫자 · 불꽃 · 빛나는 유리 · 흔들리는 천 · 꽃 없음(등불은 Unity 코드). 첨부: 형식 `AssetRefs/ref1_sheet_format.webp`, 재질 · 결 `AssetRefs/ref2_CT_A_noon_festival.png`, 진자 렌즈 `AssetRefs/ref3_pendulum_lens.png`(사용자가 준 그림, A03에만). 프롬프트 `AssetRefs/PROMPT_1 ~ 4.md`(+ 공통 `_common.md`, 실제로 보낸 글 `full_*.md`), 기록 `codex_log_*.txt`.

**다시 쓸 수 있는 것(시트에 없음):** 나이트 마구간의 통 `Z1_A08_barrel` · 궤짝 `Z1_A09_crate` · 사다리 `Z1_A11_stall_ladder` · 벽등 `Z3_A10_wall_lantern`(`Assets/Resources/KnightStables/Models/`), 깃발 연무뜰의 안전 그물 `Z2_A13_safety_net`, 초상화 회랑 사다리 `pg_ladder` — 나무 색이 A의 꿀색보다 어두우면 재질만 바꾼다.
**Tripo 권장 면 수(시트 전체, Tripo로 돌릴 때만):** A01 약 45,000 · A02 약 40,000 · A03 약 45,000 · A04 약 50,000 · A05 약 55,000 · A06 약 50,000 · A07 약 45,000 · A08 약 50,000 · A09 약 55,000 · A10 약 60,000 · A11 약 35,000 (T1은 텍스처). 시트의 부품 수와 게임 속 반복 수로, 손질 뒤 목표의 3 ~ 5배.

| 시트 | 비트 | 든 것 (왼쪽부터) |
|---|---|---|
| [CT_A01_tower_walls_roofs](AssetRefs/CT_A01_tower_walls_roofs.png) | 건축 | 창 있는 벽 칸 · 모서리 기둥(금 꼭지) · 흉벽 · 뾰족 종 지붕(지붕창) · 긴 지붕 칸 · 안쪽 벽(나무 틀 · 고리) |
| [CT_A02_floors_stairs_causeways](AssetRefs/CT_A02_floors_stairs_causeways.png) | 건축 · ① · ② | 나무 바닥 · 계단 한 꺾음 · 계단참 · 난간 · 둑길 · 모래 구덩이 테(곧은 · 모서리) |
| [CT_A03_pendulum_weights](AssetRefs/CT_A03_pendulum_weights.png) | ① | 진자 전체(유리 렌즈) · 렌즈 가까이 · 매다는 들보 · 추 · 추 벽 틀 · 추 홈 |
| [CT_A04_winding_drums_crank](AssetRefs/CT_A04_winding_drums_crank.png) | ② | 감는 드럼 · 굴대 받침 · 크랭크 바퀴 · 크랭크 축 · 우물 난간 · 시계공 작업대 |
| [CT_A05_clockwork_gears](AssetRefs/CT_A05_clockwork_gears.png) | 꾸밈 | 가운데 바퀴 · 탈진기 · 타종 톱니 뭉치 · 타종 바퀴 · 태엽 통 |
| [CT_A06_great_bell_frame_louvres](AssetRefs/CT_A06_great_bell_frame_louvres.png) | ③ | 큰 종 · 종틀 · 종틀 들보 · 쇠 덮개 들보 · 덧살 창(열림 · 닫힘) |
| [CT_A07_noon_chime_hammers](AssetRefs/CT_A07_noon_chime_hammers.png) | ④ | 정오 종 · 망치 자루 · 엎어진 자루 · 걸쇠(쇠 · 금) · 줄 들보 · 그물 틀 |
| [CT_A08_dial_hands_ledges](AssetRefs/CT_A08_dial_hands_ledges.png) | ⑤ | 문자판 · 숫자 턱 · 분침 · 분침 삽 · 시침 · 문자판 테 벽 |
| [CT_A09_bridge_gatetower_porch](AssetRefs/CT_A09_bridge_gatetower_porch.png) | ⑥ · 출구 | 다리 칸 · 다리 기둥 · 문루 · 다리 머리 처마 · 출구 문 |
| [CT_A10_clock_tower_people](AssetRefs/CT_A10_clock_tower_people.png) | 사람 | 시계공(비숍) · 바늘 맞추는 이(퀸) · 탈진기 시계공(킹) · 견습생(나이트, 기름통) · 종지기(룩) · 종지기 아이(작은 룩) |
| [CT_A11_clockmaker_props](AssetRefs/CT_A11_clockmaker_props.png) | 꾸밈 | 기름통 · 기름 선반 · 연장 상자 · 톱니 더미 · 태엽 · 태엽 열쇠 · 탁상시계 |
| [CT_T1_material_swatches](AssetRefs/CT_T1_material_swatches.png) | 재질 | 크림 돌 · 꿀색 나무 · 광낸 놋쇠 · 금 · 남색 슬레이트 · 흰 법랑 · 모래 · 그물 · 종 청동 · 호두나무 · 유리 · 상아 |

**그림과 판정이 다른 곳 — 크기 · 비례는 회색 상자(`RoyalClockTowerBuilder`)를 따른다:**
- A02 계단은 진짜 단으로 나왔다 — 게임은 1 : 3(18.4°) 비탈이라 단은 겉모양만.
- A08 분침 삽은 따로 떨어진 조각으로 나왔다 — 분침 끝에 붙인다. 탁상시계(A11)에는 바늘이 있다(숫자는 없음).
- A09 다리 칸이 아치 하나짜리 짧은 다리로 나왔다 — 실제는 폭 8.4 m 다리 판을 이어 깐다.
