using System.Collections.Generic;
using UnityEngine;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // How far it is from anywhere (R1152, 12-25). Every look of every piece has its seconds to the end of the course: what is left of its
    // piece and what the best chain of pieces takes from there. The least of those about a place tells how much of the way a step or a
    // flight to there saves, wherever a bot is and whichever piece it is on.
    public sealed partial class RouteCourse
    {
        struct Passed { public Vector3 P; public float Left; }
        const float PassedTall = .7f, PassedPace = 3.3f;   // m of height that make two floors; m/s to the place itself
        const int PassedEvery = 3;                    // looks from one that is kept to the next
        Dictionary<long, List<Spot>> passedBy;        // every place of the still floor people came by, moving or not
        readonly Dictionary<long, (Passed[] All, int Made)> passed = new Dictionary<long, (Passed[], int)>();   // of a square metre the quickest on each floor
        const int PassedKeeps = 3;                    // reckonings of the ways to the end (2 s apart at the least) that a square's is good for
        int passedNow;
        static readonly Passed[] nobody = new Passed[0];
        static readonly List<Passed> passing = new List<Passed>();

        void PassedAnew()
        {
            passedNow++;
            if (passedBy != null) return;             // (made with the course, while everything is being made: 10 ms)
            passedBy = new Dictionary<long, List<Spot>>();
            foreach (var c in Book.Clips)
            {
                if (asks[c.Index].Out) continue;
                for (int r = 0; r < c.R.Length; r += PassedEvery)
                {
                    if (!c.R[r].Stands || c.R[r].Kind != On.Ground) continue;
                    long at = Cell(c.R[r].P.x, c.R[r].P.z);
                    if (!passedBy.TryGetValue(at, out var list)) passedBy[at] = list = new List<Spot>();
                    // (of one coming by the last look there: the least is left from it)
                    int n = list.Count - 1;
                    if (n >= 0 && list[n].Clip == c.Index && Mathf.Abs(c.R[list[n].Row].P.y - c.R[r].P.y) < PassedTall) list[n] = new Spot { Clip = c.Index, Row = r };
                    else list.Add(new Spot { Clip = c.Index, Row = r });
                }
            }
        }

        Passed[] PassedAt(int ix, int iz)
        {
            long key = ((long)ix << 32) ^ (uint)iz;
            bool had = passed.TryGetValue(key, out var was);
            if (had && passedNow - was.Made < PassedKeeps) return was.All;
            passing.Clear();
            if (passedBy != null && passedBy.TryGetValue(key, out var here))
                foreach (var s in here)
                {
                    var c = Book.Clips[s.Clip];
                    float left = toGo[c.Index] + (c.R.Length - 1 - s.Row) * RouteBook.Step;
                    if (left >= 9000f) continue;
                    var p = c.R[s.Row].P;
                    int i = 0;
                    while (i < passing.Count && Mathf.Abs(passing[i].P.y - p.y) >= PassedTall) i++;
                    if (i == passing.Count) passing.Add(new Passed { P = p, Left = left });
                    else if (left < passing[i].Left) passing[i] = new Passed { P = p, Left = left };
                }
            var all = had && was.All.Length == passing.Count ? was.All : passing.Count == 0 ? nobody : new Passed[passing.Count];
            for (int i = 0; i < all.Length; i++) all[i] = passing[i];
            passed[key] = (all, passedNow);
            return all;
        }

        // The seconds from there to the end, as quick as anybody was from about there (9999: nobody came by within a metre or two).
        public float LeftFrom(Vector3 hips)
        {
            var p = hips - Origin;
            int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.z);
            float least = 9999f;
            for (int ix = cx - 1; ix <= cx + 1; ix++)
                for (int iz = cz - 1; iz <= cz + 1; iz++)
                    foreach (var o in PassedAt(ix, iz))
                    {
                        var q = o.P - p;
                        if (Mathf.Abs(q.y) < PassedTall) least = Mathf.Min(least, o.Left + new Vector2(q.x, q.z).magnitude / PassedPace);
                    }
            return least;
        }
    }
}
