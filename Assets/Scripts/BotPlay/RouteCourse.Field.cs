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
        readonly Dictionary<long, Passed[]> passed = new Dictionary<long, Passed[]>();   // of a square metre the quickest on each floor
        static readonly Passed[] nobody = new Passed[0];
        static readonly List<Passed> passing = new List<Passed>();

        void PassedAnew() => passed.Clear();

        Passed[] PassedAt(int ix, int iz)
        {
            long key = ((long)ix << 32) ^ (uint)iz;
            if (passed.TryGetValue(key, out var had)) return had;
            if (passedBy == null)
            {
                passedBy = new Dictionary<long, List<Spot>>();
                foreach (var c in Book.Clips)
                {
                    if (asks[c.Index].Out) continue;
                    for (int r = 0; r < c.R.Length; r += PassedEvery)
                    {
                        if (!c.R[r].Stands || c.R[r].Kind != On.Ground) continue;
                        long at = Cell(c.R[r].P.x, c.R[r].P.z);
                        if (!passedBy.TryGetValue(at, out var list)) passedBy[at] = list = new List<Spot>();
                        list.Add(new Spot { Clip = c.Index, Row = r });
                    }
                }
            }
            var all = nobody;
            if (passedBy.TryGetValue(key, out var here))
            {
                passing.Clear();
                foreach (var s in here)
                {
                    var c = Book.Clips[s.Clip];
                    float left = toGo[c.Index] + (c.R.Length - 1 - s.Row) * RouteBook.Step;
                    if (left >= 9000f) continue;
                    var p = c.R[s.Row].P;
                    int i = passing.FindIndex(x => Mathf.Abs(x.P.y - p.y) < PassedTall);
                    if (i < 0) passing.Add(new Passed { P = p, Left = left });
                    else if (left < passing[i].Left) passing[i] = new Passed { P = p, Left = left };
                }
                if (passing.Count > 0) all = passing.ToArray();
            }
            passed[key] = all;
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
