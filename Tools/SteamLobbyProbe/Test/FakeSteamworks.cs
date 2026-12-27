using System;
using System.Collections.Generic;
using System.Linq;
using SteamLobbyProbe.Test;

// The part of Steamworks.NET the probe uses, with the same names and shapes, on a made-up Steam (World, below). The probe's
// sources are compiled against this for the tests, and against the real package for the program. Nothing in here touches Steam.
namespace Steamworks
{
    public struct CSteamID : IEquatable<CSteamID>
    {
        public static readonly CSteamID Nil = new CSteamID();
        public ulong m_SteamID;
        public CSteamID(ulong id) { m_SteamID = id; }
        public bool Equals(CSteamID o) { return m_SteamID == o.m_SteamID; }
        public override bool Equals(object o) { return o is CSteamID && Equals((CSteamID)o); }
        public override int GetHashCode() { return m_SteamID.GetHashCode(); }
        public static bool operator ==(CSteamID a, CSteamID b) { return a.m_SteamID == b.m_SteamID; }
        public static bool operator !=(CSteamID a, CSteamID b) { return a.m_SteamID != b.m_SteamID; }
    }
    public struct SteamAPICall_t : IEquatable<SteamAPICall_t>
    {
        public static readonly SteamAPICall_t Invalid = new SteamAPICall_t(0);
        public ulong m_SteamAPICall;
        public SteamAPICall_t(ulong v) { m_SteamAPICall = v; }
        public bool Equals(SteamAPICall_t o) { return m_SteamAPICall == o.m_SteamAPICall; }
        public override bool Equals(object o) { return o is SteamAPICall_t && Equals((SteamAPICall_t)o); }
        public override int GetHashCode() { return m_SteamAPICall.GetHashCode(); }
        public static bool operator ==(SteamAPICall_t a, SteamAPICall_t b) { return a.m_SteamAPICall == b.m_SteamAPICall; }
        public static bool operator !=(SteamAPICall_t a, SteamAPICall_t b) { return a.m_SteamAPICall != b.m_SteamAPICall; }
    }
    public struct AppId_t { public uint m_AppId; }

    public enum ESteamAPIInitResult { k_ESteamAPIInitResult_OK = 0, k_ESteamAPIInitResult_FailedGeneric = 1, k_ESteamAPIInitResult_NoSteamClient = 2, k_ESteamAPIInitResult_VersionMismatch = 3 }
    public enum ELobbyType { k_ELobbyTypePrivate = 0, k_ELobbyTypeFriendsOnly = 1, k_ELobbyTypePublic = 2, k_ELobbyTypeInvisible = 3, k_ELobbyTypePrivateUnique = 4 }
    public enum ELobbyComparison { k_ELobbyComparisonEqualToOrLessThan = -2, k_ELobbyComparisonLessThan = -1, k_ELobbyComparisonEqual = 0, k_ELobbyComparisonGreaterThan = 1, k_ELobbyComparisonEqualToOrGreaterThan = 2, k_ELobbyComparisonNotEqual = 3 }
    public enum ELobbyDistanceFilter { k_ELobbyDistanceFilterClose, k_ELobbyDistanceFilterDefault, k_ELobbyDistanceFilterFar, k_ELobbyDistanceFilterWorldwide }
    public enum EResult { k_EResultNone = 0, k_EResultOK = 1, k_EResultFail = 2, k_EResultNoConnection = 3, k_EResultAccessDenied = 15, k_EResultTimeout = 16, k_EResultLimitExceeded = 25 }
    public enum EChatRoomEnterResponse
    {
        k_EChatRoomEnterResponseSuccess = 1, k_EChatRoomEnterResponseDoesntExist = 2, k_EChatRoomEnterResponseNotAllowed = 3, k_EChatRoomEnterResponseFull = 4, k_EChatRoomEnterResponseError = 5,
        k_EChatRoomEnterResponseLimited = 7, k_EChatRoomEnterResponseCommunityBan = 9, k_EChatRoomEnterResponseMemberBlockedYou = 10, k_EChatRoomEnterResponseYouBlockedMember = 11, k_EChatRoomEnterResponseRatelimitExceeded = 15
    }
    public enum EChatEntryType { k_EChatEntryTypeInvalid = 0, k_EChatEntryTypeChatMsg = 1 }
    [Flags] public enum EChatMemberStateChange { k_EChatMemberStateChangeEntered = 1, k_EChatMemberStateChangeLeft = 2, k_EChatMemberStateChangeDisconnected = 4 }

