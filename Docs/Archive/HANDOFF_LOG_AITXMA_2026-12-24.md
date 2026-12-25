# 작업 브랜치 `claude/project-thread-aitxma`의 HANDOFF 기록 원문 (2026-12-24)

main이 R1162로 HANDOFF.md를 짧게 정리한 뒤(`c884cf94`), 이 브랜치의 기록도 HANDOFF에는 짧게만 남기고 원문을 여기로 옮겼다. 고친 것은 링크 앞의 `../../`와 번호뿐이다(반발력 R1158 · 스킬 버프 R1157을 R1155로). main에 합쳐질 때는 [기록 보관 R966 ~ R1144](HANDOFF_LOG_R966_R1144.md) 앞에 이어지는 기록이다.

## 1. R 기록

> **R1159 · 2026-12-24 · 연습장에서 다른 기물과 흑백을 골라 써 보고 눈싸움을 한다 (코드 · 시험 · 문서, 프로토콜 v94 그대로 · 연습장 방 버전 3, 작업 브랜치 `claude/project-thread-aitxma`, main 아님, 사용자 Unity · Steam 미확인):** 사용자(dy): "다른 기물들도 연습장에서 써볼 수 있었으면 좋겠어. 색 변화하는 것도 그렇고. 다섯 번째, 눈싸움. … 눈을 뭉쳐가지고 눈싸움도 하고 눈사람도 만들고, 그리고 눈 사이에 몰래 돌을 넣어가지고 아프게 하는 그런 장난도" → 조사 보고 뒤 "연습장은 (1번이랑 2번만) 넣어. 색이란 건 그 흑백 바꾸는 거 말하는 거야."
> - **기물과 흑백:** 체스판과 눈밭 사이에 기물 여섯 발판과 흑백 발판. 밟고 잡기 키를 누르면 바뀐다(경기의 승격과 같은 코드). 흑으로 바꾸면 편도 바뀌어 백과 흑이 서로 잡고 스킬을 쓴다. 연습 상대는 이제 어느 편도 아니다. 코드 `PracticeYard/YardPieces.cs`.
> - **눈싸움:** 눈 위에서 Q를 0.5초 누르면 뭉치고, 왼쪽 클릭으로 던진다. Q를 0.8초 더 누르면 몰래 돌을 넣는다(맞으면 1초 넘어짐, 넣은 사람만 앎). 연습 상대도 맞으면 되던진다. 코드 `PracticeYard/YardSnow*.cs` · `RagdollPawn.Snow.cs` · 숫자 `Core/SnowRules.cs`.
> - **온라인:** 물리 담당이 손 · 눈덩이 · 맞음 · 기물 · 편을 정한다. 연습장 방 `yardv` 3이라 전 빌드와는 같은 연습장에서 만나지 않는다.
> - **안 만든 것:** TV · 스프레이 · 악기와 CD(사용자가 고르지 않음), 눈사람(두세 시간 걸린다고 알렸고, 만들지는 dy가 정한다).
> - **12-28 심사용 빌드에 넣는다**(dy 12-24 카드 "28일 빌드에 넣기"). 그 전에 두 사람이 Steam으로 함께 해 봐야 한다: [VALIDATION R1159](../../Docs/Network/VALIDATION.md) 10 ~ 13번.
> - **AI가 Unity에서 돌려 본 것(12-24, dy의 PC에 있는 시험 사본):** 연습장 자동 점검 전체 196개 통과(`6159ac3c`, 온라인 부분은 PC 한 대에서 신호만), 42초 영상. 영상을 보고 분홍으로 보이던 눈 색, 종이처럼 납작하던 눈밭, 각져 보이던 바뀐 기물을 고친 뒤(`a558691b`) 기물과 눈싸움만 다시 돌려 50개 통과. 심사용 작업 브랜치와 합친 상태(`042171b0`)로 전체를 다시 돌려 201개 통과. 영상과 조작 설명은 dy의 비공개 페이지에 있다.
> - **친구와 해 볼 시험 빌드(12-24 14:32):** dy의 PC에 만들어 두었다(빌드 폴더 `12.24-review`, 메뉴 "Build Windows release test"). AI가 창 없이 본 것은 연습장 그림과 봇 두 코스까지이고, Steam으로 켜 본 사람은 아직 없다: [VALIDATION R1159](../../Docs/Network/VALIDATION.md). 이 메뉴의 장면 목록에 튜토리얼과 연습장이 빠져 있던 것을 고쳤으니(`0b2cda26`), 심사용 빌드도 이 고침이 들어간 뒤에 만든다.
> - **AI가 고른 것(사용자 확인 전):** 흑백이 편까지 바꾸는 것, 눈덩이가 편을 가리지 않는 것, Q 키, 모든 숫자. 자세한 것과 숫자 [연습장 설계 §6-D](../../Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md), 볼 것 [VALIDATION R1159](../../Docs/Network/VALIDATION.md).

