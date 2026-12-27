# 봇 측정 도구 (R1156)

방장 PC의 봇 두뇌를 Steam 없이 돌려 보고, 봇 판끼리 같은 조건으로 비교한다. 측정 코드는 봇의 시계나 계수기를 읽지 않고 기물과 판만 보므로, main의 봇이든 작업 브랜치의 봇이든 같은 잣대로 잰다.

| 파일 | 하는 일 |
|---|---|
| `bot_dll.py` | 이미 만든 빌드의 봇 DLL(`ChessFight.BotPlay.dll`)만 Unity의 Roslyn으로 몇 초 만에 다시 만들어, 하드 링크 사본에 바꿔 끼운다. `--source tree`는 작업 트리의 봇, `--source <커밋>`은 그 커밋의 봇에 지금의 측정 파일을 얹은 것 |
| `run_bench.py` | 코스 · 씨앗 · 빌드마다 한 판씩 여러 판을 함께 돌린다. 기본은 화면 없이 게임 시간으로(완주 비교), `--real`은 창을 띄워 실제 시간으로 한 판씩(프레임 비교) |
| `sum_bench.py` | 폴더의 `bench.json`을 표 하나로: 혼자 통과한 봇, 걸린 시간, 떨어짐, 넘어짐, 20초 넘게 막힌 봇, 봇 계산 시간, 막힌 자리 |
| `motion.py` | 봇이 사람처럼 움직이는지: 되돌아서기 · 멈춤 · 서 있기가 1분에 몇 번인지 사람 기록과 같은 자로 잰다(`--people`, 사람 기록은 PC에만 둔다) |
| `route_log.py` | 준비된 길로 가는 봇(R1152)이 어디서 무엇을 잘못했나: 가장 자주 틀어진 조각, 뛰어서 빗나간 거리와 빠르기, 기다린 시간, 길 셈의 도움을 받은 시간. `--extra "-botHostBenchLog"`로 돌린 폴더에만 쓴다 |
| `evolve.py` | 봇의 판단 뒤에 있는 수치(`BotGenes.cs`의 `Gene`)를 판으로 맞춘다. 한 판에서 성격과 실력이 같은 두 봇(W1과 B1, W2와 B2…)이 짝이고, 한쪽은 모든 수치가 조금씩 크고 다른 쪽은 그만큼 작다. 먼저 통과하고 상대를 더 넘어뜨린 쪽이 가진 수치로 조금 옮긴 뒤 다음 세대를 돌린다. `--versus <파일>`은 맞춘 수치의 팀과 쓰인 그대로의 팀을 편을 바꿔 가며 맞붙인다(`--against <파일>`로 상대 팀의 수치도 줄 수 있다) |
| `floors.py` | 시계대로 움직이는 바닥을 봇이 셈한 표(`MovingFloor.cs`: 3-4 가위, 2-6 들보와 살창, 3-6 빛다리, 2-7 풀무 바람 통로 · 관 마디 · 끓는 단지)로 게임 없이 몇천 번 건너 본다. 몇 초 걸리고 몇 %가 무엇 때문에 떨어지는지. 바닥을 새로 넣거나 규칙을 바꾼 뒤 게임보다 먼저 본다(10초, 게임은 5분). 2.5초에 한 번쯤 남에게 밀린다(`--shoves 0`이면 혼자). 게임에서는 열둘이 서로 막아서 여기보다 몇 배 더 떨어지니, 여기서 나아졌다고 게임에서도 나아졌다고 보지 말고 판으로 확인한다. Linux의 mono와 dotnet이 있어야 한다. `python3 Tools/BotBench/floors.py beam` |
| `stones.py` | 깊은 곳 위에서 하나씩 건너뛰는 곳(`Stones.cs`: 3-6 물그릇 · 나팔관 · 향로, 2-8 체와 숫돌 두 줄. 1-1의 기우는 북은 얼마나 기울지를 게임만 알아서 여기 없다)을 게임 없이 한 명씩 몇백 번 건너 본다. 몇 %가 한 번에 건너는지, 떨어진 자리와 그때 하던 일, 달리다 멈춘 횟수. 줄 서기와 부딪힘은 없으니 판으로 다시 확인한다. `--frame .05`는 느린 PC, `--off`는 뛰는 거리가 얼마나 빗나가는지, `--tale`은 한 명이 한 일을 차례로 적는다. 약 1분. `python3 Tools/BotBench/stones.py dishes --bodies 300` |
| `chance.py` | 봇이 던진 다이빙이 맞았는지를 기록에서 모아, 다음 다이빙이 맞을 가능성을 셈하는 작은 식을 배우고 `BotChance.cs`에 적는다(`--write`). 배우지 않은 판으로 맞힌 정도도 보여 준다 |

