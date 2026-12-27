using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1193: tells the voice and the speech bubbles whose piece this is and where its head is (Game/SpeakingPieces).
    [DisallowMultipleComponent]
    public sealed class SpeakingPiece : MonoBehaviour, ISpeakingPiece
    {
        RagdollPawn pawn;
        SwordFightPawn fighter;

        public ulong Id { get; private set; }
        public bool Self => pawn != null && pawn.IsSelf;
        public bool Shown => pawn != null && (fighter == null || fighter.Alive);
        public PieceKind Kind => pawn != null ? pawn.Piece : PieceKind.Pawn;
        public Vector3 Head => pawn != null ? pawn.bodies[(int)BodyId.Head].transform.position : transform.position;

        public static void Attach(RagdollPawn pawn, ulong id, SwordFightPawn fighter = null)
        {
            if (!pawn.TryGetComponent<SpeakingPiece>(out var piece)) piece = pawn.gameObject.AddComponent<SpeakingPiece>();
            piece.pawn = pawn;
            piece.fighter = fighter;
            piece.Id = id;
            SpeakingPieces.Add(piece);
        }

        void OnEnable() { if (pawn != null) SpeakingPieces.Add(this); }
        void OnDisable() => SpeakingPieces.Remove(this);

        // Over the name tag's place, which is free while somebody speaks from near by.
        public bool OnScreen(Camera camera, out Vector3 point)
        {
            point = default;
            return pawn != null && MatchNameplate.TryProject(camera, Head, out point, pawn.NameplateRise);
        }
    }
}
