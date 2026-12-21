# 브랜치 정리 R1130 (2026-12-21)

메인 기획자(12-21): "지금 여러 스레드에서 작업한 내용들이 각각의 다른 브런치로 나뉘어져있는데, 메인브런치 하나로 통합시켜줘. 그리고 최근 한 달 내에 안쓰는 브런치들은 내용 확인 후 구 버전이면 전부 없애줘."

## 1. main에 합친 것

| 브랜치 | 내용 | 끝 커밋 |
|---|---|---|
| `claude/project-thread-pxgh1w` | R1126 옷방 네 군데 · 국왕 집무실 안 A 회색 상자 · 장소 빛 주변광 고침 | `63a1ade7` |
| `claude/project-thread-qtqs0s` | R1127 폰 러쉬 따라가는 카메라 ① ~ ④(동그란 창 포함) | `41b2dc25` |

충돌은 문서 네 개(HANDOFF · REQUIREMENTS · VALIDATION · PITFALLS)의 맨 위 기록뿐 — 둘 다 살림. 카메라 쪽 PITFALLS 번호는 §165(§164는 R1126 주변광).

## 2. 남긴 것 (지금 쓰는 중이거나 main에 없는 내용)

| 브랜치 | 까닭 |
|---|---|
| `main` | 작업 브랜치 |
| `seoungtest` | main과 같음(12-20). 승규 님 PC가 GitHub Desktop으로 올리는 브랜치라 남김 |
| `bot-cloud` | 봇 실험 파이프라인이 오늘(12-21)도 올림(커밋 215개, 결과 · 실행 대기열 문서). 쓰는 중 |
| `JY-UI_v0.5` | 팀원이 오늘(12-21) 올린 R1128 방장 봇 비용 · R1129 PC 로비 개편 시안. 쓰는 중 |
| `pr/2` | 진호 님 포크 동기화(12-06). **체스 타이머 미니게임(`ChessTimerMinigame*` · `ChessWirePuzzle` · `SteamChessTimerLink`)이 main에 없음** — 메인 기획자 결정 대기 |

## 3. 지우는 것 — main에 이미 모두 들어 있음 (main에 없는 커밋 0개)

| 브랜치 | 끝 커밋 | 마지막 날 |
|---|---|---|
| `JY-audience-hall` | `ade3444a` | 2026-11-22 |
| `JY-chessboxing_testgame` | `82d8aa29` | 2026-10-25 |
| `JY-ending-throne-hall` | `ca440c64` | 2026-12-06 |
| `JY-gfx` | `49a0d2a7` | 2026-11-24 |
| `JY-gfx-rollback-12.4-restore` | `1ec5202a` | 2026-12-04 |
| `JY-kingrush` | `12772fe8` | 2026-10-06 |
| `JY-pawnrush-fun-test` | `dc1eb5f6` | 2026-12-06 |
| `JY-piece-rig` | `4dce1a40` | 2026-11-15 |
| `JY-skill-lab` | `a491622e` | 2026-11-23 |
| `JY-skill-test-1127` | `01878c10` | 2026-11-27 |
| `JY-skill-test-mode` | `01878c10` | 2026-11-27 |
| `JY-sword-rework` | `2a7af4ec` | 2026-12-06 |
| `JY-sword-rework-next` | `968c1f7a` | 2026-12-06 |
| `claude/adoring-lamport-7l6uib` | `4ec62ec4` | 2026-10-21 |
| `claude/eloquent-feynman-gg0gn8` | `c289a817` | 2026-10-10 |
| `claude/eloquent-ptolemy-bhtpfr` | `b4f2024c` | 2026-10-30 |
| `claude/festive-franklin-vf6lyh` | `4f30cb05` | 2026-10-31 |
| `claude/keen-ride-3dhpje` | `9a3ae16b` | 2026-11-26 |
| `claude/magical-keller-xbcr9q` | `af9cc62c` | 2026-10-24 |
| `claude/nifty-tesla-8212va` | `469c5424` | 2026-11-05 |
| `claude/project-thread-3u1pxo` | `1056d726` | 2026-12-16 |
| `claude/project-thread-e5sx7i` | `22f89c81` | 2026-12-16 |
| `claude/project-thread-e7rju3` | `dc4ba865` | 2026-12-09 |
| `claude/project-thread-pxgh1w` | `63a1ade7` | 2026-12-21 |
| `claude/project-thread-qtqs0s` | `41b2dc25` | 2026-12-21 |
| `claude/upbeat-mendel-j2a14x` | `25baf458` | 2026-11-01 |
| `skill-clips-wip` | `22cb0b3f` | 2026-10-27 |
| `skill-network-test` | `77b58bf5` | 2026-10-30 |
| `urp-conversion` | `62552dfb` | 2026-10-22 |

