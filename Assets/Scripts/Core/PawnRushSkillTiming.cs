using System;
using System.Text;

namespace ChessFight.Network
{
    /// <summary>
    /// Each skill's own cooldown and charges (2026-12-05, after the team played the 1st confirmed skills, R965 - JY: "대부분
    /// 쿨타임이 너무 길다보니까 스킬을 난사하는 재미나 필요할때 강한 스킬을 쓰는 재미가 있어야 하는데 둘다 실패했고"). Until now a
    /// set 4판 skill's cooldown came from its grade alone (PawnRushSkillParams s4Basic 6, s4Mid 12, s4High 30 s;
    /// PawnRushSkillIds.Grade4). This is only the frame, for the planning side's numbers: a table with a line a skill that
    /// may give it
    ///   - its own cooldown in seconds, in place of its grade's (an older skill's: in place of its own number);
    ///     <see cref="ByGrade"/> leaves that as it is; and
    ///   - charges: up to so many uses kept, coming back one at a time (the next starts filling once one is full); a use
    ///     spends one. One charge is the cooldown as it always was.
    /// The room's cooldown option (PawnRushLoadout.CooldownFactor) multiplies a line's seconds as it does any other; the skill
    /// test's flat cooldown (PawnRushSkillParams.testCooldown) still stands in for them all. A hit gives nothing back (JY
    /// 11-20: "맞히면 쿨 감소는 밸런스를 너무 파괴해 빼는게 맞고").
    ///
    /// The tables come in bundles that swap whole: <see cref="Now"/> (0, "지금(R965)") is the game as it is (R1023: its only line, 성수병 10 s) - and
    /// <see cref="Trial"/> (1, "시험안") holds the first fun test's numbers (12-05). <see cref="Selected"/> says which one plays:
    /// the fun test's switch picks it (PawnRushFunTest: Trial on, Now off) unless it was set by hand, the same on every PC
    /// of one build (a room manager's switch in the skill tree waits). Only the host runs the skills and their cooldowns, so
    /// the host's bundle is the game's; a client's own only draws its skill bar (its charges, a charge's seconds).
    ///
    /// A slot's cooldown stays one number (RagdollPawn's slotCd): with charges it is the time until every charge is back
    /// (<see cref="AfterUse"/>), so the skill state packet carries it as it is, in tenths of a second up to 25.5 s
    /// (<see cref="WireSecondsMax"/>, SkillSync). A line whose charges times its seconds go past that is drawn short on a
    /// client's screen (<see cref="Notes"/>); the host's game is right. The protocol is as it was. RagdollPawn.SkillCharges.cs
    /// plays it; the notes are 폰러쉬-스킬-재미_12-05/04_구현/skilltiming.md (chess3333).
    /// </summary>
    public static class PawnRushSkillTiming
    {
        /// <summary>A line's seconds that leave the skill's cooldown as its grade (or its own number) says. Any number below
        /// 0 reads the same; 0 and up are the skill's own seconds (0: no cooldown).</summary>
        public const float ByGrade = -1f;
        /// <summary>The most charges a line may give (more read as this many).</summary>
        public const int MaxCharges = 5;
        /// <summary>The longest cooldown the skill state packet carries (a byte of tenths, SkillSync.Tenth).</summary>
        public const float WireSecondsMax = 25.5f;

        /// <summary>R1134: a client's number for a cooldown the host tells it of (seconds left): what is told, but the packet's
        /// most (<see cref="WireSecondsMax"/>) says no more than "that or longer", and the 상급 skills' is 30 s - a client's
        /// number stood at 26 for its first 4.5 s. So from its beginning this PC counts <paramref name="full"/>, the skill's
        /// whole cooldown, down by itself (<paramref name="shown"/>: what it shows now) until the host's own number comes
        /// below that. A cooldown the packet carries whole is what is told, as before.</summary>
        public static float Seen(float shown, float told, float full)
        {
            if (told < WireSecondsMax - 0.05f || full <= WireSecondsMax) return told;
            // (Half of the packet's most: well under anything counted from the whole, and a new cooldown begins from none left. At
            // a second under it, the last packets that still say "or longer" took a number a little ahead of the host's for a
            // new one: 24, 30, 25.)
            return shown < WireSecondsMax / 2 ? full : Math.Max(told, shown);
        }

