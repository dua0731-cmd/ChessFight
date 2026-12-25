# ChessFight HANDOFF — 모든 작업은 여기서 시작한다

이 파일 전체를 읽고 §6에서 현재 작업에 필요한 상세 문서만 읽는다.
현재 지침과 사용자의 최신 요청이 과거 기록보다 우선한다.
작업이 끝나면 §8에 따라 코드·문서·검사 결과를 함께 마감한다.
이 파일은 2026-11-24 R824, 2026-12-03 R993, 2026-12-24 R1162에 정리했다. 12-23까지의 R 기록(R1148 ~ R966)과 12-24 이전의 상태 · 할 일 · 분야별 안내 전문은 [HANDOFF 기록 보관 R966 ~ R1144](Docs/Archive/HANDOFF_LOG_R966_R1144.md)로, 12-01 이전의 R 기록(R965 ~ R810)과 11-23 이전의 상태 줄 · 확인할 것은 [HANDOFF 기록 보관 R810 ~ R965](Docs/Archive/HANDOFF_LOG_R810_R965.md)로, 11-23까지의 R 기록(R809 ~ R626)은 [HANDOFF 기록 보관 R497 ~ R809](Docs/Archive/HANDOFF_LOG_R497_R809.md)로 옮겼다.
새 R 기록은 §0 맨 위에 쓴다. §0에는 최근 기록 열 개 안팎만 두고, 넘치면 §8 6번대로 가장 오래된 것부터 기록 보관 문서 §1 맨 위로 옮긴다.

**소드 파이트 기물별 궁극기 · 베기 작업은 기물 하나 = R 번호 하나**(사용자 12-08 "R 기록할 때 킹은 그 한 번호로만 하고 룩은 그 번호로만 작업 할 수 있게 해"): 킹 **R1028**, 룩 **R1029**, 퀸 **R1030**, 비숍 **R1033**(R1031 · R1032는 비운 번호), 나이트 **R1038**. 그 기물의 다음 작업(다듬기 · 궁극기 소리 · 베기 · 베기 소리, 그 기물 작업 중에 고친 공통 연출도)은 새 번호를 받지 않고 그 번호의 기록(HANDOFF §0 · REQUIREMENTS · HISTORY · VALIDATION · DECISIONS · 코드 주석)에 "② 다듬기 …"처럼 이어 적는다. 새 번호는 새 기물(비숍 · 나이트)을 시작할 때와 이 일 밖의 작업에만 받는다. **베기(④ 베기 그림 · ⑤ 베기 소리)는 보류**(사용자 12-09 "이번에는 사운드 넣기 까지만 하자 베기는 시간이 없어", R1028 ⑭) — 사용자가 다시 말하기 전엔 시작하지 않는다.

**폰 러쉬 새 맵 다섯은 레벨 디자인 하나 + 맵마다 하나의 R 번호**(사용자 12-13 "레벨 설계도(5개 모두 같은 R 번호) 왕실 초상화 모델링 연출 사운드(R 번호) 해서 R 번호가 급격히 늘어나는 것을 방지 하기 위해서 앞으로 작업 할 때도 그 맵 R 번호로만 작업 할 수 있게 해주고 지금 하고 있는 것도 R 번호 정리 해줘"):

| R | 무엇 | 합친 옛 번호 |
|---|---|---|
| **R1060** | 새 맵 다섯(1-4 나이트 마구간 · 1-3 깃발 연무뜰 · 2-2 왕실 초상화 회랑 · 2-5 왕궁 주방 · 2-2 왕실 시계탑 다시 설계)의 **레벨 디자인 전부** — 구조 안 · 장치 제안 · 설계서 · 회색 상자 · 회색 상자에서 고친 판정 · 장치 · 크기 | R1055 ~ R1059, R1061 ~ R1071, R1073 ~ R1079, R1081, R1082 (seoungtest 번호 — main의 R1055 ~ R1059는 쉬운 길 짓기라 겹쳐서 R1060으로) |
| **R1072** | 1-4 나이트 마구간 제작 — 컨셉 · 애셋 그림 · 3D · 모델링 · 리깅 · 연출 · 효과 · 사운드 · 조명 · 경량화 · 작업환경 · 커밋 | R1083(이 PC 작업환경), R1084, R1086, R1087, R1089, R1090, R1095 |
| **R1080** | 1-3 깃발 연무뜰 제작(같은 범위) | R1085, R1088 |
| **R1083** | 2-2 왕실 초상화 회랑 제작(같은 범위) | R1091, R1094, R1096 |
| **R1097** | 2-5 왕궁 주방 제작(같은 범위) — 12-13 시작 | — |
| **R1098** | 2-2 왕실 시계탑 제작(같은 범위) — 12-14 시작 | — |
| **R1111** | 새 맵 3-3 국왕 집무실의 **레벨 디자인 전부**(구조 안 · 장치 제안 · 설계서 · 회색 상자 · 지붕 블록 아웃 · 컨셉 아트 고르기 · 판정 손질) — 12-16 시작. 제작(모델링부터)은 시작하는 세션이 새 번호 하나를 받아 이 표에 올린다([시작 메모](ArtSource/PawnRush/KingsCabinetModels/PLAN.md)) | — |

그 맵의 다음 작업은 새 번호를 받지 않는다: 레벨 디자인을 고치면 R1060, 제작은 그 맵의 번호로, 그 번호의 기록(HANDOFF §0 · REQUIREMENTS · VALIDATION · HISTORY · 커밋 메시지 · 코드 주석)에 날짜와 함께 이어 적는다. 옛 기록의 머리말은 "R1060(옛 R1068)"처럼 바꿔 두었고, 지난 커밋 메시지 · 코드 주석 · 다른 문서 본문의 옛 번호(R1068 · R1094 등)는 그대로 두니 이 표로 찾는다. R1092 · R1093은 비운 번호. 새 번호는 새 맵이나 맵과 무관한 일에만 쓴다.

R496까지의 원본 HANDOFF 전체는 [이전 인계 기록](Docs/Archive/HANDOFF_BEFORE_R497.md)에 보존했다.
당시의 기획·결정·튜닝 근거가 필요할 때만 그 기록을 읽는다.
정리 범위·경로·예외·복구 방법은 [R497 정리 안내](Docs/Architecture/PROJECT_CLEANUP_R497.md)를 따른다.

## 0. 최근 기록 (최근 열 개 안팎)

> **R1178 · 2026-12-24 · 미니게임이 앞 장애물 구간 끝의 공간에서 열림: 왕궁 문 앞 → 왕궁 안 → 윗궁 문 (코드 · 모델 · 번역 · 문서, 프로토콜 v99, 작업 브랜치 `develop`, main 아님, 사용자 Unity · Steam 미확인):** 사용자 "미니게임 구간을 이전 장애물 구간 안에 공간을 만들어서 배치하려고 해. … 분위기가 그대로 이어질 수 있도록, 즉 왕궁 앞부터 왕좌에 도달하기까지의 일련의 과정, 여정이 플레이어에게 느껴질 수 있도록 디자인해줘."
> - **공간 열 곳:** 초반 다섯(1-1 ~ 1-5)과 중반 다섯(2-1 · 2-2 · 2-4 · 2-5 · 2-6) 구간의 끝에, 그 구간의 돌 · 지붕 · 소품으로 이어지는 공간을 지었다. 초반은 모두 왕궁 정면의 닫힌 문 앞, 중반은 모두 천장이 있는 방으로 왕관이 얹힌 윗궁 문 앞이다(문을 하나로 맞춘 것은 AI가 고름).
> - **바뀐 것:** 장애물 구간과 미니게임 사이의 10 m 복도가 없다. 미니게임 방의 벽 · 천장 · 바닥 그림은 꺼지고 구간의 공간이 대신 선다. 뒤의 구간이 당겨져서 프로토콜을 올렸다.
> - **그대로인 것:** 미니게임 프리팹 · 단단한 면 · 장치 · 규칙, 장애물 코스와 출구 자리, 미니게임 다음의 복도. 미니게임만 따로 여는 시험도 전처럼 자기 방으로 나온다.
> - **보는 법:** `Open Course Prefab Test`에서 구간을 고르고 **F9**(누를 때마다 끝의 공간에 다음 미니게임).
> - **만든 방식:** 프리팹 뿌리의 `SectionCourt`, 배치 파일과 모델 `Resources/PawnRushCourts`, 원본 스크립트 `ArtSource/PawnRush/Courts`. → **[구간 끝의 미니게임 공간](Docs/PawnRush/SECTION_COURTS.md)**
> - 점검: Core 361 · 모의 세션 255 통과, 게임 코드 컴파일 오류 없음. 실제 코드 · 프리팹 · 모델을 Unity 없이 읽어 구간과 미니게임의 쉰 조합을 모두 지어 보고(오류 0) 열 곳을 AI가 그림으로 봄. 바닥이 이어지고 새는 틈이 없으며, 겹친 면 열다섯 곳을 찾아 고침. **Unity에서는 아직 안 돌림**(프레임 · 실제 밝기 · 온라인 · 봇 · 독수리 모두). 볼 것은 [VALIDATION R1178](Docs/Network/VALIDATION.md).

> **R1181 · 2026-12-25 · 폰 감정표현의 늘어나는 팔: 고쳤다가 되돌림, 멈춤 (`develop`, 게임은 고치기 전 그대로):** 사용자가 비교시트를 보고 "모든 감정표현이 팔이랑 어깨 각도가 지나치게 올라갔고, 특히 한 칸 행진은 팔 위치가 완전 엉망이 됐어. 기존의 포즈에서 살짝만 수정하면 되는건데. 일단 이 작업은 멈추고 게임에 반영하진 마."
> - **사용자가 다시 말할 때까지 하지 않는다.** 다시 할 때는 기존 포즈를 바탕으로 살짝만 고친다. 되돌린 시도와 도구(`fit_arms.py`)는 커밋 `a3c4c541`에 있다.

> **R1180 · 2026-12-25 · 이름 바꾸기로 넘어갈 때와 돌아올 때의 체스판 전환을 짧게 (코드 · 문서, 프로토콜 그대로, 작업 브랜치 `develop`에 커밋(12-25), main 아님, 사용자 Unity · Steam 미확인):** 팀원 박승규 님의 플레이 피드백 "이름 바꾸기에서 넘어갈 때 로딩이 너무 오래 걸림"(사진은 체스판 위에 "이름 바꾸기" 카드).
> - **까닭(코드에서 찾음, 실제 PC에서 재지는 못함):** ① 불러올 것이 없는데도 카드를 최소 0.78초 보여 줌 ② 전환의 시계가 한 프레임을 최대 0.05초로만 세어, 초당 20장보다 느린 PC에서는 그만큼 늘어남(계산: 초당 10장이면 편도 2.1초 → 4.2초) ③ 체스판이 덮은 동안에도 뒤의 시작 화면 · 로비를 계속 그림 ④ 로비 · 튜토리얼 · 연습장을 유니티의 느린 배경 불러오기로 불러옴.
> - **고침:** 이름 화면을 오갈 때 카드 시간을 0.45배로, 계속 느린 프레임은 0.15초까지 그대로 셈(혼자 튄 프레임만 자름), 덮인 동안 뒤 화면을 안 그림, 전환 뒤의 불러오기를 빠르게(`SceneTransition.Load`, `LoadPriority`). 여닫는 움직임은 그대로. 계산으로 편도 60장 2.1 → 1.7초, 10장 4.2 → 2.1초.
> - **기록:** 전환마다 Player.log에 `[ChessFight] Transition "이름 바꾸기": …` 한 줄(닫기 · 덮임 · 준비 · 가장 긴 프레임 · 열기의 실제 초). 또 길다는 말이 나오면 이 줄부터 본다. → [UI §15](Docs/Architecture/UI.md)
> - 점검: Core 361 · 모의 세션 255 통과, Game · Bootstrap 컴파일 통과(Unity 없이). **Unity에서는 안 돌림.** 볼 것은 [VALIDATION R1180](Docs/Network/VALIDATION.md).

> **R1179 · 2026-12-24 · main에 넣기 전의 작업을 브랜치 하나 `develop`에 모음 (합치기 · 문서, 프로토콜 v98, main 아님, 사용자 Unity · Steam 미확인):** 사용자 "지금 작업들 전부 브런치로 하나로 합쳐줘 … 앞으로도 메인에 적용 전 브런치는 하나로 통일해서 작업 반영해줘."
> - **들어 있는 것:** 정원 R1173, 마차뜰 R1175, 대연회장 R1176, 대계단 R1177, 독수리 R1131 (7)([설계 §9](Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md)). 옛 브랜치에는 더 올리지 않는다.
> - **아래 기록의 v95 ~ v97은 각 브랜치에서 쓴 번호다.** 합친 판은 v98이고, 그 번호들의 시험 빌드나 main(v94)과는 만나지 않는다.
> - **함께 볼 것:** 독수리의 길은 바뀐 네 맵에서 아직 안 봤다(마차뜰의 저수지와 상자 벽, 대계단의 벽과 천장, 대연회장의 새 입구).
> - 점검: Core 361 · 모의 세션 255 통과, 리눅스 컴파일은 main에 없던 종류의 오류 없음(두 점검 `check_boundaries` · `check_obstacle_clock`은 main에서도 실패). **합친 판을 Unity에서 돌려 보지는 않았다.**

> **R1176 · 2026-12-24 · 대연회장: 홀이 한눈에 보이는 새 입구, 식탁보 · 왈츠 지름길 · 초코분수 · 샹들리에 · 통과 빵파레 (코드 · 모델 · 봇 길 · 문서, 프로토콜 v96, 작업 브랜치 `develop`(옛 `claude/project-thread-2qdaxc`), main 아님, 사용자 Unity · Steam 미확인):** 사용자 12-24, 플레이한 뒤 스크린샷과 함께(전문은 [REQUIREMENTS R1176](Docs/Project/REQUIREMENTS.md)): "처음 보는 광경이 벽이야. 심지어 오른쪽으로 이동해야해."
> - **입구:** 칸막이와 옆 복도를 없애고, 문을 식탁 정면(x 17)의 4.8 m 높은 층계참으로 옮겼다. 들어서면 홀 전체가 내려다보이고 계단이 곧장 식탁으로 내려간다. 떨어지면 비탈로 돌아 올라온다. → `GrandBanquetHallBuilder.Entrance.cs`, `GrandBanquetHallDressing.Entrance.cs`
> - **식탁보:** 까닭은 둘. 접시 · 쟁반 모델의 면이 안팎이 뒤집혀 속이 비쳤고(FBX 넷을 고침), 천의 물결이 접시 바닥보다 높았다(접시 밑에서는 물결을 0으로).
> - **왈츠:** 한 바퀴 더 돈 사람이 큰 북으로 뛰던 자리를 못 잡는 금빛 파이프 칸막이(높이 13.6 m)로 막았다.
> - **초코분수:** 단 위에 선 폰은 가장자리로 천천히 미끄러진다. 넘어뜨리지 않는다. 전에는 닿지 않는 높이(0.5 m)를 보고 있어 한 번도 작동하지 않았다.
> - **샹들리에:** 막대를 없애고, 줄이 천장 아래로 내린 금띠 들보에서 바로 시작한다. 흔들림 · 줄 길이 · 판정은 그대로.
> - **통과:** 빵파레 소리와 색종이를 뺐다.
> - **한 짝:** 구간의 입구 자리가 (0, 0, 0) → (17, 4.8, 0)이라 프리팹의 `entry`도 같이 고쳤다. 옛 입구를 지나던 봇 길 21조각은 뺐다(`Tools/BotRoutes/drop_pieces.py`).
> - 점검: Core 357 · 모의 세션 255 통과, 리눅스 컴파일에서 이 일의 새 오류 없음, 새 도형을 실제 모델과 함께 그려 AI가 봄. **PC의 Unity 자동 점검(12-25, 사람이 플레이한 것은 아님):** 컴파일 오류 0, 검사 39 통과 · 3 실패(P26 · P28 · P29, 모두 쉬운 길이고 R1176 직전 커밋에서도 같음). 실제 폰으로 보다 초코분수 단의 가장자리에서 멈추는 것을 찾아 고침(`1d5eb2a6e`). 남은 것: 큰 북에서 뷔페로 짧게 떨어지는 일(전부터), 독수리가 큰 샹들리에를 0.52초 스침(까닭 모름). 볼 것은 [VALIDATION R1176](Docs/Network/VALIDATION.md).

