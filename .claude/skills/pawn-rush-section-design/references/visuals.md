# 그림 · 영상 — 단계마다 무엇을 어떻게 보여 주나

사용자는 코드를 읽지 않고 **그림과 영상으로 고른다**. 글만 길게 보내면 판단할 것이 없다. 단계마다 보여 줄 것이 정해져 있고, 거의 다 이미 있는 도구와 스크립트로 만들 수 있다.

## 단계별로 보여 주는 것

| 단계 | 보여 주는 것 | 무엇으로 | 돌리는 법 |
| --- | --- | --- | --- |
| 구조 제안 | 두세 안을 같은 축척으로 한 장에: 평면 · 옆모습 · 길을 따라 본 높이 · 안마다 뼈대와 좋은 점 · 걸리는 점 | **`scripts/structure_sheet.py`**(이 스킬) — 자료 파일(JSON) 하나만 쓴다 | 아래 '구조안 한 장' |
| 장치 제안 | 아이디어마다 **정지 그림 두세 장면**(단순한 도형, 폰이 무엇을 하는지, 실패하는 모습). 따라붙는 구간은 '① 고른다 · ② 틀리면 · ③ 남는 것' 세 장면과, 선택의 수 · 틀린 값 · 따라가 본 결과를 적은 칸 | 직접 그린 SVG(파이썬 스크립트 하나에서 그림과 숫자가 같이 나오게) | `python … <out.svg>` |
| 장치 제안 | 박자나 흐름이 아이디어의 핵심일 때만: 아이디어마다 약 11초짜리 장면 | `ArtSource/PawnRush/BanquetHall/banquet_ideas_film.py`를 본떠 | Blender |
| 설계서 | **숫자의 한 곳** — 배치, 장치마다 "시간 t에 어디 있나" 함수, 스테미나, 시간 예산. 인자를 주면 배치도 SVG(평면 · 길을 따라 본 높이 · 시간 예산)까지 | `…/BanquetHall/banquet_layout.py`, `…/RookRampart/rampart_layout.py`를 본떠 | `python … [plan.svg]` |
| 설계서 | 입체 미리보기(정지 그림) — 배치 스크립트를 읽어 단순한 도형으로 쌓은 것 | `…/BanquetHall/banquet_blockout.py`, `…/RookRampart/rampart_blockout.py` | Blender |
| 설계서 | 진행 영상 — 노란 표식의 폰 하나를 길을 따라 쫓고, 비트마다 컷과 자막, 장치는 제 주기로 움직인다 | `…/BanquetHall/banquet_flow_video.py` | Blender |
| 설계서 | 구간별 2D 설명 페이지 — 비트마다 옆 · 위 · 앞에서 본 그림이 공유 시계대로 움직이고, 그 밑에 장치의 주기와 폰의 움직임이 타임라인으로 | `…/RookRampart/rampart_2d.py` + `rampart_2d_page.html` | `python … <page.html>` |
| 회색 상자 | Unity 사본에서 찍은 사진(`build-and-check.md`) | `…Validation.cs`의 사진 부분 | Unity 배치 모드 |
| 회색 상자 뒤 | 모델링을 입힌 모습의 컨셉 그림 | `…/RoyalObservatory/observatory_v4_concept.py` | Blender |

- **관문에서는 가볍게.** 구조와 장치를 고르시게 하는 단계에는 정지 그림이면 된다. 영상과 정밀한 그림은 고르신 뒤에 — 반려될 안에 영상을 만들지 않는다.
- 진행 영상과 2D 설명은 둘 다 만들 필요가 없다. 장치의 박자가 설계의 핵심이면 2D 설명(주기가 보인다), 길이 접히고 겹쳐 흐름을 따라가기 어려우면 진행 영상.
- 사용자가 영상을 청한 말: "기획이 되면 영상자료로 간단하게 어떤 식으로 진행되는지 자료로 만들어줘." · (아직 구현하지 않은 장치 아이디어에) "구현하진 말고 간단하게 영상 자료로 해서 설명해주면 돼".
- 글보다 **그림이 먼저** 보이게 한다. 채팅 안에 바로 그릴 수 있는 도구가 있으면(Claude 데스크톱의 인라인 그림) 그것으로, 없으면 PNG 파일을 보낸다. 돌려 볼 수 있는 입체는 덤이다 — 만든다면 three.js 한 페이지(본보기 `Docs/PawnRush/PAWN_RUSH_MID_MINIGAMES_3D.html`).

