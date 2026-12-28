using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal menagerie's clock (R1121): the elephants.
    // Moved out of RoyalMenagerieTimes.cs unchanged (2026-12-23) so each animal can be worked on in its own file.
    public static partial class RoyalMenagerieTimes
    {
        // ------------------------------------------------------------------ ② elephants following and winding their trunks

        // The user (12-20): "코끼리 부분에 연출을 코끼리가 코로 플레이어들을 사냥하는 걸로 연출을 할 거기 때문에 그곳 레벨 디자인
        // 수정"; (12-21) "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적을 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서
        // 돌릴거야"; (12-22) "장치 판정 변경하고 남은 점 보완". Four elephants on the board (8 x 8 squares of 4.2 m, fenced, in by
        // the pit's gate mid-west, out mid-east to the wall elephant's net), staggered as a slalom (ElephantSpot: two west,
        // two east, each pair astride the gates' line). Each stands at its home facing the way in until someone on the board is
        // within SightR of it; then it walks after the nearest (WalkV 1.2 m/s, slower than a running pawn's 2.5: run and it
        // is shaken off, falter and it closes in), turning by its steps (TurnStand 50 deg/s where it stands, TurnWalk 22
        // walking - NOTES '걱정거리 8'), never more than LeashR from its home, ApartR from another elephant, FenceGap from a
        // fence or GateClear from a gate. A dust ring runs just ahead of whoever it follows (12-23). When they are in front of it within reach
        // (ReachMin - ReachMax, ReachCone off its face) it stops and reaches: the ring stops and turns red (LockT), the trunk
        // after whoever is in it (GrabR); then the one whose neck the coil closes round is caught (GrabNeck below) - the trunk
        // winds round them (90 deg at the grab, 260 at the top),
        // lifts them LiftH (LiftT, the test's 1.5 m in 1.1 s), holds them before its eyes (StareT), and unwinds them down to the
        // floor like a top's string (PullT): they spin out (SpinT) and stagger, dizzy (DizzyT); the elephant trumpets
        // (TrumpetT). A pawn caught or set down is spared by every elephant SpareT more. An empty ring: the trunk winds round
        // the air (EmptyT). Run 2.5 m/s out of a red ring: 1.1 m in LockT, still in it and the coil after them - turn back at
        // a sprint (3.6: faster than the coil, ReachV) or dive out (12-23: sprinting straight on is into the coil). 12-22: LockT 0.6 -> 0.45 with the coil after them (the flow model: 6
        // pawns caught 10 % at 0.6 - most of the ring's catches had been whoever was anywhere in it - 27.6 % now).
        // Who is followed and caught: every PC from the pawns it sees (as the orangutans' hands); the carry (IMachineCarry: the
        // jewel workshop's claws' flight) and the stagger only where the characters are simulated (ObstacleClock.Authority).
        // Numbers and the flow model: ArtSource/PawnRush/RoyalMenagerie/menagerie_elephants.py.
        // ---- how hard the elephants are (12-23, the user: "코끼리 움직임 자체는 좋아 근데 이 구간이 너무 쉬어서 더 많이 붙잡히게 하면
        // 좋을 듯") ---- every number to make them catch more or less is in this block; the walk, the turns, the red time and
        // the clips stay as they are. In brackets: harder / easier. After a change run
        // ArtSource/PawnRush/RoyalMenagerieModels/animals/elephant/rm_elephant_difficulty.cs (a simulation, the same numbers in
        // its Knobs). Why it was easy: whoever just sprinted straight on was never caught (the ring stopped under them and
        // 3.6 m/s took them out of it), and most crossed before an elephant had turned round to them.
        // THE knob: how far each home is moved in toward the gates' line (m). In the simulation, six players of all kinds caught
        // at .6: 32 % / 1.2: 40 % / 2.3: 42 % (12-22's device: 19 %); real pawns running straight through are caught more (Play, six at a
        // time: NOTES.md). (up / down; 0 - 2.3)
        // (12-28, the user: "동물원 맵 코끼리 난이도가 좀 낮아 조금 올려줘": 1.2 -> 1.5)
        public const float HomeIn = 1.5f;
        // how far each turns at rest from the west toward the gates' line (deg): sooner round to whoever comes (up / down)
        // (12-25: 40 -> 55, and IdleLook 70 -> 55 - strolling more, they faced away more often: 54 % caught in the simulation;
        // 57 % now, 59 % before the new walk)
        public const float RestIn = 55f;
        // it sees whoever is on the board this near its middle and lets go of them this far off (m) (up / down; over 11 the
        // north-west one may see the validation's stand-in by the south-west one from a stroll) (12-28: 9 / 11 -> 10 / 12)
        public const float SightR = 10f, LoseR = 12f;
        // cutting them off: the ring runs RingLeadT s ahead of whoever is followed (at their pace, at most RingLeadMost m: they
        // are always inside it, GrabR), the elephant turns to where they are AimLeadT s on. Going straight on is what gets
        // caught; stopping, turning back or diving gets out. (up to LockT / down: at 0 a sprint straight on is safe again.)
        // PaceEase: their pace is smoothed over this long (s)
        public const float RingLeadT = .45f, RingLeadMost = 1.2f, AimLeadT = .8f, PaceEase = .2f;
        // 12-28: whoever is faster than a sprint - diving on end, straight across: the ring closed in behind them and 6 in 10
        // got over for nothing, alone, in 8 s - has it further ahead, up to RingLeadFast (m; on their way, a step before them) 1 m/s
        // over LeadFrom. A dive aside or back gets out as before. (up / down to RingLeadMost)
        public const float RingLeadFast = 1.8f, LeadFrom = 3.7f;
        public static float RingLead(float pace) => Mathf.Lerp(RingLeadMost, RingLeadFast, pace - LeadFrom);
        // spared by every elephant: after a catch, once steady again (s) - nobody is caught twice in a row (12-22: 4 s, 6 of
        // 100 twice; at 8: 2) - and after getting out of a red ring (12-23 Play: at 3 the
        // real pawns that react well got out of 11 of 18 rings and still 7 of 8 were caught, by the next one) (down / up)
        // (12-28: 8 -> 7 and 5 -> 3, the pawns' dodge a dive by now)
        public const float SpareT = 7f, DodgeT = 3f;
        // it follows someone at least this long (s) before the ring may turn red: the dust ring is read first, and the last
        // catch's or miss's clip has faded out (12-23 Play: red 0.04 s after the last one ended, the new clip's start under the
        // old one's last 0.96 snapped its ears at 28 m/s) (down, not under the fade-out's 0.4 / up)
        // WakeT: it looks before it goes (12-25): its body sets off this long (s) after it has seen someone
        public const float NoticeT = .42f, WakeT = .25f;
        // (the coil's pace ReachV below is a sprint's less 0.4: over 3.6 no dodge but a dive would work)

        public const float Sq = 4.2f, BoardX0 = -4f * Sq, BoardX1 = 4f * Sq, BoardZ0 = CZ - 4f * Sq, BoardZ1 = CZ + 4f * Sq;
        public const float GateHalf = 3.15f;   // the paddock's gates mid-west and mid-east, 6.3 m wide
        public const float ElephantL = 5f, ElephantW = 3f, ElephantH = 4.6f;
        public const int Elephants = 4;
        static readonly Vector3[] Homes = { new Vector3(-8.4f, 0f, CZ + 6.3f - HomeIn), new Vector3(-4.2f, 0f, CZ - 7.35f + HomeIn), new Vector3(4.2f, 0f, CZ + 7.35f - HomeIn), new Vector3(8.4f, 0f, CZ - 6.3f + HomeIn) };
        // the walk and the turns (12-25, the user: "타겟 시 여전히 걸어 올 때 약간 부자연스러움 ... 모든 동작을 자연스럽게": it turned
        // like a top about its middle, 50 deg/s flat out, stopped to do it, and reached or lost its pace in 0.7 s). A body of
        // some tons now: its pace and its turn come to what it wants as a critically damped spring does (PaceRate, TurnRate
        // 1/s: no corner in either; 1.2 m/s 1.2 s after setting off, StopWay m to stand still from it). It walks on round a
        // curve instead of stopping to turn (PaceShare), its forelegs stepping round its hind ones (Pivot m behind its
        // middle). A forefoot goes no faster than FeetV over the ground (the walk's pace and the turn at FeetArm together:
        // TurnCap), at most TurnStand
        public const float WalkV = 1.2f, PaceRate = 3.2f, TurnRate = 5f, TurnGain = 1.5f, TurnStand = 42f, FeetV = 1.42f, FeetArm = 1.75f, Pivot = .4f;
        // at rest (12-22, "계속 자연스럽게 움직이다가 … 끝난 후도 자연스럽게"): every beat (RestBeat) each elephant does the next of
        // its plan - stand, graze, stroll to a spot within StrollR of its home at StrollV, turn to look up to IdleLook off its
        // rest heading (RestPlan: a hash of its number and the beat), turning at most IdleTurn deg/s; after a catch or a miss
        // it walks back at BackV and is at rest again within BackNear of its home.
        // 12-25 (the user: "코끼리도 평소에는 지금보다 약간 더 움직여야 하며"; 26 s of rest measured: 1.26 m walked each, 19 s of it
        // standing, 21 s on end at the worst, the four changing at the same moment): two strolls in five beats instead of one
        // in four, a little longer and quicker (StrollR 1.6 -> 2.3, StrollV .45 -> .6), never more than two beats without one
        // and one of those two a turn; the beats of each its own, 0.6 - 1.4 of IdleBeat long
        // 12-22 Play: it stands, grazes and looks where it is (within RestNear of its home; farther, it walks home first),
        // facing as it faces (kept within IdleLook of its rest heading; a look turns to its own heading): back home after a
        // stroll it had turned round for the whole next beat (up to 180 deg at IdleTurn) and never grazed. A stroll goes
        // StrollMin - StrollR from its home (at less it was a shuffle of 0.3 m)
        public const float IdleBeat = 6f, StrollR = 2.3f, StrollV = .6f, IdleLook = 55f, IdleTurn = 25f, BackV = .8f, BackNear = 1.2f;
        // a stroll heads off within StrollAhead of where it faces as the beat begins (its end kept within StrollR of home;
        // 12-22 Play: a spot anywhere round its home had it turn up to 180 deg at IdleTurn first - 4 s of a stroll beat
        // went by turning, 0.36 m walked)
        public const float StrollMin = 1.3f, RestNear = StrollR + .3f, StrollAhead = 75f, LookLeast = 40f;

        // The most it may turn (deg/s) walking at `speed`: what is left of its forefeet's pace.
        public static float TurnCap(float speed) =>
            Mathf.Min(TurnStand, Mathf.Sqrt(Mathf.Max(0f, FeetV * FeetV - speed * speed)) / FeetArm * Mathf.Rad2Deg);

        // The share of its pace it walks at toward a bearing `off` degrees off its face: all within 25, less the further round
        // it has to turn (0.42 across, 0.2 behind it: it walks a curve round).
        public static float PaceShare(float off)
        {
            off = Mathf.Abs(off);
            return off < 90f ? Mathf.Lerp(1f, .42f, Ease((off - 25f) / 65f)) : Mathf.Lerp(.42f, .2f, Ease((off - 90f) / 60f));
        }

        // `v` brought to `want`, `a` its rate of change: a critically damped spring's step (exact: the same at any step rate).
        public static void Settle(ref float v, ref float a, float want, float rate, float dt)
        {
            float off = v - want, pull = a + rate * off, e = Mathf.Exp(-rate * dt);
            v = want + (off + pull * dt) * e;
            a = (a - rate * dt * pull) * e;
        }

        // How far it still goes, stopping from `v` (m) changing by `a`.
        public static float StopWay(float v, float a) => Mathf.Max(0f, (2f * v + a / PaceRate) / PaceRate);

        public enum ElephantRest { Stand, Graze, Stroll, Look }

        // The beat elephant `e` rests in at `now` (its clock): IdleBeat s each, its own start in them, every beat's own start up
        // to 0.4 of one late (hashes) - 0.6 to 1.4 of IdleBeat long, no two elephants changing together.
        public static long RestBeat(int e, double now)
        {
            double x = now / IdleBeat + .27 * e + MenagerieHash.Hash01(e, 21);
            long k = (long)Math.Floor(x);
            return x - k < .4 * MenagerieHash.Hash01(e, k, 22) ? k - 1 : k;
        }

        // What elephant `e` does at rest in beat `beat` (RestBeat): what, where it walks to (its home for all but a stroll) and
        // the heading it turns to.
        public static ElephantRest RestPlan(int e, long beat, out Vector3 spot, out float heading)
        {
            // five beats: a stroll, one or two of the others, a stroll, the rest of them - the two that come together a look
            // round and one it stands still for (12-25; before: each of the four once in four beats, in any order)
            long cycle = (long)Math.Floor(beat / 5.0);
            int slot = (int)(beat - cycle * 5), p = Mathf.Min(7, (int)(MenagerieHash.Hash01(e, cycle, 20) * 8.0));
            bool pairFirst = (p & 1) != 0, lookFirst = (p & 2) != 0;
            var still = (p & 4) != 0 ? ElephantRest.Graze : ElephantRest.Stand;
            int second = pairFirst ? 3 : 2, pair = pairFirst ? 1 : 3;
            var what = slot == 0 || slot == second ? ElephantRest.Stroll
                : slot == pair ? (lookFirst ? ElephantRest.Look : still)
                : slot == pair + 1 ? (lookFirst ? still : ElephantRest.Look)
                : still == ElephantRest.Graze ? ElephantRest.Stand : ElephantRest.Graze;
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
        // whom it follows and how far it goes (ApartR 7.6 -> 9.6, 12-23: their ears reach 3.5 m from their middles, and with
        // six real pawns between them two elephants' ears came within 1.5 m of each other - 2.5 m clear now, however they turn)
        // (12-28: 9.6 -> 9.8, their homes 0.3 m further in: their ears came to 2.46 m from each other's)
        public const float LeashR = 4.6f, ApartR = 9.8f, FenceGap = 3.9f, GateClear = 7.5f, HuntHigh = 3f, Retarget = 1.5f;
        // the reach and the catch
        public const float ReachMin = 3f, ReachMax = 5f, ReachCone = 35f, StopGap = 4.25f, SlowGap = .7f, LockT = .45f, GrabR = 1.6f, GrabHigh = 2.5f;
        // and no more than ReachSide m to the side of its face (12-22, a real pawn: locked 35 deg off at 5 m, the trunk fell
        // 9 cm short of the coil - it lines its trunk up first; 35 deg up to 3.5 m, 24 deg at 5 m)
        public const float ReachSide = 2f;
        // 12-22 (the coordinator, after the user on the crab: "실제 기물에 안집혔는데 판정이 돼 ... 프레임별로 ... 사실적으로";
        // the ring caught whoever stood within GrabR - a real pawn 1.2 m from the coil's middle as it closed, the trunk round
        // nobody): in the reach the coil's middle follows the one in the ring (their neck, aimed where their pace puts them
        // as it closes, at most ReachLead ahead: 12-23 1 -> 1.65, a sprint's way in LockT) at up to ReachV, speeding up and slowing by at most ReachAcc, in the ring
        // (GrabR: it says "the trunk reaches in here"), ReachMin - ReachMax from its middle, ReachSide off its face, ReachLow -
        // ReachHigh over the floor. Caught is whose neck is within GrabNeck of it across and GrabNeckUp along as it closes:
        // inside the wound trunk (the coil's path 0.27 from its middle, the trunk's radius 0.19 - 0.21 at its wound end,
        // Elephant_anim.fbx: 0.06 - 0.08 open in the middle); else it closes on the air. The caught one's body comes onto the
        // coil's hold over HeldAlignT.
        // ReachV under a sprint (3.6), over a run (2.5): a run cannot shake the coil off, a sprint can (and a dive).
        public const float ReachV = 3.2f, ReachAcc = 40f, ReachLead = 1.65f, ReachLow = .3f, ReachHigh = 1.6f;
        public const float GrabNeck = .08f, GrabNeckUp = .15f, HeldAlignT = .2f;
        // what follows a catch (s from the grab) and the pawn's part
        public const float LiftT = 1.1f, LiftH = 1.5f, StareT = .35f, PullT = .6f, TrumpetT = 2.1f, HoldT = LiftT + StareT + PullT + TrumpetT;
        public const float SpinT = .87f, DizzyT = 1f, EmptyT = 2.7f, CarryT = LiftT + StareT + PullT + SpinT;
        // the coil's middle CoilAbove over the caught one's feet: a pawn's neck under its head (12-22, a real RagdollPawn
        // 0.98 m tall, narrowest 0.5 - 0.58 m up: at 0.8 the loop sat round its head)
        // (held 1.2 m out before the trunk's root, 12-25: at 3.9 - 4.6, right under it, half a metre of the trunk too much folded
        // back under its chin and flipped from one fold to the next)
        public const float CoilGrab = 90f, CoilFull = 260f, CoilAbove = .58f, HoldAhead0 = 4.8f, HoldAhead1 = 5f, ClearOf = 3.4f;
        // the trunk's root ahead of its middle (the model, 12-21 test) and how near its middle a pawn's feet can be held
        public const float TrunkRoot = 3.63f;
        // a pawn on the floor after the unwind: its base's friction slows its spin evenly (the test's top, mu 0.3)
        // (12-25: the coil comes off in 0.6 s instead of 0.35 - its end turned 1,240 deg/s, a flick of the last frames - and the
        // pawn spins on as long over a smoother floor, mu 0.3 -> 0.17; the trumpet 1.6 -> 2.1 s, its trunk let down slowly)
        public const float SpinMu = .17f, SpinBase = .32f, SpinBody = .2f;

        public static Vector3 ElephantSpot(int e) => Homes[e];   // its home
        // At home each faces west (toward whoever comes in by the gate), RestIn round toward the gates' line.
        public static float RestYaw(int e) => -90f - Mathf.Sign(Homes[e].z - CZ) * RestIn;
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
        // string), fastest at the release (2 x 260 / PullT, 870 deg/s); on the floor its base's friction slows it evenly
        // ((4/3) mu g r_base / r^2, ~1020 deg/s^2: 0.85 s and a turn more).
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
    }
}
