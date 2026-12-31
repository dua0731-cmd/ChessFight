using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Lab = ChessFight.PawnRush.RoyalAlchemyLabBuilder;
using Steam = ChessFight.BotPlay.RouteCourse.Steam;
using Face = ChessFight.BotPlay.RouteCourse.Face;

namespace ChessFight.BotPlay
{
    // In the alchemy lab's steam (R1152; RouteCourse.Steam.cs). The circles: on to the emptier one of a pier's two, and still as it
    // throws; at the pressure fork on to the one that has carried somebody over, while nobody knows on to any that has thrown nobody
    // short yet, not all of them on to the same. The worm: up it as soon as the hot slug is past one's hands. The top deck: on round it
    // at a run, and down on the belly just as a ring of steam is there.
    public sealed partial class RoutePilot
    {
        const double BlastsFor = 90.0, WormFor = 75.0, RingsFor = 40.0, SteamOff = 5.0;
        const float BlastIdle = 2.8f;                 // s till the steam comes: before that it has time for the others
        const float BlastUnknown = 2.2f;              // s that one place less taken on an untried circle is worth
        const float BlastSlides = 4.2f;               // m/s over the floor as it comes down (12 of them): so fast it goes nowhere yet, it stops
        const double BlastLasts = 3.0;                // s after which it has come down somewhere, whatever became of it
        // s since the pump's stroke: whoever leaps at the worm then has the slug out of his reach over him, and is over it before the next one
        // touches his feet (the last only with all his breath). Measured with real pawns, 12-30 (RoyalAlchemyLabWormCheck): a leap at the
        // worm 0.8 to 1.6 s after the stroke gets over by climbing alone, till 2.6 s with leaps up it
        const double WormFrom = 1.0, WormTill = 1.9, WormLast = 2.3;
        const float WormNear = 1.5f;                  // m the slug has to be over its hands for a leap up the worm
        const float RingDuck = .24f, RingStands = .13f;   // s before the ring is there that it throws itself down: out of a run, off its feet as it stands
        int blastPlace = -1, blastCircle = -1, blastSpot = -1, wormAt = -1;
        double blastAsk, blastFrom = -10, blastDown = -10, wormAsk, wormFrom = -1;
        bool blastFlies, wormUp;
        Vector3 blastTo, blastV;                      // where the steam throws it to (in the section's frame), and how fast that way
        readonly Face wormFace = new Face();

        void LeaveBlasts(double off = 0.0)
        {
            if (device != Device.Blasts) return;
            course.Stills.Seats.Leave(this);
            blastPlace = blastCircle = blastSpot = -1;
            Release(Device.Blasts, off);
        }

        void LeaveWorm(double off = 0.0)
        {
            if (device != Device.Worm) return;
            course.Stills.Line.Leave(this);
            wormAt = -1;
            wormFrom = -1;
            wormUp = faceHeld = false;
            Release(Device.Worm, off);
        }

        void LeaveRings(double off = 0.0)
        {
            if (device == Device.Rings) Release(Device.Rings, off);
        }

        void TellSteam(string what, Vector3 p, double T) =>
            world.Line("route_steam")?.S("bot", name).S("what", what).I("circle", blastCircle).I("spot", blastSpot).I("row", wormAt)
                 .F("s", (float)(T - deviceFrom), "0.#").F("pump", (float)Steam.Pumped(T), "0.##").V("vel", vel).V("pos", p).End();

        // True: nothing else steers now.
        bool OnSteam(ref PawnInput input, RagdollPawn pawn, double T, ref bool dived, ref bool jumped)
        {
            var s = course.Stills;
            if (s == null || Engaged && device != Device.Blasts && device != Device.Worm && device != Device.Rings) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            if (Thrown(ref input, s, pawn, p, feet, T)) return true;
            return OnBlasts(ref input, s, p, feet, T) || OnWorm(ref input, s, pawn, p, feet, T, ref jumped) || OnRings(ref input, p, feet, T, ref dived);
        }