> **R1155(12-24) · 2026-12-24 · 붙잡기 탈출: 클릭 수를 세는 대신 클릭마다 준 반발력을 쌓는다 (코드 · 시험 · 문서, 프로토콜 v94 그대로, 작업 브랜치 `claude/project-thread-aitxma`, main 아님, 사용자 미확인):** dy(12-24): "이 게임이 물리 게임이잖아. 그리고 좌클릭 할 때마다 임펄스가 발생해가지고 그게 일정량 넘어지면은 탈출하는 걸로 알고 있거든", 9월에 게이지로 바뀐 까닭을 듣고 "잘 구현하면 이전 방식이 더 나을거같기도 하고... 몰라 너가 알아서 진행해줘봐".
> - **방식:** 클릭할 때마다 잡힌 부위에 실제로 준 충격량을 더하고, 붙잡은 손들이 버티는 힘(한 명 1700, 한 명마다 +50 %, 2.5배까지)을 넘으면 풀린다. 관절이 끊기기를 기다리던 9월 전 방식이 아니라서 한 번에 풀리거나 영영 안 풀리는 일이 없다. 한 명이 놓으면 버티는 힘도 그만큼 준다. 규칙과 숫자 [랩 문서 "버둥대기"](../../Docs/RagdollLab/README.md), 계산 `Core/StruggleMeter.cs`.
> - **스위치:** `RagdollTuning`의 `struggleByForce` 1 = 반발력, 0 = 연타 수(R1155의 24번). 지금 1. JY PC에서 물리로 재 보니 한 명에게서 2.9 ~ 4.2초로 고르고(연타 수는 1.3 ~ 4.6초), 9월에 그만둔 까닭이던 "한 번에 풀림 · 영영 안 풀림 · 11 m 날아감"이 나오지 않아서 이쪽을 골랐다.
> - **검사:** Core 344 · 모의 세션 235 · 빌드용 컴파일(Linux) 통과. JY PC의 물리 시험(AI가 돌림, `StruggleTwoWays` 두 번)에서 한 명에게서 2.9 ~ 4.2초, 둘 5.8초, 셋 7.8초, 풀릴 때 튕김 0.8 m 이내. 볼 것은 [VALIDATION R1155(12-24)](../../Docs/Network/VALIDATION.md).
> - **번호:** 처음에는 R1158이었고 스킬 버프는 R1157이었다. 같은 날 main에 다른 R1157 · R1158 · R1162가 먼저 올라가, 번호를 더 쓰지 않도록 둘 다 이 작업 브랜치가 이미 가진 R1155에 날짜(12-24)와 함께 이어 적는다. 지난 커밋 제목(`4658419e` R1157, `61af8e94` R1158, `6b9b5435` R1162 · R1163)에는 옛 번호가 남아 있다.

