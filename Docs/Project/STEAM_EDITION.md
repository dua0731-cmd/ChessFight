# Steam 제출판과 main의 차이 (R1226)

main은 팀 시험용이고, 제출판은 Steam에 낼 판이다. **차이는 모두 main의 코드에 만들어 두고 값 하나로 켠다.** 따로 브랜치는 만들지 않는다(사용자 12-28 "굳이 steam 블랜치 만들 필요 없지?"). 전에 `steam-start1`이라고 부르던 것이 이 제출판이다.

| 값 | main에 커밋해 두는 값 | 제출 빌드를 만들 때 | 자리 |
|---|---|---|---|
| `SteamEdition.ThisBranch` | false | **true** | `Assets/Scripts/Core/SteamEdition.cs` |
| `SteamEdition.AppId` | 0 → **진짜 앱 번호**(나오면) | 같음 | 같은 파일. main에 넣어도 팀 빌드는 읽지 않는다 |
| 회사 이름 | DefaultCompany → 정한 이름 | 같음 | Player Settings. 바꾸면 팀 PC의 저장 자리도 새로 시작된다 |

**제출 빌드를 만드는 순서**
1. main을 받고, `SteamEdition.ThisBranch`를 true로 바꾼다.
2. 메뉴 `Check Steam submission`으로 모자란 것을 보고, `Build Steam submission`으로 만든다(§2).
3. **`ThisBranch`를 false로 되돌린다. true는 커밋하지 않는다.** true로 올라가면 팀 빌드가 모두 제출판이 된다.
4. 어느 커밋으로 만들었는지 적어 둔다(git 태그를 권함). 낸 판을 나중에 다시 만들 때 필요하다.

- `TestSwitch.InEveryBuild`와 `Logs`는 `ThisBranch`를 따라 저절로 꺼진다. 따로 고치지 않는다.
- 두 판은 버전 꼬리표가 달라 Steam에서 서로 만나지 않는다: main 빌드 `-test`, 제출판 빌드 없음, main 에디터와 개발 빌드 `-dev`, 제출판 에디터와 개발 빌드 `-steamdev`.

## 1. 갈라지는 항목

번호는 사용자와 정한 "갈라짐 목록"의 번호다. **코드로만 확인했고 Unity와 Steam에서 본 사람은 아직 없다.**

