using System;
using System.Collections.Generic;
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
    public static partial class RoyalMenagerieTimes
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

        // ------------------------------------------------------------------ ② the wall elephant's saddle net (static)

        public static readonly Vector3 WallElephant = P(82f, 33.2f);
        public const float NetW = 2.4f, NetH = L1;

        // ------------------------------------------------------------------ ③ kangaroos at the ha-ha (바)

        // Three kangaroos at the ha-ha's edge on the east tier (4.4), 4 m apart: each crouches with its pouch open (mouth 0.6 m
        // over the floor), thumps twice (the grey box's tail; the model stamps its hind feet, 12-22), hops over the ha-ha up onto the north-east tier (8.8), leans and tips its
        // rider out, hops back. One seat: a full pouch bounces the next diver off. ROO_GAP apart.
        public static readonly float[] RooR = { 38.5f, 42.5f, 46.5f };
        public const float RooB = 64f, RooLandB = 48f, HahaB0 = 52f, HahaB1 = 62f;
        public const float RooCrouch = 1.8f, RooThump = .6f, RooHop = 1.3f, RooTip = .8f, RooBack = 1.3f;
        public const float RooCycle = RooCrouch + RooThump + RooHop + RooTip + RooBack;
        public const float RooGap = RooCycle / 3f;
        public const float RooLean = 35f, RooAhead = 1.4f;   // the tip
        // The hops are thrown (R1121 12-22, the user's decision 2, "approved": the 0.97 s in the air of the old eased arc,
        // a fall of 2.7 g, looked light): a real parabola the whole RooHop / RooBack in the air under RooG (1.5 g - the
        // giant breed's 1.55 x slower clock between the earth's 1 g and the old 2.7 g), even speed across. The cycle, the
        // pouch's open time and the three kangaroos' gaps are as they were. Over the ha-ha's far edge (bearing 52) the feet
        // clear the 8.8 tier by about 1.2 m both ways.
        public const float RooG = 14.7f;
        public const float PouchLip = .6f, PouchW = 1.4f, PouchD = 1.2f;
        public const float RooBouncePush = 3f, RooBounceKnock = .6f;

        public static float RooPhase(int i, double t) => (float)Mod(t - i * (double)RooGap, RooCycle);
        public static bool PouchThere(int i, double t) => RooPhase(i, t) < RooCrouch + RooThump;
        public static Vector3 RooHome(int i) => P(RooB, RooR[i], L1);
        public static Vector3 RooLand(int i) => P(RooLandB, RooR[i], L2);
        // Where a rider tipped out lands: a step ahead of the kangaroo on the north-east tier, toward the giraffes.
        public static Vector3 RooDrop(int i) => RooLand(i) + Ahead(YawDown(RooLandB)) * RooAhead + Vector3.up * .05f;

        // The top of kangaroo i's hop over the ha-ha (its foot point's height): the rider is thrown over it (PouchKangaroo).
        public static float RooApex(int i)
        {
            float rise = RooLand(i).y - RooHome(i).y, up = (rise + .5f * RooG * RooHop * RooHop) / RooHop;
            return RooHome(i).y + up * up / (2f * RooG);
        }

        // a thrown body from `a` to `b` in `seconds` under RooG, `k` of the way (time): even speed across, a parabola up
        static Vector3 Thrown(Vector3 a, Vector3 b, float k, float seconds)
        {
            var p = Vector3.Lerp(a, b, k);
            float t = k * seconds, up = (b.y - a.y + .5f * RooG * seconds * seconds) / seconds;
            p.y = a.y + up * t - .5f * RooG * t * t;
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
                return Thrown(home, land, k, RooHop);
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
            return Thrown(land, home, j, RooBack);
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
        public const float NeckW = 1.4f, NeckT = .6f;
        public const float GirBack = 4.4f, GirBackW = 1.5f, GirWithers = .6f, GirRumpGap = .15f, GirBody = 2f;
        public const float GirDown = 4.2f, GirRise = 1f, GirUp = 4.8f, GirLower = 1f;
        public const float GirCycle = GirDown + GirRise + GirUp + GirLower;
        public static readonly float[] GirOff = { 0f, GirCycle / 2f };

        static float Along(float r, float metres) => metres / r * Mathf.Rad2Deg;
        public static Vector3 Rump(int i) => P(PenB1 - Along(NeckR[i], GirRumpGap), NeckR[i], L2);
        public static Vector3 NeckFoot(int i) => P(PenB1 - Along(NeckR[i], GirRumpGap + GirBack), NeckR[i], L2 + GirWithers);   // the withers

        // 12-22 판정 맞춤 (user: "장치 판정 변경하고 남은 점 보완"): the judged floor is the lowered model's own top, read off
        // its skin by rm_fit_giraffe_floor.py (ArtSource/PawnRush/RoyalMenagerieModels/animals/giraffe, NOTES '판정 맞춤
        // (12-22)'): the back from the rump to the withers, then the neck from the withers to where the head begins, as
        // straight pieces no steeper than 18.4 deg, within 4 cm of the skin. The model stands on PenFloor, its withers' top
        // on NeckFoot, facing along its back; its neck turned GirNeckYaw right of that (all the cycle), its head turned
        // into the trough beside the neck's end. The neck rises NeckUpDeg about the withers in that turned plane.
        //   GirBackLine[i]: (along the back from the withers (- behind), up from NeckFoot)
        //   GirNeckLine[i]: (across (+ right), up, along) in the neck's frame (GirNeckFrame), from NeckFoot, held down
        public static readonly float[] NeckUpDeg = { 50.7f, 52.7f };
        public static readonly float[] GirNeckYaw = { 11.74f, 12.01f };
        public static readonly Vector2[][] GirBackLine =
        {
            new[] { new Vector2(-4.400f, -0.573f), new Vector2(-4.100f, -0.474f), new Vector2(-3.800f, -0.374f), new Vector2(-3.500f, -0.291f), new Vector2(-3.200f, -0.264f), new Vector2(-2.900f, -0.254f), new Vector2(-2.600f, -0.245f), new Vector2(-2.300f, -0.234f), new Vector2(-2.000f, -0.222f), new Vector2(-1.700f, -0.210f), new Vector2(-1.400f, -0.195f), new Vector2(-1.100f, -0.178f), new Vector2(-0.800f, -0.154f), new Vector2(-0.500f, -0.117f), new Vector2(-0.200f, -0.082f), new Vector2(0.000f, -0.027f) },
            new[] { new Vector2(-4.400f, -0.573f), new Vector2(-4.100f, -0.474f), new Vector2(-3.800f, -0.374f), new Vector2(-3.500f, -0.291f), new Vector2(-3.200f, -0.264f), new Vector2(-2.900f, -0.254f), new Vector2(-2.600f, -0.245f), new Vector2(-2.300f, -0.234f), new Vector2(-2.000f, -0.222f), new Vector2(-1.700f, -0.210f), new Vector2(-1.400f, -0.195f), new Vector2(-1.100f, -0.178f), new Vector2(-0.800f, -0.154f), new Vector2(-0.500f, -0.118f), new Vector2(-0.200f, -0.083f), new Vector2(0.000f, -0.027f) },
        };
        public static readonly Vector3[][] GirNeckLine =
        {
            new[] { new Vector3(0.000f, -0.000f, 0.000f), new Vector3(-0.034f, 0.099f, 0.300f), new Vector3(-0.069f, 0.176f, 0.600f), new Vector3(-0.080f, 0.197f, 0.675f), new Vector3(-0.092f, 0.197f, 0.750f), new Vector3(-0.098f, 0.165f, 0.900f), new Vector3(-0.099f, 0.066f, 1.200f), new Vector3(-0.099f, 0.041f, 1.275f), new Vector3(-0.100f, 0.042f, 1.350f), new Vector3(-0.100f, 0.083f, 1.500f), new Vector3(-0.089f, 0.183f, 1.800f), new Vector3(-0.075f, 0.279f, 2.100f), new Vector3(-0.063f, 0.357f, 2.400f), new Vector3(-0.051f, 0.441f, 2.700f), new Vector3(-0.039f, 0.527f, 3.000f), new Vector3(-0.028f, 0.582f, 3.300f), new Vector3(-0.016f, 0.665f, 3.600f), new Vector3(-0.008f, 0.708f, 3.750f), new Vector3(-0.004f, 0.731f, 3.900f), new Vector3(0.000f, 0.739f, 3.992f) },
            new[] { new Vector3(0.000f, 0.003f, 0.000f), new Vector3(-0.036f, 0.103f, 0.300f), new Vector3(-0.071f, 0.182f, 0.600f), new Vector3(-0.095f, 0.226f, 0.750f), new Vector3(-0.095f, 0.235f, 0.825f), new Vector3(-0.102f, 0.222f, 0.900f), new Vector3(-0.108f, 0.128f, 1.200f), new Vector3(-0.114f, 0.042f, 1.500f), new Vector3(-0.115f, 0.059f, 1.650f), new Vector3(-0.112f, 0.097f, 1.800f), new Vector3(-0.103f, 0.192f, 2.100f), new Vector3(-0.094f, 0.279f, 2.400f), new Vector3(-0.084f, 0.320f, 2.700f), new Vector3(-0.073f, 0.370f, 3.000f), new Vector3(-0.063f, 0.437f, 3.300f), new Vector3(-0.052f, 0.499f, 3.600f), new Vector3(-0.042f, 0.539f, 3.900f), new Vector3(-0.031f, 0.600f, 4.200f), new Vector3(-0.021f, 0.673f, 4.500f), new Vector3(-0.011f, 0.699f, 4.800f), new Vector3(0.000f, 0.720f, 5.092f) },
        };
        public static readonly Vector3 GirNeckRoot = new Vector3(-0.000f, -0.270f, 0.223f);   // the model's neck_01 from the withers' top (body frame)

        public static Quaternion GirBodyTurn(int i)
        {
            Vector3 flat = NeckFoot(i) - Rump(i);
            flat.y = 0f;
            return Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        public static Quaternion GirNeckFrame(int i) => GirBodyTurn(i) * Quaternion.Euler(0f, GirNeckYaw[i], 0f);
        public static Vector3 GirBackPoint(int i, int k) => NeckFoot(i) + GirBodyTurn(i) * new Vector3(0f, GirBackLine[i][k].y, GirBackLine[i][k].x);
        public static Vector3 GirNeckPoint(int i, int k) => NeckFoot(i) + GirNeckFrame(i) * GirNeckLine[i][k];

        // The walked top `along` m from the withers (down): on the back (along < 0) or on the lowered neck.
        public static Vector3 GirTopAt(int i, float along)
        {
            if (along < 0f)
            {
                var b = GirBackLine[i];
                for (int k = 0; k + 1 < b.Length; k++)
                    if (along <= b[k + 1].x || k + 2 == b.Length)
                    {
                        float t = Mathf.InverseLerp(b[k].x, b[k + 1].x, along);
                        return Vector3.Lerp(GirBackPoint(i, k), GirBackPoint(i, k + 1), t);
                    }
            }
            var n = GirNeckLine[i];
            for (int k = 0; k + 1 < n.Length; k++)
                if (along <= n[k + 1].z || k + 2 == n.Length)
                {
                    float t = Mathf.InverseLerp(n[k].z, n[k + 1].z, along);
                    return Vector3.Lerp(GirNeckPoint(i, k), GirNeckPoint(i, k + 1), t);
                }
            return NeckFoot(i);
        }

        public static Vector3 NeckTip(int i) => GirNeckPoint(i, GirNeckLine[i].Length - 1);         // the walk line's end (down)
        public static float NeckLength(int i) => GirNeckLine[i][GirNeckLine[i].Length - 1].magnitude;

        public static float NeckAngle(int i, double t)
        {
            float u = (float)Mod(t - GirOff[i], GirCycle);
            if (u < GirDown) return 0f;
            u -= GirDown;
            if (u < GirRise) return NeckUpDeg[i] * Ease(u / GirRise);
            u -= GirRise;
            if (u < GirUp) return NeckUpDeg[i];
            u -= GirUp;
            return NeckUpDeg[i] * (1f - Ease(u / GirLower));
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
        // from the giraffes with its two claws; whoever a claw shuts round is shaken up and down by the neck and set down on
        // the sand before it (12-22 night, the user; thrown into the pond before that - CrabGrip.Hold), and left alone by
        // every crab for PinchAgain after.
        public const float CrabB = 23.5f, CrabW = 2.5f, CrabGap = 2f, CrabDepth = 1.2f, CrabH = 1.2f, CrabV = 1f, CrabSwing = 4.5f, CrabStop = .5f;
        public const float CrabR0 = 33.5f, RockIn = 38.5f, RockOut = 51f, BeachB0 = 20f, BeachB1 = 28f, CrabReach = 1.05f;
        public const float CrabCycle = 2f * (CrabSwing / CrabV + CrabStop);
        public const float PinchAgain = 2f;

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
        public const float SnapR = 4.5f, SnapTrack = .6f, SnapLock = .42f, LungeT = .22f, DragT = .55f, SnapRecover = 1.8f;
        public const float SnapHitR = 1.2f, SnapHigh = .6f, SnapClear = .5f, DragOut = 2.6f;
        // How far onto the deck a crocodile reaches: its ring stays between ReachNear and ReachFar in from its own edge.
        // 12-22, third pass (the coordinator after a real pawn's pictures: "무는 순간 턱 사이에 실제 몸이 있을 때만 물림 ...
        // 고리(예고)의 자리와 크기는 실제로 턱이 닿는 곳을 보여 주게"; SnapHitR / SnapHigh judged the ring, 1.2 m round, and
        // the jaws shut 0.5 m short of the body at its deep end): the ring is where the jaws shut - the hunt test's grip
        // point G (between the jaws, 0.45 m in front of the hinge; CrocHuntGrip) at the bite, CrocGripR round - and the bite
        // takes only the nearest one whose body is there: G within CrocGripR of their body across (a ragdoll pawn's chest
        // body, at the jaws' height standing; anything else's CrocChestOver over its feet), their feet no more than
        // CrocJawHalf over G and less than CrocPawnTall + CrocJawHalf under it (a jump of about 0.5 m clears it). Two bites,
        // the clips AN_Crocodile_Hunt_* (the stand-in ReachNear in) and AN_Crocodile_HuntDeep_* (ReachFar in: it climbs
        // further up and steps its hands further in), one or the other by how far in the one it hunts is (CrocDeep): its own edge's
        // 0.65 - 1.95 m is in reach, the other side's crocodile has the rest but the 0.65 m by either edge. The caught one
        // hangs from G (IMachineCarry, the PC that simulates them; their hips under it, brought there over CrocAlignT)
        // along the test's own arc into the water and is let go there at CrocLetGoH with G's speed - where and when the
        // throw before landed them.
        //
        // 12-23, the user: "악어 구간이 너무 쉽고". Counted (check/bridge_tune.py, six crossing): it bit 35 % of those who ran straight
        // over, 19 % of those who sprinted, 8 % of those who watched the ring. Why: the 0.65 m by either rail was in nobody's reach,
        // its spot stood still 0.67 s before its jaws shut, and it never met a sprinter in time. Now: it bites anywhere from
        // ReachNear to ReachFar in from its edge, where they are (the clip nearer to that, its whole body that much further
        // out or in: CrocOut); its spot goes on with them for the first CrocFollowT of its rearing, at most CrocAimShift, and
        // only then stands and turns red, CrocWarnT before its jaws shut - time to stop, sprint on, step aside or jump; it
        // looks out for them CrocWatch before the bridge and swims to them sooner. Six crossing it now bites 59 % running,
        // 42 % sprinting, 43 % who stop once, 16 % who all watch the ring; still only a body between its jaws (CrocGripR).
        public const float ReachNear = .65f, ReachFar = 1.6f;
        // the two clips' own bites (metres in from the edge) and where one goes over to the other
        public const float CrocShallowIn = 1f, CrocDeepIn = 1.6f, CrocClipAt = 1.1f;
        public const float CrocFollowT = .1f, CrocWarnT = SnapLock + LungeT - CrocFollowT;
        public const float CrocGripR = .35f, CrocJawHalf = .12f, CrocChestOver = .33f, CrocPawnTall = .8f, CrocAlignT = .2f, CrocTurnHeldT = .5f;
        public const float CrocBiteH = CrocLockH + SnapLock + LungeT;

        // How far in from its edge it bites for someone at p: where they are, within its reach (12-23; before, one of two lines).
        // The clip is the shallow bite's (0) or the deep one's (1), never between (12-22, 4th pass: the two clips' arms are
        // up to 179 deg apart as they push back); once it rears its clip stays (CrocKeep). CrocOut: how much further out
        // than its clip's own the whole body bites.
        public static float CrocDeep(Vector3 p, float side) => Mathf.Clamp(CrocDepth(p, side), ReachNear, ReachFar);
        public static float CrocClip(float deep) => deep >= CrocClipAt ? 1f : 0f;
        public static float CrocOut(float deep) => (deep >= CrocClipAt ? CrocDeepIn : CrocShallowIn) - deep;
        public static float CrocRingY(float deep, float side) => side * (BridgeW * .5f - deep);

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

        // 12-22, the user's video review ("코끼리랑 악어는 타겟을 표작한 뒤 그에따른 움직임 떄문에 부자연스러워 보여 ... 끝난 후도
        // 자연스럽게 ... 중간에 튀는 부분 전부 자연스럽게 다듬어 프레임별로"): one body from its loop to the bite and back
        // (BridgeCrocodile). Off its loop it swims as a swimmer does: its shoulders (CrocShoulder ahead of its root) go only
        // the way it faces, at most CrocSwimMax hunting and CrocReturnMax going home, speeding up at most CrocAccel and
        // slowing at most CrocBrake; it turns at most CrocTurnMax swimming and CrocTurnStill nearly still (a crocodile
        // pivots on its shoulders, its tail sweeping round), its turn changing at most CrocTurnAccel; it keeps CrocPlanKeep
        // off the deck's edge but for its last metre in. Track lasts SnapTrack at least and CrocTrackMax at most (else it
        // gives up and swims home); its ring stays within CrocReach - CrocReachPast past its stretch's ends and where the
        // water is (CrocDrop's ends). No two hunt one pawn, and none hunts within CrocApart of another's ring on its side.
        // 12-22, second pass (the steering above never settled: in Play every track was given up): Track's swim is planned
        // once - the shortest turn, straight and turn (CrocPlanR) to CrocApproach before the Lock's shoulders, then straight
        // in - and followed; planned again when it strays or the ring moves on. Its turns no faster than CrocArcV, its
        // shoulders CrocPlanKeep off the deck's edge but for the last metre. It hunts only when it can be at its Lock within
        // CrocTrackGo; else it swims on round its loop and looks again (a crocodile waits for its moment).
        // Home: it swims to the soonest point of its loop (CrocJoinMin .. CrocJoinMax ahead) it can be at by the time the
        // clock is there, on a line planned as Track's (CrocReturnV on its straights), and the last gap fades over
        // CrocMergeT.
        public const float CrocShoulder = .9f, CrocSwimMax = 3.8f, CrocReturnMax = 2.2f, CrocReturnV = 1.4f, CrocAccel = 3f, CrocBrake = 3f;
        public const float CrocTurnMax = 110f, CrocTurnStill = 70f, CrocTurnAccel = 360f;
        public const float CrocTrackMax = 4f, CrocReachPast = 1.2f, CrocApart = 2.5f;
        public const float CrocPlanR = .6f, CrocArcV = 1f, CrocApproach = .4f, CrocPlanKeep = .9f, CrocTrackGo = 3.2f;
        // CrocJoinR: the turns of its swim home, wider than a hunt's (no hurry; at 1 m/s 64 deg/s, well inside its
        // turn, where a hunt's 0.6 m made it slow to a crawl to keep to the line as it came off the hunt test's path)
        public const float CrocJoinMin = 1f, CrocJoinMax = 10f, CrocMergeT = .8f, CrocJoinR = .9f;
        // 12-22, third pass (counted against the rule before 12-22: hunting only someone it could be at the Lock by within
        // CrocTrackGo, it reared at nobody running across - 0 rears a crossing, 3.3 before): it watches everyone on the
        // deck or coming onto it (CrocWatch before an end, heading in) and how fast they go along it (eased over
        // CrocPaceT). Someone going (faster than CrocStill) it meets: the first spot of its reach ahead of them
        // (CrocAimNear on, then CrocAimStep apart, CrocAimTries at most) it can be at the Lock by when they get there,
        // at most CrocAimMax ahead (and CrocAimLate late); its swim there slowed to arrive with them (CrocAimPace times
        // the even pace, no slower than CrocAimSlow). It rears as they come within CrocAimEarly of the spot (standing,
        // within a metre), or after waiting CrocHold; more than CrocAimMiss off, it gives up. Someone standing: as before.
        // Track lasts CrocAimTrack at most; swimming home it may hunt again after CrocHomeSettle. Each turn it swims at
        // least as fast as a CrocPlanR circle takes (no turning on the spot). (12-22, fifth pass: CrocAimLate .2 before - it
        // reared up to .2 s late, someone running then .5 m past its spot, its jaws behind them.)
        public const float CrocWatch = 8f, CrocPaceT = .2f, CrocStill = .5f, CrocAimNear = .3f, CrocAimStep = .4f, CrocAimMax = 5f;
        public const float CrocAimLate = .3f, CrocAimPace = 1.6f, CrocAimSlow = .5f, CrocAimEarly = .1f, CrocHold = 1f, CrocAimMiss = 2.5f;
        // (12-22, 5th pass; 12-23 all the first CrocFollowT of its rearing) its spot goes on to where they will be as its jaws
        // shut, at most CrocAimShift either way, its ring sliding there; so it may be up to CrocAimLate late.
        // More than CrocAimPast past it, it does not rear: it chooses again, or gives up.
        public const float CrocAimShift = .7f, CrocAimPast = 1f;
        // (12-22, third pass: the bite only between the jaws) it rears CrocLead s before someone going gets to its spot -
        // the jaws shut on them there, not a step behind (0: as they get there, the Track before); someone standing it
        // rears at only within CrocStillNear of its spot (further, it chooses again); it hunts only someone its jaws
        // reach across (CrocCanReach: the ring's ReachNear .. ReachFar in from its edge, CrocGripR either side), the far
        // strip is the crocodile across's and the strip by its own edge nobody's.
        public const float CrocLead = CrocBiteH - CrocLockH, CrocStillNear = .3f, CrocReachSlack = .2f;
        public static float CrocDepth(Vector3 p, float side) => BridgeW * .5f - BridgeLocal(p).y * side;
        public static bool CrocCanReach(Vector3 p, float side, float slack)
        {
            float d = CrocDepth(p, side);
            return d >= ReachNear - CrocGripR - slack && d <= ReachFar + CrocGripR + slack;
        }
        public const float CrocAimTrack = 6f, CrocHomeSettle = .5f;
        // (12-22, 5th pass) it leaves its loop only while its shoulders go the way it faces: on the loop its root is led
        // round the turns (its shoulders swing out at 1.1 m/s), off it its shoulders lead, so a hunt begun on a turn - or
        // with the gap it joined its loop with still closing - kicked it sideways in one step (0.98 m/s, on the online
        // clock). Up to CrocHandSlip m/s it may; else it lets go of its loop first, its shoulders' swing (CrocSlipBrake)
        // and its turn dying down as it swims ahead, about 0.2 s, then looks again and hunts. (It first swam on until its
        // loop ran straight: 30 .. 40 % of the time, up to 2.6 s, it could not hunt anyone.)
        public const float CrocHandSlip = .2f, CrocSlipBrake = 5f;
        public const int CrocAimTries = 16;

        // Someone at p (the section's frame) going `pace` m/s along the bridge is watched by the crocodiles: on its deck,
        // or within CrocWatch before an end, on the deck's line, heading onto it.
        public static bool CrocWatched(Vector3 p, float pace)
        {
            if (OnBridge(p)) return true;
            var b = BridgeLocal(p);
            if (Mathf.Abs(b.y) > BridgeW * .5f + .4f || p.y < L2 - .5f || p.y > L2 + 2.5f) return false;
            return b.x > -CrocWatch && b.x <= .4f && pace > CrocStill || b.x >= BridgeLen - .4f && b.x < BridgeLen + CrocWatch && pace < -CrocStill;
        }

        // Where crocodile k may put its ring and rear (metres along the bridge).
        public static void CrocReach(int k, out float lo, out float hi)
        {
            CrocStretch(k, out float a0, out float a1);
            float end = CrocSide(k) > 0f ? 3.4f : 1f;
            lo = Mathf.Max(a0 - CrocReachPast, end);
            hi = Mathf.Min(a1 + CrocReachPast, BridgeLen - end);
        }

        // The hunt test's own root path (rm_dump_hunt_path.py: ArtSource/PawnRush/RoyalMenagerieModels/animals/crocodile/
        // hunt_path.json, miss_path.json), 30 frames a second from the test's Track: x off the deck's edge on its side, y
        // along the bridge back against `ahead`, z over the water, its yaw (degrees: 0 facing ahead, -90 turned to the deck;
        // its pitch and roll are in the clip). The device runs it from CrocLockH (the test's Lock: stopped, turned to the
        // deck, its root 1.85 m off the edge) to its end while the model plays AN_Crocodile_Hunt_R / _L (_Miss when nobody
        // was in the ring at the bite) at the same time: the clip and its root never part. The two are one up to the bite.
        public const float CrocPathFps = 30f, CrocLockH = .63f, CrocLockFit = .35f;
        public static float CrocPathEnd(bool miss) => ((miss ? CrocMissPath : CrocHuntPath).Length / 4 - 1) / CrocPathFps;

        // A crocodile on `side`, h s into the test's hunt (its spot `along` the bridge, ahead = BridgeHeading * pathDir), biting
        // `deep` m in and `aim` m on along the bridge from its spot: its root (y its height) and its yaw. From the Lock to the
        // bite it leans over to that bite (CrocLean: 12-23) - its body turned up to CrocAimTurn toward it and the rest of the way
        // carried over, so it strikes aslant and does not slide sideways - and comes back onto the test's own way over
        // CrocLeanBack once it has them.
        public static Vector3 CrocPathPose(bool miss, float h, float along, float pathDir, float side, out float yaw) =>
            CrocPathPose(miss, CrocShallowIn, h, along, 0f, pathDir, side, out yaw);

        public static Vector3 CrocPathPose(bool miss, float deep, float h, float along, float aim, float pathDir, float side, out float yaw)
        {
            Vector4 r = PathSample(miss ? CrocMissPath : CrocHuntPath, miss ? CrocMissDeepPath : CrocHuntDeepPath, 4, CrocClip(deep), h);
            Vector2 at = CrocLean(deep, h, aim * pathDir, new Vector2(r.x, r.y), out float turn);
            float a = along - pathDir * at.y, w = (r.w + turn) * Mathf.Deg2Rad;
            Vector3 p = BridgeAt(a, side * (BridgeW * .5f + at.x));
            p.y = PoolWater + r.z;
            yaw = YawOf(Mathf.Cos(w) * pathDir * BridgeHeading(a) + Mathf.Sin(w) * side * BridgeSide(a));
            return p;
        }

        // Where the leaning puts its root (the test's frame: x off the edge, y back along the bridge) and how far it turns it
        // (degrees, + from the deck toward ahead): the grip point at the bite CrocOut further out and `on` m further ahead.
        public const float CrocAimTurn = 20f, CrocAimTurnShare = .65f, CrocLeanBack = 1.1f;
        static Vector2 CrocLean(float deep, float h, float on, Vector2 root, out float turn)
        {
            float k = h <= CrocBiteH ? Ease((h - CrocLockH) / (CrocBiteH - CrocLockH)) : 1f - Ease((h - CrocBiteH) / CrocLeanBack);
            turn = 0f;
            if (k <= 0f) return root;
            float clip = CrocClip(deep);
            Vector4 r = PathSample(CrocHuntPath, CrocHuntDeepPath, 4, clip, CrocBiteH), g = PathSample(CrocHuntGrip, CrocHuntDeepGrip, 3, clip, CrocBiteH);
            Vector2 arm = new Vector2(g.x - r.x, g.y - r.y);
            float most = Mathf.Sin(CrocAimTurn * Mathf.Deg2Rad);
            turn = k * Mathf.Asin(Mathf.Clamp(CrocAimTurnShare * on / arm.magnitude, -most, most)) * Mathf.Rad2Deg;
            return root + arm - Turned(arm, turn) + k * new Vector2(CrocOut(deep), -on);
        }

        static Vector2 Turned(Vector2 v, float degrees)
        {
            float c = Mathf.Cos(degrees * Mathf.Deg2Rad), s = Mathf.Sin(degrees * Mathf.Deg2Rad);
            return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
        }

        // A point q of the hunt test's frame (x off the deck's edge, y back along the bridge, z over the water) where the
        // model puts it h s into the hunt (the section's frame): carried with its root, as the clip's bones are.
        public static Vector3 CrocTestPoint(float deep, float h, Vector3 q, float along, float aim, float pathDir, float side)
        {
            Vector4 r = PathSample(CrocHuntPath, CrocHuntDeepPath, 4, CrocClip(deep), h);
            Vector2 at = CrocLean(deep, h, aim * pathDir, new Vector2(r.x, r.y), out float turn), d = Turned(new Vector2(q.x - r.x, q.y - r.y), turn);
            float a = along - pathDir * at.y;
            Vector3 p = BridgeAt(a, side * (BridgeW * .5f + at.x)) + side * BridgeSide(a) * d.x - pathDir * BridgeHeading(a) * d.y;
            p.y = PoolWater + q.z;
            return p;
        }

        // The jaws' grip point G h s into the hunt (the section's frame).
        public static Vector3 CrocGripAt(float deep, float h, float along, float aim, float pathDir, float side)
        {
            Vector4 g = PathSample(CrocHuntGrip, CrocHuntDeepGrip, 3, CrocClip(deep), h);
            return CrocTestPoint(deep, h, g, along, aim, pathDir, side);
        }

        // Its pitch (x: nose up) and its roll (y: over to its left with the deck on its right) h s into a hunt that caught
        // someone, in degrees (the clip's own; three whole turns in the water: the death roll).
        public static Vector2 CrocTurnAt(float h) => PathSample(CrocCatchTurn, CrocCatchTurn, 2, 0f, h);

        // A natural cubic spline through the frames (k numbers each): its speed and its acceleration change smoothly between
        // them as well (a straight line from one to the next would change its speed at every frame, 30 times a second; the
        // Catmull-Rom before 12-22's fifth pass its acceleration - at the yank after the bite up to 154 m/s2 drawn 240 times
        // a second, 114 at 60; now 116 and 106, under 3 mm off it); the shallow table and the deep one's blended `deep`.
        static Vector4 PathSample(float[] shallow, float[] deepOne, int k, float deep, float h)
        {
            Vector4 r = default;
            var fit = FitPath(shallow, k);
            for (int c = 0; c < k; c++) r[c] = PathAt(fit.at, fit.bend, k, h, c);
            if (deep <= 0f) return r;
            Vector4 d = default;
            fit = FitPath(deepOne, k);
            for (int c = 0; c < k; c++) d[c] = PathAt(fit.at, fit.bend, k, h, c);
            return Vector4.LerpUnclamped(r, d, Mathf.Min(deep, 1f));
        }

        // The root's tables smoothed a little (12-22, 5th pass: the frames' own jitter made 120 m/s2 at the deep bite's
        // frame 32, 98 at most now, no frame moved over 8 mm) and the spline's second differences, worked out once: a
        // smoothing spline (Reinsch, CrocPathSmooth its weight). The miss's is the hunt's up to where the two part - the
        // device goes over from one to the other there - and eases back onto its own over CrocPathEase frames.
        const double CrocPathSmooth = .05;
        const int CrocPathEase = 8;
        static readonly System.Collections.Generic.Dictionary<float[], (float[] at, float[] bend)> pathFits = new System.Collections.Generic.Dictionary<float[], (float[], float[])>();

        static (float[] at, float[] bend) FitPath(float[] t, int k)
        {
            if (pathFits.TryGetValue(t, out var fit)) return fit;
            bool root = t == CrocHuntPath || t == CrocHuntDeepPath || t == CrocMissPath || t == CrocMissDeepPath;
            var at = root ? Smoothed(t, k) : t;
            var with = t == CrocMissPath ? CrocHuntPath : t == CrocMissDeepPath ? CrocHuntDeepPath : null;
            if (with != null)
            {
                var hunt = FitPath(with, k).at;
                int same = 0;
                while ((same + 1) * k <= t.Length && (same + 1) * k <= with.Length && SameFrame(t, with, k, same)) same++;
                for (int c = 0; c < k && same > 0; c++)
                {
                    float off = hunt[(same - 1) * k + c] - at[(same - 1) * k + c];
                    for (int i = 0; i * k < at.Length; i++)
                        at[i * k + c] = i < same ? hunt[i * k + c] : at[i * k + c] + off * (1f - Ease((i - same + 1) / (float)CrocPathEase));
                }
            }
            return pathFits[t] = (at, PathBend(at, k));
        }

        static bool SameFrame(float[] a, float[] b, int k, int i)
        {
            for (int c = 0; c < k; c++)
                if (a[i * k + c] != b[i * k + c]) return false;
            return true;
        }

        static float[] Smoothed(float[] t, int k)
        {
            int n = t.Length / k, m = n - 2;
            var to = new float[t.Length];
            var piv = new double[m];
            var u1 = new double[m];
            var u2 = new double[m];
            var x = new double[n + 2];        // the second differences, 0 at both ends (x[i + 1] the inner frame i's)
            for (int i = 0; i < m; i++)
            {
                piv[i] = 2.0 / 3.0 + 6.0 * CrocPathSmooth - (i > 0 ? piv[i - 1] * u1[i - 1] * u1[i - 1] : 0.0) - (i > 1 ? piv[i - 2] * u2[i - 2] * u2[i - 2] : 0.0);
                u1[i] = (1.0 / 6.0 - 4.0 * CrocPathSmooth - (i > 0 ? piv[i - 1] * u1[i - 1] * u2[i - 1] : 0.0)) / piv[i];
                u2[i] = CrocPathSmooth / piv[i];
            }
            for (int c = 0; c < k; c++)
            {
                for (int i = 0; i < m; i++)
                    x[i + 1] = (double)t[(i + 2) * k + c] - 2.0 * t[(i + 1) * k + c] + t[i * k + c] - (i > 0 ? u1[i - 1] * x[i] : 0.0) - (i > 1 ? u2[i - 2] * x[i - 1] : 0.0);
                x[n - 1] = 0.0;
                x[n] = 0.0;
                for (int i = m - 1; i >= 0; i--)
                    x[i + 1] = x[i + 1] / piv[i] - u1[i] * x[i + 2] - (i + 3 < n ? u2[i] * x[i + 3] : 0.0);
                for (int i = 0; i < n; i++)
                    to[i * k + c] = (float)(t[i * k + c] - CrocPathSmooth * ((i > 0 ? x[i - 1] : 0.0) - 2.0 * x[i] + (i < n - 1 ? x[i + 1] : 0.0)));
            }
            return to;
        }

        // The spline's second differences at a table's frames (0 at its ends).
        static float[] PathBend(float[] t, int k)
        {
            int n = t.Length / k;
            var m = new float[t.Length];
            var up = new double[n];
            var rest = new double[n];
            for (int c = 0; c < k; c++)
            {
                for (int i = 1; i < n - 1; i++)
                {
                    double by = 4.0 - up[i - 1];
                    up[i] = 1.0 / by;
                    rest[i] = (6.0 * ((double)t[(i + 1) * k + c] - 2.0 * t[i * k + c] + t[(i - 1) * k + c]) - rest[i - 1]) / by;
                }
                double next = 0.0;
                for (int i = n - 2; i > 0; i--)
                {
                    next = rest[i] - up[i] * next;
                    m[i * k + c] = (float)next;
                }
            }
            return m;
        }

        static float PathAt(float[] t, float[] bend, int k, float h, int c)
        {
            int n = t.Length / k;
            float f = Mathf.Clamp(h * CrocPathFps, 0f, n - 1);
            int i = Mathf.Min((int)f, n - 2);
            float s = f - i, r = 1f - s;
            int a = i * k + c, b = a + k;
            return r * t[a] + s * t[b] + ((r * r * r - r) * bend[a] + (s * s * s - s) * bend[b]) / 6f;
        }

        // At the bite (frame 38, rm_dump_hunt_path.py) the head bone's two ends, its base and the snout (the test's frame;
        // [0] the shallow bite's, [1] the deep one's): a check holds the model's head to them.
        public static readonly Vector3[] CrocBiteHead = { new Vector3(-0.4678f, 0.0871f, 1.4401f), new Vector3(-1.0650f, 0.0871f, 1.3793f) };
        public static readonly Vector3[] CrocBiteSnout = { new Vector3(-1.0896f, 0.0871f, 1.5173f), new Vector3(-1.6807f, 0.0871f, 1.4957f) };

        // (its tables: RoyalMenagerieTimes.CrocodileCatch.cs)

        // ------------------------------------------------------------------ ⑥ the orangutans: "which hand?" (ㄱ)

        // Four orangutans, one at the outer end of each step of the stepped chess table (the plate 8.8 and rows 9.9, 11.0,
        // 12.1). 12-22, the user ("평소에 가만히 있는게 아니라 제자리에서 다리 손 몸 웃기게 움직이면서 타겟 구역까지 다가갈 때
        // 자연스러운 움직임으로 ... 타겟 구역까지 가면 오랑우탄이 가까이 가면서 올려주고 다시 되돌아가 갈때도 웃기게 되돌아가게"):
        // it plays about at home; before it two squares lie on its step, one behind the other. Whoever stands in one makes it
        // come on its knuckles, slide its open right hand in under them, lift them to its chin for a look and swing them over -
        // from the right square a step up (the fourth onto the observatory), from the wrong one a step down (the first: along
        // the plate). Both leave the step straight up: which one it is shows after 1.25 s. Then it goes home, making fun of it.
        // Which is right: the round's seed (OrangutanHands). Once it has set someone down only its right square is left.
        // The moves are baked clips made from the same numbers (ArtSource/PawnRush/RoyalMenagerieModels/animals/orangutan/
        // rm_orang_moves.py, rm_orang_acts.py: change them there too): the hand's skin lies under this floor wherever it is.
        public const int Orangs = 4;
        public static readonly float[] StepB0 = { -4f, -12f, -16.5f, -21f };
        public static readonly float[] StepB1 = { -12f, -16.5f, -21f, -25.5f };
        public static readonly float[] StepY = { L2, L2 + 1.1f, L2 + 2.2f, L2 + 3.3f };
        // Its lane, along a radius: the step's middle, OrangEdge degrees from the next one up. The fourth's is a quarter of a degree
        // on: it sets them down 0.8 m in from the rim of the observatory's round base, and its thumb still passes by that. It lives
        // at HomeR, stands at StandR to lift from the nearer square, OrangGap further in for the farther one; a square's middle is
        // OrangNear ahead of where it stands for it.
        public static readonly float[] LaneB = { -9.75f, -14.25f, -18.75f, -23.5f };
        public const float OrangEdge = 2.25f;
        public const float HomeR = 50.9f, StandR = 48.3f, OrangNear = 4.2f, OrangGap = 1.7f;
        public const float Palm = 1.4f, HandRim = .9f, HandLip = .02f;   // the floor carried, its rims, how far it lies under the step's
        public static readonly Vector3 Observatory = new Vector3(-24.6f, L3, 90.48f);
        public const float ObsBaseR = 6.5f, ObsDeckR = 5f, ObsTop = 22f;
        public static readonly Vector3 Exit = new Vector3(-24.6f, L3, 102.5f);

        public static Quaternion OrangTurn(int o) => Quaternion.Euler(0f, YawIn(LaneB[o]), 0f);
        // A point by orangutan o's lane: right (toward the next step up), ahead (to the cage's middle) and up of where it stands to lift.
        public static Vector3 ByOrang(int o, float right, float ahead, float up) =>
            P(LaneB[o], StandR, StepY[o]) + OrangTurn(o) * new Vector3(right, up, ahead);
        // where a leg of its starts: 0 home, 1 its stand for the nearer square, 2 for the farther (metres ahead of home)
        public static float OrangAt(int place) => place == 0 ? 0f : HomeR - StandR + (place == 2 ? OrangGap : 0f);
        // square 1 is the nearer to it, square 0 the farther: 1.7 m on, toward the cage's middle
        public static Vector3 PalmHome(int o, int square) => ByOrang(o, 0f, OrangNear + (square == 0 ? OrangGap : 0f), 0f);

        // Which way a hand takes them: a step up, a step down, or (the first one's wrong square) along the plate.
        public enum OrangWay { Up, Down, Flat }

        // Its moves: AN_Orangutan_<name>, each with its length. The first row standing where it is, the second lying down or
        // turned away (only with nobody near); then coming (1 the nearer square, 0 the farther), carrying, an empty hand, going home.
        public enum OrangMove
        {
            Rest, Drum, Disco, Hula, Nose, Peek, Scratch, Hey,
            Sit, Roll, Bum,
            Come1, Come0, Fwd, Dip,
            Up1, Up0, Down1, Down0, Flat1, Flat0,
            Miss1, Miss0,
            BackWave, BackMoon, BackTurn, BackLaugh,
        }

        public static readonly float[] OrangFor =
        {
            3f, 4.1f, 5.5f, 5.4f, 5f, 5f, 4.2f, 3.4f,
            5f, 6.2f, 5.7f,
            1.45f, 2.2f, 1.25f, .75f,
            4.6f, 4.6f, 4.8f, 4.8f, 4.5f, 4.5f,
            3f, 3f,
            3.1f, 3.6f, 4.65f, 3.7f,
        };

        // Where a move starts (OrangAt's places). The acts on its feet are also played by its squares (1).
        public static int OrangFrom(OrangMove m) =>
            m < OrangMove.Fwd ? 0 : m == OrangMove.Up0 || m == OrangMove.Down0 || m == OrangMove.Flat0 || m == OrangMove.Miss0 ? 2 : 1;

        // An act left off u seconds in: -1 it may set off from there; else how far in it goes on, to get up (0: not just now, it goes on
        // as it is). Picked by measuring every tenth of a second of the three lying ones (animals/orangutan/check/orang_over.py).
        public static float OrangRise(OrangMove m, float u)
        {
            switch (m)
            {
                case OrangMove.Sit: return u < .35f || u >= 4.45f ? -1f : u < .55f ? 3.96f : u < 3.45f ? 3.54f : 0f;
                case OrangMove.Roll: return u < .35f || u >= 5.65f ? -1f : u < .85f ? 4.48f : u < 4.25f ? 4.36f : 0f;
                case OrangMove.Bum: return u < .3f || u >= 5.25f ? -1f : u < .5f ? 5.1f : u < .8f ? 0f : u < 3.45f ? 3.55f : 0f;
                default: return -1f;
            }
        }

        // How far into coming its left (0) and right (1) hand is first put down: Come1, Come0, Fwd, Dip.
        static readonly float[] orangLands = { .56f, .60f, .54f, .58f, .48f, .52f, .52f, .69f };
        public static float OrangLands(OrangMove m, int side) =>
            m >= OrangMove.Come1 && m <= OrangMove.Dip ? orangLands[2 * (m - OrangMove.Come1) + side] : 0f;

        // A value over time through keys (time, value, ...): a monotone cubic - no overshoot, still at its peaks and ends, held
        // outside (rm_orang_rig.Track; two keys: a smoothstep).
        sealed class Keys
        {
            readonly float[] t, v, m;

            public Keys(params float[] q)
            {
                int n = q.Length / 2;
                t = new float[n]; v = new float[n]; m = new float[n];
                for (int i = 0; i < n; i++) { t[i] = q[2 * i]; v[i] = q[2 * i + 1]; }
                for (int i = 1; i < n - 1; i++)
                {
                    float h0 = t[i] - t[i - 1], h1 = t[i + 1] - t[i], a = (v[i] - v[i - 1]) / h0, b = (v[i + 1] - v[i]) / h1;
                    if (a * b <= 0f) continue;
                    float w1 = 2f * h1 + h0, w2 = h1 + 2f * h0;
                    m[i] = (w1 + w2) / (w1 / a + w2 / b);
                }
            }

            public float At(float x)
            {
                int n = t.Length;
                if (x <= t[0]) return v[0];
                if (x >= t[n - 1]) return v[n - 1];
                int j = 0;
                while (j < n - 2 && t[j + 1] <= x) j++;
                float h = t[j + 1] - t[j], s = (x - t[j]) / h, q = 1f - s;
                return (1f + 2f * s) * q * q * v[j] + s * q * q * h * m[j] + s * s * (3f - 2f * s) * v[j + 1] - s * s * q * h * m[j + 1];
            }
        }

        // The carried floor's middle seconds after the hand starts in, by the lane from where it stands (ByOrang), and its turn to
        // the right: [way] right, [way][square] ahead, [way] up, [way] turn. From the farther square it walks back OrangGap meanwhile.
        public const float StepUp = 1.1f;            // a riser
        const float HandFree = .7f;                  // the floor over the step it is set down on (the hand's own thickness)
        static readonly Keys[] handRight =
        {
            new Keys(1.25f, 0f, 2.7f, 2.55f), new Keys(1.25f, 0f, 2.6f, -2.95f, 3.08f, -3.4f), new Keys(1.25f, 0f, 2.8f, -3.4f),
        };
        // (12-23: set down further ahead, .45 up and .65 down - the hand goes by before the next orangutan, not through its chest)
        static readonly Keys[][] handAhead =
        {
            new[] { new Keys(.25f, OrangNear + OrangGap, 1.45f, 2.7f + .45f * OrangGap, 2.7f, 3.5f), new Keys(.25f, OrangNear, 1.45f, 2.7f, 2.7f, 3.5f) },
            new[] { new Keys(.25f, OrangNear + OrangGap, 1.45f, 2.7f + .45f * OrangGap, 3.08f, 2.7f), new Keys(.25f, OrangNear, 1.45f, 2.7f, 3.08f, 2.7f) },
            new[] { new Keys(.25f, OrangNear + OrangGap, 1.45f, 2.7f + .45f * OrangGap, 2.8f, 2.2f), new Keys(.25f, OrangNear, 1.45f, 2.7f, 2.8f, 2.2f) },
        };
        static readonly Keys[] handUp =
        {
            new Keys(.07f, 0f, .17f, .15f, .27f, .36f, .4f, .58f, 1.1f, 1.86f, 1.45f, 2.3f, 1.7f, 2.3f, 2.7f, StepUp + HandFree, 3f, StepUp + HandFree - .06f),
            new Keys(.07f, 0f, .17f, .15f, .27f, .36f, .4f, .58f, 1.1f, 1.86f, 1.45f, 2.3f, 1.62f, 2.3f, 2.2f, 1.66f, 2.7f, .62f, 3f, 0f, 3.12f, -.1f),   // by its step's edge, its fingers hanging down to the lower one
            new Keys(.07f, 0f, .17f, .15f, .27f, .36f, .4f, .58f, 1.1f, 1.86f, 1.45f, 2.3f, 1.7f, 2.3f, 2.8f, HandFree, 3.1f, HandFree - .06f),
        };
        static readonly Keys[] handTurn = { new Keys(1.25f, 0f, 2.7f, 38f), new Keys(1.25f, 0f, 3f, -66f), new Keys(1.25f, 0f, 2.75f, -64f) };

        // Its hand goes out from under them (the rims with it); their floor goes; the whole of it, back on its fists.
        public static float HandOut(OrangWay w) => w == OrangWay.Up ? 2.68f : w == OrangWay.Down ? 3.08f : 2.78f;
        public static float HandOpen(OrangWay w) => w == OrangWay.Up ? 2.98f : w == OrangWay.Down ? 3.36f : 3.08f;
        public static float HandTrip(OrangWay w) => w == OrangWay.Up ? 4.6f : w == OrangWay.Down ? 4.8f : 4.5f;
        public static OrangMove HandMove(OrangWay w, int square) =>
            (w == OrangWay.Up ? OrangMove.Up1 : w == OrangWay.Down ? OrangMove.Down1 : OrangMove.Flat1) + (square == 0 ? 1 : 0);

        // The floor's middle u seconds into a carry (right, up, ahead of where it stands to lift) and its turn (degrees to the
        // right). At rest and until it lifts it lies HandLip under the step's own floor.
        public static Vector3 HandAt(OrangWay w, int square, float u, out float turn)
        {
            int k = (int)w;
            turn = handTurn[k].At(u);
            return new Vector3(handRight[k].At(u), handUp[k].At(u) - HandLip * (1f - Ease((u - .07f) / .1f)), handAhead[k][square].At(u));
        }

        // Where whoever it carries drops off its fingers, on the floor there.
        public static Vector3 SetDownAt(int o, OrangWay w, int square)
        {
            Vector3 p = HandAt(w, square, HandOpen(w), out _);
            return ByOrang(o, p.x, p.z, w == OrangWay.Up ? StepUp : w == OrangWay.Down ? -StepUp : 0f);
        }

        public static OrangWay WayOf(int o, bool right) => right ? OrangWay.Up : o == 0 ? OrangWay.Flat : OrangWay.Down;
        public static Vector3 RightDrop(int o) => SetDownAt(o, OrangWay.Up, 1);
        public static Vector3 WrongDrop(int o) => SetDownAt(o, WayOf(o, false), 1);

        // How far ahead of where a move starts its feet have it u seconds in (the clips' own root tracks): its body's way.
        static readonly Keys come1 = new Keys(0f, 0f, .4f, .5f, .651f, 1.508f, .902f, 2.34f, 1.23f, 2.62f, 1.45f, 2.6f),
                             come0 = new Keys(0f, 0f, .361f, .473f, .588f, 1.247f, .815f, 1.935f, 1.201f, 2.623f, 1.428f, 3.397f, 1.655f, 4.085f, 1.98f, 4.32f, 2.2f, 4.3f),
                             fwd = new Keys(0f, 0f, .314f, .374f, .511f, .986f, .708f, 1.53f, 1.03f, 1.72f, 1.25f, 1.7f),
                             carryBack = new Keys(.75f, 0f, 2.35f, -OrangGap), missBack = new Keys(.55f, 0f, 2.45f, -OrangGap),
                             waveBack = new Keys(.26f, 0f, .64f, -.52f, 1.02f, -1.04f, 1.4f, -1.56f, 1.78f, -2.08f, 2.16f, -2.6f),
                             moonBack = new Keys(.46f, 0f, .98f, -.65f, 1.5f, -1.3f, 2.02f, -1.95f, 2.54f, -2.6f),
                             turnBack = new Keys(.06f, 0f, 1.26f, -.2f, 2.82f, -2.4f, 4.08f, -2.6f),
                             laughBack = new Keys(.62f, 0f, 1.036f, -.52f, 1.452f, -1.04f, 1.868f, -1.56f, 2.284f, -2.08f, 2.7f, -2.6f);

        public static float OrangAhead(OrangMove m, float u)
        {
            switch (m)
            {
                case OrangMove.Come1: return come1.At(u);
                case OrangMove.Come0: return come0.At(u);
                case OrangMove.Fwd: return fwd.At(u);
                case OrangMove.Up0: case OrangMove.Down0: case OrangMove.Flat0: return carryBack.At(u);
                case OrangMove.Miss0: return missBack.At(u);
                case OrangMove.BackWave: return waveBack.At(u);
                case OrangMove.BackMoon: return moonBack.At(u);
                case OrangMove.BackTurn: return turnBack.At(u);
                case OrangMove.BackLaugh: return laughBack.At(u);
                default: return 0f;
            }
        }

        // What it plays at home while nobody comes: a pure function of the clock, so every PC sees the same. Round after round of
        // all ten acts, each round in an order of its own, a moment on its fists after the 2nd, 5th, 7th and 10th; every one of the
        // four at another place in it.
        const int OrangActs = 10;
        static readonly OrangMove[] orangActs =
        {
            OrangMove.Drum, OrangMove.Disco, OrangMove.Hula, OrangMove.Nose, OrangMove.Peek, OrangMove.Scratch, OrangMove.Hey,
            OrangMove.Sit, OrangMove.Roll, OrangMove.Bum,
        };
        static readonly int[] orangOrder = new int[OrangActs], orangBefore = new int[OrangActs];
        static bool RestAfter(int k) => k == 1 || k == 4 || k == 6 || k == 9;

        static void OrangRound(int o, long round, int[] order)
        {
            for (int i = 0; i < OrangActs; i++) order[i] = i;
            for (int i = OrangActs - 1; i > 0; i--)
            {
                int j = Math.Min(i, (int)(MenagerieHash.Hash01(1121, 6, o, round, i) * (i + 1)));
                (order[i], order[j]) = (order[j], order[i]);
            }
        }

        // The act at clock time t: which, and when it began.
        public static OrangMove OrangPlays(int o, double t, out double since)
        {
            double whole = 0.0;
            foreach (var m in orangActs) whole += OrangFor[(int)m];
            whole += 4 * OrangFor[(int)OrangMove.Rest];
            double at = t + whole * MenagerieHash.Hash01(1121, 6, o, 77);
            long round = (long)Math.Floor(at / whole);
            double u = at - round * whole, began = 0.0;
            OrangRound(o, round, orangOrder);
            OrangRound(o, round - 1, orangBefore);
            if (orangBefore[OrangActs - 1] == orangOrder[0]) (orangOrder[0], orangOrder[1]) = (orangOrder[1], orangOrder[0]);
            for (int k = 0; k < OrangActs; k++)
            {
                var m = orangActs[orangOrder[k]];
                double ends = began + OrangFor[(int)m];
                if (u < ends || k == OrangActs - 1 && !RestAfter(k)) { since = t - (u - began); return m; }
                began = ends;
                if (!RestAfter(k)) continue;
                ends = began + OrangFor[(int)OrangMove.Rest];
                if (u < ends || k == OrangActs - 1) { since = t - (u - began); return OrangMove.Rest; }
                began = ends;
            }
            since = t;
            return OrangMove.Rest;
        }
    }
}
