using ChessFight.Network;

namespace ChessFight.BotPlay
{
    // No hop onto the very rim of a wider floor (R6, s9 12-19, 왕실 천문대's handle lines). A jump's landing (Over) was the
    // nearest spot along the jump's line with a price for its edge, so where that line ran along a floor's side, or ended at
    // the side, the landing was a rim node: on the Big Dipper's 3 m constellation lines the bots hopped 0.6 - 0.9 m along
    // the line's side and came down 0.01 - 0.03 m from it (from 1.44 to 1.47 of a 1.5 m half width), and 8 of the 16
    // jumps from line to line went over the side ("fell"). A hop (jump, up, sprint - not a drop off an edge or a dive,
    // which land where they land) no longer comes down on a rim node beside a node 0.3 m or more from the edge: the floor
    // is wider there, and a landing further in is found by the same line or another. A beam with nothing but rim nodes
    // (under 0.75 m across) is landed on as before. Counted in the map's build text: rim_hops=<landings refused>.
    public sealed partial class WayMap
    {
        // -botWayRimHop turns the rule on (s10: it cut the stair hall's jumps - no_way 332 lost lines).
        static readonly bool RimHopOn = System.Array.IndexOf(BuildKind.TestArguments, "-botWayRimHop") >= 0;

        int rimHops;

        bool RimHop(int n)
        {
            if (Edge[n] >= .2f) return false;
            for (int d = 0; d < 8; d++)
            {
                int j = Nb[n * 8 + d];
                if (j >= 0 && !Shut[j] && Edge[j] >= .3f) { rimHops++; return true; }
            }
            return false;
        }

        void RimHopsNote()
        {
            if (rimHops > 0) BuildText += $" rim_hops={rimHops}";
            rimHops = 0;
        }
    }
}
