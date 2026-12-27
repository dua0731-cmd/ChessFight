# 대계단 현관홀 — 손님맞이 단장을 JY 님의 홀 그림에 맞추는 스크립트 (R1203)

기록: [PAWN_RUSH_GRAND_STAIR_HALL_LOOK3.md](../../../../Docs/PawnRush/PAWN_RUSH_GRAND_STAIR_HALL_LOOK3.md) · [홀 아트 §2](../../../../Docs/PawnRush/PAWN_RUSH_GRAND_STAIR_HALL_ART.md)

JY 님의 홀(R1197, `look3/`)은 빛까지 구운 그림 하나다. 여기 스크립트는 단장(R1191: 꽃 난간벽, 둥근 길의 아치 회랑과 갈비뼈, 수정 다리의 금테, 가운데 원통과 층계참 옆면의 아치 벽감)의 **움직이지 않는 부분**에 그 홀과 같은 빛을 구워 같은 형식의 파일로 만든다. 승인된 블렌더 장면은 필요 없다. 다 구워진 홀 파일의 면 하나하나가 제 빛을 알고 있으므로, 그 면들이 빛을 내게 하고 유리에는 하늘을, 해는 제자리에 두고 다시 모은다.

## 순서

1. `./still.sh still.bin` — 단장의 모양을 게임 코드(`StairHallRegalia.Still`)에서 뽑는다. 모양은 C#에만 있다. 여기서 고치지 않는다.
   - 굽기 전에 `python holes.py --still still.bin --look <Look3 폴더>`로 비쳐 보이는 틈을 찾는다(30초쯤). 게임은 면의 뒤를 그리지 않아서, 블렌더 그림에는 안 보이는 틈이 게임에서만 보인다([PITFALLS 291](../../../../Docs/Environment/PITFALLS.md)).
2. `python bake.py --still still.bin --look <Look3 폴더> --sky <sky.exr> --out Hall3_Regalia.cfhall` — 빛을 굽는다(코어 넷에서 약 20분).
   - `<Look3 폴더>`는 `Assets/Resources/PawnRushGrandStairHall/Look3`(LFS 파일을 받은 것), `<sky.exr>`는 `Assets/Resources/Gfx/Sky/sky.exr`.
   - `pip install bpy`(Blender 5.3)와 numpy가 있어야 한다. 그래픽 카드는 쓰지 않는다.
   - 모양 하나를 고쳐 보는 동안에는 `--only "landing near"`처럼 그 무리만 굽는다(약 3분). 무리의 이름은 `still.sh`가 찍는 표의 첫 칸이다. 게임에 넣는 파일은 전체를 굽는다.
3. `python holes.py --still still.bin --look <Look3 폴더> --baked Hall3_Regalia.cfhall` — 굽기가 버린 면 가운데 보이는 것이 있었는지 잰다. 가장자리를 스친 광선 몇 줄이 정상이다.
4. 나온 파일을 `Assets/Resources/PawnRushGrandStairHall/Look3/Hall3_Regalia.cfhall`에 덮어쓴다. Unity가 `HallPictureImporter`로 읽는다.

`python bake.py --look … --sky … --check 20000`은 JY 님의 홀에 원래 있던 자리의 빛을 다시 모아 구워진 값과 견준다. 2026-12-27에 평균의 비가 빨강 .98, 초록 1.02, 파랑 1.03, 해 1.00이었다.

## 다시 구워야 하는 때

- 단장의 모양(`StairHallRegalia*.cs`)이나 단장의 재질 색(`Hall3_*.mat`)을 바꾼 뒤.
- JY 님의 `Hall3.cfhall`이나 빛 그림(`Hall3_Light.exr`, `Hall3_SunMask.png`)이 바뀐 뒤.

## 알아 둘 것

- **JY 님의 홀에서 단장이 대신하는 면**(층계참의 민벽 난간벽과 단상, 가운데 원통의 맨 벽, 층계참의 둥근 홀 쪽 옆면과 돌아 오르는 계단의 발치)은 `cfhall.py`의 `stood_in`과 `HallPictureImporter.StoodIn`에 **같은 규칙으로 두 번** 적혀 있다. 하나를 고치면 다른 하나도 고친다. 그 면은 지우지 않고 따로 떼어 두므로 `GrandStairHallPicture.Reception = false`면 홀이 JY 님이 만든 그대로 보인다.
- 뜬 발판의 기둥, 다리의 사슬 · 수정 · 촛불 · 유리는 움직이거나 깨져서 이 파일에 없다. 게임이 그린다.
- 빛은 삼각형의 꼭짓점에만 있다. 그래서 빛이 꺾이는 곳의 모서리만 잘게 자르고(`CUTS`, 폰이 바로 옆을 지나는 꽃 난간벽은 더 잘게 `CLOSE`), 꼭짓점의 값은 그 자리에서 잰 빛이 아니라 둘레의 면에서 잰 빛에 가장 가까워지도록 푼다(`fit`). 아무도 볼 수 없는 면은 버린다(`shed`). 어디서 물어도 완전히 갇힌 면만 버린다. 반쯤 둘러싸인 것까지 버리면 잔에 담긴 유리알 밑이나 꽃잎 사이에 구멍이 난다.
- 장식이 붙는 벽은 한 장으로 두지 않고 **장식의 테두리를 따라 나눠** 만든다(`StairHallRegalia.Drum.cs`의 `Setting`, `Face`). 긴 면이 장식 밑을 지나가면 장식 둘레의 그늘이 그 면을 타고 얼룩진다.
- 고친 모양은 먼 그림과 함께 **폰이 옆을 지나가는 거리**(2 ~ 3 m)에서도 본다. 기둥을 가로지르는 띠, 속이 빈 액자, 빗살 같은 그늘은 먼 그림에서 안 보였다.
