# 합치기_fun: 폰 러쉬 첫 재미 시험판 하나로 묶기 (12-06)

합친 폴더: `04_구현\tree_fun` (저장소와 같은 모양. 커밋은 안 했어요).
바탕: origin/main `ddd4af96` (12-05 18:58, R1012). 저장소 `chess5555\ChessFight`는 읽기만 했어요.
유니티와 게임은 안 켰어요. 브랜치, 커밋, 푸시도 안 했어요.

## 0. 한 줄 요약

- 여섯 나무를 합쳤어요: tree_merged, fun_numbers_cc, fun_knight_promo, fun_queen_rook, fun_hud_passive, tease.
- 충돌 넷은 모두 가짜였어요. fun_numbers_cc 것으로 풀었어요.
- 이음 일을 했어요: 스위치 하나로 다 켜고 끄기, 경기 기록에 시험판 줄 더하기, 낙사 알림에 스킬 이름, 글과 설명 고치기, 번역 줄 31개.
- 컴파일: 에디터, 빌드 둘 다 새 오류 0, 새 경고 0.
- 테스트: 코어 247개, 세션 160개 모두 통과.
- **12-06 검토 뒤 고침**: 검토 17건 중 15건을 고치고, 1건은 일부만 고치고, 1건은 문제가 아니었어요 (`검토_fun.md`). 아래 절에서 바뀐 곳에는 "(12-06 고침)"을 붙였어요. 고친 뒤에도 컴파일 새 오류·새 경고 0, 코어 247 · 세션 160 통과예요.

## 1. 합치기 결과 (파일마다)

명령:

```
python _도구\merge_trees.py --out tree_fun tree_merged trees\fun_numbers_cc trees\fun_knight_promo trees\fun_queen_rook trees\fun_hud_passive trees\tease
```

- 결과 파일: `.cs`·`.txt` 등 45개 바뀜 + 74개 새로 (`.meta` 37개 포함). 자세한 줄은 `tree_fun\_merge_report.txt`.
- 이음 때문에 origin/main에서 두 파일을 더 가져왔어요: `PawnRushSkillFx.SetFourJYC.cs`, `NetworkHudView.Tabs.cs` (`get_file.py`).
  - (12-06 고침) `NetworkHudView.Tabs.cs`는 다시 뺐어요 (origin/main 그대로). 대신 `PawnRushSkillBook.cs`를 가져와 고쳤어요 (스킬 글, 3-d).
- 줄바꿈 경고(WARN)는 없었어요.

| 결과 | 파일 |
|---|---|
| 충돌 (가짜, 2절) | `Core/PawnRushFunTest.cs`, `Core/PawnRushSkillTiming.cs`, `RagdollLab/PawnRushSkills/PawnRushCcTuning.cs`, `Tests/Network/NetworkCoreTests.cs` |
| 여러 나무를 3방향으로 합침 (충돌 0) | `PawnRushCourseSkills.cs`(fun_numbers_cc + fun_hud_passive), `PawnRushSkillBar.cs`, `PawnRushSkillBed.cs`, `PawnRushSkillFacts.cs`, `PawnRushSkillFx.SetFour.cs`, `PawnRushSkillFx.SetFourJY.cs`, `RagdollPawn.Cc.cs`, `RagdollPawn.HandFeel.cs`, `RagdollPawn.SetFour.cs`, `RagdollPawn.SetFourJY.cs`, `RagdollPawn.SkillPlans.cs` (모두 tree_merged + 빌더 넷), `RagdollPawn.PawnRushSkills.cs`, `RagdollNetProtocol.cs` (여섯 나무 모두), `RagdollPawn.Piece.cs` (fun_numbers_cc + tease) |
| 여러 나무에 같은 새 파일 | `PawnRushSkillFx.CcNamePop.cs`, `PawnStepFeel.cs`, `RagdollPawn.CcTuning.cs`, `RagdollPawn.PawnStepFeel.cs`, `RagdollPawn.PlayLog.cs`, `RagdollPawn.SkillCharges.cs`, `PawnStepFeelMenu.cs`, `PawnRushPlayLog.cs`, `PawnRushPlayLog.Lines.cs` |
| tease 것 그대로 | `Strings.txt`, `GameSettings.cs`, `MoveInputSource.cs`, `PawnRushTease.cs`, `PawnRushTease.Tease.cs`, `SettingsWindow.cs`, `PlaytestSpawner.cs`, `SteamSession.cs`, `CrownFinish.cs`, `PawnRushFallNotice.cs`, `PawnRushTeaseHud.cs`, `StartBar.cs`, `GameEmotes.cs`, `MatchNameplate.cs`, `PawnRushBlame.cs`, `PawnRushBlameLook.cs`, `PawnRushSkillFx.Tease.cs`, `PawnRushTeaseShow.cs`, `RagdollPawn.Tease.cs`, `RagdollPawn.Emote.cs`, `SteamPawnRushLink.cs` |
| fun_knight_promo 것 그대로 | `PawnRushPromoFun.cs`, `PawnRushRules.cs`, `LoadingScreenView.Room.cs`, `PawnRushPromoCountText.cs`, `PawnRushPromoTeam.cs`, `PromotionChooser.cs`, `StationPromotion.cs`, `PawnRushKnightFun.cs`, `PawnRushSkillFx.KnightFun.cs`, `PawnRushSkillFx.SetThree.cs`, `RagdollPawn.BookSkills.cs`, `RagdollPawn.KnightFun.cs` |
| fun_queen_rook 것 그대로 | `PawnRushQueenRookFun.cs`, `PawnRushSkillFx.FunQueenRook.cs`, `PawnRushSkillFx.SetFourC.cs`, `RagdollPawn.FunQueenRook.cs`, `RagdollPawn.SetFourC.cs`, `RagdollPawn.SetFourJYC.cs` |
| fun_hud_passive 것 그대로 | `PawnRushCodexRows.cs`, `PawnRushFunHud.cs`, `PawnRushFunHudView.cs`, `PawnRushSkillFx.FunHud.cs`, `PawnRushSkillWindow.cs`, `RagdollPawn.FunHud.cs`, `RagdollPawn.cs`, `TutorialCourse.cs` |
| fun_numbers_cc 것 그대로 | `PawnRushFunNumbers.cs`, `PawnRushSkillFx.FunPin.cs`, `PawnRushSkillFx.SetFourJYB.cs`, `RagdollPawn.FunNumbers.cs`, `RagdollPawn.SetFourJYB.cs`, `PawnRushFunTestMenu.cs` |

