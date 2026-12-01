# R967 감정표현 — 사본 Unity 점검 (2026-12-01)

AI가 프로젝트 사본(`C:\Users\dua07\AppData\Local\Temp\cf967`, 배치 · 그래픽 켬)에서 연습장 자동 점검 `PracticeYardValidation.RunBatch`를 돌린 결과다. **사람이 Unity · Steam에서 본 것이 아니다.** 키는 누르지 않았다 — 에디터의 Ctrl+숫자 넘김(`EmoteKeys.EditorPress`)과 폰의 명령(`CharacterCommand.Emote`)이 대신했다. 온라인은 가짜 통신(`FakeCarrier`, 두 번째 플레이어 번호 2000)으로 PC 한 대에서 봤다 — Steam 두 PC · 폰 러쉬 경기의 온라인은 보지 않았다.

결과: **Practice yard result: PASS**, 129 PASS · FAIL 0, Play 중 오류 0(`P9`). 감정표현 단계(이름은 커밋 전에 EM · EMN으로 바꿈 — 돌린 판에서는 E · EN):

| # | 본 것 | 결과 |
|---|---|---|
| EM1 | Ctrl+2(에디터 넘김)가 폰의 키에 칸 2로 들어온다, 그 프레임의 모든 읽기에 한 번씩 | 2, 2 |
| EM2 | 다음 프레임에는 없고, 마우스를 쓰는 창이 떠 있으면 안 들어온다 | 0, 0 |
| EM3 | 막혔던 키가 나중에 들어오지 않는다 | 0 |
| EM4 | 기물마다 Ctrl+n으로 재생 — 폰 다섯 키 모두, 룩 · 비숍 · 나이트 · 퀸은 기본 · 분노 | 13 / 13, 시작 13, 순간 13 |
| EM5 | 그동안 폰은 서 있던 자리 그대로(그림만 움직임) | 0 m |
| EM6 | 킹은 감정표현이 없어 아무것도 안 나옴 | 순간 0 |
| EM7 | 춤(기쁨)은 한 바퀴(2.4초)가 지나도 계속, 그동안 폰 자신의 그림은 숨김 | 춤 중 · 숨김 |
| EM8 | 움직이면(1.5 m 옮김) 끝나고 폰이 다시 그려짐 | 끝남 |
| EM9 | 그 폰의 다른 순간(점프)이 오면 끝남 | 끝남 |
| EMN1 | 다른 플레이어의 요청(도발 키): 연습장을 돌리는 이 PC가 그 폰에 재생하고 그 PC에 확실하게 알림 | 주먹 불끈, 알림 1 |
| EMN2 | 이 PC의 감정표현(기본 키)도 다른 PC에 알림 | 한 칸 행진, 알림 1 |
| EMN3 | 다른 플레이어가 걸어가면 그 감정표현이 끝남 | 끝남 |
| EMN4 | 다른 PC가 돌릴 때: 그 PC가 알린 감정표현이 이 PC의 폰(패킷으로 그려지는)에 재생 | 깡충깡충 춤 |
| EMN5 | 다른 PC가 돌릴 때: 이 PC의 키는 그 PC에 요청으로(확실하게) | 요청 1 |

그림(1280 × 720, 감정표현을 시작하고 0.6초 뒤): `80_pawn_ctrl5_tantrum` · `80_pawn_ctrl3_hop_dance` · `81_rook_ctrl5_bombard` · `82_bishop_ctrl5_bolt` · `83_knight_ctrl5_fury` · `85_queen_ctrl5_wrath`(승격한 기물 — 연습장 폰에 `SetPiece`) · `87_online_other_player_fist_pump`(오른쪽이 다른 플레이어의 폰) · `88_online_told_by_host_hop_dance`(다른 PC가 돌릴 때 이 PC의 폰).

다시 돌리기: 사본을 만들고(`Tools/Run-PracticeYard.ps1`, 또는 메모리의 robocopy 방법) `-executeMethod ChessFight.RagdollLab.Editor.PracticeYardValidation.RunBatch`. 결과는 사본의 `Logs/PracticeYardValidation/yard.txt`.
