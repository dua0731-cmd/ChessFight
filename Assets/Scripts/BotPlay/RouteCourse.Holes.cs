using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // A course that was changed after its pieces were made (R1152, 12-26). Where the carriage yard has its log pond and its stamping
    // gateways since R1175 no piece goes through, and with that no chain of pieces reached the exit from anywhere before them: all
    // of the course up to there was as good as without prepared ways, and every bot looked for its way home from the start line on
    // (10 to 13 ms of a host's frame at the team's match of 12-26, 35 frames a second). The pieces up to such a hole are gone by
    // like any others now. From its near bank a bot walks over if there is floor all the way (RouteCourse.Home.cs); where there is
    // none the planner's own map has it as far as the pieces beyond (WayPilot.Route.cs), and that map is made ahead.
    public sealed partial class RouteCourse
    {
        const int HolesMost = 12;
        const float HoleEven = 4f;                     // m wider than the narrowest place that is still the same hole's bank
        const float HoleUp = 3f;                       // m of way that a metre up is worth
        const float HoleAfloat = 6f;                   // and an end on a part that moves

        bool[] banks;                                  // the pieces that end at a hole's near bank (null: this book has no hole)

        public bool Holed => banks != null;
        public bool HoleAfter(Clip c) => banks != null && banks[c.Index];
        // The seconds left to the exit that a piece on the far side of the hole after this one has fewer than.
        public float Beyond(Clip c) => toGo[c.Index] - Hole * .5f;

        // The piece whose end at a hole's near bank this place is at (null: at none). One that came there without a piece, or was
        // shoved about, has nowhere else to go on to either: ten of twelve went to and fro there between two pieces that both led
        // to that bank, for minutes (12-26).
        const float BankNear = 2.5f;

        public Clip BankAt(Vector3 at, double T)
        {
            if (banks == null) return null;
            Clip best = null;
            float least = BankNear;
            foreach (var c in Book.Clips)
            {
                if (!banks[c.Index] || Out(c)) continue;
                var d = Place(c, c.R.Length - 1, T) - at;
                if (Mathf.Abs(d.y) > 1f) continue;
                d.y = 0f;
                float far = d.magnitude;
                if (far < least) { least = far; best = c; }
            }
            return best;
        }

        // From the exit back: the ends that lead nowhere and lie nearest to a piece that does lead there are the hole's near bank,
        // and count as going on over it for Hole seconds more; and so on till the course's beginning is joined to its end.
        void Span()
        {
            var all = Book.Clips;
            double now = ObstacleClock.Now;
            var ends = new List<(int from, int to, float gap)>();
            for (int n = 0; n < HolesMost && !Enters(); n++)
            {
                ends.Clear();
                float least = float.MaxValue;
                foreach (var e in all)
                {
                    if (e.Goal || toGo[e.Index] < None) continue;
                    int last = e.R.Length - 1;
                    var end = Place(e, last, now) - Origin;
                    float gap = float.MaxValue;
                    int to = -1;
                    foreach (var f in all)
                    {
                        if (toGo[f.Index] >= None) continue;
                        var d = f.R[0].P - end;
                        float g = new Vector2(d.x, d.z).magnitude + HoleUp * Mathf.Max(0f, d.y);
                        if (g < gap) { gap = g; to = f.Index; }
                    }
                    if (to < 0) continue;
                    if (e.R[last].Kind != On.Ground) gap += HoleAfloat;
                    ends.Add((e.Index, to, gap));
                    least = Mathf.Min(least, gap);
                }
                if (ends.Count == 0) return;
                if (banks == null) banks = new bool[all.Length];
                foreach (var (from, to, gap) in ends)
                {
                    if (gap > least + HoleEven) continue;
                    banks[from] = true;
                    (into[to] = into[to] ?? new List<(int, float)>()).Add((from, Hole + gap / HomePace));
                    world.Line("route_gap")?.I("sec", Section).I("piece", from).I("to", to).F("gap", gap, "0.#").V("at", Place(all[from], all[from].R.Length - 1, now) - Origin).End();
                }
                Reckon(Hole);
            }
        }
    }
}
