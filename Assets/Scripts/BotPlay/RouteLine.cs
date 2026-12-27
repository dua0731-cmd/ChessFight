using System;
using System.Collections.Generic;

namespace ChessFight.BotPlay
{
    // Who waits at a device of a course, the first come first, and who has one of the places one goes on from (RoutePilot.Devices.cs).
    // One that has not asked for its place for a while (down, thrown off, taken away) is out of it.
    public sealed class RouteLine
    {
        const double Gone = .7;
        readonly List<RoutePilot> who = new List<RoutePilot>();
        readonly List<double> seen = new List<double>();
        public readonly RoutePilot[] Spots;

        public RouteLine(int spots) => Spots = new RoutePilot[spots];

        public int Count => who.Count;

        // Its place in the line (0: the first), the last one if it only comes now. Those with a spot are in it as well.
        public int At(RoutePilot p, double T)
        {
            for (int i = who.Count - 1; i >= 0; i--) if (who[i] != p && (T - seen[i] > Gone || T < seen[i])) Leave(who[i]);
            int n = who.IndexOf(p);
            if (n >= 0) { seen[n] = T; return n; }
            who.Add(p);
            seen.Add(T);
            return who.Count - 1;
        }

        public int SpotOf(RoutePilot p) => Array.IndexOf(Spots, p);

        public void Leave(RoutePilot p)
        {
            int n = who.IndexOf(p);
            if (n >= 0) { who.RemoveAt(n); seen.RemoveAt(n); }
            n = SpotOf(p);
            if (n >= 0) Spots[n] = null;
        }
    }
}