> **R1152 · 2026-12-24 · AI 봇: 스팀 심사용 다섯 코스는 사람 기록에서 만든 '준비된 길'로 간다 (코드 · 도구 · 문서, 프로토콜 v94 그대로, 작업 브랜치 `claude/project-thread-aitxma`, main 아님, Unity · Steam에서 사람이 본 적 없음):** 사용자(dy 12-23): "애초에 새 맵이란건 없어. 맵마다 지정해둔 프리셋이고, 구조가 동일하기 때문에 우리 게임에선 굳이 실시간 길찾기가 필요할까 싶긴 해 … 암튼 너 추천대로", 이어서 "스팀 심사용으로 뽑아 둔 맵 6개부터".
> - **무엇이 바뀌나:** 코스마다 사람이 실제로 지나간 길을 짧은 조각으로 잘라 둔 파일을 봇이 이어서 따라간다. 판이 도는 동안은 움직이는 장치의 때 · 다른 기물 · 길에서 벗어났을 때 돌아오기만 셈한다. 조각으로 못 가는 자리에서만 전의 길 셈이 그 봇을 도와준다. 규칙 전체 [BOTS §9](../../Docs/Network/BOTS.md).
> - **JY PC 측정(12명, 5분, 화면 없이):** 1-1 · 1-2 · 2-1 · 2-4 · 3-2 다섯 코스 스물아홉 판에서 **모든 판 전원 통과**, 가운데 봇이 정원 151 → 116 ~ 139초 · 마차뜰 106 → 84 ~ 155(가운데 94) · 대계단 214 → 140 ~ 183(전에는 36명 중 4명이 못 감) · 대연회장 225 → 191 ~ 213 · 천문대 180 → 123 ~ 157(전에는 36명 중 6명이 못 감).
> - **국왕 작전실은 전의 길 셈 그대로다.** 12명 모두 38초에 통과하고, 사람 기록이 1분뿐이라 준비된 길이 더 나빴다.
> - **심사용 여섯 밖의 코스는 전과 같다**: 길도 렉도. 1-5 · 2-2 · 2-5 · 3-3 · 알현실은 기록이 끝까지 이어져 바로 만들 수 있고(올리는 허락은 따로), 1-3 · 1-4 · 2-6 · 3-1 · 3-4 · 3-5는 기록이 더 있어야 한다.
> - **렉(같은 측정에서 봇이 한 프레임에 쓴 시간, 평균 / 가장 느린 1 %):** 정원 main 32 / 703 ms → 1.4 / 7.6, 대연회장 5.4 / 20 → 1.9 / 10.5, 천문대 6.2 / 22 → 1.4 / 10.3. 길 파일이 없는 코스가 이어서 뽑힌 판에서는 4 ~ 5 / 26 ~ 38 ms로 오른다.
> - **길 파일**은 `Assets/Resources/BotRoutes/`에 다섯 개. 지우면 그 코스는 전의 길 셈으로 돈다.
> - **길 파일 공개:** 저장소가 공개라 dy에게 물었고 "1번, 6개만"(12-24 00:15) — 심사용 여섯 맵의 `.bytes`만. 원본 기록 · 다른 맵은 다시 묻는다.
> - **검사:** Core 343 · 모의 세션 235 · 빌드용 컴파일(Linux) 통과, JY PC 화면 없는 측정. 볼 것은 [VALIDATION R1152](../../Docs/Network/VALIDATION.md).
> - **아침 빌드(`c09f8fd9`) 뒤에 더한 것 (컴파일만 통과, Unity 미확인):** 방장 PC에서 봇의 계산이 한 번 실패해도 판 끝까지 서 있지 않고 2초 뒤 다시 감, 실패가 `Player.log`에 남음, 처음 도움을 청한 봇이 지도를 기다리는 동안에도 조각으로 감 ([BOTS §9-6](../../Docs/Network/BOTS.md)).

