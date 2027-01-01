using System;

namespace ChessFight.Network
{
    // One minigame the lobby can queue for. A match is exactly one mode: the party
    // leader picks it, matchmaking only pairs parties that picked the same one,
    // and the match scene is loaded from it.
    public sealed class GameModeInfo
    {
        // Written to lobby data and compared by matchmaking. Never shown and never
        // renamed: a new key is a new mode to every build that has not seen it.
        public string Key { get; }
        public string Name { get; }
        // One line under the name on the mode card, e.g. "팀 레이스".
        public string Tagline { get; }
        // A sentence for the mode picker.
        public string Summary { get; }
        // Two letters on the card's tile until the mode has artwork.
        public string Badge { get; }
        // The Unity scene a match of this mode loads. Empty while the mode is only
        // planned: the lobby shows it as "준비 중" and it cannot be picked.
        public string Scene { get; }
        public bool Playable => !string.IsNullOrEmpty(Scene);

        public GameModeInfo(string key, string name, string tagline, string summary, string badge, string scene)
        { Key = key; Name = name; Tagline = tagline; Summary = summary; Badge = badge; Scene = scene ?? ""; }
    }

    // Every mode the game knows, in the order the picker lists them. Adding a mode:
    // a new entry here with an empty scene, then its scene (and the scene name here)
    // once the scene is in the build list. See Docs/GameModes/README.md.
    public static class GameModes
    {
        // The key keeps the old name (keys never change); the mode is shown as
        // 폰 러쉬 since 2026-10-03. Its match was Pawn Rush course 01 from 2026-10-08
        // (the KingRush capsule scene is gone) and is the section round since R508
        // (PawnRush_Round: seven sections drawn by the match's number).
        public static readonly GameModeInfo KingRush = new GameModeInfo(
            "kingrush", "폰 러쉬", "팀 레이스",
            // R1009 (the user, 12-05): no course, section or mini-game names - the sections are drawn per match, so
            // which room the goal is in is never known here. Was "장애물 구간과 미니게임을 지나 작전 회의실의 골에 …".
            "밀치고 붙잡으며 장애물을 넘어, 결승점에 팀 과반이 먼저 서면 승리", "PR", "PawnRush_Round");

        // R1229 (2027-01-01, the user: "응 확정판은 지우고 개편판으로 전체 세팅 해줘" - LOCKED, HANDOFF §4 rule 16): "swordfight" plays
        // SwordVariant.Trio (SwordVariants.cs): four minutes, more falls wins, the ghost passes from 2:00, three skills a piece
        // from the start, the cut after a skill, the Pawn Rush ultimate on a gauge. Ranked as before. (R1025's fixed version,
        // which it played from 2026-12-08, is gone.)
        // The versions JY-sword-rework added beside it (R1017: "swordfight_retouch" 다듬은 판, "swordfight_expansion" 확장판,
        // picked on this card) are gone from the lobby: "현재 로비에 있는 소드파이트 기본 다듬은 판 확장판은 지운다". Their keys
        // are unknown now (Resolve: the default mode), and the card asks for nothing (its size comes with it).
        public static readonly GameModeInfo SwordFight = new GameModeInfo(
            "swordfight", "소드 파이트", "대난투",   // 10-27 (승규 님): was "3 VS 3 · 떨어뜨리고 빼앗기"
            "상대를 판 밖으로 떨어뜨리면 1점, 4분 동안 더 많이 떨어뜨린 팀이 승리", "SF", "SwordFight");   // R640: the steal sentence gone

