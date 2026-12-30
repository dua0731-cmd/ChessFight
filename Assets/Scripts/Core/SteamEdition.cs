namespace ChessFight.Network
{
    // R1226 (the user 12-28: "main이랑 steam-start1 분류 작업 시작하자"): what the build handed to Steam does differently from the team's.
    // All of it is written on main, behind ThisBranch, and main plays as it always has. There is no second branch (the user 12-28:
    // "굳이 steam 블랜치 만들 필요 없지?"): ThisBranch is set to true on the PC that makes the submission, for that build alone, and
    // back to false after it. It is never committed as true - every build of the team's would be the submission's then.
    // The whole list, with what the user decided for each line: Docs/Project/STEAM_EDITION.md.
    public static class SteamEdition
    {
        // True only while the submission is being built. TestSwitch's two follow it.
        public const bool ThisBranch = false;
        // The game's own Steam App ID; 0 until there is one (the submission goes on under the test App ID, SteamSession.DevAppId, till
        // then). It may be written in on main: only the submission reads it.
        public const uint AppId = 0;

        // (Not a const, so neither side of a question asked of it is dead code to the compiler.)
        public static bool On => ThisBranch;

        // The first submission has no Steam leaderboards (the user 12-25): no page, no words about it, no match counted for it and
        // nothing sent to its boards. The account's own count of matches (RankRules.ProgressBoard) stays: a new PC reads it back.
        public static bool Leaderboards => !On;
        // While the submission still runs under the test App ID it leaves that App ID's boards alone: the team's test matches are there,
        // and reading them back would undo the fresh start (SavedKey).
        public static bool KeepsCount(uint appId, uint testAppId) => !On || appId != testAppId;

        // The party card's AI bot row: a party with a bot cannot start random matching in a shipped build.
        public static bool PartyBots => !On;

        // Which PC runs the physics is the team's business: players are told who the room's manager is and nothing else (12-27), in the
        // room and in the match (12-28: "물리 담당은 UI는 제거 해서 해줘"). A bad or lost connection is still told, as only that.
        public static bool TellsHost => !On;

        // Player.log, which a player may hand to anybody, does not say who they played with (PlayerLog).
        public static bool NamesInLog => !On;

        // Started from its exe, the game goes through Steam (SteamAPI.RestartAppIfNecessary) once it has an App ID of its own.
        public static bool ThroughSteam => On && AppId != 0;

        // Records, crowns, desertions and the match to come back to start from nothing: the team's tests are not carried over.
        // So does everything a player sets or is shown once (the user 12-29): the name, the language, sound, graphics, keys, voice, the
        // tutorial and the guided tours (GameSettings.Prefix and the few names beside it).
        public static string SavedKey(string key) => On ? "Steam1." + key : key;

        // The course maps of the first submission (12-27), by slot: a round draws them, and a room a player made picks among them.
        // The mini-games and the ending are what they are on main, without the sections still being made.
        static readonly string[][] Maps =
        {
            new[] { "Early_1-1_RoyalWaterGarden", "Early_1-2_RoyalCarriageYard" }, null,
            new[] { "Mid_2-1_GrandStairHall", "Mid_2-4_GrandBanquetHall" }, null,
            new[] { "Late_3-2_RoyalObservatory", "Late_3-4_RoyalWardrobe" }, null,
        };
        public static string[] MapsOf(int slot) => slot >= 0 && slot < Maps.Length ? Maps[slot] : null;

        // Whether the slot's section (its prefab's name) is in this build's game.
        public static bool Offers(int slot, string key, bool draft) => !On || Ships(slot, key, draft);
        // The submission's own answer, whichever build asks (the Core tests do on main).
        public static bool Ships(int slot, string key, bool draft)
        {
            if (draft) return false;
            var maps = MapsOf(slot);
            return maps == null || System.Array.IndexOf(maps, key) >= 0;
        }
    }

    // R1226 (37): how a line of Player.log calls a player. The team's builds write the name as they always have (and the Steam ID where
    // the line had it); the submission numbers the players in the order its log first speaks of them, the same number for the same
    // player until the game closes, so that a log can still be followed. Main thread only, as the lines are.
    public static class PlayerLog
    {
        static readonly System.Collections.Generic.Dictionary<ulong, int> numbers = new System.Collections.Generic.Dictionary<ulong, int>();

        public static string Who(ulong id, string name, bool withId = false) => Say(id, name, withId, SteamEdition.NamesInLog);

        public static string Say(ulong id, string name, bool withId, bool names)
        {
            if (names) return withId ? name + " (" + id + ")" : name;
            if (id == 0) return "-";
            if (BotIdentity.IsBot(id)) return "봇";
            if (!numbers.TryGetValue(id, out int number)) numbers[id] = number = numbers.Count + 1;
            return "플레이어 " + number;
        }

        // Where the line has the pawn alone.
        public static string Pawn(string name, int team) => SteamEdition.NamesInLog ? name : team == 0 ? "백팀 플레이어" : "흑팀 플레이어";
    }
}
