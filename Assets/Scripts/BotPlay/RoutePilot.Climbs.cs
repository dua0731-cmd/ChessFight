using ChessFight.RagdollLab;
using UnityEngine;
using Act = ChessFight.BotPlay.RouteBook.Act;

namespace ChessFight.BotPlay
{
    // Up a wall by the hands where the person went up one (the looks of kind Climb), as the way planner does it
    // (WayPilot.Moves): at the wall - by the jump, or from its foot - with the button held and pressed into it, straight up
    // with a jump up the wall where the breath lasts, over the lip by itself. A flight at the place on top, as over a gap, came
    // too slow to the wall for the hands (the banquet hall's waiters and ladders, 12-24: 53 of 54 missed).
    public sealed partial class RoutePilot
    {
        const float FullBreath = RouteBook.FullBreath;
        bool scaling, holdsWall;
        double hungT0;                                // the piece's time by the clock, for a wall that carries it along
        const float Crowded = .6f;                    // s at a wall while it is somebody else's turn there: then back into the line
        double scaleSince, wallSeen, lungeAt, hopAt, turnSeen, restSince = -1;
        int again;                                    // times it slid off by its foot and went up it once more
        int restedAt = -1;                            // (the piece and act it has rested for, and till when that counts)
        double restedTill;
        public int Walls, WallsDone;

        // Not enough of it for the wall ahead: it stands and gets it back, six seconds at the most (each time it comes there:
        // bots that slid back down went up again at once and slid down again, the banquet's fountain, 12-24).
        bool Rests(ref PawnInput input, RagdollPawn pawn, int i, double T)
        {
            var a = clip.Acts[i];
            if (!a.Climbs || clip.R[a.Row].Kind != RouteBook.On.Ground || restedAt == clip.Index * 64 + a.Row % 64 && T < restedTill) return false;
            if (pawn.Stamina >= a.Breath || restSince >= 0 && T - restSince > 6.0)
            {
                bool rested = restSince >= 0;
                restSince = -1;
                if (!rested) return false;
                restedAt = clip.Index * 64 + a.Row % 64;
                restedTill = T + 2.5;
                // (what is to be there by the clock may be gone by now: bots leapt at the knight crane where it had been)
                if (course.Plain(clip) || course.Still(clip, row, t0, 100)) return false;
                Closed++;
                Drop("closed");
                return true;
            }
            if (restSince < 0) restSince = T;
            queueSeen = T;
            if (Sidewards(i, T)) return true;
            OnTime(T);
            Intent = "숨 고르기";
            Waiting = true;
            if (world.Walls.Near(hips, this, T, out _, out _)) GoTo(ref input, StandBack(hips, T), 2.5f);
            return true;
        }

        void StartScale(double T)
        {
            scaling = true;
            holdsWall = false;
            scaleSince = wallSeen = turnSeen = T;
            lungeAt = T + .6;
            hopAt = T + .9;
            restSince = -1;
            again = 0;
            // (off the ground a moment sooner or later than planned: the wall goes by the clock all the same)
            hungT0 = plannedT0;
        }

        // The hands take a wall in the very step they reach it, with whatever steering there is then: a little to one side of
        // the look swings the body round the edge of a narrow ladder onto its flank, and off it (the rampart's, 0.6 m wide:
        // 9 of 10 bots in its rolling towers, 12-24). Pressed the way it looks, it goes straight up from the first step.
        static void Straight(ref PawnInput input, Vector3 into)
        {
            input.aim = input.grab && Vector3.Dot(input.move, into) > .05f ? input.move.normalized : into;
        }