## 2. 충돌과 푼 방법

넷 다 "가짜 충돌"이에요. fun_numbers_cc 보고 295줄이 미리 말한 그대로예요.

- 까닭: 세 파일(`PawnRushFunTest.cs`, `PawnRushSkillTiming.cs`, `PawnRushCcTuning.cs`)은 tree_merged에서 처음 생긴 파일이에요. 합치기 도구는 origin/main을 바탕으로 보니 "새 파일인데 나무마다 다름"으로 봐요. `NetworkCoreTests.cs`는 tree_merged가 고친 자리를 fun_numbers_cc가 다시 고쳤어요.
- 확인: 네 파일 모두 fun_knight_promo, fun_queen_rook, fun_hud_passive의 것이 tree_merged와 바이트까지 같았어요. tease에는 네 파일이 없었어요. 그래서 바뀐 쪽은 fun_numbers_cc 하나뿐이에요.
- 풀이: 네 파일을 fun_numbers_cc 것으로 바꿨어요 (`cmp`로 같음 확인). 충돌 표시는 하나도 안 남았어요. `_merge_conflicts.txt`는 지웠어요.
- `NetworkCoreTests.cs`는 BOM + LF 그대로예요 (origin/main과 같음).

## 3. 이음 (glue) 목록

줄 번호는 `tree_fun` 안의 줄이에요.

### a. 스위치 하나 (`PawnRushFunTest.On`)

- `Game/PawnRushTease.cs:34-43`: `Enabled` = 자기 손잡이 && 스위치. `Knob`은 손잡이만. `-noTease`는 그대로 손잡이만 꺼요 (88줄).
- `RagdollLab/PawnRushSkills/PawnRushBlame.cs:82`: 만들지 말지는 `Knob`으로 봐요. 스위치가 꺼져 있으면 만들어져도 쉬어요 (`Enabled`가 false).
- `RagdollLabSteam/PawnRushPlayLog.cs:94-118`: 스위치가 켜져 있으면 기록도 켜요 (`-noPlayLog`가 이김). 스위치가 꺼지면(에디터 메뉴) 기록도 꺼요. `-playLog`나 기록 메뉴로 켠 것은 남겨요. 부품 이름 `경기 기록 [PRLOG]`.
- `RagdollLab/PawnRushSkills/PawnRushFunNumbers.cs:105-128`: 다른 빌더의 손잡이 24개를 `PawnRushFunTest.Part`로 등록했어요 (나이트 5, 승격 2, 퀸·룩 6, 화면·패시브 10, 놀림 1). 원래 있던 7개(96-102줄)와 기록 1개를 더해 모두 32개예요. 판 시작의 `[FunTest]` 한 줄에 모두 나와요.
- (12-06 고침) **온라인에서는 방의 스위치를 따라요.** 방을 만든 PC가 방 데이터 `funTest`(1/0)에 자기 스위치를 써요 (`SteamSession.CreateLobby`, `RoomFunTest`). 판이 열릴 때 모든 PC가 그 값으로 `PawnRushFunTest.On`을 바꾸고, 판이 끝나면 자기 값으로 돌려요 (`SteamPawnRushLink.Attach` / `OnDestroy`). 그래서 출발 막대 카운트다운, 결승 배너, 승격 카드, 스킬 바 충전, 180 모양이 모든 PC에서 같아요. 호스트만 `-funTest off`로 켜도 그 판은 모두 꺼진 채로 해요.
- (12-06 고침) 출발 막대 `Countdown`과 결승 `Banner`는 이제 스위치만 봐요 (놀림 고리 손잡이 `-noTease`는 안 봐요). `-noTease`는 PC마다 달라서, 보면 막대가 PC마다 다른 때 내려가요.
- (12-06 고침) 몸 부품(핀 고무줄, 성수병 미끌, 대각선 팽이)과 CC 세기는 **폰 러쉬 판(`CourseSkills.SkillTree`)이나 스킬 시험장(`PawnRushSkillBed`)에서만** 해요 (`PawnRushFunNumbers.Here`). 튜토리얼, 연습장, 다른 모드는 origin/main 그대로예요. 글(설명)은 어디서나 손잡이만 봐요.

### b. 경기 기록 (`[PRLOG]`)

