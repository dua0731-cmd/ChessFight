# 폰 러시

2026-11-06 · R497 정리 기준. Unity와 작업 폴더는 `C:\Users\dua07\GitHub\ChessFighter`의 `main`이다. KingRush는 예전 명칭이며 현재 문서는 `Docs/PawnRush/`에서 관리한다.

## 1. 지금 작업하는 맵

현재 개편의 기준은 **구간 프리팹을 뽑아 이어 붙이는 폰 러시**다. `PawnRush_Sections`는 전체 연결, `PawnRush_MiniGames`는 미니게임 한 종류를 골라 보는 오프라인 시험 장면이다.

| 볼 것 | Unity 메뉴 | 실제 자산 |
|---|---|---|
| 전체 구간 연결 | **ChessFight → Pawn Rush → Open Section Test** | `Assets/Scenes/PawnRush_Sections.unity` |
| 미니게임 10종 | **ChessFight → Pawn Rush → Open Mini-game Prefab Test** | `Assets/Scenes/PawnRush_MiniGames.unity` |
| 기물 스킬 | **ChessFight → Pawn Rush → Open Skill Test** | `Assets/Scenes/SkillTest/PawnRush_SkillTest/PawnRush_SkillTest.unity` |
| 구간 후보 목록 | Project에서 선택 | `Assets/Settings/PawnRushSections.asset` |
| 정원·홀·미니게임·작전 회의실 프리팹 | Project에서 선택 | `Assets/Prefabs/PawnRushSections/` |
| 맵 프리팹 하나씩(왕실 마차뜰 등, R507 병합) | **ChessFight → Pawn Rush → Open Map Test**, `[` `]`로 맵 고르기 | `Assets/Scenes/PawnRush_MapTest.unity` · `Assets/Prefabs/PawnRushMaps/` |

한 판은 6구간이다(R688, 컨셉은 R690 "세 구역, 두 관문"). R1178(`develop`)부터 두 미니게임은 앞 장애물 구간 끝의 공간에서 열린다([구간 끝의 미니게임 공간](SECTION_COURTS.md)). 지금 후보는 다음과 같다(자세한 것은 [구간 §3](PAWN_RUSH_SECTIONS.md)).

| 슬롯 | 현재 후보 |
|---|---|
| 1 초반 장애물 | 왕실 수로 정원 · 왕실 마차뜰(R508 구간 모드). 초안(회색 상자 R860 · R866 1.5배, 코스 프리팹 시험): **룩 성벽길**([설계 v0.1](PAWN_RUSH_ROOK_RAMPART_DESIGN_v0.1.md), R843 · R860 · R866) |
| 2 미니게임 1(첫째 관문 · 성문) | C 해자 도개교 · D 쇠살문 누각 · A 의장 광장 |
| 3 중반 장애물 | 대계단 현관홀. 초안(회색 상자 — 코스 프리팹 시험 숫자 4와 구간 검사에만 나오고 판은 뽑지 않음, R780): **왕실 시계탑** — R1082부터 '탑을 넘어간다'(진자 · 감는 드럼 · 큰 종 · 정오 종 망치 · 문자판; [설계 v0.2 · 회색 상자](PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.2.md) — R780의 계단 없는 벽타기 탑([v0.1](PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.1.md))을 대신함). 둘째 초안(회색 상자, R816 — 숫자 5): **대연회장** — 연회 겸 무도회 홀을 세 번 지나며 웨이터 · 식탁보 · 은 뚜껑 승강기 · 왈츠 · 무대 막 · 초콜릿 분수 · 샹들리에를 타고 가 왕의 발코니에서 끝나는 구간(R825: 샴페인 탑은 뺌)([설계 v0.4 · 회색 상자](PAWN_RUSH_BANQUET_HALL_DESIGN_v0.4.md)). 뒤 번호가 하나씩 밀렸다(6 작전 회의실 · 7 왕의 서재 · 8 천문대 · 9 금고실) |
| 4 미니게임 2(둘째 관문 · 윗궁 문) | B 동관 · E 서고 · F 무도회장 · J 세탁장 · G 행차 회랑 · H 체스 홀 · I 침실(R691) |
| 5 후반 장애물 | 국왕 작전실 · 왕의 서재 → 거인 체스(R706). 초안(회색 상자 — 코스 프리팹 시험과 구간 검사에만 나오고 판은 뽑지 않음, R712): 왕실 천문대 · **왕실 금고실**(R725 → R928 v6 한 길 → R929 금화 다리 · 7줄 서랍장 벽, 출구 (0, 9.6, 207.4), [금고실 §1 · §10](PAWN_RUSH_ROYAL_VAULT.md)) · **왕실 옷방**(R966 설계 v0.2 → R967 ~ R969 회색 상자 세 막 — 비단 길 · 가위 · 다림판 · 미끄럼 · 예복 걸이 · 오르골 · 진주 · 옷장 단 · 왕의 문, 출구 (0, 13.5, 182), [설계 v0.2 §24](PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md)) |
| 6 엔딩 | 국왕 알현실 A · B · C · D 회색 상자(JY-audience-hall 11-21, 방 규칙 '엔딩 맵'으로 고름). 그 전의 임시 바닥은 파일만 남음 |