        // True: it is on its way up (or to the wall) and nothing else steers.
        bool Scale(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var a = clip.Acts[leapAct];
            int land = Mathf.Min(a.Land, clip.R.Length - 1);
            float r = leapRow + (float)((T - leapAt) / Step), left = (a.Wall - r) * Step;
            course.Wall(clip, a, t0, T, out var wall, out var into);
            course.Wall(clip, a, t0, T + .05, out var soon, out _);
            var moves = Flat(soon - wall) / .05f;       // (the wall's own speed)
            float top = course.At(clip, land, t0).y;
            input.aim = into;
            if (pawn.Climbing || pawn.ToppingOut)
            {
                if (!holdsWall)
                {
                    holdsWall = true;
                    Walls++;
                    world.Line("route_climb")?.S("bot", name).S("what", "hold").I("piece", clip.Index).F("after", (float)(T - leapAt), "0.##").F("rise", top - hips.y, "0.##").F("sta", pawn.Stamina, "0.##")
                         .V("pos", hips - course.Origin).End();
                }
                if (a.Hung)
                {
                    // Carried along: up or down only to where the person hung, and off it where they let go.
                    float at = (float)((T - hungT0) / Step);
                    int k = Mathf.Clamp(Mathf.RoundToInt(at), a.Wall, a.Top);
                    float low = course.At(clip, k, hungT0).y - hips.y;
                    Intent = "매달려 가기";
                    wallSeen = T;
                    input.grab = at < a.Top + .5f;
                    input.move = pawn.ToppingOut ? into * .3f : low > .3f ? into : low < -.45f ? -into : Vector3.zero;
                    if (!input.grab) { WallsDone++; EndScale("let_go"); leapAt = T; leapRow = a.Top; t0 = hungT0; }
                    return true;
                }
                Intent = "기어오르기";
                wallSeen = T;
                input.grab = true;
                input.move = pawn.ToppingOut ? into * .3f : into;
                if (course.ByTheClock(clip) && !pawn.ToppingOut) { OnTheClock(ref input, pawn, a, into, T, ref jumped); return true; }
                // (a jump up the wall takes 1.2 s of breath and saves the climbing of the metre it gains)
                if (!pawn.ToppingOut && top - hips.y > 1.2f && T >= lungeAt && pawn.Stamina * FullBreath - (top - hips.y) / 1.2f > 1.2f)
                {
                    input.jump = true;
                    lungeAt = T + .75 + .2 * rng.NextDouble();
                }
                if (T - scaleSince > 16.0) { EndScale("too_long"); Drop("blocked"); }
                return true;
            }
            if (holdsWall)
            {
                if (ground)
                {
                    bool up = hips.y > top - .5f;
                    if (!up && again < 2 && top - hips.y > 1f && hips.y > wall.y - 1.2f && Flat(wall - hips).magnitude < 1.1f && pawn.Stamina > .8f * a.Breath && !a.Hung)
                    {
                        again++;
                        holdsWall = false;
                        scaleSince = wallSeen = T;
                        leapAt = T - .36;                 // (from the floor beside it, not another leap from where that one began)
                        leapRow = a.Wall;
                        lungeAt = T + 1.0;
                        hopAt = T + .5;
                        return true;
                    }
                    if (up) WallsDone++;
                    EndScale(up ? "up" : "down");
                    Landed(T);
                    return false;
                }
                input.grab = T - wallSeen < .12;
                input.move = into * .5f;
                if (T - wallSeen > .5) { EndScale("off"); leapAt = T; leapRow = a.Top; }
                return true;
            }
            Intent = "벽 잡기";
            var q = Flat(wall - hips);
            float along = Vector3.Dot(q, into), aside = (q - into * along).magnitude;
            if (Before(leapAct, T, out _, out _, out bool room) == 0) turnSeen = T;
            // (come along a wall the hands close on whatever is before them - its side, a neighbour - and hold on to that for good, the
            // body turned away: 3 s at a time at the kitchen's wall, 12-24. Turned to it first)
            bool faces = Vector3.Dot(Flat(pawn.Facing).normalized, into) > .75f, lets = pawn.Grabbing && !faces;
            if (!ground)
            {
                // At it when the person's hands were, faster into it than they were rather than slower.
                var own = left > .03f ? Flat(wall + moves * left - hips) / Mathf.Max(.1f, left) - moves : q * 4f;
                float on = Vector3.Dot(own, into);
                if (on < 1.6f) own += into * (1.6f - on);
                input.grab = Takes(a, left, along) && !lets;
                Move(ref input, Vector3.ClampMagnitude(own, 3.8f) + moves - carry, true);
                Straight(ref input, into);
                if (hips.y < wall.y - 2f || T - leapAt > 2.5) EndScale("no_hold");
                return true;
            }
            if (T - leapAt < .2 && a.What != RouteBook.Do.Climb)
            {
                input.move = into;
                input.grab = Takes(a, left, along);
                if (T - leapAt > .1 && a.What == RouteBook.Do.Jump) { input.jump = true; jumped = true; }   // (it did not take: again)
                return true;
            }
            if (hips.y < wall.y - 1.3f || T - scaleSince > 4.0
                || a.What != RouteBook.Do.Climb && T - leapAt > .35 && q.magnitude > .9f && moves.sqrMagnitude > .4f * .4f)
            {
                // (down beside it, or the hands never found it; or it walks off: bots ran after a waiter whose plates they had
                // missed and off the end of the counter, 12-24)
                EndScale("no_hold");
                Misses++;
                Drop("missed");
                return true;
            }
            if (!room && a.What == RouteBook.Do.Climb)
            {
                // (somebody has come by meanwhile. With the turn theirs by now it is in the room they wait for: out of it, and into the line
                // again. Two stood side by side before the wardrobe's wall for 28 s, each waiting for the other to be gone, 12-27)
                if (T - turnSeen > Crowded) { EndScale("crowded"); Drop("crowded"); return true; }
                scaleSince = T - .2;
                leapAt = T - .36;
                leapRow = a.Wall;
                hopAt = T + .4;
                input.move = faces ? Vector3.zero : into * .15f;
                return true;
            }
            // (hands off till it stands right in front of it: taken from beside, a ladder's edge is under one hand only)
            input.grab = faces && aside < .3f && T - scaleSince > .1;
            if (aside > .17f || along > .45f)
            {
                Move(ref input, Vector3.ClampMagnitude(q * 3f, 2.6f) + moves - Carry(a.Row, T), false);
                if (along < 1f) Straight(ref input, into);
                hopAt = System.Math.Max(hopAt, T + .5);
                return true;
            }
            input.move = into;
            if (T >= hopAt && faces) { input.jump = true; jumped = true; hopAt = T + 1.0; }
            return true;
        }

