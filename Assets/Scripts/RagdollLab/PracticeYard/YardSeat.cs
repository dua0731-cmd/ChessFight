using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// A player in the practice yard as the eagles see one (R895, the online yard - Docs/Player/
    /// PRACTICE_YARD_DESIGN_v0.2.md step 5; user 11-28: "설계대로 완전한 방식"): its pawn, the eagle it rides, and this
    /// frame's keys. The local player's is filled by PracticeYardCourse from this PC's keys and camera; another
    /// player's by YardNet on the PC that simulates the yard, from that player's packets. An eagle reads only this, so
    /// it flies the same for a rider at this PC and one somewhere else.
    /// </summary>
    public sealed class YardSeat
    {
        public ulong Id;
        /// <summary>This PC's own player.</summary>
        public bool Local;
        public RagdollPawn Pawn;
        public YardEagle Ridden;
        public readonly YardRide Vehicle = new YardRide();
        public bool Mounted => Ridden != null || Vehicle.Active;
        public byte RideRequest;
        /// <summary>The move keys as pressed (x right, y forward), not turned to the camera.</summary>
        public Vector2 Move;
        /// <summary>Pressed this frame: jump, the left button (the pawn's dive), the piece's ability, R (back to the start).</summary>
        public bool Jump, Dive, Ability, Home;
        /// <summary>R967: the emote key pressed this frame (Ctrl+n: n), 0 for none - this PC's own seat only.</summary>
        public byte Emote;
        /// <summary>R1227: the mouse wheel's notches this frame, for the bishop's rope - this PC's own seat only.</summary>
        public float Reel;
        /// <summary>Held: the left button (the talons), the right button (the cry, the pawn's grab), sprint, the use key.</summary>
        public bool Talons, Cry, Sprint, Use;
        /// <summary>The use key went down this frame (PracticeYardCourse works it out for every seat).</summary>
        public bool UsePressed;
        /// <summary>Its keys are its own again (not held back after getting off with the use key still down).</summary>
        public bool Ready = true;
        /// <summary>At the chess board in a game (R897): the eagles' talons do not take it.</summary>
        public bool Safe;
        /// <summary>R1159: the piece this player wants to be here, and whether in black (YardPieces: chosen on the pads, put on
        /// its pawn by the PC that simulates the yard).</summary>
        public PieceKind Piece;
        public bool Black;
        /// <summary>R1159 (YardSnow): the right button is held and was pressed for the snow, and the point its player aims at.</summary>
        public bool Snow;
        public Vector3 AimPoint;
        /// <summary>Where its camera looks: degrees round, and the way it points.</summary>
        public float CamYaw;
        public Vector3 Aim = Vector3.forward;
        /// <summary>Where it starts and goes back to.</summary>
        public Vector3 Start;
        public Quaternion StartRotation = Quaternion.identity;
        internal bool useWas;
    }
}
