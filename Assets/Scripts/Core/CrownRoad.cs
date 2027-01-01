using System;
using System.Globalization;
using System.Linq;

namespace ChessFight.Network
{
    // R1262 왕관 길 (the user 2026-12-26: "한 판마다 왕관 한 개씩 그런 식으로 되어 있을 거란 말이야. 그러면은 유저들은 금방 그거를 모아가지고 플레이
    // 타임을 길게 해둘 수가 없을 것 같아"): a finished match does not give a crown any more, it moves the player's pawn along one file of
    // a chessboard, from square 2 to square 8. On the last one the pawn is crowned: one 왕관, and the next pawn sets out with the
    // squares that were left over. The shop costs more to match (CourtInventory.Cost).
    // Kept light (the user 2027-01-01: "헤비한 시스템 별로라서 그냥 가볍게 갔으면 좋겠어"): no daily extras, no limits a day, no missions.
    //
    // CrownRules holds every number and every price, and nothing else does (the tests read them from here too): none of them
    // has been settled by the user yet. A crown once earned and a thing once bought stay whatever these become.
    public static class CrownRules
    {
        public const int FirstSquare = 2, LastSquare = 8;
        /// <summary>Squares a crown.</summary>
        public const int Steps = LastSquare - FirstSquare;

        // Squares for a match played to its end, by how long each mode lasts (about 12 minutes and 4), and for winning it. Leaving
        // gives none.
        public const int PawnRush = 3, SwordFight = 1, Win = 1;
        // Fewer presses of anything than this in a match the player was in for this many seconds: it was sat through, no squares.
        public const int IdlePresses = 10;
        public const double IdleAfter = 60;

        /// <summary>The crowns a new collection starts with.</summary>
        public const int Welcome = 3;
        /// <summary>An emote (each piece's first one is free).</summary>
        public const int Emote = 2;
        /// <summary>A sword skin, by its set.</summary>
        static readonly int[] swords = { 5, 8, 12 };
        /// <summary>오리 둥둥 (5), 대포 카트 (8).</summary>
        const int Duck = 10, Cannon = 15;

        public static int Sword(int set) => set < 0 ? 0 : swords[Math.Min(set, swords.Length - 1)];
        public static int Ride(int id) => id == 5 ? Duck : id == 8 ? Cannon : 0;
    }

    /// <summary>What one match did on the road, for its result screen.</summary>
    public struct CrownWalk
    {
        /// <summary>The square the pawn stood on, and the one it stands on now.</summary>
        public int From, To;
        /// <summary>Squares for the end and for the win.</summary>
        public int Finish, Win;
        /// <summary>Sat through without playing: none.</summary>
        public bool Idle;
        /// <summary>The crowns it brought.</summary>
        public int Crowns;
        /// <summary>Squares walked.</summary>
        public int Steps => Idle ? 0 : Finish + Win;
    }

    /// <summary>Where the pawn stands and the crowns the road has brought.</summary>
    public sealed class CrownRoad
    {
        const int Most = 100000000;

        /// <summary>Every crown ever given, spent or not: the first ones, those of before the road and the road's own.</summary>
        public int Crowns { get; private set; } = CrownRules.Welcome;
        /// <summary>Squares walked since the first one.</summary>
        public int Step { get; private set; }
        public int Square => CrownRules.FirstSquare + Step;
        /// <summary>Squares to the next crown.</summary>
        public int Left => CrownRules.Steps - Step;

        // What of the book's lifetime totals was walked already. It never goes down: a book that was lost and then given back by
        // Steam (RankProgress) is not walked twice. Null: a collection from before the road, whose matches each gave a crown then.
        Tally? counted = default(Tally);

        /// <summary>One from before the road, with the crowns it had been given.</summary>
        public static CrownRoad From(int crowns) => new CrownRoad { Crowns = Clean(crowns), counted = null };