| # | 항목 | main | 제출판 | 어떻게 |
|---|---|---|---|---|
| 1 | 탈주 벌칙 | 없음 | 있음 | `NetworkRuntime` `LeavePenaltyOn` (R1224) |
| 2 · 6 | F9 탈주 지우기, F4 자유 카메라 | 있음 | 없음 | `TestSwitch` |
| 3 | 폰 러쉬 개선판 | 고를 수 있음 | 기본판만 | `TestSwitch.TeamBuild` (R1197) |
| 4 | 방 생성 봇 | 움직임 | 움직임 | R1201 |
| 5 | F2 스킬 창 | 방 생성 방의 방장 | 없음, 방은 게임 기본 스킬로 함. 팀 빌드에서 저장된 구성도 읽지 않고, 다른 PC의 변경 요청도 받지 않음(R1232, 12-30) | `PawnRushCourseSkills.LoadoutEdits` |
| 7 · 8 · 9 | 플레이 로그, 움직임 기록, 구간 기록 파일 | 있음 | 없음. 익명 키의 비밀 값도 빌드에서 빠짐 | `TestSwitch.Logs`, `PawnRushPlayRecord.Secret` |
| 10 | 전적, 왕관과 산 물건, 탈주 기록, 돌아갈 경기 | 그대로 | 새로 시작 | `SteamEdition.SavedKey` |
| 11 · 31 | Steam 순위 | 있음 | 없음: 단추와 표시, 안내 글, 순위 판 세기, 순위표에 올리기 | `SteamEdition.Leaderboards` |
| 12 | exe로 바로 켜기 | 됨 | 앱 번호가 생기면 Steam을 거쳐 다시 켜짐, `steam_appid.txt`를 넣지 않음 | `SteamRelaunch`, `SteamSession.EnsureAppId`, `SteamAppIdBuildStep` |
| 13 | 제출용 빌드 메뉴 | 막힘 | 됨(§2) | `SteamSubmissionBuild` |
| 14 · 34 | 시험용 실행 옵션 | 됨 | 안 됨 (`-labLoopback`, `-labCleanView`, `-noTease`, `-ksNoLod`, `-ksZFix`까지) | `TestSwitch.Allowed` |
| 16 | Unity 연결용 개발 도구 | 빌드에 들어감 | 빌드에서 빠짐(패키지는 에디터에 남음) | `SteamEditionAssemblies` |
| 26 ~ 28 | 코스 맵 | 후반 다섯 곳 | 정원 · 마차뜰 / 대계단 · 대연회장 / 천문대 · 옷방 | `SteamEdition.Maps` |
| 29 | 방 생성의 맵 고르기 | 모든 맵과 초안 | 화면은 그대로, 위의 여섯 곳과 무작위 | 같은 목록 |
| 30 · 44 | 물리 담당 표시와 안내 | "방장, 물리 담당", 바뀔 때마다 안내 줄 | "방장"만. 방에서도 경기 중에도 물리 담당을 말하지 않음. 연결이 나쁘거나 끊긴 것은 "연결이 불안정합니다..."처럼 그것만 알림 | `SteamEdition.TellsHost` |
| 33 | 파티 창의 AI 봇 줄 | 있음 | 없음, 로비 안내 글에서도 뺌 | `SteamEdition.PartyBots` |
| 37 | 기록 파일(Player.log)의 다른 사람 | 이름과 Steam 번호 | "플레이어 1"처럼 순서 번호. 같은 사람은 게임을 끌 때까지 같은 번호 | `PlayerLog` (`SteamEdition.cs`) |
| 38 | Unity로 보내는 통계 설정 둘 | 켜짐(그대로) | 빌드하는 동안 끄고 뒤에 되돌림 | `QuietForUnity` (`SteamSubmissionBuild.cs`) |
| 42 | 왕의 서재의 F2 카메라 | 있음 | 없음 | `TestSwitch.Allowed` |
| 43 | Steam에 연결하지 못했을 때의 글 | 앱 번호가 붙음 | 번호 없음 | `SteamSession.InitFailure` |
| 44 | 기록 파일(Player.log)의 함수 이름 | 그대로 | 일반 로그와 경고에는 없음, 오류와 예외에는 남음(R1232, 12-30) | `SubmissionLog` (`SteamRelaunch.cs`) |

미니게임 열 곳과 엔딩은 두 판이 같다.

**알아 둘 것**
- 앱 번호가 나오기 전의 제출판은 시험용 480으로 켜지고, 480의 판수 보관표를 읽지도 쓰지도 않는다(읽으면 시험 전적이 되살아난다). 진짜 번호가 들어가면 전적 보관이 저절로 켜진다.
- 매칭 모의 시험은 제출판 상태에서 걸음마다 안내 글을 보고, "물리"가 한 번이라도 나오면 실패한다.
- 38번은 설정을 끄는 것까지다. 그 뒤에 Unity로 나가는 것이 정말 없는지는 빌드로 재지 않았다. 끄지 못하면 빌드할 때 경고가 나온다.
- 움직임 기록의 코드 자체는 빌드에 남아 있고 켜지지 않는다.
- 맵 이름이나 후반 맵이 바뀌면 `SteamEdition.Maps`를 고친다. 이름이 어긋나면 Core 시험 "R1226 the Steam submission"이 실패한다.

## 2. 제출용 빌드

메뉴 `ChessFight > Development > Network`:

| 메뉴 | 하는 일 |
|---|---|
| Check Steam submission | 모자란 것(✕)과 알아 둘 것(·)을 보여 준다. 아무것도 만들지 않는다 |
| Build Steam submission | ✕가 하나라도 있으면 만들지 않는다. 다 되면 `Builds/SteamSubmission/<버전>_<날짜>`에 만들고, 들어가면 안 되는 파일이 있는지 다시 본다 |
| Build Windows IL2CPP test | IL2CPP로 시험 빌드를 만든다(값과 상관없이). Unity Hub의 Windows Build Support (IL2CPP)가 있어야 한다 |

