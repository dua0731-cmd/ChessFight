# 플레이 로그 공유 — 시험 빌드끼리 플레이 로그를 Steam으로 모으기 (R1013, 2026-12-05)

사용자 요청(12-05): "12월 7일에 빌드 테스트를 해 봐야하는데 빌드 빌드 파일에 다른 사람 플레이 로그도 다 볼 수 있는 장치 심어 줄 수 있어?"

**상태:** 코드 · Core 시험 · 런타임 어셈블리 컴파일까지. Unity · Steam에서 돌려 본 사람은 없다 — 확인 항목은 [VALIDATION R1013](VALIDATION.md). **12-07 빌드 테스트에 쓰려면 이 코드로 새 빌드를 뽑아 시험하는 모두가 그 빌드로 해야 한다**(옛 빌드는 보내지도 받지도 않는다).

## 1. 왜

- 지금까지는 시험이 끝나면 각자 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\ChessFighter\Player.log`를 게임을 다시 켜기 전에 찾아 카카오톡으로 보냈다([FOUR_PLAYER_TEST](FOUR_PLAYER_TEST.md) prep-4 · after-1). 12-01에는 세 명 중 두 PC의 로그만 왔고 폰 러쉬 구간 CSV는 하나도 못 받았다([빌드 시험 12-01 §11](BUILD_TEST_2026-12-01.md)).
- 이제 한 PC(보통 사용자 PC)가 "받기"를 켜 두면, 같은 파티 · 경기 방 · 연습장에 함께 있게 된 시험 빌드들이 자기 로그를 그 PC로 저절로 보낸다.

## 2. 쓰는 법 (12-07 빌드 테스트)

### 받는 사람(수집 PC) — 한 명이면 된다

1. 설정 창 → **게임플레이** 탭 → 맨 끝 **플레이 로그** 쪽(시험 빌드에만 있다).
2. **다른 플레이어 로그 받기**를 켠다. 설정에 저장되므로 다음 실행에도 켜져 있다(설정 id `cflogs`). 켠 PC마다 같은 로그를 따로 받으니(12-09엔 다섯이 켜 같은 파일이 다섯 번 갔다) **한두 명만** 켠다 — 설정의 설명 글에도 있다(R1054).
3. 시험하는 사람들과 같은 **파티**, 같은 **경기 방**(매칭 · 방 생성, 대기실 포함) 또는 같은 **연습장**에 있으면 저절로 받는다. 파티를 맺어 두면 경기 · 연습장이 달라도 받는다.
4. 같은 쪽의 **받은 로그**: 이번 실행에서 로그를 보낸 플레이어 수와 받은 양("3명 · 12.4 MB").
5. **받은 로그 폴더 → 열기**: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\ChessFighter\PlayLogs\`가 열린다. 플레이어마다 폴더가 있고, 수집 PC 자기 로그도 자기 이름 폴더에 복사된다(5초마다).
6. 수집 PC의 Player.log에도 남는다: `[ChessFight] 플레이 로그: <이름> (<Steam ID>)의 <파일> 받기 · 크기 … · 이미 받은 양 …`(그 실행에서 파일마다 한 번).

### 보내는 사람(시험하는 모두) — 할 일 없음

- 시험 빌드(지금은 모든 빌드, §6)는 Steam에 붙으면 같은 방의 수집 PC에게 자기 로그를 보낸다.
- 가는지 보려면 같은 쪽 맨 위 **내 로그를 받는 사람**: "승규 · 보내는 중 · 1.2 MB" / "승규 · 모두 보냄 · 4.8 MB" / "받는 사람 없음". Player.log에는 `[ChessFight] 플레이 로그: <이름> (<ID>)에게 보내기 시작 · 파일 n개`와 `… 보내기 멈춤 · … · 이번 실행에서 보낸 양 …`.
- 끝나고 게임을 바로 꺼도 된다. 다 못 간 것은 **다음에 켜서 수집 PC와 같은 파티 · 방 · 연습장에 들어가면** 이어서 간다(지난 실행 로그 = Player-prev.log — R1054부터 **같은 빌드**일 때만 간다). 단 그 사이에 게임을 두 번 켜면 그 앞 실행의 로그는 Unity가 덮어쓴다(Unity는 Player.log와 Player-prev.log 둘만 남긴다).
- 보내는 것은 이 PC의 플레이 로그뿐이다: 이번 실행 Player.log · 지난 실행 Player-prev.log(같은 빌드일 때만, R1054) · 최근 3일의 폰 러쉬 구간 CSV.

### 시험 전에

- 모두 **같은 새 빌드**(R1013 이후)로 한다.
- 시험하는 사람들에게 미리 알린다: "이 빌드는 플레이 로그(Steam 이름 · Steam ID · PC 사양이 들어 있음)를 '다른 플레이어 로그 받기'를 켠 사람에게 보낸다."
- 수집 PC는 시험 내내 켜 두고, 처음에 모두와 파티를 맺거나 같은 경기 · 연습장에 들어간다.

## 3. 받는 파일과 이름

폴더: `PlayLogs\<Steam 이름> (<Steam ID 17자리>)\`. 이름이 바뀌어도 Steam ID로 같은 폴더를 다시 찾는다. 이름 속 Windows가 못 쓰는 글자(`\ / : * ? " < > |`)는 `_`로, 32자까지.

