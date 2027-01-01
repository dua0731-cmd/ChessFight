namespace ChessFight.Network
{
    // R703 (the user 2026-11-17: "게임 흐름이 의도되지 않아서 5개의 방법을 방장 권한으로 켜고 끌 수 있게 만들어 적용시켜보고
    // 제일 나은 것으로 채택하려고 해" - a team that clears a mini-game first runs away with the round, and a player left
    // behind has no way back): the rules of a round's flow, as the manager of a room a player made picks them. Three
    // settings, each with the way the game has played so far as its first choice:
    //
    //   Relief   the obstacle section before a mini-game gets easier - an easy way opens and what strikes pawns
    //            switches off - once one team has cleared that mini-game (the user's option 1, the default since
    //            R962), or once both have (option 2), or never.
    //   After    what a team that has cleared its mini-game meets: its gate open, a pad at the gate that
    //            the whole team must stand on together (R1235; option 3, the only way since R1234), or its gate open and the other team's gate
    //            opening GateDelay seconds later whether that team has cleared or not (option 4).
    //   EndingMap (JY-audience-hall, 11-21: "아예 이 구간을 여러개를 만들어보고 직접 플레이하며 비교해보려고 해") which
    //            audience hall the round ends in: drawn from the seed like any slot (as before), or one of the halls A
    //            to E (the last slot's prefabs in their order; E since 12-06). Bits 8-10: bits 5-7 are the skill lab's (JY-skill-lab:
    //            Skills, Hold), so the two branches' rules can be put together.
    //
    //   Skills   which skill plan the pieces play by (JY-skill-lab, 2026-11-19, the user: "프로토타입을 만들어보고, 다 직접
    //            인게임에서 해보고 판단" with the manager's switches): the skills as they are (plan 1-가), or plan 1-나 of
    //            Docs/Skills/PAWN_RUSH_2_SKILL_PLANS.md (pawn en passant, knight fork, bishop pin, rook castling, queen
    //            check), or the loadout the host's PC last made in the developers' skill tree. Whatever the match starts
    //            with, the skill tree changes it on the way. Prototypes: rules and physics only. (Since R965 every Pawn
    //            Rush round plays the skill tree's loadout whatever this says: PawnRushCourseSkills.)
    //
    // The room carries them as one number (room data "rules"); every PC builds its round from it. A room found by
    // random matching carries none, which reads as every setting's first choice. Core: no Unity, no Steam.
    //
    // R962 (the user 2026-11-30): "한 팀만 클리어해도 낙오자 구제 쉬운길 코스가 열리는게 기본 값이 되도록 해줘. 랜덤매칭에서도
    // 적용될 수 있도록" - relief once one team has cleared is Relief's first choice now (number 0), so a room that says
    // nothing, a random match and an offline test all play with it; off is a choice a room's manager may still pick.
    // "왕좌 차지전은 폐기할게. 기존처럼 과반수 이상 왕좌 위에 올라가면 게임 승리야" - the round always ends on the crown
    // platform a team's majority stands on at once (CrownFinish). The option 5 of R703, a game of holding the platform
    // for a time, and its rule of when everyone was brought to the hall were two more settings here (bits 4 and 11);
    // their code was taken out in R963. The two bits stay unused and are read as 0, so the layout of the others holds.
    // (R965: the skill lab's Skills and Hold, bits 5-7, came in with the skill system.)
    //
    // R1214 (dy 2026-12-28: "경기 끝나는 조건만 당장 설정해 넣어"; on 12-27 bots stood on the crown platform and the race went
    // on): Finish, whether the bots on the crown platform count toward their team's majority as people do (the first
    // choice), or only people do, so the race waits for them (the only way until then). Without bots both are the same.
    //
    // R1234 (the user 2026-12-30: "규칙은 한 팀이 깨면, 모여서 발판을 기본 값으로 고정(제출용 빌드와 개발 빌드 둘다 적용)"): Relief and After
    // are settled as the ending map was (R1042) - one choice each, number 0, which any number in their bits reads as: relief
    // once one team has cleared, and a cleared game's gate opened by the team on its pad. A room, a random match and an
    // offline test all play so, in either edition, and the room's panel shows no row for them. The other ways' code stays
    // (MiniGameSection.Rules.cs), reached by no number. AfterGather was 1 and AfterStraight 0 up to protocol v127.
    public struct PawnRushRules
    {
        public const int ReliefFirst = 0, ReliefOff = 1, ReliefBoth = 2, ReliefLast = ReliefFirst;
        public const int AfterGather = 0, AfterStraight = 1, AfterDelay = 2, AfterLast = AfterGather;
        // JY-ending-throne-hall (2026-12-06): hall E, the throne stair of JY's concept art, is the fifth (MapLast 5).
        // R1041 (the user 2026-12-09: "마지막 왕좌 구간도 최신 버전으로 ... 빌드로 보니까 그레이 박스만 적용되어있었어"): a round
        // drew its ending among A-E, four of them gray boxes, so a build mostly showed a gray box.
        // R1042 (the user 2026-12-09: "왕좌는 가장 마지막에 만든 맵 하나로 통일할거야"): hall E is the only ending - the slot's one
        // prefab (A-D are the slot's drafts) and the setting's one choice, so the room's panel hides it (one choice).
        // The bits stay; any number in them reads as 0.
        public const int MapDefault = 0, MapLast = 0;
        public const int SkillsNow = 0, SkillsChessMoves = 1, SkillsTree = 2;
        // JY-skill-lab (2026-11-21, the skill system's X-판17, a must with the team's comeback ultimates): the crown
        // platform's majority wins at once (as before), or only after holding it PawnRushFinish.HoldSeconds.
        public const int HoldOff = 0, HoldOn = 1;

        // R1214: who the crown platform's majority is taken from - everyone, bots too, or the people alone.
        public const int FinishAll = 0, FinishPeople = 1;

        // R1257, 폰 러쉬 추가판 only (dy 2026-12-30 21:45: "승격 발판을 미니게임 구간마다 한 개로 할지 2개로 할지 그것도 정할 수 있게"): the
        // single-use promotion pads each team has in a mini-game section, one (as 폰 러쉬) or two (PawnRushPlus.PadsEach).
        public const int PadsOne = 0, PadsTwo = 1;

        // R1259, 폰 러쉬 추가판 only: what the room does for a pawn too far behind to come in time, besides the buffs every such room gives as
        // the first of all is in (PawnRush's LateHelpRule; dy 2026-12-31 05:15: a pawn very far behind runs all the way itself, very fast):
        // nothing more, the default; it is fetched to the throne room's door; the crown waits for it.
        public const int LateRun = 0, LateFetch = 1, LateWait = 2;

        // Option 3: how many of a team's players (the people in the match now) the gate waits for. R1235 (user 12-30: "모여서 발판 시
        // 모든 팀원이 와야 열리게끔"): every one of them; it was the win's majority. One who has left the match is not waited for.
        public static int GatherNeeded(int players) => players > 0 ? players : 0;

        // Option 4: how long after one team's clear the other team's gate opens.
        public const double GateDelay = 20;

        public int Relief, After, EndingMap;
        // JY-skill-lab: the skill plan (bits 5-6) and the crown platform's hold (bit 7). Not on the room panel.
        public int Skills, Hold;
        // 12-05 fun test (PawnRushPromoFun): how many of a team promote (bits 12-13: 0 all but one, 1 two, 2 all) and
        // whether the cards leave out pieces the team holds (bit 14: 0 yes, 1 no). On the room panel while the fun test
        // is on (PanelSettings); a room that says nothing reads the first of each.
        public int Promos, Dupes;
        // R1214: bit 15. On the room panel in a row of its own (FinishSetting), after the others.
        public int Finish;
        // R1257: bit 16. On the room panel in a row of its own, in a room of 폰 러쉬 추가판 alone (PadsSetting).
        public int Pads;
        // R1259: bits 17-18, in a row of its own there too (LateSetting).
        public int Late;

        // What the running round plays by: the match link sets it from the room before the round is built; offline it
        // stays as it is (a test may set it).
        public static PawnRushRules Current;

        public int Encode() => Clamp(Relief, ReliefLast) + Clamp(After, AfterLast) * 4 + Clamp(Skills, 2) * 32 + Clamp(Hold, 1) * 128
                               + Clamp(EndingMap, MapLast) * 256 + Clamp(Promos, 2) * 4096 + Clamp(Dupes, 1) * 16384
                               + Clamp(Finish, 1) * 32768 + Clamp(Pads, PadsTwo) * 65536 + Clamp(Late, LateWait) * 131072;

        public static PawnRushRules Decode(int packed)
        {
            if (packed < 0) packed = 0;
            return new PawnRushRules { Relief = Clamp(packed & 3, ReliefLast), After = Clamp((packed >> 2) & 3, AfterLast), EndingMap = Clamp((packed >> 8) & 7, MapLast),
                                       Skills = Clamp((packed >> 5) & 3, 2), Hold = Clamp((packed >> 7) & 1, 1),
                                       Promos = Clamp((packed >> 12) & 3, 2), Dupes = Clamp((packed >> 14) & 1, 1),
                                       Finish = Clamp((packed >> 15) & 1, 1), Pads = Clamp((packed >> 16) & 1, PadsTwo),
                                       Late = Clamp((packed >> 17) & 3, LateWait) };
        }

        static int Clamp(int value, int max) => value < 0 ? 0 : value > max ? 0 : value;

        // A choice not built yet: the room's panel shows it and does not let it be picked. Every choice is built.
        public static bool Ready(int setting, int choice) => true;

        // The room's panel: the settings' names and their choices' short names.
        public static readonly string[] Settings = { "낙오자 구제", "미니게임을 깬 뒤", "엔딩 맵" };
        public static readonly string[][] Choices =
        {
            new[] { "한 팀이 깨면" },
            new[] { "모여서 발판" },
            new[] { "E 왕좌 계단" },
        };
        // The panel's number of the ending map's setting (SectionPlaytest names the map by it).
        public const int MapSetting = 2;

        // R1214: the finish's row on the panel. Not one of Settings: the fun test's two rows are numbered right after those.
        public const int FinishSetting = 5;
        public const string FinishName = "경기 끝나는 조건";
        public static readonly string[] FinishChoices = { "봇 포함 과반 도착", "사람 과반 도착" };

        // R1257: the pads' row (폰 러쉬 추가판), after the finish's.
        public const int PadsSetting = 6;
        public const string PadsName = "승격 발판 (팀마다)";
        public static readonly string[] PadsChoices = { "미니게임마다 1개", "미니게임마다 2개" };

        // R1259: the row of those left far behind (폰 러쉬 추가판), after the pads'.
        public const int LateSetting = 7;
        public const string LateName = "멀리 뒤처진 폰";
        public static readonly string[] LateChoices = { "직접 달려오기", "문 앞으로 데려오기", "왕관 45초 늦추기" };
        public static readonly string[] LateWords =
        {
            "첫 도착 때 100 m 넘게 뒤처진 폰은 7랭크의 폰이 되어 아주 빠르게 직접 달려옵니다. 폰인 채로 들어서면 거인이 됩니다.",
            "첫 도착 10초 뒤에도 멀리 있는 폰은 알현실 문 앞으로 옮겨집니다.",
            "7랭크의 폰이 들어와 거인이 될 때까지, 길어도 45초쯤은 왕관을 차지할 수 없습니다.",
        };

        // Whether a runner counts toward its team's majority on the crown platform.
        public bool CountsToFinish(bool person) => person || Finish == FinishAll;

        public int Of(int setting) => setting == 0 ? Relief : setting == 1 ? After : setting == 3 ? Promos : setting == 4 ? Dupes : setting == FinishSetting ? Finish : setting == PadsSetting ? Pads : setting == LateSetting ? Late : EndingMap;

        // 12-05 fun test: the panel's rows - the three above, and while the fun test is on PawnRushPromoFun's two after
        // them (settings 3 and 4). Settings and Choices keep the three (the tests and SectionPlaytest read them).
        public static int PanelSettings => PawnRushFunTest.On ? Settings.Length + PawnRushPromoFun.Settings.Length : Settings.Length;
        public static string SettingName(int setting) =>
            setting < Settings.Length ? Settings[setting] : PawnRushPromoFun.Settings[setting - Settings.Length];
        public static string[] ChoiceNames(int setting) =>
            setting < Choices.Length ? Choices[setting] : PawnRushPromoFun.Choices[setting - Choices.Length];

        public PawnRushRules With(int setting, int choice)
        {
            var r = this;
            if (setting == 0) r.Relief = choice; else if (setting == 1) r.After = choice;
            else if (setting == 3) r.Promos = choice; else if (setting == 4) r.Dupes = choice;   // (12-05 fun test)
            else if (setting == FinishSetting) r.Finish = choice;
            else if (setting == PadsSetting) r.Pads = choice;
            else if (setting == LateSetting) r.Late = choice;
            else r.EndingMap = choice;
            return Decode(r.Encode());
        }

        // One line for the log and the match's first banner.
        public override string ToString() =>
            Settings[0] + " " + Choices[0][Relief] + " · " + Settings[1] + " " + Choices[1][After] + " · " + Settings[2] + " " + Choices[2][EndingMap]
            + " · " + FinishName + " " + FinishChoices[Finish] + (Pads == PadsOne ? "" : " · " + PadsName + " " + PadsChoices[Pads])
            + (Late == LateRun ? "" : " · " + LateName + " " + LateChoices[Late]);
    }
}
