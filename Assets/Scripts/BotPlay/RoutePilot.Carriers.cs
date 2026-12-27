using ChessFight.RagdollLab;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;
using Rungs = ChessFight.BotPlay.RouteCourse.Rungs;

namespace ChessFight.BotPlay
{
    // Over to the cabinet's tower on one of its two cash carriers (RouteCourse.Carriers.cs): along the gallery to a place of its
    // own under a handle, a jump into it as soon as it hangs there, the button held along the wire and let go of over the
    // landing. The next one waits behind.
    public sealed partial class RoutePilot
    {
        const double CarrierFor = 90.0, CarrierOff = 10.0;
        const double HaulHands = .2;                      // s into a jump at a handle at which the hands go out
        const float HaulRun = 1f, HaulSpeed = 2f, HaulOver = .1f;
        bool hauled, haulRun;                         // it hangs on, or hung on and is on its way down; on its run at the handle
        double haulJump = -1, haulOff = -1, haulReady;

        void LeaveCarriers(double off = 0.0)
        {
            if (device != Device.Carriers) return;
            course.LeaveCar(Me);
            hauled = haulRun = false;
            haulJump = haulOff = -1;
            Release(Device.Carriers, off);
        }

        // True: nothing else steers now.
        bool Carriers(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            if (!course.HasCars) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand, cw = Rungs.Cw(p), r = Rungs.Out(p);
            bool gallery = feet > H.GalleryY - .4f && feet < H.GalleryY + 1.3f && r > H.GalleryIn - .3f && r < H.R && cw > H.StageCw[Rungs.Stages - 1] && cw < H.GalleryCw1;
            var held = course.CarHeld(pawn);
            if (device != Device.Carriers && held == null && !gallery) return false;
            if (!Engage(Device.Carriers, T, "운반차 타기")) return false;
            var way = RouteCourse.CarWay;
            input.aim = way;
            if (held != null)
            {
                if (!hauled)
                {
                    hauled = true;
                    course.LeaveCar(Me);
                    world.Line("route_carrier")?.S("bot", name).S("what", "take").F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();
                }
                haulOff = -1;
                Waiting = true;
                input.grab = !RouteCourse.CarOver(held, T);
                return true;
            }
            if (hauled)
            {
                // let go: down on to the landing
                if (haulOff < 0)
                {
                    haulOff = T;
                    world.Line("route_carrier")?.S("bot", name).S("what", "off").V("vel", vel).V("pos", p).End();
                }
                if (ground && T - haulOff > .1 || T - haulOff > 2.0) { LeaveCarriers(); return false; }
                return true;
            }
            if (haulJump >= 0)
            {
                if (T - haulJump < .8 && !(ground && T - haulJump > .4))
                {
                    // (hands that come up during the rise strike the handle from below, and that is the end of the jump: they
                    // are put out only once the body is up beside it, as the people do)
                    input.grab = T - haulJump >= HaulHands;
                    input.move = T - haulJump >= HaulHands - .05 ? way : Vector3.zero;
                    return true;
                }
                haulJump = -1;
                haulReady = T + .4;
                Misses++;
                world.Line("route_carrier")?.S("bot", name).S("what", "miss").V("pos", p).End();
            }
            if (!ground)
            {
                if (T - lastGround < 1.2) return true;
                LeaveCarriers();
                return false;
            }
            if (!gallery || T - deviceFrom > CarrierFor) { LeaveCarriers(gallery ? CarrierOff : 0.0); return false; }
            if (cw < H.GalleryCw0 + .5f)
            {
                // still on the strip over the last ladder, narrower than the gallery it leads to
                GoTo(ref input, course.Origin + H.At(H.StageMid + .75f, cw + 4f, p.y), WayMap.RunTop);
                return true;
            }
            var car = course.CarFor(Me, hips, T, out var at);
            var d = Flat(at - hips);
            Waiting = true;
            if (car == null)
            {
                GoTo(ref input, at, 2.5f);
                if (d.magnitude < .4f) input.aim = way;
                return true;
            }
            // A step behind the place till the handle has come, then a short run at it: the run turns the body to the wire (one
            // that stood right under the handle turned about on the spot there, and never jumped).
            float ahead = Vector3.Dot(d, way), side = (d - way * ahead).magnitude;
            if (!haulRun)
            {
                var stand = at - way * HaulRun;
                var to = Flat(stand - hips);
                if (to.magnitude > .3f) { GoTo(ref input, stand, 3f); return true; }
                input.move = to.magnitude > .08f ? to * 2f : Vector3.zero;
                // (it must still hang there when the hands have closed: a jump's HaulHands, the run, and a little to spare)
                haulRun = T >= haulReady && !pawn.Grabbing && RouteCourse.CarIn(car, T, HaulRun / HaulSpeed + (float)HaulHands + .5f) <= .01f;
                return true;
            }
            if (ahead < -.1f || side > .4f && ahead < .3f || RouteCourse.CarIn(car, T, (float)HaulHands + .3f) > .01f) { haulRun = false; return true; }
            GoTo(ref input, at + way * .3f, HaulSpeed);
            if (ahead < HaulOver && side < .15f && Vector3.Angle(Flat(pawn.Facing), way) < 35f)
            {
                input.jump = true;
                jumped = true;
                input.move = Vector3.zero;
                haulRun = false;
                haulJump = T;
                Leaps++;
            }
            return true;
        }
    }
}
