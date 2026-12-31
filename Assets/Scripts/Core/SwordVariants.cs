using System;

namespace ChessFight.Network
{
    // JY-sword-rework (2026-12-05). JY: "기존 게임모드는 그대로 두고, 살짝만 리터칭하고 다듬은 게임모드, 아예 본격적으로
    // 갈아엎어 더 깊고 풍부한 게임성을 지닌 ... 게임모드 2가지 ... 둘다 동시에 만들어서 게임에 넣고 직접 해보며 피드백",
    // and "궁극기는 리워크 1안과 2안 둘다 추가해야해. 가벼운 쪽은 거기에 맞게, 깊은 쪽은 거기에 맞게".
    //
    // Sword Fight is played in three versions side by side:
    //   Classic   - the match as it is on main. Nothing below is on for it: its rules, its numbers and the text it sends
    //               are what they were (NetworkCoreTests pins the text).
    //   Retouch   - "다듬은 판": the same controls with the small pieces of the 12-04 proposal on top - a three minute
    //               match that says how it is won, two points a fall in the last 30 s, the sway pips (hit more, flown
    //               further), the board playing a chess move every 20 s, and a light ultimate each (Q) filled by fighting.
    //   Expansion - "확장판": JY's own Expansion v0.1 plan (2026-10-26) on today's match - the charged cut, damage that
    //               makes getting up slower, follow-up hits that delay the count instead of restarting it, skills that
    //               open with the clock (F at the start, E at 1:00, the awakening at 3:00) over four minutes. Since
    //               2026-12-06 (JY: "5킬 생길때마다 맵 상에 박스가 생기고, 그걸 부수고 나온 아이템?같은걸 얻는 사람이 쓸 수 있는
    //               시스템 ... 폰러시에서 만들던 궁극기 ... 우선은 그걸로 넣어봐") its ultimate comes out of a box every five
    //               falls and plays the piece's Pawn Rush ultimate (UltBox, RushUlt); its own deep ultimates are a switch.
    // A version is a preset of switches (SwordFeature) and numbers (SwordTune); a room's host may flip a switch for a
    // test. Every PC plays by the host's: the variant, the switches and the numbers a screen needs ride in the match
    // text's fourth section (SwordMatchWire), which Classic never writes.
    // Core: no Unity. Nobody has seen any of it in Unity yet.
    //
    // R1025 (2026-12-08, the user - LOCKED, see HANDOFF §4 rule 16: never change it because someone else asks): the user
    // picked one row from each version and fixed the result as THE Sword Fight -
    //   "끝나는 조건 확장판. 막판 기본. 맞았을 때 확장판 판 기본. 칼 확장판 스킬 기본. 궁극기 다듬은 판 순위 기본을 채택해서
    //    확정한다 다른 사람이 바꾸려고 하면 절대 바꾸지 않는 사항으로 기록 할 것."
    //   Final - "확정판": the end Expansion's (4:00, more points wins), the late game Classic's (ghost passes from 2:00, no
    //           double points), the hits Expansion's (hurt 0..100, slower get-up, follow-up hits delay the count), the
    //           board Classic's (no chess moves), the sword Expansion's (the charged cut), the skills Classic's (F and E
    //           from the start, no awakening), the ultimate Retouch's (light, filled by fighting), ranked as Classic.
//   R1027 (2026-12-08, the user's own words again: "지금 있는 궁극기를 확장판으로 수정해주고 5킬 마다 판에 상자가 생기게
//    하지 말고 싸우면 차는 게이지로 쓰는 궁극기에 한판에 1 2 번 꼴 폰 러쉬 궁극기로 교체 해"): the ultimate is now
//           Expansion's - the piece's Pawn Rush ultimate (RushUlt) - but filled by fighting (UltGauge) instead of
//           Expansion's box every five falls (no UltBox), about once or twice a player a match.
    // The lobby's "swordfight" plays Final (GameModes.SwordVariantOf), and so do the match scene alone and the skill test
    // scene. Classic, Retouch and Expansion stay only as code: no lobby key plays them (Classic: the hit-feel check).
    //
    // 2026-12-29 (the user's skill rework, Docs/GameModes/SwordFight/SKILL_REWORK_PLAN_v0.1.md; "seoungtest에서 시작 하자"):
    //   Trio - "개편판", the version being built BESIDE Final: three skills a piece, and from the user's own sheet
    //          "출시판에서 차징 공격(모아 베기)과 피격 후 일어나지 못하는 효과를 제거". Final is not changed by it (still LOCKED)
    //          and no lobby key plays it: a PC plays it only through the development switch (SwordTrial, below), until the
    //          user has seen it in Unity and says in their own words to put it in Final's place.
    //          Step 2 of the plan (what is here now): Final without the charged cut, the hurt meter and the slower get-up -
    //          a knockdown lasts what the blow says (0.65 s) whatever came before, and a hit on a downed piece neither
    //          starts its count again nor adds to it. The third skills come on top (step 3 on). Nobody has seen it in Unity.
    public enum SwordVariant : byte { Classic = 0, Retouch = 1, Expansion = 2, Final = 3, Trio = 4 }

