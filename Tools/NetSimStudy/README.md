# 경기 지연 모의기 (R1198)

경기 중에 누른 것이 내 화면에 보이기까지 몇 ms 걸리는지, 그림이 몇 번 멈추는지를 재는 도구다. 게임의 `Core` 규칙(`PlaybackDelay` · `SkillLag` · `SendSchedule` · `SnapshotRate` · `LineTrial` · `HostElection` 등)을 **고치지 않고 그대로** 컴파일해 부르고, 두 PC 사이의 회선과 프레임 시간만 흉내 낸다. Unity도 Steam도 켜지 않는다. 결과의 뜻과 쓰인 자리는 [해외 지연 연구](../../Docs/Network/GLOBAL_LATENCY_STUDY.md) 5.3 ~ 5.6.

**실제 Steam 결과가 아니다.** 물리는 돌지 않고, 회선의 등급은 연구에서 정한 어림값이다.

## 돌리는 법

```powershell
powershell -ExecutionPolicy Bypass -File Tools/NetSimStudy/Run-NetSim.ps1 -List Tools/NetSimStudy/runs/check.txt -Seeds 12
```

```powershell
powershell -ExecutionPolicy Bypass -File Tools/NetSimStudy/Run-NetSim.ps1 -List Tools/NetSimStudy/runs/stages.txt
```

| 목록 | 무엇 | 걸린 시간(12-28) |
|---|---|---|
| `runs/check.txt` | 모의기가 연구 때 그대로인지. 한 PC 기록(반응 18 · 보임 63 · 재생 지연 39 ms)을 비슷한 조건으로 다시 낸다. 나와야 할 값이 파일 머리에 있다. **코드를 고치면 이것부터** | 4초 |
| `runs/stages.txt` | 짧게 이어 그리기 0 ~ 3단계. 왕복 150, 폰 러쉬 5 대 5와 소드 파이트 4 대 4, 10분 판 16개씩 | 14초 |

결과는 `Temp/NetSimStudy/out/<목록>.csv`에 참가자마다 한 줄씩 남고, 화면에는 판을 표본 하나로 본 평균과 95 % 구간이 찍힌다. 이름을 `묶음/이름`으로 적으면 맨 끝 칸이 같은 묶음 첫 줄과의 차이다(같은 시드끼리 뺀 값).

게임의 클래스와 여기 사본이 같은 답을 내는지:

```powershell
& "C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data/NetCoreRuntime/dotnet.exe" Temp/NetSimStudy/game/NetSim.dll check
```

`largest difference 0.000000 ms`가 나와야 한다.

## 고치기 전과 뒤를 견줄 때

1. 고치기 전에 `stages.txt`를 돌려 CSV를 따로 둔다.
2. 실제로 게임에 넣을 클래스를 `Tried.cs`의 `Make`에 이름 하나로 붙이고(`buffer=<이름>`), 그 이름으로 줄을 더한다. 여기 있는 `guarded` · `steps`는 **연구용 모양**이라 게임에 그대로 옮기지 않는다(규칙은 연구 문서 8.2).
3. 같은 시드로 다시 돌려 맨 끝 칸을 본다. 멈칫과 순간이동이 늘지 않았는지도 함께 본다.
4. `buffer=`를 안 적은 줄(지금 방식)은 게임의 `PlaybackDelay`를 그대로 부르므로, 게임 코드를 고쳤으면 이 줄의 값도 바뀐다.

## 한 줄의 모양

`name=<이름> 키=값 키=값 ...` — 모든 키는 `Match.cs`의 `Cfg.Parse`에 있다. 자주 쓰는 것:

| 키 | 뜻 |
|---|---|
| `link=rush` · `sword` · `lab` | 폰 러쉬 · 소드 파이트 · 시험 장면의 보내기 차례 |
| `people=10` | 방장을 포함한 사람 수 |
| `rtt=150` | 방장과 참가자 사이의 순수 왕복(ms). 쉼표로 적으면 참가자마다 다르게 |
| `hostLine=g2 lines=g1,g2,g3` | 방장과 참가자의 회선 등급. `lines.txt`의 이름(g1 광 유선 ~ g5 아주 나쁨) |
| `rate=30` · `60` | 전송률을 붙박기. 안 적으면 게임의 규칙대로 |
| `hostFps` `fps` `frameJit` `frameTail` `frameTailMs` | PC의 프레임과 흩어짐, 긴 프레임의 비율과 길이 |
| `upKb=600` | 방장의 업로드(KB/s). 안 적으면 넉넉함 |
| `seconds=600 warm=20` | 판 길이와 재지 않는 앞부분(초) |
| `buffer` `reach` `floorK` `midK` | 시험해 보는 재생 방식(`Tried.cs`) |

## 파일

`Line.cs` 회선 · `Match.cs` 경기 한 판 · `Tried.cs` 시험해 본 재생 방식 · `Elect.cs` 방장 고르기 · `Program.cs` 실행과 CSV.

**방장 고르기(`Elect.cs`)는 자료가 없어 연구의 값을 다시 낼 수 없다.** 코드는 돌아가지만 넣을 자료 넷은 연구를 한 PC의 임시 폴더와 함께 지워졌다. 다시 쓰려면 자료부터 모아야 한다(출처는 연구 문서 5.1 · 부록 B).

| 파일 | 한 줄 |
|---|---|
| `cities.txt` | 도시 지역 나라 유선비율 |
| `pairs.txt` | 도시 도시 중계왕복 데이터센터왕복(ms) |
| `up.txt` | 나라 업로드 분위수 여덟(1 · 2.5 · 5 · 10 · 25 · 50 · 75 · 90 %, Mbps), 이어서 낮게 잡은 값의 여덟 |
| `parties.txt` | 이름 지역:사람 지역:사람 |

연구 문서 7.6의 마지막 숫자(나쁜 판 한국 5.6 → 0.9 %, 유럽 16.5 → 4.1 %)는 이 파일이 아니라 규칙을 더 열어 둔 사본(`ElectH.cs`)이 낸 것이고, 그 사본은 여기 없다.

## 어떻게 되살렸나

처음 모의기는 임시 폴더에만 있다가 2026-12-28에 폴더가 비워지며 사라졌다. 작업 기록에 남은 원본과 고침을 차례대로 다시 적용해 되살렸다. 연구 때 적어 둔 출력과 `stages.txt`의 차이 값(폰 러쉬 −42.4 · −58.7, 소드 파이트 −19.0 · −35.1 ms)이 같고, 연구 문서 5.5의 값과도 오차 안에서 같다.