## 구조안 한 장 — `scripts/structure_sheet.py`

```
python <스킬>/scripts/structure_sheet.py <장소>_options.json <out.svg> --png
```

자료 파일은 `ArtSource/PawnRush/<장소>/<장소>_options.json`에, 그림은 `Docs/PawnRush/Mockups/R<번호>_<장소>_Options.svg`에 둔다(본보기 R805 `R805_BanquetHall_Options.svg`). 이 단계의 숫자는 대강이므로 자료 파일에 그대로 적는다 — 배치 스크립트(`…_layout.py`)는 구조가 정해진 뒤에 쓴다. 보기는 `scripts/example_options.json`(이 스킬을 시험하며 뽑은 왕궁 주방 세 안 — 사용자가 고른 설계가 아니다).

좌표는 구간 틀이다: x 동쪽, y 높이, z 북쪽(들어가는 방향), 미터.

| 칸 | 뜻 |
| --- | --- |
| `title`, `subtitle`, `footnotes` | 맨 위 제목과 한 줄 설명, 맨 아래 덧붙이는 말(목록) |
| `entry`, `exit` | 입구와 출구에 적는 이름("뒷문 (입구)", "출구 → 미니게임 2") |
| `bands` | 길의 색을 가르는 높이: `[[6, "조리대 높이"], [11, "솥 높이"], [null, "냄비 걸이 높이"]]`. 빼면 셋으로 나눈다 |
| `options[]` | 안 하나씩(둘 ~ 셋) |
| 안의 `name`, `recommended`, `skeleton` | 안의 이름, 권하는 안인가(`true`), 뼈대 한 문장 |
| 안의 `room` | 방의 윤곽: `{"rect": [x0, x1, z0, z1]}` · `{"circle": [x, z, 반지름]}` · `{"poly": [[x, z], …]}`. `"ceiling"`은 천장 높이 |
| 안의 `things[]` | 방 안의 큰 덩어리: `rect` · `circle` · `poly` 가운데 하나, `"y": [밑, 위]`(높이 — 주면 옆모습에도 그린다), `"fill"`(이름: floor stone wood cream tan copper iron water ember grass gold violet slate brick dark white green red, 또는 `#rrggbb`), `"label"`. 덧붙일 수 있는 것: `"label_at": [x, z]`, `"size"`, `"bold"`, `"ink"`, `"round"`, `"opacity"`, `"dashed": true`(머리 위에 뜬 것 — 윤곽만), `"cut": false`(옆모습에서 뺀다) |
| 안의 `way` | 길 한 줄: `[[x, y, z], …]` 입구부터 출구까지 |
| 안의 `beats` | 비트가 벌어질 자리: `[[길의 몇째 점(0부터), "이름"], …]` |
| 안의 `easy` | 쉬운 길: `[[x, y, z], …]` |
| 안의 `cut` | 옆모습: `{"look": "north"}`(동서로 자른 모습, 기본) 또는 `"west"`(남북으로 자른 모습), `"title"` |
| 안의 `notes` | `[["뼈대", "…"], ["좋은 점", "…"], ["걸리는 점", "…"], ["쉬운 길", "…"]]` |

돌리면 안마다 잰 것을 알려 준다 — 그대로 제안 글에 쓴다:

- 길의 길이, 가장 높은 곳과 출구의 높이, **한 번에 오르는 높이**(걸어 오를 수 없는 경사가 이어진 것 — 룩의 한계 6.7 m를 넘으면 표시).
- 쉬운 길의 길이와 **가장 가파른 경사**(13°를 넘으면 표시 — 걷는 길이 아니다).
- **길이 제 위를 지나는 곳**과 그 높이 차(9 m가 안 되면 표시 — 아래층으로 떨어져 건너뛰는 것을 무엇이 막는지 적어야 한다).