        /// <summary>One skill's line: its number (PawnRushSkillIds), its own cooldown (<see cref="ByGrade"/>: as it is) and
        /// its charges (1: as it is).</summary>
        public struct Row
        {
            public int Skill;
            public float Seconds;
            public int Charges;

            public Row(int skill, float seconds, int charges)
            {
                Skill = skill;
                Seconds = seconds;
                Charges = charges;
            }
        }

        /// <summary>A whole table under a name.</summary>
        public sealed class Bundle
        {
            public readonly string Name;
            public readonly Row[] Rows;

            public Bundle(string name, Row[] rows)
            {
                Name = name;
                Rows = rows ?? new Row[0];
            }
        }

        /// <summary>R1023: 성수병's cooldown in both bundles (the 12-07 playtest's nerf; was 초급 6 s, the trial's 6 s x 2).</summary>
        public const float HolyWaterSeconds = 10f;

        /// <summary>The bundles' numbers: the game as it is, and the planning side's trial.</summary>
        public const int Now = 0, Trial = 1;

        public static readonly Bundle[] Bundles =
        {
            // 0 지금(R965): every skill's cooldown is its grade's (or its own number), one charge - but for R1023's lines.
            // R1023 (the user's 12-07 playtest: "성수병 너프 등 스킬 밸런스 조정(지속시간 짧게, 쿨타임을 좀 더 길게, 1개씩만)"):
            // 성수병 waits 10 s (was 초급 6 s), one at a time. Its puddle's shorter time is PawnRushSkillParams.water4Seconds.
            new Bundle("지금(R965)", new[]
            {
                new Row(PawnRushSkillIds.HolyWater4, HolyWaterSeconds, 1),   // 성수병: 10 s x 1 (was 초급 6 s)
            }),
            // 1 시험안: Pawn Rush's first fun test (12-05, 폰러쉬-스킬-재미_12-05/03_설계/종합안.md 3절, the draft's 3절 - "난사 칸"
            // 4-6 s, "한 방 칸" 10-20 s, no 30 s). Each of the 1st confirmed skills (PawnRushSkillIds.Confirmed) on a line; the
            // comment says what it was (before the room's option). ByGrade: as it was. Charges x seconds within 25.5 s.
            new Bundle("시험안", new[]
            {
                // the pawn
                new Row(PawnRushSkillIds.StepsDiag, ByGrade, 1),     // 첫 두걸음: 초급 6 s (as it was)
                new Row(PawnRushSkillIds.DiagHit, 4f, 2),            // 대각선 공격: 4 s x 2 (was 초급 6 s)
                new Row(PawnRushSkillIds.RopePassant, ByGrade, 1),   // 앙파상-밧줄: 중급 12 s (as it was)
                // the knight
                new Row(PawnRushSkillIds.JumpStomp, 12f, 1),         // 점프&밟기: 12 s (중급 12 s)
                new Row(PawnRushSkillIds.BackKick4, 5f, 1),          // 뒷발차기: 5 s (was 초급 6 s)
                new Row(PawnRushSkillIds.Neigh, ByGrade, 1),         // 히힝!: 초급 6 s (as it was)
                // the bishop
                new Row(PawnRushSkillIds.PinBeam, 10f, 1),           // 핀!: 10 s (was 중급 12 s)
                new Row(PawnRushSkillIds.HolyWater4, HolyWaterSeconds, 1),   // 성수병: 10 s x 1 (R1023; the trial had 6 s x 2)
                new Row(PawnRushSkillIds.Sermon, ByGrade, 1),        // 설교: 초급 6 s (as it was)
                new Row(PawnRushSkillIds.CrossRope, ByGrade, 1),     // 교차 밧줄: its own number, bishopCooldown 8 s (as it was)
                // the rook
                new Row(PawnRushSkillIds.Strongman, 20f, 1),         // 힘세지기: 20 s (was 상급 30 s), counted from the end of its 15 s
                                                                     // window as it always was (UpdateStrongman starts it after Recovery)
                new Row(PawnRushSkillIds.WallBuild, 15f, 1),         // 성벽 짓기: 15 s (was 상급 30 s)
                new Row(PawnRushSkillIds.Timber, ByGrade, 1),        // 넘어간다~!: 상급 30 s (as it was)
                new Row(PawnRushSkillIds.GatePig, ByGrade, 1),       // 7번째 행의 돼지: 상급 30 s (as it was)
                // the queen
                new Row(PawnRushSkillIds.Insolent, 12f, 1),          // 무엄하다!: 12 s (was 상급 30 s)
                new Row(PawnRushSkillIds.RingShove, ByGrade, 1),     // 팔방 밀치기: its own number, queenCooldown 8 s (as it was)
                new Row(PawnRushSkillIds.Procession, 18f, 1),        // 행차: 18 s (was 상급 30 s)
                new Row(PawnRushSkillIds.QueenSac4, ByGrade, 1),     // 퀸 희생!!: 상급 30 s (as it was)
            }),
        };

