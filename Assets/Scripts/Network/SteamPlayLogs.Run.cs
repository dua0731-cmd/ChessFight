using System;
using UnityEngine;

namespace ChessFight.Network
{
    /// <summary>
    /// R1190: the part of the play logs every build has - the name of this run on a line near the top of its own Player.log, so
    /// that a log somebody hands over says which run and which build it is of. Nothing is sent from here: the share itself
    /// (SteamPlayLogs.cs) is left out of the build for Steam.
    /// </summary>
    public sealed partial class SteamPlayLogs
    {
        /// <summary>This run's session, written near the top of Player.log (<see cref="PlayLogFiles.Marker"/>).</summary>
        public static string Session { get; private set; } = "";

        /// <summary>R1054: this build's id on the marker line (PlayLogFiles.FindBuild) - Unity's buildGUID, as every build's
        /// Application.version is 0.1.0; the protocol where a player has none.</summary>
        public static string BuildId => !string.IsNullOrEmpty(Application.buildGUID) ? Application.buildGUID
            : SteamSession.Protocol.Substring(SteamSession.Protocol.LastIndexOf('.') + 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Mark()
        {
            Session = PlayLogFiles.NewSession(DateTime.Now, new System.Random());
            Debug.Log(PlayLogFiles.Marker + Session + " · " + Application.version + " · " + BuildId);
        }
    }
}
