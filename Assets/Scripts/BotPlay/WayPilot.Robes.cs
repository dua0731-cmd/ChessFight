using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.BotPlay
{
    // Up a robe rail by a robe (WayMap.Robes.cs): on the lower tongue at its spot, RobeStand from the rail's middle, short of
    // the robes' outer faces, facing in. Of the robes still to come by it takes the first that hangs (a hanger may be empty)
    // and that goes past the maid's bottle on its way up between her puffs (RobeIntoSpray, SpraysWithin: whoever a puff
    // finds on a robe falls), and as long as it can get there and has breath for the climb. As that robe's outer face
    // passes in front: the button held, into it - the hands take it and it carries the pawn; up it (a hop now and then, as
    // any climb) and over onto its top; stood in its middle while it goes round and up; over the upper tongue (RobeOffFrom
    // degrees on), off its outer edge onto the tongue. A fall off it: the link counts it (Missed) and the next robe is
    // tried, for RobeTries seconds. Logged as way_robe (took, top, off) and way_land why=robe.
    public sealed partial class WayPilot
    {
        public int RobeTakes, RobeTops, RobesDone;
        // (s9 12-19: every take begun with the robe 12 degrees off - its middle 7.4 degrees or more short of the pawn when the
        // hands met it - was its leading side, the one that moves into the pawn: back on the floor 0.47 s later, 13 of 13;
        // from 6.6 short on, its outer face: 15 tops. In now from 3 degrees short, till 7 past.)
        const float RobeOffFrom = 172f, RobeOffTo = 200f, RobeTries = 240f, RobeLead = 3f, RobePast = 7f, RobeMargin = .35f;
        // (s9: a take on the side of the tongue the robes go towards was carried past its edge, 3 m out, before the climb was
        // over the floor: 9 of 10 falls a second or so on. Taken on the side they come from, the tongue is under the climb all
        // the way: RobeSide out from the middle that way. A climber still on the face as it goes over the upper tongue lets go
        // there, RobeDropFrom on.)
        const float RobeSide = 1.6f, RobeDropFrom = 150f;
        // (s11 12-19: 714 bot-seconds, 18% of the section, at rail 1's spot, 7 of 9 rescues: its puffs (1.4 s of every 3.6)
        // and its turn (14.5 s, four periods) left one robe a turn that passed the bottle with RobeMargin either side, the
        // same one turn after turn, and seven bots shoved one another at the one spot for it - 36 misses. The puff's own edge
        // now (RobeSprayMargin; the hips are on the robe's middle, 17 degrees of scent are 1.37 s of the 2.2 s between
        // puffs); one bot a robe's pass (robeClaims), and whoever's robe is more than RobeStepIn s off waits RobeBack further
        // out.)
        const float RobeSprayMargin = .2f, RobeStepIn = 2f, RobeBack = 1.2f;
        static readonly System.Collections.Generic.Dictionary<int, WayPilot> robeClaims = new System.Collections.Generic.Dictionary<int, WayPilot>();
        // A new match (WayWorld): the last one's claims on the robes and turns at the ropes go.
        public static void ForgetClaims() { robeClaims.Clear(); robeClaims2.Clear(); ropeTurns.Clear(); }
        double robePass, robeRetry;
        // (mr10 12-19: 33 of 38 takes at rail 1 were robe 0 - taken whenever no robe passed the bottle's check, unlooked at -
        // and 19 riders were puffed off its top at 80 - 107 degrees, the puff just begun: 15 fall loops. Only a pass the
        // check passes now, up to RobeTurnsAhead turns on (rail 1's turn is four of its puffs and a tenth of a second: its
        // robes come to the bottle a tenth later in the puffs' beat each turn, and for ten turns at a time none passes
        // clean). On the top through the scent the rider stands at the robe's middle, or RobeShift ahead of it (robeShiftWay
        // 1: in and out of the scent 0.15 s sooner) or behind it (-1: later), whichever clears the puffs.)
        const int RobeTurnsAhead = 6;
        const float RobeShift = .4f, RobeShiftFrom = 50f, RobeShiftTo = 125f;
        static readonly int[] RobeShifts = { 0, 1, -1 };
        int robeShiftWay, robeMisses;
        double robeTookAt;
        const float RobeRideMost = 40f;
        const int RobeMissMost = 5;
        bool robeNone;

        // Waiting for its robe or its scepter's calm: queued, not stuck (the runner's net, WayPilot.Queued).
        // Waiting for a robe pass it has picked (one bot a pass: a queue at the rail). r13-s31: 3 of 4 wardrobe rescues were
        // such waits ("wait_pick"), moved on by the net after its 40 s of queue: the runner holds the net up to RobePickHold.
        public bool RobeWaitingPick => leap != null && leap == robeLeap && robeK >= 0 && !robeOn && !robeTop;
        public bool HandQueued => leap != null && ((leap == robeLeap && !robeOn && !robeTop) || (leap == scepterLeap && !scepterGoing));
        // On a way by the hands (a robe, a scepter, a wheel, a gate): the planner's own wait (PawnRushBotRunner.StageTrust).
        public bool InHands => leap != null && leap.Hand != 0;

        // Another bot's on its way to take robe k of the rail at about `pass`.
        bool RobeClaimed(int rail, int k, double pass)
        {
            int key = section * 64 + rail * 16 + k;
            if (!ClaimHolds(robeClaims, key, k, pass)) return false;
            // (round 15, r13-s31 / s33: the riders' queue at the rails is the wardrobe's limit - one rider a clean pass. Two
            // may claim a pass now; whether two fit on a robe's top is for the sweeps to show (-botRobeOne: one, as before).)
            return RobeOne || ClaimHolds(robeClaims2, key, k, pass);
        }

        bool ClaimHolds(System.Collections.Generic.Dictionary<int, WayPilot> claims, int key, int k, double pass)
        {
            if (!claims.TryGetValue(key, out var who) || who == this || who == null) return false;
            return who.leap != null && who.leap == who.robeLeap && who.robeK == k && !who.robeOn && System.Math.Abs(who.robePass - pass) < 1.0;
        }

        // (-botRobeRiskLate: the risk only after RobePickMost s at the rail and before two misses; off by default while the
        // r21-mr27 - mr30 ablations run, to be read in its own A/B)
        static readonly bool RobeRiskLate = System.Array.IndexOf(BotPlayConfig.Args, "-botRobeRiskLate") >= 0;
        static readonly bool RobeWaitAll = System.Array.IndexOf(BotPlayConfig.Args, "-botRobeWaitAll") >= 0;
        const double RobePickMost = 25.0;
        public int RobeSqueezes;
        static readonly bool RobeOne = System.Array.IndexOf(BotPlayConfig.Args, "-botRobeOne") >= 0;
        static readonly System.Collections.Generic.Dictionary<int, WayPilot> robeClaims2 = new System.Collections.Generic.Dictionary<int, WayPilot>();
        // (s7 12-19: from the link's node, 7.1 m out, the chest's reach - 0.53 m - never met a face 6.5 m out: no take in 420 s,
        // and the bots edging in were pushed off by the robes, way_miss swept. Back here between robes; in to RobeReach, walking
        // in so the pawn faces the face, as one comes)
        const float RobeWait = 7.25f, RobeReach = 6.75f;
        int robeK = -1;
        Vector3 robeSpotAt;
        bool robeOn, robeTop, robeTried;
        Leap robeLeap;

        // (r13-mr21: 7 of 10 wardrobe rescues were bots on "예복 기다리기" with no way line for 30 s - a pick far off, or
        // none at all? Every 15 s of waiting: what it waits for, and how many others hold a claim on its rail.)
        double robeWaitLogAt;
        void RobeWaitLine(int rail, double now)
        {
            if (robeOn || robeTop) { robeWaitLogAt = 0; return; }
            if (robeWaitLogAt <= 0) { robeWaitLogAt = now + 15.0; return; }
            if (now < robeWaitLogAt) return;
            robeWaitLogAt = now + 15.0;
            int claims = 0;
            foreach (var kv in robeClaims) if (kv.Value != null && kv.Value != this && kv.Key / 64 == section && (kv.Key % 64) / 16 == rail) claims++;
            world.Line("way_robe")?.S("bot", name).I("sec", section).I("rail", rail).S("what", robeK < 0 ? "wait_none" : "wait_pick")
                 .F("in_s", robeK >= 0 ? (float)(robePass - now) : -1f, "0.#").I("claims", claims).I("misses", robeMisses)
                 .F("sta", stamina, "0.##").F("d", Flat(feet - robeSpotAt).magnitude, "0.#").End();
        }

        bool Robe(ref PawnInput input, RagdollPawn pawn, double T, WayMap.Hand x)
        {
            var l = leap;
            if (robeLeap != l)
            {
                robeLeap = l;
                robeK = -1;
                robeOn = robeTop = robeTried = false;
                robeMisses = 0;
                robeWaitLogAt = 0;
                robeNone = false;
                robeRetry = 0;
                world.Line("way_robe")?.S("bot", name).I("sec", section).I("link", l.Link).S("what", "start").V("pos", feet).End();
            }
            var rr = map.RobeRailOf(x);
            if (rr == null || rr.Frame == null) { Cancel("no_robe_rail"); return false; }
            int rail = rr.Rail, seed = rr.Seed;
            double now = ObstacleClock.Now, rate = 360.0 / R.RailTurn[rail];
            double cz = R.RailZ(rail), low = R.RestY(rail), high = R.RestY(rail + 1);
            var q = rr.Frame.InverseTransformPoint(feet);
            var mid = rr.World(0, q.y, cz);
            var outward = Flat(feet - mid);
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : rr.Frame.forward;
            float radius = Flat(feet - mid).magnitude;

            // up: over
            if (pawn.Grounded && Mathf.Abs(q.y - (float)high) < .7f && q.z > cz + 3.0)
            {
                RobesDone++;
                Lands++;
                robeK = -1;
                robeOn = robeTop = false;
                world.Line("way_land")?.S("bot", name).I("sec", section).S("why", "robe").S("how", "walk").B("ok", true).S("to", "floor").V("pos", feet).End();
                Settle(T);
                return false;
            }
            // on its face: up it - or, over the upper tongue still on it, off
            if ((pawn.Climbing || pawn.ToppingOut) && robeOn && !pawn.ToppingOut && q.y > high - .3)
            {
                double own = R.Wrap(rr.Sense * Mathf.Atan2(q.x, (float)cz - q.z) * Mathf.Rad2Deg, 360);
                if (own >= RobeDropFrom && own <= RobeOffTo)
                {
                    if (!robeTop)
                    {
                        robeTop = true;
                        world.Line("way_robe")?.S("bot", name).I("sec", section).I("rail", rail).I("robe", robeK).S("what", "drop").F("angle", (float)own, "0").V("pos", feet).End();
                    }
                    Intent = "예복에서 내리기";
                    input.grab = false;
                    input.move = outward;
                    input.aim = outward;
                    return true;
                }
            }
            if (pawn.Climbing || pawn.ToppingOut)
            {
                if (!robeOn)
                {
                    robeOn = true;
                    robeTookAt = T;
                    RobeTakes++;
                    world.Line("way_robe")?.S("bot", name).I("sec", section).I("rail", rail).I("robe", robeK).S("what", "took")
                         .F("angle", robeK >= 0 ? (float)R.RobeAngle(rail, robeK, now) : -1f, "0").F("sta", stamina, "0.##").V("pos", feet).End();
                }
                Intent = "예복 타고 오르기";
                input.grab = true;
                input.move = pawn.ToppingOut ? -outward * .3f : -outward;
                input.aim = -outward;
                if (!pawn.ToppingOut && T >= lungeAt && stamina > .3f) { input.jump = true; lungeAt = T + .8 + .2 * rng.NextDouble(); }
                return true;
            }
            // on its top: ride, then off outward over the upper tongue
            if (robeK >= 0 && q.y > low + 2.2)
            {
                double a = R.RobeAngle(rail, robeK, now);
                if (!robeTop && pawn.Grounded)
                {
                    robeTop = true;
                    RobeTops++;
                    world.Line("way_robe")?.S("bot", name).I("sec", section).I("rail", rail).I("robe", robeK).S("what", "top").F("angle", (float)a, "0").V("pos", feet).End();
                }
                if (a >= RobeOffFrom && a <= RobeOffTo || !pawn.Grounded && robeTop && a > 150)
                {
                    Intent = "예복에서 내리기";
                    input.move = outward;
                    input.aim = outward;
                    return true;
                }
                Intent = "예복 타고 가기";
                var centre = rr.World(R.RailPointX(rail, a), R.Hem(rail, a) + R.RobeTall, R.RailPointZ(rail, a));
                double ua = R.Wrap(a, 360);
                if (robeShiftWay != 0 && ua >= RobeShiftFrom && ua <= RobeShiftTo)
                {
                    // (along the way it goes: ahead of the middle or behind it all the way through the bottle's scent)
                    float rad = (float)ua * Mathf.Deg2Rad;
                    var along = rr.Frame.TransformDirection(new Vector3(rr.Sense * Mathf.Cos(rad), 0f, Mathf.Sin(rad))).normalized;
                    centre += along * (robeShiftWay * RobeShift);
                }
                var to = Flat(centre - feet);
                input.move = to.magnitude > .15f ? to.normalized * Mathf.Min(1f, to.magnitude * 1.5f) : Vector3.zero;
                input.aim = -outward;
                if (robeOn && T - robeTookAt > RobeRideMost) { Cancel("robe_ride"); return false; }
                return true;
            }
            if (!pawn.Grounded) return true;   // (a hop, a stumble: as it was)
            // down on the lower floor after a take: off it (or never on it)
            if (robeOn || robeTop)
            {
                Missed("robe_off");
                robeMisses++;
                robeOn = robeTop = robeTried = false;
                robeK = -1;
            }
            // (given up after RobeMissMost takes and tries gone wrong, or RobeTries: waiting turns ahead for a robe that
            // clears the puffs is no failure)
            if (robeMisses >= RobeMissMost || T - l.Since > RobeTries) { robeK = -1; Cancel("no_robe"); return false; }

            // the spot (on the side the robes come from) and the robe to take; a robe is in front of it when its middle is on
            // the spot's own line from the rail's middle
            float sx = -rr.Sense * RobeSide;
            var spot = rr.World(sx, q.y, cz - Mathf.Sqrt(RobeWait * RobeWait - sx * sx));
            spot.y = l.Take.y;
            double at = R.Wrap(rr.Sense * Mathf.Atan2(sx, Mathf.Sqrt(RobeWait * RobeWait - sx * sx)) * Mathf.Rad2Deg, 360);
            float toSpot = Flat(spot - feet).magnitude;
            robeSpotAt = spot;
            if (robeK >= 0 && now > robePass + RobePast / rate + .1)
            {
                // (gone by - in time, not in angle: a pass picked turns ahead goes by the spot unwanted first)
                if (robeTried) robeMisses++;
                if (robeTried)
                    world.Line("way_robe")?.S("bot", name).I("sec", section).I("rail", rail).I("robe", robeK).S("what", "miss")
                         .F("r", radius, "0.##").F("face", Vector3.Dot(Flat(pawn.Facing).normalized, -outward), "0.##").F("sta", stamina, "0.##").End();
                robeK = -1;
                robeTried = false;
            }
            if (robeK < 0 && now >= robeRetry)
            {
                // the first pass of a hanging robe, this turn or up to RobeTurnsAhead later, whose way past the bottle misses
                // its puffs - the rider on its top at its middle, or RobeShift back or forward of it all the way past - and
                // that nobody else is taking. None: wait, and look again in a second (mr15 12-19: of 19 riders of rail 1 on
                // passes a puff overlapped by 0.16 s and more, all 19 were puffed off - the least overlap was no help).
                double ready = toSpot / WayMap.RunTop + RobeMargin + (stamina < .55f ? (.55f - stamina) * 8f : 0f), best = double.MaxValue;
                double shift = RobeShift / R.RailRadius * Mathf.Rad2Deg / rate;
                // (r20-s53: with four claims on its rail the first free pass was 102 s off - it stood there until the net moved it
                // on. A person in a queue that long squeezes onto a robe with the others: past RobePickMost s, a claimed pass
                // nearer is taken too - and (r21-s55: picks 101 s off with one claim: the puffs, not the queue) one whose way
                // past the bottle a puff may catch. -botRobeWaitAll: as before)
                bool squeezed = false;
                for (int pass = 0; pass < 2; pass++)
                {
                    bool honor = pass == 0;
                    // (r21-mr27: taken as soon as the best clean pass was far, the risky passes came every 2 s, each a puff and a
                    // fall - fall loops. Only after it has stood RobePickMost s at the rail, and not after two misses)
                    if (!honor && (RobeWaitAll || best <= RobePickMost || (RobeRiskLate && (now - l.Since < RobePickMost || robeMisses >= 2)))) break;
                    double before = best;
                    int keptK = robeK, keptWay = robeShiftWay;
                    if (!honor) best = RobePickMost;
                    for (int k = 0; k < R.RobeCount; k++)
                    {
                        if (R.RobeEmpty(rail, k, seed)) continue;
                        double wait = R.Wrap(at - R.RobeAngle(rail, k, now), 360) / rate;
                        while (wait < ready) wait += R.RailTurn[rail];
                        for (int n = 0; n <= RobeTurnsAhead && wait < best; n++, wait += R.RailTurn[rail])
                        {
                            if (honor && RobeClaimed(rail, k, now + wait)) continue;
                            double tin = R.RobeIntoSpray(rail, k, rr.Sense, now + wait, out double leaves);
                            int way = 2;
                            foreach (int w in RobeShifts)
                                if (!R.SpraysWithin(rail, rr.Sense, tin - w * shift - RobeSprayMargin, leaves - w * shift + RobeSprayMargin)) { way = w; break; }
                            if (way == 2 && honor) continue;
                            if (way == 2) way = 0;   // (past RobePickMost: a person takes the risk of a puff)
                            best = wait;
                            robeK = k;
                            robeShiftWay = way;
                            break;
                        }
                    }
                    if (!honor && robeK == keptK && best >= RobePickMost) { best = before; robeShiftWay = keptWay; }
                    else if (!honor) { RobeSqueezes++; squeezed = true; }
                }
                if (robeK >= 0)
                {
                    robePass = now + best;
                    int key = section * 64 + rail * 16 + robeK;
                    if (!RobeOne && ClaimHolds(robeClaims, key, robeK, robePass)) robeClaims2[key] = this;
                    else robeClaims[key] = this;
                    world.Line("way_robe")?.S("bot", name).I("sec", section).I("rail", rail).I("robe", robeK).S("what", "pick")
                         .F("in_s", (float)best, "0.#").I("shift", robeShiftWay).B("squeezed", squeezed).End();
                }
                else
                {
                    robeRetry = now + 1.0;
                    if (!robeNone)
                        world.Line("way_robe")?.S("bot", name).I("sec", section).I("rail", rail).S("what", "none").I("turns", RobeTurnsAhead + 1).End();
                }
                robeNone = robeK < 0;
            }
            RobeWaitLine(rail, now);
            if (robeK < 0)
            {
                Intent = "예복 기다리기";
                var away = mid + Flat(spot - mid) * ((RobeWait + RobeBack) / RobeWait);
                away.y = spot.y;
                if (Flat(away - feet).magnitude > .2f) GoTo(ref input, away, WayMap.RunTop, false);
                else input.move = Vector3.zero;
                input.aim = -outward;
                input.grab = false;
                WaitSeconds += Time.deltaTime;
                return true;
            }
            double coming = R.Wrap(at - R.RobeAngle(rail, robeK, now), 360);
            // (its own pass, not one of the turns before it)
            bool front = (coming < RobeLead || 360 - coming < RobePast) && System.Math.Abs(now - robePass) < 2.0;
            if (front && toSpot < .9f && stamina > .45f)
            {
                Intent = "예복 잡기";
                robeTried = true;
                input.grab = true;
                input.move = radius > RobeReach ? -outward : -outward * .25f;
                input.aim = -outward;
                return true;
            }
            Intent = "예복 기다리기";
            // (its robe far off yet: out of the way of whoever's comes sooner)
            if (robePass - now > RobeStepIn && !front)
            {
                var back = mid + Flat(spot - mid) * ((RobeWait + RobeBack) / RobeWait);
                back.y = spot.y;
                spot = back;
                toSpot = Flat(spot - feet).magnitude;
            }
            if (toSpot > .2f) GoTo(ref input, spot, WayMap.RunTop, false);
            else input.move = Vector3.zero;
            input.aim = -outward;
            input.grab = false;
            WaitSeconds += Time.deltaTime;
            return true;
        }
    }
}
