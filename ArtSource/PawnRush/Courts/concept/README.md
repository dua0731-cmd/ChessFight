# 코스 안 미니게임 컨셉 아트 주문서

**2027-01-01 dy의 말로 한 가지만 먼저 한다:** `I` 체크 막기(잠든 왕). 느낌은 새 대계단이 아니라 옷방 쪽("옷방은 다들 호평이었는데"). 처음 두 가지(`I1` 크림색, `I2` 남색)는 저녁 촛불 빛으로 뽑았다(주문서는 커밋 2963aaf6). 코스의 시간은 늘 아침이고 어두운 분위기는 옷방에만 쓴다는 dy의 말에 맞춰, 같은 방의 아침 `I3`(대연회장과 이어지는 크림색)과 `I4`(옷방을 닮은 파랑)를 각각 두 번씩(`I3x`, `I4x`) 뽑는다. 나머지 아홉 가지의 주문서는 써 두기만 했고 dy가 말할 때까지 뽑지 않는다. 옷방 원화로 만든 참고 그림 `ref/look_wardrobe.jpg`는 저장소에 넣지 않는다.

구간 끝 공간(R1178)에서 하는 미니게임 열 가지를 게임 화면 위에 완성된 모습으로 덧그린다. 자리 · 크기 · 개수는 게임 그대로다. 게임마다 두 장: `a` 차분한 안, `b` 화려한 안.
뽑은 그림은 저장소에 넣지 않는다(공개 저장소). 프로젝트 파일 `minigame_look/`에 둔다.

| 파일 | 하는 일 |
|---|---|
| `orders.py` | 주문서 글(`prompts/*.txt`)과 목록(`jobs.json`)을 쓴다 |
| `prepare.py` | PC에서 그림 폴더를 차린다: 주문서와 참고 그림(지금 게임 화면, 맵의 모습)을 git에서 꺼낸다. 작업 폴더의 파일은 건드리지 않는다 |
| `paint.py` | Codex의 내장 그림 도구로 뽑는다. 한 장에 2분쯤, 동시에 여덟 장 |
| `ref/look21.img` | 2-1 대계단의 확정된 모습(게임 화면 두 장, JPEG). 큰 파일 저장소를 거치지 않게 이름만 바꾼 것 |
| `ref/look24.img` · `ref/look11.img` | 같은 방식으로 2-4 대연회장, 1-1 수로 정원의 모습 |

## PC에서 (Codex에 로그인된 곳)

```
git -C "C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight" fetch origin claude/project-thread-qddmtj
cmd /c "git -C C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight show origin/claude/project-thread-qddmtj:ArtSource/PawnRush/Courts/concept/prepare.py > C:\cf-minigame\concept\prepare.py"
python C:\cf-minigame\concept\prepare.py "C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight" C:\cf-minigame\concept
cd C:\cf-minigame\concept
python paint.py H_a H_b B_a B_b F_a F_b
```

결과는 `out\<이름>.png`, 기록은 `out\<이름>_log.txt`. 같은 이름으로 다시 뽑기 전에 앞의 그림 이름을 바꿔 둔다.

## 어느 그림이 어디인가

| 이름 | 게임 | 그리는 공간 |
|---|---|---|
| `H` `B` `F` | 체크메이트 몰이 · 판자 다리 놓기 · 앙파상 사냥 | 2-1 대계단 뒤의 홀 |
| `E` `G` `I` `J` | 종탑 · 킹 호위 · 체크 막기 · 나이트의 길 | 2-4 대연회장 뒤의 홀 |
| `C` | 도개교 | 1-1 수로 정원 뒤의 왕궁 앞뜰 |
| `A` `D` | 체스판 칠하기 · 캡스턴 성문 | 1-2 마차뜰 뒤의 왕궁 앞뜰 |

경기에서는 게임이 뽑혀서 놓이므로, 장치(판 · 탑 · 통 …)는 어느 공간에 놓여도 어울려야 한다. 그래서 장치의 색은 흰 대리석 · 호두나무 · 붉은 벨벳 · 금으로 모았다.

## 살펴볼 것

- 지금 화면과 겹쳤을 때 문 · 창 · 바닥 줄 · 기둥 · 판의 자리가 맞는가.
- 흰 대리석이 희게 보이는가(노랗거나 크림색이면 다시).
- 글자 · 숫자 · 십자가, 폰 머리의 이음매나 각이 없는가.
- 걸어 다니는 바닥에 새 물건이 놓이지 않았는가.
