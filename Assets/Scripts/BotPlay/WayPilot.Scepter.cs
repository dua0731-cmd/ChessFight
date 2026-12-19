using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.BotPlay
{
    // Along a rolling scepter (WayMap.Scepter.cs). At the second chest's end, on the lane's middle, it waits for the start
    // whose next ScepterRun seconds roll the shaft least (its two swings, RoyalWardrobeRules.ScepterRate: it is carried
    // sideways as its hips would be, up to 1.7 m/s); then along it, its own steps against the roll's carry and back towards
    // the shaft's top line; past the shaft's end, round the orb on the side it is carried to and onto the third chest's
    // floor. Down in the drop: missed (the link counts it). Logged as way_scepter (wait, go, off, fall) and way_land
    // why=scepter.
    public sealed partial class WayPilot
    {
        public int ScepterGoes, SceptersDone;
        const float ScepterRun = 5f, ScepterLook = 10f, ScepterTries = 45f, ScepterBack = 2.2f, ScepterAlong = 1.6f;
        Leap scepterLeap;
        bool scepterGoing;
        double scepterGoAt = -1, scepterPicked = -1;
        float scepterSide;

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
            float mid = (float)R.LaneMid(lane), z0 = (float)R.ScepterZ0(lane), z1 = (float)R.ScepterZ1(lane), chest = (float)R.ChestY;
            float past = (float)R.OrbFloorZ0(lane);

            // over: on the third chest's floor past the orb
            if (pawn.Grounded && Mathf.Abs(q.y - chest) < .5f && q.z > past + .1f)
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
                // the roll's carry here (the top goes -x for a positive rate), its own steps against it and back to the line
                float carry = -(float)(R.ScepterRate(lane, now) * Mathf.Deg2Rad * (R.ScepterRadius + R.PawnHips));
                float across = q.x - mid, side;
                Vector3 own;
                if (q.z < z1 - .3f)
                {
                    side = Mathf.Clamp(-carry - across * ScepterBack, -WayMap.RunTop * .8f, WayMap.RunTop * .8f);
                    float along = Mathf.Sqrt(Mathf.Max(0f, WayMap.RunTop * WayMap.RunTop - side * side));
                    own = new Vector3(side, 0f, Mathf.Max(along, ScepterAlong));
                    if (scepterSide == 0f || Mathf.Abs(carry) > .3f) scepterSide = carry >= 0f ? 1f : -1f;
                }
                else
                {
                    // round the orb: to its side (the one it is carried to), then on
                    float want = mid + scepterSide * ((float)R.OrbRadius + .55f);
                    own = new Vector3(Mathf.Clamp((want - q.x) * 3f, -2f, 2f), 0f, q.z < past - .2f && Mathf.Abs(q.x - want) > .35f ? .4f : 2f);
                }
                Intent = "홀 위 달리기";
                Steer(ref input, sc.Dir(own));
                input.sprint = false;
                // (back on the second chest's floor: it slid off the way it came - wait again)
                if (pawn.Grounded && q.z < z0 - .3f && T - scepterGoAt > 1.0)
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
            var spot = sc.World(mid, chest, z0 - .5f);
            float toSpot = Flat(spot - feet).magnitude;
            if (scepterPicked <= now + .05 && toSpot < .6f && pawn.Grounded)
            {
                scepterGoing = true;
                scepterGoAt = T;
                scepterSide = 0f;
                ScepterGoes++;
                world.Line("way_scepter")?.S("bot", name).I("sec", section).I("lane", lane).S("what", "go")
                     .F("peak", (float)ScepterPeak(lane, now, ScepterRun), "0").F("rate", (float)R.ScepterRate(lane, now), "0").V("pos", feet).End();
                return true;
            }
            Intent = "홀 기다리기";
            if (toSpot > .15f) GoTo(ref input, spot, WayMap.RunTop, false);
            else input.move = Vector3.zero;
            input.aim = sc.Dir(Vector3.forward);
            WaitSeconds += Time.deltaTime;
            return true;
        }
    }
}
