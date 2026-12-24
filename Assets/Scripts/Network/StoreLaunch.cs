#if CHESSFIGHT_STORE && !UNITY_EDITOR
using System;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    /// <summary>
    /// R1190: a copy of the build for Steam that somebody starts by its exe is started again through Steam, and this one closes
    /// (Valve's SteamAPI_RestartAppIfNecessary). Without it such a copy has no App ID and SteamSession.EnsureAppId would put it
    /// on Valve's test app, where it meets nobody who started the game from their library. It needs the game's own App ID
    /// (BuildKind.StoreAppId) and does nothing until the code has one: a build tried out before then still runs from its folder.
    /// </summary>
    static class StoreLaunch
    {
        // Before the first scene, so before the session's Steam init (NetworkRuntime).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        static void Check()
        {
            if (BuildKind.StoreAppId == 0) return;
            bool leaving;
            try { leaving = SteamAPI.RestartAppIfNecessary(new AppId_t(BuildKind.StoreAppId)); }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
            {
                Debug.LogWarning("[ChessFight] Steam could not be asked whether it started this copy: " + ex.Message);
                return;
            }
            if (!leaving) return;
            Debug.Log("[ChessFight] Started outside Steam: closing, Steam starts the game again.");
            // The first scene may still come up for a moment: App ID 0 keeps this copy from reaching Steam as the test app.
            Environment.SetEnvironmentVariable("SteamAppId", "0");
            Application.Quit();
        }
    }
}
#endif
