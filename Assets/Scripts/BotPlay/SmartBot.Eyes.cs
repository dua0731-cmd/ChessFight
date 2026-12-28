using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // -botEyes (Tools/BotPlay/EYES_SPEC.md, step 1, 2026-12-17): the smart bot crosses every race section, the water
    // garden included, by the eyes (EyesPilot) instead of the garden's own beat-by-beat plans. Down it lies or taps up
    // after its own dive; held it struggles (in world space, the nearest opponent as the captor); waiting at a station or
    // on the crown it stands as the route bot does; at the start it waits its reaction. The habit hooks (gait, social,
    // gangs, keys) stay off. In the garden its stage is still noted for the log (bot_stage, garden_done).
    public sealed partial class SmartBot
    {
        EyesPilot eyesPilot;
        readonly int eyesSeed;
        List<Vector3> eyesRoute;
        float eyesAlong;
        int eyesSection = -1;
        double eyesErrorAt;
        WayPilot wayPilot;         // -botWay (PLANNER_SPEC.md)
        bool eyesOwnWay;           // the way is a straight line to a point off the route (the crown, the last exit)

        // The runner's route for this frame: the polyline the bot follows, its metres along it, the section it belongs to.
        public void EyesRoute(List<Vector3> route, float along, int section, bool own = false)
        {
            eyesOwnWay = own;
            eyesRoute = route;
            eyesAlong = along;
            eyesSection = section;
        }

        public EyesPilot EyesPilotOf => eyesPilot;
        public WayPilot WayPilotOf => wayPilot;
        public void WayReset(string why) => wayPilot?.Reset(why);

        PawnInput EyesStep(RagdollPawn pawn, Vector3 routeTarget, bool routeWait, float clock, float dt)
        {
            T = GardenModel.Now;
            if (pawn != null) pawn.FaceHoldRate = 0f;
            if (pawn == null || pawn.Hips == null) return route.Step(pawn, routeTarget, routeWait, clock, dt);
            if (eyesPilot == null) eyesPilot = new EyesPilot(world, Name, P, eyesSeed);
            EyesGarden(pawn);
            EyesBody(pawn);
            if (pawn.State != PawnState.Active) return Down(pawn);
            if (pawn.BeingHeld) return EyesStruggle(pawn);
            heldSince = -1;
            if (!routeWait && BasketStep(pawn, out var basket)) return basket;   // (the King's cabinet's baskets: SmartBot.Baskets.cs)
            if (!routeWait && CabinetStep(pawn, out var cabinet)) return cabinet;   // (its flip boards and scroll reels: SmartBot.Cabinet.cs)
            if (PocketStep(pawn, out var pocket)) return pocket;   // (the portrait gallery's servants' way: SmartBot.Pocket.cs)
            if (routeWait || eyesRoute == null)
            {
                // (the start's reaction while the route is walked too: in real time the first section's map is made in the
                // race's first seconds, and its route is walked meanwhile - WayWorld.Unready, 12-18)
                if (!routeWait && StartWait(clock)) { Intent = "출발 신호에 반응하기"; return default; }
                if (!routeWait && TypewriterStep(pawn, out var keys)) return keys;   // (the royal library's typewriter: SmartBot.Typewriter.cs)
                if (!routeWait && ChessStep(pawn, out var chess)) return chess;   // (the royal library's giant chess board: SmartBot.Chess.cs)
                if (!routeWait && WayBackStep(pawn, routeTarget, out var back)) return back;   // (a fall off the route: SmartBot.WayBack.cs)
                if (!routeWait && ConveyorStep(pawn, out var ride)) return ride;   // (the war room's conveyor: SmartBot.Conveyor.cs)
                if (!routeWait && GateStep(pawn, routeTarget, out var door)) return door;   // (a door pushed open: SmartBot.Gate.cs)
                Intent = routeWait ? "자리에서 기다리기" : "다음 구간으로";
                RouteQuiet(pawn, routeWait);
                return route.Step(pawn, routeTarget, routeWait, clock, dt);
            }
            if (StartWait(clock)) { Intent = "출발 신호에 반응하기"; return default; }
            PawnInput input = default;
            bool dived, jumped;
            if (world.Way != null && RouteHelp(pawn, routeTarget, out input)) return input;   // (SmartBot.RouteHelp.cs)
            if (world.Way != null)
            {
                // (the social layer's time, all bots summed: frame_stats' soc_ms_s in real time)
                long wsT0 = System.Diagnostics.Stopwatch.GetTimestamp();
                bool social = WaySocial(pawn, out input);
                SocialTicks += System.Diagnostics.Stopwatch.GetTimestamp() - wsT0;
                HostBotCost.Inside("social", wsT0);
                if (social) { wayPilot.Track(pawn, T); return input; }
            }
            long inWay = HostBotCost.Now;
            bool led = world.Way != null && WayStep(pawn, dt, out input);
            HostBotCost.Inside("way", inWay);
            if (led) return input;
            try { input = eyesPilot.Step(pawn, eyesRoute, eyesAlong, routeTarget, eyesSection, T, clock, dt, out dived, out jumped); }
            catch (System.Exception e)
            {
                // (a fault in the pilot: this frame by the route bot's rules, the fault logged every 5 s at most)
                if (T >= eyesErrorAt)
                {
                    eyesErrorAt = T + 5.0;
                    world.Line("eyes_error")?.S("bot", Name).S("what", "pilot").S("msg", e.GetType().Name + ": " + e.Message)
                         .S("at", e.StackTrace != null && e.StackTrace.Length > 300 ? e.StackTrace.Substring(0, 300) : e.StackTrace).End();
                }
                world.Fault(Name + "'s eyes pilot", e);
                eyesPilot.Reset("error");
                return route.Step(pawn, routeTarget, false, clock, dt);
            }
            if (eyesPilot.RouteRules) input = route.Step(pawn, routeTarget, false, clock, dt);
            Intent = eyesPilot.Intent;
            if (jumped) Jumps++;
            if (dived)
            {
                Dives++;
                ownDive = true;
                tapUp = true;
                divedAt = T;
            }
            return input;
        }

        // (r24-mr39: at the garden's boats bots stood 40 s with "다음 구간으로" and no way line - the route walker, not the
        // pilot, had them. Every 10 s one stands there walked by the route: route_quiet, with why the route has it)
        Vector3 routeQuietFrom;
        double routeQuietAt = -1;

        void RouteQuiet(RagdollPawn pawn, bool routeWait)
        {
            var at = pawn.Hips.position;
            at.y = 0f;
            if (routeQuietAt < 0 || T - routeQuietAt > 12.0 || (at - routeQuietFrom).magnitude > 1f) { routeQuietAt = T; routeQuietFrom = at; return; }
            if (T - routeQuietAt < 10.0) return;
            routeQuietAt = T;
            world.Line("way_route_quiet")?.S("bot", Name).I("sec", eyesSection).S("why", routeWait ? "route_wait" : eyesRoute == null ? "no_eyes_route" : "?")
                 .B("own_way", eyesOwnWay).V("pos", pawn.Hips.position).End();
        }

        // -botWay: the way planner steers; false where it knows no way (the eyes steer then, as they do without it).
        bool WayStep(RagdollPawn pawn, float dt, out PawnInput input)
        {
            input = default;
            if (eyesOwnWay) return false;
            if (wayPilot == null) wayPilot = new WayPilot(world, Name, Team, P, eyesSeed);
            bool dived, jumped;
            try { input = wayPilot.Step(pawn, eyesSection, T, dt, out dived, out jumped); }
            catch (System.Exception e)
            {
                if (T >= eyesErrorAt)
                {
                    eyesErrorAt = T + 5.0;
                    world.Line("way_error")?.S("bot", Name).S("what", "pilot").S("msg", e.GetType().Name + ": " + e.Message)
                         .S("at", e.StackTrace != null && e.StackTrace.Length > 400 ? e.StackTrace.Substring(0, 400) : e.StackTrace).End();
                }
                world.Fault(Name + "'s way pilot in section " + (eyesSection + 1), e);
                wayPilot.Faulted();
                return false;
            }
            if (wayPilot.Lost) return false;
            Intent = wayPilot.Intent;
            if (evadeJump)
            {
                // (over one that comes sliding at its feet: SmartBot.Prey.cs)
                evadeJump = false;
                if (!dived && pawn.Grounded) { input.jump = jumped = true; Intent = "다이빙 뛰어넘기"; }
            }
            if (jumped) Jumps++;
            if (dived)
            {
                Dives++;
                ownDive = true;
                tapUp = true;
                divedAt = T;
            }
            return true;
        }

        // Knock-downs (the pilot's plan goes) and getting up.
        void EyesBody(RagdollPawn pawn)
        {
            var state = pawn.State;
            if (state == PawnState.Ragdoll && lastState == PawnState.Active && !ownDive) { eyesPilot.Reset("down"); wayPilot?.Reset("down"); WsKnocked(); }
            if (state == PawnState.Active && lastState != PawnState.Active) ownDive = false;
            lastState = state;
        }

        // The garden's stages for the log only: bot_stage lines, the garden's in and out times (the pilot's end), garden_done.
        void EyesGarden(RagdollPawn pawn)
        {
            var garden = world.Garden;
            if (garden == null) return;
            pL = garden.L(pawn.Hips.position);
            vL = garden.LDir(pawn.Hips.linearVelocity);
            Local = pL;
            LocalVel = vL;
            var stage = garden.StageAt(pL);
            if (stage == Stage) return;
            if (Stage == GardenStage.None && stage != GardenStage.None && GardenIn < 0f) GardenIn = clock;
            if (stage == GardenStage.Exit && GardenOut < 0f)
            {
                GardenOut = clock;
                world.Line("garden_done")?.S("bot", Name).I("team", Team).S("persona", P.ToString())
                     .F("seconds", GardenOut - Mathf.Max(0f, GardenIn), "0.#").I("fails", Fails).I("dives", Dives).I("jumps", Jumps)
                     .F("wait_s", eyesPilot != null ? eyesPilot.WaitSeconds : 0f, "0.#").B("eyes", true).End();
            }
            world.Line("bot_stage")?.S("bot", Name).S("from", Stage.ToString()).S("to", stage.ToString()).V("pos", pL).End();
            Stage = stage;
        }

        // Held: as Struggle, in world space - away from the nearest opponent within 2 m (or against its facing), along the
        // edge or back when away is no floor; clicks after the moment's surprise, every third with a jump. At a run as soon as that
        // is over, and along with the hand when it has gone over (R1155: SmartBot.Grip.cs).
        PawnInput EyesStruggle(RagdollPawn pawn)
        {
            var input = default(PawnInput);
            Intent = "잡혀서 버둥대기";
            if (heldSince < 0) { heldSince = T; heldDelay = .6 + 1.2 * rng.NextDouble(); heldOver = -1; }
            Vector3 hips = pawn.Hips.position;
            SmartBot by = null;
            float best = 2f;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team == Team || o.Pawn == null || o.Pawn.Hips == null) continue;
                float d = Flat(o.Pawn.Hips.position - hips).magnitude;
                if (d < best) { best = d; by = o; }
            }
            Vector3 away = by != null ? Flat(hips - by.Pawn.Hips.position) : -Flat(pawn.Facing);
            away = away.sqrMagnitude > .0001f ? away.normalized : Vector3.forward;
            var pull = away;
            var eyes = world.Eyes;
            Vector3 feet = hips - Vector3.up * pawn.standHeight;
            if (eyes != null && !eyes.StaticFloor(feet + away * 1.1f, out _))
            {
                var side = Vector3.Cross(Vector3.up, away);
                if (eyes.StaticFloor(feet + side * 1.1f, out _)) pull = side;
                else if (eyes.StaticFloor(feet - side * 1.1f, out _)) pull = -side;
                else pull = -away;
            }
            input.move = pull;
            if (HeldGetsUp(pawn)) input.move = -away;
            if (T - heldSince < heldDelay) return input;
            input.sprint = !Novice;
            if (T >= nextTap)
            {
                nextTap = T + P.TapEvery * (.65 + .3 * rng.NextDouble());
                tapCount++;
                input.shove = true;
                input.jump = tapCount % 3 == 0;
            }
            return input;
        }

        // eyes_summary: the pilot's counts (null when it never planned).
        public void EyesSummary(BotPlayLog line)
        {
            if (line == null) return;
            line.S("bot", Name).I("team", Team).S("persona", P.ToString()).I("fails", Fails).I("dives", Dives).I("jumps", Jumps);
            if (eyesPilot != null) eyesPilot.Summary(line);
            if (wayPilot != null) wayPilot.Summary(line);
            WaySocialSummary(line);
            line.End();
        }
    }
}