        // A wall whose holds are taken away and hung back by the clock (the stables' straps): up it, along it or still on it as the
        // piece has it for that moment - straight up as fast as it goes, two of three were shaken off (12-24).
        void OnTheClock(ref PawnInput input, RagdollPawn pawn, in Act a, Vector3 into, double T, ref bool jumped)
        {
            int k = Mathf.Clamp(Mathf.RoundToInt((float)((T - hungT0) / Step) + 1.5f), a.Wall, a.Top);
            var q = course.At(clip, k, hungT0) - hips;
            var right = Vector3.Cross(Vector3.up, into);
            float side = Vector3.Dot(q, right);
            input.move = into * Mathf.Clamp01(q.y / .12f) + right * (Mathf.Abs(side) < .05f ? 0f : Mathf.Clamp(side / .15f, -1f, 1f));
            if (k >= a.Top - 2) input.move = into;
            // (well behind: a jump up the wall gets back a metre)
            if (q.y > .6f && T >= lungeAt && pawn.Stamina * FullBreath - (course.At(clip, a.Top, hungT0).y - hips.y) / 1.2f > .6f)
            {
                input.jump = jumped = true;
                lungeAt = T + .8;
            }
            if (T - scaleSince > 16.0) { EndScale("too_long"); Drop("blocked"); }
        }

        // The hands close on the way to a wall (on one that is only just there: not before the person's did - it still turns, and
        // flings the body off).
        static bool Takes(in Act a, float left, float along) => a.Hung ? left < .08f : left < .4f || along < 1.2f;

        void EndScale(string how)
        {
            scaling = false;
            world.Line("route_climb")?.S("bot", name).S("what", how).I("piece", clip.Index).F("secs", (float)(now - scaleSince), "0.##").V("pos", hips - course.Origin).End();
        }
    }
}
