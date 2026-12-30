using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30): the numbers of the queen's greatsword combo (RagdollPawn.QueenBlade.cs), and the sword's own ways
    /// (where the blade points at a moment), which the host's rules and every PC's picture (PawnRushSkillFx.QueenBlade*.cs)
    /// work out alike. Metres, seconds, degrees; a piece is about 1 m tall, the sword 2.35 m long.
    /// </summary>
    public static class QueenBladeTuning
    {
        // ---- the whole
        /// <summary>After a step that hit: how long the skill key plays the next one.</summary>
        public static float Window = 2.4f;
        /// <summary>...and the last one, the sword standing over there with them hung on it.</summary>
        public static float WindowMate = 3.2f;
        /// <summary>After a step: before the next may start, and how long she stands there when it hit nobody.</summary>
        public static float Link = 0.1f, Missed = 0.7f;
        /// <summary>How fast she turns after the camera while a step winds up (degrees a second).</summary>
        public static float WindTurn = 260f;

        // ---- 1 오픈 파일: the charge, pushing them up into a heap
        public static float FileWind = 0.85f, FileSpeed = 10.5f, FileStart = 5f, FileDist = 9f, FileHalf = 1.15f, FileAhead = 1.3f, HeapAhead = 1.05f;
        /// <summary>The heap lies there in a pile this long after it (s); then they scramble up.</summary>
        public static float HeapLies = 1.1f;

        // ---- 2 캡처: the scoop
        /// <summary>The toss: how far and how high (truly, under what pulls a limp body): high rather than far, so that they come down into
        /// the whirl that follows.</summary>
        public static float ScoopWind = 0.24f, ScoopAt = 0.09f, ScoopTime = 0.42f, ScoopReach = 2.5f, ScoopHalfAngle = 105f, ScoopDist = 3.8f, ScoopHigh = 4.2f;

        // ---- 3 퍼페추얼 체크: dragged round by it
        public static float SpinWind = 0.3f, SpinTime = 2.8f, SpinSpeed = 4.4f, SpinSwing = 1.3f, SpinTurn = 80f, SpinReach = 2.15f, SpinHigh = 1.5f;
        public static float SpinRate = 900f, SpinRateStart = 420f, SpinEase = 0.45f;
        /// <summary>One struck is passed over this long; after so many bounces the next sends it off for good.</summary>
        public static float SpinAgain = 0.32f;
        public static int SpinBounces = 3;
        /// <summary>A bounce: how high (m), how far round her (from this to this many degrees on, this near to this far from where she
        /// will be) it comes down again, no faster than this (m/s); the last one: how far and how high.</summary>
        public static float BounceHigh = 1.15f, BounceOn = 45f, BounceOnMost = 125f, BounceNear = 1.2f, BounceFar = 2.3f, BounceMost = 9f, HomeDist = 6.5f, HomeHigh = 2.4f;

        // ---- 4 퀸 희생: her only sword thrown
        public static float ThrowWind = 0.5f, FlySpeed = 16f, FlyDist = 12f, FlyLeast = 1.6f, FlyCatch = 1.3f, FlyHigh = 0.55f, FlyRate = 1080f;
        /// <summary>The blade in the floor (m), its lean back towards her (degrees), the blow round it, how long they hang.</summary>
        public static float StuckDeep = 0.42f, StuckLean = 14f, StuckBlow = 1.7f, HangTime = 2f;

        // ---- 5 체크메이트: the tower laid down
        public static float RunSpeed = 9f, RunMost = 2.6f, RunReach = 0.7f, RaiseTime = 0.95f, RaiseTurn = 130f, FallTime = 1.25f;
        public static float MateLong = 10f, MateHalf = 1.2f, MateShock = 2.1f, MateAhead = 0.55f, MateHigh = 2.4f, MateFlat = 2.6f, MateRest = 0.85f;
        /// <summary>The sword's size as the tower (its own 2.35 m long).</summary>
        public static float MateScale = 4.45f;

        // ---- the sword (its own metres, from the middle of the grip)
        /// <summary>The tip, the guard and the pommel's end along it, the blade's half width.</summary>
        public const float Tip = 1.95f, Guard = 0.2f, Pommel = -0.38f, HalfWide = 0.15f;

        /// <summary>The blade's way (degrees round, on from where the spin began) <paramref name="t"/> seconds into the spin.</summary>
        public static float SpinAngle(float t) => SpinRate * t - (SpinRate - SpinRateStart) * SpinEase * (1f - Mathf.Exp(-Mathf.Max(0f, t) / SpinEase));

        /// <summary>...and the thrown one's, <paramref name="t"/> seconds after it left her hands.</summary>
        public static float FlyAngle(float t) => FlyRate * t;

        /// <summary>The tower's lean (0 upright, 90 down) at <paramref name="u"/> of its fall (0..1): slowly at first, as a king is
        /// laid down, then all of it.</summary>
        public static float MateTilt(float u)
        {
            u = Mathf.Clamp01(u);
            return 90f * (0.10f * u + 0.90f * Mathf.Pow(u, 3.4f));
        }

        public static Vector3 Way(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

        /// <summary>Where the <paramref name="n"/>th in the heap is (right, up, ahead of the blade's middle): three on the floor,
        /// two on them, one on top, then round it.</summary>
        public static Vector3 HeapSpot(int n)
        {
            switch (n)
            {
                case 0: return new Vector3(0f, 0.30f, 0f);
                case 1: return new Vector3(-0.52f, 0.28f, -0.08f);
                case 2: return new Vector3(0.52f, 0.28f, -0.08f);
                case 3: return new Vector3(-0.27f, 0.72f, 0.02f);
                case 4: return new Vector3(0.27f, 0.72f, 0.02f);
                case 5: return new Vector3(0f, 1.12f, 0f);
                default:
                    int k = n - 6;
                    return new Vector3((k % 2 == 0 ? -1f : 1f) * 0.95f, 0.28f + 0.4f * (k / 2), -0.15f);
            }
        }

        /// <summary>Where the <paramref name="n"/>th on the thrown sword hangs, in the sword's own frame (across the guard, off the
        /// flat, along it from the grip): over the two arms of the guard, on the pommel, then down the blade.</summary>
        public static Vector3 HangSpot(int n)
        {
            switch (n)
            {
                case 0: return new Vector3(-0.30f, 0.07f, 0.08f);
                case 1: return new Vector3(0.30f, 0.07f, 0.08f);
                case 2: return new Vector3(0f, 0f, -0.50f);
                case 3: return new Vector3(-0.30f, -0.22f, 0.62f);
                case 4: return new Vector3(0.30f, 0.22f, 0.62f);
                default: return new Vector3((n % 2 == 0 ? 0.34f : -0.34f), 0.2f, 1.0f);
            }
        }
    }

    /// <summary>The moments of the combo (SkillFxKind.QueenBlade's count).</summary>
    public static class QueenBladeFx
    {
        public const int FileWind = 1, FileGo = 2, FileHit = 3, FileEnd = 4,          // 1: size seconds; the end: normal.x 0 far enough, 1 a wall, 2 an edge
                         ScoopWind = 10, Scoop = 11, ScoopHit = 12,
                         SpinWind = 20, SpinGo = 21, SpinHit = 22, SpinEnd = 23, SpinWall = 24,   // go: normal.x the yaw it begins at
                         ThrowWind = 30, Throw = 31, Catch = 32, Stuck = 33, Blow = 34, Drop = 35,
                         MateRun = 40, MateRaise = 41, MateFall = 42, MateDown = 43, MateHit = 44, MateShock = 45,
                         Over = 50, Miss = 51, Cry = 60;   // a cry: size the word
    }
}
