using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The pilot's moves that are more than a run and a jump (PLANNER_SPEC.md "Moves"): up a wall by the hands.
    public sealed partial class WayPilot
    {
        double climbSeen, lungeAt, climbSince;
        public int Climbs, ClimbsDone, LeapClimbs, Rests;
        bool leapRunning;
        const float LeapRunUp = .8f;
        const double TurnWait = 12.0;                 // s it waits for its turn at a wall
        double turnFrom = -1, turnAt = -1;

        // Nobody near as the hands take hold (WallTurns)? Else it stands off a little while, back from the wall when it is
        // somebody else's turn. True: it waits.
        bool WallTaken(ref PawnInput input, RagdollPawn pawn, Vector3 foot, Vector3 into, double T)
        {
            var hold = foot + pawn.Hips.position - feet;
            hold.x = foot.x;
            hold.z = foot.z;
            int before = world.Walls.Ask(this, hold, into, Flat(foot - feet).magnitude, T);
            if (before == 0 && WallTurns.Free(hold, pawn)) { turnFrom = -1; return false; }
            if (turnFrom < 0 || T - turnAt > 1.0) turnFrom = T;
            turnAt = T;
            if (T - turnFrom > TurnWait) return false;
            var off = foot - into * (before == 0 ? .3f : WallTurns.Room + .2f + (before - 1) / 2 * .95f);
            if (before > 0 && map.NodeNear(off, .3f, .4f) < 0) off = feet;
            GoTo(ref input, off, 2f, false);
            if (Flat(off - feet).magnitude < .15f) input.move = Vector3.zero;
            input.sprint = false;
            WaitSeconds += Time.deltaTime;
            return true;
        }

        // Up a wall: to its foot, the button held, pressed against it; then straight up, with a jump up the wall where the
        // stamina lasts; over the lip the game goes by itself. False: there is no change under way any more.
        bool Climb(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var l = leap;
            Intent = "기어오르기";
            var foot = l.TakeAt(T);
            var top = l.LandingAt(T);
            var into = Flat(top - foot);
            into = into.sqrMagnitude > 1e-4f ? into.normalized : Flat(pawn.Facing).normalized;
            // Breath enough for all of it first: a wall goes by at some 0.85 m/s against what pulls down (the fountain's
            // chocolate), a second of the 8 each second, and with none left the hands let go (w_b13: up the fountain's 2.83 m
            // tiers one after another, the third begun with a fifth of it and fallen from half way).
            if (!l.Jumped && !pawn.Climbing && !pawn.ToppingOut && pawn.Grounded && !leapRunning)
            {
                float need = Mathf.Min(.95f, (top.y - feet.y) / .85f / 8f + .1f);
                if (stamina < need)
                {
                    Intent = "숨 고르기";
                    l.Since = T;
                    climbSince = T;
                    GoTo(ref input, foot - into * .35f, 1f, false);
                    if (Flat(foot - into * .35f - feet).magnitude < .15f) input.move = Vector3.zero;
                    input.sprint = false;
                    input.grab = false;
                    WaitSeconds += Time.deltaTime;
                    Rests++;
                    return true;
                }
            }
            if (l.Leaps && !l.Jumped && !pawn.Climbing && !pawn.ToppingOut) return LeapAt(ref input, pawn, T, foot, into);
            if (pawn.Climbing || pawn.ToppingOut)
            {
                if (!l.Jumped)
                {
                    l.Jumped = true;
                    l.JumpedAt = climbSince = T;
                    l.TookOff = feet;
                    lungeAt = T + .5;
                    Climbs++;
                    world.Line("way_climb")?.S("bot", name).I("sec", section).F("rise", top.y - feet.y, "0.##").F("sta", stamina, "0.##").V("pos", feet).V("to", top).End();
                }
                climbSeen = T;
                input.grab = true;
                if (pawn.ToppingOut) { input.move = into * .3f; input.aim = into; return true; }
                input.move = into;
                input.aim = into;
                // (a jump up the wall costs 1.2 s of the 8 for a metre; the rest of the way costs a second each 1.2 m)
                float left = top.y - feet.y;
                if (left > 1.2f && T >= lungeAt && stamina * 8f - left / 1.2f > 1.8f) { input.jump = true; lungeAt = T + .75 + .2 * rng.NextDouble(); }
                return true;
            }
            if (l.Jumped)
            {
                // over the top, or off it
                if (pawn.Grounded)
                {
                    Locate(T);
                    bool up = Mathf.Abs(feet.y - top.y) < .5f;
                    if (up) ClimbsDone++;
                    Landed(T);
                    return false;
                }
                input.grab = T - climbSeen < .12;
                input.move = into * (l.Leaps ? 1f : .4f);
                input.aim = into;
                if (T - climbSeen > .5) { Missed("off_wall"); leap = null; plan.Ok = false; nextPlan = 0; return false; }
                return true;
            }
            if (l.Timed && T < l.At - .15)
            {
                WaitSeconds += Time.deltaTime;
                // (the hop at the wall counts from when it gets there: w_b13, a bot came to a stack's foot at 3 m/s and hopped
                // at once, off its line)
                climbSince = T;
                GoTo(ref input, DeckWay(foot - into * .1f, T), WayMap.RunTop, false);
                if (l.At - T > .9 && T >= nextPlan && WayWorld.PlanRoom()) Rethink(T);
                return leap != null;
            }
            var q = Flat(foot - feet);
            if (!l.Timed && q.magnitude < 1.3f && WallTaken(ref input, pawn, foot, into, T))
            {
                l.Since = climbSince = T;
                return true;
            }
            if (T - l.Since > (l.Timed ? l.At - l.Since : 0.0) + 3.5) { Missed("no_hold"); Cancel("no_hold"); return false; }
            float along = Vector3.Dot(q, into), aside = (q - into * along).magnitude;
            if (aside > .25f || along > .3f)
            {
                // (slowing as it comes: a pawn does not stop in the 0.3 m the plain walk-to allows)
                float d = q.magnitude;
                GoTo(ref input, DeckWay(foot, T), Mathf.Min(3.4f, .9f + 1.6f * d), d > 1f);
                climbSince = T;
                return true;
            }
            input.move = into;
            input.aim = into;
            input.grab = stamina > .12f && !exhausted;
            // (its hands do not find the wall: a hop at it, once it has come to a stop against it)
            if (T - climbSince > .7 && T >= jumpReady && OwnVel(T).magnitude < 1.2f) { input.jump = true; jumpReady = T + 1.0; climbSince = T; }
            return true;
        }

        // A wall across a gap: back from the edge in line with it, then a sprint at it with the button held and a jump off
        // the edge; the hands take the wall in the air (then Climb goes on as up any wall).
        bool LeapAt(ref PawnInput input, RagdollPawn pawn, double T, Vector3 edge, Vector3 into)
        {
            var l = leap;
            Intent = "벽으로 뛰어 잡기";
            if (T - l.Since > 12.0) { leapRunning = false; Cancel("no_leap"); return false; }
            if (!pawn.Grounded)
            {
                // (ran off the edge before the jump: in the air all the same, the hands out for the wall)
                if (leapRunning && T - lastGround > .12) LeapOff(T);
                input.move = into;
                input.aim = into;
                input.grab = true;
                return true;
            }
            lastGround = T;
            var q = Flat(edge - feet);
            float along = Vector3.Dot(q, into), aside = (q - into * along).magnitude;
            if (!leapRunning)
            {
                // (as far back as there is floor, up to the run-up's length)
                float back = LeapRunUp;
                while (back > .3f && map.NodeNear(edge - into * back, .2f, .4f) < 0) back -= .1f;
                var start = edge - into * back;
                var qs = Flat(start - feet);
                if (qs.magnitude > .2f) { GoTo(ref input, start, WayMap.RunTop, false); input.aim = into; return true; }
                if (Vector3.Angle(Flat(pawn.Facing), into) > 20f) { input.move = into * .15f; input.aim = into; return true; }
                var wall = l.LandingAt(T);
                wall.y = edge.y;
                if (WallTaken(ref input, pawn, wall - into * .5f, into, T)) { l.Since = T; input = new PawnInput { aim = into }; return true; }
                leapRunning = true;
            }
            // (off the line it runs along: back to the start of it)
            if (aside > .45f) { leapRunning = false; return true; }
            input.move = into;
            input.aim = into;
            input.sprint = stamina > .2f && !exhausted;
            input.grab = true;
            if (along < .12f)
            {
                input.jump = true;
                LeapOff(T);
            }
            return true;
        }

        void LeapOff(double T)
        {
            var l = leap;
            leapRunning = false;
            TakeOff(T, Vector3.zero, 0f);
            climbSeen = T + .4;
            lungeAt = T + .6;
            LeapClimbs++;
            world.Line("way_climb")?.S("bot", name).I("sec", section).S("what", "leap").F("gap_m", Flat(map.P[l.NodeB] - feet).magnitude, "0.##")
                 .F("sta", stamina, "0.##").V("pos", feet).V("to", l.LandingAt(T)).End();
        }
    }
}
