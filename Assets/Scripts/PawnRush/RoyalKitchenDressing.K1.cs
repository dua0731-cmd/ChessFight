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
                       blank = new[] { "RK plate", "RK shard" } },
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
            // 12-19 (the racks' new staging, rk_k1_hoist.py): a plate model on every plate that moves (each handful's ten, in
            // the gap or the basket, and the ten that fell from it); each place's wire basket and rope (row 1's hook), each
            // row's hoist beam with its pulleys
            list.Add(new Hang { zone = K1, model = "rk_k1_plate", on = "RK moving plate" });
            // ... and the five pieces each falling plate breaks into on the scullery's flagstones (12-19: "최종 밑은 깨지게 해줘")
            for (int v = 1; v <= RoyalKitchenTimes.ShardSets; v++)
                for (int j = 1; j <= RoyalKitchenTimes.Shards; j++)
                    list.Add(new Hang { zone = K1, model = "rk_k1_shard_" + v + "_" + j, on = "RK plate shard " + v + " " + j });
            for (int r = 1; r <= 3; r++)
            {
                list.Add(new Hang { zone = K1, model = "rk_k1_hoist_" + r, on = "RK rack " + r + " hoist", covers = new[] { "RK hoist *" } });
                for (int g = 1; g <= 2; g++)
                {
                    list.Add(new Hang { zone = K1, model = "rk_k1_basket", on = "RK rack " + r + " basket " + g, covers = new[] { "RK basket *" } });
                    list.Add(new Hang { zone = K1, model = "rk_k1_rope", on = "RK rack " + r + " rope " + g, covers = new[] { "RK rope *" } });
                    list.Add(new Hang { zone = K1, model = "rk_k1_sheave", on = "RK rack " + r + " sheave " + g });   // 12-20
                    if (r == 1)
                        list.Add(new Hang { zone = K1, model = "rk_k1_hook", on = "RK rack 1 hook " + g, covers = new[] { "RK hook *" } });
                }
            }
            return list.ToArray();
        }

        // The warnings: each moving plate's model shows and goes, and turns wet (red), with its grey disc (the crank
        // handle's: on the scrubber cook, RoyalKitchenDressing.Cooks.cs).
        static readonly Action<RoyalKitchenDressing> K1Warnings = d =>
        {
            int n = 0;
            foreach (var holder in d.FindAll("RK moving plate"))
            {
                var plate = holder.Find("RK plate");
                if (plate != null && d.FollowPicture(ModelOn(holder, "rk_k1_plate"), plate.GetComponent<Renderer>(), true)) n++;
            }
            int c = 0;
            for (int v = 1; v <= RoyalKitchenTimes.ShardSets; v++)
                for (int j = 1; j <= RoyalKitchenTimes.Shards; j++)
                    foreach (var shard in d.FindAll("RK plate shard " + v + " " + j))
                    {
                        var chip = shard.Find("RK shard");
                        if (chip != null && d.FollowPicture(ModelOn(shard, "rk_k1_shard_" + v + "_" + j), chip.GetComponent<Renderer>(), true)) c++;
                    }
            Debug.Log("[왕궁 주방 입히기] K1 경고를 따르는 모델 " + n + "개 (움직이는 접시 120) · 접시 조각 " + c + "개 (480)");
        };
    }
}