    [Flags]
    public enum SwordFeature : uint
    {
        None = 0,
        /// <summary>No target score: the clock ends the match (a tie still goes to sudden death).</summary>
        TimeMatch = 1 << 0,
        /// <summary>A fall in the last <see cref="SwordMatchSettings.DoubleSeconds"/> of the clock scores two.</summary>
        LateDouble = 1 << 1,
        /// <summary>The score glass says how the match is won, and "2배" while falls count double.</summary>
        GoalText = 1 << 2,
        /// <summary>The board plays a chess move every <see cref="SwordTune.MoveEvery"/> s (SwordMoves): a ghost rook
        /// sweeps a line, a bishop's diagonal drops out for a while, a knight slams its L. The rim goes in the last
        /// minute. Instead of Classic's four passes.</summary>
        BoardMoves = 1 << 3,
        /// <summary>Hits fill a piece's hurt meter (0..100, emptied by a fall) - what Sway and SlowRise read.</summary>
        Hurt = 1 << 4,
        /// <summary>The more hurt, the further a hit throws (proposal 1, "날려 보내기 게이지").</summary>
        Sway = 1 << 5,
        /// <summary>The more hurt, the longer a knocked-down piece lies (Expansion v0.1 "피해가 쌓일수록 기상이 어려워진다").</summary>
        SlowRise = 1 << 6,
        /// <summary>A hit on a downed piece adds a little to its count instead of restarting it, up to a cap a knockdown
        /// (Expansion v0.1 "이미 쌓인 회복량은 매번 0으로 지우지 않는다").</summary>
        DownDelay = 1 << 7,
        /// <summary>The meter empties slowly while a piece is left alone.</summary>
        HurtFade = 1 << 8,
        /// <summary>Holding the click through a cut charges the piece's own strong cut.</summary>
        Charge = 1 << 9,
        /// <summary>Q: each piece's ultimate.</summary>
        Ultimate = 1 << 10,
        /// <summary>The ultimate fills by fighting. Without it the ultimate opens with the clock and then has a cooldown.</summary>
        UltGauge = 1 << 11,
        /// <summary>The deep ultimates (Expansion) instead of the light ones.</summary>
        DeepUlt = 1 << 12,
        /// <summary>E opens at <see cref="SwordTune.EdgeOpensAt"/>, the ultimate at <see cref="SwordTune.UltOpensAt"/>.</summary>
        Unlocks = 1 << 13,
        /// <summary>From <see cref="SwordTune.AwakenAt"/> every cooldown runs faster.</summary>
        Awakening = 1 << 14,
        /// <summary>Playing the scene alone, the dummies fight (SwordReworkBot).</summary>
        Bots = 1 << 15,
        /// <summary>2026-12-06 (JY: "5킬 생길때마다 맵 상에 박스가 생기고, 그걸 부수고 나온 아이템?같은걸 얻는 사람이 쓸 수
        /// 있는 시스템"): the ultimate comes out of a box. Every <see cref="SwordTune.BoxEvery"/> falls (both sides') a box
        /// appears over a square; <see cref="SwordTune.BoxHits"/> blows break it and it leaves an item there; the first piece
        /// to walk onto the item holds one ultimate (Q, once). No clock, no gauge, no cooldown (SwordBoxes,
        /// SwordFightMatch.Box.cs).</summary>
        UltBox = 1 << 16,
        /// <summary>2026-12-06 (JY: "폰러시에서 만들던 궁극기 있잖아. 우선은 그걸로 넣어봐"): Q plays the piece's Pawn Rush
        /// ultimate with its "!!" cast - the knight's 나이트메어, the bishop's 롱 다이애거널, the rook's 룩앤롤, the queen's 여왕
        /// 강림, the king's 킹 워크 - sized to this board (SwordFightSkills.UltRush.cs). For now: JY is planning the game's own.</summary>
        RushUlt = 1 << 17,
        /// <summary>2026-12-29 (개편판, the user: "스킬은 모든 기물 폰은 안나옴 3개까지 늘릴 생각이야"): a third skill a
        /// piece, on the right click (SwordFightSkills.Third.cs).</summary>
        Third = 1 << 18,
        /// <summary>2026-12-29 (개편판, 연계 베기): a cut on a piece a skill landed on within <see cref="SwordTune.ComboWindow"/>
        /// seconds throws <see cref="SwordTune.ComboPush"/> times as far, once. What the charged cut was for, moved to the
        /// cut after a skill (the user's sheet: "평타가 계속 쓰이도록").</summary>
        Combo = 1 << 19,
    }

