// Deterministic service double for SteamSession state-machine tests only.
// Outside Assets: never imported or shipped by Unity. Does NOT validate Steam networking.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace UnityEngine
{
    // The simulated Steam users have no profile pictures.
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
    public static class Time { public static float realtimeSinceStartup, unscaledDeltaTime; }
    public static class Mathf
    {
        public static float Lerp(float a,float b,float t) => a+(b-a)*Math.Max(0,Math.Min(1,t));
        public static float MoveTowards(float a,float b,float by) => Math.Abs(b-a)<=by?b:a+Math.Sign(b-a)*by;
        public static int Clamp(int v,int min,int max) => v<min?min:v>max?max:v;
    }
    public static class Debug { public static readonly List<string> Lines = new List<string>(); public static void Log(object message) => Lines.Add(message?.ToString() ?? ""); public static void LogWarning(object message) => Log(message); public static void LogException(Exception e) => Log(e); public static void LogFormat(LogType type, LogOption option, object context, string format, params object[] args) => Log(string.Format(format, args)); }
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public enum LogOption { None, NoStacktrace }
    public static class Application { public static string dataPath = ""; }
    // Whole numbers (R1197, a room's "part"): the lowest unless a test deals them (Whole).
    public static class Random { public static Func<float,float,float> Real; public static float Range(float a,float b) => Real!=null?Real(a,b):(a+b)/2; public static Func<int,int,int> Whole; public static int Range(int a,int b) => Whole!=null?Whole(a,b):a; }
    public static class JsonUtility
    {
        public static string ToJson(object o) => new JavaScriptSerializer().Serialize(o);
        public static T FromJson<T>(string text) => new JavaScriptSerializer().Deserialize<T>(text);
    }
}
namespace Steamworks
{
    public struct CSteamID { public ulong m_SteamID; public CSteamID(ulong id) {m_SteamID=id;} }
    public struct SteamAPICall_t { public int Value; }
    public enum EResult { k_EResultOK, k_EResultFail, k_EResultAccessDenied=15 }
    public enum ESteamAPIInitResult { k_ESteamAPIInitResult_OK, k_ESteamAPIInitResult_FailedGeneric, k_ESteamAPIInitResult_NoSteamClient, k_ESteamAPIInitResult_VersionMismatch }
    // R918: invisible - "returned by search, but not visible to other friends" (the practice yard's room).
    public enum ELobbyType { k_ELobbyTypePublic, k_ELobbyTypePrivate, k_ELobbyTypeInvisible }
    public enum ELobbyComparison { k_ELobbyComparisonEqual }
    public enum ELobbyDistanceFilter { k_ELobbyDistanceFilterDefault=1, k_ELobbyDistanceFilterFar=2 }
    public enum EChatRoomEnterResponse { k_EChatRoomEnterResponseSuccess=1, k_EChatRoomEnterResponseDoesntExist=2, k_EChatRoomEnterResponseNotAllowed=3, k_EChatRoomEnterResponseFull=4, k_EChatRoomEnterResponseRatelimitExceeded=15 }
    public enum EChatEntryType { k_EChatEntryTypeChatMsg }
    public enum EFriendFlags { k_EFriendFlagImmediate = 4 }
    public enum EPersonaState { k_EPersonaStateOffline, k_EPersonaStateOnline, k_EPersonaStateBusy, k_EPersonaStateAway }
    public struct AppId_t { public uint m_AppId; public AppId_t(uint id) {m_AppId=id;} }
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
        readonly Action<T> action; readonly ulong user;
        Callback(Action<T> action) {this.action=action;user=FakeSteam.User;FakeSteam.Handlers[(user,typeof(T))]=o=>action((T)o);}
        public static Callback<T> Create(Action<T> action) => new Callback<T>(action);
        public void Dispose() {FakeSteam.Handlers.Remove((user,typeof(T)));}
    }
    public sealed class CallResult<T> : IDisposable
    {
        public static CallResult<T> Create() => new CallResult<T>();
        // R918: a lobby search a newer one cancelled never answers (FakeSteam.RequestLobbyList).
        public void Set(SteamAPICall_t call, Action<T,bool> callback)
        {
            var value=(T)FakeSteam.Results[call.Value];FakeSteam.Results.Remove(call.Value);ulong user=FakeSteam.User;int id=call.Value;
            // R1197: a Steam that does not answer this user (Silent): the answer is kept until the test lets it come (Late). A search
            // that went unanswered is no search on its way any more.
            if(FakeSteam.Silent.Contains(user))
            {if(FakeSteam.OpenLists.TryGetValue(user,out int lost)&&lost==id)FakeSteam.OpenLists.Remove(user);FakeSteam.Held.Add((user,()=>callback(value,false)));return;}
            bool fails=FakeSteam.Failing.Contains(user);
            FakeSteam.Enqueue(user,()=>{if(FakeSteam.Superseded.Remove(id))return;if(FakeSteam.OpenLists.TryGetValue(user,out int open)&&open==id)FakeSteam.OpenLists.Remove(user);callback(fails?default(T):value,fails);});
        }
        public void Dispose() { }
    }
    public static class FakeSteam
    {
        public sealed class Lobby
        {
            public ulong Id,Owner; public int Limit; public bool Joinable=true; public ELobbyType Type;
            // R1197: still on the list as it was a moment ago, though nobody gets in any more (a list that is behind).
            public bool Stale;
            public List<ulong> Members=new List<ulong>(); public Dictionary<string,string> Data=new Dictionary<string,string>();
            public Dictionary<(ulong,string),string> MemberData=new Dictionary<(ulong,string),string>();
            public List<(ulong,byte[])> Chat=new List<(ulong,byte[])>();
            // R644: room data on its way to Steam's servers (DataDelay): who wrote it, the key, the value, when it lands.
            public List<(ulong by,string key,string value,float at)> Writes=new List<(ulong,string,string,float)>();
        }
        public static ulong User;
        public static Dictionary<ulong,Lobby> Lobbies=new Dictionary<ulong,Lobby>();
        public static Dictionary<(ulong,Type),Action<object>> Handlers=new Dictionary<(ulong,Type),Action<object>>();
        public static Dictionary<int,object> Results=new Dictionary<int,object>();
        public static Dictionary<ulong,Queue<Action>> Pending=new Dictionary<ulong,Queue<Action>>();
        public static HashSet<ulong> Denied=new HashSet<ulong>();
        // R1197: users whose joins Steam turns away as too many (answer 15), and how often each user asked to join a room; users
        // whose every call comes back as failed (bIOFailure: nothing done, nothing said); users it does not answer, and the answers it kept (Late sends a user's); what a search asks for, as it is asked; and what the
        // list says of the people in a room the user is not in (null: as many as there are).
        public static readonly HashSet<ulong> Limited=new HashSet<ulong>(),Failing=new HashSet<ulong>(),Silent=new HashSet<ulong>();
        public static readonly Dictionary<ulong,int> JoinCount=new Dictionary<ulong,int>();
        public static readonly List<(ulong user,Action answer)> Held=new List<(ulong,Action)>();
        public static void Late(ulong user) {foreach(var h in Held.Where(h=>h.user==user).ToList()){Held.Remove(h);Enqueue(user,h.answer);}}
        public static Action<ulong,Dictionary<string,string>> Listing;
        public static Func<Lobby,int> Stands;
        // R1197: how often the game set a room's door (SetLobbyJoinable), whoever asked and whatever came of it.
        public static int DoorCalls;
        public static Dictionary<(ulong,string),string> Presence=new Dictionary<(ulong,string),string>();
        public static void Raise<T>(ulong user,T value) {if(Handlers.TryGetValue((user,typeof(T)),out var h))h(value);}
        // R1052: every room-data value as it reaches the servers (the room, the key, the value): a test watches the room's
        // record through it, not only between steps.
        public static Action<Lobby,string,string> Wrote;
        public static Dictionary<ulong,List<ulong>> SearchResults=new Dictionary<ulong,List<ulong>>();
        public static Dictionary<string,string> Filters=new Dictionary<string,string>();
        public static int RequiredSlots;
        // R1223: a near value sorts a search's answer and leaves nothing out; friendships (user, friend).
        public static List<(string key,int value)> Nears=new List<(string,int)>();
        public static readonly HashSet<(ulong user,ulong friend)> Friends=new HashSet<(ulong,ulong)>();
        // Relay-network ping locations per user and estimated pings between them (host election).
        public static Dictionary<ulong,string> PingLocations=new Dictionary<ulong,string>();
        public static Dictionary<(string,string),int> Pings=new Dictionary<(string,string),int>();
        // R1230: each user's pings to Valve's relay cities as its Steam has measured them (the city's code, ms); an empty list: not
        // measured. Whoever a test does not name lives in Frankfurt. And what a search asks of the distance (whose search, and
        // whether it is to look beyond the near regions), with the rooms Steam lists to nobody but one that does.
        public static readonly Dictionary<ulong,Dictionary<string,int>> Relays=new Dictionary<ulong,Dictionary<string,int>>();
        static readonly Dictionary<string,int> frankfurt=new Dictionary<string,int>{{"fra",9},{"ams",14},{"lhr",21},{"iad",95}};
        public static int Relay(SteamNetworkingPOPID city)
        {
            uint n=city.m_SteamNetworkingPOPID;string code=""+(char)(n>>16&255)+(char)(n>>8&255)+(char)(n&255)+(n>>24==0?"":""+(char)(n>>24));
            return (Relays.TryGetValue(User,out var mine)?mine:frankfurt).TryGetValue(code,out int ping)?ping:-1;
        }
        public static bool RelayFails;
        public static ELobbyDistanceFilter Reach=ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault;
        public static readonly List<(ulong user,bool far)> Reaches=new List<(ulong,bool)>();
        public static Func<Lobby,bool> Beyond;
        // Real Steam moves a room's ownership a moment after SetLobbyOwner: until then the old owner still
        // owns it. Seconds of that delay (0 = at once), and the changes still on their way.
        public static float OwnerDelay;
        public static Dictionary<ulong,(ulong to,float at)> OwnerChanges=new Dictionary<ulong,(ulong,float)>();
        // R644: real Steam batches SetLobbyData ("there is a slight delay before sending the data") while SetLobbyOwner
        // and LeaveLobby go out at once. Seconds a room-data write takes to reach the servers (0 = at once). A write
        // whose writer no longer owns the room when it lands is dropped, as the servers take room data from the
        // owner only; until then its writer reads its own value back (the Steam client's local copy).
        public static float DataDelay;
        // R695: Steam fails to make the next rooms asked for (its own time-out), this many times.
        public static int CreateFails;
        // Users whose connection to Steam is down (SteamUser.BLoggedOn false). Their lobby calls still go through here.
        public static HashSet<ulong> LoggedOff=new HashSet<ulong>();
        // R689 (the 11-15 build test): members one user's Steam does not list for a while although they are in the room
        // (viewer, member) - the PC a waiting room had just come to did not list the room's maker. Only that user's
        // member list and member data leave them out; the room itself, its chat and everyone else are as they were.
        public static HashSet<(ulong viewer,ulong member)> Unseen=new HashSet<(ulong,ulong)>();
        public static List<ulong> Listed(Lobby l)=>Unseen.Count==0?l.Members:l.Members.Where(m=>!Unseen.Contains((User,m))).ToList();
        // R918: Steam runs one lobby search at a time ("The old request will be canceled if a new one is started"): each
        // user's search on its way, the searches a newer one cancelled (their answers never come), and how many there were.
        public static Dictionary<ulong,int> OpenLists=new Dictionary<ulong,int>();
        public static HashSet<int> Superseded=new HashSet<int>();
        public static int SupersededSearches;
        static ulong nextLobby=1000; static int nextCall;
        // R1183: what each user's Steam may offer a new P2P session (P2P_Transport_ICE_Enable): -1 by the user's own Steam setting,
        // as it starts, 0 relays only. How often the game set it, and a Steam that refuses it.
        static readonly Dictionary<ulong,int> ice=new Dictionary<ulong,int>();
        public static int Ice(ulong user)=>ice.TryGetValue(user,out int v)?v:-1;
        public static int IceSets; public static bool IceRefused;
        public static bool SetIce(int value) {if(IceRefused)return false;ice[User]=value;IceSets++;return true;}
        public static void Reset() {Nears.Clear();Friends.Clear();DoorCalls=0;Limited.Clear();Failing.Clear();Silent.Clear();JoinCount.Clear();Held.Clear();Listing=null;Stands=null;UnityEngine.Random.Whole=null;UnityEngine.Random.Real=null;ice.Clear();IceSets=0;IceRefused=false;Lobbies.Clear();Presence.Clear();Handlers.Clear();Results.Clear();Pending.Clear();Denied.Clear();PingLocations.Clear();Pings.Clear();Relays.Clear();RelayFails=false;Reaches.Clear();Beyond=null;OwnerChanges.Clear();LoggedOff.Clear();Unseen.Clear();OpenLists.Clear();Superseded.Clear();FakeVoice.Reset();SupersededSearches=0;OwnerDelay=0;DataDelay=0;CreateFails=0;nextLobby=1000;nextCall=0;UnityEngine.Time.realtimeSinceStartup=0;Wrote=null;}
        // A game that dies without leaving: Steam drops the user from every lobby
        // and hands an owned lobby to the next member, and nothing of it runs again.
        public static void Crash(ulong user)
        {
            foreach(var l in Lobbies.Values.ToList()){l.Members.Remove(user);if(l.Owner==user)l.Owner=l.Members.FirstOrDefault();if(l.Members.Count==0)Lobbies.Remove(l.Id);}
            foreach(var k in Handlers.Keys.Where(k=>k.Item1==user).ToList())Handlers.Remove(k);Pending.Remove(user);
        }
        public static SteamAPICall_t Result(object value) {int id=++nextCall;Results[id]=value;return new SteamAPICall_t{Value=id};}
        public static void Enqueue(ulong user,Action action) {if(!Pending.ContainsKey(user))Pending[user]=new Queue<Action>();Pending[user].Enqueue(action);}
        public static void Dispatch() {if(!Pending.TryGetValue(User,out var q))return;int n=q.Count;for(int i=0;i<n;i++)q.Dequeue()();}
        public static Lobby Get(CSteamID id)
        {
            if(!Lobbies.TryGetValue(id.m_SteamID,out var l))return null;
            if(OwnerChanges.TryGetValue(l.Id,out var change)&&UnityEngine.Time.realtimeSinceStartup>=change.at)
            {OwnerChanges.Remove(l.Id);if(l.Members.Contains(change.to))l.Owner=change.to;}
            // Room data that has reached the servers by now, in the order written: kept only from the room's owner.
            while(l.Writes.Count>0&&UnityEngine.Time.realtimeSinceStartup>=l.Writes[0].at)
            // R1011: a write of no value is a delete (DeleteLobbyData).
            {var w=l.Writes[0];l.Writes.RemoveAt(0);if(w.by==l.Owner){if(w.value==null)l.Data.Remove(w.key);else{l.Data[w.key]=w.value;Wrote?.Invoke(l,w.key,w.value);}}}
            return l;
        }
        public static SteamAPICall_t Create(ELobbyType type,int limit)
        {if(CreateFails>0||Failing.Contains(User)){if(CreateFails>0)CreateFails--;return Result(new LobbyCreated_t{m_ulSteamIDLobby=0,m_eResult=EResult.k_EResultFail});}
         ulong id=++nextLobby;var l=new Lobby{Id=id,Owner=User,Limit=limit,Type=type};l.Members.Add(User);Lobbies[id]=l;return Result(new LobbyCreated_t{m_ulSteamIDLobby=id,m_eResult=EResult.k_EResultOK});}
    }
    public static class Packsize { public static bool Test()=>true; }
    public static class DllCheck { public static bool Test()=>true; }
    public static class SteamAPI {public static ESteamAPIInitResult InitEx(out string message){message="";return ESteamAPIInitResult.k_ESteamAPIInitResult_OK;}public static void RunCallbacks()=>FakeSteam.Dispatch();public static void Shutdown(){} }
    public static class SteamUser { public static CSteamID GetSteamID()=>new CSteamID(FakeSteam.User);public static bool BLoggedOn()=>!FakeSteam.LoggedOff.Contains(FakeSteam.User);
        // R1168: voice (FakeVoice.cs).
        public static void StartVoiceRecording()=>FakeVoice.Mic(FakeSteam.User).Start();
        public static void StopVoiceRecording()=>FakeVoice.Mic(FakeSteam.User).Stop();
        public static EVoiceResult GetAvailableVoice(out uint size)=>FakeVoice.Mic(FakeSteam.User).Available(out size);
        public static EVoiceResult GetVoice(bool compressed,byte[] into,uint size,out uint written)=>FakeVoice.Mic(FakeSteam.User).Take(into,size,out written);
        public static EVoiceResult DecompressVoice(byte[] voice,uint size,byte[] into,uint room,out uint written,uint rate)=>FakeVoice.Decompress(voice,size,into,room,out written,rate);
    }
    public struct SteamNetworkPingLocation_t { public string Text; }
    public struct SteamNetworkingPOPID { public uint m_SteamNetworkingPOPID; public SteamNetworkingPOPID(uint value) { m_SteamNetworkingPOPID=value; } }
    public static class Constants
    {
        public const int k_cchMaxSteamNetworkingPingLocationString=1024;
        public const int k_nSteamNetworkingSend_Unreliable=0,k_nSteamNetworkingSend_NoNagle=1,k_nSteamNetworkingSend_Reliable=8,k_nSteamNetworkingSend_AutoRestartBrokenSession=32,k_nSteamNetworkConnectionInfoFlags_Relayed=16;
        public const int k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Default=-1,k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Disable=0;
    }
    public enum ESteamNetworkingConfigValue { k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable=104 }
    public enum ESteamNetworkingConfigScope { k_ESteamNetworkingConfig_Global=1 }
    public enum ESteamNetworkingConfigDataType { k_ESteamNetworkingConfig_Int32=1 }
    public static class SteamNetworkingUtils
    {
        public static void InitRelayNetworkAccess(){}
        public static bool SetConfigValue(ESteamNetworkingConfigValue value,ESteamNetworkingConfigScope scope,IntPtr scopeObject,ESteamNetworkingConfigDataType type,IntPtr data)
        =>value==ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable&&scope==ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global&&scopeObject==IntPtr.Zero
          &&type==ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32&&FakeSteam.SetIce(System.Runtime.InteropServices.Marshal.ReadInt32(data));
        public static float GetLocalPingLocation(out SteamNetworkPingLocation_t result)
        {if(FakeSteam.PingLocations.TryGetValue(FakeSteam.User,out var text)){result=new SteamNetworkPingLocation_t{Text=text};return 1f;}result=default;return -1f;}
        public static void ConvertPingLocationToString(ref SteamNetworkPingLocation_t location,out string text,int size)=>text=location.Text;
        public static bool ParsePingLocationString(string text,out SteamNetworkPingLocation_t result){result=new SteamNetworkPingLocation_t{Text=text};return !string.IsNullOrEmpty(text);}
        public static int EstimatePingTimeBetweenTwoLocations(ref SteamNetworkPingLocation_t a,ref SteamNetworkPingLocation_t b)
        =>FakeSteam.Pings.TryGetValue((a.Text,b.Text),out int ping)||FakeSteam.Pings.TryGetValue((b.Text,a.Text),out ping)?ping:-1;
        // R1230.
        public static int GetPingToDataCenter(SteamNetworkingPOPID city,out SteamNetworkingPOPID via) {if(FakeSteam.RelayFails)throw new InvalidOperationException("no relays (a test)");via=city;return FakeSteam.Relay(city);}
        public static int GetDirectPingToPOP(SteamNetworkingPOPID city)=>FakeSteam.Relay(city);
    }
    public static class SteamUtils
    {
        public static bool GetImageSize(int image, out uint width, out uint height) { width = height = 0; return false; }
        public static bool GetImageRGBA(int image, byte[] dest, int size) => false;
        public static AppId_t GetAppID()=>new AppId_t(480);
        // Steam's server clock (whole seconds), the same for every simulated user.
        public static uint GetServerRealTime()=>1000000u+(uint)UnityEngine.Time.realtimeSinceStartup;
    }
    public static class SteamFriends
    {
        public static int GetLargeFriendAvatar(CSteamID id) => 0;
        public static bool RequestUserInformation(CSteamID id, bool nameOnly) => false;
        public static string GetFriendPersonaName(CSteamID id)=>"Player "+id.m_SteamID;
        public static void ActivateGameOverlayInviteDialog(CSteamID id){}
        // R1223: who is whose friend (user, friend): the public room list marks a room with one in it.
        public static bool HasFriend(CSteamID id,EFriendFlags flags)=>FakeSteam.Friends.Contains((FakeSteam.User,id.m_SteamID));
        // The session tests never exercise the friend list; these keep it compiling.
        public static int GetFriendCount(EFriendFlags flags)=>0;
        public static CSteamID GetFriendByIndex(int index,EFriendFlags flags)=>new CSteamID(0);
        public static EPersonaState GetFriendPersonaState(CSteamID id)=>EPersonaState.k_EPersonaStateOffline;
        public static bool GetFriendGamePlayed(CSteamID id,out FriendGameInfo_t info) {info=default;return false;}
        public static string GetFriendRichPresence(CSteamID id,string key)=>FakeSteam.Presence.TryGetValue((id.m_SteamID,key),out var v)?v:"";
        public static bool SetRichPresence(string key,string value) {if(string.IsNullOrEmpty(value))FakeSteam.Presence.Remove((FakeSteam.User,key));else FakeSteam.Presence[(FakeSteam.User,key)]=value;return true;}
        public static void ClearRichPresence() {foreach(var k in FakeSteam.Presence.Keys.Where(k=>k.Item1==FakeSteam.User).ToList())FakeSteam.Presence.Remove(k);}
    }
    public static class SteamMatchmaking
    {
        public static CSteamID GetLobbyOwner(CSteamID id)=>new CSteamID(FakeSteam.Get(id)?.Owner??0);
        public static string GetLobbyData(CSteamID id,string key)
        {
            var lobby=FakeSteam.Get(id);if(lobby==null)return "";
            // A writer reads its own value back before it has reached the servers.
            for(int i=lobby.Writes.Count-1;i>=0;i--)if(lobby.Writes[i].by==FakeSteam.User&&lobby.Writes[i].key==key)return lobby.Writes[i].value??"";
            return lobby.Data.TryGetValue(key,out var value)?value:"";
        }
        // R1011: the room's data listed key by key, and a key's delete (the owner's only, on its way as SetLobbyData's
        // writes are: a write of no value).
        public static int GetLobbyDataCount(CSteamID id)=>View(id).Count;
        public static bool GetLobbyDataByIndex(CSteamID id,int index,out string key,int keySize,out string value,int valueSize)
        {var view=View(id);if(index<0||index>=view.Count){key=value="";return false;}key=view[index].Key;value=view[index].Value;return true;}
        public static bool DeleteLobbyData(CSteamID id,string key)
        {
            var l=FakeSteam.Get(id);if(l==null||l.Owner!=FakeSteam.User)return false;
            if(FakeSteam.DataDelay<=0){l.Data.Remove(key);return true;}
            // "This will only send the data if the key existed."
            if(!View(id).Exists(p=>p.Key==key))return true;
            l.Writes.Add((FakeSteam.User,key,null,UnityEngine.Time.realtimeSinceStartup+FakeSteam.DataDelay));return true;
        }
        // The room's data as this user's Steam client holds it: what reached the servers, then its own writes on their way.
        static List<KeyValuePair<string,string>> View(CSteamID id)
        {
            var l=FakeSteam.Get(id);if(l==null)return new List<KeyValuePair<string,string>>();
            var data=new Dictionary<string,string>(l.Data);
            foreach(var w in l.Writes)if(w.by==FakeSteam.User){if(w.value==null)data.Remove(w.key);else data[w.key]=w.value;}
            return data.ToList();
        }
        public static bool SetLobbyData(CSteamID id,string key,string value)
        {
            var l=FakeSteam.Get(id);if(l==null||l.Owner!=FakeSteam.User)return false;
            if(FakeSteam.DataDelay<=0){l.Data[key]=value;FakeSteam.Wrote?.Invoke(l,key,value);return true;}
            // "This will only send the data if it has changed."
            if((l.Data.ContainsKey(key)||l.Writes.Exists(w=>w.by==FakeSteam.User&&w.key==key))&&GetLobbyData(id,key)==value)return true;
            l.Writes.Add((FakeSteam.User,key,value,UnityEngine.Time.realtimeSinceStartup+FakeSteam.DataDelay));return true;
        }
        public static int GetNumLobbyMembers(CSteamID id) {var lobby=FakeSteam.Get(id);return lobby==null?0:FakeSteam.Stands!=null&&!lobby.Members.Contains(FakeSteam.User)?FakeSteam.Stands(lobby):FakeSteam.Listed(lobby).Count;}
        public static CSteamID GetLobbyMemberByIndex(CSteamID id,int i)=>new CSteamID(FakeSteam.Listed(FakeSteam.Get(id))[i]);
        public static string GetLobbyMemberData(CSteamID id,CSteamID user,string key) {var lobby=FakeSteam.Get(id);return lobby!=null&&!FakeSteam.Unseen.Contains((FakeSteam.User,user.m_SteamID))&&lobby.MemberData.TryGetValue((user.m_SteamID,key),out var value)?value:"";}
        public static void SetLobbyMemberData(CSteamID id,string key,string value) {var l=FakeSteam.Get(id);if(l!=null)l.MemberData[(FakeSteam.User,key)]=value;}
        public static bool InviteUserToLobby(CSteamID lobby,CSteamID invitee)
        {ulong from=FakeSteam.User;FakeSteam.Enqueue(invitee.m_SteamID,()=>FakeSteam.Raise(invitee.m_SteamID,new LobbyInvite_t{m_ulSteamIDUser=from,m_ulSteamIDLobby=lobby.m_SteamID}));return true;}
        // R1223: a room put on the public list and taken off it again; the owner's only.
        public static bool SetLobbyType(CSteamID id,ELobbyType type) {var l=FakeSteam.Get(id);if(l==null||l.Owner!=FakeSteam.User)return false;l.Type=type;return true;}
        public static bool SetLobbyMemberLimit(CSteamID id,int limit) {var l=FakeSteam.Get(id);if(l==null||l.Owner!=FakeSteam.User)return false;l.Limit=limit;return true;}
        public static bool SetLobbyJoinable(CSteamID id,bool value) {FakeSteam.DoorCalls++;var l=FakeSteam.Get(id);if(l==null||l.Owner!=FakeSteam.User)return false;l.Joinable=value;return true;}
        // R538: a lobby's data for someone who is not in it. The answer comes as a callback on that user's next
        // dispatch: success while the lobby exists (GetLobbyData then reads it), failure once it is gone.
        public static bool RequestLobbyData(CSteamID id)
        {
            ulong user=FakeSteam.User,lobby=id.m_SteamID;
            FakeSteam.Enqueue(user,()=>FakeSteam.Raise(user,new LobbyDataUpdate_t{m_ulSteamIDLobby=lobby,m_ulSteamIDMember=lobby,m_bSuccess=(byte)(FakeSteam.Get(new CSteamID(lobby))!=null?1:0)}));
            return true;
        }
        public static bool SetLobbyOwner(CSteamID id,CSteamID owner)
        {
            var l=FakeSteam.Get(id);if(l==null||l.Owner!=FakeSteam.User||!l.Members.Contains(owner.m_SteamID))return false;
            if(FakeSteam.OwnerDelay<=0){l.Owner=owner.m_SteamID;return true;}
            // Asking again for the same new owner does not restart Steam's clock.
            if(!FakeSteam.OwnerChanges.TryGetValue(l.Id,out var change)||change.to!=owner.m_SteamID)
                FakeSteam.OwnerChanges[l.Id]=(owner.m_SteamID,UnityEngine.Time.realtimeSinceStartup+FakeSteam.OwnerDelay);
            return true;
        }
        public static SteamAPICall_t CreateLobby(ELobbyType type,int limit)=>FakeSteam.Create(type,limit);
        public static SteamAPICall_t JoinLobby(CSteamID id)
        {
            // R1011: the answer says why - no such room, a player refused or a room shut to newcomers, or no free place
            // (Full: what a party member following its leader tries again for a while, SteamSession.FollowAgain). Which
            // answer real Steam gives a room shut with SetLobbyJoinable is not checked; the game treats every one but
            // Full alike.
            var l=FakeSteam.Get(id);
            FakeSteam.JoinCount[FakeSteam.User]=(FakeSteam.JoinCount.TryGetValue(FakeSteam.User,out int joins)?joins:0)+1;
            var answer=FakeSteam.Limited.Contains(FakeSteam.User)?EChatRoomEnterResponse.k_EChatRoomEnterResponseRatelimitExceeded
                :l==null?EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist
                :FakeSteam.Denied.Contains(FakeSteam.User)||FakeSteam.Failing.Contains(FakeSteam.User)||!l.Joinable?EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed
                :l.Members.Count>=l.Limit?EChatRoomEnterResponse.k_EChatRoomEnterResponseFull
                :EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            if(answer==EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess&&!l.Members.Contains(FakeSteam.User))l.Members.Add(FakeSteam.User);
            return FakeSteam.Result(new LobbyEnter_t{m_EChatRoomEnterResponse=(uint)answer});
        }
        public static void LeaveLobby(CSteamID id) {var l=FakeSteam.Get(id);if(l==null)return;l.Members.Remove(FakeSteam.User);if(l.Owner==FakeSteam.User)l.Owner=l.Members.FirstOrDefault();if(l.Members.Count==0)FakeSteam.Lobbies.Remove(l.Id);}
        public static void AddRequestLobbyListStringFilter(string key,string value,ELobbyComparison comparison)=>FakeSteam.Filters[key]=value;
        public static void AddRequestLobbyListNearValueFilter(string key,int value)=>FakeSteam.Nears.Add((key,value));
        public static void AddRequestLobbyListFilterSlotsAvailable(int n)=>FakeSteam.RequiredSlots=n;
        public static void AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter f)=>FakeSteam.Reach=f;
        public static void AddRequestLobbyListResultCountFilter(int n){}
        public static SteamAPICall_t RequestLobbyList()
        {
            FakeSteam.Listing?.Invoke(FakeSteam.User,FakeSteam.Filters);
            bool far=FakeSteam.Reach==ELobbyDistanceFilter.k_ELobbyDistanceFilterFar;FakeSteam.Reaches.Add((FakeSteam.User,far));
            FakeSteam.SearchResults[FakeSteam.User]=FakeSteam.Lobbies.Values.Where(l=>(l.Type==ELobbyType.k_ELobbyTypePublic||l.Type==ELobbyType.k_ELobbyTypeInvisible)&&(l.Stale||l.Joinable&&l.Limit-l.Members.Count>=Math.Max(1,FakeSteam.RequiredSlots))&&(far||FakeSteam.Beyond==null||!FakeSteam.Beyond(l))&&FakeSteam.Filters.All(f=>l.Data.TryGetValue(f.Key,out var v)&&v==f.Value))
                .OrderBy(l=>FakeSteam.Nears.Sum(n=>l.Data.TryGetValue(n.key,out var v)&&int.TryParse(v,out int at)?Math.Abs(at-n.value):1000000)).Select(l=>l.Id).ToList();
            // Steam's filters last for one search.
            FakeSteam.Filters.Clear();FakeSteam.Nears.Clear();FakeSteam.RequiredSlots=0;FakeSteam.Reach=ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault;
            var call=FakeSteam.Result(new LobbyMatchList_t{m_nLobbiesMatching=(uint)FakeSteam.SearchResults[FakeSteam.User].Count});
            // R918: one search at a time - this one cancels the user's search still on its way.
            if(FakeSteam.OpenLists.TryGetValue(FakeSteam.User,out int open)){FakeSteam.Superseded.Add(open);FakeSteam.SupersededSearches++;}
            FakeSteam.OpenLists[FakeSteam.User]=call.Value;
            return call;
        }
        public static CSteamID GetLobbyByIndex(int i)=>new CSteamID(FakeSteam.SearchResults[FakeSteam.User][i]);
        public static bool SendLobbyChatMsg(CSteamID id,byte[] bytes,int length)
        {
            var l=FakeSteam.Get(id);int index=l.Chat.Count;l.Chat.Add((FakeSteam.User,bytes));
            foreach(ulong user in l.Members.ToArray()) {ulong peer=user;FakeSteam.Enqueue(peer,()=>{if(FakeSteam.Handlers.TryGetValue((peer,typeof(LobbyChatMsg_t)),out var h))h(new LobbyChatMsg_t{m_ulSteamIDLobby=id.m_SteamID,m_iChatID=(uint)index});});}return true;
        }
        public static int GetLobbyChatEntry(CSteamID id,int index,out CSteamID sender,byte[] bytes,int max,out EChatEntryType type)
        {var entry=FakeSteam.Get(id).Chat[index];sender=new CSteamID(entry.Item1);type=EChatEntryType.k_EChatEntryTypeChatMsg;int n=Math.Min(max,entry.Item2.Length);Array.Copy(entry.Item2,bytes,n);return n;}
    }
}
