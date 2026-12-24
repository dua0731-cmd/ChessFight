# 봇의 준비된 길 (R1152)

코스는 모두 정해진 프리셋이고 같은 방식으로 이어 붙으므로(회전 없음, 폭 12 m 입구와 출구, 10 m 복도) 길을 코스마다 하나의 좌표로 준비한다. 봇이 이 파일로 무엇을 하는지, 어느 코스가 쓰는지는 [BOTS §9](../../Docs/Network/BOTS.md)에 있다.

| 파일 | 하는 일 |
|---|---|
| `sections.json` | 코스 프리팹의 이름과 입구, 출구 |
| `people_runs.py` | 플레이 기록(`pr_*_host.jsonl.gz`)에서 사람이 코스 하나를 지나간 길과 입력을 코스 좌표로 뽑는다. 이름, 익명 키, 자리는 쓰지 않는다. 장애물의 위치가 시계의 함수라서 `start_clock`은 남긴다. 온라인 판에서는 Steam 서버 시각이라 언제 한 판인지 알 수 있다 |
| `build_routes.py` | `prep` 게임이 읽을 자료 만들기 · `check` 게임이 적어 준 표시가 맞는지 보기 · `make` 조각으로 잘라 `<코스 키>.bytes`(형식 `CFR2`)로 쓰기 |
| `twin_routes.py` | 똑같이 생긴 장치 여럿(대연회장 웨이터 넷) 가운데 하나에서 간 조각을 나머지에도 넣기 |
| `mirror_routes.py` | 대계단 유리 징검다리: 좌우와 줄마다 같은 뛰기를 채워 어떤 무늬에도 길이 있게 하기 |
| `detour_routes.py` | 대계단 중앙 층계참의 왼쪽 우회로(R1177): 새 벽을 지나는 조각을 빼고 왼쪽을 도는 조각을 계산으로 넣기. 대계단 길을 새로 만들면 `mirror_routes.py` 다음에 돌린다 |
| `check_book.py` | 올리기 전에 길 파일을 마지막 바이트까지 읽어, 장치의 경로와 종류 말고 다른 글자나 남는 자료가 없는지 확인하기 |
| `cut_routes.py` | 코스의 한 곳이 바뀌었을 때 그곳을 지나던 옛 조각만 빼기(R1175 마차뜰의 저수지와 하역대 벽) |
| `score_routes.py` | 봇 측정 기록을 읽어 조각마다 봇이 더 쓴 초를 적기 |
| `pool_scores.py` | 여러 차례 잰 점수를 줄이지 않고 더하기. 좌우만 뒤집힌 두 조각은 하나로 센다 |

## 만드는 순서

```
python Tools/BotRoutes/people_runs.py <PlayRecords 폴더> --out <작업>/people_runs.jsonl.gz
python Tools/BotRoutes/build_routes.py prep <작업>/people_runs.jsonl.gz <작업> --maps mid_2-4
ChessFight.exe -batchmode -nographics -botMatch pawnrush -botBrain route -botPilot mid_2-4 -botRouteAnnotate <작업>/mid_2-4.visits.txt <작업>/mid_2-4.marks.txt
python Tools/BotRoutes/build_routes.py check <작업> --maps mid_2-4
python Tools/BotRoutes/build_routes.py make <작업>/people_runs.jsonl.gz <작업> --out <길>/1 --maps mid_2-4
python Tools/BotRoutes/twin_routes.py <길>/1 <길>/2                      (대연회장만)
python Tools/BotRoutes/mirror_routes.py <길>/1 <길>/2                    (대계단만)
python Tools/BotBench/run_bench.py --player work=<빌드>/ChessFight.exe --out <측정>/a --maps mid_2-4 --seeds 3 --extra "-botHostBenchLog -botRoutes <길>/2"
python Tools/BotRoutes/score_routes.py <길>/2 <길>/3 <측정>/a            (다시 측정하고 되풀이)
```

- 기록이 너무 빠른 판(옛 빌드의 초속 18 m)과, 스킬이나 시험 빌드의 F1 비행으로 난 곳은 뺀다. 봇이 갈 수 있는 길이 아니다.
- 대연회장의 샹들리에 구간은 `make`가 좌우로 뒤집은 조각도 넣는다(`MIRROR`): 줄마다 둘 가운데 하나가 떨어지는데 어느 쪽인지는 판마다 다르다.
- `score_routes.py`의 `--explore`는 아직 아무 봇도 안 가 본 조각을 시험해 볼 때만 쓴다. `--afresh`는 앞의 점수를 버린다(세는 법이나 봇이 크게 바뀐 뒤). `--new-climbs` · `--new-ropes`는 벽 오르기나 줄 잡기를 고친 뒤 그 조각만 다시 시험하게 한다. 측정 폴더 뒤에 `=0.5`처럼 무게를 붙일 수 있다.
- 한 차례에 판이 셋뿐이면 두세 번 가 본 조각의 점수는 운에 흔들린다. 대계단과 대연회장의 지금 파일은 `score_routes.py --afresh`로 따로 매긴 두 묶음을 `pool_scores.py`로 더한 것이다.
- 새 점수가 늘 낫지는 않다. 씨앗 셋으로 앞 파일과 견주어 통과 수가 같거나 많고 더 빠른 쪽을 남긴다.

## 올려도 되는 것

`people_runs.jsonl.gz` · `*.visits.txt` · `*.marks.txt`는 사람이 실제로 움직인 자료다. **이 저장소는 공개라서 커밋하지 않는다**(원본 기록은 팀 밖으로 공개하지 않는다는 PLAY_RECORDS 4절). 저장소에는 그것으로 만든 길(`Assets/Resources/BotRoutes/*.bytes`)만 들어간다. 그것도 dy가 허락한 심사용 여섯 맵까지다(12-24). 점수 표(`*.tries.json`)도 넣지 않는다.
