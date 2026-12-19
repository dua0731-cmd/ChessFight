using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The pilot on a swinging rope (PLANNER_SPEC.md "Ropes"; the ways: WayMap.Ropes.cs): to the spot its end swings to,
    // facing where it swings on; the button held as it comes; hung still from it (no keys: a key would climb it, a jump
    // would leave it); the button let go at the planned moment, and from there a flight like any other.
    public sealed partial class WayPilot
    {
        public int RopesTaken, RopesDone, RopeWaits;
        bool waitedTurn;
        double ropeLetGo;
        float ropeS;
        RopeLine ropeOn;

        // Where to wait out somebody else's turn at a rope: to one side of its spot (not behind it, where the rope before
        // sweeps in with its rider; a candle beam is 2.4 m deep and 9.2 m wide - w_b16: the ones waiting behind fell off its
        // back), on the most floor round about.
        Vector3 RopeAside(Vector3 spot, Vector3 face)
        {
            var side = Vector3.Cross(Vector3.up, face).normalized;
            Vector3 best = spot - face * .9f;
            float most = -1f;
            for (int i = 0; i < 6; i++)
            {
                float sgn = (i & 1) == 0 ? 1f : -1f;
                var p = i < 2 ? spot + side * sgn * 1.1f : i < 4 ? spot + side * sgn * 1.6f : spot + side * sgn * 1.1f - face * .5f;
                int n = map.NodeNear(p, .3f, .5f);
                if (n < 0 || map.Edge[n] <= most) continue;
                most = map.Edge[n];
                best = map.P[n];
            }
            return best;
        }

        static float RopeDist(RopeLine r, Vector3 hands, double T)
        {
            float d = r.Distance(hands, T, out float s);
            return s < WayMap.RopeTopGap ? Vector3.Distance(hands, r.Point(WayMap.RopeTopGap, T)) : d;
        }

        // Holding the button now takes this rope, or none: no other in reach nearer the hands.
        bool RopeFirst(RopeLine mine, RagdollPawn pawn, double T)
        {
            var hands = pawn.Hips.position + Vector3.up * WayMap.RopeHang + Flat(pawn.Facing).normalized * WayMap.RopeBack;
            float d = RopeDist(mine, hands, T);
            foreach (var o in RopeLine.All)
            {
                if (o == null || o == mine || !o.isActiveAndEnabled) continue;
                float od = RopeDist(o, hands, T);
                if (od < WayMap.RopeReach + .05f && od < d) return false;
            }
            return true;
        }

        // False: there is no change under way any more (over, given up, or in the air for Air() to steer).
        bool Ropes(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var l = leap;
            var w = l.Rope;
            if (w == null || w.Rope == null || w.Off && !l.Jumped) { Cancel("no_rope"); return false; }
            var face = w.Facing;
            if (pawn.OnRope)
            {
                if (!l.Jumped)
                {
                    TakeOff(T, Vector3.zero, 0f);
                    l.JumpedAt = T;
                    waitedTurn = false;
                    RopeTurnLeave();
                    // (the let-go keeps to the rope's beat: the take it was planned for, whenever the hands closed)
                    double take = w.Take + System.Math.Round((l.At - w.Take) / w.Cycle) * w.Cycle;
                    ropeLetGo = take + w.Ride;
                    RopesTaken++;
                    world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "take").B("planned", pawn.HeldRope == w.Rope)
                         .F("late_s", (float)(T - l.At), "0.##").F("s", pawn.RopeDown, "0.##").F("s_plan", w.S, "0.##").V("pos", feet).End();
                }
                ropeOn = pawn.HeldRope;
                ropeS = pawn.RopeDown;
                Intent = "밧줄 타기";
                input.move = Vector3.zero;
                input.aim = face;
                input.jump = false;
                input.grab = T < ropeLetGo;
                return true;
            }
            if (l.Jumped)
            {
                // let go (or shaken off): a flight from here to where it comes down, at the rope's own speed there
                var v = ropeOn != null ? Vector3.ClampMagnitude(ropeOn.PointVelocity(ropeS + WayMap.RopeHang, T), WayMap.RopeMost) : vel;
                l.Rope = null;
                l.JumpedAt = T;
                l.Carry = Vector3.zero;
                l.Need = 0f;
                int to = map.ThrowTo(feet, v, WayMap.GF, out float air);
                bool planned = to >= 0 && to == l.NodeB;
                if (to >= 0) { l.NodeB = to; l.Land = map.P[to]; }
                l.Air = to >= 0 ? air : 1f;
                l.LandAt = T + l.Air;
                l.Why = "rope_off";
                world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "off").F("early_s", (float)(ropeLetGo - T), "0.##")
                     .B("planned", planned).V("pos", feet).V("vel", v).V("to", l.Land).B("node", to >= 0).End();
                ropeOn = null;
                return false;
            }
            if (!pawn.Grounded) return false;
            Locate(T);
            lastGround = T;
            var q = Flat(l.Take - feet);
            float d = q.magnitude, along = Vector3.Dot(q, face), aside = (q - face * along).magnitude;
            RopeOnBeat(l, w, T);   // (the rope's beat may have changed: WayMap.RopesRetime.cs)
            double wait = l.At - T;
            float off = Vector3.Angle(Flat(pawn.Facing), face);
            // (one at a time at a take spot; the rest wait aside for their turn - WayPilot.RopeTurns.cs)
            if (RopeQueue(ref input, l, w, face, T)) return leap != null;
            // (its turn, but the rope a while off yet: waited for back from the spot - WayPilot.RopeBack.cs)
            if (RopeHoldBack(ref input, l, w, face, d, wait, T)) return true;
            // Onto the spot by a walk the way it will face (a pawn turns only as it walks): from half a metre behind it;
            // from anywhere else (on the spot but turned away too), round to there first. Turned up to 100 degrees will do:
            // the hands are 0.22 m ahead of the hips and reach 0.7 m, so only a back to the rope moves them out of its way
            // (w_b18: 256 swings let go by for a facing a crowd of four at a beam never let it get).
            // (near the spot and the rope comes into the hands' sure reach from right here: turned there, not walked round -
            // WayPilot.RopeHere.cs)
            bool here = (d > .25f || off > 100f) && RopeHere(l, w, pawn, face, d, T);
            if ((d > .25f || off > 100f) && !(here && off <= HereTurned))
            {
                if (here) return RopeTurnHere(ref input, l, w, face, d, off, ref wait, T);
                // (somebody else standing on the spot itself, and this one close: aside, not into them - w_b14: two at once for
                // one rope on the great chandelier's rim, and one walked into the other and off it. Only aside: no turn
                // given up for them - w_b15 - w_b17, a queue at each rope kept most of the field there past the 300 s)
                if (d > .3f && d < 1.4f && AheadUnqueued(l.Take, .3f, d))
                {
                    Intent = "밧줄 차례 기다리기";
                    GoTo(ref input, RopeAside(l.Take, face), 1.6f, false);
                    if (!waitedTurn) { waitedTurn = true; RopeWaits++; world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "aside").F("from_spot", d, "0.##").V("pos", feet).End(); }
                    if (T - l.Since > 30.0) { Cancel("no_spot"); return false; }
                    return true;
                }
                Intent = "밧줄로 가기";
                bool lined = aside < LinedAside && along > .04f && along < 1.1f;
                var stage = l.Take - face * .9f;
                if (map.NodeNear(stage, .3f, .5f) < 0) stage = l.Take - face * .5f;
                // (no time left to get there the right way round before the rope comes: the next swing - it comes back each
                // beat - rather than a hand at it from the side; w_b13: 33 misses, most turned 120 degrees away from it. Not
                // when nearly there: w_b15 put off half its takes 0.2 m from the spot)
                float finish = lined ? along / .8f + .2f : Flat(stage - feet).magnitude / 2.4f + .9f;
                if (wait < finish - .15 && (d > .6f || off > 120f) && w.Cycle > 1f && T - l.Since < 20.0)
                {
                    l.At += w.Cycle;
                    wait += w.Cycle;
                    RopeWaits++;
                    world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "next").F("facing_off", off, "0.#").F("from_spot", d, "0.##").V("pos", feet).End();
                }
                if (lined) { input.move = (face * along + (q - face * along) * 2f).normalized * Mathf.Clamp(along * 1.2f, .12f, .6f); input.aim = face; }
                else GoTo(ref input, stage, Flat(stage - feet).magnitude > 1.5f ? WayMap.RunTop : 1.2f, false);
                if (T - l.Since > 24.0) { Cancel("no_spot"); return false; }
                return true;
            }
            Intent = "밧줄 기다리기";
            WaitSeconds += Time.deltaTime;
            if (along > .03f && aside < .1f) input.move = face * Mathf.Clamp(along * 1.5f, HereStep, .2f);
            input.aim = face;
            // (the button held as it comes - but never while a hand grips something else: then no rope is taken; and not
            // while another rope is nearer the hands, which take the nearest in reach - w_b15: at a candle beam the rope
            // before ends its swing as this one begins, and 13 of 24 takes were of that one)
            input.grab = wait < .6 + l.Noise && wait > -.8 && !pawn.Grabbing && RopeFirst(w.Rope, pawn, T);
            if (T > l.At + .6)
            {
                world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "miss").F("facing_off", off, "0.#").F("from_spot", d, "0.##").V("pos", feet).End();
                Missed("no_rope");
                RopeTurnLeave();
                leap = null;
                plan.Ok = false;
                nextPlan = 0;
                return false;
            }
            return true;
        }
    }
}
