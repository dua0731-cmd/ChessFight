// The ways to hold more players, each with its own switch (all off: the game as it is). Only in this copy for the simulation.
namespace ChessFight.Network
{
    public static class Improve
    {
        public static bool Spread;        // the other way to do what Shards does: every room carries a random number and the search asks for the rooms nearest to a number of its own. Not the one to take: nothing says that Steam sorts before it cuts at fifty
        public static bool SpreadFull;    // Spread only after an answer with GuardAt rooms or more (Steam cuts at fifty): with few rooms every search is as now
        public static int Spreads;        // how many searches did so (a count, not a switch)
        public static readonly System.Random Dice = new System.Random(7);   // the numbers of Spread, apart from all other chances of the run: a run in which no answer was cut is the same as one without Spread (the game would take UnityEngine.Random)
        public static int Shards;         // the one to take (4): every room carries one of so many numbers ("part"); after an answer with GuardAt rooms or more the next search asks for one of them only, by the kind of filter the game uses already, so each PC sees other rooms than the same fifty
        public static bool SoonAgain;     // three refusals in a row: search again after 0.3 ~ 1 s as R1037 meant (the next line writes 1 ~ 3 s over it)
        public static bool FitFilter;     // Steam leaves out the rooms that cannot seat the whole party ("fit"), so the fifty are all of use; after an empty list one search goes without it
        public static int SeeFull;        // the answer to a search says how many stand in each room: one without places for us is passed over, however late Steam's own filter is (1: against Steam's limit, 2: against the seats of the room)
        public static bool SeeBack;       // the head counts passed over every room that would do: the next search of that kind goes without them (a Steam that counts wrongly cannot stop the matching)
        public static bool SeeOurs;       // a room that still has us on its roster or keeps our seats (R1138) is never passed over for its head count: a seat there is ours, however many stand in it
        public static bool CountsKnown;   // for tests: every PC believes the head counts from the start, as one that has played for hours may
        public static int Roomy;          // with more rooms than this on the list: a room by chance, as often as it has seats free (0: the tightest fit, as now)
        public static int Exact;          // with Roomy: the rooms this party fits exactly ("fit" = its size: a last single seat for someone alone) come first, so odd seats still get filled when many come as fours and threes (1: by chance as often as they have seats free, 2: all alike, 3: no class of their own, only five times as likely)
        public static float Dodge;        // a room that refused is not knocked at again for so long
        public static int MakeAfter;      // turned away so many times in a row (the room was full, or let us in and had no seat): a room of its own. Never without ListGuard
        public static int GuardAt = 30;   // so many rooms on the list count as "plenty": ListGuard then makes no more. Below fifty, because Steam may answer with fewer than the fifty it was asked for
        public static bool ListGuard;     // MakeAfter only while fewer than GuardAt rooms are on Steam's list: behind so many others nobody would see the new room (150,000 players, everybody the same fifty: the matching broke down without this)
        public static int MakeBusy;       // so many rooms on the list and none for the party: a room of its own at once (0: after two such lists, as now)
        public static int MakeShare;      // percent: with a full list of fifty a party opens a room of its own that often
        public static bool CalmHost;      // a room of random matching keeps its host while it fills: the best PC takes the role at the start only
        public static bool Backoff;       // Steam's "too many joins" (15) is not "full": a room of its own at once (two of them at most while it rests) and no more joins for a minute (then two, four, five); a member tries again as at a full room, slower
        public static bool CreateRetry;   // a match room Steam would not make: searching goes on, making waits 2, 4, 8 ... s; the matching ends at the seventh failure in a row
        public static bool Patient;       // no answer from Steam for 20 s: only that call is given up, neither the matching nor the seat (the fourth in a row ends it as now)
        public static float AnswerWait;   // seconds the old host waits for the new host's answer at the start before it gives the room away (0: 3 s, as now; the record of the start can take longer to reach Steam)
        public static int SeatLimit;      // Steam's own limit of a random room = its seats + this - 1 (0: 12, as now, so a full room of ten or eight still shows as a room with places free)
        public static bool CloseOrphan;   // Steam gave the waiting room to a PC without a seat in it, its host is gone and nobody seated is left: that PC shuts it, instead of leaving it on the list for the next ones
        public static bool PartyBack;     // this PC is no longer on its party room's list (Steam took it out while it was away): a new party after 3 s, instead of a room number that leads nowhere
        public static bool Yard;          // the practice yard: the busiest first as now but by chance among those as busy, three refused - its own room, 15 - wait
        public static bool HoldFull;      // a full room whose start waits for a newcomer's score: somebody gone meanwhile takes that start back (without it five a side could begin as four)
        public static bool StayAtStart;   // the answer to a gathering search comes as this room starts (or has just filled): the party stays
        public static float PartyWhole;   // seconds (2): a seated leader whose party member stands in the room without a seat, and a roster that came in so long after the member does not name it, nor does one within as long again: the party looks for another room. Not for a member that has sat there for 5 s in this visit (R644). And the member's side: just in (5 s), it does not leave a waiting room for one roster without it
        public static float PartyWholeFrom; // for tests: not before this moment of the run, so that the run is the same as without it until then
        public static int ShortParties;   // how often PartyWhole did so (a count, not a switch)
        public static int MergeEvery = 8; // seconds between a seated party's searches
        public static int FarAfter;       // waiting for so long: rooms farther away too (Far)
        public static int BotAfter;       // waiting for so long: the room starts, bots in the empty seats (from BotMin people on)
        public static int BotMin = 1;
        public static float Wait(ref float last) { last = last <= 0 ? 2f : System.Math.Min(30f, last * 2f); return last * UnityEngine.Random.Range(1f, 1.5f); }
    }
}
