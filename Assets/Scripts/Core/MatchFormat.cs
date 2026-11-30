using System.Globalization;

namespace ChessFight.Network
{
    // R962 (the user 2026-11-30: "랜덤매칭을 돌리기 전에 몇 대 몇으로 게임을 플레이할건지 (배틀그라운드의 솔로/듀오/스쿼드처럼)
    // 설정한 후에 게임 매칭을 돌릴 수 있게"): how many play a side in a match found by random matching. The party's
    // leader picks it beside the mode (party data "size"); matchmaking only pairs parties that picked the same one (room
    // data "size", a search filter), the room seats that many a side and starts the moment it is full.
    //
    // A room a player made is not one of these: it seats TeamReservations.TeamSize a side and its manager starts it.
    // Core: no Unity, no Steam.
    public static class MatchFormat
    {
        // The mini-games are made for three to six a side (MiniGameScale); one and two a side are for tests.
        public const int Smallest = 3, Largest = TeamReservations.TeamSize, TestSmallest = 1;
        // What a fresh party queues for: the size that fills soonest.
        public const int Default = Smallest;

        public static int Least(bool testRules) => testRules ? TestSmallest : Smallest;

        // The sizes the picker lists, smallest first.
        public static int[] Sizes(bool testRules)
        {
            int least = Least(testRules);
            var sizes = new int[Largest - least + 1];
            for (int i = 0; i < sizes.Length; i++) sizes[i] = least + i;
            return sizes;
        }

        public static bool Allowed(int size, bool testRules) => size >= Least(testRules) && size <= Largest;

        // What a party plays: what it picked, never fewer than it has members (a party is not split) and never fewer
        // than the rules allow. `fallback` is for a party that has not said (a moment after it is made).
        public static int For(string picked, int members, bool testRules, int fallback = Default)
        {
            int size = Parse(picked, fallback);
            if (size < members) size = members;
            int least = Least(testRules);
            return size < least ? least : size > Largest ? Largest : size;
        }

        // A room's seats a side as the room says them. A room that does not say - one a player made, or one from
        // before the sizes - seats TeamReservations.TeamSize.
        public static int Room(string text) => Parse(text, TeamReservations.TeamSize);

        public static string Format(int size) => size.ToString(CultureInfo.InvariantCulture);

        static int Parse(string text, int fallback) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int size) && size >= 1 && size <= Largest ? size : fallback;
    }
}
