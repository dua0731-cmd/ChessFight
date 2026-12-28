using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChessFight.Game;
using ChessFight.Network;
using Steamworks;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// R149: the Sword Fight prototype match from the lobby. The carrier of <see cref="LabNetLink"/> (the host-authoritative
    /// ragdolls and the piece skills online, as the Sword Fight skill test runs them since R121) over the lobby's own
    /// session (NetworkRuntime's: the room the lobby matched, its seats, its host election and hand-over). Unlike
    /// SteamRagdollLink it makes no session of its own and draws no test panel: the sides are the room's seats. It never
    /// initializes or shuts down Steam (NetworkRuntime owns it, HANDOFF rule 5). SteamSwordFightLink attaches it in the
    /// match scene instead of itself when the scene plays the prototype match.
    /// </summary>
    public sealed class SteamMatchLabLink : LabNetLink
    {
        const int Channel = 35;   // 31 SteamMotion, 32 the lab test rooms, 33 the old Sword Fight link, 34 Pawn Rush

        SteamSession session;
        Callback<SteamNetworkingMessagesSessionRequest_t> sessionRequests;
        readonly IntPtr[] incoming = new IntPtr[64];
        // Every message read into one reused array of its length (R297): LabNetLink copies what it keeps.
        readonly PacketPool received = new PacketPool(RagdollNetProtocol.MaxBytes);
        readonly HashSet<ulong> connected = new HashSet<ulong>();
        readonly Dictionary<ulong, LabSeat> roster = new Dictionary<ulong, LabSeat>();

        protected override bool RealMatch => true;
        // R1124: the bots' brains. R1201: in every build, as in Pawn Rush (SteamPawnRushLink.Bots.cs).
        protected override bool NetBotBrains => true;
        protected override bool NetOnline => session != null && session.Online;
        protected override bool NetActive => session != null && session.Started && session.Match != 0 && session.Roster.Count > 0;
        protected override bool NetIsHost => session.IsHost;
        protected override ulong NetSelf => session.Self;
        protected override ulong NetHost => session.Host;
        protected override ulong NetMatch => session.Match;
        protected override Dictionary<ulong, LabSeat> NetRoster => roster;
        protected override string NetName(ulong id) => session.Name(id);
        protected override string NetKind => "스팀";
        protected override string ReadRoute(out RouteSummary route)
        {
            route = SteamRoute.Summary(session);
            return SteamRoute.Line(session, route);
        }
        // R1054: the host's safety under 60 snapshots a second (FastSnapshotGuard) reads Steam's numbers per player.
        protected override bool ReadLinkLoad(ulong id, out LinkLoad load) => SteamRoute.Load(id, out load);
        // R1100: the performance line's ping - Steam's own on the session with the PC running the match.
        protected override int ReadPingMs() =>
            session != null && session.Match != 0 && SteamRoute.Read(session.Host, out _, out int ms) ? ms : -1;
        protected override double NetServerSeconds() => SteamUtils.GetServerRealTime();

        protected override void Awake()
        {
            session = NetworkRuntime.Instance != null ? NetworkRuntime.Instance.Session : null;
            record = MatchLineRecorder.Make(session, "소드 파이트");   // R1225
            base.Awake();
            if (session == null || !session.Online) return;
            session.HostChanged += OnHostChanged;
            sessionRequests = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(c =>
            {
                ulong id = c.m_identityRemote.GetSteamID64();
                if (session.IsPeer(id)) SteamPeer.Accept(session, ref c.m_identityRemote);
            });
        }

        protected override void OnDestroy()
        {
            record?.End("결과 전에 끝남");   // R1225
            // R736: the match going away before its result is this player's "나감" (SwordFightMatch writes the result).
            MatchRecords.Abandon();
            if (session != null) session.HostChanged -= OnHostChanged;
            sessionRequests?.Dispose();
            // Do not close the peer sessions: the lobby's motion transport shares them.
            base.OnDestroy();
            BotSeatPicks.Current = "";   // R1124 follow-up: the room's bot picks end with its match
        }

        protected override void NetTick()
        {
            // NetworkRuntime ticks the session; this only reads the room's seats.
            roster.Clear();
            if (session == null) return;
            // R1124 follow-up: the bots' play types and levels the room's manager picked (the settings window's bot page),
            // kept on every PC through the match, so whichever PC hosts the bots plays them (SwordHostBots reads it).
            if (session.Started && session.Match != 0)
            {
                string picks = session.RoomBotPicks;
                if (picks != BotSeatPicks.Current)
                {
                    BotSeatPicks.Current = picks;
                    if (BotSeatPicks.Any(picks)) Debug.Log("[ChessFight] 소드 파이트: 방이 고른 봇 성격 - " + BotSeatPicks.Describe(picks, true));
                }
            }
            foreach (var entry in session.Roster) roster[entry.Key] = new LabSeat { Team = entry.Value.Team, Slot = entry.Value.Slot };
            // R736: this player's match record, armed from the shared start with this player seated. R1025 (LOCKED,
            // HANDOFF §4 rule 16): the user's fixed Sword Fight is ranked as Classic was (the versions that never were are
            // gone from the lobby).
            if (session.Started && session.Match != 0 && NetStarted && session.Roster.ContainsKey(session.Self))
            {
                MatchRecords.Arm(session.Match, GameModes.SwordFight.Key, session.RankedMatch,   // R745: ranked or not
                                 session.PrivateRoom, session.RoomRound);                         // R1052: a room a player made's apart
                MatchRecords.Running(session.StartAt > 0 ? SteamUtils.GetServerRealTime() - session.StartAt : double.NaN);   // R1183
            }
        }

        // JY-sword-rework: the room's mode key (소드 파이트 or one of its versions), read once a match: the room's "mode" is
        // written when the room is made and never changes in it.
        ulong modeKeyFor;
        string modeKey;

        protected override string NetModeKey()
        {
            if (session == null || session.Match == 0) return null;
            if (modeKeyFor == session.Match) return modeKey;
            string key = session.MatchMode?.Key;
            // Kept only once the room has said a Sword Fight key (a room's data can read empty for a moment).
            if (GameModes.Sword(key)) { modeKeyFor = session.Match; modeKey = key; }
            return key;
        }

        protected override void NetHostSilence(float seconds) => session.ReportHostSilence(seconds);
        // R1052: on the host, each seated player it has heard and since when it has not (LabNetLink): the session hands the
        // match to nobody it stopped hearing (SteamSession.LivePeerLost) - on 12-09 a host that left handed it to a player
        // gone 8 s before.
        protected override void NetPeerSilence(ulong id, float seconds) => session.ReportPeerSilence(id, seconds);
        // R295: the room's shared start has passed, by Steam's server clock (whole seconds: at most one late).
        protected override bool NetStarted => session != null && session.StartAt > 0 && SteamUtils.GetServerRealTime() >= session.StartAt;
        // R533: the menu's own "경기 나가기" is the player's choice (a desertion in a public match under way); a leave
        // the link decides on (a silent host) is not.
        protected override void NetLeave(string why)
        {
            if (why == LeftByChoice) session.LeaveByChoice(); else session.Cancel(why);
        }
        protected override void NetMatchOver() => session.EndMatch();
        protected override bool NetBackToRoom => session != null && session.PrivateRoom;
        protected override void NetSawResult()
        {
            session.SawResult();
            record?.End("결과까지");   // R1225
        }

        // R1225: the match's line for Player.log (MatchLineRecorder), from the shared start to the result. It only listens.
        MatchLineRecorder record;
        // Asked once a frame: each reading of the shared start makes the room's text anew (as SteamPawnRushLink.SharedStart).
        bool recording;
        double arrivedMs;   // when Steam received the message being read, on this PC's clock
        protected override void NetLineSnapshot(uint tick, uint hostMs) { if (recording) record.Snapshot(tick, hostMs, arrivedMs); }
        protected override void NetLineStamp() { if (recording) record.Stamp(); }
        protected override void NetLineSecond(LineSecond second) { if (recording) record.Second(second); }
        protected override void NetLinePicture(double movedMs) { if (recording) record.Picture(movedMs); }
        protected override void Update()
        {
            recording = record != null && !record.Done && NetActive && NetStarted;
            base.Update();
            if (recording) record.Frame();
        }

        // R624: the pieces picked on the entrance screen, with the leftovers drawn (SwordPickDraft.Final).
        protected override Dictionary<ulong, PieceKind> NetSwordPicks() =>
            session != null && session.SwordPicking ? session.SwordPicksFinal() : null;
        protected override void DrawLobby() { }

        void OnHostChanged(ulong previous, ulong next) => HostChanged(previous, next);

        protected override void NetSend(ulong id, byte[] bytes)
        {
            if (session == null || id == 0 || id == session.Self || BotIdentity.IsBot(id)) return;
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                SteamPeer.Send(session, id, handle.AddrOfPinnedObject(), bytes.Length, SteamSend.Unreliable, Channel);
                connected.Add(id);
            }
            finally
            {
                handle.Free();
            }
        }

        protected override void NetReceive(Action<ulong, byte[]> deliver)
        {
            for (int round = 0; round < 8; round++)
            {
                int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, incoming, incoming.Length);
                double nowMs = Time.realtimeSinceStartupAsDouble * 1000d;   // R1225, with arrivedMs
                long nowUs = recording && count > 0 ? SteamNetworkingUtils.GetLocalTimestamp().m_SteamNetworkingMicroseconds : 0L;
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var packet = SteamNetworkingMessage_t.FromIntPtr(incoming[i]);
                        ulong sender = packet.m_identityPeer.GetSteamID64();
                        if (!session.IsPeer(sender) || packet.m_cbSize <= 0 || packet.m_cbSize > RagdollNetProtocol.MaxBytes) continue;
                        var bytes = received.Get(packet.m_cbSize);
                        Marshal.Copy(packet.m_pData, bytes, 0, bytes.Length);
                        long receivedUs = packet.m_usecTimeReceived.m_SteamNetworkingMicroseconds;
                        arrivedMs = nowMs - (receivedUs > 0L ? Math.Max(0L, nowUs - receivedUs) : 0L) / 1000d;
                        deliver(sender, bytes);
                    }
                    catch (Exception e)
                    {
                        // One message that throws must not cost the others, nor leave them unreleased (R297).
                        ReceiveErrors.Log(Channel, e);
                    }
                    finally
                    {
                        SteamNetworkingMessage_t.Release(incoming[i]);
                        incoming[i] = IntPtr.Zero;
                    }
                }
                if (count < incoming.Length) break;
            }
        }
    }
}