    /// <summary>A version's numbers. Plain fields: the host's switch panel edits them for a test; the ones a client's
    /// screen needs are derived from the variant on every PC, so only a host's edits of the others take effect.</summary>
    public sealed class SwordTune
    {
        // ---- the hurt meter, 0..100
        public float HurtSword, HurtCharge1, HurtCharge2, HurtSkill, HurtEdge, HurtUlt, HurtBoard;
        /// <summary>The pips a head shows (the meter in that many steps).</summary>
        public int Pips = 6;
        /// <summary>Sway: a hit's throw at an empty meter and at a full one (times today's).</summary>
        public float FlyMin = 1f, FlyMax = 1f;
        /// <summary>SlowRise: a knockdown's seconds at an empty meter and at a full one (times today's 0.65 s).</summary>
        public float DownMin = 1f, DownMax = 1f;
        /// <summary>DownDelay: what one hit on a downed piece adds to its count, and the most a knockdown can gain (s).</summary>
        public float DownAdd = 0.22f, DownCap = 0.9f;
        /// <summary>HurtFade: left alone this long, the meter empties this much a second.</summary>
        public float FadeAfter = 6f, FadeRate = 3f;

        // ---- the charged cut
        /// <summary>Seconds of holding after the cut's blade has passed until level 1 and level 2.</summary>
        public float Charge1 = 0.45f, Charge2 = 1.0f;
        /// <summary>The walk while charging (times the usual), and how long the charge can be held before it lets go.</summary>
        public float ChargeMove = 0.5f, ChargeHold = 2.5f;
        /// <summary>The charged cut's throw at level 1 and 2 (times a cut's) and its knockdown (times a cut's).</summary>
        public float ChargePush1 = 1.35f, ChargePush2 = 1.8f, ChargeDown1 = 1.15f, ChargeDown2 = 1.45f;

        // ---- 연계 베기 (Combo)
        /// <summary>Seconds after a skill's hit in which the next cut on that piece is a combo cut, and what its throw
        /// is times (the charged cut's level 1). First numbers: to be measured.</summary>
        public float ComboWindow = 1.5f, ComboPush = 1.35f;

        // ---- the ultimate
        /// <summary>The gauge (0..100): a second in play, a hit landed, a hit taken, a ring-out credited, a fall.</summary>
        public float UltPerSecond = 0.45f, UltPerHit = 4f, UltPerHurt = 3f, UltPerOut = 14f, UltPerFall = 10f;
        /// <summary>Without the gauge: seconds between two uses.</summary>
        public float UltCooldown = 60f;

        // ---- the ultimate's boxes (UltBox)
        /// <summary>A box every this many falls (both sides' together); at most <see cref="BoxMax"/> boxes and items on the
        /// board at once (one more waits for room).</summary>
        public int BoxEvery = 5, BoxMax = 2;
        /// <summary>Blows that break a box: a click cut is one, a charged cut two.</summary>
        public int BoxHits = 3;