- 잇기: `PawnRushPlayLog.cs:246-277` (OnEnable/OnDisable). `PawnRushTease.Logged`, `PawnRushPromoTeam.Logged` → `External`. `PawnRushKnightFun.Logged` → `OnKnight`(370줄: `skill=176` 또는 `143`을 앞에 붙임). 퀸·룩 이벤트 넷, 화면·패시브 이벤트 여섯도 이었어요 (379-485줄, 모두 try/catch).
- blame의 skill: `PawnRushBlame.cs:555-580` `Decide`. how=skill이면 `skill=<번호>`를 맨 앞에, 모르면 `skill=0`, 스킬이 아니면 키 없음. 번호 찾기 `SkillOf` 218, 240줄 (원인 말 → 칸 스킬 이름, 아니면 진행 중 스킬; 순간 종류 → 스킬. **추측**이 섞인 짐작이에요).
  - (12-06 고침) CC(`S4Cc`)가 이미 아는 스킬 번호를 0으로 덮던 것을 막았어요. `GiveCc`에 선택 인자 `skill`을 더했어요 (`RagdollPawn.CcGivenSkill`). 성수병 미끌(147), 행차 되감기 콰당(165), 핀 고무줄·띠용(175)이 자기 번호를 넘겨요. 번호가 없으면 같은 적의 같은 순간 `SkillHit` 번호를 써요.
- 새 값과 줄 (종합안 2절):
  - `hit`의 `rank=` (두 팀 전체 순위), `rep=` (같은 적 연달아): `PawnRushPlayLog.Lines.cs:174-191`.
  - `dist=`: hit에는 원래 있음. fall에는 src=skill일 때 (`PawnRushPlayLog.cs:1036`, 1173).
  - 잃은 시간: 새 줄 `lost` (`PawnRushPlayLog.cs:1091-1146`). 스킬 닿음, 잡기, 다이빙·던지기·부딪힘 넘어짐, 배미끄럼·단단한 몸에서 열려요 (Lines 191, cs 1276, 1345, 1064).
  - 낙사 원인 solo/brawl/skill: `fall`의 `src=` (`PawnRushPlayLog.cs:1153`, 1172). **요청과 다른 점**: `cause=`는 이미 kill/water/fell/zone이라 형식 2를 안 깨려고 `src=`에 넣었어요 (`down`도 `src=`를 써요).
  - 새 줄 `incoming` (핀!·행차 준비 때 겨눠진 적마다, 1045줄), `pin` (고무줄 핀 단계, 948줄). `start`에 `fun= promos= dupes=` (601줄).
  - 줄 이름 충돌 막기: `lost incoming pin`을 기록기 자신의 이름에 넣었어요 (Lines 689).
- 요약 도구 `_도구/playlog_summary.py`: 새 표 여섯 (낙사 src, 잃게 한 시간, 맞은 사람 순위, 겨눔, 핀, 놀림 고리 자리별) + 9-2 판정표 둘 (경기마다, 모두). 놀림은 자리마다 한 판의 메롱·대꾸·복수·탓을 세요. `late=1`은 새 누름으로 안 세요.
- 가짜 줄 시험: `scratchpad\prlog_fake\Player.log`(시험판 두 경기)와 `prlog_fake2`(형식 1). 손으로 센 값과 표가 모두 맞았어요 (7절).
- `telemetry.md`: 표의 hit/fall 줄, 새 줄 셋, 손잡이 셋, 5절 켜기, 14절(이번 일)을 고쳤어요.

### c. 낙사 알림에 스킬 이름

- `PawnRushFallNotice.cs:192-197`: 스킬로 떨어졌고 스킬을 알면 "○○의 '핀'에 떨어졌어요!" (물: "…에 밀려 물에 빠졌어요!", 상대 진영: "…에 밀려났어요!"). 모르면 원래 "○○에게 떨어졌어요!".
  - (12-06 고침) 스킬 이름 끝의 `!`, `~`를 떼고 따옴표로 감싸요 ("무엄하다!에" → "'무엄하다'에"). 번역 줄은 그대로예요.
- 이름은 Game에서 와요: `PawnRushTease.BlameNote.Skill`, `SkillName` (`PawnRushTease.cs:122-126`). `PawnRushBlame.Heard`(599-613줄)가 받은 번호로 `PawnRushSkillBook.Name`을 채워요.
- 번호는 탓 순간(`SkillFxKind.Tease`)의 `size`에 실어요 (`PawnRushBlame.cs:563`). 원래 0이고 아무도 안 읽던 칸이에요. 패킷 모양은 그대로예요 (size는 원래 100분의 1 단위로 보내요, 655까지).

### d. 글과 설명

- 176 설명: `PawnRushFunNumbers.cs:225-245` `FactsCc(id, s)`. 머리 쿵(`ForkBonk`)이 켜져 있으면 납작(Flat, 시험 숫자면 3초) + 헤롱헤롱(`BonkDizzy` 2초, "옆 3 m 둘 머리 쿵"). 부르는 곳 `PawnRushSkillFacts.cs:47`.
- 핀 글: `RagdollPawn.SetFourJYB.cs:438`. 고무줄 핀이 켜져 있으면 "핀! N명 핀", 아니면 원래 "N명 멈춤".
- 룩 오르기 1.0: ~~`Game/NetworkHudView.Tabs.cs` 도감 막대가 `CodexClimb`를 물어요~~ (12-06 고침) 도감 막대는 모든 모드의 값이라 origin/main 그대로(0.7) 둬요. 대신 도감의 "폰 러쉬" 칸에 룩만 한 줄 더 나와요: `+ 오르기 1.0 · 폰 러쉬에서는 벽을 더 빨리 오른다 (다른 모드 0.7)` (`PawnRushCodexRows.cs`).
- (12-06 고침) **스킬 글**: 시험판이 바꾼 9개 스킬(181, 176, 175, 147, 178, 180, 143, 164, 165)의 설명(Tab 스킬 시트, 스킬 시험장, K탭 마우스 올림)과 7개의 카드 한 줄(승격 카드, 도감, K탭)을 새 동작으로 써요. `PawnRushFunNumbers.How(id)` / `Card(id)`, 부르는 곳은 `PawnRushSkillBook.How` / `Card` (모든 곳이 거쳐요)와 `PawnRushSkillWindow` 마우스 올림 한 줄. 끝의 "· 등급 · 쿨 N초"는 뺐어요 (옆의 태그가 시험안 쿨을 보여요). 숫자는 손잡이와 기본 숫자에서 읽어요. 스위치·손잡이가 꺼지면 원래 글이에요.