## 4. 지우는 것 — main에 없는 커밋이 있으나 옛 판 (되살릴 때 쓰는 커밋 번호)

| 브랜치 | 끝 커밋(전체) | 마지막 날 | 왜 옛 판인가 |
|---|---|---|---|
| `12.9-test` | `9e89b45b04ea14d7ef26101b63c5b4d80baf5bf1` (main에 없는 커밋 4개) | 2026-12-09 | 12-09 팀 QA 13 ~ 24(R1044/R1045). 코드는 12-10 R1051에서 main에 옮겨짐 |
| `JY-pieces` | `c5da398c20047fdb835eb36839dfa6b7d70bd17d` (main에 없는 커밋 5개) | 2026-09-27 | 09-27 퀸 오브 더 힐 · 기물 능력 첫 판(옛 폴더 `Assets/ChessFight/`) |
| `JY-ragdoll-v4` | `ed7371861777cfa06a0d376e58ea05e1356ef3e3` (main에 없는 커밋 3개) | 2026-11-15 | 11-15 조작감 v4 1단계(양발 달리기 곡선) · 기물 모델. 이후 main의 움직임 · 기물 모델이 대신함 |
| `JY-ragdoll_v2` | `53cc5a8d39f2be662e4ed888f0c522e23c3f254a` (main에 없는 커밋 5개) | 2026-10-15 | 10-15 옛 킹러시 맵 · 장애물 구역(R497 폴더 정리 전 구조) |
| `claude/bold-johnson-8ez95n` | `1ebc9cb0c87976f0391196b323bef6db31ea0e3b` (main에 없는 커밋 3개) | 2026-11-03 | 11-03 R153 ~ R155 초반 광장 · 해자 도개교 구간(이후 코스 계획이 바뀌어 안 씀) |
| `claude/project-thread-hg2kun` | `9cc3ecbfafacb2e2aee51826912d10028d752201` (main에 없는 커밋 6개) | 2026-12-09 | 같은 QA 커밋 + 문서 한 줄(열린 PR #4의 머리). R1051에서 main에 옮겨짐 |
| `claude/zealous-dijkstra-nlk3io` | `c1b4bfb5a252732a944599623d103c4af35401cc` (main에 없는 커밋 1개) | 2026-11-30 | R962 왕실 옷방 설계서 v0.1. 그 파일은 main에 옮겨진 뒤 여러 번 고쳐짐 |
| `claude/zen-fermi-ozuon8` | `aa81bdc6cc0eaa7c95a7b0c5a212a180770d287b` (main에 없는 커밋 13개) | 2026-10-30 | 10-30 R238 ~ R254 엔드게임 조사 · 옛 seoungtest 씬 회색 상자 |
| `fix/hook-wire-check` | `34aa980dd13f31c5c05e5c6d2c8d37e399c8afb2` (main에 없는 커밋 1개) | 2026-11-10 | 11-10 R532 잡기 줄 시험의 그림 위치(랩 자동 시험만) |

되살리기: 지운 뒤에도 이 커밋 번호로 `git push origin <커밋>:refs/heads/<브랜치>`(커밋이 남아 있는 PC 클론에서) 또는 GitHub의 지운 브랜치 '복원' 버튼(PR이 있던 브랜치).

## 5. 상태

**끝(12-21 16:3x KST).** 클라우드 세션은 원격 브랜치를 못 지워(프록시 거절) 메인 기획자 PC에서 Remote Control로 지움: 38개 모두 원격 끝이 위 커밋과 같을 때만(`--force-with-lease`) 삭제, 건너뜀 · 실패 0. §4의 9개는 지우기 전에 보관 태그 `archive/<브랜치>`를 올림 — 되살리기: `git push origin archive/<이름>:refs/heads/<이름>`. 남은 원격 브랜치: `main` · `seoungtest` · `bot-cloud` · `JY-UI_v0.5` · `pr/2`. PC 사본 목록: `C:\Users\dua07\Downloads\branch-cleanup-2026-12-21.txt`. PC 저장소 폴더는 지운 `claude/project-thread-pxgh1w`(로컬, main에 들어 있음)에 그대로 있음 — GitHub Desktop에서 main으로 바꾸면 됨.