        // ---- the clock's unlocks
        public double EdgeOpensAt = 60, UltOpensAt = 120, AwakenAt = 180;
        /// <summary>Awakening: cooldowns run this many times faster.</summary>
        public float AwakenRate = 1.35f;

        // ---- the board's moves
        public double MoveFirst = 20, MoveEvery = 20;
        /// <summary>The queen takes the rim this long before the end.</summary>
        public double RimBeforeEnd = 60;
        /// <summary>A bishop's diagonal stays out this long.</summary>
        public double BishopOut = 6;
    }

    /// <summary>The versions' presets and the rules every PC works out from them. Pure functions.</summary>
    public static class SwordRework
    {
        public const double ClassicDuration = 240;
        public const int ClassicTarget = 10;

        /// <summary>The switches a version starts with.</summary>
        public static SwordFeature Preset(SwordVariant v)
        {
            switch (v)
            {
                case SwordVariant.Retouch:
                    return SwordFeature.TimeMatch | SwordFeature.LateDouble | SwordFeature.GoalText | SwordFeature.BoardMoves
                         | SwordFeature.Hurt | SwordFeature.Sway | SwordFeature.Ultimate | SwordFeature.UltGauge | SwordFeature.Bots;
                case SwordVariant.Expansion:
                    // 2026-12-06: the ultimate from a box, Pawn Rush's (UltBox, RushUlt); DeepUlt is the F5 panel's now.
                    return SwordFeature.TimeMatch | SwordFeature.LateDouble | SwordFeature.GoalText
                         | SwordFeature.Hurt | SwordFeature.SlowRise | SwordFeature.DownDelay | SwordFeature.Charge
                         | SwordFeature.Ultimate | SwordFeature.UltBox | SwordFeature.RushUlt | SwordFeature.Unlocks | SwordFeature.Awakening
                         | SwordFeature.Bots;
                case SwordVariant.Final:
                    // R1025 (LOCKED, HANDOFF §4 rule 16): the time match (no LateDouble, no GoalText), Expansion's hits
                    // (Hurt, SlowRise, DownDelay; no Sway), no BoardMoves (Classic's ghost passes), the charged cut, F and E
                    // open from the start (no Unlocks, no Awakening). R1027: Expansion's Pawn Rush ultimate (RushUlt) filled by a
                    // gauge (UltGauge) - no box (no UltBox), no DeepUlt. No Bots: the dummies stand still offline, as Classic's do (the skill test).
                    return SwordFeature.TimeMatch
                         | SwordFeature.Hurt | SwordFeature.SlowRise | SwordFeature.DownDelay | SwordFeature.Charge
                         | SwordFeature.Ultimate | SwordFeature.UltGauge | SwordFeature.RushUlt;
                case SwordVariant.Trio:
                    // 2026-12-29 (개편판, step 2): Final without Charge, Hurt and SlowRise. DownDelay stays on with nothing
                    // to add (SwordTune.DownAdd 0): without the switch a hit on a downed piece starts its count again, as
                    // Classic's does, and a piece could be kept down for as long as it is hit.
                    // Step 3: 연계 베기 (Combo) and the third skill's slot (Third).
                    return SwordFeature.TimeMatch | SwordFeature.DownDelay
                         | SwordFeature.Ultimate | SwordFeature.UltGauge | SwordFeature.RushUlt
                         | SwordFeature.Combo | SwordFeature.Third;
                default:
                    return SwordFeature.None;
            }
        }

