using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    /// <summary>
    /// R1013: the play-log share on Steam (Docs/Network/PLAY_LOGS.md; the rules, messages and files are Core PlayLogShare).
    /// Test builds only: the runtime makes one while NetworkRuntime.TestRules and TestSwitch.Logs are on. A build sends its logs - this run's
    /// Player.log, the run before's and its Pawn Rush section CSVs - to every collector it shares a room with (its party,
    /// its match room, its practice yard); the editor sends nothing (its log is the editor's). A PC with
    /// <see cref="Collecting"/> on is a collector: its member data in every room it is in says so (<see cref="MemberKey"/>),
    /// it takes the pieces into <see cref="Folder"/>, a folder a player, and copies its own logs in beside them.
    /// </summary>
    public sealed class SteamPlayLogs : IDisposable
    {
        /// <summary>The member data a collector sets to "1" in each room it is in.</summary>
        public const string MemberKey = "cflog";
        const float LookEvery = 2f, MirrorEvery = 5f, ForgetAfter = 60f;
        // R1149: in a match (a match room, the yard) this PC's files are measured, and copied beside the others', this often. (A
        // game that dies takes with it what it wrote since they were last measured: its last seconds, the ones worth reading.)
        const float BusyFilesEvery = 5f, BusyMirrorEvery = 20f;

        /// <summary>This run's session, written near the top of Player.log (<see cref="PlayLogFiles.Marker"/>).</summary>
        public static string Session { get; private set; } = "";

        /// <summary>Where a collector keeps what it gets: with the game's other files on this PC (the Pawn Rush CSVs are
        /// there too), never in the build folder - the team zips that one and hands it on, and other players' logs carry
        /// their Steam IDs.</summary>
        public static string Folder => Path.Combine(Application.persistentDataPath, "PlayLogs");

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

        readonly SteamSession session;
        readonly bool sends;
        readonly Callback<SteamNetworkingMessagesSessionRequest_t> requests;
        readonly Dictionary<ulong, PlayLogSender> senders = new Dictionary<ulong, PlayLogSender>();
        // Players in a room with this PC and when they were last seen there: a collector takes pieces only from them.
        readonly Dictionary<ulong, float> roomSeen = new Dictionary<ulong, float>();
        // What this PC's member data says in each room it is in.
        readonly Dictionary<ulong, string> flagged = new Dictionary<ulong, string>();
        // "<sender>/<file>" this PC has written a line about (Handle).
        readonly HashSet<string> told = new HashSet<string>();
        readonly IntPtr[] incoming = new IntPtr[16];
        byte[] arrived = new byte[64 * 1024];
        List<PlayLogSource> sources = new List<PlayLogSource>();
        readonly PlayLogSource previous;
        // R1149: those files and their sizes are read on another thread (ReadFiles). On 12-22 there were 29 of them for three
        // collectors: looked at every 2 s and opened every 5 s on the game's own thread, they stopped a match for 0.1 - 0.3 s
        // each time.
        readonly string logPath, csvFolder, recordFolder;
        Task<List<PlayLogSource>> reading;
        HashSet<ulong> collectors = new HashSet<ulong>();
        PlayLogStore store;
        float nextLook, nextFiles, nextMirror;
        bool disposed;

        public bool Collecting { get; set; }
        PlayLogPace.Mode mode = PlayLogPace.Mode.Idle;
        public PlayLogPace.Mode Mode
        {
            get => mode;
            set
            {
                if (mode == value) return;
                mode = value;
                if (value == PlayLogPace.Mode.Idle) nextFiles = nextMirror = 0f;   // R1149: out of a match, what it wrote last at once
            }
        }

        public SteamPlayLogs(SteamSession session, bool sends)
        {
            this.session = session;
            this.sends = sends;
            logPath = Application.consoleLogPath;
            csvFolder = Path.Combine(Application.persistentDataPath, "PawnRush");
            recordFolder = Path.Combine(Application.persistentDataPath, PlayRecordFiles.FolderName);
            previous = sends ? Previous() : null;
            requests = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(c =>
            {
                // A sender that is not in a match with this PC (the party, the practice yard) opens a session of its own; so
                // does a collector answering after the game closed the session meanwhile (a match's end closes its sessions).
                if (disposed) return;
                ulong id = c.m_identityRemote.GetSteamID64();
                if (senders.ContainsKey(id) || (Collecting && InRoom(id, Time.realtimeSinceStartup)))
                    SteamPeer.Accept(session, ref c.m_identityRemote);
            });
            Debug.Log($"[ChessFight] 플레이 로그 공유 켬 (시험 빌드) · 이 PC의 로그 {(sends ? "보냄 · 같은 방에서 받기를 켠 모두에게" : "안 보냄 (에디터)")}");
        }

        public void Tick()
        {
            if (disposed || !session.Online) return;
            float now = Time.realtimeSinceStartup;
            Receive(now);
            if (now >= nextLook)
            {
                nextLook = now + LookEvery;
                Look(now);
            }
            if (sends) ReadFiles(now);
            if (sends)
                foreach (var pair in senders)
                {
                    byte[] message = pair.Value.Next(now, Mode, Queued(pair.Key));
                    if (message != null) Send(pair.Key, message);
                }
            if (Collecting && sends && now >= nextMirror)
            {
                nextMirror = now + (Mode == PlayLogPace.Mode.Idle ? MirrorEvery : BusyMirrorEvery);
                Mirror(now);
            }
        }

        // What this PC has to offer, read on another thread; each list that is done goes to everyone who collects.
        void ReadFiles(float now)
        {
            if (reading != null)
            {
                if (!reading.IsCompleted) return;
                if (reading.Status == TaskStatus.RanToCompletion)
                {
                    sources = reading.Result;
                    foreach (ulong collector in collectors)
                    {
                        if (!senders.TryGetValue(collector, out var sender))
                        {
                            sender = new PlayLogSender(session.RealName(session.Self));
                            senders[collector] = sender;
                            Debug.Log($"[ChessFight] 플레이 로그: {session.RealName(collector)} ({collector})에게 보내기 시작 · 파일 {sources.Count}개");
                        }
                        sender.Update(sources);
                    }
                }
                reading = null;
            }
            if (now < nextFiles || (collectors.Count == 0 && !Collecting)) return;
            nextFiles = now + (Mode == PlayLogPace.Mode.Idle ? LookEvery : BusyFilesEvery);
            reading = Task.Run(Sources);
        }

        // ---------- rooms ----------

        List<ulong> Rooms()
        {
            var rooms = new List<ulong>(3);
            foreach (ulong lobby in new[] { session.Party, session.Match, session.Yard })
                if (lobby != 0 && !rooms.Contains(lobby)) rooms.Add(lobby);
            return rooms;
        }

        void Look(float now)
        {
            ulong self = session.Self;
            var rooms = Rooms();
            // This PC's word in each room: "1" while it collects. Set once a room, again only when it changes.
            string say = Collecting ? "1" : "";
            foreach (ulong lobby in rooms)
                if (!flagged.TryGetValue(lobby, out string said) || said != say)
                {
                    SteamMatchmaking.SetLobbyMemberData(new CSteamID(lobby), MemberKey, say);
                    flagged[lobby] = say;
                }
            foreach (ulong left in flagged.Keys.Where(l => !rooms.Contains(l)).ToList()) flagged.Remove(left);

            collectors = new HashSet<ulong>();
            foreach (ulong lobby in rooms)
            {
                var id = new CSteamID(lobby);
                int count = SteamMatchmaking.GetNumLobbyMembers(id);
                for (int i = 0; i < count; i++)
                {
                    ulong member = SteamMatchmaking.GetLobbyMemberByIndex(id, i).m_SteamID;
                    if (member == 0 || member == self || BotIdentity.IsBot(member)) continue;
                    // Everyone in the room, a Steam friend or not (user 12-25: "지금은그 방 전체에", as the Steam submission build
                    // leaves the share out). The mark is the other PC's own word, so a build strangers can get must have
                    // TestSwitch.Logs off: whoever writes it takes this player's logs of this run and the last and three days of match
                    // records, with the names and Steam IDs of everyone they played with.
                    roomSeen[member] = now;
                    if (SteamMatchmaking.GetLobbyMemberData(id, new CSteamID(member), MemberKey) == "1") collectors.Add(member);
                }
            }
            foreach (ulong old in roomSeen.Where(p => now - p.Value > ForgetAfter).Select(p => p.Key).ToList()) roomSeen.Remove(old);

            if (sends)
            {
                foreach (ulong gone in senders.Keys.Where(c => !collectors.Contains(c)).ToList())
                {
                    Debug.Log($"[ChessFight] 플레이 로그: {session.RealName(gone)} ({gone})에게 보내기 멈춤 · 받기를 껐거나 같은 파티 · 경기 · 연습장에 없음 · 이번 실행에서 보낸 양 {PlayLogFiles.SizeText(senders[gone].Delivered)}");
                    senders[gone].Dispose();
                    senders.Remove(gone);
                }
                if (collectors.Any(c => !senders.ContainsKey(c))) nextFiles = 0f;   // a new one hears of them at once
            }
            store?.CloseIdle(now);
        }

        // Whether `id` shares a room with this PC now or did within ForgetAfter (a piece in flight when a match ends).
        bool InRoom(ulong id, float now)
        {
            if (id == 0 || id == session.Self) return false;
            if (roomSeen.TryGetValue(id, out float seen) && now - seen <= ForgetAfter) return true;
            foreach (ulong lobby in Rooms())
            {
                var room = new CSteamID(lobby);
                int count = SteamMatchmaking.GetNumLobbyMembers(room);
                for (int i = 0; i < count; i++)
                    if (SteamMatchmaking.GetLobbyMemberByIndex(room, i).m_SteamID == id)
                    {
                        roomSeen[id] = now;
                        return true;
                    }
            }
            return false;
        }

        // ---------- this PC's files ----------

        // (On another thread: nothing of Unity's in here.)
        List<PlayLogSource> Sources()
        {
            var current = string.IsNullOrEmpty(logPath) || Session == "" ? null : new PlayLogSource(PlayLogFiles.LogKey(Session), logPath);
            var csvs = new List<(string path, DateTime lastWrite)>();
            try
            {
                if (Directory.Exists(csvFolder))
                    foreach (string file in Directory.GetFiles(csvFolder, PlayLogFiles.CsvPattern)) csvs.Add((file, File.GetLastWriteTime(file)));
                // R1116: the Pawn Rush play records (PawnRushPlayRecord, finished and gzipped), under the same 3-day rule
                if (Directory.Exists(recordFolder))
                    foreach (string pattern in new[] { PlayRecordFiles.SharedPattern, PlayRecordFiles.SwordSharedPattern })   // R1125: the fights' too
                        foreach (string file in Directory.GetFiles(recordFolder, pattern)) csvs.Add((file, File.GetLastWriteTime(file)));
            }
            catch (Exception) { }
            return PlayLogFiles.Pick(current, previous, csvs, DateTime.Now).Select(s => s.Measured()).ToList();
        }

        // The run before's log (Unity keeps it as Player-prev.log), named by the session marker it carries: a log the
        // collector got half of while that run played goes on in the same file. R1054: only one this build wrote.
        static PlayLogSource Previous()
        {
            try
            {
                string log = Application.consoleLogPath;
                if (string.IsNullOrEmpty(log)) return null;
                string path = Path.Combine(Path.GetDirectoryName(log) ?? "", "Player-prev.log");
                var info = new FileInfo(path);
                if (!info.Exists || info.Length == 0) return null;
                var head = new byte[(int)Math.Min(info.Length, PlayLogFiles.MarkerScan)];
                int total = 0;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    while (total < head.Length)
                    {
                        int n = stream.Read(head, total, head.Length - total);
                        if (n <= 0) break;
                        total += n;
                    }
                string text = Encoding.UTF8.GetString(head, 0, total);
                if (!PlayLogFiles.SameBuild(text, BuildId))
                {
                    Debug.Log("[ChessFight] 플레이 로그: 이전 실행 로그(Player-prev.log)는 다른 빌드의 것이라 보내지 않음");
                    return null;
                }
                string found = PlayLogFiles.FindSession(text);
                return new PlayLogSource(found != null ? PlayLogFiles.LogKey(found) : PlayLogFiles.UnmarkedKey(info.LastWriteTime), path);
            }
            catch (Exception) { return null; }
        }

        // The collector's own logs, copied beside the others'.
        void Mirror(float now)
        {
            if (store == null) store = new PlayLogStore(Folder);
            string me = session.RealName(session.Self);
            foreach (var source in sources) store.Mirror(session.Self, me, source, now);
        }

        // ---------- Steam ----------

        void Receive(float now)
        {
            for (int round = 0; round < 4; round++)
            {
                int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(PlayLogWire.SteamChannel, incoming, incoming.Length);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var message = SteamNetworkingMessage_t.FromIntPtr(incoming[i]);
                        ulong from = message.m_identityPeer.GetSteamID64();
                        int size = message.m_cbSize;
                        if (from == 0 || from == session.Self || size <= 0 || size > PlayLogWire.MaxPiece + 1024) continue;
                        if (arrived.Length < size) arrived = new byte[Math.Max(size, arrived.Length * 2)];
                        Marshal.Copy(message.m_pData, arrived, 0, size);
                        if (PlayLogWire.TryRead(arrived, size, out var read)) Handle(from, read, now);
                    }
                    catch (Exception e)
                    {
                        ReceiveErrors.Log(PlayLogWire.SteamChannel, e);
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

        void Handle(ulong from, PlayLogMessage m, float now)
        {
            if (m.Type == PlayLogWire.TypeWant)
            {
                if (senders.TryGetValue(from, out var sender)) sender.OnWant(m.Key, m.Offset);
                return;
            }
            // Off means off, and only from players this PC is with.
            if (!Collecting || !InRoom(from, now)) return;
            if (!PlayLogFiles.KnownKey(m.Key))
            {
                // Not a name the game gives a file (KnownKey): told to stop. A build from before R1183 offers it for as long as nobody
                // answers, and nothing after it.
                if (m.Type != PlayLogWire.TypeOffer) return;
                Send(from, PlayLogWire.Want(m.Key, PlayLogWire.Stop));
                if (told.Add(from + "/")) Debug.Log($"[ChessFight] 플레이 로그: {session.RealName(from)} ({from})의 {m.Key} 안 받음 · 게임이 만든 이름이 아님");
                return;
            }
            if (store == null) store = new PlayLogStore(Folder);
            string name = m.Type == PlayLogWire.TypeOffer && !string.IsNullOrEmpty(m.Name) ? m.Name : session.RealName(from);
            byte[] answer = m.Type == PlayLogWire.TypeOffer ? store.Offer(from, name, m.Key, m.Size)
                          : m.Type == PlayLogWire.TypeData ? store.Data(from, name, m.Key, m.Offset, m.Raw, m.Raw.Length, now)
                          : null;
            if (answer == null) return;
            Send(from, answer);
            // Each file a player starts to send, once a run: what this PC takes is in its own Player.log too.
            if (m.Type == PlayLogWire.TypeOffer && told.Add(from + "/" + m.Key) && PlayLogWire.TryRead(answer, answer.Length, out var a))
                Debug.Log(a.Offset == PlayLogWire.Stop
                    ? $"[ChessFight] 플레이 로그: {name} ({from})의 {m.Key} 안 받음 · 한도(파일 256 MB · 플레이어 1 GB · 파일 300개)"
                    : $"[ChessFight] 플레이 로그: {name} ({from})의 {m.Key} 받기 · 크기 {PlayLogFiles.SizeText(m.Size)} · 이미 받은 양 {PlayLogFiles.SizeText(a.Offset)}");
        }

        void Send(ulong to, byte[] bytes)
        {
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                SteamPeer.Send(session, to, handle.AddrOfPinnedObject(), bytes.Length, SteamSend.Reliable, PlayLogWire.SteamChannel);
            }
            finally { handle.Free(); }
        }

        // What waits in Steam's queue to that player (the game's own streams share the session): a match sends the next
        // piece only when this is small (PlayLogPace.BusyQueue).
        static int Queued(ulong id)
        {
            var remote = new SteamNetworkingIdentity();
            remote.SetSteamID64(id);
            var state = SteamNetworkingMessages.GetSessionConnectionInfo(ref remote, out SteamNetConnectionInfo_t _, out SteamNetConnectionRealTimeStatus_t status);
            return state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected
                ? status.m_cbPendingReliable + status.m_cbPendingUnreliable : 0;
        }

        // ---------- the settings page ----------

        /// <summary>Who takes this PC's logs, and how far it is: "승규 · 보내는 중 · 1.2 MB".</summary>
        public string SendingLine()
        {
            if (!sends) return Loc.T("에디터에서는 보내지 않습니다");
            if (senders.Count == 0) return Loc.T("받는 사람 없음");
            return string.Join("  ·  ", senders.Select(p => Loc.F(p.Value.CaughtUp ? "{0}, 모두 보냄 ({1})" : "{0}, 보내는 중 ({1})",
                session.Name(p.Key), PlayLogFiles.SizeText(p.Value.Delivered))));
        }

        /// <summary>What this PC took during this run: "3명 · 12.4 MB".</summary>
        public string TakingLine()
        {
            if (!Collecting) return "";
            if (store == null || store.PlayersThisRun == 0) return Loc.T("아직 받은 로그 없음");
            return Loc.F("{0}명, {1}", store.PlayersThisRun, PlayLogFiles.SizeText(store.BytesThisRun));
        }

        /// <summary>Opens <see cref="Folder"/> in Explorer (made first if need be); false if it could not.</summary>
        public static bool OpenFolder()
        {
            string folder = Folder;
            try { Directory.CreateDirectory(folder); }
            catch (Exception e)
            {
                Debug.LogWarning("[ChessFight] 플레이 로그 폴더를 만들지 못함: " + e.Message);
                return false;
            }
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", "\"" + folder.Replace('/', '\\') + "\"");
                return true;
            }
            catch (Exception e)
            {
                // A player where processes cannot be started: the shell opens a folder's file URL in Explorer too.
                Debug.LogWarning("[ChessFight] 플레이 로그 폴더를 explorer로 열지 못함, 주소로 엶: " + e.Message);
                Application.OpenURL("file:///" + folder.Replace('\\', '/'));
                return true;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            // R1149: what this PC wrote since its last copy (a match copies every 20 s): the game may be closed from a match.
            try
            {
                if (Collecting && sends && session.Self != 0) { sources = Sources(); Mirror(Time.realtimeSinceStartup); }
            }
            catch (Exception) { }
            requests?.Dispose();
            foreach (var sender in senders.Values) sender.Dispose();
            senders.Clear();
            store?.Dispose();
            store = null;
        }
    }
}