    public struct LobbyCreated_t { public EResult m_eResult; public ulong m_ulSteamIDLobby; }
    public struct LobbyEnter_t { public ulong m_ulSteamIDLobby; public uint m_rgfChatPermissions; public bool m_bLocked; public uint m_EChatRoomEnterResponse; }
    public struct LobbyMatchList_t { public uint m_nLobbiesMatching; }
    public struct LobbyChatMsg_t { public ulong m_ulSteamIDLobby, m_ulSteamIDUser; public byte m_eChatEntryType; public uint m_iChatID; }
    public struct LobbyChatUpdate_t { public ulong m_ulSteamIDLobby, m_ulSteamIDUserChanged, m_ulSteamIDMakingChange; public uint m_rgfChatMemberStateChange; }

    public sealed class CallResult<T> : IDisposable
    {
        public delegate void APIDispatchDelegate(T param, bool bIOFailure);
        APIDispatchDelegate func; User owner; ulong call;
        CallResult(APIDispatchDelegate func) { this.func = func; }
        public static CallResult<T> Create(APIDispatchDelegate func = null) { return new CallResult<T>(func); }
        public void Set(SteamAPICall_t hAPICall, APIDispatchDelegate func = null)
        {
            if (func != null) this.func = func;
            owner = World.Me; call = hAPICall.m_SteamAPICall;
            owner.Waiting[call] = (value, failed) => this.func(value is T ? (T)value : default(T), failed);
        }
        public void Dispose() { if (owner != null) owner.Waiting.Remove(call); }
    }
    public sealed class Callback<T> : IDisposable
    {
        public delegate void DispatchDelegate(T param);
        readonly User owner; readonly Action<object> heard;
        Callback(DispatchDelegate func)
        {
            owner = World.Me; heard = x => func((T)x);
            List<Action<object>> all; if (!owner.Callbacks.TryGetValue(typeof(T), out all)) owner.Callbacks[typeof(T)] = all = new List<Action<object>>();
            all.Add(heard);
        }
        public static Callback<T> Create(DispatchDelegate func) { return new Callback<T>(func); }
        public void Dispose() { owner.Callbacks[typeof(T)].Remove(heard); }
    }

    public static class SteamAPI
    {
        public static ESteamAPIInitResult InitEx(out string OutSteamErrMsg) { OutSteamErrMsg = ""; return World.Begin; }
        public static void RunCallbacks() { World.Deliver(); World.OtherPC(); }
        public static void Shutdown() { }
    }
    public static class SteamUser
    {
        public static bool BLoggedOn() { return !World.Me.Offline; }
        public static CSteamID GetSteamID() { return new CSteamID(World.Me.Id); }
    }
    public static class SteamUtils { public static AppId_t GetAppID() { return new AppId_t { m_AppId = 480 }; } }

