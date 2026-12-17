using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // K1, the west of the kitchen (rk-west, R1097, 2026-12-14): the south and west walls, the servants' gallery, the plate
    // dresser ①, the scullery ② and the pump (ArtSource/PawnRush/RoyalKitchenModels/rk_k1_*.py, lightened as
    // rk_k1_all_lite.blend and written by rk_k1_export.py). Static parts hang on the kitchen's frame; the parts a device
    // moves hang on its objects, in their frames: each drum's barrel and bands on its turning bands (12-16, the user: "통도
    // 같이 돌아가야 함" - the barrel stood while its bands turned; the shell's colliders still stand, the inside still carries
    // the pawns as before), each brush, the pump handle, each handful of plates. The crank handle's warning shows on the scrubber cook (12-15) and each handful its plates'
    // (FollowPicture): the plates the racks' script hides, moves and paints wet are blanked, not switched off, so it can
    // go on writing to them.
    // Not covered: the sink water, the cooks and the pump hand's hands (K3's
    // people). The west wall north of z 97 over the serving gallery is K3's (rk_k3_walls.py).
    public sealed partial class RoyalKitchenDressing
    {
        const string K1 = "K1";

        static readonly Hang[] K1Static =
        {
            new Hang { zone = K1, model = "rk_k1_walls", covers = new[]
            {
                "RK west wall", "RK south wall (west of the door)", "RK south wall (east of the door)", "RK south wall (over the door)",
            } },
            new Hang { zone = K1, model = "rk_k1_gallery", covers = new[]
            {
                "RK servants' gallery", "RK servants' gallery top", "RK gallery rail", "RK gallery's shut east end",
            } },
            new Hang { zone = K1, model = "rk_k1_dresser", covers = new[]
            {
                "RK dresser tier*", "RK dresser east board*", "RK dresser west board", "RK dresser cubby front*",
                "RK dresser's back shelves",   // a picture, no collider: no model yet (the cooks' side), so off
            } },
            // the racks' pictures: frames and cups off, every plate emptied (the handfuls' too - their script shows them)
            new Hang { zone = K1, model = null, under = "RK plate racks",
                       covers = new[] { "RK rack base*", "RK rack shelf*", "RK rack top rail*", "RK hanging cup" },
                       blank = new[] { "RK plate" } },
            new Hang { zone = K1, model = "rk_k1_scullery", covers = new[]
            {
                "RK stone sinks (wet, not held)", "RK tiled screen", "RK sink's end by the worktable", "RK cradle roller", "RK cradle roller's mark",
                "RK crank wheel", "RK crank shaft over the screen",
            } },
            // 12-15 (the cooks' rework, RoyalKitchenDressing.Cooks.cs): the scrubber cook turns the wheel by its rim, so the
            // handle model is not hung (its warning shows on him); the scullery's crank stand is drawn by the two parts of
            // rk_k1_cook_devices.py instead - the stand, and the wheel with its gear, which turns with the drums (CrankWheel)
            new Hang { zone = K1, model = null, covers = new[] { "RK crank handle" } },
            new Hang { zone = K1, model = "rk_k1_crank_stand" },
            new Hang { zone = K1, model = "rk_k1_crank_wheel" },
            // the pump cook's rope: a drum on the pump's axle (it turns with the handle) and the post holding its east end,
            // the rope hanging off it to a coil on the floor
            new Hang { zone = K1, model = "rk_k1_pump_drum", on = "RK pump handle" },
            new Hang { zone = K1, model = "rk_k1_pump_post" },
            new Hang { zone = K1, model = "rk_k1_pump", covers = new[]
            {
                "RK pump column", "RK pump spout", "RK pump axle", "RK riser pipe (held)", "RK riser pipe up the wall",
            } },
            new Hang { zone = K1, model = "rk_k1_pump_handle", on = "RK pump handle", covers = new[]
            {
                "RK pump handle beam", "RK pump ring (held)", "RK pump ring's strap",
            } },
            new Hang { zone = K1, model = null, covers = new[] { "RK drum band*", "RK brush head", "RK brush bristles", "RK brush stick" } },
        };

        static readonly Hang[] K1Devices = K1DeviceHangs();

        static Hang[] K1DeviceHangs()
        {
            var list = new List<Hang>();
            for (int i = 1; i <= RoyalKitchenTimes.Drums; i++)
            {
                list.Add(new Hang { zone = K1, model = "rk_k1_drum", on = "RK pot drum " + i + " bands", covers = new[] { "RK pot drum " + i + " shell" } });
                list.Add(new Hang { zone = K1, model = "rk_k1_drum_bands", on = "RK pot drum " + i + " bands" });
            }
            for (int k = 1; k < RoyalKitchenTimes.Drums; k++)
                list.Add(new Hang { zone = K1, model = "rk_k1_brush", on = "RK scrubbing brush (gap " + k + ")" });
            for (int r = 1; r <= 3; r++)
                for (int g = 1; g <= 2; g++)
                    list.Add(new Hang { zone = K1, model = "rk_k1_handful", on = "RK rack " + r + " handful " + g + " plates" });
            return list.ToArray();
        }

        // The warnings: each handful model shows and goes, and turns wet (red), with its plates (the crank handle's: on the
        // scrubber cook, RoyalKitchenDressing.Cooks.cs).
        static readonly Action<RoyalKitchenDressing> K1Warnings = d =>
        {
            int n = 0;
            for (int r = 1; r <= 3; r++)
                for (int g = 1; g <= 2; g++)
                    foreach (var pic in d.FindAll("RK rack " + r + " handful " + g + " plates"))
                    {
                        var plate = pic.Find("RK plate");
                        if (plate != null && d.FollowPicture(ModelOn(pic, "rk_k1_handful"), plate.GetComponent<Renderer>(), true)) n++;
                    }
            Debug.Log("[왕궁 주방 입히기] K1 경고를 따르는 모델 " + n + "개 (접시 한 움큼 6)");
        };
    }
}
