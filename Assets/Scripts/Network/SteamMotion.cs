using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    public sealed class SteamMotion : IDisposable
    {
        const int Channel = 31;
        const float SnapshotInterval = .05f;
        readonly SteamSession session;
        readonly IntPtr[] incoming = new IntPtr[32];
        readonly Dictionary<ulong, MoveInput> inputs = new Dictionary<ulong, MoveInput>();
        readonly Dictionary<ulong, float> lastInput = new Dictionary<ulong, float>();
        readonly Dictionary<ulong, byte> consumedJumps = new Dictionary<ulong, byte>();
        // After a host change: players whose press count this new host has not
        // seen yet. Their next input sets the count instead of firing a jump.
        readonly HashSet<ulong> jumpBaseline = new HashSet<ulong>();
        readonly List<MoveInput> unacknowledged = new List<MoveInput>();
        readonly HashSet<ulong> connected = new HashSet<ulong>();
        readonly BotDirector bots = new BotDirector();
        readonly Callback<SteamNetworkingMessagesSessionRequest_t> requests;
        readonly Callback<SteamNetworkingMessagesSessionFailed_t> failures;
        public readonly Dictionary<ulong, PawnState> States = new Dictionary<ulong, PawnState>();
        readonly ResponseTimer response = new ResponseTimer();
        struct Packet { public ulong Peer; public byte[] Bytes; }
        readonly LinkSimulator<Packet> delayedOut = new LinkSimulator<Packet>();
        readonly LinkSimulator<Packet> delayedIn = new LinkSimulator<Packet>();
        // R297: reused instead of made every frame or for every packet. A message is read into one array of its
        // length, so the delay queues keep copies.
        readonly PacketPool received = new PacketPool(MotionProtocol.MaxBytes);
        readonly List<ulong> ids = new List<ulong>();
        readonly List<PawnState> outgoing = new List<PawnState>(), arriving = new List<PawnState>();
        readonly Action<Packet> handleLate, transmitLate;
        public string ConnectionStatus { get; private set; } = "";
        // R683: what the screen says while Steam opens a new session with a player whose session failed, and who that
        // is: their next packet on this stream takes the line away again (it used to stay until the room changed).
        const string Reconnecting = "Steam P2P 연결이 끊겨 다시 연결하는 중입니다.";
        ulong reconnectingWith;
        // Client only: how long the host has been silent, in player terms.
        public LinkHealth Health { get; private set; }
        public float Silence { get; private set; }
        // R295: the match is loading behind the loading screen. A host whose match
        // scene runs its own simulation stops sending this stream once that scene is
        // up, so a PC still loading would take it for a silent host, hand the role
        // on and leave the match: while loading, the silence is not counted.
        public bool Loading { get; set; }
        // Steam's own transport ping: to the host on a client, the worst peer on the host.
        public int PingMs { get; private set; } = -1;
        // R306: of those sessions, how many go through Steam's relays and how many straight (shown, nothing else).
        public int RelayedPeers { get; private set; }
        public int DirectPeers { get; private set; }
        public double ResponseMs => response.Milliseconds;
        uint sequence, tick, lastSnapshot;
        float accumulator, lastReceive, nextSnapshot, nextPingPoll;
        byte jumps;
        bool jumpQueued, listed;
        // R525: whether a snapshot from this host ever came (for the log), and whether this silence is logged already.
        bool heardHost, lostNoted;
        // R644: whether the match had started when this stream last looked.
        bool wasStarted;

        // Development only: extra delay and loss on this machine's packets.
        public LinkProfile Simulation
        {
            get => delayedOut.Profile;
            set { delayedOut.Profile = delayedIn.Profile = value; }
        }

        // One line for the HUDs.
        public string QualityLine
        {
            get
            {
                // R750: shown as it is built, so each part goes through the string table here.
                if (session.Match == 0) return Simulation.Active ? Loc.F("지연 시뮬 {0}", Simulation) : "";
                string ping = PingMs < 0 ? "—" : PingMs + "ms";
                string route = RelayedPeers + DirectPeers == 0 ? ""
                             : session.IsHost ? ", " + Loc.F("직접 {0}, 릴레이 {1}", DirectPeers, RelayedPeers)
                             : RelayedPeers > 0 ? ", " + Loc.T("릴레이") : ", " + Loc.T("직접");
                string line = session.IsHost ? (SteamEdition.TellsHost ? Loc.F("물리 담당, 최대 핑 {0}", ping) : Loc.F("최대 핑 {0}", ping)) + route
                            : Loc.F("핑 {0}, 응답 {1}", ping, ResponseMs < 0 ? "—" : Math.Round(ResponseMs) + "ms") + route;
                return Simulation.Active ? line + ", " + Loc.F("지연 시뮬 {0}", Simulation) : line;
            }
        }
        public SteamMotion(SteamSession session)
        {
            this.session = session;
            handleLate = m => Handle(m.Peer, m.Bytes);
            transmitLate = m => Transmit(m.Peer, m.Bytes);
            session.SessionChanged += Reset;
            session.HostChanged += OnHostChanged;
            requests = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(c =>
            {
                ulong id = c.m_identityRemote.GetSteamID64();
                if (session.IsPeer(id)) SteamPeer.Accept(session, ref c.m_identityRemote);
            });
            failures = Callback<SteamNetworkingMessagesSessionFailed_t>.Create(c =>
            {
                ulong peer = c.m_info.m_identityRemote.GetSteamID64();
                // R683: the next send to that player starts a new session (SteamSend), so there is nothing for the
                // player to do ("취소 후 다시 시도하세요" was the only way out before). A player who has left the room
                // is not sent to again: their session ending is no news for the screen.
                bool inRoom = session.IsPeer(peer);
                if (inRoom) { ConnectionStatus = Loc.T(Reconnecting); reconnectingWith = peer; }
                // R525: and why, for Player.log (Steam's end reason and its own words). R683: and which of the two it was.
                Debug.LogWarning($"[ChessFight] Steam P2P 연결 실패: {PlayerLog.Who(peer, session.Name(peer), true)} · 이유 {c.m_info.m_eEndReason} {c.m_info.m_szEndDebug}" +
                                 (inRoom ? " · 같은 방 → 다시 연결함" : " · 방에 없는 사람(나간 뒤 정리)"));
            });
        }
        ulong roundRoom;
        int seenRound;
        // R1134: on a waiting room's host: who is still on the last match's result or only just back, its lobby loading.
        readonly ReturnGrace returning = new ReturnGrace();
        public void Update(float x, float z, bool jump)
        {
            if (session.Match == 0) return;
            float now = Time.realtimeSinceStartup;
            Receive();
            delayedIn.Release(now, handleLate);
            delayedOut.Release(now, transmitLate);
            if (session.Match == 0) return;
            // R644 (user 11-14, the team's test of the R640 build: "게임 시작 시 잠깐 나가졌다가 접속되는 현상" - every PC
            // but the host's, every time, and back in only through "진행 중인 경기로 돌아가기"): the silence is counted
            // afresh from the start of the match. A waiting room this PC has not heard for LostAfter is no reason to
            // leave (R525), but the frame the match started in found that old silence with `Started` already true
            // and `Loading` not yet (the scene load begins later in the same frame), and left the match on the spot.
            // (Why they had not heard it: see OnHostChanged, the host's snapshot numbers.)
            bool started = session.Started;
            if (started && !wasStarted) { listed = false; Health = LinkHealth.Ok; Silence = 0; lostNoted = false; }
            wasStarted = started;
            // R1048: a room opened again after its match (SteamSession.Again.cs) is a new waiting room: who was heard in it
            // before the match says nothing now. A player whose result is not up yet (this stream runs in the result's
            // scenes, not in the match's) would otherwise have its seat given up for a silence that began when the match did.
            int round = session.RoomRound;
            if (session.Match != roundRoom || round != seenRound)
            {
                if (session.Match == roundRoom) { lastInput.Clear(); heardHost = lostNoted = false; }
                roundRoom = session.Match; seenRound = round;
            }
            UpdateHealth(now);
            // The session replaces a host that stays silent (HOST.md). R644: a waiting room's too, after
            // SteamSession.WaitingSilence - but only a host this PC has heard at least once. A link that never
            // came up says nothing about the host, and two PCs that cannot reach each other would otherwise take
            // the waiting room from one another in turns.
            session.ReportHostSilence(started || heardHost ? Silence : 0);
            // While the host is silent nothing the player does can be confirmed,
            // so the pawn holds still instead of running on unseen.
            if (Health >= LinkHealth.Frozen) { x = z = 0; jump = false; }
            jumpQueued |= jump;
            // The keys copied out first, as some are removed: into a reused list (R297), not a new array every frame.
            ids.Clear();
            foreach (ulong id in States.Keys) ids.Add(id);
            foreach (ulong id in ids)
                if (!session.Roster.ContainsKey(id)) { States.Remove(id); inputs.Remove(id); lastInput.Remove(id); consumedJumps.Remove(id); bots.Forget(id); Close(id); }
            if (session.IsHost)
                foreach (var p in session.Roster) if (!States.ContainsKey(p.Key)) States[p.Key] = p.Value;
            accumulator = Math.Min(accumulator + Time.unscaledDeltaTime, PawnMotor.Step * 4);
            while (accumulator >= PawnMotor.Step)
            {
                accumulator -= PawnMotor.Step;
                if (jumpQueued) jumps++;
                var input = new MoveInput { Sequence = ++sequence, X = x, Z = z, Jump = jumpQueued, Jumps = jumps }; jumpQueued = false;
                if (session.Roster.ContainsKey(session.Self))
                {
                    if (session.IsHost) { inputs[session.Self] = input; lastInput[session.Self] = Time.realtimeSinceStartup; }
                    else
                    {
                        Send(session.Host, MotionProtocol.Input(session.Match, input));
                        response.Sent(input.Sequence, now);
                        if (States.TryGetValue(session.Self, out var me)) States[session.Self] = PawnMotor.Advance(me, input, PawnMotor.Step);
                        unacknowledged.Add(input);
                        if (unacknowledged.Count > 120) unacknowledged.RemoveAt(0);
                    }
                }
                if (session.IsHost)
                {
                    tick++;
                    // Copied out as well: the loop sets values, which a dictionary may count as a change to the walk.
                    ids.Clear();
                    foreach (ulong id in States.Keys) ids.Add(id);
                    foreach (ulong id in ids)
                    {
                        // A bot has no network input; the host is its only source.
                        if (BotIdentity.IsBot(id))
                        { States[id] = PawnMotor.Advance(States[id], bots.Think(id, States[id], now), PawnMotor.Step); continue; }
                        inputs.TryGetValue(id, out var current);
                        consumedJumps.TryGetValue(id, out byte consumed);
                        // The press count arrives in every packet, so a press survives
                        // the loss of the packet it was first sent in.
                        current.Jump = MotionProtocol.TakeJump(current.Jumps, ref consumed);
                        consumedJumps[id] = consumed;
                        if (!lastInput.TryGetValue(id, out float time) || now - time > .25f)
                        { current.X = current.Z = 0; current.Jump = false; }
                        States[id] = PawnMotor.Advance(States[id], current, PawnMotor.Step);
                    }
                }
            }
            // R644: a waiting room's host tells the session how long each seated player it has heard has been
            // silent (clients send an input every step, moving or not): one silent for SteamSession.PeerLostAfter
            // gives up its seat - a PC that lost power stays in Steam's room for a long while. Players this host has
            // never heard are left alone (their link may still be coming up). R1134: and one on its way back from the last
            // match's result, its lobby loading, has longer (ReturnGrace).
            if (session.IsHost && !started)
            {
                if (round != 0)
                    foreach (ulong id in session.Roster.Keys) returning.Note(id, session.InRoomNow(id), now);
                foreach (var heard in lastInput)
                    if (heard.Key != session.Self) session.ReportPeerSilence(heard.Key, returning.Silence(heard.Key, now - heard.Value, now));
            }
            if (session.IsHost && now >= nextSnapshot)
            {
                // On a schedule, not "50 ms since the last send": that drifted to
                // the next frame every time, so a host at 60 fps really sent about
                // 17 snapshots a second, unevenly. After a hitch it restarts
                // instead of bursting to catch up.
                nextSnapshot += SnapshotInterval;
                if (nextSnapshot <= now) nextSnapshot = now + SnapshotInterval;
                outgoing.Clear();
                foreach (var state in States.Values) outgoing.Add(state);
                byte[] bytes = MotionProtocol.Snapshot(session.Match, tick, outgoing);
                foreach (ulong id in session.Roster.Keys) Send(id, bytes);
            }
            if (Health == LinkHealth.Lost)
            {
                // R525 (user 11-09 build test: players thrown out of the waiting room "at 10 seconds", over and over, with no
                // message): this stream only carries the waiting room's walk-around. A waiting room it cannot hear is no
                // reason to leave: the room itself says whether its host is still there (SteamSession: a host gone or closed
                // ends it with a message). It used to Cancel here, silently - and a party member's Cancel writes "cancel",
                // which calls the whole party's search off. Now a waiting room only notes it; a started match that runs on
                // this stream (a scene without its own simulation) still leaves, with its reason in Player.log.
                if (session.Started)
                {
                    session.Cancel($"물리 담당 PC의 움직임이 {LinkMonitor.LostAfter:0}초 동안 오지 않아 경기에서 나감" + (heardHost ? "" : "(이 PC에게서 한 번도 받지 못함)"));
                    ConnectionStatus = SteamEdition.TellsHost ? Loc.T("물리 담당 PC의 응답이 끊겨 파티로 돌아왔습니다.") : Loc.T("연결이 끊겨 파티로 돌아왔습니다.");
                    return;
                }
                if (!lostNoted)
                {
                    lostNoted = true;
                    Debug.Log($"[ChessFight] 대기실: 물리 담당 {session.LogName(session.Host)} 님의 움직임이 {LinkMonitor.LostAfter:0}초 동안 오지 않음" +
                              (heardHost ? "" : "(한 번도 받지 못함: Steam P2P 연결을 확인)") + " · 대기실에 그대로 있음");
                }
            }
            else lostNoted = false;
            if (now >= nextPingPoll) { nextPingPoll = now + 1; PingMs = PollPing(); }
        }

        void UpdateHealth(float now)
        {
            if (session.IsHost || Loading || !session.Roster.ContainsKey(session.Self)) { Health = LinkHealth.Ok; Silence = 0; listed = false; return; }
            // Admission can take seconds; the host only starts sending once we are
            // on its roster, so the silence clock starts there too.
            if (!listed) { listed = true; lastReceive = now; }
            Silence = now - lastReceive;
            var previous = Health;
            Health = LinkMonitor.Classify(Silence);
            if (!SteamEdition.TellsHost && Health != LinkHealth.Ok)
                // R1226 (44): the same warnings as below, without which PC it is.
                ConnectionStatus = Health == LinkHealth.Unstable ? Loc.T("연결이 불안정합니다...")
                    : session.Started
                    ? Loc.F("연결이 끊겨 멈췄습니다. 다시 잇는 중... ({0}초 안에 안 되면 파티로 돌아갑니다)", Math.Max(0, Math.Ceiling(LinkMonitor.LostAfter - Silence)))
                    : Loc.T("연결을 기다리는 중");
            else if (Health == LinkHealth.Unstable) ConnectionStatus = Loc.T("물리 담당 PC와의 연결이 불안정합니다...");
            else if (Health >= LinkHealth.Frozen)
                // A started match hands the host role on after a few seconds (HOST.md);
                // the return to the party is only the last resort. A waiting room waits (R525).
                ConnectionStatus = session.Started
                    ? Loc.F("물리 담당 PC가 응답하지 않아 멈췄습니다. 다음 PC로 넘기는 중... ({0}초 안에 안 되면 파티로 복귀)", Math.Max(0, Math.Ceiling(LinkMonitor.LostAfter - Silence)))
                    : Loc.T("물리 담당 PC의 신호를 기다리는 중");
            else if (previous != LinkHealth.Ok) ConnectionStatus = Loc.T("Steam으로 연결됨");
        }

        int PollPing()
        {
            int worst = -1, relayed = 0, direct = 0;
            foreach (ulong id in connected)
            {
                if (!session.IsHost && id != session.Host) continue;
                // R306: the connection's route as well, which this used to throw away (SteamRoute; display only).
                if (!SteamRoute.Read(id, out bool viaRelay, out int ping)) continue;
                if (viaRelay) relayed++;
                else direct++;
                if (ping > worst) worst = ping;
            }
            RelayedPeers = relayed;
            DirectPeers = direct;
            return worst;
        }

        void Send(ulong id, byte[] bytes)
        {
            // Bots have no Steam identity, so they are never a send target.
            if (id == 0 || id == session.Self || BotIdentity.IsBot(id)) return;
            if (Simulation.Active) delayedOut.Push(new Packet { Peer = id, Bytes = (byte[])bytes.Clone() }, Time.realtimeSinceStartup);
            else Transmit(id, bytes);
        }
        void Transmit(ulong id, byte[] bytes)
        {
            if (session.Match == 0) return;
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                var result = SteamPeer.Send(session, id, handle.AddrOfPinnedObject(), bytes.Length, SteamSend.Unreliable, Channel);
                if (result != EResult.k_EResultOK) ConnectionStatus = Loc.F("Steam 전송 오류: {0}", result);
                connected.Add(id);
            }
            finally { handle.Free(); }
        }
        void Receive()
        {
            // Everything that arrived, not one buffer's worth: twelve players send
            // 330 inputs a second, so a host below about ten frames a second would
            // otherwise fall further behind every frame and its lag would grow.
            for (int round = 0; round < 8; round++)
            {
                int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, incoming, incoming.Length);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var message = SteamNetworkingMessage_t.FromIntPtr(incoming[i]);
                        ulong sender = message.m_identityPeer.GetSteamID64();
                        if (BotIdentity.IsBot(sender) || !session.IsPeer(sender) ||
                            message.m_cbSize <= 0 || message.m_cbSize > MotionProtocol.MaxBytes) continue;
                        var bytes = received.Get(message.m_cbSize); Marshal.Copy(message.m_pData, bytes, 0, bytes.Length);
                        if (Simulation.Active) delayedIn.Push(new Packet { Peer = sender, Bytes = (byte[])bytes.Clone() }, Time.realtimeSinceStartup);
                        else Handle(sender, bytes);
                    }
                    // One message that throws must not cost the others, nor leave them unreleased (R297).
                    catch (Exception e) { ReceiveErrors.Log(Channel, e); }
                    finally { SteamNetworkingMessage_t.Release(incoming[i]); incoming[i] = IntPtr.Zero; }
                }
                if (count < incoming.Length) break;
            }
        }
        void Handle(ulong sender, byte[] bytes)
        {
            if (!session.IsPeer(sender)) return;
            // R683: the player whose session had failed is heard again.
            if (sender == reconnectingWith)
            {
                reconnectingWith = 0;
                if (ConnectionStatus == Loc.T(Reconnecting)) ConnectionStatus = Loc.T("Steam으로 연결됨");
            }
            float now = Time.realtimeSinceStartup;
            if (session.IsHost)
            {
                if (!session.Roster.ContainsKey(sender) || !MotionProtocol.ReadInput(bytes, session.Match, out var input)) return;
                if (inputs.TryGetValue(sender, out var previous) && !MotionProtocol.Newer(input.Sequence, previous.Sequence)) return;
                // A client keeps counting its jump presses across a host change;
                // the new host starts from that count instead of jumping for it.
                if (jumpBaseline.Remove(sender)) consumedJumps[sender] = input.Jumps;
                inputs[sender] = input; lastInput[sender] = now;
            }
            else if (sender == session.Host && MotionProtocol.ReadSnapshot(bytes, session.Match, out uint receivedTick, arriving) && MotionProtocol.Newer(receivedTick, lastSnapshot))
            {
                lastSnapshot = receivedTick; lastReceive = now; heardHost = true;
                if (Health != LinkHealth.Ok || ConnectionStatus == "") ConnectionStatus = Loc.T("Steam으로 연결됨");
                Health = LinkHealth.Ok;
                foreach (var pawn in arriving)
                {
                    if (!session.Roster.ContainsKey(pawn.Id)) continue;
                    var state = pawn;
                    if (pawn.Id == session.Self)
                    {
                        response.Acknowledged(pawn.Ack, now);
                        // The inputs the host has taken go (not RemoveAll with a lambda: a new closure every snapshot, R297).
                        int kept = 0;
                        for (int k = 0; k < unacknowledged.Count; k++)
                            if (MotionProtocol.Newer(unacknowledged[k].Sequence, pawn.Ack)) unacknowledged[kept++] = unacknowledged[k];
                        unacknowledged.RemoveRange(kept, unacknowledged.Count - kept);
                        foreach (var input in unacknowledged) state = PawnMotor.Advance(state, input, PawnMotor.Step);
                    }
                    States[pawn.Id] = state;
                }
            }
        }
        void Close(ulong id)
        {
            if (!connected.Remove(id)) return;
            var identity = new SteamNetworkingIdentity(); identity.SetSteamID64(id);
            SteamNetworkingMessages.CloseSessionWithUser(ref identity);
        }
        // R295: a host change ends only this stream with the old host. The Steam
        // session with them also carries the voice (channel 40) and the match
        // scenes' streams, and the old host is usually still in the match:
        // closing the whole session cut their voice.
        void CloseChannel(ulong id)
        {
            if (!connected.Remove(id)) return;
            var identity = new SteamNetworkingIdentity(); identity.SetSteamID64(id);
            SteamNetworkingMessages.CloseChannelWithUser(ref identity, Channel);
        }
        void Reset()
        {
            foreach (ulong id in connected.ToArray()) Close(id);
            States.Clear(); inputs.Clear(); lastInput.Clear(); consumedJumps.Clear(); jumpBaseline.Clear(); unacknowledged.Clear(); bots.Clear();
            delayedOut.Clear(); delayedIn.Clear(); response.Clear(); returning.Clear();
            // R1134: what this PC sends keeps its numbers (its inputs, its snapshots). They began at 1 again here, and a room a
            // player made is come back to under the same number (R1048): the room's host had gone on taking a player's inputs
            // while that one looked at the result, turned the new ones away as old ones, and 3 s later gave the seat away -
            // whoever came back a few seconds after the host was put out of the room.
            accumulator = 0; nextSnapshot = 0; lastSnapshot = 0; jumps = 0; jumpQueued = listed = heardHost = lostNoted = wasStarted = false;
            lastReceive = Time.realtimeSinceStartup; ConnectionStatus = ""; Health = LinkHealth.Ok; Silence = 0; PingMs = -1;
            reconnectingWith = 0;
        }

        // The host role moved within the match (Docs/Network/HOST.md). Every pawn
        // stays where the last snapshot put it; only who simulates and who
        // listens changes, so nobody is respawned.
        void OnHostChanged(ulong previous, ulong next)
        {
            float now = Time.realtimeSinceStartup;
            CloseChannel(previous);
            inputs.Clear(); lastInput.Clear(); jumpBaseline.Clear(); unacknowledged.Clear(); bots.Clear();
            delayedIn.Clear(); response.Clear(); returning.Clear();
            accumulator = 0; nextSnapshot = 0;
            listed = false; lastReceive = now; Health = LinkHealth.Ok; Silence = 0; PingMs = -1;
            heardHost = lostNoted = false;
            if (session.IsHost)
            {
                // Continue from the newest state this PC was shown. The tick keeps
                // counting from there, so clients still see newer snapshots.
                // R644: and never back below this PC's own last number. A waiting room whose handover did not
                // take (the room went to the next PC and came straight back: SteamSession.HandOffWaiting) made its
                // host a host again with nothing received in between, so it numbered its snapshots from 0 - and
                // every other PC, which had seen no change of host and still held the old high number, dropped them
                // all as old ones. They sat in the waiting room without hearing its host, and left at the start.
                tick = Math.Max(tick, lastSnapshot);
                consumedJumps.Clear();
                consumedJumps[session.Self] = jumps;
                foreach (ulong id in session.Roster.Keys) if (id != session.Self && !BotIdentity.IsBot(id)) jumpBaseline.Add(id);
                ConnectionStatus = SteamEdition.TellsHost ? Loc.T("이 PC가 물리 계산을 맡았습니다.") : "";
            }
            else
            {
                consumedJumps.Clear();
                lastSnapshot = 0;
                ConnectionStatus = SteamEdition.TellsHost ? Loc.T("물리 담당 PC가 바뀌었습니다.") : "";
            }
        }

        public void Dispose()
        { session.SessionChanged -= Reset; session.HostChanged -= OnHostChanged; Reset(); requests.Dispose(); failures.Dispose(); }
    }
}
