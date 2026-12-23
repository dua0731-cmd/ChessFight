using System;
using System.Collections.Generic;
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
    public sealed partial class PawnRushBotRunner
    {
        internal static readonly float BenchSeconds = BenchArg();

        static float BenchArg()
        {
            var args = BotPlayConfig.Args;
            int i = Array.IndexOf(args, "-botHostBench");
            if (i < 0) return 0f;
            return i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                       System.Globalization.CultureInfo.InvariantCulture, out float s) && s > 0f ? s : 300f;
        }

        // The run's own (offline) runner, the one Boot made.
        internal static PawnRushBotRunner BenchOffline()
        {
            foreach (var r in FindObjectsByType<PawnRushBotRunner>(FindObjectsSortMode.None))
                if (!r.hosted) return r;
            return null;
        }

        internal bool BenchReady => !hosted && round != null && racing && !ending && bots.Count > 0;

        sealed class BenchSeat
        {
            public Bot Bot;
            public ulong Id;
        }

        readonly List<BenchSeat> benchSeats = new List<BenchSeat>();
        MatchBotBrains.IRace benchRace;
        BotPlayLog benchLog;

        // The go: every seat to a hosted runner, as the link does; this runner's Update then stops at its empty bot list.
        internal bool BenchHandOver()
        {
            benchRace = Host(seed, () => true);
            if (benchRace == null) return false;
            foreach (var b in bots)
            {
                if (b.Pawn == null || b.Driver == null) continue;
                var s = new BenchSeat { Bot = b, Id = (ulong)(b.Index + 1) };
                benchSeats.Add(s);
                benchRace.Join(s.Id, b.Pawn, b.Driver, b.Team, b.Slot, !b.IsSeat);
            }
            bots.Clear();
            // -botHostBenchLog: the hosted world's own lines (way_map, way_rebuild, way_caught, way_swap, way_spike,
            // way_build_spike ...) to host_world.jsonl in -botOut. A real host has none (world.Log null); bench only.
            if (System.Array.IndexOf(BotPlayConfig.Args, "-botHostBenchLog") >= 0 && benchRace is HostRace race && race.Runner != null
                && race.Runner.world != null && !string.IsNullOrEmpty(config.Out))
            {
                benchLog = new BotPlayLog(System.IO.Path.Combine(config.Out, "host_world.jsonl"));
                race.Runner.world.Log = benchLog;
            }
            int people = 0;
            foreach (var s in benchSeats) if (s.Bot.IsSeat) people++;
            Debug.Log($"[BotPlay] host bench (R1128): {benchSeats.Count - people} bots and {people} people handed to a hosted runner, "
                      + $"seed {seed}, {BenchSeconds:0} s");
            return true;
        }

        // The bench's end: its world log closed (taken off the world first - the frame's last lines go nowhere).
        internal void BenchClose()
        {
            if (benchLog == null) return;
            if (benchRace is HostRace race && race.Runner != null && race.Runner.world != null) race.Runner.world.Log = null;
            benchLog.Dispose();
            benchLog = null;
        }

        // Every frame: the link's respawns (SteamPawnRushLink.CheckRespawn, then Respawned).
        internal void BenchLinkStep()
        {
            if (benchRace == null) return;
            // (-nographics: the ballroom mirror's probe goes before it renders, as Update does - its early return skips it here)
            if (Time.time >= nextSweep) { nextSweep = Time.time + 1f; HeadlessSweep(); benchLog?.Flush(); }
            float clock = RaceClock;
            foreach (var s in benchSeats)
            {
                var b = s.Bot;
                if (b.Pawn == null || b.Pawn.Hips == null) continue;
                int r0 = b.Respawns;
                CheckRespawn(b, clock);
                if (b.Respawns != r0) benchRace.Respawned(s.Id);
                // (R1140: a pinned bot's R, as SteamPawnRushLink.StepUnstuck takes it, on its last checkpoint)
                else if (b.RespawnTime < 0f && benchRace.WantsBack(s.Id))
                {
                    b.RespawnTime = Time.time + ChessFight.Network.StuckWatch.BackDelay;
                    benchRace.SentBack(s.Id);
                }
            }
        }
    }
}
