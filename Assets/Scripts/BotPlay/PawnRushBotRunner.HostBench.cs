using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1128 (user 12-21: the bots' lag on a real match's host, measured before it is fixed): -botHostBench <seconds> - the
    // host's own bot loop (HostedUpdate, PawnRushBotRunner.Host.cs) run and measured on one PC, without Steam. An offline bot
    // match (-botMatch pawnrush -botRealtime, best with -botBrain route so this runner makes no eyes or maps of its own) sets
    // the race up; at the go its seats are handed to a hosted runner (Host, as SteamPawnRushLink.SyncBotBrains does), which
    // drives the bots exactly as on a real host and writes its cost lines (HostBotCost) to the Player.log. This runner keeps
    // the link's part: a fall, the water or a kill volume puts the pawn back on its checkpoint (CheckRespawn) and the hosted
    // runner hears of it (Respawned). A -botSeat seat joins as a person (it stands: nobody plays it). No rescue, no stand-in
    // for the mini-games, no end of the match: after the seconds the game quits (BotHostBench).
    // R1156: what the run was like goes to bench.json in -botOut (.HostBenchBook.cs), and with -botHostBenchTrace every
    // pawn's way to trace.bin.gz (BenchTrace.cs). -botHostBenchNoBrains: the pawns stand, nobody drives them - the frames
    // without bots. These files use only what main's bots of 4c863f62 have too, so both are measured by the same code
    // (Tools/BotBench).
    public sealed partial class PawnRushBotRunner
    {
        internal static readonly float BenchSeconds = BenchArg();
        static readonly bool BenchNoBrains = Array.IndexOf(BotPlayConfig.Args, "-botHostBenchNoBrains") >= 0;

        static float BenchArg()
        {
            var args = BotPlayConfig.Args;
            int i = Array.IndexOf(args, "-botHostBench");
            if (i < 0) return 0f;
            return i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                       System.Globalization.CultureInfo.InvariantCulture, out float s) && s > 0f ? s : 300f;
        }

        // The hosted runners' loop, timed in a bench whatever it holds (Stopwatch ticks since the start).
        internal static long BenchBotTicks;

        void HostedFrame()
        {
            if (BenchSeconds <= 0f) { HostedUpdate(); return; }
            long t = System.Diagnostics.Stopwatch.GetTimestamp();
            HostedUpdate();
            BenchBotTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t;
        }

        // The run's own (offline) runner, the one Boot made.
        internal static PawnRushBotRunner BenchOffline()
        {
            foreach (var r in FindObjectsByType<PawnRushBotRunner>(FindObjectsSortMode.None))
                if (!r.hosted) return r;
            return null;
        }

        internal bool BenchReady => !hosted && round != null && racing && !ending && bots.Count > 0;
        internal float BenchStand => bots.Count > 0 && bots[0].Pawn != null ? bots[0].Pawn.standHeight : 0f;   // (RouteAnnotator)

        sealed class BenchSeat
        {
            public Bot Bot;      // the offline runner's: its checkpoint and its way back
            public Bot Host;     // the hosted runner's: what drives it (null: nothing does)
            public ulong Id;
            public BenchBook Book;
            public bool Asked;   // on its way back at its own asking (WantsBack)
        }

        readonly List<BenchSeat> benchSeats = new List<BenchSeat>();
        MatchBotBrains.IRace benchRace;
        BotPlayLog benchLog;
        BenchTrace benchTrace;

        // The go: every seat to a hosted runner, as the link does; this runner's Update then stops at its empty bot list.
        internal bool BenchHandOver()
        {
            PawnRushBotRunner host = null;
            if (!BenchNoBrains)
            {
                benchRace = Host(seed, () => true);
                if (benchRace == null) return false;
                host = (benchRace as HostRace)?.Runner;
            }
            foreach (var b in bots)
            {
                if (b.Pawn == null || b.Driver == null) continue;
                var s = new BenchSeat { Bot = b, Id = (ulong)(b.Index + 1), Book = new BenchBook() };
                benchSeats.Add(s);
                if (benchRace != null) benchRace.Join(s.Id, b.Pawn, b.Driver, b.Team, b.Slot, !b.IsSeat);
                else b.Pawn.SetInput(default);
                if (host != null) host.hostById.TryGetValue(s.Id, out s.Host);
            }
            bots.Clear();
            // -botHostBenchLog: the hosted world's own lines (way_map, way_rebuild, way_caught, way_swap, way_spike,
            // way_build_spike ...) to host_world.jsonl in -botOut. A real host has none (world.Log null); bench only.
            if (Array.IndexOf(BotPlayConfig.Args, "-botHostBenchLog") >= 0 && host != null && host.world != null && !string.IsNullOrEmpty(config.Out))
            {
                benchLog = new BotPlayLog(System.IO.Path.Combine(config.Out, "host_world.jsonl"));
                host.world.Log = benchLog;
            }
            if (Array.IndexOf(BotPlayConfig.Args, "-botHostBenchTrace") >= 0 && !string.IsNullOrEmpty(config.Out))
            {
                benchTrace = new BenchTrace(System.IO.Path.Combine(config.Out, "trace.bin.gz"), round, seed, config.TeamSize);
                foreach (var s in benchSeats) benchTrace.Add(s.Bot.Name, s.Bot.Team, s.Bot.Pawn);
            }
            int people = 0;
            foreach (var s in benchSeats) if (s.Bot.IsSeat) people++;
            Debug.Log($"[BotPlay] host bench (R1128): {benchSeats.Count - people} {(BenchNoBrains ? "pawns nobody drives" : "bots")} and {people} people handed to a hosted runner, "
                      + $"seed {seed}, {BenchSeconds:0} s of {(config.Realtime ? "real" : "simulated")} time");
            return true;
        }

        // -botFilm: whom the camera goes behind.
        internal List<BotFilm.Actor> BenchActors()
        {
            var all = new List<BotFilm.Actor>();
            BotFilm.Clock = () => RaceClock;
            foreach (var s in benchSeats)
            {
                var k = s.Book;
                if (!s.Bot.IsSeat)
                    all.Add(new BotFilm.Actor
                    {
                        Name = s.Bot.Name, Pawn = s.Bot.Pawn, Far = () => k.Best * 10000f + k.BestAlong,
                        Through = () => pilotIdx < 0 || pilotIdx == round.Sections.Count - 1 ? k.Crown >= 0f : BenchThrough(k, pilotIdx),
                        Does = () => BenchDeed(s.Host),
                    });
            }
            return all;
        }

        // (b: the hosted runner's, the one with a mind of its own)
        BotFilm.Deed BenchDeed(Bot b)
        {
            if (b == null) return default;
            if (benchRace is HostRace race && race.Runner != null)
                foreach (var turn in race.Runner.skillTurns)
                    if (turn.Owner == b && turn.Target != null && turn.AgainAt > 0f && RaceClock >= turn.AgainAt - .2f && RaceClock - turn.AgainAt < 1.4f) return new BotFilm.Deed { Weight = 3.5f, Other = turn.Target, What = "스킬" };
            if (b.Smart == null) return default;
            float w = b.Smart.Doing(out var other, out var what);
            return new BotFilm.Deed { Weight = w, Other = other, What = what };
        }

        // The bench's end: its world log closed (taken off the world first - the frame's last lines go nowhere).
        internal void BenchClose()
        {
            benchTrace?.Dispose();
            benchTrace = null;
            if (benchLog == null) return;
            if (benchRace is HostRace race && race.Runner != null && race.Runner.world != null) race.Runner.world.Log = null;
            benchLog.Dispose();
            benchLog = null;
        }

        // Every frame: the link's respawns (SteamPawnRushLink.CheckRespawn, then Respawned).
        internal void BenchLinkStep()
        {
            // (-nographics: the ballroom mirror's probe goes before it renders, as Update does - its early return skips it here)
            if (Time.time >= nextSweep) { nextSweep = Time.time + 1f; HeadlessSweep(); benchLog?.Flush(); }
            float clock = RaceClock;
            foreach (var s in benchSeats)
            {
                var b = s.Bot;
                if (b.Pawn == null || b.Pawn.Hips == null) continue;
                int r0 = b.Respawns;
                CheckRespawn(b, clock);
                bool back = b.Respawns != r0;
                if (back) benchRace?.Respawned(s.Id);
                // (R1156: a pinned bot's R, as SteamPawnRushLink.StepUnstuck takes it, on its last checkpoint)
                else if (b.RespawnTime < 0f && benchRace != null && (benchRace.WantsBack(s.Id) || benchRace is HostRace loops && loops.Loops(s.Id)))
                {
                    b.RespawnTime = Time.time + ChessFight.Network.StuckWatch.BackDelay;
                    s.Asked = true;
                    benchRace.SentBack(s.Id);
                    s.Book.Back();
                }
                BenchNote(s, clock, back);
            }
        }

        // R1199: a bot about to be put back, as SteamPawnRushLink.BotMovesOn: on the checkpoint after its own where the brains say so.
        void BenchMovesOn(Bot b)
        {
            if (benchRace == null) return;
            foreach (var s in benchSeats)
            {
                if (s.Bot != b) continue;
                bool asked = s.Asked;
                s.Asked = false;
                int next = b.IsSeat || !(benchRace is HostRace race) ? int.MinValue : race.MovesOn(s.Id, b.Checkpoint, asked);
                if (next <= b.Checkpoint) return;
                foreach (var c in FindObjectsByType<ChessFight.Gameplay.Checkpoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (c == null || c.Order != next) continue;
                    var spots = c.GetComponent<CourseCheckpoint>();
                    if (spots != null && !spots.Shared && spots.Team != b.Team) continue;
                    b.Checkpoint = next;
                    b.RespawnAt = spots != null && spots.SpotCount > 0 ? spots.SpotWorld(b.Slot % spots.SpotCount) : c.RespawnPosition;
                    b.RespawnRotation = c.transform.rotation;
                    benchLog?.Line("moved_on", RaceClock).S("bot", b.Name).I("checkpoint", next).V("to", b.RespawnAt).End();
                    return;
                }
                return;
            }
        }

        // Every physics step, before the pawns take it.
        internal void BenchTraceStep() => benchTrace?.Step(RaceClock);
    }
}
