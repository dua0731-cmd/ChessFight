using System;
using System.Globalization;

namespace SteamLobbyProbe
{
    // Every number the probe works with, in one place. Times are seconds.
    static class Rules
    {
        public const string Version = "2";

        // What our rooms carry. No game asks Steam for these words, so our rooms come up in nobody's search but a probe's.
        public const string Protocol = "lobbyprobe.v1", Build = "1", RoomKind = "probe", TalkKind = "probe-talk";

        // Patience with Steam, and with the other PC.
        public const double NoAnswer = 20;          // a request without an answer is dropped after this, and made again
        public const int FailsInARow = 5;           // so many one after another: the item is given up
        public const double RetryPause = 2;         // after Steam said "failed" at once
        public const double OtherSilent = 60;       // the other PC silent for so long: the run ends with what it has
        public const double SlowSignal = .6;        // "change it" to "changed" took longer: the turns' times can be too short to judge by
        public const double SlowSearch = 1;         // the searches took longer (the middle one): where in them Steam looked matters too much
        public const double Alive = 10;             // so often both sides say that they are there
        public const double AskAgain = 5;           // a question without an answer is asked again
        public const double FindTalk = 90;          // so long B looks for A's room before it asks for the number again
        public const double WaitForB = 30 * 60;

        // The pace of B's searches: one at a time, a pause after every answer, never more than 120 in any minute.
        public const double AfterAnswer = .25, BetweenSearches = .51;
        public const double BetweenRooms = 1;       // between two rooms that A makes

        // The length of the run, counted from the moment the two PCs hear each other.
        public const double LastItemEnds = 18 * 60, WholeRun = 20 * 60, FillItemEnds = 3 * 60;

        // How often each thing is done.
        public const int FillTurns = 6, DoorTurns = 3, InfoTurns = 4, ExtraTurns = 3;
        public const int BareTurns = 5, PartTurns = 10, OrderTurns = 20, ShortOrderTurns = 3, ShortRounds = 4, EnterTurns = 5;
        public const double NoticeWithin = 15;      // a change that no search has noticed after this counts as not noticed
        public const double NewsWithin = 15;        // "changed" was heard and the change is still not known to be at Steam after this: the turn does not count
        public const double NewRoomWithin = 30, PairRest = 10, PairApart = 3, EnterEvery = 10;
        public const int WorldTries = 3;            // a room that does not come: so many searches of the whole world for it, and near by again after each
        public const double Stall = .3;             // this program itself stood still for longer: the turn does not count

        // A room with a place free that did not come. Several times running, or again so soon after, is one trouble that passed.
        public const double GapApart = 5; public const int Gaps = 3; public const double GapShare = .12;
        public const double GuestAgain = 2;         // so often B is told of a stranger in the measured room, until it has that room closed

        // Fewer turns than this are shown, and change none of the study's answers.
        public const int EnoughTurns = 3, EnoughSearches = 10;

        // What the capacity study (Docs/Network/CAPACITY_STUDY.md, chapter 9 and 4-4) put in for the time a full room stays in
        // the search, and where one of its answers ends and the next begins (half way between the values it was run with).
        public const double AboutHalf = .65, AboutOne = .9, Longer = 1.75;
        public const double Step = .5;              // ... which lie so far apart (0.5, 1, 1.5): what is left open wider than this can be one of them as well as the next
        // The same for a room whose match began (4-4, at its end): the study ran it as gone at once, and as late as a full room.
        public const double AtOnce = .5;
        // How fast Steam answers a search, by the middle one of them. The study ran 0.2 (measured), 0.35 and 0.65 (between), and 1.0
        // seconds (very slow; a full room stays for 3 there). Half way again, but for the first: 0.3 is the study's own upper end.
        public const double Measured = .3, VerySlow = .8, VerySlowLonger = 3.75;

        public static string S(double seconds) { return seconds.ToString("0.0", CultureInfo.InvariantCulture); }
        public static string S2(double seconds) { return seconds.ToString("0.00", CultureInfo.InvariantCulture); }
        public static string Clock(double seconds) { int s = (int)Math.Max(0, seconds); return (s / 60).ToString("00") + ":" + (s % 60).ToString("00"); }
    }
}
