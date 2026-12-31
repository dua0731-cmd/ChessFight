using System;
using System.Collections.Generic;
using UnityEngine;
using P = ChessFight.RagdollLab.QueenPose;
using C = ChessFight.RagdollLab.QueenChainTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252, the fourth plan of the queen's combo: its numbers, for the host's rules (RagdollPawn.QueenChain.cs) and every PC's picture
    /// (PawnRushSkillFx.QueenChain.cs). dy 2026-12-31 09:00 KST: a two-handed greatsword bigger than she is, so heavy that its point rests
    /// on the floor, handled as if it were nothing; the first move is calling it into her hand; the sword is only the means: she overwhelms
    /// with strong area skills one after another. 11:12, on the film of it: "좋아. 너 추천대로 가고, 이펙트는 왕실 행차로 가자".
    ///   1 Queen's Gambit   she and the sword one spear down the lane; whoever is in it is dragged after her into a heap.
    ///   2 Brilliant!!      the blade under the edge of a chessboard that lies hidden in the floor, and the whole board thrown up over her
    ///                      shoulder: everyone on it flies; the sword goes on up into the sky.
    ///   3 Double Check     not looking round, she opens her arms and the board's halves rise behind her like wings; one clap, and it shuts
    ///                      like a book on whoever is over it.
    ///   4 Checkmate        a leap into the midst of them; she takes the falling sword out of the air and plants it: everything flies off
    ///                      from there, in the eight ways a queen goes.
    /// Each has a wind-up (knocked over in it: that was all) and a pause after it. Seconds, metres, degrees; a piece is about 1 m tall.
    /// The times of a blow are its movement's own: a hit stop (Hold...) is not counted, on the host and in the picture alike.
    /// </summary>
    public static class QueenChainTuning
    {
        /// <summary>false: the five dark blows of 12-30 (RagdollPawn.QueenBlade.cs), to compare.</summary>
        public static bool On = true;
        public const int Steps = 4;
        /// <summary>The names as they are called and written (to be changed here alone; the voices: Resources/QueenBladeSfx/QcName1..4).</summary>
        public static readonly string[] Names = { "Queen's Gambit", "Brilliant!!", "Double Check", "Checkmate" };

        /// <summary>The wind-ups. The first has the calling of the sword in it: it lands beside her, she has it out of the floor, its point rests;
        /// at Locks the lane is laid and she turns no more.</summary>
        public static readonly float[] Wind = { 1.45f, 0.46f, 0.44f, 0.42f };
        public const float Lands = 0.30f, Drawn = 0.57f, Rests = 0.80f, Locks = 0.95f;
        /// <summary>After a blow: from when on the key plays the next (asked for sooner, it comes then); until when; from when on her own keys
        /// end it instead; how long the last lets her stand there.</summary>
        public static readonly float[] LinkFrom = { 0.45f, 0.31f, 0.37f };
        public const float LinkUntil = 2.0f, WalkFrom = 1.0f, LastRest = 1.45f, AskEarly = 0.9f;
        /// <summary>How long whoever it struck stays down, at least.</summary>
        public static readonly float[] Lies = { 1.7f, 2.1f, 2.1f, 2.0f };
        /// <summary>How far below and above the blow's own floor it reaches.</summary>
        public static float Low = 3.2f, Over = 5.5f;
        /// <summary>Everything stands still for so long as a blow lands.</summary>
        public const float HoldDash = 0.07f, HoldHeave = 0.12f, HoldClap = 0.13f, HoldStrike = 0.17f;

        // 1 Queen's Gambit
        /// <summary>How far she goes, how long until she has braked; how far to each side and ahead of her she takes them along; the heap: so far beyond
        /// her, there so long after she took each.</summary>
        public static float DashFar = 6.4f, DashHalf = 2.6f, DashFront = 1.3f, HeapFrom = 1.2f, HeapTo = 2.7f, HeapAir = 0.62f;
        public const float DashTime = 0.24f, DashEnd = 0.43f;

        // 2 Brilliant!!: the board
        /// <summary>Half its side; its middle so far before her; whoever is so far beside it goes along.</summary>
        public const float Half = 3.5f, Ahead = 4.08f;
        public static float Beside = 0.6f;
        /// <summary>It carries them so long before it lets them go, and they are about so high in the middle over it AirTime later: when a clap that
        /// follows at once would come.</summary>
        public const float CarryTime = 0.095f, AirTime = 0.845f;
        public static float AirHigh = 1.85f;
        /// <summary>With a wall close before her she hops back first, so far at most, in so long: the board wants room.</summary>
        public const float BackMost = 4.4f, BackTime = 0.20f, BackHigh = 0.42f;

        // 3 Double Check
        /// <summary>The halves come together in Snap, stay shut for Stay, fall open in Open.</summary>
        public const float Snap = 0.10f, Stay = 0.20f, Open = 0.30f, WingsFrom = 0.03f, WingsTime = 0.40f;

        // 4 Checkmate
        public const float LeapTime = 0.40f, CatchAt = 0.30f;
        public static float MateRound = 8.5f;

        // ---- how the board moves (degrees), seconds after it was thrown, after the wings began, after it began to shut
        const float High = 17f, Give = 3.4f, Wide = 27f, Full = 84.5f;
        /// <summary>It gives a little under her pull, creaking.</summary>
        public static float Strain(float u, float now) => Give * u * u + (u > 0.15f ? 0.45f * Mathf.Sin(now * 82f) * u : 0f);
        /// <summary>Its near edge is up so far; it falls flat again.</summary>
        public static float Lift(float t)
        {
            if (t <= 0f) return Give;
            if (t < 0.09f) return Mathf.Max(Give, High * (1f - Mathf.Pow(1f - t / 0.09f, 2f)));
            if (t < 0.43f) return High * (1f - Mathf.Pow((t - 0.09f) / 0.34f, 2f));
            return 2.2f * Mathf.Exp(-14f * (t - 0.43f)) * Mathf.Abs(Mathf.Sin((t - 0.43f) * 26f));
        }
        /// <summary>Each half has risen so far as her arms open.</summary>
        public static float Wing(float t, float now = 0f)
        {
            float u = Mathf.Clamp01(t / WingsTime);
            u = 1f - (1f - u) * (1f - u);
            return Wide * u + (now > 0f && u > 0.3f ? 0.8f * Mathf.Sin(now * 70f) * u : 0f);
        }
        /// <summary>...and shuts from there, stays shut, falls open.</summary>
        public static float Shut(float t)
        {
            if (t <= 0f) return Wide;
            if (t < Snap) return Mathf.Lerp(Wide, Full, Mathf.Pow(t / Snap, 1.5f));
            if (t < Snap + Stay) return Full - 5f * Mathf.Exp(-22f * (t - Snap)) * Mathf.Abs(Mathf.Sin((t - Snap) * 50f));
            return Full * (1f - Mathf.Pow(Mathf.Clamp01((t - Snap - Stay) / Open), 2.2f));
        }

        /// <summary>The board's turn: its z the way she looked, along the floor it lies on.</summary>
        public static Quaternion BoardTurn(Vector3 dir, Vector3 up) => Quaternion.LookRotation(Vector3.ProjectOnPlane(dir, up).normalized, up);

        // ---- how she herself moves, for the host's body and the picture
        /// <summary>The share of her way she has behind her <paramref name="t"/> seconds after she went.</summary>
        public static float DashAt(float t)
        {
            if (t < 0.02f) return Mathf.Lerp(0f, 0.055f, Sq(t / 0.02f));
            if (t < 0.06f) return Mathf.Lerp(0.055f, 0.25f, (t - 0.02f) / 0.04f);
            if (t < 0.17f) return Mathf.Lerp(0.25f, 0.8125f, (t - 0.06f) / 0.11f);
            if (t < DashTime) return Mathf.Lerp(0.8125f, 0.922f, (t - 0.17f) / (DashTime - 0.17f));
            return Mathf.Lerp(0.922f, 1f, 1f - Mathf.Pow(1f - Mathf.Clamp01((t - DashTime) / (DashEnd - DashTime)), 3.2f));
        }
        /// <summary>The hop back: the share of it she has behind her, and how high she is.</summary>
        public static float BackAt(float t, out float high)
        {
            float u = Mathf.Clamp01(t / BackHalf), e = 1f - Mathf.Pow(1f - Mathf.Clamp01((t - BackHalf) / (BackTime - BackHalf)), 3.2f);
            high = BackHigh * (t < BackHalf ? u : 1f - e);
            return t < BackHalf ? 0.6f * u : Mathf.Lerp(0.6f, 1f, e);
        }
        public const float BackHalf = 0.09f;

        /// <summary>How far before home and how high over the floor she is in the leap to a place <paramref name="far"/> ahead.</summary>
        public static void LeapAt(float t, float far, out float ahead, out float high)
        {
            float off = Mathf.Min(0.75f, 0.25f * far);
            if (t < 0.06f) { float u = t / 0.06f; ahead = Mathf.Lerp(-0.05f, off, u); high = 0.85f * u; }
            else if (t < 0.22f) { float u = 1f - Mathf.Pow(1f - (t - 0.06f) / 0.16f, 3.2f); ahead = Mathf.Lerp(off, far - 0.42f, u); high = Mathf.Lerp(0.85f, 2.30f, u); }
            else if (t < 0.345f) { float u = Mathf.SmoothStep(0f, 1f, (t - 0.22f) / 0.125f); ahead = Mathf.Lerp(far - 0.42f, far - 0.34f, u); high = Mathf.Lerp(2.30f, 2.42f, u); }
            else if (t < 0.39f) { float u = Sq((t - 0.345f) / 0.045f); ahead = Mathf.Lerp(far - 0.34f, far - 0.28f, u); high = Mathf.Lerp(2.42f, 0.75f, u); }
            else { float u = Mathf.Clamp01((t - 0.39f) / 0.01f); ahead = Mathf.Lerp(far - 0.28f, far - 0.26f, u); high = Mathf.Lerp(0.75f, 0f, u); }
        }
        static float Sq(float x) => x * x;
    }

    /// <summary>A movement: poses at their moments and how each is come to: s smooth, i starts slowly and slams, q quicker and quicker, o goes at
    /// once and settles, l even.</summary>
    public sealed class QueenTrack
    {
        readonly List<(float t, P p, char e)> keys = new List<(float, P, char)>();
        public float Long => keys[keys.Count - 1].t;

        public QueenTrack(P from) => keys.Add((0f, from.Copy().Fixed(), 'l'));
        public QueenTrack To(float t, P p, char how) { keys.Add((t, p.Copy().Fixed(), how)); return this; }

        static float Ease(char e, float x)
        {
            x = Mathf.Clamp01(x);
            switch (e)
            {
                case 'i': return x * x * x;
                case 'q': return x * x;
                case 'o': return 1f - Mathf.Pow(1f - x, 3.2f);
                case 'l': return x;
                default: return x * x * (3f - 2f * x);
            }
        }

        public P Sample(float t)
        {
            if (t <= 0f) return keys[0].p.Copy();
            for (int i = 1; i < keys.Count; i++)
                if (t <= keys[i].t) return P.Mix(keys[i - 1].p, keys[i].p, Ease(keys[i].e, (t - keys[i - 1].t) / Mathf.Max(1e-4f, keys[i].t - keys[i - 1].t)));
            return keys[keys.Count - 1].p.Copy();
        }
    }

    /// <summary>Her poses, and the movement of every moment of the four blows. (Drawn and filmed first, dy 12-31 10:05, 11:05; the numbers are those of
    /// the film.)</summary>
    public static class QueenMoves
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>As she stands before the sword is there and after it has gone: near to how the ragdoll stands.</summary>
        public static readonly P Bare = new P { roll = -2f, tilt = -3f, bend = -2f, nod = 0f, fl = V(-0.14f, 0f, 0.03f), flr = V(0f, -16f, 0f), fr = V(0.14f, 0f, -0.02f), frr = V(0f, 20f, 0f), ra = V(80f, -44f, 1.05f), la = V(75f, -50f, 1.05f), free = 1f, gp = V(0.27f, 9f, 0f), sp = -90f };

        // ---- calling it: her arm out for it without a look; it has come down, she has it by the hilt, unmoved; out with it, one-handed; its point rests
        static readonly P Called = new P { roll = -7f, side = -4f, tilt = -5f, bend = -6f, fl = V(-0.16f, 0f, 0.03f), flr = V(0f, -20f, 0f), fr = V(0.15f, 0f, -0.02f), frr = V(0f, 24f, 0f), ra = V(92f, 34f, 1.6f), la = V(70f, -58f, 1.05f), free = 1f, gp = V(0.27f, 9f, 0f), sp = -90f };
        static readonly P Holds = Called.With(p => { p.gp = V(0.27f, 0.66f, 0f); p.hold = 1f; p.sq = 0.96f; p.bend = 6f; });
        static readonly P Out = new P { roll = -30f, side = -26f, cock = 20f, tilt = -4f, bend = 6f, sq = 1.02f, fl = V(-0.26f, 0f, 0.04f), flr = V(0f, -30f, 0f), fr = V(0.14f, 0f, -0.02f), frr = V(0f, 30f, 0f), ra = V(95f, 40f, 1.7f), la = V(88f, -20f, 1.3f), sy = 96f, sp = -30f };
        static readonly P Rests = new P { roll = -13f, side = -10f, cock = 6f, tilt = -5f, bend = -10f, nod = 2f, look = 4f, fl = V(-0.17f, 0f, 0.05f), flr = V(0f, -22f, 0f), fr = V(0.14f, 0f, -0.03f), frr = V(0f, 30f, 0f), ra = V(100f, -20f, 1.7f), la = V(70f, -58f, 1.05f), sy = 138f, drag = 1f };

        // ---- 1: the point stops dead on them; coiled; all of her a spear; braked, the blade held low under the board's edge
        static readonly P Points = new P { tilt = -20f, bend = 6f, nod = 6f, sq = 0.96f, fl = V(-0.15f, 0f, 0.16f), flr = V(0f, -10f, 0f), fr = V(0.16f, 0f, -0.12f), frr = V(0f, 40f, 0f), ra = V(30f, 10f, 1.6f), two = 1f };
        static readonly P Coiled = new P { tilt = -46f, bend = 66f, nod = -18f, twist = 44f, look = -38f, sq = 0.82f, bz = -0.12f, fl = V(-0.13f, 0.03f, 0.24f), flr = V(-26f, 0f, 0f), fr = V(0.15f, 0f, -0.14f), frr = V(0f, 44f, 0f), ra = V(142f, -6f, 1.6f), la = V(6f, 6f, 1.6f), sy = -3f, sp = 1f };
        static readonly P Spear = new P { y = 0.26f, tilt = 82f, bend = -14f, nod = -42f, sq = 1.12f, hl = 1f, hr = 1f, fl = V(-0.11f, -0.12f, 0.02f), flr = V(28f, 0f, 0f), fr = V(0.11f, -0.18f, 0f), frr = V(38f, 0f, 0f), ra = V(20f, -14f, 1.6f), two = 1f };
        static readonly P Braked = new P { tilt = -32f, bend = 36f, nod = -8f, sq = 0.82f, bz = -0.10f, fl = V(-0.18f, 0f, 0.30f), flr = V(-22f, -14f, 0f), fr = V(0.19f, 0f, 0.16f), frr = V(-14f, 22f, 0f), free = 1f, hold = 1f, two = 1f, lo = 0.10f, gp = V(0f, 0.46f, 0.24f), sp = -17f, reach = 2.2f };

        // ---- 2 (the sword counted from home): she turns in under it; low; it begins to give; over with it, her head down by the floor, a foot kicked up
        static readonly P Turns = new P { yaw = 95f, tilt = 6f, bend = 36f, nod = -24f, sq = 0.58f, fl = V(-0.22f, 0f, 0.12f), flr = V(0f, -20f, 0f), fr = V(0.22f, 0f, -0.08f), frr = V(0f, 24f, 0f), free = 1f, world = 1f, hold = 1f, two = 1f, lo = 0.10f, gp = V(-0.08f, 0.84f, 0f), sp = -31f, reach = 2.6f };
        static readonly P Hops = Turns.With(p => { p.yaw = 40f; p.y = C.BackHigh; p.tilt = 16f; p.bend = 26f; p.nod = -20f; p.sq = 0.86f; p.hl = p.hr = 1f; p.fl = V(-0.13f, -0.05f, 0.20f); p.flr = V(-24f, 0f, 0f); p.fr = V(0.13f, -0.12f, 0.06f); p.frr = V(20f, 10f, 0f); p.sp = -20f; });
        static readonly P Under = new P { yaw = 180f, z = -0.10f, tilt = -6f, bend = 24f, nod = -16f, sq = 0.66f, fl = V(-0.27f, 0f, 0.12f), flr = V(0f, -32f, 0f), fr = V(0.27f, 0f, 0.02f), frr = V(0f, 32f, 0f), free = 1f, world = 1f, hold = 1f, two = 1f, lo = 0.10f, gp = V(-0.17f, 0.62f, -0.48f), sp = -25f, reach = 2.4f };
        static readonly P Lower = Under.With(p => { p.sq = 0.56f; p.bend = 30f; p.tilt = -10f; p.nod = -14f; p.gp = V(-0.17f, 0.66f, -0.44f); p.sp = -27f; });
        static readonly P Gives = Under.With(p => { p.sq = 0.72f; p.bend = 46f; p.tilt = 20f; p.nod = -46f; p.gp = V(-0.17f, 0.44f, -0.60f); p.sp = -14f; });
        static readonly P Throws = new P { yaw = 180f, z = -0.12f, y = 0.03f, tilt = 46f, bend = 56f, nod = -66f, sq = 0.86f, fl = V(-0.22f, 0f, 0.14f), flr = V(0f, -24f, 0f), fr = V(0.18f, 0.34f, -0.36f), frr = V(80f, 10f, 0f), free = 1f, world = 1f, hold = 1f, two = 1f, lo = 0.10f, gp = V(-0.15f, 0.13f, -0.72f), sp = 46f, reach = 2.6f };
        static readonly P LetsGo = Throws.With(p => { p.tilt = 52f; p.sq = 0.74f; p.gp.y = 0.09f; p.sp = 54f; p.fr = V(0.18f, 0.20f, -0.30f); });
        static readonly P Thrown = new P { yaw = 180f, z = -0.14f, tilt = 40f, bend = 52f, nod = -58f, sq = 0.74f, fl = V(-0.26f, 0f, 0.16f), flr = V(0f, -30f, 0f), fr = V(0.26f, 0f, -0.06f), frr = V(0f, 30f, 0f), ra = V(12f, -62f, 1.9f), la = V(12f, -62f, 1.9f), free = 1f, gp = V(0f, 9f, 0f) };

        // ---- 3, her back to the board: up again as if nothing were there; arms open; as wide as they go; one clap; and a glance over her shoulder
        static readonly P Rises = new P { yaw = 180f, z = -0.12f, tilt = -4f, bend = -4f, sq = 1.03f, fl = V(-0.20f, 0f, 0.04f), flr = V(0f, -28f, 0f), fr = V(0.20f, 0f, 0.04f), frr = V(0f, 28f, 0f), ra = V(64f, -46f, 1.5f), la = V(64f, -46f, 1.5f), free = 1f, gp = V(0f, 9f, 0f) };
        static readonly P Opens = new P { yaw = 180f, z = -0.12f, tilt = -12f, bend = -20f, nod = 10f, sq = 1.10f, fl = V(-0.22f, 0f, 0.05f), flr = V(0f, -30f, 0f), fr = V(0.22f, 0f, 0.05f), frr = V(0f, 30f, 0f), ra = V(100f, 22f, 2.5f), la = V(100f, 22f, 2.5f), free = 1f, gp = V(0f, 9f, 0f) };
        static readonly P Widest = Opens.With(p => { p.tilt = -15f; p.bend = -26f; p.sq = 1.13f; p.ra = p.la = V(112f, 32f, 2.6f); });
        static readonly P Claps = new P { yaw = 180f, z = -0.12f, tilt = 5f, bend = 16f, nod = -12f, sq = 0.86f, fl = V(-0.24f, 0f, 0.05f), flr = V(0f, -32f, 0f), fr = V(0.24f, 0f, 0.05f), frr = V(0f, 32f, 0f), ra = V(-12f, 4f, 1.9f), la = V(-12f, 4f, 1.9f), free = 1f, gp = V(0f, 9f, 0f) };
        static readonly P Clapped = Claps.With(p => { p.tilt = 0f; p.bend = 2f; p.nod = -4f; p.sq = 1.02f; });
        static readonly P Glances = Claps.With(p => { p.tilt = -3f; p.bend = -4f; p.nod = 0f; p.sq = 1f; p.look = 38f; p.cock = -6f; });

        // ---- 4: down on herself, her eyes up at them; off; bent back like a bow, the hilt high in both hands; shut like a knife; planted; done
        static readonly P Crouches = new P { yaw = 360f, tilt = 26f, bend = 34f, nod = -46f, sq = 0.68f, bz = -0.04f, roll = 4f, fl = V(-0.20f, 0f, 0.20f), flr = V(0f, -14f, 0f), fr = V(0.20f, 0f, -0.20f), frr = V(16f, 24f, 0f), ra = V(140f, -24f, 1.9f), la = V(150f, 0f, 1.6f), free = 1f, gp = V(0f, 9f, 0f) };
        static readonly P Leaps = new P { yaw = 360f, tilt = 34f, bend = -10f, nod = -36f, sq = 1.18f, hl = 1f, hr = 1f, fl = V(-0.11f, -0.14f, -0.06f), flr = V(50f, 0f, 0f), fr = V(0.11f, -0.20f, -0.10f), frr = V(60f, 0f, 0f), ra = V(20f, 74f, 2.0f), la = V(20f, 60f, 1.6f), free = 1f, gp = V(0f, 9f, 0f) };
        static readonly P Bow = new P { yaw = 360f, tilt = -12f, bend = -48f, nod = 34f, sq = 1.14f, hl = 1f, hr = 1f, fl = V(-0.12f, 0.02f, -0.16f), flr = V(64f, 0f, 0f), fr = V(0.12f, -0.04f, -0.20f), frr = V(74f, 0f, 0f), ra = V(6f, 82f, 2.0f), la = V(6f, 80f, 2.0f), two = 1f, lo = -0.14f, sp = -86f, reach = 2.2f };
        static readonly P Knife = new P { yaw = 360f, tilt = 14f, bend = 36f, hl = 1f, hr = 1f, fl = V(-0.13f, -0.04f, -0.10f), flr = V(40f, 0f, 0f), fr = V(0.13f, -0.08f, -0.14f), frr = V(50f, 0f, 0f), ra = V(6f, 20f, 2.0f), two = 1f, lo = -0.14f, sp = -90f, reach = 2.2f };
        static readonly P Planted = new P { yaw = 360f, tilt = 22f, bend = 46f, nod = 4f, roll = -14f, side = -16f, twist = 34f, look = -30f, sq = 0.62f, fl = V(-0.32f, 0f, 0.14f), flr = V(0f, -30f, 0f), fr = V(0.24f, 0f, -0.18f), frr = V(10f, 40f, 0f), ra = V(10f, 0f, 1.8f), la = V(140f, 44f, 1.9f), free = 1f, world = 1f, hold = 1f, gp = V(0f, 0.44f, 0f), sp = -90f, reach = 2.4f };
        static readonly P Done = new P { yaw = 360f, roll = -9f, side = -6f, tilt = -7f, bend = -8f, cock = 5f, fl = V(-0.17f, 0f, 0.05f), flr = V(0f, -22f, 0f), fr = V(0.15f, 0f, -0.03f), frr = V(0f, 26f, 0f), ra = V(90f, 16f, 1.6f), la = V(70f, -58f, 1.05f), free = 1f, world = 1f, hold = 1f, gp = V(0f, 0.52f, 0f), sp = -90f, reach = 2f };

        /// <summary>When she lets go of the sword in the second, seconds after the board has gone up.</summary>
        public const float LetGo = 0.14f;
        /// <summary>She stands so far beside the planted sword at the end (to her right).</summary>
        public const float EndsBeside = -0.27f;

        /// <summary>The movement a moment begins (QueenBladeFx: the step, 0 the wind-up, 1 it goes, 2 it lands), out of the pose she is in.</summary>
        /// <param name="far">1: how long her way is; 4: how far before home she comes down.</param>
        public static QueenTrack Of(int step, int part, P from, float far)
        {
            var k = new QueenTrack(from);
            P At(P p, float z, float y = -1f) => p.With(o => { o.z = z; if (y >= 0f) o.y = y; });
            switch (step * 10 + part)
            {
                case 10:
                    return k.To(0.13f, Called, 'o').To(0.19f, Called, 'l').To(C.Lands, Holds.With(p => { p.sq = 1f; p.bend = -4f; }), 'l').To(C.Lands + 0.03f, Holds, 'l')
                        .To(0.50f, Holds.With(p => { p.sq = 1f; p.bend = -4f; }), 's').To(C.Drawn, Holds.With(p => { p.roll = -16f; p.side = -8f; p.gp = V(0.27f, 0.80f, 0f); }), 'q')
                        .To(0.68f, Out, 'o').To(C.Rests, Rests, 's').To(C.Locks - 0.03f, Rests, 's')
                        .To(C.Locks + 0.07f, Rests.With(p => { p.drag = 0f; p.sy = 60f; p.sp = 74f; p.roll = 6f; p.side = 6f; p.tilt = -10f; p.ra = V(60f, 40f, 1.7f); }), 'q')
                        .To(C.Locks + 0.16f, Points, 'i').To(C.Locks + 0.23f, Points, 'l').To(C.Locks + 0.37f, Coiled, 'o')
                        .To(C.Wind[0], Coiled.With(p => { p.tilt = -50f; p.sq = 0.78f; p.bz = -0.15f; }), 'l');
                case 11:
                    return k.To(0.02f, At(Coiled, 0.055f * far, 0.08f).With(p => { p.tilt = 10f; p.bend = 10f; p.sq = 1f; }), 'q').To(0.06f, At(Spear, 0.25f * far), 'l').To(0.17f, At(Spear, 0.8125f * far), 'l')
                        .To(C.DashTime, At(Braked, 0.922f * far), 'l').To(C.DashEnd, At(Braked, far), 'o').To(0.69f, At(Braked, far).With(p => { p.tilt = -28f; p.bend = 30f; }), 's')
                        .To(1.15f, At(Braked, far).With(p => { p.tilt = -26f; p.bend = 27f; }), 's').To(1.6f, At(Rests, far), 's');
                case 20:
                    // (A wall was before her: she stands before the place, and hops back to it.)
                    if (from.z > 0.4f)
                        return k.To(C.BackHalf, Hops.With(p => { p.z = 0.4f * from.z; p.x = 0.4f * from.x; p.gp = V(-0.05f, 0.72f, 0.4f * from.z + 0.3f); }), 'l').To(C.BackTime, Turns, 'o').To(0.28f, Under, 'o')
                            .To(0.40f, Lower, 's').To(C.Wind[1], Gives, 'q');
                    return k.To(0.12f, Turns, 'q').To(0.24f, Under, 'o').To(0.40f, Lower, 's').To(C.Wind[1], Gives, 'q');
                case 21:
                    return k.To(0.05f, Throws, 'l').To(LetGo, LetsGo, 'o').To(0.22f, Thrown, 's').To(0.27f, Thrown, 'l').To(0.42f, Rises, 's').To(1.1f, Rises.With(p => { p.sq = 1.015f; p.tilt = -5f; }), 's').To(1.9f, Rises, 's');
                case 30:
                    return k.To(0.30f, Opens, 'o').To(C.Wind[2], Widest, 's');
                case 31:
                    return k.To(C.Snap, Claps, 'i').To(C.Snap + 0.12f, Clapped, 'o').To(C.Snap + 0.36f, Glances, 's').To(C.Snap + 1.1f, Glances.With(p => { p.sq = 0.985f; p.tilt = -4f; }), 's').To(C.Snap + 1.9f, Glances, 's');
                case 40:
                    return k.To(0.17f, Crouches, 'o').To(C.Wind[3] - 0.04f, At(Crouches, -0.05f).With(p => { p.sq = 0.62f; p.bend = 42f; }), 's').To(C.Wind[3], At(Crouches, -0.05f).With(p => { p.sq = 0.60f; p.bend = 43f; }), 'l');
                case 41:
                    return k.To(0.06f, At(Leaps, Mathf.Min(0.75f, 0.25f * far), 0.85f), 'l').To(0.22f, At(Leaps, far - 0.42f, 2.30f).With(p => { p.tilt = -2f; p.bend = -38f; p.nod = 6f; }), 'o')
                        .To(C.CatchAt, At(Bow, far - 0.36f, 2.40f).With(p => { p.bend = -56f; }), 's').To(0.345f, At(Bow, far - 0.34f, 2.42f).With(p => { p.bend = -58f; p.sq = 1.10f; }), 's')
                        .To(0.39f, At(Knife, far - 0.28f, 0.75f), 'q').To(C.LeapTime, Plant(Planted, 0f, far - 0.26f, far), 'l');
                default:
                    return k.To(0.12f, Plant(Planted, 0f, far - 0.28f, far).With(p => { p.sq = 0.70f; p.bend = 38f; }), 'o').To(0.62f, Plant(Planted, 0f, far - 0.28f, far).With(p => { p.sq = 0.72f; p.bend = 34f; p.nod = -26f; }), 's')
                        .To(0.92f, Plant(Done, EndsBeside, far, far), 's').To(C.LastRest, Plant(Done, EndsBeside, far, far).With(p => p.sq = 1.01f), 's');
            }
        }

        /// <summary>She at (x, z), the sword standing in the floor <paramref name="far"/> before home.</summary>
        static P Plant(P p, float x, float z, float far) => p.With(o => { o.x = x; o.z = z; o.gp.z = far; });
    }
}
