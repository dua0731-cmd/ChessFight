using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    // R1116 (2026-12-18, the AI-learning record request of 12-15): what the play recorder (PawnRushPlayRecord) reads from the
    // match link - the host's private per-player state, read only, nothing sent or changed.
    public sealed partial class SteamPawnRushLink
    {
        /// <summary>The link of the match under way on this PC (null outside a Pawn Rush match).</summary>
        internal static SteamPawnRushLink Live { get; private set; }

        /// <summary>This PC's raw move keys in the camera's frame (x right, y forward) as last read, and whether the game
        /// held them back that frame (chat, menu, window not in front, free camera).</summary>
        internal static Vector2 LocalKeys { get; private set; }
        internal static bool LocalBlocked { get; private set; }

        /// <summary>One seat as the host sees it.</summary>
        internal struct RecordPeer
        {
            public ulong Id;
            public bool Bot, Self, Respawning;
            /// <summary>Seconds since this player's newest input arrived (-1: none yet, or this PC's own player); over 0.35
            /// the host plays an empty input instead (InputTimeout).</summary>
            public float InputAge;
            public int RoundTripMs, DelayMs, LossPercent;
            /// <summary>The newest input's sequence number and the client's clock when it sent it (ms).</summary>
            public uint Sequence, ClientTimeMs;
        }

        internal bool Authority => authority;

        internal ulong MatchRoom => session != null ? session.Match : 0UL;

        internal float InputTimeoutSeconds => InputTimeout;

        /// <summary>The seat whose pawn is <paramref name="pawn"/>, as this PC knows it (the network numbers only on the
        /// host). False when no runner has that pawn.</summary>
        internal bool RecordPeerOf(RagdollPawn pawn, out RecordPeer peer)
        {
            peer = default;
            if (pawn == null) return false;
            foreach (var r in runners.Values)
            {
                if (r.Pawn != pawn) continue;
                bool self = session != null && r.Id == session.Self;
                peer.Id = r.Bot ? 0UL : r.Id;
                peer.Bot = r.Bot;
                peer.Self = self;
                peer.Respawning = r.RespawnTime >= 0f;
                peer.InputAge = self || r.Bot || r.InputAt < 0f ? -1f : Time.realtimeSinceStartup - r.InputAt;
                peer.RoundTripMs = r.Input.roundTripMs;
                peer.DelayMs = r.Input.delayMs;
                peer.LossPercent = r.Input.lossPercent;
                peer.Sequence = r.Sequence;
                peer.ClientTimeMs = r.ClientTimeMs;
                return true;
            }
            return false;
        }
    }
}
