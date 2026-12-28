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
}