        /// <summary>A version's numbers.</summary>
        public static SwordTune Tune(SwordVariant v)
        {
            var t = new SwordTune();
            switch (v)
            {
                case SwordVariant.Retouch:
                    // Proposal 1: a cut one pip, a skill two, six pips; an empty meter flies 0.8 times, each pip +0.3.
                    t.Pips = 6;
                    t.HurtSword = 100f / 6f; t.HurtCharge1 = 200f / 6f; t.HurtCharge2 = 300f / 6f;
                    t.HurtSkill = 200f / 6f; t.HurtEdge = 200f / 6f; t.HurtUlt = 300f / 6f; t.HurtBoard = 100f / 6f;
                    t.FlyMin = 0.8f; t.FlyMax = 2.6f;
                    // light ultimates: one or two a player in three minutes. The first numbers (0.45 a second, +4 a hit
                    // landed, +3 taken, +14 a fall credited, +10 one's own) gave about five a player in the 12-06 batch
                    // run (four pieces, the bots fighting, about 36 falls a match): falls and hits feed it far more than
                    // the clock, so every gain is cut to about two fifths.
                    t.UltPerSecond = 0.25f; t.UltPerHit = 2f; t.UltPerHurt = 1.5f; t.UltPerOut = 6f; t.UltPerFall = 4f;
                    t.MoveFirst = 20; t.MoveEvery = 20; t.RimBeforeEnd = 60;
                    break;
                case SwordVariant.Expansion:
                    // Expansion v0.1: damage goes to getting up first ("넉백까지 함께 커지는지는 별도 검토": Sway is a
                    // switch here, mild when on).
                    t.Pips = 5;
                    t.HurtSword = 8f; t.HurtCharge1 = 14f; t.HurtCharge2 = 20f;
                    t.HurtSkill = 12f; t.HurtEdge = 16f; t.HurtUlt = 25f; t.HurtBoard = 10f;
                    t.FlyMin = 0.9f; t.FlyMax = 1.5f;
                    t.DownMin = 0.77f; t.DownMax = 2.46f;   // 0.50 s at an empty meter, 1.6 s at a full one
                    t.DownAdd = 0.22f; t.DownCap = 0.9f;
                    t.EdgeOpensAt = 60; t.UltOpensAt = 120; t.AwakenAt = 180; t.AwakenRate = 1.35f;
                    t.UltCooldown = 60f;
                    t.MoveFirst = 30; t.MoveEvery = 25; t.RimBeforeEnd = 60;
                    break;
                case SwordVariant.Final:
                    // R1025 (LOCKED, HANDOFF §4 rule 16): the hits are Expansion's numbers (the meter, the get-up, the
                    // follow-up delay; the charged cut keeps SwordTune's own levels). R1027: the gauge is Retouch's made for
                    // a four minute match (Retouch's gave one or two a player in three minutes): every gain times 3/4, so
                    // it stays "한판에 1 2 번 꼴". A guess from Retouch's batch run; nobody has counted it in Final yet.
                    t.Pips = 5;
                    t.HurtSword = 8f; t.HurtCharge1 = 14f; t.HurtCharge2 = 20f;
                    t.HurtSkill = 12f; t.HurtEdge = 16f; t.HurtUlt = 25f; t.HurtBoard = 10f;
                    t.FlyMin = 0.9f; t.FlyMax = 1.5f;       // Sway is off: unused
                    t.DownMin = 0.77f; t.DownMax = 2.46f;   // 0.50 s at an empty meter, 1.6 s at a full one
                    t.DownAdd = 0.22f; t.DownCap = 0.9f;
                    t.UltPerSecond = 0.1875f; t.UltPerHit = 1.5f; t.UltPerHurt = 1.125f; t.UltPerOut = 4.5f; t.UltPerFall = 3f;
                    break;
                case SwordVariant.Trio:
                    // 2026-12-29 (개편판, step 2): no meter (the Hurt* numbers stay 0), a knockdown the blow's own seconds
                    // (no SlowRise: DownMin and DownMax unused), and nothing added to a downed piece's count. The gauge is
                    // Final's for now: to be counted again once the third skills land hits of their own (plan 8-4).
                    t.DownAdd = 0f; t.DownCap = 0f;
                    t.UltPerSecond = 0.1875f; t.UltPerHit = 1.5f; t.UltPerHurt = 1.125f; t.UltPerOut = 4.5f; t.UltPerFall = 3f;
                    break;
            }
            return t;
        }

        /// <summary>The match plays this version from now on: its switches, its numbers, its length and its goal.
        /// Classic puts back exactly what main plays.</summary>
        public static void Apply(SwordMatchSettings s, SwordVariant v)
        {
            Apply(s, v, Preset(v));
        }

