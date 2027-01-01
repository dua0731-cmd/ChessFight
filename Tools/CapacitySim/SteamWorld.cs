// Capacity simulation: a Steam double for very large crowds, on .NET (the runtime Unity ships). The game's own SteamSession
// runs against it unchanged, one per waiting player. Outside Assets: never imported or shipped by Unity.
// Grown from Tools/MatchLoadSim/FakeSteamLoad.cs (R1035), which stays as it was: with the same settings the two give the same
// waits and refusals (the "old" preset; that is how this one is checked). What it adds:
//   - regions: a room belongs to its maker's region and a search sees the regions near the searcher's (distance filter);
//   - answers with long tails (lognormal), not only an even spread;
//   - Steam's own brakes: too many joins (answer 15), too many rooms made (result 25), searches too close together, room data
//     written faster than Steam sends it on;
//   - rooms left behind by a game that died, and Steam going away and coming back (outage);
//   - an index, so a search costs the rooms it returns and not all the rooms there are;
//   - what every player asked of Steam in any 10 and 60 seconds, to hold against limits Steam does not publish.
// Every number here is an assumption until it is measured on Steam.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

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
    public static class Random
    {
        public static System.Random Rng = new System.Random(1);
        public static float Range(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
        public static int Range(int a, int b) => b <= a ? a : Rng.Next(a, b);
    }
    public static class JsonUtility
    {
        static readonly JsonSerializerOptions options = new JsonSerializerOptions { IncludeFields = true };
        static readonly Dictionary<string, object> rosters = new Dictionary<string, object>();
        public static string ToJson(object o) => JsonSerializer.Serialize(o, o.GetType(), options);
        public static void Clear() => rosters.Clear();
        public static T FromJson<T>(string text)
        {
            if (string.IsNullOrEmpty(text)) return default;
            try
            {
                if (typeof(T).Name != "RosterData") return JsonSerializer.Deserialize<T>(text, options);
                if (rosters.TryGetValue(text, out object hit)) return (T)hit;
                var value = JsonSerializer.Deserialize<T>(text, options);
                if (rosters.Count > 50000) rosters.Clear();
                rosters[text] = value;
                return value;
            }
            catch (JsonException e) { throw new ArgumentException(e.Message); }
        }
    }
}

