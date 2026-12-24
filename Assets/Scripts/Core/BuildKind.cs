using System;

namespace ChessFight.Network
{
    // R1190 (Docs/Project/WORKPLAN_UI_BOTS_STEAM.md 4-2 and 4-3; the user 2026-12-22 on the play records and the log share:
    // "main에는 남기고 스팀 심사 빌드는 넣지 않을 것임"): whether this is the build that goes to Steam. One code base, no branch of its
    // own: the menu "Build Windows Steam review build" (NetworkSetup.BuildStore) compiles the player with StoreDefine.
    //   - What must not be in that build at all is left out by the compiler (#if !CHESSFIGHT_STORE): the play records and their
    //     secret, the play-log share and its settings page, the [PRLOG] lines, F9 in the lobby, the 순위 boards' Steam side.
    //   - What only has to be shut there asks Store: the free camera's key, the developers' skill tree, the section CSV, the
    //     test rules (NetworkRuntime.TestRules).
    //   - Every start argument the tests and the tuning read comes through TestArguments, which is empty there. A match's host
    //     could change the skills' numbers for everyone with some of them. A Core test keeps a new reader from going past it.
    // StoreBuildCheck reads the finished build for all of this. The editor and the two test builds never have the define, so
    // nothing changes in them. Core: no Unity, no Steam.
    public static class BuildKind
    {
        public const string StoreDefine = "CHESSFIGHT_STORE";

        // A property and not a const: what follows "if (BuildKind.Store)" would else be a warning about code never reached.
        public static bool Store
        {
            get
            {
#if CHESSFIGHT_STORE
                return true;
#else
                return false;
#endif
            }
        }

        // Whether this build has the 순위 boards (R743): the 순위 page, the matches counted for them, the Steam leaderboards. The
        // user 12-25: "스팀제출시 순위는 처음부터는 만들지 않을 거야", so the build for Steam has none, and counts no match as a
        // ranked one: the boards start empty when they open. 내 전적, 도전과제 and the penalty for leaving stay.
        // TO OPEN THEM THERE: true here, SteamLeaderboards and its lines in NetworkRuntime out of their #if, and its two names out of
        // StoreBuildCheck's list.
        public static bool Ranks => !Store;

        // The game's own Steam App ID, once the team has one; 0 until then. Only the build for Steam uses it (StoreLaunch: a
        // copy started outside Steam is started again through it). The test builds stay on Valve's test app
        // (SteamSession.DevAppId): only accounts that own the game's app can start it before its release.
        public static readonly uint StoreAppId = 0;

#if CHESSFIGHT_STORE
        static readonly string[] NoArguments = new string[0];
#endif

        // The words the game was started with, for everything but Steam's own (a lobby invite reads the real line,
        // SteamSession.Initialize): none in the build for Steam.
        public static string[] TestArguments
        {
            get
            {
#if CHESSFIGHT_STORE
                return NoArguments;
#else
                return Environment.GetCommandLineArgs();
#endif
            }
        }
    }
}
