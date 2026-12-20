using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The loose roasts (왕궁 주방 ⑤, LooseRoasts): five spit racks, two roasts each; one of each two is loose and swings round
    // its spit under whoever stands on its middle, throwing him off - and stays loose for the round. They look the same till
    // one has been tried: a swung one hangs pale side up, a crossed good one shines. So a roast seen swung (or whose rack
    // mate is seen crossed) is no way any more, for everyone who looks (s2 12-19: the map kept it, and the bots stepped on
    // the same swung roast again and again: 97 falls there, 8.6 a bot, five fall_loop rescues).
    public sealed partial class WayMap
    {
        sealed class Roast
        {
            public LooseRoasts Of;
            public int Gap, Lane;
            public readonly List<int> Nodes = new List<int>();
            public readonly List<bool> Base = new List<bool>();   // shut as it was built
            public bool Bad;
        }

        readonly List<Roast> roasts = new List<Roast>();
        double nextRoasts;

        // After the links are made: each roast's nodes (those whose floor is its collider).
        void FindRoasts()
        {
            var fMeat = typeof(LooseRoasts).GetField("meat", Own);
            var of = new Dictionary<Collider, Roast>();
            foreach (var lr in Object.FindObjectsByType<LooseRoasts>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var meat = fMeat?.GetValue(lr) as Collider[];
                if (meat == null) continue;
                for (int gap = 0; gap < lr.Gaps; gap++)
                    for (int lane = 0; lane < 2; lane++)
                    {
                        int k = gap * 2 + lane;
                        if (k < meat.Length && meat[k] != null) of[meat[k]] = new Roast { Of = lr, Gap = gap, Lane = lane };
                    }
            }
            if (of.Count == 0) return;
            for (int n = 0; n < N; n++)
                if (On[n] != null && of.TryGetValue(On[n], out var r)) { r.Nodes.Add(n); r.Base.Add(Shut[n]); }
            int nodes = 0;
            foreach (var r in of.Values)
                if (r.Nodes.Count > 0) { roasts.Add(r); nodes += r.Nodes.Count; }
            if (roasts.Count > 0) BuildText += $" roasts={roasts.Count}/{nodes}";
        }

        // Seen to be the loose one: swung, or its rack mate crossed.
        static bool KnownLoose(Roast r) => r.Of != null && (r.Of.Swung(r.Gap, r.Lane) || r.Of.Crossed(r.Gap, 1 - r.Lane));

        void WatchRoasts(double now)
        {
            if (roasts.Count == 0 || now < nextRoasts) return;
            nextRoasts = now + .2;
            foreach (var r in roasts)
            {
                bool bad = KnownLoose(r);
                if (bad == r.Bad) continue;
                r.Bad = bad;
                for (int i = 0; i < r.Nodes.Count; i++) Shut[r.Nodes[i]] = bad || r.Base[i];
                refield = true;
                refieldAt = 0;
                world.Line("way_roast")?.I("sec", Section).I("rack", r.Gap).I("lane", r.Lane).S("is", bad ? "loose" : "holds").End();
            }
        }
    }
}
