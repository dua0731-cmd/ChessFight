# R1000 · 다이얼 망치의 시계판 → 금고 다이얼 컨셉 시트 3장 (2026-12-04)

사용자(다이얼 확대 사진과 함께): "여기를 금고실 같은 걸로 모델링 하려는데 코덱스한테 컨셉 시트 3장 받아와".

바꿀 대상: 금고실 다리 옆 다이얼 망치(V04)의 큰 원판 — 지름 7 m · 두께 0.8 m(`RoyalVaultRules.DialDiameter` · `DialThick`), 가운데 축과 함께 늘 돈다(`Models/Bridge/rv_hammer` 안, 충돌체 없음, 게임에 2개). 지금 모양은 R960 시트 `RV_A04`의 두 번째 물건(남색 시계판).

| 시트 | 방향 | 생김새 |
|---|---|---|
| `AssetRefs/RV_D1_combination_dial.png` | 금고 번호 다이얼 | 촘촘한 홈이 파인 금 테두리, 에메랄드 녹색 판에 금 눈금(1/4마다 마름모), 가운데 방사 홈이 있는 둥근 금 손잡이 + 왕관 |
| `AssetRefs/RV_D2_vault_door_wheel.png` | 둥근 금고문 + 핸들 바퀴 | 녹색 강철 원판, 테두리 안쪽 금 잠금 볼트 고리, 리벳 띠 두 줄, 여섯 살 금 핸들 바퀴(끝이 둥근 손잡이), 왕관 허브 |
| `AssetRefs/RV_D3_treasury_gear_lock.png` | 톱니 · 보석 잠금 장치 | 금 톱니 바깥 테, 남색 고리에 루비 · 에메랄드 · 다이아 12개, 녹색 눈금 고리, 가운데 금 꽃잎 장식 + 왕관 |

각 시트는 같은 다이얼의 정면 · 3/4 · 옆면(축 꽂힌 허브)이다. 흰 배경 · 글자 · 숫자 없음(R960 형식).

**Tripo 권장 면 수: 시트마다 약 50,000** — 다이얼 하나가 늘 돌고 다리 위에서 가까이 보이며 게임에 2개. 줄인 뒤 LOD0 약 15,000.

코덱스가 스스로 밝힌 차이: D1 옆면은 목표 비율(지름 : 두께 약 9 : 1)보다 조금 두껍게, D2는 정면의 볼트 수가 16개보다 많고 옆면 배치가 조금 다르다. 모델링 때 두께는 0.8 m에 맞춘다.

파일: 요청문 `AssetRefs/PROMPT.md`, 코덱스 기록 `AssetRefs/codex_log.txt`. 참고 그림은 R960(seoungtest 커밋 3ed26f780)의 `ref1_sheet_format.webp` · `ref2` · `ref3` · `RV_A04`를 Git LFS에서 꺼냈고, 금고실 컨셉 `ref_vault_concept.webp`, 사용자가 보낸 게임 속 다이얼 `ref_current_dial.png`를 같이 넣었다. `ref6_layout_bridge_climb.png`는 꺼냈지만 보내지 않았다.

**R1001 (2026-12-04):** 사용자가 D2를 골랐다("D2로 블렌더에서 너가 똑같아 질 때까지 작업해 왕관 장식은 지워주고"). Tripo 없이 블렌더 스크립트 `ArtSource/PawnRush/RoyalVaultModels/rv_d2_vault_dial_model.py`로 만들어 `rv_hammer.fbx`에 넣었다(왕관 없음). [금고실 문서 §18](../../PAWN_RUSH_ROYAL_VAULT.md).