> **R1151 · 2026-12-24 · 왕실 독수리: 자연스러운 날갯짓 · 표정 · 감정표현에 대답하기 (모델 · 코드 · 도구 · 문서, 프로토콜 v94 그대로, 작업 브랜치 `claude/project-thread-aitxma`, main 아님, 사용자 미확인):** 사용자(dy 12-23): "자연스럽게 날아다니는 독수리 애니메이션 … 표정 기능도 있었으면 좋겠어 … 되면 걔도 감정표현도 넣으면 좋고", 첫째 안을 보고(12-24) "모든 털 하나하나를 나눴더라고 … 얼굴이나 나머지 부위는 그냥 통째로 된 모델링이고 리깅으로 자연스럽게 움직이게 … 진짜 딱 필요한 부분만 나눠가지고", 밤에 새로 만든 두 모델을 보고(12-24 낮) "승규님이 처음 tirpo로 뽑았던 버전보다 너무 못생겨졌는데? 얼굴 퀄리티도 별로고", "내가 말한 잘생긴 버전은 저거 맞아. 일단 그걸로 먼저 작업하고 있어줘. 리깅이나 애니메이션은 너가 새로 만들어준게 진짜 자연스러웠는데, 승규님 버전도 그걸 잘 작업하면 조금 나아지지 않을까 싶어".
> - **모델(셋째 안):** main의 Tripo 독수리(R1105 v2)를 **메시와 텍스처 그대로** 쓰고, 움직여야 하는 곳만 새겨져 있던 깃 경계선을 따라 잘랐다: 날개마다 깃 열둘, 눈알 · 눈꺼풀, 아랫부리. 46,227 삼각형 · 뼈 71 · 재질 하나(전 30,000 · 17). 얼굴은 같은 빛에서 원본과 나란히 놓고 견주었고, 달라진 것은 눈이 또렷해진 것뿐이다. Tripo는 다시 쓰지 않았다. 밤에 새로 만든 두 안(깃털마다 나눈 것, 통째 모양)은 쓰지 않고 재료만 남겨 두었다. [만드는 법](../../ArtSource/Tutorial/README.md) "독수리 v3".
> - **움직임:** 느리고 깊은 날갯짓, 부채처럼 접히는 날개, 바람에 휘는 깃 끝(밤의 움직임을 옮기고 다리 · 발가락 · 접은 날개 값은 이 몸에 맞춰 다시 잼). 앉으면 발바닥이 바닥에 붙어 있고 다리가 몸을 따라 굽는다. 연습장 · 폰 러쉬 구제 · 오프닝의 독수리가 이제 한 코드(`Gameplay/EagleBody`)를 쓴다.
> - **표정 열 가지와 몸짓 다섯:** 앉은 독수리는 8 m 안 폰의 감정표현에 대답한다(기본 → 날개 흔들기 · 도발 → 고개 젓기 · 기쁨 → 춤 · 당황 → 축 처짐 · 분노 → 날개 활짝). 온라인으로 새로 보내는 것은 없다.
> - **일부러 뒤에 남은 고수를 못마땅하게 보는 이스터에그는 넣지 않았다**(dy가 생각 중). 표정만 준비돼 있다(`CourseEagleBird.Feel`).
> - **모델 네 파일(`TU_Eagle.fbx` · `TU_EagleCarved_*.png`)은 12-24 낮에 게임 자리에 들어갔다**(git-lfs, `3d85c141`; 맞는 코드는 `cf64829d`). 코드와 모델은 한 짝이다: 다른 안의 모델에 이 코드를 쓰면 날개와 발가락이 틀리게 접히므로 되돌릴 때는 함께 되돌린다.
> - **검사:** Core 344 · 모의 세션 235 · 빌드용 컴파일(Linux) 통과. JY PC의 Unity(AI가 돌림, `7a9be177`): 연습장 150/150, 코스 독수리 7/7, 튜토리얼 44/46(실패한 둘 L7-2 · B10은 봇을 붙잡는 시험이고 main `60c97d59`에서도 실패하던 것). 볼 것은 [VALIDATION R1151](../../Docs/Network/VALIDATION.md).

> **R1155(12-24) · 2026-12-24 · 폰 대각선 공격 · 퀸 무엄하다! 버프 (코드 · 문서, 프로토콜 v94 그대로, 작업 브랜치 `claude/project-thread-zljs1f`(`claude/project-thread-aitxma` 위), main 아님, Unity · Steam 미확인):** dy: 두 스킬은 약해서 일부러 버프한 것인데 "그래도 약해가지고 조금 더 버프 시켜야 돼".
> - 대각선 공격 넘어짐 1초 → **1.5초**. 무엄하다! 쪼꼬미 5초 → **6초**, 이동 속도 50 % → **40 %**(점프 초속 50 % 그대로). 쿨타임 · 사거리 그대로, 개선판도 그대로. **숫자는 AI가 고름, dy 확인 전.** 값은 `PawnRushSkillParams`의 `DiagonalFlop` · `BaseTiny*`.
> - `JY-skills-graphics-ai`의 스킬 변경(교차 밧줄 기본, 성벽 짓기 카메라, 점프&밟기 멈춤 등)은 모두 의도한 것이라 유지하고, 임시 그래픽은 심사 빌드에 그대로 넣은 뒤 심사용 여섯 맵부터 최종본으로 바꾼다(dy 12-24).

