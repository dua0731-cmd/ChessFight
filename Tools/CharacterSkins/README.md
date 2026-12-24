# Tools/CharacterSkins: 여섯 기물의 몸 (R1171)

폰, 룩, 나이트, 비숍, 퀸, 킹의 몸을 숫자와 규칙으로 만들어 게임의 FBX 파일에 끼워 넣는다. 팔과 장화가 몸통에서 이어져 나오는 **한 장의 살**이라, 넘어지거나 매달려도 관절에서 조각이 튀어나오지 않는다. 나이트의 갈기 다섯 갈래에는 제 뼈가 있어 게임에서 흔들린다. 뼈대, 감정표현의 움직임, 소품은 파일에서 한 바이트도 바꾸지 않는다.

모양을 정한 사람은 사용자다(2026-12-24). 눈은 게임의 납작한 모양 그대로, 비숍 눈만 1.1배. 비숍 머리는 옆에서 볼 때 둘로 갈라진 둥근 물방울 하나: 뒷판도 앞판만큼 둥글고, 두 끝이 뾰족하고, 옆선은 거의 곧다. **다듬을 때 이 셋은 바꾸지 않는다.** 나머지 기물의 머리, 왕관, 성가퀴, 얼굴, 갈기의 모양은 게임의 것 그대로다.

## 쓰는 법

1. `python Tools/CharacterSkins/make.py` (Python과 numpy만 있으면 된다. Blender에 든 Python도 된다). 21초쯤 걸리고 FBX 37개와 `PawnSkin.fbx.meta`를 쓴다. 기물 하나만은 `make.py knight`처럼. FBX가 Git LFS 포인터가 아니라 실제 파일이어야 한다. `--out <폴더>`를 붙이면 `Assets`는 그대로 두고 그 폴더에 쓴다.
2. Unity에서 **ChessFight > Development > Ragdoll Lab > Bake Character Skins**. 명령줄에서는 `-executeMethod ChessFight.RagdollLab.Editor.PieceModelBaker.BakeSkins`. 폰의 살, 공유 기물, 폰 러쉬 기물, 메뉴의 기물을 차례로 굽는다.
3. 바꾸기 전과 뒤를 견주어 볼 때: **Film Character Skins**(같은 메뉴, 명령줄은 `CharacterSkinFilm.RunBatch`). 서기, 달리기, 점프, 다이빙, 걸려 넘어짐, 맞고 날아감, 추락, 벽 타기, 끌려가기, 메뉴에 서는 기물을 늘 같은 순서와 걸음으로 찍는다. 물리는 살을 보지 않으므로 두 영상을 나란히 놓을 수 있다.

이미 끼운 파일에 다시 돌려도 된다(결과가 바이트까지 같다). 몸 말고 다른 것이 바뀌게 되면 스스로 멈춘다(`make.py`의 `untouched`).

## 쓰는 파일

| 파일 | 몸 |
|---|---|
| `Art/Pawn/PawnSkin.fbx` | 폰(공유). `Pawn.fbx`는 그대로 둔다: 래그돌의 관절과 충돌체를 그 파일의 떨어진 조각에서 재기 때문이다(`RagdollLabBuilder`) |
| `Art/PawnRushRig/Pawn_Rigged_PawnRush.fbx` | 폰(폰 러쉬: 고개가 목에서만 돈다, R251) |
| `Resources/Emotes/Pawn/PawnEmote_*.fbx` 5개 | 폰(감정표현: 팔꿈치가 굽는다) |
| `Art/Pieces/Bishop/Bishop_Rigged.fbx`, `Art/PawnRushRig/Bishop_Rigged_PawnRush.fbx` | 비숍. 어깨, 손목, 발의 자리를 `Mark...` 빈 노드로 같이 넣는다: 이어진 팔에는 잴 끝이 없다(`PieceModelBaker.Mark`) |
| `Resources/Emotes/Bishop/BishopEmote_*.fbx` 5개 | 비숍(감정표현: 작아진 손끼리 다시 맞닿게 손목 뼈를 하나 더 둔다) |
| `Art/Pieces/<룩, 퀸>/`, `Art/PawnRushRig/`, `Resources/Emotes/<룩, 퀸>/`의 같은 이름 7개씩 | 룩과 퀸. 감정표현의 기록은 그대로 맞아서 따로 더한 뼈가 없다 |
| `Art/Pieces/King/King_Rigged.fbx`, `Art/PawnRushRig/King_Rigged_PawnRush.fbx` | 킹. 아직 감정표현이 없다 |
| `Art/Pieces/Knight/Knight_Rigged.fbx`, `Art/PawnRushRig/Knight_Rigged_PawnRush.fbx`, `Resources/Emotes/Knight/KnightEmote_*.fbx` 5개 | 나이트. 머리뼈 아래에 갈기 뼈 `Mane1`(이마)부터 `Mane5`(목덜미)까지, 끝마다 빈 노드 `Mane1Tip`...을 넣는다. 감정표현의 기록에는 이 뼈가 없다: 게임이 흔든다 |

