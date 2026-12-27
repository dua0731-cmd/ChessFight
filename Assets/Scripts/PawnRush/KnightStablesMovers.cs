using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // The knight stables' clocked devices (나이트 마구간, R1060 design v0.1, R1064 grey box): the stretching knights in the
    // stall aisle, the hay bale stair, the loft's hay hatches, the training knights' L-leap over the ditch, the forge
    // chimneys' sparks and the tack wall. Every one but the training knights is a pure function of the shared obstacle clock
    // (KnightStablesTimes, the C# twin of ArtSource/PawnRush/KnightStables/knight_stables_layout.py); the training knights
    // set off when someone gets on (the user, 12-10), their rides sent in NetBytes. The bucking knights on the gatehouse
    // bridge are state too: KnightStablesBucking.cs. The movers reuse the rooks' rampart walk's base
    // (RampartMover: built at a reference pose, `Local` gives the offset at a time, `Preview` poses it in Edit mode).

    // The design's time functions, in the section frame (x east, y up, z north, metres, seconds).
    public static class KnightStablesTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        // ① The stretching knights: six stalls along the aisle west of the door, alternately north (+1) and south (-1). Each
        //    snorts (the warning), stretches its neck 2.8 m across the 4 m aisle at 0.35 - 1.35 m (body-high), holds it, pulls it back.
        public static readonly float[] NeckX = { -6f, -11f, -16f, -21f, -26f, -31f };
        public static readonly int[] NeckSide = { 1, -1, 1, -1, 1, -1 };
        // 12-17 5th: spread over the longer cycle as before (x 1.75)
        public static readonly float[] NeckAt = { 0f, 3.5f, 1.2f, 4.7f, 2.4f, 5.9f };
        // The user (12-10, with a sketch): the neck comes out low, at a pawn's body not its head, and wider - through a
        // notch in its half-door. 0.35 - 1.35 m up, 1.2 m wide (was 1.0 - 2.1 m, 0.7 m: a bar to dive under).
        public const float NeckReach = 2.8f, NeckLow = .35f, NeckHigh = 1.35f, NeckWide = 1.2f;
        // 12-17 (the user: "시간 타이밍은 바꿔도 좋으니"): the snort 0.5 -> 0.6 s (time for the pawing), held out 1.4 -> 1.0 s, back
        // 0.6 -> 1.1 s (six steps, not a slide); its lunge (0.4 s) and its cycle unchanged.
        // 12-17 5th (the user: "입구에 말이 더 깊숙히 돌진 해야 하고 ... 애니메이션을 좀 더 천천히 해서 사실적으로 해봐 지금 너무
        // 빨라"): the whole horse comes out into the aisle - LungeTravel 3.9 m (its nose 2.6 m into the 4 m aisle, the far
        // side 1.4 m clear; its tail at its door) in two bounding strides over 1 s (was one leap in 0.4 s); the snort 0.9 s,
        // backing in 2.6 s (eight steps), a 7 s cycle. The neck's mover still travels NeckReach (the grey box's neck, its
        // checks); StallNeck carries the horse the rest of the way.
        // 12-17 6th (the user: "움직임이 ai 스럽고 진짜 극 사실적인 움직임을 원해"): out over 1.2 s (3.9 m in 1 s asked for 1.6 g;
        // a bolting horse manages about 1) as a bolt - hard off the mark, a longer braking (Travel, not Ease's even in-out) -
        // held 0.6 s, backed in over 3.3 s (no faster than a hurried horse backs: 1.5 m/s at most, was 2.2); the cycle
        // still 7 s. ks_r1072_horse_rig.py keys its hooves on the same Travel (OUT_EASE, BACK_EASE), so they stand still.
        public const float Snort = .9f, NeckOut = 1.2f, NeckHold = .6f, NeckBack = 3.3f, NeckCycle = 7f, LungeTravel = 3.9f;
        public const float OutUp = .38f, OutDown = .42f, BackUp = .18f, BackDown = .22f;

        // How far neck i is out across the aisle, 0 .. 1 (of NeckReach); -1 while it snorts (the warning, still in).
        public static float Neck(int i, double t)
        {
            float u = (float)Mod(t - NeckAt[i], NeckCycle);
            if (u < Snort) return -1f;
            u -= Snort;
            if (u < NeckOut) return Travel(u / NeckOut, OutUp, OutDown);
            u -= NeckOut;
            if (u < NeckHold) return 1f;
            u -= NeckHold;
            if (u < NeckBack) return 1f - Travel(u / NeckBack, BackUp, BackDown);
            return 0f;
        }

        // 0 .. 1 as k goes 0 .. 1: the speed rising smoothly over the first `up` of it, steady, falling smoothly over the
        // last `down` (no jolt at either end). ks_r1072_horse_rig.py's travel() is the same.
        public static float Travel(float k, float up, float down)
        {
            k = Mathf.Clamp01(k);
            float v = 1f / (1f - .5f * up - .5f * down);
            if (k < up) return v * up * Rise(k / up);
            if (k <= 1f - down) return v * (.5f * up + k - up);
            return 1f - v * down * Rise((1f - k) / down);
        }

        // The ground a smoothstep speed-up covers by x (0 .. 0.5 of its top speed's).
        static float Rise(float x) => x * x * x - .5f * x * x * x * x;

        // The neck coming out (the only time it knocks down; held out it is a bar to dive under).
        public static bool NeckStriking(int i, double t)
        {
            float u = (float)Mod(t - NeckAt[i], NeckCycle);
            return u >= Snort && u < Snort + NeckOut;
        }

        public static long NeckStretch(int i, double t) => (long)Math.Floor((t - NeckAt[i]) / NeckCycle);

        // ①→② The hay bale stair: two piles of bale columns (0.55 m high, 0.9 m deep). Each 15 s the hands take the three
        //    lowest columns away one by one (6, 7.5, 9 s) and throw them back, the highest first (10.5, 11.7, 12.9 s): the
        //    bale is held up over its spot for 0.8 s (the warning) and falls in 0.6 s (whoever stands there is knocked down).
        public const float BaleH = .55f, BaleD = .9f, HayCycle = 15f, HayLift = .8f, HayFall = .6f;
        public const int HayLoose = 3;
        public static readonly float[] HayTake = { 6f, 7.5f, 9f };       // column 0, 1, 2 (0 the lowest) taken
        public static readonly float[] HayThrow = { 10.5f, 11.7f, 12.9f };  // column 2, 1, 0 thrown back
        public static readonly float[] HayAt = { 0f, 7.5f };               // the lower pile, the upper pile

        // Column c of pile p: 0 there, 1 taken away, 2 its bale held up over the spot (the warning), 3 falling (`fall` 0 .. 1).
        public static int HayColumn(int p, int c, double t, out float fall)
        {
            fall = 0f;
            if (c < 0 || c >= HayLoose) return 0;
            float u = (float)Mod(t - HayAt[p], HayCycle), take = HayTake[c], back = HayThrow[HayLoose - 1 - c];
            if (u < take || u >= back + HayLift + HayFall) return 0;
            if (u < back) return 1;
            if (u < back + HayLift) return 2;
            fall = (u - back - HayLift) / HayFall;
            return 3;
        }

        // How many of the lowest columns are gone (always the lowest: knight_stables_layout.py hay_missing).
        public static int HayMissing(int p, double t)
        {
            int n = 0;
            for (int c = 0; c < HayLoose; c++)
                if (HayColumn(p, c, t, out _) != 0) n++;
            return n;
        }

        public static long HayRound(int p, double t) => (long)Math.Floor((t - HayAt[p]) / HayCycle);

        // ② The hay hatches: four across the loft walkway. The lid creaks (the warning), opens for 3 s - the broom sweeps the
        //    1.5 m in front of it towards it twice (0.6 and 1.8 s in, 0.5 s each) - and shuts for 2.4 s.
        public static readonly float[] HatchZ = { 36f, 43f, 50f, 57f };
        public static readonly float[] HatchAt = { 0f, 1.5f, 3f, 4.5f };
        public static readonly float[] Sweeps = { .6f, 1.8f };
        public const float HatchL = 1.3f, Creak = .6f, LidOpen = 3f, LidShut = 2.4f, Stroke = .5f, SweepL = 1.5f;
        public const float HatchCycle = Creak + LidOpen + LidShut;

        // 0 shut, 1 creaking (about to open), 2 open, 3 open and the broom sweeping (`stroke` 0 .. 1 through it, else -1).
        public static int Hatch(int i, double t, out float stroke)
        {
            stroke = -1f;
            float u = (float)Mod(t - HatchAt[i], HatchCycle);
            if (u < Creak) return 1;
            u -= Creak;
            if (u >= LidOpen) return 0;
            foreach (float s in Sweeps)
                if (u >= s && u < s + Stroke) { stroke = (u - s) / Stroke; return 3; }
            return 2;
        }

        // Which stroke it is (two a cycle): a sweep pushes each character once.
        public static long HatchStroke(int i, double t)
        {
            double k = Math.Floor((t - HatchAt[i]) / HatchCycle);
            float u = (float)Mod(t - HatchAt[i], HatchCycle) - Creak;
            return (long)k * 2 + (u >= Sweeps[1] ? 1 : 0);
        }

        // R1072 (12-18, the user: "예고를 다른 실사로" · "빗자루만 부자연스럽게 감"): the broom's head as a picture - drawn
        // back and lifted off the boards before each stroke (the wind-up, the stroke's warning now), the stroke over the
        // 1.5 m, pulled back raised between strokes, back on its rest after the last, never a jump. Returns how far it is
        // north of its rest (m, BroomBack behind it .. SweepL + 0.1 at the hole's lip); `lift` how high off the boards.
        // The judging is the clock's as before (Hatch, HatchStroke): only the picture moves like this.
        public const float BroomBack = .35f, BroomLift = .16f;

        public static float Broom(int i, double t, out float lift)
        {
            lift = 0f;
            float u = (float)Mod(t - HatchAt[i], HatchCycle) - Creak;
            if (u <= 0f || u >= LidOpen) return 0f;
            const float end = SweepL + .1f;
            float from = 0f, fromLift = 0f, since = 0f;   // where the last move ended and when
            foreach (float s in Sweeps)
            {
                if (u < s)
                {
                    // back to the wind-up (from the rest or from the hole's lip), the head raised on the way
                    float k = Ease((u - since) / Mathf.Max(s - since, .01f));
                    lift = Mathf.Lerp(fromLift, BroomLift, k) + (from > 0f ? .08f * Mathf.Sin(Mathf.PI * k) : 0f);
                    return Mathf.Lerp(from, -BroomBack, k);
                }
                if (u < s + Stroke)
                {
                    // the stroke: down onto the boards at once, then along them
                    float k = (u - s) / Stroke;
                    float d = 1f - Mathf.Clamp01(k * 3f);
                    lift = BroomLift * d * d;
                    return Mathf.Lerp(-BroomBack, end, Ease(k));
                }
                from = end;
                fromLift = 0f;
                since = s + Stroke;
            }
            // after the last stroke: back to its rest, lifted over the boards, before the lid shuts
            float r = Ease((u - since) / Mathf.Max(LidOpen - since, .01f));
            lift = .08f * Mathf.Sin(Mathf.PI * r);
            return Mathf.Lerp(from, 0f, r);
        }

        // ③ The training knights: three on their north pads. A knight stands still until someone gets on its top (the user,
        //    12-10: "처음에 플레이어가 올라 타야 움직이게 3 기물을 세팅해 그래야 플레이어들이 아 이 말은 여기로 가겠구나 라는
        //    생각을 못하게") - KnMount seconds there and it goes: the red flag goes up (the warning), it leaps a chess knight's
        //    L - two squares south, one east - over the ditch onto its south pad, stands, flags again and leaps back, then
        //    rests KnRest before it can be ridden again. R1064: the leap 3 s and 2.5 m high (v0.1: 1.4 s and 4 m - 13.4 m in
        //    1.4 s shook a standing rider at about 41 m/s^2): the rook crane's knight's profile, at most about 0.75 g on the
        //    riders.
        public static readonly Vector2[] PadNorth = { new Vector2(-6f, 56.5f), new Vector2(0f, 56.5f), new Vector2(6f, 56.5f) };
        public static readonly Vector2[] PadSouth = { new Vector2(0f, 44.5f), new Vector2(6f, 44.5f), new Vector2(12f, 44.5f) };
        public const float KnFlag = .8f, KnLeap = 3f, KnStandS = 3f, KnHop = 2.5f, StompR = 1.9f, StompShadow = .8f;
        public const float KnMount = .4f, KnRest = 1f;
        public const float KnRide = KnFlag + KnLeap + KnStandS + KnFlag + KnLeap;   // 10.6 s from setting off to home
        static readonly float[] KnSpans = { KnFlag, KnLeap, KnStandS, KnFlag, KnLeap };

        // R1072 12-18 (the user: "나이트 전투말 깃발 연출이 밋밋하고"): a trainer's flag by the pad (north or south), from the
        // knight's phase `p` and its `left` (Ride): 0 down, 1 up. Run up the pole in FlagRun s as the flag phase begins,
        // bouncing a little on its stop; lowered over FlagFall s as the knight leaps from there (a picture: no judgment).
        // `snap` seconds since it reached the top (the cloth cracks open then), negative while it is not up there.
        public const float FlagRun = .28f, FlagFall = .9f;
        public static float Flag(int p, float left, bool north, int stray, out float snap)
        {
            snap = -1f;
            if (!north && stray >= 0) return 0f;          // a stray spot has no flag
            int up = north ? 1 : 4, leap = north ? 2 : 5;
            if (p == up)
            {
                float e = KnFlag - left;
                if (e < FlagRun) { float x = 1f - e / FlagRun; return 1f - x * x * x; }
                snap = e - FlagRun;
                return 1f + .045f * Mathf.Exp(-snap * 9f) * Mathf.Sin(snap * 30f);
            }
            if (p == leap)
            {
                float e = KnLeap - left;
                if (e >= FlagFall) return 0f;
                snap = KnFlag - FlagRun + e;
                float x = e / FlagFall;
                return 1f - x * x * (3f - 2f * x);
            }
            return 0f;
        }

        // The stray (the user, 12-10: "3개 중 1개는 무작위로 이상한 곳으로 가게 해 하지만 절대 다음 체크포인트 구간은 절대
        //    안되고 이상한 곳에 도착을 하면 흔들어서 플레이어가 잡아도 떨어질 수 있게"): one of the three - which one from the
        //    round's seed, so knight 1 in one round, 2 or 3 in another ("매 판마다 … 어떤 판은 첫 번 째 말이 어떤 판은 2번 째
        //    말이 어떤판은 3번 쨰 말이"), and drawn again among all three each time the stray comes home ("1 판에서도 …
        //    이상한 곳으로 갔다 다시 되돌아 오면 그 첫번 째 말은 이상한 말이 아니야 2번 째 말이거나 3번 째 말이 될 수도 있어
        //    … 그 판에서도 무작위가 될 수 있게"; itself again a third of the time, so the one just home is no safe bet; a knight
        //    drawn while it is out on an ordinary ride strays from its next ride) - leaps not to its south pad but to a stray spot in the north yard outside the ring (the
        //    user's picture, 12-10: "나이트 무작위는 여기 사진 부분 활용 해"), a different one of the ten every ride, spread
        //    over the whole yard ("너무 한곳으로만 가 다양하게 무작위로"): back the way the riders came, never over the ditch
        //    toward the next checkpoint. There it shakes through its whole stand: it rocks, and three times it bucks whoever
        //    is on its top off - the hit lets go of every hold. Then it leaps home. Its stray spot gets the landing shadow too.
        public static readonly Vector2[] Stray =
        {
            new Vector2(-25f, 60f), new Vector2(-19f, 76f), new Vector2(-26f, 88f), new Vector2(-12f, 85f), new Vector2(-4f, 77f),
            new Vector2(6f, 81f), new Vector2(14f, 76f), new Vector2(15f, 89f), new Vector2(22f, 70f), new Vector2(24f, 84f),
        };
        public const float ShakeHz = 2.5f, ShakeTilt = 12f, ShakeHop = .2f;
        public static readonly float[] ShakeKicks = { .5f, 1.3f, 2.1f };

        // The knight that strays in the round of `seed` after `draw` strays have come home (0 .. 2).
        public static int WildKnight(int seed, int draw = 0) =>
            (int)(SeededSchedule.Hash(unchecked((uint)seed), 0x5A17u ^ unchecked((uint)draw * 0x9E3779B1u)) % 3u);

        // Where the round's `ride`-th stray ride (1, 2, ...) goes: any stray spot but the last one (`last`, -1 none).
        public static int WildSpot(int seed, int ride, int last)
        {
            int n = Stray.Length, s = (int)(SeededSchedule.Hash(unchecked((uint)seed) ^ 0x9E37u, unchecked((uint)ride)) % (uint)(last >= 0 ? n - 1 : n));
            return last >= 0 && s >= last ? s + 1 : s;
        }

        // A straying knight's rock on its stray spot, `u` seconds into its stand: the tilt about x and z (degrees) and its
        // hop.
        public static void Shake(float u, out float tiltX, out float tiltZ, out float hop)
        {
            float w = Mathf.Clamp01(u / .3f) * Mathf.Clamp01((KnStandS - u) / .3f), a = 2f * Mathf.PI * ShakeHz * u;
            tiltZ = ShakeTilt * w * Mathf.Sin(a);
            tiltX = .6f * ShakeTilt * w * Mathf.Sin(1.7f * a + 1f);
            hop = ShakeHop * w * Mathf.Abs(Mathf.Sin(2f * a));
        }

        // Knight k `u` seconds after it set off (outside 0 .. KnRide: waiting on its north pad). Phase 0 on the north pad, 1
        // the flag up there, 2 leaping south, 3 on the south pad, 4 the flag up there, 5 leaping north; `at` its base (x, y
        // over the pad, z); `left` seconds to the end of the phase. A straying knight (`stray` 0 .. Stray.Length - 1) goes to
        // that stray spot in place of its south pad.
        public static int Ride(int k, double u, int stray, out Vector3 at, out float left)
        {
            Vector2 n = PadNorth[k], s = stray >= 0 ? Stray[stray] : PadSouth[k];
            at = new Vector3(n.x, 0f, n.y);
            left = 0f;
            if (!(u >= 0.0 && u < KnRide)) return 0;
            float r = (float)u;
            for (int i = 0; i < KnSpans.Length; i++)
            {
                float span = KnSpans[i];
                if (r >= span && i < KnSpans.Length - 1) { r -= span; continue; }
                int p = i + 1;
                left = Mathf.Max(0f, span - r);
                if (p == 2 || p == 5)
                {
                    float w = .5f * (1f - Mathf.Cos(Mathf.PI * Mathf.Clamp01(r / span)));
                    Vector2 a = p == 2 ? n : s, b = p == 2 ? s : n, q = Vector2.Lerp(a, b, w);
                    at = new Vector3(q.x, KnHop * Mathf.Sin(Mathf.PI * w), q.y);
                    return p;
                }
                Vector2 pad = p < 3 ? n : s;
                at = new Vector3(pad.x, 0f, pad.y);
                return p;
            }
            return 0;
        }

        // ④ The forge chimneys: the vent glows (the bellows wheeze, the warning) 0.6 s, then 0.7 s of sparks sweep the 3 m of
        //    catwalk in front of it west, down the roof into the gutter. Bellows A works chimneys 1 and 3, B chimney 2.
        public static readonly float[] ChimneyZ = { 52f, 61f, 70f };
        public static readonly float[] ChimCycle = { 3.2f, 4f, 3.2f }, ChimAt = { 0f, 1f, 1.6f };
        public const float Glow = .6f, Gust = .7f, GustL = 3f;

        // 0 quiet, 1 glowing (the warning), 2 sparks.
        public static int Chimney(int i, double t)
        {
            float u = (float)Mod(t - ChimAt[i], ChimCycle[i]);
            return u < Glow ? 1 : u < Glow + Gust ? 2 : 0;
        }

        public static long ChimneyGust(int i, double t) => (long)Math.Floor((t - ChimAt[i]) / ChimCycle[i]);

        // ⑤ The tack wall: three columns of five hooks on the wing-end tower's south face. The groom's pole hooks one harness
        //    (the jingle, 0.7 s), lifts it away for 4 s; the next every 1.75 s in a fixed order.
        public const int TackCols = 3, TackRows = 5;
        public const float TackHook = .7f, TackGone = 4f, TackStep = 1.75f;
        public const float TackCycle = TackStep * TackCols * TackRows;
        static readonly int[] TackOrder = { 1, 4, 0, 2, 2, 0, 1, 1, 0, 4, 2, 3, 1, 2, 0, 0, 2, 4, 1, 0, 0, 3, 2, 1, 1, 3, 0, 1, 2, 2 };   // (col, row) pairs

        // The hook's turn in the order (0 .. 14).
        public static int TackTurn(int col, int row)
        {
            for (int n = 0; n < TackOrder.Length / 2; n++)
                if (TackOrder[2 * n] == col && TackOrder[2 * n + 1] == row) return n;
            return 0;
        }

        // 0 hung, 1 the pole hooks it (the warning), 2 lifted away.
        public static int Tack(int col, int row, double t)
        {
            float u = (float)Mod(t - TackTurn(col, row) * TackStep, TackCycle);
            return u < TackHook ? 1 : u < TackHook + TackGone ? 2 : 0;
        }

        public static long TackLift(int col, int row, double t) => (long)Math.Floor((t - TackTurn(col, row) * TackStep) / TackCycle);

        // ⑥ The bucking knights on the gatehouse bridge (KnightStablesBucking.cs): five rows, two lanes.
        // The stalls on the bridge, as in the concept sheet (the user, 12-10: "시트는 지푸라기 위에 말이 있는데 ... 다시 시트
        // 보고 말 사이즈랑 그 주변 여유 공간 체크 한다음 시트 처럼 똑같이 하라고"): every knight stands on the stalls'
        // straw, across the bridge, 4.2 m apart; LanesZ is the middle of its back.
        public static readonly float[] RowsX = { 27.7f, 23.5f, 19.3f, 15.1f, 10.9f };
        public static readonly float[] LanesZ = { 97.15f, 100.85f };
        public const float KickSettle = .25f, KickBuck = 1f, KickClear = 3.2f;

        // 12-17: a buck's rump lift (degrees, u 0 .. KickBuck s; ks_r1072_horse_rig.py buck_rump, its clip made for it): up
        // fast as it kicks (32 degrees in 0.16 s: the rider goes as it rises), held, down by 0.8 s, a small bounce. An upset
        // knight frets after it. R1072 12-19 (the user: "말은 플레이어가 올라가면 1번만 차면 돼 그 뒤로 플레이어가 올라가면 다시 차고 그런식으로 해"): it bucks once for
        // each throw - no more every 3 s by itself; only someone on its back again makes it buck again.
        // 12-18 (the user: "뒷발로 찼다가 돌아오는 과정 애니메이션이 갑자기 훅 튀어"): no step in its speed anywhere. It sprang
        // from standing at full speed (the whole hind end jumped 14 cm in the first 1/120 s), and the hold's rise and the
        // bounce (half sines) began and ended moving - the bounce stopped dead as the fretting began. Now it gets up to
        // speed over its first 0.04 s (a cubic, as high as before from then on: the rider's moment the same) and the hold
        // and the bounce are sines squared, at rest at both ends.
        public static float BuckRump(float u)
        {
            if (u < 0f || u >= KickBuck) return 0f;
            if (u < .16f)
            {
                float k = u / .16f;
                return k < .25f ? 32f * k * k * (15f - 32f * k) : 32f * (1f - (1f - k) * (1f - k));
            }
            float s;
            if (u < .34f) { s = Mathf.Sin(Mathf.PI * (u - .16f) / .18f); return 32f + 3f * s * s; }
            if (u < .8f) return 32f * (1f - Ease((u - .34f) / .46f));
            s = Mathf.Sin(Mathf.PI * (u - .8f) / .2f);
            return 3f * s * s;
        }
    }

    // What the pictures of a device look like at a clock time (the warnings, the flags, the shadows): LateUpdate in Play, the
    // edit-mode pictures of KnightStablesValidation.
    public interface IStablesPicture
    {
        void PosePicture(double time);
    }

    // ① A stretching knight's neck and head: slides out across the aisle from its half-door (this object, built pulled in)
    //    and back through a notch in the half-door. Coming out it knocks down whoever is in its way (once a stretch); held
    //    out it is a body-high block (0.35 - 1.35 m, 1.2 m wide), to pass on the far side or wait out. Its head is red while
    //    it snorts.
    public sealed class StallNeck : RampartMover, IStablesPicture
    {
        [SerializeField] int index;
        [SerializeField] Collider neck;
        [SerializeField] Renderer[] head = new Renderer[0];
        [SerializeField] Material rest, snort;
        [SerializeField] float push = 3.5f, lift = 1f, knockdown = 1.2f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        long struckStretch = long.MinValue;

        public int Index => index;
        // For the pictures (KnightStablesFx): its own clock and its horse.
        public double Clock(double now) => now + phase;
        public KnightStablesHorse Rig => rig;

        public void Configure(int i, Collider neckCollider, Renderer[] headPictures, Material restMaterial, Material snortMaterial)
        {
            index = i;
            neck = neckCollider;
            head = headPictures;
            rest = restMaterial;
            snort = snortMaterial;
        }

        public float Out(double time) => Mathf.Max(0f, T.Neck(index, time));

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(0f, 0f, -T.NeckSide[index] * T.NeckReach * Out(time));
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority || neck == null) return;
            double now = ObstacleClock.Now + phase;
            if (!T.NeckStriking(index, now)) return;
            long k = T.NeckStretch(index, now);
            if (k != struckStretch) { struck.Clear(); struckStretch = k; }
            int n;
            if (rig != null && rig.Solid) n = rig.Overlap(near, .1f);   // its horse's own colliders (12-17 5th)
            else
            {
                var box = neck.bounds;
                n = Physics.OverlapBoxNonAlloc(box.center, box.extents + Vector3.one * .1f, near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            }
            Vector3 hit = StartRotation * new Vector3(0f, lift, -T.NeckSide[index] * push);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !struck.Add(actor)) continue;
                actor.AddObstacleHit(hit, knockdown);
                Struck?.Invoke(actor);
            }
        }

        // R1072 12-19: a pawn this horse knocked down, on the PC that gave the knock (KnightStablesSound sends it on as a
        // course hit, so every PC hears it).
        public event Action<ImportedObstacleActor> Struck;

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            var m = T.Neck(index, time) < 0f ? snort : rest;
            foreach (var r in head)
                if (r != null && m != null) r.sharedMaterial = m;
            PoseHorse(time);
        }

        // R1072 12-16 2nd (the user: "목이 긴 말을 지워" · "보통 말이 통째로 돌진"): the stall's horse model is the picture.
        // It rides this mover out and back (its child). 12-17 (the user: "시간 타이밍은 바꿔도 좋으니 애니메이션에 최적화스러운
        // 움직임을 넣어줘"): it is the horse with bones (KnightStablesHorse) and plays its clips on this neck's clock - snort
        // (the warning: ears pinned, head thrown up, a fore hoof pawing, back on its haunches), lunge (two bounding strides, sampled by how
        // far out the mover is, so a hoof on the ground stays put), hold (a stamp, the head tossed), back (eight diagonal steps,
        // by how far back it is), then its idle in the stall.
        // 12-17 5th (the user: "입구에 말이 더 깊숙히 돌진 해야 하고 말 근처에 가면 카메라가 흔들려 또한 말 판정 맞춰주고"): the
        // horse is carried T.LungeTravel out - the mover's NeckReach and the rest here, on its own; with colliders of its own
        // (KnightStablesHorse.Solidify: on its bones, the camera looking through them) it is what stands and knocks down - the
        // grey neck's collider goes.
        // 12-17 6th (the user: "진짜 극 사실적인 움직임을 원해"): the lunge and the backing are played by their own time
        // now, not by how far out it is - their hooves are keyed on the same Travel the mover goes by, so they still stand
        // still on the ground, and the simulated neck, head, ears and tail swing on through them as they were baked.
        Transform horse;
        KnightStablesHorse rig;
        Vector3 horseRest;

        public void UseHorse(Transform model)
        {
            horse = model;
            horseRest = model != null ? model.localPosition : Vector3.zero;   // laid in its stall with the neck pulled in
            rig = model != null ? model.GetComponentInChildren<KnightStablesHorse>(true) : null;
            if (rig != null) rig.Driven = true;
            if (rig != null && rig.Solid && neck != null) neck.enabled = false;
        }

        // 12-18 (the user: "돌진 했다가 다시 돌아오는 과정에서 자연스럽지 못해 끊기고 돌아가는 듯한 느낌이야 이걸 부드럽게 해서
        // 자연스럽게 해"): the clips came into Unity 1.25 times as long as their parts (ks_r1072_horse_rig.py keyed them at 30
        // a second in an FBX timed at 24), so each was cut at 80 % - the lunge before its hinds landed (they jumped 0.9 m onto
        // the ground as the hold began), the backing mid-step - and the body was carried at a pace its hooves were not keyed
        // for (they slid up to 1.4 m backing); a landing hoof also whirled round (the leg solver's turn the long way). Both
        // fixed in the script, the FBX made again. Here: the warning and the settling back into its idle are eased in (it
        // settled in 0.35 s, straight: its idle's look aside or toss came in at a jerk) - SettleIn of its 1 s at rest.
        const float SnortIn = .15f, SettleIn = .8f;

        void PoseHorse(double time)
        {
            if (horse == null || rig == null) return;
            horse.localPosition = horseRest + new Vector3(0f, 0f, -T.NeckSide[index] * (T.LungeTravel - T.NeckReach) * this.Out(time));   // (Out: the const below)
            float u = (float)T.Mod(time - T.NeckAt[index], T.NeckCycle);
            const float Out = T.Snort, Hold = T.Snort + T.NeckOut, Home = Hold + T.NeckHold, Rest = Home + T.NeckBack;
            float idle = rig.Loop("idle", time);
            if (u < Out) rig.Pose("idle", idle, "snort", u, T.Ease(u / SnortIn));          // into the warning from where it stood
            else if (u < Hold) rig.Pose("lunge", u - Out);
            else if (u < Home) rig.Pose("hold", u - Hold);
            else if (u < Rest) rig.Pose("back", u - Home);
            else rig.Pose("back", T.NeckBack, "idle", idle, T.Ease((u - Rest) / SettleIn));   // and settles back into its idle
        }
    }

    // ①→② The hay bale stair's three loose columns in each pile: solid while they are there, gone while the hands have
    //    them; a bale thrown back is held up over its spot (red, the warning) and falls onto it - whoever stands or climbs
    //    there is knocked down (once a throw), and the column is back. This object sits at the section's origin.
    public sealed class HayPiles : MonoBehaviour, IRampartPreview, IStablesPicture
    {
        [SerializeField] Collider[] columns = new Collider[0];          // [pile * HayLoose + c]
        [SerializeField] Renderer[] columnPictures = new Renderer[0];
        [SerializeField] Transform[] bales = new Transform[0];           // the bale thrown back onto each spot (a picture)
        [SerializeField] Vector3[] centres = new Vector3[0], sizes = new Vector3[0];   // each column, section frame
        [SerializeField] Material hay, held;
        [SerializeField] float hold = 2.4f, push = 2f, knockdown = 1.2f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        long[] struckRound = new long[0];

        public int Piles => columns.Length / T.HayLoose;

        public void Configure(Collider[] columnColliders, Renderer[] pictures, Transform[] thrownBales, Vector3[] columnCentres, Vector3[] columnSizes,
                              Material hayMaterial, Material heldMaterial)
        {
            columns = columnColliders;
            columnPictures = pictures;
            bales = thrownBales;
            centres = columnCentres;
            sizes = columnSizes;
            hay = hayMaterial;
            held = heldMaterial;
        }

        public int State(int pile, int column, double time) => T.HayColumn(pile, column, time, out _);

        // R1072 12-18 (the user: "계단이 생성되고 내려오는 과정에서 또는 이 계단에서 있을 때 카메라가 그 판정 때문에 흔들리는 경우가
        // 있어"): the follow camera looks through the loose columns. They come and go every round - the camera snapped in
        // as a thrown column landed behind its piece (its collider back) and eased out again as the hands took it, over
        // and over on the stair. Pieces still stand and climb on them as before (CameraSeeThrough is the camera's only).
        void Awake()
        {
            foreach (var c in columns)
                if (c != null && !c.TryGetComponent(out ChessFight.Game.CameraSeeThrough _))
                    c.gameObject.AddComponent<ChessFight.Game.CameraSeeThrough>();
        }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            if (struckRound.Length != columns.Length)
            {
                struckRound = new long[columns.Length];
                for (int k = 0; k < struckRound.Length; k++) struckRound[k] = long.MinValue;
            }
            for (int k = 0; k < columns.Length; k++)
            {
                int p = k / T.HayLoose, c = k % T.HayLoose, s = T.HayColumn(p, c, now, out float fall);
                if (columns[k] != null) columns[k].enabled = s == 0;
                if (!ObstacleClock.Authority || s != 3 || fall < .4f) continue;
                long round = T.HayRound(p, now);
                if (round == struckRound[k]) continue;
                struckRound[k] = round;
                Strike(k);
            }
        }

        // The bale lands: everyone in the column's footprint, from its foot to 2.2 m over its top.
        void Strike(int k)
        {
            struck.Clear();
            Vector3 size = sizes[k], centre = centres[k] + Vector3.up * 1.1f;
            size.y += 2.2f;
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), size * .5f, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = transform.TransformDirection(new Vector3(0f, 1f, -push));
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !struck.Add(actor)) continue;
                actor.AddObstacleHit(hit, knockdown);
                Struck?.Invoke(actor);
            }
        }

        // R1072 12-19: a pawn a thrown bale knocked down, on the PC that gave the knock (KnightStablesSound sends it on as
        // a course hit, so every PC hears it).
        public event Action<ImportedObstacleActor> Struck;

        // R1072 12-19 (KnightStablesSound): column k's top, in the world (where its bale lands).
        public Vector3 Spot(int k) => k >= 0 && k < centres.Length
            ? transform.TransformPoint(centres[k] + Vector3.up * (k < sizes.Length ? sizes[k].y * .5f : 0f))
            : transform.position;

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            for (int k = 0; k < columns.Length; k++)
                if (columns[k] != null) columns[k].enabled = T.HayColumn(k / T.HayLoose, k % T.HayLoose, time, out _) == 0;
            PosePicture(time);
        }

        // ------------------------------------------------------------------ R1072 (12-16): the throw as it looks
        // The user: "계단 쪽 계속 블록 아웃이 생성 됨 건초가 생성 되야 함 … 연출을 자연스럽게 넣을 것". With the stables dressed,
        // the bale thrown back is the column's own top row of bale models (rows[k], KnightStablesDressing.Hay.cs), not the
        // red box over the spot: it rises from behind the edge in front of the pile's hand while he heaves (HayLift, his
        // "hold_up"), then flies in an arc onto its spot (HayFall), each bale a little after the one nearer him, tumbling
        // and settling square as it lands, a puff of straw where it lands; the warning is its shadow on the spot
        // (darkening and drawing in as it comes). Timings, the knock and the colliders are the same as before.
        [SerializeField] Transform[] shadows = new Transform[0];
        [SerializeField] Vector3[] hands = new Vector3[0];                 // each pile's hand, his feet (section frame)
        Transform[] rows = new Transform[0];
        Vector3[][] restPos = new Vector3[0][];
        Quaternion[][] restRot = new Quaternion[0][];
        float[][] delay = new float[0][];
        int[][] level = new int[0][];                                     // each bale's row in its column, 0 the top
        int[] lastState = new int[0];

        // The straw puff when a row lands (at the row's middle, `width` across): the dressing gives one.
        public System.Action<int, Vector3, float> Landed;
        // Every frame a row is up (column, state 2 or 3, u, the row): the straws it sheds (12-16 2nd, the dressing gives it).
        public System.Action<int, int, float, Transform> Shed;

        public int Columns => columns.Length;
        public Vector3 Centre(int k) => centres[k];
        public Vector3 Size(int k) => sizes[k];

        public void Throwers(Transform[] spotShadows, Vector3 lowerHand, Vector3 upperHand)
        {
            shadows = spotShadows;
            hands = new[] { lowerHand, upperHand };
        }

        // Column k's thrown row, as models: `row` sits where the row lands (the column's top row), its children the bales
        // at their places in it. From now on the red box never shows.
        public void UseModels(int k, Transform row)
        {
            if (rows.Length != columns.Length)
            {
                rows = new Transform[columns.Length];
                restPos = new Vector3[columns.Length][];
                restRot = new Quaternion[columns.Length][];
                delay = new float[columns.Length][];
                level = new int[columns.Length][];
            }
            rows[k] = row;
            int n = row.childCount;
            restPos[k] = new Vector3[n];
            restRot[k] = new Quaternion[n];
            delay[k] = new float[n];
            level[k] = new int[n];
            var hand = hands.Length > k / T.HayLoose ? hands[k / T.HayLoose] : row.localPosition;
            float width = Mathf.Max(sizes[k].x, .01f);
            for (int i = 0; i < n; i++)
            {
                var c = row.GetChild(i);
                restPos[k][i] = c.localPosition;
                restRot[k][i] = c.localRotation;
                // the bale nearest the hand leaves first, the far end up to 0.16 of the flight later
                float across = Mathf.Abs(row.localPosition.x + c.localPosition.x - hand.x) / width;
                delay[k][i] = .16f * Mathf.Clamp01(across);
                level[k][i] = Mathf.Max(0, Mathf.RoundToInt(-c.localPosition.y / T.BaleH));
            }
            row.gameObject.SetActive(false);
            if (k < bales.Length && bales[k] != null) bales[k].gameObject.SetActive(false);
        }

        bool Modelled(int k) => k < rows.Length && rows[k] != null;

        // Seconds column k's bale has been held up (in its HayLift).
        static float HeldFor(int k, double time)
        {
            int p = k / T.HayLoose, c = k % T.HayLoose;
            float u = (float)T.Mod(time - T.HayAt[p], T.HayCycle);
            return Mathf.Clamp(u - T.HayThrow[T.HayLoose - 1 - c], 0f, T.HayLift);
        }

        // 12-16 3rd (the user: "건초 계단이 갑자기 사라지거나 생기는 과정은 있는데 갑자기 생기는 과정이 있어 이 부분을
        // 자연스럽게 해"): the whole column moves, not its top row alone - taken, its rows are tossed up to the hand one after
        // another (top first) and drop behind the edge he stands at (TakeTime); thrown back, they come up from there one after
        // another, the column stacked in front of him, and fly onto the spot together. Nothing of it appears or vanishes in
        // view. The column's collider still goes at the take and comes back on the landing (the times are the same).
        public const float TakeTime = .95f;

        // Seconds since column k was taken (its state 1), or -1.
        static float TakenFor(int k, double time)
        {
            int p = k / T.HayLoose, c = k % T.HayLoose;
            float u = (float)T.Mod(time - T.HayAt[p], T.HayCycle) - T.HayTake[c];
            return u >= 0f ? u : -1f;
        }

        void PoseRow(int k, int s, float u, double time)
        {
            var row = rows[k];
            float taken = s == 1 ? TakenFor(k, time) : -1f;
            bool shown = s == 2 || s == 3 || (taken >= 0f && taken < TakeTime);
            if (row.gameObject.activeSelf != shown) row.gameObject.SetActive(shown);
            if (!shown) return;
            int p = k / T.HayLoose;
            var hand = hands.Length > p ? hands[p] : centres[k] + Vector3.up * 3f;
            Vector3 land = row.localPosition;
            // In front of the hand, over the edge he stands at: the row comes up from behind it, held at chest height.
            var lifted = new Vector3(land.x, hand.y + 1.1f, hand.z - 1.1f);
            var hidden = new Vector3(land.x, hand.y - T.BaleH * .6f, hand.z - .9f);
            var kids = restPos[k];
            for (int i = 0; i < kids.Length; i++)
            {
                var c = row.GetChild(i);
                Vector3 at;
                Quaternion tilt;
                int r = level[k][i];
                Vector3 lift = Vector3.zero;                                // a lower row's rise to the hidden spot
                if (s == 1)
                {
                    // tossed off the spot up to the hand (top row first, the near end first), then down behind the edge
                    float d = r * .13f + delay[k][i] * .6f, f = Mathf.Clamp01((taken - d) / (TakeTime - .4f));
                    if (f < .65f)
                    {
                        float g = f / .65f, h = 1f - (1f - g) * (1f - g);
                        at = new Vector3(land.x, Mathf.Lerp(land.y, lifted.y, h) + .5f * 4f * g * (1f - g), Mathf.Lerp(land.z, lifted.z, g));
                        tilt = Quaternion.Euler(30f * g * (i % 2 == 0 ? 1f : .7f), (i % 3 - 1) * 6f * g, 0f);
                        lift = Vector3.up * (r * T.BaleH * h);
                    }
                    else
                    {
                        float g = T.Ease((f - .65f) / .35f);
                        at = Vector3.Lerp(lifted, hidden, g);
                        tilt = Quaternion.Euler(30f * (1f - g) * (i % 2 == 0 ? 1f : .7f), 0f, 0f);
                        lift = Vector3.up * (r * T.BaleH);
                    }
                }
                else if (s == 2)
                {
                    // heaved up from behind the edge row after row (the column builds up in front of him, its top row first
                    // up), a little rock back as he takes the weight
                    float e = T.Ease(Mathf.Clamp01((u - r * .1f) / .6f));     // row r a little after the row above it
                    at = Vector3.Lerp(hidden, lifted, e);
                    lift = Vector3.up * (r * T.BaleH * (1f - e));                // from the same spot behind the edge
                    tilt = Quaternion.Euler(-12f * e + 4f * Mathf.Sin(u * 9f) * e, 0f, 0f);
                }
                else
                {
                    float d = delay[k][i], f = Mathf.Clamp01((u - d) / (1f - d));
                    // forward fast and slowing, up a little then down: a toss, landing at f = 1
                    float h = 1f - (1f - f) * (1f - f);
                    at = new Vector3(land.x, Mathf.Lerp(lifted.y, land.y, f) + .7f * 4f * f * (1f - f), Mathf.Lerp(lifted.z, land.z, h));
                    float spin = (1f - f) * (1f - f);
                    tilt = Quaternion.Euler(-12f * spin - 38f * spin * f * 4f * (1f - f) * (i % 2 == 0 ? 1f : .7f), (i % 3 - 1) * 7f * spin, (i % 2 == 0 ? 5f : -5f) * spin);
                }
                c.localPosition = restPos[k][i] + (at - land) + lift;
                c.localRotation = tilt * restRot[k][i];
            }
        }

        void PoseShadow(int k, int s, float u)
        {
            if (k >= shadows.Length || shadows[k] == null) return;
            var sh = shadows[k];
            bool shown = s == 2 || s == 3;
            if (sh.gameObject.activeSelf != shown) sh.gameObject.SetActive(shown);
            if (!shown) return;
            // grows in while it is held up, draws in to the row's own size as it falls
            float g = s == 2 ? .55f + .3f * T.Ease(u) : .85f + .15f * u;
            sh.localScale = new Vector3(sizes[k].x * (1.15f - .15f * g), T.BaleD * (1.3f - .3f * g), 1f) * Mathf.Lerp(.7f, 1f, g);
        }

        public void PosePicture(double time)
        {
            if (lastState.Length != columns.Length) lastState = new int[columns.Length];
            for (int k = 0; k < columns.Length; k++)
            {
                int s = T.HayColumn(k / T.HayLoose, k % T.HayLoose, time, out float fall);
                if (k < columnPictures.Length && columnPictures[k] != null) columnPictures[k].enabled = s == 0;
                float u = s == 2 ? HeldFor(k, time) / T.HayLift : fall;
                PoseShadow(k, s, u);
                if (Modelled(k))
                {
                    PoseRow(k, s, u, time);
                    if (rows[k].gameObject.activeSelf && Shed != null) Shed(k, s, u, rows[k]);
                    if (lastState[k] == 3 && s == 0 && Landed != null)
                        Landed(k, rows[k].position, sizes[k].x);
                    lastState[k] = s;
                    continue;
                }
                lastState[k] = s;
                if (k >= bales.Length || bales[k] == null) continue;
                var bale = bales[k];
                bool shown = s == 2 || s == 3;
                if (bale.gameObject.activeSelf != shown) bale.gameObject.SetActive(shown);
                if (!shown) continue;
                // Held up over the column's place, then down onto it (the column's top row of bales, accelerating).
                float top = centres[k].y + sizes[k].y * .5f, y = s == 2 ? top + hold : Mathf.Lerp(top + hold, top - T.BaleH * .5f, fall * fall);
                bale.localPosition = new Vector3(centres[k].x, y, centres[k].z);
                var r = bale.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = s == 2 ? held : hay;
            }
        }
    }

    // ② The loft's hay hatches: each lid is the walkway's floor while it is shut (or creaks - its rim red), and hangs down into
    //    the stall below while it is open; the hand's broom then sweeps the 1.5 m in front of it towards it twice (a stagger
    //    towards the hole, once a stroke). This object sits at the section's origin.
    public sealed class HayHatches : MonoBehaviour, IRampartPreview, IStablesPicture
    {
        [SerializeField] Collider[] lids = new Collider[0];
        [SerializeField] Transform[] lidPictures = new Transform[0];      // hinged at the hatch's south edge (local +z across it)
        [SerializeField] GameObject[] rims = new GameObject[0];
        [SerializeField] Transform[] brooms = new Transform[0];           // the broom's head, swept along z
        [SerializeField] float walkX0 = -37f, walkX1 = -33f, floorY = 6.6f, push = 3.5f, lift = .8f;

        readonly Collider[] near = new Collider[32];
        HashSet<ImportedObstacleActor>[] sweptBy = new HashSet<ImportedObstacleActor>[0];   // [hatch]: pushed this stroke
        long[] sweptStroke = new long[0];
        float[] sweptAlong = new float[0];                                                   // [hatch]: the head at the last tick

        public int Count => lids.Length;
        // For the pictures (KnightStablesFx): lid i's hinge, its creak rim, its broom's head.
        public Transform Lid(int i) => i >= 0 && i < lidPictures.Length ? lidPictures[i] : null;
        public GameObject Rim(int i) => i >= 0 && i < rims.Length ? rims[i] : null;
        public Transform Broom(int i) => i >= 0 && i < brooms.Length ? brooms[i] : null;
        // The broom's root over the walkway's boards at rest (KnightStablesBuilder.Hatches: LoftY + 0.12).
        public const float BroomY = .12f;

        public void Configure(Collider[] lidColliders, Transform[] lidHinges, GameObject[] creakRims, Transform[] broomHeads, float x0, float x1, float floor)
        {
            lids = lidColliders;
            lidPictures = lidHinges;
            rims = creakRims;
            brooms = broomHeads;
            walkX0 = x0;
            walkX1 = x1;
            floorY = floor;
        }

        public int State(int i, double time) => T.Hatch(i, time, out _);

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            if (sweptStroke.Length != lids.Length)
            {
                sweptStroke = new long[lids.Length];
                sweptAlong = new float[lids.Length];
                sweptBy = new HashSet<ImportedObstacleActor>[lids.Length];
                for (int i = 0; i < sweptStroke.Length; i++)
                {
                    sweptStroke[i] = long.MinValue;
                    sweptBy[i] = new HashSet<ImportedObstacleActor>();
                }
            }
            for (int i = 0; i < lids.Length; i++)
            {
                int s = T.Hatch(i, now, out _);
                if (lids[i] != null) lids[i].enabled = s <= 1;
                if (!ObstacleClock.Authority || s != 3) continue;
                float along = T.Broom(i, now, out _);
                long stroke = T.HatchStroke(i, now);
                if (stroke != sweptStroke[i])
                {
                    sweptStroke[i] = stroke;
                    sweptBy[i].Clear();
                    sweptAlong[i] = -T.BroomBack;
                }
                Sweep(i, sweptAlong[i], along);
                sweptAlong[i] = along;
            }
        }

        // R1072 12-18 (the user: "빗자루를 쓸고 있어도 콜라이더 판정이 잘 안 될 때 있음"): the stroke's push goes where its
        // head goes. It was one look over the whole 1.5 m on the stroke's first tick - whoever stepped in a moment later
        // was swept through by the broom and never pushed. Now every tick of the stroke looks over the stretch the head
        // has passed since the last (its 0.25 m depth and a margin each side, the walkway's width, 2 m up), and pushes each
        // character once a stroke: north, over the hole.
        void Sweep(int i, float from, float to)
        {
            float z0 = T.HatchZ[i] - T.HatchL * .5f - T.SweepL - .3f;   // the head's rest (KnightStablesBuilder.Hatches)
            float a = z0 + Mathf.Min(from, to) - .3f, b = z0 + Mathf.Max(from, to) + .3f;
            Vector3 centre = new Vector3((walkX0 + walkX1) * .5f, floorY + 1f, (a + b) * .5f), half = new Vector3((walkX1 - walkX0) * .5f, 1f, (b - a) * .5f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = transform.TransformDirection(new Vector3(0f, lift, push));
            var swept = sweptBy[i];
            for (int k = 0; k < n; k++)
            {
                var actor = ImportedObstacleActor.Find(near[k]);
                if (actor == null || !actor.CanReceiveObstacle || !swept.Add(actor)) continue;
                actor.AddObstacleHit(hit, 0f);
                Pushed?.Invoke(actor);
            }
        }

        // R1072 12-19: a pawn a broom pushed towards its hole, on the PC that gave the push (KnightStablesSound sends it on
        // as a course hit, so every PC hears it).
        public event Action<ImportedObstacleActor> Pushed;

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            for (int i = 0; i < lids.Length; i++)
                if (lids[i] != null) lids[i].enabled = T.Hatch(i, time, out _) <= 1;
            PosePicture(time);
        }

        public void PosePicture(double time)
        {
            for (int i = 0; i < lids.Length; i++)
            {
                int s = T.Hatch(i, time, out float stroke);
                if (i < lidPictures.Length && lidPictures[i] != null)
                {
                    // R1072 12-18 (the warning without the red): the lid knocks down on its latch, harder as it nears opening
                    float creak = (float)T.Mod(time - T.HatchAt[i], T.HatchCycle) / T.Creak;
                    // R1072 (12-18 Steam test): the clock reduced in double first (online it is the Steam clock, ~1.8e9 s:
                    // as a float it moved in 128 s steps and the lid stood still at one tilt instead of knocking)
                    float jitter = s == 1 ? (1.5f + 4.5f * creak) * Mathf.Abs(Mathf.Sin((float)T.Mod(time, 3600.0) * 34f + i * 1.7f)) : 0f;
                    lidPictures[i].localRotation = Quaternion.Euler(s >= 2 ? 88f : jitter, 0f, 0f);
                }
                if (i < rims.Length && rims[i] != null && rims[i].activeSelf != (s == 1)) rims[i].SetActive(s == 1);
                if (i < brooms.Length && brooms[i] != null)
                {
                    // R1072 12-18: wound up, swept, pulled back (KnightStablesTimes.Broom), never a jump back
                    float z0 = T.HatchZ[i] - T.HatchL * .5f - T.SweepL - .3f, along = T.Broom(i, time, out float up);
                    var p = brooms[i].localPosition;
                    brooms[i].localPosition = new Vector3(p.x, floorY + BroomY + up, z0 + along);
                }
            }
        }
    }

    // ③ A training knight: waits on its north pad until someone has stood on its top for KnMount seconds, then leaps the L
    //    over the ditch to its south pad and back (KnightStablesTimes.Ride); whoever stands on its top round its neck is
    //    carried (one kinematic body). As it lands, whoever stands on the pad - not on the knight - is stomped (knocked down
    //    outwards); its shadow on the pad shows for the last 0.8 s of the leap. Its flags go up (red) for the 0.8 s before
    //    it leaps from that pad. One of the three - from the round's seed, drawn again each time a stray comes home - is the
    //    stray: it lands on a stray spot in the north yard and shakes its riders off. Who stands where, and so when a knight sets off and where
    //    the stray goes, is judged only by the PC that simulates the characters (ObstacleClock.Authority); each knight's
    //    ride goes to the others in NetBytes (when it set off, and its spot) for the pictures.
    public sealed class TrainingKnight : RampartMover, IStablesPicture, ISectionPart, ISectionNetPart
    {
        [SerializeField] int index;
        [SerializeField] GameObject shadowNorth, shadowSouth;
        [SerializeField] Transform flagNorth, flagSouth;
        [SerializeField] Renderer[] flagCloths = new Renderer[0];
        [SerializeField] Material flagDown, flagUp;
        [SerializeField] GameObject[] strayShadows = new GameObject[0];   // [spot]: its shadow on each stray spot
        [SerializeField] float stompPush = 4f, stompLift = 2f, knockdown = 1.2f, flagLow = 1.2f, flagHigh = 3.2f;
        [SerializeField] float shakePush = 4.5f, shakeLift = 3f, shakeDown = 1f;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ImportedObstacleActor> stomped = new HashSet<ImportedObstacleActor>();
        int lastPhase = -1, seed, spot = -1, lastSpot = -1;
        TrainingKnight[] mates;
        bool strays;
        float lastShake = -1f;
        double rideAt = double.NegativeInfinity, mountedSince = -1.0;   // Play: Time.timeAsDouble; edit mode: the picture's clock
        // R1194: a ride this PC only hears of (told) goes by the course's clock (leftAt), as everything else the host shows: it
        // stands when no word comes and jumps when that clock does. By this PC's own time it flew on alone through every pause -
        // a metre before its riders in 0.15 s - and went back at the next word.
        double leftAt = double.NegativeInfinity, drawn = double.PositiveInfinity, seen;
        bool told, held;
        double heldFor;
        int cuts;
        const double Leap = .25, HeldFor = .3;   // s of the course's clock: it has leapt (no device sweeps over so much either: Obstacle); the longest wait

        public int Index => index;
        public int Stomps { get; private set; }
        public int Shakes { get; private set; }
        public int Rides { get; private set; }
        public int Seed => seed;
        public int Spot => spot;   // the stray spot of its ride (-1: its south pad)
        public int StrayRides { get; private set; }     // its rides to a stray spot this round
        public int StrayReturns { get; private set; }   // ... and back home
        public double StrayAt { get; private set; } = double.NegativeInfinity;

        // The three, this one among them.
        TrainingKnight[] Mates()
        {
            if (mates == null || mates.Length == 0) mates = transform.parent != null ? transform.parent.GetComponentsInChildren<TrainingKnight>(true) : new[] { this };
            return mates;
        }

        // Strays come home this round, over the three: each draws the stray knight again.
        public int Draws
        {
            get { int n = 0; foreach (var m in Mates()) n += m.StrayReturns; return n; }
        }

        public int WildIndex => T.WildKnight(seed, Draws);
        public bool Wild => strays && WildIndex == index;
        public double RideAt { get { if (!Application.isPlaying) return rideAt; double u = Ridden(); return told ? Time.timeAsDouble - u : rideAt; } }

        // Seconds into its ride (Play). A PC that becomes the host goes on from where it drew it last, its riders with it,
        // however far the course's clock has jumped meanwhile; one that gives the part up goes on from there by that clock.
        // With a new host the others wait for its first word of it (HeldFor s of the clock at most): its ride set off later by as
        // much as its clock has leapt, and till they were told so they drew it seconds ahead, its riders left behind, and back
        // again. (Only then: where the line alone was silent, the riders leap with the clock, and so does it.)
        double Ridden()
        {
            if (ObstacleClock.Authority)
            {
                if (told) { told = false; rideAt = Time.timeAsDouble - drawn; }
                return drawn = Time.timeAsDouble - rideAt;
            }
            if (!told && double.IsInfinity(rideAt)) return Time.timeAsDouble - rideAt;   // none yet
            double now = ObstacleClock.Now;
            bool gaveUp = !told;
            if (gaveUp) Hear(now - drawn);
            double step = now - seen;
            seen = now;
            if (ObstacleClock.Cut(ref cuts) || gaveUp) { held = true; heldFor = HeldFor; }
            else if (held && step < Leap && (heldFor -= step) <= 0.0) Release(now);
            return held ? drawn : drawn = now - leftAt;
        }

        // The host's ride set off at `left` on the course's clock.
        void Hear(double left)
        {
            leftAt = left;
            if (!told)
            {
                seen = ObstacleClock.Now;
                ObstacleClock.Cut(ref cuts);
            }
            told = true;
        }

        // Done waiting: where it is by now, not swept there.
        void Release(double now)
        {
            if (held && Math.Abs(now - leftAt - drawn) > .2) put = true;
            held = false;
        }

        // The section's seed picks the knight that strays this round, and its spots (the same on every PC); a new round
        // starts every knight on its north pad.
        public void OnSection(PawnRushSection section) => UseSeed(section.Seed);

        public void UseSeed(int s)
        {
            seed = s;
            strays = true;
            rideAt = leftAt = double.NegativeInfinity;
            told = held = false;
            mountedSince = -1.0;
            spot = lastSpot = -1;
            Rides = StrayRides = StrayReturns = 0;
            StrayAt = double.NegativeInfinity;
        }

        public void Configure(int i, GameObject shadowN, GameObject shadowS, GameObject[] shadowsStray, Transform flagN, Transform flagS, Renderer[] cloths, Material down, Material up)
        {
            index = i;
            strayShadows = shadowsStray;
            shadowNorth = shadowN;
            shadowSouth = shadowS;
            flagNorth = flagN;
            flagSouth = flagS;
            flagCloths = cloths;
            flagDown = down;
            flagUp = up;
        }

        // Edit mode only (the validation's pictures): as if it had set off at `start` on the picture's clock, to `straySpot`.
        public void PretendRide(double start, int straySpot)
        {
            if (Application.isPlaying) return;
            rideAt = start;
            spot = straySpot;
        }

        // Seconds into its ride: in Play by the game's time (the rides are the characters' doing, not the clock's; on a PC that
        // only hears of them by the course's: Ridden), in edit mode by the picture's clock.
        double U(double time) => Application.isPlaying ? Ridden() : time - rideAt;

        public int Phase(double time) => T.Ride(index, U(time), spot, out _, out _);

        public Vector3 Base(double time)
        {
            T.Ride(index, U(time), spot, out Vector3 at, out _);
            return at;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            int p = T.Ride(index, U(time), spot, out Vector3 at, out float left);
            var home = T.PadNorth[index];
            offset = new Vector3(at.x - home.x, at.y, at.z - home.y);
            turn = Quaternion.identity;
            if (spot < 0 || p != 3) return;
            T.Shake(T.KnStandS - left, out float tiltX, out float tiltZ, out float hop);
            offset.y += hop;
            turn = Quaternion.Euler(tiltX, 0f, tiltZ);
        }

        // A point of the section frame, in the world (the knight was built on its north pad, unturned).
        Vector3 World(float x, float y, float z)
        {
            var home = T.PadNorth[index];
            return StartPosition + StartRotation * new Vector3(x - home.x, y, z - home.y);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            double now = Time.timeAsDouble;
            int p = T.Ride(index, Ridden(), spot, out _, out float left);
            bool landed = lastPhase >= 0 && p != lastPhase && (p == 0 || p == 3);
            bool home = lastPhase == 5 && p == 0;
            lastPhase = p;
            if (!ObstacleClock.Authority) return;
            if (home && spot >= 0) StrayReturns++;   // a stray home: the stray knight is drawn again
            if (spot >= 0 && p == 3) ShakeOff(T.KnStandS - left);
            else lastShake = -1f;
            if (p == 0) Mount(now);
            if (!landed) return;
            Vector2 pad = p == 3 ? (spot >= 0 ? T.Stray[spot] : T.PadSouth[index]) : T.PadNorth[index];
            Vector3 foot = World(pad.x, 0f, pad.y), up = StartRotation * Vector3.up;
            stomped.Clear();
            int n = Physics.OverlapSphereNonAlloc(foot + up * .9f, T.StompR, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !stomped.Add(actor)) continue;
                Vector3 d = actor.Position - foot;
                if (Vector3.Dot(d, up) > .6f) continue;   // a rider, on the knight's top
                Vector3 away = Vector3.ProjectOnPlane(d, up);
                away = away.sqrMagnitude > 1e-4f ? away.normalized : StartRotation * Vector3.back;
                actor.AddObstacleHit(away * stompPush + up * stompLift, knockdown);
                Stomps++;
                Stomped?.Invoke(actor);
            }
        }

        // R1072 12-19 (KnightStablesSound): a pawn stomped as it landed, on the PC that gave the knock (sent on as a course
        // hit, so every PC hears it); where it leaps from and lands (north: its home pad; south: its south pad or this
        // ride's stray spot), and its flags.
        public event Action<ImportedObstacleActor> Stomped;

        public Vector3 PadWorld(bool north)
        {
            Vector2 pad = north ? T.PadNorth[index] : (spot >= 0 ? T.Stray[spot] : T.PadSouth[index]);
            return World(pad.x, 0f, pad.y);
        }

        public Transform FlagPole(bool north) => north ? flagNorth : flagSouth;

        // Waiting on its north pad: once someone has stood on its top for KnMount seconds (and it has rested KnRest since
        // it came home) it sets off - the stray to a stray spot other than its last.
        void Mount(double now)
        {
            if (now < rideAt + T.KnRide + T.KnRest || Riders() == 0) { mountedSince = -1.0; return; }
            if (mountedSince < 0.0) { mountedSince = now; return; }
            if (now - mountedSince < T.KnMount) return;
            mountedSince = -1.0;
            Rides++;
            spot = -1;
            if (Wild)
            {
                // The ring's last stray spot (whichever knight went), and its count of stray rides.
                int last = -1, n = 0;
                double latest = double.NegativeInfinity;
                foreach (var m in Mates())
                {
                    n += m.StrayRides;
                    if (m.StrayAt > latest) { latest = m.StrayAt; last = m.lastSpot; }
                }
                spot = T.WildSpot(seed, n + 1, last);
                lastSpot = spot;
                StrayRides++;
                StrayAt = now;
            }
            rideAt = now;
        }

        // Characters standing on its top (their feet - ImportedObstacleActor.Position - at its top, within it) - not those on
        // its step or beside it.
        int Riders()
        {
            Vector3 up = transform.up, axis = transform.position;
            int n = Physics.OverlapSphereNonAlloc(axis + up * (KnightStablesBuilder.KnTop + .9f), KnightStablesBuilder.KnTopD * .5f + .6f, near, ~0, QueryTriggerInteraction.Ignore), count = 0;
            stomped.Clear();
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !stomped.Add(actor)) continue;
                Vector3 d = actor.Position - axis;
                if (Vector3.Dot(d, up) < KnightStablesBuilder.KnTop - .2f || Vector3.ProjectOnPlane(d, up).magnitude > KnightStablesBuilder.KnTopD * .5f + .1f) continue;
                count++;
            }
            return count;
        }

        // The straying knight's bucks: at each of ShakeKicks, whoever is on its top is thrown off outwards and knocked
        // down - the hit lets go of every hold (a grab on its neck too).
        void ShakeOff(float u)
        {
            float before = lastShake;
            lastShake = u;
            bool kick = false;
            foreach (float k in T.ShakeKicks) kick |= before >= 0f && before < k && u >= k;
            if (!kick) return;
            Vector3 up = transform.up, axis = transform.position;
            stomped.Clear();
            int n = Physics.OverlapSphereNonAlloc(axis + up * (KnightStablesBuilder.KnTop + .9f), KnightStablesBuilder.KnTopD * .5f + .6f, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !stomped.Add(actor)) continue;
                Vector3 d = actor.Position - axis;
                if (Vector3.Dot(d, up) < KnightStablesBuilder.KnStep) continue;   // on the ground by it, not on it
                Vector3 away = Vector3.ProjectOnPlane(d, up);
                away = away.sqrMagnitude > 1e-4f ? away.normalized : transform.right;
                actor.AddObstacleHit(away * shakePush + up * shakeLift, shakeDown);
                Shakes++;
            }
        }

        // ------------------------------------------------------------------ online

        // R1194: the moment it set off, on the course's own clock in 10 ms steps (12 bits: every 40.95 s round again, a ride is
        // 10.6), over its spot + 1 (4 bits). It was tenths of a second since it set off, dated by when the word came and kept up
        // to 0.3 s off: a leap is 7 m/s, so the knight flew up to a metre behind the riders the host shows on it.
        const int Waits = 4095;

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block)
        {
            double u = Ridden();
            bool rides = u >= 0.0 && u < T.KnRide;
            int at = rides ? (int)(Math.Floor((ObstacleClock.Now - u) * 100.0 + .5) % Waits) : Waits;
            block.U16((spot + 1) << 12 | at);
        }

        // Not the host: the host's ride, for the pictures (and the body's pose: the riders are the host's).
        public void ReadNet(ref NetBlock block)
        {
            int word = block.ReadU16(), at = word & 4095, s = (word >> 12) - 1;
            double now = ObstacleClock.Now, u = Ridden();
            if (at == Waits)
            {
                if (u >= 0.0 && u < T.KnRide - .5) { rideAt = leftAt = double.NegativeInfinity; put = true; }   // the host's ride is over
                held = false;
                return;
            }
            double ago = (now * 100.0 - at) % Waits;
            if (ago > Waits - 100) ago -= Waits;   // (just ahead of this PC's clock)
            double left = now - ago * .01;
            if (told && s == spot && Math.Abs(leftAt - left) <= .02)
            {
                // The same ride, in steps of 10 ms: a little nearer to what is said at every word (15 cm off all the way where the
                // first word was the one that was out).
                leftAt += (left - leftAt) * .1;
                Release(now);
                return;
            }
            // A ride first heard of well after its leap began (someone who joins in the middle of it): it is put where it is by
            // now, not swept there from its pad.
            if (ago * .01 > T.KnFlag + .3 && !(Math.Abs(u - ago * .01) <= .3)) put = true;
            held = false;
            Hear(left);
            spot = s;
        }

        bool put;   // the next step is a cut (the host's word moved it, not its ride)

        protected override bool JumpsBetween(double from, double to)
        {
            if (!put) return false;
            put = false;
            return true;
        }

        // ------------------------------------------------------------------ pictures

        void LateUpdate() => PosePicture(0.0);

        public void PosePicture(double time)
        {
            int p = T.Ride(index, U(time), spot, out _, out float left);
            bool toSouth = p == 2 && left < T.StompShadow && spot < 0, toNorth = p == 5 && left < T.StompShadow;
            if (shadowSouth != null && shadowSouth.activeSelf != toSouth) shadowSouth.SetActive(toSouth);
            if (shadowNorth != null && shadowNorth.activeSelf != toNorth) shadowNorth.SetActive(toNorth);
            for (int i = 0; i < strayShadows.Length; i++)
            {
                bool on = p == 2 && left < T.StompShadow && spot == i;
                if (strayShadows[i] != null && strayShadows[i].activeSelf != on) strayShadows[i].SetActive(on);
            }
            // R1072 12-18: run up and lowered (T.Flag), no longer jumping between the two heights
            float hN = T.Flag(p, left, true, spot, out _), hS = T.Flag(p, left, false, spot, out _);
            Raise(flagNorth, hN);
            Raise(flagSouth, hS);
            for (int i = 0; i < flagCloths.Length; i++)
            {
                bool up = (i == 0 ? hN : hS) > .5f;
                var m = up ? flagUp : flagDown;
                if (flagCloths[i] != null && m != null) flagCloths[i].sharedMaterial = m;
            }
        }

        void Raise(Transform flag, float up)
        {
            if (flag == null) return;
            var at = flag.localPosition;
            flag.localPosition = new Vector3(at.x, Mathf.LerpUnclamped(flagLow, flagHigh, up), at.z);
        }

        // R1072 12-18: the flags' hoist (0 down .. 1 up) and seconds since each reached the top (KnightStablesTrainerFlag)
        public float FlagState(double time, bool north, out float snap)
        {
            int p = T.Ride(index, U(time), spot, out _, out float left);
            return T.Flag(p, left, north, spot, out snap);
        }
    }

    // ④ The forge chimneys: each vent glows red (the warning), then its sparks sweep the 3 m of catwalk in front of it west
    //    (a knockdown push, once a gust) - down the roof into the gutter, where the sweep's ladder at that chimney goes back
    //    up. This object sits at the section's origin.
    public sealed class ForgeChimneys : MonoBehaviour, IRampartPreview, IStablesPicture
    {
        [SerializeField] Renderer[] vents = new Renderer[0];
        [SerializeField] GameObject[] sparks = new GameObject[0];
        [SerializeField] Material ventRest, ventGlow;
        [SerializeField] float walkX0 = 34f, walkX1 = 36f, floorY = 7f, push = 6f, lift = 1.5f, knockdown = 1.2f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> swept = new HashSet<ImportedObstacleActor>();
        long[] sweptGust = new long[0];

        public int Count => vents.Length;
        public int Gusts { get; private set; }

        // R1072 12-17 (the user: "굴뚝 불티 맞을 때 그냥 밀려 나는 느낌 ... 레그돌이랑 불티 사이 물리엔진에 상호작용을 넣어"):
        // whom a gust has just swept (chimney, the body, the push), on the PC that judges - the host online, where the
        // ragdolls are simulated. KnightStablesFx turns the even push into a tumble there; its hit is unchanged.
        public static event Action<ForgeChimneys, int, GameObject, Vector3> Swept;

        public void Configure(Renderer[] ventPictures, GameObject[] sparkSheets, Material rest, Material glow, float x0, float x1, float floor)
        {
            vents = ventPictures;
            sparks = sparkSheets;
            ventRest = rest;
            ventGlow = glow;
            walkX0 = x0;
            walkX1 = x1;
            floorY = floor;
        }

        public int State(int i, double time) => T.Chimney(i, time);

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            if (sweptGust.Length != vents.Length)
            {
                sweptGust = new long[vents.Length];
                for (int i = 0; i < sweptGust.Length; i++) sweptGust[i] = long.MinValue;
            }
            for (int i = 0; i < vents.Length; i++)
            {
                if (T.Chimney(i, now) != 2) continue;
                long gust = T.ChimneyGust(i, now);
                if (gust != sweptGust[i]) { sweptGust[i] = gust; swept.Clear(); Gusts++; }
                // Through the whole gust: whoever steps into it is swept too (each once a gust).
                float z = T.ChimneyZ[i];
                Vector3 centre = new Vector3((walkX0 + walkX1) * .5f, floorY + 1f, z), half = new Vector3((walkX1 - walkX0) * .5f + .1f, 1f, T.GustL * .5f);
                int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                Vector3 hit = transform.TransformDirection(new Vector3(-push, lift, 0f));
                for (int k = 0; k < n; k++)
                {
                    var actor = ImportedObstacleActor.Find(near[k]);
                    if (actor == null || !actor.CanReceiveObstacle || !swept.Add(actor)) continue;
                    actor.AddObstacleHit(hit, knockdown);
                    Swept?.Invoke(this, i, actor.gameObject, hit);
                }
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            for (int i = 0; i < vents.Length; i++)
            {
                int s = T.Chimney(i, time);
                var m = s >= 1 ? ventGlow : ventRest;
                if (vents[i] != null && m != null) vents[i].sharedMaterial = m;
                if (i < sparks.Length && sparks[i] != null && sparks[i].activeSelf != (s == 2)) sparks[i].SetActive(s == 2);
            }
        }
    }

    // ⑤ The tack wall: fifteen harness straps on the tower's south face, the only holds on it (the plaster cannot be
    //    climbed). A strap the pole hooks jingles (red, the warning); lifted away it cannot be held for 4 s, and whoever held
    //    it is let go (RampartShake: drop, once a lift). This object sits at the section's origin.
    public sealed class TackWall : MonoBehaviour, IRampartPreview, IStablesPicture
    {
        [SerializeField] Collider[] straps = new Collider[0];   // [col * TackRows + row]
        [SerializeField] Renderer[] pictures = new Renderer[0];
        [SerializeField] Material hung, hooked;
        [SerializeField] Transform pole;                         // the groom's pole tip, over the hook he works
        [SerializeField] Vector3[] hooks = new Vector3[0];       // each hook, section frame
        [SerializeField] float push = 1.5f;
        [SerializeField] Collider[] gaps = new Collider[0];     // [col * TackRows + row]: between col and col + 1

        readonly HashSet<ICharacterDriver> shaken = new HashSet<ICharacterDriver>();
        long[] lifted = new long[0];
        bool primed;

        public int Count => straps.Length;
        public int Drops { get; private set; }

        // R1072 12-19 (the user: "확인 5번 사운드"): whom the wall has just let go - at a lift or from an empty strap - on the
        // PC that judges (the host online). KnightStablesSound sends it on as a course hit, so every PC hears the strap slip.
        public event Action<GameObject> LetGo;

        public void Configure(Collider[] strapColliders, Renderer[] strapPictures, Material hungMaterial, Material hookedMaterial, Transform poleTip, Vector3[] hookPoints)
        {
            straps = strapColliders;
            pictures = strapPictures;
            hung = hungMaterial;
            hooked = hookedMaterial;
            pole = poleTip;
            hooks = hookPoints;
        }

        public int State(int k, double time) => T.Tack(k / T.TackRows, k % T.TackRows, time);

        // R1072 12-19 (the user: "옆으로 이동도 할 수 있게 해"): the unseen holds filling the gaps between two columns' straps
        // (KnightStablesBuilder.Tack), so a climber goes along a row. A gap holds only while both straps beside it hang.
        public void Gaps(Collider[] fills) => gaps = fills ?? new Collider[0];

        void HoldGaps(double time)
        {
            for (int i = 0; i < gaps.Length; i++)
            {
                if (gaps[i] == null) continue;
                int c = i / T.TackRows, r = i % T.TackRows;
                gaps[i].enabled = T.Tack(c, r, time) != 2 && T.Tack(c + 1, r, time) != 2;
            }
        }

        // For the groom's picture (KnightStablesTackGroom, R1072 12-17): strap k's picture, its hook (world) and the
        // grey box's pole.
        public Renderer StrapPicture(int k) => k >= 0 && k < pictures.Length ? pictures[k] : null;
        public Vector3 HookWorld(int k) => transform.TransformPoint(k >= 0 && k < hooks.Length ? hooks[k] : Vector3.zero);
        public Transform Pole => pole;

        // R1072 12-18 (the user, a picture of the hooked harness glowing: "마구 금빛 연출 지워주고"): with the models on, the
        // hooked strap keeps its own look - the groom's pole on its hook and the harness swinging are the warning; the
        // warm glow over its models (KnightStablesDressing.Warn, from the hooked material) is gone. The grey box alone
        // still turns red. Set by the dressing.
        public bool PlainHook { get; set; }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            HoldGaps(now);
            if (lifted.Length != straps.Length) { lifted = new long[straps.Length]; primed = false; }
            for (int k = 0; k < straps.Length; k++)
            {
                int c = k / T.TackRows, r = k % T.TackRows, s = T.Tack(c, r, now);
                if (straps[k] != null) straps[k].enabled = s != 2;
                long lift = T.TackLift(c, r, now);
                // A strap already away when the clock starts lets nobody go; any other is let go at its next lift.
                if (!primed) { lifted[k] = s == 2 ? lift : lift - 1; continue; }
                if (s != 2 || lift == lifted[k]) continue;
                lifted[k] = lift;
                if (!ObstacleClock.Authority || straps[k] == null) continue;
                shaken.Clear();
                // Whoever has a hand or a part in the strap's place: on the face, 0.45 m out. The strap's own centre (its
                // box sits there): a collider switched off a line above has empty bounds (R1072 12-17).
                Vector3 centre = straps[k].transform.position + transform.TransformDirection(Vector3.back) * .45f;
                Drops += RampartShake.Off(centre, new Vector3(.7f, .6f, .55f), transform.rotation,
                                          transform.TransformDirection(new Vector3(0f, -.5f, -push)), 0f, shaken);
                foreach (var d in shaken)
                {
                    emptied[d] = Time.fixedTime;   // let go by the lift: not again at once (Empty)
                    if (d.FollowTarget != null) LetGo?.Invoke(d.FollowTarget.gameObject);
                }
            }
            if (primed && ObstacleClock.Authority) Empty(now);
            primed = true;
        }

        // R1072 12-18 (the user: "올라갈 때 판정이 지금 좋아서 문제야 판정을 좀 더 엄격하게 구별해줘"): a strap taken away
        // is no hold for its whole 4 s, not only at the lift. The climb holds on wherever two of the chest's three rays
        // (0.3 m across) find a strap, so a piece hugging the edge of the next strap - or reaching its hands up into the
        // gap - went on past an empty hook. Now whoever is on the wall (its body held kinematic by the climb) and has any
        // part in an empty strap's place (the strap's own 1.1 x 0.86 m on the face, 0.6 m out, 0.1 m of grace at its foot)
        // lets go, as at the lift - at most once in 0.8 s each. Pieces standing at the wall's foot are not touched.
        const float EmptyAgain = .8f;
        readonly Collider[] near = new Collider[32];
        readonly Dictionary<ICharacterDriver, float> emptied = new Dictionary<ICharacterDriver, float>();

        void Empty(double now)
        {
            float clock = Time.fixedTime;
            Vector3 down = transform.TransformDirection(new Vector3(0f, -.5f, -push));
            for (int k = 0; k < straps.Length; k++)
            {
                if (straps[k] == null || T.Tack(k / T.TackRows, k % T.TackRows, now) != 2) continue;
                var box = Slot(k);
                int n = Physics.OverlapBoxNonAlloc(box.center, box.extents, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var driver = near[i].GetComponentInParent<ICharacterDriver>();
                    if (driver == null || driver.FollowTarget == null) continue;
                    var body = driver.FollowTarget.GetComponent<Rigidbody>();
                    if (body == null || !body.isKinematic) continue;                    // not on the wall
                    if (emptied.TryGetValue(driver, out float at) && clock - at < EmptyAgain) continue;
                    var hits = near[i].GetComponentInParent<IHitReceiver>();
                    if (hits == null) continue;
                    emptied[driver] = clock;
                    hits.ApplyHit(down, 0f, 0f, true);
                    Drops++;
                    LetGo?.Invoke(driver.FollowTarget.gameObject);
                }
            }
        }

        // Strap k's place, world (centre, half sizes in the wall's frame): its box (the grey strap's own centre, the
        // collider being off) 1.1 m across, its row's height less 0.1 m at the foot, from the face 0.6 m out.
        Bounds Slot(int k)
        {
            var t = straps[k].transform;
            Vector3 face = transform.InverseTransformPoint(t.position);
            var local = new Vector3(face.x, face.y + .05f, face.z - .3f);
            return new Bounds(transform.TransformPoint(local), new Vector3(1.1f, KnightStablesBuilder.RowH - .14f, .6f));
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            for (int k = 0; k < straps.Length; k++)
                if (straps[k] != null) straps[k].enabled = State(k, time) != 2;
            HoldGaps(time);
            PosePicture(time);
        }

        public void PosePicture(double time)
        {
            int working = -1;
            for (int k = 0; k < straps.Length; k++)
            {
                int s = State(k, time);
                if (s == 1) working = k;
                if (k >= pictures.Length || pictures[k] == null) continue;
                pictures[k].enabled = s != 2;
                var m = s == 1 && !PlainHook ? hooked : hung;
                if (m != null) pictures[k].sharedMaterial = m;
            }
            if (pole != null && working >= 0 && working < hooks.Length) pole.localPosition = hooks[working] + new Vector3(0f, .1f, -.35f);
        }
    }
}