> **R1156 · 2026-12-23 · AI 봇: 온라인에서 막히면 스스로 빠져나옴, 방장 PC 렉 (코드 · 시험 · 문서, 프로토콜 v94 그대로, 작업 브랜치 `claude/project-thread-aitxma`, main 아님, Unity · Steam 미확인):** 사용자(dy)가 봇을 맡음 — 봇은 넣어 두고 큰 버그(길 잃기 · 렉)를 고친다.
> - **막힘의 원인:** 온라인 경기에는 구조가 없고, 봇이 "앞으로 가고 있는지" 재는 시계도 돌지 않았다. 그래서 막힌 봇은 끝까지 그 자리에 있었고, 시비를 두 번 건 봇은 그 판에서 더 걸지 않았다(`SmartBot.WsBrawled`가 진행 소식을 못 받음).
> - **이제:** 4초 동안 밀어도 1 m를 못 벗어나면 물러나기 → 한쪽으로 돌기 → 반대쪽으로 돌기 → 12초 동안 다른 길 찾기 방식 → 그래도 끼어 있으면 **사람의 R과 같은 규칙**(5초 끼임 + 2초 누름, 30초에 한 번, 뒤 체크포인트로만)으로 되돌아가기. 20초 넘게 앞으로 못 가면(헤맴) 길 찾기 방식을 번갈아 바꿈, 순간이동 없음. 코드 `Core/BotUnstick.cs` · `PawnRushBotRunner.Unstick.cs`, 끄는 스위치 `-botNoUnstick`.
> - **렉:** main의 봇에는 0.5초쯤 멈추는 버그가 남아 있었고(봇 마음이 다른 시계를 봄), JY 브랜치의 R1128 수정이 R1155 병합으로 들어왔다. JY 측정으로 같은 판에서 멈춤 60번 → 0번(이 브랜치에서 다시 재지는 않음). 여기에 방장이 쓰지 않는 기록 글을 만들던 것을 없앰. 12-24 JY PC에서 여섯 맵 36명씩 재 봄: 통과 201/216. 심사용 다섯 코스는 R1152의 준비된 길이 이어받았다.
> - **검사:** Core 340 · 모의 세션 204 · 컴파일(빌드용, Linux) 통과. 볼 것은 [VALIDATION R1156](../../Docs/Network/VALIDATION.md).

> **R1155 · 2026-12-23 · JY 브랜치(`JY-skills-graphics-ai`)를 합치고, 잡혔을 때 연타로 너무 빨리 풀리던 것을 고침 (코드 · 시험 · 문서, 프로토콜 v94, 작업 브랜치 `claude/project-thread-aitxma`, main 아님, Unity · Steam 미확인):** 승규 님 단톡방(12-23, dy가 화면을 올림): 세게 연타하면 약 1.5초 만에 풀려서 고쳐야 하고, 연타 UI가 가만히 있어 클릭마다 반응해야 한다. dy: 여러 명이 잡으면 빠져나가기 어렵게 하는 생각을 냈다.
> - **연타:** 혼자 잡혔을 때 9번 → **24번**(당기며 20번, 당기며 점프 17번). 초당 6번이면 1.3초 → 3.8초(계산값). 천천히 눌러도(초당 3번) 결국 풀리고, 0.6초에 한 번은 안 풀린다.
> - **여럿이 잡으면:** 잡은 사람이 한 명 늘 때마다 +50 %, 2.5배까지. 양손으로 잡아도 한 명이다. 숫자는 `RagdollTuning`의 `struggle*`(새 값 `struggleCrowd` · `struggleCrowdMax`), 계산은 `Core/StruggleMeter.cs`.
> - **UI:** 클릭마다 마우스가 눌리며 좌우로 번갈아 기울고, 고리와 불꽃이 튀고, 막대가 부푼다. 빨리 누를수록 뜨거운 색으로 커지며 떨린다(화면 흔들림 설정을 따름). 찬 만큼이 상아색으로 먼저 보이고 금색이 따라온다. 풀리면 터지는 효과. `GripHudGui.cs`.
> - **그대로인 것:** 동시에 잡으면 둘 다 튕기는 것 · 먼저 잡은 쪽만 잡는 것(R1006). "먼저 잡은 사람이 더 세게 당긴다"는 별도 설정은 코드에서 찾지 못했다. 봇은 사람과 비슷한 빠르기로 누르게 했다.
> - **합친 것:** JY의 스킬 · 코스 그래픽 · 봇. 겹친 코드 다섯은 main의 것(R1137 · R1138)을 지켰다.
> - **검사:** Core 339 · 모의 세션 204 · 컴파일(빌드용, Linux) 통과. 에디터 코드 컴파일과 Unity 실행은 하지 않음. 볼 것은 [VALIDATION R1155](../../Docs/Network/VALIDATION.md). 12-24 JY PC 시험 빌드: 초당 6번으로 한 명에게서 3.87초(24번), 두 명에게서 5.87초(36번)에 풀림, 누르기 · 풀기 · 온라인 되돌리기 자동 시험 통과.

> **JY 인계 · 2026-12-22 · `JY-skills-graphics-ai`** — `main`의 `788234b3`에서 스킬 `5a9136b0`, 그래픽 `43534b3f`, AI `a3960b11`만 가져왔다. 로비·꾸미기·탈것·심사 대응을 포함한 이전 통합본은 별도 보존했다. 승규님께 전달할 때는 이 브랜치를 기준으로 한다.

