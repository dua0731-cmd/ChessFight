namespace ChessFight.Network
{
    // R1183 (user 12-24: "핵, 보안 문제를 점검해줘"): the one switch for everything only a test build may do. A released build with
    // it on let anybody start the game with -cc.*, -qr.*, -pawnStep or -funTest and, whenever its PC ran the physics, play
    // everyone's match by numbers of its own; F4 flew the camera over an online match. The team's tests use all of that on
    // plain (release) builds, so it stays on for now.
    // R1190: the build for Steam has both off by itself (NetworkSetup.BuildStore, BuildKind), so nobody has to remember it.
    // TO RELEASE ANY OTHER WAY: set both to false and build without Development Build (that one is a test build whatever they say).
    // InEveryBuild closes NetworkRuntime.TestRulesInEveryBuild (one against one, bots in public rooms, F9) with it. Still to
    // take out of a released build by hand: Docs/Project/SECURITY.md 4.
    public static class TestSwitch
    {
#if CHESSFIGHT_STORE
        public const bool InEveryBuild = false;
#else
        public const bool InEveryBuild = true;
#endif
        // What a test build writes down alone (Docs/Network/PLAY_LOGS.md, PLAY_RECORDS.md): false leaves the play-log share, its
        // settings page, the movement records (PawnRushPlayRecord, SwordFightPlayRecord), [PRLOG] and the section CSVs out of a
        // build that keeps the other test rules (the Steam review's).
#if CHESSFIGHT_STORE
        public const bool Logs = false;
#else
        public const bool Logs = true;
#endif

        // Whether this build may: a development build (and the Editor) always, the build for Steam never.
        public static bool Allowed(bool developmentBuild) => !BuildKind.Store && (InEveryBuild || developmentBuild);
    }
}
