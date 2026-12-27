# 대계단 현관홀 — 승인된 블렌더 장면을 게임 그림으로 만드는 스크립트

기록: [PAWN_RUSH_GRAND_STAIR_HALL_LOOK3.md](../../../../Docs/PawnRush/PAWN_RUSH_GRAND_STAIR_HALL_LOOK3.md)

**만든 그대로의 기록이다.** 경로만 환경 변수로 바꿨고, 옮긴 뒤 처음부터 끝까지 다시 돌려 보지는 않았다.

| 변수 | 뜻 |
|---|---|
| `LOOK3_SCENE` | 승인된 장면 `hall_level3.blend` (JY가 가지고 있다) |
| `LOOK3_WORK` | 작업 폴더. **끝에 `/`를 붙인다.** 스크립트를 이 폴더에 복사해 놓고 돌린다 |
| `LOOK3_MAP` | 게임의 홀을 내보낸 파일(확장자 없이). `unity_tools/LookExport.cs.txt`가 만든다 |
| `LOOK3_PROJECT` · `LOOK3_BENCH` | 게임 폴더 · 유니티 시험 도구 폴더(`unity_tools/bench.sh.txt`) |
| `BLENDER` · `PY` | Blender 5.3.1, numpy와 PIL이 있는 Python 3.10 |

## 순서

1. `a_collect.py`(Blender) — 승인된 장면과 게임의 홀을 한 메시로 모은다. 남쪽 끝 · 회랑 · 문 위는 `south_end.py`가 새로 짓는다.
2. `a2_finish.py` — 게임 카메라에서 보일 수 없는 삼각형을 버린다.
3. `remesh.sh` — 아래를 차례로 돌린다(RTX 4080에서 약 14분).
   - `a3_open.py` · `a4_air.py` · 유니티 `visible` · `a5_sides.py`: 열린 틈을 막고, 사람이 갈 수 있는 곳에서 보이는 면만 바깥쪽으로 돌려 남긴다.
   - `b_build.py 4096`: 빛 그림의 자리를 잡는다.
   - `bake_all.sh` → `c_bake.py`: Cycles로 빛을 굽는다(되튐 · 하늘과 등 · 해 · 구석의 깊이).
   - `after_bake.sh` → `light.py`(잡티 지우기) · `shade.py`(그림자 대역) · `field.py`(반사가 따라가는 0.5 m 칸 지도) · `e_pack.py`(게임 파일 `.cfhall`. `extra.py`와 `fine.py`를 쓴다).
4. 따로 한 번: `d_tex.py`(대리석 · 나무 · 천), `d_noise.py`(결), `cubes.py`(방 사진 일곱), `roomlight.py`(움직이는 것이 받을 방의 빛).
5. `to_game.sh` — 바뀐 파일을 `Assets/Resources/PawnRushGrandStairHall/Look3/`에 넣고 다시 가져온다.
6. `around.py` — 움직이는 것이 받을 공기의 빛(R1219). `Hall3_Field.cffield`가 바뀌었을 때마다: `python around.py <Look3 폴더> Assets/Resources/Gfx/Sky/sky.exr <Look3 폴더>/Hall3_Around.cffield` (numpy만 쓴다. 약 20초, `exr.py`가 하늘 그림을 읽는다).
