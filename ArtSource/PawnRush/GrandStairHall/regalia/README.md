# 대계단 현관홀 — 손님맞이 단장을 JY 님의 홀 그림에 맞추는 스크립트 (R1203)

기록: [PAWN_RUSH_GRAND_STAIR_HALL_LOOK3.md](../../../../Docs/PawnRush/PAWN_RUSH_GRAND_STAIR_HALL_LOOK3.md) · [홀 아트 §2](../../../../Docs/PawnRush/PAWN_RUSH_GRAND_STAIR_HALL_ART.md)

JY 님의 홀(R1197, `look3/`)은 빛까지 구운 그림 하나다. 여기 스크립트는 단장(R1191: 꽃 난간벽, 둥근 길의 아치 회랑과 갈비뼈, 수정 다리의 금테, 가운데 원통과 층계참 옆면의 아치 벽감)의 **움직이지 않는 부분**에 그 홀과 같은 빛을 구워 같은 형식의 파일로 만든다. 승인된 블렌더 장면은 필요 없다. 다 구워진 홀 파일의 면 하나하나가 제 빛을 알고 있으므로, 그 면들이 빛을 내게 하고 유리에는 하늘을, 해는 제자리에 두고 다시 모은다.

## 순서

1. `./still.sh still.bin` — 단장의 모양을 게임 코드(`StairHallRegalia.Still`)에서 뽑는다. 모양은 C#에만 있다. 여기서 고치지 않는다.
   - 굽기 전에 `python holes.py --still still.bin --look <Look3 폴더>`로 비쳐 보이는 틈을 찾는다(30초쯤). 게임은 면의 뒤를 그리지 않아서, 블렌더 그림에는 안 보이는 틈이 게임에서만 보인다([PITFALLS 412](../../../../Docs/Environment/PITFALLS.md)).
2. `python bake.py --still still.bin --look <Look3 폴더> --sky <sky.exr> --out Hall3_Regalia.cfhall` — 빛을 굽는다(코어 넷에서 약 31분). 파일 셋이 나온다: `Hall3_Regalia.cfhall`과, 그 옆에 넓은 돌 면의 빛을 담은 그림 `Hall3_RegaliaLight.exr` · `Hall3_RegaliaSun.png`.
   - `<Look3 폴더>`는 `Assets/Resources/PawnRushGrandStairHall/Look3`(LFS 파일을 받은 것), `<sky.exr>`는 `Assets/Resources/Gfx/Sky/sky.exr`.
   - `pip install bpy`(Blender 5.3)와 numpy가 있어야 한다. 그래픽 카드는 쓰지 않는다.
   - 모양 하나를 고쳐 보는 동안에는 `--only "landing near"`처럼 그 무리만 굽는다(약 4분). 무리의 이름은 `still.sh`가 찍는 표의 첫 칸이다. 게임에 넣는 파일은 전체를 굽는다. 빛 그림에 자리를 잡는 것도 그때 굽는 무리끼리라서, 셋은 늘 한 번에 나온 것끼리 쓴다.
3. `python holes.py --still still.bin --look <Look3 폴더> --baked Hall3_Regalia.cfhall` — 굽기가 버린 면 가운데 보이는 것이 있었는지 잰다. 가장자리를 스친 광선 몇 줄이 정상이다.
4. 나온 파일 셋을 `Assets/Resources/PawnRushGrandStairHall/Look3/`에 덮어쓴다. `.cfhall`은 Unity가 `HallPictureImporter`로 읽는다.

`python bake.py --look … --sky … --check 20000`은 JY 님의 홀에 원래 있던 자리의 빛을 다시 모아 구워진 값과 견준다. 2026-12-27에 평균의 비가 빨강 .98, 초록 1.02, 파랑 1.03, 해 1.00이었다.

## 다시 구워야 하는 때

- 단장의 모양(`StairHallRegalia*.cs`)을 바꾼 뒤.
- JY 님의 `Hall3.cfhall`이나 빛 그림(`Hall3_Light.exr`, `Hall3_SunMask.png`)이 바뀐 뒤.
- **돌의 색만 바꾼 뒤에는 굽지 않는다.** 구운 빛에는 돌끼리 되비친 빛이 들어 있어서, 단장의 빛은 홀의 빛이 구워진 때의 돌 색으로 모아야 둘이 같은 밝기가 된다. 그 색 아홉은 `bake.py`의 `BAKED_WITH`에 적혀 있다(R1219에서 홀의 돌이 하얘졌지만 홀의 빛은 다시 굽지 않았다). 홀의 빛을 새 색으로 다시 구우면 `BAKED_WITH`도 그 색으로 고친다.

## 알아 둘 것