    public static class SteamMatchmaking
    {
        public static void AddRequestLobbyListStringFilter(string pchKeyToMatch, string pchValueToMatch, ELobbyComparison eComparisonType)
        {
            if (eComparisonType != ELobbyComparison.k_ELobbyComparisonEqual) throw new NotSupportedException();
            World.Me.Asking.Strings.Add(new KeyValuePair<string, string>(pchKeyToMatch, pchValueToMatch)); World.Me.Asking.Calls.Add(pchKeyToMatch + "=" + pchValueToMatch);
        }
        public static void AddRequestLobbyListFilterSlotsAvailable(int nSlotsAvailable) { World.Me.Asking.Slots = nSlotsAvailable; World.Me.Asking.Calls.Add("slots=" + nSlotsAvailable); }
        public static void AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter eLobbyDistanceFilter) { World.Me.Asking.Distance = eLobbyDistanceFilter; World.Me.Asking.Calls.Add("distance=" + eLobbyDistanceFilter.ToString().Replace("k_ELobbyDistanceFilter", "")); }
        public static void AddRequestLobbyListResultCountFilter(int cMaxResults) { World.Me.Asking.Count = cMaxResults; World.Me.Asking.Calls.Add("count=" + cMaxResults); }
        public static SteamAPICall_t RequestLobbyList() { return World.Search(); }
        public static CSteamID GetLobbyByIndex(int iLobby) { var l = World.Me.Answer; return iLobby >= 0 && iLobby < l.Count ? new CSteamID(l[iLobby]) : CSteamID.Nil; }
        public static SteamAPICall_t CreateLobby(ELobbyType eLobbyType, int cMaxMembers) { return World.Make(eLobbyType, cMaxMembers); }
        public static SteamAPICall_t JoinLobby(CSteamID steamIDLobby) { return World.Join(steamIDLobby.m_SteamID); }
        public static void LeaveLobby(CSteamID steamIDLobby) { World.Leave(World.Me, steamIDLobby.m_SteamID); }
        public static int GetNumLobbyMembers(CSteamID steamIDLobby) { return World.Told(steamIDLobby.m_SteamID).People; }
        public static int GetLobbyMemberLimit(CSteamID steamIDLobby) { return World.Told(steamIDLobby.m_SteamID).Limit; }
        public static string GetLobbyData(CSteamID steamIDLobby, string pchKey) { string v; return World.Told(steamIDLobby.m_SteamID).Data.TryGetValue(pchKey, out v) ? v : ""; }
        public static CSteamID GetLobbyOwner(CSteamID steamIDLobby) { return new CSteamID(World.OwnerOf(steamIDLobby.m_SteamID)); }
        public static bool SetLobbyMemberLimit(CSteamID steamIDLobby, int cMaxMembers) { return World.Write(steamIDLobby.m_SteamID, World.LimitAhead, s => s.Limit = cMaxMembers); }
        public static bool SetLobbyJoinable(CSteamID steamIDLobby, bool bLobbyJoinable) { return World.Write(steamIDLobby.m_SteamID, World.LimitAhead, s => s.Door = bLobbyJoinable); }
        public static bool SetLobbyData(CSteamID steamIDLobby, string pchKey, string pchValue)
        {
            return World.Write(steamIDLobby.m_SteamID, false, s => s.Data = new Dictionary<string, string>(s.Data) { [pchKey] = pchValue });
        }
        public static bool SendLobbyChatMsg(CSteamID steamIDLobby, byte[] pvMsgBody, int cubMsgBody) { return World.Chat(steamIDLobby.m_SteamID, pvMsgBody.Take(cubMsgBody).ToArray()); }
        public static int GetLobbyChatEntry(CSteamID steamIDLobby, int iChatID, out CSteamID pSteamIDUser, byte[] pvData, int cubData, out EChatEntryType peChatEntryType)
        {
            var said = World.Room(steamIDLobby.m_SteamID).Said[iChatID];
            pSteamIDUser = new CSteamID(said.Key); peChatEntryType = EChatEntryType.k_EChatEntryTypeChatMsg;
            int n = Math.Min(cubData, said.Value.Length); Array.Copy(said.Value, pvData, n);
            return n;
        }
    }
}

namespace SteamLobbyProbe.Test
{
    // When the strings of a search are looked at: before the rooms are cut to the number asked for; the part's string only
    // after; all of them only after.
    public enum Filters { BeforeCut, PartAfterCut, AllAfterCut }
    // Which rooms come first: by age, dealt anew for every search, by a number of the room's own, by the kind of the room.
    public enum Sort { Oldest, Newest, Shuffled, Fixed, PublicFirst }
    // What the list says of the people in a room that this account is not in.
    public enum Heads { Right, Nothing, AlwaysOne, Limit }

    public sealed class State { public double At, Luck; public int Limit, People; public bool Door = true; public Dictionary<string, string> Data = new Dictionary<string, string>(); }
    public sealed class Room
    {
        public ulong Id, Owner; public Steamworks.ELobbyType Type; public int Place; public double Died = double.MaxValue; public bool Late;     // Place: its maker's; Late: its maker was not told of it in time
        public readonly List<ulong> In = new List<ulong>();
        public readonly List<State> Past = new List<State>();               // the room at Steam, change by change
        public readonly List<KeyValuePair<ulong, byte[]>> Said = new List<KeyValuePair<ulong, byte[]>>();
        public State At(double t) { State s = null; foreach (var p in Past) if (p.At <= t) s = p; else break; return s; }
        // What a search knows that hears of every change so late: always by `lag`, and by up to `more` as luck will have it.
        public State Known(double t, double lag, double more) { State s = null; foreach (var p in Past) if (p.At + lag + more * p.Luck <= t) s = p; return s ?? Past[0]; }
        public State Last { get { return Past[Past.Count - 1]; } }          // with what its owner has written and Steam does not have yet
        public State Now { get { return At(World.Now) ?? Past[0]; } }
    }
    public sealed class Request { public readonly List<string> Calls = new List<string>(); public readonly List<KeyValuePair<string, string>> Strings = new List<KeyValuePair<string, string>>(); public int Slots, Count = 50; public Steamworks.ELobbyDistanceFilter Distance = Steamworks.ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault; }

