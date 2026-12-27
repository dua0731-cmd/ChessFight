using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    // R1124 (user 12-20 "규칙 기반 봇으로 연결 해"): the bots' brains on the host. The bot code (ChessFight.BotPlay) makes
    // them through MatchBotBrains.Race while the start is awaited (R1149; at the go before); every seat joins them - a bot to
    // be driven, a person to be seen (the bots answer people as they answer each other). A driven bot's input comes from its
    // brain, every frame, through the same SetInput a client's packet takes (FixedUpdate leaves it alone, BotDriven). This PC no longer
    // hosting drops them; a new host makes its own. In every build (R1201, the user 12-27: "봇 스위치는 켜줘야지"; only
    // with the room's test rules until then): what lets a bot into a room is the session's - a room a player made, always;
    // a public one while SteamSession.AllowPublicBots, the test rules. Nothing goes on the
    // wire - the clients draw the bots from the host's snapshots like anyone else.
    public sealed partial class SteamPawnRushLink
    {
        MatchBotBrains.IRace botBrains;
        bool botBrainsAsked;   // asked once while this PC hosts (no round: none made, not asked again every frame)
        readonly HashSet<ulong> botSeats = new HashSet<ulong>();
        readonly List<ulong> botSeatsGone = new List<ulong>();

        bool BotDriven(ulong id) => botBrains != null && botSeats.Contains(id);

        void SyncBotBrains()
        {
            if (!authority) { DropBotBrains(); return; }
            if (botBrains == null)
            {
                if (botBrainsAsked || MatchBotBrains.Race == null || !CourseSet() || ended) return;
                bool anyBot = false;
                foreach (var r in runners.Values) anyBot |= r.Bot;
                if (!anyBot) return;
                botBrainsAsked = true;
                botSeats.Clear();
                try { botBrains = MatchBotBrains.Race(PawnRushSections.MatchSeed(session.Match, session.RoomRound), BotsLive); }
                catch (Exception e) { Debug.LogException(e); botBrains = null; }
                if (botBrains == null) return;
                Debug.Log("[PawnRush] 봇 두뇌 연결 (R1124): 이 PC가 방장, 봇이 직접 움직인다");
            }
            botSeatsGone.Clear();
            foreach (var id in botSeats) if (!runners.ContainsKey(id)) botSeatsGone.Add(id);
            foreach (var id in botSeatsGone) BotSeatGone(id);
            foreach (var r in runners.Values)
            {
                if (r.Pawn == null || r.Driver == null || botSeats.Contains(r.Id)) continue;
                botSeats.Add(r.Id);
                try { botBrains.Join(r.Id, r.Pawn, r.Driver, r.Team, r.Slot, r.Bot); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        // R1149: the brains are made as soon as the course stands as this match plays it - its mini-games are built again when the
        // start is announced (ArmMatchStart), what they replace is gone a frame later. That is five seconds before the go: the
        // loading screen is still up, then 3, 2, 1. Made at the go they stopped the host's screen for half a second in the very
        // moment everybody runs off, which had been behind the loading screen until R1148.
        const float CourseSettles = .3f;
        float courseSetAt = -1f;
        bool CourseSet()
        {
            if (Started()) return true;   // (a new host in the middle of the race: at once, as ever)
            if (!matchStartSet) return false;
            if (courseSetAt < 0f) courseSetAt = Time.unscaledTime;
            return Time.unscaledTime - courseSetAt >= CourseSettles;
        }

        // The race is on and this PC hosts it: before the go and after the finish the bots stand.
        bool BotsLive() => this != null && authority && Started() && !ended;

        void BotSeatGone(ulong id)
        {
            if (!botSeats.Remove(id) || botBrains == null) return;
            try { botBrains.Leave(id); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void BotRespawned(ulong id)
        {
            if (!BotDriven(id)) return;   // (a person's seat too: the bots' picture of it moves with it)
            try { botBrains.Respawned(id); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // R1156: a pinned bot's R (StepUnstuck judges it by the person's rule).
        bool BotWantsBack(ulong id)
        {
            try { return botBrains != null && botBrains.WantsBack(id); }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        // R1199: a bot that a device puts back again and again (BotFallNet).
        bool BotLoops(ulong id)
        {
            try { return botBrains != null && botBrains.Loops(id); }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        void BotSentBack(ulong id)
        {
            try { botBrains?.SentBack(id); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // R1199: a bot is about to be put back on its checkpoint. Where its brain has counted too many of them without getting
        // further (Core BotFallNet; not past a game its team has not done), the checkpoint after it is its own from now on, as
        // if it had reached it - the clients hear of it like any other (PawnRushNetState.SeatCheckpoint). Never a person.
        bool BotMovesOn(Runner r, bool asked)
        {
            if (!r.Bot || !BotDriven(r.Id)) return false;
            int next = int.MinValue;
            try { next = botBrains.MovesOn(r.Id, r.Checkpoint, asked); }
            catch (Exception e) { Debug.LogException(e); }
            if (next <= r.Checkpoint) return false;
            TakeCheckpoint(r, next);
            if (r.Checkpoint != next) return false;
            Debug.Log($"[PawnRush] 봇 {session.Name(r.Id)}: 같은 곳에서 계속 되살아나 체크포인트 {next}(으)로 보냄");
            return true;
        }

        void DropBotBrains()
        {
            botBrainsAsked = false;
            botSeats.Clear();
            if (botBrains == null) return;
            var brains = botBrains;
            botBrains = null;
            try { brains.Dispose(); }
            catch (Exception e) { Debug.LogException(e); }
            // The bots stand again from the next physics step (FixedUpdate: not driven any more).
        }
    }
}
