using System;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// The rook's stone blocks online (R1260, RookBlocks). The host has them and tells everybody the whole list: at once when it
    /// changes, once more right after (a lost packet), and twice a second besides while there is anything - so one who comes in late,
    /// one who watches and the PC that takes the match over have them all. A client's rook asks for each block by the cell it looks
    /// at, not by a key: its own view decides where, the host whether.
    /// </summary>
    public sealed partial class SteamPawnRushLink
    {
        const float RookEvery = 1f / 14f, RookEcho = 0.13f, RookAgain = 0.5f;   // s
        // How late the host hears a client's ask: so much farther than the reach it may be (m), so much it may have come down on the
        // block it puts under its own feet (m).
        const float RookSlack = 1.2f, RookLift = 0.45f;
        byte rookNumber, rookHeard, rookAsks;
        bool rookKnown;
        float rookAt = -10f;
        int rookLast, rookEchoes;
        Action<byte, int, float, int, ushort, byte> rookAsk;

        void SendRookBlocks(float now)
        {
            RookBlocks.Follows = false;
            if (RookBlocks.Current == null) return;
            bool any = RookBlocks.All.Count > 0 || RookBlocks.Prints.Count > 0;
            if (!any) foreach (var r in runners.Values) if (r.Pawn != null && r.Pawn.RookBuilding) { any = true; break; }
            if (any || RookBlocks.Changed) rookLast = 4;
            else if (rookLast <= 0) return;
            if (RookBlocks.Changed) rookEchoes = 1;
            if (now < rookAt + (RookBlocks.Changed ? RookEvery : rookEchoes > 0 ? RookEcho : RookAgain)) return;
            rookAt = now;
            if (!RookBlocks.Changed && rookEchoes > 0) rookEchoes--;
            if (!any && !RookBlocks.Changed) rookLast--;
            RookBlocks.Changed = false;
            PrayerPieces();
            byte[] bytes = RagdollNetProtocol.RookBlocks(session.Match, RookBlocks.Write(++rookNumber, prayerPawns, p => RefOf(p)));
            foreach (var id in session.Roster.Keys) Send(id, bytes, false);
            foreach (var id in session.Spectators) Send(id, bytes, false);
        }

        // Not the host: its list, one overtaken on the way dropped.
        void ReceiveRookBlocks(byte[] bytes)
        {
            var list = RagdollNetProtocol.ReadRookBlocks(bytes, session.Match);
            if (list == null || rookKnown && (byte)(list[0] - rookHeard) > 127) return;
            RookBlocks.Follows = true;
            RookBlocks.Behind = Mathf.Clamp((float)delay.Milliseconds / 1000f, 0f, 0.4f);
            PrayerPieces();
            if (!RookBlocks.Read(list, prayerPawns, n => PawnOf((byte)n), runners.TryGetValue(session.Self, out var me) ? me.Pawn : null)) return;
            rookHeard = list[0];
            rookKnown = true;
        }

        // Not the host: this PC's own rook, every frame (RagdollPawn.RookBuildLocal).
        void RookBuildClient(RagdollPawn me, PawnInput local)
        {
            RookBlocks.Follows = true;
            RookBlocks.Asks = rookAsk ?? (rookAsk = AskRook);
            me.RookBuildLocal(local);
        }

        void AskRook(byte what, int x, float y, int z, ushort uid, byte tag)
        {
            if (authority || Spectating) return;
            rookAsks = (byte)(rookAsks == 255 ? 1 : rookAsks + 1);
            Send(session.Host, RagdollNetProtocol.RookAsk(session.Match, rookAsks, what, x, y, z, uid, tag), true);
        }

        void ReceiveRookAsk(Runner r, byte[] bytes)
        {
            if (r.Pawn == null || !RagdollNetProtocol.ReadRookAsk(bytes, session.Match, out byte seq, out byte what, out int x, out float y, out int z, out ushort uid, out byte tag) || seq == r.RookSeq) return;
            r.RookSeq = seq;
            r.Pawn.RookAsked(what, x, y, z, uid, tag, RookSlack, RookLift);
        }

        /// <summary>A new host (the pieces have been woken): the blocks and who builds go on here; or this PC only follows now.</summary>
        void RookBlocksHost(bool host)
        {
            if (host)
            {
                rookNumber = rookHeard;
                RookBlocks.TakeOver();
            }
            else RookBlocks.Follows = true;
            rookKnown = false;
            rookLast = 4;
        }
    }
}
