using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal menagerie's clock (R1121): the tigers.
    // Moved out of RoyalMenagerieTimes.cs unchanged (2026-12-23) so each animal can be worked on in its own file.
    public static partial class RoyalMenagerieTimes
    {
        // ------------------------------------------------------------------ ① tigers on the meat lines (가, ×1.5)

        // The lane: forecourt level between the pit rail and the hill bank's foot, bearings 206 .. 262; the hill top (4.4)
        // beyond the bank. Six ropes in grooves from winches on the hill top across the lane to posts by the rail.
        // Grey box, the user (12-20): "호랑이 부분에 연출을 넣을 때 달려가면서 넣을 거기 때문에 초록색 부분이랑 플레이어 이동
        // 경로 쪽 바닥을 넓혀" - the rail comes in to 25.5 (the board's squares 4.2 m, so its corners stay inside it), the
        // lane is 8.5 m wide (5 before). Then (12-20, second look): "호랑이가 뛰어 오는 경로가 더 길어야 되고 지금 지형이 각 져
        // 있어 지형 을 깍고 약간의 울퉁거림으로 해서 연출을 호랑이 바닥과 발을 계산하여 자연 스러운 애니메이션을 넣을 거기
        // 때문에" - the bank runs 13.5 m (8.5 before) with its foot and crest rounded, and the bank and the hill top are a
        // little uneven (Ground: the one height every tiger, lump, rope and the hill's mesh follow).
        public const float RailR = 25.5f, BankFoot = 34f, HillR = 47.5f, HillY = L1, LaneR = (RailR + BankFoot) * .5f;
        public const float BankRound = 3f, BumpFade = 5f;
        public const float LaneB0 = 206f, LaneB1 = 262f, GateB = 265f;
        // The bearing of each line's lump at the rail (8.8 degrees apart; 8.4 before the user's "호랑이 간격을 살짝 띄어주고", 12-20).
        public static readonly float[] LineB = { 216f, 224.8f, 233.6f, 242.4f, 251.2f, 260f };
        // How far each line leans from straight out (degrees at its lump by the rail, toward the gate's side as it goes out).
        // 12-20 the user drew the last two ("마지막 2명 경로는 내가 그린 분홍색 선에서 달려오게") and they bent 20 and 30 degrees round
        // the hill as they climbed it; 12-25: "가장 오른 쪽 2마리 는 경로가 c 자로 되어 있어서 움직이는 동작이 정해져 있어 부자연 스러워 보임".
        // Every line is dead straight now, as a taut rope is, and those two come down across the hill: they reach the rail where
        // they did, their tops are 258.4 and 273.7 degrees round (271.2 and 290 before: a straight line from there would go
        // through the bars at 270, the sixth's would never reach the rail). The first leans off the bars of the komodo's pen
        // (bearing 214: 1.7 m from its top before, and a tiger turning round with its meat reaches 2.4 m to its side, through
        // them), the second half as much.
        public static readonly float[] LineSkew = { 5f, 2.5f, 0f, 0f, 15f, 28f };
        public const float TigScale = 1.5f, TigL = 2.8f * TigScale, TigW = .9f * TigScale, TigH = 1f * TigScale;
        // 12-25, the user: "호랑이 애니메이션이 여전히 부자연스러워 1. 고기를 잡고 돌 때 2. 올라갈 때 여전히 느려 보임 ... 모든 건 시간 판정
        // 바꿔도 됨 애니메이션만 최대치로 해서 작업 해". A turn is six stages now, each one movement (RoyalMenagerieTimes.TigerMoves.cs, made in
        // Blender as one piece and set down here: the box goes the way the movement went): crouched on the top (Wiggle), the
        // spring off its hind legs, the run down, the meal at the rail (braked onto the meat on its forepaws, the bite, two
        // hauls back, round on its haunches in a small arc and off without a stop), the run up, the meal on the top (a haul,
        // round, the meat laid down before it, down into the crouch). They used to be a brake, lying down, getting up and a turn
        // on the spot laid end to end. The runs begin and end in the gallop's flight (TigGate: no paw on the ground), a whole
        // number of strides between.
        // Second look the same day ("내려 올때 속도감을 약간만 더 줘 ... 아직도 돌 때 약간 부자연 스러워"): down it gathers speed all along the bank,
        // TigVDown off the top to TigVFoot on the lane (9 all the way before); at the rail half a second more to go round, one of
        // two ways (TigerMoves.Rail and Rail2: its hauls, its bow and its steps differ), and 0.4 s more on the top.
        // Up 10.5 on the lane and 10 on the bank (8.5 and 7.5 before), off the mark at
        // 5.6 out of the turn and 24 m/s2 (3 and 12), by a gallop of its own.
        public const float TigVDown = 9f, TigVFoot = 10.1f, TigVUp = 10.5f, TigVBank = 10f;
        public const float TigAccelDown = 14f, TigAccelUp = 24f, TigBrakeDown = 13f, TigBrakeUp = 16f;
        // Each turn its own (a hash of the tiger and the turn, the same on every PC): the wiggle TigBeat longer or shorter, the
        // tearing at the rail as much shorter or longer (TearFrom .. TearTo of its movement: it stands there); either hand first
        // and round either way (TigerOther), at the rail one of two ways (TigerWide); onto the meat at the rail from TigComeLeast .. TigCome to the side it will go round by (so it comes in and goes off along its line,
        // the bow between: 12-25, second), .. TigComeTop on the top;
        // and each run strays off its line besides, one bow or an S, TigSwayMin .. TigSwayMost at most.
        public const float TigBeat = .15f, TearFrom = .52f, TearTo = 1.1f, TigCome = 9f, TigComeLeast = 2f, TigComeTop = 8f, TigSwayMin = .25f, TigSwayMost = .75f;
        public const float TigWiggleLeast = 1.05f;      // the wiggle on the longest line; the others' as much longer as their runs are shorter
        // Grey box: a running tiger bowls over whoever it meets (6 m/s along its run, 2 up, down 1.6 s: with rolling and getting
        // up about the design's 3 s); turning round at the rail it shoves them away from it (TigShove).
        public const float TigPush = 6f, TigShove = 4f, TigLift = 2f, TigKnock = 1.6f, WinchR = HillR + 5.6f;
        public static readonly int[] TigOrder = { 0, 3, 1, 4, 2, 5 };
        public static readonly float BankSlope = HillY / (HillR - BankFoot - BankRound);      // the straight middle's slope
        public static readonly float BankDeg = Mathf.Atan(BankSlope) * Mathf.Rad2Deg;
        // Its middle on the hill top, about (each turn's crouch is where the meal before it ended: within a metre of this).
        public const float TigTop = 49.3f;
        // The meat lump lies LumpHigh up: at LumpRail by its post at the rail, at LumpTop on the top, clear of the winch's stand.
        // Let down its line at up to LumpV from where the tiger laid it, its bone trailing toward the tiger; pulled out of its
        // mouth as it leaps off up the line, on ahead of it by LumpLead more than it held it, and stopped at LumpTop.
        public const float LumpRail = RailR + 1.15f, LumpTop = TigTop + 1.5f, LumpHigh = .3f, LumpV = 9f, LumpA = 9f, LumpLead = 2.1f, LumpStop = 1f;

        // ---- a line, straight: metres out along it from its lump at the rail (m), and off it (side: to its right going down).
        static float LineClose(int k) => LumpRail * Mathf.Sin(LineSkew[k] * Mathf.Deg2Rad);      // how near the pit's middle it would pass
        static float LineBefore(int k) => LumpRail * Mathf.Cos(LineSkew[k] * Mathf.Deg2Rad);     // ... and how far on from there its lump is
        public static float LineOut(int k, float r) => Mathf.Sqrt(Mathf.Max(0f, r * r - LineClose(k) * LineClose(k))) - LineBefore(k);
        public static float LineR(int k, float m) => new Vector2(LineBefore(k) + m, LineClose(k)).magnitude;
        // A line's ground track: its bearing at radius r, its point.
        public static float LineBearing(int k, float r) =>
            LineSkew[k] == 0f ? LineB[k] : LineB[k] + LineSkew[k] - Mathf.Asin(Mathf.Clamp(LineClose(k) / Mathf.Max(r, 1e-3f), -1f, 1f)) * Mathf.Rad2Deg;
        public static Vector3 LinePoint(int k, float r) => P(LineBearing(k, r), r);
        public static Vector3 LineGround(int k, float r, float above = 0f)
        {
            float b = LineBearing(k, r);
            return P(b, r, Ground(r, b) + above);
        }

        // Its heading going down (in toward the rail) or up: the same all along it.
        public static float LineYaw(int k, float r, bool down)
        {
            Vector3 d = LinePoint(k, RailR + 20f) - LinePoint(k, RailR + 1f);
            return YawOf(down ? -d : d);
        }

        // How far a line is turned from straight in (for the winch's wheel).
        public static float LineTurn(int k, float r) => Mathf.DeltaAngle(YawIn(LineB[k]), LineYaw(k, r, true));

        // Metres along a line's ground track from r up to its tiger's place on the hill top.
        public static float LineDistance(int k, float r) => LineOut(k, TigTop) - LineOut(k, r);

        // How far a place is from a line's rope, level (m).
        public static float LineAcross(int k, Vector3 p)
        {
            OnLine(k, p, out _, out float side);
            return Mathf.Abs(side);
        }

        // The level way of a yaw (Ahead, without a quaternion).
        public static Vector3 Level(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        // The place m out along line k and `side` off it, on the ground and `above` it.
        public static Vector3 LineSpot(int k, float m, float side, float above = 0f) => OnGround(LineLevel(k, m, side), above);

        // ... level, the lane's height.
        static readonly Vector3[] LineStarts = new Vector3[LineB.Length], LineWays = new Vector3[LineB.Length];
        static Vector3 LineLevel(int k, float m, float side)
        {
            Vector3 way = LineWays[k];
            if (way == Vector3.zero)
            {
                LineStarts[k] = LinePoint(k, LumpRail);
                way = LineWays[k] = Level(LineYaw(k, LumpRail, false));
            }
            return LineStarts[k] + way * m + new Vector3(-way.z, 0f, way.x) * side;       // (its right going down is its left going up)
        }

        // Where a place is on line k: metres out along it, and off it.
        public static void OnLine(int k, Vector3 p, out float m, out float side)
        {
            Vector3 d = p - LineLevel(k, 0f, 0f), way = LineWays[k];
            m = d.x * way.x + d.z * way.z;
            side = d.z * way.x - d.x * way.z;
        }

        public static Vector3 OnGround(Vector3 p, float above = 0f)
        {
            float b = Bearing(p);
            p.y = Ground(Radius(p), b < 0f ? b + 360f : b) + above;
            return p;
        }

        public static float OutOf(int k, Vector3 p)
        {
            OnLine(k, p, out float m, out _);
            return m;
        }

        static float[] EachLine(Func<int, float> f)
        {
            var a = new float[LineB.Length];
            for (int k = 0; k < a.Length; k++) a[k] = f(k);
            return a;
        }

        // ---- which turn, and what is its own
        public static long TigerTurn(int k, double t) => (long)Math.Floor((t - TigOff(k)) / TigCycle);

        // A number 0 .. 1 for tiger k's turn (salted).
        public static float TigerHash(int k, long turn, int salt)
        {
            unchecked
            {
                ulong h = (ulong)turn * 0x9E3779B97F4A7C15UL + (ulong)(k + 1) * 0xBF58476D1CE4E5B9UL + (ulong)(salt + 1) * 0x94D049BB133111EBUL;
                h ^= h >> 30; h *= 0xBF58476D1CE4E5B9UL;
                h ^= h >> 27; h *= 0x94D049BB133111EBUL;
                h ^= h >> 31;
                return (h >> 40) / 16777216f;
            }
        }

        // How much longer this turn's wiggle is (s, - shorter; the tearing at the rail as much shorter).
        public static float TigerBeat(int k, long turn) => (TigerHash(k, turn, 0) * 2f - 1f) * TigBeat;
        // Whether this turn's movements are the mirror image: the other legs leading, round the other way.
        public static bool TigerOther(int k, long turn) => TigerHash(k, turn, 5) < .5f;
        // Whether it tears and goes round at the rail the second way (12-25: TigerMoves.Rail2; both are as long, bite, let go and
        // leave at the same times), never as the tiger beside it in the same turn.
        public static bool TigerWide(int k, long turn) => TigerHash(0, turn, 8) < .5f == (k % 2 == 0);
        static TigerMove RailMove(bool wide) => wide ? TigerMoves.Rail2 : TigerMoves.Rail;
        public static TigerMove RailOf(in TigerState s) => RailMove(s.wide);

        // ---- a movement (TigerMoves) set down on a line: where its own middle is (m, side), how its tiger comes there (degrees
        // to the left of straight down the line, or straight up it), and whether it is the mirror image.
        struct Seat { public float m, side, way; public bool up, other; }

        static void Put(in Seat s, float x, float y, float left, out float m, out float side, out float way)
        {
            if (s.other) { x = -x; left = -left; }
            float a = s.way * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a), px = x * cos - y * sin, py = x * sin + y * cos;
            m = s.up ? s.m - py : s.m + py;
            side = s.up ? s.side + px : s.side - px;
            way = s.way + left;
        }

        static Seat RailSeat(int k, long turn) =>
            new Seat { way = Mathf.Lerp(k == 0 ? 5f : TigComeLeast, k == 0 ? 8f : TigCome, TigerHash(k, turn, 6)) * (TigerOther(k, turn) ? -1f : 1f), other = TigerOther(k, turn) };
        static Seat TopSeat(int k, long turn) =>
            new Seat { m = LineOut(k, LumpTop), way = Mathf.Lerp(TigComeLeast, TigComeTop, TigerHash(k, turn, 7)) * (TigerOther(k, turn) ? -1f : 1f), up = true, other = TigerOther(k, turn) };
        // Crouched in its wiggle: where the meal on the top of the turn before left it.
        static Seat SpringSeat(int k, long turn)
        {
            var top = TopSeat(k, turn - 1);
            Body(top, TigerMoves.Top, TigerMoves.Top.length, out float m, out float side, out float way, out _);
            return new Seat { m = m, side = side, way = Mathf.DeltaAngle(180f, way), other = TigerOther(k, turn) };
        }

        // A movement's row at `at` seconds, smooth between its frames (Catmull - Rom).
        const float MoveRate = 30f;
        static float Row(float[] t, int wide, int col, float at)
        {
            int last = t.Length / wide - 1;
            float f = Mathf.Clamp(at * MoveRate, 0f, last);
            int i = Mathf.Min((int)f, last - 1);
            float u = f - i, b = t[i * wide + col], c = t[(i + 1) * wide + col];
            float a = i > 0 ? t[(i - 1) * wide + col] : 2f * b - c, d = i + 2 <= last ? t[(i + 2) * wide + col] : 2f * c - b;
            return b + .5f * u * (c - a + u * (2f * a - 5f * b + 4f * c - d + u * (3f * (b - c) + d - a)));
        }

        static void Body(in Seat s, TigerMove move, float at, out float m, out float side, out float way, out float lie)
        {
            Put(s, Row(move.body, 4, 0, at), Row(move.body, 4, 1, at), Row(move.body, 4, 2, at), out m, out side, out way);
            lie = Mathf.Clamp01(Row(move.body, 4, 3, at));
        }

        // ---- the runs: from where one movement leaves it to where the next takes it up, heading as they do, straying on the way
        // (one bow, sin^2, or an S, sin 2x sin x scaled to the same most: none at the ends and level into them). The distance is
        // the ground's own, slope and straying too, at RunTrackSteps + 1 even places; for the last turns asked for.
        sealed class Track
        {
            public long turn = long.MinValue;
            public float m0, m1, side0, side1, lean0, lean1, sway;
            public bool bow;
            public readonly float[] d = new float[RunTrackSteps + 1];
            public float All => d[RunTrackSteps];
            public float Side(float m)
            {
                float h = m1 - m0, u = (m - m0) / h;
                if (u <= 0f) return side0 + lean0 * (m - m0);
                if (u >= 1f) return side1 + lean1 * (m - m1);
                float s = Mathf.Sin(Mathf.PI * u);
                return End(m - m0, side0, lean0) + End(m - m1, side1, lean1) + sway * (bow ? s * s : 1.3f * Mathf.Sin(2f * Mathf.PI * u) * s);
            }
            // From where an end leaves it, headed as it is, onto the line within OntoLine metres.
            static float End(float x, float side, float lean)
            {
                float v = 1f - Mathf.Abs(x) / OntoLine;
                return v <= 0f ? 0f : side * Ease(v) + lean * x * v * v;
            }
            // The place out along the line it has come to after d metres (straight on before its start and past its end), and back.
            public float Out(float gone)
            {
                float way = Mathf.Sign(m1 - m0);
                if (gone <= 0f) return m0 + way * gone;
                if (gone >= All) return m1 + way * (gone - All);
                int lo = 0, hi = RunTrackSteps;
                while (hi - lo > 1) { int mid = (lo + hi) / 2; if (d[mid] <= gone) lo = mid; else hi = mid; }
                return Mathf.Lerp(m0, m1, (lo + (gone - d[lo]) / Mathf.Max(1e-5f, d[hi] - d[lo])) / RunTrackSteps);
            }
        }
        const float OntoLine = 8f;

        const int RunTrackSteps = 160, TurnsKept = 4;
        static readonly Track[] Tracks = new Track[LineB.Length * 2 * TurnsKept];

        static Track TrackOf(int k, long turn, bool up)
        {
            int at = (k * 2 + (up ? 1 : 0)) * TurnsKept + (int)(turn & (TurnsKept - 1));
            var one = Tracks[at] ?? (Tracks[at] = new Track());
            if (one.turn == turn) return one;
            int salt = up ? 2 : 1;
            one.sway = Mathf.Lerp(TigSwayMin, TigSwayMost, TigerHash(k, turn, salt)) * (TigerHash(k, turn, salt + 10) < .5f ? -1f : 1f);
            one.bow = TigerHash(k, turn, salt + 20) < .5f;
            // By the bank, half way between two lines, nobody is reached: the first two lines, the longest, stray less there (12-25,
            // second: line 1 came over whoever stood there about one run in twelve).
            if (k <= 1) one.sway *= one.bow ? .7f : .4f - .08f * (1 - k);
            if (k == LineB.Length - 1) one.sway = one.bow ? Mathf.Abs(one.sway) : one.sway * .5f;       // the last line passes the rail along 270 on that side
            Lay(one, k, up ? RailSeat(k, turn) : SpringSeat(k, turn), up ? TopSeat(k, turn) : RailSeat(k, turn), up, RailMove(TigerWide(k, turn)));
            one.turn = turn;
            return one;
        }

        // A track from the end of one movement to the start of the next.
        static void Lay(Track one, int k, in Seat from, in Seat to, bool up, TigerMove rail)
        {
            var off = up ? rail : TigerMoves.Spring;
            Body(from, off, off.length, out one.m0, out one.side0, out float way0, out _);
            Body(to, up ? TigerMoves.Top : rail, 0f, out one.m1, out one.side1, out float way1, out _);
            if (up) way0 = Mathf.DeltaAngle(180f, way0);
            one.lean0 = Mathf.Tan(way0 * Mathf.Deg2Rad);          // (metres to the side a metre out: the same sign going up or down)
            one.lean1 = Mathf.Tan(way1 * Mathf.Deg2Rad);
            Vector3 last = Vector3.zero;
            for (int i = 0; i <= RunTrackSteps; i++)
            {
                float m = Mathf.Lerp(one.m0, one.m1, i / (float)RunTrackSteps);
                Vector3 p = LineSpot(k, m, one.Side(m));
                one.d[i] = i == 0 ? 0f : one.d[i - 1] + (p - last).magnitude;
                last = p;
            }
        }

        // Each line's runs against time, of its straightest track: RunSteps + 1 even shares of it, the time at each. The speed is
        // the least of: off the mark (the movement's own as it leaves, then TigAccel*), the run's own (up: the lane's, then the
        // bank's over its rounded foot) and braking to the next movement's (TigBrake*). A turn's own track is a few centimetres
        // longer or shorter and is run by the same shares.
        const int RunSteps = 600;

        static float[][] EachRun(bool up)
        {
            var all = new float[LineB.Length][];
            var track = new Track();
            for (int k = 0; k < all.Length; k++)
            {
                var top = new Seat { m = LineOut(k, LumpTop), up = true };
                var rail = new Seat();
                Body(top, TigerMoves.Top, TigerMoves.Top.length, out float m, out float side, out float way, out _);
                Lay(track, k, up ? rail : new Seat { m = m, side = side, way = Mathf.DeltaAngle(180f, way) }, up ? top : rail, up, TigerMoves.Rail);
                float length = track.All, from = up ? TigerMoves.Rail.vOut : TigerMoves.Spring.vOut, to = up ? TigerMoves.Top.vIn : TigerMoves.Rail.vIn;
                var t = new float[RunSteps + 1];
                for (int i = 0; i < RunSteps; i++)
                {
                    float d = (i + .5f) * length / RunSteps;
                    float off = Mathf.Sqrt(from * from + 2f * (up ? TigAccelUp : TigAccelDown) * d);
                    float brake = Mathf.Sqrt(to * to + 2f * (up ? TigBrakeUp : TigBrakeDown) * Mathf.Max(0f, length - d));
                    float own = up ? Mathf.Lerp(TigVUp, TigVBank, Ease((LineR(k, track.Out(d)) - (BankFoot - .75f)) / 1.5f)) : Mathf.Lerp(TigVDown, TigVFoot, Ease(d / (length * .6f)));
                    t[i + 1] = t[i] + length / RunSteps / Mathf.Min(own, Mathf.Min(off, brake));
                }
                all[k] = t;
            }
            return all;
        }

        // The share of a run done s seconds into it.
        static float RunShare(float[] time, float s)
        {
            if (s <= 0f) return 0f;
            if (s >= time[RunSteps]) return 1f;
            int lo = 0, hi = RunSteps;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (time[mid] <= s) lo = mid; else hi = mid; }
            return (lo + (s - time[lo]) / Mathf.Max(1e-6f, time[hi] - time[lo])) / RunSteps;
        }

        public static float TigOff(int k) => Array.IndexOf(TigOrder, k) * TigCycle / LineB.Length;

        // This run's track d metres on, level (before its start and past its end straight on), and its level way there.
        public static Vector3 TigerTrackAt(int k, long turn, bool up, float d, out Vector3 along)
        {
            var track = TrackOf(k, turn, up);
            float m = track.Out(d);
            along = TrackWay(k, track, up, m);
            return LineLevel(k, m, track.Side(m));
        }

        static Vector3 TrackWay(int k, Track track, bool up, float m)
        {
            float way = up ? .05f : -.05f;
            return (LineLevel(k, m + way, track.Side(m + way)) - LineLevel(k, m - way, track.Side(m - way))).normalized;
        }

        // How sharply the track turns there (1 / m, + to its right).
        public static float TigerTrackTurns(int k, long turn, bool up, float d)
        {
            TigerTrackAt(k, turn, up, d - .4f, out Vector3 a);
            TigerTrackAt(k, turn, up, d + .4f, out Vector3 b);
            return Vector3.SignedAngle(a, b, Vector3.up) * Mathf.Deg2Rad / .8f;
        }

        // A place in the movement a tiger is in (TigerMoves' own frame), level.
        public static Vector3 TigerMoveSpot(int k, in TigerState s, float x, float y)
        {
            var seat = s.does == TigerDoes.Spring ? SpringSeat(k, s.turn) : s.does == TigerDoes.EatRail ? RailSeat(k, s.turn) : TopSeat(k, s.turn);
            Put(seat, x, y, 0f, out float m, out float side, out _);
            return LineLevel(k, m, side);
        }

        // The ground's own up at p.
        public static Vector3 GroundUp(Vector3 p)
        {
            const float e = .12f;
            float dx = OnGround(p + new Vector3(e, 0f, 0f)).y - OnGround(p - new Vector3(e, 0f, 0f)).y;
            float dz = OnGround(p + new Vector3(0f, 0f, e)).y - OnGround(p - new Vector3(0f, 0f, e)).y;
            return new Vector3(-dx, 2f * e, -dz).normalized;
        }

        // The bank's profile: flat lane, a rounded foot (a parabola over BankRound), a straight middle, a rounded crest, the
        // flat top - no corner anywhere.
        public static float Profile(float r)
        {
            float x = r - BankFoot, run = HillR - BankFoot;
            if (x <= 0f) return 0f;
            if (x >= run) return HillY;
            if (x < BankRound) return BankSlope * x * x / (2f * BankRound);
            if (x > run - BankRound) return HillY - BankSlope * (run - x) * (run - x) / (2f * BankRound);
            return BankSlope * (x - BankRound * .5f);
        }

        // The unevenness on the bank and the hill top (never under the profile; none on the lane, faded in over BumpFade
        // from the bank's foot). First two even waves 7 and 13 m apart; the user (12-20): "메시가 너무 일정해 보이고
        // 간견이 좁아" - so now hummocks of different sizes and heights set unevenly 10 .. 20 m apart (bearing, radius,
        // radius of the hummock, height), on one very long low swell. Then "아직 아주 살짝만 울퉁불퉁하게 만들어": all of it
        // HummockScale as high (about 0.2 m at most).
        static readonly Vector4[] Hummocks =
        {
            new Vector4(216f, 49f, 7.8f, .35f), new Vector4(222f, 40.5f, 9.1f, .45f), new Vector4(233f, 45f, 6.5f, .3f),
            new Vector4(237f, 52f, 6.5f, .3f), new Vector4(241f, 39.5f, 8.45f, .5f), new Vector4(247f, 50f, 10.4f, .55f),
            new Vector4(256f, 43f, 7.15f, .35f), new Vector4(262f, 38.5f, 5.85f, .3f), new Vector4(270f, 48f, 11.7f, .6f),
            new Vector4(276f, 37.5f, 5.2f, .25f), new Vector4(281f, 41f, 7.8f, .4f), new Vector4(289f, 51f, 9.1f, .45f),
            new Vector4(297f, 44.5f, 6.5f, .3f), new Vector4(305f, 39f, 7.8f, .45f),
        };

        public static float Bump(float r, float b)
        {
            float w = Ease((r - BankFoot) / BumpFade);
            if (w <= 0f) return 0f;
            Vector3 p = P(b, r);
            float h = 0f;
            foreach (var m in Hummocks)
            {
                Vector3 c = P(m.x, m.y);
                float dx = p.x - c.x, dz = p.z - c.z, d2 = (dx * dx + dz * dz) / (m.z * m.z);
                if (d2 < 1f) h += m.w * (1f - d2) * (1f - d2);
            }
            float a = r * b * Mathf.Deg2Rad;
            h += .1f * (.5f + .5f * Mathf.Sin(.11f * a + .27f * r));
            return w * h * HummockScale;
        }

        public const float HummockScale = .3f;

        // The highest the unevenness gets (sampled; for the checks).
        public static float BumpMost()
        {
            float most = 0f;
            for (float b = 214f; b <= 310f; b += .5f)
                for (float r = BankFoot; r <= TierR1; r += .5f) most = Mathf.Max(most, Bump(r, b));
            return most;
        }

        public static float Ground(float r, float b) => Profile(r) + Bump(r, b);

        // The ground's rise per metre outward at (r, b).
        public static float GroundSlope(float r, float b) => (Ground(r + .05f, b) - Ground(r - .05f, b)) / .1f;

        // A tiger's pitch on the ground (head down: +) when it faces yaw at (r, b).
        public static float GroundPitch(float r, float b, float yaw) =>
            Mathf.Atan(GroundSlope(r, b)) * Mathf.Rad2Deg * Mathf.Cos(Mathf.DeltaAngle(yaw, YawIn(b)) * Mathf.Deg2Rad);

        // (made here, after the ground they run on: a class's own numbers are made in the order they are written)
        static readonly float[][] DownTime = EachRun(false), UpTime = EachRun(true);

        // Each line's stages; every line's turn is as long as the longest line's (neighbours stay a third of a turn apart).
        public static readonly float[] TigRunDownOf = EachLine(k => DownTime[k][RunSteps]);
        public static readonly float[] TigRunUpOf = EachLine(k => UpTime[k][RunSteps]);
        static readonly float TigMoves = TigerMoves.Spring.length + TigerMoves.Rail.length + TigerMoves.Top.length;
        public static readonly float TigCycle = TigWiggleLeast + TigMoves + Mathf.Max(EachLine(k => TigRunDownOf[k] + TigRunUpOf[k]));
        public static readonly float[] TigWiggleOf = EachLine(k => TigCycle - TigMoves - TigRunDownOf[k] - TigRunUpOf[k]);

        public enum TigerDoes { Wiggle, Spring, Down, EatRail, Up, EatTop }

        // Tiger k at one time.
        public struct TigerState
        {
            public TigerDoes does;
            public long turn;
            public bool other;          // the mirror image this turn
            public bool wide;           // at the rail the second way this turn
            public float age, length;   // the time into its stage and the stage's length this turn (s)
            public float at;            // ... and the time into the stage's movement as it was made (s)
            public float m, side, yaw;  // its middle: metres out along its line from its lump at the rail, off it (to its right going down); its heading
            public float lie;           // how low its box is (0 standing .. 1)
            public float run, runs;     // in a run: the ground gone over, and in all (m)
        }

        // Tiger k at time t. All on the double clock wound into the turn, then float (PITFALLS 158).
        public static TigerState TigerNow(int k, double t)
        {
            double since = t - TigOff(k);
            var s = new TigerState { turn = (long)Math.Floor(since / TigCycle) };
            float u = (float)Mod(since, TigCycle), beat = TigerBeat(k, s.turn), way;
            s.other = TigerOther(k, s.turn);
            s.wide = TigerWide(k, s.turn);
            var spring = TigerMoves.Spring; var rail = RailOf(s); var top = TigerMoves.Top;
            void Is(TigerDoes does, float length) { s.does = does; s.age = u; s.length = length; s.at = u; }
            float stage = TigWiggleOf[k] + beat;
            if (u < stage)
            {
                Is(TigerDoes.Wiggle, stage);
                var seat = SpringSeat(k, s.turn);
                s.m = seat.m; s.side = seat.side; s.yaw = LineYaw(k, LumpRail, true) - seat.way;
                s.lie = Mathf.Lerp(TigerMoves.Crouch, TigerMoves.Gather, Ease((u / stage - .75f) / .25f));
                return s;
            }
            u -= stage;
            if (u < spring.length)
            {
                Is(TigerDoes.Spring, spring.length);
                Body(SpringSeat(k, s.turn), spring, u, out s.m, out s.side, out way, out s.lie);
                s.yaw = LineYaw(k, LumpRail, true) - way;
                return s;
            }
            u -= spring.length;
            if (u < TigRunDownOf[k]) { Is(TigerDoes.Down, TigRunDownOf[k]); Running(k, ref s, false); return s; }
            u -= TigRunDownOf[k];
            stage = rail.length - beat;
            if (u < stage)
            {
                Is(TigerDoes.EatRail, stage);
                float tear = TearTo - TearFrom - beat;
                s.at = u < TearFrom ? u : u < TearFrom + tear ? TearFrom + (u - TearFrom) * (TearTo - TearFrom) / tear : u + beat;
                Body(RailSeat(k, s.turn), rail, s.at, out s.m, out s.side, out way, out s.lie);
                s.yaw = LineYaw(k, LumpRail, true) - way;
                return s;
            }
            u -= stage;
            if (u < TigRunUpOf[k]) { Is(TigerDoes.Up, TigRunUpOf[k]); Running(k, ref s, true); return s; }
            u -= TigRunUpOf[k];
            Is(TigerDoes.EatTop, top.length);
            Body(TopSeat(k, s.turn), top, u, out s.m, out s.side, out way, out s.lie);
            s.yaw = LineYaw(k, LumpRail, false) - way;
            return s;
        }

        static void Running(int k, ref TigerState s, bool up)
        {
            var track = TrackOf(k, s.turn, up);
            s.runs = track.All;
            s.run = RunShare(up ? UpTime[k] : DownTime[k], s.age) * s.runs;
            s.m = track.Out(s.run);
            s.side = track.Side(s.m);
            s.yaw = YawOf(TrackWay(k, track, up, s.m));
        }

        // Where it stands: the ground under its middle, its yaw, its pitch (head down the slope: +) and its roll with the ground
        // (its right side higher: +).
        public static Vector3 TigerStands(int k, in TigerState s, out float pitch, out float roll)
        {
            Vector3 p = LineSpot(k, s.m, s.side), ahead = Level(s.yaw), right = Level(s.yaw + 90f);
            pitch = Mathf.Atan2(OnGround(p - ahead * .1f).y - OnGround(p + ahead * .1f).y, .2f) * Mathf.Rad2Deg;
            roll = Mathf.Atan2(OnGround(p + right * .4f).y - OnGround(p - right * .4f).y, .8f) * Mathf.Rad2Deg;
            return p;
        }

        // (as the checks ask for it) its middle's radius on its line and how far off it, its yaw, pitch and lie; its lump's
        // radius (NaN: the tiger has it).
        public static TigerDoes Tiger(int k, double t, out float r, out float yaw, out float pitch, out float lie, out float meat, out float side,
                                      out float age, out float length)
        {
            var s = TigerNow(k, t);
            r = LineR(k, s.m); side = s.side; yaw = s.yaw; lie = s.lie; age = s.age; length = s.length;
            TigerStands(k, s, out pitch, out _);
            var lump = TigerLump(k, s);
            meat = lump.held > 0f ? float.NaN : LineR(k, lump.m);
            return s.does;
        }

        public static Vector3 TigerAt(int k, float r, float side, float above = 0f) => LineSpot(k, LineOut(k, r), side, above);

        // ---- its lump: metres out along the line, off it and over the ground; its bone's yaw and rise; how much it is the teeth's
        // (0 .. 1).
        public struct LumpState { public float m, side, up, yaw, rise, held; }

        public static LumpState TigerLump(int k, in TigerState s)
        {
            float down = LineYaw(k, LumpRail, true);
            switch (s.does)
            {
                case TigerDoes.EatRail:
                {
                    var seat = RailSeat(k, s.turn);
                    var move = RailOf(s);
                    if (s.at < move.letGo) return Carried(seat, move, s.at, down);
                    return PulledOut(k, s, s.at - move.letGo);
                }
                case TigerDoes.Up: return PulledOut(k, s, RailOf(s).length - RailOf(s).letGo + s.age);
                case TigerDoes.EatTop: return Carried(TopSeat(k, s.turn), TigerMoves.Top, s.at, down + 180f);
            }
            // let down from where the tiger laid it: slower at both ends, onto its line, its bone round to trail behind
            float t = s.age;
            if (s.does != TigerDoes.Wiggle) t += TigWiggleOf[k] + TigerBeat(k, s.turn);
            if (s.does == TigerDoes.Down) t += TigerMoves.Spring.length;
            var from = Carried(TopSeat(k, s.turn - 1), TigerMoves.Top, TigerMoves.Top.length, down + 180f);
            float all = from.m, gone = Slid(t, all), trail = down + 180f, there = trail - RailSeat(k, s.turn).way;
            from.m = all - gone;
            from.side *= 1f - Ease(gone / 4f);
            from.yaw = Mathf.LerpAngle(Mathf.LerpAngle(from.yaw, trail, Ease(gone / 2.5f)), there, Ease((gone - (all - 2.5f)) / 2.5f));
            from.up = LumpHigh;
            from.rise = 0f;
            from.held = 0f;
            return from;
        }

        // How far the lump has slid t seconds after it is let go down a line `all` long: up to LumpV and to a stop again at LumpA.
        static float Slid(float t, float all)
        {
            float v = Mathf.Min(LumpV, Mathf.Sqrt(all * LumpA)), ramp = v / LumpA, level = all / v - ramp;
            if (t <= 0f) return 0f;
            if (t < ramp) return .5f * LumpA * t * t;
            if (t < ramp + level) return .5f * v * ramp + v * (t - ramp);
            float left = Mathf.Max(0f, 2f * ramp + level - t);
            return all - .5f * LumpA * left * left;
        }

        static LumpState Carried(in Seat seat, TigerMove move, float at, float straight)
        {
            LumpState l;
            Put(seat, Row(move.lump, 5, 0, at), Row(move.lump, 5, 1, at), Row(move.lump, 5, 3, at), out l.m, out l.side, out float way);
            l.up = Row(move.lump, 5, 2, at);
            l.yaw = straight - way;
            l.rise = Row(move.lump, 5, 4, at);
            l.held = Mathf.Clamp01((at - move.bite) / .07f) * (at >= move.letGo ? Mathf.Clamp01(1f - (at - move.letGo) / .1f) : 1f);
            return l;
        }

        // Out of its mouth: from where it held it as it leapt, on ahead, down to the ground and onto the line, the bone
        // round to trail behind; to a stop at LumpTop before the tiger is there.
        static LumpState PulledOut(int k, in TigerState s, float t)
        {
            var move = RailOf(s);
            float at = move.letGo, hand = s.other ? -1f : 1f;
            float x = Row(move.lump, 5, 0, at) - Row(move.body, 4, 0, at), y = Row(move.lump, 5, 1, at) - Row(move.body, 4, 1, at), a = Row(move.body, 4, 2, at) * Mathf.Deg2Rad;
            float left = (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * hand, ahead = -(-x * Mathf.Sin(a) + y * Mathf.Cos(a));
            float bone = Mathf.DeltaAngle(0f, Row(move.lump, 5, 3, at) - Row(move.body, 4, 2, at));
            if (bone < -90f) bone += 360f;
            ahead += LumpLead * Ease(t / .85f);
            left *= 1f - Ease(t / .5f);
            float d = (s.yaw - LineYaw(k, LumpRail, false)) * Mathf.Deg2Rad, cos = Mathf.Cos(d), sin = Mathf.Sin(d);
            LumpState l;
            l.m = s.m + ahead * cos + left * sin;
            l.side = (s.side - ahead * sin + left * cos) * (1f - Ease((t - .05f) / .9f));
            float stop = LineOut(k, LumpTop), over = l.m - (stop - LumpStop);
            if (over > 0f) l.m = over < 2f * LumpStop ? stop - LumpStop + over - over * over / (4f * LumpStop) : stop;
            float fall = 1f - Ease(t / .36f);
            l.up = LumpHigh + (Row(move.lump, 5, 2, at) - LumpHigh) * fall;
            l.yaw = s.yaw - Mathf.Lerp(bone, 180f, Ease(t / .45f)) * hand;
            l.rise = Row(move.lump, 5, 4, at) * fall;
            l.held = Mathf.Clamp01(1f - t / .1f);
            return l;
        }

        // The lump in the section's frame: its middle, and its turn (its bone along x) - lying, along the ground.
        public static Vector3 LumpAt(int k, in LumpState l, out Quaternion turn)
        {
            Vector3 p = LineSpot(k, l.m, l.side), way = Level(l.yaw);
            float lying = 1f - Ease((l.up - LumpHigh) / .15f), slope = Mathf.Atan2(OnGround(p + way * .3f).y - OnGround(p - way * .3f).y, .6f) * lying;
            float e = l.rise * Mathf.Deg2Rad + slope;
            Vector3 x = way * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e), y = Vector3.up * Mathf.Cos(e) - way * Mathf.Sin(e);
            turn = Quaternion.LookRotation(Vector3.Cross(x, y), y);
            return p + Vector3.up * l.up;
        }

        // Is it running: it bowls over whoever it meets. Is it turning round at the rail: it shoves them.
        public static bool Running(in TigerState s)
        {
            switch (s.does)
            {
                case TigerDoes.Down: case TigerDoes.Up: return true;
                case TigerDoes.Spring: return s.at > .16f;
                case TigerDoes.EatRail: return s.at < .22f || s.at > RailOf(s).turnTo;
                case TigerDoes.EatTop: return s.at < .22f;
                default: return false;
            }
        }
        public static bool Turning(in TigerState s) => s.does == TigerDoes.EatRail && s.at >= RailOf(s).turnFrom && s.at <= RailOf(s).turnTo;

        // Which turn of tiger k this is, and which half (0 down, 1 from its turn at the rail up): one knock per actor per half.
        public static long TigerRun(in TigerState s) =>
            s.turn * 2 + (s.does == TigerDoes.Up || s.does == TigerDoes.EatTop || s.does == TigerDoes.EatRail && s.at >= RailOf(s).turnFrom ? 1 : 0);
    }
}