    // One account on one PC.
    public sealed class User
    {
        public ulong Id; public string Name; public bool Offline, Dead;     // Offline: its line is down; nothing gets out and nothing in
        public int Place;                                                   // its region; the distance filters go by how far two of them are apart
        public readonly Dictionary<ulong, Action<object, bool>> Waiting = new Dictionary<ulong, Action<object, bool>>();
        public readonly Dictionary<Type, List<Action<object>>> Callbacks = new Dictionary<Type, List<Action<object>>>();
        public readonly List<KeyValuePair<double, Action>> Coming = new List<KeyValuePair<double, Action>>();   // what reaches this PC, and when
        public Request Asking = new Request(); public List<ulong> Answer = new List<ulong>();
        public readonly Dictionary<ulong, State> Seen = new Dictionary<ulong, State>();                          // what the lists said of rooms it is not in
        public readonly Dictionary<ulong, State> Inside = new Dictionary<ulong, State>();                        // what has reached it of the rooms it is in and does not own
        public ulong OpenSearch; public double OpenSearchAt = -100, LastAnswer = -100;
        // For the tests: when it searched, how soon after an answer, how often over a search still under way, which rooms it walked into.
        public readonly List<double> Searches = new List<double>(); public double Soonest = double.MaxValue; public int Overlaps, Makes, MostIn;
        public readonly HashSet<ulong> Joined = new HashSet<ulong>(); public readonly HashSet<string> Asked = new HashSet<string>();        // Asked: the calls that made up its searches, in their order
    }

    // The made-up Steam. Everything a test can put in is a field up here.
    public static class World
    {
        // How late the search notices: a room full or with a place again, its door, its strings (a new room too); how old the
        // answer's own news of a room is.
        public static double FullLag, DoorLag, TextLag, InfoLag, GoneLag;           // GoneLag: a room everybody has left stays in the list
        public static bool OpenStays;                       // the search goes on believing what the string "open" said first
        public static double FullMore;                      // up to so much later still, other every time
        public static double BackLag;                       // a room with a place again, or with its door open again, comes back so much later than one goes
        public static double OtherServer;                   // half of the searches go to a second server that is so much later
        public static bool CodeFound;                       // the search for the talk room finds it whatever Filters is
        public static Heads Heads; public static Filters Filters; public static Sort Sort;
        public static int Strangers;                        // rooms of other people, older than ours
        public static bool FullComes;                       // a search without the seat filter gives full rooms too
        public static double NoAnswer, Fails;               // of all calls: so many get no answer (half of those: a late one), so many an error
        public static double SilentFrom;                    // from then on Steam answers no search at all
        public static double ChatDelay, ChatLost, ChatSpikes, Up;       // ChatSpikes: so many words take a second longer; Up: from this PC to Steam
        public static double LateFrom;                      // from then on every word takes three seconds longer
        public static double Hold;                          // so long what a room's owner writes is gathered at his PC before it goes; the chat does not wait, nor does who comes and goes
        public static bool LimitAhead;                      // the limit and the door do not wait either, only the strings do
        public static bool Deaf;                            // who is in a room hears of no change of its data any more
        public static double RefuseFrom;                    // from then on Steam takes no change of a room
        public static double EmptyAt, EmptyFor;             // the lists that are made in this time are empty
        public static bool EmptyNear;                       // but not those of a search of the whole world
        public static double SearchLeast, SearchMost, MakeLeast, MakeMost, JoinLeast, JoinMost, Looked;     // Looked: at which part of a search's time Steam looks
        public static int JoinsAMinute;                     // Steam's limit (0: none): answer 15 above it
        public static double GuestAt;                       // then a stranger walks into the public room for two
        public static bool QuietGuest;                      // and its owner is not told: only the count of its people says so
        public static int GuestAtBirth;                     // he is in the so many-th of those rooms before its owner has heard that there is one (0: in none)
        const ulong Stranger = 76561198099999999;
        public static Steamworks.ESteamAPIInitResult Begin = Steamworks.ESteamAPIInitResult.k_ESteamAPIInitResult_OK;

        public static User Me; public static Func<double> Time; public static double Now { get { return Time(); } }
        public static readonly List<string> Wrong = new List<string>();     // what the real Steam would not have liked
        static readonly Dictionary<ulong, Room> rooms = new Dictionary<ulong, Room>(); static readonly List<User> users = new List<User>();
        static ulong nextRoom, nextCall; static Random dice; static readonly Dictionary<ulong, Queue<double>> joins = new Dictionary<ulong, Queue<double>>();

