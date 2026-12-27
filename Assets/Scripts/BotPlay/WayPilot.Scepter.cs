using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.BotPlay
{
    // Along a rolling scepter (WayMap.Scepter.cs). On the second chest's porch, before the shaft's near end, it waits for the start
    // whose next ScepterRun seconds roll the shaft least (its two swings, RoyalWardrobeRules.ScepterRate: it is carried
    // sideways as its hips would be, up to 1.7 m/s); then along it, its own steps against the roll's carry and back towards
    // the shaft's top line; over the shaft's round end and onto the cushion. Down in the drop: missed (the link counts it). Logged as way_scepter (wait, go, off, fall) and way_land
    // why=scepter.
    public sealed partial class WayPilot
    {
        public int ScepterGoes, SceptersDone;
        const float ScepterRun = 5f, ScepterLook = 10f, ScepterTries = 45f, ScepterBack = 2.2f, ScepterAlong = 1.6f;
        Leap scepterLeap;
        bool scepterGoing;
        double scepterGoAt = -1, scepterPicked = -1;

        // The most it rolls (degrees a second) in [t, t + secs].
        static double ScepterPeak(int lane, double t, double secs)
        {
            double most = 0;
            for (double s = 0; s <= secs; s += .1) most = System.Math.Max(most, System.Math.Abs(R.ScepterRate(lane, t + s)));
            return most;
        }

        bool Scepter(ref PawnInput input, RagdollPawn pawn, double T, WayMap.Hand x)
        {
            var l = leap;
            var sc = map.ScepterOf(x);
            if (sc == null || sc.Frame == null) { Cancel("no_scepter"); return false; }
            int lane = sc.Lane;
            double now = ObstacleClock.Now;
            if (scepterLeap != l)
            {
                scepterLeap = l;
                scepterGoing = false;
                scepterGoAt = scepterPicked = -1;
                world.Line("way_scepter")?.S("bot", name).I("sec", section).I("lane", lane).S("what", "start").V("pos", feet).End();
            }
            var q = sc.Section(feet);
            // along the shaft's line from its near end, and to its right
            float along = (float)R.ScepterAlong(lane, q.x, q.z), across = (float)R.ScepterAcross(lane, q.x, q.z), end = (float)R.ScepterLong(lane), chest = (float)R.ChestY;
            float yaw = (float)R.ScepterYaw(lane);

            // over: on the cushion past the shaft's round end
            if (pawn.Grounded && Mathf.Abs(q.y - chest) < .5f && along > end + .6f)
            {
                SceptersDone++;
                Lands++;
                scepterGoing = false;
                world.Line("way_land")?.S("bot", name).I("sec", section).S("why", "scepter").S("how", "walk").B("ok", true).S("to", "floor").V("pos", feet).End();
                Settle(T);
                return false;
            }
            // down in the drop
            if (q.y < chest - 1.2f)
            {
                world.Line("way_scepter")?.S("bot", name).I("sec", section).I("lane", lane).S("what", "fall").F("roll_rate", (float)R.ScepterRate(lane, now), "0").V("pos", feet).End();
                Missed("scepter_fall");
                Cancel("scepter_fall");
                return false;
            }

            if (scepterGoing)
            {
                // the roll's carry here (the top goes left for a positive rate), its own steps against it and back to the line
                float carry = -(float)(R.ScepterRate(lane, now) * Mathf.Deg2Rad * (R.ScepterRadius + R.PawnHips));
                float side = Mathf.Clamp(-carry - across * ScepterBack, -WayMap.RunTop * .8f, WayMap.RunTop * .8f);
                var own = new Vector3(side, 0f, Mathf.Max(Mathf.Sqrt(Mathf.Max(0f, WayMap.RunTop * WayMap.RunTop - side * side)), ScepterAlong));
                Intent = "홀 위 달리기";
                Steer(ref input, sc.Dir(Quaternion.Euler(0f, yaw, 0f) * own));
                input.sprint = false;
                // (back on the porch: it slid off the way it came - wait again)
                if (pawn.Grounded && along < -.7f && T - scepterGoAt > 1.0)
                {
                    scepterGoing = false;
                    scepterPicked = -1;
                    world.Line("way_scepter")?.S("bot", name).I("sec", section).I("lane", lane).S("what", "back").V("pos", feet).End();
                }
                return true;
            }

            if (T - l.Since > ScepterTries) { Cancel("no_scepter_go"); return false; }
            // the start: the least rolled run of the next ScepterLook seconds (a little for going sooner)
            if (scepterPicked < 0 || now > scepterPicked + .05)
            {
                double best = double.MaxValue, at = now;
                for (double s = 0; s <= ScepterLook; s += .25)
                {
                    double score = ScepterPeak(lane, now + s, ScepterRun) + s * 2.0;
                    if (score < best) { best = score; at = now + s; }
                }
                scepterPicked = at;
            }
            var spot = sc.World(R.ScepterX(lane, -.35), chest, R.ScepterZ(lane, -.35));
            float toSpot = Flat(spot - feet).magnitude;
            if (scepterPicked <= now + .05 && toSpot < .45f && pawn.Grounded)
            {
                scepterGoing = true;
                scepterGoAt = T;
                ScepterGoes++;
                world.Line("way_scepter")?.S("bot", name).I("sec", section).I("lane", lane).S("what", "go")
                     .F("peak", (float)ScepterPeak(lane, now, ScepterRun), "0").F("rate", (float)R.ScepterRate(lane, now), "0").V("pos", feet).End();
                return true;
            }
            Intent = "홀 기다리기";
            if (toSpot > .15f) GoTo(ref input, spot, WayMap.RunTop, false);
            else input.move = Vector3.zero;
            input.aim = sc.Dir(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            WaitSeconds += Time.deltaTime;
            return true;
        }
    }
}
