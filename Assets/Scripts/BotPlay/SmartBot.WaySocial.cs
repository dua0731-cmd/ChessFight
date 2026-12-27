using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // The person layer on the way planner (12-18; JY on build_play1: "their routes are not different, and they do not get
    // in each other's way"). The garden's person layer (SmartBot.Social.cs, human_ref/STAGE1_SPEC.md) knows the garden's
    // water and stages; this is the part of it that any section has - another racer close by - run on the same persona
    // numbers. Now and then a bot leaves its line for someone: it shoves or grabs one who is in its way (Scuffle), tackles
    // or grabs one running near it (Aggression, GrabLove), goes back for whoever knocked it down (Revenge), and a hunter or
    // a joker goes after someone within a few metres. Only where its way is calm (WayPilot.Calm: on the floor, nothing
    // timed, nothing coming at it for 2 s) and the line to the other one is open floor, and while its social budget lasts
    // (Budget, BudgetRefill: a racer has seconds of it, a hunter half a minute), so a match is still a race.
    // -botWayNoSocial: none of it.
    //
    // v2 (12-18 evening; JY: "before, in the garden, they fought and traded blows like people - now they only find the
    // way"): the garden's fight core, which made that, on every map. It remembers who knocked it down (a grudge that fades,
    // twice in a minute a nemesis) and rolls once, as it gets up, whether to pay that one back - near at once, far a few
    // seconds later and up to 20 m, keeping the grudge over a jump or a timed stretch to the next calm floor; it stands
    // over one its tackle or throw put down and goes again as it gets up (Toy); it goes for whoever holds a teammate
    // (Rescue); a hunter picks one victim for 25 s (Feud); a grudge near it draws it back now and then, so two trade
    // knock-downs - until four in 30 s, when they walk off from each other for 20 s (the garden's chain cap, STAGE1_SPEC.md:
    // "pure griefing also reads as a bot"). A person's seat is all of this to them as any bot. -botWayFightV1: v1 only.
    public sealed partial class SmartBot
    {
        public static readonly bool WayNoSocial = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoSocial") >= 0;

        enum WsAct { None, Chase, Hold, Pounce, Lurk }   // (Pounce: SmartBot.Prey.cs; Lurk: SmartBot.Ambush.cs)
        WsAct wsAct;
        SmartBot wsTarget;
        string wsWhy = "";
        double wsSince, wsUntil, wsNextThink, wsCool, wsLastT = -1, wsHoldUntil;
        float wsBudget = -1f;
        bool wsGrab, wsThrow;                 // this chase ends in a grab (else a dive); the hold ends in a throw
        Vector3 wsPull;                       // where a hold hauls its catch
        SmartBot wsHurtBy;
        double wsHurtAt = -99;
        readonly Dictionary<SmartBot, double> wsClose = new Dictionary<SmartBot, double>();   // last time it was close to me
        int wsStarts, wsGrabs, wsDives, wsThrows, wsRevenges, wsHunts, wsShoves, wsHops, wsAirHops;
        // travel dive-hops (the garden's gait, SmartBot.Gait.cs: practised people dive along open floor, three in four from a
        // jump; JY's garden recording, gait_fit.txt): on calm open floor along its way, about 8 a minute for a practised bot
        double wsHopNext = -1, wsHopJumpAt = -1;
        Vector3 wsHopDir;
        int wsPractised = -1;
        // v2 travel dives (12-18 evening; JY's 15:20 game, a normal one to the end: he dove 29 times a minute in the garden,
        // 18 in the stair hall, 16 in the observatory - the bots 3-5): every bot by its own rate, its skill's range (good
        // 2.4-3.6 s between dives, average 3-5, novice 7-11), wherever its way is free of timed things for the slide.
        // -botWayHopV1: the first rate (practised bots only, 7.5 s, on calm floor).
        public static readonly bool WayHopV1 = System.Array.IndexOf(BotPlayConfig.Args, "-botWayHopV1") >= 0;
        float wsHopMean = -1f;
        // (all bots' time in WaySocial, in Stopwatch ticks; SocialMs for frame_stats)
        public static long SocialTicks;
        public static double SocialMs => SocialTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        // (why a due dive did not go: its state, too slow, out of breath, busy, no straight way ahead, turning, the floor, the lane)
        int wsHopDue, wsHopState, wsHopSlow, wsHopBreath, wsHopBusy, wsHopAhead, wsHopTurn, wsHopFloor, wsHopLane;
        // (12-19 round 2: the seconds it stood up with nothing social on - where a travel dive could come at all - for dives a
        // live minute; people dive 8 - 12.5 a minute of the whole run, the bots 2 - 3.5)
        float wsLiveS;
        int wsHopEdge;   // (round 6: due dives with no room for the slide - WayPilot.DiveRoom)
        // Harassment (12-19 round 7, mr10: knocked down by an opponent 0.41 - 0.48 a minute, people 0.75 - 1.7): a scuffle also
        // in a queue (WayPilot.QueueIdle; a shove or grab only, at 2 m, x0.5 + Aggression), at an opponent near its edge (1.5 m,
        // x1 + 2 Aggression, itself 1.2 m or more from its own), Aggression's weight in a scuffle .045 -> .12, and the rest
        // after an act x(1.3 - 0.6 Aggression). Logged: way_social's "where", soc_queue / soc_ledge. -botWayHarassV1: as before.
        public static readonly bool WayHarassV1 = System.Array.IndexOf(BotPlayConfig.Args, "-botWayHarassV1") >= 0;
        int wsQueueActs, wsLedgeActs;
        // (round 8, mr11: social starts 0.7 - 0.86 a minute for every style, knocked down by others 0.41 - 0.45; why a think
        // made no act - its own state, not calm, resting after one, no budget, no opponent ahead within 7 m, out of reach, the
        // roll - and the reach: 2.4 m + 2.5 x Aggression, so a troublemaker runs 4.5 m at someone, a careful one 2.7)
        int wsThinks, wsGateState, wsGateCalm, wsGateCool, wsGateBudget, wsGateNone, wsGateFar, wsGateRoll;
        // (round 9, mr12: Calm stopped 57 - 61 of ~117 thinks a minute in every style, no opponent near 23 - 27, the rest 1 - 5
        // each. Where not Calm but WayPilot.SocialOk - a queue, or floor 0.6 m off the edge with nothing planned and nothing
        // coming within 1 s - a shove or grab at whoever is in reach, x(0.5 + Aggression), a grab when under 1 m from its edge
        // (no slide). Why not Calm: soc_calm_by, WayPilot.CalmWhy 0..8.)
        readonly int[] wsCalmBy = new int[9];
        // (round 10, mr14: 56 no-progress rescues in the carriage yard's plaza, 38 of them by bots that had started 5+ acts and
        // had 5+ started on them in the 60 s before - a brawl that never moves on, where people race on. After 8 + 10 x
        // Aggression s with no progress and 2+ acts started since its last, it starts no new one - paybacks included - till it
        // gets on: careful ~9 s, troublemaker ~16.5 s. soc_g_brawl. -botWayHarassV1: off.)
        double wsSeenProgress = -1;
        int wsStartsAtProgress, wsGateBrawl;
        // (on prepared ways: bodies have been going down in heaps where it is - BotWorld.Lull)
        public bool Calmed => Ways != null && Pawn != null && Pawn.Hips != null && world.Lull(Pawn.Hips.position, T);
        bool WsBrawled()
        {
            if (WayHarassV1) return false;
            if (Calmed) return true;
            if (chessShut) return false;              // (nothing else to do before a closed chess board)
            if (progressedAt != wsSeenProgress) { wsSeenProgress = progressedAt; wsStartsAtProgress = wsStarts; }
            return wsStarts - wsStartsAtProgress >= 2 && T - progressedAt > 8.0 + 10.0 * P.Aggression;
        }
        int wsLooseActs;
        // (-botWayHopV2: the round-1 gaps by skill and the 1.6 m/s floor; else the persona's HopMean and 1.2 m/s where its plan
        // waits, 0.5 m/s elsewhere - round 4: people dive to get going, after a knock-down too; hop_slow was ~300 a match)
        public static readonly bool WayHopV2 = System.Array.IndexOf(BotPlayConfig.Args, "-botWayHopV2") >= 0;
        readonly int[] wsHopBusyBy = new int[7];

        public static readonly bool WayFightV1 = System.Array.IndexOf(BotPlayConfig.Args, "-botWayFightV1") >= 0;
        // Round 15 (JY's targets: knocked down by others 0.75-1.7 a minute, bots 0.45-0.59): the roll for a shove or a grab
        // on someone near is SocialScale times as likely. -botSocialScale N sets it (1: as before).
        public static readonly float SocialScale = ArgFloat("-botSocialScale", 1.6f);
        static float ArgFloat(string flag, float none)
        {
            var a = BotPlayConfig.Args;
            int i = System.Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : none;
        }

        // What it holds against one other racer (the garden's Rel, cut to what any map needs).
        sealed class WsRel
        {
            public readonly List<double> Hurts = new List<double>();   // it knocked me down
            public readonly List<double> Hits = new List<double>();    // my tackle or throw put it down
            public double LeftUntil = -99;                              // we walked off from each other: nothing on it before this
        }
        readonly Dictionary<SmartBot, WsRel> wsRels = new Dictionary<SmartBot, WsRel>();
        readonly Dictionary<SmartBot, double> wsRescueRolled = new Dictionary<SmartBot, double>();
        SmartBot wsRevOn, wsToyOn, wsFeudOn, wsHitOn;
        double wsRevFrom, wsRevUntil, wsToyUntil, wsToyUpAt = -1, wsFeudUntil, wsFeudCool, wsHitAt, wsHeatT;
        bool wsRevRolled = true, wsRevFar;
        double wsHeldUp = -1;
        float wsHeat;
        int wsToys, wsRescues, wsFeuds, wsGrudgeHunts, wsRevRolls, wsRevGo, wsWalkOffs, wsLanded;

        Vector3 WsFeet => Pawn != null && Pawn.Hips != null ? Pawn.Hips.position : Vector3.zero;

        // Before the way planner steps: true, and the input, when the person layer has the body this frame.
        bool WaySocial(RagdollPawn pawn, out PawnInput input)
        {
            input = default;
            if (WayNoSocial || wayPilot == null || pawn == null || pawn.Hips == null || Roomy) return false;
            if (roomAct) RoomLeft();
            if (wsBudget < 0f) wsBudget = P.Budget;
            world.WatchFloors(T);
            float gap = wsLastT < 0 ? 0f : (float)(T - wsLastT);
            wsLastT = T;
            if (wsAct == WsAct.None) wsBudget = Mathf.Min(P.Budget, wsBudget + P.BudgetRefill * gap);
            else wsBudget -= gap;
            if (pawn.State != PawnState.Active || pawn.BeingHeld)
            {
                if (wsAct != WsAct.None) WsEnd("down");
                if (wsToyOn != null) WsToyEnd("down");
                return false;
            }
            if (!WayFightV1)
            {
                // (its last tackle or throw: did it put that one down)
                if (wsHitOn != null && (T - wsHitAt > 1.6 || wsHitOn.Pawn == null)) wsHitOn = null;
                if (wsHitOn != null && wsHitOn.Pawn.State != PawnState.Active) { var v = wsHitOn; wsHitOn = null; WsLanded(v); }
                if (!wsRevRolled && pawn.Grounded) WsRevengeRoll();
                if (wsAct == WsAct.None && wsToyOn != null && WsToy(pawn, ref input)) return true;
            }
            if (wsAct == WsAct.None) wsLiveS += gap;
            if (wsAct == WsAct.None && WsBack(pawn, ref input)) return true;
            if (wsAct == WsAct.None && (Evade(pawn, ref input) || Pounce(pawn, ref input) || Taunt(pawn, ref input) || Ambush(pawn, ref input))) return true;
            // (on prepared ways the pieces' own pilot throws it along: RoutePilot.Hops.cs)
            if (wsAct == WsAct.None && Ways == null && WsHop(pawn, ref input)) return true;
            if (wsAct == WsAct.None)
            {
                if (T < wsNextThink) return false;
                wsNextThink = T + .25 + rng.NextDouble() * .15;
                WsThink(pawn);
                if (wsAct == WsAct.None) return false;
            }
            return WsAct_(pawn, ref input);
        }

        void WsThink(RagdollPawn pawn)
        {
            var me = WsFeet;
            // who is close now (an attacker when I go down)
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team == Team || o.Pawn == null || o.Pawn.Hips == null) continue;
                if (Flat(o.Pawn.Hips.position - me).sqrMagnitude < 2.6f * 2.6f) wsClose[o] = T;
            }
            bool calm = wayPilot.Calm(T);
            if (!WayFightV1) WsKeep(calm);
            wsThinks++;
            if (!pawn.Grounded || pawn.Diving || pawn.Grabbing) { wsGateState++; return; }
            bool queue = false;
            if (!calm)
            {
                wsCalmBy[Mathf.Clamp(wayPilot.CalmWhy(T), 0, 8)]++;
                if (WayHarassV1 || !wayPilot.SocialOk(T)) { wsGateCalm++; return; }
                queue = true;
            }
            if (WsBrawled()) { wsGateBrawl++; return; }
            if (T >= preyNext && WsEdge(pawn)) return;
            // (v2: a payback it means to make comes first, rested or not)
            if (!queue && !WayFightV1 && WsPayback()) return;
            if (T < wsCool) { wsGateCool++; return; }
            if (!queue && MindVictim != null && T < MindVictimUntil && WsFair(MindVictim) && WsDist(MindVictim) < 8f && wsBudget > 1.5f
                && rng.NextDouble() < .5)
            {
                var v = MindVictim;
                MindVictim = null;
                WsStart(v, "payback", 7f);
                wsPaybacks++;
                return;
            }
            if (!queue && !WayFightV1 && (WsRescue(me) || WsGrudgeHunt())) return;
            // revenge: whoever knocked it down in the last 10 s, within 8 m (v1)
            if (!queue && WayFightV1 && wsHurtBy != null && T - wsHurtAt < 10.0)
            {
                var x = wsHurtBy;
                float d = WsDist(x);
                if (d < 8f && WsFair(x) && rng.NextDouble() < P.Revenge * .35)
                {
                    wsHurtBy = null;
                    WsStart(x, "revenge", Mathf.Min(P.ChaseGiveUp, 8f) + 1f);
                    wsRevenges++;
                    return;
                }
                if (d > 12f) wsHurtBy = null;
            }
            if (wsBudget < 1.5f) { wsGateBudget++; return; }
            // the nearest opponent in front: a shove or a grab on its way past (scuffle), or a chase (a hunter's pick)
            SmartBot best = null;
            float bestScore = float.MaxValue;
            var face = Flat(pawn.Facing).normalized;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team == Team || !WsFair(o)) continue;
                var rel = Flat(o.Pawn.Hips.position - me);
                float d = rel.magnitude;
                if (d > 7f) continue;
                float ahead = d > .01f ? Vector3.Dot(face, rel / d) : 1f;
                if (ahead < .2f) continue;                            // (behind it: not seen)
                float score = d * (1.5f - ahead);
                if (score < bestScore) { bestScore = score; best = o; }
            }
            if (!queue && !WayFightV1 && WsFeud(best)) return;
            if (best == null) { wsGateNone++; return; }
            float bd = WsDist(best);
            // (rolled every ~0.3 s while someone is there: a racer's Scuffle .1 shoves about once in 25 s it spends near people;
            // f8 12-18, half that: 56 acts a match for 12 bots)
            double chance = .09 + P.Scuffle * .12 + P.Aggression * (WayHarassV1 ? .045f : .12f);
            bool ledge = !WayHarassV1 && best.wayPilot != null && best.wayPilot.EdgeHere < 1.5f && wayPilot.EdgeHere >= 1.2f;
            if (queue) chance *= .5 + P.Aggression;
            if (ledge) chance *= 1 + 2 * P.Aggression;
            chance = System.Math.Min(.9, chance * SocialScale * P.G(Gene.Social) * (queue ? Mathf.Min(1f, MindSocial) : MindSocial));
            float reach = queue ? 2f : WayHarassV1 ? 2.4f : 2.4f + 2.5f * P.Aggression;
            bool roll = bd < reach && rng.NextDouble() < chance;
            if (bd >= reach) wsGateFar++;
            else if (!roll) wsGateRoll++;
            if (roll)
            {
                bool waiting = queue && wayPilot.QueueIdle(T);
                WsStart(best, "shove", 2.5f, waiting ? "queue" : queue ? "loose" : ledge ? "ledge" : "open");
                if (queue && wayPilot.EdgeHere < 1f && !Winded(pawn)) { wsGrab = true; gripHead = false; }
                wsShoves++;
                if (waiting) wsQueueActs++;
                else if (queue) wsLooseActs++;
                if (ledge) wsLedgeActs++;
                return;
            }
            if (queue) return;
            // (round 16, JY's play test: "no malice aimed at someone" - a troublemaker hunts too, and every chaser
            // SocialScale times as often, a troublemaker for longer)
            bool trouble = !WayHarassV1 && P.Style == "troublemaker";
            bool chaser = P.Social == "hunter" || P.Social == "joker" || P.Social == "returner" || trouble || MindSocial >= 2f;
            if (chaser && wsBudget > 4f && rng.NextDouble() < Mathf.Max(P.Aggression, .3f * (MindSocial - 1f)) * .09 * SocialScale * MindSocial)
            {
                WsStart(best, "hunt", Mathf.Min(P.ChaseGiveUp, trouble ? 8f : 6f));
                wsHunts++;
            }
        }

        bool WsPractised()
        {
            if (wsPractised < 0) wsPractised = world.People != null && world.People.PractisedShare(P.Skill) >= .5f ? 1 : 0;
            return wsPractised == 1;
        }

        // A travel dive along its way: from the ground, or a jump and the dive 0.25 s into it.
        bool WsHop(RagdollPawn pawn, ref PawnInput input)
        {
            if (wsHopJumpAt >= 0)
            {
                double since = T - wsHopJumpAt;
                if (pawn.State != PawnState.Active || since > .9 || (pawn.Grounded && since > .3)) { wsHopJumpAt = -1; return false; }
                input.move = wsHopDir;
                input.sprint = true;
                Intent = "점프 후 다이빙";
                if (since >= .25 && !pawn.Grounded)
                {
                    input.shove = true;
                    input.aim = wsHopDir;
                    WsDived();
                    wsAirHops++;
                    wsHopJumpAt = -1;
                }
                return true;
            }
            if (WayHopV1 && !WsPractised()) return false;
            if (wsHopNext < 0) { wsHopNext = T + WsHopGap(); return false; }
            if (T < wsHopNext) return false;
            var v = Flat(pawn.Hips.linearVelocity);
            bool calm = WayHopV1 ? wayPilot.Calm(T) : !wayPilot.Busy;
            wsHopDue++;
            Vector3 ahead = Vector3.zero;
            // (v2: from 1.6 m/s - in the stair hall pilot hs1 35 % of the due dives waited on 2.3 m/s; people dive from a jog)
            int why = !pawn.Grounded || pawn.Grabbing || pawn.Diving ? 1 : v.magnitude < (WayHopV1 ? 2.3f : WayHopV2 ? 1.6f : wayPilot.Waiting ? 1.2f : .5f) ? 2 : pawn.Stamina < .05f ? 3 : !calm ? 4
                : !wayPilot.Ahead(out ahead) ? 5 : Vector3.Dot(v.normalized, ahead) < .8f ? 6 : 0;
            if (why != 0)
            {
                if (why == 1) wsHopState++; else if (why == 2) wsHopSlow++; else if (why == 3) wsHopBreath++; else if (why == 4) { wsHopBusy++; wsHopBusyBy[wayPilot.BusyWhy]++; }
                else if (why == 5) wsHopAhead++; else wsHopTurn++;
                wsHopNext = T + .25;
                return false;
            }
            var dir = v.normalized;
            bool air = rng.NextDouble() < .7;
            float len = air ? 4.5f : 3.4f;
            var feet = WsFeet;
            bool open = WayHopV1 ? wayPilot.OpenLine(feet, feet + dir * len, T) : wayPilot.ShortClear(feet, dir, len + .6f, T, 1.0);
            // (v2: no room for the jump and the dive - a dive from the ground, shorter)
            if (!open && !WayHopV1 && air)
            {
                air = false;
                len = 3.4f;
                open = wayPilot.ShortClear(feet, dir, len + .6f, T, 1.0);
            }
            bool room = open && wayPilot.DiveRoom(feet, dir, len);
            if (!room || WsLaneTaken(feet, dir, len))
            {
                if (!open) wsHopFloor++; else if (!room) wsHopEdge++; else wsHopLane++;
                wsHopNext = T + .25;
                return false;
            }
            wsHopNext = T + WsHopGap();
            input.move = dir;
            input.sprint = true;
            if (air)
            {
                input.jump = true;
                wsHopJumpAt = T;
                wsHopDir = dir;
                Intent = "점프 후 다이빙";
                return true;
            }
            input.shove = true;
            input.aim = dir;
            Intent = "다이빙으로 달리기";
            WsDived();
            return true;
        }

        double WsHopGap()
        {
            if (WayHopV1) return System.Math.Max(1.05, -System.Math.Log(1.0 - rng.NextDouble() * .999) * 7.5);
            if (wsHopMean < 0f && !WayHopV2 && P.HopMean > 0f)
                wsHopMean = P.HopMean * (.8f + .4f * (float)rng.NextDouble());
            if (wsHopMean < 0f)
                wsHopMean = P.Skill == "good" ? 2.4f + (float)rng.NextDouble() * 1.2f
                    : P.Skill == "novice" ? 7f + (float)rng.NextDouble() * 4f : 3f + (float)rng.NextDouble() * 2f;
            // (at least 0.9 s: the dive's own slide and getting up; gamma-ish, less spread than the first rate's exponential)
            double u = rng.NextDouble(), w = rng.NextDouble();
            return System.Math.Max(.9, wsHopMean * (.45 + .55 * (u + w)));
        }

        // Anyone standing in the slide's lane (1 m either side).
        bool WsLaneTaken(Vector3 from, Vector3 dir, float len)
        {
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null || o.Pawn.Hips == null) continue;
                var q = Flat(o.Pawn.Hips.position - from);
                float along = Vector3.Dot(q, dir);
                if (along < -.5f || along > len + 1f) continue;
                if ((q - dir * along).magnitude < 1f) return true;
            }
            return false;
        }

        void WsDived()
        {
            Dives++;
            ownDive = true;
            tapUp = true;
            divedAt = T;
            wsHops++;
            wayPilot?.Reset("hop");
        }

        // A fair target: standing, on its own feet, not in the middle of a jump or a ride, not already held.
        bool WsFair(SmartBot x, bool loose = false)
        {
            if (x == null || x.Pawn == null || x.Pawn.Hips == null || x.Pawn.State != PawnState.Active || x.Pawn.BeingHeld) return false;
            // A person's seat has no way planner of its own (SmartBot.Seat.cs), so it was never fair game: in JY's game of
            // 12-18 14:41 he dove at the bots 74 times and not one paid him back, shoved him or went after him. Fair when on
            // this bot's floor with open floor between, as anyone else.
            // (loose, v2: a payback, a rescue or a grudge goes for that one wherever it stands on this map - the chase itself
            // looks out for the floor, ShortClear)
            if (x.Seat) return wayPilot != null && Mathf.Abs(x.Pawn.Hips.position.y - WsFeet.y) < 1.5f && (loose || wayPilot.OpenLine(WsFeet, x.Pawn.Hips.position, T));
            // (on prepared ways, 12-24: whoever stands or runs on this floor with floor between - what he is busy with is his affair)
            if (Ways != null) return !x.Pawn.OuterFlying && !Enough(x) && Mathf.Abs(x.Pawn.Hips.position.y - WsFeet.y) < 1.5f
                && (loose ? Ways.Reaches(x.Pawn.Hips.position) : wayPilot.OpenLine(WsFeet, x.Pawn.Hips.position, T));
            if (x.wayPilot == null || x.wayPilot.Map == null || x.wayPilot.Map != wayPilot.Map) return false;
            return loose || x.wayPilot.Calm(T) || x.wsAct != WsAct.None;
        }

        float WsDist(SmartBot x) => x != null && x.Pawn != null && x.Pawn.Hips != null ? Flat(x.Pawn.Hips.position - WsFeet).magnitude : 999f;

        void WsStart(SmartBot x, string why, float secs, string where = "open")
        {
            wsAct = WsAct.Chase;
            wsHeldUp = -1;
            wsTarget = x;
            wsWhy = why;
            wsSince = T;
            wsUntil = T + secs;
            wsGrab = why != "rescue" && rng.NextDouble() < (why == "shove" ? .55 + P.GrabLove * .5 : why == "toy" ? P.GrabLove * .6 : P.GrabLove);
            wsOver = why == "edge";
            // (on prepared ways hands are for throwing somebody down something, or now and then for the fun of it: dragged about for a
            // second and let go of again, as 25 of 47 were, 12-25, he has lost nothing)
            if (Ways != null && !NoPounce && why != "edge" && why != "rescue" && why != "ambush")
            {
                wsOver = why != "toy" && WsDist(x) < 6f && Ways.Course.EdgeNow(x.Pawn.Hips.position, EdgeNear).At <= EdgeNear;
                // (R1155: up against him already, with no run-up for a dive, rather hands on him; and those who know how leap at his head)
                wsGrab = rng.NextDouble() < (wsOver ? .5 + .5 * P.GrabLove : P.GrabLove * (WsDist(x) < 1.4f ? 1.5f : .6f + .9f * HeadSkill));
                wsOver &= wsGrab;
            }
            gripHead = wsGrab && !wsOver && rng.NextDouble() < HeadSkill;
            gripLeapt = -1;
            wsStarts++;
            world.Line("way_social")?.S("bot", Name).S("act", why).S("on", x.Name).B("grab", wsGrab).F("d", WsDist(x), "0.#").F("sta", Pawn != null ? Pawn.Stamina : 0f, "0.##").S("where", where).End();
        }

        void WsEnd(string why)
        {
            if (wsAct == WsAct.None) return;
            world.Line("way_social_end")?.S("bot", Name).S("act", wsWhy).S("why", why).F("secs", (float)(T - wsSince), "0.#").End();
            wsAct = WsAct.None;
            wsTarget = null;
            gripHead = false;
            gripLeapt = -1;
            wsCool = T + (2.0 + rng.NextDouble() * 3.0) * (WayHarassV1 ? 1.0 : 1.3 - .6 * P.Aggression) * P.G(Gene.Cool);
            wayPilot?.Rejoin(T, "social");
        }

        bool WsAct_(RagdollPawn pawn, ref PawnInput input)
        {
            var x = wsTarget;
            if (x == null || x.Pawn == null || x.Pawn.Hips == null) { WsEnd("gone"); return false; }
            if (wsAct == WsAct.Pounce) return PounceStep(pawn, ref input);
            if (wsAct == WsAct.Lurk && T <= wsUntil) return LurkStep(pawn, ref input);
            // (a payback or a rescue runs on with no budget left: the garden's "nor does a low budget hold back a payback")
            bool paying = wsWhy == "revenge" || wsWhy == "rescue";
            if (T > wsUntil || (wsBudget <= 0f && !paying)) { WsEnd(T > wsUntil ? "time" : "budget"); return false; }
            if (wsAct == WsAct.Chase && wsWhy != "edge" && wsWhy != "rescue" && Calmed) { WsEnd("lull"); return false; }
            var me = WsFeet;
            var rel = Flat(x.Pawn.Hips.position - me);
            float d = rel.magnitude;
            var dir = d > .01f ? rel / d : Flat(pawn.Facing).normalized;
            if (wsAct == WsAct.Hold)
            {
                if (flingAt >= 0) return WsFling(pawn, x, ref input);
                if (!pawn.HoldingPawn(out _)) { WsEnd("let_go"); return false; }
                if (WsWalkOut(pawn, x, ref input))
                {
                    // the end of a hold: let go, or throw it (the dive key while holding)
                    if (T >= wsHoldUntil || GripFails(pawn, x)) return WsFling(pawn, x, ref input);
                    return true;
                }
                return GripHaul(pawn, x, ref input);
            }
            // (its own grab took: the hold - before the target's being held ends the chase; f8 12-18: 14 of 21 grabs that took
            // ended as "target_held")
            if (wsGrab && pawn.HoldingPawn(out _) && x.Pawn.BeingHeld)
            {
                wsAct = WsAct.Hold;
                outAt = flingAt = -1;
                GripBegins(pawn, x);
                wsGrabs++;
                world.Line("way_social_grab")?.S("bot", Name).S("on", x.Name).End();
                input.grab = true;
                input.aim = dir;
                return true;
            }
            if (wsGrab && gripLeapt >= 0 && x.Pawn.State == PawnState.Active && !x.Pawn.BeingHeld && HeadLeap(pawn, x, ref input)) return true;   // (in the air, at his head: .Grip.cs)
            if (x.Pawn.State != PawnState.Active || x.Pawn.BeingHeld) { WsEnd(x.Pawn.State != PawnState.Active ? "target_down" : "target_held"); return false; }
            if (d > (wsWhy == "revenge" ? 21f : 9f)) { WsEnd("far"); return false; }
            // the floor between: open and calm, or it lets it go (v1); v2: the next 1.6 m clear for a moment - something passing,
            // it holds still for it, and lets go after 1.5 s held up or at an edge
            if (WayFightV1)
            {
                if (!wayPilot.Calm(T) || !wayPilot.OpenLine(me, x.Pawn.Hips.position, T)) { WsEnd("not_calm"); return false; }
            }
            else if (wsOver ? !Ways?.OpenLine(me, me + dir * Mathf.Max(.2f, d - .9f), T) ?? true : !wayPilot.ShortClear(me, dir, Mathf.Min(1.6f, Ways != null ? Mathf.Max(.3f, d - .6f) : d), T))
            {
                if (wsHeldUp < 0) wsHeldUp = T;
                if (T - wsHeldUp > 1.5) { WsEnd("not_calm"); return false; }
                input.move = Vector3.zero;
                input.aim = dir;
                Intent = "틈 기다리기";
                return true;
            }
            else wsHeldUp = -1;
            // run at where it will be in a moment
            var lead = x.Pawn.Hips.position + Flat(x.Pawn.Hips.linearVelocity) * Mathf.Clamp(d / 6f, .1f, .4f);
            var go = Flat(lead - me);
            var godir = go.sqrMagnitude > .01f ? go.normalized : dir;
            input.move = godir;
            input.aim = godir;
            if (TooTired(pawn, d)) wsGrab = wsOver = false;
            input.sprint = wsGrab && !wsOver ? HandsRun(pawn, x, dir, d) : d > 1.6f;
            Intent = wsWhy == "revenge" ? "복수하러 가기" : wsWhy == "hunt" ? "쫓아가기" : wsWhy == "toy" ? "일어나는 상대 또 넘어뜨리기"
                : wsWhy == "feud" ? "찍은 상대 쫓기" : wsWhy == "rescue" ? "잡힌 동료 구하기" : wsWhy == "grudge" ? "원한 갚기" : "밀치기";
            var face = Flat(pawn.Facing).normalized;
            float off = Vector3.Angle(face, dir);
            if (wsGrab)
            {
                if (wsOver && Ways != null && !WsInside(x, me, d, dir, face, ref input)) return true;
                if (HeadLeap(pawn, x, ref input)) return true;
                if (d < 1.15f) input.grab = true;
                return true;
            }
            if (Ways != null && !NoPounce)
            {
                // (worked out where he will be, from the floor or with a jump: SmartBot.Prey.cs)
                if (pawn.Grounded && T - divedAt > .9 && T >= preyLook)
                {
                    preyLook = T + .05;
                    if (At(pawn, x, out bool leap, out float when, out var way, out float chance)) Throw(pawn, x, leap, way, when, chance, wsWhy, ref input);
                }
                return true;
            }
            // a tackle: close, in front, its feet on the ground (v2: and the slide's floor clear)
            if (d > 1.2f && d < 2.8f && off < 22f && pawn.Grounded && (WayFightV1 || wayPilot.ShortClear(me, dir, 2.4f, T, .8)))
            {
                input.shove = true;
                input.move = dir;
                input.aim = dir;
                Dives++;
                ownDive = true;
                tapUp = true;
                divedAt = T;
                wsDives++;
                wsHitOn = x;
                wsHitAt = T;
                WsEnd("dived");
                return true;
            }
            return true;
        }

        // Knocked down by someone (not by its own dive): who it was, for the revenge roll - one diving at it or holding it
        // or close to it in the last moment.
        void WsKnocked()
        {
            if (WayNoSocial) return;
            var me = WsFeet;
            SmartBot who = null;
            float best = 9f;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team == Team || o.Pawn == null || o.Pawn.Hips == null) continue;
                float d = Flat(o.Pawn.Hips.position - me).magnitude;
                bool hard = o.Pawn.Diving || o.Pawn.HoldingPawn(out _);
                bool near = wsClose.TryGetValue(o, out double at) && T - at < 1.0;
                if (d > 3.5f || !(hard || near)) continue;
                float score = d - (hard ? 2f : 0f);
                if (score < best) { best = score; who = o; }
            }
            if (who == null) return;
            wsHurtBy = who;
            wsHurtAt = T;
            if (WayFightV1) return;
            WsRelOf(who).Hurts.Add(T);
            wsHeat = WsHot() + 1f;
            wsHeatT = T;
            wsRevRolled = false;
        }

        WsRel WsRelOf(SmartBot o)
        {
            if (!wsRels.TryGetValue(o, out var r)) wsRels[o] = r = new WsRel();
            return r;
        }

        static int WsWithin(List<double> l, double now, double secs)
        {
            int n = 0;
            for (int i = l.Count - 1; i >= 0 && now - l[i] <= secs; i--) n++;
            return n;
        }

        // Knock-downs between the two in the last 30 s, both ways: at four they walk off from each other for 20 s.
        bool WsSpent(SmartBot o)
        {
            var r = WsRelOf(o);
            if (T < r.LeftUntil) return true;
            int n = WsWithin(r.Hurts, T, 30.0) + WsWithin(r.Hits, T, 30.0);
            if (n < 4) return false;
            r.LeftUntil = T + 20.0;
            var back = o.WsRelOf(this);
            back.LeftUntil = System.Math.Max(back.LeftUntil, T + 20.0);
            wsWalkOffs++;
            world.Line("way_walk_off")?.S("bot", Name).S("from", o.Name).I("n", n).End();
            return true;
        }

        // How much it holds against that one: each knock-down it took from it, fading (1 now, 0.37 at 40 s).
        float WsGrudge(SmartBot o)
        {
            if (!wsRels.TryGetValue(o, out var r)) return 0f;
            float g = 0f;
            for (int i = r.Hurts.Count - 1; i >= 0; i--)
            {
                double age = T - r.Hurts[i];
                if (age > 90.0) break;
                g += Mathf.Exp(-(float)age / 40f);
            }
            return g;
        }

        bool WsNemesis(SmartBot o) => wsRels.TryGetValue(o, out var r) && WsWithin(r.Hurts, T, 60.0) >= 2;

        // Heat: knock-downs taken lately, fading over half a minute.
        float WsHot() => wsHeat * Mathf.Exp(-(float)(T - wsHeatT) / 30f);

        // As it gets up from a knock-down: pay back the one who did it? Near (3.5 m, within 8 s of the hit) it goes 0.3-1.5 s
        // later; far, or later, from 4 s after the hit and up to 20 m (the garden's roll, SmartBot.Social.cs Think).
        void WsRevengeRoll()
        {
            wsRevRolled = true;
            var x = wsHurtBy;
            if (x == null || x.Pawn == null || x.Pawn.Hips == null || T - wsHurtAt > 15.0) return;
            float d = WsDist(x);
            wsRevFar = d > 3.5f || T - wsHurtAt > 8.0;
            float chance = Mathf.Clamp01(wsRevFar ? P.RevengeFar : P.Revenge * (.85f + .3f * Mathf.Min(WsHot(), 2f)));
            if (WsNemesis(x)) chance = 1f - (1f - chance) * (1f - chance);
            if (WsSpent(x)) chance = 0f;
            bool go = rng.NextDouble() < chance;
            wsRevRolls++;
            if (go)
            {
                wsRevGo++;
                wsRevOn = x;
                wsRevFrom = wsRevFar ? System.Math.Max(T + .3, wsHurtAt + 4.0) : T + .3 + 1.2 * rng.NextDouble();
                wsRevUntil = wsHurtAt + (wsRevFar ? 15.0 : 10.0);
            }
            world.Line("way_revenge_roll")?.S("bot", Name).S("on", x.Name).B("go", go).B("far", wsRevFar).F("d", d, "0.#")
                 .F("chance", chance, "0.##").End();
        }

        void WsKeep(bool calm)
        {
            if (wsRevOn != null && (T >= wsRevUntil || wsRevOn.Pawn == null)) wsRevOn = null;
            // (where it cannot go - a jump, a timed stretch - the grudge waits for the next calm floor, up to 20 s from the
            // hit: the garden's revenge_keep)
            if (wsRevOn != null && !calm) wsRevUntil = System.Math.Max(wsRevUntil, System.Math.Min(wsHurtAt + 20.0, T + .5));
            if (wsFeudOn != null && (T > wsFeudUntil || wsFeudOn.Pawn == null)) { wsFeudOn = null; wsFeudCool = T + 20.0; }
        }

        bool WsPayback()
        {
            if (wsRevOn == null || T < wsRevFrom) return false;
            var x = wsRevOn;
            if (WsDist(x) > (wsRevFar ? 20f : 10f) || !WsFair(x, true) || WsSpent(x)) return false;
            wsRevOn = null;
            WsStart(x, "revenge", Mathf.Min(P.ChaseGiveUp, 8f) + (wsRevFar ? 4f : 1f));
            wsRevenges++;
            return true;
        }

        // Its tackle or throw put that one down: remembered, and now and then it stands over it and goes again as it gets up
        // (the garden's Toy: hunters .7, jokers .55, returners .4, answerers .2, racers .07).
        // The last pawn this bot put down, and when (its own clock): the runner's fall line names a fall a social act
        // caused (r13-s30: clock tower rescues came after shoves and throws by the pendulum pit).
        // The mind's hand (PawnRushBotRunner.Mind.cs, -botMind): the social odds times MindSocial, and a victim it goes for.
        public SmartBot HurtBy => wsHurtBy;
        public double HurtAt => wsHurtAt;
        public float MindSocial = 1f;
        public SmartBot MindVictim;
        public double MindVictimUntil;
        int wsPaybacks;

        public SmartBot LandedOn { get; private set; }
        public double LandedAt { get; private set; } = -1;
        public double Now => T;

        void WsLanded(SmartBot v)
        {
            LandedOn = v;
            LandedAt = T;
            WsRelOf(v).Hits.Add(T);
            wsLanded++;
            if (wsToyOn != null || wsAct != WsAct.None || wsBudget < 2f || WsSpent(v) || rng.NextDouble() >= P.Toy) return;
            wsToyOn = v;
            wsToyUntil = T + 6.0;
            wsToyUpAt = -1;
            wsToys++;
            world.Line("way_toy")?.S("bot", Name).S("on", v.Name).F("d", WsDist(v), "0.#").End();
        }

        // Standing over one it put down; a moment after it gets up, at it again.
        bool WsToy(RagdollPawn pawn, ref PawnInput input)
        {
            var x = wsToyOn;
            if (x == null || x.Pawn == null || x.Pawn.Hips == null || T > wsToyUntil || wsBudget <= 0f || !pawn.Grounded || !wayPilot.Calm(T))
            {
                WsToyEnd("off");
                return false;
            }
            if (WsDist(x) > 5f || Mathf.Abs(x.Pawn.Hips.position.y - WsFeet.y) > 1.5f) { WsToyEnd("far"); return false; }
            if (x.Pawn.BeingHeld) { WsToyEnd("held"); return false; }
            if (x.Pawn.State == PawnState.Active)
            {
                if (wsToyUpAt < 0) wsToyUpAt = T + .15 + rng.NextDouble() * .5;
                if (T >= wsToyUpAt)
                {
                    wsToyOn = null;
                    if (!WsFair(x, true) || WsSpent(x)) return false;
                    WsStart(x, "toy", 3f);
                    return WsAct_(pawn, ref input);
                }
            }
            var me = WsFeet;
            var rel = Flat(x.Pawn.Hips.position - me);
            var dir = rel.sqrMagnitude > .01f ? rel.normalized : Flat(pawn.Facing).normalized;
            var spot = x.Pawn.Hips.position - dir * 1.3f;
            var go = Flat(spot - me);
            if (go.magnitude > .3f && wayPilot.OpenLine(me, spot, T)) input.move = go.normalized * Mathf.Clamp(go.magnitude, .35f, 1f);
            input.aim = dir;
            Intent = "쓰러진 상대 옆에서 기다리기";
            return true;
        }

        void WsToyEnd(string why)
        {
            if (wsToyOn == null) return;
            world.Line("way_toy_end")?.S("bot", Name).S("on", wsToyOn.Name).S("why", why).End();
            wsToyOn = null;
        }

        // A teammate held by an opponent within 9 m: go for the captor (one roll a hold; Rescue .1-.6).
        bool WsRescue(Vector3 me)
        {
            foreach (var m in world.Bots)
            {
                if (m == this || m.Team != Team || m.Pawn == null || m.Pawn.Hips == null || !m.Pawn.BeingHeld) continue;
                var mp = m.Pawn.Hips.position;
                if (Flat(mp - me).sqrMagnitude > 81f) continue;
                if (wsRescueRolled.TryGetValue(m, out double at) && T - at < 5.0) continue;
                wsRescueRolled[m] = T;
                SmartBot captor = null;
                foreach (var o in world.Bots)
                {
                    if (o.Team == Team || o.Pawn == null || o.Pawn.Hips == null || !o.Pawn.HoldingPawn(out var grip)) continue;
                    if ((grip - mp).sqrMagnitude < 2.25f) { captor = o; break; }
                }
                if (captor == null || rng.NextDouble() >= P.Rescue || WsDist(captor) > 9f || !WsFair(captor, true) || WsSpent(captor)) continue;
                WsStart(captor, "rescue", 5f);
                wsRescues++;
                return true;
            }
            return false;
        }

        // One that knocked it down lately and is near: at it again now and then (the garden's weight: Revenge x grudge, x1.5
        // a nemesis, by nearness and heat), so a pair trades knock-downs until the chain cap parts them.
        bool WsGrudgeHunt()
        {
            SmartBot pick = null;
            float best = 0f;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team == Team || !wsRels.ContainsKey(o)) continue;
                float g = WsGrudge(o);
                if (g < .35f) continue;
                float d = WsDist(o);
                if (d > 10f || !WsFair(o, true) || WsSpent(o)) continue;
                float w = P.Revenge * g * (WsNemesis(o) ? 1.5f : 1f) * Mathf.Max(0f, 1f - d / 13f) * (.8f + Mathf.Min(WsHot(), 2f));
                if (w > best) { best = w; pick = o; }
            }
            if (pick == null || rng.NextDouble() >= Mathf.Clamp01(best * .04f)) return false;
            WsStart(pick, "grudge", Mathf.Min(P.ChaseGiveUp, 6f) + 1f);
            wsGrudgeHunts++;
            return true;
        }

        // A chosen victim (Feud: hunters 1.4, returners .6, jokers .4): it sticks to one near it for 25 s and goes at it again
        // and again, then leaves it 20 s (the garden's feud cap).
        bool WsFeud(SmartBot best)
        {
            if (wsFeudOn == null)
            {
                if (best == null || P.Feud < .35f || T < wsFeudCool || wsBudget < 8f || WsDist(best) > 6f || WsSpent(best)
                    || rng.NextDouble() >= P.Feud * .03) return false;
                wsFeudOn = best;
                wsFeudUntil = T + 25.0;
                wsFeuds++;
                world.Line("way_feud")?.S("bot", Name).S("on", best.Name).End();
            }
            var x = wsFeudOn;
            if (wsBudget < 3f || WsDist(x) > 9f || !WsFair(x) || WsSpent(x) || rng.NextDouble() >= P.Feud * .08) return false;
            WsStart(x, "feud", Mathf.Min(P.ChaseGiveUp, 6f));
            return true;
        }

        void WaySocialSummary(BotPlayLog line)
        {
            if (WayNoSocial) return;
            PreySummary(line);
            line.I("hops", wsHops).I("air_hops", wsAirHops).I("soc_starts", wsStarts).I("soc_shoves", wsShoves).I("soc_queue", wsQueueActs).I("soc_loose", wsLooseActs).S("soc_calm_by", string.Join(",", wsCalmBy)).I("soc_ledge", wsLedgeActs).I("soc_thinks", wsThinks).I("soc_g_state", wsGateState).I("soc_g_calm", wsGateCalm).I("soc_g_cool", wsGateCool).I("soc_g_budget", wsGateBudget).I("soc_g_none", wsGateNone).I("soc_g_far", wsGateFar).I("soc_g_roll", wsGateRoll).I("soc_g_brawl", wsGateBrawl).I("soc_hunts", wsHunts).I("soc_revenge", wsRevenges)
                .I("soc_grabs", wsGrabs).I("soc_dives", wsDives).I("soc_throws", wsThrows).I("soc_toys", wsToys).I("soc_rescues", wsRescues)
                .I("soc_feuds", wsFeuds).I("soc_grudge", wsGrudgeHunts).I("soc_rev_rolls", wsRevRolls).I("soc_rev_go", wsRevGo)
                .I("soc_walk_offs", wsWalkOffs).I("soc_landed", wsLanded).F("hop_live_s", wsLiveS, "0").I("hop_edge", wsHopEdge).F("hop_mean", wsHopMean, "0.##").I("hop_due", wsHopDue).I("hop_state", wsHopState).I("hop_slow", wsHopSlow)
                .I("hop_breath", wsHopBreath).I("hop_busy", wsHopBusy).I("hop_ahead", wsHopAhead).I("hop_turn", wsHopTurn).I("hop_floor", wsHopFloor)
                .I("hop_lane", wsHopLane).I("hop_b_off", wsHopBusyBy[1]).I("hop_b_deck", wsHopBusyBy[2]).I("hop_b_leap", wsHopBusyBy[3])
                .I("hop_b_hold", wsHopBusyBy[4]).I("hop_b_rest", wsHopBusyBy[5]).I("hop_b_board", wsHopBusyBy[6]).I("hop_b_other", wsHopBusyBy[0]);
        }
    }
}
