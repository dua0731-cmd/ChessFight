using System;
using System.Collections.Generic;
using ChessFight.Network;

namespace ChessFight.BotPlay
{
    // R1124 follow-up (user 12-20 "스위치 만들어"): a real match's host picks its bots' play types seat by seat, for a team
    // test of the types one by one (docs/play-types.md on bot-cloud). Words on the host's command line (Steam's launch
    // options) or in botplay_args.txt next to the game (BotPlayConfig.ReadArgs), read once when the game starts:
    //   -botTypes W1=훼방꾼 W2=승부사/초보 B1=안전주의자     Pawn Rush (PawnRushBotRunner.HostTypes.cs)
    //   -botSwordTypes 돌격형                             Sword Fight (SwordHostBots)
    // An entry is SEAT=TYPE (W1..W6 white, B1..B6 black), a TYPE alone (every bot seat not named), or several bare types
    // (dealt by seat number: the k-th to slot k of white and of black alike, round and round). A level may follow a slash
    // (초보 / 보통 / 잘함, novice / average / good), or stand alone (SEAT=초보: the level only). Entries may be split by
    // commas as well as spaces; the words run to the next one that starts with '-'. A name with a space in it is written
    // without it (치고빠지기형, 팀플레이어). Unknown words are given back to warn about, and left to the usual draw.
    // The room's own picks come first (TryGetWithRoom): the manager of a room a player made picks the bots' types and levels
    // on the room's settings window (BotSeatPicks, the room data the match link copies to BotSeatPicks.Current), and a
    // type or a level the room leaves drawn falls back to these words.
    // Plain C# (no Unity): Tools/Test-NetworkCompile.ps1 compiles it; the seat names are those of the play records.
    public sealed class BotSeatTypes
    {
        public struct Pick
        {
            public string Type;    // the game's own id, or null: the usual draw
            public string Level;   // novice / average / good, or null: the usual deck
            public override string ToString() => (Type ?? "-") + (Level != null ? "/" + Level : "");
        }

        static readonly Dictionary<string, string> Levels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "novice", "novice" }, { "초보", "novice" },
            { "average", "average" }, { "보통", "average" },
            { "good", "good" }, { "잘함", "good" }, { "고수", "good" },
        };

        readonly Dictionary<string, Pick> seats = new Dictionary<string, Pick>();
        readonly List<Pick> dealt = new List<Pick>();
        Pick? everyone;

        public bool Any => seats.Count > 0 || dealt.Count > 0 || everyone.HasValue;

        /// <summary>Reads the words after <paramref name="key"/>; <paramref name="names"/> maps every accepted name
        /// (any case, spaces dropped) to the game's id.</summary>
        public static BotSeatTypes Read(string[] args, string key, IDictionary<string, string> names, List<string> unknown)
        {
            var t = new BotSeatTypes();
            if (args == null) return t;
            var bare = new List<Pick>();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) continue;
                for (int j = i + 1; j < args.Length && !(args[j] ?? "").StartsWith("-", StringComparison.Ordinal); j++)
                    foreach (var raw in (args[j] ?? "").Split(','))
                    {
                        string word = raw.Trim();
                        if (word.Length == 0) continue;
                        string seat = null, what = word;
                        int eq = word.IndexOf('=');
                        if (eq >= 0)
                        {
                            seat = word.Substring(0, eq).Trim().ToUpperInvariant();
                            what = word.Substring(eq + 1).Trim();
                            if (seat == "ALL" || seat == "*" || seat == "모두") seat = "*";
                            else if (!IsSeat(seat)) { unknown?.Add(word); continue; }
                        }
                        if (!TryPick(what, names, out var pick)) { unknown?.Add(word); continue; }
                        if (seat == null) bare.Add(pick);
                        else if (seat == "*") t.everyone = pick;
                        else t.seats[seat] = pick;
                    }
            }
            if (bare.Count == 1 && !t.everyone.HasValue) t.everyone = bare[0];
            else if (bare.Count > 1) t.dealt.AddRange(bare);
            return t;
        }

        /// <summary>The pick for a seat (white: <paramref name="white"/>, slot 0..5), if the host asked for one.</summary>
        public bool TryGet(bool white, int slot, out Pick pick)
        {
            if (seats.TryGetValue(SeatName(white, slot), out pick)) return true;
            if (everyone.HasValue) { pick = everyone.Value; return true; }
            if (dealt.Count > 0) { pick = dealt[Math.Max(0, slot) % dealt.Count]; return true; }
            pick = default;
            return false;
        }

        public static string SeatName(bool white, int slot) => (white ? "W" : "B") + (slot + 1);

        /// <summary>The seat's pick from the room (<paramref name="room"/>: BotSeatPicks' packed picks) over these words,
        /// part by part: Sword Fight's type list when <paramref name="sword"/>, else Pawn Rush's.</summary>
        public bool TryGetWithRoom(bool white, int slot, string room, bool sword, out Pick pick)
        {
            bool mine = TryGet(white, slot, out pick);
            int seat = BotSeatPicks.Seat(white ? 0 : 1, slot);
            string type = BotSeatPicks.TypeId(room, seat, sword), level = BotSeatPicks.LevelId(room, seat);
            if (type != null) pick.Type = type;
            if (level != null) pick.Level = level;
            return mine || type != null || level != null;
        }

        public override string ToString()
        {
            var parts = new List<string>();
            foreach (var kv in seats) parts.Add(kv.Key + "=" + kv.Value);
            if (everyone.HasValue) parts.Add("*=" + everyone.Value);
            if (dealt.Count > 0) parts.Add("by slot " + string.Join(",", dealt));
            return string.Join(" ", parts);
        }

        static bool IsSeat(string s) => s.Length == 2 && (s[0] == 'W' || s[0] == 'B') && s[1] >= '1' && s[1] <= '6';

        static string Key(string s) => s.Replace(" ", "").Replace("_", "").ToLowerInvariant();

        static bool TryPick(string what, IDictionary<string, string> names, out Pick pick)
        {
            pick = default;
            string type = what, level = null;
            int slash = what.IndexOf('/');
            if (slash >= 0)
            {
                type = what.Substring(0, slash).Trim();
                level = what.Substring(slash + 1).Trim();
                if (!Levels.TryGetValue(level, out level) || level == null) return false;
            }
            if (type.Length == 0) { pick.Level = level; return level != null; }
            if (names != null && names.TryGetValue(Key(type), out var id)) { pick.Type = id; pick.Level = level; return true; }
            // a level alone (SEAT=초보)
            if (slash < 0 && Levels.TryGetValue(type, out var only) && only != null) { pick.Level = only; return true; }
            return false;
        }

        /// <summary>A name table from (name, id) pairs - the id itself, the Korean name, any alias; a name is matched
        /// without its spaces, in any case.</summary>
        public static Dictionary<string, string> Names(IEnumerable<KeyValuePair<string, string>> pairs)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in pairs)
            {
                if (string.IsNullOrEmpty(kv.Key) || string.IsNullOrEmpty(kv.Value)) continue;
                d[Key(kv.Key)] = kv.Value;
            }
            return d;
        }
    }
}
