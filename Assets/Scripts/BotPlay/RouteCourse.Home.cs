using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The way on foot to the pieces from where none begins (R1152, 12-24). Off the banquet hall's trays one lands in the waiters'
    // lane, and on goes only who walks round the counter to its ramp. No record had walked that, no straight line led out of it, and
    // bots stood under the table for 380 s of a match between them; one of twelve never came up again. Anyone sees where he came
    // from: over the still floor, tile by tile, up what a jump gets on, down what one may drop, over a gap a running jump clears, to
    // the piece that is soonest reached and soonest done.
    public sealed partial class RouteCourse
    {
        public enum Tread : byte { Walk, Up, Down, Leap }
        public struct Stride { public Vector3 At; public Tread By; }   // (At: the hips)

        const float Tile = .5f;                       // m
        const float TileStep = .32f, TileJump = .78f, TileDrop = 4f;   // m up at a walk, up with a jump, down
        const int TileLeap = 4;                       // tiles from edge to landing at the most
        const int TilesMost = 9000;                   // tiles looked at in one search
        const float HomePace = 3.2f;                  // m/s
        const float HomeMore = 5f;                    // s further than the first place that it goes on looking for a better one
        const float HomeAway = 1.2f;                  // m: what lies nearer could have been joined where it stands

        internal struct Trod { public Vector3 P; public float G; public int From; public Tread By; public bool Shut; }

        public sealed class WayHome
        {
            internal readonly Dictionary<long, int> Of = new Dictionary<long, int>();
            internal readonly List<Trod> Tiles = new List<Trod>();
            internal readonly List<(float g, int i)> Heap = new List<(float, int)>();
            internal Func<RouteBook.Clip, float> Like;
            internal List<(Vector3 at, float cost)> Shun;   // where it could not get up or over before
            internal float Under;                     // only pieces with fewer seconds left than that (those beyond a hole)
            internal Vector3 Start;
            internal float Best = float.MaxValue, First = -1f;
            internal int End = -1;
            internal Vector3 Goal;
            public int Piece = -1;                    // the piece it leads to
            public bool Done;
            public bool Barren;                       // looked all about (or somebody else just had), and no piece begins anywhere there
            public float Secs => End >= 0 ? Tiles[End].G : -1f;
            public int Looked => Tiles.Count;
            public readonly List<Stride> Way = new List<Stride>();
        }

        // What there is to tread on beside a floor at some height (NaN: nothing, or no room there), kept for the match.
        readonly Dictionary<long, float> treads = new Dictionary<long, float>();
        List<BotEyes.Mover> parted;                   // the section's moving parts (where they go one walks only if there is no other way)
        readonly Dictionary<int, Spot> homeNear = new Dictionary<int, Spot>();

        long TileKey(Vector3 feet, out int ix, out int iz)
        {
            var l = feet - Origin;
            ix = Mathf.RoundToInt(l.x / Tile);
            iz = Mathf.RoundToInt(l.z / Tile);
            return TileKey(ix, iz, l.y);
        }

        static long TileKey(int ix, int iz, float y) => ((long)(ix & 0xFFFFF) << 40) | ((long)(iz & 0xFFFFF) << 20) | (long)(Mathf.RoundToInt(y / Tile) & 0xFFFFF);

        // (with floor that has gone meanwhile left out)
        bool TreadAt(int ix, int iz, float from, out float y) => Trodden(ix, iz, from, out y) && !GoneAt(ix, iz, y);

        // (kept a moment, for all of them: ten bots looking for their way at one place asked for the same squares over and over, and
        // where ten carriages may be on their way each time cost ten times what the frame's room reckons, 12-26)
        const double GoneFor = 2.0;
        readonly Dictionary<long, (bool gone, double at)> goneOf = new Dictionary<long, (bool, double)>();

        bool GoneAt(int ix, int iz, float y)
        {
            double now = ObstacleClock.Now;
            long key = TileKey(ix, iz, y - Origin.y);
            if (goneOf.TryGetValue(key, out var was) && now >= was.at && now < was.at + GoneFor) return was.gone;
            bool gone = Gone(new Vector3(Origin.x + ix * Tile, y, Origin.z + iz * Tile), now);
            goneOf[key] = (gone, now);
            return gone;
        }

        bool Trodden(int ix, int iz, float from, out float y)
        {
            long key = TileKey(ix, iz, from - Origin.y);
            if (!treads.TryGetValue(key, out y))
            {
                Spend(2);
                float x = Origin.x + ix * Tile, z = Origin.z + iz * Tile;
                bool on = eyes.SolidFloor(x, z, from + TileJump + .2f, from - TileDrop, out y, out float flat, out _) && flat > .7f && !eyes.RoomlessAt(new Vector3(x, y, z));
                treads[key] = y = on ? y : float.NaN;
            }
            return !float.IsNaN(y) && y - from <= TileJump;
        }

        // Floor that was there and is not any more: a struck lever over the clock tower's bells, a square that has given way. What the
        // eyes know of the floor they know from the first look at it (one of twelve went back to its way over where a lever had been,
        // into the net under it, 17 times in 80 s, 12-25).
        static readonly double[] goneAt = { 0.0, 1.7, 4.1 };   // s from now that it is looked at: what comes and goes is not gone

        bool Vanished(Vector3 feet)
        {
            foreach (var s in glass)
                if ((s.State == 2 || !s.Known && s.Box != null && !(s.Box.enabled && s.Box.gameObject.activeInHierarchy)) && s.Over.Contains(feet)) return true;
            return false;
        }

        bool Gone(Vector3 feet, double t)
        {
            if (Vanished(feet)) return true;
            var list = AreaAt(feet + Vector3.up * Book.Stand).Threats;
            if (list.Count == 0) return false;
            spot.Marks = 0;
            bool gone = true;
            foreach (double s in goneAt) if (!Threat(list, false, feet, t + s)) { gone = false; break; }
            Spend(1 + spot.Marks / 2);                 // (a volume takes about half as long as a look)
            return gone;
        }

        // Is there such a place between two that lie in a straight line over still floor?
        public bool Parted(Vector3 fromHips, Vector3 toHips, double t)
        {
            var d = toHips - fromHips;
            int n = Mathf.Max(1, Mathf.CeilToInt(new Vector2(d.x, d.z).magnitude / .4f));
            for (int i = 1; i <= n; i++) if (Gone(fromHips + d * (i / (float)n) - Vector3.up * Book.Stand, t)) return true;
            return false;
        }

        // (nothing solid between two places a running jump goes from and to)
        bool LeapClear(Vector3 a, Vector3 b)
        {
            Spend(2);
            var d = b - a;
            float len = d.magnitude;
            int hits = Physics.SphereCastNonAlloc(a + Vector3.up * 1.1f, .24f, d / len, between, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (between[i].rigidbody == null && between[i].collider.GetComponentInParent<ChessFight.RagdollLab.RagdollPawn>() == null) return false;
            return true;
        }

        // Squares from which somebody found nothing just now: whoever stands on one of them need not look as well.
        const double BarrenFor = 8.0;
        const int BarrenLeast = 40;                   // squares: with fewer it is shut in, or stands on what is no floor (water, a back)
        readonly HashSet<long> barren = new HashSet<long>();
        double barrenAt = double.NegativeInfinity;

        // (under: only to a piece with fewer seconds left than that)
        public WayHome Homewards(Vector3 hips, Func<RouteBook.Clip, float> like, List<(Vector3 at, float cost)> shun, float under = float.MaxValue)
        {
            var w = new WayHome { Start = hips, Like = like, Shun = shun, Under = under };
            var feet = hips - Vector3.up * Book.Stand;
            long key = TileKey(feet, out _, out _);
            double now = ObstacleClock.Now;
            if (under > 9000f && now >= barrenAt && now < barrenAt + BarrenFor && barren.Contains(key)) { w.Done = w.Barren = true; return w; }
            w.Of[key] = 0;
            w.Tiles.Add(new Trod { P = feet, From = -1 });
            Push(w, 0f, 0);
            return w;
        }

        static readonly int[] StepX = { 1, 0, -1, 0, 1, -1, -1, 1 }, StepZ = { 0, 1, 0, -1, 1, 1, -1, -1 };
        readonly bool[] trod = new bool[8];
        readonly float[] trodY = new float[8];

        // Squares gone through in one frame, by all bots' searches. (R1216: over ground somebody had searched before every square is
        // known and none cost the frame's room anything, so a search went through all its thousands at once: 22 - 37 ms in one frame.)
        const int FrameSquares = 1200;
        static int squaresFrame = -1, squares;

        static bool Squares()
        {
            if (squaresFrame != Time.frameCount) { squaresFrame = Time.frameCount; squares = (int)(FrameSquares * FrameShare); }
            return squares > 0;
        }

        // Some more of the search, within the frame's room. Done: Way is what was found (empty: nothing).
        public void Seek(WayHome w)
        {
            if (parted == null)
            {
                parted = new List<BotEyes.Mover>();
                foreach (var m in eyes.Movers) if (m.Section == Section && !m.Dead && m.HasSwept && m.Shapes.Length > 0) parted.Add(m);
            }
            while (!w.Done && Room() && Squares())
            {
                if (w.Heap.Count == 0 || w.Tiles.Count > TilesMost) { Finish(w); return; }
                var (g, i) = Pop(w);
                var t = w.Tiles[i];
                if (t.Shut) continue;
                t.Shut = true;
                w.Tiles[i] = t;
                if (g >= w.Best || w.First >= 0f && g > w.First + HomeMore) { Finish(w); return; }
                squares--;
                var hips = t.P + Vector3.up * Book.Stand;
                if ((hips - w.Start).sqrMagnitude > HomeAway * HomeAway)
                {
                    Round(hips, .7f, homeNear);
                    foreach (var s in homeNear.Values)
                    {
                        var c = Book.Clips[s.Clip];
                        float rest = (c.R.Length - 1 - s.Row) * RouteBook.Step + ToGo(c);
                        if (rest > 9000f || rest >= w.Under || Out(c)) continue;
                        float all = g + rest + w.Like(c);
                        if (all >= w.Best) continue;
                        w.Best = all;
                        w.End = i;
                        w.Goal = Origin + c.R[s.Row].P;
                        w.Piece = c.Index;
                        if (w.First < 0f) w.First = g;
                    }
                }
                int ix, iz;
                TileKey(t.P, out ix, out iz);
                int sides = 0;
                for (int k = 0; k < 8; k++)
                {
                    trod[k] = TreadAt(ix + StepX[k], iz + StepZ[k], t.P.y, out trodY[k]);
                    if (k < 4 && (!trod[k] || trodY[k] < t.P.y - 1f)) sides++;
                }
                for (int k = 0; k < 8; k++)
                {
                    float len = k < 4 ? Tile : Tile * 1.414f;
                    if (!trod[k])
                    {
                        if (k < 4) Leaps(w, i, ix, iz, k, g);
                        continue;
                    }
                    // (round a corner, not over it)
                    if (k >= 4 && !(Level(k - 4, t.P.y) && Level((k - 3) % 4, t.P.y))) continue;
                    var q = new Vector3(Origin.x + (ix + StepX[k]) * Tile, trodY[k], Origin.z + (iz + StepZ[k]) * Tile);
                    float up = q.y - t.P.y;
                    var by = up > TileStep ? Tread.Up : up < -TileStep * 1.6f ? Tread.Down : Tread.Walk;
                    if (k >= 4 && by != Tread.Walk) continue;
                    if (Fenced(hips, q + Vector3.up * Book.Stand)) continue;
                    float cost = len / HomePace * (1f + .35f * sides) + (by == Tread.Up ? .5f : by == Tread.Down ? .35f : 0f);
                    if (eyes.InZone(parted, q, .3f, BotEyes.BodyHeight, null, out _)) cost += len / HomePace;
                    Reach(w, q, g + cost, i, by);
                }
            }
        }

        // On floor that stays where it is, not in water and on nobody's back.
        bool StillFloor(Vector3 feet) => eyes.SolidFloor(feet.x, feet.z, feet.y + .5f, feet.y - .4f, out _, out float flat, out _) && flat > .7f;

        bool Level(int k, float y) => trod[k] && Mathf.Abs(trodY[k] - y) <= TileStep;

        void Leaps(WayHome w, int i, int ix, int iz, int k, float g)
        {
            // (a run-up behind it)
            int back = (k + 2) % 4;
            var p = w.Tiles[i].P;
            if (!Level(back, p.y)) return;
            for (int n = 2; n <= TileLeap; n++)
            {
                if (!TreadAt(ix + StepX[k] * n, iz + StepZ[k] * n, p.y, out float y)) continue;
                if (y > p.y + .25f || y < p.y - 2f) return;
                var q = new Vector3(Origin.x + (ix + StepX[k] * n) * Tile, y, Origin.z + (iz + StepZ[k] * n) * Tile);
                if (LeapClear(p, q)) Reach(w, q, g + n * Tile / HomePace + .9f, i, Tread.Leap);
                return;
            }
        }

        void Reach(WayHome w, Vector3 q, float g, int from, Tread by)
        {
            foreach (var x in w.Shun) if ((x.at - q - Vector3.up * Book.Stand).sqrMagnitude < .5f) g += x.cost;
            long key = TileKey(q, out _, out _);
            if (w.Of.TryGetValue(key, out int had))
            {
                var t = w.Tiles[had];
                if (t.Shut || t.G <= g) return;
                t.G = g;
                t.From = from;
                t.By = by;
                t.P = q;
                w.Tiles[had] = t;
                Push(w, g, had);
                return;
            }
            w.Of[key] = w.Tiles.Count;
            w.Tiles.Add(new Trod { P = q, G = g, From = from, By = by });
            Push(w, g, w.Tiles.Count - 1);
        }

        // -botRouteWhy: why the first square led on to none beside it.
        public string WhyNone(Vector3 hips)
        {
            var feet = hips - Vector3.up * Book.Stand;
            TileKey(feet, out int ix, out int iz);
            var o = new System.Text.StringBuilder();
            for (int k = 0; k < 8; k++)
            {
                int jx = ix + StepX[k], jz = iz + StepZ[k];
                float x = Origin.x + jx * Tile, z = Origin.z + jz * Tile;
                bool on = eyes.SolidFloor(x, z, feet.y + TileJump + .2f, feet.y - TileDrop, out float y, out float flat, out var by);
                o.Append(k == 0 ? "" : "; ").Append(by == null ? "nothing" : by.name).Append(' ').Append((y - feet.y).ToString("0.00"));
                if (!on) o.Append(by == null ? "" : " water");
                else if (flat <= .7f) o.Append(" steep");
                else if (eyes.RoomlessAt(new Vector3(x, y, z))) o.Append(" no room");
                else if (y - feet.y > TileJump) o.Append(" high");
                else if (GoneAt(jx, jz, y)) o.Append(" gone");
                else if (Fenced(hips, new Vector3(x, y, z) + Vector3.up * Book.Stand)) o.Append(" fenced");
                else o.Append(" open");
            }
            return o.ToString();
        }

        void Finish(WayHome w)
        {
            w.Done = true;
            w.Heap.Clear();
            if (w.End < 0 && w.Under > 9000f && (w.Tiles.Count >= BarrenLeast || StillFloor(w.Start - Vector3.up * Book.Stand)))
            {
                w.Barren = true;
                double now = ObstacleClock.Now;
                if (now < barrenAt || now > barrenAt + BarrenFor) barren.Clear();
                foreach (long k in w.Of.Keys) barren.Add(k);
                barrenAt = now;
            }
            w.Of.Clear();
            if (w.End < 0) return;
            var up = Vector3.up * Book.Stand;
            for (int i = w.End; i > 0; i = w.Tiles[i].From) w.Way.Add(new Stride { At = w.Tiles[i].P + up, By = w.Tiles[i].By });
            w.Way.Reverse();
            w.Way.Add(new Stride { At = w.Goal, By = Tread.Walk });
        }

        static void Push(WayHome w, float g, int i) => Push(w.Heap, g, i);

        internal static void Push(List<(float g, int i)> h, float g, int i)
        {
            h.Add((g, i));
            int k = h.Count - 1;
            while (k > 0)
            {
                int up = (k - 1) / 2;
                if (h[up].g <= h[k].g) break;
                (h[up], h[k]) = (h[k], h[up]);
                k = up;
            }
        }

        static (float g, int i) Pop(WayHome w) => Pop(w.Heap);

        internal static (float g, int i) Pop(List<(float g, int i)> h)
        {
            var top = h[0];
            int last = h.Count - 1;
            h[0] = h[last];
            h.RemoveAt(last);
            int k = 0;
            while (true)
            {
                int a = 2 * k + 1, b = a + 1, least = k;
                if (a < h.Count && h[a].g < h[least].g) least = a;
                if (b < h.Count && h[b].g < h[least].g) least = b;
                if (least == k) return top;
                (h[least], h[k]) = (h[k], h[least]);
                k = least;
            }
        }
    }
}