        /// <summary>As <see cref="Apply(SwordMatchSettings, SwordVariant)"/> with the host's own switches. Classic takes
        /// none.</summary>
        public static void Apply(SwordMatchSettings s, SwordVariant v, SwordFeature features)
        {
            if (s == null) return;
            if (v != SwordVariant.Retouch && v != SwordVariant.Expansion && v != SwordVariant.Final && v != SwordVariant.Trio) v = SwordVariant.Classic;
            if (v == SwordVariant.Classic) features = SwordFeature.None;
            s.Variant = v;
            s.Features = features;
            s.Tune = Tune(v);
            s.Duration = v == SwordVariant.Retouch ? 180 : ClassicDuration;
            s.Target = (features & SwordFeature.TimeMatch) != 0 ? 0 : ClassicTarget;
            s.DoubleSeconds = (features & SwordFeature.LateDouble) != 0 ? 30 : 0;
        }

        /// <summary>What a client was told (the match text's fourth section) into its own settings, so its screen and
        /// its clocks agree with the host's. A state without the section is Classic.</summary>
        public static void Adopt(SwordMatchSettings s, SwordMatchState state)
        {
            if (s == null || state == null) return;
            if (state.Variant == SwordVariant.Classic)
            {
                if (s.Variant != SwordVariant.Classic) Apply(s, SwordVariant.Classic);
                return;
            }
            if (s.Variant != state.Variant) s.Tune = Tune(state.Variant);
            s.Variant = state.Variant;
            s.Features = state.Features;
            if (state.Duration > 0) s.Duration = state.Duration;
            s.Target = state.Target;
            s.DoubleSeconds = state.DoubleSeconds;
        }

        /// <summary>What a fall scores now: two in the last seconds of a LateDouble match, else one.</summary>
        public static int Points(SwordMatchSettings s, SwordPhase phase, double clock)
        {
            return DoubleNow(s, phase, clock) ? 2 : 1;
        }

        public static bool DoubleNow(SwordMatchSettings s, SwordPhase phase, double clock)
        {
            return s != null && s.Has(SwordFeature.LateDouble) && s.DoubleSeconds > 0 && phase == SwordPhase.Playing
                && s.Duration - clock <= s.DoubleSeconds;
        }

        static float Share(float hurt) { return hurt <= 0f ? 0f : hurt >= 100f ? 1f : hurt / 100f; }

        /// <summary>Sway: how many times as far a hit throws a piece with this much hurt (1 with the switch off).</summary>
        public static float Fly(SwordMatchSettings s, float hurt)
        {
            if (s == null || !s.Has(SwordFeature.Hurt) || !s.Has(SwordFeature.Sway)) return 1f;
            return s.Tune.FlyMin + (s.Tune.FlyMax - s.Tune.FlyMin) * Share(hurt);
        }

        /// <summary>SlowRise: a fresh knockdown's seconds for a piece with this much hurt (the given seconds with the
        /// switch off). Never 0: a knockdown of no seconds is no knockdown (RagdollPawn.TakeHit).</summary>
        public static float Down(SwordMatchSettings s, float hurt, float seconds)
        {
            if (seconds <= 0f || s == null || !s.Has(SwordFeature.Hurt) || !s.Has(SwordFeature.SlowRise)) return seconds;
            float k = s.Tune.DownMin + (s.Tune.DownMax - s.Tune.DownMin) * Share(hurt);
            return Math.Max(0.05f, seconds * k);
        }

        /// <summary>DownDelay: the count a hit leaves a piece that is already down - what it still owed plus a little,
        /// never past the cap a knockdown (<paramref name="granted"/>: what this knockdown gained so far; it is raised
        /// by what this hit adds). With the switch off the hit restarts the count at <paramref name="seconds"/>, as today.</summary>
        public static float DownAgain(SwordMatchSettings s, float left, float seconds, ref float granted)
        {
            if (seconds <= 0f || s == null || !s.Has(SwordFeature.DownDelay)) return seconds;
            float add = Math.Max(0f, Math.Min(s.Tune.DownAdd, s.Tune.DownCap - granted));
            granted += add;
            return Math.Max(0.05f, Math.Max(0f, left) + add);
        }

        /// <summary>연계 베기 (Combo): how many times as far a cut throws a piece a skill landed on
        /// <paramref name="sinceSkill"/> seconds ago. 1 with the switch off, with no skill before the cut (a negative
        /// number) and past the window.</summary>
        public static float Combo(SwordMatchSettings s, float sinceSkill)
        {
            if (s == null || !s.Has(SwordFeature.Combo) || sinceSkill < 0f || sinceSkill > s.Tune.ComboWindow) return 1f;
            return Math.Max(1f, s.Tune.ComboPush);
        }