        // As the steam has thrown it, still: it comes down where it is meant to - since 12-28 the steam carries it there the whole way and
        // stands it on its feet. (Where it is only thrown, somebody under its feet or against it and it is a throw no more: then it steers
        // for that place itself; and down, at twelve metres a second, it stops before anything else.)
        bool Thrown(ref PawnInput input, Steam s, RagdollPawn pawn, Vector3 p, float feet, double T)
        {
            bool carried = pawn.OuterFlying, flies = pawn.Launched || carried;
            if ((pawn.Launched || carried && s.Rises(p, feet)) && !blastFlies)
            {
                blastFlies = true;
                blastFrom = T;
                blastTo = s.Landing(p);
                TellSteam("thrown", p, T);
                s.Seats.Leave(this);
                if (clip != null) Drop("device");
            }
            if (blastFlies && (T - blastFrom > BlastLasts || T < blastFrom)) blastFlies = false;
            if (blastFlies && !flies && ground && T - blastFrom > .5 && Mathf.Abs(feet - blastTo.y) < .5f)
            {
                blastFlies = false;
                blastDown = T;
                TellSteam("down", p, T);
                LeaveBlasts();
            }
            bool slides = !blastFlies && ground && T - blastDown < 1.2 && T >= blastDown && Flat(vel).magnitude > BlastSlides;
            if (!blastFlies && !slides) return false;
            Intent = "증기에 실려 날아가기";
            Lost = loose = false;
            Waiting = true;
            input.move = Vector3.zero;
            if (slides) return true;
            if (T - blastFrom < .12) blastV = Flat(vel);
            else if (!flies)
            {
                float up = feet - blastTo.y, g = -Physics.gravity.y, falls = (vel.y + Mathf.Sqrt(Mathf.Max(0f, vel.y * vel.y + 2f * g * up))) / g;
                var own = Flat(blastTo - p) / Mathf.Max(.15f, falls) - blastV;
                if (own.magnitude > .5f) Move(ref input, Vector3.ClampMagnitude(own, WayMap.SprintTop), own.magnitude > WayMap.RunTop);
            }
            return true;
        }

        // ------------------------------------------------------------------ the circles

        bool OnBlasts(ref PawnInput input, Steam s, Vector3 p, float feet, double T)
        {
            bool at = device == Device.Blasts;
            if (!at && Engaged) return false;
            int place = Steam.PlaceAt(p, feet, at ? .6f : 0f);
            if (!at)
            {
                if (place < 0 || !Engage(Device.Blasts, T, "증기 원에 올라서기")) return false;
                blastPlace = place;
                blastCircle = blastSpot = -1;
                blastAsk = 0;
            }
            else if (ground ? place != blastPlace : T - lastGround > 1.8) { TellSteam("off", p, T); LeaveBlasts(); return false; }
            if (T - deviceFrom > BlastsFor) { TellSteam("long", p, T); LeaveBlasts(SteamOff); return false; }
            Intent = "증기 원에 올라서기";
            Waiting = true;
            if (blastCircle < 0 || T >= blastAsk) { blastAsk = T + .3; ToCircle(s, p, T); }
            if (blastCircle < 0)
            {
                // (on the lid: in the middle, off the circles, till one shows itself)
                bool lid = blastPlace == Steam.Places - 1;
                loose = !lid;
                StandBy(ref input, lid ? course.Origin + AtHeight(Steam.Between(seed), p.y) : Spaced(hips), Vector3.forward, 2.4f, .35f);
                return true;
            }
            s.Seats.Take(blastCircle, blastSpot, this, T);
            float till = s.Till(blastCircle, T);
            var to = course.Origin + AtHeight(s.Toward(blastCircle, blastSpot, p), p.y);
            loose = till > BlastIdle;
            StandBy(ref input, to, Flat(course.Origin + s.Spot(blastCircle, Steam.Spots - 1) - hips).sqrMagnitude > .2f ? Flat(course.Origin + s.Spot(blastCircle, Steam.Spots - 1) - hips).normalized : Vector3.forward,
                Flat(to - hips).magnitude > 1.5f || till < 1.5f ? 3.4f : 2.4f, .3f);
            return true;
        }

