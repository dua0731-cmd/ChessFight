using ChessFight.RagdollLab;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;
using Rungs = ChessFight.BotPlay.RouteCourse.Rungs;

namespace ChessFight.BotPlay
{
    // Up the cabinet's rolling ladders (RouteCourse.Ladders.cs): one bot at each end of a ladder's way, on it in the moment it
    // comes to stand there and up; the others in the middle of the stage, clear of both - whoever is by a body that takes hold of a wall
    // goes down. From the strip on top round the riser's corner with a hop, on to the next stage.
    public sealed partial class RoutePilot
    {
        const float RungOut = H.StageMid - .1f - H.LadderT;      // the ladder's face
        const float HoldOut = RungOut - .3f, StepOut = HoldOut - .5f, PassOut = H.StageIn + .4f;
        const float HoldTill = .65f;                  // s it stands there: later it is under way before one is up
        const float HoldFree = .5f;                   // s after it came to stand somebody else may pass there again
        const double RungsFor = 75.0, RungsOff = 10.0;
        int stageAt = -1, crossTo = -1;
        double stageFrom, crossAt;

        void LeaveLadders(double off = 0.0)
        {
            if (device != Device.Ladders) return;
            foreach (var line in course.Ladders.Lines) line.Leave(this);
            stageAt = crossTo = -1;
            Release(Device.Ladders, off);
        }

        // True: nothing else steers now.
        bool Ladders(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Ladders;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            if (!Rungs.Near(p, feet)) { LeaveLadders(); return false; }
            bool climbs = pawn.Climbing || pawn.ToppingOut;
            int at = ground && !climbs ? Rungs.At(p, feet) : Rungs.None;
            if (at == Rungs.Over + Rungs.Stages - 1) { LeaveLadders(); return false; }
            if (!Engage(Device.Ladders, T, "구르는 사다리 오르기")) return false;
            float cw = Rungs.Cw(p);
            if (climbs)
            {
                var into = Rungs.Outward(H.LadderCw(cw < H.StageCw[1] ? 0 : cw < H.StageCw[2] ? 1 : 2, T));
                input.grab = true;
                input.aim = into;
                input.move = pawn.ToppingOut ? into * .3f : into;
                return true;
            }
            if (crossTo >= 0)
            {
                // over the corner
                float since = (float)(T - crossAt);
                if (ground && since > .2f || since > 1.2f) crossTo = -1;
                else
                {
                    if (ground && since > .08f) { input.jump = true; jumped = true; }
                    var to = Flat(course.Origin + Landing(crossTo) - hips);
                    Move(ref input, Vector3.ClampMagnitude(to * 4f, WayMap.RunTop), false);
                    return true;
                }
            }
            if (at == Rungs.None)
            {
                // thrown, or on somebody: back over the stage
                Move(ref input, Flat(course.Origin + H.At(H.StageMid - .8f, cw, 0f) - hips) * 2f, false);
                return true;
            }
            if (at != stageAt)
            {
                if (at < Rungs.Over && stageAt < 0) stageFrom = T;
                if (at >= Rungs.Over)
                {
                    world.Line("route_ladder")?.S("bot", name).I("stage", at - Rungs.Over).F("s", (float)(T - stageFrom), "0.#").V("pos", p).End();
                    stageFrom = T;
                }
                stageAt = at;
            }
            if (T - stageFrom > RungsFor) { LeaveLadders(RungsOff); return false; }
            if (at >= Rungs.Over) Across(ref input, s, at - Rungs.Over, p, cw, T, ref jumped);
            else Up(ref input, pawn, s.Lines[at], at, p, cw, T);
            return true;
        }

        // On a stage: its turn at an end, or its place between them.
        void Up(ref PawnInput input, RagdollPawn pawn, RouteLine line, int k, Vector3 p, float cw, double T)
        {
            int n = line.At(this, T), spot = line.SpotOf(this);
            if (spot < 0 && (line.Spots[0] == null || line.Spots[1] == null))
            {
                int first = 0;
                for (int i = 0; i < line.Spots.Length; i++) if (line.Spots[i] != null) first++;
                // (as many go up to one as are free, the first in the line first)
                if (n <= first || line.Spots[0] == null && line.Spots[1] == null && n < 2)
                {
                    float a = line.Spots[0] == null ? WaitAt(k, 0, cw, T) : float.MaxValue, b = line.Spots[1] == null ? WaitAt(k, 1, cw, T) : float.MaxValue;
                    spot = a <= b ? 0 : 1;
                    line.Spots[spot] = this;
                }
            }
            if (spot < 0)
            {
                n = Mathf.Max(0, n - 2);
                float mid = H.StageCw[k] + (H.LadderFrom + H.LadderTo) * .5f, to = mid + (n / 2 + 1) / 2 * (n / 2 % 2 == 0 ? -1.05f : 1.05f), r = n % 2 == 0 ? H.StageMid - .75f : H.StageIn + .4f;
                Waiting = true;
                if (Mathf.Abs(cw - to) < .4f && Mathf.Abs(Rungs.Out(p) - r) < .2f) { input.aim = Rungs.Outward(cw); return; }
                Along(ref input, line, k, p, cw, to, r, T);
                return;
            }
            float end = Rungs.EndCw(k, spot), stood = Rungs.Stood(k, spot, T), till = H.LadderCycle - stood, side = (end - cw) * Mathf.Deg2Rad * Rungs.Out(p);
            if (Mathf.Abs(side) > .35f) { Along(ref input, line, k, p, cw, end, StepOut, T); return; }
            var into = Rungs.Outward(end);
            var right = Vector3.Cross(Vector3.up, into);
            bool on = stood < HoldTill || till < .2f;
            float want = on ? HoldOut + .15f : StepOut, dr = want - Rungs.Out(p);
            Waiting = true;
            if (!on && Mathf.Abs(side) < .08f && Mathf.Abs(dr) < .12f) { input.aim = into; return; }
            input.aim = into;
            input.move = Vector3.ClampMagnitude(into * Mathf.Clamp(dr * 5f, -1f, 1f) + right * Mathf.Clamp(side * 5f, -1f, 1f), 1f);
            // (hands off till it stands: taken as it comes, the body goes on to its side)
            if (on && (stood < HoldTill || till < .08f) && Rungs.Out(p) > HoldOut - .3f && Vector3.Dot(Flat(pawn.Facing).normalized, into) > .8f)
            {
                input.grab = true;
                input.move = into;
            }
        }

