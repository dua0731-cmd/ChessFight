using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The moving platforms of a section and their timetable (PLANNER_SPEC.md "The timetable"). A deck is a mover with a top that
    // is level at least an eighth of the time: a little floor map in the mover's own frame, read with rays off its own
    // colliders - so a star's petal, a gear with a hole, three planets on one ring are what they are. The timetable: for every
    // 0.1 s of the next 44 s, every change that works then - from a spot of the floor or a deck to a spot of a deck or the
    // floor, by a step, a jump or a dive - from where everything really will be. Backwards through it go the seconds to the
    // section's end from every deck spot and moment; their average wait is what the map's own field counts at a boarding place.
    public sealed partial class WayMap
    {
        public const int K = 512, Ahead = 440;
        const int PoseAhead = 14;
        public const float Dt = .1f, LevelCos = .906f, JumpSpeed = 3.35f, StepGap = .38f, Settle = .25f;
        public const byte HopStep = 0, HopJump = 1, HopDive = 2;

        // One change that works at one step. From / To: a deck's index, -1 the floor; A / B: that deck's cell, or the floor's node.
        public struct Hop
        {
            public short From, To;
            public int A, B;
            public byte How;
            public float Air, Speed;       // s in the air; own speed over what it leaves
        }

        public sealed class Deck
        {
            public int Id;
            public BotEyes.Mover M;
            public Vector3 Up, A, B;       // in the mover's root frame: its up and the grid's two ways across
            public float A0, B0;
            public int Na, Nb;
            public float[] H;              // a cell's height along Up; NaN: nothing to stand on
            public bool[] Full;            // a top there, but no room over it
            public short[] Comp;           // which piece of floor it belongs to
            public float[] In;             // metres to that piece's edge
            public int Comps, Cells;
            public float[] Area;
            public int[] CellSpot;
            public int NS;
            public int[] SpotCell, SNb;
            public Vector3[] SpotP;
            public float SpotStep;
            public int[] Takes, Lands;     // cells: where to leave from (round its edge), where to come down (inside it)
            public Vector3[] TakeP, LandP;
            public readonly List<Up> Ups = new List<Up>();   // its own climbs, piece to piece
            public Vector3 Mid;
            public float Radius, SpotReach;   // from Mid to its furthest take-off; to its furthest spot, and 2 cm
            // the ring of steps
            public readonly Vector3[] Pos = new Vector3[K];
            public readonly Quaternion[] Rot = new Quaternion[K];
            public readonly bool[] Level = new bool[K];
            public int W;                  // words a row of Ok
            public ulong[] Ok;             // a row of bits a step: at which spots someone can stand then
            public float[] V;              // a row a step: seconds to the end from each spot then
            public ulong[] Plain;          // the last row worked out, before any danger took spots from it, and its step
            public long PlainAt = long.MinValue;
            public ulong[] Piece;          // a row of bits a piece of floor: its spots
            public float[] End;            // the same at the window's far end: the average
            public float[] EndWork;        // a solve's own far end while it runs (End stays the last one's for the readers)
            public readonly List<int> Boards = new List<int>(), Leaves = new List<int>();   // floor nodes to board from / to get off to
            public readonly List<Deck> Near = new List<Deck>();
            public readonly List<BotEyes.Mover> Threats = new List<BotEyes.Mover>();
            public bool Dead;
            public int FloorTries, FloorNear, FloorSteps, FloorJumps, FloorShut, LandsOk, TakesOk;   // diagnostics: boarding from the floor

            // Where one leaves the deck at an edge cell: a hand further out than the cell's middle.
            public Vector3 TakeOff(int cell)
            {
                for (int i = 0; i < Takes.Length; i++) if (Takes[i] == cell) return TakeP[i];
                return Local(cell);
            }

            public Vector3 Local(int cell) => A * (A0 + (cell % Na + .5f) * S) + B * (B0 + (cell / Na + .5f) * S) + Up * H[cell];

            // The cell under a point of the root's frame (near its floor: within `tol` along Up); -1 none.
            public int CellAt(Vector3 local, float tol = .6f)
            {
                int ia = Mathf.FloorToInt((Vector3.Dot(local, A) - A0) / S), ib = Mathf.FloorToInt((Vector3.Dot(local, B) - B0) / S);
                if (ia < 0 || ib < 0 || ia >= Na || ib >= Nb) return -1;
                int c = ib * Na + ia;
                return Comp[c] >= 0 && Mathf.Abs(Vector3.Dot(local, Up) - H[c]) <= tol ? c : -1;
            }

            public Vector3 At(Vector3 local, long k) { int r = (int)(k & (K - 1)); return Pos[r] + Rot[r] * local; }

            public Vector3 At(Vector3 local, double t)
            {
                double kf = t / Dt;
                long k = (long)Math.Floor(kf);
                return Vector3.LerpUnclamped(At(local, k), At(local, k + 1), (float)(kf - k));
            }

            public Vector3 Vel(Vector3 local, long k) => (At(local, k + 1) - At(local, k - 1)) * 5f;

            public Vector3 ToLocal(Vector3 world, double t)
            {
                long k = (long)Math.Floor(t / Dt);
                float f = (float)(t / Dt - k);
                int a = (int)(k & (K - 1)), b = (int)((k + 1) & (K - 1));
                var p = Vector3.LerpUnclamped(Pos[a], Pos[b], f);
                var q = Quaternion.SlerpUnclamped(Rot[a], Rot[b], f);
                return Quaternion.Inverse(q) * (world - p);
            }

            public bool Stands(int spot, long k) => (Ok[(int)(k & (K - 1)) * W + (spot >> 6)] >> (spot & 63) & 1UL) != 0;
            public float Value(int spot, long k) => V[(int)(k & (K - 1)) * NS + spot];

            // Someone can stand somewhere on that piece of its floor at that step.
            public bool Alive(int piece, long k)
            {
                int r = (int)(k & (K - 1)) * W;
                for (int i = 0; i < W; i++) if ((Ok[r + i] & Piece[piece * W + i]) != 0) return true;
                return false;
            }
        }

        public readonly List<Deck> Decks = new List<Deck>();
        readonly Dictionary<int, Deck> deckOf = new Dictionary<int, Deck>();   // a mover's id
        readonly List<BotEyes.Mover> movers = new List<BotEyes.Mover>();
        public long KNow = long.MinValue, KTop, KSolved;       // steps filled: [KNow, KTop); solved up to KSolved
        long kPose, kSpots;                                    // poses and standing spots filled up to (a change looks up to 11 steps on)
        readonly Hop[][] hops = new Hop[K][];
        readonly int[] hopN = new int[K];
        // floor nodes one boards from
        public readonly List<int> Ports = new List<int>();
        int[] portOf;
        float[] portVal = new float[0], portMean = new float[0];
        int[] portBest = new int[0];
        readonly Dictionary<int, int> hopFails = new Dictionary<int, int>();

        public Deck DeckOf(BotEyes.Mover m) => m != null && deckOf.TryGetValue(m.Id, out var d) ? d : null;
        public int PortOf(int node) => node >= 0 && node < N ? portOf[node] : -1;
        public float PortValue(int port, long k) => portVal[(int)(k & (K - 1)) * Ports.Count + port];
        public Hop PortHop(int port, long k) => hops[k & (K - 1)][portBest[(int)(k & (K - 1)) * Ports.Count + port]];
        public float DeckGo(Deck d, int spot, long k) => k < KSolved ? d.Value(spot, k) : d.End[spot];
        public int HopCount(long k) => hopN[k & (K - 1)];
        public Hop HopAt(long k, int i) => hops[k & (K - 1)][i];

        // ------------------------------------------------------------------ a mover's floor

        static readonly Collider[] roomHits = new Collider[64];

        void MakeDecks(double now)
        {
            eyes.InSection(Section, movers);
            var cols = new List<Collider>();
            foreach (var m in movers)
            {
                if (!m.Exact || !m.Present || !m.Prepared) continue;
                Deck d;
                try { d = MakeDeck(m, now, cols); }
                catch (Exception e)
                {
                    world.Line("way_error")?.S("what", "deck").S("name", m.Name).S("msg", e.GetType().Name + ": " + e.Message).End();
                    continue;
                }
                if (d == null) continue;
                d.Id = Decks.Count;
                Decks.Add(d);
                deckOf[m.Id] = d;
            }
        }

        // Which way of the root's frame is up most of the time.
        bool BestUp(BotEyes.Mover m, double now, out Vector3 up)
        {
            const int n = 110;
            var ups = new Vector3[n];
            var mean = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                ups[i] = Quaternion.Inverse(eyes.PoseFar(m, now + i * .4, out _).rotation) * Vector3.up;
                mean += ups[i];
            }
            var tries = new List<Vector3> { ups[0], Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            if (mean.magnitude > .3f * n) tries.Add(mean.normalized);
            up = Vector3.up;
            int best = 0;
            foreach (var t in tries)
            {
                int c = 0;
                for (int i = 0; i < n; i++) if (Vector3.Dot(ups[i], t) > LevelCos) c++;
                if (c > best + 1) { best = c; up = t; }
            }
            return best >= n / 8;
        }

        Deck MakeDeck(BotEyes.Mover m, double now, List<Collider> cols)
        {
            if (!BestUp(m, now, out var up)) return null;
            eyes.CollidersOf(m, cols);
            if (cols.Count == 0) return null;
            var d = new Deck { M = m, Up = up };
            d.A = Mathf.Abs(up.x) < .8f ? Vector3.right : Vector3.forward;
            d.A = (d.A - up * Vector3.Dot(d.A, up)).normalized;
            d.B = Vector3.Cross(up, d.A);
            float a0 = float.MaxValue, a1 = float.MinValue, b0 = a0, b1 = a1, u0 = a0, u1 = a1;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? m.LocalMin.x : m.LocalMax.x, (i & 2) == 0 ? m.LocalMin.y : m.LocalMax.y, (i & 4) == 0 ? m.LocalMin.z : m.LocalMax.z);
                float a = Vector3.Dot(c, d.A), b = Vector3.Dot(c, d.B), u = Vector3.Dot(c, up);
                a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a);
                b0 = Mathf.Min(b0, b); b1 = Mathf.Max(b1, b);
                u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u);
            }
            d.Na = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / S - .01f));
            d.Nb = Mathf.Max(1, Mathf.CeilToInt((b1 - b0) / S - .01f));
            if (d.Na * d.Nb > 40000) return null;
            d.A0 = (a0 + a1) * .5f - d.Na * S * .5f;
            d.B0 = (b0 + b1) * .5f - d.Nb * S * .5f;
            int cells = d.Na * d.Nb;
            d.H = new float[cells];
            d.Full = new bool[cells];
            d.Comp = new short[cells];
            d.In = new float[cells];
            var pose = BotEyes.PhysicsPose(m);
            var wup = pose.rotation * up;
            var mine = new HashSet<int>();
            foreach (var c in cols) mine.Add(c.GetInstanceID());
            for (int c = 0; c < cells; c++)
            {
                d.H[c] = float.NaN;
                d.Comp[c] = -1;
                var foot = d.A * (d.A0 + (c % d.Na + .5f) * S) + d.B * (d.B0 + (c / d.Na + .5f) * S);
                var from = pose.position + pose.rotation * (foot + up * (u1 + .1f));
                var ray = new Ray(from, -wup);
                float best = float.MaxValue;
                foreach (var col in cols)
                {
                    if (!col.enabled || !col.Raycast(ray, out var hit, u1 - u0 + .2f) || hit.distance >= best) continue;
                    best = hit.distance;
                    d.H[c] = Vector3.Dot(hit.normal, wup) > .8f ? u1 + .1f - hit.distance : float.NaN;
                }
                if (float.IsNaN(d.H[c])) continue;
                var feet = pose.position + pose.rotation * (foot + up * d.H[c]);
                int n = Physics.OverlapCapsuleNonAlloc(feet + wup * (BotEyes.RoomLift + BotEyes.RoomRadius), feet + wup * (BotEyes.RoomHeight - BotEyes.RoomRadius),
                                                       BotEyes.RoomRadius, roomHits, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (roomHits[i] != null && mine.Contains(roomHits[i].GetInstanceID())) { d.Full[c] = true; break; }
            }
            if (!Pieces(d)) return null;
            Inset(d);
            if (m.MaxSpeed > 1.5f && !Narrow(d)) return null;
            Spots(d);
            DeckClimbs(d, cols, pose);
            return d;
        }

        // A moving piece less than 0.6 m across (a bar's arm, a gate's top) is no place to stand: it goes. False: nothing is left.
        static bool Narrow(Deck d)
        {
            var deep = new float[d.Comps];
            for (int c = 0; c < d.H.Length; c++) if (d.Comp[c] >= 0) deep[d.Comp[c]] = Mathf.Max(deep[d.Comp[c]], d.In[c]);
            var to = new short[d.Comps];
            var area = new List<float>();
            for (int p = 0; p < d.Comps; p++)
            {
                to[p] = -1;
                if (deep[p] < .36f) continue;
                to[p] = (short)area.Count;
                area.Add(d.Area[p]);
            }
            if (area.Count == d.Comps) return true;
            d.Cells = 0;
            for (int c = 0; c < d.H.Length; c++)
            {
                if (d.Comp[c] < 0) continue;
                d.Comp[c] = to[d.Comp[c]];
                if (d.Comp[c] < 0) { d.H[c] = float.NaN; d.In[c] = 0f; } else d.Cells++;
            }
            d.Comps = area.Count;
            d.Area = area.ToArray();
            return d.Comps > 0;
        }

        static int Cell(Deck d, int c, int dir, int by)
        {
            int ia = c % d.Na + DX[dir] * by, ib = c / d.Na + DZ[dir] * by;
            return ia < 0 || ib < 0 || ia >= d.Na || ib >= d.Nb ? -1 : ib * d.Na + ia;
        }

        // The pieces of floor one can walk about on (a cell's neighbours within a step), too small ones dropped.
        bool Pieces(Deck d)
        {
            int cells = d.H.Length;
            var stack = new Stack<int>();
            var members = new List<int>();
            var area = new List<float>();
            for (int c = 0; c < cells; c++)
            {
                if (float.IsNaN(d.H[c]) || d.Full[c] || d.Comp[c] != -1) continue;
                members.Clear();
                d.Comp[c] = -2;
                stack.Push(c);
                while (stack.Count > 0)
                {
                    int x = stack.Pop();
                    members.Add(x);
                    for (int k = 0; k < 8; k++)
                    {
                        int y = Cell(d, x, k, 1);
                        if (y < 0 || float.IsNaN(d.H[y]) || d.Full[y] || d.Comp[y] != -1 || Mathf.Abs(d.H[y] - d.H[x]) > StepUp) continue;
                        d.Comp[y] = -2;
                        stack.Push(y);
                    }
                }
                bool keep = members.Count >= 4;
                foreach (int x in members) { if (keep) d.Comp[x] = (short)area.Count; else { d.Comp[x] = -1; d.H[x] = float.NaN; } }
                if (!keep) continue;
                d.Cells += members.Count;
                area.Add(members.Count * S * S);
            }
            d.Comps = area.Count;
            d.Area = area.ToArray();
            return d.Comps > 0;
        }

        void Inset(Deck d)
        {
            Heap.Clear();
            for (int c = 0; c < d.H.Length; c++)
            {
                d.In[c] = d.Comp[c] >= 0 ? 3f : 0f;
                if (d.Comp[c] >= 0 && EdgeCell(d, c)) { d.In[c] = .12f; Heap.Push(.12f, c); }
            }
            while (Heap.Pop(out float k, out int c))
            {
                if (k > d.In[c]) continue;
                for (int i = 0; i < 8; i++)
                {
                    int y = Cell(d, c, i, 1);
                    if (y < 0 || d.Comp[y] != d.Comp[c]) continue;
                    float v = k + DL[i];
                    if (v >= d.In[y]) continue;
                    d.In[y] = v;
                    Heap.Push(v, y);
                }
            }
        }

        // A cell with a drop beside it (a wall or a rail beside it is none).
        static bool EdgeCell(Deck d, int c)
        {
            for (int i = 0; i < 8; i += 2)
            {
                int y = Cell(d, c, i, 1);
                if (y < 0 || float.IsNaN(d.H[y]) || d.H[y] < d.H[c] - StepDown) return true;
            }
            return false;
        }

        void Spots(Deck d)
        {
            int st = d.Cells <= 90 ? 1 : d.Cells <= 500 ? 2 : 3;
            d.SpotStep = st * S;
            var spots = new List<int>();
            var isSpot = new int[d.H.Length];
            var has = new bool[d.Comps];
            for (int c = 0; c < d.H.Length; c++)
            {
                isSpot[c] = -1;
                if (d.Comp[c] < 0 || c % d.Na % st != st / 2 || c / d.Na % st != st / 2) continue;
                isSpot[c] = spots.Count;
                spots.Add(c);
                has[d.Comp[c]] = true;
            }
            for (int p = 0; p < d.Comps; p++)
            {
                if (has[p]) continue;
                int best = -1;
                for (int c = 0; c < d.H.Length; c++) if (d.Comp[c] == p && (best < 0 || d.In[c] > d.In[best])) best = c;
                isSpot[best] = spots.Count;
                spots.Add(best);
            }
            d.NS = spots.Count;
            d.SpotCell = spots.ToArray();
            d.SpotP = new Vector3[d.NS];
            d.SNb = new int[d.NS * 8];
            for (int s = 0; s < d.NS; s++)
            {
                int c = d.SpotCell[s];
                d.SpotP[s] = d.Local(c);
                for (int i = 0; i < 8; i++)
                {
                    d.SNb[s * 8 + i] = -1;
                    bool clear = true;
                    int at = c;
                    for (int by = 1; by <= st && clear; by++)
                    {
                        int y = Cell(d, c, i, by);
                        clear = y >= 0 && d.Comp[y] == d.Comp[c] && Mathf.Abs(d.H[y] - d.H[at]) <= StepUp;
                        at = y;
                    }
                    if (clear && isSpot[at] >= 0) d.SNb[s * 8 + i] = isSpot[at];
                }
            }
            d.CellSpot = new int[d.H.Length];
            for (int c = 0; c < d.H.Length; c++)
            {
                d.CellSpot[c] = -1;
                if (d.Comp[c] < 0) continue;
                float bd = float.MaxValue;
                var p = d.Local(c);
                for (int s = 0; s < d.NS; s++)
                {
                    if (d.Comp[d.SpotCell[s]] != d.Comp[c]) continue;
                    float q = (d.SpotP[s] - p).sqrMagnitude;
                    if (q < bd) { bd = q; d.CellSpot[c] = s; }
                }
            }
            // where to leave from: round each piece's edge, 0.45 m apart; where to come down: as far in as it goes, up to 0.5 m
            // (on a narrow piece - a waiter's tray, a ring 0.7 m wide round its plate stack - 0.6 of its depth: at 0.8 the 0.25 m
            // grid left two cells, both beyond the stack from the counter, out of a jump's reach)
            float apart = d.Cells > 1500 ? .9f : .45f;
            var takes = new List<int>();
            var lands = new List<int>();
            for (int p = 0; p < d.Comps; p++)
            {
                float deep = 0f;
                for (int c = 0; c < d.H.Length; c++) if (d.Comp[c] == p) deep = Mathf.Max(deep, d.In[c]);
                float want = Mathf.Min(.5f, deep * .6f);
                int t0 = takes.Count, l0 = lands.Count;
                for (int c = 0; c < d.H.Length; c++)
                {
                    if (d.Comp[c] != p) continue;
                    if (d.In[c] < .2f && Spaced(d, takes, t0, c, apart)) takes.Add(c);
                    if (d.In[c] >= want - 1e-3f && Spaced(d, lands, l0, c, apart)) lands.Add(c);
                }
            }
            d.Takes = takes.ToArray();
            d.Lands = lands.ToArray();
            d.TakeP = new Vector3[d.Takes.Length];
            d.LandP = new Vector3[d.Lands.Length];
            for (int i = 0; i < d.Takes.Length; i++) d.TakeP[i] = d.Local(d.Takes[i]) + Outward(d, d.Takes[i]) * EdgeOut;
            for (int i = 0; i < d.Lands.Length; i++) d.LandP[i] = d.Local(d.Lands[i]);
            foreach (var p in d.SpotP) d.Mid += p / d.NS;
            foreach (var p in d.SpotP) d.SpotReach = Mathf.Max(d.SpotReach, (p - d.Mid).magnitude + .02f);
            foreach (var p in d.TakeP) d.Radius = Mathf.Max(d.Radius, (p - d.Mid).magnitude);
            d.W = (d.NS + 63) >> 6;
            d.Ok = new ulong[d.W * K];
            d.Plain = new ulong[d.W];
            d.V = new float[d.NS * K];
            d.Piece = new ulong[d.Comps * d.W];
            for (int s = 0; s < d.NS; s++) d.Piece[d.Comp[d.SpotCell[s]] * d.W + (s >> 6)] |= 1UL << (s & 63);
            d.End = new float[d.NS];
            for (int s = 0; s < d.NS; s++) d.End[s] = Far;
        }

        const float EdgeOut = .08f;

        // Which way the drop beside an edge cell is (in the root's frame).
        static Vector3 Outward(Deck d, int c)
        {
            var v = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                int y = Cell(d, c, i, 1);
                if (y < 0 || float.IsNaN(d.H[y]) || d.H[y] < d.H[c] - StepDown) v += (d.A * DX[i] + d.B * DZ[i]).normalized;
            }
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.zero;
        }

        static bool Spaced(Deck d, List<int> list, int from, int c, float apart)
        {
            var p = d.Local(c);
            for (int i = from; i < list.Count; i++) if ((d.Local(list[i]) - p).sqrMagnitude < apart * apart - 1e-4f) return false;
            return true;
        }

        // ------------------------------------------------------------------ the timetable

        // The timetable a piece at a time (Build's pieces: each yield names the Spent slot of the piece just done; 0 - 2 count
        // in b_table too). The same steps in the same order as the whole of it at once: Fill's poses, then its spots, then its
        // hops, and each solve round a slice at a time.
        IEnumerable<int> TimetableSteps(double now)
        {
            portOf = new int[N];
            for (int i = 0; i < N; i++) portOf[i] = -1;
            for (int r = 0; r < K; r++) hops[r] = new Hop[32];
            MakeDecks(now);
            KNow = (long)Math.Floor(now / Dt);
            kPose = KNow - 1;
            kSpots = KTop = KNow;
            yield return 11;
            for (; kPose < KNow + Ahead + PoseAhead; kPose++)
            {
                foreach (var d in Decks) StepPose(d, kPose);
                if ((kPose & 7) == 0) yield return 0;
            }
            foreach (var d in Decks)
            {
                MakePorts(d);
                foreach (var m in movers) if (m != d.M && m.HasSwept && Meet(m.Swept, d.M.Swept, 1f)) d.Threats.Add(m);
                foreach (var o in Decks) if (o != d && Meet(o.M.Swept, d.M.Swept, 3.2f)) d.Near.Add(o);
                yield return 11;
            }
            portVal = new float[Ports.Count * K];
            portBest = new int[Ports.Count * K];
            portMean = new float[Ports.Count];
            // (Fill(KNow + Ahead))
            long top = KNow + Ahead;
            for (; kPose < top + PoseAhead; kPose++) foreach (var d in Decks) StepPose(d, kPose);
            for (; kSpots < top + 11; kSpots++)
                foreach (var d in Decks)
                    if (!d.Dead)
                    {
                        StepSpots(d, kSpots);
                        yield return 1;
                    }
            for (; KTop < top; KTop++)
            {
                StepHops(KTop);
                yield return 2;
            }
            int rounds = 0;
            for (; rounds < 14; rounds++)
            {
                SolveBegin();
                while (!SolveSome(BuildSliceMs)) yield return 11;
                bool more = Boarded();
                yield return 11;
                if (!more && rounds > 0) break;
            }
            // (-botWayPartial: no way from the start - the break's goals, and the decks solved again for them, before any is
            // judged dead: a dead deck gets no spots, hops or danger marks from here on)
            if (WayWorld.Partial && !ToRoute && FindPartial())
                do   // (and a break before each way found so far: WayMap.Stages.cs)
                    for (int again = 0; again < 14; again++)
                    {
                        SolveBegin();
                        while (!SolveSome(BuildSliceMs)) yield return 11;
                        bool more = Boarded();
                        rounds++;
                        yield return 11;
                        if (!more && again > 0) break;
                    }
                while (NextStage());
            int dead = 0, total = 0;
            foreach (var d in Decks)
            {
                d.Dead = true;
                foreach (float e in d.End) if (e < Reached) { d.Dead = false; break; }
                if (d.Dead) dead++;
            }
            for (int r = 0; r < K; r++) total += hopN[r];
            BuildText += $" decks={Decks.Count} dead={dead} ports={Ports.Count} hops={total} rounds={rounds}";
        }

        // The window filled up to `top`.
        void Fill(long top)
        {
            long a = Stopwatch.GetTimestamp();
            for (; kPose < top + PoseAhead; kPose++) foreach (var d in Decks) StepPose(d, kPose);
            long b = Stopwatch.GetTimestamp();
            for (; kSpots < top + 11; kSpots++) foreach (var d in Decks) if (!d.Dead) StepSpots(d, kSpots);
            long c = Stopwatch.GetTimestamp();
            for (; KTop < top; KTop++) StepHops(KTop);
            Spent[0] += b - a;
            Spent[1] += c - b;
            Spent[2] += Stopwatch.GetTimestamp() - c;
        }

        static bool Meet(Bounds a, Bounds b, float by)
        {
            a.Expand(by * 2f);
            return a.Intersects(b);
        }

        // A step's pose; not level: tipped too far, or on its way through a cut to another place.
        void StepPose(Deck d, long k)
        {
            int r = (int)(k & (K - 1)), q = (int)((k - 1) & (K - 1));
            var p = eyes.PoseFar(d.M, k * (double)Dt, out _);
            d.Pos[r] = p.position;
            d.Rot[r] = p.rotation;
            d.Level[r] = Vector3.Dot(p.rotation * d.Up, Vector3.up) > LevelCos;
            if (k <= KNow - 1) return;
            var a = d.Pos[q] + d.Rot[q] * d.Mid;
            var b = d.Pos[r] + d.Rot[r] * d.Mid;
            if ((a - b).sqrMagnitude > 1.44f) d.Level[q] = d.Level[r] = false;
        }

        // The floor nodes within a jump of where its edge passes: to board from (a drop's edge, or beside it), to get off to.
        void MakePorts(Deck d)
        {
            var swept = new Dictionary<long, Vector4>();
            for (long k = KNow; k < KNow + Ahead; k += 3)
            {
                if (!d.Level[k & (K - 1)]) continue;
                foreach (var t in d.TakeP)
                {
                    var p = d.At(t, k);
                    long key = ((long)Mathf.FloorToInt(p.x * 2f) << 32) ^ (uint)Mathf.FloorToInt(p.z * 2f);
                    if (swept.TryGetValue(key, out var v)) swept[key] = new Vector4(v.x, v.y, Mathf.Min(v.z, p.y), Mathf.Max(v.w, p.y));
                    else swept[key] = new Vector4(p.x, p.z, p.y, p.y);
                }
            }
            var near = new Dictionary<int, float>();
            int reach = Mathf.CeilToInt(3.1f / S);
            foreach (var v in swept.Values)
            {
                int cx = Ix(v.x), cz = Iz(v.y);
                for (int dz = -reach; dz <= reach; dz++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int ix = cx + dx, iz = cz + dz;
                        if (ix < 0 || iz < 0 || ix >= w || iz >= h) continue;
                        for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                        {
                            if (Shut[n]) continue;
                            float y = P[n].y;
                            if (v.z - y > JumpUp + .3f && y - v.w > JumpUp + .3f) continue;
                            if (v.z - y > JumpUp + .3f || y - v.w > JumpUp + .3f || v.w - y < -3.2f || y - v.z < -3.4f) continue;
                            float ex = P[n].x - v.x, ez = P[n].z - v.y, dist = Mathf.Sqrt(ex * ex + ez * ez);
                            if (dist > 3.1f) continue;
                            if (!near.TryGetValue(n, out float had) || dist < had) near[n] = dist;
                        }
                    }
            }
            var board = new Dictionary<long, (int n, float s)>();
            var leave = new Dictionary<long, (int n, float s)>();
            foreach (var kv in near)
            {
                int n = kv.Key;
                long key = ((long)Mathf.FloorToInt(P[n].x * 2f) << 40) ^ ((long)(Mathf.FloorToInt(P[n].z * 2f) & 0xFFFFF) << 16) ^ (Mathf.RoundToInt(P[n].y * 2f) & 0xFFFF);
                if (Edge[n] <= .2f || kv.Value <= .9f)
                    if (!board.TryGetValue(key, out var b) || kv.Value < b.s) board[key] = (n, kv.Value);
                bool inner = Edge[n] >= .37f || Ridge(n) || kv.Value <= .9f;
                float s = kv.Value + Mathf.Abs(Edge[n] - .5f);
                if (inner && (!leave.TryGetValue(key, out var l) || s < l.s)) leave[key] = (n, s);
            }
            Take(board, d.Boards, 150);
            Take(leave, d.Leaves, 150);
            foreach (int n in d.Boards)
                if (portOf[n] < 0) { portOf[n] = Ports.Count; Ports.Add(n); }
        }

        static void Take(Dictionary<long, (int n, float s)> from, List<int> into, int most)
        {
            var list = new List<(int n, float s)>(from.Values);
            list.Sort((a, b) => a.s != b.s ? a.s.CompareTo(b.s) : a.n.CompareTo(b.n));
            for (int i = 0; i < list.Count && i < most; i++) into.Add(list[i].n);
        }

        // On a ledge too narrow to be half a metre from its edge: its middle.
        bool Ridge(int n)
        {
            for (int d = 0; d < 8; d++) { int j = Nb[n * 8 + d]; if (j >= 0 && !Shut[j] && Edge[j] > Edge[n] + .01f) return false; }
            return true;
        }

        // Which of its spots someone can stand on at step k: level, out of the water, nothing of the course or of another mover there.
        void StepSpots(Deck d, long k)
        {
            int r = (int)(k & (K - 1)), row = r * d.W;
            for (int i = 0; i < d.W; i++) d.Ok[row + i] = 0UL;
            if (!d.Level[r]) return;
            // (a deck that has not moved since the step before, with nothing moving near it, stands as it stood)
            int q = (int)((k - 1) & (K - 1));
            if (d.Threats.Count == 0 && d.PlainAt == k - 1 && d.Level[q] && d.Pos[q] == d.Pos[r] && d.Rot[q] == d.Rot[r])
            {
                for (int i = 0; i < d.W; i++) d.Ok[row + i] = d.Plain[i];
                d.PlainAt = k;
                return;
            }
            eyes.CloseTo(d.Threats, d.Pos[r] + d.Rot[r] * d.Mid, d.SpotReach, k * (double)Dt, .3f, .27f, d.M);
            for (int s = 0; s < d.NS; s++)
            {
                var p = d.Pos[r] + d.Rot[r] * d.SpotP[s];
                if (eyes.Hazard(p) || eyes.Roomless(p) || eyes.MeetsClose(p)) continue;
                d.Ok[row + (s >> 6)] |= 1UL << (s & 63);
            }
            for (int i = 0; i < d.W; i++) d.Plain[i] = d.Ok[row + i];
            d.PlainAt = k;
        }

        // ---------------------------------------------------------------- the changes of one step

        struct Best
        {
            public int Key, A, B;
            public byte How;
            public float Score, Air, Speed;
            public Vector3 At, Own;        // the take-off spot and the own velocity there
        }

        readonly Best[] bests = new Best[48];
        int bestN;
        Vector3[] tp = new Vector3[64], tc = new Vector3[64], lp = new Vector3[64], lv = new Vector3[64];
        bool[] tok = new bool[64], lok = new bool[64];

        // The two best of each kind of change (a key: which piece of floor to which).
        void Offer(int key, int a, int b, byte how, float score, float air, float speed, Vector3 at, Vector3 own)
        {
            int n = 0, worst = -1;
            for (int i = 0; i < bestN; i++)
            {
                if (bests[i].Key != key) continue;
                n++;
                if (worst < 0 || bests[i].Score > bests[worst].Score) worst = i;
            }
            int put;
            if (n < 2 && bestN < bests.Length) put = bestN++;
            else if (worst >= 0 && score < bests[worst].Score) put = worst;
            else return;
            bests[put] = new Best { Key = key, A = a, B = b, How = how, Score = score, Air = air, Speed = speed, At = at, Own = own };
        }

        void Room(int n)
        {
            if (n <= tp.Length) return;
            int m = n * 2;
            tp = new Vector3[m]; tc = new Vector3[m]; lp = new Vector3[m]; lv = new Vector3[m];
            tok = new bool[m]; lok = new bool[m];
        }

        void StepHops(long k)
        {
            int r = (int)(k & (K - 1));
            hopN[r] = 0;
            for (int p = 0, row = r * Ports.Count; p < Ports.Count; p++) portVal[row + p] = Far;
            double t = k * (double)Dt;
            foreach (var a in Decks)
            {
                if (a.Dead || !a.Level[r]) continue;
                Room(Mathf.Max(a.Takes.Length, a.Lands.Length));
                bool any = false;
                for (int i = 0; i < a.Takes.Length; i++)
                {
                    tok[i] = a.Stands(a.CellSpot[a.Takes[i]], k);
                    if (!tok[i]) continue;
                    any = true;
                    tp[i] = a.At(a.TakeP[i], k);
                    tc[i] = a.Vel(a.TakeP[i], k);
                }
                if (!any) continue;
                var mid = a.At(a.Mid, k);
                if (a.Ups.Count > 0) StepClimbs(a, k, r);
                ToFloor(a, k, t, r, mid);
                foreach (var b in a.Near) if (!b.Dead) ToDeck(a, b, k, t, r, mid);
            }
            foreach (var b in Decks) if (!b.Dead) FromFloor(b, k, t, r);
        }

        void Put(int r, int from, int to, in Best b)
        {
            if (hopN[r] == hops[r].Length) Array.Resize(ref hops[r], hopN[r] * 2);
            hops[r][hopN[r]++] = new Hop { From = (short)from, To = (short)to, A = b.A, B = b.B, How = b.How, Air = b.Air, Speed = b.Speed };
        }

        // How far a landing spot (dy over the take-off) can be at most, seen from the take-off's own frame.
        static float ReachOf(float dy) => JumpSpeed * (dy < 0f ? .72f - dy * .26f : .72f) + .22f;

        // Nothing in the way of a flight from p at own + carried speed `v` (world, level) with the kick `up`.
        bool Open(Vector3 p, Vector3 v, float up, float air, double t, BotEyes.Mover from, BotEyes.Mover to, List<BotEyes.Mover> near)
        {
            for (int i = 1; i <= 4; i++)
            {
                float s = air * i / 4.6f;
                var q = new Vector3(p.x + v.x * s, p.y + FeetAt(s, up), p.z + v.z * s);
                if (eyes.Roomless(q) || eyes.MeetsMover(near, q, t + s, .3f, .12f, from, to)) return false;
            }
            return true;
        }

        void ToFloor(Deck a, long k, double t, int r, Vector3 mid)
        {
            bestN = 0;
            float far = a.Radius + 3.2f;
            foreach (int n in a.Leaves)
            {
                var q = P[n];
                float mx = q.x - mid.x, mz = q.z - mid.z;
                if (mx * mx + mz * mz > far * far) continue;
                for (int i = 0; i < a.Takes.Length; i++)
                {
                    if (!tok[i]) continue;
                    float dx = q.x - tp[i].x, dz = q.z - tp[i].z, dy = q.y - tp[i].y, d2 = dx * dx + dz * dz;
                    if (d2 > 14f || dy > JumpUp + .3f || dy < -DropMax) continue;
                    // (a floor's own bests every 4 m: where one gets off a thing that goes along a dock matters)
                    int key = a.Comp[a.Takes[i]] * 4096 + (Region[n] * 16 + (Mathf.FloorToInt(q.x * .25f) & 3) * 4 + (Mathf.FloorToInt(q.z * .25f) & 3)) % 4096;
                    if (d2 <= StepGap * StepGap && Mathf.Abs(dy) <= StepUp)
                    {
                        float gap = Mathf.Sqrt(d2);
                        Offer(key, a.Takes[i], n, HopStep, gap * .5f - 1f, .15f + gap / RunTop, 1.5f, tp[i], Vector3.zero);
                        continue;
                    }
                    float up = Kick + tc[i].y, air = AirTime(dy, up);
                    if (air < .2f) continue;
                    float ox = dx / air - tc[i].x, oz = dz / air - tc[i].z, sp = Mathf.Sqrt(ox * ox + oz * oz);
                    if (sp > JumpSpeed) continue;
                    float vx = dx / air, vz = dz / air, stop = (vx * vx + vz * vz) / 58f + .15f;
                    Offer(key, a.Takes[i], n, HopJump, sp + Mathf.Max(0f, stop - Edge[n]) * 1.5f, air, sp, tp[i], new Vector3(vx, up, vz));
                }
            }
            for (int i = 0; i < bestN; i++)
            {
                var b = bests[i];
                if (b.How == HopJump && (!RunUp(a, b, k) || !Open(b.At, b.Own, b.Own.y, b.Air, t, a.M, null, a.Threats))) continue;
                Put(r, a.Id, -1, b);
            }
        }

        // A fast jump off a deck needs half a metre of it to run at the edge on.
        bool RunUp(Deck a, in Best b, long k)
        {
            if (b.Speed <= 2.2f) return true;
            var c = a.Vel(a.Local(b.A), k);
            var own = new Vector3(b.Own.x - c.x, 0f, b.Own.z - c.z);
            if (own.sqrMagnitude < 1e-4f) return true;
            var back = b.At - own.normalized * .45f;
            int r = (int)(k & (K - 1));
            return a.CellAt(Quaternion.Inverse(a.Rot[r]) * (back - a.Pos[r])) >= 0;
        }

        void ToDeck(Deck a, Deck b, long k, double t, int r, Vector3 mid)
        {
            long kl = k + 6;
            if (!b.Level[kl & (K - 1)]) return;
            var mb = b.At(b.Mid, kl);
            float span = a.Radius + b.Radius + 3.4f, ex = mb.x - mid.x, ez = mb.z - mid.z;
            var va = a.Vel(a.Mid, k);
            ex -= va.x * .6f;
            ez -= va.z * .6f;
            if (ex * ex + ez * ez > span * span) return;
            bestN = 0;
            float fastest = 0f;
            Room(Mathf.Max(a.Takes.Length, Mathf.Max(b.Lands.Length, b.Takes.Length)));
            for (int j = 0; j < b.Lands.Length; j++)
            {
                lok[j] = b.Stands(b.CellSpot[b.Lands[j]], kl) && b.Stands(b.CellSpot[b.Lands[j]], kl + 4);
                if (!lok[j]) continue;
                lp[j] = b.At(b.LandP[j], kl);
                lv[j] = b.Vel(b.LandP[j], kl);
                fastest = Mathf.Max(fastest, Mathf.Abs(lv[j].x) + Mathf.Abs(lv[j].z));
            }
            for (int i = 0; i < a.Takes.Length; i++)
            {
                if (!tok[i]) continue;
                float up = Kick + tc[i].y, cut = (Mathf.Abs(tc[i].x) + Mathf.Abs(tc[i].z) + fastest) * .12f;
                int ka = a.Comp[a.Takes[i]] * 256;
                for (int j = 0; j < b.Lands.Length; j++)
                {
                    if (!lok[j]) continue;
                    float ux = lp[j].x + lv[j].x * .1f - tp[i].x - tc[i].x * .7f, uz = lp[j].z + lv[j].z * .1f - tp[i].z - tc[i].z * .7f;
                    float uy = lp[j].y - tp[i].y, far = ReachOf(uy) + cut;
                    if (ux * ux + uz * uz > far * far || uy > 1.4f) continue;
                    float air = AirTime(uy, up);
                    if (air < .2f) continue;
                    air = AirTime(uy + lv[j].y * (air - .6f), up);
                    if (air < .2f || air > 1.2f) continue;
                    float la = air - .6f;
                    float vx = (lp[j].x + lv[j].x * la - tp[i].x) / air, vz = (lp[j].z + lv[j].z * la - tp[i].z) / air;
                    float ox = vx - tc[i].x, oz = vz - tc[i].z, s2 = ox * ox + oz * oz;
                    if (s2 > JumpSpeed * JumpSpeed) continue;
                    float rx = vx - lv[j].x, rz = vz - lv[j].z, stop = (rx * rx + rz * rz) / 58f + .15f, sp = Mathf.Sqrt(s2);
                    Offer(ka + b.Comp[b.Lands[j]], a.Takes[i], b.Lands[j], HopJump, sp + Mathf.Max(0f, stop - b.In[b.Lands[j]]) * 1.5f, air, sp, tp[i], new Vector3(vx, up, vz));
                }
            }
            // side by side: a step across (its edge two steps on)
            float side = a.Radius + b.Radius + .6f;
            var nb = b.At(b.Mid, k + 2);
            if ((nb.x - mid.x) * (nb.x - mid.x) + (nb.z - mid.z) * (nb.z - mid.z) < side * side)
                for (int j = 0; j < b.Takes.Length; j++)
                {
                    if (!b.Stands(b.CellSpot[b.Takes[j]], k + 2)) continue;
                    var q = b.At(b.TakeP[j], k + 2);
                    for (int i = 0; i < a.Takes.Length; i++)
                    {
                        if (!tok[i]) continue;
                        float dx = q.x - tp[i].x - tc[i].x * .2f, dz = q.z - tp[i].z - tc[i].z * .2f, dy = q.y - tp[i].y - tc[i].y * .2f, d2 = dx * dx + dz * dz;
                        if (d2 > StepGap * StepGap || Mathf.Abs(dy) > StepUp) continue;
                        float gap = Mathf.Sqrt(d2);
                        Offer(a.Comp[a.Takes[i]] * 256 + b.Comp[b.Takes[j]], a.Takes[i], b.Takes[j], HopStep, gap * .5f - 1f, .15f + gap / RunTop, 1.5f, tp[i], Vector3.zero);
                    }
                }
            for (int i = 0; i < bestN; i++)
            {
                var x = bests[i];
                if (x.How == HopJump && (!RunUp(a, x, k) || !Open(x.At, x.Own, x.Own.y, x.Air, t, a.M, b.M, b.Threats))) continue;
                Put(r, a.Id, b.Id, x);
            }
        }

        // Where one leaves the floor at a node: out towards the drop beside it.
        public Vector3 TakeAt(int n)
        {
            if (Rim[n] == 0) return P[n];
            var v = Vector3.zero;
            for (int d = 0; d < 8; d++) if ((Rim[n] >> d & 1) != 0) v += new Vector3(DX[d], 0f, DZ[d]).normalized;
            return v.sqrMagnitude > 1e-4f ? P[n] + v.normalized * EdgeOut : P[n];
        }

        // (diagnostics: the gates of boarding from one floor node, WAY_SPOTS' first)
        public static int DebugNode = -1;
        public static readonly int[] Why = new int[8];
        public static readonly float[] WhyMin = { 99f, 99f, 99f };

        void FromFloor(Deck b, long k, double t, int r)
        {
            long kl = k + 6;
            bool level = b.Level[kl & (K - 1)], beside = b.Level[(k + 2) & (K - 1)];
            if ((!level && !beside) || b.Boards.Count == 0) return;
            Room(Mathf.Max(b.Lands.Length, b.Takes.Length));
            float fastest = 0f;
            for (int j = 0; j < b.Lands.Length; j++)
            {
                lok[j] = level && b.Stands(b.CellSpot[b.Lands[j]], kl) && b.Stands(b.CellSpot[b.Lands[j]], kl + 4);
                if (!lok[j]) continue;
                lp[j] = b.At(b.LandP[j], kl);
                lv[j] = b.Vel(b.LandP[j], kl);
                fastest = Mathf.Max(fastest, Mathf.Abs(lv[j].x) + Mathf.Abs(lv[j].z));
            }
            for (int j = 0; j < b.Takes.Length; j++)
            {
                tok[j] = beside && b.Stands(b.CellSpot[b.Takes[j]], k + 2);
                if (tok[j]) tp[j] = b.At(b.TakeP[j], k + 2);
            }
            var mb = b.At(b.Mid, kl);
            float far = b.Radius + 3.2f;
            b.FloorTries++;
            for (int j = 0; j < b.Lands.Length; j++) if (lok[j]) b.LandsOk++;
            for (int j = 0; j < b.Takes.Length; j++) if (tok[j]) b.TakesOk++;
            foreach (int n in b.Boards)
            {
                var q = TakeAt(n);
                float mx = q.x - mb.x, mz = q.z - mb.z;
                bool dbg = n == DebugNode;
                if (dbg) Why[0]++;
                if (mx * mx + mz * mz > far * far) continue;
                b.FloorNear++;
                if (dbg) Why[1]++;
                var best = new Best { Score = float.MaxValue };
                for (int j = 0; j < b.Takes.Length; j++)
                {
                    if (!tok[j]) continue;
                    float dx = tp[j].x - q.x, dz = tp[j].z - q.z, d2 = dx * dx + dz * dz;
                    if (d2 > StepGap * StepGap || Mathf.Abs(tp[j].y - q.y) > StepUp) continue;
                    float gap = Mathf.Sqrt(d2), score = gap * .5f - 1f;
                    if (score < best.Score) best = new Best { A = n, B = b.Takes[j], How = HopStep, Score = score, Air = .15f + gap / RunTop, Speed = 1.5f, At = q };
                }
                if (best.How != HopStep || best.Score == float.MaxValue)
                    for (int j = 0; j < b.Lands.Length; j++)
                    {
                        if (!lok[j]) continue;
                        if (dbg) Why[2]++;
                        float ux = lp[j].x + lv[j].x * .1f - q.x, uz = lp[j].z + lv[j].z * .1f - q.z, uy = lp[j].y - q.y, reach = ReachOf(uy) + fastest * .12f;
                        if (dbg) { WhyMin[0] = Mathf.Min(WhyMin[0], Mathf.Sqrt(ux * ux + uz * uz) - reach); WhyMin[1] = Mathf.Min(WhyMin[1], Mathf.Abs(uy)); }
                        if (ux * ux + uz * uz > reach * reach || uy > 1.1f) continue;
                        if (dbg) Why[3]++;
                        float air = AirTime(uy, Kick);
                        if (air < .2f) continue;
                        air = AirTime(uy + lv[j].y * (air - .6f), Kick);
                        if (air < .2f || air > 1.2f) continue;
                        if (dbg) Why[4]++;
                        float la = air - .6f, vx = (lp[j].x + lv[j].x * la - q.x) / air, vz = (lp[j].z + lv[j].z * la - q.z) / air, s2 = vx * vx + vz * vz;
                        if (dbg) WhyMin[2] = Mathf.Min(WhyMin[2], Mathf.Sqrt(s2));
                        if (s2 > JumpSpeed * JumpSpeed) continue;
                        if (dbg) Why[5]++;
                        float rx = vx - lv[j].x, rz = vz - lv[j].z, stop = (rx * rx + rz * rz) / 58f + .15f, sp = Mathf.Sqrt(s2);
                        float score = sp + Mathf.Max(0f, stop - b.In[b.Lands[j]]) * 1.5f;
                        if (score < best.Score) best = new Best { A = n, B = b.Lands[j], How = HopJump, Score = score, Air = air, Speed = sp, At = q, Own = new Vector3(vx, Kick, vz) };
                    }
                if (best.Score == float.MaxValue) continue;
                if (dbg) Why[6]++;
                if (best.How == HopJump && !Open(q, best.Own, Kick, best.Air, t, null, b.M, b.Threats)) { b.FloorShut++; continue; }
                if (dbg) Why[7]++;
                if (best.How == HopStep) b.FloorSteps++; else b.FloorJumps++;
                Put(r, -1, b.Id, best);
            }
        }

        // ------------------------------------------------------------------ backwards through the timetable

        static int PairKey(int from, int to) => (from + 1) * 256 + to + 1;

        // What a change costs over its seconds in the air: the harder (a full sprint, a short moment for it) the more, and more
        // again for one that has failed before.
        float HopCost(in Hop x, int run)
        {
            float c = x.Air + Settle;
            if (x.How == HopDive) c += 1.5f;
            if (x.How == HopClimb) return c + .5f + (hopFails.TryGetValue(PairKey(x.From, x.To), out int had) ? Mathf.Min(had, 6) : 0f);
            if (x.Speed > 2.4f) c += (x.Speed - 2.4f) * (x.Speed - 2.4f) * 1.6f;
            c += run <= 1 ? 1.6f : run == 2 ? .8f : run == 3 ? .35f : run == 4 ? .1f : 0f;
            if (hopFails.TryGetValue(PairKey(x.From, x.To), out int f)) c += 1f * Mathf.Min(f, 6);
            return c;
        }

        public float HopSeconds(in Hop x) => HopCost(x, 5);

        int[] run = new int[1], seen = new int[1];

        // Real time (SolveBudgetMs a tick; 0 = all at once, as the simulated runs do): Advance's once-a-second solve goes
        // down the window a slice of steps at a time instead of all in one tick. In 왕실 금고실 one solve took 30-42 ms
        // and each team's map solved once a second: JY's second game of 12-18 stalled 52-67 ms about twice a second for
        // 7.5 minutes. A slice finishes the steps it starts; the readers keep the last solve's values (KSolved, End) until
        // the pass ends, and the pass works from the window's top as it was when it began.
        public static double SolveBudgetMs;
        bool solving;                                   // a pass in hand
        long sTop, sK, sHalf;                           // its top, the next step down, the window's middle
        int sTotal;
        float[] sWait = new float[0], sSum = new float[0];
        int[] sCount = new int[0], sPrun = new int[0], sPseen = new int[0];

        void Solve()
        {
            SolveBegin();
            SolveSome(0.0);
        }

        void SolveBegin()
        {
            int pairs = (Decks.Count + 1) * 256 + 256;
            if (run.Length < pairs) { run = new int[pairs]; seen = new int[pairs]; }
            Array.Clear(run, 0, run.Length);
            for (int i = 0; i < seen.Length; i++) seen[i] = int.MinValue;
            int ports = Ports.Count;
            if (sWait.Length != ports)
            {
                sWait = new float[ports]; sSum = new float[ports];
                sCount = new int[ports]; sPrun = new int[ports]; sPseen = new int[ports];
            }
            for (int p = 0; p < ports; p++) { sWait[p] = Far; sSum[p] = 0f; sCount[p] = 0; sPrun[p] = 0; sPseen[p] = -1; }
            sTop = KTop;
            sHalf = KNow + (KTop - KNow) / 2;
            sTotal = (int)(sHalf - KNow);
            foreach (var d in Decks)
            {
                if (d.EndWork == null || d.EndWork.Length != d.NS) d.EndWork = new float[d.NS];
                for (int s = 0; s < d.NS; s++) d.EndWork[s] = d.End[s] < Reached ? d.End[s] + 2f : Far;
            }
            sK = sTop - 1;
            solving = true;
        }

        // Steps of the pass, down to the window's bottom: all of them with budgetMs 0, else until budgetMs is spent (8 steps
        // at least); true when the pass is done and its values are handed over.
        bool SolveSome(double budgetMs)
        {
            long t0 = Stopwatch.GetTimestamp(), budget = (long)(budgetMs * Stopwatch.Frequency / 1000.0);
            int n = 0;
            for (; sK >= KNow; sK--)
            {
                SolveStep(sK);
                if (budgetMs > 0 && (++n & 7) == 0 && Stopwatch.GetTimestamp() - t0 > budget) { sK--; return false; }
            }
            SolveEnd();
            return true;
        }

        // One step of the window, from the steps after it.
        void SolveStep(long k)
        {
            int ports = Ports.Count;
            int r = (int)(k & (K - 1));
            foreach (var d in Decks)
            {
                if (d.Dead) continue;
                int side = Mathf.Max(1, Mathf.CeilToInt(d.SpotStep / RunTop / Dt - .05f)), diag = Mathf.Max(1, Mathf.CeilToInt(d.SpotStep * 1.414f / RunTop / Dt - .05f));
                int ns = d.NS, row = r * ns;
                float[] val = d.V, one = val, two = val, three = val;
                int at1 = (int)((k + 1) & (K - 1)) * ns, at2 = (int)((k + side) & (K - 1)) * ns, at3 = (int)((k + diag) & (K - 1)) * ns;
                if (k + 1 >= sTop) { one = d.EndWork; at1 = 0; }
                if (k + side >= sTop) { two = d.EndWork; at2 = 0; }
                if (k + diag >= sTop) { three = d.EndWork; at3 = 0; }
                float c2 = side * Dt + .01f, c3 = diag * Dt + .01f;
                var nb = d.SNb;
                for (int s = 0; s < ns; s++)
                {
                    if ((d.Ok[r * d.W + (s >> 6)] >> (s & 63) & 1UL) == 0) { val[row + s] = Far; continue; }
                    float v = one[at1 + s] + Dt;
                    for (int i = s * 8, e = i + 8; i < e; i += 2)
                    {
                        int j = nb[i];
                        if (j >= 0) { float o = two[at2 + j] + c2; if (o < v) v = o; }
                        j = nb[i + 1];
                        if (j >= 0) { float o = three[at3 + j] + c3; if (o < v) v = o; }
                    }
                    val[row + s] = v < Far ? v : Far;
                }
            }
            int prow = r * ports;
            for (int p = 0; p < ports; p++) portVal[prow + p] = Far;
            int n = hopN[r];
            for (int i = 0; i < n; i++)
            {
                var x = hops[r][i];
                int key = PairKey(x.From, x.To);
                int moment;
                if (x.From < 0)
                {
                    // (from the floor a moment is the boarding place's own: a boat goes by each for a second)
                    int q = portOf[x.A];
                    if (q < 0) continue;
                    if (sPseen[q] != r) { sPrun[q] = sPseen[q] == ((r + 1) & (K - 1)) ? sPrun[q] + 1 : 1; sPseen[q] = r; }
                    moment = sPrun[q];
                }
                else
                {
                    if (seen[key] != r) { run[key] = seen[key] == ((r + 1) & (K - 1)) ? run[key] + 1 : 1; seen[key] = r; }
                    moment = run[key];
                }
                float go;
                if (x.To < 0) go = V[x.B] + .1f;
                else
                {
                    var b = Decks[x.To];
                    if (b.Dead) continue;
                    int s = b.CellSpot[x.B];
                    long ka = k + Mathf.CeilToInt((x.Air + Settle) / Dt);
                    go = ka < sTop ? b.Value(s, ka) : b.EndWork[s];
                }
                if (go >= Reached) continue;
                go += HopCost(x, moment);
                if (x.From < 0)
                {
                    int p = portOf[x.A];
                    if (p >= 0 && go < portVal[prow + p]) { portVal[prow + p] = go; portBest[prow + p] = i; }
                }
                else
                {
                    var a = Decks[x.From];
                    if (a.Dead) continue;
                    int s = r * a.NS + a.CellSpot[x.A];
                    if (go < a.V[s]) a.V[s] = go;
                }
            }
            for (int p = 0; p < ports; p++)
            {
                sWait[p] = Mathf.Min(sWait[p] + Dt, portVal[prow + p]);
                if (k < sHalf && sWait[p] < Reached) { sSum[p] += sWait[p]; sCount[p]++; }
            }
        }

        void SolveEnd()
        {
            int ports = Ports.Count;
            for (int p = 0; p < ports; p++) portMean[p] = sCount[p] > sTotal / 3 ? sSum[p] / sCount[p] + (1f - sCount[p] / (float)sTotal) * 10f : Far;
            foreach (var d in Decks)
            {
                if (d.Dead) { Array.Copy(d.EndWork, d.End, d.NS); continue; }
                for (int s = 0; s < d.NS; s++)
                {
                    float m = 0f;
                    int c = 0;
                    for (long k = KNow; k < sHalf; k++) { float v = d.Value(s, k); if (v < Reached) { m += v; c++; } }
                    d.End[s] = c > sTotal / 8 ? m / c : Far;
                }
            }
            KSolved = sTop;
            solving = false;
        }

        // The boarding places' averages into the field; true when that opened or shortened a way.
        bool Boarded()
        {
            var from = new List<int>();
            for (int p = 0; p < Ports.Count; p++)
            {
                int n = Ports[p];
                float v = portMean[p] + .3f;
                if (v >= Reached || v >= V[n] - .25f) continue;
                V[n] = v;
                Via[n] = -2;
                from.Add(n);
            }
            if (from.Count == 0) return false;
            Relax(from);
            return true;
        }

        double nextSolve;
        // Seconds of work so far: poses, spots, changes, backwards, the field, dangers.
        public static readonly long[] Spent = new long[15];
        static readonly string[] spentNames = { "pose", "spots", "hops", "solve", "field", "danger", "fill", "fresh", "loose", "glass", "deckmarks", "b_table", "b_danger", "b_rest", "b_floor" };
        public static string SpentName(int i) => spentNames[i];

        public static string SpentText()
        {
            var t = "";
            var what = spentNames;
            for (int i = 0; i < Spent.Length; i++) t += (i > 0 ? " " : "") + what[i] + "=" + BotPlayLog.Num((float)(Spent[i] / (double)Stopwatch.Frequency));
            return t;
        }

        // The window goes on with the clock: the new steps at its far end, and every second the way back through it again.
        public void Advance(double now)
        {
            long k = (long)Math.Floor(now / Dt);
            if (k > KTop - 60)
            {
                // (nobody has been here for long: the whole window afresh)
                KNow = KTop = kSpots = k;
                kPose = k - 1;
                nextSolve = 0;
                solving = false;
            }
            Fill(k + Ahead);
            // (a pass left by a map nobody ticked for 2 s: begun again. R1149: since its last tick, not since the pass began - on a
            // slow PC a pass takes longer than that by itself, and none was ever done)
            if (solving && k - KNow > 20) solving = false;
            KNow = k;
            if (Decks.Count > 0 && (solving || now >= nextSolve))
            {
                long a = Stopwatch.GetTimestamp();
                if (!solving) { nextSolve = now + 1.0; SolveBegin(); }
                bool done = SolveSome(SolveBudgetMs);
                long b = Stopwatch.GetTimestamp();
                Spent[3] += b - a;
                if (done)
                {
                    Boarded();
                    Spent[4] += Stopwatch.GetTimestamp() - b;
                }
            }
            long c = Stopwatch.GetTimestamp();
            WatchWardrobes();   // (WayMap.Wardrobe.cs)
            Refield(now);
            Spent[4] += Stopwatch.GetTimestamp() - c;
        }

        // A change failed (a fall, a landing missed): it counts for more, for everyone.
        public void HopFailed(int from, int to)
        {
            int key = PairKey(from, to);
            hopFails.TryGetValue(key, out int n);
            hopFails[key] = n + 1;
        }

        // Where everyone stands on this deck and how many it holds: one for every 3.5 m² of the piece, at least one.
        public static int Holds(Deck d, int cell) => Mathf.Max(1, Mathf.RoundToInt(d.Area[Mathf.Max(0, d.Comp[cell])] / 3.5f));
    }
}
