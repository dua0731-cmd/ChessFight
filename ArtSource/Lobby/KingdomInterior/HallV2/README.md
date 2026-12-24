# 로비 왕국 홀 2판 (R1136) — 다시 만드는 방법

모양과 치수는 `../Kit/stair_end.py`(R549 ~ R593) 그대로이고, 재질 · 빛 · 유리 · 천을 새로 만든다. 새로 더한 모양은 다섯: 단상 안쪽 벽의 문장(월계수 사이의 금 킹, `crest`), 혼천의 아래 몰딩 돌 받침(`armillary_foot`), 깎은 금 보석(`stud`), 대문 나이트의 부조(`hall_knight.py`, 예전에는 납작한 판), 대문 아치와 장미창 테두리 돌 사이의 회반죽(`mortar`). 게임에 들어가는 것은 셋이다.

| 게임 파일 | 만드는 스크립트 |
|---|---|
| `Assets/Resources/Lobby/KingdomHall/Hall.fbx` | `hall_model.py` → `hall_split.py` → `hall_export.py` |
| `.../Skin/HK_*.png` 재질 그림(색+매끈함, 노멀+골) | `hall_textures.py`, 넣기는 `hall_skin.py` |
| `.../Skin/HK_Light.png` 구운 빛 | `hall_bake.py` → `hall_finish.py`, 넣기는 `hall_skin.py` |

Unity 쪽은 `HallSurface.shader` · `HallGlass.shader` · `HallLight.hlsl` · `RoseShafts.shader`와 `Game/LobbyStage.Hall*.cs`.

## 순서

파이썬은 `C:\Program Files\Blender Foundation\Blender 5.2\5.2\python\bin\python.exe`(`PY`), 블렌더는 같은 폴더의 `blender.exe`(`BL`). `W`는 저장소 밖의 작업 폴더(절대 경로), `OLD.fbx`는 난간 · 왕관 받침 · 대문 나이트를 읽어 올 예전 `Hall.fbx`(커밋 `5addd8601`의 것).

```
PY -I hall_textures.py W/tex                                                   # 재질 그림 (한 종류만: 뒤에 marble 같은 이름)
BL -b --factory-startup --python hall_model.py -- OLD.fbx W/hall.blend
BL -b W/hall.blend --factory-startup --python hall_split.py -- W/ready.blend W/samples.npz W/full.blend
BL -b W/full.blend --factory-startup --python hall_bake.py -- W/samples.npz W/bake 24 96 still
BL -b W/full.blend --factory-startup --python hall_bake.py -- W/samples.npz W/bake 12 96 lamps
BL -b W/full.blend --factory-startup --python hall_bake.py -- W/samples.npz W/bake 6 96 rose
BL -b W/full.blend --factory-startup --python hall_bake.py -- W/samples.npz W/bake 8 96 patch
BL -b W/full.blend --factory-startup --python hall_bake.py -- W/samples.npz W/bake 8 96 alcove
BL -b W/full.blend --factory-startup --python hall_bake.py -- W/samples.npz W/bake 8 96 front
PY -I hall_finish.py W/samples.npz W/bake W/HK_Light.png W/corners.npy patch=1.5 alcove=.8 front=1.3 warm=.34 deep=1.32
BL -b W/ready.blend --factory-startup --python hall_export.py -- W/corners.npy W/Hall.fbx
PY -I hall_skin.py W/tex W/HK_Light.png <Unity 프로젝트 폴더>                       # Hall.fbx는 손으로 옮긴다 (.meta는 그대로)
```

**모델을 조금만 고쳤을 때는 바뀐 자리만 굽는다(한 시간 → 10분).** 고친 모델로 `hall_model.py` · `hall_split.py`를 새 폴더 `W2`에 돌린 뒤, 여섯 묶음을 저마다 이렇게 굽는다. 자리와 방향이 같은 곳은 예전 값을 그대로 가져오고, 나머지와 `anew=` 상자(고친 곳 둘레, 미터, Blender 축) 안만 새로 잰다. `same=`는 여러 번 쓸 수 있고 앞에 적은 것이 먼저다. `split.log`의 "charts at 1.00"이 두 번 다 같아야 한다(다르면 눈금이 달라져 전부 새로 잰다).

```
BL -b W2/full.blend --factory-startup --python hall_bake.py -- W2/samples.npz W2/bake 24 96 still same=W/samples.npz,W/bake anew=-6.2,-27,-1,6.2,-24.2,11
```

빛은 CPU(Cycles)로 한 시간쯤 걸린다(i5-1240P). 숫자는 자리마다 재는 횟수(빛 그림 · 꼭짓점)이고, 빨리 볼 때는 3 · 3 · 2 · 2 · 2 · 2에 16. 8번쯤으로 재면 넓은 벽에 옅은 얼룩이 남는다. `W/bake`에는 여섯 파일만 둔다(있는 것을 모두 더한다).

