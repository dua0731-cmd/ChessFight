using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    /// <summary>
    /// R306 [0] (HOST_AUTHORITY §5): how this PC's Steam session with a player goes - straight between the two PCs, or
    /// through Valve's relays (SteamNetConnectionInfo_t's Relayed flag) - and Steam's ping on it, for the metrics box and
    /// Player.log (SteamPeer.Note).
    /// Reading only: with whom a straight connection may be tried is SteamPeer's (below).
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
                return route.Known ? (route.Relayed > 0 ? Loc.F("릴레이, Steam 핑 {0} ms", route.PingMs) : Loc.F("직접, Steam 핑 {0} ms", route.PingMs)) : Loc.T("물리 담당 PC와 연결 정보 없음");
            return route.Known ? Loc.F("직접 {0}명, 릴레이 {1}명, Steam 핑 최대 {2} ms", route.Direct, route.Relayed, route.PingMs) : Loc.T("참가자와 연결 정보 없음");
        }
    }

    /// <summary>
    /// R1183 (user 12-25: "중계로 바꿔줘"): the one place this game sends a Steam P2P message from and takes a session in. A
    /// straight connection shows each side the other's IP address, enough to knock a home line over in the middle of a match.
    /// So with a stranger (not SteamSession.MayGoStraight) this PC offers none and the two meet on Valve's relays; a straight
    /// one needs the addresses of both, so one PC that keeps its own is enough. With the party and in a room of its own, each
    /// player's own Steam setting decides, as before (Settings, In Game, Steam Networking).
    ///
    /// Steam's messages have no such option for one player, only one for the whole game (P2P_Transport_ICE_Enable), which a
    /// connection reads as it is opened or accepted - inside these two calls, in the source Valve publishes
    /// (GameNetworkingSockets, CSteamNetworkConnectionP2P::CheckInitICE) - and then keeps. So it is set for the player each
    /// call is for. Between calls it says relays only while strangers are about (SteamSession.AmongStrangers), should Steam's
    /// own library read it a moment later than that source does.
    /// </summary>
    public static class SteamPeer
    {
        // What Steam was last told, by which session: another one (a new Play in the editor) starts over.
        static SteamSession teller;
        static bool straight, refused;
        static readonly IntPtr number = Marshal.AllocHGlobal(sizeof(int));

        public static EResult Send(SteamSession session, ulong id, IntPtr data, int size, int flags, int channel)
        {
            var remote = new SteamNetworkingIdentity();
            remote.SetSteamID64(id);
            Tell(session, session.MayGoStraight(id));
            var result = SteamNetworkingMessages.SendMessageToUser(ref remote, data, (uint)size, flags, channel);
            Tell(session, !session.AmongStrangers);
            Note(session, id);
            return result;
        }

        public static void Accept(SteamSession session, ref SteamNetworkingIdentity remote)
        {
            session.ReadKnown();
            Tell(session, session.MayGoStraight(remote.GetSteamID64()));
            SteamNetworkingMessages.AcceptSessionWithUser(ref remote);
            Tell(session, !session.AmongStrangers);
        }

        static void Tell(SteamSession session, bool mayGoStraight)
        {
            bool first = teller != session;
            if (!first && straight == mayGoStraight) return;
            if (first) { refused = false; ways.Clear(); }
            teller = session;
            straight = mayGoStraight;
            Marshal.WriteInt32(number, mayGoStraight ? Constants.k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Default
                                                     : Constants.k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Disable);
            bool done = SteamNetworkingUtils.SetConfigValue(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable,
                ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global, IntPtr.Zero,
                ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32, number);
            // Refused: the match goes on as it did before R1183, by each player's own Steam setting.
            if (done || refused) return;
            refused = true;
            Debug.LogWarning("[ChessFight] Steam 연결: 모르는 사람과 중계 서버로만 잇는 설정을 Steam이 받지 않음 · 각자의 Steam 설정대로 이어짐");
        }

        // Which way each player is met, for Player.log (the team tests with plain builds, which show it nowhere else): a line
        // as it is first known in a room or a yard and one when it changes. Looked at once a second, as something goes out.
        static readonly Dictionary<ulong, (ulong place, float next, bool told, bool relayed)> ways = new Dictionary<ulong, (ulong, float, bool, bool)>();
        static void Note(SteamSession session, ulong id)
        {
            float now = Time.realtimeSinceStartup;
            if (ways.TryGetValue(id, out var way) && now < way.next) return;
            ulong place = session.Match != 0 ? session.Match : session.Yard;
            way.told &= way.place == place;
            way.place = place;
            way.next = now + 1;
            if (SteamRoute.Read(id, out bool relayed, out int ping) && ping >= 0 && !(way.told && way.relayed == relayed))
            {
                way.told = true;
                way.relayed = relayed;
                Debug.Log($"[ChessFight] Steam 연결: {PlayerLog.Who(id, session.Name(id), true)} · {(relayed ? "중계 서버를 거침" : "직접 연결")} · 핑 {ping} ms" +
                          (session.MayGoStraight(id) ? "" : relayed ? " · 모르는 사람" : " · 모르는 사람인데 직접 (파티나 방 생성 방에서 이미 이어져 있던 사람이 아니면 확인 필요)"));
            }
            ways[id] = way;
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
