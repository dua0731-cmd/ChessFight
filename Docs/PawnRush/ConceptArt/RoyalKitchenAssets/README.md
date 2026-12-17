# 왕궁 주방 모델링 에셋 시트 (R1097, 2026-12-13)

사용자: "왕궁 주방을 모델링을 시작할건데 성격이 다른 컨셉아트 4장 뽑아줘" → 4장(`../RoyalKitchenConcept/RK_A ~ D`, 덤 C2 · D2) 중 **C 오래된 지하 저장고 주방**("C로 해서 모든 에셋 시트 가져와"). 회색 상자 R1060(옛 R1069, `Mid_2-5_RoyalKitchen`)의 길 · 장치에 들어갈 것을 Codex 시트 11장(부품 10 · 재질 1)으로 뽑았다.
형식은 초상화 회랑 R1083과 같다: 흰 바탕 한 줄, 같은 3/4 시점, 글자 · 불꽃 · 김 · 연기 · 빛나는 유리 · 흔들리는 천 없음(화덕 · 화구 · 도랑은 빈 채 — 불과 김은 Unity 코드). 첨부: 형식 `AssetRefs/ref1_sheet_format.webp`, 재질 · 결 `AssetRefs/ref2_RK_C_old_cellar.png`. 프롬프트 `AssetRefs/PROMPT_1 ~ 4.md`(+ 공통 `_common.md`, 실제로 보낸 글 `full_*.md`), 기록 `codex_log_*.txt`.

**다시 쓰는 것(시트에 없음):** 나이트 마구간의 통 `Z1_A08_barrel` · 궤짝 `Z1_A09_crate` · 벽등 `Z3_A10_wall_lantern`(`Assets/Resources/KnightStables/Models/`) — C안과 같은 참나무 · 쇠 재질.
**Tripo 권장 면 수(시트 전체, Tripo로 돌릴 때만):** A01 약 45,000 · A02 약 40,000 · A03 약 40,000 · A04 약 50,000 · A05 약 50,000 · A06 약 50,000 · A07 약 55,000 · A08 약 45,000 · A09 약 40,000 · A10 약 60,000 (T1은 텍스처). 시트의 부품 수와 게임 속 반복 수로, 손질 뒤 목표의 3 ~ 5배.

| 시트 | 비트 | 든 것 (왼쪽부터) |
|---|---|---|
| [RK_A01_cellar_walls_arches](AssetRefs/RK_A01_cellar_walls_arches.png) | 건축 | 벽 칸(돌 아래 · 벽돌 위 · 쇠창살 창) · 쇠띠 두른 둥근 돌기둥 · 벽돌 아치 · 열린 참나무 문의 출구 아치 · 안 모서리 |
| [RK_A02_floor_vault_rails](AssetRefs/RK_A02_floor_vault_rails.png) | 건축 · 회랑 | 벽돌 볼트 천장 칸 · 판석 바닥(배수구) · 회랑 난간 · 회랑 바닥 앞단 · 돌계단 · 배식대 아래 회벽 |
| [RK_A03_dresser_plate_racks](AssetRefs/RK_A03_dresser_plate_racks.png) | ① | 그릇장 단(접시 두 줄) · 옆판 · 틈 뚫린 칸 앞판(찻잔) · 접시 · 젖은 접시 한 움큼 · 누운 접시 |
| [RK_A04_steamer_drums_sink](AssetRefs/RK_A04_steamer_drums_sink.png) | ② | 양끝 트인 찜통 몸통 · 받침틀(난간 · 굴대) · 크랭크 · 긴 솔 · 돌 개수대 |
| [RK_A05_pump_counter_knife](AssetRefs/RK_A05_pump_counter_knife.png) | ②→③ · ③ | 펌프(손잡이 · 고리) · 물관 · 꺾인 관 · 작업대 모듈 · 양념 선반 · 도마 · 대파 그릇 · 큰 칼 |
| [RK_A06_boards_trench_burners](AssetRefs/RK_A06_boards_trench_burners.png) | ③→④ · ④ | 나르는 도마 · 아궁이 도랑 · 화구 단 · 팬 · 국솥(뚜껑) · 쇠 난간 |
| [RK_A07_hearth_mantel_roasts](AssetRefs/RK_A07_hearth_mantel_roasts.png) | ⑤ · 땔감 | 큰 화덕 · 꼬치걸이 칸 · 통구이 · 뒤집힌 통구이(허연 밑면) · 꼬치 크랭크 · 땔감 계단 |
| [RK_A08_pot_stair_serving](AssetRefs/RK_A08_pot_stair_serving.png) | ⑥ · 출구 | 엎은 냄비 · 냄비 계단 · 배식대 · 배식 승강기 · 배식대 앞단 난간 · 덮개 접시 |
| [RK_A09_kitchen_props](AssetRefs/RK_A09_kitchen_props.png) | 꾸밈 | 햄 걸이 · 마늘 · 말린 풀 · 밀가루 자루 · 채소 바구니 · 빵 바구니 · 나무 들통 · 구리 냄비 걸이 · 냄비 선반 |
| [RK_A10_kitchen_cooks](AssetRefs/RK_A10_kitchen_cooks.png) | 요리사 | 설거지(룩) · 솥 닦기(나이트) · 펌프(룩) · 칼잡이(비숍) · 소스(퀸) · 화덕지기(킹, 가죽 앞치마) |
| [RK_T1_material_swatches](AssetRefs/RK_T1_material_swatches.png) | 재질 | 벽돌 · 거친 돌 · 판석 · 그을린 돌 · 참나무 · 쇠 · 구리 · 놋쇠 · 회반죽 · 젖은 돌 · 금테 흰 도자 · 상아 |

**그림과 판정이 다른 곳 — 크기 · 비례는 회색 상자(`RoyalKitchenBuilder`)를 따른다:**
- A05 펌프 손잡이가 짧다(판정 5.2 m, 고리 폭 3 m). 도마는 한 토막으로 나왔다 — 작업대 위 폭 2.6 m 줄로 이어 깐다.
- A06 팬 손잡이가 짧다(판정은 도랑 위로 소스 담당까지). 화구 단은 상자로 나왔다 — 띠 4 m · 높이 7.4 m 모듈로.
- A07 화덕이 작은 벽난로로 나왔다 — 실제는 북쪽 벽 58 m 길이의 맨틀(깊이 4 m, 11.8 m)과 꼬치 칸 다섯. 꼬치걸이 · 통구이 · 뒤집힌 통구이는 그대로 쓸 수 있다.
- A08 냄비 계단은 옆으로 비스듬히 쌓였다 — 판정은 0.55 m × 여덟, 디딤 1.25 m, 폭 4 m.
- A10 요리사는 몸이 모두 같은 원통이다(머리만 기물). 컨셉 C도 같다. 키 약 9 m.