## 2. 옛 상태 줄 (HANDOFF §1)

| 항목 | 상태 |
|---|---|
| 연습장의 다른 기물 · 흑백 · 눈싸움 R1159 (프로토콜 그대로, 연습장 방 `yardv` 3) | 기물 전시대(여섯 기물 + 흑백 발판), 눈밭 네 군데, 뭉치기 · 던지기 · 돌 숨기기, 되던지는 연습 상대. **작업 브랜치 `claude/project-thread-aitxma`, main 아님, 12-28 심사용 빌드에 넣음(dy), 사용자 Unity · Steam 확인 전** ([연습장 설계 §6-D](../../Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md)) |
| AI 봇의 준비된 길 R1152 (프로토콜 **v94** 그대로) | 심사용 다섯 코스(1-1 · 1-2 · 2-1 · 2-4 · 3-2)에서 봇이 사람 기록에서 만든 길을 따라감. JY PC 측정에서 모든 판 12명 전원 통과, 작전실과 나머지 코스는 전의 길 셈. 작업 브랜치 `claude/project-thread-aitxma`, main 아님, **사람이 본 적 없음** ([BOTS §9](../../Docs/Network/BOTS.md) · [VALIDATION R1152](../../Docs/Network/VALIDATION.md)) |
| 왕실 독수리 v3 R1151 (프로토콜 그대로) | main의 Tripo 독수리를 그대로 쓰고 움직이는 곳만 자른 모델(46,227 삼각형 · 뼈 71), 느리고 깊은 날갯짓, 표정 열 가지, 앉은 독수리가 폰의 감정표현에 대답. 연습장 · 폰 러쉬 구제 · 오프닝이 한 코드(`Gameplay/EagleBody`). 작업 브랜치, main 아님, **사용자 미확인** ([VALIDATION R1151](../../Docs/Network/VALIDATION.md)) |
| 붙잡기 탈출 R1155, 막힌 봇 R1156 (프로토콜 **v94**) | 클릭마다 몸에 실제로 준 반발력을 더해서 붙잡은 손들이 버티는 힘을 넘으면 풀림. 아무리 빨리 눌러도 한 명에게서 3초 안팎, 초당 4 ~ 6번이면 3 ~ 5초, 한 명 늘 때마다 +50 %. 풀릴 때 잡고 있던 모두가 밀려남. 클릭에 반응하는 연타 UI(R1155). 막힌 봇이 스스로 빠져나옴. JY 브랜치 병합 포함. 작업 브랜치 `claude/project-thread-aitxma`, main 아님, **사용자 미확인** |
| JY 인계 | 게임·테스트 변경 73개. 자동 검사 결과와 미확인 항목은 [검사 기록](../../Docs/Network/VALIDATION.md) 참고. |

## 3. 옛 할 일 (HANDOFF §2 · §3)