| 파일 | 무엇 |
|---|---|
| `<세션>_Player.log` | 한 실행의 Player.log. `<세션>` = 그 실행이 시작한 시각 + 16진 네 자리(`20261207-213015-ab12`), 로그 앞쪽의 `[ChessFight] 플레이 로그 세션 20261207-213015-ab12 · <버전> · <빌드>` 줄과 같다(<빌드>는 R1054부터 — Unity `Application.buildGUID`, 없으면 프로토콜 끝 'v84'. <버전> `Application.version`은 모든 빌드가 0.1.0이라 빌드를 못 가린다). 실행 중의 Player.log와 다음 실행 때의 Player-prev.log가 같은 이름이라 **한 파일로 이어진다**. |
| `prev-<시각>_Player.log` | R1013 전 빌드가 남긴 Player-prev.log(세션 줄이 없음) — 마지막으로 쓴 시각으로 이름. |
| `pr_<세션>_<경기 키>_host\|pc.jsonl.gz` | R1116 폰 러쉬 움직임 기록(`PawnRushPlayRecord`, 보내는 PC의 `LocalLow\…\ChessFighter\PlayRecords\`), 경기 끝에 압축된 것만, 3일 안의 것. [PLAY_RECORDS](PLAY_RECORDS.md) |
| `sf_<세션>_<경기 키>_host\|pc.jsonl.gz` | R1125 소드 파이트 움직임 기록(`SwordFightPlayRecord`, 같은 `PlayRecords\` 폴더), 경기 끝에 압축된 것만, 3일 안의 것. [PLAY_RECORDS §7](PLAY_RECORDS.md) |
| `sections_<날짜_시각>.csv` | 폰 러쉬 구간 기록(`SectionPlaytest`, 보내는 PC의 `LocalLow\…\ChessFighter\PawnRush\`), 마지막으로 쓴 지 3일 안의 것. |

원본 로그는 **저장소에 올리지 않는다**(Steam ID · 닉네임). 정리한 결과만 빌드 시험 문서로 남긴다(예: [빌드 시험 12-01](BUILD_TEST_2026-12-01.md)).

## 4. 짜임 — 어떻게 가나

- **누가 누구에게:** 받기를 켠 PC는 자기가 든 Steam 방(파티 · 경기 방 · 연습장 방)마다 방 멤버 데이터 **`cflog` = `1`**을 올린다(끄면 빈 값, [SESSION 멤버 데이터 표](SESSION.md)). 시험 빌드는 2초마다 자기 방들의 멤버를 보고, `cflog` = `1`인 사람(수집 PC)마다 보내기를 시작한다. 그 사람이 방들에서 사라지면 멈춘다.
- **통로:** `SteamNetworkingMessages` **채널 37**(31 이동 · 32 랩 · 33 옛 소드 파이트 · 34 폰 러쉬 · 35 경기 랩 · 36 연습장 · 40 음성), 신뢰 전송 `SteamSend.Reliable`(끊긴 세션은 다음 전송이 다시 엶, [DECISIONS K21](../Project/DECISIONS.md)). 수집 PC는 같은 방에 있는(또는 60초 안에 있었던) 사람의 세션 요청만 받고, 보내는 PC는 자기 수집 PC의 세션 요청을 받는다(경기가 끝나면 게임이 세션을 닫으므로).
- **통신문**(Core `PlayLogWire`, 머리 `0xCF` · 판 1 · 종류 · 파일 이름, 작은 끝 순서):
  - **Offer**(파일 크기 · 보내는 사람 이름) → 수집 PC가 **Want**(가진 길이) → **Data**(어디서부터 · 조각) → Want(새로 가진 길이) → … 한 파일에 조각은 한 번에 하나만 날아간다.
  - **수집 PC의 파일이 기준**이다. 끊기거나, 어느 쪽이 게임을 다시 켜거나, 수집 PC가 나갔다 돌아오면 Offer부터 다시 해 가진 데서부터 잇는다. 답이 15초 없으면 다시 묻는다.
  - 조각은 deflate로 줄어들 때만 압축한다(로그 글은 4 ~ 10배 준다). 조각에는 원래 길이와 실린 길이가 함께 있어 잘린 통신문을 거른다.
  - Want `-1` = "그 파일은 그만"(한도, §5).
- **속도**(Core `PlayLogPace`, `NetworkRuntime.UpdatePlayLogs`가 정함):

| 때 | 보내는 법 |
|---|---|
| 로딩 화면(매칭 뒤 로딩 ~ 출발 전) | 아무것도 안 보냄 — 세션을 맺는 때(R683) |
| 경기 방(대기실 · 경기) 또는 연습장에 있을 때 | 4 KB 조각(R1134 — 전에는 16 KB, 초당 60번 보내기와 같은 회선이라 줄임), 앞 조각과 0.25초 넘게 띄우고, 그 사람에게 가는 Steam 대기열이 1 KB 아래일 때만(게임의 이동 · 음성이 먼저). 한 판의 로그는 보통 초당 1 KB도 안 늘어 따라간다. 남은 양이 1 MB 넘는 파일(대개 큰 지난 실행 로그)은 건너뛰고 로비로 미룬다(R1054, `PlayLogPace.WaitsForLobby`) |
| 그 밖(로비, 파티만) | 256 KB 조각, 답이 오는 대로 |

- **보내는 쪽**(Core `PlayLogSender`): 게임이 쓰고 있는 Player.log를 공유 읽기로 열어 조각을 읽는다. 순서는 이번 실행 로그 → 지난 실행 로그 → CSV(오래된 것부터). 경기 중엔 1 MB 넘게 남은 파일을 건너뛰어 그 뒤의 작은 파일이 먼저 간다(R1054).
- **수집 쪽**(Core `PlayLogStore`): 받은 조각은 그 파일 끝(가진 길이)에 맞을 때만 붙인다 — 다른 자리면 가진 길이를 다시 알려 준다. 쓰는 파일은 열어 두고 30초 쓰지 않으면 닫는다. 자기 로그는 5초마다 늘어난 만큼 복사한다('받은 로그' 양에는 안 셈).
- **세션 줄:** 모든 실행이 첫 장면 전(`BeforeSceneLoad`)에 `[ChessFight] 플레이 로그 세션 …` 줄을 쓴다(`SteamPlayLogs.Mark`). 지난 실행 로그는 이 줄을 앞 1 MB에서 찾아 이름을 붙인다. R1054부터 줄 끝에 빌드(`SteamPlayLogs.BuildId`)를 더하고, 지난 실행 로그는 그 빌드가 지금과 같을 때만 보낸다(`PlayLogFiles.SameBuild` — 줄이 없거나 다르면 보내지 않고 Player.log에 '다른 빌드의 것이라 보내지 않음').

## 5. 한도와 안전

- 파일 하나 **256 MB**(12-01 로그는 경고 한 줄 반복으로 263 MB였다 — R983에서 고침), 플레이어 하나 **1 GB**, 파일 **300개**. 넘으면 보내는 쪽에 그만이라고 답한다.
- 파일 이름은 영문 · 숫자 · `_` `.` `-`만(96자까지, `..` 없음) — 받는 PC의 다른 폴더에는 쓸 수 없다. 통신문은 길이 · 머리 · 압축을 모두 검사하고 맞지 않으면 버린다(Core 시험 "R1013 play logs: messages read back, and nothing else does").
- 받기를 끄면 바로 아무것도 받지 않고 멤버 데이터도 지운다.
- 받은 로그는 빌드 폴더가 아니라 `LocalLow` 아래에 쌓인다 — 팀이 빌드 폴더를 압축해 돌리므로 다른 사람의 로그가 섞여 퍼지지 않게.

## 6. 개인 정보 · 출시

- **시험 규칙(`NetworkRuntime.TestRules`)에서만** 돈다 — 설정의 '플레이 로그' 쪽도, 보내기도. 지금은 `TestRulesInEveryBuild = true`라 모든 빌드가 시험 빌드다. **출시 전 `false`로 돌리면 이 장치도 함께 꺼진다**([HANDOFF §2](../../HANDOFF.md)).
- **Steam 심사 빌드에는 이 장치를 넣지 않는다. main 빌드에는 남긴다**(R1135, 12-22, 사용자 "main에는 남기고 스팀 심사 빌드는 넣지 않을 것임"). 아직 구현 전이고, 방법은 [작업 계획 4-3](../Project/WORKPLAN_UI_BOTS_STEAM.md)에 제안했다.
- 로그에는 Steam 이름 · Steam ID · PC 사양(Unity가 적는 GPU · CPU 등)이 들어 있다. 시험하는 사람들에게 미리 알린다(§2).
- 에디터는 보내지 않는다(에디터의 로그는 Editor.log라 게임 로그가 아니다). 받기는 에디터에서도 된다.

## 7. 한계

- 수집 PC와 한 번도 같은 파티 · 경기 방 · 연습장에 있지 않은 사람의 로그는 오지 않는다 — 그럴 땐 예전처럼 손으로.
- 두 실행 전의 로그는 없다(Unity가 Player.log · Player-prev.log 둘만 남김, §2).
- 한 PC에서 게임을 둘 켜면 둘이 같은 Player.log를 써서 섞일 수 있다.
- 받는 빠르기는 Steam 릴레이를 따른다. 경기 중에는 일부러 느리게 보내고 1 MB 넘게 남은 파일은 로비로 미루므로(R1054), 큰 로그는 로비에 돌아온 뒤에 따라잡는다.
- 빌드가 바뀌면 지난 실행 로그는 오지 않는다(R1054) — 다른 빌드의 로그가 필요하면 손으로 받는다.

## 8. 코드 · 시험

| 곳 | 무엇 |
|---|---|
| Core `Assets/Scripts/Core/PlayLogShare.cs` | `PlayLogWire`(통신문) · `PlayLogFiles`(세션 · 빌드(R1054 `FindBuild` · `SameBuild`) · 파일 이름 · 폴더 이름 · 보낼 파일 고르기) · `PlayLogPace`(속도, R1054 `WaitsForLobby`) · `PlayLogLimits` · `PlayLogSender`(보내는 쪽) · `PlayLogStore`(수집 쪽 파일) — Steam · Unity 없음 |
| Network `Assets/Scripts/Network/SteamPlayLogs.cs` | 세션 줄(R1054 빌드 `BuildId` — 지난 로그는 같은 빌드만), 멤버 데이터 `cflog`, 채널 37 받기 · 보내기, 세션 요청, 자기 로그 복사, 설정 쪽 글줄, 폴더 열기 |
| Bootstrap `NetworkRuntime.UpdatePlayLogs` | Steam이 붙으면 만들고, 매 프레임 받기 켬 · 끔과 속도 모드를 넘긴다. 예외가 나면 30초 쉬고 다시 |
| Game `SettingsWindow.PlayLogPage` | `SettingsWindow.PlayLogs` 훅이 있을 때(시험 규칙)만 게임플레이 탭 끝에 붙는 쪽. 0.5초마다 새로 그리는 읽기 전용 `Info` 줄(`.s2-info`, `NetworkHud.uss`) |
| `Assets/Resources/Localization/Strings.txt` | 쪽의 글 18줄(ko · en · zh-Hans · ru) |
| `Tests/Network/NetworkCoreTests.cs` | Core 시험 4개 "R1013 play logs: …" — 통신문 · 세션과 이름 · 조각 전송과 이어 받기(경기 속도 · 잃은 조각 · 새 수집 PC) · 수집 쪽 한도와 경로 · 자기 로그 복사, 그리고 "R1054 play logs: …" 하나 — 같은 빌드의 지난 로그만 · 경기 중 1 MB 넘게 남은 파일은 로비로 |