- **JY 님의 홀에서 단장이 대신하는 면**(층계참의 민벽 난간벽과 단상, 가운데 원통의 맨 벽, 층계참의 둥근 홀 쪽 옆면과 돌아 오르는 계단의 발치)은 `cfhall.py`의 `stood_in`과 `HallPictureImporter.StoodIn`에 **같은 규칙으로 두 번** 적혀 있다. 하나를 고치면 다른 하나도 고친다. 그 면은 지우지 않고 따로 떼어 두므로 `GrandStairHallPicture.Reception = false`면 홀이 JY 님이 만든 그대로 보인다.
- 뜬 발판의 기둥, 다리의 사슬 · 수정 · 촛불 · 유리는 움직이거나 깨져서 이 파일에 없다. 게임이 그린다.
- 넓은 돌 면(재질 `M3_Stone` · `M3_Porphyry`에서 긴 쪽이 24 cm를 넘는 조각)의 빛은 그림에 있다. 게임에서 이 두 재질은 홀의 것이 아니라 단장의 것(`Hall3_ReceptionStone` · `Hall3_ReceptionPorphyry`, R1219)을 입고, 그림 두 장은 그 두 재질에만 걸려 있다. `charts.py`가 그 면을 펴서 4096 × 2048 그림에 나란히 눕히고(점 하나가 4 cm, 꽃 난간벽은 2 cm), `bake.py`의 `Picture`가 점마다 세 곳에서 빛을 재고, 둘레가 비슷한 점끼리 고르게 해 알갱이를 없앤다(`calm`). 알갱이는 조각마다 따로 없애므로, 한 면이 그림에서 둘로 갈라진 곳(둥근 기둥을 말아 붙인 자리)에서는 양쪽의 빛이 조금씩 어긋나 기둥이 각져 보인다. 그래서 그 이음매마다 양쪽을 같게 맞추고 차이를 32 cm쯤에 걸쳐 풀며(`charts.sew`), 그림에 든 면이 꼭짓점에 빛을 담은 면과 만나는 점에서는 그림의 빛을 쓴다(`meet`).
- 나머지(작은 조각, 금, 꽃, 멀리서 보는 난간벽)의 빛은 삼각형의 꼭짓점에 있다. 그래서 빛이 꺾이는 곳의 모서리만 잘게 자르고(`CUTS`, 폰이 바로 옆을 지나는 꽃 난간벽은 더 잘게 `CLOSE`), 꼭짓점의 값은 그 자리에서 잰 빛이 아니라 둘레의 면에서 잰 빛에 가장 가까워지도록 푼다(`fit`). 아무도 볼 수 없는 면은 버린다(`shed`). 어디서 물어도 완전히 갇힌 면만 버린다. 반쯤 둘러싸인 것까지 버리면 잔에 담긴 유리알 밑이나 꽃잎 사이에 구멍이 난다.
- 장식이 붙는 벽은 한 장으로 두지 않고 **장식의 테두리를 따라 나눠** 만든다(`StairHallRegalia.Drum.cs`의 `Setting`, `Face`). 긴 면이 장식 밑을 지나가면 장식 둘레의 그늘이 그 면을 타고 얼룩진다.
- **돌림띠의 단면은 아래에서 시작해 바깥으로, 위로, 다시 안으로 적는다**(`HallMason.Sweep` · `Lathe`). 거꾸로 적으면 코드 시험과 블렌더 그림은 멀쩡한데 게임에서 그 면이 안 보인다. 1번의 `holes.py`가 찾아 준다([PITFALLS 415](../../../../Docs/Environment/PITFALLS.md)).
- **홀 그림 자체의 작은 흠을 덮는 조각**은 `StairHallRegalia.Mends()`에 있고 구운 그림에만 들어간다: 발코니 밑 벽의 벨벳 원 셋, 단상 둘레의 띠, 판이 빠져 바닥 밑의 어두운 돌(`M3_Under`)이 보이던 자리를 덮는 대리석, 단상 앞 이음 판의 통판 두 장. 덮는 대리석은 어두운 돌이 드러난 자리까지만 덮는다. 곁의 길이나 기둥 밑으로 넉넉히 넣으면, 둥근 길처럼 낮게 시작하는 면에서는 그 위로 올라와 보인다. 판이 빠진 자리는 둘레의 줄눈도 메워지지 않아 틈이 벌어져 있다. 그래서 넓게 보이는 둘(`Mended corners`)은 줄눈 위까지 덮고, 빛을 굽지 않고 바로 남쪽 판의 것을 홀의 빛 그림에서 빌리며, 줄눈까지의 거리를 지녀 홀의 셰이더가 줄눈을 그리게 한다(`bake.py`의 `lent`). 홀을 다시 만들어 그 흠이 없어지면 함께 지우고, 새 홀의 바닥을 위에서 내려다본 그림에서 `M3_Under`가 보이는 자리를 다시 찾는다.
- 고친 모양은 먼 그림과 함께 **폰이 옆을 지나가는 거리**(2 ~ 3 m)에서도 본다. 기둥을 가로지르는 띠, 속이 빈 액자, 빗살 같은 그늘은 먼 그림에서 안 보였다.