        public static void Reset(int seed)
        {
            FullLag = 1.2; DoorLag = 1; TextLag = .6; InfoLag = .1; GoneLag = .8; FullMore = OtherServer = BackLag = 0; OpenStays = QuietGuest = false; GuestAtBirth = 0; CodeFound = false; Other = null; Heads = Heads.Right; Filters = Filters.BeforeCut; Sort = Sort.Oldest; Strangers = 120; FullComes = false;
            NoAnswer = Fails = 0; SilentFrom = GuestAt = RefuseFrom = EmptyAt = LateFrom = double.MaxValue; EmptyFor = 3; EmptyNear = false; ChatDelay = .15; ChatLost = ChatSpikes = 0; Up = .05; Hold = .2; LimitAhead = Deaf = false; JoinsAMinute = 0;
            SearchLeast = .2; SearchMost = .35; MakeLeast = .2; MakeMost = .4; JoinLeast = .2; JoinMost = .4; Looked = .5;
            rooms.Clear(); users.Clear(); Wrong.Clear(); joins.Clear(); nextRoom = 109775240000000000; nextCall = 0; dice = new Random(seed);
        }
        public static User NewUser(string name) { var u = new User { Id = 76561198000000001 + (ulong)users.Count, Name = name }; users.Add(u); return u; }
        public static void MakeStrangers()
        {
            for (int i = 0; i < Strangers; i++)
            {
                var r = new Room { Id = ++nextRoom, Owner = 1, Type = Steamworks.ELobbyType.k_ELobbyTypePublic, Place = i % 10 == 9 ? 3 : 0 };
                r.Past.Add(new State { At = -1000 + i, Limit = 8, People = i % 3 == 0 ? 2 : 1 }); rooms[r.Id] = r;
            }
        }
        public static Room Room(ulong id) { return rooms[id]; }
        public static IEnumerable<Room> RoomsOf(User u) { return rooms.Values.Where(r => r.In.Contains(u.Id)); }
        // The change of a measured room that came with this number (the talk room carries the numbers as well).
        public static State Changed(string number) { string v; return rooms.Values.SelectMany(r => r.Past).First(p => p.Data.ContainsKey("part") && p.Data.TryGetValue("num", out v) && v == number); }
        // How long after such a change got to Steam (it may have been there before its number) the search knew that the room was full.
        public static double Filled(string number)
        {
            State with = Changed(number); var past = rooms.Values.First(r => r.Past.Contains(with)).Past; int i = past.IndexOf(with), first = i;
            while (first > 0 && past[first - 1].Limit == with.Limit) first--;
            double soonest = double.MaxValue; for (int k = first; k < past.Count && past[k].Limit == with.Limit; k++) soonest = Math.Min(soonest, past[k].At + FullLag + FullMore * past[k].Luck);
            return soonest - past[first].At;
        }
        public static IEnumerable<ulong> Numbers { get { return rooms.Keys.Concat(users.Select(u => u.Id)); } }

        static double Between(double least, double most) { return least + dice.NextDouble() * (most - least); }
        static void Send(User to, double at, Action what) { to.Coming.Add(new KeyValuePair<double, Action>(at, what)); }

        // What has arrived at this PC by now, in the order of its arrival.
        public static void Deliver()
        {
            if (GuestAt <= Now) Guest();
            User me = Me; double now = Now;
            if (me.Coming.Count == 0 || me.Offline) return;
            var due = me.Coming.Where(c => c.Key <= now).OrderBy(c => c.Key).ToList();
            if (due.Count == 0) return;
            me.Coming.RemoveAll(c => c.Key <= now);
            foreach (var d in due) d.Value();
        }
        // For the console program, which runs its own loop: the other PC does its part in here.
        public static Action Other;
        public static void OtherPC()
        {
            Action run = Other; User me = Me; if (run == null) return;
            Other = null; try { run(); } finally { Other = run; Me = me; }
        }
        static void Call(User to, ulong call, object value, bool failed) { Action<object, bool> w; if (to.Waiting.TryGetValue(call, out w)) { to.Waiting.Remove(call); w(value, failed); } }
        static void Tell<T>(User to, T what) { List<Action<object>> all; if (to.Callbacks.TryGetValue(typeof(T), out all)) foreach (var a in all.ToList()) a(what); }

        // ---- rooms ----

