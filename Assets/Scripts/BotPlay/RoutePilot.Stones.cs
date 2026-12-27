using System;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Over things to leap from one to the next above a depth, by the clock (Stones.cs: the chapel's dishes, trumpets and censers, the
    // jewel workshop's sieves and grindstones): in line before the first in the lane whose turn comes soonest; off as soon as this
    // body, from where it stands and as fast as it is, gets over with something in hand and nothing better comes; in the air
    // towards the place on it nearest to where it comes down; and on, before whatever is about to happen to the one it stands on.
    public sealed partial class RoutePilot
    {
        const double StonesFor = 100.0, StonesOff = 4.0;
        const double StoneThink = .03;                // s between two looks for a leap while it waits
        RouteCourse.Passage passage;
        int stoneOn = -1, stoneTo = -1, stoneSeat = -1;
        const double StonePatience = 6.0, StoneLine = 10.0;     // s on one of them, and before them, after which going counts for more and more
        const float StoneSwaps = 3f;                  // s that a leap is worse when somebody comes the other way
        double stoneAt = -1, stoneLands, stoneAsk, stoneLook, stoneSince, stoneAside;
        float stoneShift, stoneFrame, stoneUp;        // m to the side that it goes round others; s from one look to the next; m that its leap goes up
        bool stoneHop, stoneRuns;
        Func<int, float> stoneCost;

        void LeaveStones(double off = 0.0)
        {
            if (device != Device.Stones) return;
            passage.Tops.Leave(this);
            passage.Line.Leave(this);
            passage = null;
            stoneOn = stoneTo = stoneSeat = -1;
            stoneAt = -1;
            stoneHop = stoneRuns = false;
            Release(Device.Stones, off);
        }

        void TellStone(string what, Vector3 f, double T) =>
            world.Line("route_stone")?.S("bot", name).S("what", what).I("on", stoneOn).I("to", stoneTo).I("seat", stoneSeat).F("s", (float)(T - deviceFrom), "0.#")
                 .F("left", stoneOn >= 0 ? passage.S.Left(stoneOn, T) : -1f, "0.#").F("up", stoneUp, "0.##").V("vel", vel).V("pos", f).End();

        // True: nothing else steers now.
        bool OnStones(ref PawnInput input, double T, float dt, ref bool jumped)
        {
            if (course.Passages.Count == 0) return false;
            stoneFrame = dt;
            var f = hips - course.Origin;
            f.y -= course.Book.Stand;                 // (its feet)
            if (device != Device.Stones)
            {
                if (!ground) return false;
                RouteCourse.Passage at = null;
                foreach (var w in course.Passages)
                {
                    if (!w.S.Near(f) || !w.S.Always && clip != null && going) continue;
                    w.Ask(T);
                    if (w.S.Ready && (w.S.Before(f) || w.S.Under(f, T) >= 0)) { at = w; break; }
                }
                if (at == null || !Engage(Device.Stones, T, at.S.Name)) return false;
                passage = at;
                stoneAsk = stoneLook = stoneAside = 0;
                stoneSince = T;
                stoneShift = 0f;
                TellStone("in", f, T);
            }
            var s = passage.S;
            passage.Ask(T);
            if (T - deviceFrom > StonesFor) { TellStone("long", f, T); LeaveStones(StonesOff); return false; }
            Intent = s.Name;
            loose = false;
            if (stoneHop)
            {
                float since = (float)(T - stoneAt);
                if (!ground || since < .3f)
                {
                    if (f.y < s.Where(stoneTo, T).y - 2.2f) { TellStone("off", f, T); LeaveStones(); return false; }
                    if (ground && since > .08f && since < .2f) input.jump = jumped = true;      // (it did not take: again)
                    FlyStone(ref input, f, T);
                    return true;
                }
                stoneHop = false;
                stoneLook = 0;
                if (s.Over(stoneTo) && Flat(s.Nearest(stoneTo, f, T, 0f) - f).sqrMagnitude < .09f)
                {
                    TellStone("over", f, T);
                    LeaveStones();
                    return false;
                }
                stoneOn = s.Under(f, T);
                TellStone(stoneOn == stoneTo ? "on" : stoneOn >= 0 ? "other" : "missed", f, T);
                stoneTo = -1;
            }
            if (!ground)
            {
                if (T - lastGround > 1.8 || !s.Near(f)) { TellStone("off", f, T); LeaveStones(); return false; }
                // (shoved off, or it sank away under it: to whatever is nearest)
                int by = NearestStone(s, f, T);
                if (by < 0) return true;
                var to = Flat(s.Nearest(by, f + Flat(vel) * .3f, T + .3, s.Inside) - f);
                Move(ref input, Vector3.ClampMagnitude(to * 3f - Flat(vel) * .5f, WayMap.SprintTop), true);
                return true;
            }
            int on = s.Under(f, T);
            if (on >= 0) { OnStone(ref input, on, f, T, ref jumped); return true; }
            if (s.Places > 0 && s.Before(f)) { BeforeStones(ref input, f, T, ref jumped); return true; }
            // (back on the floor before them, or over)
            TellStone("past", f, T);
            LeaveStones();
            return false;
        }

        // In the line: its own place there, and off from the front rank.
        void BeforeStones(ref PawnInput input, Vector3 f, double T, ref bool jumped)
        {
            var s = passage.S;
            if (stoneOn >= 0) { stoneOn = -1; stoneSince = T; }
            if (!stoneRuns && (stoneSeat < 0 || T >= stoneAsk || !passage.Line.Open(0, stoneSeat, this, T)))
            {
                stoneAsk = T + .4;
                int best = -1;
                float least = float.MaxValue;
                for (int i = 0; i < s.Places; i++)
                {
                    if (!passage.Line.Open(0, i, this, T) || i != stoneSeat && StoodAt(s.Place(i), f)) continue;
                    float walk = Flat(s.Place(i) - f).magnitude / WayMap.RunTop, d = walk + s.Left(s.LaneOf(i), T + walk) + 1.6f * s.Rank(i) - (i == stoneSeat ? .7f : 0f);
                    if (d < least) { least = d; best = i; }
                }
                if (best != stoneSeat) passage.Line.Leave(this);
                stoneSeat = best;
            }
            Waiting = true;
            if (stoneSeat < 0) { StandBy(ref input, Spaced(hips), s.Ahead); return; }
            passage.Line.Take(0, stoneSeat, this, T);
            // (from the lane it is in on the way there, too)
            bool front = s.Rank(stoneSeat) == 0;
            if (front && StonesOn(ref input, s.Lane(f), f, T, ref jumped)) return;
            loose = !front;
            StandBy(ref input, course.Origin + AtHeight(s.Place(stoneSeat), hips.y - course.Origin.y), s.Ahead, 2.6f, .35f);
        }

        bool StoodAt(Vector3 place, Vector3 f)
        {
            foreach (var o in RagdollPawn.All)
                if (o != null && o != me && o.Hips != null && Flat(o.Hips.position - course.Origin - place).sqrMagnitude < .16f && Flat(place - f).sqrMagnitude > .16f) return true;
            return false;
        }

        // On one of them: its claim to it, the next leap, or where it waits for that.
        void OnStone(ref PawnInput input, int on, Vector3 f, double T, ref bool jumped)
        {
            var s = passage.S;
            if (on != stoneOn)
            {
                stoneOn = on;
                stoneSince = T;
                stoneRuns = false;
                stoneLook = 0;
                passage.Line.Leave(this);
                stoneSeat = -1;
            }
            ClaimStone(on, T);
            Waiting = true;
            if (StonesOn(ref input, on, f, T, ref jumped)) return;
            var own = Flat(s.Waits(on, f + Aside(s, on, f, T), T) - f);
            // (its top runs under it, or leans: against that)
            var slips = s.Slips(on, T);
            Move(ref input, (own.magnitude > .12f ? Vector3.ClampMagnitude(own * 4f, 2f) : Vector3.zero) - s.Belt(on) - slips, slips.sqrMagnitude > 1f && own.sqrMagnitude > .5f);
            int j = s.Next(on, T, out _);
            if (j >= 0) input.aim = Flat(s.Where(j, T) - f).normalized;
        }

        void ClaimStone(int k, double T)
        {
            int seat = passage.Tops.Of(k, this, T);
            for (int i = 0; seat < 0 && i < passage.S.Room; i++) if (passage.Tops.Open(k, i, this, T)) seat = i;
            if (seat >= 0) passage.Tops.Take(k, seat, this, T);
        }

        // What it costs that others have it already, stand on it or come from it.
        float StoneCost(int k)
        {
            var s = passage.S;
            if (s.Over(k)) return 0f;
            var tops = passage.Tops;
            float swaps = 0f;
            for (int i = 0; stoneOn >= 0 && i < s.Room; i++)
            {
                var o = tops.Who(stoneOn, i, now);
                if (o != null && o != this && o.passage == passage && o.stoneOn == k) { swaps = StoneSwaps; break; }
            }
            if (s.Breadth > 0f)
            {
                var f = hips - course.Origin;
                return InWay(s, AcrossStone(s, f), s.Where(k, now), .95f) * s.Shared + swaps;
            }
            // (who claimed it later than this one keeps out of its way, not this one out of his)
            int mine = tops.Of(k, this, now), have = 0;
            for (int i = 0; i < (mine >= 0 ? mine : s.Room); i++) if (!tops.Open(k, i, this, now)) have++;
            if (mine < 0 && have == s.Room) return 99f;
            for (int i = 0; have == 0 && i < RagdollPawn.All.Count; i++)
            {
                var o = RagdollPawn.All[i];
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                q.y -= course.Book.Stand;
                if (!s.On(k, q, now)) continue;
                have = 1;                             // (a person, or one that was shoved on to it, without a claim)
                for (int j = 0; j < s.Room; j++) if (tops.Who(k, j, now)?.me == o) have = 0;
            }
            return have * s.Shared + swaps;
        }

        static float AcrossStone(Stones s, Vector3 p) => p.x * s.Ahead.z - p.z * s.Ahead.x;

        // How many are on a broad one, or in the air to it, as far across as that.
        int InWay(Stones s, float across, Vector3 mid, float along)
        {
            int n = 0;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                q.y -= course.Book.Stand;
                if (q.y < mid.y - .8f || q.y > mid.y + 1.6f || Mathf.Abs(Vector3.Dot(q - mid, s.Ahead)) > along || Mathf.Abs(AcrossStone(s, q) - across) > s.Breadth) continue;
                n++;
            }
            return n;
        }

        // Waiting on a broad one: a little to the side, where fewer are in its way there and on the next.
        Vector3 Aside(Stones s, int on, Vector3 f, double T)
        {
            if (s.Breadth <= 0f) return default;
            var side = new Vector3(s.Ahead.z, 0f, -s.Ahead.x);
            if (T >= stoneAside)
            {
                stoneAside = T + .25;
                float least = float.MaxValue, from = AcrossStone(s, f);
                int next = s.Next(on, T, out _);
                for (int i = -3; i <= 3; i++)
                {
                    float d = i * .5f, c = Mathf.Abs(d) * .6f;
                    var at = s.Waits(on, f + side * d, T);
                    if (Mathf.Abs(AcrossStone(s, at) - from - d) > .3f) continue;
                    c += InWay(s, from + d, s.Where(on, T), .95f) + (next >= 0 && !s.Over(next) ? InWay(s, from + d, s.Where(next, T), .95f) * 1.2f : 0f);
                    if (c < least) { least = c; stoneShift = d; }
                }
                if (least == float.MaxValue) stoneShift = 0f;
            }
            return side * stoneShift;
        }

        // Off to the next now, or after the few steps there is room for.
        bool StonesOn(ref PawnInput input, int from, Vector3 f, double T, ref bool jumped)
        {
            var s = passage.S;
            if (!stoneRuns && T < stoneLook) return false;
            stoneLook = T + StoneThink;
            stoneCost ??= StoneCost;
            int to = s.Choose(from, f, Flat(vel), T, stoneRuns ? stoneTo : -1, stoneCost,
                Mathf.Max(0f, (float)(T - stoneSince - (stoneOn >= 0 ? StonePatience : StoneLine))), out float run, out var way, out var down, out float flies);
            stoneUp = to < 0 ? 0f : down.y - f.y;
            if (to < 0)
            {
                if (stoneRuns) TellStone("stop", f, T);
                stoneRuns = false;
                return false;
            }
            Waiting = false;
            if (to != stoneTo && stoneTo >= 0) passage.Tops.Leave(this);
            stoneTo = to;
            if (stoneOn >= 0) ClaimStone(stoneOn, T);
            if (!s.Over(to)) ClaimStone(to, T);
            // (what comes before its next look is now)
            if (run > stoneFrame * .7f)
            {
                if (!stoneRuns) { stoneRuns = true; TellStone("run", f, T); }
                Move(ref input, way * WayMap.SprintTop, true);
                return true;
            }
            stoneRuns = false;
            stoneHop = true;
            stoneAt = T;
            stoneLands = T + flies;
            input.jump = jumped = true;
            Leaps++;
            TellStone("hop", f, T);
            FlyStone(ref input, f, T);
            return true;
        }

        void FlyStone(ref PawnInput input, Vector3 f, double T)
        {
            var s = passage.S;
            if (!s.Over(stoneTo)) ClaimStone(stoneTo, T);
            float rem = Mathf.Max(.1f, (float)(stoneLands - T));
            var want = Vector3.ClampMagnitude(Flat(s.Nearest(stoneTo, f + Flat(vel) * rem, T + rem, s.Inside) - f) / rem, WayMap.SprintTop + 1.5f);
            var ask = want + (want - Flat(vel)) * .7f;
            Move(ref input, ask, ask.magnitude > 2.4f);
            if (want.sqrMagnitude > .04f) input.aim = want.normalized;
        }

        int NearestStone(Stones s, Vector3 f, double T)
        {
            int best = -1;
            float least = 9f;
            for (int k = 0; k < s.All; k++)
            {
                if (s.Where(k, T).y > f.y + .7f) continue;
                float d = Flat(s.Nearest(k, f, T + .3, s.Inside) - f).sqrMagnitude;
                if (d < least) { least = d; best = k; }
            }
            return best;
        }
    }
}
