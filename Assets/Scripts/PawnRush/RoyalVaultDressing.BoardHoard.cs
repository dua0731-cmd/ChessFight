using System;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // The hoard under the chess trap board (R988 (4), the user 12-02 with a picture looking down the board's shaft at the
    // flat coin floor: "여기 금고실 문이 열리고 기물이 빠졌을 때 여기를 완전 금고 덩어리로" -> "금괴·금고 더미로" ->
    // "금괴가 더 크고 우람했으면" -> "금괴 더미도 넣어"). On the shaft's floor (CutY), wall to wall under the 12 x 12 board:
    //   RvBoardHoard  (Models/Hall, ArtSource/PawnRush/RoyalVaultModels/rv_board_hoard_model.py, exported by
    //                 rv_board_hoard_unity.py) a bed of coins (0.7 m at the skirting, 2.1 m in the middle), green vault safes
    //                 round a stack of three (two open with bars inside, a few tipped over), gold bar brick stacks and loose
    //                 bars, gems; at most 6.4 m high (under the board's ClearBelow). Two LOD levels. Its origin: the shaft
    //                 floor's middle; Blender x = section x, Blender y = section z.
    //   the floor     RoyalVaultGoldFloor's mounds flatten under it (BoardHoardFlatten) and the bed's coins (slot coin_floor)
    //                 glow with the floor's own material; the chessboard take leaves it alone.
    //   the light     two warm lamps over it (no shadows): seen from the board when it drops.
    // Pictures only: no collider (a pawn that falls through the board is gone in the board's kill volume, 14 m above the
    // hoard), nothing networked; every PC hangs its own. It is always there - the board's tiles hide it until they drop.
    public sealed partial class RoyalVaultDressing
    {
        public const string BoardHoardRoot = "RV board hoard";
        const string BoardHoardModel = "RvBoardHoard";

        // The shaft floor's middle (section frame), written out like GuardArchFloor (another partial file's static may not
        // be set yet), and the hoard's half size (rv_board_hoard_model.py FOOT) with the skirting round it.
        static readonly Vector3 BoardHoardAt = new Vector3(0f, (float)R.DressingTop - 1f, (float)(R.BoardZ0 + R.BoardZ1) / 2f);
        const float BoardHoardHalf = 6f, BoardHoardBlend = 2f;

        // Near and far: the far level (30 % of the triangles) under 15 % of the screen's height, nothing under 0.5 %.
        static readonly float[] BoardHoardLods = { .15f, .005f };

        // Its lamps (from the shaft floor's middle: x across, y up, z along): (where, colour, range, intensity).
        static readonly (Vector3 at, Color colour, float range, float intensity)[] BoardHoardLights =
        {
            (new Vector3(-2.2f, 4.2f, -1.5f), new Color(1f, .68f, .32f), 10f, 2.4f),
            (new Vector3(2.4f, 3.8f, 2f), new Color(1f, .74f, .40f), 10f, 2f),
        };

        static readonly Action<RoyalVaultDressing> BoardHoardPieces = d =>
        {
            var fbx = Resources.Load<GameObject>(ModelFolder + HallZone + "/" + BoardHoardModel);
            if (fbx == null)
            {
                Debug.LogWarning("[금고실 입히기] 함정판 아래 금괴 더미 모델이 없습니다: " + BoardHoardModel);
                return;
            }
            var root = new GameObject(BoardHoardRoot).transform;
            root.SetParent(d.transform, false);
            root.localPosition = BoardHoardAt;
            var model = d.HangOn(root, fbx);
            if (model == null) return;
            var group = model.GetComponentInChildren<LODGroup>();
            if (group != null)
            {
                var lods = group.GetLODs();
                for (int i = 0; i < lods.Length && i < BoardHoardLods.Length; i++) lods[i].screenRelativeTransitionHeight = BoardHoardLods[i];
                group.SetLODs(lods);
            }
            foreach (var (p, colour, range, intensity) in BoardHoardLights)
            {
                var go = new GameObject("Board hoard glow");
                go.transform.SetParent(root, false);
                go.transform.localPosition = p;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = colour;
                l.range = range;
                l.intensity = intensity;
                l.bounceIntensity = 0f;
                l.renderMode = LightRenderMode.ForcePixel;
            }
            Debug.Log("[금고실 입히기] 함정판 아래 금괴 더미");
        };

        // Under the board hoard (RoyalVaultGoldFloor leaves it alone).
        public static bool InBoardHoard(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name == BoardHoardRoot) return true;
            return false;
        }

        // 1 away from the hoard, 0 under it (section x, z), back to 1 over BoardHoardBlend: the coin floor's mounds times this.
        public static float BoardHoardFlatten(float x, float z)
        {
            float d = Mathf.Max(Mathf.Abs(x - BoardHoardAt.x), Mathf.Abs(z - BoardHoardAt.z)) - BoardHoardHalf;
            return Mathf.SmoothStep(0f, 1f, d / BoardHoardBlend);
        }
    }
}
