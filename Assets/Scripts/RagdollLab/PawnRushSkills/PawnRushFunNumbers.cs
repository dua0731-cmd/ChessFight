using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test (12-05, 폰러쉬-스킬-재미_12-05/03_설계/종합안.md 4절 ①, the draft's work list A and B): the
    /// trial numbers and the body hindrances, played only while the one switch is on (<see cref="PawnRushFunTest.On"/>) and
    /// the part's own knob here is on. Off, everything is origin/main's. Nothing here is serialized (a changed default does
    /// not wait for a prefab): a value changed here is the value played. Notes: 04_구현/fun_numbers_cc.md (chess3333).
    ///
    ///   Numbers      the skills' numbers (A), put into a PawnRushSkillParams by <see cref="Follow"/> - the course's in a
    ///                Pawn Rush round on every PC (PawnRushCourseSkills), the skill test's (PawnRushSkillBed) and the skill
    ///                tree's facts (PawnRushSkillFacts) - and taken back out when the switch goes off
    ///   PinRubber    175 핀!: a rubber pin (Cc4.Pinned 2.5 s) in place of 멈춤; free inside 2 m, past it "띠용" back to the
    ///                pin and 콰당! 0.8 s - never off an edge (one on the way back: a 0.4 s teeter and the pin pops)
    ///   HolySlip     147 성수병: an enemy stepping in slides 1 m on a diagonal, 엉덩방아 0.8 s, then 미끌미끌 1.5 s (not 지침)
    ///   DiagSpin     181 대각선 공격: up 1.5 m, 2 m out to its side, none ahead, spinning like a top
    ///   CcTuning     PawnRushCcTuning's StrongTry with the same-person guard 1.5 s and the names popping (5 v 5, 6 v 6)
    ///   RookClimb    the rook climbs at 1.0 (0.7) in a Pawn Rush round
    /// The cooldowns and charges are the timing table's (Core, PawnRushSkillTiming: the trial bundle while the switch is on).
    /// Online the host runs the pieces, so the host's knobs are the game's; every PC draws the moments the host raises.
    /// </summary>
    public static class PawnRushFunNumbers
    {
        // ---------------------------------------------------------------- the knobs (each needs the switch on as well)

        /// <summary>The skills' numbers below (A).</summary>
        public static bool Numbers = true;
        /// <summary>175 핀!'s rubber pin.</summary>
        public static bool PinRubber = true;
        /// <summary>147 성수병's slippery puddle.</summary>
        public static bool HolySlip = true;
        /// <summary>181 대각선 공격's spin.</summary>
        public static bool DiagSpin = true;
        /// <summary>The hindrances felt harder (PawnRushCcTuning.FunTry).</summary>
        public static bool CcTuning = true;
        /// <summary>The rook's climbing at <see cref="RookClimbScale"/> in a Pawn Rush round.</summary>
        public static bool RookClimb = true;

        public static bool NumbersOn => PawnRushFunTest.On && Numbers;
        // 12-05 review (correctness): the body parts and the CC part play where the test is - a Pawn Rush round
        // (CourseSkills.SkillTree: the match, its offline section and map tests) or the skill test bed - not the tutorial,
        // the practice yard or another mode (as PawnRushFunHud.Round). The words (How, Card, FactsCc) ask the knobs alone.
        public static bool PinOn => PawnRushFunTest.On && PinRubber && Here;
        public static bool SlipOn => PawnRushFunTest.On && HolySlip && Here;
        public static bool DiagOn => PawnRushFunTest.On && DiagSpin && Here;
        public static bool CcOn => PawnRushFunTest.On && CcTuning && Here;
        public static bool ClimbOn => PawnRushFunTest.On && RookClimb;

        /// <summary>A place the test's body parts play: a Pawn Rush round with the skill system, or the skill test bed.</summary>
        public static bool Here => PawnRushCourseSkills.SkillTest || BedOpen;
        /// <summary>The skill test bed (PawnRushSkillBed) is up: it plays the test's numbers (Fresh) and its body parts too.</summary>
        public static bool BedOpen;

        // ---------------------------------------------------------------- A: the numbers (P = PawnRushSkillParams; was → now)

        /// <summary>181 대각선 공격: the cells' angles off ahead (25-65° → 15-75°).</summary>
        public static float DiagInner = 15f, DiagOuter = 75f;
        /// <summary>176 점프&amp;밟기: the mark's reach (6 → 4 m), how far over (1 → 0.5 m) and under (4 → 1 m) where it rose.</summary>
        public static float MarkRange = 4f, MarkAbove = 0.5f, MarkBelow = 1f;
        /// <summary>납작이's longest (8 → 3 s; the five presses stay).</summary>
        public static float FlatSeconds = 3f;
        /// <summary>175 핀!: the wind-up (0.15 → 0.4 s) and the beam's width (0.4 → 0.6 m).</summary>
        public static float BeamPrep = 0.4f, BeamWide = 0.6f;
        /// <summary>147 성수병: the puddle across (3 → 3.5 m) and how long it stays (10 → 8 s; R1023, the 12-07 playtest's nerf:
        /// 5 s as in 폰 러쉬).</summary>
        public static float WaterSize = 3.5f, WaterSeconds = 5f;
        /// <summary>178 힘세지기: the run while big (0.9 → 1.0).</summary>
        public static float StrongMove = 1f;
        /// <summary>164 무엄하다!: the breath in (0.4 → 0.6 s).</summary>
        public static float ShoutBreath = 0.6f;
        /// <summary>143 뒷발차기: the rear's bob before the kick (kickWindup 0.2 → 0.35 s; the 3판's kick shares it).</summary>
        public static float KickWindup = 0.35f;
        /// <summary>143 뒷발차기: how high the one kicked flies (0.8 m as it is; 2 to compare R965's meeting).</summary>
        public static float KickThrowUp = 0.8f;

        // ---------------------------------------------------------------- B: the body hindrances

        /// <summary>175: the pin (s), the band (m); past it: back to the pin over an arc this high (m), down this long (s).</summary>
        public static float PinSeconds = 2.5f, PinLeash = 2f, PinSnapHigh = 0.6f, PinSnapFlop = 0.8f;
        /// <summary>175: one catch costs at most this (s, the draft's 2-4: 4) - the snap's 콰당! is cut short late in the pin;
        /// the flight and the getting up are reckoned at <see cref="PinSnapOverhead"/> (s, a guess).</summary>
        public static float PinMaxLoss = 4f, PinSnapOverhead = 1f;
        /// <summary>175: how far past the band a landing may still be snapped back (m; 12-05 review, level). Farther (a launch
        /// pad's throw, a jump and dive away), or when the metres back would make the catch cost more than PinMaxLoss, the pin
        /// just pops where it is.</summary>
        public static float PinSnapMaxExtra = 1.5f;
        /// <summary>147: 미끌미끌 (s), 엉덩방아 (s), the slide along the diagonal (m) and its hop (m).</summary>
        public static float SlipSeconds = 1.5f, SlipFlop = 0.8f, SlipSlide = 1f, SlipSlideHigh = 0.25f;
        /// <summary>181: up (m), out to its side (m), ahead (m), and the spin (turns a second).</summary>
        public static float DiagUp = 1.5f, DiagSide = 2f, DiagForward = 0f, DiagTurns = 1.25f;
        /// <summary>The same-person guard while the CC part is on (s; StrongTry's 1, 1.5 for 5 v 5 and 6 v 6 - JY 12-05).</summary>
        public static float CcRepeatGuard = 1.5f;
        /// <summary>The rook's climbing (ChessPieces' 0.7 → 1.0).</summary>
        public static float RookClimbScale = 1f;

        /// <summary>The moments of the rubber pin: SkillFxKind.JyBeam with these counts (the beam's own are 0, 1 and 2..3;
        /// PawnRushSkillFx.FunPin.cs draws them, nothing else reads JyBeam past 0).</summary>
        public const int PinStuck = 20, PinSnap = 21, PinPop = 22;

        static PawnRushFunNumbers()
        {
            PawnRushFunTest.Part("시험안 쿨(PawnRushSkillTiming)", () => !PawnRushSkillTiming.ByHand || PawnRushSkillTiming.Selected == PawnRushSkillTiming.Trial);
            PawnRushFunTest.Part("숫자", () => Numbers);
            PawnRushFunTest.Part("핀 고무줄", () => PinRubber);
            PawnRushFunTest.Part("성수병 미끌", () => HolySlip);
            PawnRushFunTest.Part("대각선 팽이", () => DiagSpin);
            PawnRushFunTest.Part("CC 세기", () => CcTuning);
            PawnRushFunTest.Part("룩 오르기 1.0", () => RookClimb);
            // 12-05 merge: the other builders' parts, so the one line names them all (the match log adds its own,
            // PawnRushPlayLog - it lives where this cannot see).
            PawnRushFunTest.Part("나이트 포크 귀환", () => PawnRushKnightFun.ForkHome);
            PawnRushFunTest.Part("나이트 머리 쿵", () => PawnRushKnightFun.ForkBonk);
            PawnRushFunTest.Part("나이트 공중 스킬", () => PawnRushKnightFun.AirSkills);
            PawnRushFunTest.Part("공중 뒷발 스프링 없음", () => PawnRushKnightFun.AirKickNoSpring);
            PawnRushFunTest.Part("나이트 콧김", () => PawnRushKnightFun.Snort);
            PawnRushFunTest.Part("승격 수", () => PawnRushPromoFun.CountOn);
            PawnRushFunTest.Part("같은 기물 막기", () => PawnRushPromoFun.NoDuplicatesOn);
            PawnRushFunTest.Part("카펫 되감기", () => PawnRushQueenRookFun.CarpetRewind);
            PawnRushFunTest.Part("카펫 준비", () => PawnRushQueenRookFun.CarpetPrep > 0.01f);
            PawnRushFunTest.Part("성벽 걷기", () => PawnRushQueenRookFun.WallWalk);
            PawnRushFunTest.Part("성벽 위 못 서기", () => PawnRushQueenRookFun.WallNoStand);
            PawnRushFunTest.Part("무엄하다 밀기", () => PawnRushQueenRookFun.InsolentPop && PawnRushQueenRookFun.InsolentPush > 0.01f);
            PawnRushFunTest.Part("퀸 준비 중 달리기", () => PawnRushQueenRookFun.QueenRunsInPrep);
            PawnRushFunTest.Part("옛 스텝", () => PawnRushFunHud.OldStep);
            PawnRushFunTest.Part("점프 끊기", () => PawnRushFunHud.JumpCut);
            PawnRushFunTest.Part("스텝 땅에서만", () => PawnRushFunHud.StepGround);
            PawnRushFunTest.Part("날아오는 화살표", () => PawnRushFunHud.IncomingArrow);
            PawnRushFunTest.Part("카펫 화살표", () => PawnRushFunHud.IncomingCarpetRoll);
            PawnRushFunTest.Part("물음표", () => PawnRushFunHud.QuestionMark);
            PawnRushFunTest.Part("키 안내", () => PawnRushFunHud.KeyHints);
            PawnRushFunTest.Part("튜토리얼 글", () => PawnRushFunHud.TutorialText);
            PawnRushFunTest.Part("비숍 배 미끄럼", () => PawnRushFunHud.BellySlide);
            PawnRushFunTest.Part("룩 단단한 몸", () => PawnRushFunHud.SolidBody);
            PawnRushFunTest.Part("놀림 고리", () => ChessFight.Game.PawnRushTease.Knob);
        }

        // (12-05 review: the lobby codex's climbing bar is ChessPieces' again - it is every mode's; the rook's 1.0 in a Pawn
        // Rush round is a row of the codex's Pawn Rush part instead, PawnRushCodexRows.)

        // ---------------------------------------------------------------- the numbers into a PawnRushSkillParams

        /// <summary>origin/main's own numbers, to put back.</summary>
        static readonly PawnRushSkillParams Origin = new PawnRushSkillParams();

        sealed class Seen
        {
            public bool fun, pawnRush;
        }

        static readonly ConditionalWeakTable<PawnRushSkillParams, Seen> seen = new ConditionalWeakTable<PawnRushSkillParams, Seen>();
        static readonly List<WeakReference<PawnRushSkillParams>> followed = new List<WeakReference<PawnRushSkillParams>>();
        static bool hooked;

        /// <summary><paramref name="s"/>'s numbers as the switch says: the trial's in a Pawn Rush round
        /// (<paramref name="pawnRush"/>) while <see cref="NumbersOn"/>, origin/main's otherwise. Cheap when nothing changed
        /// (the course calls it every frame); only the numbers below are touched, and only when the answer changes, so a
        /// number changed in the Inspector stays until then. Also keeps the CC part as the switch says.</summary>
        public static PawnRushSkillParams Follow(PawnRushSkillParams s, bool pawnRush)
        {
            PawnRushCcTuning.FollowFunTest();
            if (s == null) return null;
            Hook();
            if (!seen.TryGetValue(s, out var st))
            {
                st = new Seen();
                seen.Add(s, st);
                followed.RemoveAll(w => !w.TryGetTarget(out _));
                followed.Add(new WeakReference<PawnRushSkillParams>(s));
            }
            st.pawnRush = pawnRush;
            bool want = pawnRush && NumbersOn;
            if (st.fun != want)
            {
                Apply(s, want);
                st.fun = want;
            }
            return s;
        }

        /// <summary>As <see cref="Follow"/>, for numbers just made again from the code (the skill test's every Play): they are
        /// origin/main's now, whatever was put in before.</summary>
        public static void Fresh(PawnRushSkillParams s, bool pawnRush)
        {
            if (s == null) return;
            seen.Remove(s);
            Follow(s, pawnRush);
        }

        /// <summary>The switch was turned (the editor menu): every followed copy at once.</summary>
        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            PawnRushFunTest.Changed += _ =>
            {
                foreach (var w in followed)
                    if (w.TryGetTarget(out var s) && seen.TryGetValue(s, out var st)) Follow(s, st.pawnRush);
            };
        }

        static void Apply(PawnRushSkillParams s, bool on)
        {
            var o = Origin;
            s.jyDiagInner = on ? DiagInner : o.jyDiagInner;
            s.jyDiagOuter = on ? DiagOuter : o.jyDiagOuter;
            s.jyMarkRange = on ? MarkRange : o.jyMarkRange;
            s.jyMarkAbove = on ? MarkAbove : o.jyMarkAbove;
            s.jyMarkBelow = on ? MarkBelow : o.jyMarkBelow;
            s.flatSeconds = on ? FlatSeconds : o.flatSeconds;
            s.jyBeamPrep = on ? BeamPrep : o.jyBeamPrep;
            s.jyBeamWide = on ? BeamWide : o.jyBeamWide;
            s.water4Size = on ? WaterSize : o.water4Size;
            s.water4Seconds = on ? WaterSeconds : o.water4Seconds;
            s.jyStrongMove = on ? StrongMove : o.jyStrongMove;
            s.shoutBreath = on ? ShoutBreath : o.shoutBreath;
            s.kickWindup = on ? KickWindup : o.kickWindup;
            s.kick4ThrowUp = on ? KickThrowUp : o.kick4ThrowUp;
        }

        // ---------------------------------------------------------------- what the skill tree tells

        /// <summary>The hindrance a skill gives while its part is on (PawnRushSkillFacts.Cc asks first); null: as the code
        /// reads it.</summary>
        public static PawnRushSkillFacts.CcFact[] FactsCc(int id) => FactsCc(id, null);

        /// <summary>As above, with the seconds of <paramref name="s"/> where the skill's own numbers count (null: the trial's
        /// while <see cref="NumbersOn"/>, origin/main's otherwise).</summary>
        public static PawnRushSkillFacts.CcFact[] FactsCc(int id, PawnRushSkillParams s)
        {
            if (id == PawnRushSkillIds.PinBeam && Told(PinRubber))
                return new[] { Fact(Cc4.Pinned, PinSeconds, $"앞의 둘까지, 고무줄 {PinLeash:0.#} m · 넘으면 띠용") };
            if (id == PawnRushSkillIds.HolyWater4 && Told(HolySlip))
                return new[] { Fact(Cc4.Slippery, SlipSeconds, "밟은 적마다 한 번, 엉덩방아 뒤") };
            // 12-05 merge: 176 with the knight's head bonk (PawnRushKnightFun.ForkBonk) - the two beside knock heads and are
            // 헤롱헤롱 in place of the shackles (BoundRoot), the stomped one still 납작.
            if (id == PawnRushSkillIds.JumpStomp && PawnRushKnightFun.ForkBonkOn)
            {
                float flat = s != null ? s.flatSeconds : NumbersOn ? FlatSeconds : Origin.flatSeconds;
                float range = s != null ? s.jyForkRange : Origin.jyForkRange;
                return new[]
                {
                    Fact(Cc4.Flat, flat, "표시 1.5 m 안, Space 5번이면 풀림"),
                    Fact(Cc4.Dizzy, PawnRushKnightFun.BonkDizzy, $"옆 {range:0.#} m 둘 머리 쿵"),
                };
            }
            return null;
        }

        static PawnRushSkillFacts.CcFact Fact(Cc4 kind, float seconds, string note) =>
            new PawnRushSkillFacts.CcFact { kind = kind, min = seconds, max = seconds, note = note };

        /// <summary>The words follow the switch and the part's knob wherever they are read (the lobby's codex, the K tab).</summary>
        static bool Told(bool knob) => PawnRushFunTest.On && knob;

        // ---------------------------------------------------------------- what the skill book says (12-05 review, rules)

        static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>The skill book's words for a skill this test changes (PawnRushSkillBook.How: the skill sheet on Tab, the
        /// skill test, the skill tree's hover), while its part is on; null: the book's own. No grade and cooldown at the end:
        /// the tags beside it show the timing table's.</summary>
        public static string How(int id)
        {
            if (!PawnRushFunTest.On) return null;
            var o = Origin;
            switch (id)
            {
                case PawnRushSkillIds.DiagHit:
                    if (!Numbers && !DiagSpin) return null;
                    return $"키 = 앞 대각선 (좌우 {N(Numbers ? DiagInner : o.jyDiagInner)}~{N(Numbers ? DiagOuter : o.jyDiagOuter)}°, {N(o.jyDiagReach)} m)의 적에게 뛰어들어 박치기 (둘이면 겨눈 쪽)\n"
                           + (DiagSpin ? $"맞은 적은 위로 {N(DiagUp)} m, 옆으로 {N(DiagSide)} m 날아가며 팽이처럼 돎" : "맞은 적은 살짝 날아가 넘어짐")
                           + " · 대각선에 적이 없으면 안 나감 (쿨 없음)";
                case PawnRushSkillIds.JumpStomp:
                {
                    bool bonk = PawnRushKnightFun.ForkBonk, home = PawnRushKnightFun.ForkHome, air = PawnRushKnightFun.AirSkills;
                    if (!Numbers && !bonk && !home && !air) return null;
                    return $"키 = 제자리에서 {N(o.jyJumpHigh)} m 솟음{(air ? " (뜬 지 잠깐이면 공중에서도)" : "")} · 겨눈 곳의 걸을 수 있는 바닥 ({N(Numbers ? MarkRange : o.jyMarkRange)} m 안)에만 편자 표시 · 공중에서 키 한 번 더 = 그 표시로 내리꽂힘\n"
                           + $"표시 {N(o.jyStompRadius)} m 안의 적은 납작이 (Space 다섯 번, 길어야 {N(Numbers ? FlatSeconds : o.flatSeconds)}초)"
                           + (bonk ? $", 그 곁 {N(o.jyForkRange)} m의 적 둘은 머리 쿵 헤롱헤롱 {N(PawnRushKnightFun.BonkDizzy)}초" : $", 그 둘레 {N(o.jyForkRange)} m의 적은 묶임 {N(o.jyForkBind)}초 (포크)")
                           + (home ? $" · 내리꽂은 뒤 마지막에 디딘 바닥으로 {N(PawnRushKnightFun.ReturnSeconds)}초에 돌아옴" : "")
                           + " · 표시가 없으면 빨리 내려옴";
                }
                case PawnRushSkillIds.PinBeam:
                    if (!Numbers && !PinRubber) return null;
                    return $"키 = {N(Numbers ? BeamPrep : o.jyBeamPrep)}초 뒤 겨눈 쪽으로 좁고 긴 빔 (폭 {N(Numbers ? BeamWide : o.jyBeamWide)} m, {N(o.jyBeamRange)} m, 벽에 막힘)\n"
                           + (PinRubber
                               ? $"줄에서 앞의 둘까지: 고무줄 핀 {N(PinSeconds)}초 · {N(PinLeash)} m 안은 자유, 넘어가면 \"띠용\" 핀으로 끌려와 콰당! · 돌아가는 길이 낭떠러지거나 너무 멀면 핀이 뽁 빠짐"
                               : $"줄에서 앞의 둘까지: 멈춤 {N(o.jyBeamFreeze)}초 (그 순간 그대로 굳었다가 하던 움직임을 이어 감)");
                case PawnRushSkillIds.HolyWater4:
                    if (!Numbers && !HolySlip) return null;
                    return $"키 = 겨눈 곳 ({N(o.water4Range)} m 안)으로 포물선으로 던짐 · 깨지면 지름 {N(Numbers ? WaterSize : o.water4Size)} m 성수 웅덩이가 {N(Numbers ? WaterSeconds : o.water4Seconds)}초 깔림 (덫)\n"
                           + (HolySlip
                               ? $"밟은 적마다 한 번: 옆 대각선으로 {N(SlipSlide)} m 미끄러져 엉덩방아 {N(SlipFlop)}초, 일어나면 미끌미끌 {N(SlipSeconds)}초"
                               : $"밟은 적마다 한 번: 지침 {N(o.water4Tired)}초");
                case PawnRushSkillIds.Strongman:
                    if (!Numbers) return null;
                    return $"키 = {N(o.jyStrongSeconds)}초 동안 {N(o.jyStrongScale)}배, 무거움 (밀리는 거리 {N(o.jyStrongPush * 100f)}%, 빠르기 {N(StrongMove * 100f)}%) · 우클릭 꾹 = 앞 {N(o.jyStrongReach)} m의 적을 듦, 좌클릭 = 앞으로 던짐 ({N(o.jyStrongThrow)} m)\n"
                           + $"들린 적은 {N(o.jyStrongEscape)}초면 빠져나옴 · 팀원은 못 듦 · 쿨은 {N(o.jyStrongSeconds)}초가 끝난 뒤부터";
                case PawnRushSkillIds.WallBuild:
                {
                    bool walk = PawnRushQueenRookFun.WallWalk, top = PawnRushQueenRookFun.WallNoStand;
                    if (!walk && !top) return null;
                    return "키 = 분신이 겨눈 쪽으로 곧게 가며 벽을 세움 (초속 10 m, 카메라는 분신을 따라감) · W A S D = 직각으로 꺾기 (꺾기 쿨 0.5초)\n"
                           + "벽 24 m면 끝 (다시 키 = 일찍 끝)"
                           + (walk ? " · 그동안 룩은 벽 옆을 따라 저절로 걸음 (벽 반대쪽 키 = 섬, 낭떠러지 앞에선 멈춤)" : " · 끝나면 제자리의 룩으로 돌아옴")
                           + (top ? " · 벽 위에 올라선 적은 미끄러져 내려감" : "");
                }
                case PawnRushSkillIds.BackKick4:
                {
                    bool snort = PawnRushKnightFun.Snort, air = PawnRushKnightFun.AirSkills;
                    if (!Numbers && !snort && !air) return null;
                    return $"키 = {N(Numbers ? KickWindup : o.kickWindup)}초 엉덩이가 들썩{(snort ? "하며 콧김 \"푸르릉\"," : "하고")} 나이트가 향한 쪽의 뒤를 뒷발로 뻥 (돌아서지 않음) · 나이트는 앞으로 {N(o.kick4Bounce)} m 튐"
                           + (air ? " (공중에서도 됨, 공중에서는 안 튐)" : "")
                           + $"\n뒤쪽 {N(o.kickReach)} m ({N(o.kickCone)}°)의 적은 뒤로 {N(o.kick4Throw)} m 날아가고 헤롱헤롱 {N(o.kick4Dizzy)}초";
                }
                case PawnRushSkillIds.Insolent:
                {
                    bool pop = PawnRushQueenRookFun.InsolentPop && PawnRushQueenRookFun.InsolentPush > 0.01f;
                    if (!Numbers && !pop) return null;
                    return $"키 = {N(Numbers ? ShoutBreath : o.shoutBreath)}초 숨을 들이쉬고 호통 \"무엄하다!\"\n"
                           + $"앞쪽 ({N(o.shoutCone)}°, {N(o.shoutRange)} m)의 적: 쪼꼬미 {N(o.shoutTiny)}초"
                           + (pop ? $" · 바닥에 선 적은 {N(PawnRushQueenRookFun.InsolentPush)} m \"뿅\" 밀려남 (낭떠러지 앞이면 휘청만)" : "");
                }
                case PawnRushSkillIds.Procession:
                {
                    bool prep = PawnRushQueenRookFun.CarpetPrep > 0.01f, rewind = PawnRushQueenRookFun.CarpetRewind;
                    if (!prep && !rewind) return null;
                    return (prep ? $"키 = {N(PawnRushQueenRookFun.CarpetPrep)}초 붉은 두루마리가 보인 뒤 " : "키 = ")
                           + $"겨눈 쪽으로 붉은 카펫이 굴러 나감 (폭 {N(o.carpetWide)} m, 초속 {N(o.carpetSpeed)} m, {N(o.carpetLength)} m), 카펫은 {N(o.carpetSeconds)}초 (퀸은 빨라지지 않음)\n"
                           + (rewind
                               ? $"바닥에 있는 적은 김밥처럼 말려 퀸 쪽으로 {N(PawnRushQueenRookFun.RewindMost)} m까지 되감기고 콰당! (낭떠러지나 벽 앞에서는 멈춤)"
                               : $"닿은 적은 김밥처럼 말려 {N(o.carpetPush)} m 밀리고 {N(o.carpetRoll)}초 뒤 풀림 (콰당!)");
                }
            }
            return null;
        }

        /// <summary>The promotion card's line (PawnRushSkillBook.Card: the cards, the codex, the skill tree) for a skill this
        /// test changes so that the book's line is wrong; null: the book's own.</summary>
        public static string Card(int id)
        {
            if (!PawnRushFunTest.On) return null;
            switch (id)
            {
                case PawnRushSkillIds.DiagHit: return DiagSpin ? "앞 대각선의 적에게 박치기. 맞은 적은 팽이처럼 날아간다" : null;
                case PawnRushSkillIds.JumpStomp: return PawnRushKnightFun.ForkBonk ? "높이 솟아 편자 표시로 내리꽂힌다. 밟힌 적은 납작이, 곁의 둘은 머리 쿵" : null;
                case PawnRushSkillIds.PinBeam: return PinRubber ? "가느다란 빔으로 앞의 둘을 고무줄 핀에 묶는다" : null;
                case PawnRushSkillIds.HolyWater4: return HolySlip ? "성수 웅덩이 덫을 깐다. 밟은 적은 미끄러져 엉덩방아" : null;
                case PawnRushSkillIds.WallBuild: return PawnRushQueenRookFun.WallWalk ? "분신을 몰아 벽을 세우고, 룩은 벽을 따라 걷는다" : null;
                case PawnRushSkillIds.Insolent: return PawnRushQueenRookFun.InsolentPop && PawnRushQueenRookFun.InsolentPush > 0.01f ? "호통을 쳐 앞의 적들을 쪼꼬미로 만들고 뿅 밀어낸다" : null;
                case PawnRushSkillIds.Procession: return PawnRushQueenRookFun.CarpetRewind ? "붉은 카펫을 굴려 적을 김밥처럼 말아 퀸 쪽으로 되감는다" : null;
            }
            return null;
        }

        // ---------------------------------------------------------------- the log

        /// <summary>The one line a Pawn Rush round starts with on the PC that runs the pieces (the host, offline):
        /// "[FunTest] funTest on: ... | cooldowns 시험안 | cc ..." (PawnRushCourseSkills).</summary>
        public static void Announce(string where)
        {
            Debug.Log("[FunTest] " + Describe() + " (" + where + ")");
        }

        /// <summary>The switch, each part's knob, the cooldown bundle and what the CC part set, on one line.</summary>
        public static string Describe()
        {
            var line = new StringBuilder(PawnRushFunTest.DescribeParts());
            line.Append(" | cooldowns ").Append(PawnRushSkillTiming.Current.Name).Append(PawnRushSkillTiming.ByHand ? " (set by hand)" : "");
            if (PawnRushFunTest.On)
            {
                string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
                if (PinRubber) line.Append(" | pin ").Append(F(PinSeconds)).Append(" s band ").Append(F(PinLeash)).Append(" m");
                if (HolySlip) line.Append(" | slip ").Append(F(SlipSeconds)).Append(" s");
                if (DiagSpin) line.Append(" | diag up ").Append(F(DiagUp)).Append(" side ").Append(F(DiagSide));
                if (Numbers) line.Append(" | kick up ").Append(F(KickThrowUp)).Append(" m");
            }
            string cc = PawnRushCcTuning.Describe();
            line.Append(" | cc ").Append(cc.Length > 0 ? cc : "as origin/main");
            return line.ToString();
        }
    }
}
