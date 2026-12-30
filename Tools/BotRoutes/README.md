# 봇의 준비된 길 (R1152)

코스는 모두 정해진 프리셋이고 같은 방식으로 이어 붙으므로(회전 없음, 폭 12 m 입구와 출구, 10 m 복도) 길을 코스마다 하나의 좌표로 준비한다. 봇이 이 파일로 무엇을 하는지, 어느 코스가 쓰는지는 [BOTS §9](../../Docs/Network/BOTS.md)에 있다.

| 파일 | 하는 일 |
|---|---|
| `sections.json` | 코스 프리팹의 이름과 입구, 출구 |
| `people_runs.py` | 플레이 기록(`pr_*_host.jsonl.gz`)에서 사람이 코스 하나를 지나간 길과 입력을 코스 좌표로 뽑는다. 이름, 익명 키, 자리는 쓰지 않는다. 장애물의 위치가 시계의 함수라서 `start_clock`은 남긴다. 온라인 판에서는 Steam 서버 시각이라 언제 한 판인지 알 수 있다. `--bots <폴더>`를 주면 같은 판의 봇이 간 길도 코스마다 파일 하나로 뽑는다(`make --bots`에 넣는 꼴) |
| `bots_runs.py` | 측정에서 봇이 실제로 뛴 길(`trace.bin.gz`)을 사람 기록과 같은 꼴로 뽑는다. 이름도 날짜도 없다. 사람 기록이 끊긴 곳을 봇이 용케 지나간 길로 잇는다 |
| `build_routes.py` | `prep` 게임이 읽을 자료 만들기 · `check` 게임이 적어 준 표시가 맞는지 보기 · `make` 조각으로 잘라 `<코스 키>.bytes`로 쓰기(형식 `CFR1`. 점수를 매기면 `CFR2`가 된다) |
| `laid.py` | 기록이 가르칠 수 없는 곳(시계의 한 순간에만 열리는 장치)의 길을 장치의 치수로 짜서 `make`에 넣는다: 초상화 회랑의 채광창 길과 초상화 방 다섯, 마구간의 마구 벽, 집무실의 투입 벨트와 번호판, 연금술실의 장치 사이 길(끝까지 간 기록이 아직 없어 바닥의 치수로 이음) |
| `twin_routes.py` | 똑같이 생긴 장치 여럿(대연회장 웨이터 넷) 가운데 하나에서 간 조각을 나머지에도 넣기 |
| `mirror_routes.py` | 대계단 유리 징검다리: 좌우와 줄마다 같은 뛰기를 채워 어떤 무늬에도 길이 있게 하기 |
| `detour_routes.py` | 대계단 중앙 층계참의 왼쪽 우회로(R1177): 새 벽을 지나는 조각을 빼고 왼쪽을 도는 조각을 계산으로 넣기. 대계단 길을 새로 만들면 `mirror_routes.py` 다음에 돌린다 |
| `wardrobe_fork_routes.py` | 왕실 옷방의 두 갈래가 가운데에서 만나게 된 길(R1202): 옛 모자 상자와 옛 왕홀 위의 조각을 빼고, 오른쪽 길로 쟁반과 방석을 지나는 조각을 계산으로 넣기. 새 기록이 생기기 전까지만 쓴다. 옷방 길을 새로 만들면 마지막에 돌린다 |
| `lab_fork_routes.py` | 왕실 연금술실의 압력 갈래를 한 줄로 다시 놓은 뒤(R1122, 12-28): 꼭대기 층의 옛 조각을 빼고 `laid.py`가 새 치수로 짠 조각을 넣기. 연금술실 길을 `make`로 새로 만들면 `laid.py`가 이미 새 치수라 필요 없다 |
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

### 기록이 중간에 끊긴 맵: 봇이 뛴 길로 잇기

사람 기록이 끝까지 이어지지 않는 맵(1-3 · 1-4 · 2-6 · 3-1 · 3-4 · 3-5)도 이렇게 해서 새 기록 없이 끝까지 이어졌다(12-24).

```
python Tools/BotRoutes/bots_runs.py <작업>/b1/early_1-3.jsonl.gz <측정 판 폴더> [<판 폴더> ...]      (-botHostBenchTrace로 남긴 판)
python Tools/BotRoutes/build_routes.py prep <작업>/b1/early_1-3.jsonl.gz <작업>/b1 --maps early_1-3
(게임을 -botRouteAnnotate로 한 번, 위와 같이)                                          → <작업>/b1/early_1-3.marks.txt
python Tools/BotRoutes/build_routes.py make <작업>/people_runs.jsonl.gz <작업> --out <길>/1 --maps early_1-3 --bots <작업>/b1 [--barred <폴더>] [--tries <앞의 길>]
```

- 봇이 어디까지 갔는지 재고, 막힌 곳을 고치고, 가장 멀리 간 봇들의 길을 다시 넣는 것을 되풀이한다. 새 체크포인트에서 시작하는 짧은 판(`-botPilotFrom <번호>`, `-botHostBench 60`)이면 한 차례가 몇 분이다.
- **이음매 확인:** 조각의 끝과 다음 조각의 시작이 가까워도 그 사이에 바닥이 없을 수 있다. `-botRouteWhy`로 짧은 판을 돌리면 게임이 바닥 없는 이음매를 `<코스 키>.barred.txt`로 적어 주고, 그 폴더를 `--barred`로 넘기면 뺀다. `--links 64`로 한 번 만들어 넓게 살펴본 뒤 보통 수로 다시 만든다.
- `--tries <폴더>`: 앞에 만든 길에서 봇이 가 본 점수를 같은 조각에 이어 준다. 조각이 바뀔 때마다 처음부터 다시 배우지 않게 한다.

