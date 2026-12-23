using System.Globalization;

namespace ChessFight.Network
{
    // R962 (the user 2026-11-30: "랜덤매칭을 돌리기 전에 몇 대 몇으로 게임을 플레이할건지 (배틀그라운드의 솔로/듀오/스쿼드처럼)
    // 설정한 후에 게임 매칭을 돌릴 수 있게"): how many play a side in a match found by random matching. The party's
    // leader picks it beside the mode (party data "size"); matchmaking only pairs parties that picked the same one (room
    // data "size", a search filter), the room seats that many a side and starts the moment it is full.
    //
    // A room a player made is not one of these: its manager starts it with two or more in. It seats what its maker picked
    // on the lobby's 방 생성 card (R1009, the user 12-05: "친구끼리 6대6을 할 수도 있고 4대4 이런식으로 다양하게" - Smallest
    // to Largest, never under the party), or TeamReservations.TeamSize a side when it does not say.
    // Core: no Unity, no Steam.
    public static class MatchFormat
    {
        // The mini-games are made for three to six a side (MiniGameScale); one and two a side are for tests.
        public const int Smallest = 3, Largest = TeamReservations.TeamSize, TestSmallest = 1;
        // R1141 (the user 2026-12-23: "이제 폰 러쉬는 5대5아니면 6대6 중에 고를 것"): the smaller of the two sizes random matching offers
        // for Pawn Rush; three until then. A room a player makes still seats Smallest to Largest.
        public const int PawnRushSmaller = 5;
        // R1147 (the user 2026-12-23: "폰러쉬 5대5 6대6 고르는 거 일단 5대5로 해놔"): for now random matching has five a side only, so the
        // players looking for Pawn Rush are not split in two. true brings six a side back beside it (R1141).
        public static readonly bool PawnRushSix = false;
        static readonly int[] PawnRushPicks = PawnRushSix ? new[] { PawnRushSmaller, Largest } : new[] { PawnRushSmaller };
        // What a fresh party queues for: the size that fills soonest.
        public const int Default = PawnRushSmaller;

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

        // R1009 (the lobby's mode screen as the 12-05 proposal draws it; the user: "제안서대로 두 칸", "소드 파이트는 4대4
        // 고정 글씨 띄우지 마"): the sizes that screen offers for a mode. Pawn Rush: five a side (R1147; five or six, R1141;
        // three or six before). Sword Fight: four
        // a side, picked with the mode and never shown. A mode not named here offers what Sizes does.
        public const int SwordFightSize = 4;

        public static int[] Picks(string mode, bool testRules) =>
            GameModes.PawnRush(mode) ? (int[])PawnRushPicks.Clone()
            : Fixed(mode) > 0 ? new[] { Fixed(mode) }
            : Sizes(testRules);

        // The one size a mode plays at, picked with the mode; 0 for a mode whose leader picks it.
        // (JY-sword-rework: Sword Fight in any of its versions.)
        public static int Fixed(string mode) => GameModes.Sword(mode) ? SwordFightSize : 0;

        // R1011 (the user 12-05: "소드 파이트는 4대4 고정"): random matching takes no party (with its bots) bigger than a side
        // of the one size its mode plays at - a party is never split. 방 생성 still seats it (Fit).
        // R1147: nor bigger than the largest size any mode is matched at (Pawn Rush, five for now).
        public static bool TooBig(string mode, int members) => members > MostParty(mode);
        public static int MostParty(string mode)
        {
            int[] picks = Picks(mode, false);
            return picks[picks.Length - 1];
        }
        public const string FixedSizeMessage = "소드 파이트 매칭은 {0}명까지인 파티만 할 수 있습니다.";
        public const string PawnRushSizeMessage = "폰 러쉬 매칭은 {0}명까지인 파티만 할 수 있습니다.";
        // What a party too big for the mode reads; {0} is MostParty.
        public static string TooBigMessage(string mode) => GameModes.PawnRush(mode) ? PawnRushSizeMessage : FixedSizeMessage;

        // R1135: the lobby's 매칭 시작 starts at once with the mode and size its card shows: the mode's one size, or the
        // smallest it is matched at that is under neither what the party picked nor the party itself, or its largest (a
        // party bigger than that is TooBig). The party's own pick is left as it is until the start.
        public static int Queue(string mode, int picked, int members)
        {
            int[] picks = Picks(mode, false);
            int least = picked > members ? picked : members;
            foreach (int size in picks) if (size >= least) return size;
            return picks[picks.Length - 1];
        }

        // A pick for a party of `members` (with its bots): never fewer than that (a party is not split), never more
        // than Largest.
        public static int Fit(int size, int members)
        {
            if (size < members) size = members;
            return size > Largest ? Largest : size;
        }

        // R694: the spectators' seats of a room a player made, beside its two sides (SteamSession.SpectatorSeats).
        public const int SpectatorSeats = 4;

        // R1023 (the user's 12-07 playtest: "관전석은 N대 N에 포함 안되게"): a room a player made seats what its maker picked,
        // the spectators' seats not counted in it. A party of people only that is bigger than a side is seated apart, and
        // past both sides in the spectators' seats (SteamSession.SeatApart), so its size is bumped only when the party
        // would not fit even so. A party with bots is never seated apart (its bots cannot watch): it still fits on one side.
        public static int RoomFit(int size, int humans, int bots)
        {
            int least = LeastRoom(humans, bots);
            if (size < least) size = least;
            return size > Largest ? Largest : size;
        }

        // R1023: the smallest size a side the lobby's 방 생성 card lets a party of `humans` people and `bots` bots pick.
        public static int LeastRoom(int humans, int bots)
        {
            if (bots > 0) return humans + bots;
            int sides = humans - SpectatorSeats;
            return sides <= 0 ? 1 : (sides + 1) / 2;
        }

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
