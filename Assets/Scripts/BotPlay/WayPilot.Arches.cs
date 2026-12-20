using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // In a sabre arch whose back pair is still crossed (WayMap.ArchWait): stand still in its middle - the arch tells only
    // somebody wholly in it for 0.25 s, and a jump at the pair (the pilot's answer to a wall) takes him out of it again.
    // The honour arch then opens and the way goes on; the inspection holds him and pushes him back, and the map shuts it.
    public sealed partial class WayPilot
    {
        int archAt = -1;
        double archSince;
        public int ArchWaits;

        bool ArchHold(ref PawnInput input, double T)
        {
            if (!map.ArchWait(feet, out var stand, out int which)) { archAt = -1; return false; }
            if (which != archAt)
            {
                archAt = which;
                archSince = T;
                ArchWaits++;
                world.Line("way_arch_wait")?.S("bot", name).I("sec", section).I("arch", which).V("pos", feet).End();
            }
            if (T - archSince > 6.0) return false;   // (something else holds it: the way's own steps again)
            GoTo(ref input, stand, WayMap.RunTop * .4f, false);
            input.sprint = false;
            input.jump = false;
            return true;
        }
    }
}
