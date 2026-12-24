# 원화에서 만든 독수리 (R1151, 만드는 중 · 아직 게임에 없음)

dy가 준 원화로 새로 그린 멀티뷰(`../MultiView`)를 Tripo에 넣어 뽑은 몸과 날개를 게임 모델로 바꾸는 도구다. 앞 단계인 셋째 안(지금 게임에 든 것)의 도구는 `../Carved`에 있다.

- **재료:** `body_model.dat` · `wing_model.dat`(이름만 바꾼 GLB, 삼각형 약 100만 개씩). 지금은 브랜치 `claude/project-thread-muewxl`의 `../MultiView`에 있다. dy PC의 원본은 `C:\cf-aitxma\tripo_out`.
- **경로:** 스크립트는 `/tmp/w3`(이 폴더의 사본)와 `/tmp/new`(중간 결과)를 쓴다.
- **날개:** `maps.py`(높이 · 색 지도) → `reg2.py`(원화 자리에 맞추기) → `seg.py`(깃 경계) → `real.py` · `boards.py`(깃 한 장씩 닫힌 판으로) → `made.py`(합친 결과 `wing_made.npz`). 움직임은 `kin.py`, 구멍과 뚫고 나오는 곳 재기는 `check2.py`, 그림과 영상은 `wingboard.py` · `wingfilm.py`.
- **몸:** `parts0.py`(색으로 부위 나누기) → `unbend.py`(선 자세를 나는 자세로 펴기).

사람이 Unity에서 본 적은 없다.
