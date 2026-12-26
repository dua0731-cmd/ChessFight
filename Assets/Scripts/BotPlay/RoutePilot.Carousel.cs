using ChessFight.RagdollLab;
using UnityEngine;
using Ring = ChessFight.BotPlay.RouteCourse.Carousel;

namespace ChessFight.BotPlay
{
    // Over the ice pond's cut lane, hanging from one of the skating carousel's bars (RouteCourse.Carousel.cs): to a place of its own
    // along the edge, facing the hub; a jump with the hands out as a free bar is about to come by; held till it is over the far ice.
    // Who misses comes down on the ice where it stood and takes the next one, a second and a half later.
    public sealed partial class RoutePilot
    {
        const double SkateFor = 60.0, SkateOff = 6.0;
        const float SkateJump = .44f, SkateLate = .32f;   // s before a bar's middle comes by that the jump begins; from which on it is too late
        const float SkateIdle = 1.2f, SkateFits = .17f;
        int skateSpot = -1, skateBar = -1;
        double skateAsk, skateLeap = -1, skateNext;
        bool skating;

        void LeaveCarousel(double off = 0.0)
        {
            if (device != Device.Carousel) return;
            course.Skate.Places.Leave(this);
            course.Skate.Riders.Leave(this);
            skateSpot = skateBar = -1;
            skateLeap = -1;
            skating = false;
            Release(Device.Carousel, off);
        }

        void TellSkate(string what, Vector3 p, double T) =>
            world.Line("route_skate")?.S("bot", name).S("what", what).I("bar", skateBar).I("spot", skateSpot).F("s", (float)(T - deviceFrom), "0.#").F("gone", course.Skate.Gone(p), "0").V("pos", p).End();

        // True: nothing else steers now.
        bool OnCarousel(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Skate;
            if (s == null) return false;
            var p = hips - course.Origin;
            int held = s.Held(pawn);
            bool before = held < 0 && s.Before(p, p.y - course.Book.Stand);
            if (device != Device.Carousel && !before) return false;
            if (!Engage(Device.Carousel, T, "회전 손잡이 타기")) return false;
            if (held >= 0)
            {
                if (!skating) { skating = true; skateBar = held; skateLeap = -1; s.Places.Leave(this); TellSkate("take", p, T); }
                s.Riders.Take(held, 0, this, T);
                Intent = "손잡이 잡고 건너기";
                input.move = Vector3.zero;
                input.aim = skateSpot >= 0 ? s.Into(skateSpot) : Vector3.forward;
                input.grab = s.Gone(p) < Ring.OffGone;
                return true;
            }
            if (skating)
            {
                // let go over the far ice (or the grip gave, over the water): on to the north
                if (!ground && T - lastGround < 8.0 && p.y > s.Spot(0).y - 1f) { input.move = input.aim = Vector3.forward; return true; }
                TellSkate("over", p, T);
                LeaveCarousel();
                return false;
            }
            if (skateLeap >= 0)
            {
                if (T - skateLeap < 1.1 && !(ground && T - skateLeap > .45))
                {
                    // (straight up: the bar comes to the hands. A step to either side would turn the body, and the hands with it)
                    input.move = Vector3.zero;
                    input.aim = s.Into(skateSpot);
                    input.grab = true;
                    if (T - skateLeap < .08) input.jump = true;
                    return true;
                }
                skateLeap = -1;
                skateNext = T + .15;
                TellSkate("miss", p, T);
                s.Riders.Leave(this);
            }
            if (!ground)
            {
                if (T - lastGround > 1.2) { LeaveCarousel(); return false; }
                return true;
            }
            if (!before || T - deviceFrom > SkateFor) { LeaveCarousel(before ? SkateOff : 0.0); return false; }
            ToSpot(ref input, s, pawn, p, T, ref jumped);
            return true;
        }

        void ToSpot(ref PawnInput input, Ring s, RagdollPawn pawn, Vector3 p, double T, ref bool jumped)
        {
            if (skateSpot < 0 || T >= skateAsk || !s.Places.Open(0, skateSpot, this, T))
            {
                skateAsk = T + .5;
                int was = skateSpot, best = -1;
                float least = float.MaxValue;
                for (int i = 0; i < Ring.Spots; i++)
                {
                    if (!s.Places.Open(0, i, this, T)) continue;
                    float d = Flat(s.Spot(i) - p).magnitude - (i == was ? .8f : 0f);
                    if (d < least) { least = d; best = i; }
                }
                if (best != was) s.Places.Leave(this);
                skateSpot = best;
            }
            Waiting = true;
            loose = true;
            if (skateSpot < 0)
            {
                // (all taken: some steps behind them)
                StandBy(ref input, Spaced(course.Origin + AtHeight(s.Spot(Ring.Spots / 2) - s.Into(Ring.Spots / 2) * 2f, p.y)), s.Into(Ring.Spots / 2), 2.5f);
                return;
            }
            s.Places.Take(0, skateSpot, this, T);
            var into = s.Into(skateSpot);
            var off = Flat(s.Spot(skateSpot) - p);
            float till = s.Next(skateSpot, T, out int bar);
            float turn = Vector3.Angle(Flat(pawn.Facing), into);
            bool there = off.magnitude < SkateFits && turn < 15f && OwnVel.magnitude < .8f;
            loose = !there && off.magnitude > 1f || till > SkateIdle;
            if (there && T >= skateNext && till <= SkateJump && till > SkateLate && s.Riders.Open(bar, 0, this, T) && s.Free(bar, pawn) && !pawn.Grabbing)
            {
                loose = false;
                s.Riders.Take(bar, 0, this, T);
                skateBar = bar;
                skateLeap = T;
                Leaps++;
                input.jump = jumped = true;
                input.grab = true;
                input.aim = into;
                input.move = Vector3.zero;
                TellSkate("leap", p, T);
                return;
            }
            if (off.magnitude > .5f) { GoTo(ref input, course.Origin + AtHeight(s.Spot(skateSpot), p.y), WayMap.RunTop); return; }
            // The last steps slowly, it is ice; then round to face the hub (a pawn turns only as it steps).
            input.aim = into;
            input.move = off.magnitude > SkateFits * .7f ? off.normalized * Mathf.Clamp(off.magnitude * 1.6f, .15f, .6f) : turn > 8f ? into * .12f : Vector3.zero;
        }
    }
}
