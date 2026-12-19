using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // One bot's way over the floor for the next seconds (PLANNER_SPEC.md "A bot's plan"): a search over the floor's nodes and
    // the stretches of time each is clear (safe interval path planning), towards falling seconds-to-go, with the timetable's
    // boardings as ends. What it finds has its waits in it: be at this node then, not before.
    public sealed class WayPlan
    {
        public const int Walked = -1, Over = -2;   // how it came to a step: on foot, jumping over something low, else that link

        public struct Step
        {
            public int Node, Via;
            public float At, Left;                 // seconds from T0: there, and leaving the step before for it
        }

        public bool Ok, Boards, Rests;
        public double T0;
        public float Speed, Cost;
        public readonly List<Step> Path = new List<Step>(64);
        public WayMap.Hop Board;
        public long BoardAt;
        public string Why = "";

        public Step Last => Path[Path.Count - 1];
    }

    public sealed partial class WayMap
    {
        const int MaxStates = 16000;
        const float EscapeTime = .9f, RestSafe = 1.2f;
        public const float FlightFlat = .69f;

        static readonly int[] sNode = new int[MaxStates], sPar = new int[MaxStates], sVia = new int[MaxStates], sNext = new int[MaxStates];
        static readonly float[] sArr = new float[MaxStates], sCost = new float[MaxStates], sLeft = new float[MaxStates];
        static readonly long[] sEnd = new long[MaxStates];
        static readonly bool[] sDone = new bool[MaxStates], sEsc = new bool[MaxStates];
        int[] sHead, sStamp;
        int sN, stamp;
        double t0;
        static readonly WayHeap open = new WayHeap();
        const int Rest = -100, Boarding = -200;
        const int Late = 2;                  // steps a place must stay clear after the plan's moment there: a bot runs a little late
        public int Expanded;
        public int States => sN;
        public static long Searches, SearchExpanded, SearchStates, SearchFull, SearchTicks, SearchExpandTicks, SearchBoardTicks;
        public static int SearchMaxStates;
        public static long SearchOverTicks, SearchOverCalls, SearchLinkTicks, SearchArriveTicks, SearchAddStates, SearchOver25;
        public static double SearchWorstMs;
        // Real time: a search stops after this many ms and the bot takes the safest place found so far (its next plan comes in
        // 0.2 s); 0: no limit (simulated runs). In the carriage yard 5 % of the searches took 25 - 100 ms (lag_c10, 12-18).
        public static double SearchCutMs;

        // The searching bot's own liking of the ground (WayPilot.TasteFor), per node, added to the walk's price as Risk is:
        // two bots cross a wide floor on two lanes, and of two ways about as long each takes its own. null: none. (12-18, JY
        // on build_play1: "their routes are all the same" - the planner gave everyone the one best line.)
        public float[] Taste;
        // A rest's waiting is priced at 1 + TasteRest where it rests a second: the bot's liking of the ground there before the
        // edge's cut (WayPilot.TasteFor). A walk on open floor costs 1 + Taste a second for a second nearer the end, a rest 1 a
        // second for none, so with Taste over 1 all round a bot found standing cheaper than walking and stood 40 - 60 s (9 of
        // 21 garden runs; way_idle: plan "rest", 1 step, at the garden's east lock and west landing, 12-18). Six garden runs
        // each: the wait at 1 + its most Taste anywhere - no bot stood, the banquet's first bot out at 457 s for 351 - 382; at
        // 1 + the Taste where it stands - two stood where Taste is cut to none by an edge; at 1 .. its most Taste + 0.1 - one
        // stood and the west landing had 37 falls for 6.
        public float[] TasteRest;
        // The searching bot's window margin in steps (WayPilot, from its persona's WindowMargin and Patience): added to Late, so a
        // good or careful bot takes a place only where it stays clear longer after (a later, safer window), a novice or rusher
        // a tighter one (fails more); boardings cost 0.3 s a step short of it. 0: as before. (12-19 round 2: falls by skill
        // were 25.5 / 26.3 / 25.5 a bot, novice / average / good.)
        public int LateAdd;
        // The other pawns round the searching bot (WayPilot.CrowdFor), per node: a rest there costs this much more a second,
        // and of places as safe the safest-place pick takes the one away from them. null: none. (12-18: the bots were within
        // 1.5 m of another pawn 51 % of the time and 62 - 65 % of their still time, people 12 - 22 %; at the carriage yard's
        // hoist foot every waiting bot picked the same safest place.)
        public float[] Crowd;
        public static long SearchCuts;
        // A search cut at SearchCutMs ends at the place that stays clear longest, which in a dense timed field is where the bot
        // stands: r11-mr16 (12 matches), royal carriage yard plaza (0, 0, 102): 30 no_progress rescues, every one after
        // way_idle "time_safest" at along 101-104 of 210 (mr15: 33). Now a cut search goes to the place nearest the end that
        // it reached and that stays clear CutAheadClear s, when that is CutAheadGain s nearer than where it stands (plan
        // "time_ahead", still a rest, so the next search comes in 0.6 s from there). -botWayNoCutAhead or -botWayCutAhead 0
        // (the run queue takes only flags with a number): as before.
        public static readonly bool NoCutAhead = Array.IndexOf(BotPlayConfig.Args, "-botWayNoCutAhead") >= 0 || ArgIs("-botWayCutAhead", "0");
        static bool ArgIs(string flag, string value)
        {
            var a = BotPlayConfig.Args;
            int i = Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length && a[i + 1] == value;
        }
        const float CutAheadClear = 2.5f, CutAheadGain = 1.5f;
        public static long SearchAheads;
        public static int SearchWorstSec = -1;

        long StepOf(float s) => (long)Math.Floor((t0 + s) / Dt + 1e-4);
        float StartOf(long k) => (float)(k * (double)Dt - t0);

        void AddState(int node, float arr, float cost, long end, int par, int via, float left, bool esc)
        {
            if (sN >= MaxStates) return;
            SearchAddStates++;
            if (sStamp[node] != stamp) { sStamp[node] = stamp; sHead[node] = -1; }
            for (int x = sHead[node]; x >= 0; x = sNext[x])
            {
                if (sEnd[x] != end) continue;
                if (sCost[x] <= cost + 1e-3f && sArr[x] <= arr + .12f) return;
                if (cost <= sCost[x] && arr <= sArr[x]) sDone[x] = true;
            }
            int s = sN++;
            sNode[s] = node;
            sArr[s] = arr;
            sCost[s] = cost;
            sEnd[s] = end;
            sPar[s] = par;
            sVia[s] = via;
            sLeft[s] = left;
            sDone[s] = false;
            sEsc[s] = esc;
            sNext[s] = sHead[node];
            sHead[node] = s;
            open.Push(cost + V[node] * 1.001f, s);
        }

        // An end of the search from state `of`: resting there, or boarding from it at step `k`.
        void AddEnd(int of, int kind, float total, long k, int hop)
        {
            if (sN >= MaxStates) return;
            int s = sN++;
            sNode[s] = hop;
            sArr[s] = sArr[of];
            sCost[s] = total;
            sEnd[s] = k;
            sPar[s] = of;
            sVia[s] = kind;
            sDone[s] = false;
            open.Push(total, s);
        }

        // From node `start` at `now`, walking at `speed`: the best way on for `look` seconds. `price`: what a boarding costs this
        // bot over its seconds (a full deck: Far); null: nothing. False: no way on at all from here.
        public bool Search(int start, double now, float speed, float look, Func<Hop, long, float> price, WayPlan into)
        {
            into.Ok = into.Boards = into.Rests = false;
            into.Path.Clear();
            into.T0 = t0 = now;
            into.Speed = speed;
            into.Why = "";
            Expanded = 0;
            if (start < 0 || V[start] >= Reached) { into.Why = "no_way"; return false; }
            if (sHead == null) { sHead = new int[N]; sStamp = new int[N]; }
            stamp++;
            sN = 0;
            open.Clear();
            long k0 = StepOf(0f);
            bool esc = !Clear(start, k0, out long f0, out long e0) || f0 > k0;
            AddState(start, 0f, 0f, esc ? k0 + 2 : e0, -1, WayPlan.Walked, 0f, esc);
            int found = -1, safest = -1, ahead = -1;
            float safestScore = float.MaxValue, aheadV = V[start] - CutAheadGain;
            long cutAt = SearchCutMs > 0 ? System.Diagnostics.Stopwatch.GetTimestamp() + (long)(SearchCutMs * System.Diagnostics.Stopwatch.Frequency / 1000.0) : long.MaxValue;
            while (open.Pop(out _, out int s))
            {
                if ((Expanded & 31) == 31 && cutAt != long.MaxValue && System.Diagnostics.Stopwatch.GetTimestamp() > cutAt)
                {
                    into.Why = "time";
                    SearchCuts++;
                    break;
                }
                if (sDone[s]) continue;
                sDone[s] = true;
                if (sVia[s] <= Rest) { found = s; break; }
                Expanded++;
                int a = sNode[s];
                float ta = sArr[s], clear = sEnd[s] == long.MaxValue ? 99f : StartOf(sEnd[s] + 1) - ta;
                if (V[a] <= .35f) { found = s; break; }
                if (ta >= look && clear >= RestSafe) { found = s; break; }
                // (should nothing be good: where it stays clear the longest, the nearest to the end of those)
                float crowd = Crowd != null ? Crowd[a] : 0f;
                float score = -Mathf.Min(clear, 6f) * 2f + V[a] * .2f + sCost[s] * .3f + crowd * 2f;
                if (!sEsc[s] && score < safestScore) { safestScore = score; safest = s; }
                // (not on an edge: r12-mr19, the same seed without it, had carriage yard falls 0.17 a bot against 0.55)
                if (!sEsc[s] && clear >= CutAheadClear && Edge[a] >= .5f && V[a] < aheadV) { aheadV = V[a]; ahead = s; }
                if (!sEsc[s] && ta + clear >= Mathf.Max(look, ta + RestSafe))
                    AddEnd(s, Rest, sCost[s] + Mathf.Max(0f, look - ta) * (1f + (TasteRest != null ? TasteRest[a] : 0f) + crowd) + V[a] + (Edge[a] < .5f ? .4f : 0f), 0, -1);
                long x0 = System.Diagnostics.Stopwatch.GetTimestamp();
                Expand(s, a, ta, speed, clear);
                long x1 = System.Diagnostics.Stopwatch.GetTimestamp();
                SearchExpandTicks += x1 - x0;
                int port = portOf != null ? portOf[a] : -1;
                if (port >= 0 && !sEsc[s])
                {
                    Boardings(s, port, ta, clear, price);
                    SearchBoardTicks += System.Diagnostics.Stopwatch.GetTimestamp() - x1;
                }
                if (sN >= MaxStates - 64) { into.Why = "states"; break; }
            }
            if (found < 0 && ahead >= 0 && into.Why == "time" && !NoCutAhead)
            {
                found = ahead;
                into.Rests = true;
                into.Why = "time_ahead";
                SearchAheads++;
            }
            if (found < 0)
            {
                if (safest < 0) { if (into.Why.Length == 0) into.Why = "none"; return false; }
                found = safest;
                into.Rests = true;
                into.Why = into.Why.Length == 0 ? "safest" : into.Why + "_safest";
            }
            into.Cost = sCost[found] + (sVia[found] > Rest ? V[sNode[found]] : 0f);
            if (sVia[found] == Boarding)
            {
                into.Boards = true;
                into.BoardAt = sEnd[found];
                into.Board = hops[into.BoardAt & (K - 1)][sNode[found]];
            }
            else if (sVia[found] == Rest) into.Rests = true;
            int at = sVia[found] <= Rest ? sPar[found] : found;
            for (; at >= 0; at = sPar[at]) into.Path.Add(new WayPlan.Step { Node = sNode[at], At = sArr[at], Left = sLeft[at], Via = sVia[at] });
            into.Path.Reverse();
            into.Ok = true;
            return true;
        }

        void Expand(int s, int a, float ta, float speed, float clear)
        {
            float last = ta + clear - .02f;   // (it can wait here till then)
            bool esc = sEsc[s], pad = Throws(a);
            var taste = Taste;
            for (int d = 0; d < 8 && !pad; d++)
            {
                int b = Nb[a * 8 + d];
                if (b < 0 || Shut[b] || V[b] >= Reached) continue;
                float go = Secs(a, d, speed), cost = sCost[s] + Secs(a, d, Walk) * .5f * (Risk[a] + Risk[b] + (taste != null ? taste[a] + taste[b] : 0f));
                if (go >= Reached || cost >= Reached) continue;
                long w0 = System.Diagnostics.Stopwatch.GetTimestamp();
                Arrive(s, b, ta, go, cost, last, WayPlan.Walked, esc);
                long w1 = System.Diagnostics.Stopwatch.GetTimestamp();
                SearchArriveTicks += w1 - w0;
                if ((low[b * 2] | low[b * 2 + 1]) != 0)
                {
                    Over(s, a, d, ta, speed, last);
                    SearchOverCalls++;
                    SearchOverTicks += System.Diagnostics.Stopwatch.GetTimestamp() - w1;
                }
            }
            if (esc) return;
            long l0 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int l = linkFrom[a]; l >= 0; l = linkFromNext[l])
            {
                int b = LB[l];
                if (V[b] >= Reached || V[b] > V[a] + 1f || Shut[b] || (pad && (How)LHow[l] != How.Throw) || !LinkClear(l)) continue;
                Arrive(s, b, ta, LAir[l] + .15f, sCost[s] + LinkCost(l), last, l, false);
            }
            SearchLinkTicks += System.Diagnostics.Stopwatch.GetTimestamp() - l0;
        }

        // To node b, `go` seconds away, from state s: in each stretch b is clear and can be reached in (the first three).
        void Arrive(int s, int b, float ta, float go, float cost, float last, int via, bool esc)
        {
            float t = ta + go;
            for (int i = 0; i < 3; i++)
            {
                long k = StepOf(t);
                if (!Clear(b, k, out long from, out long to)) break;
                float tb = from > k ? StartOf(from) + .01f : t;
                if (tb - go > last) break;
                // (a rope, a spring: off when its beat next comes, stood there a moment first)
                if (via >= 0 && beats.TryGetValue(via, out var beat))
                {
                    if (beat.Off) break;
                    float dep = Mathf.Max(tb - go, ta + beat.Lead);
                    dep += BeatWait(beat, t0 + dep);
                    tb = dep + go;
                    if (dep > last) break;
                    if (to != long.MaxValue && StepOf(tb) > to) { t = StartOf(to + 1) + .001f; continue; }
                }
                // (a flight something moves through: off only when that leaves it clear, within this window)
                else if (via >= 0 && FlightTimed(via))
                {
                    int tries = 0;
                    while (tries++ < 40 && tb - go <= last && (to == long.MaxValue || StepOf(tb) <= to) && !FlightOpen(via, t0 + tb - go)) tb += .1f;
                    if (tb - go > last || tries > 40) break;
                    if (to != long.MaxValue && StepOf(tb) > to) { t = StartOf(to + 1) + .001f; continue; }
                }
                // (the further on, the wider the gap it needs: a bot is late by more the longer it runs)
                if (to == long.MaxValue || to - StepOf(tb) >= Mathf.Max(0, Late + LateAdd) + (int)(tb * .1f / Dt)) AddState(b, tb, cost + (tb - ta - go), to, s, via, tb - go, false);
                if (to == long.MaxValue) break;
                t = StartOf(to + 1) + .001f;
            }
            // out of a place that is being hit: through it, at a price
            if (esc && ta < EscapeTime && Blocked(b, StepOf(ta + go))) AddState(b, ta + go, cost + 1f, StepOf(ta + go) + 1, s, via, ta, true);
        }

        // Over something low along d by a jump: up before it comes, down behind it.
        void Over(int s, int a, int d, float ta, float speed, float last)
        {
            float v = Mathf.Min(speed, 3.3f), len = DL[d];
            int cells = Mathf.FloorToInt(v * FlightFlat / len);
            int n = a;
            for (int i = 1; i <= cells; i++) { n = Nb[n * 8 + d]; if (n < 0 || Shut[n]) return; }
            if (V[n] >= Reached || Edge[n] < .3f) return;
            float until = Mathf.Min(last, ta + 1.6f);
            for (float t = ta; t <= until; t += .1f)
            {
                bool ok = true;
                int c = a;
                for (int i = 0; i <= cells && ok; i++)
                {
                    float tau = i * len / v;
                    long k = StepOf(t + tau);
                    if (i > 0) c = Nb[c * 8 + d];
                    ok = tau < .16f || tau > .53f ? !Blocked(c, k) : !HighAt(c, k);
                }
                if (!ok) continue;
                float land = t + FlightFlat + .05f;
                long kl = StepOf(land);
                if (!Clear(n, kl, out long from, out long to) || from > kl || (to != long.MaxValue && to < kl + 2)) continue;
                AddState(n, land, sCost[s] + (t - ta) + FlightFlat + .6f, to, s, WayPlan.Over, t, false);
                return;
            }
        }

        // The timetable's boardings from this place while it stays clear, up to 16 s on: the best of them for this bot.
        void Boardings(int s, int port, float ta, float clear, Func<Hop, long, float> price)
        {
            long k = StepOf(ta) + 1, end = Math.Min(Math.Min(k + 160, KSolved - 1), sEnd[s]);
            float best = Far;
            long at = -1;
            for (; k <= end; k++)
            {
                float t = StartOf(k);
                // (what is left to go and the price are never under 0, and the wait only grows: nothing later does better)
                if (!NoBreak && sCost[s] + (t - ta) >= best) break;
                float go = PortValue(port, k);
                if (go >= Reached) continue;
                float total = sCost[s] + (t - ta) + go;
                if (total >= best) continue;
                var x = PortHop(port, k);
                if (x.How != HopStep && t < ta + .3f) continue;
                if (price != null) total += price(x, k);
                if (total >= best) continue;
                if (LateAdd > 0)
                    for (int j = 1; j <= LateAdd; j++)
                        if (PortValue(port, k + j) >= Reached) { total += (LateAdd - j + 1) * .3f; break; }
                if (total >= best) continue;
                best = total;
                at = k;
            }
            if (at >= 0) AddEnd(s, Boarding, best, at, portBest[(int)(at & (K - 1)) * Ports.Count + port]);
        }

        // ------------------------------------------------------------------ the map as a whole

        public void Build(double now, List<WayDanger> all) => RunBuild(BuildSteps(now, all).GetEnumerator(), 0.0);

        // The map's timetable, dangers and first solve, a piece at a time (WayWorld.Prebuild, real time: a later section's
        // map made while the race runs, 12-18: all of them at the go stopped JY's second game for 9.2 s, 왕실 금고실's 4.2).
        // Each yield names the Spent slot of the piece just done (a deck's spots for a step, a step's hops - 5 ms in 왕실
        // 금고실 -, a slice of a solve); nothing else touches the map until the last is done, so it comes out as Build's.
        public IEnumerable<int> BuildSteps(double now, List<WayDanger> all)
        {
            DebugFirstSpot();
            foreach (int slot in TimetableSteps(now)) yield return slot;
            foreach (int slot in DangerSteps(now, all)) yield return slot;
            if (dangers.Count > 0)
            {
                // the rhythms on the decks' spots, all the window
                foreach (var d in dangers)
                    for (long k = KNow; k < kSpots; k++)
                    {
                        MarkDecks(d, k, false);
                        if ((k & 15) == 0) yield return 13;
                    }
                SolveBegin();
                while (!SolveSome(BuildSliceMs)) yield return 13;
                Boarded();
            }
            dangerTop = kSpots;
            yield return 13;
        }

        // A solve's slice in a build (a pass of 왕실 금고실's decks is some 30 ms).
        const double BuildSliceMs = 1.0;

        // Runs a build's pieces for about budgetMs (0: to the end); true once it is done. Each piece's time goes to the slot it
        // names (the timetable's poses, spots and hops to b_table too, as when they were one call).
        public static long MaxPieceTicks;    // (way_end: a build's longest piece - what a frame of it can cost)
        public static int MaxPieceSlot = -1;
        public static bool RunBuild(IEnumerator<int> it, double budgetMs)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            long budget = (long)(budgetMs * System.Diagnostics.Stopwatch.Frequency / 1000.0);
            while (true)
            {
                long p0 = System.Diagnostics.Stopwatch.GetTimestamp();
                if (!it.MoveNext()) return true;
                long p = System.Diagnostics.Stopwatch.GetTimestamp() - p0;
                int slot = it.Current;
                Spent[slot] += p;
                if (slot <= 2) Spent[11] += p;
                if (p > MaxPieceTicks) { MaxPieceTicks = p; MaxPieceSlot = slot; }
                if (budgetMs > 0 && System.Diagnostics.Stopwatch.GetTimestamp() - t0 > budget) return false;
            }
        }

        long dangerTop;

        public void Tick(double now)
        {
            Advance(now);
            if (dangerTop < KNow) dangerTop = KNow;
            long a0 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (; dangerTop < kSpots; dangerTop++) foreach (var d in dangers) MarkDecks(d, dangerTop, false);
            long a = System.Diagnostics.Stopwatch.GetTimestamp();
            Spent[10] += a - a0;
            WatchGlass(now);
            WatchArches(now);
            WatchRoasts(now);
            WatchFlows(now);
            WatchHands(now);
            WatchRopes(now);
            long g = System.Diagnostics.Stopwatch.GetTimestamp();
            Spent[9] += g - a;
            AdvanceDangers(now);
            Spent[5] += System.Diagnostics.Stopwatch.GetTimestamp() - g;
        }
    }
}
