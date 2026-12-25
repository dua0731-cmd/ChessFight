# 봇 측정 도구 (R1156)

방장 PC의 봇 두뇌를 Steam 없이 돌려 보고, 봇 판끼리 같은 조건으로 비교한다. 측정 코드는 봇의 시계나 계수기를 읽지 않고 기물과 판만 보므로, main의 봇이든 작업 브랜치의 봇이든 같은 잣대로 잰다.

| 파일 | 하는 일 |
|---|---|
| `bot_dll.py` | 이미 만든 빌드의 봇 DLL(`ChessFight.BotPlay.dll`)만 Unity의 Roslyn으로 몇 초 만에 다시 만들어, 하드 링크 사본에 바꿔 끼운다. `--source tree`는 작업 트리의 봇, `--source <커밋>`은 그 커밋의 봇에 지금의 측정 파일을 얹은 것 |
| `run_bench.py` | 코스 · 씨앗 · 빌드마다 한 판씩 여러 판을 함께 돌린다. 기본은 화면 없이 게임 시간으로(완주 비교), `--real`은 창을 띄워 실제 시간으로 한 판씩(프레임 비교) |
| `sum_bench.py` | 폴더의 `bench.json`을 표 하나로: 혼자 통과한 봇, 걸린 시간, 떨어짐, 넘어짐, 20초 넘게 막힌 봇, 봇 계산 시간, 막힌 자리 |
| `route_log.py` | 준비된 길로 가는 봇(R1152)이 어디서 무엇을 잘못했나: 가장 자주 틀어진 조각, 뛰어서 빗나간 거리와 빠르기, 기다린 시간, 길 셈의 도움을 받은 시간. `--extra "-botHostBenchLog"`로 돌린 폴더에만 쓴다 |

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
| `-botHostOld` | 길 계산 이전의 봇(수로 정원은 손으로 짠 두뇌, 나머지는 길 선을 따라감) |
| `-botOnlineSize` | 장애물 시계를 Steam 경기 크기로. 온라인에서만 나던 봇의 시각 버그가 이때 나타난다. **대계단(2-1)이 나오는 판에서는 쓰지 않는다:** 판을 지은 뒤에 시계를 바꾸는 스위치라 굴러오는 장애물의 일정 수십억 개가 한꺼번에 만들어져 메모리가 바닥난다(12-25, 14.8 GB). 실제 경기는 시계가 먼저 바뀌고 판을 지어서 그런 일이 없다 |

`stuck`은 자기 최고 기록보다 0.5 m도 더 못 나간 시간이 20초를 넘은 봇의 수다. 미니게임 방과 왕좌 단 위에서 서 있는 시간은 세지 않는다.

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
