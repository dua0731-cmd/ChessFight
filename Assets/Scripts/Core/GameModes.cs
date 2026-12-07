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

        public static readonly GameModeInfo SwordFight = new GameModeInfo(
            "swordfight", "소드 파이트", "대난투",   // 10-27 (승규 님): was "3 VS 3 · 떨어뜨리고 빼앗기"
            "상대를 판 밖으로 떨어뜨리면 1점, 먼저 10점", "SF", "SwordFight");   // R640: the steal sentence gone

        // JY-sword-rework (2026-12-05, JY: "기존 게임모드는 그대로 두고 ... 둘다 동시에 만들어서 게임에 넣고 직접 해보며
        // 피드백"): Sword Fight's two new versions (SwordVariants.cs). Each has its own key, so matchmaking pairs only
        // parties that picked the same version and the room says which one it plays - but neither has a card of its own:
        // the lobby's mode screen has four places (R1009), so they are picked on 소드 파이트's card once it is picked, as
        // 폰 러쉬's size is. They are not in All (the cards); Find, Resolve and Sword know them. A version's matches are
        // never ranked (SteamMatchLabLink) and are recorded as Sword Fight's.
        public static readonly GameModeInfo SwordRetouch = new GameModeInfo(
            "swordfight_retouch", "소드 파이트 · 다듬은 판", "대난투",
            "3분 동안 더 많이 떨어뜨린 팀이 승리. 맞을수록 멀리 날아가고, 판이 체스를 둬요", "SF", "SwordFight");
        public static readonly GameModeInfo SwordExpansion = new GameModeInfo(
            "swordfight_expansion", "소드 파이트 · 확장판", "대난투",
            "4분 동안 더 많이 떨어뜨린 팀이 승리. 모아 베기와 궁극기, 시간이 갈수록 열리는 스킬", "SF", "SwordFight");
        // Sword Fight's versions by SwordVariant's number: Classic, Retouch, Expansion.
        public static readonly GameModeInfo[] SwordVersions = { SwordFight, SwordRetouch, SwordExpansion };

        // R1017 (2026-12-07, the user: "따로 빼줘"; JY 12-06: "기존 게임모드는 그대로 놔두고 게임모드 목록에서 이 3개를
        // 추가하는거야"): Pawn Rush's first fun test (PawnRushFunTest, branch JY-pawnrush-fun-test) as a version of 폰 러쉬
        // beside it, as Sword Fight's are: its own key, so matchmaking pairs only parties that picked it and the room says
        // it plays it (SteamSession writes "funTest" from it, SteamPawnRushLink turns the switch on for the match); picked on
        // 폰 러쉬's card. The same round scene. Its matches are never ranked and are recorded as 폰 러쉬's.
        public static readonly GameModeInfo PawnRushFun = new GameModeInfo(
            "pawnrush_fun", "폰 러쉬 · 개선판", "팀 레이스",
            "새 스킬 쿨타임과 충전, 패시브, 승격 횟수, 놀리기까지 - 팀이 시험하는 폰 러쉬", "PR", "PawnRush_Round");
        // 폰 러쉬's versions: 기본, 개선판.
        public static readonly GameModeInfo[] PawnRushVersions = { KingRush, PawnRushFun };

        // (JY-skill-test-mode's third mode, 폰 러쉬-스킬 테스트 "rushskilltest", never came into main: R965 merged its skill
        // system into 폰 러쉬 itself - the team's 1st confirmed skills, the skill tree for a room's manager.)
        public static readonly GameModeInfo[] All = { KingRush, SwordFight };

        // A mode whose match is the 폰 러쉬 round, in any version.
        public static bool PawnRush(string key) => PawnRushVersion(key) >= 0;

        // R1017: whether a key is 폰 러쉬's fun test version (its match plays with PawnRushFunTest on).
        public static bool PawnRushFunMode(string key) => string.Equals(key, PawnRushFun.Key, StringComparison.Ordinal);

        // Which version of 폰 러쉬 a key is (0 기본, 1 개선판), -1 for another mode.
        public static int PawnRushVersion(string key)
        {
            for (int i = 0; i < PawnRushVersions.Length; i++)
                if (string.Equals(PawnRushVersions[i].Key, key, StringComparison.Ordinal)) return i;
            return -1;
        }

        // R1017: a card's versions (폰 러쉬's or Sword Fight's), null for a card without; a key's place among its card's
        // versions (-1 for none); and a version's short words on the card's buttons.
        public static GameModeInfo[] Versions(string key) =>
            PawnRush(key) ? PawnRushVersions : Sword(key) ? SwordVersions : null;

        public static int VersionOf(string key)
        {
            int v = PawnRushVersion(key);
            return v >= 0 ? v : SwordVersion(key);
        }

        public static string VersionName(string key)
        {
            if (PawnRush(key)) return PawnRushFunMode(key) ? "개선판" : "기본";
            return Sword(key) ? SwordRework.Name(SwordVariantOf(key)) : "";
        }

        // JY-sword-rework: a mode whose match is Sword Fight, in any version.
        public static bool Sword(string key) => SwordVersion(key) >= 0;

        // Which version of Sword Fight a key is (SwordVariant's number), -1 for another mode.
        public static int SwordVersion(string key)
        {
            for (int i = 0; i < SwordVersions.Length; i++)
                if (string.Equals(SwordVersions[i].Key, key, StringComparison.Ordinal)) return i;
            return -1;
        }

        public static SwordVariant SwordVariantOf(string key)
        {
            int v = SwordVersion(key);
            return v == 1 ? SwordVariant.Retouch : v == 2 ? SwordVariant.Expansion : SwordVariant.Classic;
        }

        // The key of a version of Sword Fight (Classic's for a number out of range).
        public static string SwordKey(SwordVariant variant)
        {
            int v = (int)variant;
            return SwordVersions[v >= 0 && v < SwordVersions.Length ? v : 0].Key;
        }

        // The key of the card a mode is picked on: a version of Sword Fight is picked on 소드 파이트's, R1017 a version of
        // 폰 러쉬 on 폰 러쉬's.
        public static string CardKey(string key) => Sword(key) ? SwordFight.Key : PawnRush(key) ? KingRush.Key : key;

        // What a fresh party queues for.
        public static GameModeInfo Default => KingRush;

        // Null for a key this build does not know.
        public static GameModeInfo Find(string key)
        {
            foreach (var mode in All) if (string.Equals(mode.Key, key, StringComparison.Ordinal)) return mode;
            int version = SwordVersion(key);
            if (version >= 0) return SwordVersions[version];
            version = PawnRushVersion(key);
            return version >= 0 ? PawnRushVersions[version] : null;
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
