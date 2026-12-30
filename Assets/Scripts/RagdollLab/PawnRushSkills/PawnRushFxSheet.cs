using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Films the skills' effects to look at them frame by frame with nobody at the keys (2026-11-24; the user:
    /// "이전에 구현했던 스킬들도 이펙트를 제대로 만들어줘 ... 웃기고 코믹한 느낌이되 너무 허접하진 않고 퀄리티 좋게", then
    /// "찍은 영상 올려주면 안돼?"). In the skill test scene's Play mode each shot puts one skill in a slot of P1's piece, stages
    /// P1 and enemy dummies and plays a few keys (PawnRushSkillProbe.Perform), and films game time at 30 frames a second
    /// (Time.captureFramerate, so the result is the same however slow the machine) from a fixed camera, captioned with the
    /// skill, its piece and key, and the key as it is pressed: every frame as <c>&lt;folder&gt;/&lt;shot&gt;/f_0000.jpg</c>
    /// (960 x 540, for a video: Tools/Film-SkillFx.ps1 encodes them) and a contact sheet <c>&lt;folder&gt;/&lt;shot&gt;.jpg</c>
    /// (24 frames, four across). Batch: Tools/Film-SkillFx.ps1 (PawnRushFxSheetBatch). In the editor while playing:
    /// <c>PawnRushFxSheet.Begin("Logs/FxSheets", "BackKick,StoneThrow", null)</c>.
    ///
    /// For the skill tree (2026-11-27; the user: "마우스 커서를 호버하면 패널이 떠서 스킬 영상이 재생되면 좋겠어", and a
    /// picture of each piece in its left panel): "final" is one shot of each of the final candidates (the 4판's forty-five and the 3판's eleven brought back), filmed
    /// with <see cref="Bare"/> (no caption, no key) for their clips (Tools/Film-SkillFx.ps1 -Clips; each shot's frames
    /// become StreamingAssets/SkillClips/&lt;its skill's PawnRushSkillIds name&gt;.mp4), and "portraits" a still of each
    /// piece standing, alone on a clear ground: <c>&lt;folder&gt;/Portrait_&lt;piece&gt;.png</c> (for
    /// Resources/PawnRushPiecePortraits).
    /// </summary>
    [DefaultExecutionOrder(300)]   // after the effects shake the camera (210), as PawnRushSkillFilm
    public class PawnRushFxSheet : MonoBehaviour
    {
        public struct Shot
        {
            public string name;
            public int id;
            public PieceKind piece;
            public int slot;
            public string script;
            /// <summary>The enemies, in P1's frame: x to its right, y ahead (metres).</summary>
            public Vector2[] enemies;
            /// <summary>Filmed from when the stage has settled (after the lead-in).</summary>
            public float seconds;
            /// <summary>The camera, in P1's frame (x right, y up, z ahead).</summary>
            public Vector3 eye, look;
        }

        public static string Status { get; private set; } = "idle";
        /// <summary>No caption and no key on the frames (the skill tree's clips).</summary>
        public static bool Bare;
        /// <summary>The caption's second line (e.g. which build of the effects this is).</summary>
        public static string Note = "";
        /// <summary>R1211: after each filmed frame - the camera as it filmed it, the shot's folder, the frame's number
        /// (SkillFloorMarks draws the same moment again on a rug).</summary>
        public static Action<Camera, string, int> Drawn;
        /// <summary>R996 (the teams' looks): the team P1 casts for (Teams.White, Teams.Black; below 0: as the bed set it) and
        /// whose screen the effects are drawn for - "self" (P1's), "enemy" (the first dummy's, its dummies then on the
        /// other team) or "spectator" (nobody's).</summary>
        public static int CasterTeam = -1;
        public static string ViewAs = "self";
        /// <summary>R1227: filmed with the old comic looks, for the two side by side.</summary>
        public static bool ComicLook;
        /// <summary>R1227: a dark boarded floor drawn over the test scene's near white one, as most of the maps have.</summary>
        public static bool DarkFloor;
        const int Cols = 4, MaxFrames = 24, CellW = 480, CellH = 270, FrameW = 960, FrameH = 540, Fps = 30;
        const float Lead = 0.4f;
        static readonly Vector3 Ground = new Vector3(0f, 0f, 9f), Face = Vector3.back;

        static Shot S(string name, int id, PieceKind piece, int slot, string script, float seconds, Vector3 eye, Vector3 look, params Vector2[] enemies) =>
            new Shot { name = name, id = id, piece = piece, slot = slot, script = script, seconds = seconds, eye = eye, look = look, enemies = enemies };

        static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>The shots by name; "set3" is all of 3판's.</summary>
        public static readonly Shot[] Shots =
        {
            S("Bolas", PawnRushSkillIds.Bolas, PieceKind.Pawn, 0, "k w1.25 c", 2.6f, new Vector3(3.5f, 2.4f, -2.5f), new Vector3(0f, 0.6f, 4.5f), V(0f, 8f)),
            S("TwoSteps", PawnRushSkillIds.TwoSteps, PieceKind.Pawn, 1, "k w0.35 k", 1.8f, new Vector3(3f, 2f, -1.5f), new Vector3(0f, 0.5f, 2f), V(0.6f, 3.2f)),
            S("HighStomp", PawnRushSkillIds.HighStomp, PieceKind.Knight, 0, "k w0.55 k", 2.2f, new Vector3(4f, 2.8f, -1f), new Vector3(0f, 1.2f, 3f), V(0.5f, 5f)),
            S("BackKick", PawnRushSkillIds.BackKick, PieceKind.Knight, 1, "k", 1.6f, new Vector3(4f, 1.8f, 0.3f), new Vector3(0f, 0.6f, 0f), V(0f, -1.6f), V(0.8f, -1.4f)),
            S("HolySwords", PawnRushSkillIds.HolySwords, PieceKind.Bishop, 0, "k", 6f, new Vector3(0f, 6f, -3f), new Vector3(0f, 0f, 5.5f), V(-2.5f, 6f), V(2.5f, 8f), V(3.5f, 3.5f)),
            S("StoneThrow", PawnRushSkillIds.StoneThrow, PieceKind.Bishop, 1, "k", 2.8f, new Vector3(4f, 2.8f, -1.5f), new Vector3(0f, 0.6f, 6f), V(0f, 6f), V(0.7f, 10f)),
            S("HolyWater", PawnRushSkillIds.HolyWater, PieceKind.Bishop, 2, "k", 2.6f, new Vector3(3.5f, 3f, 2f), new Vector3(0f, 0.4f, 7.5f), V(0f, 8f), V(1f, 8.8f)),
            S("RollShort", PawnRushSkillIds.RollShort, PieceKind.Rook, 0, "k", 3f, new Vector3(5f, 3f, 3f), new Vector3(0f, 0.5f, 8f), V(0f, 7f), V(0.6f, 10f), V(-0.6f, 10.5f)),
            S("TowerTrap", PawnRushSkillIds.TowerTrap, PieceKind.Rook, 1, "k", 2.6f, new Vector3(4f, 2.8f, 2f), new Vector3(0f, 0.8f, 6.5f), V(0f, 7f)),
            S("QueenStar", PawnRushSkillIds.QueenStar, PieceKind.Queen, 0, "k", 2f, new Vector3(0f, 9f, -5.5f), new Vector3(0f, 0f, 0.5f), V(3f, 3f), V(-4f, 2f), V(0.5f, -5f), V(5f, -2f)),
            S("CheckChain", PawnRushSkillIds.CheckChain, PieceKind.Queen, 1, "k w0.6 k w0.6 k", 2.6f, new Vector3(6f, 5f, 1f), new Vector3(0f, 0.5f, 8f), V(0f, 6f), V(4f, 10f), V(-2f, 13f)),
            // The set 4판's bundle 가 (11-26).
            S("Trip4", PawnRushSkillIds.Trip4, PieceKind.Pawn, 0, "m0,1 w0.45 k w0.7 m-", 2.8f, new Vector3(3.5f, 2.6f, 8f), new Vector3(0f, 0.6f, 3f), V(1.3f, 3.2f), V(-1.3f, 3.7f)),
            S("Brick", PawnRushSkillIds.Brick, PieceKind.Pawn, 1, "k", 3.2f, new Vector3(4.5f, 3.2f, 0.5f), new Vector3(0f, 2.1f, 6f), V(0.3f, 6f)),
            S("Pit", PawnRushSkillIds.Pit, PieceKind.Pawn, 2, "k", 2.8f, new Vector3(3f, 2.4f, 1.5f), new Vector3(0f, 0.4f, -1f), V(0f, -1.1f)),
            S("PitHole", PawnRushSkillIds.Pit, PieceKind.Pawn, 2, "k", 1.8f, new Vector3(2.5f, 2.6f, 1.5f), new Vector3(0f, 0.2f, -1f)),
            S("ForkBonk", PawnRushSkillIds.ForkBonk, PieceKind.Knight, 0, "k", 3.4f, new Vector3(5f, 3f, 3f), new Vector3(0f, 1f, 5.5f), V(0.75f, 6f), V(-0.75f, 6.3f)),
            S("ForkOne", PawnRushSkillIds.ForkBonk, PieceKind.Knight, 0, "k", 2.8f, new Vector3(4.5f, 2.8f, 3f), new Vector3(0f, 1f, 5.5f), V(0.3f, 6f)),
            S("BackKick4", PawnRushSkillIds.BackKick4, PieceKind.Knight, 1, "k", 2.6f, new Vector3(4f, 1.8f, 0.3f), new Vector3(0f, 0.6f, 0f), V(0f, -1.6f), V(0.8f, -1.4f)),
            S("BackKickNone", PawnRushSkillIds.BackKick4, PieceKind.Knight, 1, "k", 1.8f, new Vector3(4f, 1.8f, 0.3f), new Vector3(0f, 0.6f, 0f)),
            S("HolyWater4", PawnRushSkillIds.HolyWater4, PieceKind.Bishop, 0, "k", 3.4f, new Vector3(4f, 4f, 10f), new Vector3(0f, 0.4f, 14.5f), V(0f, 15f), V(1f, 15.6f)),
            S("Sermon", PawnRushSkillIds.Sermon, PieceKind.Bishop, 1, "k", 3.6f, new Vector3(3f, 2.2f, 4.5f), new Vector3(0f, 1.1f, 7f), V(0.5f, 7f)),
            S("Charge4", PawnRushSkillIds.Charge4, PieceKind.Rook, 0, "k", 2.6f, new Vector3(6f, 3.5f, 6f), new Vector3(0f, 0.6f, 7f), V(0.3f, 5f), V(-0.5f, 8.5f)),
            S("StoneCap", PawnRushSkillIds.StoneCap, PieceKind.Rook, 1, "k", 3.6f, new Vector3(2.6f, 2f, 1f), new Vector3(0f, 1.1f, 2.6f), V(0.2f, 2.6f)),
            S("CrownToss", PawnRushSkillIds.CrownToss, PieceKind.Queen, 0, "k", 3.6f, new Vector3(3.5f, 2.4f, 2.5f), new Vector3(0f, 1.1f, 5f), V(0.4f, 6f)),
            S("Insolent", PawnRushSkillIds.Insolent, PieceKind.Queen, 1, "k", 4.8f, new Vector3(1.5f, 2.6f, -3f), new Vector3(0f, 0.8f, 4f), V(0.5f, 3f), V(-1.5f, 5f), V(2f, 6.5f)),
            // The set 4판's bundle 나 (11-26).
            S("PoisonTrap", PawnRushSkillIds.PoisonPawn, PieceKind.Pawn, 0, "k w0.3 m-1,0 w0.7 m-", 2.4f, new Vector3(2.5f, 2f, 2.8f), new Vector3(0f, 0.3f, 0f)),
            S("Poison", PawnRushSkillIds.PoisonPawn, PieceKind.Pawn, 0, "k", 3.6f, new Vector3(2.8f, 2.2f, 2.6f), new Vector3(0f, 0.6f, 0.5f), V(0.6f, 0.6f)),
            S("PawnStorm", PawnRushSkillIds.PawnStorm, PieceKind.Pawn, 1, "k", 4.6f, new Vector3(5f, 3f, 3f), new Vector3(0f, 0.3f, 5f), V(0f, 6f), V(1.3f, 8f)),
            S("ButtSlam", PawnRushSkillIds.ButtSlam, PieceKind.Knight, 0, "k", 2.8f, new Vector3(4.5f, 2.6f, 0.5f), new Vector3(0f, 0.5f, -1.5f), V(0.3f, -3f)),
            S("Neigh", PawnRushSkillIds.Neigh, PieceKind.Knight, 1, "k", 3f, new Vector3(4f, 2.4f, 1.5f), new Vector3(0f, 0.8f, 3f), V(0f, 3.5f)),
            S("RainCloud", PawnRushSkillIds.RainCloud, PieceKind.Bishop, 0, "k", 4.2f, new Vector3(3f, 2.4f, 5f), new Vector3(0f, 1.4f, 8f), V(0.5f, 8f)),
            S("Censer", PawnRushSkillIds.Censer, PieceKind.Bishop, 1, "k m0,1 w2.6 m-", 4.6f, new Vector3(4.5f, 3f, 1f), new Vector3(0f, 0.4f, 3f), V(0.8f, 2.5f), V(-0.8f, 4.2f)),
            S("Bell", PawnRushSkillIds.Bell, PieceKind.Bishop, 0, "k", 4.4f, new Vector3(6f, 4f, 2f), new Vector3(0f, 3f, 7f), V(0.3f, 7f)),
            S("Crook", PawnRushSkillIds.Crook, PieceKind.Bishop, 1, "k", 3.2f, new Vector3(6f, 3f, 2.5f), new Vector3(0f, 1f, 2.5f), V(0f, 6f)),
            S("WallUp", PawnRushSkillIds.WallUp, PieceKind.Rook, 0, "k", 2.6f, new Vector3(4f, 2.8f, -4.5f), new Vector3(0f, 1f, -1.5f)),
            S("SideSlide", PawnRushSkillIds.SideSlide, PieceKind.Rook, 1, "k", 2.4f, new Vector3(1f, 3f, -4.5f), new Vector3(2f, 0.6f, 0f), V(2.2f, 0f)),
            S("Mower", PawnRushSkillIds.Mower, PieceKind.Rook, 1, "k m0,1 w2.8 m-", 3.8f, new Vector3(5f, 3f, 4f), new Vector3(0f, 0.8f, 4f), V(0.2f, 3f), V(-0.3f, 6f)),
            S("ScholarMate", PawnRushSkillIds.ScholarMate, PieceKind.Queen, 0, "k", 2.8f, new Vector3(4f, 2.4f, 2f), new Vector3(0f, 0.8f, 3.5f), V(0f, 4f)),
            S("PerpetualCheck", PawnRushSkillIds.PerpetualCheck, PieceKind.Queen, 1, "k", 3.8f, new Vector3(4.5f, 2.8f, 1.5f), new Vector3(0f, 0.8f, 3.5f), V(0.3f, 4f)),
            S("QueenSac4", PawnRushSkillIds.QueenSac4, PieceKind.Queen, 1, "k", 3.8f, new Vector3(0f, 6f, -6.5f), new Vector3(0f, 0.5f, 0f), V(2f, 1f), V(-2.5f, 2f), V(0.5f, -3f)),
            // The set 4판's bundle 다 (11-26). The skills aimed at the floor look a little down ("a0,1,-0.1", from a head
            // about 0.9 m up) to land about 9 m ahead, not at their whole reach (the queen's head is lower: "a0,1,-0.08").
            S("PromoCountdown", PawnRushSkillIds.PromoCountdown, PieceKind.Pawn, 0, "k", 6.6f, new Vector3(3.5f, 2.4f, -2f), new Vector3(0f, 1f, 1.5f), V(1.6f, 2.2f), V(-2.2f, 1.2f), V(0.5f, 3.8f)),
            S("Burrow", PawnRushSkillIds.Burrow, PieceKind.Knight, 0, "k m0,1 w1.1 k m-", 3.4f, new Vector3(6f, 3.5f, -2.5f), new Vector3(0f, 0.4f, 4f), V(0.3f, 7f), V(-0.8f, 7.4f)),
            S("SafetyPin", PawnRushSkillIds.SafetyPin, PieceKind.Bishop, 0, "k", 4.2f, new Vector3(4f, 2.3f, -0.5f), new Vector3(0f, 0.8f, 4f), V(0.2f, 6.5f)),
            S("RookDive", PawnRushSkillIds.RookDive, PieceKind.Rook, 0, "a0,1,-0.1 w0.1 k", 4.6f, new Vector3(8f, 4.5f, -1f), new Vector3(0f, 1f, 5.5f), V(0.8f, 9f), V(-1.2f, 9.5f)),
            S("Timber", PawnRushSkillIds.Timber, PieceKind.Rook, 1, "k", 4.8f, new Vector3(13f, 7f, 1f), new Vector3(0f, 3f, 4f), V(0.3f, 4f), V(-0.4f, 6.5f)),
            S("GatePig", PawnRushSkillIds.GatePig, PieceKind.Rook, 1, "k", 5.6f, new Vector3(6f, 3f, 1f), new Vector3(0f, 1f, 3f), V(0.5f, 4f), V(-1f, 6f)),
            S("RookLift", PawnRushSkillIds.RookLift, PieceKind.Rook, 0, "k", 4.4f, new Vector3(10f, 5f, -4f), new Vector3(0f, 2.2f, 0f), V(0.8f, 0.8f)),
            S("Procession", PawnRushSkillIds.Procession, PieceKind.Queen, 0, "k w0.6 m0,1 w1.4 m-", 4.4f, new Vector3(6f, 4f, -2.5f), new Vector3(0f, 0.3f, 7f), V(0.5f, 5f), V(-0.8f, 9f)),
            S("ThroneDrop", PawnRushSkillIds.ThroneDrop, PieceKind.Queen, 1, "a0,1,-0.08 w0.1 k", 3.8f, new Vector3(7f, 4.5f, 0f), new Vector3(0f, 1.2f, 6.5f), V(0.5f, 9f), V(-1.2f, 8.3f)),
            S("QueensGambit", PawnRushSkillIds.QueensGambit, PieceKind.Queen, 1, "a0,1,-0.07 w0.1 k", 4.2f, new Vector3(11f, 7f, 1f), new Vector3(0f, 3f, 10f), V(0.3f, 10f), V(2.8f, 12.8f)),
            // The user's own (JY, 11-26), bundle 1.
            S("StepsDiag", PawnRushSkillIds.StepsDiag, PieceKind.Pawn, 0, "k w0.9 k", 3.2f, new Vector3(5f, 3f, 0f), new Vector3(0f, 0.6f, 3f), V(1.2f, 4.2f)),
            S("RopePassant", PawnRushSkillIds.RopePassant, PieceKind.Pawn, 1, "k w0.3 c+ w1.05 c-", 4.2f, new Vector3(4.5f, 2.8f, -1.5f), new Vector3(0f, 0.8f, 2f), V(0.3f, 3f)),
            // R996: the R965 skills that had no shot - the diagonal attack (an enemy ahead to the right) and the bishop's
            // cross rope (aimed, then thrown at an enemy 4.5 m ahead; played by the many-skill system, as the probe does).
            S("DiagHit", PawnRushSkillIds.DiagHit, PieceKind.Pawn, 1, "k", 2.6f, new Vector3(4.5f, 2.6f, -1f), new Vector3(0.6f, 0.5f, 1.4f), V(1.2f, 1.5f)),
            S("CrossRope", PawnRushSkillIds.CrossRope, PieceKind.Bishop, 0, "k w0.35 c", 4.2f, new Vector3(4.5f, 3f, -1.5f), new Vector3(0f, 0.5f, 2.5f), V(0.3f, 4.5f)),
            // R1250, the real rope: slammed to the right and to the left and hauled in; tied to the floor; across the way and stepped off.
            S("CrossRopeSlam", PawnRushSkillIds.CrossRope, PieceKind.Bishop, 0, "k w0.35 c w1.7 g+ w0.1 g- w1.3 c w1.4 k", 6.6f, new Vector3(3.4f, 2.6f, -3.6f), new Vector3(0f, 0.8f, 1.6f), V(0.3f, 4.5f)),
            S("CrossRopeTied", PawnRushSkillIds.CrossRope, PieceKind.Bishop, 0, "k w0.35 c w1.7 k+ w0.5 k- w0.4 m-0.6,-1 w1 m-", 5.4f, new Vector3(4.5f, 3f, -1.5f), new Vector3(0f, 0.4f, 2.2f), V(0.3f, 4.5f)),
            S("CrossRopeAcross", PawnRushSkillIds.CrossRope, PieceKind.Bishop, 0, "a-0.5,1,-0.3 w0.1 k w0.35 c w1.5 a1,1 m1,0.5 w0.7 m- c", 5f, new Vector3(4f, 3.6f, -3f), new Vector3(-0.6f, 0.2f, 2f)),
            // R1227: its aim - past everyone, onto one, off again, onto it and thrown.
            S("CrossRopeAim", PawnRushSkillIds.CrossRope, PieceKind.Bishop, 0, "a-0.9,1,0 w0.1 k w0.7 a0.07,1,0 w0.7 a-0.9,1,0 w0.6 a0.07,1,0 w0.5 c", 6f, new Vector3(4.5f, 4.2f, -2.5f), new Vector3(-1f, 0.2f, 3f), V(0.3f, 4.5f)),
            // R1227: the mouse down and up with nobody there, walking a little, then a throw at nobody 3 m off.
            S("CrossRopeReach", PawnRushSkillIds.CrossRope, PieceKind.Bishop, 0, "a0,1,-0.05 w0.1 k w0.6 a0,1,-0.2 w0.5 a0,1,-0.35 w0.5 a0,1,-0.8 w0.5 a0,1,0.2 w0.5 a0,1,-0.3 m1,0 w0.8 m- w0.2 c", 6f, new Vector3(5f, 4.5f, -2.5f), new Vector3(0f, 0.2f, 3f)),
            S("RopeMiss", PawnRushSkillIds.RopePassant, PieceKind.Pawn, 1, "k w0.3 c+ w0.25 c-", 3.2f, new Vector3(5f, 3f, 0f), new Vector3(0f, 0.6f, 3f)),
            S("JumpStomp", PawnRushSkillIds.JumpStomp, PieceKind.Knight, 0, "a0,1,-0.22 w0.1 k w0.75 k", 3.6f, new Vector3(6f, 4f, -1f), new Vector3(0f, 1.5f, 3.5f), V(0f, 5.4f), V(1.8f, 3.6f), V(-1.2f, 3.2f), V(-3.5f, 1f)),
            // R1227: the course's own skills closer to (a stomp that lands, a wall seen from the ground, the bottle's flight).
            S("StompHit", PawnRushSkillIds.JumpStomp, PieceKind.Knight, 0, "a0,1,-0.3 w0.1 k w0.62 k", 3.6f, new Vector3(4.6f, 2.7f, 0.4f), new Vector3(0f, 0.8f, 3.6f), V(0.15f, 4.9f), V(1.4f, 5.2f), V(-1.3f, 5.4f)),
            S("WaterFlight", PawnRushSkillIds.HolyWater4, PieceKind.Bishop, 0, "k", 6.2f, new Vector3(5.5f, 2.6f, 6f), new Vector3(0f, 1f, 9.5f), V(0f, 15f), V(1f, 15.6f)),
            // R1227: over a ramp and down stairs; a turn on the ramp, and up over a steeper one.
            S("WallHill", PawnRushSkillIds.WallBuild, PieceKind.Rook, 1, "H20 w0.3 k", 8.6f, new Vector3(15f, 7f, 4f), new Vector3(-0.5f, 1.4f, 9.5f)),
            S("WallHillTurn", PawnRushSkillIds.WallBuild, PieceKind.Rook, 1, "H30 w0.3 k w0.5 m-1,0 w0.15 m- w0.35 m0,1 w0.15 m-", 4.6f, new Vector3(9f, 8f, -4f), new Vector3(-1.5f, 1.4f, 7f)),
            S("WallNear", PawnRushSkillIds.WallBuild, PieceKind.Rook, 1, "k w0.7 m1,0 w0.15 m- w0.7 m0,1 w0.15 m- w0.7 m-1,0 w0.15 m-", 6.8f, new Vector3(7f, 3.6f, -3.5f), new Vector3(0.5f, 0.9f, 3f), V(-2f, 5f)),
            // R1227: the holy water on a ramp (one up in it, one low in it, one beside it), over the ramp's foot, and on the stairs' head.
            S("WaterHill", PawnRushSkillIds.HolyWater4, PieceKind.Bishop, 0, "H30 a0,1,0.17 w0.3 k", 4.4f, new Vector3(6.5f, 4.6f, -0.5f), new Vector3(0f, 1.6f, 5f), V(0f, 5.5f), V(0.3f, 2.9f), V(-2.4f, 4.2f)),
            S("WaterFoot", PawnRushSkillIds.HolyWater4, PieceKind.Bishop, 0, "H20 a0,1,-0.6 w0.3 k", 4.4f, new Vector3(4.5f, 3.4f, -2.2f), new Vector3(0f, 0.2f, 2.4f), V(0.3f, 3.2f)),
            S("WaterStairs", PawnRushSkillIds.HolyWater4, PieceKind.Bishop, 0, "H20 T8.6 a0,1,-0.3 w0.5 k", 4.4f, new Vector3(4.5f, 4.6f, 16.5f), new Vector3(0f, 1.1f, 12.4f), V(0.6f, 13f)),
            S("FlatPop", PawnRushSkillIds.JumpStomp, PieceKind.Knight, 1, "x10 w1 j w0.35 j w0.35 j w0.35 j w0.35 j", 4.2f, new Vector3(3f, 2f, 2.5f), new Vector3(0f, 0.3f, 0f)),
            // Bundle 2 (the leader is the enemy furthest along +z: behind P1 here, who faces -z).
            S("SwordThrow", PawnRushSkillIds.SwordThrow, PieceKind.Bishop, 0, "a0,1,-0.03 w0.1 k w0.45 c+ w0.6 c-", 7.2f, new Vector3(7f, 4.5f, -3f), new Vector3(1.5f, 1f, 5f), V(0.3f, 9f)),
            S("KettleBow", PawnRushSkillIds.KettleBow, PieceKind.Bishop, 1, "k", 3.6f, new Vector3(7f, 4f, 3f), new Vector3(0f, 1f, -5f), V(0.5f, -10f), V(4f, -3f)),
            S("KettleSteal", PawnRushSkillIds.KettleBow, PieceKind.Bishop, 1, "k", 3.2f, new Vector3(7f, 4f, 3f), new Vector3(0f, 1f, -5f), V(0.5f, -10f), V(0.3f, -5f)),
            S("PinBeam", PawnRushSkillIds.PinBeam, PieceKind.Bishop, 1, "k", 3.4f, new Vector3(6f, 3f, 0f), new Vector3(0f, 1f, 7f), V(0.2f, 5f), V(-0.2f, 9f), V(0f, 13f)),
            S("FrozenLook", PawnRushSkillIds.PinBeam, PieceKind.Bishop, 1, "x11", 3.2f, new Vector3(2.8f, 2f, 2.5f), new Vector3(0f, 0.9f, 0f)),
            // Bundle 3.
            S("Giant", PawnRushSkillIds.Giant, PieceKind.Rook, 0, "k w0.9 m0,1 w2.2 m-", 9.2f, new Vector3(14f, 9f, -6f), new Vector3(0f, 3f, 4f), V(1.2f, 4.5f), V(-1.5f, 6f)),
            S("Strongman", PawnRushSkillIds.Strongman, PieceKind.Rook, 0, "k w0.6 g+ w0.5 g- w0.4 c w1.5", 4.6f, new Vector3(5.5f, 3.5f, -1.5f), new Vector3(0f, 1.2f, 2.5f), V(0.2f, 1.3f), V(0.5f, 4.5f)),
            S("TWall", PawnRushSkillIds.TWall, PieceKind.Rook, 1, "k", 6.4f, new Vector3(15f, 11f, -4f), new Vector3(0f, 0.5f, 7f), V(0.2f, 4f)),
            // USER_SKILLS 9장: the round-1 skills under the movement rule ("L4" / "Lr2": a ledge whose edge is 4 m ahead / 2 m to
            // the right, P1 on it).
            S("ForkHead", PawnRushSkillIds.ForkBonk, PieceKind.Knight, 0, "a0,1,-0.3 k", 2.6f, new Vector3(4.5f, 2.8f, -1f), new Vector3(0f, 1f, 2f), V(0f, 2.4f), V(1.1f, 2.9f)),
            S("ForkNone", PawnRushSkillIds.ForkBonk, PieceKind.Knight, 0, "k", 1.2f, new Vector3(3f, 2.2f, -2f), new Vector3(0f, 0.6f, 1f)),
            S("SlamBehind", PawnRushSkillIds.ButtSlam, PieceKind.Knight, 0, "k", 2.4f, new Vector3(4.5f, 2.6f, 0.5f), new Vector3(0f, 0.8f, -1.5f), V(0f, -3f)),
            S("BurrowHome", PawnRushSkillIds.Burrow, PieceKind.Knight, 0, "k w0.3 m0,1 w1.1 k w0.1 m-", 4.2f, new Vector3(9f, 5f, 1f), new Vector3(0f, 0.6f, 3.5f), V(0f, 7f)),
            S("ChargeEdge", PawnRushSkillIds.Charge4, PieceKind.Rook, 0, "L4 w0.6 k", 2.6f, new Vector3(6f, 4f, 1.5f), new Vector3(0f, 1.6f, 3f)),
            S("SlideEdge", PawnRushSkillIds.SideSlide, PieceKind.Rook, 0, "Lr2 w0.6 k", 2f, new Vector3(1f, 3.6f, -5.5f), new Vector3(1.5f, 1.6f, 0f)),
            S("DiveHome", PawnRushSkillIds.RookDive, PieceKind.Rook, 0, "a0,1,-0.22 k", 5f, new Vector3(10f, 6f, 2f), new Vector3(0f, 0.6f, 5f), V(0f, 10f)),
            S("TimberLie", PawnRushSkillIds.Timber, PieceKind.Rook, 1, "k", 3.6f, new Vector3(9f, 6f, 0f), new Vector3(0f, 1f, 4f), V(0f, 5f)),
            S("LiftAside", PawnRushSkillIds.RookLift, PieceKind.Rook, 0, "k", 4.6f, new Vector3(7f, 5f, -3f), new Vector3(0f, 2f, 0f), V(0.5f, 0.6f)),
            S("MowerPlain", PawnRushSkillIds.Mower, PieceKind.Rook, 1, "k m0,1 w2.5 m-", 3.4f, new Vector3(6f, 4f, 0f), new Vector3(0f, 0.8f, 3f), V(0f, 4f)),
            S("ThroneHome", PawnRushSkillIds.ThroneDrop, PieceKind.Queen, 1, "a0,1,-0.2 k", 4.6f, new Vector3(11f, 7f, 2f), new Vector3(0f, 1f, 6f), V(0f, 12f)),
            // R1195: the queen's E again - two at arm's length, one at the rim, one behind her.
            S("RingShove", PawnRushSkillIds.RingShove, PieceKind.Queen, 1, "k", 3f, new Vector3(4.2f, 3f, -3.4f), new Vector3(0f, 0.6f, 0.4f), V(0.7f, 1.2f), V(-1.4f, 0.4f), V(1.6f, -1.9f), V(-0.4f, 2.5f)),
            S("CarpetPlain", PawnRushSkillIds.Procession, PieceKind.Queen, 0, "k m0,1 w2 m-", 3f, new Vector3(6f, 4f, -1f), new Vector3(0f, 0.6f, 4f), V(0f, 7f)),
            S("WallBuild", PawnRushSkillIds.WallBuild, PieceKind.Rook, 1, "k w0.7 m1,0 w0.15 m- w0.7 m0,1 w0.15 m- w0.7 m-1,0 w0.15 m-", 4.8f, new Vector3(0f, 16f, -6f), new Vector3(0f, 0f, 4f), V(-2f, 5f)),
            // The skill tree's pictures of the pieces (no skill; the camera is placed by the piece's size).
            S("PortraitPawn", 0, PieceKind.Pawn, 0, "w0.2", 1.6f, Vector3.zero, Vector3.zero),
            S("PortraitKnight", 0, PieceKind.Knight, 0, "w0.2", 1.6f, Vector3.zero, Vector3.zero),
            S("PortraitBishop", 0, PieceKind.Bishop, 0, "w0.2", 1.6f, Vector3.zero, Vector3.zero),
            S("PortraitRook", 0, PieceKind.Rook, 0, "w0.2", 1.6f, Vector3.zero, Vector3.zero),
            S("PortraitQueen", 0, PieceKind.Queen, 0, "w0.2", 1.6f, Vector3.zero, Vector3.zero),
        };

        static readonly string[] SetThree = { "Bolas", "TwoSteps", "HighStomp", "BackKick", "HolySwords", "StoneThrow", "HolyWater", "RollShort", "TowerTrap", "QueenStar", "CheckChain" };
        static readonly string[] SetFourA = { "Trip4", "Brick", "Pit", "PitHole", "ForkBonk", "ForkOne", "BackKick4", "HolyWater4", "Sermon", "Charge4", "StoneCap", "CrownToss", "Insolent" };
        static readonly string[] SetFourB = { "PoisonTrap", "Poison", "PawnStorm", "ButtSlam", "Neigh", "RainCloud", "Censer", "Bell", "Crook", "WallUp", "SideSlide", "Mower", "ScholarMate", "PerpetualCheck", "QueenSac4" };
        static readonly string[] SetJY1 = { "StepsDiag", "RopePassant", "RopeMiss", "JumpStomp", "FlatPop" };
        static readonly string[] SetJY2 = { "SwordThrow", "KettleBow", "KettleSteal", "PinBeam", "FrozenLook" };
        static readonly string[] SetJY3 = { "Giant", "Strongman", "TWall", "WallBuild", "WallUp" };
        static readonly string[] SetFix9 = { "ForkHead", "ForkNone", "SlamBehind", "BurrowHome", "ChargeEdge", "SlideEdge", "DiveHome",
                                             "TimberLie", "LiftAside", "MowerPlain", "ThroneHome", "CarpetPlain" };
        // The skill tree's clips: one shot of each final candidate, the latest form of each (9장's way back, edge and
        // target rules: BurrowHome, DiveHome, LiftAside, ThroneHome).
        static readonly string[] SetFinal =
        {
            "Trip4", "PawnStorm", "Poison", "Pit", "PromoCountdown", "Brick", "StepsDiag", "RopePassant",
            "ForkBonk", "BackKick4", "ButtSlam", "Neigh", "BurrowHome", "JumpStomp",
            "HolyWater4", "Bell", "Crook", "SafetyPin", "Censer", "RainCloud", "Sermon", "SwordThrow", "KettleBow", "PinBeam",
            "Charge4", "DiveHome", "WallUp", "StoneCap", "SideSlide", "Timber", "GatePig", "Mower", "LiftAside", "Giant", "Strongman", "TWall", "WallBuild",
            "CrownToss", "Insolent", "RingShove", "Procession", "ThroneHome", "ScholarMate", "PerpetualCheck", "QueenSac4", "QueensGambit",
            // (2026-11-27: the 3판's, final candidates again.)
            "Bolas", "TwoSteps", "HighStomp", "BackKick", "HolySwords", "StoneThrow", "HolyWater", "RollShort", "TowerTrap", "QueenStar", "CheckChain",
        };
        static readonly string[] SetPortraits = { "PortraitPawn", "PortraitKnight", "PortraitBishop", "PortraitRook", "PortraitQueen" };
        static readonly string[] SetFourC = { "PromoCountdown", "Burrow", "SafetyPin", "RookDive", "Timber", "GatePig", "RookLift", "Procession", "ThroneDrop", "QueensGambit" };

        LabGame game;
        PawnRushSkillBed bed;
        Camera cam;
        RenderTexture rtBig, rtCell;
        Texture2D sheet, frame;
        Font font;
        PawnRushSkillFx.Text3D title, note, key;
        Transform banner, keyStrip;
        int keySerial;
        float keyLeft;
        Vector3 eye, look;
        bool rolling, grab;
        int cell, frameNo;
        string frameDir;

        /// <summary>Films <paramref name="names"/> (comma-separated shot names, or "set3") into <paramref name="folder"/>;
        /// <paramref name="done"/> when the last shot is written.</summary>
        public static void Begin(string folder, string names, Action done)
        {
            var list = new List<Shot>();
            foreach (string raw in (string.IsNullOrEmpty(names) ? "set3" : names).Split(','))
            {
                string n = raw.Trim();
                if (n == "set3" || n == "set4a" || n == "set4b" || n == "set4c" || n == "jy1" || n == "jy2" || n == "jy3" || n == "fix9" || n == "final" || n == "portraits")
                {
                    foreach (string m in n == "set3" ? SetThree : n == "set4a" ? SetFourA : n == "set4b" ? SetFourB : n == "jy1" ? SetJY1 : n == "jy2" ? SetJY2 : n == "jy3" ? SetJY3 : n == "fix9" ? SetFix9
                                         : n == "final" ? SetFinal : n == "portraits" ? SetPortraits : SetFourC) list.Add(Array.Find(Shots, s => s.name == m));
                    continue;
                }
                int at = Array.FindIndex(Shots, s => s.name == n);
                if (at >= 0) list.Add(Shots[at]);
                else Debug.LogWarning($"[FxSheet] no shot named {n}");
            }
            var go = new GameObject("Fx sheet film");
            DontDestroyOnLoad(go);
            var film = go.AddComponent<PawnRushFxSheet>();
            film.StartCoroutine(film.Main(folder, list, done));
        }

        IEnumerator Main(string folder, List<Shot> shots, Action done)
        {
            Status = "waiting for the scene";
            float waited = 0f;
            while (bed == null || game == null || game.players.Length == 0 || game.players[0].pawn == null)
            {
                bed = FindFirstObjectByType<PawnRushSkillBed>();
                game = bed != null ? bed.GetComponent<LabGame>() : null;
                waited += Time.unscaledDeltaTime;
                if (waited > 30f)
                {
                    Status = "done: no skill test scene";
                    Debug.LogError("[FxSheet] no PawnRushSkillBed with a P1 after 30 s");
                    done?.Invoke();
                    yield break;
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
            var looks = bed.GetComponent<PawnRushSkillFx>();
            if (looks != null) looks.RealSet = !ComicLook;   // R1227
            if (DarkFloor) LayDarkFloor();
            Directory.CreateDirectory(folder);
            // The gauge's crowns turn round the test scene's start, where the shots are staged: out of the way.
            foreach (var crown in PawnRushGaugeCrown.All) if (crown != null) crown.gameObject.SetActive(false);

            cam = new GameObject("Fx sheet camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            if (game.labCamera != null) cam.CopyFrom(game.labCamera.Cam);
            cam.fieldOfView = 45f;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.enabled = false;
            PawnRushSkillFx.PrepareCamera(cam);
            rtBig = new RenderTexture(FrameW, FrameH, 24) { antiAliasing = 4 };
            rtCell = new RenderTexture(CellW, CellH, 0);
            frame = new Texture2D(FrameW, FrameH, TextureFormat.RGB24, false);
            sheet = new Texture2D(Cols * CellW, (MaxFrames / Cols) * CellH, TextureFormat.RGB24, false);
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI", "Arial" }, 64);
            banner = Banner(cam.transform, 0.345f, 2f, 0.15f);
            banner.gameObject.SetActive(!Bare);
            keyStrip = Banner(cam.transform, -0.335f, 0.42f, 0.085f);
            keyStrip.gameObject.SetActive(false);
            PawnRushSkillFx.ViewOverride = cam;
            game.SuppressInput = true;
            LabCamera.GameTimeClock = true;
            Time.captureFramerate = Fps;

            var face = Face.normalized;
            var right = Vector3.Cross(Vector3.up, face);
            PawnRushSkillFx.UltSoundPlayed += HeardClip;
            PawnRushSkillSfx.Played += HeardSkill;
            foreach (var shot in shots)
            {
                Status = "filming " + shot.name;
                // The skill in its slot (on top of 3판, or 4판 가 for a 4판 skill: their system plays every slot).
                var lo = bed.skills.loadout;
                int basis = PawnRushSkillIds.SetFour(shot.id) ? 13 : 12;
                lo.CopyFrom(PawnRushLoadout.Preset(basis));
                lo.Apply(PawnRushLoadout.OpSystem, PawnRushLoadout.SystemOf(basis));   // (a preset leaves the system as it was)
                lo.Apply(PawnRushLoadout.OpSlots, PawnRushLoadout.MaxNormal);           // (every slot plays: a shot may be on R)
                int row = Array.IndexOf(PawnRushLoadout.RowPieces, shot.piece);
                if (row >= 0) lo.Apply(row * PawnRushLoadout.Slots + shot.slot, shot.id);
                // R996: the cross rope is an old skill the many-skill system plays (as the probe's own R965 runs set it).
                if (shot.id == PawnRushSkillIds.CrossRope && row >= 0)
                {
                    lo.system = PawnRushLoadout.Many;
                    lo.Set(row, shot.slot, shot.id);
                }
                string keyName = shot.slot == 0 ? "F" : shot.slot == 1 ? "E" : shot.slot == 2 ? "R" : "Q";
                string whose = CasterTeam < 0 && ViewAs == "self" ? ""
                    : $"  ·  {(CasterTeam == Teams.Black ? "흑팀" : "백팀")} · {(ViewAs == "enemy" ? "상대 화면" : ViewAs == "spectator" ? "관전자 화면" : "내 화면")}";
                SetCaption($"{PawnRushSkillBook.Name(shot.id)}  ·  {ChessPieces.Name(shot.piece)} {keyName}{whose}", Note);
                PawnRushSkillProbe.Perform(shot.piece, shot.slot, $"w{Lead.ToString(System.Globalization.CultureInfo.InvariantCulture)} {shot.script}", Ground, face, shot.enemies, shot.seconds + 0.5f);
                yield return null;
                while (!PawnRushSkillProbe.Staged && !PawnRushSkillProbe.Status.StartsWith("done")) yield return null;
                Whose();
                if (shot.name.StartsWith("Portrait"))
                {
                    yield return Portrait(folder, shot, face);
                    yield return new WaitForSeconds(0.5f);
                    continue;
                }
                eye = Ground + right * shot.eye.x + Vector3.up * shot.eye.y + face * shot.eye.z;
                look = Ground + right * shot.look.x + Vector3.up * shot.look.y + face * shot.look.z;
                var clear = new Color32(13, 18, 31, 255);
                var fill = sheet.GetPixels32();
                for (int i = 0; i < fill.Length; i++) fill[i] = clear;
                sheet.SetPixels32(fill);
                frameDir = Path.Combine(folder, shot.name);
                Directory.CreateDirectory(frameDir);
                foreach (var old in Directory.GetFiles(frameDir, "f_*.jpg")) File.Delete(old);
                frameNo = 0;
                keySerial = PawnRushSkillProbe.HintSerial;
                keyLeft = 0f;
                int total = Mathf.Max(1, Mathf.RoundToInt((shot.seconds + Lead) * Fps));
                int step = Mathf.Max(1, Mathf.CeilToInt(total / (float)MaxFrames));
                cell = 0;
                rolling = true;
                for (int f = 0; f < total; f++)
                {
                    grab = f % step == 0 && cell < MaxFrames;
                    if (shot.script.StartsWith("H") && f == Mathf.RoundToInt(4f * Fps)) wallCheck = CheckWalls(shot.name);
                    yield return null;
                }
                rolling = grab = false;
                sheet.Apply();
                string path = Path.Combine(folder, shot.name + ".jpg");
                File.WriteAllBytes(path, sheet.EncodeToJPG(88));
                if (shot.script.StartsWith("H")) Debug.Log(wallCheck);
                Debug.Log($"[FxSheet] {shot.name}: {frameNo} frames in {frameDir}, sheet {cell} frames → {path}");
                if (shot.id != 0) Debug.Log($"[FxSheet] clip {shot.name} {PawnRushSkillFacts.IdName(shot.id)}");
                // Let the last shot's things (a puddle, a tower, the swords' last wave) end before the next is staged.
                yield return new WaitForSeconds(2.5f);
            }
            Status = "done";
            Clean();
            done?.Invoke();
        }

        void LateUpdate()
        {
            if (cam == null) return;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            if (!rolling) return;
            title?.Place(cam.transform.TransformPoint(new Vector3(0f, 0.37f, 1f)), cam, 1f, 1f);
            note?.Place(cam.transform.TransformPoint(new Vector3(0f, 0.313f, 1f)), cam, 1f, 1f);
            ShowKey();
            cam.targetTexture = rtBig;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rtBig;
            frame.ReadPixels(new Rect(0, 0, FrameW, FrameH), 0, 0);
            frame.Apply();
            File.WriteAllBytes(Path.Combine(frameDir, $"f_{frameNo:D4}.jpg"), frame.EncodeToJPG(90));
            Drawn?.Invoke(cam, frameDir, frameNo);
            frameNo++;
            if (grab)
            {
                Graphics.Blit(rtBig, rtCell);
                RenderTexture.active = rtCell;
                int col = cell % Cols, rowFromTop = cell / Cols;
                sheet.ReadPixels(new Rect(0, 0, CellW, CellH), col * CellW, (MaxFrames / Cols - 1 - rowFromTop) * CellH);
                cell++;
                grab = false;
            }
            RenderTexture.active = null;
        }

        string wallCheck = "";

        /// <summary>R1227: the solid walls standing against the floor under them: a ray across each every half metre, 0.25 m over the
        /// floor and 0.25 m under the top, must meet it, and one 0.35 m over the top must not.</summary>
        static string CheckWalls(string name)
        {
            int low = 0, high = 0, over = 0, all = 0;
            float up = 0f;
            var blocks = new List<string>();
            foreach (var w in PawnRushKitWall.All)
            {
                if (w == null || !w.Solid || !w.Standing) continue;
                Vector3 d = w.To - w.From;
                d.y = 0f;
                float length = d.magnitude;
                Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
                bool Meets(Vector3 at)
                {
                    foreach (var h in Physics.RaycastAll(at + side * 1.2f, -side, 2.4f)) if (w.Has(h.collider)) return true;
                    return false;
                }
                for (float s = 0.25f; s < length - 0.1f; s += 0.5f)
                {
                    Vector3 p = w.From + d.normalized * s;
                    p.y = w.FloorAlong(s);
                    all++;
                    up = Mathf.Max(up, p.y);
                    if (Meets(p + Vector3.up * 0.25f)) low++;
                    if (Meets(p + Vector3.up * 1.75f)) high++;
                    if (Meets(p + Vector3.up * 2.35f)) over++;
                }
                blocks.Add($"{length:0.0} m, {w.GetComponents<BoxCollider>().Length} boxes, follows {w.Follows}");
            }
            return $"[FxSheet] {name} walls: {all} places, solid by the floor {low}, under the top {high}, over the top {over} (none wanted), highest floor {up:0.00} m; {string.Join(" / ", blocks)}";
        }

        void SetCaption(string a, string b)
        {
            title?.Destroy();
            note?.Destroy();
            title = note = null;
            if (Bare) return;
            title = new PawnRushSkillFx.Text3D(cam.transform, font, a, Color.white, 0.056f);
            note = new PawnRushSkillFx.Text3D(cam.transform, font, string.IsNullOrEmpty(b) ? " " : b, new Color(1f, 0.9f, 0.6f), 0.034f);
        }

        /// <summary>The key the probe has just pressed, for a moment at the bottom of the picture.</summary>
        void ShowKey()
        {
            if (Bare) return;
            if (PawnRushSkillProbe.HintSerial != keySerial)
            {
                keySerial = PawnRushSkillProbe.HintSerial;
                key?.Destroy();
                key = new PawnRushSkillFx.Text3D(cam.transform, font, $"[ {PawnRushSkillProbe.Hint} ]", new Color(1f, 0.85f, 0.3f), 0.05f);
                keyLeft = 0.8f;
            }
            keyLeft -= 1f / Fps;
            bool on = keyLeft > 0f && key != null;
            keyStrip.gameObject.SetActive(on);
            key?.Place(cam.transform.TransformPoint(new Vector3(0f, -0.335f, 1f)), cam, on ? 1f : 0.001f, Mathf.Clamp01(keyLeft / 0.3f));
        }

        const int PortraitW = 600, PortraitH = 680;

        /// <summary>A still of P1 as <paramref name="shot"/>'s piece (it stands there a moment first): everything else
        /// hidden, the camera framing the piece from the front and a little to its right, no post-processing; written as
        /// <c>&lt;folder&gt;/Portrait_&lt;piece&gt;.png</c> with a clear ground. Drawn twice as large and halved, for smooth
        /// edges.</summary>
        IEnumerator Portrait(string folder, Shot shot, Vector3 face)
        {
            for (int f = 0; f < 40; f++) yield return null;
            var pawn = game.players[0].pawn;
            if (pawn == null) yield break;
            var bounds = new Bounds();
            bool any = false;
            foreach (var r in pawn.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            if (!any)
            {
                Debug.LogWarning($"[FxSheet] {shot.name}: no renderer under P1");
                yield break;
            }
            var hidden = new List<Renderer>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && !r.transform.IsChildOf(pawn.transform))
                {
                    r.enabled = false;
                    hidden.Add(r);
                }
            // A camera of its own each time: a new one has no post-processing (URP's default) and no bloom, so the
            // ground stays clear (the filming camera, once it has filmed, keeps its grade on).
            var still = new GameObject("Portrait camera").AddComponent<Camera>();
            still.CopyFrom(cam);
            still.enabled = false;
            still.clearFlags = CameraClearFlags.SolidColor;
            still.backgroundColor = new Color(0f, 1f, 0f, 0f);
            still.allowHDR = false;
            still.allowMSAA = false;
            still.fieldOfView = 26f;
#if CF_URP
            var urp = still.GetComponent<UniversalAdditionalCameraData>();
            if (urp != null) urp.renderPostProcessing = false;
#endif

            face = new Vector3(face.x, 0f, face.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, face);
            float size = Mathf.Max(bounds.size.y, Mathf.Max(bounds.size.x, bounds.size.z) * 0.8f);
            float dist = size * 0.6f / Mathf.Tan(still.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 target = bounds.center + Vector3.up * (size * 0.02f);
            Vector3 at = target + (face + right * 0.45f + Vector3.up * 0.25f).normalized * dist;
            still.transform.SetPositionAndRotation(at, Quaternion.LookRotation(target - at, Vector3.up));

            int w2 = PortraitW * 2, h2 = PortraitH * 2;
            var rt = new RenderTexture(w2, h2, 24, RenderTextureFormat.ARGB32);
            still.targetTexture = rt;
            still.Render();
            still.targetTexture = null;
            RenderTexture.active = rt;
            var big = new Texture2D(w2, h2, TextureFormat.RGBA32, false);
            big.ReadPixels(new Rect(0, 0, w2, h2), 0, 0);
            big.Apply();
            RenderTexture.active = null;

            foreach (var r in hidden) if (r != null) r.enabled = true;
            Destroy(still.gameObject);

            // The ground clear: the alpha the render kept, else the green it was cleared to.
            var px = big.GetPixels32();
            bool alphaKept = px[0].a < 128 && px[px.Length - 1].a < 128;
            if (!alphaKept)
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    px[i].a = (byte)(c.g - Mathf.Max(c.r, c.b) > 90 ? 0 : 255);
                }
            // Halved (each pixel the four under it, weighed by their alpha).
            var small = new Color32[PortraitW * PortraitH];
            for (int y = 0; y < PortraitH; y++)
                for (int x = 0; x < PortraitW; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = px[(y * 2 + (k >> 1)) * w2 + x * 2 + (k & 1)];
                        r += c.r * c.a;
                        g += c.g * c.a;
                        b += c.b * c.a;
                        a += c.a;
                    }
                    small[y * PortraitW + x] = a == 0 ? new Color32(0, 0, 0, 0)
                        : new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / 4));
                }
            var tex = new Texture2D(PortraitW, PortraitH, TextureFormat.RGBA32, false);
            tex.SetPixels32(small);
            tex.Apply();
            string path = Path.Combine(folder, "Portrait_" + shot.piece + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Destroy(big);
            Destroy(rt);
            Debug.Log($"[FxSheet] {shot.name}: portrait → {path} (ground clear by {(alphaKept ? "alpha" : "green")})");
        }

        /// <summary>A dark strip across the picture at <paramref name="y"/> (the caption's at the top, the key's at the bottom).</summary>
        static Transform Banner(Transform parent, float y, float width, float height)
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            var go = new GameObject("Caption strip");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 1.05f);
            go.transform.localScale = new Vector3(width, height, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.05f, 0.08f, 0.19f, 0.72f) };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>R1227: dark boards, a picture only (no collider), a hair over the floor.</summary>
        void LayDarkFloor()
        {
            var tex = new Texture2D(256, 256, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color[256 * 256];
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    bool odd = (x / 128 + y / 128) % 2 == 1, joint = x % 128 < 2 || y % 128 < 2;
                    float grain = Mathf.PerlinNoise(odd ? x * 0.35f : x * 0.03f, odd ? y * 0.03f : y * 0.35f);
                    Color c = Color.Lerp(new Color(0.2f, 0.115f, 0.07f), new Color(0.36f, 0.22f, 0.13f), grain * 0.75f + (odd ? 0.2f : 0f));
                    px[y * 256 + x] = joint ? new Color(0.09f, 0.05f, 0.03f) : c;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "Dark floor (film)";
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(new Vector3(0f, 0.003f, 0f), Quaternion.Euler(90f, 0f, 0f));
            go.transform.localScale = new Vector3(90f, 90f, 1f);
            var m = ChessFight.Game.LitMaterials.NewLit(Color.white, 0.55f);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", new Vector2(45f, 45f));
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
        }

        /// <summary>R996: P1 on <see cref="CasterTeam"/>, and the effects drawn for <see cref="ViewAs"/>'s screen (the staged
        /// dummies put on the other team for "enemy").</summary>
        void Whose()
        {
            var p1 = game.players.Length > 0 ? game.players[0].pawn : null;
            if (p1 == null) return;
            if (CasterTeam >= 0 && p1.Team != CasterTeam)
            {
                PawnRushSkillBed.PutOnTeam(game, p1, CasterTeam);   // (as the scene's own key does)
            }
            if (ViewAs == "enemy")
            {
                int other = p1.Team == Teams.Black ? Teams.White : Teams.Black;
                foreach (var d in game.dummies) if (d != null) d.Team = other;
                PawnRushSkillFx.FilmViewer = () => game.dummies.Count > 0 ? game.dummies[0] : null;
            }
            else if (ViewAs == "spectator") PawnRushSkillFx.FilmViewer = () => null;
            else PawnRushSkillFx.FilmViewer = null;
        }

        void Clean()
        {
            PawnRushSkillFx.FilmViewer = null;
            Time.captureFramerate = 0;
            LabCamera.GameTimeClock = false;
            if (game != null) game.SuppressInput = false;
            if (PawnRushSkillFx.ViewOverride == cam) PawnRushSkillFx.ViewOverride = null;
            foreach (var crown in PawnRushGaugeCrown.All) if (crown != null) crown.gameObject.SetActive(true);
            title?.Destroy();
            note?.Destroy();
            key?.Destroy();
            if (rtBig != null) Destroy(rtBig);
            if (rtCell != null) Destroy(rtCell);
            if (sheet != null) Destroy(sheet);
            if (frame != null) Destroy(frame);
        }

        // R1227: every sound started while a shot rolls, with its moment in it (seconds from the shot's first frame).
        void HeardClip(AudioClip clip, float level, float pitch, float delay)
        {
            if (rolling && clip != null) Debug.Log($"[FxSheet] sound {(float)frameNo / Fps + delay:0.00} {clip.name} level {level:0.00} pitch {pitch:0.00} length {clip.length:0.00}");
        }

        void HeardSkill(string clip, float level, float pan)
        {
            if (rolling) Debug.Log($"[FxSheet] sound {(float)frameNo / Fps:0.00} skill:{clip} level {level:0.00}");
        }

        void OnDestroy()
        {
            PawnRushSkillFx.UltSoundPlayed -= HeardClip;
            PawnRushSkillSfx.Played -= HeardSkill;
            if (Time.captureFramerate == Fps) Clean();
        }
    }
}