## 코드

| 파일 | 하는 일 |
|---|---|
| `pawn.py`, `rook.py`, `knight.py`, `bishop.py`, `queen.py`, `king.py` | 기물의 모양과 뼈 무게. 숫자는 모두 여기 있다 |
| `arms.py` | 몸이 넓은 기물(룩, 퀸, 킹, 나이트)의 팔: 부드러운 뿌리에서 자라 소매와 둥근 장갑으로 끝난다 |
| `knight_head.json` | 나이트의 머리, 귀, 얼굴, 갈기. 게임의 것을 그대로 옮긴 자료 |
| `skin.py` | 함께 쓰는 틀: 둥근 띠를 쌓은 몸통, 구멍에서 자라는 팔과 장화, 바깥을 보게 뒤집기 |
| `face.py`, `outlines.json` | 눈, 반짝임, 볼을 머리 겉면에 붙임. 윤곽은 게임의 것을 그대로 옮긴 자료 |
| `normals.py` | 면이 꺾이는 곳에만 모서리를 남기는 법선 |
| `film.py` | 감정표현 파일의 팔과 손을 새 몸에 맞춤 |
| `fbxfile.py`, `fbxbody.py` | FBX를 읽고 쓰기. 손대지 않은 값은 원래 바이트로 남는다 |
| `unity_check.ps1` | PC의 프로젝트 사본에서 바꾸기 전과 뒤를 찍고, 굽고, 사본을 처음대로 돌려놓기. 쓰는 차례는 파일 머리말 |

## 알아 둘 것

- 팔에는 끝을 막는 조각이 없다. 대신 `RagdollVisualSync`가 팔이 제 축으로 도는 것을 빼고(`Unroll`), 쓰러진 폰의 팔은 몸 겉에 얹어 그린다(`OutOfBody`). 이 둘이 없으면 넘어질 때 어깨 살이 비틀리거나 움푹 들어간다. 자세한 것은 [RAGDOLL "이어진 살"](../../Docs/Player/RAGDOLL.md).
- **경기 파일의 뼈 무게는 게임이 그리는 크기로 정한다**(`skin.upright`, 기물마다 `MATCH`). 게임은 기물을 파일보다 작게, 바닥을 중심으로 줄여 폰의 관절 위에 그린다(R668: 킹 0.68배부터 룩 0.92배까지). 폰의 목 관절은 0.609 m이므로 파일에서는 0.609를 그 배율로 나눈 높이가 목이다. 이보다 낮은 데서 머리뼈로 넘기면 고개가 꺾일 때 몸통이 따라 돌고, 가슴에 달린 팔과의 사이 살이 찌그러진다. 감정표현 파일은 제 크기 그대로 움직이므로 전의 무게(`FILM`)를 쓴다.
- **어깨 자리(`make.py`의 `SHOULDERS`)는 전 모델에서 잰 값 그대로 둔다.** 팔은 이 자리를 중심으로 돌고, 그려진 손의 자리가 여기서 정해진다.
- **소드 파이트는 몸을 보지 않는다.** 칼을 쥐는 자리와 칼이 비켜 가는 몸의 윤곽은 이 모드를 완성한 모델에서 한 번 재어 `Resources/SwordBodies.asset`에 적어 두었다(`SwordBodies`, `SwordBodyMeasure`). 몸을 다시 만들어도 이 파일은 다시 재지 않는다.
- 손의 자리를 옮기면 `LastSceneFigure.Mitten`(메뉴의 기물이 칼을 쥐는 자리, 손뼈 기준)도 새로 재어 넣는다. 경기에서는 `MittenBounds`가 메시에서 스스로 잰다.
- 갈기를 흔드는 것은 `PieceMane`(Game)이다. 굽는 도구가 갈기 뼈의 자리를 폰의 뼈 33개 뒤에 이어 적고, 경기와 메뉴에서는 `PieceMane.Fit`이 그 자리에 뼈를 만든다. 감정표현의 몸은 파일에 든 뼈를 그대로 쓴다(`PieceMane.Follow`). 자세한 것은 [RAGDOLL "이어진 살"](../../Docs/Player/RAGDOLL.md).
- `Tools/PieceRig/rig_pawnrush.py`는 이제 쓰지 않는다(떨어진 조각으로 된 새 기물을 들여올 때만).
- `ArtSource/Emotes`의 스크립트는 떨어진 조각으로 된 옛 몸을 읽는다. 감정표현을 거기서 다시 만들려면 이 작업 앞의 커밋에서 옛 `<기물>_Rigged_PawnRush.fbx`를 꺼내 쓰고(폰은 `Pawn.fbx`가 그대로라 그냥 된다), 만든 뒤 `make.py`를 돌린다.
- 되돌리려면 이 작업 앞의 커밋에서 FBX들을 꺼내고 `PawnSkin.fbx`를 지운 뒤 **Rebuild Pawn + Scene**과 다시 굽기를 한다.