        public static bool Write(ulong id, bool ahead, Action<State> change)
        {
            if (Now >= RefuseFrom) return false;
            Room r; if (!rooms.TryGetValue(id, out r) || r.Died < double.MaxValue || r.Owner != Me.Id) { Wrong.Add("방의 주인이 아닌데 바꿈"); return false; }
            Change(r, Now + Up + (ahead ? 0 : Hold), change); return true;
        }
        // The room at Steam from `at` on. What was written before and gets there later than this goes on top of it.
        static void Change(Room r, double at, Action<State> change)
        {
            int i = r.Past.FindLastIndex(p => p.At <= at); State l = r.Past[Math.Max(0, i)];
            if (l.At < at) r.Past.Insert(++i, new State { At = at, Luck = dice.NextDouble(), Limit = l.Limit, People = l.People, Door = l.Door, Data = l.Data });
            for (int k = Math.Max(0, i); k < r.Past.Count; k++) change(r.Past[k]);
            // Everybody else in the room hears of it one way later.
            foreach (var u in users)
                if (u.Id != r.Owner && r.In.Contains(u.Id) && !Deaf)
                { var to = u; Send(to, at + Math.Max(0, ChatDelay * Between(.8, 1.2) - Up), () => { State has; if (r.In.Contains(to.Id) && (!to.Inside.TryGetValue(r.Id, out has) || has.At < at)) to.Inside[r.Id] = r.At(at); }); }
        }
        public static ulong OwnerOf(ulong id) { Room r; return rooms.TryGetValue(id, out r) && r.In.Contains(Me.Id) ? r.Owner : 0; }

        // What this PC knows of a room: all of it from inside (its owner before Steam does), from outside what the last list with that room said.
        public static State Told(ulong id)
        {
            Room r; State s;
            if (rooms.TryGetValue(id, out r) && r.In.Contains(Me.Id)) return r.Owner == Me.Id ? r.Last : Me.Inside.TryGetValue(id, out s) ? s : r.Now;
            return Me.Seen.TryGetValue(id, out s) ? s : new State();
        }

        public static Steamworks.SteamAPICall_t Make(Steamworks.ELobbyType type, int limit)
        {
            User me = Me; ulong call = ++nextCall; double took = Between(MakeLeast, MakeMost); me.Makes++;
            double luck = dice.NextDouble(); bool silent = me.Offline || luck < NoAnswer, late = !me.Offline && luck < NoAnswer / 2, fails = !silent && luck < NoAnswer + Fails;
            if (silent && !late) return new Steamworks.SteamAPICall_t(call);
            if (fails) { Send(me, Now + took, () => Call(me, call, new Steamworks.LobbyCreated_t { m_eResult = Steamworks.EResult.k_EResultTimeout }, false)); return new Steamworks.SteamAPICall_t(call); }
            bool hidden = type == Steamworks.ELobbyType.k_ELobbyTypeInvisible;
            if (RoomsOf(me).Count(x => !x.Late && (x.Type == Steamworks.ELobbyType.k_ELobbyTypeInvisible) == hidden) >= (hidden ? 2 : 1)) Wrong.Add(me.Name + ": 한 사람이 가질 수 있는 방보다 많음(" + type + ")");
            var r = new Room { Id = ++nextRoom, Owner = me.Id, Type = type, Place = me.Place, Late = late }; r.In.Add(me.Id); r.Past.Add(new State { At = Now + Up, Limit = limit, People = 1 }); rooms[r.Id] = r;
            me.MostIn = Math.Max(me.MostIn, RoomsOf(me).Count());
            if (!hidden && limit == 2 && --GuestAtBirth == 0) Enter(r, Stranger);
            Send(me, Now + (late ? 25 : took), () => Call(me, call, new Steamworks.LobbyCreated_t { m_eResult = Steamworks.EResult.k_EResultOK, m_ulSteamIDLobby = r.Id }, false));
            return new Steamworks.SteamAPICall_t(call);
        }