- 제출판을 팀에서 시험할 때는 `ThisBranch`를 true로 바꾸고 전과 같은 `Build Windows release test`로 뽑은 뒤 되돌린다. 앱 번호가 없어도 된다.
- IL2CPP(17번)는 시험 빌드를 끝까지 해 본 뒤 `SteamSubmissionBuild.WithIl2Cpp`를 켠다. 그 전의 제출 빌드는 Mono다. **사용자가 정한 것(12-28 "오케이 이걸로 하자"):** 개발과 팀 시험, 심사 제출은 Mono, 사람들이 처음 받는 버전(얼리 액세스)부터 IL2CPP. 시험 빌드는 심사를 기다리는 동안 뽑아 본다. Player Settings에서 직접 바꿔 커밋하지 않고 메뉴로만 뽑는다(모듈이 없는 팀원은 빌드를 못 뽑게 된다).

## 3. 아직 남은 것

- 앱 번호와 회사 이름, 버전 번호: 정해지면 넣는다.
- 25번 `MatchFixes.Shipped`: 사람들이 **처음 받는 버전**에서 켠다. 심사 빌드에서는 켜지 않는다.
- 35번 내지 않는 맵의 그림과 소리 파일(약 1.3 GB): 처음 받는 버전 전에 뺀다. 지금은 빌드에 들어 있고 게임에는 나오지 않는다.
- 폰 러쉬 인원(5 대 5 · 6 대 6)은 회의에서, 상점을 넣을지는 사용자가 정한다.

## 4. 공식 빌드에서 더 뺄 것 (12-28 게임 전체를 다시 훑음, 코드와 설정만 읽음)

사용자 12-28: "스팀 공식 빌드에 안들어가야 하는 목록 있으면 추가로 있을 거 있으면 찾아줘". 번호는 갈라짐 목록에 이어 붙였다. **37 · 38 · 42 · 43 · 44번은 같은 날 고쳤다**(사용자 "물리 담당은 UI는 제거 해서 해줘", §1의 표). 남은 것:

| # | 찾은 것 | 지금 | 의견 |
|---|---|---|---|
| 39 | 안 쓰는 엔딩 | 엔딩은 왕좌 계단 하나인데(`PawnRushRules.MapLast` 0) 대성당, 원형 돔, 거인의 왕좌, 작전실도 `PawnRushSections.asset`이 붙들어 빌드에 들어간다 | 35번과 함께 빼기 |
| 40 | 아직 공개하지 않은 맵의 이름 | 번역표, `Loading/PawnRushCourse.txt`, `BotRoutes`, `WayDecals`에 남아 파일을 뜯으면 보인다 | 35번과 함께 빼기 |
| 41 | 시험 도구의 코드와 자료 | 자동 시험, 물리 튜닝 창, 거대 체스 기보(`GiantChessGames.json`)가 들어 있으나 여는 장면이 빌드에 없다 | 급하지 않음 |

**35번을 할 때:** 폴더만 지우면 안 된다. `PawnRushSections.asset`이 내지 않는 맵의 프리팹을 모두 붙들고 있어 목록도 함께 줄여야 한다. 맵끼리 나눠 쓰는 것도 있다: 옷방이 시계탑의 소리를, 연습장이 서재의 모델을, `WorldText`가 깃발 연무뜰의 셰이더를 쓴다. 12-28에 잰 내지 않는 맵의 원본은 약 1.4 GB다(얼음 연못과 동물원의 소리가 늘었다).

**봤는데 괜찮은 것:** 방의 "성능" 점수, F3 측정 상자, F1 · F6 · F8 개발 키, "개발자 체험" 단추는 개발 빌드에서만 나온다. 소드 파이트 방의 "더미", "테스트 시작" 글은 새 방 화면에 가려 나오지 않는다. 폰 러쉬 카드의 영상에는 내는 맵 넷만 나온다. 도전과제 넷은 모두 제출판에서 이룰 수 있다. 시험 장면은 빌드 목록에서 꺼져 있다.

**거꾸로 들어가야 하는 것:** 글꼴과 Steamworks.NET, 기물 목소리의 라이선스 글. 지금 `SpeechLicenses.txt`에는 음성 인식 것만 있다(갈라짐 목록 20번의 만든 사람 화면과 함께).