namespace Steamworks
{
    public struct CSteamID { public ulong m_SteamID; public CSteamID(ulong id) { m_SteamID = id; } }
    public struct SteamAPICall_t { public int Value; }
    public enum EResult { k_EResultOK = 1, k_EResultFail = 2, k_EResultNoConnection = 3, k_EResultAccessDenied = 15, k_EResultTimeout = 16, k_EResultLimitExceeded = 25, k_EResultRateLimitExceeded = 84 }
    public enum ESteamAPIInitResult { k_ESteamAPIInitResult_OK, k_ESteamAPIInitResult_FailedGeneric, k_ESteamAPIInitResult_NoSteamClient, k_ESteamAPIInitResult_VersionMismatch }
    public enum ELobbyType { k_ELobbyTypePrivate = 0, k_ELobbyTypeFriendsOnly = 1, k_ELobbyTypePublic = 2, k_ELobbyTypeInvisible = 3 }
    public enum ELobbyComparison { k_ELobbyComparisonEqualToOrLessThan = -2, k_ELobbyComparisonLessThan = -1, k_ELobbyComparisonEqual = 0, k_ELobbyComparisonGreaterThan = 1, k_ELobbyComparisonEqualToOrGreaterThan = 2, k_ELobbyComparisonNotEqual = 3 }
    public enum ELobbyDistanceFilter { k_ELobbyDistanceFilterClose = 0, k_ELobbyDistanceFilterDefault = 1, k_ELobbyDistanceFilterFar = 2, k_ELobbyDistanceFilterWorldwide = 3 }
    public enum EChatRoomEnterResponse
    {
        k_EChatRoomEnterResponseSuccess = 1, k_EChatRoomEnterResponseDoesntExist = 2, k_EChatRoomEnterResponseNotAllowed = 3,
        k_EChatRoomEnterResponseFull = 4, k_EChatRoomEnterResponseError = 5, k_EChatRoomEnterResponseBanned = 6,
        k_EChatRoomEnterResponseLimited = 7, k_EChatRoomEnterResponseRatelimitExceeded = 15,
    }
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
        readonly SimUser user;
        Callback(Action<T> action) { user = Steam.Me; user.Handlers[typeof(T)] = o => action((T)o); }
        public static Callback<T> Create(Action<T> action) => new Callback<T>(action);
        public void Dispose() { user.Handlers.Remove(typeof(T)); }
    }
    public sealed class CallResult<T> : IDisposable
    {
        public static CallResult<T> Create() => new CallResult<T>();
        public void Set(SteamAPICall_t call, Action<T, bool> callback)
        {
            var r = Steam.Results[call.Value]; Steam.Results.Remove(call.Value);
            var user = Steam.Me; int id = call.Value;
            Steam.Enqueue(user, () =>
            {
                if (r.Search != null)
                {
                    if (user.OpenList != id) return;            // a newer search cancelled this one: no answer ever
                    user.OpenList = 0;
                    if (!r.Failed) user.Took(r.Search);
                    if (r.Value == null) r.Value = new LobbyMatchList_t { m_nLobbiesMatching = (uint)r.Search.Count };
                }
                callback(r.Failed ? default : (T)r.Value, r.Failed);
            }, r.Delay);
        }
        public void Dispose() { }
    }

    // Shuffled: the same fifty for everybody, in an order that has nothing to do with the age of a room.
    public enum ResultOrder { Oldest, Newest, Random, Shuffled }

    // How long Steam takes: an even spread between two values, or a lognormal by its middle and its 90 % point.
    public sealed class Delay
    {
        readonly double a, b; readonly bool log; readonly double sigma;
        Delay(double a, double b, bool log) { this.a = a; this.b = b; this.log = log; sigma = log ? Math.Log(Math.Max(1.0001, b / a)) / 1.2816 : 0; }
        public static Delay Even(double min, double max) => new Delay(min, max, false);
        public static Delay Tail(double middle, double p90) => new Delay(middle, p90, true);
        // "0.3" fixed, "0.3-1" even, "0.4~1.2" middle ~ 90 %.
        public double SlowShare, SlowAt;   // this share of the answers comes late: SlowAt ~ SlowAt + 4 s (`...!0.05@20.5`)
        public static Delay Parse(string s)
        {
            if (s.Contains("!")) { var q = s.Split('!'); var w = q[1].Split('@'); var made = Parse(q[0]); made.SlowShare = double.Parse(w[0], CultureInfo.InvariantCulture); made.SlowAt = double.Parse(w[1], CultureInfo.InvariantCulture); return made; }
            double d(string x) => double.Parse(x, CultureInfo.InvariantCulture);
            if (s.Contains("~")) { var p = s.Split('~'); return Tail(d(p[0]), d(p[1])); }
            if (s.Contains("-")) { var p = s.Split('-'); return Even(d(p[0]), d(p[1])); }
            return Even(d(s), d(s));
        }
        public float Next()
        {
            var rng = UnityEngine.Random.Rng;
            if (SlowShare > 0 && rng.NextDouble() < SlowShare) return (float)(SlowAt + rng.NextDouble() * 4);
            if (!log) return (float)(a + (b > a ? rng.NextDouble() * (b - a) : 0));
            double u = 1 - rng.NextDouble(), v = rng.NextDouble();
            double z = Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
            if (Steam.PersonShare > 0 && Steam.Me != null) z = Math.Sqrt(Steam.PersonShare) * Steam.Me.Slowness + Math.Sqrt(1 - Steam.PersonShare) * z;   // part of it is the person's own line, slow or fast in every call
            return (float)Math.Min(Steam.Uncut ? 600 : 19, Math.Max(0.02, a * Math.Exp(sigma * z)));   // Uncut: also longer than the 20 s after which the game gives up
        }
        public override string ToString() => log ? $"{a}~{b}" : $"{a}-{b}";
    }

    // One Steam account.
    public sealed class SimUser
    {
        public readonly ulong Id; public int Region;
        public SimUser(ulong id, int region) { Id = id; Region = region; ulong h = Steam.Hash(id), g = Steam.Hash(h); Slowness = Math.Sqrt(-2 * Math.Log(1 - (h >> 11) / 9007199254740992.0)) * Math.Cos(2 * Math.PI * ((g >> 11) / 9007199254740992.0)); }
        public readonly double Slowness;   // a normal draw of its own (Steam.PersonShare)
        public readonly Dictionary<Type, Action<object>> Handlers = new Dictionary<Type, Action<object>>();
        public readonly List<(float at, Action action)> Pending = new List<(float, Action)>();
        public Dictionary<ulong, Dictionary<string, string>> Seen;
        public readonly HashSet<ulong> Been = new HashSet<ulong>();   // rooms it has stood in (kept only for headseen=1)
        public List<ulong> SearchResults;
        public int OpenList;
        public readonly Dictionary<ulong, bool> OnTheWay = new Dictionary<ulong, bool>();     // joins Steam has not worked out yet (half=1): true when left again meanwhile
        public bool LoggedOff;
        public float FrameAt = -1, FrameDue, MemberFrameAt = -1, MemberFrameDue; public ulong FrameLobby, MemberFrameLobby;
        public float WroteUpTo = -100;             // when the last thing it wrote arrives
        public int In, MaxIn;                       // rooms of any kind it stands in at once
        public string Ping;
        public int Place = -1; public double Home;     // where it lives (world=, World.cs); -1: nobody's Steam has measured anything
        // What it asked of Steam, and the most of it in any 10 / 60 seconds.
        public readonly Use Joins = new Use(), Searches = new Use(), Creates = new Use(), Writes = new Use(), Chats = new Use();
        public float LastSearch = -100; public List<Found> LastFound;
        public Dictionary<ulong, (int people, int max)> Counts;   // how many stood in each room of the last answers, and its limit (Steam's answer carries both)
        public int Denied15, Denied25, SearchDenied;
        public void Took(List<Found> list)
        {
            SearchResults = new List<ulong>(list.Count);
            if (Seen == null) Seen = new Dictionary<ulong, Dictionary<string, string>>(); else if (Seen.Count > 80) Seen.Clear();
            if (Counts == null) Counts = new Dictionary<ulong, (int, int)>(); else if (Counts.Count > 80) Counts.Clear();
            foreach (var f in list) { SearchResults.Add(f.Id); Seen[f.Id] = f.Data; Counts[f.Id] = (f.People, f.Max); }
        }
    }
    public sealed class Use
    {
        readonly Queue<float> last = new Queue<float>(); public readonly Queue<float> Passed = new Queue<float>();
        public int Total, Most10, Most60; public float Blocked = -1;
        public void Add(float now)
        {
            Total++; last.Enqueue(now);
            while (last.Count > 0 && now - last.Peek() > 60) last.Dequeue();
            if (last.Count > Most60) Most60 = last.Count;
            int n = 0; foreach (float t in last) if (now - t <= 10) n++;
            if (n > Most10) Most10 = n;
        }
        public int Within(float now, float window) { int n = 0; foreach (float t in last) if (now - t < window) n++; return n; }
    }
    public struct Found { public ulong Id; public Dictionary<string, string> Data; public int People, Max; }
    // Steam's brake on one kind of call: at most N within Window seconds (0: none). It counts every try, those it turned away too; "soft": only those it let through.
    public sealed class Brake
    {
        public int N; public float Window = 10, Penalty; public bool Soft;    // Penalty: once over, nothing passes for so many seconds
        public static Brake Parse(string s) { var p = s.Split('/'); return new Brake { N = int.Parse(p[0]), Window = p.Length > 1 ? float.Parse(p[1], CultureInfo.InvariantCulture) : 10, Soft = p.Length > 2 && p[2] == "soft", Penalty = p.Length > 2 && p[2] != "soft" ? float.Parse(p[2], CultureInfo.InvariantCulture) : 0 }; }
        public bool Hits(Use use, float now)
        {
            if (N <= 0) return false;
            if (Penalty > 0) { if (now < use.Blocked) return true; if (use.Within(now, Window) < N) return false; use.Blocked = now + Penalty; return true; }
            if (!Soft) return use.Within(now, Window) >= N;
            if (use.Passed.Count > 0) while (use.Passed.Count > 0 && now - use.Passed.Peek() >= Window) use.Passed.Dequeue();
            if (use.Passed.Count >= N) return true;
            use.Passed.Enqueue(now); return false;
        }
        public override string ToString() => N == 0 ? "-" : $"{N}/{Window}";
    }

    public static class Steam
    {
        public sealed class Lobby
        {
            public ulong Id, Owner; public int Limit, Region; public bool Joinable = true, IsMatch, IsYard; public ELobbyType Type; public float Created, ChatAt = -100;
            public readonly List<ulong> Members = new List<ulong>(4);
            public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
            public Dictionary<string, string> Snap;      // Data as a search answer carries it (fresh=1), made anew after a change
            public Dictionary<string, string> Listed => Fresh ? Snap ??= new Dictionary<string, string>(Data) : SearchData;
            public Dictionary<string, string> SearchData = new Dictionary<string, string>();
            public Dictionary<(ulong, string), string> MemberData = new Dictionary<(ulong, string), string>();
            public readonly Queue<(ulong by, string key, string value, float at)> MemberWrites = new Queue<(ulong, string, string, float)>();
            public readonly List<(ulong, byte[], float)> Chat = new List<(ulong, byte[], float)>();
            public int ChatBase;
            public readonly List<(ulong by, string key, string value, float at)> Writes = new List<(ulong, string, string, float)>();
            public readonly Queue<(string key, string value, float at)> SearchWrites = new Queue<(string, string, float)>();
            public readonly List<(float at, ulong id, bool joined)> MemberLog = new List<(float, ulong, bool)>();
            public ulong OwnerTo; public float OwnerAt = -1, FlushAt = -1, LastMemberAt = -1;
            public int Bytes, PeakBytes;
            public Bucket Bucket; public int BucketAt;
            public bool Gone, Busy; public readonly Queue<(float at, bool open)> DoorLog = new Queue<(float, bool)>(); public bool DoorSeen = true;
            // For the driver: the roster read last (TwoRooms), and the number a near-value search sorts by.
            public string RosterText; public ulong[] RosterIds; public int Near;
            // Members as the search index has them (slot filter): the count a moment ago.
            public readonly Queue<(float at, int count)> CountLog = new Queue<(float, int)>(); public int CountSeen = 1;
        }
        // Rooms a search can find, by region and what every search asks of them.
        public sealed class Bucket { public readonly List<Lobby> Items = new List<Lobby>(); public readonly SortedList<ulong, Lobby> Sorted; }

        // ---- settings ----
        public static Delay DataDelay = Delay.Even(.5, .5), MemberDataDelay = Delay.Even(.3, .3), OwnerDelay = Delay.Even(1, 1), ChatDelay = Delay.Even(.15, .15);
        public static Delay SearchDelay = Delay.Even(.3, 1), JoinDelay = Delay.Even(.2, .6), CreateDelay = Delay.Even(.3, .8);
        public static bool Ordered = true, OneFrame;
        public static bool Uncut = false;
        public static double PersonShare = 0;
        public static ulong Hash(ulong x) { x += 0x9E3779B97F4A7C15UL; x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL; x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL; return x ^ (x >> 31); }
        public static float MemberViewDelay = .3f, SearchLag = 1.5f, SlotLag = 0, DataGap = 0;
        public static int Headcount;   // not 0: Steam says this many people for every room of an answer, whatever is true
        public static bool HeadSeen;   // with Headcount: but the truth for a room this player has stood in before
        public static int ResultCap = 50; public static float DoorLag = 0; public static bool PartLate, AllLate;
        public static ResultOrder Order = ResultOrder.Oldest;
        public const int DataLimit = 8192;
        public static Brake JoinBrake = new Brake(), CreateBrake = new Brake();
        public static float SearchGap = 0; public static bool SearchGapFails = false;     // a search sooner than this after the last: fails, or answers with the last list
        public static double FlickerShare = 0;    // so many searches come back nearly empty (one room in eight), as players of other games saw
        public static double CreateFailShare = 0, SearchFailShare = 0, JoinFailShare = 0;   // Steam answering with an error now and then
        // Regions: how far apart (0 = same); Default sees up to NearBy.
        public static double[,] Distance = new double[1, 1]; public static int Regions = 1;
        public static readonly double[] Reach = { 0, 1, 2, 99 };   // Close, Default, Far, Worldwide

        // ---- state ----
        public static SimUser Me;
        public static ulong User => Me.Id;
        public static readonly Dictionary<ulong, SimUser> Users = new Dictionary<ulong, SimUser>();
        public static readonly Dictionary<ulong, Lobby> Lobbies = new Dictionary<ulong, Lobby>();
        public sealed class Answer { public object Value; public float Delay; public bool Failed; public List<Found> Search; }
        public static readonly Dictionary<int, Answer> Results = new Dictionary<int, Answer>();
        static readonly Dictionary<string, Bucket>[] buckets = new Dictionary<string, Bucket>[64];
        static readonly List<Lobby> busy = new List<Lobby>();
        static ulong nextLobby; static int nextCall;
        public static bool Down;      // Steam is away (outage)

        // ---- the search being put together ----
        public static readonly List<(string key, string value)> Filters = new List<(string, string)>();
        public static readonly List<(string key, int value, ELobbyComparison how)> Numbers = new List<(string, int, ELobbyComparison)>();
        public static readonly List<(string key, int value)> Nears = new List<(string, int)>();
        public static int RequiredSlots, RequestedCount = 50; public static ELobbyDistanceFilter Far = ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault;

        // ---- counters ----
        public static long Searches, SearchesMatch, SearchesCapped, SearchesSuperseded, SearchResultsTotal, SearchesFailed;
        public static long JoinsMatch, JoinsMatchFull, JoinsMatchNotAllowed, JoinsMatchGone, JoinsMatch15, JoinsYard, JoinsYardRefused, JoinsOther, JoinsOtherRefused;
        public static long WritesLost, WritesTooBig, WritesOwnerless, WritesSent, ChatSent, Creates, CreatesMatch, CreatesYard, CreatesRefused;
        public static int PeakBytes, PeakMembers, PeakLobbies;
        public const float ChatKeep = 10f;
        public static bool Tracing;
        // A waiting room that searches still find ("open") while the host its data names is not in it.
        public static bool Ghosts; public static long JoinsOrphan;
        public static bool Orphan(Lobby l) => l.IsMatch && l.Members.Count > 0 && l.Data.TryGetValue("open", out string o) && o == "1" && l.Data.TryGetValue("phase", out string p) && p == "waiting" &&
            l.Data.TryGetValue("host", out string h) && ulong.TryParse(h, out ulong id) && !l.Members.Contains(id);
        public static readonly Dictionary<ulong, List<string>> Trace = new Dictionary<ulong, List<string>>();
        static readonly HashSet<string> TracedKeys = new HashSet<string> { "host", "phase", "open", "starters", "roster", "resv", "fit", "free0", "free1", "wepoch", "manager" };
        static string KeyKind(string key) => key.StartsWith("grant_", StringComparison.Ordinal) ? "grant_*" : key;
        public static void Log(Lobby l, string what)
        {
            if (!Tracing || (!l.IsMatch && l.Type != ELobbyType.k_ELobbyTypePublic)) return;
            if (!Trace.TryGetValue(l.Id, out var list)) Trace[l.Id] = list = new List<string>();
            if (list.Count < 4000) list.Add($"{Now,7:0.00} {what}");
        }
        public static string P(ulong user) => "P" + (user % 1000000);

        static float Now => UnityEngine.Time.realtimeSinceStartup;

        public static void Reset(int seed)
        {
            nextLobby = 109775240000000000UL; nextCall = 0;
            for (int i = 0; i < buckets.Length; i++) buckets[i] = new Dictionary<string, Bucket>();
            UnityEngine.Time.realtimeSinceStartup = 0; UnityEngine.Random.Rng = new System.Random(seed);
        }

        // ---- time ----
        public static void Advance()
        {
            float now = Now;
            while (server.TryPeek(out var work, out var due) && due.Item1 <= now) { server.Dequeue(); work(); }
            for (int i = 0; i < busy.Count;)
            {
                var l = busy[i];
                if (!l.Gone) Land(l, now);
                bool idle = l.Gone || (l.OwnerAt < 0 && l.Writes.Count == 0 && l.MemberWrites.Count == 0 && l.SearchWrites.Count == 0 && l.CountLog.Count == 0 && l.DoorLog.Count == 0 &&
                    (l.MemberLog.Count == 0 || now - l.MemberLog[l.MemberLog.Count - 1].at > MemberViewDelay));
                if (idle) { l.MemberLog.Clear(); l.Busy = false; busy[i] = busy[busy.Count - 1]; busy.RemoveAt(busy.Count - 1); }
                else i++;
            }
        }
        public static void Track(Lobby l) { if (!l.Busy) { l.Busy = true; busy.Add(l); } }
        static void Land(Lobby l, float now)
        {
            if (l.OwnerAt >= 0 && now >= l.OwnerAt)
            {
                l.OwnerAt = -1;
                if (l.Members.Contains(l.OwnerTo)) { if (Tracing) Log(l, $"주인 {P(l.Owner)} → {P(l.OwnerTo)} (SetLobbyOwner)"); l.Owner = l.OwnerTo; }
                else if (Tracing) Log(l, $"주인 넘기기 실패: {P(l.OwnerTo)} 님이 방에 없음");
            }
            int landed = 0;
            while (landed < l.Writes.Count && now >= l.Writes[landed].at)
            {
                var w = l.Writes[landed++];
                if (w.by != l.Owner) { WritesLost++; if (Tracing && TracedKeys.Contains(KeyKind(w.key))) Log(l, $"사라진 쓰기 {w.key}={Short(w.value)} ({P(w.by)}, 주인 {P(l.Owner)})"); continue; }
                if (Tracing && TracedKeys.Contains(w.key)) Log(l, $"{w.key}={Short(w.value)} ({P(w.by)})");
                Put(l, w.key, w.value, now);
            }
            if (landed > 0) l.Writes.RemoveRange(0, landed);
            while (l.MemberWrites.Count > 0 && now >= l.MemberWrites.Peek().at)
            {
                var w = l.MemberWrites.Dequeue();
                if (l.Members.Contains(w.by)) l.MemberData[(w.by, w.key)] = w.value;
            }
            while (l.CountLog.Count > 0 && now >= l.CountLog.Peek().at) l.CountSeen = l.CountLog.Dequeue().count;
            while (l.DoorLog.Count > 0 && now >= l.DoorLog.Peek().at) l.DoorSeen = l.DoorLog.Dequeue().open;
            if (l.SearchWrites.Count > 0 && now >= l.SearchWrites.Peek().at)
            {
                var data = new Dictionary<string, string>(l.SearchData);
                while (l.SearchWrites.Count > 0 && now >= l.SearchWrites.Peek().at)
                { var w = l.SearchWrites.Dequeue(); if (w.value == null) data.Remove(w.key); else data[w.key] = w.value; }
                l.SearchData = data; Rebucket(l);
            }
        }
        static string Short(string v) => v == null ? "(지움)" : v.Length > 160 ? v.Substring(0, 160) : v;
        static void Put(Lobby l, string key, string value, float now)
        {
            l.Snap = null;
            if (value == null) { if (l.Data.Remove(key, out var was)) l.Bytes -= Bytes(key) + Bytes(was); }
            else { if (l.Data.TryGetValue(key, out var was)) l.Bytes -= Bytes(key) + Bytes(was); l.Data[key] = value; l.Bytes += Bytes(key) + Bytes(value); }
            if (key == "kind") { l.IsMatch = value == "match"; l.IsYard = value == "yard"; }
            if (l.Bytes > PeakBytes) PeakBytes = l.Bytes;
            if (l.Type == ELobbyType.k_ELobbyTypePrivate) return;         // never searched: nothing to index
            if (SearchLag <= 0) { var data = new Dictionary<string, string>(l.SearchData); if (value == null) data.Remove(key); else data[key] = value; l.SearchData = data; Rebucket(l); }
            else { l.SearchWrites.Enqueue((key, value, now + SearchLag)); Track(l); }
        }
        static int Bytes(string s) => string.IsNullOrEmpty(s) ? 0 : Encoding.UTF8.GetByteCount(s);
        static string Of(Dictionary<string, string> d, string key) => d.TryGetValue(key, out var v) ? v : "";
        public static string BucketKey(string kind, string mode, string size, string open, string priv) => kind + "|" + mode + "|" + size + "|" + open + "|" + priv;
        static void Rebucket(Lobby l)
        {
            Bucket to = null;
            if (!l.Gone && (l.Type == ELobbyType.k_ELobbyTypePublic || l.Type == ELobbyType.k_ELobbyTypeInvisible))
            {
                var d = l.SearchData; string kind = Of(d, "kind");
                if (kind != "")
                {
                    string key = BucketKey(kind, Of(d, "mode"), Of(d, "size"), Of(d, "open"), Of(d, "private"));
                    var map = buckets[l.Region];
                    if (!map.TryGetValue(key, out to)) map[key] = to = new Bucket();
                    if (NearKey != "" && d.TryGetValue(NearKey, out var near) && int.TryParse(near, out int n)) l.Near = n;
                }
            }
            if (to == l.Bucket) return;
            Unbucket(l);
            l.Bucket = to;
            if (to != null) { l.BucketAt = to.Items.Count; to.Items.Add(l); }
        }
        public static string NearKey = "";
        static void Unbucket(Lobby l)
        {
            if (l.Bucket == null) return;
            var items = l.Bucket.Items; int last = items.Count - 1;
            items[l.BucketAt] = items[last]; items[l.BucketAt].BucketAt = l.BucketAt; items.RemoveAt(last);
            l.Bucket = null;
        }
        public static int Open(int region, string mode, string size) => buckets[region].TryGetValue(BucketKey("match", mode, size, "1", "0"), out var b) ? b.Items.Count : 0;

        // Waking: the driver runs a session the moment an answer is due, not only at its own look (the game looks every frame).
        // HalfWay: Steam works a call out half way through its time, not at the moment it was made.
        // Fresh: a search answer carries the rooms' data as it stands at Steam (measured: 0.4 ~ 0.6 s old), while the filters go by the older index (0.7 ~ 1.4 s).
        public static bool Fresh = true, Waking = true, HalfWay = true;
        public static readonly PriorityQueue<SimUser, float> Wakes = new PriorityQueue<SimUser, float>();
        static readonly PriorityQueue<Action, (float, long)> server = new PriorityQueue<Action, (float, long)>(); static long serverNext;
        static void AtServer(SimUser user, float delay, Action action)
        {
            if (!HalfWay) { action(); return; }
            server.Enqueue(() => { var was = Me; Me = user; Invalidate(); action(); Me = was; Invalidate(); }, (Now + delay * .5f, serverNext++));
        }
        public static void Enqueue(SimUser user, Action action, float delay) { user.Pending.Add((Now + delay, action)); if (Waking) Wakes.Enqueue(user, Now + delay); }
        static readonly List<(float at, Action action)> due = new List<(float, Action)>();
        public static void Dispatch()
        {
            var q = Me.Pending; if (q.Count == 0) return;
            float now = Now; int keep = 0;
            List<(float at, Action action)> now_ = null;
            for (int i = 0; i < q.Count; i++)
            {
                if (q[i].at <= now) (now_ ??= new List<(float, Action)>(2)).Add(q[i]);
                else q[keep++] = q[i];
            }
            if (now_ == null) return;
            q.RemoveRange(keep, q.Count - keep);
            if (now_.Count > 1) now_ = now_.OrderBy(e => e.at).ToList();   // stable: in the order they fell due
            foreach (var e in now_) e.action();
        }
        public static void Raise<T>(ulong user, T value) { if (Users.TryGetValue(user, out var u) && u.Handlers.TryGetValue(typeof(T), out var a)) a(value); }

        // ---- a game that dies / leaves ----
        public static void Crash(SimUser user, IEnumerable<ulong> rooms)
        {
            foreach (ulong id in rooms.ToList()) if (Lobbies.TryGetValue(id, out var l) && l.Members.Contains(user.Id)) Remove(l, user.Id, "게임 꺼져 Steam이 방에서 뺌");
            Forget(user);
        }
        public static void Forget(SimUser user) { user.Handlers.Clear(); user.Pending.Clear(); user.Seen = null; user.SearchResults = null; user.LastFound = null; Users.Remove(user.Id); }
        public static void Remove(Lobby l, ulong user, string why)
        {
            if (!l.Members.Remove(user)) return;
            Invalidate();
            if (Users.TryGetValue(user, out var u)) u.In--;
            l.MemberLog.Add((Now, user, false)); Counted(l); Track(l);
            if (Tracing) Log(l, $"{P(user)} {why} ({l.Members.Count}명)");
            if (l.Owner == user) { l.Owner = l.Members.Count > 0 ? l.Members[0] : 0; if (Tracing) Log(l, $"주인 → {P(l.Owner)}"); }
            if (l.Members.Count == 0) { l.Gone = true; Unbucket(l); Lobbies.Remove(l.Id); }
        }
        // Every room gone at once (Steam's matchmaking servers restarted).
        public static void Wipe()
        {
            foreach (var l in Lobbies.Values.ToList()) { foreach (ulong m in l.Members) if (Users.TryGetValue(m, out var u)) u.In--; l.Members.Clear(); l.Gone = true; Unbucket(l); }
            Lobbies.Clear(); Invalidate();
        }
        static void Counted(Lobby l) { if (SlotLag > 0) { l.CountLog.Enqueue((Now + SlotLag, l.Members.Count)); Track(l); } else l.CountSeen = l.Members.Count; }

        // ---- calls ----
        public static SteamAPICall_t Result(object value, float delay, bool failed = false, List<Found> search = null)
        { int id = ++nextCall; Results[id] = new Answer { Value = value, Delay = delay, Failed = failed, Search = search }; return new SteamAPICall_t { Value = id }; }
        static ulong lastId; static Lobby lastLobby;
        public static Lobby Get(CSteamID id)
        {
            if (id.m_SteamID == lastId && lastLobby != null && !lastLobby.Gone) return lastLobby;
            if (!Lobbies.TryGetValue(id.m_SteamID, out var l)) return null;
            lastId = l.Id; lastLobby = l; return l;
        }
        public static SteamAPICall_t Create(ELobbyType type, int limit)
        {
            float now = Now, delay = CreateDelay.Next();
            bool brake = CreateBrake.Hits(Me.Creates, now); Me.Creates.Add(now);
            if (Down) return Result(new LobbyCreated_t { m_eResult = EResult.k_EResultNoConnection }, delay);
            if (brake) { Me.Denied25++; CreatesRefused++; return Result(new LobbyCreated_t { m_eResult = EResult.k_EResultLimitExceeded }, delay); }
            if (CreateFailShare > 0 && UnityEngine.Random.Rng.NextDouble() < CreateFailShare) { CreatesRefused++; return Result(new LobbyCreated_t { m_eResult = EResult.k_EResultTimeout }, delay); }
            ulong id = ++nextLobby; var l = new Lobby { Id = id, Owner = User, Limit = limit, Type = type, Created = now, Region = Me.Region };
            l.Members.Add(User); if (HeadSeen) Me.Been.Add(id); Lobbies[id] = l; Creates++; Me.In++; if (Me.In > Me.MaxIn) Me.MaxIn = Me.In;
            if (type == ELobbyType.k_ELobbyTypePublic) CreatesMatch++; else if (type == ELobbyType.k_ELobbyTypeInvisible) CreatesYard++;
            if (Lobbies.Count > PeakLobbies) PeakLobbies = Lobbies.Count;
            return Result(new LobbyCreated_t { m_ulSteamIDLobby = id, m_eResult = EResult.k_EResultOK }, delay);
        }
        public static SteamAPICall_t Join(ulong id)
        {
            float now = Now, delay = JoinDelay.Next();
            bool brake = JoinBrake.Hits(Me.Joins, now); Me.Joins.Add(now);
            if (Down) return Result(null, delay, true);
            if (JoinFailShare > 0 && UnityEngine.Random.Rng.NextDouble() < JoinFailShare) return Result(null, delay, true);
            var reply = new LobbyEnter_t(); var call = Result(reply, delay); var held = Results[call.Value]; var asker = Me;
            if (HalfWay) asker.OnTheWay[id] = false;
            AtServer(asker, delay, () => { held.Value = Enter(id, brake); if (HalfWay && asker.OnTheWay.Remove(id, out bool left) && left && Lobbies.TryGetValue(id, out var l) && l.Members.Contains(asker.Id)) Remove(l, asker.Id, "들어가는 도중에 나감"); }); return call;
        }
        public static Action<ulong, bool> OnTry;    // a call for a match room was answered (who, let in)
        static LobbyEnter_t Enter(ulong id, bool brake)
        {
            float now = Now; Lobbies.TryGetValue(id, out var l);
            var answer = brake ? EChatRoomEnterResponse.k_EChatRoomEnterResponseRatelimitExceeded
                : l == null ? EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist
                : !l.Joinable ? EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed
                : l.Members.Count >= l.Limit && !l.Members.Contains(User) ? EChatRoomEnterResponse.k_EChatRoomEnterResponseFull
                : EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            bool ok = answer == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            bool match = l != null ? l.Type == ELobbyType.k_ELobbyTypePublic : Me.SearchResults != null && Me.SearchResults.Contains(id);
            if (match)
            {
                JoinsMatch++;
                if (answer == EChatRoomEnterResponse.k_EChatRoomEnterResponseFull) JoinsMatchFull++;
                else if (answer == EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed) JoinsMatchNotAllowed++;
                else if (answer == EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist) JoinsMatchGone++;
                else if (brake) JoinsMatch15++;
            }
            else if (l != null && l.Type == ELobbyType.k_ELobbyTypeInvisible) { JoinsYard++; if (!ok) JoinsYardRefused++; }
            else { JoinsOther++; if (!ok) JoinsOtherRefused++; }
            if (brake) Me.Denied15++;
            if (match) OnTry?.Invoke(User, ok);
            if (Ghosts && ok && match && !l.Members.Contains(User) && Orphan(l)) JoinsOrphan++;
            if (Tracing && l != null) Log(l, $"{P(User)} 입장 시도 → {(int)answer} ({l.Members.Count}/{l.Limit}명, 입장 {(l.Joinable ? "열림" : "막힘")})");
            if (ok && !l.Members.Contains(User))
            {
                l.Members.Add(User); if (HeadSeen) Me.Been.Add(l.Id); Invalidate(); l.MemberLog.Add((now, User, true)); Counted(l); Track(l);
                Me.In++; if (Me.In > Me.MaxIn) Me.MaxIn = Me.In;
                if (Tracing) Log(l, $"{P(User)} 들어옴 ({l.Members.Count}명)");
                if (l.Members.Count > PeakMembers) PeakMembers = l.Members.Count;
            }
            return new LobbyEnter_t { m_EChatRoomEnterResponse = (uint)answer };
        }

        // The member list as this player sees it now: the last MemberViewDelay's comings and goings are not there yet.
        static readonly List<ulong> view = new List<ulong>(); static Lobby viewLobby; static SimUser viewUser; static float viewAt = -1;
        public static List<ulong> Listed(Lobby l)
        {
            float now = Now;
            if (viewLobby == l && viewUser == Me && viewAt == now) return view;
            view.Clear(); view.AddRange(l.Members); viewLobby = l; viewUser = Me; viewAt = now;
            if (MemberViewDelay <= 0 || l.MemberLog.Count == 0) return view;
            for (int i = l.MemberLog.Count - 1; i >= 0; i--)
            {
                var e = l.MemberLog[i];
                if (now - e.at >= MemberViewDelay) break;
                if (e.id == Me.Id) continue;
                if (e.joined) view.Remove(e.id); else if (!view.Contains(e.id)) view.Add(e.id);
            }
            return view;
        }
        public static void Invalidate() { viewAt = -1; }

        static bool Passes(Lobby l)
        {
            if (!(DoorLag > 0 ? l.DoorSeen : l.Joinable) || l.Gone) return false;
            int inside = SlotLag > 0 ? l.CountSeen : l.Members.Count;
            if (l.Limit - inside < Math.Max(1, RequiredSlots)) return false;
            var d = l.SearchData;
            foreach (var f in Filters) if (!(PartLate && f.key == "part") && (!d.TryGetValue(f.key, out var v) || v != f.value)) return false;
            foreach (var f in Numbers)
            {
                if (!d.TryGetValue(f.key, out var v) || !int.TryParse(v, out int n)) return false;   // a room without the key is not returned
                bool ok = f.how == ELobbyComparison.k_ELobbyComparisonEqual ? n == f.value : f.how == ELobbyComparison.k_ELobbyComparisonEqualToOrGreaterThan ? n >= f.value
                    : f.how == ELobbyComparison.k_ELobbyComparisonGreaterThan ? n > f.value : f.how == ELobbyComparison.k_ELobbyComparisonEqualToOrLessThan ? n <= f.value
                    : f.how == ELobbyComparison.k_ELobbyComparisonLessThan ? n < f.value : n != f.value;
                if (!ok) return false;
            }
            return true;
        }
        static readonly List<Lobby> all = new List<Lobby>();
        public static SteamAPICall_t List()
        {
            float now = Now, delay = SearchDelay.Next();
            Searches++; Me.Searches.Add(now);
            string Filter(string key) { foreach (var f in Filters) if (f.key == key) return f.value; return ""; }
            string kind = Filter("kind"); if (kind == "match") SearchesMatch++;
            bool soon = SearchGap > 0 && now - Me.LastSearch < SearchGap;
            bool fail = Down || (soon && SearchGapFails) || (SearchFailShare > 0 && UnityEngine.Random.Rng.NextDouble() < SearchFailShare);
            var found = new List<Found>(8);
            if (soon) Me.SearchDenied++;
            if (fail) SearchesFailed++;
            else if (soon && Me.LastFound != null) found = Me.LastFound;
            else if (HalfWay)
            {
                var filters = Filters.ToList(); var numbers = Numbers.ToList(); var nears = Nears.ToList(); int slots = RequiredSlots, count = RequestedCount; var far = Far; var into = found;
                AtServer(Me, delay, () =>
                {
                    var (a, b, c, s0, n0, f0) = (Filters.ToList(), Numbers.ToList(), Nears.ToList(), RequiredSlots, RequestedCount, Far);
                    Filters.Clear(); Filters.AddRange(filters); Numbers.Clear(); Numbers.AddRange(numbers); Nears.Clear(); Nears.AddRange(nears); RequiredSlots = slots; RequestedCount = count; Far = far;
                    Look(into, kind);
                    Filters.Clear(); Filters.AddRange(a); Numbers.Clear(); Numbers.AddRange(b); Nears.Clear(); Nears.AddRange(c); RequiredSlots = s0; RequestedCount = n0; Far = f0;
                });
            }
            else Look(found, kind);
            SearchResultsTotal += found.Count;
            Filters.Clear(); Numbers.Clear(); Nears.Clear(); RequiredSlots = 0; RequestedCount = 50; Far = ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault;
            var call = Result(null, delay, fail, found);
            if (Me.OpenList != 0) SearchesSuperseded++;
            Me.OpenList = call.Value;
            return call;
        }
        // What an answer says of a room: its data and its head count as they stand at Steam (Fresh), or as the index has them.
        static Found Card(Lobby l) => new Found { Id = l.Id, Data = l.Listed, People = Headcount > 0 && !(HeadSeen && Me.Been.Contains(l.Id)) ? Headcount : Fresh || SlotLag <= 0 ? l.Members.Count : l.CountSeen, Max = l.Limit };
        static void Look(List<Found> found, string kind)
        {
            float now = Now; string Filter(string key) { foreach (var f in Filters) if (f.key == key) return f.value; return ""; }
            {
                int cap = Math.Min(ResultCap, RequestedCount > 0 ? RequestedCount : 50);
                string key = BucketKey(kind, Filter("mode"), Filter("size"), Filter("open"), Filter("private"));
                double reach = Reach[(int)Far];
                bool capped = false;
                if (AllLate)
                {
                    // first the oldest `cap` rooms anybody may walk into, whatever game mode or kind they are; the strings after that
                    int took = 0;
                    foreach (var l in Lobbies.Values.Where(x => !x.Gone && x.Joinable && (x.Type == ELobbyType.k_ELobbyTypePublic || x.Type == ELobbyType.k_ELobbyTypeInvisible) && x.Region == Me.Region && x.Limit - x.Members.Count >= Math.Max(1, RequiredSlots)).OrderBy(x => x.Id))
                    { if (took++ >= cap) { capped = true; break; } if (Passes(l)) found.Add(Card(l)); }
                    if (capped && kind == "match") SearchesCapped++;
                    Me.LastSearch = now; return;
                }
                // The nearest regions first, as Steam orders by distance.
                foreach (int region in RegionsFrom(Me.Region))
                {
                    if (Distance[Me.Region, region] > reach || capped) break;
                    if (!buckets[region].TryGetValue(key, out var b)) continue;
                    var items = b.Items; int n = items.Count;
                    if (Nears.Count > 0)
                    {
                        int v = Nears[0].value; all.Clear();
                        foreach (var l in items) if (Passes(l)) all.Add(l);
                        all.Sort((x, y) => { int c = Math.Abs(x.Near - v).CompareTo(Math.Abs(y.Near - v)); return c != 0 ? c : x.Id.CompareTo(y.Id); });
                        foreach (var l in all) { if (found.Count >= cap) { capped = true; break; } found.Add(Card(l)); }
                    }
                    else if (Order == ResultOrder.Random)
                    {
                        var rng = UnityEngine.Random.Rng;
                        for (int i = 0; i < n; i++)
                        {
                            int j = rng.Next(i, n);
                            if (j != i) { var t = items[i]; items[i] = items[j]; items[j] = t; items[i].BucketAt = i; items[j].BucketAt = j; }
                            if (!Passes(items[i])) continue;
                            if (found.Count >= cap) { capped = true; break; }
                            found.Add(Card(items[i]));
                        }
                    }
                    else
                    {
                        all.Clear(); foreach (var l in items) if (Passes(l)) all.Add(l);
                        if (Order == ResultOrder.Oldest) all.Sort((x, y) => x.Id.CompareTo(y.Id)); else if (Order == ResultOrder.Newest) all.Sort((x, y) => y.Id.CompareTo(x.Id)); else all.Sort((x, y) => Mixed(x.Id).CompareTo(Mixed(y.Id)));
                        foreach (var l in all) { if (found.Count >= cap) { capped = true; break; } found.Add(Card(l)); }
                    }
                }
                if (PartLate) { string part = Filter("part"); if (part != "") found.RemoveAll(x => !x.Data.TryGetValue("part", out var v) || v != part); }
                if (FlickerShare > 0 && UnityEngine.Random.Rng.NextDouble() < FlickerShare) found.RemoveAll(_ => UnityEngine.Random.Rng.NextDouble() < .875);
                if (capped && kind == "match") SearchesCapped++;
                Me.LastSearch = now; Me.LastFound = SearchGap > 0 ? found : null;
            }
        }
        static ulong Mixed(ulong id) { ulong h = (id + 0x9E3779B97F4A7C15UL) * 0xBF58476D1CE4E5B9UL; h ^= h >> 27; h *= 0x94D049BB133111EBUL; return h ^ (h >> 31); }
        static int[][] nearest;
        static int[] RegionsFrom(int region)
        {
            if (nearest == null) nearest = Enumerable.Range(0, Regions).Select(r => Enumerable.Range(0, Regions).OrderBy(q => Distance[r, q]).ThenBy(q => q == r ? 0 : 1).ToArray()).ToArray();
            return nearest[region];
        }
    }

    public static class Packsize { public static bool Test() => true; }
    public static class DllCheck { public static bool Test() => true; }
    public static class SteamAPI
    {
        public static ESteamAPIInitResult InitEx(out string message) { message = ""; return ESteamAPIInitResult.k_ESteamAPIInitResult_OK; }
        public static bool RestartAppIfNecessary(AppId_t id) => false;
        public static void RunCallbacks() => Steam.Dispatch();
        public static void Shutdown() { }
    }
    public static class SteamUser
    {
        public static CSteamID GetSteamID() => new CSteamID(Steam.User);
        public static bool BLoggedOn() => !Steam.Me.LoggedOff;
    }
    public struct SteamNetworkPingLocation_t { public string Text; }
    public struct SteamNetworkingPOPID { public uint m_SteamNetworkingPOPID; public SteamNetworkingPOPID(uint value) { m_SteamNetworkingPOPID = value; } }
    public static class Constants { public const int k_cchMaxSteamNetworkingPingLocationString = 1024; }
    public static class SteamNetworkingUtils
    {
        public static void InitRelayNetworkAccess() { }
        public static float GetLocalPingLocation(out SteamNetworkPingLocation_t result)
        { if (Steam.Me.Ping != null) { result = new SteamNetworkPingLocation_t { Text = Steam.Me.Ping }; return 1f; } result = default; return -1f; }
        public static void ConvertPingLocationToString(ref SteamNetworkPingLocation_t location, out string text, int size) => text = location.Text;
        public static bool ParsePingLocationString(string text, out SteamNetworkPingLocation_t result) { result = new SteamNetworkPingLocation_t { Text = text }; return !string.IsNullOrEmpty(text); }
        public static int EstimatePingTimeBetweenTwoLocations(ref SteamNetworkPingLocation_t a, ref SteamNetworkPingLocation_t b) => World.Between(a.Text, b.Text);
        public static int GetPingToDataCenter(SteamNetworkingPOPID city, out SteamNetworkingPOPID via) { via = city; return World.Ping(Steam.Me, city.m_SteamNetworkingPOPID); }
        public static int GetDirectPingToPOP(SteamNetworkingPOPID city) => World.Ping(Steam.Me, city.m_SteamNetworkingPOPID);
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
        public static string GetFriendPersonaName(CSteamID id) => "Player";
        public static void ActivateGameOverlayInviteDialog(CSteamID id) { }
        public static bool HasFriend(CSteamID id, EFriendFlags flags) => false;
        public static int GetFriendCount(EFriendFlags flags) => 0;
        public static CSteamID GetFriendByIndex(int index, EFriendFlags flags) => new CSteamID(0);
        public static EPersonaState GetFriendPersonaState(CSteamID id) => EPersonaState.k_EPersonaStateOffline;
        public static bool GetFriendGamePlayed(CSteamID id, out FriendGameInfo_t info) { info = default; return false; }
        public static string GetFriendRichPresence(CSteamID id, string key) => "";
        public static bool SetRichPresence(string key, string value) => true;
        public static void ClearRichPresence() { }
    }
    public static class SteamMatchmaking
    {
        static float Now => UnityEngine.Time.realtimeSinceStartup;
        public static CSteamID GetLobbyOwner(CSteamID id) => new CSteamID(Steam.Get(id)?.Owner ?? 0);
        public static string GetLobbyData(CSteamID id, string key)
        {
            var l = Steam.Get(id); if (l == null) return "";
            if (!l.Members.Contains(Steam.User))
                return Steam.Me.Seen != null && Steam.Me.Seen.TryGetValue(l.Id, out var snap) && snap.TryGetValue(key, out var old) ? old ?? "" : "";
            for (int i = l.Writes.Count - 1; i >= 0; i--) if (l.Writes[i].by == Steam.User && l.Writes[i].key == key) return l.Writes[i].value ?? "";
            return l.Data.TryGetValue(key, out var value) ? value : "";
        }
        public static int GetLobbyDataCount(CSteamID id) => View(id).Count;
        public static bool GetLobbyDataByIndex(CSteamID id, int index, out string key, int keySize, out string value, int valueSize)
        { var view = View(id); if (index < 0 || index >= view.Count) { key = value = ""; return false; } key = view[index].Key; value = view[index].Value; return true; }
        public static bool DeleteLobbyData(CSteamID id, string key)
        {
            var l = Steam.Get(id); if (l == null || l.Owner != Steam.User) return false;
            if (!View(id).Exists(p => p.Key == key)) return true;
            Write(l, key, null); return true;
        }
        static List<KeyValuePair<string, string>> View(CSteamID id)
        {
            var l = Steam.Get(id); if (l == null) return new List<KeyValuePair<string, string>>();
            var data = new Dictionary<string, string>(l.Data);
            foreach (var w in l.Writes) if (w.by == Steam.User) { if (w.value == null) data.Remove(w.key); else data[w.key] = w.value; }
            return data.ToList();
        }
        static void Write(Steam.Lobby l, string key, string value)
        {
            float now = Now, at = key == Steam.NearKey || key == "part" ? now : now + Steam.DataDelay.Next();   // (Spread's number goes with the write before it and takes no chance of its own)
            if (Steam.OneFrame && Steam.Me.FrameAt == now && Steam.Me.FrameLobby == l.Id) at = Steam.Me.FrameDue;
            if (l.Writes.Count > 0 && at < l.Writes[l.Writes.Count - 1].at) at = l.Writes[l.Writes.Count - 1].at;   // in the order written
            if (Steam.Ordered) { if (at < Steam.Me.WroteUpTo) at = Steam.Me.WroteUpTo; Steam.Me.WroteUpTo = at; }
            if (Steam.DataGap > 0) { if (at <= l.FlushAt) at = l.FlushAt; else { at = Math.Max(at, l.FlushAt + Steam.DataGap); l.FlushAt = at; } }
            if (Steam.OneFrame) { Steam.Me.FrameAt = now; Steam.Me.FrameLobby = l.Id; Steam.Me.FrameDue = at; }
            l.Writes.Add((Steam.User, key, value, at)); Steam.Track(l); Steam.WritesSent++; Steam.Me.Writes.Add(now);
        }
        public static bool SetLobbyData(CSteamID id, string key, string value)
        {
            var l = Steam.Get(id); if (l == null) return false;
            if (l.Owner != Steam.User) { Steam.WritesOwnerless++; return false; }
            if (GetLobbyData(id, key) == value && (l.Data.ContainsKey(key) || l.Writes.Exists(w => w.by == Steam.User && w.key == key))) return true;
            int size = value == null ? 0 : value.Length;
            if (l.Bytes + size > 6000)      // near the limit: count exactly
            {
                int bytes = 0; bool had = false;
                foreach (var p in View(id)) { bytes += Encoding.UTF8.GetByteCount(p.Key) + Encoding.UTF8.GetByteCount((p.Key == key ? value : p.Value) ?? ""); if (p.Key == key) had = true; }
                if (!had) bytes += Encoding.UTF8.GetByteCount(key) + Encoding.UTF8.GetByteCount(value ?? "");
                if (bytes > Steam.DataLimit) { Steam.WritesTooBig++; return false; }
            }
            Write(l, key, value); return true;
        }
        // Of a room the player does not stand in, Steam only knows what its last search said: that head count may be late or wrong
        // (slotlag with fresh=0, headcount), which is what a fix that reads it in the game must live with.
        public static int GetNumLobbyMembers(CSteamID id) { var l = Steam.Get(id); return l != null && l.Members.Contains(Steam.Me.Id) ? Steam.Listed(l).Count : PeopleInAnswer(id); }
        // Of a room this player only knows from a search: the head count and the limit that came with the answer (0: never seen).
        public static int PeopleInAnswer(CSteamID id) => Steam.Me.Counts != null && Steam.Me.Counts.TryGetValue(id.m_SteamID, out var c) ? c.people : 0;
        public static int GetLobbyMemberLimit(CSteamID id) => Steam.Me.Counts != null && Steam.Me.Counts.TryGetValue(id.m_SteamID, out var c) ? c.max : Steam.Get(id)?.Limit ?? 0;
        public static CSteamID GetLobbyMemberByIndex(CSteamID id, int i) { var l = Steam.Get(id); var list = l == null ? null : Steam.Listed(l); return new CSteamID(list != null && i >= 0 && i < list.Count ? list[i] : 0); }
        public static string GetLobbyMemberData(CSteamID id, CSteamID user, string key)
        {
            var l = Steam.Get(id); if (l == null) return "";
            if (user.m_SteamID == Steam.User && l.MemberWrites.Count > 0)
            { string mine = null; foreach (var w in l.MemberWrites) if (w.by == Steam.User && w.key == key) mine = w.value ?? ""; if (mine != null) return mine; }
            return l.MemberData.TryGetValue((user.m_SteamID, key), out var value) ? value : "";
        }
        public static void SetLobbyMemberData(CSteamID id, string key, string value)
        {
            var l = Steam.Get(id); if (l == null || !l.Members.Contains(Steam.User)) return;
            float now = Now, at = now + Steam.MemberDataDelay.Next();
            if (Steam.OneFrame && Steam.Me.MemberFrameAt == now && Steam.Me.MemberFrameLobby == l.Id) at = Steam.Me.MemberFrameDue;
            if (at < l.LastMemberAt) at = l.LastMemberAt; l.LastMemberAt = at;
            if (Steam.OneFrame) { Steam.Me.MemberFrameAt = now; Steam.Me.MemberFrameLobby = l.Id; Steam.Me.MemberFrameDue = at; }
            l.MemberWrites.Enqueue((Steam.User, key, value, at)); Steam.Track(l);
        }
        public static bool InviteUserToLobby(CSteamID lobby, CSteamID invitee) => true;
        // (R1223: the public rooms' calls. Nobody in the simulation opens one.)
        public static bool SetLobbyType(CSteamID id, ELobbyType type) => false;
        public static bool SetLobbyMemberLimit(CSteamID id, int limit) => false;
        public static bool SetLobbyJoinable(CSteamID id, bool value) { var l = Steam.Get(id); if (l == null || l.Owner != Steam.User) return false; l.Joinable = value; if (Steam.DoorLag > 0) { l.DoorLog.Enqueue((Now + Steam.DoorLag, value)); Steam.Track(l); } return true; }
        public static bool RequestLobbyData(CSteamID id)
        {
            var user = Steam.Me; ulong lobby = id.m_SteamID;
            var snap = Steam.Get(id)?.SearchData;
            Steam.Enqueue(user, () =>
            {
                bool there = Steam.Lobbies.ContainsKey(lobby);
                if (there && snap != null) { (user.Seen ??= new Dictionary<ulong, Dictionary<string, string>>())[lobby] = snap; }
                Steam.Raise(user.Id, new LobbyDataUpdate_t { m_ulSteamIDLobby = lobby, m_ulSteamIDMember = lobby, m_bSuccess = (byte)(there ? 1 : 0) });
            }, Math.Max(Steam.JoinDelay.Next(), 0.05f));
            return true;
        }
        public static bool SetLobbyOwner(CSteamID id, CSteamID owner)
        {
            var l = Steam.Get(id); if (l == null || l.Owner != Steam.User || !l.Members.Contains(owner.m_SteamID)) return false;
            if (l.OwnerAt < 0 || l.OwnerTo != owner.m_SteamID) { l.OwnerTo = owner.m_SteamID; l.OwnerAt = Now + Steam.OwnerDelay.Next(); Steam.Track(l); }
            return true;
        }
        public static SteamAPICall_t CreateLobby(ELobbyType type, int limit) => Steam.Create(type, limit);
        public static SteamAPICall_t JoinLobby(CSteamID id) => Steam.Join(id.m_SteamID);
        public static void LeaveLobby(CSteamID id)
        { if (Steam.Me.OnTheWay.ContainsKey(id.m_SteamID)) { Steam.Me.OnTheWay[id.m_SteamID] = true; return; } var l = Steam.Get(id); if (l == null || !l.Members.Contains(Steam.User)) return; Steam.Remove(l, Steam.User, "나감"); }
        public static void AddRequestLobbyListStringFilter(string key, string value, ELobbyComparison comparison) => Steam.Filters.Add((key, value));
        public static void AddRequestLobbyListNumericalFilter(string key, int value, ELobbyComparison comparison) => Steam.Numbers.Add((key, value, comparison));
        public static void AddRequestLobbyListNearValueFilter(string key, int value) => Steam.Nears.Add((key, value));
        public static void AddRequestLobbyListFilterSlotsAvailable(int n) => Steam.RequiredSlots = n;
        public static void AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter f) => Steam.Far = f;
        public static void AddRequestLobbyListResultCountFilter(int n) => Steam.RequestedCount = n;
        public static SteamAPICall_t RequestLobbyList() => Steam.List();
        public static CSteamID GetLobbyByIndex(int i) => new CSteamID(Steam.Me.SearchResults != null && i >= 0 && i < Steam.Me.SearchResults.Count ? Steam.Me.SearchResults[i] : 0);
        public static bool SendLobbyChatMsg(CSteamID id, byte[] bytes, int length)
        {
            var l = Steam.Get(id); if (l == null || !l.Members.Contains(Steam.User)) return false;
            float now = Now;
            int old = 0; while (old < l.Chat.Count && now - l.Chat[old].Item3 > Steam.ChatKeep) old++;
            if (old > 0) { l.Chat.RemoveRange(0, old); l.ChatBase += old; }
            int index = l.ChatBase + l.Chat.Count; l.Chat.Add((Steam.User, bytes, now)); Steam.ChatSent++; Steam.Me.Chats.Add(now);
            ulong room = l.Id; float delay = Steam.ChatDelay.Next(), arrives = now + delay;
            if (Steam.Ordered) { if (arrives < l.ChatAt) arrives = l.ChatAt; l.ChatAt = arrives; delay = arrives - now; }
            foreach (ulong peer in l.Members)
            {
                if (!Steam.Users.TryGetValue(peer, out var u)) continue;
                Steam.Enqueue(u, () => { if (u.Handlers.TryGetValue(typeof(LobbyChatMsg_t), out var a)) a(new LobbyChatMsg_t { m_ulSteamIDLobby = room, m_iChatID = (uint)index }); }, delay);
            }
            return true;
        }
        public static int GetLobbyChatEntry(CSteamID id, int index, out CSteamID sender, byte[] bytes, int max, out EChatEntryType type)
        {
            var l = Steam.Get(id); type = EChatEntryType.k_EChatEntryTypeChatMsg;
            if (l != null) index -= l.ChatBase;
            if (l == null || index < 0 || index >= l.Chat.Count) { sender = new CSteamID(0); return 0; }
            var entry = l.Chat[index]; sender = new CSteamID(entry.Item1);
            int n = Math.Min(max, entry.Item2.Length); Array.Copy(entry.Item2, bytes, n); return n;
        }
    }
}