### e. 번역 줄 (`Strings.txt`, 4개 언어, 탭)

- 31줄 + 설명 줄 4개 (tease 것 1370 → 1405줄, origin/main은 1351줄). UTF-8, BOM 없음, LF 그대로예요.
- 낙사 알림 3 (990-992), 튜토리얼 8-2 2 (781-783), 방 규칙 6 (589-596), 승격 고르기 2와 발판 글씨 4 (1011-1017; "고르는 중"은 이미 있었어요), 키 안내 14 (1018-1032).
- 키 안내(`PawnRushFunHud.cs:237`)와 발판 글씨(`PawnRushPromoCountText.cs:59-63`)는 그냥 한국어였어요. `Loc.F`, `Loc.T`를 거치게 바꿨어요 (원래 발판 글씨 `StationPromotion`도 Loc을 써요).
- 말풍선 "쿵!", "?"는 원래 게임도 번역 안 하는 말이라 그대로 뒀어요.
- 러시아어 칸은 원래 "준비 안 됨"이라 아직 화면에 안 나와요. 영어·중국어 번역은 제가 쓴 거예요 (**추측** 품질, 사람이 한 번 봐야 해요).

### f. 총괄 결정

- 165 잃는 시간 상한 4초: 손대지 않았어요 (`PawnRushQueenRookFun.RewindLostCap` 4).
- 180 걷는 룩: `PawnRushSkillFx.SetFourJYC.cs:717-723`. `WallWalkOn`이면 회색 석상·주저앉은 모양(`WantGiant` 회색, `WantStretch`)을 안 해요. 망치는 그대로예요. 매 프레임 "원함" 호출이라 안 부르면 원래 모습이 돼요. 그림만 바뀌어서 간단하고 안전하다고 봤어요.

### g. 나무 사이 이음 점검

- 165 준비: `UpdateProcessionFun`이 `planPhase = Windup`, `planDir`, `planPoint`를 두고, `RunSlots`가 `activeSkill = 165`를 둬요. 화살표(`FunAimedAt`)가 읽는 값이 다 있어요. 맞아요.
- 나이트 숫자: `RagdollPawn.KnightFun.cs`가 `s.jyForkRange`, `s.kickWindup`을, `SetFourJY.cs`가 `s.jyMarkRange`, `s.flatSeconds`를 읽어요. 빌더 1의 숫자(4 m, 3초, 0.35초)가 그대로 들어가요. 맞아요.
- 스킬 1 쿨: 시험안 표(`PawnRushSkillTiming`)에 1번 줄이 없어요. 그래서 1번은 자기 5초 / 한 걸음 3.5초를 써요. 맞아요.
- CC 세기와 튜토리얼: 원래는 튜토리얼에서도 켜졌어요 (코스 스킬이 매 프레임 `FollowFunTest`를 불러요). `PawnRushCcTuning.cs:164`에 `TutorialCourse.Current == null`을 더해 튜토리얼에서는 원래대로 했어요. (12-06 고침) 이제 `CcOn`이 판이나 시험장도 물어서 연습장에서도 원래대로예요.

### h. 프로토콜

- v71 하나뿐이에요. `Network/SteamSession.cs:284-292` 설명을 시험판 전체로 고쳤어요: 놀림 고리(입력 10, Tease 순간, 탓의 size에 스킬 번호), 다른 부품의 새 count(JyBeam 20-22, S4Bonk 2, S4Return 50-54, S3Kick 0의 size, S4Carpet 5-7, S4Shout 2, S4Say 200), 방 규칙 비트 12-14. 번호 문자열은 그대로 `...network.v71`이에요.
- (12-06 고침) 방 데이터 `funTest` 한 칸을 더했어요 (패킷이 아니라 방 데이터예요). v71 설명에 적었어요. 번호는 안 올렸어요.
- 새 `SkillFxKind`는 없어요 (Tease 하나뿐, tease 나무 것).

## 4. 손잡이 (모두 static, 직렬화 안 함)

꺼진 판 = origin/main과 같아요. 손잡이 하나를 끄면 그 부분만 origin/main으로 가요.

