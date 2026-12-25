using System;
using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // A person's line in a time of its own (R1152, 12-25). A piece past something that moves goes only at the moments at which the
    // thing stands as it stood for that person. A bot that was late for one of them, shoved or slower than it had reckoned, let go
    // of the piece, turned back to a start and stood there for the next: three times a match on the water garden, nine in ten of them
    // on plain level floor - the spin bars of the first square, the robot arms on the dyke - where anybody runs on and jumps when the
    // bar comes. So where the piece lies on such floor and its moment is past or a while off, the bot looks whether there is a time
    // of its own along the line: on, slower, still, or over what comes with a jump. As it goes it holds to no such plan: a landing half
    // a metre further on than reckoned was enough to have a bar under its feet. A dozen times a second it sees whether anything comes
    // to where it is about to be, and only then thinks what keeps it clear for longest: a jump now or in a moment, a stop, a step back.
    public sealed partial class RoutePilot
    {
        const float OwnTick = .2f;                    // s one move on the floor takes
        const float OwnGain = .4f;                    // s it has to be there sooner than at the piece's own time
        const float OwnLong = 9f;                     // s it looks ahead
        const float OwnBody = .37f, OwnLeap = .32f;   // m round a body that nothing may come into: on its feet, in a jump
        const float OwnClear = .15f;                  // m its feet hang lower in a jump than they should
        const float OwnAir = 3.5f;                    // m/s2 it gets faster by in the air
        const float OwnUp = .2f, OwnFall = 1.3f;      // s after a jump that it can be down again (up a stair it is sooner), and the most
        const int OwnMost = 420;
        // (more than the least it can take counts what is left: over the square's five bars it finds a way at every one of 200 moments
        // with 240 looks, .06 s later than the soonest one; at 1 it takes 900 looks)
        const float OwnLeft = 1.5f;
        const float OwnNear = .36f, OwnFeet = .2f;    // the same two as it goes: a little wider than a body is
        const float OwnSight = 1.4f, OwnDt = .07f;    // s it looks ahead then, in steps of
        const double OwnThink = .08;                  // s from one such look to the next
        static readonly bool NoOwn = Array.IndexOf(BotPlayConfig.Args, "-botNoOwn") >= 0;

        enum OwnBy : byte { Still, On, Jump }
        struct OwnNode { public float S, V, F; public double T; public int Up; public OwnBy By; public bool Done, Else; }

        sealed class OwnLine
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<float> At = new List<float>();
            public readonly List<int> Row = new List<int>();
            public float Length => At.Count > 0 ? At[At.Count - 1] : 0f;

            public void Clear() { P.Clear(); At.Clear(); Row.Clear(); }

            public void Add(Vector3 p, int row)
            {
                float s = 0f;
                if (P.Count > 0) { var d = p - P[P.Count - 1]; d.y = 0f; s = Length + d.magnitude; }
                P.Add(p);
                At.Add(s);
                Row.Add(row);
            }

            public Vector3 Point(float s, out int row)
            {
                int i = 1;
                while (i < P.Count - 1 && At[i] < s) i++;
                row = Row[i - 1];
                if (P.Count < 2) return P[0];
                float len = At[i] - At[i - 1];
                if (s >= At[i]) row = Row[i];
                return Vector3.Lerp(P[i - 1], P[i], len > 1e-4f ? (s - At[i - 1]) / len : 1f);
            }
        }

        bool owning, ownAir;
        enum OwnDo : byte { On, Jump, Hold, Back, Save }
        OwnDo ownDo;
        double ownDidAt = -1;                         // when it chose that
        const float OwnClose = .6f, OwnFar = 1.3f;    // m on along its line that it is steered for
        float ownFar = OwnClose;
        double ownFarLook;
        int savedBy = -1;                             // which way it was getting out of the way last (OwnSave), and when
        double savedAt = -1;
        float ownOpen;                                // s nothing is in its way if it simply runs on
        double ownLook, ownAgain, ownThink, ownJumpAt = -1;
        int ownTill;
        Vector3 ownWay;
        float ownFloor;                               // the hips' height where it jumped
        OwnLine ownLine = new OwnLine(), ownTry = new OwnLine();
        List<OwnNode> ownSteps = new List<OwnNode>();
        readonly List<OwnNode> own = new List<OwnNode>();
        readonly HashSet<long> ownSeen = new HashSet<long>();
        public int Owns;
        string ownNo = "";                            // (for the log: why there was none last)

        // A piece that can be gone along in a time of its own, all of it.
        const float OwnWait = .5f;                    // s it would sooner wait for the piece's own moment
        bool OwnOnto(Clip c, int from = 0) => !NoOwn && !course.Plain(c) && !course.GoesUp(c) && course.LevelAll(c, from);

        void OwnReset() { owning = ownAir = false; ownJumpAt = -1; }

        // Is there one? `must`: the piece's own time is past, or shut. True: it goes by it from now on.
        bool OwnTake(double T, bool must)
        {
            if (NoOwn || clip == null || !ground || T < ownLook || !RouteCourse.Room()) return false;
            ownLook = T + .3;
            int till = course.LevelTill(clip, row);
            if (RouteCourse.Explain) ownNo = "level " + (till - row);
            if (till < row + 8) return false;
            double was = t0 + till * Step, by = OwnPlan(T, till, must ? double.PositiveInfinity : was - OwnGain);
            if (RouteCourse.Explain) ownNo += double.IsPositiveInfinity(by) ? " none in " + own.Count : "";
            if (double.IsPositiveInfinity(by)) return false;
            if (!going) { going = true; slipped = 0; wentAt = rowSince = T; wentRow = row; }
            if (!owning) { Owns++; TellOwn("on", T, by, must ? 0.0 : was - by); }
            owning = true;
            ownAir = false;
            ownTill = till;
            ownAgain = T + .5;
            ownThink = 0;
            OwnTime(by);
            return true;
        }

        void OwnTime(double by)
        {
            double was = t0;
            t0 = by - ownTill * Step;
            if (Math.Abs(t0 - was) > .05) Later();
        }

        void TellOwn(string what, double T, double by, double sooner)
        {
            if (!RouteCourse.Explain) return;
            int jumps = 0, still = 0;
            foreach (var n in ownSteps) if (n.By == OwnBy.Jump) jumps++; else if (n.By == OwnBy.Still && n.Up >= 0) still++;
            world.Line("route_own")?.S("bot", name).S("what", what).I("piece", clip != null ? clip.Index : -1).I("row", row).F("len", ownLine.Length, "0.#").F("secs", (float)(by - T), "0.##").F("sooner", (float)sooner, "0.##")
                 .I("jumps", jumps).F("still", still * OwnTick, "0.#").I("nodes", own.Count).V("pos", hips - course.Origin).End();
        }

        // When it is at that look at the soonest, straight there or along the person's line; `before`: later than that is no use.
        double OwnPlan(double T, int till, double before)
        {
            int near = row;
            float least = float.MaxValue;
            for (int r = row; r <= till && r < row + 80; r++)
            {
                if (!clip.R[r].Stands || clip.R[r].Kind != On.Ground) continue;
                float d = Flat(course.Place(clip, r, T) - hips).magnitude - (r - row) * .004f;
                if (d < least) { least = d; near = r; }
            }
            double best = double.PositiveInfinity;
            float v = Flat(vel).magnitude, first = float.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                // (as far ahead as it can walk to, half as far, and to where it is nearest)
                int join = k == 2 ? near : till - (till - near) * k / 2;
                while (join > near && (!clip.R[join].Stands || clip.R[join].Kind != On.Ground)) join--;
                if (k < 2 && join <= near + 6) continue;
                var at = course.Place(clip, join, T);
                if (Flat(at - hips).magnitude > .5f && !course.Walk(hips, at)) continue;
                ownTry.Clear();
                ownTry.Add(hips, row);
                for (int r = join; r <= till; r++)
                {
                    if (!clip.R[r].Stands || clip.R[r].Kind != On.Ground) continue;
                    var p = course.Place(clip, r, T);
                    if (r < till && Flat(p - ownTry.P[ownTry.P.Count - 1]).magnitude < .18f) continue;
                    ownTry.Add(p, r);
                }
                if (ownTry.P.Count < 2 || ownTry.Length < .4f || k > 0 && ownTry.Length > first * 1.6f + 1f) continue;
                first = Mathf.Min(first, ownTry.Length);
                float along = Mathf.Clamp(Vector3.Dot(Flat(vel), Flat(ownTry.Point(.4f, out _) - hips).normalized), 0f, v);
                // (another line only if it is there a good deal sooner)
                double by = OwnSearch(T, along, Math.Min(before, best - .3));
                if (by >= Math.Min(before, best)) continue;
                best = by;
                (ownLine, ownTry) = (ownTry, ownLine);
                ownSteps.Clear();
                for (int i = ownEnd; i >= 0; i = own[i].Up) ownSteps.Add(own[i]);
                ownSteps.Reverse();
            }
            // (nothing goes along it now, or only after a while: round what is there)
            if (first < float.MaxValue && best > T + first / OwnTop + WeaveGain + .3f)
            {
                double by = Weave(T, near, till, ownTry);
                if (by < Math.Min(before, best - WeaveGain))
                {
                    best = by;
                    (ownLine, ownTry) = (ownTry, ownLine);
                    ownSteps.Clear();
                }
            }
            // (what comes after the level part has its own time)
            if (till < clip.R.Length - 1 && !double.IsPositiveInfinity(best) && !course.Still(clip, till, best - till * Step, 100)) return double.PositiveInfinity;
            return best;
        }

        int ownEnd;

        double OwnSearch(double T, float v, double before)
        {
            own.Clear();
            ownSeen.Clear();
            float len = ownTry.Length, top = OwnTop;
            own.Add(new OwnNode { V = Mathf.Min(v, top), T = T, Up = -1 });
            while (own.Count < OwnMost)
            {
                int at = -1;
                for (int i = 0; i < own.Count; i++) if (!own[i].Done && (at < 0 || own[i].F < own[at].F)) at = i;
                if (at < 0) break;
                var n = own[at];
                n.Done = true;
                own[at] = n;
                if (n.T + (len - n.S) / top > before || n.T - T > OwnLong) continue;
                if (n.S >= len - .2f) { ownEnd = at; return n.T; }
                if (OwnMove(at, true, T, len, top)) continue;
                // (something is there: later, or over it, from here or from one of the steps before)
                int more = 3;
                for (int a = at; a >= 0 && more > 0; a = own[a].Up)
                {
                    if (own[a].Else) continue;
                    var o = own[a];
                    o.Else = true;
                    own[a] = o;
                    more--;
                    OwnMove(a, false, T, len, top);
                    OwnJump(a, T, len, top);
                }
            }
            return double.PositiveInfinity;
        }

        bool OwnMove(int at, bool on, double T, float len, float top)
        {
            var n = own[at];
            float v = on ? Mathf.Min(top, n.V + RouteCourse.Accel * OwnTick) : Mathf.Max(0f, n.V - RouteCourse.Accel * OwnTick), s = Mathf.Min(len, n.S + (n.V + v) * .5f * OwnTick);
            for (int i = 1; i <= 2; i++)
                if (course.Met(ownTry.Point(Mathf.Lerp(n.S, s, i * .5f), out _), 0f, n.T + i * .5 * OwnTick, OwnBody)) return false;
            OwnAdd(at, s, v, n.T + OwnTick, on ? OwnBy.On : OwnBy.Still, T, len, top);
            return true;
        }

        void OwnJump(int at, double T, float len, float top)
        {
            var n = own[at];
            if (n.By == OwnBy.Jump && n.Up >= 0 || breath < .1f) return;   // (not straight out of a landing)
            float s = n.S, v = n.V, from = ownTry.Point(s, out _).y, was = 0f, t = 0f;
            const float Dt = .0863f;
            while (true)
            {
                t += Dt;
                v = Mathf.Min(top, v + OwnAir * Dt);
                s += v * Dt;
                if (s > len + .2f || t > OwnFall) return;
                var p = ownTry.Point(Mathf.Min(len, s), out _);
                float over = from + WayMap.FeetAt(t, WayMap.Kick) - p.y;
                if (t > OwnUp && over <= 0f) { t -= Dt * -over / Mathf.Max(.01f, was - over); break; }
                if (course.Met(p, Mathf.Max(0f, over - OwnClear), n.T + t, OwnLeap)) return;
                was = over;
            }
            OwnAdd(at, Mathf.Min(len, s), v * .85f, n.T + t + .04f, OwnBy.Jump, T, len, top);
        }

        void OwnAdd(int up, float s, float v, double t, OwnBy by, double T, float len, float top)
        {
            long key = ((long)(s / .2f) << 24) | ((long)((t - T) / .1) << 4) | (uint)(v / 1.3f);
            if (!ownSeen.Add(key)) return;
            own.Add(new OwnNode { S = s, V = v, T = t, Up = up, By = by, F = (float)(t - T) + OwnLeft * (len - s) / top + (by == OwnBy.Jump ? .12f : by == OwnBy.Still ? .03f : 0f) });
        }

        // Along by its own time (true: nothing else steers).
        bool OwnGo(ref PawnInput input, double T, ref bool dived, ref bool jumped)
        {
            if (clip == null || !going || leaping) { OwnReset(); return false; }
            Intent = "움직이는 것 피해 달리기";
            // (off the floor, or with a foot on what it jumps over)
            bool up = ownJumpAt >= 0 && T - ownJumpAt < .6 && hips.y - ownFloor > .3f;
            if (up || !ground && T - lastGround > .08)
            {
                ownAir = true;
                if (T - lastGround > 1.5) { Drop("fell"); return true; }
                Move(ref input, ownWay * WayMap.SprintTop, true);
                return true;
            }
            if (ownJumpAt >= 0 && T - ownJumpAt < .12) { input.jump = jumped = true; Move(ref input, ownWay * WayMap.SprintTop, true); return true; }
            // how far along it is
            float s = 0f, least = float.MaxValue;
            for (int i = 1; i < ownLine.P.Count; i++)
            {
                Vector3 a = ownLine.P[i - 1], d = Flat(ownLine.P[i] - a), q = Flat(hips - a);
                float len = d.magnitude, far = len > .01f ? Mathf.Clamp(Vector3.Dot(q, d) / len, 0f, len) : 0f, aside = (q - (len > .01f ? d * (far / len) : Vector3.zero)).magnitude;
                if (aside < least - .02f) { least = aside; s = ownLine.At[i - 1] + far; }
            }
            ownLine.Point(s, out int r);
            if (r > row) { row = r; rowSince = T; }
            act = ActAfter(row);
            if (s >= ownLine.Length - .3f)
            {
                OwnReset();
                row = ownTill;
                act = ActAfter(row);
                rowWas = -1;
                rowSince = T;
                t0 = T - row * Step;
                Later();
                return false;
            }
            if (T - wentAt > 14.0) { Drop("slow"); return true; }
            if (least > .9f && T >= ownAgain || ownAir && least > .5f)
            {
                // (carried off, or down to the side of it: a line from here)
                double by = OwnPlan(T, ownTill, double.PositiveInfinity);
                if (!double.IsPositiveInfinity(by)) { OwnTime(by); s = 0f; }
                ownAgain = T + .5;
                ownThink = 0;
            }
            else if (T >= ownAgain)
            {
                ownAgain = T + .5;
                double by = T + (ownLine.Length - s) / 3.2f;
                if (Math.Abs(by - ownTill * Step - t0) > .3) OwnTime(by);
            }
            if (ownAir) { ownAir = false; ownJumpAt = -1; ownThink = 0; }
            var off = Flat(hips - ownLine.Point(s, out _)) * .5f;
            float v = Mathf.Clamp(Vector3.Dot(Flat(vel), Flat(ownLine.Point(Mathf.Min(ownLine.Length, s + .5f), out _) - ownLine.Point(Mathf.Max(0f, s - .1f), out _)).normalized), -2.8f, 4f);
            if (T >= ownThink) { ownThink = T + OwnThink; OwnDecide(T, ref s, ref off, v); }
            if (RouteCourse.Explain) steers = $"own {ownDo} at {s:0.0} of {ownLine.Length:0.0}, {least:0.0} aside, v {v:0.0}, open {ownOpen:0.0}";
            if (ownDo == OwnDo.Jump)
            {
                ownJumpAt = T;
                ownFloor = hips.y;
                ownWay = Flat(ownLine.Point(Mathf.Min(ownLine.Length, s + 2f), out _) - hips).normalized;
                input.jump = jumped = true;
                Leaps++;
                Move(ref input, ownWay * WayMap.SprintTop, true);
                return true;
            }
            Flees = ownDo != OwnDo.On && ownDo != OwnDo.Hold;
            if (ownDo == OwnDo.Save) { OwnSave(ref input, T, ref jumped); return true; }
            if (ownDo == OwnDo.On && T >= boundNext && ownOpen >= OwnSight && OwnFor(T, s, off, v, 0f, -1f, 0f, 1.9f) >= 1.9f && HopNow(ref input, T, ref dived, ref jumped)) { OwnReset(); return true; }
            if (ownDo != OwnDo.Hold && HopReady(T, out float run) && HopOpen(ref input, run, T, ref dived, ref jumped)) return true;
            if (ownDo == OwnDo.Hold)
            {
                input.aim = ownWay = Flat(ownLine.Point(Mathf.Min(ownLine.Length, s + 1f), out _) - hips).normalized;
                Waiting = true;
                return true;
            }
            bool on = ownDo == OwnDo.On;
            if (on && T >= ownFarLook)
            {
                // (round a corner of it where there is room for that)
                ownFarLook = T + .1;
                var to = ownLine.Point(Mathf.Min(ownLine.Length, s + OwnFar), out _);
                ownFar = course.Walk(hips, to) && course.Foothold((hips + to) * .5f) ? OwnFar : OwnClose;
            }
            var want = Flat(ownLine.Point(on ? Mathf.Min(ownLine.Length, s + ownFar) : Mathf.Max(0f, s - 1f), out _) - hips).normalized * (on ? WayMap.SprintTop : 2.8f);
            if (on) ownWay = want.normalized;
            Move(ref input, Apart(want), true);
            return true;
        }

        // On, as long as nothing comes to where it is about to be. If something does: what keeps it clear for longest, and of those that
        // do so equally long the first here. What it is at already counts for a little more and going back for a good deal less: by
        // what the last hundredths of a second showed alone it changed its mind up to ten times over one turning bar (12-25).
        const float OwnKeeps = .15f, OwnTurns = .3f;  // s
        const float OwnSafe = .5f;                    // s nothing comes to it, at least: else out of the way by any way there is
        const float OwnRear = .4f;                    // m along its line from which it can go back along it

        void OwnDecide(double T, ref float s, ref Vector3 off, float v)
        {
            var was = T - ownDidAt < .3 ? ownDo : OwnDo.On;
            ownDidAt = T;
            ownDo = OwnDo.On;
            float free = ownOpen = OwnFor(T, s, off, v, 0f, -1f, 0f, OwnSight), best = free;
            if (free >= OwnSight - .1f) return;
            if (Reweave(T))
            {
                s = 0f;
                off = Vector3.zero;
                v = Mathf.Max(0f, Vector3.Dot(Flat(vel), Flat(ownLine.Point(.5f, out _) - hips).normalized));
                free = ownOpen = OwnFor(T, s, off, v, 0f, -1f, 0f, OwnSight);
                best = free;
                if (free >= OwnSight - .1f) return;
            }
            if (was == OwnDo.On && free >= OwnSafe) best += OwnKeeps;
            bool can = breath >= .1f;
            for (int k = 0; can && k <= 6 && free < OwnSight; k++) OwnBest(k == 0 ? OwnDo.Jump : OwnDo.On, OwnFor(T, s, off, v, 0f, k * .1f, 0f, OwnSight), was, ref free, ref best);
            for (int k = 1; k <= 4 && free < OwnSight; k++) OwnBest(OwnDo.Hold, OwnFor(T, s, off, v, k * .22f, -1f, 0f, OwnSight), was, ref free, ref best);
            if (can && free < OwnSight) OwnBest(OwnDo.Hold, OwnFor(T, s, off, v, .2f, 0f, 0f, OwnSight), was, ref free, ref best);
            for (int k = 1; s > OwnRear && k <= 2 && free < OwnSight; k++) OwnBest(OwnDo.Back, OwnFor(T, s, off, v, 0f, -1f, k * .4f, OwnSight), was, ref free, ref best);
            if (free < OwnSafe) ownDo = OwnDo.Save;
        }

        void OwnBest(OwnDo what, float clear, OwnDo was, ref float free, ref float best)
        {
            float worth = clear;
            if (clear >= OwnSafe && what == was) worth += OwnKeeps;
            if (free >= OwnSafe && what == OwnDo.Back) worth -= OwnTurns;
            if (worth < best + .01f) return;
            best = worth;
            free = clear;
            ownDo = what;
        }

        // How long nothing comes to it if it stops for `hold` s (or goes back for `back` s and stands there) and then runs on, with a jump
        // `jump` s after that (-1: none).
        float OwnFor(double T, float s, Vector3 off, float v, float hold, float jump, float back, float most)
        {
            float from = 0f, top = Mathf.Max(v, OwnTop), up = -1f;
            for (float t = 0f; t < most;)
            {
                float feet = 0f;
                if (up >= 0f)
                {
                    up += OwnDt;
                    v = Mathf.Min(top, v + OwnAir * OwnDt);
                }
                else if (back > 0f) v = t < back ? Mathf.Max(-2.8f, v - RouteCourse.Accel * OwnDt) : Mathf.MoveTowards(v, 0f, RouteCourse.Accel * OwnDt);
                else if (t < hold) v = Mathf.MoveTowards(v, 0f, RouteCourse.Accel * OwnDt);
                else
                {
                    v = Mathf.Min(top, v + RouteCourse.Accel * OwnDt);
                    if (jump >= 0f && t >= hold + jump - .001f) { up = 0f; jump = -1f; from = ownLine.Point(s, out _).y; }
                }
                s = Mathf.Clamp(s + v * OwnDt, 0f, ownLine.Length);
                t += OwnDt;
                var p = ownLine.Point(s, out _) + off;
                if (up > 0f)
                {
                    float over = from + WayMap.FeetAt(up, WayMap.Kick) - p.y;
                    if (up > OwnUp && over <= 0f) { up = -1f; v *= .85f; }
                    else feet = Mathf.Max(0f, over - OwnFeet);
                }
                if (course.Met(p, feet, T + t, OwnNear)) return t;
            }
            return most;
        }

        // Where nothing has it for longest: standing, at a run to any side, or up in a jump.
        void OwnSave(ref PawnInput input, double T, ref bool jumped)
        {
            float best = -1f;
            int by = 0, was = T - savedAt < .25 ? savedBy : -1;
            Vector3 way = Vector3.zero, on = ownWay != Vector3.zero ? ownWay : Flat(ownLine.Point(Mathf.Min(ownLine.Length, 1f), out _) - hips).normalized;
            bool leap = false;
            for (int k = 0; k < 10; k++)
            {
                bool jump = k == 9;
                if (jump && breath < .1f) continue;
                var d = k == 0 || jump ? Vector3.zero : Quaternion.AngleAxis(45f * (k - 1), Vector3.up) * on;
                if (k > 0 && !jump && !course.Broad(hips + d * 1.4f)) continue;
                float s = .1f;
                for (; s < 1.05f; s += .1f)
                    if (course.Met(hips + d * Mathf.Clamp(3.2f * (s - .07f), 0f, 2f), jump ? Mathf.Max(0f, WayMap.FeetAt(s, WayMap.Kick) - OwnClear) : 0f, T + s, OwnLeap)) break;
                if (k == 1) s += .12f;
                if (k == was) s += .15f;              // (that way already: not to and fro)
                if (s > best + .01f) { best = s; way = d; leap = jump; by = k; }
            }
            savedBy = by;
            savedAt = T;
            if (leap) { ownJumpAt = T; ownFloor = hips.y; ownWay = Vector3.zero; input.jump = jumped = true; }
            else if (way != Vector3.zero) Move(ref input, way * 3.4f, true);
            Waiting = way == Vector3.zero;
        }
    }
}