        /// <summary>The meter after a hit worth <paramref name="gain"/>.</summary>
        public static float Hurt(float hurt, float gain)
        {
            float h = hurt + Math.Max(0f, gain);
            return h < 0f ? 0f : h > 100f ? 100f : h;
        }

        /// <summary>The pips a meter shows, 0..<see cref="SwordTune.Pips"/> (a pip from its first point).</summary>
        public static int Pips(SwordTune t, float hurt)
        {
            if (t == null || t.Pips <= 0 || hurt <= 0f) return 0;
            int n = (int)Math.Ceiling(Share(hurt) * t.Pips - 1e-4);
            return n < 0 ? 0 : n > t.Pips ? t.Pips : n;
        }

        /// <summary>E may be used (always, without the Unlocks switch).</summary>
        public static bool EdgeOpen(SwordMatchSettings s, double clock)
        {
            return s == null || !s.Has(SwordFeature.Unlocks) || clock >= s.Tune.EdgeOpensAt;
        }

        /// <summary>The ultimate exists and its time has come (the gauge, the cooldown or a box's item still decides whether
        /// it is ready). From a box (UltBox) the clock never holds it back.</summary>
        public static bool UltOpen(SwordMatchSettings s, double clock)
        {
            if (s == null || !s.Has(SwordFeature.Ultimate)) return false;
            return !s.Has(SwordFeature.Unlocks) || s.Has(SwordFeature.UltGauge) || s.Has(SwordFeature.UltBox) || clock >= s.Tune.UltOpensAt;
        }

        public static bool Awake(SwordMatchSettings s, double clock)
        {
            return s != null && s.Has(SwordFeature.Awakening) && clock >= s.Tune.AwakenAt;
        }

        /// <summary>How many times faster cooldowns run now (1, or the awakening's rate).</summary>
        public static float CooldownRate(SwordMatchSettings s, double clock)
        {
            return Awake(s, clock) ? Math.Max(1f, s.Tune.AwakenRate) : 1f;
        }

        /// <summary>The version's name on the lobby's buttons and the match's screens (Korean: the string table's key).</summary>
        public static string Name(SwordVariant v)
        {
            return v == SwordVariant.Retouch ? "다듬은 판" : v == SwordVariant.Expansion ? "확장판" : v == SwordVariant.Final ? "확정판"
                 : v == SwordVariant.Trio ? "개편판" : "기본";
        }
    }

    /// <summary>2026-12-29: the development switch for 개편판 (<see cref="SwordVariant.Trio"/>). Wherever a PC says itself
    /// which Sword Fight is played - the match scene alone, the skill test scene, the bot runs and the rooms it hosts - it
    /// asks <see cref="Played"/>: the user's fixed version, or 개편판 while the switch is on. The switch is this run's only
    /// (never saved): the launch option <see cref="Flag"/>, or F6 in the match scene offline in a development build
    /// (SwordFightMatch.Dev.cs). A build made for players (TestSwitch.InEveryBuild false) plays the fixed version whatever
    /// the switch says. A client plays what its host's match text says (SwordRework.Adopt), as with every version.
    /// The lobby is not touched: GameModes.SwordVariantOf still answers Final and no key names 개편판.</summary>
    public static class SwordTrial
    {
        public const string Flag = "-swordTrio";
        static bool? on;

        /// <summary>The switch: the launch option until something sets it.</summary>
        public static bool On
        {
            get
            {
                if (on == null) on = Asked();
                return on.Value;
            }
            set { on = value; }
        }

        /// <summary>The version this PC plays where it is the one to say.</summary>
        public static SwordVariant Played => TestSwitch.InEveryBuild && On ? SwordVariant.Trio : SwordVariant.Final;

        /// <summary>What a room's mode plays on this PC: the lobby's version, the fixed one giving way to <see cref="Played"/>.</summary>
        public static SwordVariant Of(SwordVariant rooms) => rooms == SwordVariant.Final ? Played : rooms;

        static bool Asked()
        {
            try { return Array.IndexOf(Environment.GetCommandLineArgs(), Flag) >= 0; }
            catch (Exception) { return false; }
        }
    }
}
