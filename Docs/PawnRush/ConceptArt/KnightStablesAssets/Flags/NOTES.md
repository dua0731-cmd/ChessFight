# 나이트 마구간 깃발 천 디자인 (R1072, 12-13)

- 사용자 "깃발 코덱스에 요청해서 모델링". 구역 2가 마구간 전체 몫을 한 번에 받음. 정면 평면 천만, 흰 배경(쓸 때 흰 테두리 잘라냄), 글자 없음.
- 첨부: `ref1_KSX_6_bridge.png` · `ref2_KSX_3_training_ring.png`(시트 사본), `ref3_crop_banner.png` · `ref4_crop_pennant.png`(KSX_6 확대), `ref5_style_sheet.jpg`.

| 그림 | 종류 | 빌더 조각 | 구역 |
|---|---|---|---|
| `Z_FLAG_1_wall_banner.png` | 벽 휘장: 크림 · 금 테두리 · 금 왕관, V자 끝 | `Banner()` "KS banner" | 1(통로 끝 둘), 3(다리 벽 · 문루 · 문루 탑 · 북쪽 끝 마당 벽) |
| `Z_FLAG_2_tower_pennant.png` | 금빛 삼각기 | "KS gatehouse tower pennant" | 3 |
| `Z_FLAG_3_trainer_flag.png` | 조련사 신호 깃발: 무늬 없는 크림 · 금 테두리 | "KS trainer's flag N/S k" | 2(모델 `Z2_R18_trainer_flag_cloth`) |

- 천 흔들림은 Unity 코드 몫 — 천 시뮬레이션을 굽지 않음. 조련사 깃발의 경고 빨강은 코드 천이 그대로 맡음.
- 실행: `codex exec --skip-git-repo-check --sandbox workspace-write -C <이 폴더> -i ref1 … -i ref5 - < PROMPT.md > codex_log.txt`, 12-13 14:06 ~ 14:12.