```
python Tools/BotBench/bot_dll.py --unity "<Unity>/Editor" --player <빌드>/ChessFight.exe --source 4c863f62 --into <사본>
python Tools/BotBench/run_bench.py --player work=<빌드>/ChessFight.exe --player main=<사본>/ChessFight.exe --out <폴더> --seeds 3 --jobs 3
```

게임 쪽 스위치 (`-botMatch pawnrush`와 함께만 듣는다):

| 스위치 | 뜻 |
|---|---|
| `-botHostBench <초>` | 출발 뒤 자리를 방장용 두뇌에 넘기고 그만큼 돌린 다음 `bench.json`을 쓰고 끝낸다. `-botRealtime`이 있으면 실제 초, 없으면 게임 초 |
| `-botPilot <코스>` | 그 코스의 첫 체크포인트에서 시작하고, 모두 지나가면 일찍 끝난다 |
| `-botHostBenchTrace` | 모든 기물의 길을 초당 25번 `trace.bin.gz`에 남긴다 (형식은 `BenchTrace.cs` 머리말) |
| `-botHostBenchNoBrains` | 두뇌 없이 기물만 서 있는 판. 봇이 없을 때의 프레임 |
| `-botHostBenchLog` | 봇의 길 기록(`host_world.jsonl`)도 남긴다. 느려질 수 있으니 비용을 잴 때는 끈다 |
| `-botFilm <폴더>` | 그 판을 사진으로 찍는다(창이 있어야 함, `run_bench.py --film`). `-botFilmFights` 싸우는 봇을 따라감, `-botFilmCams <수>` 여러 봇을 한꺼번에 따로 찍고 나중에 고름, `-botFilmList <파일>` 적어 준 장면만. 사진마다 누구를 왜 찍었는지 `frames.txt`에 남는다 (`BotFilm.cs` 머리말) |
| `-botNoDraw` | 카메라가 아무것도 그리지 않는다. 화면 없이 재는 판에는 `run_bench.py`가 늘 붙인다 |
| `-botPilotFrom <번호>` | `-botPilot` 코스의 그 체크포인트에서 시작한다. 한 구간만 짧게 볼 때(`--seconds 60`과 함께) |
| `-botHostOld` | 길 계산 이전의 봇(수로 정원은 손으로 짠 두뇌, 나머지는 길 선을 따라감) |
| `-botOnlineSize` | 장애물 시계를 Steam 경기 크기로. 온라인에서만 나던 봇의 시각 버그가 이때 나타난다. **대계단(2-1)이 나오는 판에서는 쓰지 않는다:** 판을 지은 뒤에 시계를 바꾸는 스위치라 굴러오는 장애물의 일정 수십억 개가 한꺼번에 만들어져 메모리가 바닥난다(12-25, 14.8 GB). 실제 경기는 시계가 먼저 바뀌고 판을 지어서 그런 일이 없다 |
| `-botGenes <파일>` | 봇마다의 수치를 파일에서 읽는다. 한 줄에 `W1 1.2 .9 …`처럼 이름과 `Gene` 순서의 배수, `*`는 나머지 모두 (`evolve.py`가 쓴다) |
| `-botNoChance` · `-botNoLying` · `-botNoOwn` · `-botNoFloors` · `-botNoHand` · `-botNoOpen` | 다이빙이 맞을 가능성 셈, 누워 있는 동안 다음 길 찾기, 제 시간으로 달리기, 움직이는 바닥의 표, 짧은 되돌아서기 막기, 넓은 바닥의 점프 다이빙을 하나씩 끈다. 그것이 없을 때와 견줄 때 쓴다 |

`stuck`은 자기 최고 기록보다 0.5 m도 더 못 나간 시간이 20초를 넘은 봇의 수다. 미니게임 방과 왕좌 단 위에서 서 있는 시간은 세지 않는다.

## 클라우드에서 (Unity 없는 Linux, 12-24)