## 규칙

- **재질**은 미터 단위로 이어 붙는 그림 한 쌍이다. 면마다 "cls"(돌 블록 · 깎은 돌 · 대리석 · 카펫 · 벨벳 · 금 · 나무 · 유리)가 붙어 있고, `HallSkins`(LobbyStage.Hall.Paint.cs)가 메시 이름 끝으로 짝을 짓는다.
- **금과 나무에 비친 상은 화면의 한 점이 덮는 각도만큼 흐리게 읽는다**(`HallLight.hlsl` `Mirrored`). 그러지 않으면 먼 금 몰딩에 바닥 체크가 가는 줄무늬로 어른거린다.
- **매끈한 재질(대리석 · 금)의 노멀은 평평하게, 매끈함은 한 값으로 둔다.** 8비트 그림은 아주 얕은 굴곡과 아주 작은 매끈함 차이를 계단으로 끊고, 비친 상이 그 계단마다 얼룩(금박 조각처럼)으로 끊긴다. 대리석은 칸마다 반 계단씩만 기울여 비친 상이 칸 사이에서 어긋나게 했다.
- **금이 비추는 그림 속에서는 창과 하늘이 실제처럼 밝아야 한다**(`LobbyStage.Hall.Paint.cs`의 `WindowTrue` · `RoseTrue` · `VaultTrue` · `LanternTrue`, 찍는 동안만 켜지는 `_HallTrue`). 화면에 그려진 밝기 그대로 비추면 금에 빛나는 것이 없어 겨자색 플라스틱으로 보인다.
- **빛**은 움직이지 않는 것을 모두 굽는다: 하늘(유리 천장 · 창), 옆 창의 낮은 해, 등불, 그리고 돌 사이에서 튕긴 빛. `HK_Light.png`의 RGB가 그 빛, A가 등불만의 빛(게임에서 흔들린다). 값은 `sqrt(l / (l + 1))`로 담는다. 넓은 면은 두 번째 UV로 그림을 읽고, 깎은 조각(uv1.x < 0)은 꼭짓점 색을 읽는다.
- 빛의 색과 세기는 `hall_mix.py`의 `MIX` 한 곳에 있다. 바꾸면 `still`부터 다시 굽는다. 굽지 않고 바꿀 수 있는 것: 따로 구워 둔 묶음의 세기(`patch=1.5 alcove=.8 front=1.3`), 빛 전체의 따뜻함과 명암(`WARM` · `DEEP`, 또는 `warm=` · `deep=`).
- **살아 있는 빛**은 장미창의 해(바닥 · 카펫 · 체스판, 혼천의와 폰의 그림자), 열린 대문의 빛, 등불의 흔들림, 비침(반사 사진 두 장)뿐이다.
- 카메라에서 안 보이는 면은 `hall_split.py`가 뺀다(`hall_seen.py`가 눈 위치마다 그려 보고 센다). **카메라 자리나 길을 바꾸면** `hall_split.py`의 눈 위치 목록(`eyes`)도 바꾸고 다시 만들어야 한다. 센 결과는 `*_seen.npz`에 남아 모양이 같으면 다시 쓴다.
- 대문의 빛은 모델의 "Gate Passage End"(통로 끝의 밝은 벽) 자리와 크기를 `LobbyStage.Hall.Paint.cs`의 `HallGateEnd…` 상수로 다시 적은 것이다. 통로를 옮기면 둘 다 고친다.
- 촛불 · 불꽃 · 빛나는 유리는 모델에 넣지 않는다(코드와 셰이더가 만든다).

## 까만 줄이 다시 생기지 않게 하는 것 (예전 홀의 가장 큰 흠)

