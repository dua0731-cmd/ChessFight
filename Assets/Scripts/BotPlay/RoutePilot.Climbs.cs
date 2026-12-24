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
        const float ClimbRate = .85f, FullBreath = 8f;   // m/s up a wall; s of hanging on that a full breath is
        bool scaling, holdsWall;
        double scaleSince, wallSeen, lungeAt, hopAt, restSince = -1;
        int restedAt = -1;                            // (the piece and act it has rested for, and till when that counts)
        double restedTill;
        public int Walls, WallsDone;

        // The breath (part of a full one) a wall of the piece takes.
        float WallBreath(in Act a) => Mathf.Min(.95f, Mathf.Max(0f, clip.R[Mathf.Min(a.Land, clip.R.Length - 1)].P.y - clip.R[a.Wall].P.y) / ClimbRate / FullBreath + .08f);

        // Not enough of it for the wall ahead: it stands and gets it back, six seconds at the most (each time it comes there:
        // bots that slid back down went up again at once and slid down again, the banquet's fountain, 12-24).
        bool Rests(RagdollPawn pawn, in Act a, double T)
        {
            if (!a.Climbs || clip.R[a.Row].Kind != RouteBook.On.Ground || restedAt == clip.Index * 64 + a.Row % 64 && T < restedTill) return false;
            if (pawn.Stamina >= WallBreath(a) || restSince >= 0 && T - restSince > 6.0)
            {
                if (restSince >= 0) { restedAt = clip.Index * 64 + a.Row % 64; restedTill = T + 2.5; }
                restSince = -1;
                return false;
            }
            if (restSince < 0) restSince = T;
            OnTime(T);
            Intent = "숨 고르기";
            Waiting = true;
            return true;
        }

        void StartScale(double T)
        {
            scaling = true;
            holdsWall = false;
            scaleSince = wallSeen = T;
            lungeAt = T + .6;
            hopAt = T + .9;
            restSince = -1;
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
                Intent = "기어오르기";
                wallSeen = T;
                input.grab = true;
                input.move = pawn.ToppingOut ? into * .3f : into;
                if (!pawn.ToppingOut && top - hips.y > 1.2f && T >= lungeAt && pawn.Stamina * FullBreath - (top - hips.y) / 1.2f > 1.8f)
                {
                    input.jump = true;
                    lungeAt = T + .75 + .2 * rng.NextDouble();
                }
                if (T - scaleSince > 16.0) { EndScale("too_long"); Drop("blocked"); }
                return true;
            }
            if (holdsWall)
            {
                if (ground) { bool up = hips.y > top - .5f; if (up) WallsDone++; EndScale(up ? "up" : "down"); Landed(T); return false; }
                input.grab = T - wallSeen < .12;
                input.move = into * .5f;
                if (T - wallSeen > .5) { EndScale("off"); leapAt = T; leapRow = a.Top; }
                return true;
            }
            Intent = "벽 잡기";
            var q = Flat(wall - hips);
            float along = Vector3.Dot(q, into), aside = (q - into * along).magnitude;
            if (!ground)
            {
                // At it when the person's hands were, faster into it than they were rather than slower.
                var own = left > .03f ? Flat(wall + moves * left - hips) / Mathf.Max(.1f, left) - moves : q * 4f;
                float on = Vector3.Dot(own, into);
                if (on < 1.6f) own += into * (1.6f - on);
                input.grab = left < .4f || along < 1.2f;
                Move(ref input, Vector3.ClampMagnitude(own, 3.8f) + moves - carry, true);
                input.aim = into;
                if (hips.y < wall.y - 2f || T - leapAt > 2.5) EndScale("no_hold");
                return true;
            }
            if (T - leapAt < .2 && a.What != RouteBook.Do.Climb)
            {
                input.move = into;
                input.grab = left < .4f || along < 1.2f;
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
            input.grab = true;
            if (aside > .3f || along > .45f)
            {
                Move(ref input, Vector3.ClampMagnitude(q * 3f, 2.6f) + moves, false);
                if (along < 1f) input.aim = into;
                hopAt = System.Math.Max(hopAt, T + .5);
                return true;
            }
            input.move = into;
            if (T >= hopAt) { input.jump = true; jumped = true; hopAt = T + 1.0; }
            return true;
        }

        void EndScale(string how)
        {
            scaling = false;
            world.Line("route_climb")?.S("bot", name).S("what", how).I("piece", clip.Index).F("secs", (float)(now - scaleSince), "0.##").V("pos", hips - course.Origin).End();
        }
    }
}
