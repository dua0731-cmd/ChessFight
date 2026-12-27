using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1193: the pieces that stand in a match or in the practice yard, for what belongs to the player in them: the voice
    // (VoicePlayback) and the speech bubble (SpeechBubbles). RagdollLab's SpeakingPiece puts each one in.
    public interface ISpeakingPiece
    {
        ulong Id { get; }           // the player's Steam ID; 0 for the own piece where there is no match
        bool Self { get; }
        bool Shown { get; }         // false while it is out of the game (Sword Fight)
        PieceKind Kind { get; }
        Vector3 Head { get; }
        // Where the bubble's tail ends, in screen pixels from the bottom left; false when a wall or the edge hides it.
        bool OnScreen(Camera camera, out Vector3 point);
    }

    public static class SpeakingPieces
    {
        static readonly List<ISpeakingPiece> all = new List<ISpeakingPiece>();

        public static IReadOnlyList<ISpeakingPiece> All => all;
        public static bool Any => all.Count > 0;

        public static void Add(ISpeakingPiece piece) { if (!all.Contains(piece)) all.Add(piece); }
        public static void Remove(ISpeakingPiece piece) => all.Remove(piece);

        // The piece of this player, the own one for my own ID; null when none stands here.
        public static ISpeakingPiece Of(ulong id)
        {
            bool me = id == 0 || id == VoiceBoard.Self;
            foreach (var piece in all) if (me ? piece.Self : piece.Id == id && !piece.Self) return piece;
            return null;
        }
    }
}
