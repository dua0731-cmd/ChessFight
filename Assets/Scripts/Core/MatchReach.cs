using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChessFight.Network
{
    /// <summary>
    /// R1230 (GLOBAL_LATENCY_STUDY 8.4 and 8.5; the user 12-28: "폰 러쉬 130, 소드 파이트 120까지만 붙여줘. 처음 20초는 100 안쪽에서만
    /// 찾다가 없으면 거기까지 넓히고, 90초 넘으면 멀다고 한 번 알려주고 150, 130까지"): how far away an opponent random matching brings.
    /// Far is the round trip, in ms, between a party's farthest player and the PC that runs the room's physics - never a country or a
    /// language. A room says where that PC is (the nearest of Valve's relay cities, and its ping to it) and whoever searches adds its own
    /// ping to that city. What is not known is let through, as before.
    ///
    /// Each PC filters for itself: rooms take in PCs with and without this, and an older build passes over the two words it adds.
    /// It has only run in the simulation (Tools/CapacitySim) and in the session tests, so the team's builds have it on and a released one
    /// has not. TO SHIP: set Shipped to true once the matching has been seen to work with it over Steam. Off (or a team's build started
    /// with -anyDistance) nothing of it is written, read or asked for: the matching is what it was.
    /// </summary>
    public static class MatchReach
    {
        public const bool Shipped = false;
        public const string OffArgument = "-anyDistance";
        // Set once, before the session is made (NetworkRuntime); the tests and the simulations set it themselves.
        public static bool On = TestSwitch.TeamBuild(false) || Shipped;

        // ---- How far, and when ----

        /// <summary>A matching's four stages: near ones only, up to the mode's own line, farther with a word to the player, and what only
        /// 먼 방도 찾기 opens. A room no stage lets in is at <see cref="Stages"/>.</summary>
        public const int Near = 0, Usual = 1, Late = 2, Asked = 3, Stages = 4;
        public const float UsualAfter = 20f, LateAfter = 90f;
        static readonly int[] pawnRush = { 100, 130, 150, 200 }, swordFight = { 100, 120, 130, 200 };
        /// <summary>A room's distance is an estimate: it is cut this much lower. (Of eleven pairs played, the real round trip was 1.8 ms
        /// over Steam's estimate in the middle, over 6 for one in ten and 18 at the most.)</summary>
        public const int Margin = 10;

        /// <summary>A party that shares its room with others looks farther than at first only once the room has stood still this long:
        /// never, as the user picked it (the study's 8.11). With 20 s, in the simulation, nine in ten had their match 4 to 28 % sooner,
        /// and its farthest player was up to 20 ms farther away.</summary>
        public static float StandsStill = float.MaxValue;

        public static int Stage(float waited, bool asked) =>
            asked ? Asked : waited >= LateAfter ? Late : waited >= UsualAfter ? Usual : Near;
        /// <summary>The longest round trip a stage plays with.</summary>
        public static int Line(string mode, int stage) =>
            (GameModes.Sword(mode) ? swordFight : pawnRush)[Math.Max(Near, Math.Min(Asked, stage))];
        /// <summary>The first stage that lets in a room <paramref name="away"/> ms off, Stages when none does. Not known (below 0): the
        /// first, as before. So is one hardly farther than the party's own friends are from each other (<paramref name="apart"/>): they
        /// play together whatever the distance, and no room would be nearer to both.</summary>
        public static int StageOf(string mode, int away, int apart)
        {
            if (away < 0 || away <= apart + Margin) return Near;
            for (int stage = Near; stage < Stages; stage++)
                if (away <= Line(mode, stage) - Margin) return stage;
            return Stages;
        }

        // ---- Friends: never kept apart, only told ----

        /// <summary>What friends are told of a distance: 0 nothing, 1 that it is far, 2 that it is very far.</summary>
        public static int Told(string mode, int away)
        {
            bool sword = GameModes.Sword(mode);
            return away > (sword ? 130 : 150) ? 2 : away > (sword ? 80 : 100) ? 1 : 0;
        }

        // ---- What a room and a party's member say ----

        /// <summary>Not a city: a team's build that plays at being far away (SteamSession.PretendAway) says so with it, and the number is
        /// the whole distance.</summary>
        public const string Pretended = "zzz";
        const int Most = 999;

        /// <summary>"fra 20": the nearest relay city and the ping to it, to the nearest ten - everybody who searches can read a room's
        /// words, and more than that is nobody's business. "" when it is not known.</summary>
        public static string Word(string city, int ping) =>
            City(city) && ping >= 0 ? city + " " + Math.Min(Most, (ping + 5) / 10 * 10).ToString(CultureInfo.InvariantCulture) : "";
        /// <summary>False for anything but such a word: another player's PC wrote it.</summary>
        public static bool Read(string word, out string city, out int ping)
        {
            city = ""; ping = -1;
            int gap = word == null || word.Length > 8 ? -1 : word.IndexOf(' ');
            if (gap < 0 || !City(word.Substring(0, gap)) ||
                !int.TryParse(word.Substring(gap + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int read)) return false;
            city = word.Substring(0, gap); ping = read;
            return true;
        }
        static bool City(string code)
        {
            if (code == null || code.Length < 3 || code.Length > 4) return false;
            foreach (char c in code) if ((c < 'a' || c > 'z') && (c < '0' || c > '9')) return false;
            return true;
        }

        /// <summary>A party's member to its friends alone (the party's own room): its pings to every city Steam has measured for it,
        /// "ams 14,fra 9".</summary>
        public static string Words(IEnumerable<KeyValuePair<string, int>> pings)
        {
            var text = new StringBuilder();
            foreach (var p in pings)
            {
                if (!City(p.Key) || p.Value < 0) continue;
                if (text.Length > 0) text.Append(',');
                text.Append(p.Key).Append(' ').Append(Math.Min(Most, p.Value).ToString(CultureInfo.InvariantCulture));
            }
            return text.ToString();
        }
        public static Dictionary<string, int> ReadAll(string words)
        {
            var pings = new Dictionary<string, int>();
            if (string.IsNullOrEmpty(words) || words.Length > 1000) return pings;
            foreach (string word in words.Split(','))
                if (Read(word, out string city, out int ping)) pings[city] = ping;
            return pings;
        }

        /// <summary>The estimated round trip between a PC with these <paramref name="pings"/> and one that says it is
        /// <paramref name="there"/> ms from <paramref name="city"/>; -1 when it is not known.</summary>
        public static int Away(Dictionary<string, int> pings, string city, int there)
        {
            if (pings == null || there < 0) return -1;
            if (pings.TryGetValue(Pretended, out int whole)) return whole;
            if (city == Pretended) return there;
            return pings.TryGetValue(city, out int mine) ? mine + there : -1;
        }
        /// <summary>And between two PCs by their pings to the same cities: the shortest way over one of them.</summary>
        public static int Between(Dictionary<string, int> a, Dictionary<string, int> b)
        {
            int least = -1;
            if (a == null || b == null) return least;
            if (b.ContainsKey(Pretended)) { var swap = a; a = b; b = swap; }
            if (a.TryGetValue(Pretended, out int whole)) return whole;
            foreach (var p in a)
                if (b.TryGetValue(p.Key, out int other) && (least < 0 || p.Value + other < least)) least = p.Value + other;
            return least;
        }
    }
}