        public static Steamworks.SteamAPICall_t Join(ulong id)
        {
            User me = Me; ulong call = ++nextCall; double took = Between(JoinLeast, JoinMost); me.Joined.Add(id);
            Queue<double> times; if (!joins.TryGetValue(me.Id, out times)) joins[me.Id] = times = new Queue<double>();
            while (times.Count > 0 && Now - times.Peek() > 60) times.Dequeue();
            times.Enqueue(Now);
            double luck = dice.NextDouble(); bool silent = me.Offline || luck < NoAnswer, late = !me.Offline && luck < NoAnswer / 2, fails = !silent && luck < NoAnswer + Fails;
            if (silent && !late) return new Steamworks.SteamAPICall_t(call);
            Room r; rooms.TryGetValue(id, out r);
            var answer = JoinsAMinute > 0 && times.Count > JoinsAMinute ? Steamworks.EChatRoomEnterResponse.k_EChatRoomEnterResponseRatelimitExceeded
                : fails ? Steamworks.EChatRoomEnterResponse.k_EChatRoomEnterResponseError
                : r == null || r.Died < double.MaxValue ? Steamworks.EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist
                : !r.Now.Door ? Steamworks.EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed
                : r.Now.People >= r.Now.Limit && !r.In.Contains(me.Id) ? Steamworks.EChatRoomEnterResponse.k_EChatRoomEnterResponseFull : Steamworks.EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            if (answer == Steamworks.EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess && !r.In.Contains(me.Id)) Enter(r, me.Id);
            Send(me, Now + (late ? 25 : took), () => Call(me, call, new Steamworks.LobbyEnter_t { m_ulSteamIDLobby = id, m_EChatRoomEnterResponse = (uint)answer }, false));
            return new Steamworks.SteamAPICall_t(call);
        }
        static void Enter(Room r, ulong who)
        {
            foreach (var u in users) if (u.Id == who) u.Inside[r.Id] = r.Now;
            Change(r, Now + Up, s => s.People++);
            foreach (var u in users.Where(u => r.In.Contains(u.Id) && !(QuietGuest && who == Stranger)).ToList()) { var to = u; Send(to, Now + .1, () => Tell(to, new Steamworks.LobbyChatUpdate_t { m_ulSteamIDLobby = r.Id, m_ulSteamIDUserChanged = who, m_ulSteamIDMakingChange = who, m_rgfChatMemberStateChange = 1 })); }
            r.In.Add(who);
        }
        public static void Leave(User who, ulong id)
        {
            Room r; if (!rooms.TryGetValue(id, out r) || !r.In.Remove(who.Id)) return;
            who.Inside.Remove(id); Change(r, Now + Up, s => s.People--);
            if (r.In.Count == 0) r.Died = Now + Up; else if (r.Owner == who.Id) r.Owner = r.In[0];
        }
        // The program is gone (its PC too): Steam takes the account out of its rooms.
        public static void Kill(User who) { who.Dead = true; foreach (var r in RoomsOf(who).ToList()) Leave(who, r.Id); }
        static void Guest()
        {
            var r = rooms.Values.FirstOrDefault(x => x.Died == double.MaxValue && x.Owner != 1 && x.Type == Steamworks.ELobbyType.k_ELobbyTypePublic && x.Now.Limit == 2 && x.Now.People == 1 && x.Now.Door);
            if (r == null) return;                          // no such room with a place free just now: a moment later
            GuestAt = double.MaxValue; Enter(r, Stranger);
        }

        // ---- the search ----

        public static Steamworks.SteamAPICall_t Search()
        {
            User me = Me; Request q = me.Asking; me.Asking = new Request();
            double now = Now, took = Between(SearchLeast, SearchMost), looks = now + took * Looked; ulong call = ++nextCall;
            me.Asked.Add(string.Join(" ", q.Calls)); me.Searches.Add(now); if (me.LastAnswer > 0) me.Soonest = Math.Min(me.Soonest, now - me.LastAnswer);
            if (me.OpenSearch != 0) { if (now - me.OpenSearchAt < 20) me.Overlaps++; me.Waiting.Remove(me.OpenSearch); }   // Steam drops the older one's answer
            me.OpenSearch = call; me.OpenSearchAt = now;
            double luck = dice.NextDouble();
            if (luck < NoAnswer || now >= SilentFrom || me.Offline) return new Steamworks.SteamAPICall_t(call);
            bool fails = luck < NoAnswer + Fails;
            Send(me, now + took, () =>
            {
                if (me.OpenSearch != call) return;
                me.OpenSearch = 0; me.LastAnswer = Now; me.Answer.Clear();
                if (!fails)
                    foreach (var r in Look(q, looks, me.Place))
                    {
                        me.Answer.Add(r.Id); State s = r.At(looks - InfoLag) ?? r.Past[0];
                        me.Seen[r.Id] = new State { Limit = s.Limit, Data = s.Data, People = Heads == Heads.Right ? s.People : Heads == Heads.Nothing ? 0 : Heads == Heads.AlwaysOne ? 1 : s.Limit };
                    }
                Call(me, call, new Steamworks.LobbyMatchList_t { m_nLobbiesMatching = (uint)me.Answer.Count }, fails);
            });
            return new Steamworks.SteamAPICall_t(call);
        }

