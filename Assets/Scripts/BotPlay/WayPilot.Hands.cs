using System;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The pilot's moves by the hands (PLANNER_SPEC.md "Hands"; the ways: WayMap.Hands.cs):
    // - a wheel: at its edge, facing it; the button held as a handle comes up, a jump to meet it; held over the top till the
    //   wheel lets go; from there a flight like any other.
    // - a gate: to the leaf in front of it, the button held against it, walked open; once a body fits through the middle,
    //   let go and through.
    public sealed partial class WayPilot
    {
        public int Rides, RidesDone, Pushes, PushesDone;
        bool gripped, pushing;
        double handTry;
        // (a try at the wheel, for the log: the nearest a palm came to a handle and to a paddle, when, how it rose then)
        float catchHandle, catchPaddle, catchTau, catchPaddleTau, catchVy;
        Vector3 catchPalm, catchFeet;

        void HandsReset()
        {
            gripped = false;
            pushing = false;
        }

        // A hand of it holds that device.
        static bool HoldsOn(RagdollPawn pawn, WayMap.Hand x)
        {
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? pawn.handL : pawn.handR;
                if (hand == null || !hand.IsHolding) continue;
                if (x.Rb != null && hand.HeldBody == x.Rb) return true;
                var c = hand.HeldCollider;
                if (c == null) continue;
                if (x.Wheel != null && c.GetComponentInParent<VerticalWaterwheel>() == x.Wheel) return true;
                if (x.Gate != null && c.GetComponentInParent<PushGate>() == x.Gate) return true;
            }
            return false;
        }

        // False: there is no change under way any more (over, given up, or in the air for Air() to steer).
        bool Hands(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var x = map.HandOf(leap.Link);
            if (x == null) { Cancel("no_hand"); return false; }
            if (pawn.Grounded) { Locate(T); lastGround = T; }
            return x.Kind == WayMap.HandRide ? Ride(ref input, pawn, T, x) : x.Kind == WayMap.HandSpin ? Spin(ref input, pawn, T, x) : x.Kind == WayMap.HandRobe ? Robe(ref input, pawn, T, x) : x.Kind == WayMap.HandScepter ? Scepter(ref input, pawn, T, x) : Push(ref input, pawn, T, x);   // (Spin: WayPilot.Spin.cs)
        }

        // ------------------------------------------------------------------ a wheel

        bool Ride(ref PawnInput input, RagdollPawn pawn, double T, WayMap.Hand x)
        {
            var l = leap;
            var into = Flat(x.Frame * Vector3.forward * x.Sign).normalized;
            // (caught from where it stands: the paddle came up into its hands)
            if (!l.Jumped && HoldsOn(pawn, x)) TakeOff(T, Vector3.zero, 0f);
            if (l.Jumped)
            {
                if (HoldsOn(pawn, x))
                {
                    if (!gripped)
                    {
                        gripped = true;
                        Rides++;
                        world.Line("way_grip")?.S("bot", name).I("sec", section).S("what", "wheel").F("after_s", (float)(T - l.JumpedAt), "0.##").V("pos", feet).End();
                        CatchLog(true, pawn, x, T);
                    }
                    Intent = "물레방아 타기";
                    input.grab = true;
                    input.aim = into;
                    return true;
                }
                if (gripped)
                {
                    // let go: past the top (the wheel's push), or the grip gave; a flight from here to where that comes down
                    gripped = false;
                    l.Hand = 0;
                    l.JumpedAt = T;
                    l.Carry = Vector3.zero;
                    l.Need = 0f;
                    int to = map.ThrowTo(feet, vel, WayMap.GF, out float air);
                    if (to >= 0) { l.NodeB = to; l.Land = map.P[to]; }
                    l.Air = to >= 0 ? air : 1f;
                    l.LandAt = T + l.Air;
                    l.Why = "ride_off";
                    world.Line("way_letgo")?.S("bot", name).I("sec", section).S("what", "wheel").V("pos", feet).V("vel", vel).V("to", l.Land).B("node", to >= 0).End();
                    return false;
                }
                Intent = "물레방아 잡기";
                input.grab = true;
                input.move = into * .3f;
                input.aim = into;
                CatchWatch(pawn, x, T);
                if (T - l.JumpedAt > 1.0 || pawn.Grounded && T - l.JumpedAt > .45)
                {
                    CatchLog(false, pawn, x, T);
                    Missed("no_grip");
                    leap = null;
                    plan.Ok = false;
                    nextPlan = 0;
                    return false;
                }
                return true;
            }
            if (!pawn.Grounded) return false;
            // (someone stands on its spot or by it: another free one along the same wheel, not a queue behind them -
            // the one behind pushes the one in front over the edge)
            if (T >= nextSpot && Crowd(l.Take, .6f) > 0)
            {
                nextSpot = T + .5;
                int k = FreeSpot(x, l);
                if (k >= 0)
                {
                    l.NodeA = map.LA[k];
                    l.NodeB = map.LB[k];
                    l.Take = map.P[l.NodeA];
                    l.Land = map.P[l.NodeB];
                    SpotMoves++;
                }
            }
            var q = Flat(l.Take - feet);
            float d = q.magnitude, along = Vector3.Dot(q, into), aside = (q - into * along).magnitude;
            // (from where it stands the palm must come where the paddles pass: else nearer the edge)
            bool meets = x.PalmMeets(x.Local(feet), out _, out _);
            float off = Vector3.Angle(Flat(pawn.Facing), into);
            // Onto the spot by a walk straight at the wheel, so it faces the wheel (a pawn turns only as it walks): from
            // half a metre behind it; from anywhere else, round to there first.
            if (d > .3f || !meets && d > .08f || off > 25f && d > .05f)
            {
                Intent = "물레방아로 가기";
                bool lined = aside < .12f && along > .05f && along < .7f;
                if (lined) { input.move = (into * along + (q - into * along) * 2f).normalized * Mathf.Clamp(along * 1.5f, .3f, .8f); input.aim = into; }
                else
                {
                    var stage = l.Take - into * .5f;
                    GoTo(ref input, stage, Flat(stage - feet).magnitude > 1.5f ? 3.4f : WayMap.RunTop, false);
                }
                if (T - l.Since > 8.0) { Cancel("no_spot"); return false; }
                return true;
            }
            Intent = "물레방아 기다리기";
            // (nothing held till the jump: a hand that grips a neighbour or the wheel's rim pins the jump and the facing)
            if (along > .03f && aside < .12f) input.move = into * .3f;
            input.aim = into;
            float wait = meets ? NextPaddle(x, T) : 9f;
            if (wait < .1f && !pawn.Grabbing) input.grab = true;
            if (wait <= .05f && T >= jumpReady && !pawn.Grabbing && off < 25f)
            {
                input.jump = true;
                input.grab = true;
                input.move = into * .25f;
                jumpReady = T + .45;
                l.Need = 0f;
                catchHandle = catchPaddle = 9f;
                catchTau = catchPaddleTau = catchVy = 0f;
                catchPalm = Vector3.zero;
                catchFeet = feet;
                TakeOff(T, Vector3.zero, 0f);
                return true;
            }
            if (T - l.Since > 14.0) { Cancel("no_catch"); return false; }
            return true;
        }

        double nextSpot;
        public int SpotMoves;

        // The ride off this wheel from the nearest spot nobody stands on or by (-1 none).
        int FreeSpot(WayMap.Hand x, Leap l)
        {
            int best = -1;
            float score = float.MaxValue;
            foreach (int k in x.Links)
            {
                var p = map.P[map.LA[k]];
                if (Crowd(p, .75f) > 0) continue;
                float s = Flat(p - feet).magnitude + Flat(p - l.Take).magnitude * .5f;
                if (s < score) { score = s; best = k; }
            }
            return best;
        }

        // Seconds till a jump from here has its palm meet a paddle's board coming up (with this bot's own slip in timing).
        float NextPaddle(WayMap.Hand x, double T)
        {
            if (!x.PalmMeets(x.Local(feet), out float meet, out float r)) return 9f;
            float aim = meet - x.Speed * WayMap.PalmTime, best = float.MaxValue;
            for (int b = 0; b < x.Blades; b++)
            {
                float s = Mathf.DeltaAngle(x.FaceAngle(b, r), aim);
                if (s < -.06f * x.Speed) s += 360f;
                s /= x.Speed;
                if (s < best) best = s;
            }
            return best + (leap != null ? leap.Noise : 0f);
        }

        // The palms against the handles' bars and the paddles' faces (the wheel's own frame: across, up, along).
        void CatchWatch(RagdollPawn pawn, WayMap.Hand x, double T)
        {
            float R = x.HandleRadius, lead = Mathf.Atan2(x.Lead, x.Grip), tau = (float)(T - leap.JumpedAt);
            for (int h = 0; h < 2; h++)
            {
                var hand = h == 0 ? pawn.handL : pawn.handR;
                if (hand == null) continue;
                var p = x.Local(hand.Center);
                var q = new Vector2(p.z, p.y);
                for (int b = 0; b < x.Blades; b++)
                {
                    float a = x.HandleAngle(b) * Mathf.Deg2Rad;
                    float dh = (q - new Vector2(R * Mathf.Sin(a), R * Mathf.Cos(a))).magnitude - .08f;
                    if (dh < catchHandle) { catchHandle = dh; catchTau = tau; catchVy = vel.y; catchPalm = p - x.Local(catchFeet); }
                    var dir = new Vector2(Mathf.Sin(a - lead), Mathf.Cos(a - lead));
                    float along = Mathf.Clamp(Vector2.Dot(q, dir), x.Grip - .45f, x.Grip + .55f);
                    float dp = (q - dir * along).magnitude - .08f;
                    if (dp < catchPaddle) { catchPaddle = dp; catchPaddleTau = tau; }
                }
            }
        }

        void CatchLog(bool held, RagdollPawn pawn, WayMap.Hand x, double T)
        {
            string what = "";
            for (int i = 0; i < 2 && held; i++)
            {
                var hand = i == 0 ? pawn.handL : pawn.handR;
                if (hand != null && hand.IsHolding && hand.HeldCollider != null) { what = hand.HeldCollider.name; break; }
            }
            var q = x.Local(catchFeet);
            world.Line("way_catch")?.S("bot", name).I("sec", section).B("held", held).F("after_s", (float)(T - leap.JumpedAt), "0.##")
                 .F("handle_m", catchHandle, "0.##").F("handle_s", catchTau, "0.##").F("paddle_m", catchPaddle, "0.##").F("paddle_s", catchPaddleTau, "0.##")
                 .F("vy", catchVy, "0.#").V("palm", catchPalm).F("stand_u", q.z, "0.##").F("stand_v", q.y, "0.##").F("stand_x", q.x, "0.##").S("what", what).End();
        }

        // ------------------------------------------------------------------ a gate

        bool Push(ref PawnInput input, RagdollPawn pawn, double T, WayMap.Hand x)
        {
            var l = leap;
            var g = x.Gate;
            var through = Flat(x.Frame * Vector3.forward).normalized;
            bool open = g == null || g.IsOpen || g.Swing >= x.Open;
            bool holds = HoldsOn(pawn, x);
            if (open)
            {
                if (holds) { input.move = through * .3f; input.aim = through; return true; }   // (the button up: the hands open)
                Intent = "성문 지나가기";
                var q = Flat(l.Land - feet);
                if (q.magnitude < .5f)
                {
                    if (pushing) PushesDone++;
                    pushing = false;
                    Lands++;
                    world.Line("way_land")?.S("bot", name).I("sec", section).S("why", "push").S("how", "walk").B("ok", true).S("to", "floor").V("pos", feet).End();
                    Settle(T);
                    return false;
                }
                // (through the middle, where the leaves leave room)
                var lq = Quaternion.Inverse(x.Frame) * (feet - x.Origin);
                var mid = lq.z < .3f ? x.Origin + x.Frame * new Vector3(Mathf.Clamp(lq.x, -.3f, .3f), lq.y, Mathf.Max(lq.z, -.6f) + .8f) : l.Land;
                GoTo(ref input, Mathf.Abs(lq.x) > .5f && lq.z < .3f ? mid : l.Land, WayMap.RunTop, false);
                if (T - l.Since > 40.0) { Cancel("no_through"); return false; }
                return true;
            }
            Intent = "성문 밀기";
            if (holds)
            {
                if (!pushing)
                {
                    pushing = true;
                    Pushes++;
                    world.Line("way_push")?.S("bot", name).I("sec", section).F("swing", g.Swing, "0.#").I("pushers", g.Pushers).V("pos", feet).End();
                }
                input.grab = true;
                input.move = through * .8f;
                input.aim = through;
                return true;
            }
            if (!pawn.Grounded) return false;
            // to the leaf, in front of the ring nearer to it
            var at = Quaternion.Inverse(x.Frame) * (feet - x.Origin);
            float side = at.x >= 0f ? 1f : -1f;
            var spot = x.Origin + x.Frame * new Vector3(side * Mathf.Clamp(Mathf.Abs(at.x), .5f, 1.4f), at.y, -.75f);
            float d = Flat(spot - feet).magnitude;
            if (d > .3f)
            {
                GoTo(ref input, spot, d > 2f ? 3.4f : WayMap.RunTop, false);
                input.grab = d < .8f;
                if (d < 1.2f) input.aim = through;
                handTry = T;
            }
            else
            {
                input.grab = true;
                input.move = through * .6f;
                input.aim = through;
                if (T - handTry > 3.5) { Cancel("no_push"); return false; }
            }
            if (T - l.Since > 40.0) { Cancel("no_gate"); return false; }
            return true;
        }
    }
}