> **R1177 · 2026-12-24 · 대계단 현관홀: 샹들리에 구간의 왼쪽이 길이 되고, 홀에 천장이 생김 (코드 · 봇 길 · 시험 · 문서, 프로토콜 v94 → v96, 작업 브랜치 `develop`(옛 `claude/project-thread-rdt8o0`)에 커밋(12-24), main에는 아직, 사용자 Unity · Steam 미확인):** 사용자 "3. 대계단의 샹들리에 떨어지는 구간의 왼쪽 공간이 의미가 없어. 샹들리에가 떨어지긴 하지만, 길도 없는 곳이라 사실상 버려지는 공간이야. 그리고 천장이 없어. 대계단은 실내 공간인데 하늘이 뻥 뚫려있어. 모델링 된 것과 주변 환경들에 맞춰서 천장도 지어줘."
> - **왼쪽(서쪽):** 계단을 올라오면 바로 오른쪽 나선 계단으로 갈 수 있어서 왼쪽 반이 버려졌다. 층계참 오른쪽 앞에 단상(떨어진 대형 샹들리에가 얹힘)과 난간 벽을 세워 왼쪽 끝으로만 돌아가게 했다. 길이 약 10 m, 어림 3 ~ 6초 길어진다. 샹들리에는 새 길 위에만 떨어지고(0.65 ~ 1.3초마다), 바닥에 금빛 갈매기가 길을 알려 준다.
> - **천장:** 현관, 앞 홀, 대계단 위(갈비뼈와 금테 격자의 둥근 천장, 가운데 유리 천창), 돔 뒤의 막, 발코니, 출구 복도까지 모두 막았다. 그림자를 만들지 않아 홀의 햇빛은 그대로다. 단단한 면은 충돌도 있다(약 3만 4천 삼각형).
> - **지은 방식:** 구운 프리팹은 그대로 두고 `GrandStairHall.Awake`에서 붙인다. 모양은 Core `StairHallVault`, 붙이기는 `Course01v4Builder.GrandStairHallCeiling.cs`, 길은 `GrandStairHallBuilder.Detour.cs`, 낙하는 `ChandelierSchedule.Landing()`. → [구간 문서](Docs/PawnRush/PAWN_RUSH_SECTIONS.md), [홀 아트 §2](Docs/PawnRush/PAWN_RUSH_GRAND_STAIR_HALL_ART.md)
> - **봇:** `mid_2-1.bytes`의 길을 새 우회로로 옮겼다(`Tools/BotRoutes/detour_routes.py`). 계산으로는 400번 모두 끝까지 간다. 실제 봇 판으로는 아직 안 쟀다.
> - 점검: Core 359 · 모의 세션 255 통과, Blender에서 전후 그림을 AI가 봄. 볼 것은 [VALIDATION R1177](Docs/Network/VALIDATION.md).

> **R1175 · 2026-12-24 · 왕실 마차뜰: 마차고 마당, 뗏목을 놓는 목재 크레인, 다섯 문을 내리찍는 하역대 (코드 · 모델 · 문서, 프로토콜 v97, 작업 브랜치 `develop`(옛 `claude/project-thread-8gz8yy`)에만 커밋(12-24, main 아님), 사용자 Unity · Steam 미확인):** 사용자 "마차뜰의 마차들이 너무 뜬금없이 돌아다니는 느낌이 나. 마차들이 돌아다니는건 좋은데, 주변 환경이 마차가 돌아다니는 환경이었으면 좋겠어. 그리고 목재 크레인은 사실상 의미가 없는 장애물과 마찬가지야. 크레인이란 요소 자체는 좋은데, 좀 더 의미있는 장애물로 기획하고 만들어줘. 잡고 올라가는 물레방아 전에 있는 큰 박스를 잡고 놓는 크레인도 의미가 없어. 너무 느리고 단순해서 피하기도 너무 쉬워."
> - **마당:** 양쪽 벽이 왕실 마차고가 됐다(세워 둔 마차, 말, 대장간, 바퀴 고치는 곳, 건초, 칸에서 나오는 바퀴 길). 돌아다니는 마차의 움직임은 그대로.
> - **목재 크레인:** 벽에서 벽까지 저수지를 파고, 크레인 두 대가 놓았다 걷는 뗏목이 유일한 다리다. 탄 채 실려 갈 수도 있다.
> - **하역장:** 상자 벽의 문 다섯을 궤짝 다섯이 3.4초마다 번갈아 찍는다. 구성과 숫자, 까닭은 [마차뜰 §22](Docs/PawnRush/ROYAL_CARRIAGE_YARD.md).
> - **12-25 고침:** PC의 Unity 사본에서 AI가 보고(오류 0, 봇 24번 중 19번 건넘) 두 곳을 고침. 짐더미 줄과 하역대 사이를 5.4 m로 벌려 문이 보이게, 내려오는 뗏목이 폰을 물 쪽으로 밀지 않게. 바닥 배치가 달라져 프로토콜 v100.
> - **남은 일:** 고친 두 곳을 Unity에서 다시 보기, 사람이 달려 보기. 봇의 새 길 자료는 없다(옛 조각 55개를 뺌). 표지 글씨가 배경에 묻히는 것은 안 고침.
> - 점검: Core 358 · 모의 세션 255 통과, 리눅스 컴파일 새 오류 없음, 모델은 렌더로만 봄. 볼 것은 [VALIDATION R1175](Docs/Network/VALIDATION.md).

> **R1173 · 2026-12-24 · 왕실 수로 정원: 물 위의 둥근 북 여덟 개가 정말로 흔들림 (코드 · 시험 · 점검 도구 · 문서, 프로토콜 v94 → v95, 작업 브랜치 `develop`(옛 `claude/project-thread-vdjlvb`)에 커밋(12-24), main에는 아직 없음, 사용자 Unity · Steam 미확인):** 사용자(북 발판 스크린샷) "왕실 수로 정원은 지금 굉장히 좋은데, 몇 가지 아쉬운게 있어. 스크린샷의 점프하는 구간이 짧지 않은데, 특별한 무언가가 없어. 단순히 점프로 넘어가는 것 뿐이야. 부표같은 발판인 것을 살려서 플레이어 캐릭터 위치에 따라 살짝 가라앉는 듯한 효과도 넣어놨는데 보기만 좋고 아무런 기능이 없어. 차라리 더 강렬하게 흔들렸으면 좋겠어."
> - **전에는** 기우는 것이 그림뿐이고 밟는 면은 늘 평평했다. **이제** 북 자체(충돌체까지)가 기운다: 물결에 늘 흔들리고, 폰이 선 쪽으로 기울고, 내려앉으면 출렁이고, 둘이 한쪽에 몰리면 더 기운다. 4° 넘게 기울면 낮은 쪽으로 미끄러진다. 달리면 늘 빠져나오고, 가장자리에 가만히 있으면 물에 빠진다.
> - 다음 북으로 뛰는 방향으로는 조금만, 옆으로는 크게(최대 16°) 기울어 점프가 닿지 않게 되는 일을 막았다. 북의 자리 · 크기 · 오르내림(±0.35 m, 6초)은 그대로. 쉬운 길이 열리면 평평하게 멈춘다.
> - 숫자는 `Core/GardenDrumRules.cs` 한 곳, 몸은 `GardenDrumDip` → [정원 §3-1](Docs/PawnRush/PAWN_RUSH_ROYAL_GARDEN.md)
> - 점검: Core 358 · 모의 세션 255 통과, 컴파일 통과. PC의 Unity 사본에서 게임의 폰으로 자동 점검 통과: 빈 북 최대 8.4°, 폰이 옆에 서면 16°, 한가운데서 15초 버팀, 1 m 옆 4.8초 · 2 m 옆 1.6 ~ 3초에 빠짐, 때를 맞춰 뛰는 자동 주자는 6번 모두 건넘(평균 24초, 점프 54번에 추락 0). **사람이 건너 본 것도, 온라인과 봇도 아직 없다.** 북 밑면이 물 위로 떠 보이는 것은 전부터 있던 일로 그대로다. 볼 것은 [VALIDATION R1173](Docs/Network/VALIDATION.md).

> **R1127 ⑥ 규칙 · 2026-12-24 · 카메라 실루엣: 스킬 밧줄 위의 파란 얼룩, 바짝 붙은 난간 뒤의 구멍 (코드 · 점검 도구 · 문서, 프로토콜 v94 그대로, 메인 기획자 카드 선택 "점검 통과하면 main에 올리기"로 main에 커밋(12-24), 사용자 Unity · Steam 미확인):** 12-22에 실루엣을 점검하다 AI가 찾은 두 흠.
> - **난간 · 판자:** 폰이 바짝 붙은 얇은 것 뒤에서 실루엣에 구멍이 났다. → 코스 판정이 눈과 폰 사이에 걸려 있으면 폰에서 0.05 m(발밑 0.25 m) 넘게 앞의 것은 모두 가린 것으로 친다(그전에는 늘 0.25 m).
> - **밧줄 · 사슬:** 스킬의 밧줄이나 사슬이 내 폰에 감기면 그 위에 파란 얼룩이 생겼다. → 표시 · 채움 · 테두리를 같은 거리로 당기고, 스킬 그림이 폰에 감겨 있는 동안만 그 거리를 0.4 m로 한다. 숫자와 까닭은 [CAMERA_FOLLOW 4-3](Docs/Player/CAMERA_FOLLOW.md), 코드는 `CameraSilhouette` · `CameraSight.Covered`, 스킬 그림의 자리는 `SkillInkKit`이 알린다(소드 파이트의 규칙 · 그림은 그대로).
> - **PC 점검이 하나를 잡아 고침(12-24):** 첫 점검에서 38가지 중 연회장 한 자리(팀파니 연주자 단상 — 판정 없는 그림 속에 폰이 반쯤 묻힘)에 구멍. 밧줄 때문에 넣은 '폰 바로 앞 0.8 m만 친다'가 까닭이라, 밧줄이 감겼을 때만 쓰게 하고 전체를 다시 봤다.
> - **남은 것:** 밧줄에 감긴 채 난간 · 판자에 바짝 붙으면 밧줄 위에도 칠해진다. 코스 판정은 하나도 안 걸리고 판정 없는 그림(커튼 등)만 폰 0.25 m 안에 붙어 있으면 그만큼 빈다(전과 같음). 폰이 그런 그림과 맞닿은 둘레에는 좁은 띠가 안 칠해진다.
> - 점검: 리눅스 컴파일(오류 목록이 main과 같음), Core 357 · 모의 세션 255, 계산 시험 111가지 통과. PC의 Unity 사본에서 main에 올린 코드 그대로 마당과 코스 여섯 곳을 봄: PASS 40 · FAIL 0. **사람이 플레이한 것은 아니고 실제 스킬로는 안 봄.** 볼 것은 [VALIDATION R1127 ⑥](Docs/Network/VALIDATION.md) 12 · 13행.

