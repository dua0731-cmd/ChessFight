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
        public const float TigWiggle = 1.2f, TigVDown = 9f, TigCatch = .45f, TigEatRail = 1.5f, TigTurnRail = 1.4f, TigVUp = 8.5f,
                           TigVBank = 7.5f, TigCatchTop = .4f, TigEatTop = 1.65f;
        public const float TigVFrom = 3f, TigAccelDown = 18f, TigAccelUp = 12f, TigBrakeDown = 12f, TigBrakeUp = 10f;
        public const float TigVCatch = 4.5f, TigCatchSlide = .9f, TigVCatchTop = 3f, TigCatchTopSlide = .45f;
        // (12-22, 5th pass) from the meal's crouch into the wiggle's and out of that into the sprint its middle's height
        // changes over TigLieFor s: in one step (0.16 m and 0.11 m) the picture, lifted back by the same, jumped with it
        // whenever a frame and a step did not line up (the body at 15.8 m/s on the online clock at 120 Hz).
        public const float TigLieFor = .3f;
        // 12-23 (the user: "고기를 물고 돌 때 아직 여전히 부자연스러움"): it turned round with the meat in 0.6 s at the rail and 0.5 s
        // on the top - 4.2 m of tiger whipped round. 0.95 and 0.75 s now, the stages with them 1.4 s (1 before) and 1.65 s
        // (1.4), eating at the rail 1.5 s (1.6): a turn 0.55 s longer in all (11.93 s on a straight line). It shoves whoever
        // stands there as long as it turns (0.95 s, 0.6 before).
        public const float TigRiseFor = .3f, TigTurnFrom = .3f, TigTurnFor = .95f, TigTopTurnFor = .75f;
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

        // Where a paw comes down (12-23): d metres on along this run's track (before its start and past its end straight on),
        // `left` metres to its left, on the ground there; and the way along the ground there.
        public static Vector3 TigerTrackPoint(int k, long turn, bool up, float d, float left, out Vector3 along)
        {
            float all = TrackOf(k, turn, up)[RunTrackSteps], way = Mathf.Sign(RunTo(up) - RunFrom(up));
            float r = d <= 0f ? RunFrom(up) + way * d : d >= all ? RunTo(up) + way * (d - all) : TrackRadius(k, turn, up, d / all);
            Vector3 At(float x) => TigerAt(k, x, TigerSway(k, turn, up, x));
            Vector3 p = At(r), ahead = At(r + way * .1f) - At(r - way * .1f);
            Vector3 flat = new Vector3(ahead.x, 0f, ahead.z).normalized;
            Vector3 OnGround(Vector3 q)
            {
                float b = Bearing(q);
                q.y = Ground(Radius(q), b < 0f ? b + 360f : b);
                return q;
            }
            p = OnGround(p + Vector3.Cross(flat, Vector3.up) * left);
            along = (OnGround(p + flat * .1f) - OnGround(p - flat * .1f)).normalized;
            return p;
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
            float round = 180f * Ease((u - (TigEatTop - TigTopTurnFor)) / TigTopTurnFor);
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
    }
}