| 손잡이 | 기본 | 하는 일 | 끄는 법 |
|---|---|---|---|
| `PawnRushFunTest.On` | 켬 (`DefaultOn`) | 아래 전부 | `-funTest off` 또는 `-noFunTest`, 에디터 `ChessFight > Pawn Rush > Fun Test > Off` |
| `PawnRushSkillTiming.Selected` | 스위치 따라 시험안(1) | 쿨·충전 시험안 표 | 스위치 끄기, 또는 손으로 `Now`(0) |
| `PawnRushFunNumbers.Numbers` | true | 스킬 숫자 (대각선 각, 176 사거리 4 m, 납작 3초, 핀 준비 0.4초, 성수병 3.5 m 8초, 힘세지기 1.0, 무엄 0.6초, 뒷발 0.35초) | `= false` |
| `.PinRubber` | true | 175 고무줄 핀 2.5초, 줄 2 m. 폰 러쉬 판·시험장에서만 (12-06) | `= false` |
| `.PinSnapMaxExtra` | 1.5 m | (12-06 새) 띠용이 핀 자리까지 끌고 갈 수 있는 거리의 덤 (줄 + 이 값). 더 멀거나 잃는 시간이 상한을 넘으면 끌지 않고 핀만 풀어요 | 숫자만 |
| `.HolySlip` | true | 147 미끌 1.5초. 판·시험장에서만 (12-06) | `= false` |
| `.DiagSpin` | true | 181 팽이. 판·시험장에서만 (12-06) | `= false` |
| `.CcTuning` | true | CC 세기(StrongTry + 같은 사람 1.5초). 판·시험장에서만, 튜토리얼 빼고 (12-06) | `= false` |
| `.RookClimb` | true | 룩 오르기 1.0 (폰 러쉬 판). 도감 "폰 러쉬" 칸에 "+ 오르기 1.0" 줄 (12-06: 막대는 origin 그대로) | `= false` |
| `.BedOpen` | (상태) | (12-06 새) 스킬 시험장이 열려 있는 동안 true. 손잡이가 아니라 시험장이 켜고 꺼요 | 건드리지 않아요 |
| `PawnRushKnightFun.ForkHome` | true | 176 뒤 집으로 돌아감 (0.6초) | `= false` |
| `.ForkBonk` | true | 족쇄 대신 머리 쿵 (헤롱 2초) | `= false` |
| `.AirSkills` | true | 공중 176·143 | `= false` |
| `.AirKickNoSpring` | true | 공중 143 반동 없음. (12-06) 공중에서 쓴 뒷발은 이 손잡이가 꺼져도 반동이 없어요 (공중 스킬이 켜져 있을 때). 땅에서 쓰고 공중에 뜬 뒤 차는 경우만 이 손잡이가 정해요 | `= false` |
| `.Snort` | true | 143 푸르릉 | `= false` |
| `PawnRushPromoFun.CountOn` | true | 승격 수 (방 설정 "한 명 빼고" 기본) | `= false` 또는 방에서 "팀마다 2" |
| `.NoDuplicatesOn` | true | 같은 기물 금지 (네 기물 먼저) | `= false` 또는 방에서 "겹쳐도 됨" |
| `PawnRushQueenRookFun.CarpetRewind` | true | 165 되감기 (최대 5 m, 잃는 시간 4초 상한) | `-qr.rewind=off` |
| `.CarpetPrep` | 0.3초 | 165 준비 | `-qr.prep=0` |
| `.WallWalk` | true | 180 중 룩 걷기 (+ 회색 석상 안 함) | `-qr.wallwalk=off` |
| `.WallNoStand` | true | 벽 위에 못 섬 | `-qr.wallnostand=off` |
| `.InsolentPop` | true | 164 뿅 1 m | `-qr.pop=off` |
| `.QueenRunsInPrep` | true | 퀸 준비 중 달림 | `-qr.queenruns=off` |
| `PawnRushFunHud.OldStep` | true | 폰 F = 옛 두 걸음(1) | `= false` |
| `.JumpCut` | true | 걸음 뒤 점프·다이빙 속도 자르기. (12-06) 끄면 걸음+점프가 약 4.2 m까지 가요. 비교용으로만 꺼요 | `= false` |
| `.StepGround` | true | 둘째 걸음은 바닥에서만 | `= false` |
| `.IncomingArrow` / `.IncomingCarpetRoll` | true | 핀!·행차 화살표 | `= false` |
| `.QuestionMark` | true | "?" 말풍선 | `= false` |
| `.KeyHints` | true | F·E 안내 | `= false` |
| `.TutorialText` | true | 튜토리얼 8-2 글 | `= false` |
| `.BellySlide` | true | 비숍 배미끄럼 | `= false` |
| `.SolidBody` | true | 룩 단단한 몸 | `= false` |
| `PawnRushTease` (`Knob`) | true | 놀림 고리 전체 | `-noTease`, `PawnRushTease.Enabled = false` |
| `PawnRushTease.Blame` / `FallNoticeName` / `Revenge` / `RevengeStamp` / `RevengeNameplate` | true | 탓, 낙사 알림 이름, 복수, "복수!" 도장, 이름표 | `= false` |
| `PawnRushTease.TeaseKey` / `MovingSticker` / `VictimScreen` / `ReplyEdge` / `KeyHints` / `RevengeJoy` | true | C 메롱, 움직이며 그림, 당한 쪽 화면, 대꾸, 안내, 복수 기쁨 | `= false` |
| `PawnRushTease.TeaseKnockbackMul` | 1 (꺼짐) | 우쭐 (메롱 중 밀림 배수) | 1 그대로 |
| `PawnRushPlayLog.Enabled` | 스위치 따라 켬 | 경기 기록 `[PRLOG]`. (12-06) 스위치가 꺼지면 꺼져요 (설명을 동작에 맞췄어요). 온라인에서는 방의 스위치를 따라요 | `-noPlayLog`, 기록 메뉴, `= false` |
| `PawnRushPlayLog.RepWindow` / `LossFreeFor` / `LossCap` | 10 / 0.25 / 15 | rep 창, lost의 "풀림" 꼬리, lost 상한 (초) | 숫자만 (기록 값) |

## 5. origin/main 대비 바뀐 파일과 새 파일 (전체)

바뀐 파일 45개 (모두 인코딩·줄바꿈이 origin/main과 같아요. BOM은 `RagdollPawn.cs`, `NetworkCoreTests.cs` 둘만, 원래도 BOM). (12-06 고침) `NetworkHudView.Tabs.cs`가 빠지고 `PawnRushSkillBook.cs`가 들어와서 수는 그대로예요. 검토 뒤 고친 파일은 `검토_fun.md`에 있어요.

