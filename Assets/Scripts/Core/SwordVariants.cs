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
    //   Expansion - "확장판": JY's own Expansion v0.1 plan (2026-10-26) on today's match - (the charged cut, scrapped 2027-01-01,) damage that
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
    // THE Sword Fight is Trio (R1229, 2027-01-01, the user: "응 확정판은 지우고 개편판으로 전체 세팅 해줘" - LOCKED, see HANDOFF §4
    // rule 16: never change it because someone else asks). The lobby's "swordfight" plays it (GameModes.SwordVariantOf), and
    // so do the match scene alone, the skill test scene, the lobby's 기물 도감 and the bots.
    //   Trio - "개편판" while it was being built (2026-12-29, the user's skill rework, Docs/GameModes/SwordFight/
    //          SKILL_REWORK_PLAN_v0.1.md), 소드 파이트 to players: three skills a piece (F, E and the right click), the cut after a
    //          skill (연계 베기), four minutes and more falls win, the board's ghost passes from 2:00, the piece's Pawn Rush
    //          ultimate filled by fighting. From the user's own sheet: "출시판에서 차징 공격(모아 베기)과 피격 후 일어나지
    //          못하는 효과를 제거" - no charged cut, no hurt meter, no slower get-up: a knockdown lasts what the blow says (0.65 s)
    //          whatever came before, and a hit on a downed piece neither starts its count again nor adds to it.
    // Before it: Final, "확정판" (number 3; R1025 and R1027, 2026-12-08, the user's pick of one row from each version above), the
    // lobby's Sword Fight until 2027-01-01. Its number is retired: never give 3 to another version (a match text that says 3 is
    // refused). What Trio kept of it: the end, the late game, the board, the ultimate and its gauge.
    // Classic, Retouch and Expansion stay only as code: no lobby key plays them (Classic: the hit-feel check).
    public enum SwordVariant : byte { Classic = 0, Retouch = 1, Expansion = 2, Trio = 4 }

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
        // 1 << 9 was the charged cut's (모아 베기), scrapped by the user on 2027-01-01 ("완전 폐기"): never another's.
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
        public float HurtSword, HurtSkill, HurtEdge, HurtUlt, HurtBoard;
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

        // ---- 연계 베기 (Combo)
        /// <summary>Seconds after a skill's hit in which the next cut on that piece is a combo cut, and what its throw
        /// is times. First numbers: to be measured.</summary>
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
        /// <summary>Blows that break a box: a click cut is one.</summary>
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
                         | SwordFeature.Hurt | SwordFeature.SlowRise | SwordFeature.DownDelay
                         | SwordFeature.Ultimate | SwordFeature.UltBox | SwordFeature.RushUlt | SwordFeature.Unlocks | SwordFeature.Awakening
                         | SwordFeature.Bots;
                case SwordVariant.Trio:
                    // LOCKED (HANDOFF §4 rule 16). The time match (no LateDouble, no GoalText), no BoardMoves (Classic's ghost
                    // passes), F and E open from the start (no Unlocks, no Awakening), the Pawn Rush ultimate (RushUlt) filled
                    // by a gauge (UltGauge; no UltBox, no DeepUlt): R1025 and R1027. No Charge, no Hurt, no SlowRise and no
                    // Sway: the user's sheet of 2026-12-29. No Bots: the dummies stand still offline (the skill test).
                    // DownDelay stays on with nothing to add (SwordTune.DownAdd 0): without the switch a hit on a downed piece
                    // starts its count again, as Classic's does, and a piece could be kept down for as long as it is hit.
                    // And its own two: 연계 베기 (Combo) and the third skill (Third).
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
                    t.HurtSword = 100f / 6f;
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
                    t.HurtSword = 8f;
                    t.HurtSkill = 12f; t.HurtEdge = 16f; t.HurtUlt = 25f; t.HurtBoard = 10f;
                    t.FlyMin = 0.9f; t.FlyMax = 1.5f;
                    t.DownMin = 0.77f; t.DownMax = 2.46f;   // 0.50 s at an empty meter, 1.6 s at a full one
                    t.DownAdd = 0.22f; t.DownCap = 0.9f;
                    t.EdgeOpensAt = 60; t.UltOpensAt = 120; t.AwakenAt = 180; t.AwakenRate = 1.35f;
                    t.UltCooldown = 60f;
                    t.MoveFirst = 30; t.MoveEvery = 25; t.RimBeforeEnd = 60;
                    break;
                case SwordVariant.Trio:
                    // LOCKED (HANDOFF §4 rule 16). No meter (the Hurt* numbers stay 0), a knockdown the blow's own seconds
                    // (no SlowRise: DownMin and DownMax unused), and nothing added to a downed piece's count. The gauge
                    // (R1027) is Retouch's made for a four minute match (Retouch's gave one or two a player in three minutes):
                    // every gain times 3/4, so it stays "한판에 1 2 번 꼴". A guess from Retouch's batch run, to be counted
                    // again now that the third skills land hits of their own (plan 8-4).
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
            if (v != SwordVariant.Retouch && v != SwordVariant.Expansion && v != SwordVariant.Trio) v = SwordVariant.Classic;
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

        /// <summary>The version's name on the developers' panels and in the logs (players only ever read 소드 파이트).</summary>
        public static string Name(SwordVariant v)
        {
            return v == SwordVariant.Retouch ? "다듬은 판" : v == SwordVariant.Expansion ? "확장판"
                 : v == SwordVariant.Trio ? "개편판" : "기본";
        }
    }
}
