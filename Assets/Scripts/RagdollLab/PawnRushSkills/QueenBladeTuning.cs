using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30): the numbers of the queen's greatsword combo (RagdollPawn.QueenBlade.cs), five single blows, which the host's
    /// rules and every PC's picture (PawnRushSkillFx.QueenBlade*.cs) go by alike. Metres, seconds, degrees; a piece is about 1 m tall,
    /// the sword 2.35 m long.
    /// </summary>
    public static class QueenBladeTuning
    {
        // dy 12-30 18:57: "스킬 하나하나가 엄청 강력한 대신 선딜레이가 있고, 특히 강한 스킬일수록 시전 도중에 적한테 밀치기 당해서 넘어지면 캔슬 …
        // 한 방 한 방의 호흡이 있고 그 사이사이에 멈춤이 있어야 돼": a wind-up anyone sees coming, longer with each step, the last the longest
        // (0.8, 0.9, 1.05, 1.25, then 1.7 and the 1.25 of its fall); the blow; she stands still with it (Hold); the next wind-up.
        /// <summary>After a blow that hit: how long the skill key plays the next one; how long she stands there with it before anything else
        /// (the weight of it); how long when it hit nobody.</summary>
        public static float Window = 2.8f, Hold = 0.6f, Missed = 1f;
        /// <summary>The last of a wind-up, in which the sword comes down.</summary>
        public static float Strike = 0.1f;
        /// <summary>How fast she turns after the camera while she lifts it (degrees a second).</summary>
        public static float WindTurn = 260f;

        // ---- 1 오픈 파일: the file of squares before her jumps up
        public static float FileWind = 0.8f, FileLong = 10f, FileHalf = 1.35f, FileSpeed = 38f, FileTime = 0.3f, FileOut = 3.6f, FileHigh = 2.6f;

        // ---- 2 캡처: put down on their square
        public static float CapWind = 0.9f, CapAir = 0.34f, CapHigh = 1.5f, CapReach = 7.5f, CapCone = 60f, CapEmpty = 3.5f, CapTake = 1.35f, CapJolt = 2.6f, CapOut = 8.5f, CapOutHigh = 3f;

        // ---- 3 퍼페추얼 체크: the floor struck like a drum
        public static float DrumWind = 1.05f, DrumReach = 7f, DrumHigh = 2.3f;
        public static int DrumTimes = 4;

        // ---- 4 퀸 희생: herself, from above
        public static float LeapWind = 1.25f, LeapUpTime = 0.42f, LeapHang = 0.26f, LeapDrop = 0.15f, LeapHigh = 5.2f, LeapFar = 8f, LeapCone = 75f, LeapEmpty = 4.5f, LeapReach = 3.6f, LeapMissed = 1.8f;

        // ---- 5 체크메이트: the tower laid down
        public static float RaiseTime = 1.7f, RaiseTurn = 130f, FallTime = 1.25f;
        public static float MateLong = 10f, MateHalf = 1.2f, MateShock = 2.1f, MateAhead = 0.55f, MateHigh = 2.4f, MateFlat = 2.6f, MateRest = 0.95f;
        /// <summary>The sword's size as the tower (its own 2.35 m long).</summary>
        public static float MateScale = 4.45f;

        // ---- the sword (its own metres, from the middle of the grip)
        /// <summary>The tip, the guard and the pommel's end along it, the blade's half width.</summary>
        public const float Tip = 1.95f, Guard = 0.2f, Pommel = -0.38f, HalfWide = 0.15f;

        /// <summary>The tower's lean (0 upright, 90 down) at <paramref name="u"/> of its fall (0..1): slowly at first, as a king is
        /// laid down, then all of it.</summary>
        public static float MateTilt(float u)
        {
            u = Mathf.Clamp01(u);
            return 90f * (0.10f * u + 0.90f * Mathf.Pow(u, 3.4f));
        }

        public static Vector3 Way(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
    }

    /// <summary>The moments of the combo (SkillFxKind.QueenBlade's count).</summary>
    public static class QueenBladeFx
    {
        public const int FileWind = 1, FileSlam = 2, FileHit = 3,   // slam: size how far the file goes
                         CapWind = 10, CapGo = 11, CapLand = 12, CapHit = 13,
                         DrumWind = 20, DrumSlam = 21, Boing = 22,   // boing: normal.y the bounce (0: the blow itself)
                         LeapWind = 30, LeapUp = 31, LeapDown = 32, LeapLand = 33, LeapHit = 34,
                         MateRaise = 41, MateFall = 42, MateDown = 43, MateHit = 44, MateShock = 45,
                         Over = 50, Miss = 51;   // over, miss: size the step
    }
}