        // How many regions away a room may be: the same, the next one, half of the world, anywhere.
        static int Reach(Steamworks.ELobbyDistanceFilter d) { return d == Steamworks.ELobbyDistanceFilter.k_ELobbyDistanceFilterClose ? 0 : d == Steamworks.ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault ? 1 : d == Steamworks.ELobbyDistanceFilter.k_ELobbyDistanceFilterFar ? 2 : int.MaxValue; }
        static List<Room> Look(Request q, double t, int place)
        {
            double later = OtherServer > 0 && dice.NextDouble() < .5 ? OtherServer : 0; int reach = Reach(q.Distance);
            if (t >= EmptyAt && t < EmptyAt + EmptyFor && !(EmptyNear && reach == Reach(Steamworks.ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide))) return new List<Room>();
            var open = rooms.Values.Where(r => Math.Abs(r.Place - place) <= reach && Stands(r, q, t, later));
            if (Sort == Sort.Oldest) open = open.OrderBy(r => r.Id);
            else if (Sort == Sort.Newest) open = open.OrderByDescending(r => r.Id);
            else if (Sort == Sort.Shuffled) open = open.OrderBy(r => dice.NextDouble());
            else if (Sort == Sort.Fixed) open = open.OrderBy(r => Mixed(r.Id));
            else open = open.OrderBy(r => r.Type == Steamworks.ELobbyType.k_ELobbyTypePublic ? 0 : 1).ThenBy(r => r.Id);
            Func<Room, bool> all = r => q.Strings.All(s => Says(r, s, t)), others = r => q.Strings.All(s => s.Key == "part" || Says(r, s, t));
            Filters cut = CodeFound && q.Strings.Any(s => s.Key == "code") ? Filters.BeforeCut : Filters;
            if (cut == Filters.BeforeCut) open = open.Where(all);
            if (cut == Filters.PartAfterCut) open = open.Where(others);
            open = open.Take(Math.Min(50, q.Count));
            if (cut != Filters.BeforeCut) open = open.Where(all);
            return open.ToList();
        }
        static bool Stands(Room r, Request q, double t, double later)
        {
            if (r.Past[0].At > t || r.Died + GoneLag <= t) return false;
            State full = r.Known(t, FullLag + later, FullMore), door = r.Known(t, DoorLag + later, 0);
            if (!door.Door) return false;
            if (BackLag > 0 && (Lately(r, t - FullLag - later, s => s.Limit <= s.People) || Lately(r, t - DoorLag - later, s => !s.Door))) return false;
            return full.Limit - full.People >= Math.Max(1, q.Slots) || q.Slots == 0 && FullComes;
        }
        // Was the room like that at any time in the BackLag seconds before `to`?
        static bool Lately(Room r, double to, Func<State, bool> like)
        {
            for (int i = 0; i < r.Past.Count; i++) if (r.Past[i].At <= to && (i + 1 == r.Past.Count || r.Past[i + 1].At > to - BackLag) && like(r.Past[i])) return true;
            return false;
        }
        static bool Says(Room r, KeyValuePair<string, string> s, double t)
        {
            State x = r.At(t - TextLag); string v;
            if (x != null && OpenStays && s.Key == "open") x = r.Past.FirstOrDefault(p => p.Data.ContainsKey("open")) ?? x;
            return x != null && x.Data.TryGetValue(s.Key, out v) && v == s.Value;
        }
        static ulong Mixed(ulong x) { x *= 0x9E3779B97F4A7C15UL; x ^= x >> 29; x *= 0xBF58476D1CE4E5B9UL; return x ^ (x >> 32); }

        public static bool Chat(ulong id, byte[] text)
        {
            Room r; if (Me.Offline || !rooms.TryGetValue(id, out r) || !r.In.Contains(Me.Id)) return false;
            if (text.Length > 4096) { Wrong.Add("4 KB가 넘는 말"); return false; }
            int n = r.Said.Count; ulong who = Me.Id; r.Said.Add(new KeyValuePair<ulong, byte[]>(who, text));
            foreach (var u in users.Where(u => r.In.Contains(u.Id)))
                if (u.Id == who || dice.NextDouble() >= ChatLost && !u.Offline)
                { var to = u; Send(to, Now + ChatDelay * Between(.8, 1.2) + (Now >= LateFrom ? 3 : dice.NextDouble() < ChatSpikes ? 1 : 0), () => { if (r.In.Contains(to.Id)) Tell(to, new Steamworks.LobbyChatMsg_t { m_ulSteamIDLobby = id, m_ulSteamIDUser = who, m_eChatEntryType = 1, m_iChatID = (uint)n }); }); }
            return true;
        }
    }
}