        // Set by hand (code, a test, the console): that bundle, whatever the switch says. Not set: the switch picks.
        static bool byHand;
        static int handPick = Now;

        /// <summary>The bundle that plays (a number that is no bundle reads as Now). Unless it was set by hand it follows Pawn
        /// Rush's fun test switch (12-05, <see cref="PawnRushFunTest"/>): <see cref="Trial"/> while it is on, <see cref="Now"/>
        /// - origin/main's game - while it is off. Set it (e.g. <c>Selected = Now</c>) to play one bundle whatever the switch
        /// says; <see cref="FollowSwitch"/> gives the choice back. Every PC of a match must have the same - they do, playing
        /// the room's switch (12-05 review: SteamPawnRushLink), unless one set it by hand.</summary>
        public static int Selected
        {
            get => byHand ? handPick : PawnRushFunTest.On ? Trial : Now;
            set
            {
                byHand = true;
                handPick = value;
            }
        }

        /// <summary>The bundle was set by hand (<see cref="Selected"/>), not picked by the switch.</summary>
        public static bool ByHand => byHand;

        /// <summary>Forget a bundle set by hand: the fun test's switch picks again.</summary>
        public static void FollowSwitch()
        {
            byHand = false;
            handPick = Now;
        }

        /// <summary>The bundle that plays (<see cref="Selected"/>).</summary>
        public static Bundle Current => Bundles[Selected >= 0 && Selected < Bundles.Length ? Selected : Now];

        // ---------------------------------------------------------------- the table

        /// <summary>The playing bundle's line for a skill, if it has one.</summary>
        public static bool Find(int skill, out Row row)
        {
            var rows = Current.Rows;
            if (skill != 0)
                for (int i = 0; i < rows.Length; i++)
                    if (rows[i].Skill == skill)
                    {
                        row = rows[i];
                        return true;
                    }
            row = default(Row);
            return false;
        }

        /// <summary>The skill's own cooldown in the playing bundle, before the room's option. False: as its grade (or its own
        /// number) says.</summary>
        public static bool TrySeconds(int skill, out float seconds)
        {
            Row row;
            if (Find(skill, out row) && row.Seconds >= 0f && !float.IsNaN(row.Seconds))
            {
                seconds = row.Seconds;
                return true;
            }
            seconds = 0f;
            return false;
        }

        /// <summary>The charges the skill keeps in the playing bundle (1: one, the cooldown as it always was).</summary>
        public static int Charges(int skill)
        {
            Row row;
            return Find(skill, out row) ? ClampCharges(row.Charges) : 1;
        }

        /// <summary>Some line of the playing bundle gives more than one charge (none: every slot is as it always was).</summary>
        public static bool AnyCharges
        {
            get
            {
                var rows = Current.Rows;
                for (int i = 0; i < rows.Length; i++)
                    if (rows[i].Charges > 1) return true;
                return false;
            }
        }

        static int ClampCharges(int charges) => charges < 1 ? 1 : charges > MaxCharges ? MaxCharges : charges;

        // ---------------------------------------------------------------- the arithmetic (one slot)
        //
        // left: the slot's cooldown - with charges the time until every charge is back (below 0: all there);
        // perCharge: one charge's seconds (after the room's option); charges: how many the skill keeps.

        /// <summary>Seconds until the slot can go again (0 or below: it can). One charge: the cooldown itself.</summary>
        public static float ReadyIn(float left, float perCharge, int charges)
        {
            if (charges <= 1) return left;
            return left - (charges - 1) * perCharge;
        }

        /// <summary>The charges there now (0 .. charges; one charge: 1 once its cooldown is over).</summary>
        public static int ChargesLeft(float left, float perCharge, int charges)
        {
            if (charges <= 1) return left <= 0f ? 1 : 0;
            int ready = 0;
            for (int j = 1; j <= charges; j++)
            {
                // (The same test as ReadyIn's for the first: the two never disagree.)
                if (left > (charges - j) * perCharge) break;
                ready = j;
            }
            return ready;
        }

