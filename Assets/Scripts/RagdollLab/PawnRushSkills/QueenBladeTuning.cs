using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30): the numbers of the queen's combo (RagdollPawn.QueenBlade.cs), which the host's rules and every PC's picture
    /// (PawnRushSkillFx.QueenBlade*.cs) go by alike. Metres, seconds, degrees; a piece is about 1 m tall.
    /// Planned anew (dy 12-30 20:26, "그래, 바로 진행해줘봐"): the day goes dark, a board of light spreads from under her feet, and whoever stands on
    /// it is her prey; she does not swing her limbs, she is there in an instant, stops, and what she passed blows up. Only the first of
    /// the five steps is made, in two looks to choose from; the others follow once dy likes it.
    /// </summary>
    public static class QueenBladeTuning
    {
        // ---- the board
        /// <summary>One square. (dy 12-30 19:29: the way must be neither long nor wide - Pawn Rush's ways are 4 to 8 m wide.)</summary>
        public const float Square = 0.85f;
        /// <summary>The board's files to her left and right of her own, and its ranks behind and ahead of her.</summary>
        public const int FilesLeft = 3, FilesRight = 4, RanksAhead = 7;

        // ---- 1 오픈 파일: the file before her
        /// <summary>0: fast and sharp (가), dy's choice, 12-30 21:49 ("돌진기잖아. 그니까 빠르고 날카롭게가 좋은데"). 1: heavy, as a giant piece moved by a
        /// hand (나). -1: by turns.</summary>
        public static int OpenStyle = 0;
        /// <summary>What it is clothed in (dy 12-30 21:51, "이펙트가 너무 살벌하지 않은가 싶기도 한데"): the first, dark one; A it with less force; B the red
        /// carpet; C the gold arrow of a move; D rose petals. -1: A to D by turns, to choose from.</summary>
        public static int OpenLook = -1;
        public const int LookDark = 0, LookSoft = 1, LookCarpet = 2, LookArrow = 3, LookPetals = 4;
        /// <summary>How long it takes to run down the file as it goes off, by look (the carpet: from her end of it).</summary>
        public static readonly float[] OpenRun = { 0.09f, 0.09f, 0.42f, 0.05f, 0.16f };
        /// <summary>The wind-up (dy 21:49: long enough to see it and to stop her: "시전 준비 동안 방해할 수 있게"), the pass, the silence after it and how long she stands there once it has gone off: of the fast one, of the
        /// heavy one.</summary>
        public static readonly float[] OpenWind = { 2.2f, 2.4f }, OpenPass = { 0.15f, 0.46f }, OpenHush = { 1.15f, 0.85f };
        public static float OpenRest = 1.5f;
        /// <summary>How far she goes (seven squares), how wide the file takes them (three squares), how far below and above her feet
        /// ("높이가 각각 서로 다를 수가 있어"), how far before her front.</summary>
        public static float OpenFar = 7f * Square, OpenHalf = 1.55f * Square, OpenLow = 2.4f, OpenOver = 4f, OpenFront = 0.55f;
        /// <summary>What goes off throws them this high and this far out to the sides.</summary>
        public static float OpenHigh = 3.9f, OpenOut = 2.3f;
        /// <summary>The heavy one carries her this high in its middle.</summary>
        public static float OpenFloat = 0.42f;

        public static float Pass(bool heavy, float u) => heavy ? Mathf.Pow(Mathf.Clamp01(u), 1.7f) : Mathf.Clamp01(u);

        // ---- the sword (its mesh's own metres, from the middle of the grip; drawn at Sword times that)
        /// <summary>The tip, the guard and the pommel's end along it, the blade's half width.</summary>
        public const float Tip = 1.95f, Guard = 0.2f, Pommel = -0.38f, HalfWide = 0.15f;
        /// <summary>1.3 m from end to end: as long as she is tall, for arms as short as hers.</summary>
        public const float Sword = 0.56f;

        /// <summary>(플랫, PawnRushSkillFacts: how long the last step will flatten.)</summary>
        public static float MateFlat = 2.6f;

        public static Vector3 Way(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
    }

    /// <summary>The moments of the combo (SkillFxKind.QueenBlade's count).</summary>
    public static class QueenBladeFx
    {
        /// <summary>Wind: size the wind-up; Go: size the pass, normal.x how far; Stop: size the silence; Burst: normal.x how far. All of
        /// them: normal.y 1 the heavy one, normal.z its look (OpenLook). Cut (target): one passed; Hit (target): one thrown.</summary>
        public const int OpenWind = 1, OpenGo = 2, OpenStop = 3, OpenBurst = 4, OpenCut = 5, OpenHit = 6,
                         Over = 50, Miss = 51;
    }
}
