using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1124 (user 12-20 "규칙 기반 봇으로 연결 해"; JY's handoff multiplayer-bots-handoff.md): the runner on a real match's
    // host - "hosted". The game's link (SteamPawnRushLink.Bots.cs) asks for it through MatchBotBrains.Race while the start is
    // awaited (R1149; once the race had gone before) and joins every seat: the bots, driven here, and the people, watched here (SmartBot.ForSeat, as a person's seat
    // offline) so the bots see and answer them. What the runner does offline as the match's own host is the link's here:
    // the round, the pawns, the checkpoints and the respawns, the mini-games' end, the crown, the result. So hosted:
    //  - no scene load, no spawn, no finish.Register, no respawn teleport (the link puts a bot back and says so: Respawned);
    //  - no rescue teleport (a cheat to anyone watching a real match; JY's handoff 4.3; the safety net's progress clocks do run,
    //    R1149), no stand-ins for the mini-games, no time limit, no end of match;
    //  - no files: the log writes nowhere (BotPlayLog.Off), no memory on disk, no record, no overlay;
    //  - nothing of the host's own game touched: its sound, frame rate, screen overlay and settings stay as they are.
    // The settings are what JY played with on 12-20 (BotPlayConfig.ForHost). Each bot plays only through SetInput and its
    // pad picks, as offline. The frame's bot loop (HostedUpdate) is Update's own, less the offline host's parts: keep the
    // two in step when the bots' steps change.
    public sealed partial class PawnRushBotRunner
    {
        bool hosted;
        Func<bool> hostLive;
        int hostIndex;
        readonly Dictionary<ulong, Bot> hostById = new Dictionary<ulong, Bot>();
        readonly HashSet<Bot> hostFailed = new HashSet<Bot>();

        // The numbers behind -botPeople and -botGait, the host's copies (Tools/BotPlay/people_fit.txt, gait_fit.txt as of
        // bot-cloud 5d8e26da).
        const string HostPeopleFile = "BotPlay/people_fit", HostGaitFile = "BotPlay/gait_fit";

        sealed class HostRace : MatchBotBrains.IRace
        {
            readonly PawnRushBotRunner runner;
            public HostRace(PawnRushBotRunner runner) { this.runner = runner; }
            public void Join(ulong id, RagdollPawn pawn, RagdollDriver driver, int team, int slot, bool bot)
            { if (runner != null) runner.HostJoin(id, pawn, driver, team, slot, bot); }
            public void Leave(ulong id) { if (runner != null) runner.HostLeave(id); }
            public void Respawned(ulong id) { if (runner != null) runner.HostRespawned(id); }
            public void Dispose() { if (runner != null) Destroy(runner.gameObject); }
        }

        /// <summary>MatchBotBrains.Race (HostedBots.Register): the brains of the match in this scene, or null without a round.</summary>
        public static MatchBotBrains.IRace Host(int seed, Func<bool> live)
        {
            var round = FindFirstObjectByType<PawnRushRound>();
            if (round == null) return null;
            // Made inactive so Awake sees it hosted (no log hook, no scene hook).
            var go = new GameObject("BotPlay Match Bots (host)");
            go.SetActive(false);
            var runner = go.AddComponent<PawnRushBotRunner>();
            runner.hosted = true;
            runner.hostLive = live;
            runner.seed = seed;
            runner.config = BotPlayConfig.ForHost(round.TeamSize);
            runner.HostSetUp(round);
            go.SetActive(true);
            return new HostRace(runner);
        }

        void HostSetUp(PawnRushRound r)
        {
            round = r;
            random = new System.Random(seed);
            log = BotPlayLog.Off();
            pilotIdx = -1;
            finish = round.Finish;   // (the link's: read for the crown platform, never registered with nor restarted here)
            sectionNames.Clear();
            foreach (var s in round.Sections) sectionNames.Add(s != null ? s.DisplayName : "?");
            world = new BotWorld { Garden = GardenModel.Find(round), Pilot = false };
            var people = Resources.Load<TextAsset>(HostPeopleFile);
            world.People = BotPeople.FromText(config.People, people != null ? people.text : "", people != null ? "people_fit.txt" : "missing:people_fit.txt");
            var gaitText = Resources.Load<TextAsset>(HostGaitFile);
            world.Gait = BotGait.FromText(gaitText != null ? gaitText.text : "", gaitText != null ? "gait_fit.txt" : "missing:gait_fit.txt");
            if (people == null || gaitText == null) Debug.LogWarning("[BotPlay] host: Resources/BotPlay people_fit or gait_fit missing - the bots play on built-in numbers");
            // (world.Log stays null: the world's own lines are skipped, not built)
        }

        void HostJoin(ulong id, RagdollPawn pawn, RagdollDriver driver, int team, int slot, bool bot)
        {
            if (pawn == null || driver == null || world == null) return;
            if (hostById.ContainsKey(id)) HostLeave(id);
            string name = (team == Teams.White ? "W" : "B") + (slot + 1);
            int index = hostIndex++;
            var b = new Bot
            {
                Index = index, Team = team, Slot = slot, Name = name, Pawn = pawn, Driver = driver,
                Brain = new RouteBot(seed * 31 + index), RespawnAt = pawn.transform.position, RespawnRotation = pawn.transform.rotation,
                Spread = new Vector3((slot % 3 - 1) * 1.6f, 0f, (slot / 3) * 1.6f), ProgressAt = Time.time,
            };
            var persona = BotPersona.ForSlot(seed, team, slot, config.Personas);
            if (!bot)
            {
                // A person: the bots' picture of it (never driven here).
                b.IsSeat = true;
                b.Smart = SmartBot.ForSeat(world, name, team, slot, index, persona, seed * 31 + index);
            }
            else
            {
                var type = HostTyped(ref persona, team, slot);   // (-botTypes: .HostTypes.cs)
                BotPersona.WithMotion(ref persona, seed, team, slot, config.Human);
                b.Smart = new SmartBot(world, name, team, slot, index, persona, new BotMemory(name), seed * 31 + index);
                HostSetMind(b, type);
                Debug.Log($"[BotPlay] host: bot {name} - {persona.Skill} / {persona.Style} / {persona.Social}" + (type != null ? " / " + type.Ko : ""));
            }
            b.Smart.H = config.Human;
            world.Bots.Add(b.Smart);
            bots.Add(b);
            byDriver[driver] = b;
            hostById[id] = b;
        }

        void HostLeave(ulong id)
        {
            if (!hostById.TryGetValue(id, out var b)) return;
            hostById.Remove(id);
            // (what it held goes free for the others: its promotion pad and its mini-game task)
            if (!b.IsSeat)
            {
                PadDrop(b, null);
                padSkipSection.Remove(b);
                MgEnd(b);
                minds.Remove(b);
            }
            bots.Remove(b);
            if (b.Driver != null) byDriver.Remove(b.Driver);
            if (b.Smart != null && world != null) world.Bots.Remove(b.Smart);
            hostFailed.Remove(b);
        }

        // The link put the seat back on its checkpoint. A fall a trigger reported was noted then (Schedule → NoteFall); one
        // the link alone saw (below the world, a flung body) is noted now.
        void HostRespawned(ulong id)
        {
            if (!hostById.TryGetValue(id, out var b)) return;
            if (b.RespawnTime < 0f) NoteFall(b, "reset");
            b.RespawnTime = -1f;
            b.Respawns++;
            if (b.IsSeat) b.Smart?.SeatRespawn();
            else b.Smart?.OnRespawn();
        }

        bool HostLive()
        {
            try { return hostLive != null && hostLive(); }
            catch (Exception) { return false; }
        }

        // A host's budgets, after MakeEyes' own (JY's, R1128). What the bots know of what comes keeps MakeEyes' values - the
        // searches, the marks of a charge (FreshBudgetMs), the decks' solve, the next map made ready. JY tried them all smaller on
        // a Steam host on 12-21, before the pace's clock was found to be the lag, and took them back the same day ("이제 렉은
        // 없는데, 너무 멍청해졌어"): with half the marking a third of a carriage's charge went by unmarked. Smaller here are only the
        // maps no bot waits for (BuildBudgetMs), and what one tick may add for dangers new to it (FreshCapMs).
        void HostBudgets()
        {
            if (world.Way == null) return;
            if (WayWorld.BuildBudgetMs > 0) WayWorld.BuildBudgetMs = 1.5;
            WayMap.FreshCapMs = 4.0;
        }

        // A map bots wait for (the route's rules have them meanwhile, blind to the devices): what a frame's bots have left of
        // MakeEyes' 8 ms, 3 at least. Under 50 fps less: a millisecond off for each such frame, down to the 3, and back .03 for
        // each better one (12-23, a slow PC: 8 ms all the time held it at 37 fps until the map was made).
        const double WaitedMs = 8.0, WaitedLeastMs = 3.0;
        const float WaitedFrame = .02f;
        double waited = WaitedMs;

        // Before the go: most of a frame behind the loading screen, where a long one is seen by nobody (a second and more of it: the
        // start is told 5 s ahead, the screen opens 3.5 s ahead), then WaitedMs whatever the frame rate - 3, 2, 1 is counted and
        // nobody moves. On a PC whose frame is long anyway WaitedRoom fell to its 3 ms in the first moments, and the first section's
        // maps (2 - 3 s of a laptop's work) came 5 - 10 s into the race: until then the bots go by the route, blind to the devices.
        const double CoveredMs = 30.0;

        double WaitedRoom(double spent)
        {
            waited = Time.unscaledDeltaTime > WaitedFrame ? Math.Max(WaitedLeastMs, waited - 1.0) : Math.Min(WaitedMs, waited + 0.03);
            return Math.Max(WaitedLeastMs, waited - spent);
        }

        // Update's bot loop on a real match's host.
        void HostedUpdate()
        {
            if (round == null || world == null) return;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            float now = Time.time;
            if (!HostLive())
            {
                // Before the go, after the finish, or this PC no longer hosting: the bots stand.
                foreach (var b in bots) if (!b.IsSeat && b.Pawn != null) b.Pawn.SetInput(default);
                HostReady(began);
                return;
            }
            if (!racing)
            {
                racing = true;
                raceAt = now;
                if (config.Eyes && config.Smart && !eyesMade)
                {
                    MakeEyes();
                    HostBudgets();
                    eyesMade = true;
                }
                foreach (var b in bots) b.ProgressAt = now;
                double made = MsSince(began);
                if (made >= 25.0) SectionPlaytest.Mark($"봇 두뇌 만들기 {made:0}ms", once: false);
                return;
            }
            float clock = RaceClock;
            float dt = Time.deltaTime;
            world.Clock = clock;
            world.Roles(ObstacleClock.Now);
            if (world.Eyes != null) world.Eyes.Tick(world.Bots);
            if (world.Way != null) world.Way.Tick();
            // (as Update, round 26: the order turns by one each physics step, so no team always plans and claims first;
            // -botFixedOrder: one order)
            int nBots = bots.Count, turn = FixedOrder || nBots == 0 ? 0 : fixedSteps % nBots;
            for (int bi = 0; bi < nBots; bi++)
            {
                var b = bots[(bi + turn) % nBots];
                if (b.Pawn == null || hostFailed.Contains(b)) continue;
                try { HostStep(b, now, clock, dt); }
                catch (Exception e)
                {
                    // One bot's brain failing stops that bot (it stands), not the match or the other bots.
                    hostFailed.Add(b);
                    Debug.LogWarning($"[BotPlay] host: {b.Name} stopped - {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
                    if (!b.IsSeat && b.Pawn != null) b.Pawn.SetInput(default);
                }
            }
            if (world.Way != null)
            {
                WayWorld.WantedBuildMs = WaitedRoom(MsSince(began));
                world.Way.Builds();
            }
            // (R1149: for the "[끊김]" lines of the player's log - how much of a long frame was the bots', and what of the maps took
            // long in it)
            double spent = MsSince(began);
            if (spent >= 25.0) SectionPlaytest.Mark($"봇 두뇌 {spent:0}ms" + (WayWorld.SpikeFrame == Time.frameCount ? " (" + WayWorld.SpikeNote + ")" : ""), once: false);
        }

        // R1149: before the go (3, 2, 1 being counted): the eyes, and the first section's maps a piece at a time, kept up with the
        // clock once they are there. At the go the bots only start - and have their maps from the first step, not some seconds on.
        void HostReady(long began)
        {
            if (racing || !config.Eyes || !config.Smart || bots.Count == 0) return;
            if (!eyesMade)
            {
                eyesMade = true;   // (tried once: a fault in it is not met again in every frame of the wait - the bots go by the route, as ever)
                MakeEyes();
                HostBudgets();
                double made = MsSince(began);
                if (made >= 25.0) SectionPlaytest.Mark($"봇 두뇌 만들기 {made:0}ms", once: false);
                return;
            }
            if (world.Eyes != null) world.Eyes.Tick(world.Bots);   // (what moves, and how: known as the maps are made)
            if (world.Way == null) return;
            world.Way.Ready();
            WayWorld.WantedBuildMs = Math.Max(WaitedLeastMs, (LoadingScreenView.Showing ? CoveredMs : WaitedMs) - MsSince(began));
            world.Way.Builds();
        }

        static double MsSince(long began) => (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        void HostStep(Bot b, float now, float clock, float dt)
        {
            HostFallWatch(b);
            NotePlace(b, now);
            Navigate(b, clock, out var target, out bool wait);
            b.Waiting = wait;
            if (b.Smart != null && world.Eyes != null) b.Smart.EyesRoute(b.EyesRoute, b.EyesAlong, b.EyesSection, b.EyesRoute == b.EyesOwn);
            if (b.IsSeat)
            {
                // A person: only seen (its own PC gives its input).
                b.Smart?.Observe(b.Pawn, clock, dt);
                WatchState(b, clock);
                SafetyNet(b, now, clock);
                return;
            }
            var input = b.Smart != null ? b.Smart.Step(b.Pawn, target, wait, clock, dt) : b.Brain.Step(b.Pawn, target, wait, clock, dt);
            if (!StablesStep(b, clock, ref input) && !RampartTowerStep(b, clock, ref input) && !RampartCraneStep(b, clock, ref input)) RouteClimbStep(b, clock, ref input);
            KnightStep(b, clock, ref input);
            VaultCoinsStep(b, clock, ref input);
            VaultBridgeStep(b, clock, ref input);
            VaultClimbStep(b, clock, ref input);
            VaultScalesStep(b, clock, ref input);
            if (!PadStep(b, clock, ref input)) MiniGameStep(b, clock, ref input);   // (a promotion pad first: .Pads.cs)
            MindStep(b, clock, dt, ref input);
            HumanTouch(b, clock, dt, ref input);
            HumanStill(b, dt, input);
            b.Pawn.SetInput(input);
            WatchState(b, clock);
            Promote(b, now, clock);
            // (R1149: the progress clocks only - who gets on may scuffle again, SmartBot.WsBrawled, and a climb waits for a bot that
            // stands. Without them a bot in a real match left everybody alone after its second scuffle. The net's rescue stays off)
            SafetyNet(b, now, clock);
        }

        // CheckRespawn's look without its teleport: a body below the world, not finite or flung is the link's to put back
        // (SteamPawnRushLink.CheckRespawn, at once); it is noted here if this frame sees it first.
        void HostFallWatch(Bot b)
        {
            var hips = b.Pawn.Hips;
            if (hips == null || b.RespawnTime >= 0f) return;
            var v = hips.linearVelocity;
            string cause = hips.position.y < FallLimit ? "below_world" : !b.Pawn.IsFinite() ? "not_finite"
                : !b.Pawn.OuterFlying && PawnRushRunaway.Flung(v.x, v.y, v.z) ? "flung" : null;
            if (cause == null) return;
            NoteFall(b, cause);
            b.RespawnTime = Time.time;
        }
    }
}