        // R1257 (2026-12-30, dy: "기존의 방장 설정 중에 폴러시 개선판이라는 게 있어서 ... 그 위치에 폴러시 추가판이라는 걸 추가해가지고 내가 지금 만들고
        // 있는 거를 다 그걸로 하면 쓸 수 있게"; "우리 최신 기본 폴러시에서 추가적인 패치들인 거예요"): 폰 러쉬 with dy's prototypes on
        // (PawnRushPlus), a version of 폰 러쉬 of its own key, so matchmaking pairs only parties that picked it and every PC of its room
        // plays it (SteamPawnRushLink). Picked on 폰 러쉬's card and among a room's modes. The same round scene. Its matches are never
        // ranked and are recorded as 폰 러쉬's. It stands where 폰 러쉬 개선판 stood (R1017, "pawnrush_fun", dropped by dy); that one's
        // code (PawnRushFunTest) is still there, for a command line and the editor's menu alone.
        public static readonly GameModeInfo PawnRushPlus = new GameModeInfo(
            "pawnrush_plus", "폰 러쉬 추가판", "팀 레이스",
            "폰 러쉬에 새 스킬과 새 알현실, 거인 폰을 더해 시험하는 판", "PR", "PawnRush_Round");
        // 폰 러쉬's versions: 기본, 추가판.
        public static readonly GameModeInfo[] PawnRushVersions = { KingRush, PawnRushPlus };
        // R1197 (2026-12-27, the user: "폰러쉬는 모드 1개만 출시를 할거야", then "기본판으로 출시를 할 거고"): the second version is only in the
        // team's test builds (TestSwitch.TeamBuild). A released build does not know its key (Find): the card has no versions
        // to pick, a pick kept from a test build reads as 폰 러쉬, and nobody waits in a queue that hardly anyone is in - as when
        // Sword Fight's versions went (R1025). Records of its matches stay 폰 러쉬's (PawnRush, CardKey). Set once, at the start.
        public static bool PlusOffered = TestSwitch.TeamBuild(false);

        // (JY-skill-test-mode's third mode, 폰 러쉬-스킬 테스트 "rushskilltest", never came into main: R965 merged its skill
        // system into 폰 러쉬 itself - the team's 1st confirmed skills, the skill tree for a room's manager.)
        public static readonly GameModeInfo[] All = { KingRush, SwordFight };

        // A mode whose match is the 폰 러쉬 round, in any version.
        public static bool PawnRush(string key) => PawnRushVersion(key) >= 0;

        // Whether a key is 폰 러쉬 추가판's (its match plays with PawnRushPlus on).
        public static bool PawnRushPlusMode(string key) => string.Equals(key, PawnRushPlus.Key, StringComparison.Ordinal);

        // Which version of 폰 러쉬 a key is (0 기본, 1 추가판), -1 for another mode.
        public static int PawnRushVersion(string key)
        {
            for (int i = 0; i < PawnRushVersions.Length; i++)
                if (string.Equals(PawnRushVersions[i].Key, key, StringComparison.Ordinal)) return i;
            return -1;
        }

        // R1017: a card's versions (폰 러쉬's; R1025: Sword Fight has none any more), null for a card without; a key's place
        // among its card's versions (-1 for none); and a version's short words on the card's buttons.
        // R1197: none where 추가판 is not offered.
        public static GameModeInfo[] Versions(string key) => PlusOffered && PawnRush(key) ? PawnRushVersions : null;

        public static int VersionOf(string key) => PawnRushVersion(key);

        public static string VersionName(string key) =>
            PawnRush(key) ? (PawnRushPlusMode(key) ? "추가판" : "기본") : "";

        // A mode whose match is Sword Fight (R1025: only "swordfight").
        public static bool Sword(string key) => string.Equals(key, SwordFight.Key, StringComparison.Ordinal);

        // LOCKED (HANDOFF §4 rule 16): the version a mode's match plays - Sword Fight's is the user's reworked one (R1229).
        public static SwordVariant SwordVariantOf(string key) => Sword(key) ? SwordVariant.Trio : SwordVariant.Classic;

        // The key of the card a mode is picked on: R1017 a version of 폰 러쉬 on 폰 러쉬's.
        public static string CardKey(string key) => PawnRush(key) ? KingRush.Key : key;

        // R1214: the modes a room a player made can be switched to on its own screen, in the order they stand there. The
        // manager's ask names one by its place here, so the places never depend on what a build offers (Find says that).
        public static readonly GameModeInfo[] RoomModes = { KingRush, PawnRushPlus, SwordFight };

        // What a fresh party queues for.
        public static GameModeInfo Default => KingRush;

        // Null for a key this build does not know.
        public static GameModeInfo Find(string key)
        {
            foreach (var mode in All) if (string.Equals(mode.Key, key, StringComparison.Ordinal)) return mode;
            int version = PawnRushVersion(key);
            return version >= 0 && PlusOffered ? PawnRushVersions[version] : null;
        }

        // Lobby data can be empty for a moment after a lobby is created; the party
        // then reads as the default mode rather than as nothing.
        public static GameModeInfo Resolve(string key) => Find(key) ?? Default;

        public static int IndexOf(string key)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Key == key) return i;
            return -1;
        }
    }
}
