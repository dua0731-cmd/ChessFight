using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1125 (2026-12-20, the user: "소드 파이트도 기록 남게 만들어"): what the Sword Fight play record
    /// (RagdollLabSteam/SwordFightPlayRecord.cs) reads from the match link on the host - each remote player's input as it
    /// arrived and the link as that player reports it. Read only: nothing sent or changed (RagdollNetProtocol unchanged).
    /// </summary>
    public abstract partial class LabNetLink
    {
        /// <summary>One remote player's link as the host sees it.</summary>
        public struct RecordPeer
        {
            /// <summary>Seconds since this player's newest input arrived (-1: none yet); over <see cref="RecordInputTimeout"/>
            /// the host stops its fighter instead (the sword back, the piece standing).</summary>
            public float InputAge;
            public int RoundTripMs, DelayMs, LossPercent;
            /// <summary>The newest input's sequence number and the client's clock when it sent it (ms).</summary>
            public uint Sequence, ClientTimeMs;
        }

        /// <summary>Seconds without an input before the host stops a remote fighter.</summary>
        public static float RecordInputTimeout => InputTimeout;

        /// <summary>A remote player's link on the host (false on a client, for this PC's own player, a bot, or one not heard yet).</summary>
        public bool RecordPeerOf(ulong id, out RecordPeer peer)
        {
            peer = default;
            if (!matchActive || !NetIsHost || id == NetSelf || !inputs.TryGetValue(id, out var r) || r == null) return false;
            peer.InputAge = r.received > 0f ? Time.realtimeSinceStartup - r.received : -1f;
            peer.RoundTripMs = r.reportRtt;
            peer.DelayMs = r.reportDelay;
            peer.LossPercent = r.reportLoss;
            peer.Sequence = r.sequence;
            peer.ClientTimeMs = r.clientTimeMs;
            return true;
        }
    }
}
