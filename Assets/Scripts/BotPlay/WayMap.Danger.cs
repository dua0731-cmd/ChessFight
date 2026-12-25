using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Where a standing pawn would be hit in the next 12.8 s (PLANNER_SPEC.md "Dangers on the floor"): two bits a floor node and
    // a 0.1 s step - one for what a jump clears, one for the rest. Filled from the movers' poses and from the danger adapters
    // (WayDanger.cs), a step at a time as the clock goes on; what nobody can know before its warning is laid in when its
    // warning shows. The same marks take the deck spots they lie on out of the timetable.
    public sealed partial class WayMap : IWayMarks
    {
        const int Steps = 128;
        const float BodyR = .35f, Room1 = .1f, LowTop = .68f;

        ulong[] high, low;                                       // two words a node
        // A loose mover that stands still (no beat to it): a wall where it stands for as long as it stands, not marks a
        // little ahead - those slide on with the clock and say "clear soon" for ever (w_c10: a gate leaf left half open held
        // a bot 60 s). Laid afresh every step, so they go the moment it moves.
        byte[] still;
        readonly List<int> stillNodes = new List<int>();
        bool stillMode;
        readonly List<int>[] marked = new List<int>[Steps];      // the nodes with a bit at that step
        long dNow = long.MinValue, dTop;                         // steps filled: [dNow, dTop)
        readonly List<WayDanger> dangers = new List<WayDanger>();
        readonly List<BotEyes.Mover> solids = new List<BotEyes.Mover>(), loose = new List<BotEyes.Mover>();
        int slotWord;
        ulong slotBit;
        List<int> slotList;
        readonly DeckMarks onDecks = new DeckMarks();
        public int MarkedNow => marked[(int)(dNow & (Steps - 1))]?.Count ?? 0;

        // What the danger table's time goes on (way_cost at the run's end, the dearest first): each mover and danger, by how it
        // was marked - 0 a step filled at the horizon, 1 laid afresh, 2 a loose mover. Stopwatch ticks and calls.
        public static readonly Dictionary<(object, int), long[]> CostBook = new Dictionary<(object, int), long[]>();

        // Real time (FreshBudgetMs > 0, WayWorld): a fresh batch is laid FreshFirst steps at once and the rest over the next
        // ticks, FreshBudgetMs a tick, its danger not asked again till it is all laid (a roaming carriage's new leg took
        // 50 ms to lay whole - lag_c3, 12-18 - three frames at once). Simulated runs lay it whole, as before.
        public static double FreshBudgetMs;
        const int FreshFirst = 12;
        // R1128 (user 12-21: the bots' lag on a real match's host): at a map's first tick every danger had a fresh batch and
        // their first steps took 73 - 116 ms in one frame (the carriage yard's 8 dangers, 10 - 17 s after the go - JY's
        // Steam game of 12-21 stopped 0.95 s and 1.87 s at 10.4 - 10.7 s). With FreshCapMs (a host's, HostBudgets) the
        // dangers asked in one tick stop once it is spent - the rest are asked at the next tick, the first one asked turning
        // by one each tick so none waits behind the others, and a batch's first steps are laid one at a time while it lasts
        // (two at least; the rest with FreshBudgetMs over the next ticks). 0 (offline runs): every danger every tick and
        // FreshFirst steps at once, as before.
        public static double FreshCapMs;
        int freshTurn;
        struct FreshLeft { public WayDanger D; public long Next, Until; }
        readonly List<FreshLeft> freshLeft = new List<FreshLeft>();

        int FreshLeftOf(WayDanger d)
        {
            for (int i = 0; i < freshLeft.Count; i++) if (freshLeft[i].D == d) return i;
            return -1;
        }

        // Some of what is left of the fresh batches, FreshBudgetMs of it. On a host (FreshCapMs) the soonest step of them all
        // first (R1149): one batch after the other, a yard of carriages had the later ones' charges go by before their turn came.
        void LayLeft(long k)
        {
            long b0 = System.Diagnostics.Stopwatch.GetTimestamp(), budget = (long)(FreshBudgetMs * System.Diagnostics.Stopwatch.Frequency / 1000.0);
            for (int i = 0; i < freshLeft.Count; i++)
            {
                var e = freshLeft[i];
                if (e.Next < k) e.Next = k;
                while (FreshCapMs <= 0 && e.Next <= e.Until && System.Diagnostics.Stopwatch.GetTimestamp() - b0 < budget) { LayFresh(e.D, e.Next, e.Next); e.Next++; }
                freshLeft[i] = e;
            }
            freshLeft.RemoveAll(e => e.Next > e.Until);
            while (FreshCapMs > 0 && freshLeft.Count > 0 && System.Diagnostics.Stopwatch.GetTimestamp() - b0 < budget)
            {
                int soonest = 0;
                for (int i = 1; i < freshLeft.Count; i++) if (freshLeft[i].Next < freshLeft[soonest].Next) soonest = i;
                var e = freshLeft[soonest];
                LayFresh(e.D, e.Next, e.Next);
                e.Next++;
                if (e.Next > e.Until) freshLeft.RemoveAt(soonest);
                else freshLeft[soonest] = e;
            }
        }

        // Steps from .. to of a fresh danger's last batch: on the floor and on the decks.
        void LayFresh(WayDanger d, long from, long to)
        {
            long floorTicks = 0, deckTicks = 0;
            for (long q = from; q <= to; q++)
            {
                long f0 = System.Diagnostics.Stopwatch.GetTimestamp();
                Slot(q);
                try { d.MarkFresh(this, q * (double)Dt + Dt * .5, Dt * .5); }
                catch (Exception e) { Broken(d, e); break; }
                long f1 = System.Diagnostics.Stopwatch.GetTimestamp();
                MarkDecks(d, q, true);
                floorTicks += f1 - f0;
                deckTicks += System.Diagnostics.Stopwatch.GetTimestamp() - f1;
            }
            Book(d, 1, floorTicks);
            Book(d, 3, deckTicks);
        }

        // -botWayVerify: every shortcut of 12-18 is checked against the long way it replaces, and what differs is counted
        // (way_cost): kept marks against marks laid again, the deck cull against the danger's whole box, the bitwise Clear
        // against the step-by-step one, the prepared touch against Touches.
        public static readonly bool Verify = Array.IndexOf(BotPlayConfig.Args, "-botWayVerify") >= 0;
        // (to tell which shortcut a run's difference comes from: -botWayNoBreak, -botWayNoCull, -botWayNoKeep)
        public static readonly bool NoBreak = Array.IndexOf(BotPlayConfig.Args, "-botWayNoBreak") >= 0,
                                    NoCull = Array.IndexOf(BotPlayConfig.Args, "-botWayNoCull") >= 0,
                                    NoKeep = Array.IndexOf(BotPlayConfig.Args, "-botWayNoKeep") >= 0,
                                    NoStep = Array.IndexOf(BotPlayConfig.Args, "-botWayNoStep") >= 0;
        public static long VerifyKeepChecked, VerifyKeepBad, VerifyDeckChecked, VerifyDeckBad, VerifyClearChecked, VerifyClearBad,
                           VerifyTouchChecked, VerifyTouchBad;
        bool dryRecord;                           // (the check mode: MarkShape records what it would lay and lays nothing)
        readonly List<int> verifyList = new List<int>();
        static void Book(object what, int how, long ticks)
        {
            if (!CostBook.TryGetValue((what, how), out var v)) CostBook[(what, how)] = v = new long[2];
            v[0] += ticks;
            v[1]++;
        }

        // The dangers' window a step at a time (Build's pieces): FillDangers(dNow) lays the steps up to dNow + Steps - 2 one
        // by one, as these do.
        IEnumerable<int> DangerSteps(double now, List<WayDanger> all)
        {
            high = new ulong[N * 2];
            low = new ulong[N * 2];
            still = new byte[N];
            for (int i = 0; i < Steps; i++) marked[i] = new List<int>();
            foreach (var d in all)
                if (d.Section == Section) dangers.Add(d);
            Solids();
            BuildText += $" solids={solids.Count} loose={loose.Count}";
            dNow = dTop = (long)Math.Floor(now / Dt);
            yield return 12;
            while (dTop < dNow + Steps - 1)
            {
                FillDangers(dTop - Steps + 2);
                yield return 12;
            }
        }

        // The movers to run into: the exact ones; the watched ones no adapter speaks for are marked a little ahead only.
        void Solids()
        {
            solids.Clear();
            loose.Clear();
            eyes.InSection(Section, movers);
            foreach (var m in movers)
            {
                if (!m.Present) continue;
                if (m.Exact) { solids.Add(m); continue; }
                bool spoken = false;
                foreach (var d in dangers)
                    if (d.Root != null && (m.Root == d.Root || m.Root.IsChildOf(d.Root))) { spoken = true; break; }
                if (!spoken) loose.Add(m);
            }
        }

        double nextSolids;

        void AdvanceDangers(double now)
        {
            long k = (long)Math.Floor(now / Dt);
            if (k == dNow && dTop > dNow)
            {
                // (R1149: a host ticks three times a step - what is left of the fresh batches goes on in each of them)
                if (FreshCapMs > 0 && freshLeft.Count > 0)
                {
                    long f0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    LayLeft(k);
                    Spent[7] += System.Diagnostics.Stopwatch.GetTimestamp() - f0;
                }
                return;
            }
            if (now >= nextSolids) { nextSolids = now + 2.0; Solids(); }
            if (k >= dTop) dTop = k;
            dNow = k;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            FillDangers(k);
            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
            Spent[6] += t1 - t0;
            // what has just shown its warning, and what moves by nobody's law
            int nd = dangers.Count, first = FreshCapMs > 0 && nd > 0 ? (freshTurn++ & int.MaxValue) % nd : 0;
            long cap = FreshCapMs > 0 ? (long)(FreshCapMs * System.Diagnostics.Stopwatch.Frequency / 1000.0) : long.MaxValue;
            for (int j = 0; j < nd; j++)
            {
                if (System.Diagnostics.Stopwatch.GetTimestamp() - t1 > cap) break;   // R1128: the rest at the next tick
                var d = dangers[(first + j) % nd];
                if (FreshLeftOf(d) >= 0) continue;     // (its last batch is still being laid: asked again when it is)
                int fresh;
                try { fresh = d.Fresh(now); }
                catch (Exception e) { Broken(d, e); continue; }
                if (fresh <= 0) continue;
                long until = Math.Min(k + Steps - 1, (long)Math.Ceiling(d.FreshUntil / Dt));
                long stop = FreshBudgetMs > 0 ? Math.Min(until, k + FreshFirst - 1) : until;
                if (FreshCapMs > 0)
                {
                    // (R1128: its first steps one at a time while the tick's cap lasts, two at least - one danger's 12 were
                    // 48 ms in the carriage yard - and the rest with the budget over the next ticks)
                    long q = k;
                    do { LayFresh(d, q, q); q++; }
                    while (q <= stop && (q < k + 2 || System.Diagnostics.Stopwatch.GetTimestamp() - t1 <= cap));
                    stop = q - 1;
                }
                else LayFresh(d, k, stop);
                if (stop < until) freshLeft.Add(new FreshLeft { D = d, Next = stop + 1, Until = until });
            }
            if (freshLeft.Count > 0) LayLeft(k);
            long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
            Spent[7] += t2 - t1;
            foreach (int n in stillNodes) still[n] = 0;
            stillNodes.Clear();
            foreach (var m in loose)
            {
                if (m.Dead || !m.Present || !m.Near) continue;
                if (m.Stationary && m.Period <= 0f) { MarkStill(m, now); continue; }
                int on = m.Period > 0f || m.Stationary ? 25 : 6;
                long l0 = System.Diagnostics.Stopwatch.GetTimestamp();
                for (int i = 0; i <= on; i++) { Slot(k + i); MarkMover(m, k + i); }
                Book(m, 2, System.Diagnostics.Stopwatch.GetTimestamp() - l0);
            }
            Spent[8] += System.Diagnostics.Stopwatch.GetTimestamp() - t2;
        }

        void Broken(WayDanger d, Exception e)
        {
            double now = ChessFight.Gameplay.ObstacleClock.Now;
            if (now < brokenAt) return;
            brokenAt = now + 5.0;
            world.Line("way_error")?.S("what", "danger").S("type", d.Type).S("name", d.Name).S("msg", e.GetType().Name + ": " + e.Message).End();
        }

        double brokenAt;

        void FillDangers(long from)
        {
            for (; dTop < from + Steps - 1; dTop++)
            {
                // (the slot's old step goes)
                var list = marked[(int)(dTop & (Steps - 1))];
                Slot(dTop);
                foreach (int n in list) { high[n * 2 + slotWord] &= ~slotBit; low[n * 2 + slotWord] &= ~slotBit; }
                list.Clear();
                foreach (var m in solids)
                {
                    long c0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    MarkMover(m, dTop);
                    Book(m, 0, System.Diagnostics.Stopwatch.GetTimestamp() - c0);
                }
                double t = dTop * (double)Dt + Dt * .5;
                foreach (var d in dangers)
                {
                    long c0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    try { d.Mark(this, t, Dt * .5); }
                    catch (Exception e) { Broken(d, e); }
                    Book(d, 0, System.Diagnostics.Stopwatch.GetTimestamp() - c0);
                }
            }
        }

        void Slot(long k)
        {
            int s = (int)(k & (Steps - 1));
            slotWord = s >> 6;
            slotBit = 1UL << (s & 63);
            slotList = marked[s];
        }

        void MarkStill(BotEyes.Mover m, double now)
        {
            var pose = eyes.PoseFar(m, now, out float unc);
            if (unc > 1f) return;
            float r = BodyR + Room1 + Mathf.Min(unc, .3f);
            stillMode = true;
            try { for (int i = 0; i < m.Shapes.Length; i++) MarkShape(m.Shapes[i], pose, r); }
            finally { stillMode = false; }
        }

        void Put(int n, bool isLow)
        {
            if (stillMode) { if (still[n] == 0) { still[n] = 1; stillNodes.Add(n); } return; }
            var into = isLow ? low : high;
            int i = n * 2 + slotWord;
            if ((into[i] & slotBit) != 0) return;
            if (((isLow ? high : low)[i] & slotBit) == 0) slotList.Add(n);
            into[i] |= slotBit;
        }

        // A mover's marks at a step, kept by the exact poses they were laid from: what repeats (a spinning bar, a slewing jib, a
        // stack of crates) lays the same nodes again, so they are laid from the list. The garden's spin bars cost 3 - 11 ms a
        // step to lay and the carriage yard's jibs 4 (lag_g1, lag_c1, 12-18: JY's game ran at 0.7x). The key is every pose of
        // the step to 1 mm and 1/10000 of a quaternion, and its radius; a shut node is kept as well and left out when laid,
        // since a door's nodes open again. A mover whose poses do not come round again stops being kept.
        sealed class KeptMarks { public int[] Key; public int[] Codes; }
        sealed class MoverKeep { public readonly Dictionary<long, KeptMarks> ByKey = new Dictionary<long, KeptMarks>(); public int Hits, Kept; public bool Off; }
        readonly Dictionary<BotEyes.Mover, MoverKeep> keeps = new Dictionary<BotEyes.Mover, MoverKeep>();
        readonly Pose[] partPose = new Pose[6];
        readonly float[] partR = new float[6];
        readonly int[] keyBuf = new int[1 + 6 * 8];
        List<int> recording;
        readonly List<int> recorded = new List<int>();
        public static long MarksReused, MarksLaid, KeptCodes;
        const int KeepTry = 600;                 // entries before a mover that hits under a quarter of them stops being kept
        const long KeepBudget = 12_000_000;      // codes kept on all maps (48 MB)

        void MarkMover(BotEyes.Mover m, long k)
        {
            // (one that goes far in a step - an arm's hand, a bar's tip - is looked at more than once in it)
            int parts = m.MaxSpeed * Dt > .5f && DeckOf(m) == null ? Mathf.Min(6, Mathf.CeilToInt(m.MaxSpeed * Dt / .5f)) : 1;
            int kn = 0;
            keyBuf[kn++] = parts;
            for (int j = 0; j < parts; j++)
            {
                partPose[j] = eyes.PoseFar(m, k * (double)Dt + Dt * (j + .5) / parts, out float unc);
                partR[j] = unc > 1f ? -1f : BodyR + Room1 + Mathf.Min(.25f, m.MaxSpeed * Dt * .5f / parts) + Mathf.Min(unc, .3f);
                Vector3 p = partPose[j].position;
                Quaternion q = partPose[j].rotation;
                keyBuf[kn++] = Mathf.RoundToInt(p.x * 1000f);
                keyBuf[kn++] = Mathf.RoundToInt(p.y * 1000f);
                keyBuf[kn++] = Mathf.RoundToInt(p.z * 1000f);
                keyBuf[kn++] = Mathf.RoundToInt(q.x * 10000f);
                keyBuf[kn++] = Mathf.RoundToInt(q.y * 10000f);
                keyBuf[kn++] = Mathf.RoundToInt(q.z * 10000f);
                keyBuf[kn++] = Mathf.RoundToInt(q.w * 10000f);
                keyBuf[kn++] = Mathf.RoundToInt(partR[j] * 1000f);
            }
            if (!m.Exact || stillMode || NoKeep) { LayParts(m, parts); return; }
            if (!keeps.TryGetValue(m, out var keep)) keeps[m] = keep = new MoverKeep();
            if (keep.Off) { LayParts(m, parts); return; }
            long h = unchecked((long)14695981039346656037UL);
            for (int i = 0; i < kn; i++) h = unchecked((h ^ keyBuf[i]) * 1099511628211L);
            if (keep.ByKey.TryGetValue(h, out var kept) && Same(kept.Key, kn))
            {
                keep.Hits++;
                MarksReused++;
                var codes = kept.Codes;
                if (Verify)
                {
                    verifyList.Clear();
                    recording = verifyList;
                    dryRecord = true;
                    try { LayParts(m, parts); }
                    finally { recording = null; dryRecord = false; }
                    verifyList.Sort();
                    int vu = 0;
                    for (int i = 0; i < verifyList.Count; i++) if (i == 0 || verifyList[i] != verifyList[i - 1]) verifyList[vu++] = verifyList[i];
                    bool same = vu == codes.Length;
                    for (int i = 0; same && i < vu; i++) same = verifyList[i] == codes[i];
                    VerifyKeepChecked++;
                    if (!same) VerifyKeepBad++;
                }
                for (int i = 0; i < codes.Length; i++)
                {
                    int n = codes[i] >> 1;
                    if (!Shut[n]) Put(n, (codes[i] & 1) != 0);
                }
                return;
            }
            MarksLaid++;
            if (KeptCodes >= KeepBudget) { LayParts(m, parts); return; }
            recorded.Clear();
            recording = recorded;
            try { LayParts(m, parts); }
            finally { recording = null; }
            recorded.Sort();
            int u = 0;
            for (int i = 0; i < recorded.Count; i++) if (i == 0 || recorded[i] != recorded[i - 1]) recorded[u++] = recorded[i];
            var key = new int[kn];
            Array.Copy(keyBuf, key, kn);
            var list = new int[u];
            for (int i = 0; i < u; i++) list[i] = recorded[i];
            keep.ByKey[h] = new KeptMarks { Key = key, Codes = list };
            keep.Kept++;
            KeptCodes += u;
            if (keep.Kept >= KeepTry && keep.Hits * 4 < keep.Kept)
            {
                foreach (var e in keep.ByKey.Values) KeptCodes -= e.Codes.Length;
                keep.ByKey.Clear();
                keep.Off = true;
            }
        }

        bool Same(int[] key, int kn)
        {
            if (key.Length != kn) return false;
            for (int i = 0; i < kn; i++) if (key[i] != keyBuf[i]) return false;
            return true;
        }

        void LayParts(BotEyes.Mover m, int parts)
        {
            for (int j = 0; j < parts; j++)
            {
                if (partR[j] < 0f) continue;
                for (int i = 0; i < m.Shapes.Length; i++) MarkShape(m.Shapes[i], partPose[j], partR[j]);
            }
        }

        // A mover that is no platform comes within r of the feet (its swept box): something that can carry a pawn off (a bar, an arm).
        public bool Sweeper(Vector3 feet, float r)
        {
            for (int pass = 0; pass < 2; pass++)
                foreach (var m in pass == 0 ? solids : loose)
                {
                    if (m.Dead || !m.Present || !m.HasSwept) continue;
                    var d = DeckOf(m);
                    if (d != null && !d.Dead) continue;
                    var sw = m.Swept;
                    if (feet.x < sw.min.x - r || feet.x > sw.max.x + r || feet.z < sw.min.z - r || feet.z > sw.max.z + r
                        || feet.y + BotEyes.BodyHeight < sw.min.y - r || feet.y > sw.max.y + r) continue;
                    return true;
                }
            return false;
        }

        void MarkShape(in BotEyes.Shape s, Pose pose, float r, bool? isLow = null)
        {
            var box = BotEyes.ShapeBox(s, pose);
            int x0 = Mathf.Max(0, Ix(box.min.x - r)), x1 = Mathf.Min(w - 1, Ix(box.max.x + r));
            int z0 = Mathf.Max(0, Iz(box.min.z - r)), z1 = Mathf.Min(h - 1, Iz(box.max.z + r));
            float lo = box.min.y - BotEyes.BodyHeight, hi = box.max.y - StepUp;
            var prep = BotEyes.Prepare(s, pose, r);
            // (a mark of a known kind that this step already has: Put would leave it as it is - the samples of one step overlap)
            ulong[] already = isLow.HasValue && !stillMode && recording == null && !Verify ? (isLow.Value ? low : high) : null;
            for (int iz = z0; iz <= z1; iz++)
                for (int ix = x0; ix <= x1; ix++)
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                    {
                        bool shut = Shut[n];
                        if (shut && recording == null || P[n].y < lo || P[n].y > hi) continue;
                        if (already != null && (already[n * 2 + slotWord] & slotBit) != 0) continue;
                        bool touches = BotEyes.Touches(prep, P[n], StepUp);
                        if (Verify)
                        {
                            bool slow = BotEyes.Touches(s, pose, P[n], r, StepUp, out float slowTop);
                            VerifyTouchChecked++;
                            if (slow != touches || slow && slowTop != prep.Top) VerifyTouchBad++;
                        }
                        if (!touches) continue;
                        bool isLowHere = isLow ?? prep.Top - P[n].y <= LowTop;
                        if (recording != null) recording.Add(n * 2 + (isLowHere ? 1 : 0));
                        if (!shut && !dryRecord) Put(n, isLowHere);
                    }
        }

        // ---------------------------------------------------------------- IWayMarks: onto the floor nodes of the step at hand

        void IWayMarks.Disc(Vector3 centre, float radius, float up, float down, bool isLow, float inner)
        {
            float r = radius + BodyR + Room1, ri = inner > 0f ? Mathf.Max(0f, inner - BodyR - Room1) : 0f;
            int x0 = Mathf.Max(0, Ix(centre.x - r)), x1 = Mathf.Min(w - 1, Ix(centre.x + r));
            int z0 = Mathf.Max(0, Iz(centre.z - r)), z1 = Mathf.Min(h - 1, Iz(centre.z + r));
            for (int iz = z0; iz <= z1; iz++)
                for (int ix = x0; ix <= x1; ix++)
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                        if (!Shut[n] && InDisc(P[n], centre, r, up, down, ri)) Put(n, isLow);
        }

        static bool InDisc(Vector3 p, Vector3 c, float r, float up, float down, float inner)
        {
            float dx = p.x - c.x, dz = p.z - c.z, d2 = dx * dx + dz * dz;
            return d2 <= r * r && d2 >= inner * inner && p.y >= c.y - down && p.y <= c.y + up;
        }

        static BotEyes.Shape BoxShape(Vector3 half) => new BotEyes.Shape { Type = 0, R = Quaternion.identity, H = half, Bound = half.magnitude };
        static BotEyes.Shape BallShape(float r) => new BotEyes.Shape { Type = 1, R = Quaternion.identity, H = new Vector3(r, 0f, 0f), Bound = r };

        void IWayMarks.Box(Vector3 centre, Quaternion rotation, Vector3 half, bool isLow) =>
            MarkShape(BoxShape(half), new Pose(centre, rotation), BodyR + Room1, isLow);

        void IWayMarks.Ball(Vector3 centre, float radius, bool isLow) =>
            MarkShape(BallShape(radius), new Pose(centre, Quaternion.identity), BodyR + Room1, isLow);

        void IWayMarks.Where(Bounds area, Func<Vector3, bool> hit, bool isLow)
        {
            int x0 = Mathf.Max(0, Ix(area.min.x)), x1 = Mathf.Min(w - 1, Ix(area.max.x));
            int z0 = Mathf.Max(0, Iz(area.min.z)), z1 = Mathf.Min(h - 1, Iz(area.max.z));
            for (int iz = z0; iz <= z1; iz++)
                for (int ix = x0; ix <= x1; ix++)
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                        if (!Shut[n] && P[n].y >= area.min.y && P[n].y <= area.max.y && hit(P[n])) Put(n, isLow);
        }

        // ---------------------------------------------------------------- and onto a deck's spots

        sealed class DeckMarks : IWayMarks
        {
            public Deck D;
            public int R;
            public bool Hit, Dry;                 // (Dry: the check mode - say whether a spot would go, take none)

            bool Each(Func<Vector3, bool> hit)
            {
                for (int s = 0; s < D.NS; s++)
                {
                    int i = R * D.W + (s >> 6);
                    ulong bit = 1UL << (s & 63);
                    if ((D.Ok[i] & bit) == 0 || !hit(D.Pos[R] + D.Rot[R] * D.SpotP[s])) continue;
                    if (!Dry) D.Ok[i] &= ~bit;
                    Hit = true;
                }
                return Hit;
            }

            public void Disc(Vector3 centre, float radius, float up, float down, bool isLow, float inner = 0f) =>
                Each(p => InDisc(p, centre, radius + BodyR, up, down, inner > 0f ? Mathf.Max(0f, inner - BodyR) : 0f));
            public void Box(Vector3 centre, Quaternion rotation, Vector3 half, bool isLow)
            {
                var s = BoxShape(half);
                Each(p => BotEyes.Touches(s, new Pose(centre, rotation), p, BodyR, StepUp, out _));
            }
            public void Ball(Vector3 centre, float radius, bool isLow)
            {
                var s = BallShape(radius);
                Each(p => BotEyes.Touches(s, new Pose(centre, Quaternion.identity), p, BodyR, StepUp, out _));
            }
            public void Where(Bounds area, Func<Vector3, bool> hit, bool isLow) => Each(p => area.Contains(p) && hit(p));
        }

        // One danger's marks at a timetable step on the decks it can reach.
        // Where a danger marks at one step, as a box (nothing: it marks nowhere then).
        sealed class MarkBounds : IWayMarks
        {
            public Bounds B;
            public bool Any;
            void Add(Vector3 c, Vector3 ext)
            {
                var b = new Bounds(c, ext * 2f);
                if (Any) B.Encapsulate(b);
                else { B = b; Any = true; }
            }
            public void Disc(Vector3 centre, float radius, float up, float down, bool isLow, float inner = 0f) =>
                Add(centre + Vector3.up * ((up - down) * .5f), new Vector3(radius, (up + down) * .5f, radius));
            public void Box(Vector3 centre, Quaternion rotation, Vector3 half, bool isLow)
            {
                Vector3 ax = rotation * new Vector3(half.x, 0f, 0f), ay = rotation * new Vector3(0f, half.y, 0f), az = rotation * new Vector3(0f, 0f, half.z);
                Add(centre, new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x), Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                                        Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z)));
            }
            public void Ball(Vector3 centre, float radius, bool isLow) => Add(centre, Vector3.one * radius);
            public void Where(Bounds area, Func<Vector3, bool> hit, bool isLow) => Add(area.center, area.extents);
        }
        readonly MarkBounds stepBounds = new MarkBounds();

        // One danger's marks at a timetable step on the decks it can reach: those near where it marks at that step (a roaming
        // carriage's Box is the whole yard: a new leg went over all 50 decks for 128 steps, 0.4 s a leg - lag_c1, 12-18).
        void MarkDecks(WayDanger d, long k, bool fresh)
        {
            int r = (int)(k & (K - 1));
            double t = k * (double)Dt + Dt * .5;
            if (NoCull)
            {
                foreach (var deck in Decks)
                {
                    if (deck.Dead || !deck.Level[r] || !Meet(d.Box, deck.M.Swept, BodyR)) continue;
                    onDecks.D = deck;
                    onDecks.R = r;
                    onDecks.Hit = false;
                    try { if (fresh) d.MarkFresh(onDecks, t, Dt * .5); else d.Mark(onDecks, t, Dt * .5); }
                    catch (Exception e) { Broken(d, e); }
                }
                return;
            }
            stepBounds.Any = false;
            try { if (fresh) d.MarkFresh(stepBounds, t, Dt * .5); else d.Mark(stepBounds, t, Dt * .5); }
            catch (Exception e) { Broken(d, e); return; }
            if (!stepBounds.Any) return;
            var near = stepBounds.B;
            // (a body stands under what it touches: its feet as low as a body's height under the shape)
            near.SetMinMax(near.min - new Vector3(0f, BotEyes.BodyHeight, 0f), near.max);
            foreach (var deck in Decks)
            {
                if (Verify && !deck.Dead && deck.Level[r] && Meet(d.Box, deck.M.Swept, BodyR) && !Meet(near, deck.M.Swept, BodyR))
                {
                    // a deck the cull leaves out: would the danger have taken any of its spots?
                    onDecks.D = deck;
                    onDecks.R = r;
                    onDecks.Hit = false;
                    onDecks.Dry = true;
                    try { if (fresh) d.MarkFresh(onDecks, t, Dt * .5); else d.Mark(onDecks, t, Dt * .5); }
                    catch (Exception) { }
                    onDecks.Dry = false;
                    VerifyDeckChecked++;
                    if (onDecks.Hit) VerifyDeckBad++;
                }
                if (deck.Dead || !deck.Level[r] || !Meet(near, deck.M.Swept, BodyR)) continue;
                onDecks.D = deck;
                onDecks.R = r;
                onDecks.Hit = false;
                try { if (fresh) d.MarkFresh(onDecks, t, Dt * .5); else d.Mark(onDecks, t, Dt * .5); }
                catch (Exception e) { Broken(d, e); }
            }
        }

        // ---------------------------------------------------------------- asked by the search

        // Node n is clear now and for secs more (the person layer's calm, SmartBot.WaySocial).
        public bool QuietAt(int n, double now, double secs)
        {
            long k = (long)Math.Floor(now / Dt);
            if (!Clear(n, k, out long from, out long to)) return false;
            return from <= k && (to == long.MaxValue || (to - k) * (double)Dt >= secs);
        }

        public bool Blocked(int n, long k)
        {
            if (k < dNow || k >= dTop) return false;
            if (still[n] != 0) return true;
            int s = (int)(k & (Steps - 1)), i = n * 2 + (s >> 6);
            return ((high[i] | low[i]) >> (s & 63) & 1UL) != 0;
        }

        public bool HighAt(int n, long k)
        {
            if (k < dNow || k >= dTop) return false;
            if (still[n] != 0) return true;
            int s = (int)(k & (Steps - 1)), i = n * 2 + (s >> 6);
            return (high[i] >> (s & 63) & 1UL) != 0;
        }

        // The first step from k on at which node n is clear, and the last of that stretch. False: not within the 12.8 s.
        // Sixty-four steps at a time from the bits (in the carriage yard the roaming carriages mark nearly every node, and the
        // search's step-by-step walk along them took most of its 15 ms - lag_c2, 12-18); the same answers as ClearSlow.
        bool Clear(int n, long k, out long from, out long to)
        {
            bool ok = ClearFast(n, k, out from, out to);
            if (Verify)
            {
                bool slow = ClearSlow(n, k, out long f2, out long t2);
                VerifyClearChecked++;
                if (slow != ok || f2 != from || t2 != to) VerifyClearBad++;
            }
            return ok;
        }

        bool ClearFast(int n, long k, out long from, out long to)
        {
            from = k;
            to = long.MaxValue;
            int i = n * 2;
            if (still[n] == 0 && (high[i] | low[i] | high[i + 1] | low[i + 1]) == 0) return true;
            while (from < dTop)
            {
                ulong wb = Window(n, from);
                if (wb == ~0UL) { from += 64; continue; }
                from += Tz(~wb);
                break;
            }
            if (from >= dTop) return false;
            long e = from;
            // (nothing before the filled steps is blocked: over that stretch in one go, whole strides of 64 as the loop takes them)
            if (e + 64 < dNow) e += (dNow - e - 1) / 64 * 64;
            while (e + 1 < dTop)
            {
                ulong wb = Window(n, e + 1);
                if (wb == 0UL) { e += 64; continue; }
                e += Tz(wb);
                break;
            }
            if (e > dTop - 1) e = dTop - 1;
            to = e + 1 >= dTop ? long.MaxValue : e;
            return true;
        }

        bool ClearSlow(int n, long k, out long from, out long to)
        {
            from = k;
            to = long.MaxValue;
            int i = n * 2;
            if (still[n] == 0 && (high[i] | low[i] | high[i + 1] | low[i + 1]) == 0) return true;
            while (from < dTop && Blocked(n, from)) from++;
            if (from >= dTop) return false;
            long e = from;
            if (e + 1 < dNow) e = dNow - 1;   // (as ClearFast: nothing before the filled steps is blocked)
            while (e + 1 < dTop && !Blocked(n, e + 1)) e++;
            to = e + 1 >= dTop ? long.MaxValue : e;
            return true;
        }

        // Blocked(n, k + i) for i = 0 .. 63 as bits; outside the filled steps nothing is blocked.
        ulong Window(int n, long k)
        {
            if (k >= dTop || k + 63 < dNow) return 0UL;
            ulong wb;
            if (still[n] != 0) wb = ~0UL;
            else
            {
                int i = n * 2, s = (int)(k & (Steps - 1));
                ulong c0 = high[i] | low[i], c1 = high[i + 1] | low[i + 1];
                if (s == 0) wb = c0;
                else if (s == 64) wb = c1;
                else if (s < 64) wb = (c0 >> s) | (c1 << (64 - s));
                else wb = (c1 >> (s - 64)) | (c0 << (128 - s));
            }
            long lim = dTop - k;
            if (lim < 64) wb &= (1UL << (int)lim) - 1UL;
            if (k < dNow) wb &= ~((1UL << (int)(dNow - k)) - 1UL);
            return wb;
        }

        // The number of zero bits under the lowest one (x is not 0).
        static int Tz(ulong x)
        {
            int c = 0;
            if ((x & 0xFFFFFFFFUL) == 0) { c += 32; x >>= 32; }
            if ((x & 0xFFFFUL) == 0) { c += 16; x >>= 16; }
            if ((x & 0xFFUL) == 0) { c += 8; x >>= 8; }
            if ((x & 0xFUL) == 0) { c += 4; x >>= 4; }
            if ((x & 0x3UL) == 0) { c += 2; x >>= 2; }
            if ((x & 0x1UL) == 0) c += 1;
            return c;
        }

        // Seconds from k on that node n stays clear (99: as far as anyone can see).
        public float ClearFor(int n, long k)
        {
            if (Blocked(n, k)) return 0f;
            Clear(n, k, out _, out long to);
            return to == long.MaxValue ? 99f : (to - k + 1) * Dt;
        }
    }
}
