using System;

namespace ChessFight.Network
{
    // R1251 (dy 2026-12-30, "기도도 같이 넣어줘. 아까 18개 추린 거랑 유물 컨셉으로 여섯 개 구상한 것까지"): the bishop's prayer - a
    // gacha. He holds the key and prays; how long decides the step (1, 2 or 3), whether his team runs behind or ahead the
    // list, and one result of that cell comes out, every one of the cell as likely ("일단 지금은 하나만 뽑는 걸로 하자"). The
    // same key uses it. The results are skills of their own numbers (184..212), so the developers' skill tree can also put
    // any of them straight into a slot. Core: no Unity (the numbers of time are PawnRushSkillParams').
    public static class PawnRushPrayer
    {
        public const int First = PawnRushSkillIds.Doves, Last = PawnRushSkillIds.Ban, Count = Last - First + 1;
        public const int Steps = 3;

        /// <summary>The side the list is drawn from: found from where everyone is, or held to one for a test.</summary>
        public const int SideAuto = 0, SideBehind = 1, SideAhead = 2;

        // The six cells: behind (hindering those ahead) step 1..3, then ahead (pestering those coming up) step 1..3.
        static readonly int[][] cells =
        {
            new[] { PawnRushSkillIds.Doves, PawnRushSkillIds.OwnPawns, PawnRushSkillIds.SaintSandals },
            new[] { PawnRushSkillIds.SinWeight, PawnRushSkillIds.FatePin, PawnRushSkillIds.BackBell, PawnRushSkillIds.SaintFinger, PawnRushSkillIds.Tithe, PawnRushSkillIds.Ban },
            new[] { PawnRushSkillIds.Greed, PawnRushSkillIds.GreatBell, PawnRushSkillIds.ChurchGate, PawnRushSkillIds.Congrats, PawnRushSkillIds.Skewer, PawnRushSkillIds.BitingSkull, PawnRushSkillIds.Genesis, PawnRushSkillIds.Stake },
            new[] { PawnRushSkillIds.Pole, PawnRushSkillIds.HolyOil, PawnRushSkillIds.AngelFeather },
            new[] { PawnRushSkillIds.Confession, PawnRushSkillIds.LastCandles, PawnRushSkillIds.Flock, PawnRushSkillIds.HeavenKey, PawnRushSkillIds.HandBell },
            new[] { PawnRushSkillIds.FakeHeaven, PawnRushSkillIds.Choir, PawnRushSkillIds.Organ, PawnRushSkillIds.Reliquary },
        };

        public static bool IsGift(int id) => id >= First && id <= Last;
        /// <summary>One of the six holy relics: a thing held in the hand.</summary>
        public static bool IsRelic(int id) => id == PawnRushSkillIds.SaintSandals || id == PawnRushSkillIds.SaintFinger || id == PawnRushSkillIds.BitingSkull
                                             || id == PawnRushSkillIds.AngelFeather || id == PawnRushSkillIds.HeavenKey || id == PawnRushSkillIds.Reliquary;
        /// <summary>A gift's place in the switches (0..28), -1 for any other skill.</summary>
        public static int IndexOf(int id) => IsGift(id) ? id - First : -1;
        public static int IdOf(int index) => index >= 0 && index < Count ? First + index : 0;

        /// <summary>The cell's results, in the order of the plan. Step 1..3.</summary>
        public static int[] Cell(bool ahead, int step) => cells[(ahead ? Steps : 0) + (step < 1 ? 1 : step > Steps ? Steps : step) - 1];

        /// <summary>The step a gift belongs to (1..3, 0 for any other skill) and whether it is one of the leaders' list.</summary>
        public static int StepOf(int id) => CellOf(id) < 0 ? 0 : CellOf(id) % Steps + 1;
        public static bool ForAhead(int id) => CellOf(id) >= Steps;

        static int CellOf(int id)
        {
            for (int c = 0; c < cells.Length; c++)
                if (Array.IndexOf(cells[c], id) >= 0) return c;
            return -1;
        }

        /// <summary>The step prayed up to: 0 before the first ("1.5초 전에 떼면 아무것도 안 나온다").</summary>
        public static int StepAt(float prayed, float one, float two, float three) => prayed >= three ? 3 : prayed >= two ? 2 : prayed >= one ? 1 : 0;

