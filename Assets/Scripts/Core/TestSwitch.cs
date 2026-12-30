namespace ChessFight.Network
{
    // R1183 (user 12-24: "핵, 보안 문제를 점검해줘"): the one switch for everything only a test build may do. A released build with
    // it on let anybody start the game with -cc.*, -qr.*, -pawnStep or -funTest and, whenever its PC ran the physics, play
    // everyone's match by numbers of its own; F4 flew the camera over an online match. The team's tests use all of that on
    // plain (release) builds, so it stays on for now.
    // TO RELEASE: set SteamEdition.ThisBranch to true for that build (R1226: both are false by themselves then) and build without
    // Development Build (that one is a test build whatever they say).
    // InEveryBuild closes NetworkRuntime.TestRulesInEveryBuild (one against one, bots in public rooms, F9) with it,
    // and turns the desertion penalty on, which the team's builds go without (R1224, NetworkRuntime). R1201: the
    // bots of a room a player made play on without it; the bot code's launch options (-bot..., botplay_args.txt) go with it. Still to
    // take out of a released build by hand: Docs/Project/SECURITY.md 4.
    // R1197: 폰 러쉬 추가판 (GameModes.PlusOffered) leaves the lobby as soon as either is false, and random matching's fixes go
    // off (TeamBuild below) unless MatchFixes.Shipped is true (Core/MatchFixes.cs) - set that one for the first version players get.
    public static class TestSwitch
    {
        public const bool InEveryBuild = !SteamEdition.ThisBranch;
        // What a test build writes down alone (Docs/Network/PLAY_LOGS.md, PLAY_RECORDS.md): false leaves the play-log share, its
        // settings page, the movement records (PawnRushPlayRecord, SwordFightPlayRecord), [PRLOG] and the section CSVs out of a
        // build that keeps the other test rules (the Steam review's).
        public const bool Logs = !SteamEdition.ThisBranch;

        // Whether this build may: a development build (and the Editor) always.
        public static bool Allowed(bool developmentBuild) => InEveryBuild || developmentBuild;

        // R1197: a build that stays with the team - a development build, or a plain one with both switches on. Only such a build
        // offers what is not shipped (폰 러쉬 추가판; the user 12-27: "기본판으로 출시를 할 거고") and plays with what nobody has
        // seen over Steam yet (MatchFixes). One with either off has neither (Steam's review needs no InEveryBuild for its bots
        // since R1201). The build tag says which it is (NetworkRuntime.BuildTag): builds that do not know the same modes never meet.
        public static bool TeamBuild(bool developmentBuild) => developmentBuild || (InEveryBuild && Logs);
    }
}
