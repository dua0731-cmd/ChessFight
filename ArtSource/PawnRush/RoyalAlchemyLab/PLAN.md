# 2-7 왕실 연금술실 레벨 디자인 (R1122)

프리팹 `Mid_2-7_RoyalAlchemyLab`(코스 2 · 중반 장애물 칸). `pawn-rush-section-design` 스킬의 순서로 짓는다. 모델링은 아직 시작하지 않았다.

> **사람이 달려 본 적이 없다.** '통과'는 공용 사본에서 배치 모드로 돌린 자동 점검이다. 지금 상태의 자세한 내용은 [설계서](../../../Docs/PawnRush/PAWN_RUSH_ROYAL_ALCHEMY_LAB_DESIGN_v0.1.md) 맨 위 '지금 상태 — 2026-12-22 정리' 절에 있다.

## 지금까지 고른 것

| 날짜 | 사용자의 말 | 정해진 것 |
| --- | --- | --- |
| 12-20 | "A 바퀴살로" | 구조 A: "증류기에서 화로탑으로 걸어 나갔다가 관을 타고 돌아오기를 두 번, 꼭대기에서 부리 관으로". 홀 지름 80 m |
| 12-20 | "권하는 짝으로" | 장치: 권하는 짝, 따라붙는 구간 A, ④ 냉각관 벽타기 |
| 12-20 | "세션 4개 회색상자 질문 수락" | 난이도는 지금대로 짓고 달려 본 뒤 조인다. 공용 사본에서 짓는다 |
| 12-20 | "레벨 디자인 수정안 1. 풀무 바람 난이도를 낮춰 2. 박자원을 슈퍼 점프로 바꿔 3. 갈래 관리 유저들 입장에서 해본 결과 뭘 해야 할 지 잘 모르고 무슨 목적인지 모를 것 같아 다른 제안 줘" | v0.2: 풀무 바람을 낮추고 ③ · ⑤를 슈퍼 점프로. ⑦은 세 안을 다시 제안 |
| 12-20 | "A 압력 갈래로" | v0.3: ⑦ 압력 갈래(갈래 관 판의 원 넷 · 냉각 통 뚜껑의 원 셋에서 줄마다 센 원 하나만 금 고리로 던진다) |

## 단계

| 단계 | 상태 |
| --- | --- |
| 구조 · 장치 · 설계서 | 끝 (제안 글 · 설계서 v0.1) |
| 회색 상자 v0.1 → v0.2 → v0.3 | 지음. 편집 모드는 보이는 길 다섯 줄 말고 통과, Play 31줄 통과 |
| 되살아나는 자리 고침 | 지음(12-20 · 12-21): 체크포인트 9 앞 김 구멍, 체크포인트 1 · 2 이동, 체크포인트 4 · 8 범위 |
| 사용자 선택 | **대기:** 슈퍼 점프 박자 / 밟자마자, 보이는 길 고칠 길 가 · 나 · 다 |
| 사용자가 달려 보기 | **대기:** VALIDATION R1122 확인표(전부 미확인) |
| 보이는 길 고침 → 다시 지어 잼 | 고르신 뒤 |
| 레벨 완료 → 맵 제작(`pawn-rush-map-production`) | 사용자가 "레벨 완료"라고 하신 뒤 |

## 보이는 길 (기준 70 % · 15 %)

- 앞으로 갈 40 m 중 보이는 길: v0.1 52.8 % → 지금 52.5 %.
- 앞이 10 m도 안 보이는 자리: v0.1 31.5 % → 지금 33.3 %.
- 비트 시작에 다음 표지물이 화면 안: 일곱 중 넷.
- 고칠 길: 가 굴뚝을 갓으로 · 나 도는 길을 짧고 넓게 · 다 나오는 자리를 밑에서 보이게(설계서 '지금 상태' 절).

## 파일

| 무엇 | 어디 |
| --- | --- |
| 제안 글(구조 · 장치 · ⑦ 세 안) | `Docs/PawnRush/PAWN_RUSH_ROYAL_ALCHEMY_LAB_PROPOSAL.md` |
| 설계서(맨 위 절부터 최신) | `Docs/PawnRush/PAWN_RUSH_ROYAL_ALCHEMY_LAB_DESIGN_v0.1.md` |
| 그림(SVG) | `Docs/PawnRush/Mockups/R1122_RoyalAlchemyLab*.svg` |
| 배치 스크립트(설계서 단계의 숫자) | 이 폴더 `alchemy_lab_layout.py` · `alchemy_options.py` · `alchemy_ideas.py` · `alchemy_fork_ideas.py` |
| 빌더(회색 상자 뒤로는 이 상수가 기준) | `Assets/Scripts/PawnRush/RoyalAlchemyLabBuilder*.cs` · `RoyalAlchemyLabMovers.cs` · `RoyalAlchemyLabForkPipes.cs` |
| 자동 점검 | `Assets/Scripts/PawnRushEditor/RoyalAlchemyLabValidation.cs` |
| 사람이 달려 볼 확인표 | `Docs/Network/VALIDATION.md` R1122 |

## 점검 돌리는 법

- 바깥 컴파일: `Tools/Test-NetworkCompile.ps1 -SteamRuntimeSources '<사본>\Library\PackageCache\com.rlabrecque.steamworks.net@…\Runtime'`
- 편집 모드: `Tools/Run-RoyalAlchemyLab.ps1`. Play 16초: `Tools/Run-RoyalAlchemyLab.ps1 -Play`
- 둘 다 공용 사본 `C:\유니티\ChessFight_TestCopy`에서 배치 모드로 돈다. 결과는 사본의 `Logs\RoyalAlchemyLabValidation\`(lab.txt · play.txt · view.csv · 사진).
- 다른 세션과 사본 잠금을 나눠 쓴다. "executeMethod class … could not be found"가 나오면 다른 세션의 복사와 겹친 것이니 다시 돌린다.
- 사진은 저장소에 넣지 않는다.
