using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30): the numbers of the queen's greatsword combo (RagdollPawn.QueenBlade.cs), five heavy blows, each with a shape of its own, which the host's
    /// rules and every PC's picture (PawnRushSkillFx.QueenBlade*.cs) go by alike. Metres, seconds, degrees; a piece is about 1 m tall,
    /// the sword 2.35 m long.
    /// </summary>
    public static class QueenBladeTuning
    {
        // dy 12-30 18:57: "스킬 하나하나가 엄청 강력한 대신 선딜레이가 있고, 특히 강한 스킬일수록 시전 도중에 적한테 밀치기 당해서 넘어지면 캔슬 …
        // 한 방 한 방의 호흡이 있고 그 사이사이에 멈춤이 있어야 돼": a wind-up anyone sees coming, longer with each step, the last the longest
        // (0.8, 0.9, 1.05, 1.25, then 1.7 and the 1.25 of its fall); the blow; she stands still with it (Hold); the next wind-up.
        // dy 12-30 19:29 (on the third draft's plan): "우리 게임에서는 저렇게 스킬 쓰는 동선이 길거나 넓어선 안 돼 … 가장 평지이고 넓은 미니게임 공간마저도 저렇게 스킬을
        // 쓸 공간이 되진 않거든." A team's floor in a mini-game room is 20 x 20 m with the game standing in it, a course's way 4 to 8 m wide:
        // the whole combo stays within a lane about 4 m wide, she herself goes no more than 6 m, the tower lies 6.5 m long. What it needs it
        // takes upwards.
        /// <summary>After a blow that hit: how long the skill key plays the next one; how long she stands there with it before anything else
        /// (the weight of it); how long when it hit nobody.</summary>
        public static float Window = 3f, Hold = 0.5f, Missed = 1f;
        /// <summary>The last of a wind-up, in which the sword strikes.</summary>
        public static float Strike = 0.1f;
        /// <summary>How fast she turns after the camera in a wind-up (degrees a second).</summary>
        public static float WindTurn = 260f;

        // ---- 1 오픈 파일: the sword held across before her like a bulldozer's blade; all of them pushed into one heap
        public static float FileWind = 0.8f, FileStart = 4f, FileSpeed = 9f, FileDist = 3.8f, FileHalf = 1.25f, FileAhead = 1.35f, HeapAhead = 1.0f;
        // dy 12-30 19:30: heights differ in this game ("그냥 같은 높이 선상일 때만 스킬을 적중하고 … 높이가 좀 달라지면은 그게 안 됐던 경우가 많아서"): how far below
        // and above her each blow still takes somebody (hips against hips), on a slope, a step, a ledge or in a jump.
        public static float FileLow = 1.5f, FileOver = 2.2f;

        // ---- 2 캡처: the heap struck off like a ball, up more than away
        public static float CapWind = 0.8f, CapReach = 2.9f, CapCone = 100f, CapOut = 2.6f, CapHigh = 4f, CapTime = 0.2f, CapLow = 1.8f, CapOver = 3.2f;

        // ---- 3 퍼페추얼 체크: in under them, the floor struck: they bounce and cannot come down
        public static float DrumWind = 0.9f, DrumFar = 6f, DrumEmpty = 2.5f, DrumLeap = 1.9f, DrumReach = 3.8f, DrumHigh = 2.1f, DrumLow = 3f, DrumOver = 4.5f;
        public static int DrumTimes = 9;

        // ---- 4 퀸 희생: the sword thrown up into the sky; she herself, crown first, knocks them together in the air
        public static float SacWind = 1.05f, SacToss = 0.3f, SacReach = 5.5f, SacDash = 0.19f, SacRest = 0.05f, SacHigh = 2.7f, SacBack = 2.3f, SacDown = 0.3f, SacMissed = 1.8f, SacOver = 6f;
        public static int SacMost = 6;

        // ---- 5 체크메이트: it comes down as a tower, stands, and is tipped over onto them
        public static float RaiseTime = 1.7f, RaiseTurn = 130f, FallTime = 1.15f;
        public static float MateLong = 6.5f, MateHalf = 0.95f, MateShock = 1.9f, MateAhead = 0.55f, MateHigh = 2.4f, MateFlat = 2.6f, MateRest = 0.95f;
        /// <summary>The sword's size as the tower (its own 2.35 m long).</summary>
        public static float MateScale = 2.9f;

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

        /// <summary>Where the <paramref name="n"/>th in the heap is (right, up, ahead of the blade's middle): three on the floor, two on
        /// them, one on top, then round it.</summary>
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

        /// <summary>...and in the ball of them she knocks together in the air (from its middle).</summary>
        public static Vector3 BallSpot(int n)
        {
            if (n == 0) return Vector3.zero;
            float a = n * 2.4f, y = n % 3 == 0 ? 0.42f : n % 3 == 1 ? -0.1f : -0.38f;
            return new Vector3(Mathf.Cos(a) * 0.46f, y, Mathf.Sin(a) * 0.46f);
        }

        public static Vector3 Way(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
    }

    /// <summary>The moments of the combo (SkillFxKind.QueenBlade's count).</summary>
    public static class QueenBladeFx
    {
        public const int FileWind = 1, FileGo = 2, FileHit = 3, FileEnd = 4,
                         CapWind = 10, CapSwing = 11, CapHit = 12,
                         DrumWind = 20, DrumLeap = 21, DrumSlam = 22, Boing = 23,   // boing: normal.y the bounce (0: the blow itself)
                         SacWind = 30, SacToss = 31, SacRam = 32, SacHit = 33, SacEnd = 34,   // toss: the sword leaves her hands; ram: dir the way (up too)
                         MateRaise = 41, MateFall = 42, MateDown = 43, MateHit = 44, MateShock = 45,
                         Over = 50, Miss = 51;   // over, miss: size the step
    }
}