- JY 인계판은 팀의 기존 UI, 접속·매칭·승패 규칙과 플레이 기록 설정을 유지한다. 봇의 이동과 숙련도는 추가 개선이 필요하다.
- **R1159 연습장의 다른 기물 · 흑백 · 눈싸움(12-24, 연습장 방 `yardv` 3, 작업 브랜치 `claude/project-thread-aitxma`, main 아님, 사용자 미확인) — 다음 할 일:** ① dy가 심사용 빌드에 넣기로 했다(12-24). 12-28 전에 dy와 친구가 같은 빌드로 Steam에서 [VALIDATION R1159 표](../../Docs/Network/VALIDATION.md)의 10 ~ 13번을 해 본다(연습장 방 버전이 올라가서 전 빌드와는 같은 연습장에서 만나지 않는다). ② 거기서 문제가 나왔는데 고칠 시간이 없으면 `PracticeYardLayout.Winter`를 `false`로 하면 눈이 없는 연습장이 된다(기물 전시대는 그대로). ③ 눈사람은 사용자가 하자고 하면 따로 만든다: 구르는 물건을 모두에게 이어서 보여 주는 것과 늦게 들어온 사람에게 서 있는 것을 알려 주는 것이 아직 없다. ④ 겨울이 지나면 `PracticeYardLayout.Winter`를 `false`로.
- 승규님 쪽 후속 작업은 UI 재구현, Steam 심사 준비, 봇 개선이다. 심사판의 움직임·입력 기록과 로그 공유 처리 방침은 승규님께 먼저 확인한다.
- **R1152 준비된 길 · R1156 막힌 봇(12-24, 작업 브랜치 `claude/project-thread-aitxma`, 프로토콜 v94, 사람이 본 적 없음) — 다음 할 일:** ① 이 브랜치의 빌드로 방 생성 방 + 봇 열하나, 심사용 여섯 코스에서 [VALIDATION R1152 표](../../Docs/Network/VALIDATION.md)를 본다. ② dy가 정할 것: 나머지 코스의 길 파일도 공개 저장소에 올릴지(지금 허락은 여섯 맵만). 허락이 있으면 1-5 · 2-2 · 2-5 · 3-3 · 알현실부터 — 그 전에는 이 코스가 뽑힌 판의 렉과 막힘이 전과 같다. ③ 1-3 · 1-4 · 2-6 · 3-1 · 3-4 · 3-5는 F1 비행 없이 끝까지 간 사람 기록이 더 있어야 한다. ④ main에 합칠 때 [BOTS §8-4](../../Docs/Network/BOTS.md)를 지킨다.
- **R1151 왕실 독수리 v3(12-24, 작업 브랜치 `claude/project-thread-aitxma`, 사용자 미확인) — 다음 할 일:** ① dy가 셋째 안(원본 얼굴 그대로)의 영상과 [VALIDATION R1151 표](../../Docs/Network/VALIDATION.md)를 보고 고칠 곳이 있는지 말한다. ② 원화 두 장(정면, 위에서 본 것)이 12-24 낮에 왔다. dy "이걸로 멀티뷰부터 제대로 생성하고(2번째 이미지 뷰는 못써먹어서 너가 다시 생성해야함)": 정면은 원화 그대로 두고 뒤 · 옆 · 비스듬한 앞을 Codex로 새로 그린다(주문서와 도구 `ArtSource/Tutorial/EagleR1151/MultiView`). Tripo에 넣는 것은 크레딧이 드니 **dy에게 먼저 묻고**, 새 모델이 지금 것보다 나을 때만 뼈대 · 움직임 · 표정을 옮긴다. ③ dy가 정할 것: 일부러 뒤에 남은 고수를 못마땅하게 보는 이스터에그를 넣을지(표정과 부르는 자리는 준비됨).
- **R1155 붙잡기 탈출(12-24, 작업 브랜치 `claude/project-thread-aitxma`, 사용자 미확인) — 다음 할 일:** ① dy와 승규 님이 [VALIDATION R1155(12-24) 표](../../Docs/Network/VALIDATION.md)로 걸리는 시간이 알맞은지 본다. 빠르게 하려면 `struggleGripForce`를 줄이고 `struggleFastest`도 함께 줄인다. ② 승규 님이 말한 "먼저 잡은 사람이 더 세게 당긴다"를 어디에 넣었는지 묻는다 — 코드에서 찾지 못했다.

## 4. 옛 분야별 안내 (HANDOFF §6)