```
Assets/Resources/Localization/Strings.txt
Assets/Scripts/Core/PawnRushRules.cs
Assets/Scripts/Game/GameSettings.cs
Assets/Scripts/Game/LoadingScreenView.Room.cs
Assets/Scripts/Game/MoveInputSource.cs
Assets/Scripts/Game/SettingsWindow.cs
Assets/Scripts/Gameplay/Playtest/PlaytestSpawner.cs
Assets/Scripts/Network/SteamSession.cs                      (+ 이음: v71 설명)
Assets/Scripts/PawnRush/CrownFinish.cs
Assets/Scripts/PawnRush/PawnRushFallNotice.cs               (+ 이음)
Assets/Scripts/PawnRush/PromotionChooser.cs
Assets/Scripts/PawnRush/StartBar.cs
Assets/Scripts/PawnRush/StationPromotion.cs
Assets/Scripts/RagdollLab/Emotes/GameEmotes.cs
Assets/Scripts/RagdollLab/MatchNameplate.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushCodexRows.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushCourseSkills.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillBar.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillBed.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillBook.cs            (12-06 고침: 시험판 스킬 글)
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFacts.cs           (+ 이음)
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.SetFour.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.SetFourC.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.SetFourJY.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.SetFourJYB.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.SetFourJYC.cs   (이음)
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.SetThree.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillWindow.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.BookSkills.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.Cc.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.HandFeel.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.PawnRushSkills.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.SetFour.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.SetFourC.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.SetFourJY.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.SetFourJYB.cs        (+ 이음)
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.SetFourJYC.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.SkillPlans.cs
Assets/Scripts/RagdollLab/RagdollNetProtocol.cs
Assets/Scripts/RagdollLab/RagdollPawn.Emote.cs
Assets/Scripts/RagdollLab/RagdollPawn.Piece.cs
Assets/Scripts/RagdollLab/RagdollPawn.cs
Assets/Scripts/RagdollLab/Tutorial/TutorialCourse.cs
Assets/Scripts/RagdollLabSteam/SteamPawnRushLink.cs
Tests/Network/NetworkCoreTests.cs
```

새 파일 37개 (+ 각 `.meta`, 모두 UTF-8 BOM 없음 + LF):

```
Assets/Scripts/Core/PawnRushFunTest.cs
Assets/Scripts/Core/PawnRushPromoFun.cs
Assets/Scripts/Core/PawnRushSkillTiming.cs
Assets/Scripts/Game/PawnRushTease.cs                         (+ 이음)
Assets/Scripts/Game/PawnRushTease.Tease.cs
Assets/Scripts/PawnRush/PawnRushPromoCountText.cs            (+ 이음: Loc)
Assets/Scripts/PawnRush/PawnRushPromoTeam.cs
Assets/Scripts/PawnRush/PawnRushTeaseHud.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushBlame.cs                (+ 이음)
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushBlameLook.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushCcTuning.cs             (+ 이음)
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushFunHud.cs               (+ 이음: Loc)
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushFunHudView.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushFunNumbers.cs           (+ 이음)
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushKnightFun.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushQueenRookFun.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.CcNamePop.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.FunHud.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.FunPin.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.FunQueenRook.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.KnightFun.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushSkillFx.Tease.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnRushTeaseShow.cs
Assets/Scripts/RagdollLab/PawnRushSkills/PawnStepFeel.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.CcTuning.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.FunHud.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.FunNumbers.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.FunQueenRook.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.KnightFun.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.PawnStepFeel.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.PlayLog.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.SkillCharges.cs
Assets/Scripts/RagdollLab/PawnRushSkills/RagdollPawn.Tease.cs
Assets/Scripts/RagdollLabEditor/PawnRushFunTestMenu.cs
Assets/Scripts/RagdollLabEditor/PawnStepFeelMenu.cs
Assets/Scripts/RagdollLabSteam/PawnRushPlayLog.cs            (+ 이음)
Assets/Scripts/RagdollLabSteam/PawnRushPlayLog.Lines.cs      (+ 이음)
```

저장소 밖 도구와 문서: `_도구/playlog_summary.py`, `telemetry.md` (이 폴더).

## 6. 컴파일

| 설정 | 명령 | 결과 |
|---|---|---|
| 에디터 | `compile_check.py --name fun_merged --tree tree_fun` | **OK, 새 오류 0**. 16개 어셈블리 종료 0. 경고 18, 새 경고 0 (base 18) |
| 빌드 | `compile_check.py --name fun_merged_player --player --tree tree_fun` | **OK, 새 오류 0**. 10개 어셈블리. 경고 9, 새 경고 0 (base 9) |

출력: `C:\cf-pawnrush\compile\out\fun_merged`, `...\fun_merged_player_player`. 이음을 다 한 뒤 다시 돌린 값이에요.

(12-06 고침 뒤 다시)

| 설정 | 명령 | 결과 |
|---|---|---|
| 에디터 | `compile_check.py --name fun_fix --tree tree_fun` | **OK, 새 오류 0**. 16개 어셈블리. 경고 18, 새 경고 0 (base 18) |
| 빌드 | `compile_check.py --name fun_fix_player --player --tree tree_fun` | **OK, 새 오류 0**. 경고 9, 새 경고 0 (base 9) |

출력: `C:\cf-pawnrush\compile\out\fun_fix`, `...\fun_fix_player_player`.

## 7. 테스트

