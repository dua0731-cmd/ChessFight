using System;
using System.Security.Cryptography;
using System.Text;

namespace ChessFight.Network
{
    // R1108 (team 12-16, 박승규 list item 8: "핵 대처 (순위 조작이나 외부 접근 차단, 서버가 없어서 한계)"): what this game can do
    // against a forged 순위 line with no server of its own. Every PC uploads its own line (SteamLeaderboards), so nothing
    // here makes a forged line impossible - a cracked client can still call Steam with any number. It closes the cheap
    // ways and hides the absurd ones:
    //  1. The record book is sealed (Seal): an HMAC over the book's text, its owner and the matches still to go up. A book
    //     edited by hand in the registry (PlayerPrefs) no longer matches its seal, and a book that does not match sends
    //     nothing up (MatchRecords.Tampered). A book from before the seal is taken as it is once and sealed.
    //  2. A mode's ranked count may grow over what Steam keeps (the progress board, read before anything goes up) only by
    //     the ranked matches this PC really started since its last upload (Growth): a book with more is not sent.
    //  3. A downloaded line whose numbers cannot be (more ranked matches than the days since the boards began allow, a
    //     last match in the future) is left off the board on every PC (Plausible).
    // The other half of the item, outside access, was already closed in the network layer: every Steam session request
    // and every packet is taken only from a player of the same match room (SteamSession.IsPeer), at its size limit,
    // and a player sends only its inputs (HANDOFF §4 rule 8). Nothing here changes the protocol.
    public static class RankGuard
    {
        // Ranked matches a book may have over Steam's count and the matches this PC is known to have started: one
        // written just before the game closed, before its line went up.
        public const int Slack = 2;

        // The day the boards that count ranked matches began (R745, 2026-11-21), and the most ranked matches of a mode
        // a player can finish in a day: a Sword Fight match is about 4 minutes with its loading and result, Pawn Rush's
        // at least about 8 - both rounded well up, so a real player never comes near them.
        public static readonly int BoardsBegan = RankRules.Day(new DateTimeOffset(2026, 11, 21, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
        public const int SwordFightPerDay = 300, PawnRushPerDay = 150;

        public static int PerDay(RankBoard board) => board == RankBoard.SwordFight ? SwordFightPerDay : PawnRushPerDay;

        // The most ranked matches of the board's mode anyone can have by `today` (RankRules.Day).
        public static int MostBy(RankBoard board, int today) => PerDay(board) * Math.Max(1, today - BoardsBegan + 1);

        // A line read from a board, or a friend's count: whether its numbers can be true by `today`. A line from a PC
        // whose clock runs a day ahead still reads.
        public static bool Plausible(RankBoard board, int games, int wins, int lastDay, int today)
        {
            if (games < 0 || wins < 0 || wins > games) return false;
            if (today > 0 && lastDay > today + 1) return false;
            if (today > 0 && games > MostBy(board, today)) return false;
            return true;
        }

        // Whether this PC's book may go up over what Steam keeps for one mode. `played`: the ranked matches of that mode
        // this PC started since its last upload (MatchRecords.Pending). Steam's count is null when it keeps none.
        public static bool Growth(ModeTotals book, ModeTotals steam, int played, out string why)
        {
            why = "";
            int games = book?.RankedGames ?? 0, wins = book?.RankedWins ?? 0;
            int steamGames = steam?.RankedGames ?? 0, steamWins = steam?.RankedWins ?? 0;
            int more = games - steamGames, moreWins = wins - steamWins;
            if (wins > games || wins < 0)
            {
                why = $"승리 {wins} > 판 {games}";
                return false;
            }
            if (more > Math.Max(0, played) + Slack)
            {
                why = $"순위 판이 Steam 보관 {steamGames}판보다 {more}판 많음(이 PC에서 시작한 순위 판 {played})";
                return false;
            }
            // R1138 (R1): a ranked match left goes up as a loss at once; back in it and won, the win takes that loss's place - one
            // win more and not one match more. So as many wins as the matches this PC started since its last upload may come, too.
            if (moreWins > Math.Max(Math.Max(0, more), Math.Max(0, played)))
            {
                why = $"승리가 늘어난 판보다 많이 늘었음(+{moreWins}승 · +{more}판)";
                return false;
            }
            return true;
        }

        // The seal of a book: HMAC-SHA256 over its owner, its text and the matches still to go up, keyed by this game's
        // key and the owner. Not a secret a determined cheater cannot dig out of the build - only so that an edit in the
        // registry is seen.
        public static string Seal(string owner, string book, string pending)
        {
            using (var mac = new HMACSHA256(Key(owner)))
            {
                byte[] text = Encoding.UTF8.GetBytes((owner ?? "") + "\n" + (book ?? "") + "\n" + (pending ?? ""));
                return Convert.ToBase64String(mac.ComputeHash(text));
            }
        }

        public static bool Sealed(string owner, string book, string pending, string seal) =>
            !string.IsNullOrEmpty(seal) && FixedEquals(seal, Seal(owner, book, pending));

        static byte[] Key(string owner)
        {
            // Pieces put together at run time, so the key is not one string in the build.
            var parts = new[] { "cF", "-rk", "8q", "Lw2", "-", "v1" };
            var sb = new StringBuilder();
            for (int i = parts.Length - 1; i >= 0; i--) sb.Append(parts[i]);
            sb.Append(':').Append(owner ?? "");
            using (var sha = SHA256.Create()) return sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        static bool FixedEquals(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        // The matches still to go up, kept with the book: "<Pawn Rush>,<Sword Fight>".
        public static string PendingText(int rush, int sword) => Math.Max(0, rush) + "," + Math.Max(0, sword);

        public static void ReadPending(string text, out int rush, out int sword)
        {
            rush = sword = 0;
            if (string.IsNullOrEmpty(text)) return;
            var f = text.Split(',');
            if (f.Length != 2 || !int.TryParse(f[0], out rush) || !int.TryParse(f[1], out sword)) { rush = sword = 0; return; }
            rush = Math.Max(0, rush);
            sword = Math.Max(0, sword);
        }
    }
}