Windows 빌드 하나만 있으면 dy PC를 쓰지 않고 Linux에서도 같은 측정이 돈다. 봇은 어셈블리 하나라 코드만 바꿔 끼우면 되고, 나머지(맵, 물리, 규칙)는 그 빌드의 것이다. **맵이나 게임 코드가 바뀐 뒤에는 빌드를 새로 받아야 한다.**

```
apt install wine64 dotnet-sdk-8.0
export WINEPREFIX=<빈 폴더>
python3 Tools/BotBench/bot_dll.py --player <빌드>/ChessFight.exe --into <사본>          (작업 트리의 봇, 10초쯤)
python3 Tools/BotBench/run_bench.py --player work=<사본>/ChessFight.exe --out <폴더> --maps all --seeds 3 --jobs 4 \
        --extra "-botHostBenchLog -botHostBenchTrace -botRoutes Z:<저장소>/Assets/Resources/BotRoutes"
```

- 빌드는 저장소에 없다. dy PC의 빌드 폴더를 400 MB 아래로 나눠 옮겼다(`ChessFight_Data`까지 그대로, `steam_api64.dll`은 빼고). 봇 측정에는 Steam이 필요 없다.
- 길 파일은 빌드 안의 자료라 봇 코드만 바꾸면 전의 것이 남는다. 그래서 `-botRoutes`로 저장소의 폴더를 가리킨다. Wine에서 경로는 `Z:/...`로 쓴다.
- 4코어에서 넷씩 돌리면 5분짜리 판 하나가 5 ~ 9분 걸린다. 통과 수와 걸린 시간(게임 시간)은 PC에서 잰 것과 견줄 수 있지만, **봇 계산 시간(ms)은 느린 CPU를 나눠 쓴 값이라 같은 곳에서 잰 것끼리만** 견준다.
- 기록에 나오는 `unity3d.com` 접속 실패는 게임이 보내려던 통계라 측정과 상관없다.
- 화면이 없으니 `--real`과 `--film`은 안 된다. 눈으로 보는 확인은 PC에서 한다.
- **느린 PC로도 재 본다: `--frame 17`.** 기본은 게임 시간 1초를 60장으로 셈하는 것이라, 한 장마다 정해진 만큼만 일하는 잘못은 보이지 않는다. 12-25에 dy PC가 초당 17장일 때 봇이 출발선에 6 ~ 8초 서 있던 것이 그랬다([BOTS §9-9](../../Docs/Network/BOTS.md)). 생각하는 양이나 때를 건드렸으면 60과 17을 둘 다 돌린다.

## 빌드 없이 Unity에서 한 판 (R1178)

빌드가 없는 PC에서는 에디터의 배치 모드로 같은 스위치를 쓴다. 판이 끝나면 `bench.json`을 쓰고 에디터가 스스로 닫힌다(`-quit`은 넣지 않는다). 열려 있는 에디터와 겹치지 않게 프로젝트 사본에서 돌린다.

```
Unity -batchmode -projectPath <사본> -executeMethod ChessFight.PawnRush.Editor.BotMatchRun.RunBatch -logFile <기록>
      -botMatch pawnrush -botSeed 5012 -botTeamSize 6 -botBrain route -botHostBench 600 -botMaxMatchSeconds 1200
      -botWayPartial -botRecord 0 -botFrame 60 -botHostBenchLog -botOut <폴더>
```

## 영상으로 찍기 (R1152)

`python run_bench.py --player work=...ChessFight.exe --out D:/bench/film --maps early_1-1 --seed 5001 --film`은 창을 띄우고 같은 시험을 게임 시간으로 돌리면서, 봇을 하나씩 뒤따라가는 카메라로 `<판 폴더>/film/f_00001.jpg`부터 1초에 30장씩 남긴다(선두, 가운데, 꼴찌를 11초씩 돌아가며. 누구를 언제 비췄는지는 `shots.txt`). 화면이 있는 PC가 필요하고, 느린 PC에서도 영상은 제 속도로 나온다. 소리는 나지 않는다.

영상 파일로 묶기: `Unity -batchmode -projectPath <프로젝트> -executeMethod ChessFight.PawnRush.Editor.FilmFromPictures.RunBatch -filmFolder <판 폴더>/film -filmOut <파일.mp4> -logFile <기록>`(ffmpeg이 있으면 `ffmpeg -framerate 30 -i f_%05d.jpg ...`도 된다).