        /// <summary>Seconds until the charge being filled is back (0: every charge is there). One charge: the cooldown.</summary>
        public static float NextIn(float left, float perCharge, int charges)
        {
            if (left <= 0f) return 0f;
            if (charges <= 1 || perCharge <= 0f) return left;
            int missing = charges - ChargesLeft(left, perCharge, charges);
            return Math.Max(0f, left - (missing - 1) * perCharge);
        }

        /// <summary>The slot's cooldown once a use has spent a charge: one charge's seconds on top of what is still coming
        /// back. <paramref name="again"/>: the seconds this same use spent already (a skill that starts its cooldown at its
        /// throw and again when it is knocked down after it; below 0: none) - that charge starts over from now rather than a
        /// second one being spent, as one charge's cooldown starts over. One charge: <paramref name="perCharge"/>, as always.</summary>
        public static float AfterUse(float left, float perCharge, int charges, float again)
        {
            if (charges <= 1) return perCharge;
            float still = Math.Max(0f, left);
            if (again >= 0f) still = Math.Max(0f, still - again);
            return still + Math.Max(0f, perCharge);
        }

        // ---------------------------------------------------------------- checks

        /// <summary>The frame's own check (the network core tests run it): the arithmetic of one, two and three charges, and
        /// every bundle's lines. Null when all is right, else what is wrong, a line each.</summary>
        public static string SelfCheck()
        {
            var bad = new StringBuilder();
            // One charge: the cooldown as it always was.
            Expect(bad, AfterUse(-3f, 6f, 1, -1f) == 6f && AfterUse(2f, 6f, 1, -1f) == 6f && AfterUse(2f, 6f, 1, 6f) == 6f, "one charge: a use sets the cooldown, whatever was left");
            Expect(bad, ReadyIn(2.5f, 6f, 1) == 2.5f && ReadyIn(-1f, 6f, 1) == -1f && ChargesLeft(0f, 6f, 1) == 1 && ChargesLeft(0.01f, 6f, 1) == 0
                        && NextIn(2.5f, 6f, 1) == 2.5f && NextIn(-4f, 6f, 1) == 0f, "one charge: ready when the cooldown is over");
            // Two charges of 6 s, from full.
            float t = -3f;
            Expect(bad, ChargesLeft(t, 6f, 2) == 2 && ReadyIn(t, 6f, 2) <= 0f && NextIn(t, 6f, 2) == 0f, "two: full at first");
            t = AfterUse(t, 6f, 2, -1f);
            Expect(bad, t == 6f && ChargesLeft(t, 6f, 2) == 1 && ReadyIn(t, 6f, 2) <= 0f && NextIn(t, 6f, 2) == 6f, "two: one used, one there, the other back in 6 s");
            t = AfterUse(t, 6f, 2, -1f);
            Expect(bad, t == 12f && ChargesLeft(t, 6f, 2) == 0 && ReadyIn(t, 6f, 2) == 6f && NextIn(t, 6f, 2) == 6f, "two: both used, the first back in 6 s");
            t -= 4f;
            Expect(bad, ChargesLeft(t, 6f, 2) == 0 && ReadyIn(t, 6f, 2) == 2f && NextIn(t, 6f, 2) == 2f, "two: 4 s on, 2 s to the first");
            t -= 2f;
            Expect(bad, ChargesLeft(t, 6f, 2) == 1 && ReadyIn(t, 6f, 2) <= 0f && NextIn(t, 6f, 2) == 6f, "two: the first back, then the second starts filling (one at a time)");
            t -= 6f;
            Expect(bad, ChargesLeft(t, 6f, 2) == 2 && NextIn(t, 6f, 2) == 0f, "two: both back 12 s after");
            // A use while the other fills: the new one waits behind it.
            t = AfterUse(3f, 6f, 2, -1f);
            Expect(bad, t == 9f && ChargesLeft(t, 6f, 2) == 0 && NextIn(t, 6f, 2) == 3f && ReadyIn(t, 6f, 2) == 3f, "two: used while the other fills - 3 s to it, 9 s to both");
            // The same use twice (its cooldown started at the throw, then it was knocked down 1 s later): one charge spent.
            t = AfterUse(-1f, 6f, 2, -1f);
            float again = AfterUse(t - 1f, 6f, 2, 6f);
            Expect(bad, again == 6f && ChargesLeft(again, 6f, 2) == 1, "two: the same use twice spends one charge, restarted");
            // Three charges of 4 s, all spent at once: back one by one.
            t = AfterUse(AfterUse(AfterUse(0f, 4f, 3, -1f), 4f, 3, -1f), 4f, 3, -1f);
            Expect(bad, t == 12f && ChargesLeft(t, 4f, 3) == 0 && ChargesLeft(t - 4f, 4f, 3) == 1 && ChargesLeft(t - 8f, 4f, 3) == 2
                        && ChargesLeft(t - 12f, 4f, 3) == 3 && NextIn(t - 5f, 4f, 3) == 3f, "three: back one by one, 4 s apart");
            // The room's 'none' (factor 0): nothing to wait for.
            Expect(bad, AfterUse(0f, 0f, 2, -1f) == 0f && ChargesLeft(0f, 0f, 2) == 2 && ReadyIn(0f, 0f, 2) <= 0f, "no cooldown: every charge always there");
            // The bundles: the first is the game as it is; every line a skill once, its charges and seconds possible.
            // (R1023: the game as it is gives its own seconds to 성수병 alone, and no charges.)
            Expect(bad, Bundles.Length >= 2 && Bundles[Now].Rows.Length == 1 && Bundles[Now].Rows[0].Skill == PawnRushSkillIds.HolyWater4
                        && Bundles[Now].Rows[0].Charges == 1, "지금(R965): the game as it is, but for 성수병's 10 s");
            for (int b = 0; b < Bundles.Length; b++)
            {
                var rows = Bundles[b].Rows;
                for (int i = 0; i < rows.Length; i++)
                {
                    var r = rows[i];
                    string at = Bundles[b].Name + " #" + i;
                    Expect(bad, r.Skill > 0 && r.Skill <= 255, at + ": a skill number 1..255 (a byte on the wire)");
                    Expect(bad, r.Charges >= 1 && r.Charges <= MaxCharges, at + ": charges 1.." + MaxCharges);
                    Expect(bad, !float.IsNaN(r.Seconds) && !float.IsInfinity(r.Seconds), at + ": seconds a number (ByGrade: as it is)");
                    // (A line's own seconds: the packet carries all its charges' time, 25.5 s at most - 12-05, the trial's.)
                    Expect(bad, r.Seconds < 0f || r.Seconds * ClampCharges(r.Charges) <= WireSecondsMax, at + ": charges x seconds within the packet's " + WireSecondsMax + " s");
                    for (int j = 0; j < i; j++) Expect(bad, rows[j].Skill != r.Skill, at + ": skill " + r.Skill + " twice");
                }
            }
            bool wasByHand = byHand;
            int was = handPick;
            Selected = 99;
            Expect(bad, Current == Bundles[Now] && Charges(PawnRushSkillIds.DiagHit) == 1, "a selection that is no bundle plays the game as it is");
            byHand = wasByHand;
            handPick = was;
            return bad.Length == 0 ? null : bad.ToString();
        }

        /// <summary>What the playing bundle's lines would do on a client's screen: each line whose charges times its seconds
        /// (<paramref name="ownSeconds"/> for a ByGrade line: the skill's cooldown as it is) go past the packet's 25.5 s.
        /// Null when none does.</summary>
        public static string Notes(Func<int, float> ownSeconds)
        {
            var notes = new StringBuilder();
            var rows = Current.Rows;
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                float seconds = r.Seconds >= 0f ? r.Seconds : ownSeconds != null ? ownSeconds(r.Skill) : 0f;
                float whole = seconds * ClampCharges(r.Charges);
                if (whole > WireSecondsMax)
                    notes.Append("skill ").Append(r.Skill).Append(": ").Append(ClampCharges(r.Charges)).Append(" x ").Append(seconds)
                         .Append(" s = ").Append(whole).Append(" s, past the packet's ").Append(WireSecondsMax).Append(" s (a client's bar starts short)\n");
            }
            return notes.Length == 0 ? null : notes.ToString();
        }

        static void Expect(StringBuilder bad, bool ok, string what)
        {
            if (!ok) bad.Append(what).Append('\n');
        }
    }
}