### 맵이 바뀐 뒤: 바뀐 곳만 새 기록으로

`build_routes.py`의 `CHANGED`에 코스 키, 바뀐 날짜, 바뀐 곳(구간 좌표의 상자)을 적는다. 그 날짜 앞의 기록에서는 그 상자를 지난 곳만 빠지고 나머지는 그대로 쓴다. 1-2는 12-26 회의에서 사람 넷과 봇 여섯이 한 판을 뛴 기록으로 뗏목 저수지와 문 다섯의 길을 이었다. 그 판의 봇이 간 길을 `--bots`로 함께 넣어야 한다(사람 것만으로는 793개가 아니라 581개만 남는다).

### 똑같이 생긴 장치

기록이 하나에만 있어도 나머지에 넣는 표가 `build_routes.py`에 맵마다 있다. **맵에서 장치의 이름이나 간격을 바꾸면 이 표도 본다.**

| 표 | 하는 일 | 쓰는 맵 |
|---|---|---|
| `MIRROR` | 한 구간의 길을 좌우(또는 앞뒤)로 뒤집어 넣기 | 1-3 다리 옆 그물 · 1-4 다리의 기사 · 2-4 샹들리에 · 2-5 꼬치 |
| `ROWS` | 줄지어 선 똑같은 장치에 옮겨 넣기 | 1-2 크레인 뗏목 둘 · 1-4 훈련 기사 · 1-5 공성 사다리와 공성탑 · 3-3 서랍 · 3-4 돌아가는 옷 |
| `ROOMS` · `TUBES` | 어느 것이 맞는지 판마다 바뀌는 방과 관 | 3-4 옷방 아홉 · 3-5 기송관 셋 |
| `OPEN` | 어디로든 걸을 수 있는 빈 바닥 | 1-2 저수지 앞뒤 · 1-4 · 1-5 · 3-3 · 3-4 |
| `BOARDS` | 판자가 빠졌다 돌아오는 다리 | 2-6 액자 들보 |
| `CARRIED` · `LIFTS` | 장치가 사람을 실어 나르는 곳. 발밑에 바닥이 없어도 스킬로 난 것이 아니라 길로 친다 | 1-7 캥거루 주머니와 오랑우탄 손 · 2-8 보석과 프리즘의 빛 |

- 기록이 너무 빠른 판(옛 빌드의 초속 18 m)과, 스킬이나 시험 빌드의 F1 비행으로 난 곳은 뺀다. 봇이 갈 수 있는 길이 아니다.
- 대연회장의 샹들리에 구간은 `make`가 좌우로 뒤집은 조각도 넣는다(`MIRROR`): 줄마다 둘 가운데 하나가 떨어지는데 어느 쪽인지는 판마다 다르다.
- `score_routes.py`의 `--explore`는 아직 아무 봇도 안 가 본 조각을 시험해 볼 때만 쓴다. `--afresh`는 앞의 점수를 버린다(세는 법이나 봇이 크게 바뀐 뒤). `--new-climbs` · `--new-ropes`는 벽 오르기나 줄 잡기를 고친 뒤 그 조각만 다시 시험하게 한다. 측정 폴더 뒤에 `=0.5`처럼 무게를 붙일 수 있다.
- 한 차례에 판이 셋뿐이면 두세 번 가 본 조각의 점수는 운에 흔들린다. 대계단과 대연회장의 지금 파일은 `score_routes.py --afresh`로 따로 매긴 두 묶음을 `pool_scores.py`로 더한 것이다.
- 새 점수가 늘 낫지는 않다. 씨앗 셋으로 앞 파일과 견주어 통과 수가 같거나 많고 더 빠른 쪽을 남긴다.

## 올려도 되는 것

`people_runs.jsonl.gz` · `*.visits.txt` · `*.marks.txt`는 사람이 실제로 움직인 자료다. **이 저장소는 공개라서 커밋하지 않는다**(원본 기록은 팀 밖으로 공개하지 않는다는 PLAY_RECORDS 4절). 저장소에는 그것으로 만든 길(`Assets/Resources/BotRoutes/*.bytes`)만 들어간다. dy가 허락한 맵(12-24): 심사용 여섯 맵(1-1 · 1-2 · 2-1 · 2-4 · 3-2 · 작전실), 1-5 · 2-2 · 2-5 · 3-3 · 알현실, 그리고 1-3 · 1-4 · 2-6 · 3-1 · 3-4 · 3-5(뒤의 열하나는 **지금 봇보다 잘 뛰는 것이 확인된 뒤에**), 12-27에 1-6 · 1-7 · 2-7 · 2-8 · 3-6. 또 새 맵이 생기면 다시 묻는다. 점수 표(`*.tries.json`)와 `*.barred.txt`는 넣지 않는다. 올리기 전에 `check_book.py`로 끝까지 읽어 본다.
