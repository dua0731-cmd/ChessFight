using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>R1258 (폰 러쉬 추가판): the size the Pawn Rush camera stands for (Game's CameraBody; LabCamera hands it over) - 쪼꼬미's drawn half size
    /// (무엄하다!) times whatever a prototype makes of the piece (<see cref="CameraGrown"/>).</summary>
    public partial class RagdollPawn
    {
        /// <summary>How much bigger than itself this piece is drawn now, for its camera alone (a giant; 1: its own size). Whoever
        /// makes it big sets it on every PC, and sets it back; the camera eases by itself.</summary>
        public float CameraGrown { get; set; } = 1f;

        /// <summary>The size for the camera; 0: as it was (멈춤 holds the hindrance under it, which only the host knows).</summary>
        public float CameraSize
        {
            get
            {
                if (!PawnRushPlus.On) return 1f;
                if (CurrentCc == Cc4.Frozen) return 0f;
                float tiny = CurrentCc != Cc4.Tiny ? 1f : CcParams != null ? Mathf.Clamp(CcParams.ccTinyScale, .2f, 1f) : .5f;
                return tiny * CameraGrown;
            }
        }
    }
}
