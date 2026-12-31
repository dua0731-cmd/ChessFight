using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30): the numbers of the queen's combo (RagdollPawn.QueenBlade.cs), which the host's rules and every PC's picture
    /// (PawnRushSkillFx.QueenBlade*.cs) go by alike. Metres, seconds, degrees; a piece is about 1 m tall.
    /// Planned anew (dy 12-30 20:26, "그래, 바로 진행해줘봐"): the day goes dark, a board of light spreads from under her feet, and whoever stands on
    /// it is her prey; she does not swing her limbs, she is there in an instant, stops, and what she passed blows up. All five in the
    /// first look (dy 22:26); each one that hits opens the next; knocked over in a wind-up, that is the end of it.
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
        /// carpet; C the gold arrow of a move; D rose petals. -1: A to D by turns, to choose from. dy 12-30 22:26: "가장 가능성있는건 b지만 전체 스킬은 아예
        /// 처음 버전으로 만들어보고싶어": all five in the first one now; B stays the likeliest to change into.</summary>
        public static int OpenLook = 0;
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
        /// <summary>What goes off throws them this high, and down this far from the file's middle.</summary>
        public static float OpenHigh = 3.7f, OpenOut = 2.0f;
        /// <summary>The heavy one carries her this high in its middle.</summary>
        public static float OpenFloat = 0.42f;

        public static float Pass(bool heavy, float u) => heavy ? Mathf.Pow(Mathf.Clamp01(u), 1.7f) : Mathf.Clamp01(u);

        // ---- from one blow to the next: one that hit somebody opens the next, for a while
        /// <summary>From when on after it went off, and until when, the skill key plays the next one.</summary>
        public static readonly float[] LinkFrom = { 0.75f, 1.45f, 0.8f, 0.8f }, LinkUntil = { 3.4f, 3.7f, 3.4f, 3.4f };
        /// <summary>How many of the five are made.</summary>
        public const int Steps = 5;
        /// <summary>...and whom it hit lies at least until the next can reach him.</summary>
        public static readonly float[] LinkLies = { 3.2f, 0f, 3.9f, 3.9f };

        // ---- 2 캡처: the whole board before her
        /// <summary>The sword raised, slowly (dy 21:49: "다른 건 천천히 해야 돼"); stuck in the floor, and nothing; how long she stands there after.</summary>
        public static float TakeWind = 2.2f, TakeHush = 0.65f, TakeRest = 3.0f;
        /// <summary>Every black square shoots up this high, rank after rank (s each); it stands, and sinks again.</summary>
        public static float TakeTall = 2.1f, TakeRun = 0.035f, TakeStand = 1.25f;
        /// <summary>Whoever is on the board hangs in the air this high above his floor, until then (after the squares are down again: he only
        /// notices then).</summary>
        public static float TakeHigh = 3.1f, TakeAir = 2.25f;

        // ---- 3 퍼페추얼 체크: the eight ways a queen may go, all at once
        /// <summary>At the key she is in the thick of them, at most this far ahead; that takes her so long; the wind-up, in which her images step
        /// out one by one; all eight go; and nothing; how long she stands there after.</summary>
        public static float CheckFar = 3f * Square, CheckMove = 0.13f, CheckWind = 2.2f, CheckGo = 0.15f, CheckHush = 0.95f, CheckRest = 1.8f;
        /// <summary>So many squares each way; how wide a line takes them (squares, from its middle), and how far round herself.</summary>
        public const int Star = 4;
        public static float StarHalf = 0.75f, StarNear = 1.4f;
        /// <summary>The burst runs out along the lines (s a square); it throws them this high and this far out.</summary>
        public static float StarRun = 0.022f, StarHigh = 3.0f, StarOut = 2.6f;
        /// <summary>The images come out from then on, one each so many seconds.</summary>
        public static float ImageFrom = 0.40f, ImageGap = 0.17f;

        // ---- 4 퀸 희생: gone upward, a shadow, and down on it
        /// <summary>Crouched (she can be stopped); on her way up; from the leap until she comes down; the fall itself; how long she stands there after.</summary>
        public static float FallWind = 1.15f, FallUp = 0.16f, FallAir = 2.1f, FallDrop = 0.13f, FallRest = 2.0f;
        /// <summary>Her movement keys push the shadow about: so fast, so far from where she left; for the last bit it stays.</summary>
        public static float FallSpeed = 3.4f, FallFar = 5f, FallLock = 0.45f;
        /// <summary>How high she goes; how far round it takes them; it throws them this high and this far.</summary>
        public static float FallFrom = 9f, FallRound = 3.1f, FallHigh = 3.3f, FallOut = 2.7f;

        // ---- 5 체크메이트: a sword up to the sky, and down across the whole board
        /// <summary>It grows in three goes; it leans and comes down; flat on the board, and nothing; how long she stands there after the board has split.</summary>
        public static float MateWind = 2.8f, MateDrop = 0.58f, MateHush = 0.85f, MateRest = 3.4f;
        /// <summary>How far it reaches (twelve squares), how wide it lies on them to each side, how far to each side the board throws them off.</summary>
        public static float MateFar = 12f * Square, MateHalf = 1.2f, MateWide = 4.5f * Square, MateOver = 8f;
        public static float MateHigh = 2.6f, MateOut = 2.4f;
        /// <summary>Whoever is under it (dy 12-30 22:41: 납작이 is the knight's alone) stands up on the spot, stiff as a piece of the set; when the halves of
        /// the board are down again they are tipped over, one after another, as one lays down one's king; and lie there so long.</summary>
        public static float MateStand = 0.16f, MateTip = 0.80f, MateTipGap = 0.21f, MateTipping = 0.62f, MateLies = 2.4f;
        /// <summary>How far both halves of the board are tipped up at the crack (degrees), <paramref name="w"/> seconds after it split there.</summary>
        public static float MateTilt(float w)
        {
            if (w <= 0f) return 0f;
            float up = 1f - Mathf.Pow(1f - Mathf.Clamp01(w / 0.14f), 3f), down = Mathf.Clamp01((w - 0.52f) / 0.22f);
            return 15f * up * (1f - down * down) + (w > 0.74f ? 3f * Mathf.Exp(-(w - 0.74f) * 7f) * Mathf.Abs(Mathf.Sin((w - 0.74f) * 14f)) : 0f);
        }
        /// <summary>It runs down the board so fast (s a rank).</summary>
        public const float MateRun = 0.010f;
        /// <summary>Its board: this many ranks, this many files to each side.</summary>
        public const int MateRanks = 11, MateFiles = 4;
        /// <summary>The blade in the sky: so many times her sword's length and breadth.</summary>
        public static float SkyLong = 10.6f, SkyWide = 13f;

        // ---- the sword (its mesh's own metres, from the middle of the grip; drawn at Sword times that)
        /// <summary>The tip, the guard and the pommel's end along it, the blade's half width.</summary>
        public const float Tip = 1.95f, Guard = 0.2f, Pommel = -0.38f, HalfWide = 0.15f;
        /// <summary>1.3 m from end to end: as long as she is tall, for arms as short as hers.</summary>
        public const float Sword = 0.56f;

        public static Vector3 Way(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
    }

    /// <summary>The moments of the combo (SkillFxKind.QueenBlade's count).</summary>
    public static class QueenBladeFx
    {
        /// <summary>Wind: size the wind-up; Go: size the pass, normal.x how far; Stop: size the silence; Burst: normal.x how far. All of
        /// them: normal.y 1 the heavy one, normal.z its look (OpenLook). Cut (target): one passed; Hit (target): one thrown.</summary>
        public const int OpenWind = 1, OpenGo = 2, OpenStop = 3, OpenBurst = 4, OpenCut = 5, OpenHit = 6,
                         /* Wind: size the wind-up; Stab: the silence; Rise: how long they hang; Hit (target): one thrown up. */
                         TakeWind = 11, TakeStab = 12, TakeRise = 13, TakeHit = 16,
                         /* Wind: at where she will be, size the wind-up; Go: size the pass; Stop: the silence; Burst; Cut, Hit (target). */
                         CheckWind = 21, CheckGo = 22, CheckStop = 23, CheckBurst = 24, CheckCut = 25, CheckHit = 26,
                         /* Wind: the crouch; Up: size until she is down again (the spot is her PlanPoint); Down: size how far round; Hit (target). */
                         FallWind = 31, FallUp = 32, FallDown = 33, FallHit = 36,
                         /* Wind: it grows; Drop: size how long it falls; Land: the silence; Split; Cut: one under it; Down: he has tipped over; Hit: one thrown off (target). */
                         MateWind = 41, MateDrop = 42, MateLand = 43, MateSplit = 44, MateCut = 45, MateHit = 46, MateDown = 47,
                         Over = 50, Miss = 51,
                         /* The five of QueenChainTuning (QueenMoves.cs): Chain + 10 times the step + 0 the wind-up (size: how long), 1 it goes, 2 it has landed
                            (the fourth, the fifth; size: how far round), 3 one struck (target; size: how fast), 5 the lane is laid (the first: from here on she
                            turns no more). at: the first: her feet, normal.x how far she goes; the second, the third: the board's middle, normal the way up from
                            it; the fourth: the crown's middle; the fifth: where she comes down. */
                         Chain = 100,
                         /* Over's size, when an enemy's hand has made her drop her sword. */
                         Dropped = 9;
        public static bool OfChain(int what) => what >= Chain + 10 && what < Chain + 60;
        public static int ChainStep(int what) => OfChain(what) ? (what - Chain) / 10 : 0;
        public static int ChainPart(int what) => OfChain(what) ? (what - Chain) % 10 : -1;
        /// <summary>It has gone off: whatever becomes of her now, the blow was dealt.</summary>
        public static bool Dealt(int what) => what == OpenBurst || what == TakeRise || what == CheckBurst || what == FallUp || what == FallDown || what == MateDrop || what == MateLand || what == MateSplit;
    }
}