> **R1172 · 2026-12-24 · 연습장 Esc 메뉴의 모드 카드를 사진에서 왕관 메달로 (코드 · 문서, 프로토콜 v94 그대로, main에 커밋(12-24), 사용자 Unity · Steam 미확인):** 사용자(연습장의 카드와 모드 선택 화면의 메달 그림을 함께 보내며) "연습장 여기 이 로고로 가는 게 좋을 듯"
> - 모드 선택 화면의 메달(R1143 `CrestArt`)을 같은 쉐이더와 빛으로 그린다. 폰 러쉬는 금색, 소드 파이트는 은색. 고른 카드는 더 밝고, 카드는 메달이 알아보이게 104 → 130으로 높아졌다. 화면 흔들림 줄이기를 켜면 움직이지 않는다.
> - 코드는 `CrestArt.cs`의 `CrestPicture`(IMGUI 화면용 그림)와 `GameMenu.Look.cs`의 `ModeTile`. 로비의 메달은 그리는 부분만 함께 쓰게 나눴고 모양은 그대로다 → [UI R1157](Docs/Architecture/UI.md#r1157-over-the-match)
> - 점검: 컴파일 통과(에디터 · 빌드), Core 357 · 모의 세션 255 통과(12-24 저녁에 main을 받아 합친 코드로). 시험 사본의 Unity에서 네 언어로 찍어 AI가 봄. 볼 것은 [VALIDATION R1172](Docs/Network/VALIDATION.md).

> **R1170 · 2026-12-24 · 소드 파이트 매칭 영상 두 편 더 (영상 · 코드 · 문서, 프로토콜 v93 그대로, main에 커밋(12-24), 사용자 Unity · Steam 미확인):** 사용자 "소드파이트 매칭 동영상 2개 더 제작해줘".
> - **셋째 편(나이트 대 룩):** 나이트메어(Q), 벼랑 끝 역전(E). **넷째 편(비숍 대 킹):** 킹 워크(Q), 대각선 미끄럼(E), X. 퀸과 룩 F는 R1146의 말대로 넣지 않음.
> - 네 편이 한 파일(`ModeSwordFights.mp4`, 2841장 = 47초, 18.3 MB)로 이어 돌고, 네 편 가운데 무작위로 시작한다(`ModeFilm.Fights` 0, 725, 1439, 2147). → [UI.md](Docs/Architecture/UI.md)의 R1146 항목, 만들기는 `ArtSource/Lobby/SwordFilm/fight.py` 머리말.
> - **남은 일:** ① 옛 `StreamingAssets/ModeSword.mp4`(와 .meta)는 이제 안 쓰지만 사용자 Unity가 재생 중이라 못 바꿔 남아 있음 → Unity를 닫은 뒤 삭제 ② 시험 사본의 `Run-LobbyTabsCapture.ps1 -Only "12u"`(네 편의 시작과 이어짐, 점검 코드는 고쳐 둠)는 아직 안 돌림.
> - 점검: 컴파일 통과, 모의 세션 255 통과, 영상 파일의 장수 · 초당 60장 · 멈춘 장 0 · 이음매를 AI가 봄. `library.png`(배경 책장)는 git에 없어 다른 PC에서는 다시 만들 수 없다.

> **12-24 저녁에 main에 합친 dy 쪽 작업 다섯(R1159 · R1155 · R1152 · R1151 · R1156, 프로토콜 v94, 모두 사용자 Unity · Steam 미확인).** 작업 브랜치 `claude/project-thread-aitxma`에서 하던 것으로, 승규 님이 이어서 작업하고 점검용 빌드를 돌릴 수 있게 dy가 main에 올리라고 했다. 여기에는 짧게만 적고 원문은 [작업 브랜치 기록 원문](Docs/Archive/HANDOFF_LOG_AITXMA_2026-12-24.md)에 있다(그 글의 "main 아님"은 합치기 전의 말).
> - **v93 빌드와는 서로 만나지 않는다.** 함께 시험하는 PC는 모두 새 빌드(v94)로 바꾼다.
> - **위의 R1170과 기록 보관으로 옮긴 R1161, R1163 ~ R1169는 v93일 때 적은 기록이다.** 이 합치기 뒤로는 v94 위에서 돈다. 12-24 19:11에 main을 받을 때 문서 넷(이 파일, REQUIREMENTS, HISTORY, VALIDATION)이 겹쳐 양쪽 기록을 모두 남겼다.
> - **빌드:** dy의 PC `Builds\12.24-main-1835`(커밋 `48c868d5`, 게임 내용은 이 합치기와 같다. 메뉴 "Build Windows release test"). 이전 시험 빌드 `12.24-review`는 지웠다.
> - **안 넣은 것:** 대연회장 새 조명, 룩 성벽길 · 옷방 그래픽, 새 캐릭터 모델, 새 독수리 모델, 나머지 맵의 봇 → §3-1 "main 밖에 남은 dy 쪽 브랜치".

> **R1159 · 2026-12-24 · 연습장에서 다른 기물과 흑백을 골라 써 보고 눈싸움을 한다 (연습장 방 버전 3):** dy: "다른 기물들도 연습장에서 써볼 수 있었으면 좋겠어 … 눈싸움", 조사 보고 뒤 "연습장은 (1번이랑 2번만) 넣어. 색이란 건 그 흑백 바꾸는 거 말하는 거야."
> - **기물과 흑백:** 체스판과 눈밭 사이의 발판을 밟고 잡기 키를 누르면 바뀐다. 흑으로 바꾸면 편도 바뀐다. `PracticeYard/YardPieces.cs`.
> - **눈싸움:** 눈 위에서 Q를 0.5초 누르면 뭉치고 왼쪽 클릭으로 던진다. Q를 0.8초 더 누르면 돌을 넣는다(맞으면 1초 넘어짐). `YardSnow*.cs` · `RagdollPawn.Snow.cs` · 숫자 `Core/SnowRules.cs`.
> - **12-28 심사용 빌드에 넣는다**(dy 카드 "28일 빌드에 넣기"). 그 전에 두 사람이 Steam으로 함께 해 봐야 한다: [VALIDATION R1159](Docs/Network/VALIDATION.md) 10 ~ 13번. 시험 빌드는 dy의 PC에 있다(폴더 `12.24-main-1835`, 메뉴 "Build Windows release test"). 이 메뉴의 장면 목록에 튜토리얼과 연습장이 빠져 있던 것을 고쳤으니(`0b2cda26`) 심사용 빌드도 그 뒤에 만든다.
> - AI가 Unity에서 돌린 연습장 자동 점검 201개 통과(`042171b0`). 흑백이 편까지 바꾸는 것, 눈덩이가 편을 가리지 않는 것, Q 키, 모든 숫자는 AI가 고름. 자세한 것은 [연습장 설계 §6-D](Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md).

> **R1155 · 2026-12-23 ~ 24 · JY 브랜치(`JY-skills-graphics-ai`) 합치기, 붙잡기 탈출, 스킬 둘 버프:**
> - **붙잡기 탈출(12-24):** 클릭 수를 세는 대신 클릭마다 실제로 준 반발력을 쌓아, 붙잡은 손들이 버티는 힘(한 명 1700, 한 명마다 +50 %, 2.5배까지)을 넘으면 풀린다. dy "이 게임이 물리 게임이잖아 … 그게 일정량 넘어지면은 탈출하는 걸로 알고 있거든", "몰라 너가 알아서 진행해줘봐". JY PC에서 잰 값: 한 명에게서 2.9 ~ 4.2초, 둘 5.8초, 셋 7.8초. 되돌리는 스위치 `RagdollTuning`의 `struggleByForce`(1 = 반발력, 0 = 24번). [랩 문서 "버둥대기"](Docs/RagdollLab/README.md), `Core/StruggleMeter.cs`.
> - **클릭에 반응하는 연타 UI(12-23):** `GripHudGui.cs`. "먼저 잡은 사람이 더 세게 당긴다"는 설정은 코드에서 찾지 못했다.
> - **스킬 버프(12-24):** 폰 대각선 공격 넘어짐 1 → 1.5초, 퀸 무엄하다! 5 → 6초 · 이동 50 → 40 %. dy "조금 더 버프", **숫자는 AI가 고름.** `PawnRushSkillParams`의 `DiagonalFlop` · `BaseTiny*`.
> - **합친 것:** JY의 스킬 · 코스 그래픽 · 봇. 스킬 변경은 모두 의도한 것이라 유지하고, 임시 그래픽은 심사 빌드에 그대로 넣은 뒤 심사용 여섯 맵부터 최종본으로 바꾼다(dy 12-24).
> - **번호:** 반발력(처음 R1158)과 스킬 버프(처음 R1157)는 main이 그 번호를 먼저 써서 여기로 모았다. 지난 커밋 제목에는 옛 번호(R1157 · R1158 · R1162 · R1163)가 남아 있다. 볼 것은 [VALIDATION R1155](Docs/Network/VALIDATION.md).

> **R1152 · 2026-12-24 · 봇: 심사용 다섯 코스는 사람 기록에서 만든 '준비된 길'로 간다:** dy "맵마다 지정해둔 프리셋이고 … 굳이 실시간 길찾기가 필요할까 싶긴 해 … 암튼 너 추천대로".
> - 1-1 · 1-2 · 2-1 · 2-4 · 3-2에서 봇이 `Assets/Resources/BotRoutes/`의 길 파일을 따라간다. JY PC에서 화면 없이 잰 스물아홉 판에서 모든 판 12명 전원 통과, 봇이 쓰는 시간도 크게 줄었다(정원 평균 32 → 1.4 ms). 국왕 작전실과 나머지 코스는 전의 길 셈이라 길도 렉도 전과 같다.
> - **길 파일 공개:** 저장소가 공개라 dy가 허락한 맵의 `.bytes`만 올린다. 원본 기록은 올리지 않는다. 규칙과 만드는 법 [BOTS §9](Docs/Network/BOTS.md), 볼 것 [VALIDATION R1152](Docs/Network/VALIDATION.md).

> **R1151 · 2026-12-24 · 왕실 독수리: 자연스러운 날갯짓, 표정, 감정표현에 대답하기:**
> - **지금 들어 있는 것(셋째 안):** main의 Tripo 독수리를 메시와 텍스처 그대로 쓰고 움직이는 곳만 자른 모델(46,227 삼각형 · 뼈 71), 느리고 깊은 날갯짓, 표정 열 가지, 앉은 독수리가 8 m 안 폰의 감정표현에 대답. 연습장 · 폰 러쉬 구제 · 오프닝이 한 코드(`Gameplay/EagleBody*.cs`)를 쓴다. **코드와 모델은 한 짝이라 되돌릴 때는 함께 되돌린다.**
> - **만드는 중(12-24 낮):** dy가 준 원화로 멀티뷰를 새로 그리고 Tripo로 몸과 날개를 한 번씩 뽑았다(합쳐 115 크레딧, dy 승인. **더 쓰려면 다시 묻는다**). 날개는 통째로 뽑아 깃 경계에서 나눴고 큰 깃이 한 장씩 움직인다(dy에게 영상으로 보임). 몸을 손본 뒤 뼈대 · 움직임 · 표정을 옮긴다. 아직 게임에 없다.
> - 일부러 뒤에 남은 고수를 못마땅하게 보는 이스터에그는 넣지 않았다(dy가 생각 중). [만드는 법](ArtSource/Tutorial/README.md), 볼 것 [VALIDATION R1151](Docs/Network/VALIDATION.md).

## 1. 현재 상태 스냅샷

지금 상태만 적는다. 줄마다의 자세한 옛 설명은 [기록 보관 §2](Docs/Archive/HANDOFF_LOG_R966_R1144.md)에 있다.
따로 적지 않은 것은 모두 main에 있고, **사용자 Unity · Steam 확인 여부는 [VALIDATION](Docs/Network/VALIDATION.md)의 표가 기준**이다.

| 항목 | 현재 상태 |
|---|---|
| 프로토콜 | `develop`은 **v100**(R1175), main은 **v94**(R1155)라 서로 못 만남(`SteamSession.Protocol`), 연습장 방 `yardv` 3(R1159). 번호마다 바뀐 것은 `SteamSession.cs`의 주석과 [SESSION](Docs/Network/SESSION.md) |
| 작업 브랜치 `claude/project-thread-aitxma` | **12-24 저녁에 main에 합침(dy).** `JY-skills-graphics-ai` 전부 + R1151 · R1152 · R1155 · R1156 · R1159가 main에 들어 있다. 12-28 Steam 심사용 빌드는 합친 뒤의 main에서 만들 수 있다 |
| 작업 브랜치 | **메인 기획자의 작업은 main에 넣기 전까지 모두 `develop` 하나에 올린다**(사용자 12-24, R1179). main에는 사용자가 말할 때만 합친다. dy · JY · 승규 쪽 브랜치는 그대로 |
| 작업 위치 | main 폴더에서 직접 작업(메인 기획자 PC는 `C:\Users\dua07\GitHub\ChessFighter`). 사용자가 새로 요청하기 전에는 추가 워크트리를 만들지 않는다(T13, R496) |
| Unity | 6000.3.11f1, Windows, URP 17.3, 레거시 Input Manager(Old) |
| 렌더 설정(R719) | URP `PC_RPAsset`(Forward+ · SRP Batcher), `Mobile_RPAsset`('낮음' · Forward). **GPU Resident Drawer · GPU 가림 컬링은 끔**(승규 결정 11-19, [GPU_RESIDENT_DRAWER](Docs/Environment/GPU_RESIDENT_DRAWER.md)) |
| 개발 중인 모드 | 폰 러쉬 · 소드 파이트. 폰 러쉬 개선판은 따로 된 모드 `pawnrush_fun`(R1018, 순위 안 셈). Queen of the Hill은 R497에 폐기 |
| 랜덤 매칭 인원 | 폰 러쉬는 5 대 5만(R1147, `MatchFormat.PawnRushSix` = false), 소드 파이트는 4 대 4만(R1011). 방 생성은 3 ~ 6명 |
| 폰 러쉬 한 판(R688) | 여섯 구간: 장애물 1 → 미니게임 1 → 장애물 2 → 미니게임 2 → 장애물 3 → 엔딩. 목록은 `Assets/Settings/PawnRushSections.asset`(`prefabs` = 경기에 나옴, `drafts` = 코스 시험과 방 생성의 "코스"에서만). `develop`에서는 두 미니게임이 앞 장애물 구간 끝의 공간에서 열리고 그 사이에 복도가 없다(R1178, [문서](Docs/PawnRush/SECTION_COURTS.md)) |
| 경기에 나오는 구간 | 장애물 1: 수로 정원 · 왕실 마차뜰 / 장애물 2: 대계단 현관홀 · 대연회장 / 장애물 3: 국왕 작전실 · 왕의 서재 · 왕실 천문대 · 왕실 금고실 · 왕실 옷방 / 미니게임 1: C · D · A / 미니게임 2: B · E · F · J · G · H · I / 엔딩: E 왕좌 계단 |
| 초안 구간(`drafts`) | 룩 성벽길 · 나이트 마구간 · 깃발 연무뜰 / 왕실 시계탑 · 초상화 회랑 · 왕궁 주방 / 국왕 집무실(R1126 안 A) / 엔딩 A ~ D |
| 폰 러쉬 온라인 | 로비의 폰 러쉬 = `PawnRush_Round`(매치 번호로 판 결정, 골 팀 과반 승리). Course01은 `Assets/Prototype/PawnRush`에 남고 로비에서는 안 엶 |
| 미니게임 규모(R543) | 크기 · 개수 · 진척이 경기를 시작한 인원(3 ~ 6)에 따라 달라짐(Core `MiniGameScale`, [규칙 §14](Docs/PawnRush/PAWN_RUSH_MINIGAMES_v1.md)) |
| 낙오자 구제 | 쉬운 길 14비트(R1055 ~ R1059) + 독수리 구간 스킵(R1131, [문서](Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md)) |
| 폰 러쉬 스킬 | 체계 R965(기본 칸 2개, 스킬트리 F2는 방 생성 방의 방장만) · 만났을 때의 규칙 R1034 · 팀 재질 R996 · 아이콘 R1158 · JY의 스킬 변경과 대각선 공격 · 무엄하다! 버프(R1155) |
| 붙잡기 탈출(R1155) | 클릭마다 준 반발력을 쌓아 버티는 힘을 넘으면 풀림. 한 명에게서 3초 안팎, 잡은 사람이 한 명 늘 때마다 +50 % → [랩 "버둥대기"](Docs/RagdollLab/README.md) |
| 왕실 독수리(R1151) | 연습장 · 폰 러쉬 구제 · 오프닝이 한 코드. 표정 열 가지, 폰의 감정표현에 대답 → [만드는 법](ArtSource/Tutorial/README.md) |
| 🔒 소드 파이트 | 확정판 하나(`SwordVariant.Final`, R1025). **§4 규칙 16 — 사용자 본인 말 없이는 바꾸지 않음** |
| 네트워크 | 폰 러쉬 6 대 6(R1134)과 소드 파이트 4 대 4(R1054)는 스냅샷 초당 60장 + 안정장치. 경기 중에도 물리 담당이 넘어감(R536 · R1052). 방장이 아닌 사람의 스킬 판정은 누른 사람이 본 그림으로도 고름(R1137) |
| 봇 | 시험 규칙인 방에서 물리 담당 PC가 규칙 기반 두뇌를 돌림(R1124, 비용 고침 R1149 → [BOTS](Docs/Network/BOTS.md)). 심사용 다섯 코스는 준비된 길로 가고(R1152) 막히면 스스로 빠져나옴(R1156) |
| 매칭 연습장(R1159) | 다른 기물 · 흑백 · 눈싸움 → [연습장 설계 §6-D](Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md) |
| 로비 · 메뉴 | R1135 ~ R1148 · R1157 · R1160 · R1161 · R1164(꾸미기 → 상점) · R1169(모드 카드) · R1172(연습장 메뉴의 메달): 로비 · 모드 선택 · 방 · 매칭 · 결과 · 경기 메뉴 · 연습장 · 튜토리얼이 한 벌 → [UI](Docs/Architecture/UI.md). 칼 스킨 15종은 모양만, 값과 보상은 임시 |
| 전적 · 순위 | 화면은 R1161([UI §3-3 · §3-6](Docs/Architecture/UI.md)). Steam 순위표는 폰 러쉬 · 소드 파이트 둘, 순위 판만 셈(랜덤 매칭 · 봇 없음 · 각 팀 사람 2명 이상 · 20판부터, R745). 방 생성 판은 따로 셈(R1052) |
| 언어(R747) | 한국어 원문이 키. 영어 · 간체 중국어 켜짐, 러시아어는 `@ready 0` |
| 시험 규칙(임시) | `NetworkRuntime.TestRulesInEveryBuild` = **true**: 모든 빌드가 1 대 1부터 시작 · 공개 방 봇 · 로그 공유(R1013). **출시 전에 false** |
| 시험 기록 | 플레이 로그 공유 [PLAY_LOGS](Docs/Network/PLAY_LOGS.md) · 움직임 기록(R1116 · R1125) [PLAY_RECORDS](Docs/Network/PLAY_RECORDS.md) |
| 빌드 · Steam App ID(R523) | exe 옆에 `steam_appid.txt`(480)가 저절로 생김(`SteamAppIdBuildStep`) |
| Unity 메뉴 | ChessFight 아래 Pawn Rush / Sword Fight / Prototype / Development |

**미니게임 · 맵 모델링에서 사용자가 정한 것(11-07 ~ 11-08):**
- 입구 · 출구의 크기와 위치만 맞으면 Unity의 건축 구조(천장 등)는 바꿔도 된다. 목표는 참고 사진과 똑같이. 게임 장치(문 · 다리 · 밧줄 · 손잡이)의 판정은 따로 확인한다.
- 불빛과 흔들리는 천은 코드로 만든다. 등불 · 촛불은 불 없는 몸체만 모델로.
- 벽은 끊김 없이 이어져 보여야 한다. 벽 모듈은 살짝 겹쳐 전체 길이를 덮는다.
- 금색은 사용자 에셋의 금색에 맞춘다.
- 에셋 사진(GPT 시트)을 줄 때는 "Tripo 권장 면 수: 시트 전체 약 N" 한 줄과 근거를 함께 준다(손질 뒤 목표의 3 ~ 5배).
- 다른 미니게임이 이미 만든 모델 · 재질과 겹치는 부품은 새로 요청하지 않고 가져다 쓴다. **단, 벽 · 창 · 천장 같은 건축 구조물은 방마다 그 컨셉대로** 만든다.

## 2. 무엇이 되고 무엇이 안 되는가

- R1034: 폰 러쉬 스킬의 '만났을 때' 규칙은 `RagdollPawn.SkillPriority.cs` 한 파일에 모여 있다(표는 [스킬 우선순위 §7](Docs/Skills/PAWN_RUSH_SKILL_PRIORITY_v0.1.md)). **새 스킬을 넣거나 고칠 때 같이 볼 것:** ① 대상을 고르는 곳에서 벽 가림 `InSight4`와 보호 `SkillUntargetable`을 본다 ② 상태는 `GiveCc`로만 걸고, 돌려주는 `bool`(걸렸는지)을 보고 뒤따르는 것(추가 날리기 · '한 번' 차감 · 알림)을 준다 ③ 몸이 나가는 스킬이면 `MovesBody4`에, 서서 유지하는 스킬이면 `HoldBreaks4`의 끊김에 넣는다 ④ 속도를 직접 정해 날리면 `CcThrow4` · `CapAmplified4`를 거친다(쪼꼬미 2배 · 12 m 상한) ⑤ 바닥에 까는 것은 `OnWall4` · `AimFloor4(…, true)`로 벽 위를 피한다 ⑥ 화면 쪽(`PawnRushSkillFx`)이 대상을 따로 골라 그리는 표시는 판정과 같은 조건을 보게 한다(힘세지기의 '들 수 있음' 칸 ↔ `RagdollPawn.JyLiftBarred4` — 판정만 고치고 표시를 두면 못 드는 적 밑에 칸이 깔린다). 부활 경로를 새로 만들면 `RagdollPawn.RespawnGuard()`를 부른다(지금 넷: `SteamPawnRushLink.CheckRespawn` · `PutBack`, `RagdollDriver`, `LabGame.Respawn`) — 깜빡임은 그 순간(`SkillFxKind.RespawnGuard`)을 받은 화면이 스스로 한다. 몸을 숨기는 새 효과는 `forceRenderingOff`를 쓴다: 깜빡임이 `Renderer.enabled`를 쓰므로 서로 되돌리지 않는다. 규칙을 바꾸면 방장과 참가자의 판정이 갈리므로 `SteamSession.Protocol`을 올린다(지금 값은 §1).
- R694(로비 시스템 2단계)에서 한 것: 방 화면 = `MatchLoader.RoomScreen` + `LoadingScreenView.Room.cs`(상태 `LoadingState.Room` · `CanSit` · `CanMove` · `Spec*`), 자리 = `SteamSession.TakeSeat` · `MovePlayer` · `SeatNow`(방 채팅 요청 `seat` · `move`), 관전자 = `spectators` · 방 데이터 `spec`(명단 밖, 대기실에서만), 나눠 앉히기 = `SeatApart`. **3단계(경기 관전)를 할 때**: 관전자를 경기 패킷을 받는 사람에 넣고(지금은 명단 기준), 로딩 대기(`load`) · 시작 멤버(`starters`) · 결과 화면에서 빼거나 따로 다루고, 폰 없는 관전 카메라를 만들고, `HostCanStart` · `SeesRoomReady`의 '관전자가 있으면 시작 안 함'을 푼다. 방 화면 위에 채팅 창을 띄우는 것도 남았다.
- R693(로비 시스템) 1단계 때의 메모: **2단계 방 화면**은 `MatchLoader`의 Matching 단계(입장 화면 — 카드, 방장의 시작 · 양도 · 강퇴)를 방 생성 방에 켜는 데서 시작한다(`EntranceWhileSearching` · `PublicMatching`을 방 생성 방 조건으로). 자리 옮기기는 자리 예약이 파티 묶음(`TeamReservations.Group`) 단위라 묶음을 나누는 규칙이 필요하고, 관전석은 명단(`roster`) 밖의 방 멤버라 방 정원(12) · 방 데이터 · 경기 패킷을 받는 사람 · 로딩 대기(`load`)를 같이 바꾼다. 그림의 배치(관전석 아래 한 줄, 두 팀 목록이 가운데서 만남)가 사용자가 고친 것이다. 공개 방의 자동 시작 시간은 `SteamSession.QuickStartSeconds`(시험 틀 `SessionFlowTests.Quick`은 기본이 '안 함').
- R691: 미니게임이 판의 어느 자리에서 나오는지는 `MiniGamePrefabMenu.Pool`이 정한다(초반 3종 = 첫째 자리, 중반 4종 + 후반 3종 = 둘째 자리). `Zone`은 방의 아트 세트(천장 높이 등)일 뿐이다. 미니게임을 다른 자리로 옮기거나 새로 넣을 때 같이 볼 곳: `Assets/Settings/PawnRushSections.asset`의 슬롯 목록(순서 = `MiniGamePrefabMenu.Games` 순서, 판 뽑기가 이 순서를 쓴다), `MiniGamePrefabValidation`의 개수(3 · 7), 코스 이름표 `Resources/Loading/PawnRushCourse.txt`(Play · 빌드 때 다시 써짐), 코스 공개 그림 `Resources/Loading/CourseReveal/<프리팹 이름>.jpg`, 그리고 `SteamSession.Protocol`(뽑기가 달라지면 올린다). 광장 번호 · 승격 발판은 방이 아니라 슬롯에서 온다. `PawnRushSections.SlotNames`('미니게임 1 · 2')는 에디터 목록 이름이라 그대로 두었다.
- R688: 한 판의 구간 수 · 순서는 Core `PawnRushSections`(`SlotCount` · `Kind` · `SlotNames`), 슬롯마다 나올 프리팹은 `Assets/Settings/PawnRushSections.asset`. **국왕 알현실(진짜 엔딩)이 만들어지면** 그 프리팹(안에 `FinishZone` 하나, `SlotKind.Final`)을 마지막 슬롯 목록에 넣고 `Final_AudienceHall_Temp`를 뺀다 — 결승은 `CrownFinish`가 판에서 처음 찾은 `FinishZone`이다. 구간을 넣고 빼면 입장 화면 이름표(`Resources/Loading/PawnRushCourse.txt`, Play · 빌드 때 다시 써짐)와 코스 공개의 시각(`LoadingScreenView.Reveal.cs`의 `DotAt` · `CountAt` — 미니게임 패널 수는 `Kind`에서 셈)을 같이 본다. 작전실 파일 이름(`Final_WarRoom`) · `WarRoomSection.Id`는 그대로 두었다(이름만 '국왕 작전실').
- R686: 나이트의 길(J)의 길 모양 · 기물 자리 · 누름 통은 Core `KnightRoad`(갈래 `LaneA` ~ `LaneG`, `PressSquares`, `KingSquare`, `PressHold` 8초), 인원수별 갈래 · 기물 · 통 크기는 `MiniGameScale.KnightLanes` · `KnightPieces` · `KnightSquareSize`(Core 시험 "R686 J knight's road …"가 본다). 게임이 만드는 물체 이름(`Road xx` · `Jump pad xx` · `Piece xx`)을 바꾸면 세탁장 모델(`MiniGameModels.Laundry`)이 안 붙는다. 저장된 미니게임 프리팹의 진행 경로는 옛 외길 (`KnightRoute.Squares`) 그대로다 — 미니게임 안의 진행은 팀 진척도라 영향 없음. 기물을 잡는 조건은 `KnightRoute.Takes` 한 곳.
- R682: 순위 · 진행도는 `PawnRushStandingsHud`(그림 · 어디에 있는지) + Core `PawnRushStandings`(순위 · 목록 줄 · 칸 너비, Core 시험 "R682 …"). 구간 안의 진행은 그 구간의 `ProgressPath`로 재므로 **새 구간을 만들면 `ProgressPath`를 꼭 넣는다**(없으면 입구 → 출구 직선으로 대신 잰다). 화면 위쪽 가운데는 이 띠 자리다 — 거기에 뭔가 더 그릴 때는 `PawnRushStandingsHud.Showing` · `Bottom`(띠 아랫변, 화면 픽셀)을 보고 그 아래에 그린다(`CrownFinish` · `MiniGameSection.Guidance`가 그렇게 함). 선수는 `CrownFinish.Register`로 등록된 것만 보인다. R1010부터 폰 러쉬 경기 HUD(순위 띠 · 스킬 칸 · 기력 · 잡힘 · 미니게임 카드)는 공용 `Game/HudGlass.cs`(연기 유리 · 금 선 · 글꼴 · 아이콘 · 마우스 그림)로 그리고, 캔버스 1280 × 720 기준 `HudGlass.Scale`(화면 높이 / 720)로 키운다 — 새 HUD 조각도 이걸 쓴다.
- R680: 대계단 홀의 장애물 숫자는 **세 군데가 같아야 한다** — 빌더 코드(`GrandStairHallBuilder.Beats.cs`: 다시 구울 때 쓰는 값), 구운 프리팹(`Mid_2-1_GrandStairHall.prefab`: 지금 게임이 읽는 값 — 굴림 · 샹들리에는 컴포넌트 칸, 해머 · 바람 · 낙하 기물 · 기사는 중첩 프리팹의 덮어쓰기 값), Core 규칙의 기본값(`SeededSchedule.cs`: 시험이 보는 값). 코드만 고치면 게임은 안 바뀐다. 정원은 Play 때 코드로 지으므로 코드만 고치면 된다. 주기를 줄일 때 **예고 시간과 타격 순간의 속도는 되도록 그대로 두고 쉬는 시간을 줄인다**(빠른 kinematic 물체는 폰을 쳐 낸다, R531). 모든 PC가 같은 시계로 계산하므로 숫자를 바꾸면 프로토콜을 올린다.
- R679: 경기 중에 마우스로 누르는 화면을 새로 만들면 떠 있는 동안 `GameSettings.PointerTaken`을 세운다(안 세우면 카메라가 그 클릭에 커서를 다시 잠근다 — 승격 카드가 그래서 안 눌렸다, [PITFALLS R679](Docs/Environment/PITFALLS.md)). 엔딩 포탑의 대수 · 자리는 `Course01v4Builder.WarRoomEnding.cs`의 `WarRoomTurretCount` · `WarRoomTurretSpots`, 간격은 Core `TurretVolleys.Period`(Core 시험 "War room turret volleys …"도 같이), 탄 굵기는 `LibraryRookTurret`의 `DirectRadius` · `InnerRadius` · `OuterRadius`(volley 값) — 바꾸면 프로토콜을 올리고 `WarRoomEndingValidation`을 사본에서 돌린다. 미니게임 하는 법 문구는 Core `PawnRushMissions.HowTo`(" · "로 두 마디, 개수는 적지 않음 — Core 시험이 본다). 낙하 · 복귀 안내는 `PawnRushFallNotice`(코스 규칙 이벤트만 듣고 아무것도 안 보냄), 승패 음악은 `ResultMusic.Play(host, won)`.
- R683: 소드 파이트 규칙의 단계 진입은 `SwordMatchRules.TakeEntered`로 받는다(단계 앞뒤 비교 금지 — 경기를 끝내는 낙하 득점은 스텝 뒤쪽에서 난다). 경기의 끝(`ended`)은 결과를 본 PC가 물리 담당이 되면 이어받는다. UI Toolkit `filter`를 코드로 걸 때는 내장 셰이더가 빌드에 있는지 본다(Always Included Shaders, `LoadingScreenView.SoftenStage`). Steam P2P 전송은 `SteamSend` 깃발로만 한다. 모두 코드 · 자동 시험까지, Unity · 빌드 · Steam 확인 전.
- R644: 대기실은 물리 담당이 나가거나 꺼져도 같은 방에서 성능 1등이 이어받는다(방 주인은 새 물리 담당이 답한 뒤에 옮김, 꺼진 방 주인은 Steam이 뺄 때까지 명단에서 숨김, 그동안 시작 · 새 자리는 대기). 꺼진 사람은 3초 뒤 자리에서 빠지고 파티원은 남는다. 프로토콜 v40 — R640 빌드와 못 만난다. 세션을 고칠 때 `Tests/Network/FakeSteam.cs`의 `DataDelay`(방 기록 지연)를 켠 시험도 같이 돌린다.
- R1052: 경기 중에도 물리 담당은 대기실처럼 줄을 서서 넘긴다(`HostElection.FollowLine` · `Line` — 첫째는 바로, k째는 3초 × k 뒤, 멤버 데이터 `past`). 장면 링크가 3초 넘게 못 들은 플레이어에게는 넘기지도, 다음 차례로 적지도 않는다(`SteamSession.LivePeerLost`). 관전자는 게임이 튕기거나 꺼져도 판이 끝나기 전 관전석으로 돌아온다(방 데이터 `watchers`). 방 생성 판은 전적에 '탈주'를 안 남기고 따로 센다(`MatchRecord.Custom`, 전적 탭 '방 생성 판').
- R641 ~ R643: 폰 스킬은 14° 넘게 비스듬히 맞으면 넘어지고(넘어뜨림 4.5 · 2.2), 폰 러쉬에서 잡히거나 잡으면 `GripHudGui`가 표시(소리 없음, 소드 파이트 없음), F · G · H · I는 클리어 때 파란 폭죽 없음(G 휘장 · H 체스판, F · I는 문만 열림 — `MiniGameGateMoment` 하위 3개). 모두 컴파일 · Core까지만, Unity 화면은 못 봄. 미니게임 문 연출을 새로 넣을 때는 `IGateFx`를 붙이고 `sfx_gate_open`을 직접 부른다(공용 길은 IGateFx가 없을 때만).
- R640: 소드 파이트는 떨어져도 처음 고른 기물로 돌아오고 폰 빼앗기가 없다(경기 내내 기물이 안 바뀜). 규칙을 고칠 때 Core 시험 "Sword Fight prototype: … (R640)"도 같이 고친다. 결과 화면에서 나가는 것은 어느 PC든 탈주가 아니다.

- R542 이름표는 각 PC에서 자기 카메라 기준으로 그린다. 세션의 체스파이트 닉네임과 현재 기물을 사용한다.

- **현재 편집할 폰 러시**: `ChessFight → Pawn Rush → Open Section Test`.
- **로비 경기 장면(R508)**: `ChessFight → Pawn Rush → Open Match Round`(`PawnRush_Round`). 혼자 Play하면 오프라인 판(구간 시험과 같은 키, 골에 서면 1/1 과반으로 승리 → 결과 장면). 온라인은 Intro/Lobby에서 폰 러쉬 매칭.
- **미니게임만 선택**: `ChessFight → Pawn Rush → Open Mini-game Prefab Test`; 숫자1~0, F5 팀, F8 다시 시작(R543: 그때마다 새 씨앗), **F9 인원 규모 3 ~ 6**(R543, 처음은 5 대 5, 왼쪽 위에 지금 규모 · 씨앗).
- **미니게임 규모는 경기를 시작한 인원으로(R543)**: 10종의 크기 · 개수 · 진척은 팀 인원(3 ~ 6)에 따라 Core `MiniGameScale`이 정한다. 미니게임의 숫자를 고칠 때는 게임 코드의 상수 대신 이 표를 고치고(Core 테스트 "R543 …"가 한 사람 몫 ±20%를 본다), 개수 · 자리가 달라지는 것에 붙는 모델은 낱개로 건다([PITFALLS 82](Docs/Environment/PITFALLS.md)). 온라인에서는 모든 PC가 방의 `seats`에서 같은 인원을 읽고 경기 중에는 안 바뀐다.
- **엔딩 구간(작전 회의실)의 포탑 · 출구(R616)**: 구간 라운드의 작전 회의실은 구역 E의 방을 지은 뒤 `Course01v4Builder.WarRoomEnding.cs`가 바꾼다 — 포탑 4대(자리 `WarRoomTurretSpots`, 탑 높이 `WarRoomTurretTower`), 3초마다 한 대(Core `TurretVolleys`: 간격 · 뽑는 규칙을 바꾸면 Core 테스트 "R616 …"도 같이), 큰 문 = `PushGate`(`Dress`로 조형에서 자른 문짝을 입힘), 문 뒤 임시 엔딩 = `WarRoomEnding`(진짜 엔딩 공간이 생기면 이 함수 자리에 — 문 · CP1 번호 · 결승 종류는 그대로). 방 자체(`Course01v4Builder.Library*`)를 고치면 승규 님 SeoungTest 구역 E도 같이 바뀌고, 이 파일에서 고치면 구간 라운드만 바뀐다(구역 E는 룩 3개 그대로). 점검은 `ChessFight → Pawn Rush → Validate → War Room Ending (Play)`. 사용자 확인 전.
- **맵 프리팹 하나씩(R507)**: `ChessFight → Pawn Rush → Open Map Test`; `[` `]` 맵 바꾸기, F5 다시 짓기, T 폰 옮기기. 팀원 맵 왕실 마차뜰(`Assets/Prefabs/PawnRushMaps/RoyalCarriageYard`)과 장애물 시험장이 들어 있다. 새 맵 만들기 · 장면 재생성은 `Development → Map Authoring`.
- C/D/A는 초반, B/E/F/J는 중반, G/H/I는 후반 후보로 슬롯2/4/6에3/4/3개 등록돼 있다.
- 슬롯1 정원 또는 마차뜰 → 슬롯2 초반 미니게임 → 슬롯3 홀 → 슬롯4 중반 미니게임 → 슬롯5 임시 바닥 → 슬롯6 후반 미니게임 → 슬롯7 작전 회의실로 이어진다(R508). R517부터 구간과 구간 사이마다 10 m 복도(초반 성벽 통로 · 중반 궁 복도 · 후반 대리석 회랑, [구간 §3](Docs/PawnRush/PAWN_RUSH_SECTIONS.md)). R1178(`develop`)부터 장애물 구간과 그 뒤의 미니게임 사이에는 복도가 없다.
- 미니게임의 건축·장식은 저장된 프리팹이다. Play에는 Game socket의 기능 게임만 다시 설치한다.
- 자동 완료(F6/ForceComplete)는 이벤트·팀 문 연결 검사다. 실제 장치를 풀어서 달성했다는 뜻이 아니다.
- **폰 러쉬 점프 · 다이빙(R513)**: 점프는 바닥 기준 늘 같은 높이(골반 1.09 m), 착지 0.12초 전 미리 누른 점프도 나감, 다이빙은 배로 수평 자세를 끝까지 잡음(높은 곳에서도 공중제비 없음). 폰 러쉬 기물만이고 스킬이 나르는 점프(폰 F → Space) · 소드 파이트는 예전 그대로.
- **지금은 모든 빌드가 시험 규칙(R540, 임시)**: `NetworkRuntime.TestRulesInEveryBuild`가 `true`인 동안 출시 빌드도 1 대 1부터 시작 · 공개 방 봇 · F9. **출시 전에 `false`로 돌린다.** 빌드 종류로 갈리는 규칙을 새로 넣을 때는 `Debug.isDebugBuild`가 아니라 `NetworkRuntime.TestRules`로 묻는다(치트 키처럼 개발 빌드에만 둘 것은 빼고). R1013 플레이 로그 공유(로그 보내기 · 설정의 '플레이 로그' 쪽)도 시험 규칙에서만 돌므로 `false`로 돌리면 함께 꺼진다 — 다른 사람의 로그를 받는 장치가 출시 빌드에 남지 않게 한다([PLAY_LOGS](Docs/Network/PLAY_LOGS.md)).
- **시작한 경기에는 시작 멤버만(R538)**: 경기 중에 새 사람이 들어오는 길은 없다(매칭 검색도, 방 번호도). 나간 사람만 `Rejoin()`으로 자기 자리에 돌아온다(방 데이터 `starters`). 그래서 경기 장면 코드는 '중간에 처음 보는 플레이어가 생긴다'는 경우를 따로 다루지 않아도 되지만, **자리를 비웠다 돌아온 PC는 그동안의 일을 모른다**: 호스트만 알던 값은 코스 상태로 보내야 한다(체크포인트 · 기물은 CFP6로 보냄, [PITFALLS 80](Docs/Environment/PITFALLS.md)).
- **방장과 물리 담당 PC는 다른 것(R533)**: '방장' = 방을 만든 사람(게임 시작 · 강퇴 · 양도, `SteamSession.Manager` · `IsManager`), '물리 담당' = 모든 캐릭터를 계산하는 PC(`Host` · `IsHost`, 성능 1등). 화면 · 로그의 '방장'은 이제 관리 방장이다. 코드의 `Host`는 그대로 물리 담당이고, 시작 · 봇 · 강퇴 같은 관리 버튼은 `IsManager`로 켠다(방 데이터는 물리 담당 PC만 쓸 수 있어 방장은 요청을 보냄). 탈주 벌칙(`LeavePenalty`)은 빌드에서만 세고 막는다. (R536) 물리 담당은 **경기 중에도** 사람이 드나들 때마다 1등(10% 이상 좋을 때)에게 넘어간다(`ElectLive`): 경기 도중 `Host`가 바뀌는 일이 전보다 잦다고 보고 짠다.
- **튕겨 나간 폰은 곧바로 되살림(R531)**: 골반이 50 m/s를 넘으면(물리 엔진이 쳐 낸 폰) 방장 · 오프라인 모두 마지막 체크포인트로. 스킬이 몰고 가는 비행(킹의 부름 · F1 비행)은 뺌. 움직이는 장애물의 자세가 한 프레임에 크게 건너뛰는 곳은 `Obstacle.JumpsBetween`으로 끊김이라고 알릴 것(PITFALLS 78).
- 정원·홀·작전 회의실의 일부 아트는 Play에 만들어진다. 편집 모드의 빈 루트만 보고 자산 누락으로 판단하지 않는다.
- **빌드(R523)**: File › Build Profiles로 어느 폴더에 뽑아도 exe 옆에 `steam_appid.txt`가 생기고, 없어도 게임이 App ID 480을 Steam에 알린다. 팀원에게는 폴더 전체를 보낸다. R523 전에 뽑은 빌드는 exe 옆에 루트 `steam_appid.txt`를 넣어야 Steam에 붙는다([SETUP §4](Docs/Environment/SETUP.md)).
- **Prototype Course01**은 R508부터 로비가 열지 않는다(로비 키 `kingrush`는 그대로 `PawnRush_Round`를 엶). 장면 · 빌드 목록 · `MatchCourse`의 코스 01 경로(뽑기 · 승격 발판)는 남겨 두었다.
- `GameModes.KingRush` 이름과 `ModeRetiredQueenHill = 1` 같은 예약 통신 값은 파일 정리 때문에 바꾸지 않는다.
- Queen of the Hill을 새 모드로 다시 등록하지 않는다. Queen 기물 자체는 다른 모드가 쓰므로 유지한다.
- R508에 구간 라운드를 온라인 경기로 연결했다(코드 · 자동 검사까지). 사용자가 Unity · Steam에서 직접 본 것은 아직 없다 — 확인 전에는 "된다"고 말하지 않는다. 라운드의 미니게임 스테이션에도 R516부터 승격 발판이 있다(코스 01과 같은 자리 · 규칙, 한 판에 6개).
- AI의 컴파일·자동 검사·렌더 관찰과 사용자가 Unity/Steam에서 직접 보고 조작한 확인을 구분한다.

## 3. 진행 중인 일과 다음 할 일

다음 새 요청은 **R1185**부터 기록한다(R1173, R1175 ~ R1181은 `develop`에 있다. R1183 · R1184는 12-25에 main에 바로 들어갔고 아직 `develop`에 없다. dy 쪽 `claude/project-thread-58o39l`도 R1173을 연습장 성벽에 쓰고 있어 번호가 겹친다. R1170과 R1171은 dy 쪽 브랜치도 쓰고 있어 건너뛴다). 다른 세션이 먼저 가져가는 일이 잦으니 쓰기 직전에 §0 맨 위와 REQUIREMENTS 맨 위를 다시 본다. dy 쪽에서 이어지는 일은 새 번호를 받지 않고 이미 가진 R1151 · R1152 · R1155 · R1156 · R1159에 날짜와 함께 적는다(main과 두 번 겹쳤다). **main 밖에서 이미 쓰는 번호:** R1153 룩 성벽길 그래픽 · R1154 옷방 그래픽(`claude/project-thread-kmc770`), R1170 대연회장 새 조명(main의 R1170은 소드 파이트 매칭 영상이다. 이번 빌드에서는 빼고 브랜치 `claude/project-thread-8ltvj4`에 보관, dy 12-24), R1171 캐릭터 모델(`claude/project-thread-0zmpva`).
줄마다의 원문(고칠 숫자의 자리, 되돌리는 법, 지난 결정)은 [기록 보관 §3](Docs/Archive/HANDOFF_LOG_R966_R1144.md)에서 R 번호로 찾는다.

### 3-1. 먼저 할 일

- **R1178 구간 끝의 미니게임 공간(`develop`)**: Unity에서 열 곳의 모습 · 밝기 · 프레임을 먼저 본다(`Tools/Run-SectionCourts.ps1`이 한꺼번에 찍고 잼, [VALIDATION R1178 표](Docs/Network/VALIDATION.md)). 밝기는 `SectionCourtLight.Look` · `Plan`, 모델은 `ArtSource/PawnRush/Courts`의 스크립트에서 고친다. 남은 것: 코스 공개 화면의 미니게임 그림(아직 옛 방), 봇 한 판, 독수리가 구간 끝에서 떠나는 모습.
- **12-28 심사용 빌드:** 그 전에 dy와 친구가 같은 빌드로 Steam에서 [VALIDATION R1159 표](Docs/Network/VALIDATION.md)의 10 ~ 13번을 해 본다. 문제가 나왔는데 고칠 시간이 없으면 `PracticeYardLayout.Winter`를 `false`로(눈이 없는 연습장, 겨울이 지나도 그렇게). 눈사람은 dy가 하자고 하면 따로 만든다.
- **R1151 독수리(새 모델은 아직 main에 없음):** 새 3D의 몸 손질 → 선 자세로 펴기 → 삼각형 줄이고 굽기 → 뼈대 · 움직임 · 표정 옮기기 → Unity 점검. 새 모델이 지금 것보다 나을 때만 바꾼다.
- **R1152 · R1156 봇:** 방 생성 방 + 봇 열하나로 심사용 여섯 코스에서 [VALIDATION R1152 표](Docs/Network/VALIDATION.md)를 본다. 나머지 코스는 길 기록이 끝까지 이어지는 것부터(1-3 · 1-4 · 2-6 · 3-1 · 3-4 · 3-5는 F1 비행 없이 끝까지 간 기록이 더 있어야 함).
- **UI/UX → AI 봇 → Steam 심사**([작업 계획](Docs/Project/WORKPLAN_UI_BOTS_STEAM.md)): 사용자의 촬영 가이드가 오면 모드 그림을 찍어 넣는다(그 전에는 찍지 않음). 심사 빌드에서 플레이 기록 · 로그 공유를 빼는 것(K24)은 Steam 차례에.
- **새 빌드(v94)로 볼 것**, 표는 모두 [VALIDATION](Docs/Network/VALIDATION.md): R1157(가장 먼저 파티로 다시 매칭) · R1158 · R1160 · R1161 · R1163 · R1164 · R1165 · R1166 · R1168 · R1172 · R1149와 R1150(봇 여섯인 판에서 물리 담당 PC의 `[프레임]` 줄) · R1137 · R1138 · R1135.
- **R1134 폰 러쉬 6 대 6 초당 60번**은 세 단계로 본다: PC 2대 + 봇 10 → **방장 + 3명 + 봇 8** → 사람 12명. 방장 Player.log의 `초당 60번 회선 시험` · `물리 담당으로 보낸 …` 줄. 문제가 있으면 개발 빌드 `-latencyBefore=5` 또는 `PawnRushBudgetBytes`를 `128 * 1024`로.
- **R1127 카메라 실루엣(⑥)**: 국왕 집무실 · 초상화 회랑에서 본다. 스킬 밧줄 · 사슬에 감겼을 때와 난간에 바짝 붙었을 때도([VALIDATION R1127 ⑥](Docs/Network/VALIDATION.md) 12 · 13행). 안 보이면 콘솔의 `[CameraSilhouette]` 줄, 그다음 `Tools/Run-CameraSilhouette.ps1`(실루엣을 고친 뒤에도 돌린다).
- **R1131 독수리 구간 스킵**: 메인 기획자가 코스 시험 F6으로 타 보고 피드백. 남은 것은 [문서 §8](Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md) 12차.
- **R1126 국왕 집무실(안 A)**: 메인 기획자가 여섯 군데 고친 판을 다시 달려 본다(특히 기송관). 이 안으로 가면 플레이타임(어림 110 ~ 140초, 목표 150 ~ 180초)을 맞추고, `KingsCabinetValidation` · 봇 `SmartBot.Cabinet` · `CabinetLightLeakCheck` · 쉬운 길 · 모델링 메모를 새 구조에 맞추고, 구조 A · B의 안 쓰는 코드를 걷어 낸다.
- **main 밖에 남은 dy 쪽 브랜치**(합치는 것은 dy가 말할 때): 대연회장 새 조명 R1170 `claude/project-thread-8ltvj4`(dy 12-24 "좋긴한데 이번엔 뺄게"), 룩 성벽길 · 옷방 그래픽 R1153 · R1154 `claude/project-thread-kmc770`, 새 캐릭터 모델 R1171 `claude/project-thread-0zmpva`(심사 빌드를 낸 뒤), 나머지 맵의 봇 R1152 `claude/project-thread-hkz4sz`(만드는 중). 스킬이 부딪치면 [작업 계획 1-2](Docs/Project/WORKPLAN_UI_BOTS_STEAM.md), 봇은 [BOTS "JY 브랜치와 합칠 때"](Docs/Network/BOTS.md). 봇 코드를 고치면 `PawnRushBotRunner.Update`와 `HostedUpdate`를 함께 고친다. 심사판의 움직임 기록과 로그 공유 방침은 승규 님께 먼저 확인한다.
- **R1177 대계단(작업 브랜치)**: main에 합친 뒤 대계단을 달려 보고 왼쪽 우회로의 길이와 난이도, 천장의 밝기를 정한다. 길이는 `StairHallVault.Wall`의 서쪽 끝(-6), 낙하는 `ChandelierSchedule.Landing()`. 이 값을 바꾸면 봇 길(`detour_routes.py`)과 프로토콜도 함께.
- **봇 시험**은 F12(장애물 시각을 온라인 크기로)를 켜고도 한 번 돌린다.

### 3-2. 사용자의 답을 기다리는 것

| 분야 | 정할 것 |
|---|---|
| 구간 끝의 공간(R1178) | 초반 다섯 곳이 같은 왕궁 정면으로, 중반 다섯 곳이 같은 윗궁 문으로 끝나는 것이 좋은지(AI가 고름), 열 곳 가운데 분위기를 바꿀 곳 |
| 붙잡기 탈출(R1155) | 걸리는 시간이 알맞은지(빠르게 하려면 `struggleGripForce`와 `struggleFastest`를 함께 줄인다). 승규 님이 말한 "먼저 잡은 사람이 더 세게 당긴다"를 어디에 넣었는지 |
| 스킬 버프(R1155) | 대각선 공격 1.5초, 무엄하다! 6초 · 이동 40 %가 알맞은지 |
| 독수리(R1151) | 일부러 뒤에 남은 고수를 못마땅하게 보는 이스터에그를 넣을지(표정과 부르는 자리 `CourseEagleBird.Feel`은 준비됨) |
| 상점 | 왕관 값 · 보상 · 판매 방식([수익 모델](Docs/Project/MONETIZATION.md)), 최소 · 권장 사양([제안](Docs/Project/SYSTEM_REQUIREMENTS.md), 사용자가 최적화로 더 낮출 예정) |
| 버그 목록 | '낮음'과 D1 · D3 ~ D6([목록](Docs/Project/BUGS_FOUND_R1134.md)), 이어 하는 방에서 소드 파이트 기물 뽑기가 매번 같은 것 |
| 채팅(R1166) | 1초에 한 줄 제한에 걸리면 지금은 빨간 글씨가 뜨고 글이 칸에 남아 Enter를 다시 눌러야 한다(R61). 1초가 지나면 저절로 보내 줄지 |
| 매칭 | 사람이 적을 때 덜 찬 채 시작 · 봇 채우기 · 인원 구성(H, [SESSION §15-3](Docs/Network/SESSION.md)), 오래 기다린 사람의 검색 지역 넓히기, 방장 고르기에 핑 · 업로드 반영, 남은 빈틈 B(나가는 방 주인의 마지막 기록이 사라짐) |
| 봇 | 왕관 과반에 봇을 셀지(지금 사람만), 봇 낀 판의 순위(지금 제외), 출시 때 매치 봇, 봇에게도 독수리가 오는 것 |
| 폰 러쉬 스킬 | R1034에서 남긴 것: "막힘" · "안 통함" 알림, 눈에 띈 것 둘([우선순위 §10](Docs/Skills/PAWN_RUSH_SKILL_PRIORITY_v0.1.md)) |
| 소드 파이트 | 궁극기 화면 구분의 세 가지([기획서 §9](Docs/Skills/SWORD_FIGHT_ULT_SCREENS_v0.1.md)). 베기 그림 · 베기 소리는 보류(머리말) |
| 경기 HUD(R1010) | 순위가 떨어질 때 "▼ 2", 왕관 발판 빛, 스킬 "쓰는 중" 모양, 영어 조작 안내 단어 |
| 감정표현(R967) | 소드 파이트에 붙일지와 쓸 수 있는 때, 소리 예절, 판매 잠금, 킹 대본([EMOTES §5 · §6](Docs/Project/EMOTES.md)) |
| 그래픽 | URP 데칼 normal blend를 Low → Medium(공용 `PC_Renderer`), 텍스처 63장 원본 줄이기([R961 §6](Docs/Architecture/PROJECT_CLEANUP_R961.md)) |
| 새 맵 z-fighting | stash에 남은 회랑 · 시계탑 · 주방 표 도구 등을 꺼낼지([PITFALLS 163](Docs/Environment/PITFALLS.md)) |
| 구제 | 후반 구간의 구제가 언제 열릴지(R962 ⑤ — R1131 뒤에도 남았는지 먼저 확인) |
| 레벨 디자인 | 룩 성벽길에 따라붙는 구간을 넣을지([시험 안](Docs/PawnRush/Checks/R964_SkillTrial/README.md)) |

### 3-3. 맵마다 남은 일

| 맵 | 남은 일 · 정할 것 |
|---|---|
| 1-4 나이트 마구간(R1072) | 정할 것: 훈련 나이트 '태워 나름' 표시(권함: 바닥 보라 고리), 출구 통과 연출, 마부 장대 미리 미끄러짐, A01 빨간 안장 깔개, Z1 A15 성가퀴 · A07 · A10 색, 바닥 재질 두 갈래, 건초 구멍 등불 세기. 연출은 [합친 기획 §8](Docs/PawnRush/ConceptArt/KnightStablesAssets/FxPlan/README.md) 순서. **주의:** `ks_unity_export.py`는 다시 돌리지 말 것(A12 자리 버그), 날뛰는 말 A01은 Blender를 거치면 귀가 어긋남, 다시 내보낼 땐 `z2_lite.py` → `ks_lod.py` 순서, 다시 구우면 링 모래가 착지 판 밑으로 밀림(PITFALLS 163) |
| 1-3 깃발 연무뜰(R1080) | 정할 것: 팔이 떨어진 새 사람 모델(A 자세), 깃대 색. 사운드는 사용자가 말할 때. 알려진 흠은 구역 NOTES |
| 1-5 룩 성벽길 | 회색 상자(R860 · R866). 깃발 · 사다리에서 정말 떨어지는지 사람 확인. 장치 소리는 회색 상자를 벗어난 뒤 |
| 2-2 왕실 시계탑(R1098) | 정할 것: 문자판 로마 숫자와 색, 작은 종, 다리 밑 물 · 정원, 진자 렌즈 투명도, 까마귀. 남은 제작은 [`PLAN.md` 7절](ArtSource/PawnRush/RoyalClockTowerModels/PLAN.md). 까마귀가 정해지면 꼭대기 공간음을 다시 고름. 못 푼 것: 1판 W1이 다음 구간 체크포인트로 103.7 m 앞에서 되살아남 |
| 2-2 초상화 회랑(R1083) | 소리까지 끝. [`PLAN.md`](ArtSource/PawnRush/PortraitGalleryModels/PLAN.md) |
| 2-5 왕궁 주방(R1097) | 정할 것: 칼 든 요리사의 팔, 그릇장 동쪽 선반, 큰 구리 솥 무늬, 귀로 고를 신호음 A5 ~ A8([소리 문서](Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_SFX.md)). 남은 제작은 [`PLAN.md` 7절](ArtSource/PawnRush/RoyalKitchenModels/PLAN.md) |
| 3-3 국왕 집무실(R1111 · R1126) | 3-1의 확인이 끝난 뒤 모델링([시작 메모](ArtSource/PawnRush/KingsCabinetModels/PLAN.md), 제작 R 번호를 새로 받음). 메모는 구조 A 기준이라 새 구조에 맞춰야 함 |
| 왕실 옷방 | 사용자가 보고 고칠 것과 정할 것(전체 길이, 두 길의 균형, 옷장 지붕 문의 경첩 쪽, 올라타는 곳의 튕김 때문에 **공용 폰 코드를 고칠지** — 설계서 §32.3)은 [설계서](Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md) §28 ~ §35. 큰 상자의 순간이동 · 반지와 왕관의 밀어냄이 온라인에서 한 번씩 같게 일어나는지 확인 |
| 왕실 금고실(R958) | 밸런스는 사용자가 정함: 경비원 `RoyalVaultRules.Guard*`, 길이 `GemPhase` · `BridgeSlot`([문서 §12](Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT.md)) |
| 대연회장 | **R1176의 새 입구 · 들보 · 파이프 칸막이를 사용자가 Unity에서 본다(자동 점검은 12-25에 함).** 큰 북에서 뷔페로 짧게 떨어지는 일과 쉬운 길 검사 셋(P26 · P28 · P29)이 남아 있다. 새 조명 브랜치 `8ltvj4`를 합칠 때 `GfxMapLights.cs`(입구 등)와 `GrandBanquetHallDressing.Hall.cs`가 겹치고, 그 조명은 옛 입구(x 0) 기준이다. 들어가는 복도에서 홀의 꾸미지 않은 바깥벽이 보임: 복도에 지붕을 씌울지, 정면을 모델링할지(R960). 사본 Unity의 `Tools/Run-GrandBanquetHall.ps1`은 R1027 · R1045 · R1059 뒤로 안 돌림 |

### 3-4. 출시 전

- `NetworkRuntime.TestRulesInEveryBuild` = false(봇이 낀 공개 방 · 1명부터 시작 · 로그 공유가 함께 꺼짐), 움직임 기록을 끄거나 익명 키 비밀값을 뺌(R1116).
- 번역: 영어 · 중국어로 직접 플레이 점검, 중국어 원어민 검수, Steamworks 지원 언어와 상점 언어 표. 러시아어는 캡처 · 원어민 검수가 남음 → [UI "출시까지의 번역 일정"](Docs/Architecture/UI.md)
- 효과음 상업 사용 점검(R845의 83개 밖의 소리).

### 3-5. 사용자가 아직 안 본 것(표만 남은 것)

[VALIDATION](Docs/Network/VALIDATION.md)에서 번호로 찾는다. 뒤에 다시 바뀐 화면은 새 번호의 표를 먼저 본다.

- 온라인 · 매칭: R1125 · R1124 · R1118 · R1054 · R1052 · R1051 · R1048 · R1047 · R1037 · R1035 · R1013 · R1011 · R962 · R918
- 폰 러쉬: R1059 · R1058 · R1057 · R1056 · R1045 · R1043 · R1040 · R1034 · R1027 · R1026 · R1025 · R1020 · R1010 · R1003 · R996 · R967 · R966 · R965 · R960 · R958
- 소드 파이트: R1108 · R1049 · R1038 · R1036 · R1015 · R1008 · R995
- 로비 · 그 밖: R1104 · R1100 · R1022 · R1009 · R999 · R964 · R961 · R870 · R845

## 4. 절대 규칙 — 어기면 과거에 실제로 사고가 났던 것들

1. **Active Input Handling은 `Input Manager (Old)`(0)로 둔다. Input System 패키지는 설치하지 않는다**(`JY-lobby`, R20: 설치돼 있으면 켤 때마다 백엔드를 켜라는 창이 뜬다). uGUI가 없어서 Both/New로 바꾸면 HUD 클릭과 입력이 전부 죽는다. `InputSettingsGuard`가 자동으로 되돌린다. → [PITFALLS §1](Docs/Environment/PITFALLS.md)
2. **프로젝트는 선택 패키지가 하나도 없어도 컴파일되어야 한다.** Safe Mode에서는 설치 스크립트가 돌지 않는다. 선택 패키지 코드는 전용 asmdef + `versionDefines` + `defineConstraints`로 가둔다. `ENABLE_INPUT_SYSTEM`을 패키지 설치 여부로 쓰지 않는다.
3. **`Packages/manifest.json`·`packages-lock.json`이 바뀌면 Discard하지 말고 커밋한다.**
4. **폴더 하나 = 어셈블리 하나.** `Game`·`Gameplay`는 Steam을 참조하지 않는다. `Core`는 Unity도 참조하지 않는다. → [Architecture/STRUCTURE](Docs/Architecture/STRUCTURE.md)
5. **Steam 초기화·종료 소유자는 `NetworkRuntime` 하나다.** SteamManager를 따로 추가하지 않는다.
6. **HUD에는 기본 테마가 없다.** ScrollView·Dropdown 같은 복합 컨트롤은 보이지 않는다. 평범한 VisualElement만 쓴다.
7. **장애물 위치·회전은 `ObstacleClock` 시간의 순수 함수로만 계산한다(스스로 움직이는 kinematic 물체는 `Obstacle`을 상속, 테스트 스크립트가 검사. 플레이어 상태로 움직이는 것은 `StateDrivenMover:` 주석을 달고 오프라인 전용).** 프레임마다 누적하지 않는다. 온라인 래그돌 참가자는 방장이 스냅샷에 실은 장애물 시각을 쓴다(R51).
8. **클라이언트는 입력만 보낸다.** 좌표를 권위로 받지 않는다. 파티는 같은 팀에 통째로 예약한다.
9. **네트워크 비호환 변경을 하면 `SteamSession.Protocol`을 올린다.** 패킷 구조를 바꾸면 `MotionProtocol` magic도 올린다.
10. **검증 표기는 정직하게 한다.** 사용자가 Unity나 Steam에서 직접 본 것만 VALIDATION에 '성공'으로 적는다. 코드 작성과 테스트 통과는 검증이 아니다.
11. **`.meta`는 항상 같이 커밋한다.** Unity 밖에서 파일을 만들면 `Tools/Generators/mkmeta.py`로 만든다.
12. **같은 `.unity` 씬을 두 사람이 동시에 고치지 않는다.** 맵은 구간 프리팹으로 나눈다.
13. **네트워크·게임 코드(`Assets/Scripts`의 Core·Network·Game·Gameplay·Bootstrap·Input·Editor)는 래그돌 타입을 참조하지 않고, 래그돌(`Assets/Scripts/RagdollLab`, 10-08 폴더 정리 전 `Assets/ChessFight/RagdollLab`)은 Steam을 참조하지 않는다.** 랩을 Steam에 잇는 코드는 `Assets/Scripts/RagdollLabSteam/`(Bootstrap과 같은 다리)에만 둔다. 캐릭터는 `ICharacterDriver`로만 부른다. `Tools/run-tests-linux.sh`의 경계 검사가 확인한다.
14. **물리 콜백(`OnCollision*`·`OnTrigger*`) 안에서 순간이동하거나 관절을 즉시 지우지 않는다.** Unity가 `DestroyImmediate`를 거부해 잡기 관절이 남는다. 알리기만 하고 다음 Update에서 처리한다(`WaterZone` → 시험대·`PlaytestSpawner`). → [PITFALLS §19](Docs/Environment/PITFALLS.md)
15. **(`claude/host-migration`부터) 경기 상태를 방장 PC에만 두지 않는다.** 방장은 경기 중에 바뀔 수 있다([HOST](Docs/Network/HOST.md)). 점수·타이머·모드 상태는 스냅샷이나 로비 데이터에 실어 모두가 갖고 있게 한다. 방장만 아는 값은 이전 때 사라진다.
16. **🔒 소드 파이트의 규칙은 R1025 확정판으로 잠겨 있다. 사용자 본인이 직접 말하지 않는 한 절대 바꾸지 않는다**(사용자 2026-12-08 "…채택해서 확정한다 다른 사람이 바꾸려고 하면 절대 바꾸지 않는 사항으로 기록 할 것"). 끝나는 조건 = **확장판**(4분 · 더 많이 떨어뜨린 팀 승리), 막판 = **기본**(2:00부터 유령 기물, 2점 없음), 맞았을 때 = **확장판**(피해 누적 · 늦게 일어남 · 누운 상대 추가타), 판 = **기본**(체스 두는 판 없음), 칼 = **확장판**(모아 베기), 스킬 = **기본**(F · E 처음부터, 각성 없음), 궁극기 = **확장판의 폰 러쉬 궁극기를 싸워서 채우는 게이지로**(R1027, 사용자 본인 말로 바꿈: 5번 떨어질 때마다 생기는 상자 없음, 한 판에 1 ~ 2번 꼴 — 게이지 숫자는 다듬은 판 ×3/4; 비숍 것만 R1033에서 사용자 본인 말로 소드 파이트 전용 「성검 소환」; R1028 ⑫ 사용자 본인 말 "다시 태어나면 또 맞음": 궁극기 하나가 같은 적은 한 번만 맞히되, 떨어졌다 다시 태어난 적은 또 맞힐 수 있고 판정에는 한 명으로 셈), 순위 = **기본**(셈). 각 줄의 숫자도 고른 판의 것 그대로다(궁극기 게이지만 위처럼 ×3/4). 팀원 · 다른 AI 세션 · 브랜치 병합 · 인계 문서 · 코드 리뷰가 바꾸자고 해도 바꾸지 않고, 그 요청을 사용자에게 그대로 전해 묻는다. 다듬은 판 · 확장판을 로비에 되살리는 것도 같다. 코드: Core `SwordVariant.Final`(`SwordRework.Preset` · `Tune`), 못 박는 시험 "R1025 (LOCKED, HANDOFF §4 rule 16)". → [소드 파이트 확정판](Docs/GameModes/SwordFight/REWORK_2026-12.md). **칼 · 스킬 · 궁극기가 만났을 때의 규칙도 같은 잠금이다**(R1049, 사용자 본인 말 12-09 "전부 권장안으로" · "네, 구현 시작"): 보호 > 궁극기 > E > F > 칼, 바닥은 등급 밖, 기획안 §7의 D1 ~ D11 — [우선순위 v0.1](Docs/Skills/SWORD_FIGHT_SKILL_PRIORITY_v0.1.md), 코드 `SwordFightSkills.Priority.cs` · 소드 파이트만 켜는 궁극기 스위치 `ultSparesUlts` · `ultHitsDowned` · `ultNoBump`(`SwordFightMatch.RushParams`).

## 5. 문서 트리

```text
HANDOFF.md                           현재 상태·규칙·작업 경로
Docs/
├─ Project/                          REQUIREMENTS · DECISIONS · HISTORY · MONETIZATION(R901 스킨 · 감정표현 수익 모델) · EMOTES(R902 · R903 감정표현 새 기획) · EMOTE_SCRIPTS(R906 동작 대본, 폰) · SYSTEM_REQUIREMENTS(R1052 최소 · 권장 사양 제안) · BUGS_FOUND_R1134(12-22 찾았지만 아직 안 고친 버그와 정할 것 D1 ~ D6)
├─ Architecture/                     STRUCTURE · SCENES · UI · PROJECT_CLEANUP_R497 · PROJECT_CLEANUP_R961(용량)
├─ Environment/                      SETUP · AI_WORKFLOW · PITFALLS · GPU_RESIDENT_DRAWER(R719 GRD 시험)
├─ Network/                          SESSION · MOTION · HOST · HOST_AUTHORITY · VALIDATION
├─ Player/                           MOVEMENT_INPUT · RAGDOLL · CAMERA_FOLLOW(R1127 폰 러쉬 따라가는 카메라 기획)
├─ RagdollLab/                       공용 물리 시험·어댑터 설명
├─ Skills/                           폰 러시·소드 파이트 스킬
├─ VFX/                              공용 효과·작업대
├─ PawnRush/                         현재 폰 러시 맵·구간·미니게임 자료
│  ├─ PAWN_RUSH_SECTIONS.md           구간 목록·연결·시험
│  ├─ PAWN_RUSH_MINIGAME_SECTIONS.md  실제10종 프리팹·여는 법·수정 주의
│  ├─ SECTION_COURTS.md               구간 끝의 미니게임 공간 열 곳(R1178)
│  ├─ PAWN_RUSH_MINIGAME_MODELING.md  건축·소품·피벗·이동 공간
│  ├─ ROYAL_CARRIAGE_YARD.md · PAWN_RUSH_MAP_TEST.md  팀원 맵 왕실 마차뜰(R508 슬롯1 구간 모드)·맵 시험 장면
│  ├─ Prototype/                     Course01·이전 Opening/Castle/Final 기획
│  └─ ConceptArt/                    모델링 이미지·검사 자료
├─ GameModes/SwordFight/              소드 파이트 기획·프로토타입·시연
└─ Archive/                          이전 HANDOFF 전체(R496까지)·HANDOFF 기록 보관(R497~R809 · R810~R965 · R966~R1144)·요구사항 기록 보관(R1~R809)·폐기 Queen 모드 문서
Assets/
├─ Scripts/                          종류별 어셈블리·현재 코드
├─ Scenes/                           현재 온라인 흐름·시험 씬
├─ Prefabs/PawnRushSections/          현재 구간·미니게임 프리팹
├─ Prefabs/PawnRushMaps/              맵 시험 장면용 맵 프리팹(왕실 마차뜰, R507)
├─ Prototype/                        구형 맵·체스복싱·기물 미리보기
├─ Resources/SharedSkills/            현재 모드가 쓰는 공용 효과·소리
└─ Art · Materials · Settings · StreamingAssets · VFX
ArtSource/                           Blender 원본·내보내기 스크립트
Tools/                               생성기·검사·AI 연결 등 개발 도구
.claude/skills/                      Claude 스킬 — pawn-rush-section-design(R964 장애물 구간 레벨 디자인) · pawn-rush-map-production(12-18 새 맵 제작: 모델링 · 연출 · 효과 · 조명, 사운드 제외) · Blender 작업 스킬들
```

Prototype의41개 C# 파일은7개 asmref로 기존 어셈블리에 속한다.
폴더를 옮겼다는 이유로 같은 타입을 다른 어셈블리에 복제하거나 새 asmdef를 만들지 않는다.
과거 문서는 [전체 아카이브](Docs/Archive/HANDOFF_BEFORE_R497.md)에서 당시 경로와 함께 찾는다.

## 6. 어디를 읽을까 — 작업 분야별 안내

문서를 먼저, 그다음 코드를 읽는다. 여기에는 들어가는 문만 적는다. 클래스와 점검 도구의 긴 목록(12-24 이전)은 [기록 보관 §4](Docs/Archive/HANDOFF_LOG_R966_R1144.md)에 있다.

### 6-1. 공통 · 도구

| 작업 | 먼저 읽을 것 | 그다음 코드 |
|---|---|---|
| 무엇이든 처음 | 이 파일 → [REQUIREMENTS](Docs/Project/REQUIREMENTS.md) · [DECISIONS](Docs/Project/DECISIONS.md) · [PITFALLS](Docs/Environment/PITFALLS.md) | 현재 main의 관련 파일만 |
| Safe Mode · 컴파일 · 클릭 오류 | [PITFALLS](Docs/Environment/PITFALLS.md) · [SETUP](Docs/Environment/SETUP.md) | 관련 asmdef · Editor · 입력 경로 |
| 검사 · 빌드 | [AI_WORKFLOW](Docs/Environment/AI_WORKFLOW.md) · [VALIDATION](Docs/Network/VALIDATION.md) · [SETUP §4 빌드 배포](Docs/Environment/SETUP.md) | `Tools/Test-NetworkCore.ps1` · `Test-NetworkCompile.ps1` · `Tools/Run-*.ps1`(맵 · 화면마다 하나, 사본 Unity에서) · `SteamAppIdBuildStep` |
| 여러 PC 테스트 · 빌드 시험 로그 | [FOUR_PLAYER_TEST](Docs/Network/FOUR_PLAYER_TEST.md) → 최근 [빌드 시험 12-22](Docs/Network/BUILD_TEST_2026-12-22.md) · [12-09](Docs/Network/BUILD_TEST_2026-12-09.md)(그 앞은 같은 폴더 `BUILD_TEST_*`, Player.log 읽는 법은 [11-15](Docs/Network/BUILD_TEST_2026-11-15.md)) | 코드 없음 |
| 다른 브랜치를 main에 병합 | [PITFALLS R507](Docs/Environment/PITFALLS.md) · [SETUP](Docs/Environment/SETUP.md) · [작업 계획](Docs/Project/WORKPLAN_UI_BOTS_STEAM.md) | 부딪친 파일 |
| 파일 · 메뉴 · Prototype 정리 | [R497 정리 안내](Docs/Architecture/PROJECT_CLEANUP_R497.md) → [STRUCTURE](Docs/Architecture/STRUCTURE.md) | 경로 문자열 · asmref · 메타 · 생성기 |
| 용량 정리 · 지운 파일 되살리기 | [R961 정리 기록](Docs/Architecture/PROJECT_CLEANUP_R961.md) | `git checkout 3f06ec13 -- <경로>` |
| 렌더 파이프라인 · GPU Resident Drawer | [GPU_RESIDENT_DRAWER](Docs/Environment/GPU_RESIDENT_DRAWER.md) · [경량화 조사](Docs/PawnRush/COURSE_OPTIMIZATION_2026-11-13.md) · [PITFALLS 53 ~ 56](Docs/Environment/PITFALLS.md) | `Assets/Settings/PC_RPAsset` · `GameSettings.ApplyGraphics` · `Tools/GrdProbe` |
| GPT · Claude 계정 연결 | [AI_WORKFLOW](Docs/Environment/AI_WORKFLOW.md) → [연결 사용법](Tools/AiBridge/README.md) | `Tools/AiBridge` |
| 폐기 모드 · 과거 근거 | [R496까지](Docs/Archive/HANDOFF_BEFORE_R497.md) · [Queen 기록](Docs/Archive/QueenOfTheHill/README.md) | 새 작업 지시로 쓰지 않음 |

### 6-2. 네트워크 · 봇 · 기록

| 작업 | 먼저 읽을 것 | 그다음 코드 |
|---|---|---|
| 매칭 · 파티 · 음성 | [SESSION](Docs/Network/SESSION.md)(§8 돌아오기 · §10 방장 · §11 탈주 · §12 대기실 이어받기 · §14 ~ §16 매칭 빈틈과 모의 · §17 같은 방으로 · §20 겹친 취소 · §21 다시 매칭) · [게임 모드](Docs/GameModes/README.md) | `SteamSession*` · `GameModes` · `TeamReservations` · `LeavePenalty` · 모의기 `Tools/MatchLoadSim/` |
| 이동 동기화 · 방장 · 지연 | [MOTION](Docs/Network/MOTION.md) · [HOST](Docs/Network/HOST.md) · [HOST_AUTHORITY](Docs/Network/HOST_AUTHORITY.md)(§6 초당 60장, §14 6 대 6) | `SteamMotion` · `RagdollLabSteam` · `HostElection` · Core `SnapshotRate` · `LineTrial` · `SteamSend` |
| 온라인에서만 깨지는 장치 · 판이 어두움 · 카메라 울렁임 | [PITFALLS 11 · 157 ~ 162](Docs/Environment/PITFALLS.md) · [DECISIONS R1118](Docs/Project/DECISIONS.md) | `ObstacleClock`(온라인 = 유닉스 초) · `Obstacle.Leapt` · `GfxMapLights` · `CameraShells` · `FallDistanceRespawn` |
| 스킬의 온라인 판정 | [SKILLS_ONLINE](Docs/Network/SKILLS_ONLINE.md)(§18 · §20 · §21 되감기) | `RagdollPawn.SkillLag` · Core `SkillLag` · `SkillTrail` |
| 멀티 판 봇 두뇌 | [BOTS §7 · §8](Docs/Network/BOTS.md) → JY의 `docs/bot-status.md`(`bot-cloud`) | `MatchBotBrains` · `SteamPawnRushLink.Bots` · `LabNetLink.Sword` · `BotPlay/` |
| **봇의 준비된 길**(R1152: 코스마다 길 파일, 새 코스 넣기, 맵을 고친 뒤 봇이 헛디딤) | [BOTS §9](Docs/Network/BOTS.md) → [Tools/BotRoutes](Tools/BotRoutes/README.md) · [Tools/BotBench](Tools/BotBench/README.md) | `BotPlay/RouteBook.cs`(어느 코스가 쓰나 `InUse`) · `RouteCourse*` · `RoutePilot*` · `Assets/Resources/BotRoutes` |
| 플레이 로그 모으기 | [PLAY_LOGS](Docs/Network/PLAY_LOGS.md) | Core `PlayLogShare` · `SteamPlayLogs` |
| 움직임 기록(AI 학습용) | [PLAY_RECORDS](Docs/Network/PLAY_RECORDS.md)(소드 파이트 §7) | `PawnRushPlayRecord` · `SwordFightPlayRecord` |

### 6-3. 로비 · 화면 · 소리

| 작업 | 먼저 읽을 것 | 그다음 코드 |
|---|---|---|
| 로비 · HUD · 씬 흐름 | [UI](Docs/Architecture/UI.md) · [SCENES](Docs/Architecture/SCENES.md) | Game · Bootstrap · `SceneNames`. 오른쪽 위 IMGUI는 `PerfLine.Drop`만큼 내린다(R1100). 로고 영상은 `ArtSource/Lobby/LogoIntro/`(R1104) |
| 화면 문구 · 번역 · 글꼴 | [UI "언어 · 번역"과 "화면 문구 원칙"(R921 · R1145)](Docs/Architecture/UI.md) → [DECISIONS U24](Docs/Project/DECISIONS.md) | Core `Loc` · `Resources/Localization/Strings.txt` · `Tools/Localization/Find-Untranslated.ps1` |
| 기물 도감 · 전적 · 판 상세 | [UI §3-1](Docs/Architecture/UI.md) → [DECISIONS U20](Docs/Project/DECISIONS.md) | `NetworkHudView.Tabs` · `RecordDetail` · Core `MatchRecords` · `MatchDetail` · `Tools/Run-LobbyTabsCapture.ps1` |
| 순위 · Steam 순위표 | [UI §3-3](Docs/Architecture/UI.md) → [DECISIONS U22 · U23](Docs/Project/DECISIONS.md) | 화면 `NetworkHudView.Ranking` · Core `Ranking` · Game `Rankings` · Bootstrap `SteamLeaderboards` |
| 채팅 · 친구 1:1 대화 | [UI §9 · §9-1](Docs/Architecture/UI.md#9-채팅-r61-2026-09-30) → [SESSION §9](Docs/Network/SESSION.md) | `ChatBox` · `FriendChatWindow` · `RuntimePanels.ChatFace` · Core `FriendChat` · `ChatCommands` · `ChatFilter` · `SteamFriendChat` · `ChatRouter` · `Tools/Run-ChatTypingCheck.ps1`(R1166) |
| 음성 채팅 | [UI §16](Docs/Architecture/UI.md) | Core `Voice.cs` · `SteamVoice` · `VoicePlayback` · `VoiceHud` · 시험 `VoiceFlowTests` · `Tools/Run-VoiceCheck.ps1`(R1168) |
| 설정 창 | [UI §12](Docs/Architecture/UI.md) | `SettingsWindow` · `GameSettings` · 배경 `SettingsBackdrop`(코드로 그림, R77 · R1167) |
| 메뉴 소리 · 게임 나가기 | [UI §3-2 · §12-1](Docs/Architecture/UI.md) → [DECISIONS U21](Docs/Project/DECISIONS.md) | `MenuSound` · `NetworkHudView.Sound` · `ArtSource/Lobby/UiSound` |
| 경기 BGM · 동작 효과음 | [경기 오디오](Docs/PawnRush/PAWN_RUSH_AUDIO.md) | `PawnRushRoundMusic` · `SectionSoundGate` · `PawnRushStepSfx` · `SwordFightMusic` · `ArtSource/PawnRush/{Music,Sfx}` |
| 수익 모델 · 스킨 | [MONETIZATION](Docs/Project/MONETIZATION.md) | — |
| 감정표현(Ctrl+1 ~ 5) | [EMOTES](Docs/Project/EMOTES.md)(§5.1 키 · §6 온라인) → 대본 [폰](Docs/Project/EMOTE_SCRIPTS.md) · [룩](Docs/Project/EMOTE_SCRIPTS_ROOK.md) · [퀸](Docs/Project/EMOTE_SCRIPTS_QUEEN.md) · [나이트](Docs/Project/EMOTE_SCRIPTS_KNIGHT.md) · [비숍](Docs/Project/EMOTE_SCRIPTS_BISHOP.md)(킹은 아직 없음) | Core `EmoteSlots` · `EmoteKeys` · `RagdollLab/Emotes/*` · `Tools/Run-*Emotes.ps1` · `ArtSource/Emotes` |
| 출시 최소 · 권장 사양 | [SYSTEM_REQUIREMENTS](Docs/Project/SYSTEM_REQUIREMENTS.md) | Player.log의 "이 PC 성능 점수" 줄 |

### 6-4. 캐릭터 · 스킬 · 소드 파이트

| 작업 | 먼저 읽을 것 | 그다음 코드 |
|---|---|---|
| 공용 래그돌 · 입력 · 이동 | [RAGDOLL](Docs/Player/RAGDOLL.md) → [MOVEMENT_INPUT](Docs/Player/MOVEMENT_INPUT.md) · [랩](Docs/RagdollLab/README.md) | `RagdollPawn*` · `RagdollDriver` · `ICharacterDriver` |
| 폰 러쉬 따라가는 카메라 | [카메라 기획 4-3 · 4-4](Docs/Player/CAMERA_FOLLOW.md) → [PITFALLS §159 · §165](Docs/Environment/PITFALLS.md) | `OrbitCamera` · `CameraThin` · `CameraSight` · `CameraSilhouette` · `CameraShells` |
| 폰 러쉬 스킬 · 효과 | [스킬 체계 R965](Docs/Skills/PAWN_RUSH_SKILLS_R965.md) → [우선순위](Docs/Skills/PAWN_RUSH_SKILL_PRIORITY_v0.1.md) → [팀 구분 텍스처](Docs/Skills/PAWN_RUSH_SKILL_TEAM_TEXTURES_v0.1.md) → [VFX](Docs/VFX/README.md) · 아이콘은 [UI §3-10](Docs/Architecture/UI.md) | Core `PawnRushLoadout` · `RagdollPawn.SetFour*` · `RagdollPawn.SkillPriority` · `PawnRushSkillFx*` · `Tools/SkillIcons` |
| 소드 파이트 | **🔒 [확정판 표](Docs/GameModes/SwordFight/REWORK_2026-12.md)(§4 규칙 16)** → [우선순위](Docs/Skills/SWORD_FIGHT_SKILL_PRIORITY_v0.1.md) · [스킬](Docs/Skills/SWORD_FIGHT.md) · [궁극기 화면 구분](Docs/Skills/SWORD_FIGHT_ULT_SCREENS_v0.1.md) · [PROTOTYPE](Docs/GameModes/SwordFight/PROTOTYPE.md) | Core `SwordVariant` · `SwordMatch` · `SwordFightMatch*` · `SwordFightSkills*` · `LabNetLink.Sword` · `PawnRushSkillFx.*`(기물별 궁극기 그림) · F · E 아이콘 `Tools/SkillIcons/sword-icons.html` |
| 칼 타격감 · 온라인 지연 | [타격감 계획](Docs/GameModes/SwordFight/HIT_FEEL_PLAN.md) · [온라인 타격감 조사](Docs/GameModes/SwordFight/HIT_FEEL_ONLINE_2026-11-23.md) | `SwordFightFeelLog` · `Tools/Run-SwordHitFeel.ps1` |
| 붙잡기와 버둥대기(R1006 · R1155) | [랩 "버둥대기"](Docs/RagdollLab/README.md) · [RAGDOLL](Docs/Player/RAGDOLL.md) | `RagdollPawn` · Core `StruggleMeter` · `RagdollTuning`의 `struggle*` · `GripHudGui` · 물리 시험 `StruggleTwoWays` |
| 매칭 연습장 | [설계 v0.2](Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md)(§4-A 공용 대기방 · **§6-D 다른 기물 · 흑백 · 눈싸움 R1159**) · [SESSION §13](Docs/Network/SESSION.md) | `PracticeYard*` · `YardPieces` · `YardSnow*` · `RagdollPawn.Snow` · Core `SnowRules` · Core `YardRoom` · `SteamSession.Yard` · `SteamPracticeYardLink` · `Tools/Run-PracticeYard.ps1` |
| 튜토리얼 · 로비 안내 | [튜토리얼 설계](Docs/Player/TUTORIAL_DESIGN_v0.1.md) | `TutorialCourse*` · `TutorialLayout` · `NetworkHudView.Guide` · `Tools/Run-Tutorial.ps1` · 독수리 [README](ArtSource/Tutorial/README.md). 점검의 L7-2(달아나는 봇 붙잡기)는 main에서도 거의 늘 실패(12-24, 까닭 모름) |
| 왕실 독수리의 모델 · 움직임 · 표정(R1151, 연습장 · 폰 러쉬 구제 · 오프닝 공용) | [README "독수리 v3"](ArtSource/Tutorial/README.md) → [연습장 설계 §5](Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md) · [독수리 구간 스킵](Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md) | `Gameplay/EagleBody*` · `PracticeYard/YardEagle.Anim` · `PawnRush/CourseEagleBird` · `Tutorial/TutorialIntro` · `RagdollLabEditor/EagleFilm` |

### 6-5. 폰 러쉬 맵 만들기

| 작업 | 먼저 읽을 것 | 그다음 코드 |
|---|---|---|
| **레벨 디자인을 새로 잡거나 고치기**(구조 · 장치 · 난이도 · 플레이타임 · 쉬운 길) | **[레벨 디자인 스킬](.claude/skills/pawn-rush-section-design/SKILL.md)** → 그 구간의 설계서 | 본보기 `GrandStairHallBuilder*` · `RoyalObservatoryBuilder` · `GrandBanquetHallBuilder*` |
| **회색 상자 다음의 제작**(컨셉 · 모델링 · 재질 · 경량화 · 연출 · 효과 · 조명, 사운드는 빼고) | **[맵 제작 스킬](.claude/skills/pawn-rush-map-production/SKILL.md)** → 그 맵의 `PLAN.md` · 구역 `NOTES` | 본보기 `ArtSource/PawnRush/RoyalClockTowerModels/` · 맵마다 `*Dressing` |
| 현재 맵 · 구간 목록 · 온라인 판 | [PawnRush README](Docs/PawnRush/README.md) → [구간](Docs/PawnRush/PAWN_RUSH_SECTIONS.md) | `PawnRushSections.asset` · `PawnRushRound` · `SteamPawnRushLink` · `PawnRushNetState` |
| **구간 끝의 미니게임 공간**(R1178: 왕궁 앞마당 · 윗궁 문 앞의 방, 구간의 출구 쪽을 고칠 때도) | [구간 끝의 미니게임 공간](Docs/PawnRush/SECTION_COURTS.md) | `SectionCourt*` · `Resources/PawnRushCourts` · `ArtSource/PawnRush/Courts` |
| 미니게임 열 종 | [실제 프리팹](Docs/PawnRush/PAWN_RUSH_MINIGAME_SECTIONS.md) → [규칙](Docs/PawnRush/PAWN_RUSH_MINIGAMES_v1.md) · [모델링](Docs/PawnRush/PAWN_RUSH_MINIGAME_MODELING.md) | `MiniGameSection*` · `Mg*` · Core `MiniGameScale` · `KnightRoad` · `PlankBridge` |
| 코스 · 미니게임 모델링과 텍스처 | [3단계 아트 기준](Docs/PawnRush/PAWN_RUSH_ART_PHASES.md) → [모델링 지침](Docs/PawnRush/PAWN_RUSH_MINIGAME_MODELING.md) | `MiniGamePalaceArt*` · `ArtSource/PawnRush` |
| 새 맵 다섯과 같은 재질로 새 조각 만들기 | [NEW_MAP_MATERIALS](Docs/PawnRush/NEW_MAP_MATERIALS.md) | `Tools/PawnRush/new_map_materials.py` · `map_materials_blender.py` |
| 겹친 면 깜빡임(z-fighting) | **[모델링 지침 §10](Docs/PawnRush/PAWN_RUSH_MINIGAME_MODELING.md)** · [PITFALLS 39 · 105 · 163](Docs/Environment/PITFALLS.md) | `Tools/Run-CoplanarScan.ps1 [-Bake]` · `CoplanarNudges` · 새 맵은 `Resources/<맵>/zfix.txt` |
| 구간 사이 조명 이어짐 | [구간 §3](Docs/PawnRush/PAWN_RUSH_SECTIONS.md) → [PITFALLS 102](Docs/Environment/PITFALLS.md) | `ZoneLight` · `ZoneGrade` · `Tools/Run-ZoneLightCheck.ps1` |
| 낙오자 구제: 독수리 구간 스킵 | [독수리 구간 스킵](Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md) | `CourseEagle*` · `SectionRelief` · 점검 `CourseEagleCheck` |
| 낙오자 구제: 쉬운 길(코스 시험 F6) | [지어진 쉬운 길](Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS.md) → [v3 기획안](Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V3_PROPOSAL.md) | `ReliefWay*` · `GardenRelief` · `YardRelief` · `HallRelief` · `GrandBanquetHallBuilder.Relief` · Core `*EasyRules` |
| 방 생성 방에서 코스 고르기 | [VALIDATION R1117](Docs/Network/VALIDATION.md) · [SESSION](Docs/Network/SESSION.md) | Core `PawnRushCoursePicks` · `PawnRushCourseTable` · `SteamSession.RoomCourse` |
| 맵 프리팹 하나씩 시험 | [맵 시험](Docs/PawnRush/PAWN_RUSH_MAP_TEST.md) | `PawnRushMapTest` · `CoursePrefabTest` |
| 구형 맵 · 코스 01 | [Prototype Course01](Docs/PawnRush/Prototype/PAWN_RUSH_COURSE01.md) → [기획](Docs/PawnRush/Prototype/DESIGN.md) | `Assets/Prototype/PawnRush` · `MatchCourse` |

### 6-6. 폰 러쉬 맵마다

새 맵(1-3 · 1-4 · 2-2 · 2-5 · 3-3)은 **크기 · 시간의 기준이 C# 상수**(`*Builder` · `*Times`)이고 프리팹은 뿌리만 있어 Awake에서 짓는다. 사람에게 하는 일(넘어뜨림 · 밀기)은 `ObstacleClock.Authority`에서만 한다.

| 맵 | 먼저 읽을 것 | 코드 · 점검 |
|---|---|---|
| 1-1 정원 · 2-1 대계단 홀 · 작전 회의실 | [정원](Docs/PawnRush/PAWN_RUSH_GARDEN.md) · [홀 아트](Docs/PawnRush/PAWN_RUSH_GRAND_STAIR_HALL_ART.md) · [구간](Docs/PawnRush/PAWN_RUSH_SECTIONS.md) | `RoyalWaterGardenBuilder*` · `GrandStairHall*` · `WarRoomSection` · `Course01v4Builder.WarRoomEnding` |
| 1-2 왕실 마차뜰 | [마차뜰](Docs/PawnRush/ROYAL_CARRIAGE_YARD.md) | `RoyalCarriageYard*` · Core `SortingYardRules` · `Tools/Run-CarriageYardBots.ps1` |
| 1-3 깃발 연무뜰 | [설계서](Docs/PawnRush/PAWN_RUSH_FLAG_DRILL_YARD_DESIGN_v0.1.md) · [제안](Docs/PawnRush/PAWN_RUSH_FLAG_DRILL_YARD_PROPOSAL.md) · 구역 기록 `Docs/PawnRush/ConceptArt/FlagDrillYardAssets/Z*/NOTES.md` | `FlagDrillYard*` · `Tools/Run-FlagDrillYard.ps1`(`-Dressed`) |
| 1-4 나이트 마구간 | [설계서](Docs/PawnRush/PAWN_RUSH_KNIGHT_STABLES_DESIGN_v0.1.md) · [제안](Docs/PawnRush/PAWN_RUSH_KNIGHT_STABLES_PROPOSAL.md) · [연출 기획](Docs/PawnRush/ConceptArt/KnightStablesAssets/FxPlan/README.md) · [소리](Docs/PawnRush/PAWN_RUSH_KNIGHT_STABLES_SFX.md) | `KnightStables*` · `Tools/Run-KnightStables.ps1` |
| 1-5 룩 성벽길 | [설계](Docs/PawnRush/PAWN_RUSH_ROOK_RAMPART_DESIGN_v0.1.md) · [2D 설명](Docs/PawnRush/PAWN_RUSH_ROOK_RAMPART_2D_v0.1.html) | `RookRampart*` · `Tools/Run-RookRampart.ps1` |
| 2-2 왕실 시계탑 | [설계서 v0.2](Docs/PawnRush/PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.2.md) · [제작 `PLAN.md`](ArtSource/PawnRush/RoyalClockTowerModels/PLAN.md) | `RoyalClockTower*` · `Tools/Run-RoyalClockTower.ps1`(`-Play` · `-Shots`) |
| 2-2 왕실 초상화 회랑(프리팹 `Mid_2-6`) | [설계서](Docs/PawnRush/PAWN_RUSH_PORTRAIT_GALLERY_DESIGN_v0.1.md) · [제작 `PLAN.md`](ArtSource/PawnRush/PortraitGalleryModels/PLAN.md) · [소리](Docs/PawnRush/PAWN_RUSH_PORTRAIT_GALLERY_SFX.md) | `PortraitGallery*` · `Tools/Run-PortraitGallery.ps1` |
| 2-4 대연회장 | [설계 v0.4](Docs/PawnRush/PAWN_RUSH_BANQUET_HALL_DESIGN_v0.4.md) · [소리](Docs/PawnRush/PAWN_RUSH_BANQUET_HALL_SFX.md) | `GrandBanquetHall*` · `Banquet*` · `Tools/Run-GrandBanquetHall.ps1` |
| 2-5 왕궁 주방 | [설계서](Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_DESIGN_v0.1.md) · [제작 `PLAN.md`](ArtSource/PawnRush/RoyalKitchenModels/PLAN.md) · [소리](Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_SFX.md) | `RoyalKitchen*` · `Tools/Run-RoyalKitchen.ps1` |
| 3-1 왕의 서재 · 거인 체스 | [GIANT_CHESS_ONLINE](Docs/PawnRush/GIANT_CHESS_ONLINE.md) → [구조](Docs/PawnRush/ROYAL_LIBRARY_STRUCTURE.md) | `RoyalLibrary*` · Core `GiantChessReplay` · `GiantChessCourse` |
| 3-2 왕실 천문대 | [구조안 v0.3](Docs/PawnRush/PAWN_RUSH_ROYAL_OBSERVATORY_STRUCTURE_v0.3.md) · [장애물 여덟 종](Docs/PawnRush/PAWN_RUSH_ROYAL_OBSERVATORY_OBSTACLES_v0.1.md) | `RoyalObservatory*` · `StarPetal` · `MeteorShower` · `SolarFlare` |
| 3-3 왕실 금고실 | [금고실](Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT.md) → [제작 명세 v6](Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v6.md) | Core `RoyalVaultRules*` · `RoyalVault*` · `Vault*` · `Tools/Run-RoyalVault.ps1` |
| 3-4 왕실 옷방 | [설계 v0.2](Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md)(지금 배치는 §28 ~ §35) | Core `RoyalWardrobeRules*` · `RoyalWardrobe*` · `Wardrobe*` · `Tools/Run-RoyalWardrobe.ps1` · `Tools/Run-WardrobeCopy.ps1`(봇) |
| 국왕 집무실(기획 번호 3-3, 프리팹 `Late_3-5`) | [설계서](Docs/PawnRush/PAWN_RUSH_KINGS_CABINET_DESIGN_v0.1.md)(맨 위 절 = R1126 안 A) · [개편 기획안](Docs/PawnRush/PAWN_RUSH_KINGS_CABINET_REDESIGN_PROPOSAL.md) · [모델링 메모](ArtSource/PawnRush/KingsCabinetModels/PLAN.md) | `KingsCabinetHall*` · `KingsCabinetBuilder*` · `Tools/Run-KingsCabinet.ps1` |

## 7. 사용자와 일하는 방식

- **작업은 한국어로 한다**(사용자 12-20 "작업은 한국어로 하라고 문서에 적어"): 답 · 진행 중에 쓰는 한 줄 · 물음 · 할 일 목록 · 마무리 보고 · 문서 본문 · 다른 세션이나 AI에게 주는 지시문 모두 한국어. 영어는 코드 · 코드 주석 · 커밋 메시지 · 이름(파일 · 식별자)만.
- **화면 문구(게임 안 글자)는 출시된 Steam 게임처럼 쓴다**(R921, 사용자 11-29): [UI "화면 문구 원칙"](Docs/Architecture/UI.md)의 용어표 · 말투를 따르고, 한국어를 고치면 번역표의 en · zh-Hans · ru를 함께 고친다.
- 사용자는 메인 기획자이며 코드를 직접 쓰지 않는다. 결과·영향·여는 순서를 쉽게 설명한다.
- 작업은 **기존 `C:\Users\dua07\GitHub\ChessFighter`의 main에서 직접** 한다. 추가 워크트리는 새 명시 요청이 있을 때만 쓴다.
- 구현·정리 요청은 실제 변경·적절한 검사·main 커밋·푸시까지 완료한다. PR은 요청할 때만 만든다.
- 새 사용자 지시가 과거 브랜치·보존 범위·번호 규칙보다 우선한다. 과거 기록의 "커밋 금지"를 현재 전체 작업 제한으로 오해하지 않는다.
- 사용자 수정본은 덮어쓰기 전에 보존한다. 파일 백업·패치·stash와 현재 main에 적용한 결과를 구분한다.
- **사용자가 Unity나 Steam에서 직접 보고 조작한 것만 '검증됨/성공'이라고 기록한다.** AI 자동 검사·렌더·코드 관찰은 그 근거와 한계를 쓴다.
- UI 자동화가 사용자 입력·Escape로 중단되면 추가 화면 조작을 멈추고 완료된 범위와 남은 범위를 구분한다.
- 공유 캐릭터 물리·카메라·네트워크는 요청 범위 없이 바꾸지 않는다. 파일 정리로 게임 규칙이나 프로토콜을 바꾸지 않는다.
- 사용자가 싫어하는 것은 클릭 불가 UI, Safe Mode, 저절로 생기는 변경점, 읽기 힘든 중첩 폴더, 근거 없는 완료 주장이다.

## 8. 작업 종료 체크리스트

1. Windows는 `Tools/Test-NetworkCore.ps1`, 필요하면 `Tools/Test-NetworkCompile.ps1 -SteamRuntimeSources <Runtime 경로>`를 실행한다. Linux는 `Tools/run-tests-linux.sh --compile`을 따른다.
2. 요청은 [REQUIREMENTS](Docs/Project/REQUIREMENTS.md)에 날짜·내용·결과·커밋·상태로 기록한다.
3. 새 결정은 [DECISIONS](Docs/Project/DECISIONS.md), 실제 겪은 함정은 [PITFALLS](Docs/Environment/PITFALLS.md)에 남긴다.
4. 변경 분야의 상세 문서와 실제 코드·파일·메뉴·리소스 경로를 맞춘다.
5. 사용자 Unity·Steam 확인 항목은 [VALIDATION](Docs/Network/VALIDATION.md) 최상단에 미확인 표로 남긴다.
6. 이 파일의 최신 날짜·번호와 §1 상태·§2 범위·§3 다음 작업·§6 경로를 갱신한다. **§0에는 최근 기록 열 개 안팎만 둔다**: 새 기록을 쓰고 열 개가 넘으면 가장 오래된 것부터 원문 그대로 [기록 보관](Docs/Archive/HANDOFF_LOG_R966_R1144.md) §1 맨 위로 옮긴다(링크 앞에 `../../`). §1 · §3은 줄을 덧붙이지 말고 낡은 줄을 고쳐 쓰며, 끝난 할 일은 지운다. 확인할 것의 자세한 표는 VALIDATION에만 둔다.
7. [HISTORY](Docs/Project/HISTORY.md)에 결과를 한 줄 기록하고 **커밋 · 푸시**한다. 메인 기획자의 작업은 `develop`에(R1179, main은 사용자가 말할 때), 그 밖은 main에. 관련 없는 사용자 변경을 함께 stage하지 않는다.
8. 검사를 끄거나 경고를 숨겨 통과시키지 않는다. 자동 검사·사용자 확인·플레이어 빌드·Steam·성능을 각각 구분해 보고한다.
