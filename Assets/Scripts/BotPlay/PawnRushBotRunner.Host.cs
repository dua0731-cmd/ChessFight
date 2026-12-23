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
    // host - "hosted". The game's link (SteamPawnRushLink.Bots.cs) asks for it through MatchBotBrains.Race once the race has
    // gone and joins every seat: the bots, driven here, and the people, watched here (SmartBot.ForSeat, as a person's seat
    // offline) so the bots see and answer them. What the runner does offline as the match's own host is the link's here:
    // the round, the pawns, the checkpoints and the respawns, the mini-games' end, the crown, the result. So hosted:
    //  - no scene load, no spawn, no finish.Register, no respawn teleport (the link puts a bot back and says so: Respawned);
    //  - no rescue teleport (a cheat to anyone watching a real match; JY's handoff 4.3): a stuck bot works itself free and at
    //    the last asks for a person's R (R1150, .Unstick.cs); the safety net only keeps its progress clock. No stand-ins for
    //    the mini-games, no time limit, no end of match;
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
            public PawnRushBotRunner Runner => runner;   // (R1128: the bench's world log, PawnRushBotRunner.HostBench.cs)
            public void Join(ulong id, RagdollPawn pawn, RagdollDriver driver, int team, int slot, bool bot)
            { if (runner != null) runner.HostJoin(id, pawn, driver, team, slot, bot); }
            public void Leave(ulong id) { if (runner != null) runner.HostLeave(id); }
            public void Respawned(ulong id) { if (runner != null) runner.HostRespawned(id); }
            public bool WantsBack(ulong id) => runner != null && runner.hostById.TryGetValue(id, out var b) && runner.WantsBack(b);
            public void SentBack(ulong id)
            {
                if (runner == null || !runner.hostById.TryGetValue(id, out var b)) return;
                b.Unstick.Ladder.Reset();
                b.Unstick.Asked = true;
                b.Unstick.Backs++;
            }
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
            thinkAt.Remove(b);
            thoughtAt.Remove(b);
        }

        // The link put the seat back on its checkpoint. A fall a trigger reported was noted then (Schedule → NoteFall); one
        // the link alone saw (below the world, a flung body) is noted now.
        void HostRespawned(ulong id)
        {
            if (!hostById.TryGetValue(id, out var b)) return;
            if (b.RespawnTime < 0f && !b.Unstick.Asked) NoteFall(b, "reset");
            b.Unstick.Asked = false;
            b.Unstick.Ladder.Reset();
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

        // R1128: what the loop below costs the host's frames, a line every 10 s in the Player.log (HostBotCost.cs). The parts:
        const int CRoles = 0, CEyes = 1, CWayTick = 2, CNav = 3, CThink = 4, CRooms = 5, CMind = 6, CHuman = 7, CInput = 8,
                  CPeople = 9, CBuilds = 10;
        static readonly string[] CostParts =
            { "roles", "eyes", "way_tick", "nav", "think", "rooms", "mind", "human", "input", "people", "way_build" };
        const int CPlan = 0, CSocial = 1;   // inside think: the way's plans and the social layer (their own counters)
        HostBotCost cost;
        int costSteps;
        double costPlan0, costSocial0;

        // R1128 (user 12-21, JY's 3v3 on a Steam host lagged; measured first, HostBotCost): each bot thinks ThinkHz times a
        // second, as the bots were made and measured (the bot runs' -botFrame 30), not every frame - at 60 - 150 frames a
        // second that was 2 - 5 times the work. The bots' turns are spread over the frames (a 6v6's eleven bots: three or four
        // a frame at 100 fps). Between two thinks a bot's input stays as it was given (SetInput keeps the held keys; a press
        // is one physics step's, RagdollPawn).
        // (12-21, once the lag was found to be the mind's clock (Mind.cs) and fixed, JY's Steam test: "이제 렉은 없는데, 너무
        // 멍청해졌어. 훨씬 더 봇같아졌고" - every frame again, as R1124 shipped: a bot whose plan is due waits a frame for the
        // budget (WayWorld.PlanRoom), not a think. The bench's 6v6 seed 1000: 58 downs, 34 falls, 22 lost with the slices and
        // the small budgets against 40, 27, 13 without. -botHostThinkSlices: ThinkHz a second, to compare)
        const float ThinkHz = 30f;
        static readonly bool HostEveryFrame = Array.IndexOf(BotPlayConfig.Args, "-botHostThinkSlices") < 0;
        readonly Dictionary<Bot, float> thinkAt = new Dictionary<Bot, float>(), thoughtAt = new Dictionary<Bot, float>();

        // This bot's turn this frame (and the time since its last one: its step's dt).
        bool ThinkDue(Bot b, float now, ref float dt)
        {
            if (HostEveryFrame) return true;
            const float gap = 1f / ThinkHz;
            if (!thinkAt.TryGetValue(b, out float at)) at = now;   // (joined since the go: at once)
            if (now < at)
            {
                cost.Skips++;
                return false;
            }
            dt = thoughtAt.TryGetValue(b, out float last) ? Mathf.Clamp(now - last, .001f, .25f) : gap;
            thoughtAt[b] = now;
            at += gap;
            if (at <= now) at = now + gap * .5f;   // (a slow frame: back in step, not a run of catch-up thinks)
            thinkAt[b] = at;
            return true;
        }

        // Spread floor construction and hazard refresh over frames. Keep full-rate motor input
        // and the regular search budget, since missing a takeoff is more expensive than steering.
        static readonly bool SmallHostBudgets = Array.IndexOf(BotPlayConfig.Args, "-botHostSmallBudgets") >= 0;
        void HostBudgets()
        {
            if (world.Way == null) return;
            if (SmallHostBudgets) WayWorld.PlanBudgetMs = 2.5;
            if (WayWorld.BuildBudgetMs > 0) WayWorld.BuildBudgetMs = 1.5;
            WayWorld.WantedBuildMs = 3.0;
            WayWorld.WarmBudgetMs = 1.5;
            WayMap.FreshBudgetMs = 1.5;
            WayMap.SolveBudgetMs = SmallHostBudgets ? 1.5 : 2.0;
            WayMap.FreshCapMs = 4.0;
        }

        // Update's bot loop on a real match's host.
        void HostedUpdate()
        {
            if (round == null || world == null) return;
            float now = Time.time;
            if (!HostLive())
            {
                // Before the go, after the finish, or this PC no longer hosting: the bots stand.
                foreach (var b in bots) if (!b.IsSeat && b.Pawn != null) b.Pawn.SetInput(default);
                return;
            }
            if (cost == null)
                cost = new HostBotCost("pawnrush", CostParts, new[] { "way plans", "social" })
                {
                    SlowNote = f => WayWorld.SpikeFrame == f ? WayWorld.SpikeNote : null
                };
            if (!racing)
            {
                racing = true;
                raceAt = now;
                if (config.Eyes && config.Smart && !eyesMade)
                {
                    long e0 = HostBotCost.Now;
                    MakeEyes();
                    HostBudgets();
                    eyesMade = true;
                    cost.Once("race start: the eyes and the way maps", (HostBotCost.Now - e0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                }
                // (the turns spread over one think's frames from the go)
                for (int i = 0; i < bots.Count; i++)
                {
                    bots[i].ProgressAt = now;
                    thinkAt[bots[i]] = now + i / ThinkHz / Math.Max(1, bots.Count);
                }
                costSteps = fixedSteps;
                return;
            }
            float clock = RaceClock;
            long t = HostBotCost.Now;
            world.Clock = clock;
            world.Roles(ObstacleClock.Now);
            t = cost.Lap(CRoles, t);
            if (world.Eyes != null) world.Eyes.Tick(world.Bots);
            t = cost.Lap(CEyes, t);
            if (world.Way != null) world.Way.Tick();
            t = cost.Lap(CWayTick, t);
            // (as Update, round 26: the order turns by one each physics step, so no team always plans and claims first;
            // -botFixedOrder: one order)
            int nBots = bots.Count, turn = FixedOrder || nBots == 0 ? 0 : fixedSteps % nBots, nSeats = 0;
            for (int bi = 0; bi < nBots; bi++)
            {
                var b = bots[(bi + turn) % nBots];
                if (b.IsSeat) nSeats++;
                if (b.Pawn == null || hostFailed.Contains(b)) continue;
                float dt = Time.deltaTime;
                if (!ThinkDue(b, now, ref dt)) continue;
                try { t = HostStep(b, now, clock, dt, t); }
                catch (Exception e)
                {
                    // One bot's brain failing stops that bot (it stands), not the match or the other bots.
                    hostFailed.Add(b);
                    Debug.LogWarning($"[BotPlay] host: {b.Name} stopped - {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
                    if (!b.IsSeat && b.Pawn != null) b.Pawn.SetInput(default);
                    t = HostBotCost.Now;
                }
            }
            if (world.Way != null) world.Way.Builds();
            cost.Lap(CBuilds, t);
            CostFrame(nBots - nSeats, nSeats);
        }

        // The frame's physics steps and the counters kept elsewhere (the plans, the social layer), into the cost.
        void CostFrame(int nBots, int nSeats)
        {
            cost.Seats(nBots, nSeats);
            for (; costSteps < fixedSteps; costSteps++) cost.Step();
            double plan = world.Way != null ? world.Way.PlanMs : 0.0, social = SmartBot.SocialMs;
            cost.Extra(CPlan, plan - costPlan0);
            cost.Extra(CSocial, social - costSocial0);
            costPlan0 = plan;
            costSocial0 = social;
        }

        long HostStep(Bot b, float now, float clock, float dt, long t)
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
                return cost.Lap(CPeople, t);
            }
            t = cost.Lap(CNav, t);
            var input = b.Smart != null ? b.Smart.Step(b.Pawn, target, wait, clock, dt) : b.Brain.Step(b.Pawn, target, wait, clock, dt);
            t = cost.Lap(CThink, t);
            if (!StablesStep(b, clock, ref input) && !RampartTowerStep(b, clock, ref input) && !RampartCraneStep(b, clock, ref input)) RouteClimbStep(b, clock, ref input);
            KnightStep(b, clock, ref input);
            VaultCoinsStep(b, clock, ref input);
            VaultBridgeStep(b, clock, ref input);
            VaultClimbStep(b, clock, ref input);
            VaultScalesStep(b, clock, ref input);
            if (!PadStep(b, clock, ref input)) MiniGameStep(b, clock, ref input);   // (a promotion pad first: .Pads.cs)
            t = cost.Lap(CRooms, t);
            MindStep(b, clock, dt, ref input);
            t = cost.Lap(CMind, t);
            HumanTouch(b, clock, dt, ref input);
            SkillStep(b, clock, ref input);
            UnstickStep(b, now, dt, ref input);   // (R1150: .Unstick.cs)
            HumanStill(b, dt, input);
            t = cost.Lap(CHuman, t);
            b.Pawn.SetInput(input);
            WatchState(b, clock);
            Promote(b, now, clock);
            SafetyNet(b, now, clock);   // (its progress clock; it moves nobody here)
            return cost.Lap(CInput, t);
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
