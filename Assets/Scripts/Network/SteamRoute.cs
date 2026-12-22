using System;
using Steamworks;

namespace ChessFight.Network
{
    /// <summary>
    /// R306 [0] (HOST_AUTHORITY §5): how this PC's Steam session with a player goes - straight between the two PCs, or
    /// through Valve's relays (SteamNetConnectionInfo_t's Relayed flag) - and Steam's ping on it, for the metrics box only.
    /// Nothing here changes how Steam connects: whether a direct route may be tried is each player's own Steam setting
    /// (Settings, In Game, Steam Networking), and a direct route shows each side the other's IP address.
    /// </summary>
    public static class SteamRoute
    {
        /// <summary>False while there is no connected session with that player.</summary>
        public static bool Read(ulong id, out bool relayed, out int pingMs)
        {
            relayed = false;
            pingMs = -1;
            if (id == 0) return false;
            var remote = new SteamNetworkingIdentity();
            remote.SetSteamID64(id);
            var state = SteamNetworkingMessages.GetSessionConnectionInfo(ref remote, out SteamNetConnectionInfo_t info, out SteamNetConnectionRealTimeStatus_t status);
            if (state != ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected) return false;
            relayed = (info.m_nFlags & Constants.k_nSteamNetworkConnectionInfoFlags_Relayed) != 0;
            pingMs = status.m_nPing;
            return true;
        }

        /// <summary>R1054: Steam's numbers on the session with that player for the host's FastSnapshotGuard - ping, the
        /// unreliable bytes waiting, how long a message queued now would wait, and the share of this PC's packets that player
        /// got (its Steam's report). False while there is no connected session.</summary>
        public static bool Load(ulong id, out LinkLoad load)
        {
            load = new LinkLoad { Id = id, PingMs = -1, QueuedBytes = 0, QueueMs = -1, Delivered = -1f, Lost = -1f };
            if (id == 0) return false;
            var remote = new SteamNetworkingIdentity();
            remote.SetSteamID64(id);
            var state = SteamNetworkingMessages.GetSessionConnectionInfo(ref remote, out SteamNetConnectionInfo_t _, out SteamNetConnectionRealTimeStatus_t status);
            if (state != ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected) return false;
            long queueUs = (long)status.m_usecQueueTime;
            load.PingMs = status.m_nPing;
            load.QueuedBytes = Math.Max(0, status.m_cbPendingUnreliable);
            load.QueueMs = queueUs >= 0 ? (int)Math.Min(int.MaxValue, queueUs / 1000) : -1;
            load.Delivered = status.m_flConnectionQualityRemote;
            return true;
        }

        /// <summary>R521: the routes as numbers for the metrics box: on a client its route to the host; on the host how many
        /// players go straight and how many through relays (bots and itself not counted), and the worst ping. It asks Steam
        /// once a player: read it once a second, not every frame.</summary>
        public static RouteSummary Summary(SteamSession session)
        {
            var route = RouteSummary.None;
            if (session == null || session.Match == 0) return route;
            if (!session.IsHost)
            {
                if (Read(session.Host, out bool relayed, out int ping))
                {
                    if (relayed) route.Relayed = 1;
                    else route.Direct = 1;
                    route.PingMs = ping;
                }
                return route;
            }
            foreach (ulong id in session.Roster.Keys)
            {
                if (id == session.Self || BotIdentity.IsBot(id) || !Read(id, out bool viaRelay, out int ms)) continue;
                if (viaRelay) route.Relayed++;
                else route.Direct++;
                if (ms > route.PingMs) route.PingMs = ms;
            }
            return route;
        }

        /// <summary>The metrics box's line for <paramref name="route"/> (<see cref="Summary"/>): on a client its route to the
        /// host, on the host how many players go straight and how many through relays, and the worst ping. Empty outside a
        /// match.</summary>
        public static string Line(SteamSession session, RouteSummary route)
        {
            if (session == null || session.Match == 0) return "";
            if (!session.IsHost)
                return route.Known ? (route.Relayed > 0 ? Loc.F("릴레이 · Steam 핑 {0} ms", route.PingMs) : Loc.F("직접 · Steam 핑 {0} ms", route.PingMs)) : Loc.T("물리 담당 PC와 연결 정보 없음");
            return route.Known ? Loc.F("직접 {0}명 · 릴레이 {1}명 · Steam 핑 최대 {2} ms", route.Direct, route.Relayed, route.PingMs) : Loc.T("참가자와 연결 정보 없음");
        }
    }

    /// <summary>
    /// R683 (the 11-15 build test): the send flags of every stream this game puts on Steam's P2P messages. A session
    /// that fails - the other PC was not taking it yet, a relay hiccup ("Timed out attempting to negotiate rendezvous")
    /// - stays failed: without AutoRestartBrokenSession every later send to that player returns NoConnection until the
    /// session is closed by hand, and nothing closed it. Two players' sessions with the host failed once while the
    /// match was loading and stayed dead, so the match threw them out after twelve silent seconds; going back in (a
    /// new session) connected at once. With the flag the next send starts a new session, and these streams send many
    /// times a second. Reliable messages a broken session had not delivered are lost, as they were before.
    /// </summary>
    public static class SteamSend
    {
        public const int Unreliable = Constants.k_nSteamNetworkingSend_Unreliable | Constants.k_nSteamNetworkingSend_NoNagle
                                      | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
        public const int Reliable = Constants.k_nSteamNetworkingSend_Reliable | Constants.k_nSteamNetworkingSend_NoNagle
                                    | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
        /// <summary>R1134: an unreliable message with another to the same player right behind it: Steam holds it for that one
        /// (at most its Nagle time, 5 ms) and puts both in one packet. The last one goes with NoNagle, which sends them all -
        /// a packet's own bytes (some 60 to 80 of headers, relay and encryption) once instead of each time.</summary>
        public const int Held = Constants.k_nSteamNetworkingSend_Unreliable | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
        public static int Flags(bool reliable) => reliable ? Reliable : Unreliable;
    }
}