`--png`는 Edge나 Chrome을 창 없이 띄워 같은 이름의 PNG를 만든다. 다른 SVG를 PNG로 바꿀 때도 같은 방법이다: `"C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe" --headless --disable-gpu --hide-scrollbars --force-device-scale-factor=2 --window-size=<폭>,<높이> --screenshot=<out.png> file:///<in.svg>`. **PNG로 뽑아 직접 한 번 본 뒤에 보낸다** — 글자가 겹치거나 길이 덩어리에 가린 곳이 보인다.

## 지킬 것

- **숫자는 한 곳에서.** 구조안은 자료 파일, 설계서부터는 배치 스크립트. 그림 · 영상 · 문서의 표 · 회색 상자의 상수가 모두 거기서 나온다. 그림마다 숫자를 따로 적으면 설계서와 그림이 어긋난다.
- **회색 상자를 지은 뒤에는 C# 빌더가 기준이다.** 달려 본 뒤 빌더를 고치면 배치 스크립트와 그 그림은 낡는다(룩 성벽길: `rampart_layout.py` · 배치도 SVG · 2D 설명 페이지는 R860 크기이고, R866부터는 `RookRampartBuilder`의 상수가 맞다). 지어진 구간의 그림을 그릴 때는 빌더의 상수에서 그리고, 낡은 그림을 쓰면 낡았다고 적는다.
- **그림 속 글자는 한국어로**("한국어로 해줘."). 자막 · 범례 · 표지 전부.
- **설계를 그린 것임을 적는다.** 폰의 움직임은 설계 숫자(달리기 초당 2.5 m, 오르기 초당 1.2 m)로 그린 것이고 게임을 찍은 것이 아니다. 그림 안과 문서에 그렇게 쓴다.
- **실패하는 모습도 그린다.** 떨어지는 폰, 되밀리는 폰, 다시 태어나는 자리 — 값이 얼마인지가 보인다.
- **누가 하는지 보이게 그린다.** 장치를 움직이는 주체(수비병, 하인, 요리사)를 그림에 세운다.
- **색은 회색 상자와 같게**(주황 = 잡고 오르는 면, 청회색 = 못 잡는 면, 보라 = 움직이며 실어 가는 것, 초록 = 쉬는 곳, 빨강 = 신호). 두 팀은 흰 폰과 검은 폰.
- **크기를 알 수 있게.** 폰 한 명(키 1.75 m)과 10 m 자를 그림마다 둔다 — "전체적으로 사이즈가 작은 것 같아"는 사진에서 먼저 잡을 수 있었다.
- 저장소에는 설계서나 제안 글이 링크하는 그림만 둔다(`Docs/PawnRush/Mockups/`). 영상과 나머지는 사용자에게 보내고, 스크립트로 다시 만들 수 있게만 한다(R961의 크기 정리). `*.png` · `*.mp4`는 Git LFS로 간다.

## 이 PC에서 돌릴 때

- Python은 Blender에 든 것을 쓴다(PATH에 python이 없다): `"C:/Program Files/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe" -I -X utf8 <스크립트> <인자>`.
- 셸의 heredoc에 작은따옴표가 들어가면 깨진다 — 스크립트와 자료 파일은 파일로 써서 돌린다.
- Blender는 창 없이: `blender --background --factory-startup --python <스크립트> -- <출력> [폭] [높이]`. 영상은 EEVEE(`BLENDER_EEVEE`, FFMPEG · MPEG4 · H264)로 1280 × 720에서 프레임당 약 0.35초, 처음 셰이더 준비에 약 30초가 든다 — 60초짜리 영상이면 10분쯤.
- **영상 전에 정지 그림부터.** 영상 스크립트의 `stills` 모드로 비트마다 한 장씩 뽑아 카메라가 장치를 잡는지 본다. 그 정지 그림을 먼저 사용자에게 보내도 된다.
- 좌표: 구간 틀은 x 동쪽 · y 높이 · z 북쪽(들어가는 방향). Blender에서는 (X, Y, Z) = (x, z, y).
- 새 장소의 배치 스크립트는 `ArtSource/PawnRush/<장소>/<장소>_layout.py`로 쓰고, 그림 스크립트는 그 파일을 `exec`로 읽어 같은 숫자를 쓴다(본보기 스크립트들이 그렇게 한다).