        /// <summary>One result of the cell, every one of it as likely; of those the skill tree has not taken out. All taken out:
        /// the whole cell (a prayer always gives something). The tree may also ask for one result whatever is prayed for.
        /// <paramref name="roll"/>: any number, from the host's dice.</summary>
        public static int Draw(PawnRushLoadout rules, bool ahead, int step, uint roll)
        {
            if (step < 1) return 0;
            if (rules != null && IsGift(rules.prayAlways)) return rules.prayAlways;
            var cell = Cell(ahead, step);
            int on = 0;
            foreach (int id in cell) if (In(rules, id)) on++;
            int pick = (int)(roll % (uint)(on > 0 ? on : cell.Length));
            foreach (int id in cell)
            {
                if (on > 0 && !In(rules, id)) continue;
                if (pick-- == 0) return id;
            }
            return cell[0];
        }

        static bool In(PawnRushLoadout rules, int id) => rules == null || rules.PrayIn(id);

        // ---------------------------------------------------------------- the wheel (the second way: coins instead of a prayer)

        /// <summary>Wedges of a wheel; the coins put in choose one of three (bronze, silver, gold).</summary>
        public const int Wedges = 8, Wheels = 3;

        // 0: 꽝. Behind, every wedge reaches those ahead however far they are (dy 2026-12-31 06:16: "어쨌든 앞에 있는 1등 적이나 앞서 나가는 적 무리들을
        // 공격해야 하는 건데"); the dearer the wheel, the stronger what stands on it. Only what dy has said is fine or has thought of himself (dy 2027-01-01
        // 07:18: "비숍 룰렛으로 나오는 스킬은 내가 괜찮다고 했던 거나 직접 기획한 것만 넣을게"), twelve in all: at 07:23 dy had the stake, the tithe of stamina and the
        // hand bell put in too. The hand bell only ahead: it does nothing to somebody far off. (The stake's post: to be looked at again before
        // release, dy 05:48: "서양권은 이런거에 안 민감해?")
        static readonly int[][] wheels =
        {
            new[] { PawnRushSkillIds.Doves, 0, PawnRushSkillIds.Choir, PawnRushSkillIds.Tithe, PawnRushSkillIds.GreatBell, 0, PawnRushSkillIds.Doves, PawnRushSkillIds.Choir },
            new[] { PawnRushSkillIds.Ban, PawnRushSkillIds.ChurchGate, PawnRushSkillIds.GreatBell, PawnRushSkillIds.Tithe, PawnRushSkillIds.Greed, 0, PawnRushSkillIds.Choir, PawnRushSkillIds.Greed },
            new[] { PawnRushSkillIds.Genesis, PawnRushSkillIds.Stake, PawnRushSkillIds.GreatBell, PawnRushSkillIds.Greed, PawnRushSkillIds.Genesis, PawnRushSkillIds.Ban, PawnRushSkillIds.Stake, PawnRushSkillIds.ChurchGate },
            new[] { PawnRushSkillIds.Pole, 0, PawnRushSkillIds.Choir, PawnRushSkillIds.HandBell, PawnRushSkillIds.Confession, 0, PawnRushSkillIds.Pole, PawnRushSkillIds.Doves },
            new[] { PawnRushSkillIds.Confession, PawnRushSkillIds.Choir, PawnRushSkillIds.HandBell, PawnRushSkillIds.ChurchGate, PawnRushSkillIds.Confession, 0, PawnRushSkillIds.Tithe, PawnRushSkillIds.Ban },
            new[] { PawnRushSkillIds.Genesis, PawnRushSkillIds.Confession, PawnRushSkillIds.GreatBell, PawnRushSkillIds.Choir, PawnRushSkillIds.Stake, PawnRushSkillIds.Confession, PawnRushSkillIds.ChurchGate, PawnRushSkillIds.Choir },
        };

        /// <summary>What stands on a wheel's eight wedges (0: nothing). Wheel 1..3.</summary>
        public static int[] Wheel(int wheel, bool ahead) => wheels[(ahead ? Wheels : 0) + (wheel < 1 ? 1 : wheel > Wheels ? Wheels : wheel) - 1];

        /// <summary>Is this piece ahead of its enemies ("앞서 있을 때")? With at least half of them behind it, or held to one side by
        /// the skill tree. No enemy: ahead.</summary>
        public static bool Ahead(PawnRushLoadout rules, int enemiesBehind, int enemies)
        {
            if (rules != null && rules.praySide != SideAuto) return rules.praySide == SideAhead;
            return enemiesBehind * 2 >= enemies;
        }
    }
}
