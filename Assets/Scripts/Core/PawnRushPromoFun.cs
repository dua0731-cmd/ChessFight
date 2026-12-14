using System;

namespace ChessFight.Network
{
    // Pawn Rush's first fun test (12-05, builder 3): how many of a team promote, and which pieces they are offered.
    // JY 22:40: "승격은 모두 하거나 팀에서 1명만 못하거나. 승격하면 판 끝까지 그 기물".
    //
    //   The count (room setting "승격 수", PawnRushRules.Promos): 한 명 빼고 (the team's runners less one, the default),
    //   팀마다 2 (as before: the two single-use pads), 모두 (every runner). A team's runners are the ones in the match now,
    //   bots too. The share is cut over the rooms in their order: the first room up to ceil(quota / 2), the second the
    //   rest (with three rooms, a third each, rounded up). A pad stays open for the next pawn of its team until the team
    //   holds its room's share; a promotion lasts to the end of the match (no piece is ever taken back).
    //   No duplicates (room setting "같은 기물", PawnRushRules.Dupes): while a team does not hold all four pieces, the
    //   cards offered leave out the pieces it holds; with all four held any card is offered.
    //
    // Both play only while PawnRushFunTest.On and their own knob are on; off, the pads are as origin/main (single use,
    // four cards). Core: no Unity, no Steam. The pads' side: PawnRushPromoTeam (ChessFight.PawnRush).
    public static class PawnRushPromoFun
    {
        // Knobs (static, not serialized).
        public static bool CountOn = true;
        public static bool NoDuplicatesOn = true;
        /// <summary>For a test without a room: a count choice (0-2) or a dupes choice (0-1) in place of the room's; -1 the
        /// room's.</summary>
        public static int CountOverride = -1, DupesOverride = -1;

        // The room's choices (PawnRushRules.Promos, PawnRushRules.Dupes), the first of each the default.
        public const int CountMinusOne = 0, CountTwo = 1, CountAll = 2;
        public const int DupesFirstFour = 0, DupesAny = 1;

        /// <summary>The room panel's rows (shown after PawnRushRules.Settings while the fun test is on).</summary>
        public static readonly string[] Settings = { "승격 수", "같은 기물" };
        public static readonly string[][] Choices =
        {
            new[] { "한 명 빼고", "팀마다 2", "모두" },
            new[] { "네 기물 먼저", "겹쳐도 됨" },
        };

        public static int CountChoice => CountOverride >= 0 && CountOverride <= CountAll ? CountOverride : PawnRushRules.Current.Promos;
        public static int DupesChoice => DupesOverride >= 0 && DupesOverride <= DupesAny ? DupesOverride : PawnRushRules.Current.Dupes;

        /// <summary>The count plays (a pad may serve more than one pawn); false: the single-use pads as before.</summary>
        public static bool Counting => PawnRushFunTest.On && CountOn && CountChoice != CountTwo;

        /// <summary>No duplicates plays.</summary>
        public static bool NoDuplicates => PawnRushFunTest.On && NoDuplicatesOn && DupesChoice == DupesFirstFour;

        /// <summary>How many of a team of <paramref name="teamSize"/> runners promote in all. At least one (a test alone,
        /// a team left with one runner).</summary>
        public static int Quota(int choice, int teamSize)
        {
            int size = Math.Max(0, teamSize);
            switch (choice)
            {
                case CountAll: return Math.Max(1, size);
                case CountTwo: return 2;
                default: return Math.Max(1, size - 1);
            }
        }

        /// <summary>How many of the quota the team may hold once room <paramref name="room"/> (1..rooms) is done: the first of
        /// two rooms ceil(quota / 2), the last the whole quota.</summary>
        public static int RoomCap(int quota, int room, int rooms)
        {
            rooms = Math.Max(1, rooms);
            room = Math.Max(1, Math.Min(rooms, room));
            return (quota * room + rooms - 1) / rooms;
        }

        /// <summary>A bit for each piece the pads give (queen 1, rook 2, bishop 4, knight 8).</summary>
        public static int Bit(PieceKind piece)
        {
            int i = Array.IndexOf(PawnRushPromotion.Pieces, piece);
            return i < 0 ? 0 : 1 << i;
        }

        public static int AllFour => (1 << PawnRushPromotion.Pieces.Length) - 1;

        /// <summary>The piece may be offered to a team holding the pieces in <paramref name="held"/> (Bit's mask).</summary>
        public static bool Allowed(int held, PieceKind piece)
        {
            if (!PawnRushPromotion.Gives(piece)) return false;
            if ((held & AllFour) == AllFour) return true;
            return (held & Bit(piece)) == 0;
        }

        /// <summary>One line for a log.</summary>
        public static string Describe() =>
            $"promo fun: count {(Counting ? Choices[0][Clamp(CountChoice, CountAll)] : "as before")}, "
            + $"dupes {(NoDuplicates ? "first four" : "any")}";

        static int Clamp(int value, int max) => value < 0 || value > max ? 0 : value;
    }
}