| 작업 | 먼저 읽을 것 | 그다음 코드 |
|---|---|---|
| JY 인계 | [자동 검사와 남은 확인](../../Docs/Network/VALIDATION.md) · [봇](../../Docs/Network/BOTS.md) | `RagdollLab/PawnRushSkills` · `Game/GameGrade.cs` · `BotPlay` |
| **봇의 준비된 길**(R1152 — 코스마다 길 파일, 새 코스 넣기, 맵을 고친 뒤 봇이 헛디딤) | [BOTS §9](../../Docs/Network/BOTS.md) → [Tools/BotRoutes](../../Tools/BotRoutes/README.md) · [Tools/BotBench](../../Tools/BotBench/README.md) | `BotPlay/RouteBook.cs`(어느 코스가 쓰나 `InUse`) · `RouteCourse*.cs` · `RoutePilot*.cs` · `WayPilot.Route.cs` · `Assets/Resources/BotRoutes` |
| 왕실 독수리의 모델 · 움직임 · 표정(R1151, 연습장 · 폰 러쉬 구제 · 오프닝 공용) | [ArtSource/Tutorial/README "독수리 v3"](../../ArtSource/Tutorial/README.md) → [연습장 설계 §5](../../Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md) · [독수리 구간 스킵](../../Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md) | `Gameplay/EagleBody*.cs` · `RagdollLab/PracticeYard/YardEagle.Anim.cs` · `PawnRush/CourseEagleBird.cs` · `RagdollLab/Tutorial/TutorialIntro.cs` · `RagdollLabEditor/EagleFilm.cs` |
| 매칭 연습장(R870 **1 · 2단계 코드** — 둘러보기 버튼 · 튜토리얼 맵 씬 `PracticeYard` · 독수리 셋 비행, 사본 점검 26개 통과, 사용자 확인 전 · 설계 R867 · 3단계부터 설계만) | **[설계 v0.2](../../Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md)**(**§4-A 공용 대기방 — 연습장이 곧 대기방(로비 = 파티 방 · 대기방 = 연습장 방 · 보이지 않는 매칭 방), 모드와 상관없이 만남, R913 ~ R916 설계 · R918 구현(같은 절 '구현') — 세션은 [SESSION §13](../../Docs/Network/SESSION.md)**, §0-2 만든 것 · 숫자 · 설계와 바꾼 것, §5 독수리, §6-A 바닥 놀이, **§6-D 다른 기물 · 흑백 · 눈싸움 R1159**, §9 단계) → [UI 매칭 연습장](../../Docs/Architecture/UI.md) · [SCENES](../../Docs/Architecture/SCENES.md) | 씬 짓기 `RagdollLabEditor/RagdollLabBuilder.PracticeYard`(메뉴 Development → Practice Yard) · 진행기 `RagdollLab/PracticeYard/PracticeYardCourse` · 독수리 `YardEagle` + `EagleRig` · 숫자 `PracticeYardLayout` · 화면 `Game/PracticeYardHud` · 출입 `Game/PracticeYard`(`Enter` · `Leave` · `GiveBack` · `Moving`) · 매칭 `Bootstrap/PracticeYardBootstrap` · 로비 버튼 `LobbyBootstrap.Yard.cs` · `NetworkHudView`(`BrowseYard`) · `NetworkRuntime`(Attach · FollowMatch) · 점검 `PracticeYardValidation` + `Tools/Run-PracticeYard.ps1` · **R1159 기물 · 흑백 `RagdollLab/PracticeYard/YardPieces` · 눈싸움 `YardSnow*` + `RagdollPawn.Snow` + Core `SnowRules`** · **R918 연습장 방: 규칙 Core `YardRoom` · 세션 `Network/SteamSession.Yard.cs` · 운반자 `RagdollLabSteam/SteamPracticeYardLink` · 메뉴 `GameMenu.UseYard`(파티와 나가기) · 모의 시험 `SessionFlowTests` `R918:` + `FakeSteam`(Invisible 방 · 검색 한 번에 하나)** |
| 첫 실행 튜토리얼(R834 · R839 · R841 — **main**: 수업 · 독수리 오프닝 · 소리 · 인트로 연결, 인트로 흐름은 사용자 확인 전 · **R1022 로비 안내(로비 · 모드 화면 · 매칭 중 연습장) — `Game/NetworkHudView.Guide.cs`, 설계 문서 '로비 안내' 절**) | [튜토리얼 설계 v0.1](../../Docs/Player/TUTORIAL_DESIGN_v0.1.md)(맨 위 사용자 결정 · '회색 상자 1차' · §3 필수 10단계 · §7 첫 실행 흐름 · §10 확인할 것) → 배치도 `Docs/Player/Mockups/R834_TutorialLayout.svg` | 씬 `Assets/Scenes/Tutorial.unity`(메뉴 Development → Tutorial) · `RagdollLabEditor/RagdollLabBuilder.Tutorial`(씬 짓기) · `RagdollLab/Tutorial/TutorialCourse`(진행기) · `TutorialBots`(수업 7 연습 상대 셋) · `TutorialLayout`(좌표) · 점검 `TutorialValidation` + `Tools/Run-Tutorial.ps1` · 맵 `LabLayout` · `RagdollLabBuilder.BuildGeometry` · 구동부 `PlaytestSpawner` · `PawnRushCourseSkills` · 키 `GameSettings.KeyCap` · 인트로 분기 자리 `Bootstrap/IntroController.GoToLobby` · 독수리 모델 v3(R1151) `ArtSource/Tutorial/EagleR1151/Whole` → [README '독수리 v3'](../../ArtSource/Tutorial/README.md), 뼈를 돌리는 곳 `Gameplay/EagleBody` · **점검의 L7-2(달아나는 봇 붙잡기)는 main에서도 거의 늘 실패(12-24, 까닭 모름)** |
