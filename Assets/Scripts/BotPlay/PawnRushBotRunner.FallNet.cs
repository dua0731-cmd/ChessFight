using System;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1199 (user 12-26 "그 발견한 버그들 다 수정하고"): the net under a bot that keeps falling, on a real match's host too - none was
    // there since R1124 (the rescue teleport is the offline runs' only), so four bots fell 883 times at the ice pond's carousel.
    // The rule is Core BotFallNet's: put back again and again without getting further, it comes back on the checkpoint after
    // its own. The host's link asks at each put-back it makes (MatchBotBrains.IRace.MovesOn: a respawn that comes anyway), the
    // bench as the link does. Not past a mini-game the bot's team has not done; past the last checkpoint there is none.
    // -botNoFallNet: as before, to compare.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoFallNet = Array.IndexOf(BotPlayConfig.Args, "-botNoFallNet") >= 0;

        /// <summary>This bot is being put back on `checkpoint` (int.MinValue: its start): the order of the checkpoint it goes to
        /// instead, or int.MinValue to leave it at that.</summary>
        int MovesOn(Bot b, int checkpoint, bool asked)
        {
            if (NoFallNet || b.IsSeat || round == null) return int.MinValue;
            var net = b.FallNet;
            b.Loops = false;
            if (checkpoint != b.FallNetAt) { b.FallNetAt = checkpoint; net.NewCheckpoint(); }
            if (!net.Back(Time.time, asked)) return int.MinValue;
            int next = NextCheckpoint(b.Team, checkpoint);
            if (next == int.MinValue) return next;
            Debug.Log($"[BotPlay] host: {b.Name} put back {net.Since} times (at this checkpoint {net.Here}) without getting further in section {b.Section + 1} - on to checkpoint {next}");
            net.Moved();
            b.FallNetAt = next;
            b.Moved++;
            return next;
        }

        // Some devices put a pawn back themselves, with no respawn (a mini-game's water, a wrong portrait): the same circle, that
        // nobody counted. Seen as a jump of its place; its team's own game still to play is not counted (a fall there is play).
        void DeviceReturns(Bot b, float now)
        {
            var hips = b.Pawn != null && b.Pawn.Hips != null ? b.Pawn.Hips.position : Vector3.zero;
            float dt = now - b.FallNetSeenAt, went = (hips - b.FallNetSeen).magnitude;
            bool same = b.FallNetSeenAt >= 0f && b.FallNetRespawns == b.Respawns && b.RespawnTime < 0f;
            b.FallNetSeen = hips;
            b.FallNetSeenAt = now;
            b.FallNetRespawns = b.Respawns;
            if (NoFallNet || b.IsSeat || !same || went < 2.2f || went < 60f * dt) { if (b.FallNet.Since == 0) b.Loops = false; return; }
            if (b.Section >= 0 && FirstOpenGameSection(b.Team) == b.Section) return;
            if (b.FallNet.Back(now, false) && NextCheckpoint(b.Team, b.Checkpoint) != int.MinValue) b.Loops = true;
        }

        // The lowest checkpoint after `from` for this team, not past the game its team still has to play.
        int NextCheckpoint(int team, int from)
        {
            int limit = FirstOpenGameSection(team);
            float gameAt = float.MaxValue;
            if (limit >= 0)
            {
                var station = TeamStation(round.Sections[limit], team);
                if (station == null || !round.TryProgress(station.transform.position, team, out int at, out gameAt, out _) || at != limit) gameAt = 0f;
            }
            int best = int.MinValue;
            foreach (var c in FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c == null || c.Order <= from || best != int.MinValue && c.Order >= best) continue;
                var spots = c.GetComponent<CourseCheckpoint>();
                if (spots != null && !spots.Shared && spots.Team != team) continue;
                if (limit >= 0)
                {
                    if (!round.TryProgress(c.transform.position, team, out int section, out float metres, out _) || section > limit) continue;
                    if (section == limit && metres > gameAt) continue;
                }
                best = c.Order;
            }
            return best;
        }
    }
}
