# 나이트 마구간 구역 3 — 사람 모델링 시트 (R1095, 12-13)

- 왜: 사용자 "남은 블록아웃으로 된 회색박스나 모델링 할 거 있으면 코덱스에 모델링 시트 요청해주고 바닥 재질 코덱스에 요청해서 받아와".
- 구역 3에 남은 회색 상자 가운데 모델이 필요한 것은 사람 셋뿐: `KS groom`(탑 위, (37.9, 11.5, 83.2)) · `KS horse master` 둘(다리 끝 문틀 옆, x 6.9). 몸 원기둥 0.5 × 0.9 + 머리 공 0.38, 키 약 1.3 m, 판정 없음. 나머지 회색(경고 · 표시 재질, 끈 · 말 귀 빨간 신호, 화살 구멍 그림자, 걷는 바닥, 깃발 천)은 시트 대상이 아님.
- 재사용 확인: 깃발 연무뜰 사람(`Assets/Resources/FlagDrillYard/Models/`: 신병 · 깃발 올리는 사람 · 교관 · 근위병 · 장교 · 고수 · 나팔수)은 모두 군복 차림 군인이라 마부 · 말 주인과 겹치지 않음. 미니게임(`Assets/Resources/PawnRushMiniGames/*`)의 사람은 무도회 춤꾼(F) · 체스 인형(J)뿐. → 시트로 새로 받음. 화풍만 깃발 연무뜰 사람 시트(`ref2_people_style.jpg`)를 따름.
- 첨부: `ref1_asset_sheet_format.jpg`(마구간 애셋 시트 — 형식), `ref2_people_style.jpg`(깃발 연무뜰 33개 시트 — 사람 화풍), `ref3_style_sheet.jpg`, `ref4_KSX_6_bridge.png`, `ref5_crop_gate_frame.png`(KSX_6 문틀 확대).
- 결과: `Z3_R1095_sheet_people.png`(1536 × 1024) — 왼쪽부터 마부(가죽 앞치마, 두 손을 앞으로), 말 주인 1(갈색 모자 · 긴 외투 · 겨자색 조끼, 손을 허리 뒤 대신 허리에 얹음), 말 주인 2(녹색 승마 재킷 · 크림 바지 · 긴 장화, 손 허리).
- **Tripo 권장 면 수: 시트 전체 약 15,000** (사람 셋 × 약 5,000 — 키 1.3 m의 판정 없는 작은 장식 인물, 몇 m 밖에서 보임; 팔다리 이음매와 옷 경계만 읽히면 충분).
- 실행: `codex exec --skip-git-repo-check --sandbox workspace-write -C <이 폴더> -i ref1… -i ref5… - < PROMPT.md > codex_log.txt`, 12-13 12:57 ~ 12:59.
- 다음: 사용자가 Tripo로 FBX를 만들어 보내면 `Models/Z3/`에 넣고 `KS groom` · `KS horse master` 자리에 놓음(아직 안 함).
