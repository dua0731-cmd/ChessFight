using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // The bots' way of moving, taken from JY's play record (2026-12-14, human_ref/MOVE_FIT_SPEC.md), behind -botGait
    // (world.Gait set; numbers in BotGait). Off: nothing here runs and no draw is taken from rng or mrng.
    //  A  GaitSprint: on plain travel the sprint key is held while the stamina is above a low floor, for every bot; it
    //     saves nothing for later (JY: the key held 43 % of moving on the ground, stamina .12 on the canal).
    //  B  GaitDive: a practised bot travels by diving on the plain stages - a jump and a dive in the air (about two in
    //     three) or a dive from the ground, again once it is up, at a rate by stage (JY: 18 a minute, a gap of about
    //     1.6 s). DiveHop's tests of the floor, the lane and the hazards, the slide lengthened for a dive from a jump; in
    //     the lock and on the dyke only while the slide ends short of the next gate's or arm's waiting line.
    //  C  in Canal: the geyser test takes the people-fit's margin (kind geyser) as time, so a practised bot goes through
    //     a window that is not quite open instead of standing (GaitGeyserLead).
    public sealed partial class SmartBot
    {
        System.Random grng;                  // the gait's own draws (a stream of its own, so the switch off draws nothing)
        double gaitNext = -1, gaitJumpAt = -1;
        Vector3 gaitDir;
        bool gaitResting;
        int gaitPractised = -1;              // -1 not yet known, 0 no, 1 yes
        public int GaitDives { get; private set; }
        public int GaitAirDives { get; private set; }
        // Why a due travel dive did not go (counts of tries), for smart_summary's gait_no.
        const int GaitNoBody = 0, GaitNoRhythm = 1, GaitNoStamina = 2, GaitNoSlow = 3, GaitNoGround = 4, GaitNoAim = 5, GaitNoFloor = 6,
                  GaitNoOpponent = 7, GaitNoLane = 8, GaitNoHazard = 9, GaitNoAirLost = 10, GaitDone = 11, GaitDueFrames = 12, GaitReached = 13;
        static readonly string[] GaitNoNames = { "body", "rhythm", "stamina", "slow", "ground", "aim", "floor", "opponent", "lane", "hazard",
                                                 "air_lost", "done", "due_frames", "reached_frames" };
        // [stage, cause]: tries a due dive did not go, by why; due_frames: frames due on the active path; reached_frames:
        // those that got as far as GaitDive (the rest went to a dodge, a social act or an aimed dive first).
        readonly int[,] gaitNo = new int[24, 14];

        bool GaitIsDue => world.Gait != null && world.Gait.Dive && gaitJumpAt < 0 && gaitNext >= 0 && T >= gaitNext && GaitPractised();

        void GaitDue(GardenStage stage)
        {
            // (section 10 gap_up: the gap to the next travel dive starts once the bot is up again after its dive)
            if (gaitUpGap >= 0 && !Pawn.Diving && T - divedAt > .25) { gaitNext = T + gaitUpGap; gaitUpGap = -1; }
            if (GaitIsDue && world.Gait.Rate(stage) > 0f) gaitNo[(int)stage, GaitDueFrames]++;
        }

        public void GaitSummary(BotPlayLog l)
        {
            if (l == null || world.Gait == null) return;
            var sb = new System.Text.StringBuilder("{");
            bool first = true;
            for (int s = 0; s < gaitNo.GetLength(0); s++)
            {
                bool any = false;
                for (int i = 0; i < gaitNo.GetLength(1); i++) any |= gaitNo[s, i] > 0;
                if (!any) continue;
                sb.Append(first ? "" : ",").Append('"').Append(((GardenStage)s).ToString()).Append("\":{");
                first = false;
                for (int i = 0; i < gaitNo.GetLength(1); i++) sb.Append(i > 0 ? "," : "").Append('"').Append(GaitNoNames[i]).Append("\":").Append(gaitNo[s, i]);
                sb.Append('}');
            }
            var tk = new System.Text.StringBuilder("{");
            for (int i = 0; i < tackleNo.Length; i++) tk.Append(i > 0 ? "," : "").Append('"').Append(TackleNoNames[i]).Append("\":").Append(tackleNo[i]);
            l.B("gait_practised", GaitPractised()).I("gait_dives", GaitDives).I("gait_air", GaitAirDives).Raw("gait_no", sb.Append('}').ToString())
             .Raw("gait_tackle_no", tk.Append('}').ToString()).I("gait_grudge_holds", gaitGrudgeHolds).I("gait_cross_blocks", gaitCrossBlocks);
        }

        bool GaitPractised()
        {
            if (gaitPractised < 0)
            {
                var people = world.People;
                gaitPractised = people != null && people.PractisedShare(basePSet ? baseP.Skill : P.Skill) >= world.Gait["practised_from"] ? 1 : 0;
            }
            return gaitPractised == 1;
        }

        System.Random GRng => grng ?? (grng = BotPersona.Hashed(Index * 7919 + Slot, Team, Slot, 7u));

        // A: plain travel (not a precise command - the canal's walk is plain under the switch - and nothing under way).
        void GaitSprint(ref Cmd c, GardenStage stage)
        {
            var gait = world.Gait;
            if (gait == null || !gait.Sprint) return;
            bool canalWalk = (stage == GardenStage.Canal || stage == GardenStage.Ramp) && c.Intent == "분수 길 걷기";
            if ((c.Precise && !canalWalk) || c.Jump || c.Speed <= 0f || c.Dir.sqrMagnitude > .001f) return;
            if ((hop != null && hop.Committed) || drumPhase >= 2 || gateGoing >= 0 || robotGoing >= 0 || Riding != null) return;
            if (gait["sprint_obstacles"] <= 0f && !GaitSprintHere(stage)) return;
            float s = Pawn.Stamina;
            float back = canalWalk && gait["sprint_back_canal"] > 0f && !GaitPractised() ? gait["sprint_back_canal"] : gait["sprint_back"];
            if (gaitResting && s > gait["sprint_floor"] + back) gaitResting = false;
            if (!gaitResting && (s <= gait["sprint_floor"] || Pawn.Exhausted)) gaitResting = true;
            if (gaitResting) return;
            c.Sprint = true;
            c.Speed = Mathf.Max(c.Speed, SprintSpeed);
        }

        // Round 2 (spec section 6): no sprint on the drums and the boats, on a run-up to them (the quay's edge, a landing
        // by the water) or in the last metres before a gate's or an arm's waiting line. Sprinting bots reached those lines
        // together, waited in a bunch and knocked each other over (NEW dyke 11.0 -> 15.9 s); their jumps' run-ups were
        // timed for the walk (stuck lines at the drums and boats 83 -> 112). Round 2 build 2: nor from the lock's last gate
        // to the arms (sprint_lock_exit) or on the east landing if sprint_east = 0.
        bool GaitSprintHere(GardenStage stage)
        {
            var gait = world.Gait;
            switch (stage)
            {
                case GardenStage.Drums:
                case GardenStage.Boats: return false;
                case GardenStage.Quay: return pL.z < GardenModel.QuayEdgeZ - gait["sprint_quay"];
                case GardenStage.WestLanding:
                case GardenStage.EastLanding:
                    if (stage == GardenStage.EastLanding && gait["sprint_east"] <= 0f) return false;
                    return !WaterWithin(gait["sprint_water"]);
                case GardenStage.Dyke:
                    foreach (var r in g.Robots)
                        if (pL.x > r.X - RobotBand - .2f) return pL.x - (r.X + RobotBand + .95f) > gait["sprint_hold_gap"];
                    return true;
                case GardenStage.Lock:
                    foreach (var gate in g.Gates)
                        if (gate.Z > pL.z + .45f) return (gate.Z - 1.7f) - pL.z > gait["sprint_hold_gap"];
                    // past the last gate: the walk to the first arm. Sprinting it moved the bots' arrival in the arms'
                    // cycle (the gates set it): NEW bots waited a whole sweep more (gait_n3 15.3 s, part A off 11.9 s).
                    // A practised bot that crosses the arms by a dive needs no such timing: it sprints on.
                    return gait["sprint_lock_exit"] > 0f || (gait["cross"] > 0f && GaitPractised());
                default: return true;
            }
        }

        // C: how far ahead a geyser counts as up (warn lead, s) and how far ahead its next jet is looked for (s; a double,
        // as Canal() had it).
        void GaitGeyserLead(out float lead, out double ahead)
        {
            lead = .45f;
            ahead = .35;
            var gait = world.Gait;
            if (gait == null || !gait.GeyserMargin || world.People == null) return;
            float m = P.Margin + gait["geyser_shift"];
            lead = Mathf.Max(0f, .45f + m);
            ahead = System.Math.Max(0.0, .35 + m);
        }

        // B: a travel dive (or the jump before one, then the dive in the air).
        bool GaitDive(GardenStage stage, out PawnInput input)
        {
            input = default;
            var gait = world.Gait;
            if (gait == null || !GaitPractised()) return false;
            if (gaitCrossKey != null && !gaitCrossDived && GaitCrossDue(stage, ref input)) return true;
            // (round 4, 1b: no travel dive inside a committed crossing, from its commit to its dive or its give-up)
            if (gait["cross_clean"] > 0f && gaitCrossKey != null && !gaitCrossDived) return false;
            // (round 4, step 2: a travel dive does not cut into a social act under way)
            // (section 9 A8: soc_free 2 - only while the act's target is within aimed-dive range, 3.1 m)
            if (gait["soc_free"] > 0f && act != Act.None && gaitJumpAt < 0
                && (gait["soc_free"] < 2f || (target != null && Flat(target.Local - pL).magnitude <= 3.1f))) return false;
            if (!gait.Dive) return false;
            if (gaitJumpAt >= 0)
            {
                double since = T - gaitJumpAt;
                if (Pawn.State != PawnState.Active || since > .9 || (Pawn.Grounded && since > .3))
                {
                    gaitJumpAt = -1;
                    gaitNo[(int)stage, GaitNoAirLost]++;
                    gaitNext = T + gait["retry"];
                    return false;
                }
                var wj = g.WDir(gaitDir);
                wj.y = 0f;
                input.move = wj.normalized;
                input.sprint = true;
                if (since >= gait["air_delay"] && !Pawn.Grounded)
                {
                    // (section 11 gate_pre: the in-air press tests the gate with the jump's own slide before it is booked)
                    if (gait["gate_pre"] > 0f && !GaitGateSafe(gaitDir, gait["air_len"]))
                    {
                        gaitJumpAt = -1;
                        gaitNo[(int)stage, GaitNoHazard]++;
                        gaitNext = T + gait["retry"];
                        return true;
                    }
                    input.shove = true;
                    GaitDived(stage, true);
                }
                else Intent = "점프 후 다이빙";
                return true;
            }
            if (gait["tackle"] > 0f && GaitTackle(stage, out input)) return true;
            input = default;
            float rate = gait.Rate(stage);
            if (rate <= 0f) return false;
            if (gaitNext < 0) { gaitNext = T + GaitGap(rate); return false; }
            if (T < gaitNext) return false;
            gaitNo[(int)stage, GaitReached]++;
            // (build 20, grudge_aim: a person with a grudge aims the dive that comes due at its target when it is within
            // aimed range and in front, and holds its dives a moment while closing in - r6_q5's quicker travel dives cost
            // revenge .81 -> .55 of off)
            if (gait["grudge_aim"] > 0f && !GaitCrossBlock())
            {
                var gt = GaitGrudge();
                float gd = gt != null ? Flat(gt.Local - pL).magnitude : float.MaxValue;
                if (gd <= 3.1f && GaitGrudgeDive(stage, gt, gd, out input)) return true;
                input = default;
                if (gd > 3.1f && gd <= 5f)
                {
                    if (gaitGrudgeHoldAt < 0) gaitGrudgeHoldAt = T;
                    if (T - gaitGrudgeHoldAt < 1.0) { gaitGrudgeHolds++; gaitNext = T + gait["retry"]; return false; }
                }
                else gaitGrudgeHoldAt = -1;
            }
            var v = Flat(vL);
            int no = !Pawn.Grounded || Pawn.State != PawnState.Active || Pawn.Grabbing || Pawn.BeingHeld
                     || (gait["dive_game_cd"] > 0f && Pawn.Climbing)
                     || (gait["dive_skill"] > 0f && Pawn.SkillRunning) ? GaitNoBody
                // (build 19 travel_rhythm: only the last dive + 1 s and the game's own cooldown, not the social dives')
                : T < GaitTravelReady() ? GaitNoRhythm
                : (Pawn.Exhausted && gait["dive_exhausted"] <= 0f) || Pawn.Stamina < gait["dive_floor"] ? GaitNoStamina
                : v.magnitude < gait["min_speed"] ? GaitNoSlow
                : !GaitGround(stage) ? GaitNoGround : -1;
            var dir = v.sqrMagnitude > .01f ? v.normalized : Vector3.forward;
            var toGoal = Flat(LastGoal - pL);
            if (no < 0 && toGoal.sqrMagnitude > .25f && Vector3.Dot(dir, toGoal.normalized) < gait["goal_dot"]) no = GaitNoAim;
            bool air = false;
            if (no < 0)
            {
                air = GRng.NextDouble() < gait["air_share"] || T < gameDiveReadyAt;   // (build 23 getup_wait 2: a jump while the cooldown runs)
                no = GaitSlide(stage, dir, air ? gait["air_len"] : gait["ground_len"]);
                if (no < 0 && gait["dive_mate_clear"] > 0f && GaitMateInPath(dir, air ? gait["air_len"] : gait["ground_len"])) no = GaitNoOpponent;
                if (no < 0 && !GaitGateSafe(dir, air ? gait["air_len"] : gait["ground_len"])) no = GaitNoHazard;   // (build 21)
            }
            if (no >= 0) { gaitNo[(int)stage, no]++; gaitNext = T + gait["retry"]; return false; }
            var w = g.WDir(dir);
            w.y = 0f;
            input.move = w.normalized;
            input.sprint = true;
            if (air)
            {
                input.jump = true;
                jumpReadyAt = T + .45;
                gaitJumpAt = T;
                gaitDir = dir;
                Intent = "점프 후 다이빙";
                return true;
            }
            input.shove = true;
            GaitDived(stage, false);
            return true;
        }

        void GaitDived(GardenStage stage, bool air, bool cross = false, SmartBot victim = null, string whyOver = null)
        {
            ownDive = true;
            if (victim != null) victim.gaitDivedOnT = T;
            // (round 3 step 4: tap_up < 1 taps to get up only that share of the time; JY pressed after 2 of 39)
            tapUp = world.Gait["tap_up"] >= 1f || GRng.NextDouble() < world.Gait["tap_up"];
            divedAt = T;
            diveAt = victim;
            // (round 4, step 2: soc_free keeps the gait's 1 s rhythm off the social layer's aimed dives)
            if (world.Gait["soc_free"] > 0f) gaitCooldown = T + 1.0; else diveCooldown = T + 1.0;
            gaitPressAt = T;
            gaitJumpAt = -1;
            double gap = GaitGap(world.Gait.Rate(stage));
            if (world.Gait["gap_up"] > 0f) { gaitUpGap = gap; gaitNext = T + 30.0; }   // (section 10: set again at the get-up)
            else gaitNext = T + gap;
            GaitDives++;
            GaitTackleSnap();
            gaitNo[(int)stage, GaitDone]++;
            if (air) GaitAirDives++;
            Intent = cross ? "다이빙으로 건너기" : air ? "점프해서 다이빙으로 가기" : "다이빙으로 가기";
            // (section 10: a tackle at a social act's own target is logged under the act's reason)
            string why = whyOver ?? (victim == null ? "travel" : act != Act.None && target == victim && actWhy != null ? actWhy : "travel_aim");
            world.Line("bot_dive")?.S("bot", Name).S("victim", victim?.Name).S("stage", Stage.ToString()).S("why", why).B("air", air)
                 .B("cross", cross).F("stamina", Pawn.Stamina, "0.##").B("exhausted", Pawn.Exhausted).End();
        }

        // ---- Step 4, tackling (MOVE_FIT_SPEC section 7 step 5, section 9 B; check_1215/diagnosis_landings.md B1). JY dives
        // at someone 7.1 times a minute and takes 42 % of his chances; the bots 2.35 and 11 %: Dive() wants water behind
        // the victim and the travel dive never aims. tackle > 0: a practised bot moving on a plain stage dives at an
        // opponent up, not waiting and moving (tackle_vmin), within tackle_range m and |dy| < .6, within .8 m or tackle_cone
        // deg of its velocity; west landing only away from the drums (x <= -27), east landing not by the water; not on the
        // drums, the dyke or the boats. Rolled once per victim each tackle_reroll s with p = tackle_p0 + tackle_p1 x
        // Aggression; at most twice at one victim in 30 s. Aimed as Dive() aims; the floor, hazard, lane and teammate tests
        // on the aimed direction; the victim claimed; the gait's 1 s rhythm, so tackles chain.
        readonly System.Collections.Generic.Dictionary<SmartBot, double> gaitTackleRoll = new System.Collections.Generic.Dictionary<SmartBot, double>();

        // (build 17: why a tackle chance went without a dive - counts for smart_summary's gait_tackle_no; a chance is a
        // frame with a victim in the zone and no pending turn)
        static readonly string[] TackleNoNames = { "chance", "body", "busy", "rhythm", "stamina", "rolled", "roll_no", "floor",
            "hazard", "mate", "water", "turn", "claim", "go" };
        readonly int[] tackleNo = new int[14];
        // (section 10) the frame of the last tackle test; the start of the bot's last dive; its last frame down; gap_up's gap
        double gaitTackleT = -1, gaitDiveStartT = -9, gaitLastDownT = -9, gaitUpGap = -1;
        bool gaitDivingSeen;

        // (build 17, tackle_first: the tackle test before Dodge and the social acts - with before_social 0 a held social act
        // otherwise kept GaitDive, and the tackle in it, from most frames near an opponent)
        bool GaitTackleFirst(GardenStage stage, out PawnInput input)
        {
            input = default;
            var gait = world.Gait;
            if (gait == null || gait["tackle"] <= 0f || gait["tackle_first"] <= 0f || !GaitPractised() || !gait.Dive) return false;
            if (gaitCrossKey != null || gaitJumpAt >= 0) return false;
            return GaitTackle(stage, out input);
        }

        readonly System.Collections.Generic.List<(float d, SmartBot o)> gaitTackleCands = new System.Collections.Generic.List<(float d, SmartBot o)>();

        bool GaitTackle(GardenStage stage, out PawnInput input)
        {
            input = default;
            var gait = world.Gait;
            switch (stage)
            {
                case GardenStage.Plaza: case GardenStage.Canal: case GardenStage.Ramp: case GardenStage.WestLanding:
                case GardenStage.EastLanding: case GardenStage.Lock: case GardenStage.Quay: case GardenStage.GateYard: break;
                default: return false;
            }
            // (section 10: one test a frame - GaitTackleFirst and GaitDive both call it; the counts are frames)
            if (T == gaitTackleT) return false;
            gaitTackleT = T;
            bool waitOk = gait["tackle_wait"] > 0f;
            bool air = gait["tackle_air"] > 0f && !Pawn.Grounded;
            var v = Flat(vL);
            if (v.magnitude < gait["min_speed"] && !waitOk && !air) return false;
            // (section 10 tackle_wait: a slow or standing bot measures its cone from where it faces)
            var vdir = v.magnitude >= .5f ? v.normalized : Flat(g.LDir(Pawn.Facing));
            if (vdir.sqrMagnitude < 1e-4f) return false;
            vdir.Normalize();
            float range = gait["tackle_range"], cone = Mathf.Cos(gait["tackle_cone"] * Mathf.Deg2Rad), tw = gait["tackle_water"];
            float pile = gait["tackle_pile"], gm = gait["tackle_gate_m"];
            // (section 11 tackle_fallback: every victim that passes, nearest first; without it only the nearest)
            bool fallback = gait["tackle_fallback"] > 0f;
            var cands = gaitTackleCands;
            cands.Clear();
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team == Team || o.Pawn == null || o.Pawn.State != PawnState.Active || o.Pawn.Diving) continue;
                if (!waitOk && (o.waitKey != null || Flat(o.LocalVel).magnitude < gait["tackle_vmin"])) continue;
                if (Mathf.Abs(o.Local.y - pL.y) >= .6f) continue;
                var rel = Flat(o.Local - pL);
                float d = rel.magnitude;
                if (d > range) continue;
                if (d >= .8f && Vector3.Dot(rel / Mathf.Max(d, .01f), vdir) < cone) continue;
                // (section 10 tackle_pile, section 11 fix_pile: no pile-ons on a victim just knocked down; the stages' tests)
                if (!GaitVictimOk(stage, o, d, true)) continue;
                if (GaitAimedNo(o, Vector3.zero, 0f)) continue;
                cands.Add((d, o));
            }
            if (cands.Count == 0) return false;
            cands.Sort((a, b) => a.d.CompareTo(b.d));
            if (!fallback) cands.RemoveRange(1, cands.Count - 1);
            var best = cands[0].o;
            float bestD = cands[0].d;
            tackleNo[0]++;
            if (Pawn.State != PawnState.Active || Pawn.Grabbing || Pawn.BeingHeld || Pawn.Climbing || Pawn.SkillRunning
                || (!Pawn.Grounded && !air)) { tackleNo[1]++; return false; }
            if (gaitCrossKey != null || (waitKey != null && !waitOk) || (hop != null && hop.Committed) || drumPhase >= 2 || gateGoing >= 0
                || robotGoing >= 0 || (gm > 0f && stage == GardenStage.Lock && GaitNearGate(pL, gm))) { tackleNo[2]++; return false; }
            // (section 10 tackle_rhythm: only the bot's last dive + 1 s and the game's own cooldown, not Dive()'s or SocialDive's)
            double ready = gait["tackle_rhythm"] > 0f ? System.Math.Max(gaitDiveStartT + 1.0, gameDiveReadyAt) : GaitCooldown();
            if (T < ready) { tackleNo[3]++; return false; }
            if ((Pawn.Exhausted && gait["dive_exhausted"] <= 0f) || Pawn.Stamina < gait["dive_floor"]) { tackleNo[4]++; return false; }
            Vector3 ad = vdir;
            float len = air ? gait["air_len"] : gait["ground_len"];
            int ci = -1;
            while (++ci < cands.Count)
            {
                best = cands[ci].o;
                bestD = cands[ci].d;
                var aim = Flat(best.Local + best.LocalVel * (bestD / 6f) - pL);
                ad = aim.sqrMagnitude > .01f ? aim.normalized : vdir;
                // (the tests come before the roll, so a roll is spent only on a dive that can go)
                if (!SlideOk(ad) || !Solid(pL + ad * (len * .75f), feetY) || !Solid(pL + ad * len, feetY)) { tackleNo[7]++; continue; }
                // (section 10 tackle_stop: the hazard and teammate tests reach to the victim plus the stop)
                float hl = gait["tackle_stop"] > 0f ? Mathf.Min(len, bestD + gait["tackle_stop"]) : len;
                // (build 19 tackle_bar_clear: the tackle's own clearance from the plaza's bars; below 0 - the travel dive's)
                if (!GaitHazard(stage, ad, hl, gait["tackle_bar_clear"]) || !GaitGateSafe(ad, len)) { tackleNo[8]++; continue; }
                if (gait["dive_mate_clear"] > 0f && GaitMateInPath(ad, hl)) { tackleNo[9]++; continue; }
                // (build 17, tackle_water: no tackle at a victim within that many m of a water edge - not a way to push people in)
                bool wet = false;
                if (tw > 0f)
                {
                    float feet = best.Local.y - HipHeight;
                    for (int k = 0; k < 8 && !wet; k++)
                        if (!Solid(best.Local + Quaternion.AngleAxis(k * 45f, Vector3.up) * Vector3.forward * tw, feet)) wet = true;
                }
                if (wet) { tackleNo[10]++; continue; }
                // (section 10: the turn path is gone - without keys KeysFacing is always true; with keys a bot facing away waits)
                if (!KeysFacing(ad)) { tackleNo[11]++; continue; }
                if (gaitTackleRoll.TryGetValue(best, out var rolled) && T - rolled < gait["tackle_reroll"]) { tackleNo[5]++; continue; }
                break;
            }
            if (ci >= cands.Count) return false;
            gaitTackleRoll[best] = T;
            if (GRng.NextDouble() >= gait["tackle_p0"] + gait["tackle_p1"] * P.Aggression) { tackleNo[6]++; return false; }
            if (!world.Claim(this, best, T, T + 1.5)) { tackleNo[12]++; return false; }
            tackleNo[13]++;
            divesAt[best] = divesAt.TryGetValue(best, out var had) && T - had.since < 30.0 ? (had.n + 1, had.since) : (1, T);
            var w = g.WDir(ad);
            w.y = 0f;
            input.move = w.normalized;
            input.sprint = true;
            input.shove = true;
            GaitDived(stage, air, false, best);
            Intent = "달려드는 상대에게 다이빙";
            return true;
        }

        // (build 19, cross_giveup_run) Clearing a gate's swing after a give-up: to gaitClearZ, at most 2 s.
        double gaitClearUntil = -1;
        float gaitClearZ;
        bool gaitClearFwd;

        bool GaitClearing(out Cmd c)
        {
            c = default;
            if (gaitClearUntil < 0) return false;
            if (T > gaitClearUntil || (gaitClearFwd ? pL.z >= gaitClearZ : pL.z <= gaitClearZ)) { gaitClearUntil = -1; return false; }
            c = Walk(new Vector3(pL.x, GardenModel.Upper, gaitClearZ), true, gaitClearFwd ? "수문 밑 지나가기" : "수문 밑에서 물러서기");
            c.Speed = SprintSpeed;
            c.Precise = true;
            return true;
        }

        // (build 19) In another gate's swing: within .9 m of its plane (the gate being committed to left out - its waiting
        // point is .9 m short of it).
        bool GaitInSwing(GardenModel.Gate but)
        {
            foreach (var gate in g.Gates) if (gate != but && Mathf.Abs(pL.z - gate.Z) < .9f) return true;
            return false;
        }

        // (build 21, gate_safe_dive) False: a dive from here along dir, len m, starts or ends within gate_safe_dive m of a gate's
        // plane (or crosses it) on the lock while that gate does not stay up for gate_safe_s. r6_q8: 14 of 14 gate hits at
        // gate 0, after dives that left the bot down in the swing.
        bool GaitGateSafe(Vector3 dir, float len)
        {
            var gait = world.Gait;
            if (gait == null || gait["gate_safe_dive"] <= 0f || g == null || !GaitPractised()) return true;
            var st = g.StageAt(pL);
            if (st != GardenStage.Lock && st != GardenStage.EastLanding) return true;
            float m = gait["gate_safe_dive"], z1 = pL.z + dir.z * len;
            float lo = Mathf.Min(pL.z, z1) - m, hi = Mathf.Max(pL.z, z1) + m;
            if (gait["gate_safe_time"] > 0f)
            {
                // (section 11 step 2: only the times the slide and the get-up spend within m of a gate's plane, at the
                // slide's own speed - the band test refused any slide whose band met a gate going low: Lock dives 17 -> 10)
                double ts = len / Mathf.Max(.5f, gait["gate_slide_v"]);
                foreach (var gate in g.Gates)
                {
                    if (gate.Z < lo || gate.Z > hi) continue;
                    // (build 23 gate_away: a gate the slide moves away from)
                    if (gait["gate_away"] > 0f && (gate.Z - pL.z) * (z1 - pL.z) <= 0f) continue;
                    for (double t = T; t <= T + gait["gate_safe_s"]; t += .05)
                    {
                        float zt = pL.z + (z1 - pL.z) * Mathf.Clamp01((float)((t - T) / ts));
                        if (Mathf.Abs(zt - gate.Z) < m && gate.Lift(t) < .9f) return false;
                    }
                }
                return true;
            }
            foreach (var gate in g.Gates)
            {
                if (gate.Z < lo || gate.Z > hi) continue;
                for (double t = T; t <= T + gait["gate_safe_s"]; t += .1) if (gate.Lift(t) < .9f) return false;
            }
            return true;
        }

        // (build 21, cross_block) A crossing or a go is pending: nothing else starts.
        bool GaitCrossBlock()
        {
            var gait = world.Gait;
            return gait != null && gait["cross_block"] > 0f && GaitPractised()
                && ((gaitCrossKey != null && !gaitCrossDived) || gateGoing >= 0 || robotGoing >= 0);
        }

        // (build 21) Every press of the dive button but the crossing dive's goes through here: gate_safe_dive.
        double gaitCrossDiveT = -9;
        PawnInput GaitGateGuard(PawnInput input)
        {
            if (!input.shove || input.grab || gaitCrossDiveT == T || world.Gait == null || world.Gait["gate_safe_dive"] <= 0f || Pawn == null) return input;
            var d = g.LDir(input.move);
            d.y = 0f;
            if (d.sqrMagnitude < .01f) d = Flat(g.LDir(Pawn.Facing));
            if (d.sqrMagnitude < .0001f) return input;
            if (GaitGateSafe(d.normalized, world.Gait["ground_len"])) return input;
            input.shove = false;
            world.Line("gait_gate_nodive")?.S("bot", Name).S("intent", Intent).F("z", pL.z, "0.##").End();
            return input;
        }

        // ---- Section 11 (MOVE_FIT_SPEC.md section 11)
        double gaitKnockedAt = -9, gaitDivedOnT = -9, gaitGetUpT = -9, gaitGetUpWait;
        bool gaitUpSeen = true, gaitDownOwn, gaitBlockOn;
        int gaitGrudgeHolds, gaitCrossBlocks;

        // A down spell's start and end: a knock-down is a spell its own dive did not begin (fix_pile); a get-up from its own
        // dive draws the next travel dive's wait (getup_wait).
        void GaitUpDown(bool up)
        {
            if (!up && gaitUpSeen) gaitDownOwn = ownDive;
            if (!up && !gaitDownOwn) gaitKnockedAt = T;   // (the spell's last frame: "got up from a knock-down s ago")
            if (up && !gaitUpSeen && gaitDownOwn && world.Gait != null && world.Gait["getup_wait"] > 0f)
            {
                gaitGetUpT = T;
                gaitGetUpWait = GaitJyToPress();
            }
            gaitUpSeen = up;
        }

        // JY's get-up-to-first-press times (jy_seat, 87 cycles on the plain stages; the first press is a jump 66 % of the
        // time): the 5th, 15th .. 95th percentiles, drawn between them.
        static readonly float[] JyToPress = { 0f, .051f, .104f, .202f, .348f, .446f, .656f, .944f, 1.595f, 2.74f };
        double GaitJyToPress()
        {
            double q = GRng.NextDouble() * 100.0;
            if (q <= 5.0) return JyToPress[0];
            if (q >= 95.0) return JyToPress[9];
            double f = (q - 5.0) / 10.0;
            int i = (int)f;
            return JyToPress[i] + (JyToPress[i + 1] - JyToPress[i]) * (f - i);
        }

        // When the next travel (or grudge) dive may go: after a get-up from its own dive, JY's wait (getup_wait); else the
        // last dive + 1 s (travel_rhythm); always the game's own cooldown.
        double GaitTravelReady()
        {
            var gait = world.Gait;
            if (gait["getup_wait"] > 0f && gaitGetUpT > gaitDiveStartT)
                return System.Math.Max(gaitGetUpT + gaitGetUpWait, gameDiveReadyAt - (gait["getup_wait"] >= 2f ? gait["air_delay"] : 0f));
            return gait["travel_rhythm"] > 0f ? System.Math.Max(gaitDiveStartT + 1.0, gameDiveReadyAt) : GaitCooldown();
        }

        // Every aimed dive (Dive(), the social dives, the grudge dive) asks this before it books anything: the gate along
        // dir (gate_pre, len > 0), the pile (pile_any) and the queue at READY (ready_nodive).
        bool GaitAimedNo(SmartBot o, Vector3 dir, float len)
        {
            var gait = world.Gait;
            if (gait == null || !GaitPractised()) return false;
            if (len > 0f && gait["gate_pre"] > 0f && !GaitGateSafe(dir, len)) return true;
            if (gait["gate_pre"] >= 2f && Pawn != null && (Pawn.Grabbing || Pawn.SkillRunning)) return true;   // (build 23)
            float vc = gait["victim_cross"];
            if (vc > 0f && (o.gaitCrossKey != null || o.gateGoing >= 0 || o.robotGoing >= 0
                || (o.Stage == GardenStage.Lock && GaitNearGate(o.Local, vc)))) return true;   // (build 23)
            float pa = gait["pile_any"];
            if (pa > 0f && (o.Pawn == null || o.Pawn.State != PawnState.Active || T - o.gaitDivedOnT < pa)) return true;
            float rr = gait["ready_nodive"];
            if (rr > 0f && o.Stage == GardenStage.WestLanding && Flat(o.Local - new Vector3(-26.6f, o.Local.y, 2.5f)).magnitude < rr
                && (o.waitKey != null || o.gaitDrumHeld || Flat(o.LocalVel).magnitude < .5f)) return true;
            return false;
        }

        // The tackle's per-victim tests, shared with the grudge dive (grudge_filter): the stages (the dyke too for a grudge),
        // 2 dives in 30 s, the pile, the west and east tests, tackle_water and tackle_gate_m.
        bool GaitVictimOk(GardenStage stage, SmartBot o, float d, bool tackle = false)
        {
            var gait = world.Gait;
            switch (stage)
            {
                case GardenStage.Plaza: case GardenStage.Canal: case GardenStage.Ramp: case GardenStage.WestLanding:
                case GardenStage.EastLanding: case GardenStage.Lock: case GardenStage.Quay: case GardenStage.GateYard: break;
                case GardenStage.Dyke: if (tackle) return false; break;
                default: return false;
            }
            float pile = gait["tackle_pile"], gm = gait["tackle_gate_m"], tw = gait["tackle_water"];
            if (pile > 0f && (gait["fix_pile"] > 0f ? T - o.gaitKnockedAt < pile : T - o.gaitLastDownT < pile)) return false;
            if (stage == GardenStage.WestLanding && o.Local.x > -27f) return false;
            if (stage == GardenStage.EastLanding && NearWater(o)) return false;
            if (gm > 0f && stage == GardenStage.Lock && GaitNearGate(o.Local, gm)) return false;
            if (divesAt.TryGetValue(o, out var past) && T - past.since < 30.0 && past.n >= 2) return false;
            if (!tackle && tw > 0f)
            {
                float feet = o.Local.y - HipHeight;
                for (int k = 0; k < 8; k++)
                    if (!Solid(o.Local + Quaternion.AngleAxis(k * 45f, Vector3.up) * Vector3.forward * tw, feet)) return false;
            }
            return true;
        }

        // cross_block: one line a spell.
        void GaitBlockLog(bool on)
        {
            if (on && !gaitBlockOn)
            {
                gaitCrossBlocks++;
                world.Line("gait_cross_block")?.S("bot", Name).S("at", gaitCrossKey ?? (gateGoing >= 0 ? "gate:" + gateGoing : "robot:" + robotGoing)).End();
            }
            gaitBlockOn = on;
        }

        // (build 20, grudge_aim) The one it holds a grudge against: a running revenge or rescue hunt's target, or a revenge
        // roll that went and is still open.
        double gaitGrudgeHoldAt = -1;

        SmartBot GaitGrudge()
        {
            if (act == Act.Hunt && target != null && (actWhy == "revenge" || actWhy == "rescue")) return target;
            if (revengeOn != null && revengeWanted && T < revengeUntil) return revengeOn;
            return null;
        }

        // The due travel dive aimed at the grudge's target: up, in front (within .8 m or 60 deg of its way), the slide's
        // floor, hazard and teammate tests to the target plus .6 m; claimed and counted as an aimed dive.
        bool GaitGrudgeDive(GardenStage stage, SmartBot tgt, float d, out PawnInput input)
        {
            input = default;
            var gait = world.Gait;
            if (tgt.Pawn == null || tgt.Pawn.State != PawnState.Active || tgt.Pawn.Diving || Mathf.Abs(tgt.Local.y - pL.y) >= .6f) return false;
            if (!Pawn.Grounded || Pawn.State != PawnState.Active || Pawn.Grabbing || Pawn.BeingHeld || Pawn.Climbing || Pawn.SkillRunning) return false;
            if (T < GaitTravelReady() || T < gameDiveReadyAt) return false;
            if ((Pawn.Exhausted && gait["dive_exhausted"] <= 0f) || Pawn.Stamina < gait["dive_floor"]) return false;
            if (gait["grudge_filter"] > 0f && !GaitVictimOk(stage, tgt, d)) return false;   // (section 11)
            if (GaitAimedNo(tgt, Vector3.zero, 0f)) return false;
            var v = Flat(vL);
            var vdir = v.magnitude >= .5f ? v.normalized : Flat(g.LDir(Pawn.Facing));
            if (vdir.sqrMagnitude < 1e-4f) return false;
            vdir.Normalize();
            var rel = Flat(tgt.Local - pL);
            if (d >= .8f && Vector3.Dot(rel / Mathf.Max(d, .01f), vdir) < .5f) return false;
            var aim = Flat(tgt.Local + tgt.LocalVel * (d / 6f) - pL);
            var ad = aim.sqrMagnitude > .01f ? aim.normalized : vdir;
            float len = gait["ground_len"], hl = Mathf.Min(len, d + .6f);
            // (section 11 grudge_filter: on the dyke the hazard test covers the whole slide)
            if (gait["grudge_filter"] > 0f && stage == GardenStage.Dyke) hl = len;
            if (!SlideOk(ad) || !Solid(pL + ad * (len * .75f), feetY) || !Solid(pL + ad * len, feetY)) return false;
            if (!GaitHazard(stage, ad, hl) || (gait["dive_mate_clear"] > 0f && GaitMateInPath(ad, hl)) || !KeysFacing(ad)) return false;
            if (!GaitGateSafe(ad, len)) return false;   // (build 21)
            if (!world.Claim(this, tgt, T, T + 1.5)) return false;
            divesAt[tgt] = divesAt.TryGetValue(tgt, out var had) && T - had.since < 30.0 ? (had.n + 1, had.since) : (1, T);
            tgt.gaitDivedOnT = T;
            var w = g.WDir(ad);
            w.y = 0f;
            input.move = w.normalized;
            input.sprint = true;
            input.shove = true;
            gaitGrudgeHoldAt = -1;
            GaitDived(stage, false, false, tgt, act == Act.Hunt && target == tgt && actWhy != null ? actWhy : "revenge");
            Intent = "원한 있는 상대에게 다이빙";
            return true;
        }

        // (section 10) Within m short of a lock gate's plane, or in its swing (.9 m past it).
        bool GaitNearGate(Vector3 at, float m)
        {
            foreach (var gate in g.Gates)
                if (gate.Z > at.z - .9f && gate.Z - at.z < m) return true;
            return false;
        }

        // (section 10 landings) On the west landing, away from the drum queue: farther than drum_zone + 1 m from its ready spot.
        bool GaitFarFromReady(Vector3 at) => Flat(at - new Vector3(-26.6f, at.y, 2.5f)).magnitude
            > (world.Gait["west_ready_m"] > 0f ? world.Gait["west_ready_m"] : world.Gait["drum_zone"] + 1f);   // (section 11 west_ready_m)

        // (section 10 cross_nodash) No dash skill near a timed crossing or inside one.
        bool GaitNoDash() => world.Gait != null && world.Gait["cross_nodash"] > 0f
            && (gaitCrossKey != null || gateGoing >= 0 || robotGoing >= 0
                || Stage == GardenStage.EastLanding || Stage == GardenStage.Lock || Stage == GardenStage.Dyke);

        // (section 10, dyke_wall 2) Between pillars 2 and 3 behind the dyke's north wall there is no way out on foot (gaps
        // .05 and .3 m, the pawn .52 m wide: r4_fn14 12000 W1 pressed 70 s on pillar 2). After 2 s in that strip: a jump
        // south over the wall, then a step north into the water (a respawn) if it is still there.
        double gaitPocketSince = -1, gaitPocketJumpAt = -1;
        bool gaitPocketWater;

        bool GaitDykePocket(out Cmd c)
        {
            c = default;
            if (world.Gait == null || world.Gait["dyke_wall"] < 2f) return false;
            if (!(pL.z > 30.3f && pL.x > 15.95f && pL.x < 27.15f)) { gaitPocketSince = gaitPocketJumpAt = -1; gaitPocketWater = false; return false; }
            if (gaitPocketSince < 0) gaitPocketSince = T;
            if (T - gaitPocketSince < 2.0) return false;
            if (gaitPocketJumpAt < 0)
            {
                gaitPocketJumpAt = T;
                world.Line("gait_pocket")?.S("bot", Name).S("try", "jump").F("x", pL.x, "0.#").F("z", pL.z, "0.#").End();
            }
            if (T - gaitPocketJumpAt < 1.2)
            {
                c = Walk(new Vector3(pL.x, GardenModel.Upper, pL.z - 3f), true, "벽 넘어 점프하기");
                c.Jump = T - gaitPocketJumpAt < .3;
                return true;
            }
            if (!gaitPocketWater)
            {
                gaitPocketWater = true;
                world.Line("gait_pocket")?.S("bot", Name).S("try", "water").F("x", pL.x, "0.#").F("z", pL.z, "0.#").End();
            }
            c = Walk(new Vector3(pL.x, GardenModel.Upper, pL.z + 4f), false, "물로 내려가기");
            return true;
        }

        // (section 10 revenge_log) Why a go roll for a payback never started: what held it back the last time it was looked
        // at inside its window, logged once as the window closes (soc_revenge_lost).
        double gaitRevLogged = -9;
        string gaitRevBlock;
        bool gaitRevStarted;

        void GaitRevengeWatch()
        {
            if (revengeOn == null || !revengeWanted) return;
            if (T < revengeUntil)
            {
                if (act == Act.Hunt && actWhy == "revenge" && target == revengeOn) gaitRevStarted = true;   // (section 11)
                if (act != Act.None) gaitRevBlock = "act:" + actWhy;
                else if (T >= revengeFrom) gaitRevBlock = RevengeBlock() + "@" + Stage;
                else if (gaitRevBlock == null) gaitRevBlock = "before@" + Stage;
                return;
            }
            if (gaitRevLogged == revengeFrom) return;
            gaitRevLogged = revengeFrom;
            world.Line("soc_revenge_lost")?.S("bot", Name).S("on", revengeOn.Name).S("why", gaitRevBlock ?? "none")
                 .S("stage", Stage.ToString()).F("kept", (float)(revengeUntil - lastHurtAt), "0.#").B("started", gaitRevStarted).End();
            gaitRevBlock = null;
            gaitRevStarted = false;
        }

        string RevengeBlock()
        {
            switch (Stage)
            {
                case GardenStage.Plaza: case GardenStage.Canal: case GardenStage.Ramp: case GardenStage.WestLanding:
                case GardenStage.EastLanding: case GardenStage.Quay: case GardenStage.GateYard: break;
                default: return "stage";
            }
            if (Riding != null) return "riding";
            if (hop != null && hop.Committed) return "hop";
            if (drumPhase >= 2) return "drum";
            if (gateGoing >= 0 || robotGoing >= 0) return "crossing";
            if (Flat(pL - g.L(RouteTarget)).magnitude > 17.5f) return "route";
            if (world.Gait["drum_held_nosocial"] > 0f && gaitDrumHeld) return "drum_held";
            if (Stage == GardenStage.Quay && waitKey != null && P.Social != "hunter") return "quay_queue";
            if (!Pawn.Grounded) return "air";
            if (!(T >= socialRest || RevengeOpen)) return "rest";
            if (T < coolUntil) return "cool";
            if (T - respawnedAt <= 5.0) return "respawn";
            if (!(budget > 4f || RevengeOpen)) return "budget";
            if (socialSinceStage >= 40f) return "stage_budget";
            if (Pawn.Exhausted) return "exhausted";
            if (GardenOut >= 0f) return "out";
            return "free";
        }
        // ---- Round 2, part 4: a crossing by a dive at the dyke's arms and the lock's gates (practised bots, cross = 1).
        // The bot's own window test (robotGoing / gateGoing) with the dive's crossing time in place of the walk's: from
        // here, a run at its speed to the dive point (cross_at m before the band or the panel), then the dive's carry
        // (carry.dyke / carry.lock: m after .3 .6 1.0 1.5 s, measured from the travel dives of gait_f1); the obstacle clear
        // over the time the pawn is in the band or under the panel, plus the margin. Checked again at the dive point.
        string gaitCrossKey;
        bool gaitCrossDived;
        GardenModel.Robot gaitCrossRobot;
        GardenModel.Gate gaitCrossGate;

        bool GaitCrossing(string k) => gaitCrossKey != null && gaitCrossKey == k && !gaitCrossDived;

        // The distance a dive has carried t s after it starts.
        float GaitCarry(bool lockStage, double t)
        {
            var gait = world.Gait;
            string p = lockStage ? "carry.lock." : "carry.dyke.";
            double[] ts = { 0, .3, .6, 1.0, 1.5 };
            float[] ds = { 0f, gait[p + "1"], gait[p + "2"], gait[p + "3"], gait[p + "4"] };
            if (t >= 1.5) return ds[4] + (float)(t - 1.5) * gait["cross_after"];
            for (int i = 1; i < ts.Length; i++)
                if (t <= ts[i]) return Mathf.Lerp(ds[i - 1], ds[i], (float)((t - ts[i - 1]) / (ts[i] - ts[i - 1])));
            return ds[4];
        }

        // The time a dive needs to carry s m.
        double GaitCarryTime(bool lockStage, float s)
        {
            double lo = 0, hi = 4;
            for (int i = 0; i < 24; i++) { double mid = (lo + hi) * .5; if (GaitCarry(lockStage, mid) < s) lo = mid; else hi = mid; }
            return hi;
        }

        // From e m before the band (width w): run to the dive point, dive; clear over the time it is in the band.
        bool GaitCrossFits(bool lockStage, float e, float w, float vr, System.Func<double, bool> clearAt, float m, out double tRun, double lead = 0)
        {
            var gait = world.Gait;
            float at = gait[lockStage ? "cross_at.lock" : "cross_at.dyke"];
            float ed = Mathf.Min(e, at);
            double tIn, tOut;
            if (gait["cross_jump"] > 0f)
            {
                // (round 3 step 3: the run speed per stage, +cross_stand from standing; the dive may start inside the
                // gate zone (cross_at < 0), then the pawn is under it from the zone's edge on)
                float run = gait[lockStage ? "cross_run.lock" : "cross_run.dyke"];
                double stand = vr < 1f ? gait["cross_stand"] : 0.0;
                tRun = e > ed ? (e - ed) / run + stand : 0.0;
                if (ed < 0f)
                {
                    // (round 4, 1f: a wait before the run shifts the entry as well)
                    // (section 9 A2, cross_tin 2: the lead only while the pawn is still short of the zone - at every lock
                    // recheck it put the entry .18 s late)
                    float tinMode = gait["cross_tin"];
                    tIn = tinMode >= 2f ? T + (e > 0f ? lead + e / run + stand : 0.0)
                        : T + (tinMode >= 1f ? lead : 0.0) + (e > 0f ? e / run + stand : 0.0);
                    tOut = T + tRun + lead + GaitCarryTime(lockStage, Mathf.Max(0f, ed + w + gait["cross_past"]));
                }
                else
                {
                    tIn = T + tRun + lead + GaitCarryTime(lockStage, ed);
                    tOut = T + tRun + lead + GaitCarryTime(lockStage, ed + w + gait["cross_past"]);
                }
                for (double t = tIn - m; t <= tOut + m; t += .05) if (!clearAt(t)) return false;
                return true;
            }
            tRun = e > ed ? (e - ed) / Mathf.Max(vr, gait["cross_run"]) : 0.0;
            tIn = T + tRun + GaitCarryTime(lockStage, Mathf.Max(0f, ed));
            tOut = T + tRun + GaitCarryTime(lockStage, Mathf.Max(0f, ed) + w + gait["cross_past"]);
            for (double t = tIn - m; t <= tOut + m; t += .05) if (!clearAt(t)) return false;
            return true;
        }

        bool GaitCrossReady()
        {
            var gait = world.Gait;
            if (gait == null || gait["cross"] <= 0f || !GaitPractised()) return false;
            return Pawn.State == PawnState.Active && Pawn.Grounded && !Pawn.BeingHeld && !Pawn.Grabbing;
        }

        // Dyke(): before walking up to the waiting line. True: committed, c runs on to the dive point.
        bool GaitCrossDyke(GardenModel.Robot next, string k, float z, out Cmd c)
        {
            c = default;
            if (!GaitCrossReady()) return false;
            var gait = world.Gait;
            float e = pL.x - (next.X + RobotBand);
            if (e < gait["cross_min"] || e > gait["cross_look"]) return false;
            // (round 4, 1c: from the lock-exit corner, z under cross_dyke_zmin, the slide stops on the corner at x 27.2 inside
            // arm 0's band - 26 of 56 corner dives, all 10 round-3 arm hits; such a bot walks to the dyke line first)
            // (section 9 A7, cross_dyke_arm0: the corner is arm 0's only - from arm 1 on the gate cost beat 5 .6 s)
            if (pL.z < gait["cross_dyke_zmin"] && (gait["cross_dyke_arm0"] <= 0f || next.I == 0)) return false;
            float at = gait["cross_at.dyke"];
            // (section 9, cross_dyke_slide: 1c as section 8 wrote it - at arm 0, the dive point's z on the run from here to the
            // line, and the slide's end: the carry from the dive point, or the lock-exit corner's edge, x cross_corner_x, for a
            // dive started south of cross_corner_z. The commit is refused only when that end lies inside arm 0's band.)
            if (gait["cross_dyke_slide"] > 0f && next.I == 0)
            {
                float xd = next.X + RobotBand + at, xt = next.X - RobotBand - .6f;
                float f = pL.x - xt > .01f ? Mathf.Clamp01((pL.x - xd) / (pL.x - xt)) : 0f;
                float zd = pL.z + (z - pL.z) * f;
                float endX = xd - GaitCarry(false, 1.0);
                if (zd < gait["cross_corner_z"]) endX = Mathf.Max(endX, gait["cross_corner_x"]);
                if (endX > next.X - RobotBand && endX < next.X + RobotBand) return false;
            }
            // the slide stays out of the next arm's reach
            float end = pL.x - Mathf.Max(0f, e - at) - GaitCarry(false, 1.0);
            foreach (var r in g.Robots) if (r.X < next.X - .1f && end < r.X + RobotBand + gait["cross_room"]) return false;
            if (!GaitCrossFits(false, e, 2f * RobotBand, Mathf.Max(0f, -vL.x), t => !next.Danger(t, 6f), Margin(k), out double tRun)) return false;
            if (T + tRun < GaitCooldown()) return false;
            robotGoing = next.I;
            if (H.Idle) goAcross = Mathf.Clamp(pL.z, z - .6f, z + .6f);
            crossGoAt = T;
            GaitCrossCommit(k, next, null);
            c = Walk(new Vector3(next.X - RobotBand - .6f, GardenModel.Upper, z), true, "로봇 팔 밑 다이빙으로");
            c.Speed = SprintSpeed;
            c.Precise = true;
            return true;
        }

        // Lock(): before walking up to the waiting line.
        bool GaitCrossLock(GardenModel.Gate next, string k, float x, out Cmd c)
        {
            c = default;
            if (!GaitCrossReady()) return false;
            var gait = world.Gait;
            float e = (next.Z - .6f) - pL.z;
            // (build 19, cross_giveup_run: no commit to the next gate while this one's crossing is still pending or the pawn
            // stands in a gate's swing - Lock() moves on to the next gate .45 m before a plane, and the new commit replaced the
            // pending one there: r6_q0's gate hits at gate 0 right after a gate-1 commit)
            if (gait["cross_giveup_run"] > 0f && (gaitCrossKey != null || GaitInSwing(next))) return false;
            if (e < gait["cross_min"] || e > gait["cross_look"]) return false;
            float at = gait["cross_at.lock"];
            // (build 21 cross_close_m: from close in only - r6_q8's failed windows were committed 2-3 s out, from the east
            // landing, up to 6.65 m off the line; farther out the bot walks up to the waiting point and commits there)
            if (gait["cross_close_m"] > 0f && (Mathf.Max(0f, e - at) > gait["cross_close_m"] || Mathf.Abs(pL.x - x) > gait["cross_close_lat"])) return false;
            float end = pL.z + Mathf.Max(0f, e - at) + GaitCarry(true, 1.0);
            foreach (var gate in g.Gates) if (gate.Z > next.Z + .1f && end > gate.Z - .6f - gait["cross_room"]) return false;
            float lift = GaitCrossLift();
            if (!GaitCrossFits(true, e, 1.25f, Mathf.Max(0f, vL.z), t => next.Lift(t) >= lift, Margin(k), out double tRun)) return false;
            if (T + tRun < GaitCooldown()) return false;
            gateGoing = next.I;
            if (H.Idle) goAcross = Mathf.Clamp(pL.x, x - .6f, x + .6f);
            crossGoAt = T;
            GaitCrossCommit(k, null, next);
            c = Walk(new Vector3(x, GardenModel.Upper, next.Z + 1.3f), true, "수문 다이빙으로");
            c.Speed = SprintSpeed;
            c.Precise = true;
            return true;
        }

        void GaitCrossCommit(string k, GardenModel.Robot r, GardenModel.Gate gate)
        {
            gaitCrossKey = k;
            gaitCrossDived = false;
            gaitCrossJumpAt = -1;
            gaitCrossJumpLost = false;
            gaitCrossHoldAt = -1;
            gaitCrossHolding = false;
            gaitCrossRobot = r;
            gaitCrossGate = gate;
            Try(k);
            EndWait();
            world.Line("bot_go")?.S("bot", Name).S("at", k).F("margin", Margin(k), "0.##").S("how", "dive").End();
            NoteGo(k);
        }

        // At the dive point: dive, or (the window no longer fits) give the crossing up and wait as before.
        bool GaitCrossDue(GardenStage stage, ref PawnInput input)
        {
            var gait = world.Gait;
            bool lockStage = gaitCrossGate != null;
            bool going = lockStage ? gateGoing == gaitCrossGate.I : gaitCrossRobot != null && robotGoing == gaitCrossRobot.I;
            // (round 3, build 4: Lock() takes the next gate .45 m before this one's plane and clears gateGoing, so a dive
            // planned past the plane - cross_at.lock < 0 - was cancelled before its jump: 3.4 crossing dives a match
            // against 14.6. Under cross_jump the crossing holds until the pawn is cross_hold_past m past the plane.)
            if (!going && lockStage && gait["cross_jump"] > 0f && gateGoing < 0 && pL.z > gaitCrossGate.Z - 1f
                && pL.z < gaitCrossGate.Z + gait["cross_hold_past"]) going = true;
            if (!going)
            {
                // (build 12: a pending crossing dropped here is logged, so its end is seen)
                if (gait["cross_clean"] > 0f) world.Line("gait_cross_end")?.S("bot", Name).S("at", gaitCrossKey).S("why", "dropped").End();
                gaitCrossKey = null; gaitCrossJumpAt = -1; return false;
            }
            // (round 4, 1b: a lock crossing whose pawn is past the gate's plane is over - no give-up logged there)
            if (lockStage && gait["cross_clean"] > 0f && gaitCrossJumpAt < 0 && pL.z > gaitCrossGate.Z + .3f)
            {
                world.Line("gait_cross_end")?.S("bot", Name).S("at", gaitCrossKey).S("why", "past_plane").End();
                gateGoing = -1; gaitCrossKey = null; gaitCrossHolding = false;
                return false;
            }
            var dirC = lockStage ? Vector3.forward : Vector3.left;
            float e = lockStage ? (gaitCrossGate.Z - .6f) - pL.z : pL.x - (gaitCrossRobot.X + RobotBand);
            bool jumpMode = gait["cross_jump"] > 0f;
            float v = lockStage ? vL.z : -vL.x;
            float d = gait["cross_air_delay"];
            if (jumpMode && gaitCrossJumpAt >= 0)
            {
                // (round 3 step 3: in the air after the crossing's jump: the dive once the delay is over)
                double since = T - gaitCrossJumpAt;
                var wa = g.WDir(dirC);
                wa.y = 0f;
                input.move = wa.normalized;
                input.sprint = true;
                if (since >= d && !Pawn.Grounded && Pawn.State == PawnState.Active)
                {
                    input.shove = true;
                    gaitCrossDived = true; gaitCrossDiveT = T;
                    gaitCrossJumpAt = -1;
                    GaitDived(stage, true, true);
                    return true;
                }
                if (Pawn.State == PawnState.Active && since <= .6 && !(Pawn.Grounded && since > .1))
                {
                    Intent = "점프해서 다이빙으로 건너기";
                    return true;
                }
                gaitCrossJumpAt = -1;
                gaitCrossJumpLost = true;
                gaitNo[(int)stage, GaitNoAirLost]++;
                input = default;
            }
            if (gaitCrossHolding)
            {
                if (GaitCrossLater(lockStage, e, 0.0)) gaitCrossHolding = false;
                else if (GaitCrossHold(lockStage, e, ref input)) return true;
                else { GaitCrossGiveUp(lockStage); return false; }
            }
            bool jumpNow = jumpMode && !gaitCrossJumpLost && (lockStage || v >= gait["cross_jump_v"]);
            float lead = jumpNow ? Mathf.Max(v, 1f) * d : 0f;
            float atC = gait[lockStage ? "cross_at.lock" : "cross_at.dyke"];
            if (e > atC + lead + .05f) return false;
            // (section 9 A1: during the bot's own skill the game clears the press - the crossing waits it out)
            if (gait["dive_skill"] > 0f && Pawn.SkillRunning && Pawn.State == PawnState.Active) return false;
            bool body = Pawn.State == PawnState.Active && Pawn.Grounded;
            bool ok = body && T + (jumpNow ? d : 0f) >= GaitCooldown();
            if (ok)
            {
                float m = Margin(gaitCrossKey) * gait["cross_recheck"];
                var gate = gaitCrossGate;
                var robot = gaitCrossRobot;
                float lift = GaitCrossLift();
                float eD = jumpMode ? e - lead : Mathf.Max(0f, e);
                if (!lockStage && jumpMode) eD = Mathf.Max(0f, eD);
                float vr = jumpMode ? Mathf.Max(0f, v) : 0f;
                ok = lockStage
                    ? GaitCrossFits(true, eD, 1.25f, vr, t => gate.Lift(t) >= lift, m, out _, jumpNow ? d : 0.0)
                    : GaitCrossFits(false, eD, 2f * RobotBand, vr, t => !robot.Danger(t, 6f), m, out _, jumpNow ? d : 0.0);
                // (section 11 cross_next_check: the next gate at the press, over the measured p99 slide and the get-up -
                // the commit's 2.3 m carry was short for 7 of 129 gate-0 slides)
                if (ok && lockStage && gait["cross_next_check"] > 0f)
                {
                    GardenModel.Gate ng = null;
                    foreach (var gg in g.Gates) if (gg.Z > gate.Z + .1f && (ng == null || gg.Z < ng.Z)) ng = gg;
                    if (ng != null)
                    {
                        double t0 = T + (jumpNow ? d : 0.0);
                        float z0 = pL.z + (jumpNow ? lead : 0f), zE = z0 + gait["cross_slide_p99"];
                        double ts = gait["cross_slide_p99"] / Mathf.Max(.5f, gait["gate_slide_v"]);
                        float band = Mathf.Max(.9f, gait["gate_safe_dive"]);
                        for (double t = t0; t <= t0 + gait["gate_safe_s"] && ok; t += .05)
                        {
                            float zt = z0 + (zE - z0) * Mathf.Clamp01((float)((t - t0) / ts));
                            if (Mathf.Abs(zt - ng.Z) < band && ng.Lift(t) < .9f) ok = false;
                        }
                    }
                }
            }
            if (!ok && body && GaitCrossHold(lockStage, e, ref input)) { gaitCrossHolding = true; return true; }
            if (!ok) { GaitCrossGiveUp(lockStage); return false; }
            var w = g.WDir(dirC);
            w.y = 0f;
            input.move = w.normalized;
            input.sprint = true;
            if (jumpNow)
            {
                input.jump = true;
                jumpReadyAt = T + .45;
                gaitCrossJumpAt = T;
                Intent = "점프해서 다이빙으로 건너기";
                return true;
            }
            input.shove = true;
            gaitCrossDived = true; gaitCrossDiveT = T;
            GaitDived(stage, false, true);
            return true;
        }

        // From one dive to the next: an exponential spread round the stage's rate, never under gap_min.
        double GaitGap(float rate)
        {
            if (rate <= 0f) return 5.0;
            double mean = 60.0 / rate;
            return Mathf.Max(world.Gait["gap_min"], (float)(-System.Math.Log(1.0 - GRng.NextDouble() * .999) * mean));
        }

        // Where a travel dive may start (nothing under way, no wait, the stage's own ground rules).
        bool GaitGround(GardenStage stage)
        {
            if (Locked() || waitKey != null || Riding != null) return false;
            switch (stage)
            {
                case GardenStage.Plaza:
                    foreach (var bar in g.Bars) if (Flat(pL - bar.Pivot).magnitude < bar.Reach + world.Gait["plaza_bar_reach"]) return false;
                    return true;
                case GardenStage.Canal:
                case GardenStage.Ramp: return Intent != "분수 피하기" && Intent != "분수 기다리기";
                case GardenStage.WestLanding:
                    // (section 10 landings: away from the drum queue the slide's own floor tests decide)
                    if (world.Gait["landings"] > 0f) return GaitFarFromReady(pL);
                    // (round 3: its own number; 9 = none there - the drum queue, MOVE_FIT_SPEC section 7 step 1)
                    if (world.Gait["west_landing_water"] >= 9f) return false;
                    return !WaterWithin(world.Gait["west_landing_water"] > 0f ? world.Gait["west_landing_water"] : world.Gait["landing_water"]);
                case GardenStage.EastLanding: return world.Gait["landings"] > 0f || !WaterWithin(world.Gait["landing_water"]);
                case GardenStage.Lock:
                case GardenStage.Dyke: return true;
                case GardenStage.Quay: return pL.z < GardenModel.QuayEdgeZ - world.Gait["quay_edge"];
                case GardenStage.GateYard: return pL.z > GardenModel.YardZ + world.Gait["yard_in"];
                default: return false;
            }
        }

        // DiveHop's tests along a slide of len m: floor, no pawn in the lane, the stage's hazards. -1: it may go; else why not.
        int GaitSlide(GardenStage stage, Vector3 dir, float len)
        {
            if (!SlideOk(dir) || !Solid(pL + dir * (len * .75f), feetY) || !Solid(pL + dir * len, feetY)) return GaitNoFloor;
            if (OpponentNear(world.Gait["opp_radius"])) return GaitNoOpponent;
            if ((world.Gait["lane"] > 0f && !DiveLaneClear(dir, len, null)) || !KeysFacing(dir)) return GaitNoLane;
            return GaitHazard(stage, dir, len) ? -1 : GaitNoHazard;
        }

        bool GaitHazard(GardenStage stage, Vector3 dir, float len, float barClear = -1f)
        {
            var end = pL + dir * len;
            var gait = world.Gait;
            switch (stage)
            {
                case GardenStage.Canal:
                case GardenStage.Ramp:
                    // (round 3: no slide onto the west landing's queue; none past the corner's line)
                    if (g.StageAt(end) == GardenStage.WestLanding
                        && (gait["landings"] > 0f ? !GaitFarFromReady(end) : gait["west_landing_water"] >= 9f)) return false;
                    if (gait["b2_lines"] > 0f && end.x < gait["b2_corner_x"] && end.z < -13.5f) return false;
                    return GaitGeysersClear(end);
                case GardenStage.WestLanding:
                case GardenStage.EastLanding:
                    return HopSlide(dir) && g.StageAt(end) == stage
                        && (gait["landings"] <= 0f || stage != GardenStage.WestLanding || GaitFarFromReady(end));
                case GardenStage.Lock:
                    foreach (var gate in g.Gates)
                        if (gate.Z > pL.z + .45f) return end.z + .5f < gate.Z - gait["lock_line"];
                    return true;
                case GardenStage.Dyke:
                    foreach (var r in g.Robots)
                        if (pL.x > r.X - RobotBand - .2f) return end.x - .5f > r.X + RobotBand + gait["dyke_line"];
                    return true;
                case GardenStage.Plaza:
                    foreach (var bar in g.Bars) if (SegmentDistance(Flat(pL), Flat(end), Flat(bar.Pivot)) < bar.Reach + (barClear >= 0f ? barClear : gait["plaza_slide_clear"])) return false;
                    // (round 3: a slide into the canal's mouth meets its geysers too)
                    if (gait["b2_lines"] > 0f && end.z > -19.5f) return GaitGeysersClear(end);
                    return true;
                default: return true;
            }
        }

        // ---- Round 3, step 1 (MOVE_FIT_SPEC section 7; check_1215/diagnosis_regress.md): the drum queue. Under the switch
        // the field reaches the west landing bunched and the first drum's take-offs went in a crowd (NEW drum-1 failures a
        // go 14.4 % against 6.6 %). drum_meter > 0: with that many others within drum_zone m of its ready spot, a bot walks
        // to drum_hold m behind it (at least cp2_gap m from the west landing's checkpoint) and waits ("drum_meter"), released
        // nearest first. drum_abort > 0: a timed-out run-up on the landing more than drum_abort m short goes back instead of
        // jumping.
        bool GaitDrumMeter(Vector3 ready, out Cmd c)
        {
            c = default;
            var gait = world.Gait;
            if (gait == null || gait["drum_meter"] <= 0f) return false;
            if (gait["drum_queue"] > 0f) return GaitDrumQueue(out c);
            float zone = gait["drum_zone"];
            float mine = Flat(pL - ready).magnitude;
            bool held = waitKey == "drum_meter";
            if (mine <= zone) { if (held) EndWait(); return false; }
            int n = 0;
            foreach (var o in world.Bots)
                if (o != this && o.Pawn != null && Mathf.Abs(o.Local.y - ready.y) < 1.2f && Flat(o.Local - ready).magnitude < zone) n++;
            if (n < gait["drum_meter"])
            {
                if (!held) return false;
                foreach (var o in world.Bots)
                    if (o != this && o.waitKey == "drum_meter" && Flat(o.Local - ready).magnitude < mine - .05f) { n = int.MaxValue; break; }
                if (n != int.MaxValue) { EndWait(); return false; }
            }
            var hold = ready - drumDir * gait["drum_hold"];
            var cp = new Vector3(gait["cp2_x"], hold.y, gait["cp2_z"]);
            var d = Flat(hold - cp);
            if (d.magnitude < gait["cp2_gap"])
            {
                var perp = Vector3.Cross(Vector3.up, drumDir).normalized;
                float s = Vector3.Dot(d, perp) < 0f ? -1f : 1f;
                hold += perp * s * (gait["cp2_gap"] - d.magnitude + .1f);
            }
            Wait("drum_meter");
            c = Flat(hold - pL).magnitude > .35f ? Walk(hold, false, "드럼 줄 뒤에서 기다리기") : Hold(hold, "드럼 줄 뒤에서 기다리기");
            c.Precise = true;
            c.Stop = .1f;
            return true;
        }

        // ---- Round 4, step 1a (MOVE_FIT_SPEC section 8): the drum hold never held - drum_hold equalled drum_zone, so a
        // bot was let go on reaching the hold point (81 % over .35 m from it, a median 0 s stood). drum_queue > 0: where to
        // stand is kept apart from when to go. Held bots stand drum_hold m behind the ready spot (outside the counting
        // circle, side by side drum_slot m apart) and do not count each other; a bot is held while drum_meter or more others
        // are within drum_zone m of the ready spot, or while others are held already; the held go nearest first, one each
        // drum_release_gap s, and a bot let go counts as near the ready spot until it gets there.
        bool gaitDrumHeld;
        double gaitDrumGoAt = -1, gaitDrumHeldAt = -1, gaitDrumStoodAt = -1;
        int gaitDrumSlot;

        bool GaitDrumQueue(out Cmd c)
        {
            c = default;
            var gait = world.Gait;
            var ready = drumReady;
            float zone = gait["drum_zone"];
            float mine = Flat(pL - ready).magnitude;
            if (gaitDrumGoAt >= 0 && T - gaitDrumGoAt < 4.0 && !gaitDrumHeld) { if (mine <= zone) gaitDrumGoAt = -1; return false; }
            gaitDrumGoAt = -1;
            if (!gaitDrumHeld && mine <= zone) return false;
            int n = 0, heldNearer = 0, held = 0;
            double lastGo = -99;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null) continue;
                if (o.gaitDrumHeld) { held++; if (Flat(o.Local - ready).magnitude < mine - .05f) heldNearer++; continue; }
                bool coming = o.gaitDrumGoAt >= 0 && T - o.gaitDrumGoAt < 4.0;
                if (coming) lastGo = System.Math.Max(lastGo, o.gaitDrumGoAt);
                // (every other bot near the ready spot at its height counts, on drum 1 or lying as well: build 13's narrower
                // count let releases go with two or more others near the spot, 62 % against 30 %)
                bool waiting = Mathf.Abs(o.Local.y - ready.y) < 1.2f && Flat(o.Local - ready).magnitude < zone;
                if (coming || waiting) n++;
            }
            bool full = n >= gait["drum_meter"];
            if (!gaitDrumHeld)
            {
                if (!full && held == 0) return false;
                gaitDrumHeld = true;
                gaitDrumHeldAt = T;
                gaitDrumStoodAt = -1;
                // (build 12: the lowest side slot no held bot stands in)
                gaitDrumSlot = 0;
                for (bool taken = true; taken; )
                {
                    taken = false;
                    foreach (var o in world.Bots) if (o != this && o.gaitDrumHeld && o.gaitDrumSlot == gaitDrumSlot) { taken = true; gaitDrumSlot++; break; }
                }
            }
            else if (!full && heldNearer == 0 && T - lastGo >= gait["drum_release_gap"])
            {
                float stood = gaitDrumStoodAt >= 0 ? (float)(T - gaitDrumStoodAt) : 0f;
                int near = 0;
                foreach (var o in world.Bots)
                    if (o != this && o.Pawn != null && Flat(o.Local - ready).magnitude < 2.3f) near++;
                world.Line("gait_drum_go")?.S("bot", Name).F("held", (float)(T - gaitDrumHeldAt), "0.##").F("stood", stood, "0.##")
                     .F("from_ready", mine, "0.##").I("near", near).I("slot", gaitDrumSlot).F("v", Flat(vL).magnitude, "0.##").End();
                gaitDrumHeld = false;
                gaitDrumGoAt = T;
                EndWait();
                return false;
            }
            Wait("drum_meter");
            float back = Mathf.Max(gait["drum_hold"], zone + .8f);
            var perp = Vector3.Cross(Vector3.up, drumDir).normalized;
            // (build 13: side slots all on the side away from the ramp's top - garden +z - drum_slot m apart)
            float side = gaitDrumSlot * gait["drum_slot"] * (perp.z >= 0f ? 1f : -1f);
            var hold = ready - drumDir * back + perp * side;
            var cp = new Vector3(gait["cp2_x"], hold.y, gait["cp2_z"]);
            var d = Flat(hold - cp);
            if (d.magnitude < gait["cp2_gap"])
            {
                float s = Vector3.Dot(d, perp) < 0f ? -1f : 1f;
                hold += perp * s * (gait["cp2_gap"] - d.magnitude + .1f);
            }
            // (build 14: a held bot within .6 m of its place stands where it is - a Hold() at run speed to the exact point
            // kept the pushed crowd moving, a median 0 s stood at release)
            bool there = Flat(hold - pL).magnitude <= .6f;
            if (there && Flat(vL).magnitude < .6f) { if (gaitDrumStoodAt < 0) gaitDrumStoodAt = T; }
            else if (!there) gaitDrumStoodAt = -1;
            if (there)
            {
                c = Hold(pL, "드럼 줄 뒤에서 기다리기");
                c.Stop = .6f;
                return true;
            }
            c = Walk(hold, false, "드럼 줄 뒤에서 기다리기");
            c.Precise = true;
            c.Stop = .3f;
            return true;
        }

        // (section 9 A5, drum_fix: a held bot that goes down leaves the queue - lying nearer the ready spot it held back the
        // others' release, and its stood time survived - and a held bot starts no aimed dive at its neighbours)
        void GaitDrumDown()
        {
            GaitDrumLeave();
            gaitDrumStoodAt = -1;
        }

        // (section 9 A4, dyke_wall: a committed arm run with under .5 m of progress in 3 s - pinned against a wall - gives up)
        int gaitArmRunI = -1;
        double gaitArmRunAt, gaitArmRunSeen = -1;
        float gaitArmRunX;
        bool GaitArmRunStuck(int arm)
        {
            if (world.Gait == null || world.Gait["dyke_wall"] <= 0f) return false;
            bool fresh = gaitArmRunI != arm || T - gaitArmRunSeen > .3;   // (a new run, or the run broke off)
            gaitArmRunSeen = T;
            if (fresh) { gaitArmRunI = arm; gaitArmRunAt = T; gaitArmRunX = pL.x; return false; }
            if (T - gaitArmRunAt < 3.0) return false;
            if (gaitArmRunX - pL.x >= .5f) { gaitArmRunAt = T; gaitArmRunX = pL.x; return false; }
            world.Line("gait_arm_stuck")?.S("bot", Name).S("at", "robot:" + arm).F("x", pL.x, "0.##").F("z", pL.z, "0.##").End();
            robotGoing = -1;
            gaitArmRunI = -1;
            return true;
        }

        bool GaitDrumNoDive() => world.Gait != null && world.Gait["drum_fix"] > 0f && gaitDrumHeld;

        // A bot held in the drum queue that leaves the queue's place (knocked down, on a drum) is no longer held.
        void GaitDrumLeave()
        {
            if (!gaitDrumHeld) return;
            gaitDrumHeld = false;
            if (waitKey == "drum_meter") EndWait();
        }

        bool GaitDrumAbort(int on, float along, string k)
        {
            var gait = world.Gait;
            if (gait == null || gait["drum_abort"] <= 0f || on >= 0 || along >= -gait["drum_abort"]) return false;
            drumPhase = 0;
            NoteBackOff(k);
            world.Line("bot_back")?.S("bot", Name).S("at", k).S("why", "short_runup").F("along", along, "0.##").End();
            return true;
        }
        // ---- Round 3 (section 7, how it is measured): under the switch a tackle is credited (bot_tackle) only when the
        // victim was not in its own dive, and a travel dive that knocks over someone who was up when it started logs
        // gait_tackle (bot, victim, stage, same team).
        bool GaitVictimDiving(SmartBot v) => world.Gait != null && v.ownDive && T - v.divedAt < 1.0;

        double gaitTackleAt = -1;
        readonly System.Collections.Generic.List<SmartBot> gaitTackleUp = new System.Collections.Generic.List<SmartBot>();

        void GaitTackleSnap()
        {
            gaitTackleAt = T;
            gaitTackleUp.Clear();
            foreach (var o in world.Bots)
                if (o != this && o.Pawn != null && o.Pawn.State == PawnState.Active && Flat(o.Local - pL).magnitude < 6f) gaitTackleUp.Add(o);
        }

        void GaitWatchTackle()
        {
            if (world.Gait == null || gaitTackleAt < 0) return;
            if (T - gaitTackleAt > .8) { gaitTackleAt = -1; gaitTackleUp.Clear(); return; }
            for (int i = gaitTackleUp.Count - 1; i >= 0; i--)
            {
                var o = gaitTackleUp[i];
                if (o.Pawn == null || o.Pawn.State != PawnState.Ragdoll || Flat(o.Local - pL).magnitude > 1.8f) continue;
                gaitTackleUp.RemoveAt(i);
                if (o.ownDive && T - o.divedAt < 1.0) continue;
                world.Line("gait_tackle")?.S("bot", Name).S("victim", o.Name).S("stage", o.Stage.ToString()).B("same_team", o.Team == Team)
                     .F("since", (float)(T - gaitTackleAt), "0.##").End();
            }
        }
        bool GaitGeysersClear(Vector3 end)
        {
            var gait = world.Gait;
            int steps = Mathf.Max(1, Mathf.CeilToInt(gait["canal_horizon"] / .2f));
            foreach (var gy in g.Geysers)
            {
                if (SegmentDistance(Flat(pL), Flat(end), Flat(gy.Pos)) > gait["canal_clear"]) continue;
                for (int k = 0; k <= steps; k++) if (gy.Up(T + k * .2, gait["canal_lead"])) return false;
            }
            return true;
        }

        // Round 3 step 1, second cut: drum_space > 0 keeps the 1.2 s go spacing on the west landing with a queue behind.
        // With the queue held back by drum_meter, the "queue behind" was mostly bots in the next lanes at their ready
        // spots, so gos still came on each other's heels (r3_n1: take-offs with 3+ others within 1.5 m 37, off 13).
        // Third cut: drum_space is that spacing in seconds (the full 1.2 s drained a bunched queue too slowly: r3_p2's drum
        // waits 10.6 s a run against 3.95 off, and the waiting crowd was knocked down by aimed dives).
        bool GaitDrumSpace() => world.Gait != null && world.Gait["drum_space"] > 0f;

        double GaitDrumClear(int on) => on < 0 && GaitDrumSpace() ? world.Gait["drum_space"] : DrumClear;

        // ---- Round 3, step 2 (section 7; check_1215/diagnosis_beat2.md): beat 2's lines, every bot, b2_lines > 0.
        // The bots steered at the route's point 3.5 m ahead: the plaza leg turns west only at (-2, -15.5) and the corner
        // into the ramp is square at x -31, so they entered 3 m east of JY's line and ran past the corner (piece A 3.0 s,
        // C 3.9 s; JY 1.1 / 1.8). Entry: past geyser 0's south-west side; corner: round geyser 5 (-28, -14) on its west
        // side at x b2_corner_x + .7, then north. Every jet stays at least 1.45 m away.
        void GaitB2Plaza(Vector3 ahead, ref Cmd c)
        {
            var gait = world.Gait;
            if (gait == null || gait["b2_lines"] <= 0f) return;
            if (pL.z > -22.5f && Mathf.Abs(pL.x) < 3f && ahead.z > -20f)
            {
                c.Goal = new Vector3(-6f, pL.y, -16.6f);
                c.Intent = "수로 입구 안쪽 길로";
            }
        }

        void GaitB2Canal(ref Cmd c)
        {
            var gait = world.Gait;
            if (gait == null || gait["b2_lines"] <= 0f) return;
            if (pL.x > -6f && pL.z < -15.9f) { c.Goal = new Vector3(-8f, pL.y, -15.9f); return; }
            if (pL.z >= -12.5f || pL.x >= -24f) return;
            float turn = gait["b2_corner_x"] + .7f;
            if (pL.z > -13.6f && pL.x < -27.8f) c.Goal = new Vector3(Mathf.Min(pL.x, turn), pL.y, -10.5f);
            else if (pL.x > turn + .5f) c.Goal = new Vector3(turn, pL.y, -15.5f);
            else c.Goal = new Vector3(turn, pL.y, -10.5f);
        }
        // ---- Round 3, step 3 (section 7; check_1215/diagnosis_cross.md): crossings from a jump (practised, cross_jump > 0).
        // Every round-2 crossing dive started on the ground, most from standing at the waiting line (in the air: lock .31,
        // dyke .27; JY .71 / .73), and the run model planned 2.5 m/s for bots that sprint at 3.5 (124 dyke give-ups).
        // Now: the run speed per stage; the jump comes cross_air_delay s before the dive point at the bot's speed, the dive
        // in the air (dyke below cross_jump_v m/s: the ground dive as before); crossing bots wait cross_wait m back (dyke
        // 2.4: a run-up; lock .9: JY's walk in, the jump at the gate's plane while it is lifted cross_lift m or more).
        double gaitCrossJumpAt = -1;
        bool gaitCrossJumpLost;

        float GaitCrossLift() => world.Gait["cross_jump"] > 0f ? world.Gait["cross_lift"] : GateClear;

        float GaitHoldBack(bool lockStage, float back)
        {
            var gait = world.Gait;
            if (gait == null || gait["cross"] <= 0f || gait["cross_jump"] <= 0f || !GaitPractised()) return back;
            return gait[lockStage ? "cross_wait.lock" : "cross_wait.dyke"];
        }
        // ---- Round 3, build 5: a crossing that reaches its jump or dive point early stops there a moment (cross_hold s at
        // most, from the first hold of the crossing) instead of giving up. Committed from standing, bots ran faster than
        // the plan and found the arm still low at the jump point; 98 of r3_p3's 125 dyke give-ups committed again within
        // 3 s (a crossing broken off and run again). It holds while the run from standing and the ground dive, started up
        // to the hold's remaining time later, fit (cooldown over by then), and goes on once they fit from where it stands;
        // otherwise it gives up as before.
        double gaitCrossHoldAt = -1;
        bool gaitCrossHolding;

        void GaitCrossGiveUp(bool lockStage)
        {
            // (section 10 cross_giveup_run: the dive no longer fits - the plain run through the gate takes over; it backs off
            // only if the gate closes before it is under. Stopping there left it in the gate's path: 10 of r5_t4's 16 gate hits
            // came within 1 s of such a give-up.)
            // (build 19, cross_giveup_run: a give-up within 1.4 m of the gate's plane or past it - Lock() has usually moved on
            // to the next gate by then - first clears the gate's swing: on through, if the gate stays up for the run past
            // it, else back out. r6_q0: 10 of 19 gate hits within 1 s of a give-up, the bot standing at gate 0's plane.)
            if (lockStage && world.Gait["cross_giveup_run"] > 0f && gaitCrossGate != null && pL.z > gaitCrossGate.Z - 1.4f)
            {
                var gate = gaitCrossGate;
                // (build 20 tried the nearer way out instead: r6_q7 still 9 give-up hits .03-.3 s after it - the give-up comes
                // too late for any way out; kept as build 19 had it)
                float toFar = gate.Z + 1.0f - pL.z;
                bool fwd = gate.Lift(T) >= .9f && gate.Lift(T + Mathf.Max(0f, toFar) / 3.3f) >= .9f;
                // (section 11 giveup_side: past the plane - on; short of it - on only if the gate stays up the whole walk at
                // the bot's own speed; a give-up walked back through the plane before)
                if (world.Gait["giveup_side"] > 0f)
                {
                    if (pL.z >= gate.Z) fwd = true;
                    else
                    {
                        float sp = Mathf.Max(1.5f, Flat(vL).magnitude);
                        fwd = true;
                        for (double t = T; t <= T + Mathf.Max(0f, toFar) / sp && fwd; t += .05) if (gate.Lift(t) < .9f) fwd = false;
                    }
                }
                gaitClearZ = fwd ? gate.Z + 1.0f : gate.Z - 1.5f;
                gaitClearFwd = fwd;
                gaitClearUntil = T + 2.0;
                if (gateGoing == gate.I) gateGoing = -1;
                world.Line("bot_back")?.S("bot", Name).S("at", gaitCrossKey).S("why", fwd ? "dive_window_on" : "dive_window_out").End();
                gaitCrossKey = null;
                gaitCrossHolding = false;
                return;
            }
            if (lockStage && world.Gait["cross_giveup_run"] > 0f && gaitCrossGate != null && gateGoing == gaitCrossGate.I)
            {
                world.Line("bot_back")?.S("bot", Name).S("at", gaitCrossKey).S("why", "dive_window_run").End();
                gaitCrossKey = null;
                gaitCrossHolding = false;
                return;
            }
            if (lockStage) gateGoing = -1; else robotGoing = -1;
            if (lockStage && world.Gait["cross_clean"] > 0f && pL.z > gaitCrossGate.Z)
            {
                // (round 4, 1b: past the gate's plane there is nothing to go back from)
                world.Line("gait_cross_end")?.S("bot", Name).S("at", gaitCrossKey).S("why", "past_plane").End();
                gaitCrossKey = null;
                gaitCrossHolding = false;
                return;
            }
            world.Line("bot_back")?.S("bot", Name).S("at", gaitCrossKey).S("why", "dive_window")
                 .F("held", gaitCrossHoldAt >= 0 ? (float)(T - gaitCrossHoldAt) : 0f, "0.##").End();
            gaitCrossKey = null;
            gaitCrossHolding = false;
        }

        // The run from standing (vr 0) and the dive, started wait s from now, fit the window.
        bool GaitCrossLater(bool lockStage, float e, double wait)
        {
            if (T + wait < GaitCooldown()) return false;
            float m = Margin(gaitCrossKey) * world.Gait["cross_recheck"];
            var gate = gaitCrossGate;
            var robot = gaitCrossRobot;
            float lift = GaitCrossLift();
            return lockStage
                ? GaitCrossFits(true, e, 1.25f, 0f, t => gate.Lift(t) >= lift, m, out _, wait)
                : GaitCrossFits(false, e, 2f * RobotBand, 0f, t => !robot.Danger(t, 6f), m, out _, wait);
        }

        bool GaitCrossHold(bool lockStage, float e, ref PawnInput input)
        {
            float most = world.Gait["cross_hold"];
            if (most <= 0f || e < (lockStage ? -.4f : .3f)) return false;
            if (lockStage && world.Gait["cross_hold_lock"] <= 0f) return false;   // (section 9 A3)
            if (gaitCrossHoldAt < 0) gaitCrossHoldAt = T;
            double left = most - (T - gaitCrossHoldAt);
            bool later = false;
            for (double w = .05; w <= left + 1e-6 && !later; w += .05) later = GaitCrossLater(lockStage, e, w);
            if (!later) return false;
            if (!gaitCrossHolding)
                world.Line("gait_hold")?.S("bot", Name).S("at", gaitCrossKey).F("e", e, "0.##").End();
            input = default;
            Intent = "다이빙 때 기다리기";
            return true;
        }

        // ---- Round 4, step 1d: a dive pressed while the game's own cooldown runs (p.diveCooldown from the get-up after a
        // dive) does not start; 47 of 607 dyke bot_dive lines in r3_fp5 were such presses, 1.06 s after a real dive.
        // dive_game_cd > 0: the bot keeps the game's cooldown as its own, and a press that started no dive within .15 s
        // logs gait_dive_miss.
        double gaitCooldown = -1, gameDiveReadyAt = -1, gaitPressAt = -1;
        bool gaitWasDiving;

        double GaitCooldown() => System.Math.Max(diveCooldown, System.Math.Max(gaitCooldown, gameDiveReadyAt));

        void GaitWatchDive(RagdollPawn pawn)
        {
            var gait = world.Gait;
            if (gait == null || gait["dive_game_cd"] <= 0f) return;
            bool diving = pawn.Diving;
            if (gaitWasDiving && !diving)
            {
                gameDiveReadyAt = T + pawn.P.diveCooldown + .03;
                if (diveCooldown < gameDiveReadyAt) diveCooldown = gameDiveReadyAt;
            }
            gaitWasDiving = diving;
            if (gaitPressAt >= 0)
            {
                if (diving) gaitPressAt = -1;
                else if (T - gaitPressAt > .15)
                {
                    world.Line("gait_dive_miss")?.S("bot", Name).S("stage", Stage.ToString()).S("state", pawn.State.ToString())
                         .B("climbing", pawn.Climbing).F("since_ready", (float)(T - gameDiveReadyAt), "0.##").End();
                    gaitPressAt = -1;
                }
            }
        }

        // ---- Round 4, step 2: a teammate in a travel dive's path (within the slide's reach ahead, .9 m to either side).
        bool GaitMateInPath(Vector3 dir, float len)
        {
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null || o.Team != Team) continue;
                var rel = Flat(o.Local - pL);
                float along = Vector3.Dot(rel, dir);
                if (along < -.3f || along > len + .5f) continue;
                if ((rel - dir * along).magnitude < .9f) return true;
            }
            return false;
        }
    }
}
