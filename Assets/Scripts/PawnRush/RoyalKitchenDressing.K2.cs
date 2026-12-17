using UnityEngine;

namespace ChessFight.PawnRush
{
    // K2 (rk-mid: the worktable, the carried boards, the range with its ash trench, pots and pans, the firewood stair, the
    // flagstone floor, the east wall and the middle cooks' props; R1097, 2026-12-14, the user: "오키 유니티에 넣어").
    // The FBX come from ArtSource/PawnRush/RoyalKitchenModels/rk_k2_export.py (the lightened blends, rk_lighten.py lite,
    // with their far halves in Models/K2/LOD/). The worktable, range, props, east wall, floor and firewood are in the
    // kitchen's frame; each cleaver, carried board and pan was written in its mover's frame and rides it.
    // Left drawn on purpose: the fire pictures (embers, burners - Unity's flames), the cooks and their arms and hands (no
    // K2 model), the riser pipe (K1's pump).
    public sealed partial class RoyalKitchenDressing
    {
        static Hang[] K2Movers()
        {
            var list = new System.Collections.Generic.List<Hang>();
            for (int i = 1; i <= 4; i++)
                list.Add(new Hang
                {
                    zone = "K2", model = "RK_K2_ChopperCleaver" + i, on = "RK chopper " + i + " knife",
                    under = "RK chopper " + i + " knife", covers = new[] { "RK knife blade", "RK knife handle" },
                    // no Hang.warn (12-16, the user: "칼 예고를 금 빛이 아닌 다른 연출로 교체" - the cleaver glowed orange
                    // for all its strokes): its warning is RoyalKitchenFx's - a steel glint down the blade as it comes
                    // down to start, and its shadow on the board, dark and sharp where it will land
                });
            for (int i = 1; i <= 2; i++)
                list.Add(new Hang
                {
                    zone = "K2", model = "RK_K2_CarriedBoard" + i, on = "RK carried board " + i, under = "RK carried board " + i,
                    covers = new[] { "RK board", "RK board's leek rings (the far half)", "RK board's knife" },
                });
            for (int i = 1; i <= 3; i++)
                list.Add(new Hang
                {
                    zone = "K2", model = "RK_K2_Pan" + i, on = "RK pan " + i, under = "RK pan " + i,
                    covers = new[] { "RK pan bottom", "RK pan rim", "RK pan handle" },
                    // no Hang.warn (12-17, the user: "금빛으로 변하는 부분 있으면 하지말고 전용 연출" - the pan glowed gold-orange):
                    // its warning is RoyalKitchenFx's - it rattles on its burner, its oil smokes, its fire swells and spits
                });
            return list.ToArray();
        }

        static readonly Hang[] K2 =
        {
            new Hang
            {
                zone = "K2", model = "RK_K2_Worktable",
                covers = new[]
                {
                    "RK worktable (its front not held)", "RK worktable (its front not held) top", "RK board lane",
                    "RK spice shelf", "RK spice jar", "RK worktable south rail (by the boards)",
                    "RK worktable north rail (by the boards)", "RK leek bowls' rims", "RK sliced leeks", "RK leek",
                    "RK boards' place",
                },
            },
            new Hang
            {
                zone = "K2", model = "RK_K2_Range",
                covers = new[]
                {
                    "RK ash pit floor", "RK ash pit south wall", "RK ash pit north wall", "RK ash pit west wall",
                    "RK range (its front hot, not held)", "RK range (its front hot, not held) top", "RK front strip's plate",
                    "RK front strip rail", "RK burners' guard", "RK front strip's south end", "RK stock pot *",
                },
            },
            // R1097 12-17 (the user: "여기 벽이 없어"): the range's south face under the front strip (x 34 .. 38.3), left open
            // by RK_K2_Range - its own small model (rk_k2_range_south_end.py), over the grey box's covered range mass
            new Hang { zone = "K2", model = "RK_K2_RangeSouthEnd" },
            new Hang { zone = "K2", model = "RK_K2_Props" },
            new Hang { zone = "K2", model = "RK_K2_EastWall", covers = new[] { "RK east wall" } },
            new Hang
            {
                zone = "K2", model = "RK_K2_Floor",
                covers = new[]
                {
                    "RK kitchen floor (south)", "RK kitchen floor (west)", "RK kitchen floor (by the hearth)",
                    "RK kitchen floor (behind the range)",
                },
            },
            new Hang { zone = "K2", model = "RK_K2_Firewood", covers = new[] { "RK firewood step *", "RK firewood stack's east side" } },
        };

        static readonly Hang[] K2Riders = K2Movers();
    }
}
