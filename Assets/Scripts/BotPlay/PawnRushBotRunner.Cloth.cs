using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // R1156: over the banquet hall's cloth as it is pulled (TableclothTrick: everybody standing on it, off a plate, is thrown
    // down the hall into the servery; a hand's breadth up nobody is). The ways are chosen clear of it, but whoever waits for
    // a start there, is late or is helped by the planner stood on it: 4 to 7 throws a match, 30-60 s lost by each (six runs of
    // 12-24). So whatever a bot is doing, it hops over that one moment, as people do at the end of the drum roll.
    public sealed partial class PawnRushBotRunner
    {
        const double HopFrom = .28, HopTo = .05;      // s before the pull: a jump is over it (.7 s in the air), and up by then
        List<ClothDanger> cloths;

        void HopOffTheCloth(Bot b, ref PawnInput input)
        {
            if (world == null) return;
            if (cloths == null)
            {
                cloths = new List<ClothDanger>();
                foreach (var d in world.Way != null ? world.Way.Dangers : WayDangers.Build(round, world))
                    if (d is ClothDanger c) cloths.Add(c);
            }
            if (cloths.Count == 0 || b.IsSeat || b.Pawn == null || b.Pawn.Hips == null) return;
            var pawn = b.Pawn;
            if (pawn.State != PawnState.Active || !pawn.Grounded || pawn.Climbing || pawn.OnRope || pawn.BeingHeld) return;
            var feet = pawn.Hips.position - Vector3.up * pawn.standHeight;
            foreach (var c in cloths)
            {
                double left = c.PullIn(ObstacleClock.Now);
                if (left > HopFrom || left < HopTo || !c.Throws(feet)) continue;
                input.jump = true;
                world.Line("cloth_hop")?.S("bot", b.Name).I("sec", c.Section).F("left", (float)left, "0.##").V("pos", pawn.Hips.position).End();
                return;
            }
        }
    }
}
