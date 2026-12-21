using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal menagerie's clock (왕실 동물원, R1121 design v0.1, grey box): where every animal is at a time of the shared
    // obstacle clock - the same on every PC - and the place's frame. Every number is menagerie_layout.py's
    // (ArtSource/PawnRush/RoyalMenagerie) unless said "grey box"; from the grey box on, these are the ones that count. The
    // frame: x east, y up, z north, the entry (the birdcage's south gate) at the origin; the cage's middle at (0, CZ),
    // bearings from it (0 = north, 90 = east). Clock maths in double (PITFALLS 11). Nobody has run any of it.
    // The user's first look (12-20, "레벨 디자인 수정" 1 .. 6): a wider tigers' lane and bank, elephants that hunt with
    // their trunks instead of stepping on a bell, whole giraffes in a wider pen, crocodiles on a C bridge instead of the
    // hippos.
    public static class RoyalMenagerieTimes
    {
        // ------------------------------------------------------------------ the place

        public const float CZ = 54f, CageR = 54f, CageWall = 18f, CageTop = 34f;
        public const float L0 = 0f, L1 = 4.4f, L2 = 8.8f, L3 = 13.2f;
        public const float TierR0 = 36f, TierR1 = 53.8f;   // grey box: the tiers reach 0.1 m from the bars' colliders

        // A point by its bearing from the cage's middle, its radius and its height.
        public static Vector3 P(float bearing, float r, float y = 0f)
        {
            float a = bearing * Mathf.Deg2Rad;
            return new Vector3(r * Mathf.Sin(a), y, CZ + r * Mathf.Cos(a));
        }

        public static float Bearing(Vector3 p) => Mathf.Atan2(p.x, p.z - CZ) * Mathf.Rad2Deg;
        public static float Radius(Vector3 p) => new Vector2(p.x, p.z - CZ).magnitude;

        // Yaws (degrees about y, 0 = +z): out from the middle, in to it, along the ring toward a larger bearing, toward a
        // smaller one (the way's direction from the east tier on: round the north side to the west).
        public static float YawOut(float bearing) => bearing;
        public static float YawIn(float bearing) => bearing + 180f;
        public static float YawUp(float bearing) => bearing + 90f;
        public static float YawDown(float bearing) => bearing - 90f;

        public static Vector3 Ahead(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public static float YawOf(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        public static double Mod(double a, double m)
        {
            double r = a % m;
            return r < 0.0 ? r + m : r;
        }

        public static float Ease(float k)
        {
            k = Mathf.Clamp01(k);
            return k * k * (3f - 2f * k);
        }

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
        // Where each line meets the rail (8.8 degrees apart; 8.4 before the user's "호랑이 간격을 살짝 띄어주고", 12-20).
        public static readonly float[] LineB = { 216f, 224.8f, 233.6f, 242.4f, 251.2f, 260f };
        // The last two lines bend round the hill (the user drew them, 12-20: "마지막 2명 경로는 내가 그린 분홍색 선에서
        // 달려오게"): straight across the lane, then up the bank they swing this much further round toward the gate's side,
        // their tops and winches there.
        public static readonly float[] LineBend = { 0f, 0f, 0f, 0f, 20f, 30f };
        public const float TigScale = 1.5f, TigL = 2.8f * TigScale, TigW = .9f * TigScale, TigH = 1f * TigScale;
        public const float TigWiggle = 1f, TigVDown = 8f, TigTurn = .3f, TigEatRail = 1.6f, TigRise = .4f, TigVUp = 6.5f, TigVBank = 4.5f, TigEatTop = 1.4f;
        // Grey box: a running tiger bowls over whoever it meets (6 m/s along its run, 2 up, down 1.6 s: with rolling and getting
        // up about the design's 3 s); the meat lump slides 5 m/s.
        public const float TigPush = 6f, TigLift = 2f, TigKnock = 1.6f, MeatV = 5f, WinchR = HillR + 5.6f;
        public static readonly int[] TigOrder = { 0, 3, 1, 4, 2, 5 };
        public static readonly float BankSlope = HillY / (HillR - BankFoot - BankRound);      // the straight middle's slope
        public static readonly float BankDeg = Mathf.Atan(BankSlope) * Mathf.Rad2Deg;
        public static readonly float TigPin = RailR + TigW * .5f + .05f;        // the eating tiger's middle, lying along the rail
        public static readonly float TigTop = HillR + TigL * .5f;               // its middle on the hill top
        public static readonly float TigStop = RailR + TigL * .5f + .1f;        // grey box: its middle when its nose reaches the rail
        // A line's ground track: its bearing at radius r (straight across the lane, bending up the bank), its point.
        public static float LineBearing(int k, float r) => LineB[k] + LineBend[k] * Ease((r - BankFoot) / (TigTop - BankFoot));
        public static Vector3 LinePoint(int k, float r) => P(LineBearing(k, r), r);
        public static Vector3 LineGround(int k, float r, float above = 0f)
        {
            float b = LineBearing(k, r);
            return P(b, r, Ground(r, b) + above);
        }

        // Its heading at r going down (in toward the rail) or up, and the pitch of the ground along it (head down: +).
        public static float LineYaw(int k, float r, bool down)
        {
            Vector3 d = LinePoint(k, r - .05f) - LinePoint(k, r + .05f);
            return YawOf(down ? d : -d);
        }

        public static float LinePitch(int k, float r, bool down)
        {
            Vector3 hi = LineGround(k, r + .1f), lo = LineGround(k, r - .1f);
            float deg = Mathf.Atan2(hi.y - lo.y, new Vector2(hi.x - lo.x, hi.z - lo.z).magnitude) * Mathf.Rad2Deg;
            return down ? deg : -deg;
        }

        // How far a line turns from straight in at r (for the winch's wheel).
        public static float LineTurn(int k, float r) => Mathf.DeltaAngle(YawIn(LineB[k]), LineYaw(k, r, true));

        // Metres along a line's ground track from its tiger's place on the hill top down to r, and back (tables).
        const int LineSteps = 800;
        static readonly float[][] LineDist = BuildLineDist();

        static float[][] BuildLineDist()
        {
            var all = new float[LineB.Length][];
            for (int k = 0; k < LineB.Length; k++)
            {
                var d = new float[LineSteps + 1];
                for (int i = LineSteps - 1; i >= 0; i--)
                    d[i] = d[i + 1] + (LinePoint(k, StepR(i)) - LinePoint(k, StepR(i + 1))).magnitude;
                all[k] = d;
            }
            return all;
        }

        static float StepR(int i) => RailR + (TigTop - RailR) * i / LineSteps;

        public static float LineDistance(int k, float r)
        {
            float f = Mathf.Clamp01((r - RailR) / (TigTop - RailR)) * LineSteps;
            int i = Mathf.Min((int)f, LineSteps - 1);
            return Mathf.Lerp(LineDist[k][i], LineDist[k][i + 1], f - i);
        }

        public static float LineRadius(int k, float distance)
        {
            var d = LineDist[k];
            if (distance <= 0f) return TigTop;
            if (distance >= d[0]) return RailR;
            int lo = 0, hi = LineSteps;   // d falls as i rises
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (d[mid] >= distance) lo = mid; else hi = mid;
            }
            return Mathf.Lerp(StepR(lo), StepR(hi), (d[lo] - distance) / Mathf.Max(1e-5f, d[lo] - d[hi]));
        }

        static float[] EachLine(Func<int, float> f)
        {
            var a = new float[LineB.Length];
            for (int k = 0; k < a.Length; k++) a[k] = f(k);
            return a;
        }

        // Each line's runs and turn (the bent ones are longer); the plain names are line 1's.
        public static readonly float[] TigRunDownOf = EachLine(k => LineDistance(k, TigStop) / TigVDown);
        public static readonly float[] TigRunUpOf = EachLine(k => (BankFoot - TigStop) / TigVUp + LineDistance(k, BankFoot) / TigVBank);
        public static readonly float[] TigCycleOf = EachLine(k => TigWiggle + TigRunDownOf[k] + TigTurn + TigEatRail + TigRise + TigRunUpOf[k] + TigEatTop);
        public static readonly float TigRunDown = TigRunDownOf[0], TigRunUp = TigRunUpOf[0], TigCycle = TigCycleOf[0];

        public static float TigOff(int k) => Array.IndexOf(TigOrder, k) * TigCycleOf[k] / LineB.Length;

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

        public enum TigerDoes { Wiggle, Down, Turn, EatRail, Rise, Up, EatTop }

        // Tiger k at time t: its middle's radius on its line, its yaw and pitch (head down the bank: +), how low it lies (0
        // standing .. 1 lying), and the meat lump's radius (NaN: in a mouth). One turn (about 10.9 s): crouched on the hill
        // top wiggling its rump while the lump starts down; a sprint down the bank and across the lane, turning to lie along
        // the rail; eating; up as the next lump starts up, turning, a run back across the lane and up the bank; eating on the
        // top, turning round. The grey box stops the run with its nose at the rail and slides into the lying pose in the turn.
        public static TigerDoes Tiger(int k, double t, out float r, out float yaw, out float pitch, out float lie, out float meat)
        {
            float b = LineB[k], runDown = TigRunDownOf[k], runUp = TigRunUpOf[k];
            float u = (float)Mod(t - TigOff(k), TigCycleOf[k]);
            pitch = 0f;
            lie = 0f;
            if (u < TigWiggle)
            {
                r = TigTop; yaw = LineYaw(k, r, true); lie = .25f; pitch = LinePitch(k, r, true);
                meat = HillR - u * MeatV;
                return TigerDoes.Wiggle;
            }
            u -= TigWiggle;
            if (u < runDown)
            {
                r = LineRadius(k, LineDistance(k, TigStop) * u / runDown); yaw = LineYaw(k, r, true); pitch = LinePitch(k, r, true);
                meat = Mathf.Max(RailR + .6f, HillR - (TigWiggle + u) * MeatV);
                return TigerDoes.Down;
            }
            u -= runDown;
            if (u < TigTurn)
            {
                float f = Ease(u / TigTurn);
                r = Mathf.Lerp(TigStop, TigPin, f); yaw = YawIn(b) - 90f * f; lie = f;
                meat = RailR + .6f;
                return TigerDoes.Turn;
            }
            u -= TigTurn;
            if (u < TigEatRail)
            {
                r = TigPin; yaw = YawUp(b); lie = 1f; meat = float.NaN;
                return TigerDoes.EatRail;
            }
            u -= TigEatRail;
            if (u < TigRise)
            {
                float f = Ease(u / TigRise);
                r = Mathf.Lerp(TigPin, TigStop, f); yaw = YawUp(b) - 90f * f; lie = 1f - f;
                meat = Mathf.Min(HillR + .5f, RailR + .6f + u * MeatV);
                return TigerDoes.Rise;
            }
            u -= TigRise;
            if (u < runUp)
            {
                float lane = (BankFoot - TigStop) / TigVUp;
                if (u < lane) r = TigStop + u * TigVUp;
                else r = LineRadius(k, Mathf.Max(0f, LineDistance(k, BankFoot) - (u - lane) * TigVBank));
                yaw = LineYaw(k, r, false); pitch = LinePitch(k, r, false);
                meat = Mathf.Min(HillR + .5f, RailR + .6f + (TigRise + u) * MeatV);
                return TigerDoes.Up;
            }
            u -= runUp;
            r = TigTop; lie = .6f; meat = float.NaN;
            yaw = LineYaw(k, r, false) + 180f * Ease((u - (TigEatTop - .5f)) / .5f);
            pitch = LinePitch(k, r, false) * Mathf.Cos(Mathf.DeltaAngle(yaw, LineYaw(k, r, false)) * Mathf.Deg2Rad);
            return TigerDoes.EatTop;
        }

        public static bool Running(TigerDoes d) => d == TigerDoes.Down || d == TigerDoes.Turn || d == TigerDoes.Rise || d == TigerDoes.Up;

        // Which turn of tiger k this is, and which half (0 down, 1 up): one knock per actor per half.
        public static long TigerRun(int k, double t, TigerDoes d) =>
            (long)Math.Floor((t - TigOff(k)) / TigCycleOf[k]) * 2 + (d == TigerDoes.Rise || d == TigerDoes.Up ? 1 : 0);

        // ------------------------------------------------------------------ ② elephants hunting with their trunks

        // The user (12-20): "코끼리 부분에 연출을 코끼리가 코로 플레이어들을 사냥하는 걸로 연출을 할 거기 때문에 그곳 레벨 디자인
        // 수정". Grey box: nine elephants stand on the board in a 3 x 3 (11.2 m apart), the board fenced at its north and south
        // edges (the paddock: in by the pit's gate, out east to the wall elephant's net). Each one hunts on its own: when
        // someone is within HuntR of it, it turns to them and raises its trunk, a ring of dust following them on the floor
        // (TrackT); the ring stops and turns red while the trunk reaches down to it (LockT). Then (the user's second look,
        // 12-20: "코로 내려 치는데 내려 치는 게 아니라 코로 잡고 살짝만 내던지는 거야") it grabs: whoever is in the ring is lifted
        // LiftH (LiftT) and tossed lightly TossBack metres back west; then it lets its trunk hang again (RecoverT, from the
        // grab) before it hunts again. Every PC hunts from the pawns it sees (the orangutans' hands do the same); the PC that
        // simulates the characters judges the catch. Run (2.5 m/s) through a locked ring and it catches you; sprint or dive
        // out of it and it misses. Between four elephants a spot about a metre across is out of every reach.
        public const float Sq = 4.2f, BoardX0 = -4f * Sq, BoardX1 = 4f * Sq, BoardZ0 = CZ - 4f * Sq, BoardZ1 = CZ + 4f * Sq;
        public const float HerdStep = 11.2f, GateHalf = 3.15f;   // the paddock's gates mid-west and mid-east, 6.3 m wide
        public const float ElephantL = 5f, ElephantW = 3f, ElephantH = 4.6f;
        public const float HuntR = 6.5f, HuntHigh = 3f, TrackT = 1f, LockT = .55f, LiftT = .55f, LiftH = 1.6f, RecoverT = 1.5f, GrabR = 1.7f, GrabHigh = 2.5f;
        public const float TossBack = 4.5f, TossClear = 1.2f, ClearOf = 3.4f, SwayDeg = 14f;
        public const int Elephants = 9;

        public static Vector3 ElephantSpot(int e) => new Vector3((e % 3 - 1) * HerdStep, 0f, CZ + (e / 3 - 1) * HerdStep);
        // At rest each faces west (toward whoever comes in by the gate), the middle row straight, the others a little out.
        public static float RestYaw(int e) => -90f + ((e / 3) - 1) * -12f;
        public static float Sway(int e, double t) => SwayDeg * Mathf.Sin((float)Mod(t * .7 + e * 1.3, Math.PI * 2.0));
        public static Vector3 SquareCentre(Vector2Int s) => new Vector3(BoardX0 + Sq * (s.x + .5f), 0f, BoardZ0 + Sq * (s.y + .5f));
        public static bool LightSquare(Vector2Int s) => (s.x + s.y) % 2 == 1;   // (0, 0) is a dark (wood) square
        // The hunting ground: the board (a pawn out of the gates is not hunted).
        public static bool OnBoard(Vector3 p, float margin = .3f) =>
            p.x >= BoardX0 - margin && p.x <= BoardX1 + margin && p.z >= BoardZ0 - margin && p.z <= BoardZ1 + margin;

        // Where a caught pawn lands: TossBack west of where it was caught (back the way it came), not on an elephant (ClearOf
        // from every one's middle) and inside the paddock or the yard west of it (the pit's rail is the circle r 25.5).
        public static Vector3 TossTo(Vector3 caught)
        {
            var p = new Vector3(caught.x - TossBack, 0f, Mathf.Clamp(caught.z, BoardZ0 + 1.2f, BoardZ1 - 1.2f));
            for (int pass = 0; pass < 3; pass++)
                for (int e = 0; e < Elephants; e++)
                {
                    Vector3 d = p - ElephantSpot(e);
                    d.y = 0f;
                    if (d.magnitude >= ClearOf) continue;
                    p = ElephantSpot(e) + (d.sqrMagnitude < 1e-4f ? Vector3.left : d.normalized) * ClearOf;
                }
            p.z = Mathf.Clamp(p.z, BoardZ0 + 1.2f, BoardZ1 - 1.2f);
            float dz = p.z - CZ, minX = -Mathf.Sqrt(Mathf.Max(0f, (RailR - 1.5f) * (RailR - 1.5f) - dz * dz));
            // Near the west fence: over it into the yard (never onto the fence's line).
            if (p.x < BoardX0 + 1f) p.x = Mathf.Max(minX, Mathf.Min(p.x, BoardX0 - 1f));
            p.x = Mathf.Min(p.x, BoardX1 - 1.2f);
            return p;
        }

        // ------------------------------------------------------------------ ② the wall elephant's saddle net (static)

        public static readonly Vector3 WallElephant = P(82f, 33.2f);
        public const float NetW = 2.4f, NetH = L1;

        // ------------------------------------------------------------------ ③ kangaroos at the ha-ha (바)

        // Three kangaroos at the ha-ha's edge on the east tier (4.4), 4 m apart: each crouches with its pouch open (mouth 0.6 m
        // over the floor), thumps its tail twice, hops over the ha-ha up onto the north-east tier (8.8), leans and tips its
        // rider out, hops back. One seat: a full pouch bounces the next diver off. ROO_GAP apart.
        public static readonly float[] RooR = { 38.5f, 42.5f, 46.5f };
        public const float RooB = 64f, RooLandB = 48f, HahaB0 = 52f, HahaB1 = 62f;
        public const float RooCrouch = 1.8f, RooThump = .6f, RooHop = 1.3f, RooTip = .8f, RooBack = 1.3f;
        public const float RooCycle = RooCrouch + RooThump + RooHop + RooTip + RooBack;
        public const float RooGap = RooCycle / 3f;
        public const float RooOver = 2.2f, RooLean = 35f, RooAhead = 1.4f;   // grey box: the hop's arc over the higher end; the tip
        public const float PouchLip = .6f, PouchW = 1.4f, PouchD = 1.2f;
        public const float RooBouncePush = 3f, RooBounceKnock = .6f;

        public static float RooPhase(int i, double t) => (float)Mod(t - i * (double)RooGap, RooCycle);
        public static bool PouchThere(int i, double t) => RooPhase(i, t) < RooCrouch + RooThump;
        public static Vector3 RooHome(int i) => P(RooB, RooR[i], L1);
        public static Vector3 RooLand(int i) => P(RooLandB, RooR[i], L2);
        // Where a rider tipped out lands: a step ahead of the kangaroo on the north-east tier, toward the giraffes.
        public static Vector3 RooDrop(int i) => RooLand(i) + Ahead(YawDown(RooLandB)) * RooAhead + Vector3.up * .05f;

        static Vector3 Arc(Vector3 a, Vector3 b, float k, float over)
        {
            var p = Vector3.Lerp(a, b, k);
            p.y = Mathf.Lerp(a.y, b.y, k) + 4f * (over + Mathf.Abs(b.y - a.y) * .5f) * k * (1f - k);
            return p;
        }

        // Kangaroo i at time t: its foot point, yaw and forward lean. At home it faces whoever comes up the east tier.
        public static Vector3 Roo(int i, double t, out float yaw, out float lean)
        {
            float u = RooPhase(i, t);
            Vector3 home = RooHome(i), land = RooLand(i);
            float homeYaw = YawUp(RooB), landYaw = YawDown(RooLandB);
            lean = 0f;
            if (u < RooCrouch + RooThump) { yaw = homeYaw; return home; }
            u -= RooCrouch + RooThump;
            if (u < RooHop)
            {
                float k = u / RooHop;
                yaw = Mathf.LerpAngle(homeYaw, landYaw, Ease(k * 1.6f));
                return Arc(home, land, Ease(k), RooOver);
            }
            u -= RooHop;
            if (u < RooTip)
            {
                yaw = landYaw;
                lean = RooLean * Mathf.Sin(Mathf.PI * u / RooTip);
                return land;
            }
            u -= RooTip;
            float j = u / RooBack;
            yaw = Mathf.LerpAngle(landYaw, homeYaw, Ease(j * 1.6f));
            return Arc(land, home, Ease(j), RooOver);
        }

        // ------------------------------------------------------------------ ④ giraffes: over the back, along the lowered neck (아)

        // The user (12-20): "기린 구간에 기린 목만 보이는 게 아니라 기린을 실제로 넣어서 할거니 구간 사이를 넓혀서 기린 전체를
        // 담을 수 있게 수정". Grey box: the pen is 13 degrees wide (11 before) and its floor 3.2 m up; two whole giraffes
        // (about twice life size) stand in it along the way, their rumps at the north-east tier's edge. Their backs are level
        // with the tier at the rump and rise GirWithers to the withers (a walkable slope); each lowers its neck from the
        // withers across the rest of the pen onto the beach's trough to eat (GirDown), flicks its ears a second before the hay
        // runs out, raises it (GirRise), chews (GirUp) and lowers it (GirLower). Half a cycle apart.
        public static readonly float[] NeckR = { 40f, 44.5f };
        public const float PenB0 = 28f, PenB1 = 41f, PenFloor = 3.2f;
        public const float NeckW = 1.4f, NeckT = .6f, NeckUpDeg = 70f;
        public const float GirBack = 4.4f, GirBackW = 1.5f, GirWithers = .6f, GirRumpGap = .15f, GirBody = 2f;
        public const float GirDown = 4.2f, GirRise = 1f, GirUp = 4.8f, GirLower = 1f;
        public const float GirCycle = GirDown + GirRise + GirUp + GirLower;
        public static readonly float[] GirOff = { 0f, GirCycle / 2f };

        static float Along(float r, float metres) => metres / r * Mathf.Rad2Deg;
        public static Vector3 Rump(int i) => P(PenB1 - Along(NeckR[i], GirRumpGap), NeckR[i], L2);
        public static Vector3 NeckFoot(int i) => P(PenB1 - Along(NeckR[i], GirRumpGap + GirBack), NeckR[i], L2 + GirWithers);   // the withers
        public static Vector3 NeckTip(int i) => P(PenB0 - .6f, NeckR[i], L2);
        public static float NeckLength(int i) => (NeckTip(i) - NeckFoot(i)).magnitude;

        public static float NeckAngle(int i, double t)
        {
            float u = (float)Mod(t - GirOff[i], GirCycle);
            if (u < GirDown) return 0f;
            u -= GirDown;
            if (u < GirRise) return NeckUpDeg * Ease(u / GirRise);
            u -= GirRise;
            if (u < GirUp) return NeckUpDeg;
            u -= GirUp;
            return NeckUpDeg * (1f - Ease(u / GirLower));
        }

        public static bool NeckDown(int i, double t) => Mod(t - GirOff[i], GirCycle) < GirDown;

        public static bool EarsFlick(int i, double t)
        {
            double u = Mod(t - GirOff[i], GirCycle);
            return u >= GirDown - 1.0 && u < GirDown;
        }

        // ------------------------------------------------------------------ ⑤ crabs on the beach, crocodiles on the C bridge

        // Four crabs (2.5 m along the file, 1.2 m tall) in one file across the beach, 2 m apart, walk sideways along it at
        // CrabV: CrabSwing one way, a short stop, back. Grey box: the beach between two rock piles (r 38.5 .. 51); the file
        // (16 m) is longer than the open beach, so its inner end runs r 33.5 .. 38 always inside the inner pile, which juts
        // out over the tier's edge, and its outer end opens at most 1.5 m before the outer pile. Each faces whoever comes
        // from the giraffes with its two claws; whoever its body or claws meet (CrabReach in front) is pinched and thrown
        // into the pond, inward of the bridge's beach end (PinchB, PinchR).
        public const float CrabB = 23.5f, CrabW = 2.5f, CrabGap = 2f, CrabDepth = 1.2f, CrabH = 1.2f, CrabV = 1f, CrabSwing = 4.5f, CrabStop = .5f;
        public const float CrabR0 = 33.5f, RockIn = 38.5f, RockOut = 51f, BeachB0 = 20f, BeachB1 = 28f, CrabReach = 1.05f;
        public const float CrabCycle = 2f * (CrabSwing / CrabV + CrabStop);
        public const float PinchB = 18f, PinchR = 38.2f, PinchClear = 1.5f, PinchAgain = 2f;

        public static float CrabShift(double t)
        {
            float u = (float)Mod(t, CrabCycle), go = CrabSwing / CrabV;
            if (u < go) return u * CrabV;
            u -= go;
            if (u < CrabStop) return CrabSwing;
            u -= CrabStop;
            if (u < go) return CrabSwing - u * CrabV;
            return 0f;
        }

        public static float CrabMiddleR(int k) => CrabR0 + CrabW * .5f + k * (CrabW + CrabGap);

        // The pond (the hippos' pool before, the user 12-20: "5번 하마 구간에 하마는 제외한다. 레벨 설계는 c 자 다리가 있는데
        // 그곳에 악어가 있으며 다리를 건너는 악어가 플레이어를 겨냥한다"): its floor 3.2 m under the tier, water 1 m under it.
        // Then (second look, 12-20): "악어 구간은 악어가 물속에 있다가 판자에 약간만 올라가면서 플레이어를 물고 물로 같이
        // 빠지는 연출을 할 거여서 지금 너무 c 자이고 왼쪽에 물 공간이 너무 없어 경로에는 악어를 두지 마". So the bridge is a
        // gentle arc (BridgeSag in toward the cage's middle, no longer half a circle) from the beach to the orangutans'
        // plate, its ends on the shores, with open water on both sides of it (left, toward the middle, 5 m and more). The
        // crocodiles never come onto the path: each swims a slow loop in the water beside the deck along its own stretch
        // (two on each side), its back and eyes over the surface. Someone on the deck within SnapR of one: it glides to the
        // deck's edge level with them and turns to them, a ring rippling under them on the deck (SnapTrack); the ring stops
        // and turns red while it rears (SnapLock); it lunges, its front half sliding up onto the planks (LungeT) and bites
        // whoever is in the ring (SnapHitR, feet under SnapHigh: a jump clears it); it slides back into the water with
        // them (DragT: they are thrown a little out into the water on its side - the pond's water ends the run) and swims
        // back to its loop (SnapRecover). It reaches only its own half of the deck and a little over: the far edge is out
        // of its reach (and in the reach of one on the other side).
        public const float PoolB0 = -4f, PoolB1 = 20f, PoolWater = L2 - 1f, PoolFloor = L2 - 3.2f;
        public const float BridgeEndB0 = 20.6f, BridgeEndB1 = -4.6f, BridgeEndR = 45f, BridgeSag = 1.2f, BridgeW = 2.8f, BridgeDeck = .5f;
        public static readonly Vector3 BridgeA = P(BridgeEndB0, BridgeEndR, L2), BridgeB = P(BridgeEndB1, BridgeEndR, L2);
        public static readonly Vector3 BridgeM = (BridgeA + BridgeB) * .5f;
        public static readonly Vector3 BridgeU = (BridgeA - BridgeM).normalized;                       // to the beach's end
        public static readonly Vector3 BridgeN = Vector3.Cross(BridgeU, Vector3.up).normalized * InSign();  // in toward the middle
        static readonly float Chord = (BridgeA - BridgeB).magnitude;
        // The arc's circle: its radius and middle (outside the arc: the arc bows in toward the cage's middle).
        public static readonly float BridgeR = (Chord * Chord * .25f + BridgeSag * BridgeSag) / (2f * BridgeSag);
        public static readonly Vector3 BridgeO = BridgeM + BridgeN * (BridgeSag - BridgeR);
        static readonly float ArcHalf = Mathf.Asin(Chord * .5f / BridgeR);
        public static readonly float BridgeLen = 2f * ArcHalf * BridgeR;

        static float InSign()
        {
            Vector3 u = (P(BridgeEndB0, BridgeEndR) - P(BridgeEndB1, BridgeEndR)).normalized, n = Vector3.Cross(u, Vector3.up);
            Vector3 m = (P(BridgeEndB0, BridgeEndR) + P(BridgeEndB1, BridgeEndR)) * .5f, inward = new Vector3(0f, 0f, CZ) - m;
            return Vector3.Dot(n, inward) >= 0f ? 1f : -1f;
        }

        // A point by the bridge: `along` metres from the beach's end along its middle line, `side` metres off it (+ in
        // toward the cage's middle, the left of whoever crosses from the beach), at the deck's height.
        public static Vector3 BridgeAt(float along, float side = 0f)
        {
            float a = ArcHalf - along / BridgeR;
            return BridgeO + (BridgeR + side) * (Mathf.Cos(a) * BridgeN + Mathf.Sin(a) * BridgeU);
        }

        // Its heading there for whoever crosses it (from the beach's end to the plate's).
        public static Vector3 BridgeHeading(float along)
        {
            float a = ArcHalf - along / BridgeR;
            return (Mathf.Sin(a) * BridgeN - Mathf.Cos(a) * BridgeU).normalized;
        }

        // Its side there: + in toward the cage's middle.
        public static Vector3 BridgeSide(float along)
        {
            float a = ArcHalf - along / BridgeR;
            return (Mathf.Cos(a) * BridgeN + Mathf.Sin(a) * BridgeU).normalized;
        }

        // Where p is by the bridge: metres along it from the beach's end and off its middle line (+ in).
        public static Vector2 BridgeLocal(Vector3 p)
        {
            Vector3 q = p - BridgeO;
            q.y = 0f;
            float a = Mathf.Atan2(Vector3.Dot(q, BridgeU), Vector3.Dot(q, BridgeN));
            return new Vector2((ArcHalf - a) * BridgeR, q.magnitude - BridgeR);
        }

        // Who a crocodile hunts: someone over the bridge's deck (not its ends on the shores), feet near the deck.
        public static bool OnBridge(Vector3 p)
        {
            var b = BridgeLocal(p);
            return b.x > .4f && b.x < BridgeLen - .4f && Mathf.Abs(b.y) <= BridgeW * .5f + .4f && p.y > L2 - .5f && p.y < L2 + 2.5f;
        }

        public const int Crocs = 4;
        public const float CrocL = 3.6f, CrocW = 1f, CrocH = .55f, CrocV = 1f, CrocSnout = 1.7f;
        // Each one's loop: two lanes beside the deck (CrocLane0 and CrocLane1 off its middle line), turning at each end.
        public const float CrocLane0 = BridgeW * .5f + 1f, CrocLane1 = CrocLane0 + 1.6f;
        public static readonly float CrocTurnR = (CrocLane1 - CrocLane0) * .5f;
        public const float CrocFloat = PoolWater - .38f;   // its root while it swims: back and eyes over the surface
        public const float SnapR = 4.5f, SnapTrack = .6f, SnapLock = .45f, LungeT = .22f, DragT = .55f, SnapRecover = 1.8f;
        public const float SnapHitR = 1.2f, SnapHigh = .6f, SnapClear = .5f, DragOut = 2.6f;
        // How far onto the deck a crocodile reaches: its ring stays between ReachNear and ReachFar in from its own edge.
        public const float ReachNear = .5f, ReachFar = 1.8f;

        // Crocodile k's side (+1 in, -1 out) and its stretch along the bridge (the loop's ends).
        public static float CrocSide(int k) => k < 2 ? 1f : -1f;
        public static void CrocStretch(int k, out float a0, out float a1)
        {
            // The bridge meets the shores aslant: on its left (in) the water ends sooner at both ends.
            float half = BridgeLen * .5f, end = CrocSide(k) > 0f ? 3.6f : 1.4f;
            if (k % 2 == 0) { a0 = end; a1 = half - .9f; }
            else { a0 = half + .9f; a1 = BridgeLen - end; }
        }

        public static float CrocLoopLength(int k)
        {
            CrocStretch(k, out float a0, out float a1);
            return 2f * (a1 - a0 - 2f * CrocTurnR) + 2f * Mathf.PI * CrocTurnR;
        }

        // Crocodile k at time t on its loop: its root (in the water), its yaw. Both on one side swim in step (never
        // nearer than the stretches' gap); the two sides half a loop apart.
        public static Vector3 Croc(int k, double t, out float yaw)
        {
            CrocStretch(k, out float a0, out float a1);
            float side = CrocSide(k), straight = a1 - a0 - 2f * CrocTurnR, loop = CrocLoopLength(k);
            float u = (float)Mod(t * CrocV + (k < 2 ? 0.0 : loop * .5), loop), along, off;
            float mid = (CrocLane0 + CrocLane1) * .5f, arc = Mathf.PI * CrocTurnR;
            if (u < straight) { along = a0 + CrocTurnR + u; off = CrocLane0; }
            else if ((u -= straight) < arc) { float w = u / CrocTurnR; along = a1 - CrocTurnR + CrocTurnR * Mathf.Sin(w); off = mid - CrocTurnR * Mathf.Cos(w); }
            else if ((u -= arc) < straight) { along = a1 - CrocTurnR - u; off = CrocLane1; }
            else { u -= straight; float w = u / CrocTurnR; along = a0 + CrocTurnR - CrocTurnR * Mathf.Sin(w); off = mid + CrocTurnR * Mathf.Cos(w); }
            var p = BridgeAt(along, side * off);
            // Facing the way it swims (a little ahead on the same loop).
            var ahead = CrocAhead(k, t + .05);
            yaw = YawOf(ahead - p);
            p.y = CrocFloat;
            return p;
        }

        static Vector3 CrocAhead(int k, double t)
        {
            CrocStretch(k, out float a0, out float a1);
            float side = CrocSide(k), straight = a1 - a0 - 2f * CrocTurnR, loop = CrocLoopLength(k);
            float u = (float)Mod(t * CrocV + (k < 2 ? 0.0 : loop * .5), loop), along, off;
            float mid = (CrocLane0 + CrocLane1) * .5f, arc = Mathf.PI * CrocTurnR;
            if (u < straight) { along = a0 + CrocTurnR + u; off = CrocLane0; }
            else if ((u -= straight) < arc) { float w = u / CrocTurnR; along = a1 - CrocTurnR + CrocTurnR * Mathf.Sin(w); off = mid - CrocTurnR * Mathf.Cos(w); }
            else if ((u -= arc) < straight) { along = a1 - CrocTurnR - u; off = CrocLane1; }
            else { u -= straight; float w = u / CrocTurnR; along = a0 + CrocTurnR - CrocTurnR * Mathf.Sin(w); off = mid + CrocTurnR * Mathf.Cos(w); }
            return BridgeAt(along, side * off);
        }

        // Where a crocodile on `side` can put its ring for someone at p: on the deck, its own half and a little over.
        public static Vector3 CrocRing(Vector3 p, float side)
        {
            var b = BridgeLocal(p);
            float edge = BridgeW * .5f, lo = edge - ReachFar, hi = edge - ReachNear;
            float off = Mathf.Clamp(b.y * side, lo, hi) * side, along = Mathf.Clamp(b.x, .6f, BridgeLen - .6f);
            return BridgeAt(along, off);
        }

        // Where a bitten pawn is dragged: into the water on the crocodile's side, DragOut off the deck's edge, level with
        // the water.
        public static Vector3 CrocDrop(Vector3 ring, float side)
        {
            // (Its left meets the shores sooner: there it drags them a little toward the middle of the pond.)
            var b = BridgeLocal(ring);
            float end = side > 0f ? 3.4f : 1f;
            var p = BridgeAt(Mathf.Clamp(b.x, end, BridgeLen - end), side * (BridgeW * .5f + DragOut));
            p.y = PoolWater + .2f;
            return p;
        }

        // ------------------------------------------------------------------ ⑥ the orangutans: "which hand?" (ㄱ)

        // Four orangutans, one at the outer end of each step of the stepped chess table (the plate 8.8 and rows 9.9, 11.0,
        // 12.1), each holding two cupped palms out on its step. A palm shuts on whoever is in it HandJoin after the first gets
        // in, lifts and over HandPass sets them down - the right hand a step up (the fourth onto the observatory), the wrong
        // hand a step down (the first at the plate's pool end) - and opens. Which is right: the round's seed (OrangutanHands).
        // Once an orangutan has set someone down it holds out only its right hand and scratches its head with the other.
        public const int Orangs = 4;
        public static readonly float[] StepB0 = { -4f, -12f, -16.5f, -21f };
        public static readonly float[] StepB1 = { -12f, -16.5f, -21f, -25.5f };
        public static readonly float[] StepY = { L2, L2 + 1.1f, L2 + 2.2f, L2 + 3.3f };
        public static readonly float[] PalmB = { -9.8f, -14.25f, -18.75f, -23.25f };
        public static readonly float[] PalmR = { 39.5f, 45.5f };   // hand 0 is the one nearer the cage's middle
        public const float TableR1 = 50f, Palm = 1.6f, HandRim = .9f, HandOver = 2f;
        public const float HandJoin = .5f, HandPass = 3.6f, HandReopen = .4f, HandBack = 1.2f;
        public const float HandTrip = HandJoin + HandPass + HandReopen + HandBack;
        public const float OrangR = 50.6f;   // grey box: where each sits (its middle), at its step's outer end
        public static readonly Vector3 Observatory = new Vector3(-24.6f, L3, 90.48f);
        public const float ObsBaseR = 6.5f, ObsDeckR = 5f, ObsTop = 22f;
        public static readonly Vector3 Exit = new Vector3(-24.6f, L3, 102.5f);

        public static Vector3 PalmHome(int o, int hand) => P(PalmB[o], PalmR[hand], StepY[o]);
        public static Vector3 RightDrop(int o) => o < Orangs - 1 ? P(PalmB[o + 1], 42f, StepY[o + 1]) : P(-29f, 42f, L3);
        public static Vector3 WrongDrop(int o) => o > 0 ? P(PalmB[o - 1], 42f, StepY[o - 1]) : P(-5f, 42f, L2);
        // Where its shoulders are (its hands' arms start there), hand 0 on its right as it faces the cage's middle.
        public static Vector3 Shoulder(int o, int hand)
        {
            float mid = (StepB0[o] + StepB1[o]) * .5f;
            return P(mid, OrangR - .6f, StepY[o] + 3.6f) + Ahead(YawUp(mid)) * (hand == 0 ? -1.3f : 1.3f);
        }

        // Where a hand's palm floor middle is u seconds into a trip: at home while it shuts, up and over to the drop in
        // HandPass, there while it opens, back the same way.
        public static Vector3 HandPath(Vector3 home, Vector3 drop, float u)
        {
            if (u < HandJoin) return home;
            u -= HandJoin;
            if (u < HandPass) return HandLeg(u / HandPass, home, drop);
            u -= HandPass;
            if (u < HandReopen) return drop;
            u -= HandReopen;
            return HandLeg(Mathf.Clamp01(u / HandBack), drop, home);
        }

        static Vector3 HandLeg(float k, Vector3 from, Vector3 to)
        {
            float high = Mathf.Max(from.y, to.y) + HandOver, s = Ease(k), q = 1f - s;
            Vector3 p1 = new Vector3(from.x, high, from.z), p2 = new Vector3(to.x, high, to.z);
            return q * q * q * from + 3f * q * q * s * p1 + 3f * q * s * s * p2 + s * s * s * to;
        }
    }
}
