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
        // 12-22, the user having seen it in Unity: "호랑이 애니메이션이 부자연스러워 지금 내려올 때 속도를 약간만 빠르게 해서
        // 속도감을 높여주고 올라갈 때는 너무 느려 ... 어느정도 정해진 경로로 움직이돼 꼭 지정된 경로로만 갈 필요는 없어 ... 먹잇감을
        // 잡을 때 발 디딤 없이 슉 가버리니 부자연스러워 차라리 90도 회전을 넣지 말고 먹잇감에 다가가면 속도를 약간 감속하면서
        // 먹잇감을 잡는 입으로 잡는 듯 하게". Down 9 m/s (8 before), up the lane 8.5 (6.5) and the bank 7.5 (4.5); off the mark at
        // TigVFrom, up to speed at TigAccel*, braked over the last metres at TigBrake* (the gallop's phase is the distance run,
        // so its paws never slide at any speed). No skid onto its side at the rail any more: it slows onto the meat lying on its
        // line and bites it (TigCatch: in at TigVCatch, stopped TigCatchSlide on), eats lying head-on at it, gets up and turns
        // round on the spot with its steps, the meat in its mouth (TigTurnRail: up over TigRiseFor, round to its right from
        // TigTurnFrom over TigTurnFor), and the winch pulls the meat from its mouth up the line; on the top it slows onto the
        // meat stopped there the same way (TigCatchTop). Each turn its own (a hash of the tiger and the turn, the same on every
        // PC): the wiggle TigBeat longer or shorter (eating at the rail as much shorter or longer: the turn's length is the
        // same), and each run strays off its line - one bow or an S, TigSwayMin .. TigSwayMost at most (TigSwayBent as much on
        // the two bent lines), none at its ends; and on those two it swings into the bend and out of it more gently than the
        // rope's line does (TigEasy: TigerLine) - along the line it spun at up to 270 degrees a second at the bank's foot.
        public const float TigWiggle = 1.2f, TigVDown = 9f, TigCatch = .45f, TigEatRail = 1.6f, TigTurnRail = 1f, TigVUp = 8.5f,
                           TigVBank = 7.5f, TigCatchTop = .4f, TigEatTop = 1.4f;
        public const float TigVFrom = 3f, TigAccelDown = 18f, TigAccelUp = 12f, TigBrakeDown = 12f, TigBrakeUp = 10f;
        public const float TigVCatch = 4.5f, TigCatchSlide = .9f, TigVCatchTop = 3f, TigCatchTopSlide = .45f;
        // (12-22, 5th pass) from the meal's crouch into the wiggle's and out of that into the sprint its middle's height
        // changes over TigLieFor s: in one step (0.16 m and 0.11 m) the picture, lifted back by the same, jumped with it
        // whenever a frame and a step did not line up (the body at 15.8 m/s on the online clock at 120 Hz).
        public const float TigLieFor = .3f;
        public const float TigRiseFor = .3f, TigTurnFrom = .25f, TigTurnFor = .6f;
        public const float TigBeat = .3f, TigSwayMin = .25f, TigSwayMost = .9f, TigSwayBent = .7f, TigEasy = .7f;
        // Grey box: a running tiger bowls over whoever it meets (6 m/s along its run, 2 up, down 1.6 s: with rolling and getting
        // up about the design's 3 s); turning round at the rail it shoves them away from it (TigShove).
        public const float TigPush = 6f, TigShove = 4f, TigLift = 2f, TigKnock = 1.6f, MeatV = 5f, WinchR = HillR + 5.6f;
        public static readonly int[] TigOrder = { 0, 3, 1, 4, 2, 5 };
        public static readonly float BankSlope = HillY / (HillR - BankFoot - BankRound);      // the straight middle's slope
        public static readonly float BankDeg = Mathf.Atan(BankSlope) * Mathf.Rad2Deg;
        // 12-22 (the user: "장치 판정 변경하고 남은 점 보완"): its middle on the hill top 0.3 m in from where its rump would be
        // over the crest's edge - the meat laid between its paws was 0.08 m from the winch's stand, now 0.38 m (its hind paws
        // are 0.66 m behind its middle, still on the flat top)
        public const float TigTopIn = .3f;
        public static readonly float TigTop = HillR + TigL * .5f - TigTopIn;    // its middle on the hill top
        // The meat lump: it slides down its line at MeatVDown ahead of the tiger (never less than MeatLead ahead of its mouth,
        // TigNose ahead of its middle) and stops at LumpRail, just short of its post by the rail; the tiger stops TigMeatRail
        // behind it, its bone between the forepaws and the mouth on the meat (rm_anim_tiger_bank.py MEAT_RAIL).
        // Pulled up from its mouth at MeatVUp, still MeatLead ahead, it eases to a stop at LumpTop over MeatSettle - between
        // the forepaws of the tiger stopped on the top (MEAT_TOP), clear of the winch's stand. A picture only (no collider,
        // nothing online); the tiger's meat is a copy of it while it is in its mouth or under its paws (TigerMotion).
        public const float TigNose = 2f, TigMeatRail = 1.85f, TigMeatTop = 1.5f, MeatLead = .8f, MeatLeadIn = .15f, MeatVDown = 7f,
                           MeatVUp = 7f, MeatSettle = .4f;
        public const float LumpRail = RailR + 1.15f;    // (at 1 m its tail's tip touched the post as it had turned round)
        public static readonly float TigStop = LumpRail + TigMeatRail;          // its middle when it has caught the meat at the rail
        public static readonly float LumpTop = TigTop + TigMeatTop;
        // A line's ground track: its bearing at radius r (straight across the lane, bending up the bank), its point.
        public static float LineBearing(int k, float r) => LineB[k] + LineBend[k] * Ease((r - BankFoot) / (TigTop - BankFoot));
        public static Vector3 LinePoint(int k, float r) => P(LineBearing(k, r), r);
        public static Vector3 LineGround(int k, float r, float above = 0f)
        {
            float b = LineBearing(k, r);
            return P(b, r, Ground(r, b) + above);
        }

        // Its heading at r going down (in toward the rail) or up.
        public static float LineYaw(int k, float r, bool down)
        {
            Vector3 d = LinePoint(k, r - .05f) - LinePoint(k, r + .05f);
            return YawOf(down ? d : -d);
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

        // Each line's two runs (12-22): the distance along its ground track against time, as tables - RunSteps + 1 even
        // distances, the time at each. Down from the top to TigCatchSlide short of its stop; up from its stop to
        // TigCatchTopSlide short of the top. The speed at a distance is the least of: off the mark (TigVFrom, then TigAccel*),
        // the run's own (up: the lane's, then the bank's over the bank's rounded foot) and braking to the catch (TigBrake*).
        const int RunSteps = 600;
        public static readonly float[] TigRunDownLength = EachLine(k => LineDistance(k, TigStop + TigCatchSlide));
        public static readonly float[] TigRunUpLength = EachLine(k => LineDistance(k, TigStop) - LineDistance(k, TigTop - TigCatchTopSlide));
        static readonly float[][] DownTime = EachRun(false), UpTime = EachRun(true);

        static float[][] EachRun(bool up)
        {
            var all = new float[LineB.Length][];
            for (int k = 0; k < all.Length; k++)
            {
                float length = up ? TigRunUpLength[k] : TigRunDownLength[k], fromTop = LineDistance(k, TigStop);
                var t = new float[RunSteps + 1];
                for (int i = 0; i < RunSteps; i++)
                {
                    float d = (i + .5f) * length / RunSteps;
                    t[i + 1] = t[i] + length / RunSteps / RunSpeed(k, up, d, length, fromTop);
                }
                all[k] = t;
            }
            return all;
        }

        static float RunSpeed(int k, bool up, float d, float length, float fromTop)
        {
            float off = Mathf.Sqrt(TigVFrom * TigVFrom + 2f * (up ? TigAccelUp : TigAccelDown) * d);
            float end = up ? TigVCatchTop : TigVCatch;
            float brake = Mathf.Sqrt(end * end + 2f * (up ? TigBrakeUp : TigBrakeDown) * Mathf.Max(0f, length - d));
            float own = TigVDown;
            if (up) own = Mathf.Lerp(TigVUp, TigVBank, Ease((LineRadius(k, fromTop - d) - (BankFoot - .75f)) / 1.5f));
            return Mathf.Min(own, Mathf.Min(off, brake));
        }

        // The distance run (m) s seconds into a run, from its table.
        static float RunDistance(float[] time, float length, float s)
        {
            if (s <= 0f) return 0f;
            if (s >= time[RunSteps]) return length;
            int lo = 0, hi = RunSteps;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (time[mid] <= s) lo = mid; else hi = mid;
            }
            return length * (lo + (s - time[lo]) / Mathf.Max(1e-6f, time[hi] - time[lo])) / RunSteps;
        }

        // Each line's runs and turn (the bent ones are longer); the plain names are line 1's.
        public static readonly float[] TigRunDownOf = EachLine(k => DownTime[k][RunSteps]);
        public static readonly float[] TigRunUpOf = EachLine(k => UpTime[k][RunSteps]);
        public static readonly float[] TigCycleOf = EachLine(k => TigWiggle + TigRunDownOf[k] + TigCatch + TigEatRail + TigTurnRail + TigRunUpOf[k] + TigCatchTop + TigEatTop);
        public static readonly float TigRunDown = TigRunDownOf[0], TigRunUp = TigRunUpOf[0], TigCycle = TigCycleOf[0];

        public static float TigOff(int k) => Array.IndexOf(TigOrder, k) * TigCycleOf[k] / LineB.Length;

        // Which turn of its cycle tiger k is in at time t (counted from its offset), and a number 0 .. 1 for it (salted).
        public static long TigerTurn(int k, double t) => (long)Math.Floor((t - TigOff(k)) / TigCycleOf[k]);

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

        // How much longer this turn's wiggle is (s, - shorter; eating at the rail as much shorter).
        public static float TigerBeat(int k, long turn) => (TigerHash(k, turn, 0) * 2f - 1f) * TigBeat;

        // How far run `up` of tiger k's turn strays off its line at radius r (m, to the line's right going down): one bow
        // (sin^2) or an S (sin 2x sin x, scaled to the same most), none at the run's two ends and level into them.
        public static float TigerSway(int k, long turn, bool up, float r)
        {
            float lo = up ? TigStop : TigStop + TigCatchSlide, hi = up ? TigTop - TigCatchTopSlide : TigTop;
            float x = Mathf.Clamp01((r - lo) / (hi - lo)), s = Mathf.Sin(Mathf.PI * x);
            int salt = up ? 2 : 1;
            float most = Mathf.Lerp(TigSwayMin, TigSwayMost, TigerHash(k, turn, salt)) * (TigerHash(k, turn, salt + 10) < .5f ? -1f : 1f);
            if (LineBend[k] != 0f) most *= TigSwayBent;
            return most * (TigerHash(k, turn, salt + 20) < .5f ? s * s : 1.3f * Mathf.Sin(2f * Mathf.PI * x) * s);
        }

        // The line a tiger runs by: the rope's, but easing into and out of a bend (at the bank's foot and the top it is on it).
        static Vector3 TigerLine(int k, float r)
        {
            float x = Mathf.Clamp01((r - BankFoot) / (TigTop - BankFoot)), soft = x * x * x * (x * (6f * x - 15f) + 10f);
            return P(LineB[k] + LineBend[k] * Mathf.Lerp(Ease(x), soft, TigEasy), r);
        }

        // Each run's own track (12-22): the distance over the ground - the slope and the sway too - from the run's start, at
        // RunTrackSteps + 1 even radii, for the last turns asked for. The run's table says how far it is through its run (its
        // line's length); the same share of the track is run, so it goes over the ground at an even speed whatever way it
        // takes, and the gallop's phase is the ground covered: a paw never slides.
        sealed class Track { public long turn = long.MinValue; public readonly float[] d = new float[RunTrackSteps + 1]; }
        const int RunTrackSteps = 160, TurnsKept = 4;
        static readonly Track[] Tracks = new Track[LineB.Length * 2 * TurnsKept];

        static float RunFrom(bool up) => up ? TigStop : TigTop;
        static float RunTo(bool up) => up ? TigTop - TigCatchTopSlide : TigStop + TigCatchSlide;

        static float[] TrackOf(int k, long turn, bool up)
        {
            int at = (k * 2 + (up ? 1 : 0)) * TurnsKept + (int)(turn & (TurnsKept - 1));
            var one = Tracks[at] ?? (Tracks[at] = new Track());
            if (one.turn == turn) return one.d;
            Vector3 last = Vector3.zero;
            for (int i = 0; i <= RunTrackSteps; i++)
            {
                float r = Mathf.Lerp(RunFrom(up), RunTo(up), i / (float)RunTrackSteps);
                Vector3 p = TigerAt(k, r, TigerSway(k, turn, up, r));
                one.d[i] = i == 0 ? 0f : one.d[i - 1] + (p - last).magnitude;
                last = p;
            }
            one.turn = turn;
            return one.d;
        }

        // Its radius when it has run a share (0 .. 1) of this turn's track.
        static float TrackRadius(int k, long turn, bool up, float share)
        {
            var d = TrackOf(k, turn, up);
            float want = Mathf.Clamp01(share) * d[RunTrackSteps];
            int lo = 0, hi = RunTrackSteps;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (d[mid] <= want) lo = mid; else hi = mid;
            }
            return Mathf.Lerp(RunFrom(up), RunTo(up), (lo + (want - d[lo]) / Mathf.Max(1e-5f, d[hi] - d[lo])) / RunTrackSteps);
        }

        // The distance it has run over the ground at r in this turn's run (m, from the run's start) - the gallop's phase.
        public static float TigerTrack(int k, long turn, bool up, float r)
        {
            var d = TrackOf(k, turn, up);
            float f = Mathf.Clamp01((r - RunFrom(up)) / (RunTo(up) - RunFrom(up))) * RunTrackSteps;
            int i = Mathf.Min((int)f, RunTrackSteps - 1);
            return Mathf.Lerp(d[i], d[i + 1], f - i);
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

        public enum TigerDoes { Wiggle, Down, Catch, EatRail, TurnRail, Up, CatchTop, EatTop }

        // Tiger k at time t: its middle's radius on its line, its yaw and pitch (head down the bank: +), how low it lies (0
        // standing .. 1 lying), and the meat lump's radius (NaN: the tiger has it). One turn (about 11.8 s on a straight
        // line): crouched on the hill top wiggling its rump while the lump starts down; a sprint down the bank and across the
        // lane, slowing onto the meat at the rail and biting it; eating it lying there; up and round on the spot with it in
        // its mouth; the winch pulls it out up the line and the tiger runs after it, back across the lane and up the bank,
        // slowing onto it on the top; eating there and turning round. All on the double clock wound into the cycle, then
        // float (PITFALLS 158).
        public static TigerDoes Tiger(int k, double t, out float r, out float yaw, out float pitch, out float lie, out float meat) =>
            Tiger(k, t, out r, out yaw, out pitch, out lie, out meat, out _, out _, out _);

        // ... and how far its middle is off its line (m, to the line's right going down: TigerSway; TigerAt puts it there).
        public static TigerDoes Tiger(int k, double t, out float r, out float yaw, out float pitch, out float lie, out float meat, out float side) =>
            Tiger(k, t, out r, out yaw, out pitch, out lie, out meat, out side, out _, out _);

        // ... and the time into its stage and the stage's length this turn (s).
        public static TigerDoes Tiger(int k, double t, out float r, out float yaw, out float pitch, out float lie, out float meat, out float side,
                                      out float age, out float length)
        {
            float b = LineB[k];
            double since = t - TigOff(k);
            long turn = (long)Math.Floor(since / TigCycleOf[k]);
            float u = (float)Mod(since, TigCycleOf[k]);
            float beat = TigerBeat(k, turn), wiggle = TigWiggle + beat, eatRail = TigEatRail - beat;
            pitch = 0f;
            lie = 0f;
            side = 0f;
            meat = float.NaN;
            if (u < wiggle)
            {
                age = u; length = wiggle;
                r = TigTop; lie = Mathf.Lerp(.6f, .25f, Ease(u / TigLieFor)); OwnPose(k, r, true, out yaw, out pitch);
                meat = Mathf.Max(LumpRail, HillR - u * MeatVDown);     // from under its chin, where it dropped it
                return TigerDoes.Wiggle;
            }
            u -= wiggle;
            if (u < TigRunDownOf[k])
            {
                age = u; length = TigRunDownOf[k];
                lie = .25f * (1f - Ease(u / TigLieFor));
                r = TrackRadius(k, turn, false, RunDistance(DownTime[k], TigRunDownLength[k], u) / TigRunDownLength[k]);
                RunPose(k, turn, false, r, out side, out yaw, out pitch);
                meat = Mathf.Max(LumpRail, Mathf.Min(HillR - (wiggle + u) * MeatVDown, r - TigNose - MeatLead));
                return TigerDoes.Down;
            }
            u -= TigRunDownOf[k];
            if (u < TigCatch)
            {
                // slowing onto the meat: in at TigVCatch, stopped TigCatchSlide on, lying down as it bites
                age = u; length = TigCatch;
                r = TigStop + TigCatchSlide - Slid(u, TigVCatch, TigCatchSlide); yaw = YawIn(b); lie = Ease((u - .18f) / .27f);
                meat = LumpRail;
                return TigerDoes.Catch;
            }
            u -= TigCatch;
            if (u < eatRail)
            {
                age = u; length = eatRail;
                r = TigStop; yaw = YawIn(b); lie = 1f;
                return TigerDoes.EatRail;
            }
            u -= eatRail;
            if (u < TigTurnRail)
            {
                // up, and round to its right on the spot (the clip steps its paws as the body turns over them)
                age = u; length = TigTurnRail;
                r = TigStop; yaw = YawIn(b) + 180f * Ease((u - TigTurnFrom) / TigTurnFor); lie = 1f - Ease(u / TigRiseFor);
                return TigerDoes.TurnRail;
            }
            u -= TigTurnRail;
            if (u < TigRunUpOf[k])
            {
                age = u; length = TigRunUpOf[k];
                r = TrackRadius(k, turn, true, RunDistance(UpTime[k], TigRunUpLength[k], u) / TigRunUpLength[k]);
                RunPose(k, turn, true, r, out side, out yaw, out pitch);
                meat = LumpUp(k, u, r, yaw, side);
                return TigerDoes.Up;
            }
            u -= TigRunUpOf[k];
            if (u < TigCatchTop)
            {
                age = u; length = TigCatchTop;
                r = TigTop - TigCatchTopSlide + Slid(u, TigVCatchTop, TigCatchTopSlide);
                OwnPose(k, r, false, out yaw, out pitch); lie = .6f * Ease((u - .1f) / .25f);
                meat = LumpUp(k, TigRunUpOf[k] + u, r, yaw, 0f);
                return TigerDoes.CatchTop;
            }
            u -= TigCatchTop;
            age = u; length = TigEatTop;
            r = TigTop; lie = .6f;
            OwnPose(k, r, false, out float upYaw, out float upPitch);
            float round = 180f * Ease((u - (TigEatTop - .5f)) / .5f);
            yaw = upYaw + round;
            pitch = upPitch * Mathf.Cos(round * Mathf.Deg2Rad);
            return TigerDoes.EatTop;
        }

        // How far it has slid s seconds into a catch: in at v, braking evenly to a stop `slide` on.
        public static float Slid(float s, float v, float slide)
        {
            float stop = 2f * slide / v;
            if (s >= stop) return slide;
            return v * s - v * v / (4f * slide) * s * s;
        }

        // Its yaw and pitch at r on this turn's run, from the strayed track (its heading and the ground along it).
        static void RunPose(int k, long turn, bool up, float r, out float side, out float yaw, out float pitch)
        {
            side = TigerSway(k, turn, up, r);
            float r0 = r - .1f, r1 = r + .1f;
            Along(TigerAt(k, r0, TigerSway(k, turn, up, r0)), TigerAt(k, r1, TigerSway(k, turn, up, r1)), !up, out yaw, out pitch);
        }

        // ... and where it does not run, on its own line (TigerLine), facing down or up it.
        static void OwnPose(int k, float r, bool down, out float yaw, out float pitch) =>
            Along(TigerAt(k, r - .1f, 0f), TigerAt(k, r + .1f, 0f), down, out yaw, out pitch);

        static void Along(Vector3 lo, Vector3 hi, bool down, out float yaw, out float pitch)
        {
            yaw = YawOf(down ? lo - hi : hi - lo);
            float deg = Mathf.Atan2(hi.y - lo.y, new Vector2(hi.x - lo.x, hi.z - lo.z).magnitude) * Mathf.Rad2Deg;
            pitch = down ? deg : -deg;
        }

        // Where tiger k's middle is: its radius on its line (TigerLine) and how far off it (Tiger's side: to the line's right
        // going down), on the ground and `above` it.
        public static Vector3 TigerAt(int k, float r, float side, float above = 0f)
        {
            Vector3 p = TigerLine(k, r);
            if (side != 0f) p += Ahead(YawOf(TigerLine(k, r - .05f) - TigerLine(k, r + .05f)) + 90f) * side;
            float b = Bearing(p);
            p.y = Ground(Radius(p), b < 0f ? b + 360f : b) + above;
            return p;
        }

        // The lump pulled up from the tiger's mouth s seconds into the run up: at MeatVUp from where its mouth was, never less
        // than MeatLead ahead of its mouth (the lead growing over the run's first MeatLeadIn), easing to a stop at LumpTop
        // over the last MeatSettle.
        static float LumpUp(int k, float s, float r, float yaw, float side)
        {
            Vector3 mouth = TigerAt(k, r, side) + Ahead(yaw) * TigNose;
            float x = Mathf.Max(TigStop + TigNose + s * MeatVUp, Radius(mouth) + MeatLead * Ease(s / MeatLeadIn));
            float knee = LumpTop - MeatSettle;
            return x <= knee ? x : LumpTop - MeatSettle * Mathf.Exp(-(x - knee) / MeatSettle);
        }

        public static bool Running(TigerDoes d) => d == TigerDoes.Down || d == TigerDoes.Catch || d == TigerDoes.Up || d == TigerDoes.CatchTop;

        // Which turn of tiger k this is, and which half (0 down, 1 up): one knock per actor per half.
        public static long TigerRun(int k, double t, TigerDoes d) =>
            TigerTurn(k, t) * 2 + (d == TigerDoes.TurnRail || d == TigerDoes.Up || d == TigerDoes.CatchTop || d == TigerDoes.EatTop ? 1 : 0);

        // ------------------------------------------------------------------ ② elephants following and winding their trunks

        // The user (12-20): "코끼리 부분에 연출을 코끼리가 코로 플레이어들을 사냥하는 걸로 연출을 할 거기 때문에 그곳 레벨 디자인
        // 수정"; (12-21) "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적을 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서
        // 돌릴거야"; (12-22) "장치 판정 변경하고 남은 점 보완". Four elephants on the board (8 x 8 squares of 4.2 m, fenced, in by
        // the pit's gate mid-west, out mid-east to the wall elephant's net), staggered as a slalom (ElephantSpot: two west,
        // two east, each pair astride the gates' line). Each stands at its home facing west until someone on the board is
        // within SightR of it; then it walks after the nearest (WalkV 1.2 m/s, slower than a running pawn's 2.5: run and it
        // is shaken off, falter and it closes in), turning by its steps (TurnStand 50 deg/s where it stands, TurnWalk 22
        // walking - NOTES '걱정거리 8'), never more than LeashR from its home, ApartR from another elephant, FenceGap from a
        // fence or GateClear from a gate. A dust ring follows whoever it follows. When they are in front of it within reach
        // (ReachMin - ReachMax, ReachCone off its face) it stops and reaches: the ring stops and turns red (LockT), the trunk
        // after whoever is in it (GrabR); then the one whose neck the coil closes round is caught (GrabNeck below) - the trunk
        // winds round them (90 deg at the grab, 260 at the top),
        // lifts them LiftH (LiftT, the test's 1.5 m in 1.1 s), holds them before its eyes (StareT), and unwinds them down to the
        // floor like a top's string (PullT): they spin out (SpinT) and stagger, dizzy (DizzyT); the elephant trumpets
        // (TrumpetT). A pawn caught or set down is spared by every elephant SpareT more. An empty ring: the trunk winds round
        // the air (EmptyT). Run 2.5 m/s out of a red ring: 1.1 m in LockT, still in it and the coil after them - sprint (3.6:
        // faster than the coil, ReachV) or dive out. 12-22: LockT 0.6 -> 0.45 with the coil after them (the flow model: 6
        // pawns caught 10 % at 0.6 - most of the ring's catches had been whoever was anywhere in it - 27.6 % now).
        // Who is followed and caught: every PC from the pawns it sees (as the orangutans' hands); the carry (IMachineCarry: the
        // jewel workshop's claws' flight) and the stagger only where the characters are simulated (ObstacleClock.Authority).
        // Numbers and the flow model: ArtSource/PawnRush/RoyalMenagerie/menagerie_elephants.py.
        public const float Sq = 4.2f, BoardX0 = -4f * Sq, BoardX1 = 4f * Sq, BoardZ0 = CZ - 4f * Sq, BoardZ1 = CZ + 4f * Sq;
        public const float GateHalf = 3.15f;   // the paddock's gates mid-west and mid-east, 6.3 m wide
        public const float ElephantL = 5f, ElephantW = 3f, ElephantH = 4.6f;
        public const int Elephants = 4;
        static readonly Vector3[] Homes = { new Vector3(-8.4f, 0f, CZ + 6.3f), new Vector3(-4.2f, 0f, CZ - 7.35f), new Vector3(4.2f, 0f, CZ + 7.35f), new Vector3(8.4f, 0f, CZ - 6.3f) };
        // the walk and the turns (the Blender test's: 1.2 m/s reached in 0.7 s, a stride of 2.2 m). Its turn speeds up and
        // slows down by at most TurnAcc deg/s^2 (12-22, the user: "타겟을 포작하면 자연스럽게 타겟쪽으로 가게": no snap round);
        // it walks off while still turning (full pace within PaceFull of its face, none past PaceNone), round a curve the
        // walking turn's clip draws (CurvePerM: AN_Elephant_WalkTurnL/R), its feet held down by ElephantMotion's lock.
        public const float WalkV = 1.2f, WalkAcc = 1.7f, TurnStand = 50f, TurnWalk = 22f, Stride = 2.2f;
        public const float CurvePerM = TurnWalk / WalkV, TurnAcc = 90f, PaceFull = 20f, PaceNone = 50f;
        // walking, it turns no faster than its feet hold (12-22 Play: walking slowly and turning hard, the walking turn's clip,
        // stepping on the metres walked, and the turn's, stepping on the degrees turned, put the feet down out of step - the
        // soles slid 0.33 - 0.77 m/s): the walking turn's curve plus what the feet's lock holds over a stance (TurnHoldPerM
        // deg/s for each m/s: 0.3 m of the lock's LockDrift 0.45 at a foot 1.4 m out, a stance of 0.7 strides - at 11 a slow
        // walk dragged its feet at the drift's end), up to TurnWalk; the turn's clip (TurnStand) only as it stands (faded out
        // by TurnClipFade m/s: at 0.35 a slow walk still turned with the turn's clip, out of step). An elephant slows down,
        // or stops, to turn hard
        public const float TurnHoldPerM = 8f, TurnClipFade = .12f;
        // at rest (12-22, "계속 자연스럽게 움직이다가 … 끝난 후도 자연스럽게"): every IdleBeat s each elephant does the next of
        // four - stand, graze, stroll to a spot within StrollR of its home at StrollV, turn to look up to IdleLook off its rest
        // heading - in an order shuffled every four beats (a hash of its number and the four beats), turning at most IdleTurn
        // deg/s; after a catch or a miss it walks back at BackV and is at rest again within BackNear of its home.
        // 12-22 Play: it stands, grazes and looks where it is (within RestNear of its home; farther, it walks home first),
        // facing as it faces (kept within IdleLook of its rest heading; a look turns to its own heading): back home after a
        // stroll it had turned round for the whole next beat (up to 180 deg at IdleTurn) and never grazed. A stroll goes
        // StrollMin - StrollR from its home (at less it was a shuffle of 0.3 m)
        public const float IdleBeat = 7f, StrollR = 1.6f, StrollV = .45f, IdleLook = 70f, IdleTurn = 25f, BackV = .8f, BackNear = 1.2f;
        // a stroll heads off within StrollAhead of where it faces as the beat begins (its end kept within StrollR of home;
        // 12-22 Play: a spot anywhere round its home had it turn up to 180 deg at IdleTurn first - 4 s of a stroll beat
        // went by turning, 0.36 m walked)
        public const float StrollMin = .8f, RestNear = StrollR + .3f, StrollAhead = 60f;

        // The most it may turn (deg/s) walking at `speed`: TurnStand standing, what its feet hold walking (TurnWalk at full pace).
        public static float TurnCap(float speed)
        {
            float s = Mathf.Abs(speed), hold = Mathf.Min(TurnWalk, (CurvePerM + TurnHoldPerM) * s);
            return Mathf.Lerp(TurnStand, hold, Ease(s / TurnClipFade));
        }

        public enum ElephantRest { Stand, Graze, Stroll, Look }

        // What elephant `e` does at rest in beat `beat` (IdleBeat s of its clock): what, where it walks to (its home for all
        // but a stroll) and the heading it turns to.
        public static ElephantRest RestPlan(int e, long beat, out Vector3 spot, out float heading)
        {
            // the four's order this cycle: one of the 24 (a hash), its picks from those left (Lehmer digits 0-3, 0-2, 0-1)
            long cycle = (long)Math.Floor(beat / 4.0);
            int slot = (int)(beat - cycle * 4), p = Mathf.Min(23, (int)(MenagerieHash.Hash01(e, cycle, 20) * 24.0)), left = 15, item = 0;
            for (int s = 0; s <= slot; s++)
            {
                int digit = s == 0 ? p / 6 : s == 1 ? p % 6 / 2 : s == 2 ? p % 2 : 0;
                for (item = 0; item < 4; item++)
                    if ((left & (1 << item)) != 0 && digit-- == 0) break;
                left &= ~(1 << item);
            }
            var what = (ElephantRest)item;
            double r = MenagerieHash.Hash01(e, beat, 12), a = MenagerieHash.Hash01(e, beat, 13);
            heading = RestYaw(e) + (float)(MenagerieHash.Hash01(e, beat, 14) * 2.0 - 1.0) * IdleLook;
            spot = ElephantSpot(e);
            if (what != ElephantRest.Stroll) return what;
            float ang = (float)(a * 360.0) * Mathf.Deg2Rad, d = Mathf.Lerp(StrollMin, StrollR, Mathf.Sqrt((float)r));
            Vector3 to = spot + new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * d;
            if (!ElephantMayStand(e, to)) return ElephantRest.Graze;
            spot = to;
            heading = YawOf(to - ElephantSpot(e));
            return what;
        }
        // whom it follows and how far it goes
        public const float SightR = 9f, LoseR = 11f, LeashR = 4.6f, ApartR = 7.6f, FenceGap = 3.9f, GateClear = 7.5f, HuntHigh = 3f, Retarget = 1.5f;
        // the reach and the catch
        public const float ReachMin = 3f, ReachMax = 5f, ReachCone = 35f, StopGap = 4.45f, LockT = .45f, GrabR = 1.6f, GrabHigh = 2.5f;
        // and no more than ReachSide m to the side of its face (12-22, a real pawn: locked 35 deg off at 5 m, the trunk fell
        // 9 cm short of the coil - it lines its trunk up first; 35 deg up to 3.5 m, 24 deg at 5 m)
        public const float ReachSide = 2f;
        // 12-22 (the coordinator, after the user on the crab: "실제 기물에 안집혔는데 판정이 돼 ... 프레임별로 ... 사실적으로";
        // the ring caught whoever stood within GrabR - a real pawn 1.2 m from the coil's middle as it closed, the trunk round
        // nobody): in the reach the coil's middle follows the one in the ring (their neck, aimed where their pace puts them
        // as it closes, at most ReachLead ahead) at up to ReachV, speeding up and slowing by at most ReachAcc, in the ring
        // (GrabR: it says "the trunk reaches in here"), ReachMin - ReachMax from its middle, ReachSide off its face, ReachLow -
        // ReachHigh over the floor. Caught is whose neck is within GrabNeck of it across and GrabNeckUp along as it closes:
        // inside the wound trunk (the coil's path 0.27 from its middle, the trunk's radius 0.19 - 0.21 at its wound end,
        // Elephant_anim.fbx: 0.06 - 0.08 open in the middle); else it closes on the air. The caught one's body comes onto the
        // coil's hold over HeldAlignT.
        // ReachV under a sprint (3.6), over a run (2.5): a run cannot shake the coil off, a sprint can (and a dive).
        public const float ReachV = 3.2f, ReachAcc = 40f, ReachLead = 1f, ReachLow = .3f, ReachHigh = 1.6f;
        public const float GrabNeck = .08f, GrabNeckUp = .15f, HeldAlignT = .2f;
        // what follows a catch (s from the grab) and the pawn's part
        public const float LiftT = 1.1f, LiftH = 1.5f, StareT = .35f, PullT = .35f, TrumpetT = 1.6f, HoldT = LiftT + StareT + PullT + TrumpetT;
        public const float SpinT = .83f, DizzyT = 1f, EmptyT = 2.3f, SpareT = 4f, CarryT = LiftT + StareT + PullT + SpinT;
        // the coil's middle CoilAbove over the caught one's feet: a pawn's neck under its head (12-22, a real RagdollPawn
        // 0.98 m tall, narrowest 0.5 - 0.58 m up: at 0.8 the loop sat round its head)
        public const float CoilGrab = 90f, CoilFull = 260f, CoilAbove = .58f, HoldAhead0 = 3.9f, HoldAhead1 = 4.6f, ClearOf = 3.4f;
        // the trunk's root ahead of its middle (the model, 12-21 test) and how near its middle a pawn's feet can be held
        public const float TrunkRoot = 3.63f;
        // a pawn on the floor after the unwind: its base's friction slows its spin evenly (the test's top, mu 0.3)
        public const float SpinMu = .3f, SpinBase = .32f, SpinBody = .2f;

        public static Vector3 ElephantSpot(int e) => Homes[e];   // its home
        // At home each faces west (toward whoever comes in by the gate).
        public static float RestYaw(int e) => -90f;
        public static Vector3 SquareCentre(Vector2Int s) => new Vector3(BoardX0 + Sq * (s.x + .5f), 0f, BoardZ0 + Sq * (s.y + .5f));
        public static bool LightSquare(Vector2Int s) => (s.x + s.y) % 2 == 1;   // (0, 0) is a dark (wood) square
        // The hunting ground: the board (a pawn out of the gates is not hunted).
        public static bool OnBoard(Vector3 p, float margin = .3f) =>
            p.x >= BoardX0 - margin && p.x <= BoardX1 + margin && p.z >= BoardZ0 - margin && p.z <= BoardZ1 + margin;
        public static Vector3 GateWest => new Vector3(BoardX0, 0f, CZ);
        public static Vector3 GateEast => new Vector3(BoardX1, 0f, CZ);

        // Where elephant e's middle may stand (the other elephants aside): its leash, the fences, the gates.
        public static bool ElephantMayStand(int e, Vector3 p)
        {
            p.y = 0f;
            if ((p - Homes[e]).magnitude > LeashR) return false;
            if (p.x < BoardX0 + FenceGap || p.x > BoardX1 - FenceGap || p.z < BoardZ0 + FenceGap || p.z > BoardZ1 - FenceGap) return false;
            return (p - GateWest).magnitude >= GateClear && (p - GateEast).magnitude >= GateClear;
        }

        public static float Smoother(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * x * (x * (6f * x - 15f) + 10f);
        }

        // A catch, `u` s after the grab: where the caught one's feet are, from where they were caught (`grab`), held up before
        // its eyes (`hold`, LiftH up) and set down (`down`) - lifted (LiftT), held (StareT), unwound down (PullT), then on the floor.
        public static Vector3 HeldFeet(Vector3 grab, Vector3 hold, Vector3 down, float u)
        {
            if (u < LiftT) return Vector3.Lerp(grab, hold, Smoother(u / LiftT));
            u -= LiftT;
            if (u < StareT) return hold;
            u -= StareT;
            return Vector3.Lerp(hold, down, Ease(u / PullT));
        }

        // How far the trunk is wound round them `u` s after the grab (degrees): 90 at the grab, 260 at the top of the lift,
        // held, pulled off as u^2 (a top's string), none after.
        public static float Coil(float u)
        {
            if (u < LiftT) return Mathf.Lerp(CoilGrab, CoilFull, Smoother(u / LiftT));
            u -= LiftT;
            if (u < StareT) return CoilFull;
            u -= StareT;
            if (u < PullT) { float k = u / PullT; return CoilFull * (1f - k * k); }
            return 0f;
        }

        // How far the caught one has turned about its own up `u` s after the grab (degrees): with the coil while it winds (its
        // tip pushes them round, 0.6 of the wraps), a little shake while held, back 1 : 1 as the coil is pulled off (the
        // string), fastest at the release (2 x 260 / PullT, ~1490 deg/s); on the floor its base's friction slows it evenly
        // ((4/3) mu g r_base / r^2, ~1800 deg/s^2: 0.83 s and 1.7 turns more).
        public static float PawnSpin(float u)
        {
            const float share = .6f;
            if (u < LiftT) return share * Mathf.Lerp(CoilGrab, CoilFull, Smoother(u / LiftT));
            u -= LiftT;
            if (u < StareT) return share * CoilFull + 4f * Mathf.Sin(2f * Mathf.PI * 6f * u) * Mathf.Sin(Mathf.PI * u / StareT);
            u -= StareT;
            float atFree = share * CoilFull - CoilFull;
            if (u < PullT) { float k = u / PullT; return share * CoilFull - CoilFull * k * k; }
            u -= PullT;
            float w0 = 2f * CoilFull / PullT, alpha = SpinAlpha, stop = w0 / alpha;
            if (u < stop) return atFree - (w0 * u - .5f * alpha * u * u);
            return atFree - w0 * w0 / (2f * alpha);
        }

        public static float SpinAlpha => 4f / 3f * SpinMu * 9.81f * SpinBase / (SpinBody * SpinBody) * Mathf.Rad2Deg;

        // Where a caught one is held (its feet): before the elephant's eyes, HoldAhead0 - HoldAhead1 ahead of its middle (clear
        // of its head) toward where they were caught, LiftH up.
        public static Vector3 HoldFeet(Vector3 elephant, Vector3 grab)
        {
            Vector3 d = grab - elephant;
            d.y = 0f;
            float r = d.magnitude;
            Vector3 dir = r > 1e-3f ? d / r : Vector3.forward;
            return new Vector3(elephant.x, grab.y, elephant.z) + dir * Mathf.Clamp(r, HoldAhead0, HoldAhead1) + Vector3.up * LiftH;
        }

        // Where a caught one is set down: under where it was held, on the board (1.2 m in from the fences), ClearOf from every
        // other elephant's middle (`others`, where they stand now).
        public static Vector3 SetDown(Vector3 held, IList<Vector3> others)
        {
            var p = new Vector3(held.x, 0f, held.z);
            for (int pass = 0; pass < 3; pass++)
                foreach (var o in others)
                {
                    Vector3 d = p - new Vector3(o.x, 0f, o.z);
                    if (d.magnitude >= ClearOf) continue;
                    p = new Vector3(o.x, 0f, o.z) + (d.sqrMagnitude < 1e-4f ? Vector3.left : d.normalized) * ClearOf;
                }
            p.x = Mathf.Clamp(p.x, BoardX0 + 1.2f, BoardX1 - 1.2f);
            p.z = Mathf.Clamp(p.z, BoardZ0 + 1.2f, BoardZ1 - 1.2f);
            return p;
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
        public const float SnapR = 4.5f, SnapTrack = .6f, SnapLock = .45f, LungeT = .22f, DragT = .55f, SnapRecover = 1.8f;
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
        public const float ReachNear = 1f, ReachFar = 1.6f;
        public const float CrocGripR = .35f, CrocJawHalf = .12f, CrocChestOver = .33f, CrocPawnTall = .8f, CrocAlignT = .2f;
        public const float CrocBiteH = CrocLockH + SnapLock + LungeT, CrocLetGoH = 2.3f;

        // How deep a bite its ring asks for: 0 the shallow clip's (ReachNear in from its edge), 1 the deep one's (ReachFar) -
        // never between (12-22, 4th pass: run13's crocodile biting 0.17 deep turned its forelegs 3,000 deg/s, the two
        // clips' arms up to 179 deg apart as they push back), the deep one from halfway; while it tracks someone, the bite
        // it has is kept until they are CrocDeepHold past halfway (no flicker on someone standing there). The ring is on
        // that bite's line (CrocRingY): the reach is ReachNear or ReachFar, CrocGripR either side.
        public const float CrocDeepHold = .1f;
        public static float CrocDeep(Vector3 ring, float side) => CrocDepth(ring, side) >= (ReachNear + ReachFar) * .5f ? 1f : 0f;
        public static float CrocDeep(Vector3 ring, float side, float was)
        {
            float d = CrocDepth(ring, side), mid = (ReachNear + ReachFar) * .5f;
            return was > .5f ? (d < mid - CrocDeepHold ? 0f : 1f) : (d > mid + CrocDeepHold ? 1f : 0f);
        }
        public static float CrocRingY(float deep, float side) => side * (BridgeW * .5f - (deep > .5f ? ReachFar : ReachNear));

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
        public const float CrocWatch = 4f, CrocPaceT = .2f, CrocStill = .5f, CrocAimNear = .5f, CrocAimStep = .4f, CrocAimMax = 4f;
        public const float CrocAimLate = .05f, CrocAimPace = 1.6f, CrocAimSlow = .5f, CrocAimEarly = .1f, CrocHold = 1f, CrocAimMiss = 2.5f;
        // (12-22, 5th pass) it rears late (someone sped up on its way, more than CrocAimShiftFrom past its spot as its jaws
        // would shut): its spot goes on with them by as much, at most CrocAimShift, its ring sliding there over CrocRingSlide
        // s - the jaws shut .55 s later.
        // More than CrocAimPast past it, it does not rear: it chooses again, or gives up.
        public const float CrocAimShiftFrom = .1f, CrocAimShift = .4f, CrocRingSlide = .12f, CrocAimPast = 1f;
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
        public const float CrocPathFps = 30f, CrocLockH = .6f, CrocLockFit = .35f;
        public static float CrocPathEnd(bool miss) => ((miss ? CrocMissPath : CrocHuntPath).Length / 4 - 1) / CrocPathFps;

        // A crocodile on `side`, h s into the test's hunt (its ring `along` the bridge, ahead = BridgeHeading * pathDir):
        // its root (y its height) and its yaw - the shallow bite's path, or (12-22, third pass) the shallow and the deep
        // one's blended `deep` (CrocDeep) as the model blends their clips. The two are one up to the Lock's middle.
        public static Vector3 CrocPathPose(bool miss, float h, float along, float pathDir, float side, out float yaw) =>
            CrocPathPose(miss, 0f, h, along, pathDir, side, out yaw);

        public static Vector3 CrocPathPose(bool miss, float deep, float h, float along, float pathDir, float side, out float yaw)
        {
            Vector4 r = PathSample(miss ? CrocMissPath : CrocHuntPath, miss ? CrocMissDeepPath : CrocHuntDeepPath, 4, deep, h);
            float a = along - pathDir * r.y, w = r.w * Mathf.Deg2Rad;
            Vector3 p = BridgeAt(a, side * (BridgeW * .5f + r.x));
            p.y = PoolWater + r.z;
            yaw = YawOf(Mathf.Cos(w) * pathDir * BridgeHeading(a) + Mathf.Sin(w) * side * BridgeSide(a));
            return p;
        }

        // A point q of the hunt test's frame (x off the deck's edge, y back along the bridge, z over the water) where the
        // model puts it h s into the hunt (the section's frame): carried with its root, as the clip's bones are.
        public static Vector3 CrocTestPoint(float deep, float h, Vector3 q, float along, float pathDir, float side)
        {
            Vector4 r = PathSample(CrocHuntPath, CrocHuntDeepPath, 4, deep, h);
            float a = along - pathDir * r.y;
            Vector3 p = BridgeAt(a, side * (BridgeW * .5f + r.x)) + side * BridgeSide(a) * (q.x - r.x) - pathDir * BridgeHeading(a) * (q.y - r.y);
            p.y = PoolWater + q.z;
            return p;
        }

        // The jaws' grip point G h s into the hunt (the section's frame).
        public static Vector3 CrocGripAt(float deep, float h, float along, float pathDir, float side)
        {
            Vector4 g = PathSample(CrocHuntGrip, CrocHuntDeepGrip, 3, deep, h);
            return CrocTestPoint(deep, h, g, along, pathDir, side);
        }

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

        // hunt_path.json: x, y, z, yaw for each frame (115, 30 a second)
        public static readonly float[] CrocHuntPath =
        {
            1.0000f, 1.5000f, -0.3800f, -0.000f,
            1.0076f, 1.4569f, -0.3793f, -0.802f,
            1.0291f, 1.3959f, -0.3773f, -3.086f,
            1.0630f, 1.3194f, -0.3741f, -6.667f,
            1.1073f, 1.2300f, -0.3699f, -11.358f,
            1.1603f, 1.1301f, -0.3649f, -16.975f,
            1.2204f, 1.0222f, -0.3593f, -23.333f,
            1.2857f, 0.9087f, -0.3531f, -30.247f,
            1.3545f, 0.7922f, -0.3466f, -37.531f,
            1.4250f, 0.6750f, -0.3400f, -45.000f,
            1.4955f, 0.5597f, -0.3334f, -52.469f,
            1.5643f, 0.4487f, -0.3269f, -59.753f,
            1.6296f, 0.3444f, -0.3207f, -66.667f,
            1.6897f, 0.2495f, -0.3151f, -73.025f,
            1.7427f, 0.1663f, -0.3101f, -78.642f,
            1.7870f, 0.0972f, -0.3059f, -83.333f,
            1.8209f, 0.0449f, -0.3027f, -86.914f,
            1.8424f, 0.0116f, -0.3007f, -89.198f,
            1.8500f, 0.0000f, -0.3000f, -90.000f,
            1.8344f, 0.0000f, -0.2856f, -90.000f,
            1.7907f, 0.0000f, -0.2454f, -90.000f,
            1.7238f, 0.0000f, -0.1839f, -90.000f,
            1.6387f, 0.0000f, -0.1056f, -90.000f,
            1.5401f, 0.0000f, -0.0149f, -90.000f,
            1.4330f, 0.0000f, 0.0836f, -90.000f,
            1.3222f, 0.0000f, 0.1855f, -90.000f,
            1.2127f, 0.0000f, 0.2863f, -90.000f,
            1.1093f, 0.0000f, 0.3815f, -90.000f,
            1.0168f, 0.0000f, 0.4665f, -90.000f,
            0.9402f, 0.0000f, 0.5370f, -90.000f,
            0.8843f, 0.0000f, 0.5884f, -90.000f,
            0.8540f, 0.0000f, 0.6163f, -90.000f,
            0.8392f, 0.0001f, 0.6223f, -90.000f,
            0.7653f, 0.0039f, 0.6394f, -90.000f,
            0.6505f, 0.0201f, 0.6715f, -90.000f,
            0.5260f, 0.0460f, 0.7154f, -90.000f,
            0.4164f, 0.0663f, 0.7642f, -90.000f,
            0.3355f, 0.0807f, 0.8060f, -90.000f,
            0.2982f, 0.0871f, 0.8258f, -90.000f,
            0.3044f, 0.1137f, 0.8396f, -89.580f,
            0.3652f, 0.2148f, 0.8596f, -88.186f,
            0.4562f, 0.3672f, 0.8831f, -85.907f,
            0.5527f, 0.5431f, 0.9072f, -82.838f,
            0.6325f, 0.7147f, 0.9277f, -79.072f,
            0.6758f, 0.8556f, 0.9385f, -74.705f,
            0.6815f, 0.9552f, 0.9390f, -69.831f,
            0.6860f, 1.0363f, 0.9438f, -64.545f,
            0.6998f, 1.1033f, 0.9571f, -58.941f,
            0.7326f, 1.1639f, 0.9870f, -53.114f,
            0.7856f, 1.2225f, 1.0342f, -47.159f,
            0.8566f, 1.2797f, 1.0958f, -41.169f,
            0.9415f, 1.3341f, 1.1708f, -35.240f,
            1.0319f, 1.3827f, 1.2484f, -29.466f,
            1.1267f, 1.4228f, 1.3219f, -23.941f,
            1.2286f, 1.4531f, 1.3853f, -18.761f,
            1.3419f, 1.4739f, 1.4304f, -14.019f,
            1.4789f, 1.4873f, 1.4351f, -9.811f,
            1.6348f, 1.5023f, 1.4022f, -6.230f,
            1.8014f, 1.5181f, 1.3434f, -3.372f,
            1.9842f, 1.5339f, 1.2435f, -1.331f,
            2.1731f, 1.5473f, 1.1090f, -0.201f,
            2.3528f, 1.5548f, 0.9551f, 0.000f,
            2.5145f, 1.5586f, 0.7939f, 0.000f,
            2.6583f, 1.5604f, 0.6281f, 0.000f,
            2.7856f, 1.5602f, 0.4545f, 0.000f,
            2.8939f, 1.5599f, 0.2712f, 0.000f,
            2.9802f, 1.5598f, 0.0799f, 0.000f,
            3.0429f, 1.5595f, -0.1092f, 0.000f,
            3.0815f, 1.5583f, -0.2711f, 0.000f,
            3.0956f, 1.5551f, -0.3757f, 0.000f,
            3.0947f, 1.5507f, -0.4195f, 0.000f,
            3.0924f, 1.5443f, -0.4290f, 0.000f,
            3.0881f, 1.5367f, -0.4261f, 0.000f,
            3.0796f, 1.5288f, -0.4246f, 0.000f,
            3.0630f, 1.5208f, -0.4296f, 0.000f,
            3.0329f, 1.5128f, -0.4403f, 0.000f,
            2.9860f, 1.5048f, -0.4504f, 0.000f,
            2.9241f, 1.4968f, -0.4478f, 0.000f,
            2.8707f, 1.4888f, -0.4058f, 0.000f,
            2.8385f, 1.4808f, -0.3736f, 0.000f,
            2.7975f, 1.4728f, -0.3609f, 0.000f,
            2.7579f, 1.4648f, -0.3487f, 0.000f,
            2.7208f, 1.4568f, -0.3373f, 0.000f,
            2.6869f, 1.4488f, -0.3268f, 0.000f,
            2.6572f, 1.4408f, -0.3177f, 0.000f,
            2.6328f, 1.4328f, -0.3101f, 0.000f,
            2.6145f, 1.4248f, -0.3045f, 0.000f,
            2.6033f, 1.4168f, -0.3010f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4094f, -0.3000f, 0.000f,
            2.6000f, 1.4073f, -0.3000f, 0.000f,
            2.6000f, 1.4023f, -0.3000f, 0.000f,
            2.6000f, 1.3933f, -0.3000f, 0.000f,
            2.6000f, 1.3795f, -0.3000f, 0.000f,
            2.6000f, 1.3604f, -0.3000f, 0.000f,
            2.6000f, 1.3358f, -0.3007f, 0.000f,
            2.6000f, 1.3056f, -0.3023f, 0.000f,
            2.6000f, 1.2700f, -0.3048f, 0.000f,
            2.6000f, 1.2295f, -0.3081f, 0.000f,
            2.6000f, 1.1848f, -0.3120f, 0.000f,
            2.6000f, 1.1369f, -0.3165f, 0.000f,
            2.6000f, 1.0869f, -0.3214f, 0.000f,
            2.6000f, 1.0364f, -0.3267f, 0.000f,
            2.6000f, 0.9870f, -0.3322f, 0.000f,
            2.6000f, 0.9406f, -0.3379f, 0.000f,
            2.6000f, 0.8995f, -0.3436f, 0.000f,
        };

        // miss_path.json: x, y, z, yaw for each frame (109, 30 a second)
        public static readonly float[] CrocMissPath =
        {
            1.0000f, 1.5000f, -0.3800f, -0.000f,
            1.0076f, 1.4569f, -0.3793f, -0.802f,
            1.0291f, 1.3959f, -0.3773f, -3.086f,
            1.0630f, 1.3194f, -0.3741f, -6.667f,
            1.1073f, 1.2300f, -0.3699f, -11.358f,
            1.1603f, 1.1301f, -0.3649f, -16.975f,
            1.2204f, 1.0222f, -0.3593f, -23.333f,
            1.2857f, 0.9087f, -0.3531f, -30.247f,
            1.3545f, 0.7922f, -0.3466f, -37.531f,
            1.4250f, 0.6750f, -0.3400f, -45.000f,
            1.4955f, 0.5597f, -0.3334f, -52.469f,
            1.5643f, 0.4487f, -0.3269f, -59.753f,
            1.6296f, 0.3444f, -0.3207f, -66.667f,
            1.6897f, 0.2495f, -0.3151f, -73.025f,
            1.7427f, 0.1663f, -0.3101f, -78.642f,
            1.7870f, 0.0972f, -0.3059f, -83.333f,
            1.8209f, 0.0449f, -0.3027f, -86.914f,
            1.8424f, 0.0116f, -0.3007f, -89.198f,
            1.8500f, 0.0000f, -0.3000f, -90.000f,
            1.8344f, 0.0000f, -0.2856f, -90.000f,
            1.7907f, 0.0000f, -0.2454f, -90.000f,
            1.7238f, 0.0000f, -0.1839f, -90.000f,
            1.6387f, 0.0000f, -0.1056f, -90.000f,
            1.5401f, 0.0000f, -0.0149f, -90.000f,
            1.4330f, 0.0000f, 0.0836f, -90.000f,
            1.3222f, 0.0000f, 0.1855f, -90.000f,
            1.2127f, 0.0000f, 0.2863f, -90.000f,
            1.1093f, 0.0000f, 0.3815f, -90.000f,
            1.0168f, 0.0000f, 0.4665f, -90.000f,
            0.9402f, 0.0000f, 0.5370f, -90.000f,
            0.8843f, 0.0000f, 0.5884f, -90.000f,
            0.8540f, 0.0000f, 0.6163f, -90.000f,
            0.8392f, 0.0001f, 0.6223f, -90.000f,
            0.7653f, 0.0039f, 0.6394f, -90.000f,
            0.6505f, 0.0201f, 0.6715f, -90.000f,
            0.5260f, 0.0460f, 0.7154f, -90.000f,
            0.4164f, 0.0663f, 0.7642f, -90.000f,
            0.3355f, 0.0807f, 0.8060f, -90.000f,
            0.2982f, 0.0871f, 0.8258f, -90.000f,
            0.3001f, 0.1033f, 0.8241f, -90.000f,
            0.3098f, 0.1220f, 0.8182f, -90.000f,
            0.3324f, 0.0998f, 0.8086f, -90.000f,
            0.3606f, 0.0575f, 0.7960f, -90.000f,
            0.3921f, 0.0154f, 0.7812f, -90.000f,
            0.4305f, -0.0095f, 0.7648f, -90.000f,
            0.4794f, -0.0127f, 0.7473f, -90.000f,
            0.5394f, -0.0068f, 0.7295f, -90.000f,
            0.6107f, -0.0016f, 0.7118f, -90.000f,
            0.6946f, -0.0000f, 0.6923f, -90.000f,
            0.7912f, -0.0000f, 0.6660f, -90.000f,
            0.8984f, -0.0000f, 0.6311f, -90.000f,
            1.0138f, -0.0000f, 0.5869f, -90.000f,
            1.1346f, -0.0000f, 0.5331f, -90.000f,
            1.2574f, -0.0000f, 0.4711f, -90.000f,
            1.3782f, -0.0000f, 0.4031f, -90.000f,
            1.4930f, -0.0000f, 0.3326f, -90.000f,
            1.5978f, -0.0000f, 0.2644f, -90.000f,
            1.6890f, -0.0000f, 0.1994f, -90.000f,
            1.7629f, -0.0000f, 0.1337f, -90.000f,
            1.8159f, -0.0000f, 0.0685f, -90.000f,
            1.8451f, -0.0000f, 0.0050f, -90.000f,
            1.8500f, 0.0000f, -0.0556f, -90.000f,
            1.8500f, 0.0000f, -0.1122f, -90.000f,
            1.8500f, 0.0000f, -0.1636f, -90.000f,
            1.8500f, 0.0000f, -0.2085f, -90.000f,
            1.8500f, 0.0000f, -0.2458f, -90.000f,
            1.8500f, 0.0000f, -0.2742f, -90.000f,
            1.8500f, 0.0000f, -0.2927f, -90.000f,
            1.8500f, 0.0000f, -0.2999f, -90.000f,
            1.8500f, 0.0072f, -0.3004f, -89.544f,
            1.8493f, 0.0309f, -0.3017f, -88.033f,
            1.8468f, 0.0695f, -0.3039f, -85.569f,
            1.8405f, 0.1211f, -0.3069f, -82.257f,
            1.8284f, 0.1836f, -0.3105f, -78.207f,
            1.8086f, 0.2545f, -0.3146f, -73.524f,
            1.7795f, 0.3309f, -0.3193f, -68.315f,
            1.7398f, 0.4099f, -0.3243f, -62.689f,
            1.6891f, 0.4882f, -0.3296f, -56.752f,
            1.6278f, 0.5628f, -0.3350f, -50.612f,
            1.5570f, 0.6307f, -0.3406f, -44.375f,
            1.4787f, 0.6897f, -0.3461f, -38.149f,
            1.3953f, 0.7378f, -0.3515f, -32.040f,
            1.3099f, 0.7742f, -0.3567f, -26.157f,
            1.2255f, 0.7988f, -0.3617f, -20.606f,
            1.1454f, 0.8120f, -0.3662f, -15.494f,
            1.0726f, 0.8152f, -0.3703f, -10.929f,
            1.0096f, 0.8101f, -0.3738f, -7.018f,
            0.9588f, 0.7986f, -0.3766f, -3.867f,
            0.9222f, 0.7828f, -0.3786f, -1.585f,
            0.9014f, 0.7643f, -0.3798f, -0.277f,
            0.8970f, 0.7441f, -0.3800f, 0.000f,
            0.8970f, 0.7227f, -0.3800f, 0.000f,
            0.8970f, 0.6999f, -0.3800f, 0.000f,
            0.8970f, 0.6760f, -0.3800f, 0.000f,
            0.8970f, 0.6508f, -0.3800f, 0.000f,
            0.8970f, 0.6245f, -0.3800f, 0.000f,
            0.8970f, 0.5971f, -0.3800f, 0.000f,
            0.8970f, 0.5687f, -0.3800f, 0.000f,
            0.8970f, 0.5394f, -0.3800f, 0.000f,
            0.8970f, 0.5092f, -0.3800f, 0.000f,
            0.8970f, 0.4782f, -0.3800f, 0.000f,
            0.8970f, 0.4466f, -0.3800f, 0.000f,
            0.8970f, 0.4144f, -0.3800f, 0.000f,
            0.8970f, 0.3817f, -0.3800f, 0.000f,
            0.8970f, 0.3487f, -0.3800f, 0.000f,
            0.8970f, 0.3154f, -0.3800f, 0.000f,
            0.8970f, 0.2821f, -0.3800f, 0.000f,
            0.8970f, 0.2487f, -0.3800f, 0.000f,
            0.8970f, 0.2154f, -0.3800f, 0.000f,
        };

        // hunt_deep_path.json, miss_deep_path.json (12-22, third pass): the deep bite's (DEEP_IN 1.6 m), as above (115, 109)
        public static readonly float[] CrocHuntDeepPath =
        {
            1.0000f, 1.5000f, -0.3800f, -0.000f,
            1.0076f, 1.4569f, -0.3793f, -0.802f,
            1.0291f, 1.3959f, -0.3773f, -3.086f,
            1.0630f, 1.3194f, -0.3741f, -6.667f,
            1.1073f, 1.2300f, -0.3699f, -11.358f,
            1.1603f, 1.1301f, -0.3649f, -16.975f,
            1.2204f, 1.0222f, -0.3593f, -23.333f,
            1.2857f, 0.9087f, -0.3531f, -30.247f,
            1.3545f, 0.7922f, -0.3466f, -37.531f,
            1.4250f, 0.6750f, -0.3400f, -45.000f,
            1.4955f, 0.5597f, -0.3334f, -52.469f,
            1.5643f, 0.4487f, -0.3269f, -59.753f,
            1.6296f, 0.3444f, -0.3207f, -66.667f,
            1.6897f, 0.2495f, -0.3151f, -73.025f,
            1.7427f, 0.1663f, -0.3101f, -78.642f,
            1.7870f, 0.0972f, -0.3059f, -83.333f,
            1.8209f, 0.0449f, -0.3027f, -86.914f,
            1.8424f, 0.0116f, -0.3007f, -89.198f,
            1.8500f, 0.0000f, -0.3000f, -90.000f,
            1.8344f, 0.0000f, -0.2856f, -90.000f,
            1.7907f, 0.0000f, -0.2454f, -90.000f,
            1.7238f, 0.0000f, -0.1839f, -90.000f,
            1.6387f, 0.0000f, -0.1056f, -90.000f,
            1.5401f, 0.0000f, -0.0149f, -90.000f,
            1.4330f, 0.0000f, 0.0836f, -90.000f,
            1.3094f, 0.0000f, 0.1855f, -90.000f,
            1.1627f, 0.0000f, 0.2863f, -90.000f,
            1.0063f, 0.0000f, 0.3815f, -90.000f,
            0.8539f, 0.0000f, 0.4665f, -90.000f,
            0.7193f, 0.0000f, 0.5370f, -90.000f,
            0.6161f, 0.0000f, 0.5884f, -90.000f,
            0.5579f, 0.0000f, 0.6163f, -90.000f,
            0.5343f, 0.0001f, 0.6223f, -90.000f,
            0.4270f, 0.0039f, 0.6408f, -90.000f,
            0.2650f, 0.0201f, 0.6809f, -90.000f,
            0.1082f, 0.0460f, 0.7458f, -90.000f,
            -0.0212f, 0.0663f, 0.8289f, -90.000f,
            -0.1126f, 0.0807f, 0.9079f, -90.000f,
            -0.1538f, 0.0871f, 0.9474f, -90.000f,
            -0.1461f, 0.1155f, 0.9619f, -89.580f,
            -0.0787f, 0.2251f, 0.9536f, -88.186f,
            0.0165f, 0.3898f, 0.9313f, -85.907f,
            0.1101f, 0.5769f, 0.9056f, -82.838f,
            0.1798f, 0.7539f, 0.8837f, -79.072f,
            0.2103f, 0.8911f, 0.8671f, -74.705f,
            0.2089f, 0.9790f, 0.8579f, -69.831f,
            0.2247f, 1.0468f, 0.8689f, -64.545f,
            0.2723f, 1.1067f, 0.9040f, -58.941f,
            0.3465f, 1.1654f, 0.9578f, -53.114f,
            0.4375f, 1.2231f, 1.0224f, -47.159f,
            0.5405f, 1.2798f, 1.0940f, -41.169f,
            0.6508f, 1.3341f, 1.1708f, -35.240f,
            0.7652f, 1.3827f, 1.2484f, -29.466f,
            0.8840f, 1.4228f, 1.3219f, -23.941f,
            1.0098f, 1.4531f, 1.3853f, -18.761f,
            1.1471f, 1.4739f, 1.4304f, -14.019f,
            1.3081f, 1.4873f, 1.4351f, -9.811f,
            1.4880f, 1.5023f, 1.4022f, -6.230f,
            1.6786f, 1.5181f, 1.3434f, -3.372f,
            1.8854f, 1.5339f, 1.2435f, -1.331f,
            2.0982f, 1.5473f, 1.1090f, -0.201f,
            2.3018f, 1.5548f, 0.9551f, 0.000f,
            2.4872f, 1.5586f, 0.7939f, 0.000f,
            2.6538f, 1.5604f, 0.6281f, 0.000f,
            2.8020f, 1.5602f, 0.4545f, 0.000f,
            2.9283f, 1.5599f, 0.2712f, 0.000f,
            3.0290f, 1.5598f, 0.0799f, 0.000f,
            3.1023f, 1.5595f, -0.1092f, 0.000f,
            3.1476f, 1.5583f, -0.2711f, 0.000f,
            3.1650f, 1.5551f, -0.3757f, 0.000f,
            3.1648f, 1.5507f, -0.4195f, 0.000f,
            3.1614f, 1.5443f, -0.4290f, 0.000f,
            3.1546f, 1.5367f, -0.4261f, 0.000f,
            3.1429f, 1.5288f, -0.4246f, 0.000f,
            3.1223f, 1.5208f, -0.4296f, 0.000f,
            3.0877f, 1.5128f, -0.4403f, 0.000f,
            3.0357f, 1.5048f, -0.4504f, 0.000f,
            2.9684f, 1.4968f, -0.4478f, 0.000f,
            2.9095f, 1.4888f, -0.4058f, 0.000f,
            2.8715f, 1.4808f, -0.3736f, 0.000f,
            2.8249f, 1.4728f, -0.3609f, 0.000f,
            2.7799f, 1.4648f, -0.3487f, 0.000f,
            2.7375f, 1.4568f, -0.3373f, 0.000f,
            2.6989f, 1.4488f, -0.3268f, 0.000f,
            2.6652f, 1.4408f, -0.3177f, 0.000f,
            2.6373f, 1.4328f, -0.3101f, 0.000f,
            2.6165f, 1.4248f, -0.3045f, 0.000f,
            2.6037f, 1.4168f, -0.3010f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4098f, -0.3000f, 0.000f,
            2.6000f, 1.4094f, -0.3000f, 0.000f,
            2.6000f, 1.4073f, -0.3000f, 0.000f,
            2.6000f, 1.4023f, -0.3000f, 0.000f,
            2.6000f, 1.3933f, -0.3000f, 0.000f,
            2.6000f, 1.3795f, -0.3000f, 0.000f,
            2.6000f, 1.3604f, -0.3000f, 0.000f,
            2.6000f, 1.3358f, -0.3007f, 0.000f,
            2.6000f, 1.3056f, -0.3023f, 0.000f,
            2.6000f, 1.2700f, -0.3048f, 0.000f,
            2.6000f, 1.2295f, -0.3081f, 0.000f,
            2.6000f, 1.1848f, -0.3120f, 0.000f,
            2.6000f, 1.1369f, -0.3165f, 0.000f,
            2.6000f, 1.0869f, -0.3214f, 0.000f,
            2.6000f, 1.0364f, -0.3267f, 0.000f,
            2.6000f, 0.9870f, -0.3322f, 0.000f,
            2.6000f, 0.9406f, -0.3379f, 0.000f,
            2.6000f, 0.8995f, -0.3436f, 0.000f,
        };

        public static readonly float[] CrocMissDeepPath =
        {
            1.0000f, 1.5000f, -0.3800f, -0.000f,
            1.0076f, 1.4569f, -0.3793f, -0.802f,
            1.0291f, 1.3959f, -0.3773f, -3.086f,
            1.0630f, 1.3194f, -0.3741f, -6.667f,
            1.1073f, 1.2300f, -0.3699f, -11.358f,
            1.1603f, 1.1301f, -0.3649f, -16.975f,
            1.2204f, 1.0222f, -0.3593f, -23.333f,
            1.2857f, 0.9087f, -0.3531f, -30.247f,
            1.3545f, 0.7922f, -0.3466f, -37.531f,
            1.4250f, 0.6750f, -0.3400f, -45.000f,
            1.4955f, 0.5597f, -0.3334f, -52.469f,
            1.5643f, 0.4487f, -0.3269f, -59.753f,
            1.6296f, 0.3444f, -0.3207f, -66.667f,
            1.6897f, 0.2495f, -0.3151f, -73.025f,
            1.7427f, 0.1663f, -0.3101f, -78.642f,
            1.7870f, 0.0972f, -0.3059f, -83.333f,
            1.8209f, 0.0449f, -0.3027f, -86.914f,
            1.8424f, 0.0116f, -0.3007f, -89.198f,
            1.8500f, 0.0000f, -0.3000f, -90.000f,
            1.8344f, 0.0000f, -0.2856f, -90.000f,
            1.7907f, 0.0000f, -0.2454f, -90.000f,
            1.7238f, 0.0000f, -0.1839f, -90.000f,
            1.6387f, 0.0000f, -0.1056f, -90.000f,
            1.5401f, 0.0000f, -0.0149f, -90.000f,
            1.4330f, 0.0000f, 0.0836f, -90.000f,
            1.3094f, 0.0000f, 0.1855f, -90.000f,
            1.1627f, 0.0000f, 0.2863f, -90.000f,
            1.0063f, 0.0000f, 0.3815f, -90.000f,
            0.8539f, 0.0000f, 0.4665f, -90.000f,
            0.7193f, 0.0000f, 0.5370f, -90.000f,
            0.6161f, 0.0000f, 0.5884f, -90.000f,
            0.5579f, 0.0000f, 0.6163f, -90.000f,
            0.5343f, 0.0001f, 0.6223f, -90.000f,
            0.4270f, 0.0039f, 0.6408f, -90.000f,
            0.2650f, 0.0201f, 0.6809f, -90.000f,
            0.1082f, 0.0460f, 0.7458f, -90.000f,
            -0.0212f, 0.0663f, 0.8289f, -90.000f,
            -0.1126f, 0.0807f, 0.9079f, -90.000f,
            -0.1538f, 0.0871f, 0.9474f, -90.000f,
            -0.1536f, 0.1024f, 0.9474f, -90.000f,
            -0.1454f, 0.1176f, 0.9462f, -90.000f,
            -0.1133f, 0.0962f, 0.9443f, -90.000f,
            -0.0681f, 0.0565f, 0.9418f, -90.000f,
            -0.0214f, 0.0154f, 0.9386f, -90.000f,
            0.0311f, -0.0093f, 0.9349f, -90.000f,
            0.0956f, -0.0125f, 0.9285f, -90.000f,
            0.1743f, -0.0067f, 0.9167f, -90.000f,
            0.2677f, -0.0016f, 0.9005f, -90.000f,
            0.3754f, -0.0000f, 0.8807f, -90.000f,
            0.4967f, -0.0000f, 0.8582f, -90.000f,
            0.6300f, -0.0000f, 0.8339f, -90.000f,
            0.7730f, -0.0000f, 0.8085f, -90.000f,
            0.9229f, -0.0000f, 0.7828f, -90.000f,
            1.0761f, -0.0000f, 0.7574f, -90.000f,
            1.2285f, -0.0000f, 0.7329f, -90.000f,
            1.3755f, -0.0000f, 0.7082f, -90.000f,
            1.5121f, -0.0000f, 0.6689f, -90.000f,
            1.6327f, -0.0000f, 0.6090f, -90.000f,
            1.7316f, -0.0000f, 0.5285f, -90.000f,
            1.8034f, -0.0000f, 0.4299f, -90.000f,
            1.8432f, -0.0000f, 0.3188f, -90.000f,
            1.8500f, 0.0000f, 0.2034f, -90.000f,
            1.8500f, 0.0000f, 0.0938f, -90.000f,
            1.8500f, 0.0000f, -0.0053f, -90.000f,
            1.8500f, 0.0000f, -0.0970f, -90.000f,
            1.8500f, 0.0000f, -0.1767f, -90.000f,
            1.8500f, 0.0000f, -0.2401f, -90.000f,
            1.8500f, 0.0000f, -0.2827f, -90.000f,
            1.8500f, 0.0000f, -0.2998f, -90.000f,
            1.8500f, 0.0072f, -0.3004f, -89.544f,
            1.8493f, 0.0309f, -0.3017f, -88.033f,
            1.8468f, 0.0695f, -0.3039f, -85.569f,
            1.8405f, 0.1211f, -0.3069f, -82.257f,
            1.8284f, 0.1836f, -0.3105f, -78.207f,
            1.8086f, 0.2545f, -0.3146f, -73.524f,
            1.7795f, 0.3309f, -0.3193f, -68.315f,
            1.7398f, 0.4099f, -0.3243f, -62.689f,
            1.6891f, 0.4882f, -0.3296f, -56.752f,
            1.6278f, 0.5628f, -0.3350f, -50.612f,
            1.5570f, 0.6307f, -0.3406f, -44.375f,
            1.4787f, 0.6897f, -0.3461f, -38.149f,
            1.3953f, 0.7378f, -0.3515f, -32.040f,
            1.3099f, 0.7742f, -0.3567f, -26.157f,
            1.2255f, 0.7988f, -0.3617f, -20.606f,
            1.1454f, 0.8120f, -0.3662f, -15.494f,
            1.0726f, 0.8152f, -0.3703f, -10.929f,
            1.0096f, 0.8101f, -0.3738f, -7.018f,
            0.9588f, 0.7986f, -0.3766f, -3.867f,
            0.9222f, 0.7828f, -0.3786f, -1.585f,
            0.9014f, 0.7643f, -0.3798f, -0.277f,
            0.8970f, 0.7441f, -0.3800f, 0.000f,
            0.8970f, 0.7227f, -0.3800f, 0.000f,
            0.8970f, 0.6999f, -0.3800f, 0.000f,
            0.8970f, 0.6760f, -0.3800f, 0.000f,
            0.8970f, 0.6508f, -0.3800f, 0.000f,
            0.8970f, 0.6245f, -0.3800f, 0.000f,
            0.8970f, 0.5971f, -0.3800f, 0.000f,
            0.8970f, 0.5687f, -0.3800f, 0.000f,
            0.8970f, 0.5394f, -0.3800f, 0.000f,
            0.8970f, 0.5092f, -0.3800f, 0.000f,
            0.8970f, 0.4782f, -0.3800f, 0.000f,
            0.8970f, 0.4466f, -0.3800f, 0.000f,
            0.8970f, 0.4144f, -0.3800f, 0.000f,
            0.8970f, 0.3817f, -0.3800f, 0.000f,
            0.8970f, 0.3487f, -0.3800f, 0.000f,
            0.8970f, 0.3154f, -0.3800f, 0.000f,
            0.8970f, 0.2821f, -0.3800f, 0.000f,
            0.8970f, 0.2487f, -0.3800f, 0.000f,
            0.8970f, 0.2154f, -0.3800f, 0.000f,
        };

        // hunt_path.json, hunt_deep_path.json: the jaws' grip point gx, gy, gz for each frame (the test's frame, as above)
        public static readonly float[] CrocHuntGrip =
        {
            1.0000f, -0.0500f, -0.2200f,
            0.9238f, -0.0903f, -0.2193f,
            0.8247f, -0.1387f, -0.2173f,
            0.7101f, -0.1858f, -0.2141f,
            0.5882f, -0.2237f, -0.2099f,
            0.4679f, -0.2468f, -0.2049f,
            0.3576f, -0.2525f, -0.1993f,
            0.2642f, -0.2411f, -0.1931f,
            0.1931f, -0.2156f, -0.1866f,
            0.1466f, -0.1806f, -0.1800f,
            0.1246f, -0.1414f, -0.1734f,
            0.1246f, -0.1035f, -0.1669f,
            0.1422f, -0.0715f, -0.1607f,
            0.1719f, -0.0490f, -0.1551f,
            0.2077f, -0.0387f, -0.1501f,
            0.2435f, -0.0422f, -0.1459f,
            0.2731f, -0.0386f, -0.1427f,
            0.2926f, -0.0101f, -0.1407f,
            0.3000f, 0.0000f, -0.1400f,
            0.2758f, 0.0000f, -0.0844f,
            0.2185f, 0.0000f, 0.0705f,
            0.1577f, 0.0000f, 0.3007f,
            0.1118f, 0.0000f, 0.5446f,
            0.0730f, 0.0000f, 0.7724f,
            0.0285f, 0.0000f, 0.9618f,
            -0.0261f, 0.0000f, 1.1047f,
            -0.0844f, 0.0000f, 1.2056f,
            -0.1387f, 0.0000f, 1.2807f,
            -0.1877f, 0.0000f, 1.3478f,
            -0.2255f, 0.0000f, 1.4033f,
            -0.2621f, 0.0000f, 1.4555f,
            -0.3288f, 0.0000f, 1.4545f,
            -0.3501f, -0.0040f, 1.4618f,
            -0.4407f, -0.0258f, 1.4758f,
            -0.5794f, -0.0423f, 1.4854f,
            -0.7299f, -0.0383f, 1.4766f,
            -0.8636f, -0.0209f, 1.4579f,
            -0.9588f, -0.0065f, 1.4117f,
            -0.9996f, -0.0001f, 1.3807f,
            -0.9752f, -0.0869f, 1.4039f,
            -0.8711f, -0.1210f, 1.4589f,
            -0.7116f, -0.1083f, 1.5326f,
            -0.5219f, -0.0699f, 1.6129f,
            -0.3272f, -0.0271f, 1.6879f,
            -0.1527f, -0.0013f, 1.7456f,
            -0.0073f, 0.0000f, 1.7809f,
            0.1366f, -0.0000f, 1.8046f,
            0.2804f, 0.0000f, 1.8175f,
            0.4243f, -0.0000f, 1.8194f,
            0.5682f, 0.0000f, 1.8105f,
            0.7120f, 0.0000f, 1.7906f,
            0.8559f, 0.0000f, 1.7599f,
            0.9998f, 0.0000f, 1.7182f,
            1.1436f, 0.0000f, 1.6657f,
            1.2875f, -0.0000f, 1.6022f,
            1.4320f, -0.0003f, 1.5270f,
            1.5853f, -0.0014f, 1.4258f,
            1.7394f, 0.0018f, 1.3092f,
            1.8837f, 0.0045f, 1.1967f,
            2.0218f, 0.0036f, 1.0802f,
            2.1419f, -0.0020f, 0.9723f,
            2.2658f, -0.0050f, 0.8591f,
            2.4275f, -0.0012f, 0.6979f,
            2.5713f, 0.0006f, 0.5321f,
            2.6986f, -0.0016f, 0.3983f,
            2.8069f, -0.0028f, 0.2605f,
            2.8932f, -0.0026f, 0.1146f,
            2.9559f, -0.0012f, -0.0290f,
            2.9945f, 0.0006f, -0.1456f,
            3.0086f, 0.0017f, -0.2049f,
            3.0293f, -0.0012f, -0.2628f,
            3.0731f, 0.0038f, -0.3354f,
            3.0798f, 0.0264f, -0.4203f,
            3.0073f, 0.0523f, -0.4802f,
            2.8754f, 0.0527f, -0.4540f,
            2.7402f, 0.0448f, -0.3645f,
            2.6343f, 0.0369f, -0.2272f,
            2.5863f, 0.0290f, -0.0568f,
            2.6266f, 0.0212f, 0.1317f,
            2.7479f, 0.0133f, 0.2487f,
            2.8801f, 0.0055f, 0.2625f,
            2.9886f, -0.0023f, 0.1978f,
            3.0436f, -0.0101f, 0.0825f,
            3.0380f, -0.0179f, -0.0469f,
            2.9855f, -0.0257f, -0.1605f,
            2.9108f, -0.0335f, -0.2428f,
            2.8389f, -0.0414f, -0.2926f,
            2.7893f, -0.0493f, -0.3168f,
            2.7740f, -0.0564f, -0.3227f,
            2.7642f, -0.0632f, -0.3145f,
            2.7412f, -0.0779f, -0.2952f,
            2.7081f, -0.0960f, -0.2674f,
            2.6685f, -0.1133f, -0.2341f,
            2.6262f, -0.1268f, -0.1986f,
            2.5859f, -0.1352f, -0.1648f,
            2.5522f, -0.1391f, -0.1366f,
            2.5298f, -0.1401f, -0.1177f,
            2.5229f, -0.1402f, -0.1119f,
            2.5245f, -0.1406f, -0.1132f,
            2.5283f, -0.1427f, -0.1162f,
            2.5342f, -0.1477f, -0.1203f,
            2.5417f, -0.1567f, -0.1249f,
            2.5506f, -0.1705f, -0.1293f,
            2.5602f, -0.1896f, -0.1332f,
            2.5701f, -0.2142f, -0.1369f,
            2.5796f, -0.2444f, -0.1405f,
            2.5879f, -0.2800f, -0.1442f,
            2.5945f, -0.3205f, -0.1479f,
            2.5987f, -0.3652f, -0.1520f,
            2.6000f, -0.4131f, -0.1565f,
            2.6000f, -0.4631f, -0.1614f,
            2.6000f, -0.5136f, -0.1667f,
            2.6000f, -0.5630f, -0.1722f,
            2.6000f, -0.6094f, -0.1779f,
            2.6000f, -0.6505f, -0.1836f,
        };

        public static readonly float[] CrocHuntDeepGrip =
        {
            1.0000f, -0.0500f, -0.2200f,
            0.9238f, -0.0903f, -0.2193f,
            0.8247f, -0.1387f, -0.2173f,
            0.7101f, -0.1858f, -0.2141f,
            0.5882f, -0.2237f, -0.2099f,
            0.4679f, -0.2468f, -0.2049f,
            0.3576f, -0.2525f, -0.1993f,
            0.2642f, -0.2411f, -0.1931f,
            0.1931f, -0.2156f, -0.1866f,
            0.1466f, -0.1806f, -0.1800f,
            0.1246f, -0.1414f, -0.1734f,
            0.1246f, -0.1035f, -0.1669f,
            0.1422f, -0.0715f, -0.1607f,
            0.1719f, -0.0490f, -0.1551f,
            0.2077f, -0.0387f, -0.1501f,
            0.2435f, -0.0422f, -0.1459f,
            0.2731f, -0.0386f, -0.1427f,
            0.2926f, -0.0101f, -0.1407f,
            0.3000f, 0.0000f, -0.1400f,
            0.2758f, 0.0000f, -0.0844f,
            0.2186f, 0.0000f, 0.0703f,
            0.1585f, 0.0000f, 0.2851f,
            0.1089f, 0.0000f, 0.5208f,
            0.0658f, 0.0000f, 0.7428f,
            0.0196f, 0.0000f, 0.9302f,
            -0.0456f, 0.0000f, 1.0765f,
            -0.1372f, 0.0000f, 1.1866f,
            -0.2420f, 0.0000f, 1.2740f,
            -0.3507f, 0.0000f, 1.3524f,
            -0.4473f, 0.0000f, 1.4142f,
            -0.5304f, 0.0000f, 1.4555f,
            -0.6267f, 0.0000f, 1.4721f,
            -0.6577f, -0.0040f, 1.4792f,
            -0.7876f, -0.0258f, 1.4926f,
            -0.9992f, -0.0423f, 1.4917f,
            -1.2318f, -0.0383f, 1.4612f,
            -1.4203f, -0.0209f, 1.4310f,
            -1.5470f, -0.0065f, 1.3833f,
            -1.5995f, -0.0001f, 1.3537f,
            -1.5708f, -0.0901f, 1.3919f,
            -1.4492f, -0.1257f, 1.4569f,
            -1.2631f, -0.1124f, 1.5348f,
            -1.0420f, -0.0725f, 1.6156f,
            -0.8150f, -0.0282f, 1.6893f,
            -0.6115f, -0.0014f, 1.7457f,
            -0.4419f, -0.0000f, 1.7809f,
            -0.2740f, -0.0000f, 1.8046f,
            -0.1062f, -0.0000f, 1.8175f,
            0.0617f, -0.0000f, 1.8194f,
            0.2295f, -0.0000f, 1.8105f,
            0.3974f, 0.0000f, 1.7906f,
            0.5652f, 0.0000f, 1.7599f,
            0.7331f, 0.0000f, 1.7182f,
            0.9009f, 0.0000f, 1.6657f,
            1.0688f, -0.0000f, 1.6022f,
            1.2372f, -0.0003f, 1.5270f,
            1.4145f, -0.0014f, 1.4258f,
            1.5926f, 0.0018f, 1.3092f,
            1.7609f, 0.0045f, 1.1967f,
            1.9230f, 0.0036f, 1.0802f,
            2.0670f, -0.0020f, 0.9723f,
            2.2148f, -0.0050f, 0.8591f,
            2.4002f, -0.0012f, 0.6979f,
            2.5668f, 0.0006f, 0.5321f,
            2.7150f, -0.0016f, 0.3983f,
            2.8413f, -0.0028f, 0.2605f,
            2.9421f, -0.0026f, 0.1146f,
            3.0153f, -0.0012f, -0.0290f,
            3.0606f, 0.0006f, -0.1456f,
            3.0781f, 0.0017f, -0.2049f,
            3.0994f, -0.0012f, -0.2628f,
            3.1421f, 0.0038f, -0.3354f,
            3.1464f, 0.0264f, -0.4203f,
            3.0706f, 0.0523f, -0.4802f,
            2.9347f, 0.0527f, -0.4540f,
            2.7950f, 0.0448f, -0.3645f,
            2.6840f, 0.0369f, -0.2272f,
            2.6306f, 0.0290f, -0.0568f,
            2.6654f, 0.0212f, 0.1317f,
            2.7810f, 0.0133f, 0.2487f,
            2.9075f, 0.0055f, 0.2625f,
            3.0105f, -0.0023f, 0.1978f,
            3.0603f, -0.0101f, 0.0825f,
            3.0500f, -0.0179f, -0.0469f,
            2.9934f, -0.0257f, -0.1605f,
            2.9153f, -0.0335f, -0.2428f,
            2.8409f, -0.0414f, -0.2926f,
            2.7897f, -0.0493f, -0.3168f,
            2.7740f, -0.0564f, -0.3227f,
            2.7642f, -0.0632f, -0.3145f,
            2.7412f, -0.0779f, -0.2952f,
            2.7081f, -0.0960f, -0.2674f,
            2.6685f, -0.1133f, -0.2341f,
            2.6262f, -0.1268f, -0.1986f,
            2.5859f, -0.1352f, -0.1648f,
            2.5522f, -0.1391f, -0.1366f,
            2.5298f, -0.1401f, -0.1177f,
            2.5229f, -0.1402f, -0.1119f,
            2.5245f, -0.1406f, -0.1132f,
            2.5283f, -0.1427f, -0.1162f,
            2.5342f, -0.1477f, -0.1203f,
            2.5417f, -0.1567f, -0.1249f,
            2.5506f, -0.1705f, -0.1293f,
            2.5602f, -0.1896f, -0.1332f,
            2.5701f, -0.2142f, -0.1369f,
            2.5796f, -0.2444f, -0.1405f,
            2.5879f, -0.2800f, -0.1442f,
            2.5945f, -0.3205f, -0.1479f,
            2.5987f, -0.3652f, -0.1520f,
            2.6000f, -0.4131f, -0.1565f,
            2.6000f, -0.4631f, -0.1614f,
            2.6000f, -0.5136f, -0.1667f,
            2.6000f, -0.5630f, -0.1722f,
            2.6000f, -0.6094f, -0.1779f,
            2.6000f, -0.6505f, -0.1836f,
        };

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
