using System.Collections.Generic;

namespace ChessFight.BotPlay
{
    // A link taken again and again: it "lands" each time (way_land ok) but the bot is soon back where it left from, so
    // nothing counts it as failed and the plan keeps asking for it. s8 war room i0, the turning stair of the lower floor:
    // "up" leaps to (+-14.13, 10.1, 420.13) 6 - 24 times a bot in 40 s and 4 no_progress rescues there (a step that turns
    // under the landing). The fourth start of one link within 30 s counts as its failure (WayMap.LinkFailed: priced up,
    // the field worked out again), and every third after that.
    // R6 (s9 12-19): the banquet's rope links were "started" three times in 0.1 s while a bot waited for the beat (the
    // plan searched again onto the same link) and got way_link_loop at the take spot. A start within 1.5 s of the last one
    // is that, not another try, and a link timed to a beat (a rope, a ride) is not counted at all.
    public sealed partial class WayPilot
    {
        readonly Dictionary<int, List<double>> linkStarts = new Dictionary<int, List<double>>();
        public int LinkLoops;

        void LinkRepeat(int l, double T)
        {
            if (l < 0 || l >= map.L) return;
            var how = (WayMap.How)map.LHow[l];
            if (how == WayMap.How.Rope || how == WayMap.How.Ride) return;
            if (!linkStarts.TryGetValue(l, out var at)) linkStarts[l] = at = new List<double>(8);
            at.RemoveAll(x => T - x > 30.0 || x > T + 1.0);
            if (at.Count > 0 && T - at[at.Count - 1] < 1.5) return;
            at.Add(T);
            if (at.Count < 4 || (at.Count - 4) % 3 != 0) return;
            LinkLoops++;
            map.LinkFailed(l);
            world.Line("way_link_loop")?.S("bot", name).I("sec", section).I("link", l).I("starts", at.Count).S("how", how.ToString())
                 .V("pos", feet).V("to", map.P[map.LB[l]]).End();
        }
    }
}
