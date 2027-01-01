// Matchmaking load simulation (Tools/MatchLoadSim, R1035): a Steam double that many SteamSession instances share.
// Outside Assets: never imported or shipped by Unity. Built from Tests/Network/FakeSteam.cs (the session tests' double,
// same API) with what a crowd needs: Steam's delays, a search that sees the rooms a moment late and returns 50 of them,
// room data that stops at 8192 bytes, and indexes so 100,000 players run on one PC.
//
// Every delay here is ASSUMED, none is measured on Steam (Docs/Network/SESSION.md §15 lists them):
//   DataDelay        room data written by the owner reaches Steam's servers (and everyone else) this much later; a write
//                    that lands after its writer stopped owning the room is lost (gap B of the 12-05 simulation).
//   MemberDataDelay  member data (party "cancel", "yard" holds, machine scores) reaches the others this much later.
//   OwnerDelay       SetLobbyOwner moves the room this much later.
//   MemberViewDelay  others see a player come into or go out of a room this much later (Steam's member list).
//   SearchLag        a search sees each room's data as it was this much earlier (Steam's search index).
//   Search/Join/Create/Chat delays: how long Steam takes to answer (random in the given range).
//   ResultCap        a search returns this many rooms at most (the game asks for 50); ResultOrder says which ones.
// A player's game that dies (PowerOff in LoadSim) stops running; Steam drops it from its rooms a while later (Crash).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace UnityEngine
{
    public enum TextureFormat { RGBA32 }
    public enum TextureWrapMode { Clamp }
    public sealed class Texture2D
    {
        public string name;
        public TextureWrapMode wrapMode;
        public Texture2D(int width, int height, TextureFormat format, bool mipChain) { }
        public void LoadRawTextureData(byte[] data) { }
        public void Apply(bool updateMipmaps, bool makeNoLongerReadable) { }
    }
    public static class Time { public static float realtimeSinceStartup; }
    // Session lines ("[ChessFight] 세션: ...") go to LoadSim, which counts them by kind.
    public static class Debug
    {
        public static Action<string> Sink;
        public static void Log(object message) { var sink = Sink; if (sink != null) sink(message?.ToString() ?? ""); }
        public static void LogWarning(object message) => Log(message);
        public static int Exceptions;   // never quiet: a part that fell back to the old way would look like one that works
        public static void LogException(Exception e) { if (Exceptions++ < 3) Console.Error.WriteLine(e); Log(e); }
        public static void LogFormat(LogType type, LogOption option, object context, string format, params object[] args) => Log(string.Format(format, args));
    }
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public enum LogOption { None, NoStacktrace }
    public static class Application { public static string dataPath = ""; }
    // Real jitter (the session tests' double answers the middle of the range): retries that all fire on the same tick
    // would bunch the crowd up as no real one does.
    public static class Random
    {
        public static System.Random Rng = new System.Random(1);
        public static float Range(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
        public static int Range(int a, int b) => b <= a ? a : Rng.Next(a, b);
    }
    public static class JsonUtility
    {
        static readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        // Every seated player reads its room's roster every poll (SteamSession.ReadRoster) and never changes what it got:
        // the same text parses once.
        static readonly Dictionary<string, object> rosters = new Dictionary<string, object>();
        public static string ToJson(object o) => serializer.Serialize(o);
        public static void Clear() => rosters.Clear();
        public static T FromJson<T>(string text)
        {
            if (typeof(T).Name != "RosterData") return serializer.Deserialize<T>(text);
            if (rosters.TryGetValue(text, out object hit)) return (T)hit;
            var value = serializer.Deserialize<T>(text);
            if (rosters.Count > 20000) rosters.Clear();
            rosters[text] = value;
            return value;
        }
    }
}

namespace Steamworks
{
    public struct CSteamID { public ulong m_SteamID; public CSteamID(ulong id) { m_SteamID = id; } }
    public struct SteamAPICall_t { public int Value; }
    public enum EResult { k_EResultOK, k_EResultFail, k_EResultAccessDenied = 15 }
    public enum ESteamAPIInitResult { k_ESteamAPIInitResult_OK, k_ESteamAPIInitResult_FailedGeneric, k_ESteamAPIInitResult_NoSteamClient, k_ESteamAPIInitResult_VersionMismatch }
    public enum ELobbyType { k_ELobbyTypePublic, k_ELobbyTypePrivate, k_ELobbyTypeInvisible }
    public enum ELobbyComparison { k_ELobbyComparisonEqual }
    public enum ELobbyDistanceFilter { k_ELobbyDistanceFilterDefault = 1, k_ELobbyDistanceFilterFar = 2 }
    public enum EChatRoomEnterResponse { k_EChatRoomEnterResponseSuccess = 1, k_EChatRoomEnterResponseDoesntExist = 2, k_EChatRoomEnterResponseNotAllowed = 3, k_EChatRoomEnterResponseFull = 4, k_EChatRoomEnterResponseRatelimitExceeded = 15 }
    public enum EChatEntryType { k_EChatEntryTypeChatMsg }
    public enum EFriendFlags { k_EFriendFlagImmediate = 4 }
    public enum EPersonaState { k_EPersonaStateOffline, k_EPersonaStateOnline, k_EPersonaStateBusy, k_EPersonaStateAway }
    public struct AppId_t { public uint m_AppId; public AppId_t(uint id) { m_AppId = id; } }
    public struct CGameID { public ulong m_GameID; }
    public struct FriendGameInfo_t { public CGameID m_gameID; }
    public struct LobbyCreated_t { public ulong m_ulSteamIDLobby; public EResult m_eResult; }
    public struct LobbyEnter_t { public uint m_EChatRoomEnterResponse; }
    public struct LobbyMatchList_t { public uint m_nLobbiesMatching; }
    public struct LobbyChatMsg_t { public ulong m_ulSteamIDLobby; public uint m_iChatID; }
    public struct LobbyDataUpdate_t { public ulong m_ulSteamIDLobby, m_ulSteamIDMember; public byte m_bSuccess; }
    public struct GameLobbyJoinRequested_t { public CSteamID m_steamIDLobby; }
    public struct LobbyInvite_t { public ulong m_ulSteamIDUser, m_ulSteamIDLobby, m_ulGameID; }
    public struct GameRichPresenceJoinRequested_t { public CSteamID m_steamIDFriend; public string m_rgchConnect; }

    public sealed class Callback<T> : IDisposable
    {
        readonly ulong user;
        Callback(Action<T> action) { user = FakeSteam.User; FakeSteam.Handler(user)[typeof(T)] = o => action((T)o); }
        public static Callback<T> Create(Action<T> action) => new Callback<T>(action);
        public void Dispose() { if (FakeSteam.Handlers.TryGetValue(user, out var h)) h.Remove(typeof(T)); }
    }
    public sealed class CallResult<T> : IDisposable
    {
        public static CallResult<T> Create() => new CallResult<T>();
        // Steam answers a moment later (the delay the call put with its result). A lobby search a newer one cancelled
        // never answers (R918, "The old request will be canceled if a new one is started").
        public void Set(SteamAPICall_t call, Action<T, bool> callback)
        {
            var result = FakeSteam.Results[call.Value]; FakeSteam.Results.Remove(call.Value);
            ulong user = FakeSteam.User; int id = call.Value;
            FakeSteam.Enqueue(user, () =>
            {
                if (FakeSteam.Superseded.Remove(id)) { FakeSteam.Unsearch(id); return; }
                if (FakeSteam.OpenLists.TryGetValue(user, out int open) && open == id) FakeSteam.OpenLists.Remove(user);
                FakeSteam.Delivered(user, id);
                callback((T)result.Value, false);
            }, result.Delay);
        }
        public void Dispose() { }
    }

    public enum ResultOrder { Oldest, Newest, Random }

    public static class FakeSteam
    {
        public sealed class Lobby
        {
            public ulong Id, Owner; public int Limit; public bool Joinable = true; public ELobbyType Type; public float Created;
            public readonly List<ulong> Members = new List<ulong>();
            // What reached Steam's servers: what members read.
            public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
            // What Steam's search sees (SearchLag behind Data). Replaced on a change, never changed in place: a search keeps
            // the one it saw as the snapshot its player reads the room's data from.
            public Dictionary<string, string> SearchData = new Dictionary<string, string>();
            public readonly Dictionary<(ulong, string), string> MemberData = new Dictionary<(ulong, string), string>();
            public readonly List<(ulong by, string key, string value, float at)> MemberWrites = new List<(ulong, string, string, float)>();
            // Chat lines by number: ChatBase is the number of Chat[0] (lines older than ChatKeep are let go; everyone has
            // read them by then).
            public readonly List<(ulong, byte[], float)> Chat = new List<(ulong, byte[], float)>();
            public int ChatBase;
            // Room data on its way to Steam's servers (DataDelay): who wrote it, the key, the value (null = delete), when.
            public readonly List<(ulong by, string key, string value, float at)> Writes = new List<(ulong, string, string, float)>();
            public readonly List<(string key, string value, float at)> SearchWrites = new List<(string, string, float)>();
            // Members coming and going, for those who see it late (MemberViewDelay).
            public readonly List<(float at, ulong id, bool joined)> MemberLog = new List<(float, ulong, bool)>();
            public ulong OwnerTo; public float OwnerAt = -1;
            public int Bytes, PeakBytes;
            public string Bucket;
            public bool Gone;
        }

        // ---- settings (LoadSim sets them per scenario) ----
        public static float DataDelay = 0.5f, MemberDataDelay = 0.3f, OwnerDelay = 1f, MemberViewDelay = 0.3f, SearchLag = 1.5f;
        public static float SearchDelayMin = 0.3f, SearchDelayMax = 1.0f, JoinDelayMin = 0.2f, JoinDelayMax = 0.6f;
        public static float CreateDelayMin = 0.3f, CreateDelayMax = 0.8f, ChatDelay = 0.15f;
        public static int ResultCap = 50;
        public static ResultOrder Order = ResultOrder.Oldest;
        // Steam's room data limit (k_cubChatMetadataMax): a write past it fails.
        public const int DataLimit = 8192;
        public static bool EnforceDataLimit = true;
        public static int CreateFails;

        // ---- state ----
        public static ulong User;
        public static readonly Dictionary<ulong, Lobby> Lobbies = new Dictionary<ulong, Lobby>();
        public static readonly Dictionary<ulong, Dictionary<Type, Action<object>>> Handlers = new Dictionary<ulong, Dictionary<Type, Action<object>>>();
        public static Dictionary<Type, Action<object>> Handler(ulong user)
        { if (!Handlers.TryGetValue(user, out var h)) Handlers[user] = h = new Dictionary<Type, Action<object>>(); return h; }
        public static readonly Dictionary<int, (object Value, float Delay)> Results = new Dictionary<int, (object, float)>();
        // Each player's callbacks, due at a time (Steam's answers, chat, invites); run on its own RunCallbacks.
        public static readonly Dictionary<ulong, List<(float at, Action action)>> Pending = new Dictionary<ulong, List<(float, Action)>>();
        public static readonly HashSet<ulong> Denied = new HashSet<ulong>();
        public static readonly Dictionary<(ulong, string), string> Presence = new Dictionary<(ulong, string), string>();
        public static readonly Dictionary<ulong, List<ulong>> SearchResults = new Dictionary<ulong, List<ulong>>();
        // The room data each player's Steam holds for rooms it is not in: from its last search (or RequestLobbyData).
        public static readonly Dictionary<ulong, Dictionary<ulong, Dictionary<string, string>>> Seen = new Dictionary<ulong, Dictionary<ulong, Dictionary<string, string>>>();
        static readonly Dictionary<int, (ulong user, List<ulong> ids, List<Dictionary<string, string>> data)> searches = new Dictionary<int, (ulong, List<ulong>, List<Dictionary<string, string>>)>();
        public static readonly Dictionary<string, string> Filters = new Dictionary<string, string>();
        public static int RequiredSlots, RequestedCount = 50;
        public static readonly Dictionary<ulong, string> PingLocations = new Dictionary<ulong, string>();
        public static readonly Dictionary<(string, string), int> Pings = new Dictionary<(string, string), int>();
        public static readonly HashSet<ulong> LoggedOff = new HashSet<ulong>();
        public static readonly Dictionary<ulong, int> OpenLists = new Dictionary<ulong, int>();
        public static readonly HashSet<int> Superseded = new HashSet<int>();
        // Public rooms by kind|mode|size as the search sees them.
        static readonly Dictionary<string, HashSet<ulong>> buckets = new Dictionary<string, HashSet<ulong>>();
        // Rooms with something on its way (data, member data, owner, search index, member list).
        static readonly HashSet<ulong> busy = new HashSet<ulong>();
        static ulong nextLobby = 109775240000000000UL; static int nextCall;

        // ---- counters (LoadSim reports them) ----
        public static long Searches, SearchesCapped, SearchesSuperseded, SearchResultsTotal, CallbacksRun;
        public static long JoinsMatch, JoinsMatchFull, JoinsMatchNotAllowed, JoinsMatchGone, JoinsOther, JoinsOtherRefused;
        public static long WritesLost, WritesTooBig, WritesOwnerless, ChatSent, Creates, CreatesMatch, CreatesYard;
        public static int PeakBytes, PeakMembers; public static ulong PeakBytesLobby; public static string PeakBytesKeys = "";
        public static int PeakLobbies, PeakMatchRooms;
        // Room data writes lost (their writer no longer owned the room when they landed) and refused (not the owner), by key.
        public static readonly Dictionary<string, long> LostKeys = new Dictionary<string, long>(), OwnerlessKeys = new Dictionary<string, long>();
        static string KeyKind(string key) => key.StartsWith("grant_", StringComparison.Ordinal) ? "grant_*" : key;
        static void Tally(Dictionary<string, long> map, string key) { key = KeyKind(key); map[key] = map.TryGetValue(key, out long n) ? n + 1 : 1; }
        public static void Ownerless(string key) => Tally(OwnerlessKeys, key);
        // What a player does with Steam, for LoadSim's per-party counts: "search", "join" (a match room; the answer follows
        // after a colon: ok, full, denied, gone).
        public static Action<string, ulong> Hook;
        public const float ChatKeep = 10f;
        // Trace (LoadSim trace=1): what happened to each match room - joins, leaves, owners, the record's key writes landed,
        // lost and refused - for the rooms a violation names.
        public static bool Tracing;
        public static readonly Dictionary<ulong, List<string>> Trace = new Dictionary<ulong, List<string>>();
        static readonly HashSet<string> TracedKeys = new HashSet<string> { "host", "phase", "open", "starters", "roster", "resv", "fit", "free0", "free1", "wepoch", "manager" };
        public static void Log(ulong lobby, string what)
        {
            if (!Tracing || !MatchRooms.Contains(lobby)) return;
            if (!Trace.TryGetValue(lobby, out var list)) Trace[lobby] = list = new List<string>();
            if (list.Count < 4000) list.Add($"{Now,7:0.00} {what}");
        }
        public static string P(ulong user) => "P" + (user % 10000);
        static string Short(string key, string value)
        {
            if (value == null) return "(지움)";
            if (key == "roster") return "[" + string.Join(" ", System.Text.RegularExpressions.Regex.Matches(value, "\"id\":(\\d+),\"team\":(\\d)").Cast<System.Text.RegularExpressions.Match>().Select(m => P(ulong.Parse(m.Groups[1].Value)) + "/" + m.Groups[2].Value)) + "]";
            if (key == "resv") return "[" + string.Join(" ", System.Text.RegularExpressions.Regex.Matches(value, "\"members\":\\[([0-9,]*)\\],\"team\":(\\d),\"committed\":(true|false)").Cast<System.Text.RegularExpressions.Match>().Select(m => "{" + string.Join(",", m.Groups[1].Value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => P(ulong.Parse(x)))) + "}/" + m.Groups[2].Value + (m.Groups[3].Value == "true" ? "" : "?"))) + "]";
            if (key == "starters") return value.Length > 120 ? value.Substring(0, 120) : value;
            if (key == "host" || key == "manager") return ulong.TryParse(value, out ulong id) ? P(id) : value;
            return value.Length > 40 ? value.Substring(0, 40) : value;
        }

        static float Now => UnityEngine.Time.realtimeSinceStartup;
        static float Between(float a, float b) => a + (float)UnityEngine.Random.Rng.NextDouble() * (b - a);

        public static void Reset(int seed)
        {
            Lobbies.Clear(); Handlers.Clear(); Results.Clear(); Pending.Clear(); Denied.Clear(); Presence.Clear(); SearchResults.Clear();
            Seen.Clear(); searches.Clear(); Filters.Clear(); PingLocations.Clear(); Pings.Clear(); LoggedOff.Clear(); OpenLists.Clear();
            Superseded.Clear(); buckets.Clear(); busy.Clear(); MatchRooms.Clear(); nextLobby = 109775240000000000UL; nextCall = 0; CreateFails = 0;
            UnityEngine.JsonUtility.Clear(); Invalidate();
            Searches = SearchesCapped = SearchesSuperseded = SearchResultsTotal = CallbacksRun = 0;
            JoinsMatch = JoinsMatchFull = JoinsMatchNotAllowed = JoinsMatchGone = JoinsOther = JoinsOtherRefused = 0;
            WritesLost = WritesTooBig = WritesOwnerless = ChatSent = Creates = CreatesMatch = CreatesYard = 0;
            PeakBytes = PeakMembers = PeakLobbies = PeakMatchRooms = 0; PeakBytesLobby = 0; PeakBytesKeys = "";
            LostKeys.Clear(); OwnerlessKeys.Clear();
            UnityEngine.Time.realtimeSinceStartup = 0; UnityEngine.Random.Rng = new System.Random(seed);
        }

        // ---- time ----
        // Everything on its way that is due by now: owner changes, room data, member data, the search index, old member
        // news. LoadSim calls it before each step's players run.
        public static void Advance()
        {
            if (busy.Count == 0) return;
            float now = Now;
            foreach (ulong id in busy.ToList())
            {
                if (!Lobbies.TryGetValue(id, out var l)) { busy.Remove(id); continue; }
                Land(l, now);
                if (l.OwnerAt < 0 && l.Writes.Count == 0 && l.MemberWrites.Count == 0 && l.SearchWrites.Count == 0 &&
                    (l.MemberLog.Count == 0 || now - l.MemberLog[l.MemberLog.Count - 1].at > MemberViewDelay))
                { l.MemberLog.Clear(); busy.Remove(id); }
            }
        }
        static void Land(Lobby l, float now)
        {
            if (l.OwnerAt >= 0 && now >= l.OwnerAt)
            {
                l.OwnerAt = -1;
                if (l.Members.Contains(l.OwnerTo)) { Log(l.Id, $"주인 {P(l.Owner)} → {P(l.OwnerTo)} (SetLobbyOwner)"); l.Owner = l.OwnerTo; }
                else Log(l.Id, $"주인 넘기기 실패: {P(l.OwnerTo)} 님이 방에 없음");
            }
            // Room data that has reached the servers by now, in the order written: kept only from the room's owner.
            while (l.Writes.Count > 0 && now >= l.Writes[0].at)
            {
                var w = l.Writes[0]; l.Writes.RemoveAt(0);
                if (w.by != l.Owner) { WritesLost++; Tally(LostKeys, w.key); if (Tracing && TracedKeys.Contains(KeyKind(w.key))) Log(l.Id, $"사라진 쓰기 {w.key}={Short(w.key, w.value)} ({P(w.by)}, 주인 {P(l.Owner)})"); continue; }
                if (Tracing && TracedKeys.Contains(w.key)) Log(l.Id, $"{w.key}={Short(w.key, w.value)} ({P(w.by)})");
                Put(l, w.key, w.value, now);
            }
            while (l.MemberWrites.Count > 0 && now >= l.MemberWrites[0].at)
            {
                var w = l.MemberWrites[0]; l.MemberWrites.RemoveAt(0);
                if (l.Members.Contains(w.by)) l.MemberData[(w.by, w.key)] = w.value;
            }
            if (l.SearchWrites.Count > 0 && now >= l.SearchWrites[0].at)
            {
                var data = new Dictionary<string, string>(l.SearchData);
                while (l.SearchWrites.Count > 0 && now >= l.SearchWrites[0].at)
                { var w = l.SearchWrites[0]; l.SearchWrites.RemoveAt(0); if (w.value == null) data.Remove(w.key); else data[w.key] = w.value; }
                l.SearchData = data; Rebucket(l);
            }
        }
        static void Put(Lobby l, string key, string value, float now)
        {
            if (value == null) l.Data.Remove(key); else l.Data[key] = value;
            if (key == "kind" && value == "match") MatchRooms.Add(l.Id);
            l.Bytes = Size(l.Data);
            if (l.Bytes > l.PeakBytes) l.PeakBytes = l.Bytes;
            if (l.Bytes > PeakBytes) { PeakBytes = l.Bytes; PeakBytesLobby = l.Id; PeakBytesKeys = string.Join(" ", l.Data.Keys.GroupBy(k => k.StartsWith("grant_") ? "grant_*" : k).Select(g => g.Key + (g.Count() > 1 ? "×" + g.Count() : ""))); }
            if (SearchLag <= 0) { var data = new Dictionary<string, string>(l.SearchData); if (value == null) data.Remove(key); else data[key] = value; l.SearchData = data; Rebucket(l); }
            else { l.SearchWrites.Add((key, value, now + SearchLag)); busy.Add(l.Id); }
        }
        static int Size(Dictionary<string, string> data)
        {
            int n = 0;
            foreach (var p in data) n += Encoding.UTF8.GetByteCount(p.Key) + Encoding.UTF8.GetByteCount(p.Value ?? "");
            return n;
        }
        static void Rebucket(Lobby l)
        {
            string bucket = l.Gone || (l.Type != ELobbyType.k_ELobbyTypePublic && l.Type != ELobbyType.k_ELobbyTypeInvisible) ? null
                : BucketOf(l.SearchData.TryGetValue("kind", out var k) ? k : "", l.SearchData.TryGetValue("mode", out var m) ? m : "", l.SearchData.TryGetValue("size", out var s) ? s : "");
            if (bucket == l.Bucket) return;
            if (l.Bucket != null && buckets.TryGetValue(l.Bucket, out var old)) old.Remove(l.Id);
            l.Bucket = bucket;
            if (bucket != null) { if (!buckets.TryGetValue(bucket, out var set)) buckets[bucket] = set = new HashSet<ulong>(); set.Add(l.Id); }
        }
        static string BucketOf(string kind, string mode, string size) => kind + "|" + mode + "|" + size;

        public static void Enqueue(ulong user, Action action, float delay = 0)
        {
            if (!Pending.TryGetValue(user, out var q)) Pending[user] = q = new List<(float, Action)>();
            q.Add((Now + delay, action));
        }
        // The calling player's callbacks that are due, in the order they fell due.
        public static void Dispatch()
        {
            if (!Pending.TryGetValue(User, out var q) || q.Count == 0) return;
            float now = Now;
            List<(float at, Action action)> due = null;
            for (int i = 0; i < q.Count; i++) if (q[i].at <= now) (due ?? (due = new List<(float, Action)>())).Add(q[i]);
            if (due == null) return;
            q.RemoveAll(e => e.at <= now);
            foreach (var e in due.OrderBy(e => e.at)) { CallbacksRun++; e.action(); }
        }
        public static void Raise<T>(ulong user, T value) { if (Handlers.TryGetValue(user, out var h) && h.TryGetValue(typeof(T), out var a)) a(value); }

        // ---- the game that dies ----
        // Steam drops the player from every room it is in (an owned room goes to the next member at once) and it never
        // runs again (LoadSim stops ticking it first: PowerOff).
        public static void Crash(ulong user)
        {
            foreach (var l in Lobbies.Values.Where(l => l.Members.Contains(user)).ToList()) Remove(l, user);
            Forget(user);
        }
        // A player gone from the simulation (it plays its match, gave up, or its game died): nothing of it is kept - its
        // answers still on their way would keep its whole session alive.
        public static void Forget(ulong user)
        {
            Handlers.Remove(user); Pending.Remove(user); Seen.Remove(user); SearchResults.Remove(user);
            if (OpenLists.TryGetValue(user, out int open)) { searches.Remove(open); OpenLists.Remove(user); }
        }
        public static void Unsearch(int call) => searches.Remove(call);
        static void Remove(Lobby l, ulong user)
        {
            l.Members.Remove(user); Invalidate();
            l.MemberLog.Add((Now, user, false)); busy.Add(l.Id);
            Log(l.Id, $"{P(user)} 게임 꺼져 Steam이 방에서 뺌 ({l.Members.Count}명)");
            if (l.Owner == user) { l.Owner = l.Members.FirstOrDefault(); Log(l.Id, $"주인 → {P(l.Owner)} (Steam이 넘김)"); }
            if (l.Members.Count == 0) { l.Gone = true; Rebucket(l); Lobbies.Remove(l.Id); }
        }

        // ---- calls ----
        public static SteamAPICall_t Result(object value, float delay) { int id = ++nextCall; Results[id] = (value, delay); return new SteamAPICall_t { Value = id }; }
        public static void Note(int call, ulong user, List<ulong> ids, List<Dictionary<string, string>> data) => searches[call] = (user, ids, data);
        public static void Delivered(ulong user, int call)
        {
            if (!searches.TryGetValue(call, out var s)) return;
            searches.Remove(call);
            SearchResults[user] = s.ids;
            if (!Seen.TryGetValue(user, out var seen)) Seen[user] = seen = new Dictionary<ulong, Dictionary<string, string>>();
            else if (seen.Count > 80) seen.Clear();
            for (int i = 0; i < s.ids.Count; i++) seen[s.ids[i]] = s.data[i];
        }
        // Rooms that were ever match rooms (a join to one that is gone still counts as a join to a match room).
        public static readonly HashSet<ulong> MatchRooms = new HashSet<ulong>();
        public static void Drop(Lobby l) { Rebucket(l); Invalidate(); }
        public static Lobby Get(CSteamID id) => Lobbies.TryGetValue(id.m_SteamID, out var l) ? l : null;
        public static SteamAPICall_t Create(ELobbyType type, int limit)
        {
            float delay = Between(CreateDelayMin, CreateDelayMax);
            if (CreateFails > 0) { CreateFails--; return Result(new LobbyCreated_t { m_ulSteamIDLobby = 0, m_eResult = EResult.k_EResultFail }, delay); }
            ulong id = ++nextLobby; var l = new Lobby { Id = id, Owner = User, Limit = limit, Type = type, Created = Now };
            l.Members.Add(User); Lobbies[id] = l; Creates++;
            if (Lobbies.Count > PeakLobbies) PeakLobbies = Lobbies.Count;
            return Result(new LobbyCreated_t { m_ulSteamIDLobby = id, m_eResult = EResult.k_EResultOK }, delay);
        }
        // The member list as `viewer` sees it now: those who came in during the last MemberViewDelay are not there yet and
        // those who went out still are (the viewer always sees itself as it is).
        static readonly List<ulong> view = new List<ulong>(); static Lobby viewLobby; static ulong viewUser; static float viewAt = -1;
        public static List<ulong> Listed(Lobby l)
        {
            float now = Now;
            if (viewLobby == l && viewUser == User && viewAt == now) return view;
            view.Clear(); view.AddRange(l.Members); viewLobby = l; viewUser = User; viewAt = now;
            if (MemberViewDelay <= 0 || l.MemberLog.Count == 0) return view;
            for (int i = l.MemberLog.Count - 1; i >= 0; i--)
            {
                var e = l.MemberLog[i];
                if (now - e.at >= MemberViewDelay) break;
                if (e.id == User) continue;
                if (e.joined) view.Remove(e.id); else if (!view.Contains(e.id)) view.Add(e.id);
            }
            return view;
        }
        public static void Invalidate() { viewAt = -1; }
        public static bool IsMember(Lobby l, ulong user) => l.Members.Contains(user);
        public static void Track(Lobby l) => busy.Add(l.Id);
        public static int Members(ulong lobby) => Lobbies.TryGetValue(lobby, out var l) ? l.Members.Count : 0;
        public static IEnumerable<string> Bucket(string kind, string mode, string size)
            => buckets.TryGetValue(BucketOf(kind, mode, size), out var set) ? set.Select(x => x.ToString()) : Enumerable.Empty<string>();
        public static int BucketCount(string kind, string mode, string size) => buckets.TryGetValue(BucketOf(kind, mode, size), out var set) ? set.Count : 0;

        public static List<ulong> Search()
        {
            IEnumerable<Lobby> pool;
            if (Filters.TryGetValue("kind", out string kind))
            {
                string mode = Filters.TryGetValue("mode", out var m) ? m : "", size = Filters.TryGetValue("size", out var s) ? s : "";
                pool = buckets.TryGetValue(BucketOf(kind, mode, size), out var set) ? set.Select(x => Lobbies.TryGetValue(x, out var l) ? l : null).Where(l => l != null) : Enumerable.Empty<Lobby>();
            }
            else pool = Lobbies.Values.Where(l => l.Type == ELobbyType.k_ELobbyTypePublic || l.Type == ELobbyType.k_ELobbyTypeInvisible);
            var found = pool.Where(l => l.Joinable && l.Limit - l.Members.Count >= RequiredSlots && Filters.All(f => l.SearchData.TryGetValue(f.Key, out var v) && v == f.Value)).ToList();
            return found.Select(l => l.Id).ToList();
        }
    }

    public static class Packsize { public static bool Test() => true; }
    public static class DllCheck { public static bool Test() => true; }
    public static class SteamAPI
    {
        public static ESteamAPIInitResult InitEx(out string message) { message = ""; return ESteamAPIInitResult.k_ESteamAPIInitResult_OK; }
        public static void RunCallbacks() => FakeSteam.Dispatch();
        public static void Shutdown() { }
    }
    public static class SteamUser
    {
        public static CSteamID GetSteamID() => new CSteamID(FakeSteam.User);
        public static bool BLoggedOn() => !FakeSteam.LoggedOff.Contains(FakeSteam.User);
    }
    public struct SteamNetworkPingLocation_t { public string Text; }
    public struct SteamNetworkingPOPID { public uint m_SteamNetworkingPOPID; public SteamNetworkingPOPID(uint value) { m_SteamNetworkingPOPID = value; } }
    public static class Constants { public const int k_cchMaxSteamNetworkingPingLocationString = 1024; }
    public static class SteamNetworkingUtils
    {
        public static void InitRelayNetworkAccess() { }
        public static float GetLocalPingLocation(out SteamNetworkPingLocation_t result)
        { if (FakeSteam.PingLocations.TryGetValue(FakeSteam.User, out var text)) { result = new SteamNetworkPingLocation_t { Text = text }; return 1f; } result = default; return -1f; }
        public static void ConvertPingLocationToString(ref SteamNetworkPingLocation_t location, out string text, int size) => text = location.Text;
        public static bool ParsePingLocationString(string text, out SteamNetworkPingLocation_t result) { result = new SteamNetworkPingLocation_t { Text = text }; return !string.IsNullOrEmpty(text); }
        public static int EstimatePingTimeBetweenTwoLocations(ref SteamNetworkPingLocation_t a, ref SteamNetworkPingLocation_t b)
            => FakeSteam.Pings.TryGetValue((a.Text, b.Text), out int ping) || FakeSteam.Pings.TryGetValue((b.Text, a.Text), out ping) ? ping : -1;
        // R1230: distance is Tools/CapacitySim's to show; here nobody's Steam has measured anything, which filters nothing.
        public static int GetPingToDataCenter(SteamNetworkingPOPID city, out SteamNetworkingPOPID via) { via = city; return -1; }
        public static int GetDirectPingToPOP(SteamNetworkingPOPID city) => -1;
    }
    public static class SteamUtils
    {
        public static bool GetImageSize(int image, out uint width, out uint height) { width = height = 0; return false; }
        public static bool GetImageRGBA(int image, byte[] dest, int size) => false;
        public static AppId_t GetAppID() => new AppId_t(480);
        public static uint GetServerRealTime() => 1000000u + (uint)UnityEngine.Time.realtimeSinceStartup;
    }
    public static class SteamFriends
    {
        public static int GetLargeFriendAvatar(CSteamID id) => 0;
        public static bool RequestUserInformation(CSteamID id, bool nameOnly) => false;
        public static string GetFriendPersonaName(CSteamID id) => "Player " + id.m_SteamID;
        public static void ActivateGameOverlayInviteDialog(CSteamID id) { }
        public static bool HasFriend(CSteamID id, EFriendFlags flags) => false;
        public static int GetFriendCount(EFriendFlags flags) => 0;
        public static CSteamID GetFriendByIndex(int index, EFriendFlags flags) => new CSteamID(0);
        public static EPersonaState GetFriendPersonaState(CSteamID id) => EPersonaState.k_EPersonaStateOffline;
        public static bool GetFriendGamePlayed(CSteamID id, out FriendGameInfo_t info) { info = default; return false; }
        public static string GetFriendRichPresence(CSteamID id, string key) => FakeSteam.Presence.TryGetValue((id.m_SteamID, key), out var v) ? v : "";
        public static bool SetRichPresence(string key, string value)
        { if (string.IsNullOrEmpty(value)) FakeSteam.Presence.Remove((FakeSteam.User, key)); else FakeSteam.Presence[(FakeSteam.User, key)] = value; return true; }
        public static void ClearRichPresence() { foreach (var k in FakeSteam.Presence.Keys.Where(k => k.Item1 == FakeSteam.User).ToList()) FakeSteam.Presence.Remove(k); }
    }
    public static class SteamMatchmaking
    {
        public static CSteamID GetLobbyOwner(CSteamID id) => new CSteamID(FakeSteam.Get(id)?.Owner ?? 0);
        // A member reads what reached the servers, and its own writes on their way (the Steam client's own copy); anyone
        // else reads what its last search (or RequestLobbyData) brought, or nothing.
        public static string GetLobbyData(CSteamID id, string key)
        {
            var l = FakeSteam.Get(id); if (l == null) return "";
            if (!FakeSteam.IsMember(l, FakeSteam.User))
                return FakeSteam.Seen.TryGetValue(FakeSteam.User, out var seen) && seen.TryGetValue(l.Id, out var snap) && snap.TryGetValue(key, out var old) ? old ?? "" : "";
            for (int i = l.Writes.Count - 1; i >= 0; i--) if (l.Writes[i].by == FakeSteam.User && l.Writes[i].key == key) return l.Writes[i].value ?? "";
            return l.Data.TryGetValue(key, out var value) ? value : "";
        }
        public static int GetLobbyDataCount(CSteamID id) => View(id).Count;
        public static bool GetLobbyDataByIndex(CSteamID id, int index, out string key, int keySize, out string value, int valueSize)
        { var view = View(id); if (index < 0 || index >= view.Count) { key = value = ""; return false; } key = view[index].Key; value = view[index].Value; return true; }
        public static bool DeleteLobbyData(CSteamID id, string key)
        {
            var l = FakeSteam.Get(id); if (l == null || l.Owner != FakeSteam.User) return false;
            if (!View(id).Exists(p => p.Key == key)) return true;   // "This will only send the data if the key existed."
            l.Writes.Add((FakeSteam.User, key, null, UnityEngine.Time.realtimeSinceStartup + FakeSteam.DataDelay)); FakeSteam.Track(l); return true;
        }
        static List<KeyValuePair<string, string>> View(CSteamID id)
        {
            var l = FakeSteam.Get(id); if (l == null) return new List<KeyValuePair<string, string>>();
            var data = new Dictionary<string, string>(l.Data);
            foreach (var w in l.Writes) if (w.by == FakeSteam.User) { if (w.value == null) data.Remove(w.key); else data[w.key] = w.value; }
            return data.ToList();
        }
        public static bool SetLobbyData(CSteamID id, string key, string value)
        {
            var l = FakeSteam.Get(id); if (l == null) return false;
            if (l.Owner != FakeSteam.User) { FakeSteam.WritesOwnerless++; FakeSteam.Ownerless(key); if (key == "roster" || key == "phase" || key == "starters") FakeSteam.Log(l.Id, $"주인 아닌 쓰기 거절 {key} ({FakeSteam.P(FakeSteam.User)}, 주인 {FakeSteam.P(l.Owner)})"); return false; }
            // "This will only send the data if it has changed."
            if (GetLobbyData(id, key) == value && (l.Data.ContainsKey(key) || l.Writes.Exists(w => w.by == FakeSteam.User && w.key == key))) return true;
            if (FakeSteam.EnforceDataLimit)
            {
                var view = View(id); int bytes = 0; bool had = false;
                foreach (var p in view) { if (p.Key == key) { had = true; bytes += Encoding.UTF8.GetByteCount(p.Key) + Encoding.UTF8.GetByteCount(value ?? ""); } else bytes += Encoding.UTF8.GetByteCount(p.Key) + Encoding.UTF8.GetByteCount(p.Value ?? ""); }
                if (!had) bytes += Encoding.UTF8.GetByteCount(key) + Encoding.UTF8.GetByteCount(value ?? "");
                if (bytes > FakeSteam.DataLimit) { FakeSteam.WritesTooBig++; return false; }
            }
            l.Writes.Add((FakeSteam.User, key, value, UnityEngine.Time.realtimeSinceStartup + FakeSteam.DataDelay)); FakeSteam.Track(l); return true;
        }
        public static int GetNumLobbyMembers(CSteamID id) { var l = FakeSteam.Get(id); return l == null ? 0 : FakeSteam.Listed(l).Count; }
        public static CSteamID GetLobbyMemberByIndex(CSteamID id, int i) { var l = FakeSteam.Get(id); var list = l == null ? null : FakeSteam.Listed(l); return new CSteamID(list != null && i >= 0 && i < list.Count ? list[i] : 0); }
        public static string GetLobbyMemberData(CSteamID id, CSteamID user, string key)
        {
            var l = FakeSteam.Get(id); if (l == null) return "";
            if (user.m_SteamID == FakeSteam.User)
                for (int i = l.MemberWrites.Count - 1; i >= 0; i--) if (l.MemberWrites[i].by == FakeSteam.User && l.MemberWrites[i].key == key) return l.MemberWrites[i].value ?? "";
            return l.MemberData.TryGetValue((user.m_SteamID, key), out var value) ? value : "";
        }
        public static void SetLobbyMemberData(CSteamID id, string key, string value)
        {
            var l = FakeSteam.Get(id); if (l == null || !FakeSteam.IsMember(l, FakeSteam.User)) return;
            if (FakeSteam.MemberDataDelay <= 0) { l.MemberData[(FakeSteam.User, key)] = value; return; }
            l.MemberWrites.Add((FakeSteam.User, key, value, UnityEngine.Time.realtimeSinceStartup + FakeSteam.MemberDataDelay)); FakeSteam.Track(l);
        }
        public static bool InviteUserToLobby(CSteamID lobby, CSteamID invitee)
        { ulong from = FakeSteam.User; FakeSteam.Enqueue(invitee.m_SteamID, () => FakeSteam.Raise(invitee.m_SteamID, new LobbyInvite_t { m_ulSteamIDUser = from, m_ulSteamIDLobby = lobby.m_SteamID }), FakeSteam.ChatDelay); return true; }
        // (R1223: the public rooms' calls. Nobody in the simulation opens one.)
        public static bool SetLobbyType(CSteamID id, ELobbyType type) => false;
        public static bool SetLobbyMemberLimit(CSteamID id, int limit) => false;
        public static bool SetLobbyJoinable(CSteamID id, bool value) { var l = FakeSteam.Get(id); if (l == null || l.Owner != FakeSteam.User) return false; l.Joinable = value; return true; }
        // A room's data for someone who is not in it: the answer comes a moment later (success while the room is there,
        // and GetLobbyData then reads the room as it was when asked).
        public static bool RequestLobbyData(CSteamID id)
        {
            ulong user = FakeSteam.User, lobby = id.m_SteamID;
            var l = FakeSteam.Get(id); var snap = l?.SearchData;
            FakeSteam.Enqueue(user, () =>
            {
                bool there = FakeSteam.Lobbies.ContainsKey(lobby);
                if (there && snap != null) { if (!FakeSteam.Seen.TryGetValue(user, out var seen)) FakeSteam.Seen[user] = seen = new Dictionary<ulong, Dictionary<string, string>>(); seen[lobby] = snap; }
                FakeSteam.Raise(user, new LobbyDataUpdate_t { m_ulSteamIDLobby = lobby, m_ulSteamIDMember = lobby, m_bSuccess = (byte)(there ? 1 : 0) });
            }, Math.Max(FakeSteam.SearchDelayMin, 0.05f));
            return true;
        }
        public static bool SetLobbyOwner(CSteamID id, CSteamID owner)
        {
            var l = FakeSteam.Get(id); if (l == null || l.Owner != FakeSteam.User || !l.Members.Contains(owner.m_SteamID)) return false;
            if (FakeSteam.OwnerDelay <= 0) { l.Owner = owner.m_SteamID; return true; }
            // Asking again for the same new owner does not restart Steam's clock.
            if (l.OwnerAt < 0 || l.OwnerTo != owner.m_SteamID) { l.OwnerTo = owner.m_SteamID; l.OwnerAt = UnityEngine.Time.realtimeSinceStartup + FakeSteam.OwnerDelay; FakeSteam.Track(l); }
            return true;
        }
        public static SteamAPICall_t CreateLobby(ELobbyType type, int limit) => FakeSteam.Create(type, limit);
        public static SteamAPICall_t JoinLobby(CSteamID id)
        {
            var l = FakeSteam.Get(id);
            var answer = l == null ? EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist
                : FakeSteam.Denied.Contains(FakeSteam.User) || !l.Joinable ? EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed
                : l.Members.Count >= l.Limit && !l.Members.Contains(FakeSteam.User) ? EChatRoomEnterResponse.k_EChatRoomEnterResponseFull
                : EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            bool match = FakeSteam.MatchRooms.Contains(id.m_SteamID);
            if (match)
            {
                FakeSteam.JoinsMatch++;
                string how = "ok";
                if (answer == EChatRoomEnterResponse.k_EChatRoomEnterResponseFull) { FakeSteam.JoinsMatchFull++; how = "full"; }
                else if (answer == EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed) { FakeSteam.JoinsMatchNotAllowed++; how = "denied"; }
                else if (answer == EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist) { FakeSteam.JoinsMatchGone++; how = "gone"; }
                FakeSteam.Hook?.Invoke("join:" + how, FakeSteam.User);
            }
            else { FakeSteam.JoinsOther++; if (answer != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess) FakeSteam.JoinsOtherRefused++; }
            if (answer == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess && !l.Members.Contains(FakeSteam.User))
            {
                l.Members.Add(FakeSteam.User); FakeSteam.Invalidate(); l.MemberLog.Add((UnityEngine.Time.realtimeSinceStartup, FakeSteam.User, true)); FakeSteam.Track(l);
                FakeSteam.Log(l.Id, $"{FakeSteam.P(FakeSteam.User)} 들어옴 ({l.Members.Count}명)");
                if (l.Members.Count > FakeSteam.PeakMembers) FakeSteam.PeakMembers = l.Members.Count;
            }
            return FakeSteam.Result(new LobbyEnter_t { m_EChatRoomEnterResponse = (uint)answer }, Between(FakeSteam.JoinDelayMin, FakeSteam.JoinDelayMax));
        }
        static float Between(float a, float b) => a + (float)UnityEngine.Random.Rng.NextDouble() * (b - a);
        public static void LeaveLobby(CSteamID id)
        {
            var l = FakeSteam.Get(id); if (l == null || !l.Members.Contains(FakeSteam.User)) return;
            l.Members.Remove(FakeSteam.User); FakeSteam.Invalidate(); l.MemberLog.Add((UnityEngine.Time.realtimeSinceStartup, FakeSteam.User, false)); FakeSteam.Track(l);
            FakeSteam.Log(l.Id, $"{FakeSteam.P(FakeSteam.User)} 나감 ({l.Members.Count}명)");
            if (l.Owner == FakeSteam.User) { l.Owner = l.Members.FirstOrDefault(); FakeSteam.Log(l.Id, $"주인 → {FakeSteam.P(l.Owner)} (주인이 나가 Steam이 넘김)"); }
            if (l.Members.Count == 0) { l.Gone = true; FakeSteam.Lobbies.Remove(l.Id); FakeSteam.Drop(l); }
        }
        public static void AddRequestLobbyListStringFilter(string key, string value, ELobbyComparison comparison) => FakeSteam.Filters[key] = value;
        public static void AddRequestLobbyListFilterSlotsAvailable(int n) => FakeSteam.RequiredSlots = n;
        public static void AddRequestLobbyListNearValueFilter(string key, int value) { }
        public static void AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter f) { }
        public static void AddRequestLobbyListResultCountFilter(int n) => FakeSteam.RequestedCount = n;
        public static SteamAPICall_t RequestLobbyList()
        {
            var found = FakeSteam.Search();
            int cap = Math.Min(FakeSteam.ResultCap, FakeSteam.RequestedCount > 0 ? FakeSteam.RequestedCount : FakeSteam.ResultCap);
            FakeSteam.Searches++; FakeSteam.SearchResultsTotal += found.Count;
            if (FakeSteam.Filters.TryGetValue("kind", out string kind) && kind == "match") FakeSteam.Hook?.Invoke("search", FakeSteam.User);
            if (found.Count > cap)
            {
                FakeSteam.SearchesCapped++;
                found = FakeSteam.Order == ResultOrder.Oldest ? found.OrderBy(x => x).Take(cap).ToList()
                      : FakeSteam.Order == ResultOrder.Newest ? found.OrderByDescending(x => x).Take(cap).ToList()
                      : found.OrderBy(x => UnityEngine.Random.Rng.Next()).Take(cap).ToList();
            }
            // Steam's filters last for one search.
            FakeSteam.Filters.Clear(); FakeSteam.RequiredSlots = 0; FakeSteam.RequestedCount = 50;
            var data = found.Select(x => FakeSteam.Lobbies[x].SearchData).ToList();
            var call = FakeSteam.Result(new LobbyMatchList_t { m_nLobbiesMatching = (uint)found.Count }, Between(FakeSteam.SearchDelayMin, FakeSteam.SearchDelayMax));
            FakeSteam.Note(call.Value, FakeSteam.User, found, data);
            // R918: one search at a time - this one cancels the user's search still on its way.
            if (FakeSteam.OpenLists.TryGetValue(FakeSteam.User, out int open)) { FakeSteam.Superseded.Add(open); FakeSteam.SearchesSuperseded++; }
            FakeSteam.OpenLists[FakeSteam.User] = call.Value;
            return call;
        }
        public static CSteamID GetLobbyByIndex(int i) => new CSteamID(FakeSteam.SearchResults.TryGetValue(FakeSteam.User, out var list) && i >= 0 && i < list.Count ? list[i] : 0);
        public static bool SendLobbyChatMsg(CSteamID id, byte[] bytes, int length)
        {
            var l = FakeSteam.Get(id); if (l == null || !l.Members.Contains(FakeSteam.User)) return false;
            float now = UnityEngine.Time.realtimeSinceStartup;
            int old = 0; while (old < l.Chat.Count && now - l.Chat[old].Item3 > FakeSteam.ChatKeep) old++;
            if (old > 0) { l.Chat.RemoveRange(0, old); l.ChatBase += old; }
            int index = l.ChatBase + l.Chat.Count; l.Chat.Add((FakeSteam.User, bytes, now)); FakeSteam.ChatSent++;
            ulong room = l.Id;
            foreach (ulong user in l.Members.ToArray())
            {
                ulong peer = user;
                FakeSteam.Enqueue(peer, () =>
                {
                    if (FakeSteam.Handlers.TryGetValue(peer, out var h) && h.TryGetValue(typeof(LobbyChatMsg_t), out var a))
                        a(new LobbyChatMsg_t { m_ulSteamIDLobby = room, m_iChatID = (uint)index });
                }, FakeSteam.ChatDelay);
            }
            return true;
        }
        public static int GetLobbyChatEntry(CSteamID id, int index, out CSteamID sender, byte[] bytes, int max, out EChatEntryType type)
        {
            var l = FakeSteam.Get(id); type = EChatEntryType.k_EChatEntryTypeChatMsg;
            if (l != null) index -= l.ChatBase;
            if (l == null || index < 0 || index >= l.Chat.Count) { sender = new CSteamID(0); return 0; }
            var entry = l.Chat[index]; sender = new CSteamID(entry.Item1);
            int n = Math.Min(max, entry.Item2.Length); Array.Copy(entry.Item2, bytes, n); return n;
        }
    }
}