정원·현관홀·작전 회의실의 현재 아트와 빌더는 개편에 계속 사용한다. `Course01v4Builder`라는 클래스 이름을 가진 partial 파일도 이 맵들을 만들므로 구형 전체 코스와 함께 옮기거나 삭제하지 않는다.

## 2. 먼저 읽을 문서

| 작업 | 문서 |
|---|---|
| **장애물 구간의 레벨 디자인을 새로 잡거나 고칠 때**(R964) | **[레벨 디자인 스킬](../../.claude/skills/pawn-rush-section-design/SKILL.md)** — 일곱 기준 · 작업 순서와 관문 · 자가 검수표, 참고 파일(본보기 대계단 · 천문대 · 따라붙는 구간 · 쉬운 길 · 숫자 · 그림 · 설계서 틀). Claude Code에서는 `/pawn-rush-section-design` |
| 전체 구간 규격·배치·후보 추가 | [PAWN_RUSH_SECTIONS](PAWN_RUSH_SECTIONS.md) |
| 구간 끝의 미니게임 공간(R1178: 왕궁 앞마당 다섯 · 윗궁 문 앞의 방 다섯) | [SECTION_COURTS](SECTION_COURTS.md) |
| 미니게임10종·여는 법·저장/Play 구조 | [PAWN_RUSH_MINIGAME_SECTIONS](PAWN_RUSH_MINIGAME_SECTIONS.md) |
| 정원 규칙·동선 | [PAWN_RUSH_ROYAL_GARDEN](PAWN_RUSH_ROYAL_GARDEN.md) |
| 정원 아트·현재 제작 흐름 | [PAWN_RUSH_GARDEN](PAWN_RUSH_GARDEN.md) · [아트 원본](../../ArtSource/PawnRush/README.md) |
| 현관홀의 지금 그림(R1197: 유리 지붕, 구운 빛, 석상, 별 무늬 바닥) | **[PAWN_RUSH_GRAND_STAIR_HALL_LOOK3](PAWN_RUSH_GRAND_STAIR_HALL_LOOK3.md)** |
| 현관홀의 예전 그림(꺼 둠) · 움직이는 것 | [PAWN_RUSH_GRAND_STAIR_HALL_ART](PAWN_RUSH_GRAND_STAIR_HALL_ART.md) |
| 작전 회의실 아트·코드 | [Library 아트 원본](../../ArtSource/PawnRush/Library/README.md) |
| 미니게임 규칙 | [PAWN_RUSH_MINIGAMES_v1](PAWN_RUSH_MINIGAMES_v1.md) |
| 왕실 마차뜰(팀원 맵 프리팹)·장애물·재미 검증 | [ROYAL_CARRIAGE_YARD](ROYAL_CARRIAGE_YARD.md) |
| 중반 장애물(코스 2) 왕실 시계탑 다시 설계 — 구조 · 장치 제안(R1074 · R1075), 설계서 v0.2(R1078), 회색 상자(R1082: 코스 프리팹 시험 숫자 4, 판에는 아직 없음, 사용자 Unity 확인 전) | **[PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.2](PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.2.md)**(맨 위 '회색 상자 (R1082)' 절) · [제안](PAWN_RUSH_ROYAL_CLOCK_TOWER_PROPOSAL.md) · 배치도 [R1078](Mockups/R1078_RoyalClockTower_Layout.svg) · 점검 `Checks/R1082_RoyalClockTowerGraybox/` · 숫자 `ArtSource/PawnRush/RoyalClockTower/` |
| (옛 설계, R1082로 바뀜) 중반 장애물(코스 2) 왕실 시계탑 — 벽타기 구간의 레벨 디자인 초안과 재미 검증(R775) · 회색 상자(R780: 코스 프리팹 시험 숫자 4, 판에는 아직 없음, 사용자 Unity 확인 전) | **[PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.1](PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.1.md)** · 그림 [입체](Mockups/R775_RoyalClockTower_Iso.svg) · [위 · 옆](Mockups/R775_RoyalClockTower.svg) · [장치와 ㄱ자 · 반원](Mockups/R775_RoyalClockTower_Devices.svg) · 스크립트 `Tools/RoyalClockTower/` |
| 초반 장애물(코스 1) 룩 성벽길 — 레벨 디자인 초안 v0.1(R843: 능선의 성벽 셋을 지그재그로 오르는 공성 훈련의 날) · **회색 상자 R860 · R866**(`Early_1-5_RookRampart`, 코스 프리팹 시험 — R866에 평면 1.5배 · 성벽 위 6 · 14 · 22 m · 깃발과 사다리에서 정말 떨어짐, 사용자 Unity 확인 전) | **[설계 v0.1](PAWN_RUSH_ROOK_RAMPART_DESIGN_v0.1.md)** · **[구간별 2D 설명](PAWN_RUSH_ROOK_RAMPART_2D_v0.1.html)**(R859) · [배치도](Mockups/R843_RookRampart.svg) · [입체 미리보기](ConceptArt/R843_RookRampart/rampart_blockout.jpg) · 옛 안 [장소별 4분 §1-5](PAWN_RUSH_PLACES_4MIN.md#1-5-룩-성벽길) |
| 초반 장애물(코스 1) 나이트 마구간 — 레벨 디자인(R1055 구조 C 말굽 마구간 · R1056 장치 · R1060 설계서 v0.1: 기사단이 출정하는 날, 마구간을 한 바퀴 돌아 문루로) · **회색 상자 R1064**(`Early_1-4_KnightStables`, 코스 프리팹 시험 4번, 판에는 아직 없음, 사용자 Unity 확인 전) | **[설계서 v0.1](PAWN_RUSH_KNIGHT_STABLES_DESIGN_v0.1.md)** · [배치도](Mockups/R1060_KnightStables.svg) · [구조 · 장치 제안](PAWN_RUSH_KNIGHT_STABLES_PROPOSAL.md) · [점검 결과](Checks/R1064_KnightStablesGraybox/stables.txt) |
| 초반 장애물(코스 1) 깃발 연무뜰 — 레벨 디자인(R1058 구조 C 깃대 숲 · R1061 장치 · R1065 설계서 v0.1: 근위대의 군기 사열 날, 깃대 숲을 밑으로 한 번 · 위로 한 번 지나 사열대의 칼 아치로) · **회색 상자 R1070**(`Early_1-3_FlagDrillYard`, 코스 프리팹 시험 5번, 판에는 아직 없음, 사용자 Unity 확인 전) | **[설계서 v0.1](PAWN_RUSH_FLAG_DRILL_YARD_DESIGN_v0.1.md)** · [배치도](Mockups/R1065_FlagDrillYard.svg) · [구조 · 장치 제안](PAWN_RUSH_FLAG_DRILL_YARD_PROPOSAL.md) · [점검 결과](Checks/R1070_FlagDrillYardGraybox/drillyard.txt) |
| 중반 장애물(코스 2) 왕궁 주방 — 레벨 디자인(R1059 구조 A 반지하 주방 · R1063 장치 · R1067 설계서 v0.1: 연회 날의 거인 주방, 반지하로 내려갔다가 요리 순서대로 건너 배식대로) · **회색 상자 R1069**(`Mid_2-5_RoyalKitchen`, 코스 프리팹 시험 10번째 · 숫자 0, 판에는 아직 없음, 사용자 Unity 확인 전) | **[설계서 v0.1](PAWN_RUSH_ROYAL_KITCHEN_DESIGN_v0.1.md)** · [배치도](Mockups/R1067_RoyalKitchen.svg) · [구조 · 장치 제안](PAWN_RUSH_ROYAL_KITCHEN_PROPOSAL.md) · [점검 결과](Checks/R1069_RoyalKitchenGraybox/kitchen.txt) |
| 중반 장애물(코스 2) 왕실 초상화 회랑 — 레벨 디자인(R1057 구조 A 그림 뒤의 길 · R1062 장치 · R1066 설계서 v0.1: 새 왕의 초상화를 거는 날, 두 벽 속을 드나들며 회랑을 9.5 · 14 · 18.5 m에서 세 번 건너 그림방 다섯 칸으로) · **회색 상자 R1068**(`Mid_2-6_PortraitGallery`, 코스 프리팹 시험 9번, 판에는 아직 없음, 사용자 Unity 확인 전) | **[설계서 v0.1](PAWN_RUSH_PORTRAIT_GALLERY_DESIGN_v0.1.md)** · [배치도](Mockups/R1066_PortraitGallery.svg) · [구조 · 장치 제안](PAWN_RUSH_PORTRAIT_GALLERY_PROPOSAL.md) · [점검 결과](Checks/R1068_PortraitGalleryGraybox/gallery.txt) |
| 중반 장애물(코스 2) 대연회장 — 벽타기를 쓰는 구간의 레벨 디자인 초안(R787 v0.1 → R788 v0.2 → R789 v0.3 → R815 v0.4 → **R816 회색 상자** → R817 첫 플레이 뒤 고침 → R818 샹들리에 모양 · [컨셉 아트](ConceptArt/R818_BanquetHallConcept/banquet_concept_graybox.png) → R825 두 번째 플레이 뒤 고침(샴페인 탑 없앰) → R828 은 뚜껑 승강 틀 · 분수 사다리 없앰 → R833 [컨셉 아트 다시](ConceptArt/R833_BanquetHallConcept/banquet_concept_graybox.png) → **R905 샹들리에를 눈치 구간으로**(쌍마다 하나가 풀려 내려앉음 · 촛대 들보): 코스 프리팹 시험 숫자 5, 판에는 아직 없음, 사용자 Unity 확인 전) | **[회색 상자 — 여는 법 · 지으며 바꾼 것 · 자동 점검](PAWN_RUSH_BANQUET_HALL_DESIGN_v0.4.md#회색-상자-r816)** · [사진](Checks/R816_BanquetHallGraybox/hall_01_from_south_east.png) · **[PAWN_RUSH_BANQUET_HALL_DESIGN_v0.4](PAWN_RUSH_BANQUET_HALL_DESIGN_v0.4.md)**(아이디어 여섯 + 샹들리에 + 왈츠, 홀의 구성 · 좌표 · 시간) · [배치도 · 단면 · 높이 · 시간 예산](Mockups/R815_BanquetHall.svg) · [입체 미리보기](ConceptArt/R815_BanquetHall/banquet_blockout_v4.jpg) · [진행 영상](ConceptArt/R815_BanquetHall/banquet_flow_v0.4.mp4) · 지나간 판 [v0.3](PAWN_RUSH_BANQUET_HALL_DESIGN_v0.3.md)([배치도](Mockups/R789_BanquetHall.svg) · [영상](ConceptArt/R789_BanquetHall/banquet_flow_v0.3.mp4)) · [v0.2](PAWN_RUSH_BANQUET_HALL_DESIGN_v0.2.md)(구간마다의 자세한 설명) · [컨셉 아트](ConceptArt/R787_BanquetHall/banquet_concept.webp) · 지나간 판 [v0.1](PAWN_RUSH_BANQUET_HALL_DESIGN_v0.1.md) · 스크립트 `ArtSource/PawnRush/BanquetHall/` · v0.4의 바탕: [v0.3 검수 뒤 고칠 다섯 가지의 안 + 아이디어 목록](PAWN_RUSH_BANQUET_HALL_V04_PROPOSAL.md) · [스케치](Mockups/R805_BanquetHall_Options.svg) · **[장애물 아이디어 여덟(R814)](PAWN_RUSH_BANQUET_HALL_OBSTACLE_IDEAS.md)** · [영상](ConceptArt/R814_BanquetObstacleIdeas/banquet_obstacle_ideas.mp4) · 소리: [소리 설계(R843, 설계만)](PAWN_RUSH_BANQUET_HALL_SFX.md) |
| 후반 장애물 왕실 천문대 — 레벨 디자인 초안(R711) · 회색 상자(R712 → R720 구조 v0.3으로 다시 지음 → R721 달려 본 뒤 고침: 코스 프리팹 시험 6번, 판에는 아직 없음) | **[구조안 v0.3(R716, 검수 전)](PAWN_RUSH_ROYAL_OBSERVATORY_STRUCTURE_v0.3.md)** · **[새 장애물 여덟 종(R717)](PAWN_RUSH_ROYAL_OBSERVATORY_OBSTACLES_v0.1.md)** · [PAWN_RUSH_ROYAL_OBSERVATORY_DESIGN_v0.1](PAWN_RUSH_ROYAL_OBSERVATORY_DESIGN_v0.1.md) · [배치도](Mockups/R711_RoyalObservatory.svg) · [비트별 의도 · 예상 행동(R713)](PAWN_RUSH_ROYAL_OBSERVATORY_BEHAVIOR_v0.1.md) |
| 엔딩 국왕 알현실 — 레벨디자인 초안 · 회색 상자(JY, 11-21, 브랜치 `JY-audience-hall`, Unity 확인 전) | **[초안 v0.1 · §9 회색 상자](PAWN_RUSH_AUDIENCE_HALL_DESIGN_v0.1.md)** · [배치도](Mockups/AudienceHall_v0.1.svg) · [변형안 v0.2 — 여러 판 비교 · 30초 소환 연출](PAWN_RUSH_AUDIENCE_HALL_VARIANTS_v0.2.md) · [30초 소환 규칙 · 연출 4안 v0.1](PAWN_RUSH_ENDING_SUMMON_STAGING_v0.1.md) |
| 엔딩 국왕 알현실 — **여덟 가지를 방장이 골라 뛰어 보기**(R1215, 12-30, 작업 브랜치에만, dy가 뛰어 보고 고를 차례) | **[여덟 가지 v0.1](PAWN_RUSH_THRONE_ROOMS_v0.1.md)** |
| 엔딩 국왕 알현실 — 마지막 계단 "왕관이 내려오는 언덕"(R1215, 작업 브랜치에만, 고르는 목록에는 없음) | **[언덕 v0.1](PAWN_RUSH_THRONE_CROWN_HILL_DESIGN_v0.1.md)** |
| 엔딩 국왕 알현실 — 마지막 계단 세 안(R1215, 작업 브랜치에만, 1안과 2안은 위의 7번과 8번이 됨) | **[세 안 v0.1](PAWN_RUSH_THRONE_STAIR_TRIALS_v0.1.md)** |
| 후반 장애물 왕실 금고실 — 회색 모형 **v6 한 길**(R725 → R927 v5 세 갈림 → **R928 v6** → **R929**: 갈림 없이 금화 더미와 보석 추 · 도는 금화 다리(R929: 금화 모형, 셋이 함께 무작위로 멈췄다 같은 쪽이나 반대쪽으로 돎)와 더 빠른 망치 · 서랍장 벽(R929: 7 × 5칸 모두 무작위 서랍, 5.6 m) · 서랍과 바람의 지붕 · 무게로 오르내리는 거대한 저울(판 사이 3.3 m — 뛰고 다이빙으로만) · 금화 비탈길 · 원형 금고문 · 체스 함정판, 출구 (0, 9.6, 207.4), 약 2분 30초 목표(R929 봇 중앙값 150 ~ 155초 — 목표보다 김; R928 119 ~ 128초). 코스 프리팹 시험 **0**번 · 맵 시험, 판에는 아직 없음, 사용자 Unity 확인 전)·봇 재미 검증(탐침 `coins` · `bridge` · `climb` · `roof` · `scales` · `scalesjump` · `finale` · `full`) | [PAWN_RUSH_ROYAL_VAULT](PAWN_RUSH_ROYAL_VAULT.md) · [제작 명세 v6](PAWN_RUSH_ROYAL_VAULT_SPEC_v6.md) · [v5](PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md) · [난이도 구상 v4](PAWN_RUSH_ROYAL_VAULT_LEVEL_v4.md) · [사용자 기획서 v0.1](PAWN_RUSH_ROYAL_VAULT_DESIGN_v0.1.md) |
| 후반 장애물 왕실 옷방 — **레벨 디자인 초안 v0.2**(R966: 금실 한 가닥을 따라 S자로 굽이치며 내려갔다 올라오는 길 — 펼쳐지는 비단 길 · 가위 · 다림판 · 비단 미끄럼과 회전 예복 걸이 · 둥근 오르골 · 흐르는 진주 · 옷장 속으로(따라붙는 구간) · 왕의 문, 출구 (0, 13.5, 182), 혼잡 약 3분; 사용자 "이 구성으로 진행" → **R967 ~ R969 회색 상자 세 막**(문간 ~ 왕의 문 — 설계서 §24; 봇 · 쉬운 길은 아직), 사용자 확인 전) · 지나간 판 v0.1(R962, 곧은 홀) | **[설계 v0.2](PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md)** · [배치도](Mockups/R966_RoyalWardrobe.svg) · 지나간 판 [v0.1](PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.1.md) · [v0.1 배치도](Mockups/R962_RoyalWardrobe.svg) · 스크립트 `ArtSource/PawnRush/RoyalWardrobe/wardrobe_layout.py` |
| 후반 장애물(코스 3) 국왕 집무실(3-3) — 레벨 디자인(R1111: '청원의 날', 구조 A 문서 우물 → 장치 권하는 짝과 따라붙는 구간 A 갈래 도르래 → 설계서 v0.1: 기물 없이 관청의 기계가 청원서를 처리한다, 보통 한 명 150.5초 → **회색 상자 `Late_3-5_KingsCabinet`**, 후반 칸의 시안, 코스 프리팹 시험 15번째(숫자 1 → PgUp), 사용자 Unity 확인 전) | **[설계서 v0.1('회색 상자 (R1111)' 절)](PAWN_RUSH_KINGS_CABINET_DESIGN_v0.1.md)** · 점검 결과 [Checks/R1111_KingsCabinet](Checks/R1111_KingsCabinet/cabinet.txt) · [배치도](Mockups/R1111_KingsCabinet.svg) · [제안](PAWN_RUSH_KINGS_CABINET_PROPOSAL.md)(2절 장치 · 1절 구조) · 그림 [장치](Mockups/R1111_KingsCabinet_Ideas.svg) · [따라붙는 구간](Mockups/R1111_KingsCabinet_CatchUp.svg) · [구조](Mockups/R1111_KingsCabinet_Options.svg) |
| 초반 장애물(코스 1) 왕실 얼음 연못(1-6) — 초안 구간 `Early_1-6_RoyalIcePond`(R1120) | [설계서](PAWN_RUSH_ROYAL_ICE_POND_DESIGN_v0.1.md) · [제안](PAWN_RUSH_ROYAL_ICE_POND_PROPOSAL.md) · [제작 `PLAN.md`](../../ArtSource/PawnRush/RoyalIcePondModels/PLAN.md) |
| 초반 장애물(코스 1) 왕실 동물원(1-7) — 초안 구간 `Early_1-7_RoyalMenagerie`(R1121) | [설계서](PAWN_RUSH_ROYAL_MENAGERIE_DESIGN_v0.1.md) · [제안](PAWN_RUSH_ROYAL_MENAGERIE_PROPOSAL.md) · [제작 `PLAN.md`](../../ArtSource/PawnRush/RoyalMenagerieModels/PLAN.md) · [동물](../../ArtSource/PawnRush/RoyalMenagerieModels/ANIMALS_HANDOFF.md) |
| 중반 장애물(코스 2) 왕실 연금술실(2-7) — 초안 구간 `Mid_2-7_RoyalAlchemyLab`(R1122, 회색 상자) | [설계서](PAWN_RUSH_ROYAL_ALCHEMY_LAB_DESIGN_v0.1.md) · [제안](PAWN_RUSH_ROYAL_ALCHEMY_LAB_PROPOSAL.md) |
| 중반 장애물(코스 2) 왕실 세공실(2-8) — 레벨 디자인(R1123: 새 왕관의 보석을 깎는 날, 구조 A 거울에 꺾이는 빛 → 장치 권하는 짝과 따라붙는 구간 A 기우는 받이 틀(프리즘 3 + 3) → 설계서 v0.1: 기물 없이 공방의 기계가 보석을 다룬다, 보통 한 명 152.2초 → **회색 상자 `Mid_2-8_RoyalJewelWorkshop`**, 중반 칸의 초안, 코스 프리팹 시험 13번째(숫자 0 → PgDn 세 번), 게임 카메라 길 보임 55 · 63 %(기준 70 %); 12-20 첫 플레이 뒤 왼쪽 줄 → 원석 집게 크레인 · 빛 타기(순간이동 없이 실려 감 + 질주 · 몸싸움) 지음, 길 보임 53 · 61 %, 이어서 빛 장치 '연마 팔' · 프리즘 다시 짜기(금빛 고리 셋, 모두 앞을 향함) 지음, 보통 한 명 143.7초, 사용자 12-21 "확인 이로써 세공실은 레벨 완료" — 레벨 디자인 완료(Unity에서 봄)) | **[설계서 v0.1('회색 상자 (R1123)' 절)](PAWN_RUSH_ROYAL_JEWEL_WORKSHOP_DESIGN_v0.1.md)** · 점검 결과 [Checks/R1123_RoyalJewelWorkshop](Checks/R1123_RoyalJewelWorkshop/jewel.txt) · [배치도](Mockups/R1123_RoyalJewelWorkshop.svg) · [제안](PAWN_RUSH_ROYAL_JEWEL_WORKSHOP_PROPOSAL.md)(2절 장치 · 1절 구조) · 그림 [첫 플레이 뒤](Mockups/R1123_RoyalJewelWorkshop_Rework.svg) · [빛 장치 하나](Mockups/R1123_RoyalJewelWorkshop_LightDevice.svg) · [장치](Mockups/R1123_RoyalJewelWorkshop_Ideas.svg) · [따라붙는 구간](Mockups/R1123_RoyalJewelWorkshop_CatchUp.svg) · [구조](Mockups/R1123_RoyalJewelWorkshop_Options.svg) |
| 후반 장애물(코스 3) 왕실 예배당(3-6) — **`Late_3-6_RoyalChapel` v9**(R1186, 12-25 main에 합침, 사용자가 고른 구조 "가 — 신랑을 X자로" · "권장안으로 지어" · "촛농 물결로": 분수 안뜰(세례반 소용돌이 → 좌우 물 층계 → 예배당의 세 문) → 봉헌초 핀볼 → 오르간 두 막(거대한 건반 세 단 · 나팔관) → 장미창 빛다리 → 흔들리는 향로 → 왕관 제단, 조명을 읽지 않는 전체 디자인까지, 후반 장애물 칸 drafts, v5는 12-24 사용자가 열어 봄 → 세례반 다음 오르막을 v6로 지음 → 12-24 해 봄 → 촛농 물결을 조개를 타고 넘는 3 m 파도로(v7) → 12-25 해 봄 → 앞부분을 맑은 물의 분수 안뜰로, 향로를 크로스하게 v8로 지음("이대로 지어") → 12-25 해 봄 → 세례반에 물벽 둘과 거꾸로 도는 소용돌이(v9, "물벽으로 고쳐 줘"), v9는 아직 안 봄). 12-22의 v1 · v2는 기록 §0 ~ §11, 12-21 제안(국왕의 축일 미사)은 참고만 | **[지은 기록](PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md)** · **[제안서 3절(다시 짜기 · 새 기믹 3.14 · 오르막 3.15 · 분수 안뜰 3.16)](PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md)** · [분수 안뜰 그림](Mockups/R1186_RoyalChapel_Fountain_Plan.svg) · [오르막 아이디어 그림](Mockups/R1186_RoyalChapel_Stair_Ideas.svg) · [v5 아이디어 그림](Mockups/R1186_RoyalChapel_V5_Ideas.svg) · [권장안 그림](Mockups/R1186_RoyalChapel_Restructure.svg) · [새 구조 세 안](Mockups/R1186_RoyalChapel_Restructure_Options.svg) · [컨셉 그림](Mockups/R1186_RoyalChapel_Concept.svg) · [구조 세 안](Mockups/R1186_RoyalChapel_Options.svg) · [구간별 컨셉 아트 프롬프트](../../ArtSource/PawnRush/RoyalChapel/CONCEPT_PROMPTS_SECTIONS.md) |
| 맵 프리팹 하나씩 시험하는 장면·새 맵 만들기 | [PAWN_RUSH_MAP_TEST](PAWN_RUSH_MAP_TEST.md) · [맵 폴더 규칙](../../Assets/Prefabs/PawnRushMaps/README.md) |
| **코스·미니게임 3단계 아트 기준(모델링·텍스처)** | [PAWN_RUSH_ART_PHASES](PAWN_RUSH_ART_PHASES.md) |
| 공간 이미지·제작 규격 | [모델링 지침](PAWN_RUSH_MINIGAME_MODELING.md) · [이미지 갤러리](PAWN_RUSH_MINIGAME_CONCEPTS.html) |
| 사용자 Unity·Steam 확인 목록 | [VALIDATION](../Network/VALIDATION.md) |

## 3. 메뉴와 제작 도구

상단 **ChessFight**에는 `Pawn Rush`·`Sword Fight`·`Development`·`Prototype` 네 그룹만 둔다.

- **Pawn Rush:** 위의 시험 장면3종과 맵 시험(`Open Map Test`, R507), `Build` 아래 정원·홀·미니게임 재굽기, `Validate` 아래 구간·미니게임 검사.
- **Development → Pawn Rush:** 공유 아트·재질·하늘 도구, 엔드게임 모델 가져오기, 좌우 배치 도구, 결과 화면 미리보기.
- **Development → Map Authoring:** 현재 제작용 Pawn Rush·Sword Fight 샌드박스 재생성, 맵 시험의 새 맵 프리팹·고른 맵 시험·장면 재생성(R507). SeoungTest 이름의 씬과 현재 아트 소스는 유지한다.
- **Prototype → Pawn Rush:** 구형 Course01 열기·재생성·검사·전용 Art Dress. 현재 구간 코스를 고칠 때는 이 전체 코스 재생성 메뉴를 사용하지 않는다.

재굽기는 코드 생성 영역을 덮어쓴다. 수동으로 수정한 프리팹은 해당 제작 문서의 보존 범위를 먼저 읽는다.

## 4. 구형 맵과 온라인 호환

구형 전체 맵은 `Assets/Prototype/PawnRush/Scenes/PawnRush_Course01.unity`에 보관한다. 초기 OpeningCourse 프리팹24개와 구형 코드41개도 `Assets/Prototype/PawnRush/`에 모았다. 코드의 `.meta`와 기존 어셈블리 소속은 보존하며, `Scripts/`의 asmref7개가 원래 asmdef를 가리킨다.

**R508부터 로비의 폰 러시 온라인 경기는 구간 라운드 `Assets/Scenes/PawnRush_Round.unity`다**(통신 키 `kingrush` 그대로, 판은 매치 번호로 모든 PC가 같이 짓고 작전 회의실 골에 팀 과반이 서면 승리 — [구간 §3 온라인](PAWN_RUSH_SECTIONS.md)). 구형 Course01은 빌드 목록에 남아 있고 경기 링크도 그것을 그대로 돌릴 수 있지만(`MatchCourse`, 2광장·4스테이션·승격 발판), 로비는 더 이상 열지 않는다.

초기 KingRush 시험장·왕의 계단·결승의 당시 규칙과 실행 기록은 [프로토타입 역사 문서](Prototype/README_HISTORICAL.md)에 분리했다. 그 문서의 옛 씬·메뉴·브랜치 안내를 현재 작업 절차로 사용하지 않는다. 개편 전 Course01의 상세 규칙은 [PAWN_RUSH_COURSE01](Prototype/PAWN_RUSH_COURSE01.md)에 남긴다.

## 5. 확인 범위

R497은 파일·메뉴·폐기 모드 정리다. 자동 검사와 AI가 보는 Unity 화면은 사용자 직접 확인과 구분하며, 최신 결과는 [VALIDATION](../Network/VALIDATION.md)에 기록한다. 각 퍼즐의 실제 입력 완주·손맛·12명 성능·다중PC Steam은 별도 확인 항목이다.

- [낙오자 구제의 쉬운 길 — 맵별 기획](PAWN_RUSH_RELIEF_WAYS.md) (R783): 구제가 발동된 구간을 걸어서 지나게 하는 덱과 꺼지는 장치, 구간별 좌표와 확인 방법.
- [낙오자 구제의 쉬운 길 v2 — 기획안](PAWN_RUSH_RELIEF_WAYS_V2_PROPOSAL.md) (R957): 장애물 구간 열 곳의 쉬운 길을 그 자리에 있던 것으로 다시 짠 안 — 지금 아쉬운 점, 원칙 일곱, 먼저 정할 것 둘, 구간별 표. 구현 전 · 사용자 검수 대기.