        // The circle that is best for it, and the best place on it nobody has: near, and good to be thrown from.
        void ToCircle(Steam s, Vector3 p, double T)
        {
            int best = -1, spot = -1;
            float least = float.MaxValue;
            for (int k = Steam.First(blastPlace); k < Steam.End(blastPlace); k++)
            {
                int tells = s.Tells(k, T);
                if (tells < 0) continue;
                // On the lid nobody stands on one that has not shown itself, nor starts for one it cannot be on in time.
                if (blastPlace == Steam.Places - 1 && (tells == 0 || (Flat(s.Spot(k, Steam.Spots - 1) - p).magnitude - s.Radius(k) * .7f) / 3.2f > s.Till(k, T))) continue;
                int near = -1, taken = 0;
                float far = float.MaxValue;
                for (int i = 0; i < Steam.Spots; i++)
                {
                    if (!s.Seats.Open(k, i, this, T)) { taken++; continue; }
                    float d = Flat(s.Spot(k, i) - p).magnitude + s.Worse(k, i) * 3.2f - (k == blastCircle && i == blastSpot ? .7f : 0f);
                    if (d < far) { far = d; near = i; }
                }
                if (near < 0) continue;
                // (an untried one is a chance in as many as there are left: not all of them on to the same)
                float cost = far / 3.2f + taken * (tells > 0 ? .25f : BlastUnknown) + (tells > 0 ? 0f : .8f * ((seed * 7 + k * 5) % 4)) - (k == blastCircle ? .6f : 0f);
                if (s.Till(k, T) < Flat(s.Spot(k, near) - p).magnitude / 3.2f) cost += 1f;
                if (cost < least) { least = cost; best = k; spot = near; }
            }
            if (best == blastCircle && spot == blastSpot) return;
            s.Seats.Leave(this);
            blastCircle = best;
            blastSpot = spot;
            TellSteam(best < 0 ? "full" : "to", p, T);
        }

        // ------------------------------------------------------------------ the cooling worm

        bool OnWorm(ref PawnInput input, Steam s, RagdollPawn pawn, Vector3 p, float feet, double T, ref bool jumped)
        {
            if (device != Device.Worm)
            {
                if (Engaged || !Steam.AtWorm(p, feet) || !Engage(Device.Worm, T, "뜨거운 냉각관 오르기")) return false;
                wormAt = -1;
                wormAsk = 0;
                wormUp = false;
            }
            Intent = "뜨거운 냉각관 오르기";
            loose = false;
            if (feet > Lab.L3 - .4f && ground && !pawn.Climbing && !pawn.ToppingOut) { TellSteam("top", p, T); LeaveWorm(); return false; }
            if (T - deviceFrom > WormFor) { TellSteam("long", p, T); LeaveWorm(SteamOff); return false; }
            if (wormUp) { UpWorm(ref input, pawn, p, feet, T, ref jumped); return true; }
            if (!ground ? T - lastGround > 1.6 : !Steam.AtWorm(p, feet)) { TellSteam("off", p, T); LeaveWorm(); return false; }
            Waiting = true;
            if (wormAt < 0 || T >= wormAsk)
            {
                wormAsk = T + .25;
                int best = -1;
                float least = float.MaxValue;
                for (int k = 0; k < Steam.Rows; k++)
                {
                    if (!s.Line.Open(0, k, this, T)) continue;
                    float d = Flat(Steam.Row(k) - p).magnitude + 4f * Steam.RankOf(k) - (k == wormAt ? .5f : 0f);
                    if (d < least) { least = d; best = k; }
                }
                if (best != wormAt) s.Line.Leave(this);
                wormAt = best;
            }
            if (wormAt < 0) { StandBy(ref input, Spaced(hips), Steam.Into); return true; }
            s.Line.Take(0, wormAt, this, T);
            var to = Steam.Row(wormAt);
            double pump = Steam.Pumped(T);
            if (wormAt < Steam.Lanes && ground && Flat(to - p).magnitude < .4f && pump > WormFrom && pump < (pawn.Stamina > .8f ? WormLast : WormTill) && Free(p, pump < WormFrom + .4))
            {
                wormUp = true;
                wormFrom = T;
                TellSteam("climbs", p, T);
                UpWorm(ref input, pawn, p, feet, T, ref jumped);
                return true;
            }
            loose = Steam.RankOf(wormAt) > 1;
            StandBy(ref input, course.Origin + AtHeight(Steam.ToRow(wormAt, p), p.y), Steam.Into, 3f, .22f);
            // (round the others in its way, but not round them over the edge)
            var next = p + Flat(vel) * .15f + Flat(input.move).normalized * .35f;
            if (ground && input.move.sqrMagnitude > .01f && !Steam.Floored(next, .15f, out var middle)) Move(ref input, middle * WayMap.RunTop, false);
            return true;
        }

