# 원화에서 만든 독수리 (R1151, 만드는 중 · 아직 게임에 없음)

dy가 준 원화로 새로 그린 멀티뷰(`../MultiView`)를 Tripo에 넣어 뽑은 몸과 날개를 게임 모델로 바꾸는 도구다. 앞 단계인 셋째 안(지금 게임에 든 것)의 도구는 `../Carved`에 있다.

- **재료:** `body_model.dat` · `wing_model.dat`(이름만 바꾼 GLB, 삼각형 약 100만 개씩). 지금은 브랜치 `claude/project-thread-muewxl`의 `../MultiView`에 있다. dy PC의 원본은 `C:\cf-aitxma\tripo_out`.
- **경로:** 스크립트는 `/tmp/w3`(이 폴더의 사본)와 `/tmp/new`(중간 결과)를 쓴다.
- **날개:** `maps.py`(높이 · 색 지도) → `reg2.py`(원화 자리에 맞추기) → `seg.py`(깃 경계) → `real.py` · `boards.py`(깃 한 장씩 닫힌 판으로) → `made.py`(합친 결과 `wing_made.npz`). 움직임은 `kin.py`, 구멍과 뚫고 나오는 곳 재기는 `check2.py`, 그림과 영상은 `wingboard.py` · `wingfilm.py`.
- **몸 (만드는 순서, 하나에 몇 초씩):**
  1. `bodyset.py` → `body1.py` → `rest.py` (`unbend.py`의 각도로 원화의 선 자세를 나는 자세로 펴고, 몸통과 머리를 목걸이 줄에서 나누어 닫고, 목 안의 공 · 목걸이 · 메달을 만든다) → `high.npz`
  2. `mend_run.py` (`mend.py`: 뒤통수 골을 깃으로 덮고, 밋밋한 등에 깃 줄을 올리고, 얼룩을 지운다) → `high2.npz`
  3. `face_lines.py` (눈구멍과 입술 줄을 모서리로 새긴다) → `head3.npz`
  4. `low1.py 8800 14000` (`qem.py`: 삼각형 150만 개를 22,800개로. 얼굴 · 입술 · 눈구멍 줄은 지킨다) → `low1.npz`
  5. `low2.py` (부리 가르기, 눈알, 눈꺼풀, 테, 입안, 혀) → `unwrap.py` (`sheet2.py`: 4096×2048 한 장, 왼쪽 몸 · 오른쪽 날개) → `low3.npy`
  6. `fold.py` (다리와 꼬리가 접히는 곳의 음영을 실제로 보이는 자세에 맞춘다) → `bake.py 2` · `wing_bake.py` → `rig2.py` → `open_sky.py` → `compose.py` → `TU_EagleCarved_{BaseColor,Normal,MetalSmooth}.png`
- **뼈대:** `rig2.py`(뼈 85개와 각 점이 따르는 뼈, 다리 관은 바지 깃 안으로 미끄러진다). 목의 세 뼈는 모두 목 공의 한가운데에 있어서 머리를 돌려도 가죽이 당겨지지 않는다.
- **자세:** `pose2.py`(게임의 `EagleBody.cs`와 같은 계산: 다리 · 목 · 얼굴 · 꼬리, 날개는 `kin.py`), 그림은 `scene2.py` · `board4.py` · `facesheet.py` · `headtest.py`(게임 조명을 흉내 낸 `quick2.py`로 그린다).

사람이 Unity에서 본 적은 없다.
