using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // On a water wheel (RouteCourse.Wheels.cs), as the way planner rides it (WayPilot.Hands): to a place of its own at the edge,
    // facing the wheel; a jump as a paddle comes up into its hands, the button held over the top till the wheel lets go; from
    // there a flight like any other to where the person came down.
    public sealed partial class RoutePilot
    {
        const int TurnTries = 4;
        RouteCourse.Turn turn;
        bool turning, turnMine;                       // it holds on; the place it goes to is its own
        Vector3 turnSpot;
        double turnSince = -1, turnJump = -1, turnLook, turnReady;
        int turnMissed;

        void TurnReset()
        {
            turn = null;
            turning = false;
            turnSince = turnJump = -1;
            turnMissed = 0;
        }

        // True: nothing else steers now.
        bool Wheel(ref PawnInput input, RagdollPawn pawn, double T, ref bool dived, ref bool jumped)
        {
            if (!turning && (turn == null || turn.Off <= row)) { TurnReset(); turn = course.TurnAfter(clip, row); }
            if (turn == null) return false;
            var x = turn.Wheel;
            var into = Flat(x.Frame * Vector3.forward * x.Sign).normalized;
            if (WayPilot.HoldsOn(pawn, x))
            {
                if (!turning)
                {
                    turning = true;
                    leaping = false;
                    course.LeaveSpot(turn, Me);
                    world.Line("route_rope")?.S("bot", name).S("what", "take").I("piece", clip.Index).B("wheel", true).V("pos", hips - course.Origin).End();
                }
                row = turn.On;
                OnTime(T);
                Intent = "물레방아 타기";
                input.move = Vector3.zero;
                input.aim = into;
                input.grab = true;
                return true;
            }
            if (turning)
            {
                // let go: past the top (the wheel's push), or the grip gave
                int off = turn.Off, a = turn.Act;
                world.Line("route_rope")?.S("bot", name).S("what", "off").I("piece", clip.Index).B("wheel", true).V("vel", vel).V("pos", hips - course.Origin).End();
                TurnReset();
                leaping = true;
                dove = false;
                leapAct = a;
                sails = false;
                leapAt = T;
                leapRow = off;
                leapSpeed = Flat(vel).magnitude;
                carry = Vector3.zero;
                row = clip.Acts[a].Row;
                act = Mathf.Max(a + 1, ActAfter(off));
                t0 = T - off * Step;
                Later();
                return Air(ref input, pawn, T, 0, ref dived, ref jumped);
            }
            if (turnJump >= 0)
            {
                if (T - turnJump < 1.0 && !(ground && T - turnJump > .45))
                {
                    OnTime(T);
                    Intent = "물레방아 잡기";
                    input.grab = true;
                    input.move = into * .3f;
                    input.aim = into;
                    return true;
                }
                turnJump = -1;
                turnReady = T + .3;
                turnMissed++;
                world.Line("route_rope")?.S("bot", name).S("what", "miss").I("piece", clip.Index).B("wheel", true).V("pos", hips - course.Origin).End();
                if (turnMissed >= TurnTries) { Misses++; TurnReset(); Drop("no_rope"); return true; }
            }
            var act0 = clip.Acts[turn.Act];
            if (turnSince < 0)
            {
                // (still on its way there along the piece)
                if (row < act0.Row - 10 && Flat(course.Place(clip, act0.Row, T) - hips).magnitude > 2.5f) return false;
                turnSince = T;
                turnMine = course.SpotFor(turn, Me, hips, T, out turnSpot);
                turnLook = T + .6;
            }
            if (!ground)
            {
                if (T - lastGround > 1.2) { TurnReset(); Drop("fell"); return true; }
                if (T - lastGround > .15) return true;
            }
            if (T - turnSince > 20.0) { TurnReset(); Drop("blocked"); return true; }
            OnTime(T);
            if (T >= turnLook) { turnLook = T + .6; turnMine = course.SpotFor(turn, Me, hips, T, out turnSpot); }
            if (!turnMine)
            {
                turnSince = T;
                Waiting = true;
                Intent = "물레방아 차례 기다리기";
                GoTo(ref input, turnSpot + Vector3.up * course.Book.Stand, 2.5f);
                if (Flat(turnSpot - hips).magnitude < .4f) input.aim = into;
                return true;
            }
            var feet = hips - Vector3.up * course.Book.Stand;
            var q = Flat(turnSpot - feet);
            float d = q.magnitude, along = Vector3.Dot(q, into), aside = (q - into * along).magnitude;
            bool meets = x.PalmMeets(x.Local(feet), out _, out _);
            float off0 = Vector3.Angle(Flat(pawn.Facing), into);
            // Onto the spot by a walk straight at the wheel, so it faces the wheel; from anywhere else round to half a metre
            // behind it first.
            if (d > .3f || !meets && d > .08f || off0 > 25f && d > .05f)
            {
                Intent = "물레방아로 가기";
                if (aside < .12f && along > .05f && along < .7f)
                {
                    input.move = (into * along + (q - into * along) * 2f).normalized * Mathf.Clamp(along * 1.5f, .3f, .8f);
                    input.aim = into;
                }
                else GoTo(ref input, turnSpot - into * .5f + Vector3.up * course.Book.Stand, 3f);
                return true;
            }
            Intent = "물레방아 기다리기";
            Waiting = true;
            if (along > .03f && aside < .12f) input.move = into * .3f;
            input.aim = into;
            float wait = meets ? x.NextPaddle(x.Local(feet)) : 9f;
            if (wait < .1f && !pawn.Grabbing) input.grab = true;
            if (wait <= .05f && T >= turnReady && !pawn.Grabbing && off0 < 25f)
            {
                input.jump = true;
                jumped = true;
                input.grab = true;
                input.move = into * .25f;
                turnJump = T;
                Leaps++;
            }
            return true;
        }

        // The wheel's time, not the piece's: it is where it should be.
        void OnTime(double T)
        {
            t0 = T - row * Step;
            rowWas = -1;
            rowSince = T;
            asideSince = -1;
            slipped = 0;
        }
    }
}