빌더 1과 같은 방법이에요 (`Tools/Test-NetworkCore.ps1`과 같은 소스, 유니티 mono csc). 폴더: `C:\cf-pawnrush\coretest_fun_merged\src` (origin/main 코어 소스 + `tree_fun`의 7개 파일, `Strings.txt` 포함).

- 코어 테스트: **247개 통과**, 실패 0 (번역 표 시험 "localization: the shipped table" 포함: 새 31줄에 칸 수·`{0}` 맞음, 겹침 없음).
- 세션 테스트: **160개 통과**, 실패 0.
- (12-06 고침 뒤 다시) 폴더 `C:\cf-pawnrush\coretest_fun_fix\src` (같은 방법, `SteamSession.cs`의 `RoomFunTest`·`funTest` 방 데이터 포함): 코어 **247 통과**, 세션 **160 통과**, 실패 0. 출력은 `src\Temp\core_out.txt`, `src\Temp\session_out.txt`.
- 요약 도구: 가짜 로그로 돌림 (`C:\Users\trews\AppData\Local\Temp\claude\s\861208503310\scratchpad\prlog_fake\Player.log`, `...\prlog_fake2\Player.log`). 경기 1의 9-2 값(8 m 넘는 맞힘 2, 날아가는 스킬 낙사 1, 선두 바뀜 2, 한 사람 1.2, 나이트 1, 4초 넘음 1, rep 2), 기물별 잃은 시간(비숍 5.5, 폰 4.0, 나이트 1.5, x3.67), 놀림 자리별(W1 메롱 2, 대꾸 1, 탓 1, 당함 1 / B1 late 1은 누름에 안 셈)이 손으로 센 값과 같았어요. 형식 1 로그와 섞어도 돌아요.

## 8. 유니티에서 먼저 볼 것

1. Console 컴파일 오류 0인지 봐요. `Editor.log`도요.
2. 오프라인 폰 러쉬를 봇과 시작해요. Console에 `[FunTest] funTest on: 경기 기록 [PRLOG], …, 놀림 고리 …`가 한 줄 나와야 해요. 부품 32개가 다 이름으로 나오는지 봐요.
3. 같은 판에서 `[PRLOG] ev=start … fun=1 promos=minus1 dupes=first4`가 나오는지 봐요 (기록이 저절로 켜짐).
4. 비숍 핀!으로 봇을 맞혀 떨어뜨려요. 내 화면이 아니라 봇 쪽 낙사지만, 기록에 `ev=fall … src=skill dist=…`, `ev=blame … skill=175`, `ev=lost …`가 나와야 해요. 반대로 봇에게 핀으로 떨어지면 "○○의 '핀'에 떨어졌어요!"가 떠야 해요 (12-06: 따옴표, 끝 `!` 없음).
5. K탭(스킬 트리)에서 176 설명이 "납작 + 헤롱헤롱"인지, 핀! 쓴 뒤 스킬 글이 "핀! 1명 핀"인지 봐요. (12-06) Tab 스킬 시트, 승격 카드, K탭 마우스 올림에서 181·176·175·147·178·180·143·164·165의 글이 새 동작(팽이, 고무줄 핀, 미끌, 걷는 룩, 뿅, 되감기 등)인지 봐요. 글이 잘리거나 넘치지 않는지도요.
6. 룩 180 성벽 짓기: 룩이 걷고, 회색 석상이 아니고, 망치는 머리 위에 있어야 해요. (12-06) 벽을 짓는 중에 CC를 맞고 풀린 바로 그 프레임에 낭떠러지 쪽으로 밀어도 떨어지지 않는지 봐요.
7. 로비 기물 도감에서 룩 오르기 막대가 0.7(origin 그대로)이고, "폰 러쉬" 칸에 "+ 오르기 1.0" 줄이 하나 있는지 봐요 (12-06 바뀜).
8. 튜토리얼 8-2를 해요. 글이 새 글인지, `[CcTuning] fun test off` 줄이 튜토리얼에 들어갈 때 나오는지 봐요.
9. 언어를 영어로 바꿔 키 안내("F F: second one at an enemy")와 발판 글씨, 방 규칙 줄(Promotions, Same piece)을 봐요.
10. 메뉴 `ChessFight > Pawn Rush > Fun Test > Off`로 끄고 다시 해요: `[PRLOG]` 줄이 없고, 놀림 키·화살표가 없고, 낙사 알림이 원래 글이어야 해요.
11. 끝나면 `python _도구\playlog_summary.py "%LOCALAPPDATA%\Unity\Editor\Editor.log"`로 9-2 표가 나오는지 봐요.
12. (12-06 새) **스위치가 다른 두 PC**: 호스트는 `-funTest off`, 손님은 기본(켬)으로 방에 들어가요. 손님 로그에 `[FunTest] 방의 스위치를 따라요`가 나오고, 두 화면의 출발 막대 카운트다운·결승 배너·승격 카드·스킬 바 충전이 같아야 해요. 판이 끝나 로비로 오면 손님 스위치가 다시 켬인지 봐요. 거꾸로(호스트 켬, 손님 끔)도 한 번 해요.
13. (12-06 새) **핀 띠용 먼 곳**: 핀 맞은 적을 줄(2 m)보다 훨씬 멀리(3.5 m 넘게) 날려 보내요. 핀 자리로 끌려오지 않고 "뿅" 하고 풀려야 해요. 가까우면 원래처럼 끌려와요.
14. (12-06 새) **행차 되감기와 공중**: 퀸 165가 점프 중이거나 떨어지는 적을 지나가요. 공중의 적은 되감기 목록에 안 들어가야 해요 (땅에 선 적만 콰당 후 되감기).
15. (12-06 새) **무엄 뿅**: 164로 사다리·벽에 매달린 적, 잡힌 적, 줄에 매달린 적, 움직이는 발판 위 적을 맞혀요. 뿅(1 m)이 없어야 해요. 땅에 선 적만 뿅이에요.
16. (12-06 새) **연습장·튜토리얼**: 스위치 켬으로 연습장에서 핀·성수병·대각선을 맞혀요. 고무줄·미끌·팽이 없이 origin/main 동작이어야 해요. 스킬 시험장(`PawnRushSkillBed`)에서는 새 동작이 나와야 해요.
17. (12-06 새) 하나의 판 뒤 같은 PC에서 새 판을 열어요. 놀림 표(누가 누굴 놀렸는지)가 앞 판에서 넘어오지 않는지 봐요 (복수 도장이 바로 뜨면 안 돼요).

