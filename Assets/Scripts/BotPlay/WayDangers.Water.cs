using System;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // GardenGeyser: the column over its grate while the jet stands (its own hit: a capsule of its radius up to 2.2 m, but for
    // the jet's last quarter second). Eight of them fire one after another, the same rhythm for ever.
    public sealed partial class GeyserDanger : KindDanger
    {
        readonly GardenGeyser geyser;
        readonly float radius;
        readonly double on, off, cycle, shift;

        public GeyserDanger(GardenGeyser g) : base(g)
        {
            geyser = g;
            radius = g.Radius;
            cycle = RoyalWaterGardenRules.GeyserCycle;
            shift = g.Order * RoyalWaterGardenRules.GeyserStep;
            on = RoyalWaterGardenRules.GeyserWarn;
            off = on + RoyalWaterGardenRules.GeyserJet - .25 + Time.fixedDeltaTime;
            Box = WayDangers.Around(g.transform.position + Vector3.up, radius + 2f);
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            double c = (t - half - shift) % cycle;
            if (c < 0) c += cycle;
            if (c + 2.0 * half >= on && c < off || c + 2.0 * half >= cycle + on) into.Disc(geyser.transform.position, radius, 2.2f, .8f, false);
        }
    }
}
