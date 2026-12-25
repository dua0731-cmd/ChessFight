using System.Collections.Generic;
using UnityEngine;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // Round what comes, over open floor (R1152, 12-25). A time of its own along a person's line (RoutePilot.Own.cs) is no help against
    // what comes down that line: a pawn statue rolling down the grand staircase is 1.6 m high and as wide as its lane, and whoever
    // stops for it, goes back or jumps is under it all the same. Bots took 30 to 40 s for the first stairs, of a person's 17 to 22:
    // they stood at a start till the lane was free, or were rolled down to the foot again. Anybody there sees it seconds before and
    // is in the next lane by then. So a bot looks for a way over the floor's half-metre squares and through the seconds to come, to
    // where the person's line goes on, and runs along that.
    public sealed partial class RoutePilot
    {
        const float WeaveFar = 9f, WeaveLeast = 1.6f; // m on along the person's line that it looks for its way to, and the least
        const float WeaveWide = 2.5f;                 // m beside that line that will do to go on from
        const float WeaveSoon = 6f;                   // s that it takes at the most
        const float WeaveWait = .15f;                 // s of one wait
        const float WeaveEdge = .08f, WeaveTurn = .02f, WeaveJump = .15f;   // s that a side without floor, a turn and a jump count for
        const float WeaveLeft = 1.25f;                // (more than the least it can take counts what is left: sooner found)
        const int WeaveMost = 180, WeaveTries = 900;  // squares it looks on from; those it asks about for that
        const double WeaveAgain = .4;                 // s from one such look to the next
        const float WeaveGain = .35f;                 // s it has to be there sooner than along the line itself
        static readonly int[] weaveX = { 1, 1, 0, -1, -1, -1, 0, 1 }, weaveZ = { 0, 1, 1, 1, 0, -1, -1, -1 };

        struct WeaveNode { public int X, Z, Up; public float Y, T; public sbyte By; public bool Jump; }   // (By: the side it came by, -1: it stood)
        readonly List<WeaveNode> weave = new List<WeaveNode>();
        readonly List<(float g, int i)> weaveHeap = new List<(float, int)>();
        readonly HashSet<long> weaveSeen = new HashSet<long>();
        readonly List<Vector3> weaveWay = new List<Vector3>();
        readonly List<float> weaveAt = new List<float>();
        readonly bool[] weaveOn = new bool[8];
        readonly float[] weaveY = new float[8];
        static int weaveFrame = -1;                   // (one bot a frame)
        double weaveNext;
        bool weaveJumps;                              // the way that was found has a jump in it
        public int Weaves;

        // When it is at that look by a way of its own, which goes into `line` with the rest of the person's line behind it (infinite:
        // there is none).
        double Weave(double T, int near, int till, OwnLine line)
        {
            if (weaveFrame == Time.frameCount || !RouteCourse.Room()) return double.PositiveInfinity;
            weaveFrame = Time.frameCount;
            int to = near;
            float len = 0f;
            Vector3 goal = course.Place(clip, near, T);
            for (int r = near + 1; r <= till && len < WeaveFar; r++)
            {
                if (!clip.R[r].Stands || clip.R[r].Kind != On.Ground) continue;
                var p = course.Place(clip, r, T);
                len += Flat(p - goal).magnitude;
                goal = p;
                to = r;
            }
            var ahead = Flat(goal - hips);
            float far = ahead.magnitude, top = OwnTop;
            if (far < WeaveLeast) return double.PositiveInfinity;
            var on = ahead / far;
            bool ends = to >= till - 3;               // (what comes next begins there, not beside it)
            weave.Clear();
            weaveHeap.Clear();
            weaveSeen.Clear();
            course.SquareOf(hips, out int x0, out int z0);
            weave.Add(new WeaveNode { X = x0, Z = z0, Y = hips.y - course.Book.Stand, Up = -1, By = -1 });
            RouteCourse.Push(weaveHeap, 0f, 0);
            for (int looked = 0, tried = 0; weaveHeap.Count > 0 && looked < WeaveMost && tried < WeaveTries; tried++)
            {
                int i = RouteCourse.Pop(weaveHeap).i;
                var n = weave[i];
                if (weaveSeen.Contains(WeaveKey(n.X, n.Z, n.T))) continue;
                var at = i == 0 ? hips : course.SquareAt(n.X, n.Z, n.Y);
                // (whether something is there then is asked when its turn comes and not before: of eight squares about one it gets to
                // two or three, and the asking is most of the work - 12-25: 1 ms a way and 9 at the worst, on the host's one thread)
                if (i > 0 && !n.Jump && WeaveMet(n, at, T))
                {
                    var u = weave[n.Up];
                    if (breath >= .1f && !u.Jump && (n.By < 0 || u.By < 0 || n.By == u.By)) WeaveLeap(n.Up, u, n.Up == 0 ? hips : course.SquareAt(u.X, u.Z, u.Y), n.By, on, T, goal, top);
                    continue;
                }
                weaveSeen.Add(WeaveKey(n.X, n.Z, n.T));
                looked++;
                var q = Flat(goal - at);
                float left = q.magnitude;
                if (left < .6f || !ends && left < WeaveWide && Vector3.Dot(q, on) < .4f) return Woven(i, to, till, T, top, line);
                if (n.T > WeaveSoon) continue;
                int sides = 0;
                for (int k = 0; k < 8; k++)
                {
                    weaveOn[k] = course.SquareOn(n.X + weaveX[k], n.Z + weaveZ[k], n.Y, out weaveY[k]);
                    if ((k & 1) == 0 && !weaveOn[k]) sides++;
                }
                for (int k = 0; k < 8; k++)
                {
                    // (round a corner, not over it)
                    if (!weaveOn[k] || (k & 1) == 1 && !(weaveOn[k - 1] && weaveOn[(k + 1) & 7])) continue;
                    var p = course.SquareAt(n.X + weaveX[k], n.Z + weaveZ[k], weaveY[k]);
                    var d = Flat(p - at);
                    float m = d.magnitude;
                    if (m < .05f) continue;
                    float secs = m / top;
                    if (i == 0) secs += Mathf.Max(0f, top - Mathf.Max(0f, Vector3.Dot(Flat(vel), d / m))) / RouteCourse.Accel * .5f;
                    WeaveTo(i, n.X + weaveX[k], n.Z + weaveZ[k], weaveY[k], n.T + secs, k, false, goal, top, sides * WeaveEdge + (n.By >= 0 && n.By != k ? WeaveTurn : 0f));
                }
                WeaveTo(i, n.X, n.Z, n.Y, n.T + WeaveWait, -1, false, goal, top, 0f);
            }
            return double.PositiveInfinity;
        }

        float OwnTop => !exhausted && !sparing && breath > .25f ? WayMap.SprintTop : WayMap.RunTop + .3f;

        static long WeaveKey(int x, int z, float t) => ((long)(x & 0xFFFFF) << 40) | ((long)(z & 0xFFFFF) << 20) | (long)Mathf.RoundToInt(t / WeaveWait);

        // Has something a body on that square then, or on the way there?
        bool WeaveMet(in WeaveNode n, Vector3 at, double T)
        {
            if (course.Met(at, 0f, T + n.T, OwnBody)) return true;
            if (n.By < 0) return false;
            var u = weave[n.Up];
            return course.Met(((n.Up == 0 ? hips : course.SquareAt(u.X, u.Z, u.Y)) + at) * .5f, 0f, T + (u.T + n.T) * .5f, OwnBody);
        }

        void WeaveTo(int up, int x, int z, float y, float t, int by, bool jump, Vector3 goal, float top, float extra)
        {
            if (weaveSeen.Contains(WeaveKey(x, z, t))) return;
            var q = course.SquareAt(x, z, y) - goal;
            weave.Add(new WeaveNode { X = x, Z = z, Y = y, T = t, Up = up, By = (sbyte)by, Jump = jump });
            RouteCourse.Push(weaveHeap, t + extra + WeaveLeft * new Vector2(q.x, q.z).magnitude / top, weave.Count - 1);
        }

        // Over what is in the way with a jump, the way it runs (or that it is to go).
        void WeaveLeap(int i, in WeaveNode n, Vector3 at, int by, Vector3 on, double T, Vector3 goal, float top)
        {
            by = by >= 0 ? by : n.By;
            var way = by >= 0 ? new Vector3(weaveX[by], 0f, weaveZ[by]).normalized : on;
            if (Vector3.Dot(way, on) < .5f) return;
            const float Dt = .0863f;
            float from = n.Y, was = 0f;
            int x = n.X, z = n.Z;
            for (float t = Dt; t < OwnFall; t += Dt)
            {
                var p = at + way * (top * t);
                course.SquareOf(p, out int ix, out int iz);
                if (!course.SquareOn(ix, iz, from, out float floor)) return;
                float over = n.Y + WayMap.FeetAt(t, WayMap.Kick) - floor;
                p.y = floor + course.Book.Stand;
                if (course.Met(p, Mathf.Max(0f, over - OwnClear), T + n.T + t, OwnLeap)) return;
                from = floor;
                x = ix;
                z = iz;
                if (t > OwnUp && over <= 0f)
                {
                    WeaveTo(i, x, z, floor, n.T + t - Dt * -over / Mathf.Max(.01f, was - over) + .04f, by, true, goal, top, WeaveJump);
                    return;
                }
                was = over;
            }
        }

        // The way that was found, with its corners off where that is as clear, and the person's line behind it.
        double Woven(int i, int to, int till, double T, float top, OwnLine line)
        {
            weaveWay.Clear();
            weaveAt.Clear();
            weaveJumps = false;
            double by = T + weave[i].T;
            for (int k = i; k >= 0; k = weave[k].Up)
            {
                var n = weave[k];
                weaveJumps |= n.Jump;
                weaveWay.Add(k == 0 ? hips : course.SquareAt(n.X, n.Z, n.Y));
                weaveAt.Add(n.T);
            }
            weaveWay.Reverse();
            weaveAt.Reverse();
            line.Clear();
            line.Add(hips, row);
            for (int a = 0; a < weaveWay.Count - 1;)
            {
                int b = a + 1;
                for (int far = Mathf.Min(weaveWay.Count - 1, a + 10); far > a + 1; far -= 3)
                    if (WeaveStraight(a, far, T)) { b = far; break; }
                if (Flat(weaveWay[b] - weaveWay[a]).magnitude > .05f) line.Add(weaveWay[b], row);
                a = b;
            }
            var end = weaveWay[weaveWay.Count - 1];
            var last = end;
            for (int r = to; r <= till; r++)
            {
                if (!clip.R[r].Stands || clip.R[r].Kind != On.Ground) continue;
                var p = course.Place(clip, r, T);
                if (Flat(p - last).magnitude < .18f || last == end && r < till && (Flat(p - end).magnitude < 1f || !course.Walk(end, p))) continue;
                line.Add(p, r);
                last = p;
            }
            by += Flat(last - end).magnitude / top;
            Weaves++;
            return line.P.Count > 1 && line.Length > .4f ? by : double.PositiveInfinity;
        }

        bool WeaveStraight(int a, int b, double T)
        {
            Vector3 p = weaveWay[a], q = weaveWay[b];
            float len = Flat(q - p).magnitude, secs = weaveAt[b] - weaveAt[a];
            // (it waits on the way, or jumps)
            if (len < .3f || secs > len / WayMap.RunTop + .3f || !course.Walk(p, q)) return false;
            int n = Mathf.CeilToInt(secs / WeaveWait);
            for (int i = 1; i < n; i++) if (course.Met(Vector3.Lerp(p, q, i / (float)n), 0f, T + weaveAt[a] + secs * i / n, OwnBody)) return false;
            return true;
        }

        // Under way along a line with something in it: another way round that, if there is one that needs no jump (for a jump the line
        // it is on will do).
        bool Reweave(double T)
        {
            if (T < weaveNext && T > weaveNext - 2.0) return false;
            weaveNext = T + WeaveAgain;
            int near = row;
            float least = float.MaxValue;
            for (int r = row; r <= ownTill && r < row + 80; r++)
            {
                if (!clip.R[r].Stands || clip.R[r].Kind != On.Ground) continue;
                float d = Flat(course.Place(clip, r, T) - hips).magnitude - (r - row) * .004f;
                if (d < least) { least = d; near = r; }
            }
            double by = Weave(T, near, ownTill, ownTry);
            if (double.IsPositiveInfinity(by) || weaveJumps) return false;
            (ownLine, ownTry) = (ownTry, ownLine);
            OwnTime(by);
            TellOwn("round", T, by, 0.0);
            return true;
        }
    }
}
