using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The way planner's map of one section (Tools/BotPlay/PLANNER_SPEC.md), shared by every bot in it. This file: the course's
    // own floor as nodes 0.25 m apart (several levels at one place are several nodes), flooded from the route and the
    // checkpoints; which have no room to stand; how far each is from a drop; the static ways between them that are no walk
    // (down off an edge, up onto a ledge, over a gap by a jump, a sprint jump or a jump and a dive); and the seconds to the
    // section's end from each. WayMap.Decks.cs: the moving platforms and their timetable. WayMap.Danger.cs: where a standing
    // pawn would be hit in the next 12.8 s. WayMap.Search.cs: one bot's way over all that.
    public sealed partial class WayMap
    {
        public const float S = .25f;
        public const float StepUp = .27f, StepDown = .32f, JumpUp = .76f, DropMax = 3.4f;
        public const float Walk = 3f;                      // m/s: what a way's seconds are counted at (between the run and the sprint)
        public const float RunTop = 2.5f, SprintTop = 3.6f;
        public const float Far = 1e6f, Reached = 1e5f;     // no way; anything under Reached has one
        const float RouteReach = 14f;
        const int MaxNodes = 250000;
        public bool Building;                              // its build still going on a piece at a time (WayWorld.Prebuild)
        public bool Wanted;                                // a bot is at its section while it is (WayWorld.Unready)
        public float PartialAt = -1f;                      // -botWayPartial: the seconds at the way's break (FindPartial), else -1
        public float PartialFrom = -1f;                    // (the route's metre where its first stretch with a way begins)
        public readonly List<int> PartGoals = new List<int>();
        public bool NoWay;                                 // no way from the route's start to its end (WayWorld.MapOf)                       // (90000 cut the royal library's map short: no way across it, f2)

        public enum How : byte { Walk, Drop, Jump, Sprint, Dive, Up, Throw, Climb, Ride, Push, Rope }

        static readonly int[] DX = { 1, 1, 0, -1, -1, -1, 0, 1 }, DZ = { 0, 1, 1, 1, 0, -1, -1, -1 };
        static readonly float[] DL = { S, S * 1.41421356f, S, S * 1.41421356f, S, S * 1.41421356f, S, S * 1.41421356f };

        // the pawn's own jump (RoyalVaultRules)
        public static readonly float Kick = (float)ChessFight.Network.RoyalVaultRules.JumpUpSpeed;
        public static readonly float GR = (float)ChessFight.Network.RoyalVaultRules.RiseGravity, GF = (float)ChessFight.Network.RoyalVaultRules.FallGravity;
        public static readonly float ApexTime = Kick / GR;

        readonly BotEyes eyes;
        readonly BotWorld world;
        public readonly int Section;
        readonly List<Vector3> route;
        float minX, minZ;
        int w, h;
        bool[] allow;
        int[] head;

        public int N;
        public Vector3[] P = new Vector3[16384];
        int[] next = new int[16384];
        public int[] Nb = new int[16384 * 8];
        public byte[] Rim = new byte[16384], Lip = new byte[16384];   // a bit a direction: a drop there, a higher floor there
        public bool[] Shut = new bool[16384];
        public Collider[] On = new Collider[16384];
        public float[] Edge, Side, Risk;
        public Vector3[] Flow;                             // how a node carries whoever is on it (running water, a belt), m/s; null: none does
        public int[] Region;
        public float[] V;                                  // seconds to the section's end (the average wait at a platform in it)
        public int[] Via;                                  // how: -1 walking, >= 0 that link, -2 a platform

        // links: the static ways that are no walk
        public int L;
        public int[] LA = new int[4096], LB = new int[4096];
        public byte[] LHow = new byte[4096], LState = new byte[4096];   // state: 0 not looked at, 1 clear, 2 blocked
        public float[] LAir = new float[4096], LCost = new float[4096], LNeed = new float[4096];
        public int[] LFails = new int[4096];
        int[] linkTo, linkToNext, linkFrom, linkFromNext;

        public readonly WayHeap Heap = new WayHeap();
        public readonly List<int> Goals = new List<int>();
        public readonly bool ToRoute;                      // a map of the way back to the route (WayWorld.BackOf): its own floor is the goal
        public string BuildText = "";

        public WayMap(BotWorld world, BotEyes eyes, int section, List<Vector3> route, List<Vector3> other, List<Vector3> seeds, bool toRoute = false)
            : this(world, eyes, section, route, toRoute)
        {
            RunBuild(FloorSteps(other, seeds).GetEnumerator(), 0.0);
        }

        // A map whose floor is still to come: `floor`, a piece at a time (WayWorld, real time: the floors were 0.8 s of the go's
        // stop, and a back map 150 - 340 ms a stop in the race when a bot first fell there - rtd_7651 and rtd_4242, 12-18).
        public static WayMap Later(BotWorld world, BotEyes eyes, int section, List<Vector3> route, List<Vector3> other, List<Vector3> seeds,
                                   bool toRoute, out IEnumerable<int> floor)
        {
            var map = new WayMap(world, eyes, section, route, toRoute);
            floor = map.FloorSteps(other, seeds);
            return map;
        }

        WayMap(BotWorld world, BotEyes eyes, int section, List<Vector3> route, bool toRoute)
        {
            this.world = world;
            this.eyes = eyes;
            Section = section;
            this.route = route;
            ToRoute = toRoute;
        }

        public bool Floored;                 // the floor is made (FloorSteps done)
        public string FloorTimes = "";       // its parts' ms (way_map's floor_parts)
        public const int FloorSlot = 14;     // (Spent: b_floor)

        // The floor's pieces: the bounds, the flood some 64 seeds, 128 cells or 16 rims at a time, the flows, the measures,
        // the links and the goals (each of those one piece).
        IEnumerable<int> FloorSteps(List<Vector3> other, List<Vector3> seeds)
        {
            // (R1149: the band, the flows, the edges and the field in pieces too - each was one, up to 120 ms of a match's frame. The
            // same work in the same order, and nobody reads a map still being made: the map comes out the same)
            foreach (int slot in Timed("bound", BoundSteps(route, other, seeds))) yield return slot;
            foreach (int slot in Timed("flood", FloodSteps(route, other, seeds))) yield return slot;
            foreach (int slot in Timed("flows", FlowSteps())) yield return slot;
            foreach (int slot in Timed("measure", MeasureSteps())) yield return slot;
            foreach (int slot in LinkSteps()) yield return slot;
            foreach (int slot in Timed("goals", GoalSteps())) yield return slot;
            Floored = true;
            if (glass.Count > 0) world.Line("way_glass_links")?.I("sec", Section).S("squares", GlassLinks()).End();
            yield return FloorSlot;
        }

        // A piece-at-a-time part, its own time (not the frames between) to FloorTimes.
        IEnumerable<int> Timed(string what, IEnumerable<int> steps)
        {
            long spent = 0;
            var it = steps.GetEnumerator();
            while (true)
            {
                long t = System.Diagnostics.Stopwatch.GetTimestamp();
                bool more = it.MoveNext();
                spent += System.Diagnostics.Stopwatch.GetTimestamp() - t;
                if (!more) break;
                yield return it.Current;
            }
            FloorPart(what, spent);
        }

        void FloorPart(string what, long ticks) =>
            FloorTimes += (FloorTimes.Length > 0 ? " " : "") + what + "=" + (ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0");

        // ------------------------------------------------------------------ the floor

        IEnumerable<int> BoundSteps(List<Vector3> a, List<Vector3> b, List<Vector3> seeds)
        {
            var lo = new Vector2(float.MaxValue, float.MaxValue);
            var hi = -lo;
            foreach (var list in new[] { a, b, seeds })
                if (list != null)
                    foreach (var p in list)
                    {
                        lo = Vector2.Min(lo, new Vector2(p.x, p.z));
                        hi = Vector2.Max(hi, new Vector2(p.x, p.z));
                    }
            minX = Mathf.Floor(lo.x - RouteReach - 1f);
            minZ = Mathf.Floor(lo.y - RouteReach - 1f);
            w = Mathf.CeilToInt((hi.x + RouteReach + 1f - minX) / S) + 1;
            h = Mathf.CeilToInt((hi.y + RouteReach + 1f - minZ) / S) + 1;
            allow = new bool[w * h];
            head = new int[w * h];
            for (int i = 0; i < head.Length; i++) head[i] = -1;
            int r = Mathf.CeilToInt(RouteReach / S), stamps = 0;
            yield return FloorSlot;
            foreach (var list in new[] { a, b, seeds })
            {
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    // (a stamp every 3 m along the line is a band)
                    var p = list[i];
                    var q = list != seeds && i + 1 < list.Count ? list[i + 1] : p;
                    float len = (q - p).magnitude;
                    for (float m = 0f; m <= len; m += 3f)
                    {
                        Stamp(len > 1e-3f ? Vector3.Lerp(p, q, m / len) : p, r);
                        if ((++stamps & 31) == 0) yield return FloorSlot;
                    }
                }
            }
            yield return FloorSlot;
        }

        void Stamp(Vector3 at, int r)
        {
            int cx = Ix(at.x), cz = Iz(at.z);
            for (int dz = -r; dz <= r; dz++)
            {
                int z = cz + dz;
                if (z < 0 || z >= h) continue;
                int half = (int)Mathf.Sqrt(r * r - dz * dz);
                int x0 = Mathf.Max(0, cx - half), x1 = Mathf.Min(w - 1, cx + half);
                for (int x = x0; x <= x1; x++) allow[z * w + x] = true;
            }
        }

        int Ix(float x) => Mathf.FloorToInt((x - minX) / S);
        int Iz(float z) => Mathf.FloorToInt((z - minZ) / S);
        float Cx(int ix) => minX + (ix + .5f) * S;
        float Cz(int iz) => minZ + (iz + .5f) * S;

        // The node of a cell nearest to a height, within `tol`; -1 none.
        int Find(int ix, int iz, float y, float tol)
        {
            if (ix < 0 || iz < 0 || ix >= w || iz >= h) return -1;
            int best = -1;
            float bd = tol;
            for (int n = head[iz * w + ix]; n >= 0; n = next[n])
            {
                float d = Mathf.Abs(P[n].y - y);
                if (d <= bd) { bd = d; best = n; }
            }
            return best;
        }

        int Add(int ix, int iz, float y, Collider by)
        {
            if (N == P.Length)
            {
                int m = N * 2;
                Array.Resize(ref P, m);
                Array.Resize(ref next, m);
                Array.Resize(ref Nb, m * 8);
                Array.Resize(ref Rim, m);
                Array.Resize(ref Lip, m);
                Array.Resize(ref Shut, m);
                Array.Resize(ref On, m);
            }
            int n = N++;
            P[n] = new Vector3(Cx(ix), y, Cz(iz));
            On[n] = by;
            next[n] = head[iz * w + ix];
            head[iz * w + ix] = n;
            Shut[n] = eyes.RoomlessAt(P[n]);
            for (int d = 0; d < 8; d++) Nb[n * 8 + d] = -1;
            return n;
        }

        IEnumerable<int> FloodSteps(List<Vector3> a, List<Vector3> b, List<Vector3> seeds)
        {
            SwitchedSolids();   // (WayMap.Scepter.cs: solids there only for a while, passed)
            var queue = new Queue<int>();
            int tried = 0;
            foreach (var list in new[] { a, b })
                if (list != null)
                    for (int i = 0; i + 1 < list.Count; i++)
                    {
                        float len = (list[i + 1] - list[i]).magnitude;
                        for (float m = 0f; m <= len; m += .5f)
                        {
                            FloodSeed(queue, len > 1e-3f ? Vector3.Lerp(list[i], list[i + 1], m / len) : list[i]);
                            if ((++tried & 63) == 0) yield return FloorSlot;
                        }
                    }
            if (a != null && a.Count > 0) FloodSeed(queue, a[a.Count - 1]);
            if (b != null && b.Count > 0) FloodSeed(queue, b[b.Count - 1]);
            if (seeds != null)
                foreach (var p in seeds)
                {
                    FloodSeed(queue, p);
                    if ((++tried & 63) == 0) yield return FloorSlot;
                }
            foreach (int slot in SpreadSteps(queue)) yield return slot;
            foreach (int slot in IslandSteps(queue)) yield return slot;
            foreach (int slot in BlinkSteps(queue)) yield return slot;   // (floors that come and go: WayMap.Blink.cs)
            foreach (int slot in CatchSteps(queue)) yield return slot;   // (WayMap.Catch: safety nets)
        }

        void FloodSeed(Queue<int> queue, Vector3 p)
        {
            int ix = Ix(p.x), iz = Iz(p.z);
            if (ix < 0 || iz < 0 || ix >= w || iz >= h) return;
            if (!eyes.SolidFloor(Cx(ix), Cz(iz), p.y + 1f, p.y - DropMax, out float y, out float flat, out var by) || flat < .6f) return;
            if (Find(ix, iz, y, .1f) >= 0) return;
            queue.Enqueue(Add(ix, iz, y, by));
        }

        // Floors across a gap from the floor found so far that no route goes over (the other square of a glass pair, a ledge
        // beside the way): a jump's reach out from every edge, and the floor there flooded too - again from its own edges.
        IEnumerable<int> IslandSteps(Queue<int> queue)
        {
            int from = 0, found = 0, rims = 0;
            for (int pass = 0; pass < 6; pass++)
            {
                int until = N;
                for (int i = from; i < until; i++)
                {
                    if (Rim[i] == 0 || Shut[i] || (i & 1) == 1) continue;
                    if ((++rims & 15) == 0) yield return FloorSlot;
                    float y = P[i].y;
                    for (int a = 0; a < 16; a++)
                    {
                        float ang = a * Mathf.PI / 8f;
                        var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        for (int c = 2; c <= 14; c += 2)
                        {
                            var q = P[i] + dir * (c * S);
                            int ix = Ix(q.x), iz = Iz(q.z);
                            if (ix < 0 || iz < 0 || ix >= w || iz >= h || !allow[iz * w + ix]) break;
                            if (Find(ix, iz, y, JumpUp + .2f) >= 0) break;   // (floor known there: it is no island)
                            if (!eyes.SolidFloor(Cx(ix), Cz(iz), y + JumpUp + .3f, y - DropMax, out float fy, out float flat, out var by) || flat < .6f) continue;
                            if (Find(ix, iz, fy, .1f) >= 0 || N >= MaxNodes) break;
                            queue.Enqueue(Add(ix, iz, fy, by));
                            found++;
                            break;
                        }
                    }
                }
                from = until;
                if (queue.Count == 0) break;
                foreach (int slot in SpreadSteps(queue)) yield return slot;
            }
            if (found > 0) BuildText += $" islands={found}";
        }

        IEnumerable<int> SpreadSteps(Queue<int> queue)
        {
            int done = 0;
            while (queue.Count > 0)
            {
                if ((++done & 127) == 0) yield return FloorSlot;
                int i = queue.Dequeue();
                // (a wall's inside is no way on: the flood stays on this side of it)
                if (Shut[i]) continue;
                float y = P[i].y;
                int ix = Ix(P[i].x), iz = Iz(P[i].z);
                for (int d = 0; d < 8; d++)
                {
                    int jx = ix + DX[d], jz = iz + DZ[d];
                    if (jx < 0 || jz < 0 || jx >= w || jz >= h || !allow[jz * w + jx]) { Lip[i] |= (byte)(1 << d); continue; }
                    int j = Find(jx, jz, y, d % 2 == 0 ? StepUp : StepUp * 1.3f);
                    if (j < 0)
                    {
                        if (!eyes.SolidFloor(Cx(jx), Cz(jz), y + .9f, y - DropMax, out float fy, out float flat, out var by) || flat < .6f)
                        {
                            Rim[i] |= (byte)(1 << d);
                            continue;
                        }
                        j = Find(jx, jz, fy, .1f);
                        if (j < 0)
                        {
                            if (N >= MaxNodes) continue;
                            j = Add(jx, jz, fy, by);
                            queue.Enqueue(j);
                        }
                    }
                    float dy = P[j].y - y;
                    float k = d % 2 == 0 ? 1f : 1.3f;
                    if (dy > StepUp * k) Lip[i] |= (byte)(1 << d);
                    else if (dy < -StepDown * k) Rim[i] |= (byte)(1 << d);
                    else Nb[i * 8 + d] = j;
                }
            }
        }

        // Running water over the floor (WaterCurrent) and belts (a surface that says it moves and stands still).
        const int FlowPiece = 4096;   // (nodes a piece, a power of two)

        IEnumerable<int> FlowSteps()
        {
            var belts = new Dictionary<Collider, IMovingSurface>();
            void Set(int n, Vector3 v)
            {
                if (v.sqrMagnitude < .01f) return;
                if (Flow == null) Flow = new Vector3[N];
                Flow[n] += new Vector3(v.x, 0f, v.z);
            }
            void Belt(int n)
            {
                var c = On[n];
                if (c == null) return;
                if (!belts.TryGetValue(c, out var belt)) belts[c] = belt = c.GetComponentInParent<IMovingSurface>(true);
                if (belt == null) return;
                var bv = belt.PointVelocity(P[n] + Vector3.up * .27f);   // (the pawn asks at its hips)
                Set(n, bv);
                NoteBelt(n, belt, bv);   // (its carry now: WayMap.Belts.cs)
            }
            for (int n = 0; n < N; n++)
            {
                Belt(n);
                if ((n & (FlowPiece - 1)) == FlowPiece - 1) yield return FloorSlot;
            }
            foreach (var water in UnityEngine.Object.FindObjectsByType<WaterCurrent>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var box = water != null ? water.GetComponent<BoxCollider>() : null;   // (gone since the last piece)
                if (box == null) continue;
                var lo = box.center - box.size * .5f;
                var hi = box.center + box.size * .5f;
                var v = water.transform.TransformDirection(water.Flow);
                v.y = 0f;
                if (v.sqrMagnitude < .01f) continue;
                var nodes = new List<int>();
                for (int from = 0; from < N && water != null; from += FlowPiece)
                {
                    InWater(water.transform, lo, hi, from, Mathf.Min(N, from + FlowPiece), nodes);
                    yield return FloorSlot;
                }
                if (nodes.Count == 0 || water == null) continue;
                bool on = water.isActiveAndEnabled;
                if (on) foreach (int n in nodes) Set(n, v);
                waters.Add(new Water { W = water, Nodes = nodes, V = v, On = on });
            }
            yield return FloorSlot;
        }

        // The nodes of [from, to) inside a water's box.
        void InWater(Transform at, Vector3 lo, Vector3 hi, int from, int to, List<int> into)
        {
            for (int n = from; n < to; n++)
            {
                var q = at.InverseTransformPoint(P[n] + Vector3.up * .3f);
                if (q.x > lo.x && q.y > lo.y && q.z > lo.z && q.x < hi.x && q.y < hi.y && q.z < hi.z) into.Add(n);
            }
        }

        // A running water's box over the floor; it stops when the section's relief comes (SectionRelief).
        sealed class Water
        {
            public WaterCurrent W;
            public List<int> Nodes;
            public Vector3 V;
            public bool On;
        }

        readonly List<Water> waters = new List<Water>();
        double nextWater;

        void WatchFlows(double now)
        {
            if (waters.Count == 0 || now < nextWater) return;
            nextWater = now + .5;
            foreach (var x in waters)
            {
                bool on = x.W != null && x.W.isActiveAndEnabled;
                if (on == x.On) continue;
                x.On = on;
                if (Flow == null) Flow = new Vector3[N];
                foreach (int n in x.Nodes) Flow[n] += on ? x.V : -x.V;
            }
        }

        public Vector3 FlowAt(int n) => n >= 0 && n < N ? FlowNow(n) : Vector3.zero;   // (WayMap.Belts.cs)

        // Seconds from node n to its neighbour in direction d at an own speed, with or against what carries it there; Far: never.
        float Secs(int n, int d, float speed)
        {
            if (Flow == null || Flow[n] == Vector3.zero) return DL[d] / speed;
            float ux = DX[d] * S / DL[d], uz = DZ[d] * S / DL[d];
            float with = Flow[n].x * ux + Flow[n].z * uz, across = Flow[n].x * uz - Flow[n].z * ux;
            float own = speed * speed - across * across;
            if (own <= 0f) return Far;
            own = Mathf.Sqrt(own) + with;
            return own < .25f ? Far : DL[d] / own;
        }

        // How far each node is from a drop and from a wall, the regions one can walk about in, the risk a step there counts.
        const int WalkPiece = 1024;   // (nodes taken a piece)

        IEnumerable<int> MeasureSteps()
        {
            FindArches();   // (WayMap.Arches: the sabre arches' pairs open on the map)
            Edge = new float[N];
            Side = new float[N];
            Risk = new float[N];
            Region = new int[N];
            V = new float[N];
            Via = new int[N];
            Heap.Clear();
            for (int i = 0; i < N; i++)
            {
                Edge[i] = 3f;
                Side[i] = 3f;
                Region[i] = -1;
                if (Shut[i]) { Edge[i] = 0f; Side[i] = 0f; continue; }
                if (Rim[i] != 0) { Edge[i] = .12f; Heap.Push(.12f, i); }
            }
            yield return FloorSlot;
            while (!Spread(Edge, WalkPiece)) yield return FloorSlot;
            for (int i = 0; i < N; i++)
            {
                if (Shut[i]) continue;
                bool wall = Lip[i] != 0;
                for (int d = 0; d < 8 && !wall; d++) { int j = Nb[i * 8 + d]; wall = j >= 0 && Shut[j]; }
                if (wall) { Side[i] = .12f; Heap.Push(.12f, i); }
            }
            yield return FloorSlot;
            while (!Spread(Side, WalkPiece)) yield return FloorSlot;
            int regions = 0, next = 0;
            var stack = new Stack<int>();
            while (!Regions(ref next, ref regions, stack, 2 * WalkPiece)) yield return FloorSlot;
            BuildText = $"nodes={N} regions={regions}";
            foreach (int slot in SteepBeltSteps()) yield return slot;   // (WayMap.Belts.cs: a drum's crown)
            yield return FloorSlot;
        }

        // The nodes from `next` on: the risk of each, and its region walked through as the first of it is met; `most` nodes at a
        // time, what is left of a region kept in `stack`. True: all done.
        bool Regions(ref int next, ref int regions, Stack<int> stack, int most)
        {
            while (true)
            {
                while (stack.Count > 0)
                {
                    if (most-- <= 0) return false;
                    int a = stack.Pop(), r = Region[a];
                    for (int d = 0; d < 8; d++)
                    {
                        int b = Nb[a * 8 + d];
                        if (b < 0 || Shut[b] || Region[b] >= 0) continue;
                        Region[b] = r;
                        stack.Push(b);
                    }
                }
                if (next >= N) return true;
                if (most-- <= 0) return false;
                int i = next++;
                if (Shut[i]) continue;
                Risk[i] = 1f + (Edge[i] < .5f ? (.5f - Edge[i]) * 1.6f : 0f) + (Side[i] < .3f ? .2f : 0f);
                if (Region[i] >= 0) continue;
                Region[i] = regions++;
                stack.Push(i);
            }
        }

        // The metres spread on from what is on the heap, `most` nodes at a time. True: all done.
        bool Spread(float[] into, int most)
        {
            while (true)
            {
                // (asked before a node is taken off, never put back: equal ones come off in the same order as in one go)
                if (most-- <= 0) return false;
                if (!Heap.Pop(out float k, out int i)) return true;
                if (k > into[i]) continue;
                for (int d = 0; d < 8; d++)
                {
                    int j = Nb[i * 8 + d];
                    if (j < 0 || Shut[j]) continue;
                    float v = k + DL[d];
                    if (v >= into[j] || v > 3f) continue;
                    into[j] = v;
                    Heap.Push(v, j);
                }
            }
        }

        // Another pawn for a search's Crowd: `add` at its feet down to none at `radius`, on floors within 1.5 m of its height.
        // A node marked the first time goes to `marked` (for the clearing after the search).
        public void MarkCrowd(float[] into, List<int> marked, Vector3 feet, float radius, float add)
        {
            int cx = Ix(feet.x), cz = Iz(feet.z), r = Mathf.CeilToInt(radius / S);
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int ix = cx + dx, iz = cz + dz;
                    if (ix < 0 || iz < 0 || ix >= w || iz >= h) continue;
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                    {
                        if (Mathf.Abs(P[n].y - feet.y) > 1.5f) continue;
                        float ex = P[n].x - feet.x, ez = P[n].z - feet.z, d = Mathf.Sqrt(ex * ex + ez * ez);
                        if (d >= radius) continue;
                        if (into[n] == 0f) marked.Add(n);
                        into[n] += add * (1f - d / radius);
                    }
                }
        }

        // The nearest node to stand on within `radius` of a point, no more than `tol` off its height; -1 none.
        public int NodeNear(Vector3 at, float radius, float tol)
        {
            int cx = Ix(at.x), cz = Iz(at.z), r = Mathf.CeilToInt(radius / S);
            int best = -1;
            float bd = radius * radius;
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int ix = cx + dx, iz = cz + dz;
                    if (ix < 0 || iz < 0 || ix >= w || iz >= h) continue;
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                    {
                        if (Shut[n]) continue;
                        float dy = Mathf.Abs(P[n].y - at.y);
                        if (dy > tol) continue;
                        float ex = P[n].x - at.x, ez = P[n].z - at.z, d = ex * ex + ez * ez + dy * dy * .25f;
                        if (d < bd) { bd = d; best = n; }
                    }
                }
            return best;
        }

        // ------------------------------------------------------------------ the ways that are no walk

        // Seconds in the air of a jump at `up` m/s until the feet are back down at `rise` over the take-off; -1: never that high.
        public static float AirTime(float rise, float up)
        {
            float apex = up > 0f ? up * up / (2f * GR) : 0f;
            if (rise > apex - .04f) return -1f;
            return (up > 0f ? up / GR : 0f) + Mathf.Sqrt(2f * (apex - rise) / GF);
        }

        // The feet's height over the take-off, s seconds into a jump at `up`.
        public static float FeetAt(float s, float up)
        {
            float top = up / GR;
            if (s <= top) return up * s - .5f * GR * s * s;
            float d = s - top;
            return up * up / (2f * GR) - .5f * GF * d * d;
        }

        // A dive's take-off: the pilot sprints at it.
        public const float DiveSpeed = 3.6f;

        public static float DiveReach(float rise, float v) => (float)ChessFight.Network.RoyalVaultRules.JumpDiveReach(rise, v, ApexTime);

        // The links a piece at a time: the jumps from the edges and walls some 16 nodes at a time (rtf 12-18: the links in one
        // piece were a frame of 100 - 340 ms), then each kind of the others one piece.
        IEnumerable<int> LinkSteps()
        {
            long walk = 0, t = System.Diagnostics.Stopwatch.GetTimestamp();
            int done = 0;
            for (int i = 0; i < N; i++)
            {
                if (Shut[i]) continue;
                bool edge = Rim[i] != 0, wall = Side[i] <= .7f;
                if (!edge && !wall) continue;
                if ((++done & 15) == 0)
                {
                    walk += System.Diagnostics.Stopwatch.GetTimestamp() - t;
                    yield return FloorSlot;
                    t = System.Diagnostics.Stopwatch.GetTimestamp();
                }
                for (int a = 0; a < 16; a++)
                {
                    float ang = a * Mathf.PI / 8f;
                    var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    int brk = Break(i, dir, out bool gap);
                    if (brk == 0 || (gap && brk > 1)) continue;   // (a gap is left from its very edge)
                    Over(i, dir, brk);
                }
            }
            RimHopsNote();   // (WayMap.RimHop.cs)
            FloorPart("jumps", walk + System.Diagnostics.Stopwatch.GetTimestamp() - t);
            yield return FloorSlot;
            t = System.Diagnostics.Stopwatch.GetTimestamp();
            PadLinks();
            NotOntoPads();
            FloorPart("pads", System.Diagnostics.Stopwatch.GetTimestamp() - t);
            yield return FloorSlot;
            foreach (int slot in Timed("climbs", ClimbSteps())) yield return slot;
            t = System.Diagnostics.Stopwatch.GetTimestamp();
            HandLinks();
            FloorPart("hands", System.Diagnostics.Stopwatch.GetTimestamp() - t);
            yield return FloorSlot;
            foreach (int slot in Timed("ropes", RopeSteps())) yield return slot;
            t = System.Diagnostics.Stopwatch.GetTimestamp();
            SpringLinks();
            FloorPart("springs", System.Diagnostics.Stopwatch.GetTimestamp() - t);
            yield return FloorSlot;
            t = System.Diagnostics.Stopwatch.GetTimestamp();
            FindGlass();
            ArchLinks();
            FindRoasts();
            FloorPart("glass", System.Diagnostics.Stopwatch.GetTimestamp() - t);
            yield return FloorSlot;
            linkTo = new int[N];
            linkFrom = new int[N];
            linkToNext = new int[L];
            linkFromNext = new int[L];
            for (int i = 0; i < N; i++) linkTo[i] = linkFrom[i] = -1;
            for (int l = 0; l < L; l++)
            {
                linkToNext[l] = linkTo[LB[l]];
                linkTo[LB[l]] = l;
                linkFromNext[l] = linkFrom[LA[l]];
                linkFrom[LA[l]] = l;
            }
            BuildText += $" links={L}";
        }

        // The ways up and through, in the order they were always made: the walls some 16 spots at a time (R1149: with all that
        // follows one piece, it was a frame of 30 - 50 ms of a match), each kind of the others a piece.
        IEnumerable<int> ClimbSteps()
        {
            foreach (int slot in WallSteps()) yield return slot;   // (WayMap.Climb.cs)
            yield return FloorSlot;
            WardrobeLinks();   // (WayMap.Wardrobe.cs)
            yield return FloorSlot;
            BlinkLinks();      // (WayMap.Blink.cs)
            yield return FloorSlot;
            TimedClimbs();     // (WayMap.ClimbBeats.cs)
            yield return FloorSlot;
            SpinLinks();       // (WayMap.Spin.cs)
            yield return FloorSlot;
            DialDrops();       // (WayMap.Dial.cs)
            yield return FloorSlot;
            RobeLinks();       // (WayMap.Robes.cs)
            yield return FloorSlot;
            ScepterLinks();    // (WayMap.Scepter.cs)
            yield return FloorSlot;
        }

        // The first of the next three cells along dir that cannot be walked on into (0: none): a gap or a drop, else a wall or a ledge.
        int Break(int i, Vector3 dir, out bool gap)
        {
            gap = false;
            float y = P[i].y;
            for (int c = 1; c <= 3; c++)
            {
                var q = P[i] + dir * (c * S);
                int ix = Ix(q.x), iz = Iz(q.z);
                if (ix < 0 || iz < 0 || ix >= w || iz >= h) return 0;
                int n = Find(ix, iz, y, StepUp * 1.3f);
                if (n >= 0 && !Shut[n]) { y = P[n].y; continue; }
                if (n < 0) { gap = Find(ix, iz, y + .5f, .27f) < 0; }
                return c;
            }
            return 0;
        }

        // Where a jump from node i along dir can come down: the nearest good spot of each floor on the way, two at most.
        void Over(int i, Vector3 dir, int brk)
        {
            // Per floor across (two at most): the landing best clear of its edges, and the best one a jump reaches without a
            // dive - the edge's price would otherwise push a hop onto a small square (glass, 1.8 m) out into a dive.
            int g0 = -1, g1 = -1, b0 = -1, b1 = -1, h0 = -1, h1 = -1;
            float s0 = float.MaxValue, s1 = float.MaxValue, t0 = float.MaxValue, t1 = float.MaxValue;
            // (out to a dive's reach: its landing is where the dive throws it, Link's touchdown)
            for (int c = brk + 1; c <= 18; c++)
            {
                var q = P[i] + dir * (c * S);
                int ix = Ix(q.x), iz = Iz(q.z);
                if (ix < 0 || iz < 0 || ix >= w || iz >= h) break;
                for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                {
                    if (Shut[n]) continue;
                    float dy = P[n].y - P[i].y;
                    if (dy > JumpUp || dy < -DropMax) continue;
                    if (!Reach(i, n, dy, out var how, out _, out _, out _)) continue;
                    if (RimHopOn && how != How.Dive && how != How.Drop && RimHop(n)) continue;   // (WayMap.RimHop.cs; off by default 12-19: s10 stair hall no_way 332, clean 83 -> 0 %)
                    float score = c * S + (Edge[n] < .5f ? (.5f - Edge[n]) * 6f : 0f);
                    bool hop = how != How.Dive;
                    int g = Region[n] * 16 + Mathf.RoundToInt(dy) + 8;
                    if (g == g0 || g0 < 0)
                    {
                        g0 = g;
                        if (score < s0) { s0 = score; b0 = n; }
                        if (hop && score < t0) { t0 = score; h0 = n; }
                    }
                    else if (g == g1 || g1 < 0)
                    {
                        g1 = g;
                        if (score < s1) { s1 = score; b1 = n; }
                        if (hop && score < t1) { t1 = score; h1 = n; }
                    }
                }
            }
            if (b0 >= 0) Link(i, b0, dir);
            if (h0 >= 0 && h0 != b0) Link(i, h0, dir);
            if (b1 >= 0) Link(i, b1, dir);
            if (h1 >= 0 && h1 != b1) Link(i, h1, dir);
        }

        // Whether a pawn gets from a to b through the air, how, in how long, and at what own speed at the take-off.
        bool Reach(int a, int b, float dy, out How how, out float air, out float need, out float extra)
        {
            float dx = P[b].x - P[a].x, dz = P[b].z - P[a].z, d = Mathf.Sqrt(dx * dx + dz * dz);
            how = How.Jump;
            air = need = extra = 0f;
            if (dy < -.3f)
            {
                float fall = Mathf.Sqrt(-2f * dy / GF);
                if (d <= fall * 2.4f + .3f)
                {
                    how = How.Drop;
                    air = fall;
                    need = Mathf.Max(.8f, d / Mathf.Max(.05f, fall));
                    extra = .2f;
                    return true;
                }
            }
            air = AirTime(dy, Kick);
            if (air < 0f) return false;
            need = d / air;
            if (need <= 2.45f) { how = dy > StepUp ? How.Up : How.Jump; extra = .35f; return true; }
            if (need <= 3.4f) { how = How.Sprint; extra = .7f; return true; }
            if (d > DiveReach(dy, DiveSpeed) + .45f) return false;
            how = How.Dive;
            need = 3.45f;
            extra = 2.2f;
            return true;
        }

        void Link(int a, int b, Vector3 dir)
        {
            float dy = P[b].y - P[a].y;
            if (!Reach(a, b, dy, out var how, out float air, out float need, out float extra)) return;
            if (how == How.Drop)
            {
                // A step off an edge goes on at a walk while it falls: it comes down a good way out, not at the foot of the wall
                // under the edge (that flight cuts through the edge's corner, and the loft of the carriage yard had no way down).
                float want = air * 2f + .25f;
                var along = new Vector3(P[b].x - P[a].x, 0f, P[b].z - P[a].z);
                float d = along.magnitude;
                if (d < want && d > .05f)
                {
                    along /= d;
                    // (none out there - a ledge not as deep as that, the clock dial's III over IV: from as far on as its floor goes,
                    // the nearest spot's straight line cut the ledge above, and no drop was clear; 12-19 clock tower)
                    for (int s = 0; s < 5 + 16; s++)
                    {
                        float m = s < 5 ? want + s * S : want - (s - 4) * S;
                        if (m <= d + .1f) break;
                        var q = P[a] + along * m;
                        int t = Find(Ix(q.x), Iz(q.z), P[b].y, .3f);
                        if (t < 0 || Shut[t]) continue;
                        float ty = P[t].y - P[a].y;
                        if (!Reach(a, t, ty, out var how2, out float air2, out float need2, out float extra2) || how2 != How.Drop) continue;
                        b = t; dy = ty; air = air2; need = need2; extra = extra2;
                        break;
                    }
                }
            }
            // (a fast one needs room to run at it)
            if (how == How.Sprint || how == How.Dive)
            {
                float y = P[a].y;
                for (int c = 1; c <= 2; c++)
                {
                    var q = P[a] - dir * (c * S);
                    int n = Find(Ix(q.x), Iz(q.z), y, StepUp * 1.3f);
                    if (n < 0 || Shut[n]) return;
                    y = P[n].y;
                }
            }
            if (how == How.Dive)
            {
                // A dive goes where the dive throws it, not to the nearest floor across: pressed at the top of a sprint jump the
                // hips come down about DiveReach on (3.9 m measured, the stair hall's dives) and slide on the chest about 1.5 m
                // more (2 m at worst). Floor under all of it - from half a metre short - or no dive: onto the stair hall's
                // glass squares (1.8 m) 197 dives of 209 slid off. The link lands where the dive does.
                // (from an edge node the take-off is at the edge itself, a little on; floor missing short of the touchdown is
                // a risk, as across the carriage yard's 3.4 m walkway gap where nothing shorter goes)
                var along = new Vector3(P[b].x - P[a].x, 0f, P[b].z - P[a].z).normalized;
                var touch = P[a] + along * (DiveReach(dy, DiveSpeed) + (Edge[a] < .2f ? .12f : 0f));
                int t = Find(Ix(touch.x), Iz(touch.z), P[b].y, .6f);
                if (t < 0 || Shut[t]) return;
                float y = P[t].y;
                for (int c = -2; c <= 8; c++)
                {
                    if (c == 0) continue;
                    var q = touch + along * (c * S);
                    int n = Find(Ix(q.x), Iz(q.z), y, StepUp * 1.3f);
                    if (n < 0 || Shut[n])
                    {
                        if (c < 0) { extra += 1.5f; continue; }
                        return;
                    }
                    if (c > 0) y = P[n].y;
                }
                b = t;
                air = Mathf.Max(air, ApexTime + .4f);
            }
            if (Edge[b] < .4f) extra += (.4f - Edge[b]) * 3f;
            AddLink(a, b, how, air, need, air + extra);
        }

        // No jump onto a pad's top from off it: it is thrown at the rim on the way (its own Throw links from the floor beside it).
        void NotOntoPads()
        {
            if (thrown == null) return;
            int k = 0;
            for (int l = 0; l < L; l++)
            {
                if (thrown[LB[l]] && !thrown[LA[l]]) continue;
                LA[k] = LA[l]; LB[k] = LB[l]; LHow[k] = LHow[l]; LState[k] = LState[l]; LAir[k] = LAir[l];
                LCost[k] = LCost[l]; LNeed[k] = LNeed[l]; LFails[k] = LFails[l];
                k++;
            }
            L = k;
        }

        int AddLink(int a, int b, How how, float air, float need, float cost)
        {
            if (L == LA.Length)
            {
                int m = L * 2;
                Array.Resize(ref LA, m);
                Array.Resize(ref LB, m);
                Array.Resize(ref LHow, m);
                Array.Resize(ref LState, m);
                Array.Resize(ref LAir, m);
                Array.Resize(ref LCost, m);
                Array.Resize(ref LNeed, m);
                Array.Resize(ref LFails, m);
            }
            LA[L] = a;
            LB[L] = b;
            LHow[L] = (byte)how;
            LAir[L] = air;
            LNeed[L] = need;
            LCost[L] = cost;
            return L++;
        }

        // Nothing of the course in the way of that flight (looked at once, when a way first wants it).
        bool LinkClear(int l)
        {
            if (LState[l] != 0) return LState[l] == 1;
            bool ok = true;
            if ((How)LHow[l] >= How.Throw) { LState[l] = 1; return true; }   // (looked at when it was made)
            Vector3 a = P[LA[l]], b = P[LB[l]];
            var how = (How)LHow[l];
            float up = how == How.Drop ? 0f : Kick;
            for (int k = 1; k <= 4 && ok; k++)
                {
                    float f = k / 5f, s = LAir[l] * f;
                    float rise = how == How.Dive ? Mathf.Lerp(a.y, b.y, f) - a.y + .8f * Mathf.Sin(f * Mathf.PI) : FeetAt(s, up);
                    var q = new Vector3(Mathf.Lerp(a.x, b.x, f), a.y + rise, Mathf.Lerp(a.z, b.z, f));
                    if (eyes.RoomlessAt(q)) ok = false;
                    else
                        for (int n = head[Mathf.Clamp(Iz(q.z), 0, h - 1) * w + Mathf.Clamp(Ix(q.x), 0, w - 1)]; n >= 0; n = next[n])
                            if (P[n].y > q.y + .15f && P[n].y < q.y + .9f && P[n].y > b.y + .1f) { ok = false; break; }
                }
            LState[l] = (byte)(ok ? 1 : 2);
            return ok;
        }

        // ------------------------------------------------------------------ the seconds to the end

        // The goals, then every node's seconds from them.
        IEnumerable<int> GoalSteps()
        {
            FindGoals();
            yield return FloorSlot;
            while (!RelaxOn(BuildSliceMs)) yield return FloorSlot;
        }

        void FindGoals()
        {
            Heap.Clear();
            Goals.Clear();
            for (int i = 0; i < N; i++) { V[i] = Far; Via[i] = -1; }
            if (route == null || route.Count < 2) return;
            float length = 0f;
            for (int i = 1; i < route.Count; i++) length += Vector3.Distance(route[i - 1], route[i]);
            if (ToRoute)
            {
                // (the way back: every node on the route's own floor, all along it, is a goal)
                for (float m = 0f; m <= length; m += .5f)
                {
                    var p = At(m);
                    int cx = Ix(p.x), cz = Iz(p.z);
                    for (int dz = -5; dz <= 5; dz++)
                        for (int dx = -5; dx <= 5; dx++)
                        {
                            int ix = cx + dx, iz = cz + dz;
                            if (ix < 0 || iz < 0 || ix >= w || iz >= h || dx * dx + dz * dz > 26) continue;
                            for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                                if (!Shut[n] && V[n] != 0f && Mathf.Abs(P[n].y - p.y) < 1f) { V[n] = 0f; Goals.Add(n); }
                        }
                }
                RelaxFrom(Goals);
                return;
            }
            // the route's end, or the last of it with floor under it
            for (float back = 0f; back < length && Goals.Count == 0; back += .5f)
            {
                var p = At(length - back);
                int cx = Ix(p.x), cz = Iz(p.z);
                for (int dz = -5; dz <= 5; dz++)
                    for (int dx = -5; dx <= 5; dx++)
                    {
                        int ix = cx + dx, iz = cz + dz;
                        if (ix < 0 || iz < 0 || ix >= w || iz >= h || dx * dx + dz * dz > 26) continue;
                        for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                            if (!Shut[n] && Mathf.Abs(P[n].y - p.y) < 1.2f) Goals.Add(n);
                    }
            }
            foreach (int g in Goals) V[g] = 0f;
            RelaxFrom(Goals);
        }

        // -botWayPartial: a map with no way from its route's start to its end still leads as far as its way goes. The break is
        // where the route's first stretch with a way begins (왕실 금고실: the drawers' climb face, its top the roof; rth: the
        // great scales); the goals are the floor with no way beside the route nearest before it - going back from the break,
        // the first 2.5 m of the route with such floor within 2.5 m of its line and from 4 m under it to 1.2 m over it (the
        // vault's route climbs the face over the landing at its foot, so the landing). They stand at PartialAt, the greatest
        // seconds of the real way and 60 more, so nothing past the break ever looks worse than anything before it, and the
        // field is relaxed from them; the decks are then solved again (TimetableSteps), so the vault's piston stacks, turning
        // coins and their hammers lead to the landing on time. Within 0.6 s of PartialAt the route's rules take the bot over
        // the break (PawnRushBotRunner.RouteOnlyFor), and past it the way leads on. (Route-walked whole, a vault's bots met its
        // coin stacks, gem pendulums, turning coins and hammers without timing any of them: 14.5 falls a bot in JY's game of
        // 12-18 against JY's 4, 154 of 159 on the coins and the bridge; vp0/vp1 12-19: some 100 falls in their first 110 s.)
        // The first try looked only 3 m before the break, at the route's own height, and found nothing there (vp2: the face).
        public string PartialNote, RealRoute;   // (way_partial: why none, or where; route_way before the break's goals)

        bool FindPartial()
        {
            PartGoals.Clear();
            PartialAt = PartialFrom = -1f;
            RealRoute = RouteText();
            if (route == null || route.Count < 2) { PartialNote = "no_route"; return false; }
            float length = 0f;
            for (int i = 1; i < route.Count; i++) length += Vector3.Distance(route[i - 1], route[i]);
            int s0 = NodeNear(At(0f), 2f, 2f);
            if (s0 >= 0 && V[s0] < Reached) { PartialNote = "way_from_start"; return false; }
            float plus = -1f;
            for (float m = 1f; m <= length; m += .5f)
            {
                int n = NodeNear(At(m), 2.5f, 1.6f);
                if (n >= 0 && V[n] < Reached) { plus = m; break; }
            }
            if (plus < 0f) { PartialNote = "no_way_on_route"; return false; }
            float top = 0f;
            for (int i = 0; i < N; i++) if (V[i] < Reached && V[i] > top) top = V[i];
            float at = top + 60f, found = -1f;
            for (float m = plus - .5f; m >= Mathf.Max(0f, plus - 20f) && found < 0f; m -= .5f)
                if (Band(m, -1f)) found = m;
            // (further back as the stages look: the wardrobe's lanes of chests had no way in whole matches - mr2 12-19 - and the
            // middle line over the drop between them has no floor within 2.5 m: no goals, so no planner in all the section)
            for (float m = plus - 20.5f; m >= Mathf.Max(0f, plus - StageReach) && found < 0f; m -= .5f)
                if (Band(m, -1f)) found = m;
            if (found < 0f) { PartialNote = "no_goals plus_m=" + plus.ToString("0.#"); return false; }
            for (float m = Mathf.Max(0f, found - 2.5f); m <= found + 1e-3f; m += .5f) Band(m, at);
            PartialAt = at;
            PartialFrom = plus;
            Relax(PartGoals);
            int with = 0;
            for (int i = 0; i < N; i++) if (V[i] < Reached) with++;
            var g = P[PartGoals[0]];
            PartialNote = "ok plus_m=" + plus.ToString("0.#") + " band_m=" + Mathf.Max(0f, found - 2.5f).ToString("0.#") + "-" + found.ToString("0.#")
                          + " top_s=" + top.ToString("0") + " goals=" + PartGoals.Count + " goal0=(" + g.x.ToString("0.#") + "," + g.y.ToString("0.#") + ","
                          + g.z.ToString("0.#") + ") with_way=" + with;
            return true;
        }

        // Floor with no way beside the route at `metres` (within 2.5 m of its line, from 4 m under it to 1.2 m over it); `at`
        // >= 0: it becomes the break's goals, at those seconds.
        bool Band(float metres, float at)
        {
            var p = At(metres);
            int cx = Ix(p.x), cz = Iz(p.z), r = Mathf.CeilToInt(2.5f / S);
            bool any = false;
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int ix = cx + dx, iz = cz + dz;
                    if (ix < 0 || iz < 0 || ix >= w || iz >= h) continue;
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                    {
                        if (Shut[n] || V[n] < Reached) continue;
                        float ex = P[n].x - p.x, ez = P[n].z - p.z, dy = P[n].y - p.y;
                        if (ex * ex + ez * ez > 6.25f || dy > 1.2f || dy < -4f) continue;
                        if (at < 0f) return true;
                        V[n] = at;
                        PartGoals.Add(n);
                        any = true;
                    }
                }
            return any;
        }

        // (the metres along its route of the route's point nearest to p: RouteOnlyFor)
        public float AlongOf(Vector3 p) => Along(p);

        // (the break's goals again after a refield)
        void RePartial()
        {
            if (PartialAt < 0f || PartGoals.Count == 0) return;
            var from = new List<int>();
            foreach (int g in PartGoals) if (V[g] >= Reached) { V[g] = PartialAt; from.Add(g); }
            if (from.Count > 0) Relax(from);
            ReStages();
        }

        Vector3 At(float metres)
        {
            float walked = 0f;
            for (int i = 1; i < route.Count; i++)
            {
                float len = Vector3.Distance(route[i - 1], route[i]);
                if (walked + len >= metres && len > 1e-4f) return Vector3.Lerp(route[i - 1], route[i], (metres - walked) / len);
                walked += len;
            }
            return route[route.Count - 1];
        }

        // Every node's seconds, again from those in `from` (theirs have just gone down).
        void Relax(List<int> from)
        {
            RelaxFrom(from);
            RelaxOn(0.0);
        }

        void RelaxFrom(List<int> from)
        {
            Heap.Clear();
            foreach (int n in from) Heap.Push(V[n], n);
        }

        // On with it for about `ms` (0: to the end). True: all done.
        bool RelaxOn(double ms)
        {
            long until = ms > 0 ? System.Diagnostics.Stopwatch.GetTimestamp() + (long)(ms * System.Diagnostics.Stopwatch.Frequency / 1000.0) : 0;
            int taken = 0;
            while (true)
            {
                if (until != 0 && (++taken & 31) == 0 && System.Diagnostics.Stopwatch.GetTimestamp() > until) return false;
                if (!Heap.Pop(out float k, out int b)) return true;
                if (k > V[b]) continue;
                for (int d = 0; d < 8; d++)
                {
                    int a = Nb[b * 8 + d];
                    if (a < 0 || Shut[a] || Nb[a * 8 + ((d + 4) & 7)] != b || Throws(a)) continue;
                    float v = k + Secs(a, (d + 4) & 7, Walk) * .5f * (Risk[a] + Risk[b]);
                    if (v >= V[a] - 1e-4f || v >= Reached) continue;
                    V[a] = v;
                    Via[a] = -1;
                    Heap.Push(v, a);
                }
                for (int l = linkTo[b]; l >= 0; l = linkToNext[l])
                {
                    int a = LA[l];
                    float v = k + LinkCost(l);
                    if (v >= V[a] - 1e-4f || Shut[a] || (Throws(a) && (How)LHow[l] != How.Throw) || !LinkClear(l)) continue;
                    V[a] = v;
                    Via[a] = l;
                    Heap.Push(v, a);
                }
            }
        }

        // A static way failed (a fall off it): it counts for more from now on, for everyone, as anybody who saw it would have it.
        public void LinkFailed(int l)
        {
            if (l < 0 || l >= L) return;
            LFails[l]++;
            refield = true;
        }

        bool refield;
        double refieldAt;

        // The field afresh when a way has failed (every 2 s at most).
        void Refield(double now)
        {
            if (!refield || now < refieldAt) return;
            refield = false;
            refieldAt = now + 2.0;
            for (int i = 0; i < N; i++) { V[i] = Far; Via[i] = -1; }
            foreach (int g in Goals) V[g] = 0f;
            Relax(Goals);
            RePartial();
            Boarded();
            int with = 0, shut = 0;
            for (int i = 0; i < N; i++) { if (V[i] < Reached) with++; if (Shut[i]) shut++; }
            world.Line("way_refield")?.I("sec", Section).I("with_way", with).I("shut", shut).I("goals", Goals.Count).S("glass", GlassText()).End();
        }
    }

    // A binary heap of (key, id), smallest key first; old entries stay in and are skipped by whoever pops them.
    public sealed class WayHeap
    {
        float[] k = new float[4096];
        int[] v = new int[4096];
        int n;

        public int Count => n;
        public void Clear() => n = 0;

        public void Push(float key, int id)
        {
            if (n == k.Length)
            {
                Array.Resize(ref k, n * 2);
                Array.Resize(ref v, n * 2);
            }
            int i = n++;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (k[p] <= key) break;
                k[i] = k[p];
                v[i] = v[p];
                i = p;
            }
            k[i] = key;
            v[i] = id;
        }

        public bool Pop(out float key, out int id)
        {
            if (n == 0) { key = 0f; id = -1; return false; }
            key = k[0];
            id = v[0];
            n--;
            if (n == 0) return true;
            float lk = k[n];
            int lv = v[n], i = 0;
            while (true)
            {
                int c = i * 2 + 1;
                if (c >= n) break;
                if (c + 1 < n && k[c + 1] < k[c]) c++;
                if (k[c] >= lk) break;
                k[i] = k[c];
                v[i] = v[c];
                i = c;
            }
            k[i] = lk;
            v[i] = lv;
            return true;
        }
    }
}