## 9. 남은 위험

- **유니티에서 아무도 안 돌려 봤어요.** 컴파일과 코어·세션 테스트만 했어요.
- **이 브랜치는 기본으로 기록을 써요.** 시험판 스위치가 기본 켬이라, 보통 플레이어의 Player.log(물리 담당 PC)에도 `[PRLOG]` 줄이 생겨요. telemetry의 12-05 결정("기본 꺼짐")과 달라요. 시험판 빌드에서는 맞지만, main에 합칠 때는 다시 정해야 해요. 줄이 많을 때 Debug.Log 비용으로 호스트 프레임이 조금 떨어질 수 있어요 (**추측**, 잰 적 없음).
- 스킬 이름은 한국어뿐이에요 (`PawnRushSkillBook`은 번역이 없어요). 영어 화면의 낙사 알림은 "Rook 철수's '핀' knocked you off!"처럼 한국어 스킬 이름이 섞여요. 원래 스킬 칸 이름도 한국어라 같은 문제예요. (12-06) 새 스킬 글(`PawnRushFunNumbers.How`, `Card`)도 한국어뿐이고, 제가 쓴 글이라 사람이 한 번 봐야 해요.
- 탓의 스킬 번호는 짐작이에요 (`PawnRushBlame.SkillOf`: 원인 말 → 칸 스킬, 진행 중 스킬, 순간 종류). 틀리면 낙사 알림에 다른 스킬 이름이 나와요. 모르면 0이라 원래 글로 가요 (**추측**: 대부분 맞을 것). (12-06) CC가 번호를 지우던 문제는 고쳤어요 (3-b). 번호를 안 넘기는 다른 CC는 같은 순간의 맞힘 번호를 써요.
- (12-06 새) **스위치를 판 중간에 바꾸면 어긋나요.** 방의 스위치는 판이 열릴 때 한 번 맞춰요. 호스트가 판 중에 에디터 메뉴로 스위치를 바꾸면 손님과 달라져요. 시험 중에는 판 중에 메뉴를 만지지 마세요.
- (12-06 새) 방의 스위치를 따르면 `-funTest off`로 켠 손님도 "켬" 판에서는 `[PRLOG]` 줄을 써요. 빠른 대전(무작위 방)도 방을 만든 사람의 스위치를 따라요.
- (12-06 새) `-noTease`로 끄더라도 출발 막대 5초, 결승 배너 6초는 스위치를 따라 남아요 (모든 PC가 같아야 해서요).
- (12-06 새) 행차 되감기: 공중의 몸은 빼지만, 이미 넘어져(Ragdoll) 얕은 구덩이 위 바닥을 느끼는 몸은 들어갈 수 있어요 (**추측**: 드묾).
- (12-06 새) `JumpCut`을 끄면 걸음+점프가 약 4.2 m까지 가요. 비교용 손잡이로만 남겼어요.
- `lost`의 "풀림" 선은 제가 정한 거예요. 멈추는 방해만 셈하고 어지럼·지침·미끌은 안 세요. 방해가 늦게 걸리는 스킬은 0초로 닫힐 수 있어요 (**추측**).
- `rank=`의 뜻이 줄마다 달라요: `hit`에서는 두 팀 전체 순위, 다른 줄(`Where`)에서는 팀 안 순위예요. 요약 도구는 `hit`의 것만 써요.
- fall의 원인을 `cause=`가 아니라 `src=`에 넣었어요 (요청과 다름, 3-b).
- ~~도감의 룩 오르기 ×1은 모든 모드의 도감에 보여요.~~ (12-06 고침) 막대는 origin 그대로이고, "폰 러쉬" 칸에 한 줄만 더해요. 그 줄의 모양은 아직 아무도 안 봤어요.
- ~~180 회색 석상 끄기는 각 PC의 스위치를 봐요.~~ (12-06 고침) 판 동안은 모든 PC가 방의 스위치를 따라서 같아요. 손잡이 `-qr.wallwalk=off`처럼 부품 손잡이를 PC마다 다르게 주면 여전히 모양이 달라질 수 있어요.
- `PawnRushFunHud.Warned`(각 PC의 자기 화살표)는 안 이었어요. 호스트 기록은 `incoming`이 모두를 대신 써요.
- 영어·중국어·러시아어 번역은 사람이 본 적 없어요.
- 바탕 origin/main은 이 PC의 `ddd4af96`이에요 (fetch 안 함). 그 뒤에 main이 바뀌었으면 다시 합쳐야 해요.
- ~~`NetworkHudView.CodexClimb`~~ (12-06) 이 고리는 없앴어요 (`NetworkHudView.Tabs.cs`는 origin 그대로).
- 아직 브랜치 `JY-pawnrush-fun-test`가 없고, 아무것도 커밋하지 않았어요.