        // s till it could go up at that end.
        static float WaitAt(int k, int end, float cw, double T)
        {
            float walk = Mathf.Abs(Rungs.EndCw(k, end) - cw) * Mathf.Deg2Rad * H.StageMid / 2.3f + .3f, stood = Rungs.Stood(k, end, T);
            if (stood + walk < HoldTill - .1f) return walk;
            float till = H.LadderCycle - stood;
            return till > walk - .3f ? Mathf.Max(till, walk) : till + H.LadderCycle;
        }

        // Along the stage's strip, by its railing past whoever stands at an end - and not past there while somebody takes hold.
        void Along(ref PawnInput input, RouteLine line, int k, Vector3 p, float cw, float to, float r, double T)
        {
            float way = Mathf.Sign(to - cw), left = Mathf.Abs(to - cw);
            for (int e = 0; e < 2; e++)
            {
                if (line.Spots[e] == null || line.Spots[e] == this) continue;
                float at = (Rungs.EndCw(k, e) - cw) * way;       // (degrees ahead of it)
                if (at < -3.2f || at - 3.2f > left) continue;
                float need = (at + 3.2f) * Mathf.Deg2Rad * H.StageMid / 2.3f, stood = Rungs.Stood(k, e, T);
                bool open = stood > HoldFree && H.LadderCycle - stood > need;
                if (!open && at > 2.9f)
                {
                    Waiting = true;
                    if (at > 3.6f) { to = cw + way * (at - 3.4f); left = at - 3.4f; break; }
                    input.aim = Rungs.Outward(cw + way * 90f);
                    return;
                }
                if (at < left) r = PassOut;
            }
            bool far = left > 3.5f;
            GoTo(ref input, course.Origin + H.At(far ? PassOut + .3f : r, far ? cw + way * 3.5f : to, p.y), WayMap.RunTop);
        }

        // From the strip over ladder k to the next stage: that one's floor begins where this strip ends, but nearer the hall's middle -
        // round the corner of its riser there is nothing to stand on for a step.
        void Across(ref PawnInput input, RouteCourse.Rungs s, int k, Vector3 p, float cw, double T, ref bool jumped)
        {
            foreach (var line in s.Lines) line.Leave(this);
            float corner = H.StageCw[k + 1], r = Rungs.Out(p);
            var off = H.At(H.StageMid + .3f, corner - 2f, p.y);
            float stood = Rungs.Stood(k + 1, 0, T);
            var there = s.Lines[k + 1].Spots[0];
            // (not beside somebody who is about to go up at that end)
            bool open = there == null || stood > HoldFree && stood < H.LadderCycle - 2.4f;
            if (open)
                foreach (var o in RagdollPawn.All)
                    if (o != null && o != me && o.Hips != null && Flat(o.Hips.position - course.Origin - Landing(k + 1)).magnitude < .4f && Mathf.Abs(o.Hips.position.y - hips.y) < .6f) open = false;
            if (!open)
            {
                int before = 0;
                foreach (var o in RagdollPawn.All)
                    if (o != null && o != me && o.Hips != null)
                    {
                        var q = o.Hips.position - course.Origin;
                        if (Mathf.Abs(q.y - p.y) < .5f && Rungs.Out(q) > H.StageMid && Rungs.Cw(q) > cw + .1f && Rungs.Cw(q) < corner) before++;
                    }
                Waiting = true;
                var at = H.At(H.R - .5f, corner - 3.2f - 1.1f * before, p.y);
                if (Flat(at - p).magnitude < .2f) { input.aim = Rungs.Outward(cw + 90f); return; }
                GoTo(ref input, course.Origin + at, WayMap.RunTop);
                return;
            }
            var d = Flat(off - p);
            var way = Flat(Landing(k + 1) - off).normalized;
            if (cw > corner - 3f && r < H.StageMid + .6f && Vector3.Dot(Flat(vel), way) > 1.2f && Vector3.Dot(d, way) < .25f)
            {
                crossTo = k + 1;
                crossAt = T;
                input.jump = true;
                jumped = true;
                Leaps++;
                Move(ref input, way * WayMap.RunTop, false);
                return;
            }
            // (from a step before the edge, so that it runs the way it goes)
            var from = off - way * .7f;
            from = H.At(Mathf.Max(Rungs.Out(from), H.StageMid + .3f), Rungs.Cw(from), p.y);
            if (Vector3.Dot(d, way) > .9f || Mathf.Abs(Vector3.Cross(way, d).y) > .25f && Vector3.Dot(d, way) > .1f) GoTo(ref input, course.Origin + from, WayMap.RunTop);
            else if (Vector3.Dot(d, way) < .1f && Vector3.Dot(Flat(vel), way) < 1.2f) GoTo(ref input, course.Origin + from, 2f);
            else Move(ref input, way * WayMap.RunTop, false);
        }

        // Where a hop round the corner comes down on stage k.
        static Vector3 Landing(int k) => H.At(H.StageMid - .75f, H.StageCw[k] + 1.6f, 0f);
    }
}
