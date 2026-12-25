using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using D = ChessFight.PawnRush.KnightStablesTimes;
using Stair = ChessFight.BotPlay.RouteCourse.Bales;

namespace ChessFight.BotPlay
{
    // Up the stables' hay stair (RouteCourse.Bales.cs): a lane of its own, up the steps that are there by jumps and what is too high
    // for one by the hands, and before it only while the next few seconds would take a step from under it or throw one on its head.
    public sealed partial class RoutePilot
    {
        const double BalesFor = 40.0, BalesOff = 8.0;
        int balesPile = -1, balesLane = -1;
        double balesAsk, balesLunge, balesGrab = -1, balesHop;
        bool balesGoes;

        void LeaveBales(double off = 0.0)
        {
            if (device != Device.Bales) return;
            course.Hay.Leave(this);
            balesPile = balesLane = -1;
            balesGrab = -1;
            Release(Device.Bales, off);
        }

        void TellBales(string what, double T) =>
            world.Line("route_bales")?.S("bot", name).S("what", what).I("pile", balesPile).I("lane", balesLane).F("s", (float)(T - deviceFrom), "0.#").F("sta", breath, "0.##").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnBales(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Hay;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int pile = Stair.Pile(p, feet);
            bool climbs = device == Device.Bales && (pawn.Climbing || pawn.ToppingOut);
            if (device != Device.Bales && (pile < 0 || feet > B.LoftY - .3f)) return false;
            if (!Engage(Device.Bales, T, "건초 계단 오르기")) return false;
            var on = Vector3.forward;
            if (climbs)
            {
                balesGrab = T;
                input.grab = true;
                input.aim = on;
                input.move = pawn.ToppingOut ? on * .3f : on;
                Waiting = false;
                if (!pawn.ToppingOut && T >= balesLunge && pawn.Stamina > .25f) { input.jump = true; balesLunge = T + .7; }
                return true;
            }
            if (pile < 0 || T - deviceFrom > BalesFor) { LeaveBales(pile >= 0 ? BalesOff : 0.0); return false; }
            if (ground && pile == 1 && p.z > B.LoftZ0 - .1f && feet > B.LoftY - .3f) { TellBales("up", T); LeaveBales(); return false; }
            if (pile != balesPile) { if (balesPile == 0) TellBales("landing", T); balesPile = pile; balesLane = -1; balesAsk = 0; }
            int step = Stair.Step(pile, p.z), next = Stair.Next(pile, p.z, feet, T, out float rise);
            float to = next >= 0 ? Stair.Z0(pile) + next * D.BaleD - p.z : 9f;
            if (balesLane < 0 || T >= balesAsk)
            {
                balesAsk = T + .3;
                if (balesLane < 0 || step < 0 && !s.Open(pile, balesLane, this, T)) balesLane = BalesLane(s, pile, p, T);
                balesGoes = Stair.Goes(pile, p.z, feet, T, balesGoes);
            }
            // (its own till it is past the steps that come and go: the next one can follow it up)
            if (balesLane >= 0 && step < D.HayLoose) s.Say(pile, balesLane, this, T);
            else s.Leave(this);
            float side = balesLane >= 0 ? Mathf.Clamp((Stair.LaneX(balesLane) - p.x) * 3f, -2.2f, 2.2f) : 0f;
            input.aim = on;
            if (!ground)
            {
                // (over the edge of the step and no further than its middle; hands out where the jump alone does not do)
                float mid = next >= 0 ? to + .4f : 1.2f;
                Move(ref input, new Vector3(side * .5f, 0f, Mathf.Clamp(mid * 4f, .6f, 2.6f)), false);
                input.aim = on;
                input.grab = balesGrab > 0 && T - balesGrab < 1.0;
                return true;
            }
            if (balesGrab > 0 && T - balesGrab > .5) balesGrab = -1;
            bool goes = balesGoes && balesLane >= 0;
            // (up to the flight from further off: across to its lane on the way)
            float before = Stair.Z0(pile) - .6f - p.z;
            if (step < 0 && (before > .15f || Mathf.Abs(side) > 1.2f && before > -.35f) || !goes)
            {
                Waiting = !goes;
                float z = goes ? Mathf.Max(p.z, Stair.Z0(pile) - .6f) : balesLane < 0 ? Stair.Z0(pile) - 1.9f : Stair.Waits(pile, p.z, feet, T);
                // (none is free: where it is, if that is near enough behind the others)
                float x = balesLane >= 0 ? Stair.LaneX(balesLane) : Mathf.Clamp(p.x, Stair.LaneX(0), Stair.LaneX(Stair.Lanes - 1));
                var at = course.Origin + new Vector3(x, p.y, z);
                var q = Flat(at - hips);
                if (!goes) StandBy(ref input, balesLane < 0 ? Spaced(at) : at, on, 2.8f, balesLane < 0 ? 1.1f : .45f);
                else if (q.magnitude > .5f) Move(ref input, q.normalized * WayMap.SprintTop, true);
                else GoTo(ref input, at, 3f);
                if (q.magnitude < 1f) input.aim = on;
                return true;
            }
            Waiting = false;
            if (next < 0) { Move(ref input, new Vector3(side, 0f, WayMap.SprintTop), true); return true; }
            if (rise < Stair.Hop)
            {
                Move(ref input, new Vector3(side * .6f, 0f, to > .8f ? 3.4f : 2.2f), to > .8f);
                if (to < .62f && T >= balesHop) { input.jump = jumped = true; balesHop = T + .2; Leaps++; }
                return true;
            }
            // by the hands: when nobody is where they would strike him
            var hold = hips + on * Mathf.Max(0f, to - .25f);
            if (world.Walls.Ask(this, hold, on, Mathf.Max(0f, to), T) > 0 || to < .8f && balesGrab < 0 && !world.Walls.Free(this, hold, pawn, T))
            {
                Waiting = true;
                GoTo(ref input, course.Origin + new Vector3(Stair.LaneX(balesLane), p.y, p.z + Mathf.Min(0f, to - 1.3f)), 2f);
                input.aim = on;
                return true;
            }
            Move(ref input, new Vector3(side * .6f, 0f, 3.2f), true);
            input.aim = on;
            if (to < .7f)
            {
                if (balesGrab < 0) { balesGrab = T; balesLunge = T + .45; balesHop = T + .05; }
                input.grab = true;
                if (T >= balesHop) { input.jump = jumped = true; balesHop = T + .9; }
            }
            return true;
        }

        // The nearest lane that is nobody's.
        int BalesLane(Stair s, int pile, Vector3 p, double T)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < Stair.Lanes; i++)
            {
                if (!s.Open(pile, i, this, T)) continue;
                float cost = Mathf.Abs(Stair.LaneX(i) - p.x) - (i == balesLane ? .8f : 0f);
                foreach (var o in RagdollPawn.All)
                {
                    if (o == null || o == me || o.Hips == null) continue;
                    var q = o.Hips.position - course.Origin;
                    if (Mathf.Abs(q.x - Stair.LaneX(i)) < .7f && q.z > p.z && q.z < p.z + 2.5f) cost += 1.5f;
                }
                if (cost >= least) continue;
                least = cost;
                best = i;
            }
            return best;
        }
    }
}
