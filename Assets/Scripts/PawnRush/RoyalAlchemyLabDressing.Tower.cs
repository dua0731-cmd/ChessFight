using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The two furnace towers (R1122, 2026-12-29; al_tower.py): west with its silver plate, east with the sand bed, its sand and silver parts in gold (12-29, the quarters), the three copper pots, the
    // fire wall, the cooling worm and the landing at its foot. The pots' lids ride PotStill's rattle. Their chimneys' feet stand out of
    // the grey flues (west 1 m, east half a metre): they are solid here, so nobody walks into what is seen.
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Hang[] Tower =
        {
            new Hang { zone = "Tower", model = "AL_TowerWest", covers = new[] { "AL west athanor" } },
            new Hang { zone = "Tower", model = "AL_TowerEast", swap = "AL_SilverSheet>AL_GoldSheet,AL_RedSand>AL_GoldSand", covers = new[] { "AL east athanor", "AL east athanor cooling worm" }, off = new[] { "AL cooling worm coil" } },
            new Hang { zone = "Tower", off = new[] { "AL pot still *", "AL pot lid" } },
        };

        static readonly Action<RoyalAlchemyLabDressing> TowerMoves = d =>
        {
            for (int k = 0; k < RoyalAlchemyLabBuilder.PotsDeg.Length; k++)
                foreach (var pivot in d.All("AL pot lid " + (k + 1)))
                {
                    var rattle = pivot.Find("AL pot lid rattle");
                    if (rattle == null || !d.Placed.TryGetValue("PotLid" + (k + 1), out var lid)) continue;
                    rattle.localPosition = Vector3.zero;
                    lid.SetParent(rattle, true);
                }
            void Foot(string model, Vector2 tower, float top, float radius, float high)
            {
                if (!d.Models.Exists(m => m.name == model + " (model)")) return;
                var foot = YardKit.Cylinder(d.Frame, "AL flue foot", new Vector3(tower.x, top + high * .5f, tower.y), Vector3.up, 2f * radius, high, YardKit.Iron, YardKit.Solid.NoClimb);
                foreach (var r in foot.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
            Foot("AL_TowerWest", RoyalAlchemyLabBuilder.WestT, RoyalAlchemyLabBuilder.L1, 3.18f, 1f);
            Foot("AL_TowerEast", RoyalAlchemyLabBuilder.EastT, RoyalAlchemyLabBuilder.L3, 2.74f, .6f);
        };
    }
}