        // Matches played to their end and wins, matchmaking's and rooms' alike, as numbers of matches: a number of CrownRules that
        // changes later pays nothing for the matches of before.
        struct Tally
        {
            public int Rush, Other, Wins;

            public static Tally Of(RecordBook book)
            {
                var a = book.All;
                var b = book.CustomAll;
                int rush = 0;
                // (every version of 폰 러쉬, those this build does not offer too)
                foreach (var v in GameModes.PawnRushVersions) rush += Ended(book.Mode(v.Key)) + Ended(book.CustomMode(v.Key));
                rush = Clean(rush);
                return new Tally { Rush = rush, Other = Clean(Ended(a) + Ended(b) - rush), Wins = Clean((long)a.Wins + b.Wins) };
            }

            static int Ended(ModeTotals t) => Clean((long)t.Games - t.Left);

            public int Squares => Clean((long)Rush * CrownRules.PawnRush + (long)Other * CrownRules.SwordFight + (long)Wins * CrownRules.Win);
            /// <summary>What it holds more of than that one.</summary>
            public Tally Since(Tally t) => new Tally { Rush = Math.Max(0, Rush - t.Rush), Other = Math.Max(0, Other - t.Other), Wins = Math.Max(0, Wins - t.Wins) };
            public Tally And(Tally t) => new Tally { Rush = Clean(Rush + t.Rush), Other = Clean(Other + t.Other), Wins = Clean(Wins + t.Wins) };
        }

        /// <summary>What the book holds and the road has not walked yet: totals Steam gave back on a new PC, matches of another
        /// build.</summary>
        public bool Settle(RecordBook book)
        {
            var now = Tally.Of(book);
            var more = counted is Tally before ? now.Since(before) : default;
            if (counted != null && more.Rush + more.Other + more.Wins == 0) return false;
            Go(more.Squares);
            counted = counted is Tally had ? had.And(more) : now;
            return true;
        }

        /// <summary>A match that has just gone into the book; `idle`: this player sat through it.</summary>
        public CrownWalk Walk(RecordBook book, MatchRecord match, bool idle)
        {
            var walk = new CrownWalk { From = Square, To = Square, Idle = idle };
            if (match.Result == RecordResult.Left) return walk;
            bool rush = GameModes.PawnRush(match.Mode), won = match.Result == RecordResult.Win;
            walk.Finish = rush ? CrownRules.PawnRush : CrownRules.SwordFight;
            walk.Win = won ? CrownRules.Win : 0;
            // Its own first, then whatever else the book has that was never walked, which this match is not paid for.
            var had = (counted ?? default).And(new Tally { Rush = rush ? 1 : 0, Other = rush ? 0 : 1, Wins = won ? 1 : 0 });
            counted = had.And(Tally.Of(book).Since(had));
            walk.Crowns = Go(walk.Steps);
            walk.To = Square;
            return walk;
        }

        int Go(int squares)
        {
            int at = Step + squares, crowns = at / CrownRules.Steps;
            Step = at % CrownRules.Steps;
            Crowns = Clean(Crowns + crowns);
            return crowns;
        }

        static int Clean(long n) => (int)Math.Max(0L, Math.Min(Most, n));

        public string Encode()
        {
            var t = counted ?? new Tally { Rush = -1 };
            return string.Join(",", new[] { Crowns, Step, t.Rush, t.Other, t.Wins }.Select(n => n.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>Null for anything Encode did not write.</summary>
        public static CrownRoad Read(string text)
        {
            var f = (text ?? "").Split(',');
            var n = new int[5];
            if (f.Length != n.Length) return null;
            for (int i = 0; i < n.Length; i++)
                if (!int.TryParse(f[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i]) || n[i] < (i == 2 ? -1 : 0) || n[i] > Most)
                    return null;
            return new CrownRoad
            {
                Crowns = n[0], Step = Math.Min(n[1], CrownRules.Steps - 1),
                counted = n[2] < 0 ? (Tally?)null : new Tally { Rush = n[2], Other = n[3], Wins = n[4] },
            };
        }
    }
}
