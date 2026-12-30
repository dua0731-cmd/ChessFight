using System;
using ChessFight.Network;
using Steamworks;
using UnityEngine;

namespace ChessFight.Game
{
    // R1226: the Steam submission started from its exe closes and Steam starts it again, as an owned game with its overlay and the
    // right App ID (SteamEdition.ThroughSteam: the submission with the game's own App ID; never in the team's builds, in the Editor or
    // in a development build). Steam answers "stay" when it started the game itself.
    static class SteamRelaunch
    {
        // This copy is closing: it does not go online in the frames it has left (NetworkRuntime).
        public static bool Leaving { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Check()
        {
            Leaving = false;
            if (!SteamEdition.ThroughSteam || Application.isEditor || Debug.isDebugBuild) return;
            try { Leaving = SteamAPI.RestartAppIfNecessary(new AppId_t(SteamEdition.AppId)); }
            catch (Exception e) when (e is DllNotFoundException || e is BadImageFormatException || e is EntryPointNotFoundException)
            { Debug.LogException(e); }   // SteamSession.Initialize tells the player
            if (!Leaving) return;
            Debug.Log("[ChessFight] Steam을 거치지 않고 켜져서 닫고, Steam이 다시 켭니다.");
            Application.Quit();
        }
    }

    // R1232 (the user 12-30: "제출판만 일반 로그와 경고의 함수 이름을 끄고, 오류는 남깁니다"): the submission's Player.log has no function
    // names under its plain lines and warnings - under IL2CPP they were 70 % of the file. Errors, exceptions and asserts keep theirs:
    // a player's log has to say where one came from. The team's builds log as they always have.
    static class SubmissionLog
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Quiet()
        {
            if (!SteamEdition.On || Application.isEditor) return;   // (in the Editor it would stay as the project's setting)
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
        }
    }
}
