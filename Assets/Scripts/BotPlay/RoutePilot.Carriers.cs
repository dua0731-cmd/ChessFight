using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // On one of the cabinet's cash carriers (RouteCourse.Carriers.cs): to a place of its own under the handle, a jump into it as
    // soon as it hangs there, the button held along the wire and let go of over the landing. The next one waits behind.
    public sealed partial class RoutePilot
    {
        const int HaulTries = 5;
        RouteCourse.Haul haul;
        bool hauled;                                  // it hangs on, or hung on and is on its way down
        double haulSince = -1, haulJump = -1, haulOff = -1, haulReady;
        int haulMissed;

        void HaulReset()
        {
            if (haul != null) course?.LeaveCar(Me);
            haul = null;
            hauled = false;
            haulSince = haulJump = haulOff = -1;
            haulMissed = 0;
        }

        // True: nothing else steers now.
        bool Carrier(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            if (!hauled && (haul == null || haul.Off <= row)) { HaulReset(); haul = course.HaulAfter(clip, row); }
            if (haul == null) return false;
            var way = RouteCourse.CarWay;
            var held = course.CarHeld(pawn);
            if (held != null)
            {
                if (!hauled)
                {
                    hauled = true;
                    leaping = false;
                    course.LeaveCar(Me);
                    world.Line("route_rope")?.S("bot", name).S("what", "take").I("piece", clip.Index).B("carrier", true).V("pos", hips - course.Origin).End();
                }
                haulOff = -1;
                row = haul.On;
                OnTime(T);
                Intent = "운반차 타기";
                Waiting = true;
                input.move = Vector3.zero;
                input.aim = way;
                input.grab = !RouteCourse.CarOver(held, T);
                return true;
            }
            if (hauled)
            {
                // let go: down on to the landing, and on from where it comes down
                if (haulOff < 0)
                {
                    haulOff = T;
                    world.Line("route_rope")?.S("bot", name).S("what", "off").I("piece", clip.Index).B("carrier", true).V("vel", vel).V("pos", hips - course.Origin).End();
                }
                OnTime(T);
                Intent = "운반차에서 내리기";
                input.aim = way;
                if (ground && T - haulOff > .1)
                {
                    int last = clip.R.Length - 1;
                    var q = course.Place(clip, last, T) - hips;
                    bool over = Mathf.Abs(q.y) < .6f && Flat(q).magnitude < 5f;
                    HaulReset();
                    row = last;
                    if (over) Done(T);
                    else Drop("missed");
                    return true;
                }
                if (T - haulOff > 2.0) { HaulReset(); Drop("fell"); }
                return true;
            }
            if (haulJump >= 0)
            {
                if (T - haulJump < .8 && !(ground && T - haulJump > .4))
                {
                    OnTime(T);
                    Intent = "운반차 잡기";
                    input.grab = true;
                    input.move = way * .25f;
                    input.aim = way;
                    return true;
                }
                haulJump = -1;
                haulReady = T + .4;
                haulMissed++;
                world.Line("route_rope")?.S("bot", name).S("what", "miss").I("piece", clip.Index).B("carrier", true).V("pos", hips - course.Origin).End();
                if (haulMissed >= HaulTries) { Misses++; HaulReset(); Drop("no_rope"); return true; }
            }
            var act0 = clip.Acts[haul.Act];
            if (haulSince < 0)
            {
                // (still on its way there along the piece)
                if (row < act0.Row - 10 && Flat(course.Place(clip, act0.Row, T) - hips).magnitude > 2.5f) return false;
                haulSince = T;
            }
            if (!ground)
            {
                if (T - lastGround > 1.2) { HaulReset(); Drop("fell"); return true; }
                if (T - lastGround > .15) return true;
            }
            if (T - haulSince > 90.0) { HaulReset(); Drop("blocked"); return true; }
            OnTime(T);
            var car = course.CarFor(Me, hips, T, out var at);
            var d = Flat(at - hips);
            Waiting = true;
            if (car == null)
            {
                Intent = "운반차 차례 기다리기";
                GoTo(ref input, at, 2.5f);
                if (d.magnitude < .4f) input.aim = way;
                return true;
            }
            float off = Vector3.Angle(Flat(pawn.Facing), way);
            if (d.magnitude > .12f || off > 25f && d.magnitude > .05f)
            {
                // (from behind the place, so that it faces the wire there)
                Intent = "운반차로 가기";
                float along = Vector3.Dot(d, way), side = (d - way * along).magnitude;
                GoTo(ref input, side > .25f || along < -.05f ? at - way * .5f : at, 3f);
                if (d.magnitude < .3f) input.aim = way;
                return true;
            }
            Intent = "운반차 기다리기";
            input.move = d.magnitude > .04f ? d * 2f : Vector3.zero;
            input.aim = way;
            // (it must still hang there when the hands are up: PalmTime, and a little to spare)
            if (T >= haulReady && !pawn.Grabbing && off < 25f && RouteCourse.CarIn(car, T, .6f) <= .01f)
            {
                input.jump = true;
                jumped = true;
                input.grab = true;
                input.move = way * .25f;
                haulJump = T;
                Leaps++;
            }
            return true;
        }
    }
}