- 빛 그림의 한 칸보다 가는 면은 칸 가운데를 덮지 못해 비어 있기 쉽다. `hall_split.py`가 면의 가장자리가 읽는 칸마다 가장 가까운 면 위의 자리를 하나씩 더 잰다("with those at the edges of strips"). 그래도 가는 조각은 꼭짓점 색으로 옮긴다("thin charts to their corners").
- `hall_finish.py`의 `rims`가 조각 가장자리 칸이 안쪽보다 지나치게 어두우면 안쪽 값으로 올리고, `crevices`가 돌 사이 틈에 갇힌 칸을 옅은 그늘로 둔다. `spread`가 조각 밖을 채운다.
- **묻힌 자리는 기준이 아니다.** 돌 속에 묻혀 빛이 0으로 잰 칸을 이웃으로 삼으면, 멀쩡히 밝던 가는 조각이 새까매진다(계단 옆판을 따라 난 까만 줄의 원인). `calm`은 잰 빛이 있는 이웃만, 그 빛의 세기만큼 무게를 주어 본다. 꼭짓점 색으로 빛을 받는 돌도 이웃으로 친다(`carved`): 계단 옆판의 이웃은 옆판 자신인데, 빛 그림에 있는 돌만 보면 그 뒤의 묻힌 벽을 따라간다.
- **조각의 상자는 보이는 곳을 모두 담아야 한다.** 면에서 곧게 뻗은 선이 다른 면에 닿는다고 그 자리를 잘라 내면, 비스듬히 보이는 면이 빛 그림의 남의 자리를 읽는다(기둥 아래 점선의 원인). `hall_split.py`의 `shows`가 그런 자리를 여러 방향으로 다시 본다.
- 화면에서 한 점보다 가는 띠(둥글린 모서리)는 빛이 이웃 돌과 다르면 까맣거나 하얀 점선으로 부서진다. `hall_split.py`가 폭 1.6 cm 아래의 면을 표시하고(`slim`), `hall_finish.py`의 `calm`이 그 빛을 이웃 돌 빛의 0.84 ~ 1.07배 안에 둔다.
- 창에서 한 뼘 떨어진 작은 돌(창 홍예 받침의 끝)이 하얀 이름표처럼 뜨지 않게 `calm`이 작은 면을 이웃 돌 빛의 1.18배까지로, `shoulder`가 아주 밝은 빛만 눌러 준다.
- 깎은 조각의 꼭짓점이 다른 돌 속에 묻혀 있으면 빛이 0이고, 긴 부재는 그 어둠이 화면까지 번진다(유리 천장의 40 m 도리가 까만 막대였다). `cut_bars`가 도리를 스무 토막으로 자르고, `dug_out`이 묻힌 꼭짓점에 그 면의 다른 꼭짓점 빛을 준다.
- 따로 떨어진 돌과 돌 사이가 돌 두께만큼 깊으면 그 틈은 빛이 들지 않는 까만 줄이다(대문 아치 40 cm, 장미창 테두리 12 cm였다). `mortar`가 겉에서 1.4 ~ 4.5 cm 뒤에 회반죽 바닥을 깐다.
- **문 구멍의 오목한 꼭짓점에서 둥글림이 비틀린다.** 한 벽을 여러 면으로 나눠 구멍을 낸 곳에서 Blender의 Bevel은 그 꼭짓점을 반대쪽으로 민다. 벽 가장자리가 비스듬해져 기둥 옆면 밖으로 1.2 cm 삐져나오고, 화면에는 점선이 된다. `hall_model.py`의 `askew`가 면마다 어느 면에서 나왔는지(`src`) 보고 그 면 안으로 되돌린다. 흠이 보인 세 덩이(대문 벽 · 벽감 모서리 둘)에만 쓴다: 옆벽 칸은 몰딩이 그 비스듬한 선에 맞닿아 있어 되돌리면 틈이 열린다.
- 보이는지 재는 선은 면에서 0.3 mm만 띄워 시작하고, **제 면에 부딪힌 것은 세지 않는다**(`hall_split.py`의 `ahead`). 돌 두 장이 1 mm 떨어져 겹친 곳이 있어 2 mm 띄우면 옆 돌 속에서 시작하고, 모서리를 1.2 mm 물린 벽은 살짝 휘어 있어 0.3 mm만 띄우면 제 면에 걸린다. 어느 쪽이든 멀쩡히 보이는 벽을 가려진 것으로 알아 빛 그림에서 잘라 낸다(오른쪽 벽에 까만 구멍이 났다).
- **상자 둘을 이어 붙인 벽은 이음매의 모서리를 둥글리지 않는다**(`hall_model.py`의 `run_on`). 둥글리면 바닥에서 처마까지 돌 줄을 가로지르는 실금이 생긴다.
- 어느 꼭짓점도 빛을 못 받은 조각(돌 사이 틈, 등불의 살)은 둘레의 빛을 받는다(`hall_finish.py`, `corner_slim` 다음 줄).
- 내보낼 때는 Blender가 삼각형으로 자른 것을 쓴다. Unity는 오목하거나 꼭짓점이 많은 면을 빠뜨리거나 다르게 자른다(노란 금과 구멍의 원인이었다).
- 기둥의 홈은 상자처럼 펴지 않고 둘레를 따라 편다(`rolled`). 돌결과 빛이 홈마다 끊기지 않는다.

## 그리는 시간

- 셰이더는 재질마다 필요한 계산만 한다: 돌과 천은 비침이 없고(`HALL_MIRROR`), 장미창 햇살은 바닥에 놓인 것만 받는다(`HALL_SUNLIT`). 옆 창 빛줄기는 화면의 모든 점이 계산하므로 사인 · 지수를 쓰지 않는다.
- 그리는 순서(`HallSkin.Turn`)는 폰과 판 다음에 작고 가까운 것 → 크고 먼 것이다. 앞의 것이 뒤를 가려 두 번 칠하지 않는다.