        // Nobody hangs just over it on the worm, nor (while there is time) stands so near that both would be floored.
        bool Free(Vector3 p, bool time)
        {
            Steam.Before(p, out float mine);
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                float up = q.y - p.y;
                if (up > .3f && up < 1.6f && Steam.Before(q, out float aside) < 1.1f && Mathf.Abs(aside - mine) < .6f) return false;
                if (time && Mathf.Abs(up) <= .3f && Flat(q - p).magnitude < 1f && !o.Climbing && o.State == PawnState.Active) return false;
            }
            return true;
        }

        void UpWorm(ref PawnInput input, RagdollPawn pawn, Vector3 p, float feet, double T, ref bool jumped)
        {
            var into = Steam.Into;
            wormFace.Into = into;
            wormFace.Top = course.Origin.y + Lab.L3 + course.Book.Stand;
            // (no leap up it with the slug at its hands or near over them; away from one that comes up from under it, it leaps on)
            float over = Steam.Slug(T) - (feet - Lab.L2 + 1f);
            if (over > -.7f && over < WormNear) faceLunge = Math.Max(faceLunge, T + .1);
            if (UpFace(ref input, pawn, wormFace, T)) { wormFrom = T; course.Stills.Line.Leave(this); return; }
            faceHeld = false;
            double since = T - wormFrom;
            if (since > (ground ? 1.4 : 2.0)) { TellSteam("no hold", p, T); wormUp = false; wormAt = -1; return; }
            Move(ref input, into * WayMap.RunTop, false);
            input.aim = into;
            if (ground && feet < Lab.L2 + .5f && T - faceSeen > .5 && (Steam.Before(p, out _) < .6f || since > .25)) input.jump = jumped = true;
            input.grab = since > .1;
        }

        // ------------------------------------------------------------------ the rings over the top deck

        bool OnRings(ref PawnInput input, Vector3 p, float feet, double T, ref bool dived)
        {
            if (!Steam.OnDeck(p, feet, out float r, out float deg) || !ground && T - lastGround > 1.6)
            {
                if (device == Device.Rings) { TellSteam("round", p, T); LeaveRings(); }
                return false;
            }
            if (device != Device.Rings && Engaged || !Engage(Device.Rings, T, "투구 뚜껑의 김 아래로 지나가기")) return false;
            if (T - deviceFrom > RingsFor) { LeaveRings(SteamOff); return false; }
            Waiting = loose = false;
            var way = Steam.Round(p, r, deg);
            float meets = Steam.Meets(r, T), pace = Flat(vel).magnitude;
            bool there = Steam.Steamed(deg);
            if (ground && meets < Mathf.Lerp(RingStands, RingDuck, pace / 3f) && Steam.Steamed(deg - (Mathf.Max(0f, meets) + .1f) * Mathf.Max(2f, pace) / r * Mathf.Rad2Deg))
            {
                // (behind the shut vents: too late to go down before it is there, it lets it go by)
                if (!there && meets < RingStands * .6f) { input.move = Vector3.zero; input.aim = way; return true; }
                TellSteam("ducks", p, T);
                input.move = input.aim = Steam.Under(p, r, deg);
                input.shove = true;
                input.sprint = false;
                dived = true;
                Dives++;
                return true;
            }
            Move(ref input, way * WayMap.SprintTop, true);
            return true;
        }
    }
}
