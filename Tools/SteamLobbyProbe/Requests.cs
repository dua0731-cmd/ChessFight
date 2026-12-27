using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Steamworks;

namespace SteamLobbyProbe
{
    interface IDropped { void Drop(); }

    // One call that Steam answers later. The answer to a call nobody waits for any more goes to `late` (a room that Steam makes
    // after all must be left again) or nowhere.
    sealed class Waiting<T> : IDropped
    {
        readonly CallResult<T> result; readonly Action<T> late; bool dropped;
        public bool Done, Failed; public T Value;

        public Waiting(SteamAPICall_t call, Action<T> late)
        {
            this.late = late;
            if (call == SteamAPICall_t.Invalid) { Done = Failed = true; return; }
            result = CallResult<T>.Create(Came);
            result.Set(call);
        }
        void Came(T value, bool failed)
        {
            if (dropped) { if (!failed && late != null) late(value); return; }
            Value = value; Failed = failed; Done = true;
        }
        // (The answer may be here already, with nobody left to look at it: the user stopped the program in the very same moment.)
        public void Drop()
        {
            if (dropped) return;
            dropped = true;
            if (late == null) { if (result != null) result.Dispose(); } else if (Done && !Failed) late(Value);
        }
    }

    // What one search asks for: the filters of the game's own search (SteamSession.Search), in its order.
    sealed class Query
    {
        public string What = "";                // for the raw data
        public string Mode = "";
        public bool Seats = true;               // the filter for a free seat
        public int Part = -1, Count = 50;
        public string Talk;                     // looks for the hidden room the two PCs talk in, by its four figures
        public bool OneString, Bare;            // only our first string; no string at all (and no seat filter)
        public bool World;                      // from everywhere; the game asks for what is near, as Steam sees it

        public void Ask()
        {
            if (Talk != null)
            {
                Equal("protocol", Rules.Protocol); Equal("kind", Rules.TalkKind); Equal("code", Talk);
                SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
                SteamMatchmaking.AddRequestLobbyListResultCountFilter(50);
                return;
            }
            if (!Bare) Equal("protocol", Rules.Protocol);
            if (!Bare && !OneString)
            {
                Equal("build", Rules.Build); Equal("kind", Rules.RoomKind); Equal("open", "1"); Equal("private", "0"); Equal("mode", Mode); Equal("size", "5");
                if (Seats) SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(1);
                if (Part >= 0) Equal("part", Part.ToString(CultureInfo.InvariantCulture));
            }
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(World ? ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide : ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(Count);
        }
        static void Equal(string key, string value) { SteamMatchmaking.AddRequestLobbyListStringFilter(key, value, ELobbyComparison.k_ELobbyComparisonEqual); }
    }

    // One room of an answer, as the answer tells of it. The number of the room never leaves this program.
    sealed class Found { public ulong Room; public int People, Limit; public string Number; }

    sealed class Answer
    {
        public double Sent, Came;
        public int Misses;                      // tries before this one that got no answer
        public readonly List<Found> Rooms = new List<Found>();
        public Found Of(ulong room) { foreach (var r in Rooms) if (r.Room == room) return r; return null; }
    }

    sealed class Done { public ulong Room; public double Took; }

    // The raw data (.csv): a line for everything that was asked and answered. No Steam ID, no name and no room's number in it.
    sealed class Raw
    {
        readonly StringBuilder text = new StringBuilder("시각(초),항목,몇 번째,한 일,보낸 때(초),걸린 시간(초),답에 온 방 수,우리 방,사람 수,정원,번호,메모\r\n");
        readonly IClock clock; public double Zero; public string Item = "", Turn = "";
        public Raw(IClock clock) { this.clock = clock; Zero = clock.Now; }
        public override string ToString() { return text.ToString(); }

        public void Row(string what, double sent, double took, string rooms, string ours, string people, string limit, string number, string note)
        {
            string[] cells = { Number(clock.Now - Zero), Item, Turn, what, sent < 0 ? "" : Number(sent - Zero), took < 0 ? "" : Number(took), rooms, ours, people, limit, number, note };
            for (int i = 0; i < cells.Length; i++) text.Append(i > 0 ? "," : "").Append(Cell(cells[i]));
            text.Append("\r\n");
        }
        public void Note(string what, string note) { Row(what, -1, -1, "", "", "", "", "", note); }
        static string Number(double seconds) { return seconds.ToString("0.000", CultureInfo.InvariantCulture); }
        static string Cell(string s) { return s == null ? "" : s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\""; }
    }

    // The calls to Steam: one search at a time and not too many of them, twenty seconds of patience, five tries.
    sealed class Requests
    {
        readonly IClock clock; readonly Raw raw;
        readonly List<IDropped> kept = new List<IDropped>();    // calls whose answer may still come, held against the garbage collector
        public readonly List<double> Searched = new List<double>(), Made = new List<double>(), Entered = new List<double>();
        public int SearchesLost, RoomsLost, EntriesLost;
        readonly Queue<double> makes = new Queue<double>(), entries = new Queue<double>();      // when, in the last minute
        public string TooMany;                  // Steam's own limit was met: what was asked for how often. It is never pressed.
        Waiting<LobbyMatchList_t> list; double listSent, searchFrom = double.MinValue, makeFrom = double.MinValue;
        int searchFails, makeFails, enterFails; bool closed;
        double until = double.MaxValue, hurry = double.MaxValue; string untilWhy = "";

        public Requests(IClock clock, Raw raw) { this.clock = clock; this.raw = raw; }

        // From then on every wait in here ends in a SkipItem.
        public void Limit(double at, string why) { until = at; untilWhy = why; }
        public void InTime() { if (clock.Now >= until) throw new SkipItem(untilWhy); if (clock.Now >= hurry) throw new SkipItem("Steam의 답이 늦음"); }
        // The same for a few steps within an item.
        public void Hurry(double at) { hurry = at; }
        // The run is over. A room or an entry that Steam answers with after this is left again at once.
        public void Close() { closed = true; foreach (var call in kept) call.Drop(); }

        public IEnumerator Pause(double seconds)
        {
            double end = clock.Now + seconds;
            while (clock.Now < end) { InTime(); yield return null; }
        }

        // A search starts only when the one before was answered (or is twenty seconds old): Steam runs one at a time for a PC and
        // throws the older one away.
        public IEnumerator Search(Query q, Answer a)
        {
            while (true)
            {
                // (An item that was given up may have left a search on its way: its answer asks for the pause as well.)
                while (list != null && !list.Done && clock.Now - listSent < Rules.NoAnswer) { InTime(); yield return null; }
                if (list != null) { list = null; searchFrom = Math.Max(clock.Now + Rules.AfterAnswer, listSent + Rules.BetweenSearches); }
                while (clock.Now < searchFrom) { InTime(); yield return null; }
                InTime();
                q.Ask();
                a.Sent = listSent = clock.Now;
                var call = list = new Waiting<LobbyMatchList_t>(SteamMatchmaking.RequestLobbyList(), null);
                while (!call.Done && clock.Now - a.Sent < Rules.NoAnswer) { InTime(); yield return null; }
                list = null; a.Came = clock.Now;
                searchFrom = Math.Max(a.Came + Rules.AfterAnswer, a.Sent + Rules.BetweenSearches);
                if (call.Done && !call.Failed)
                {
                    searchFails = 0; Searched.Add(a.Came - a.Sent); Read(a, (int)call.Value.m_nLobbiesMatching);
                    yield break;
                }
                bool silent = !call.Done;
                if (silent) call.Drop();
                a.Misses++; SearchesLost++;
                raw.Row(q.What + " 검색", a.Sent, a.Came - a.Sent, "", "", "", "", "", silent ? "답이 없어 버림" : "Steam이 실패라고 답함");
                if (++searchFails >= Rules.FailsInARow) { searchFails = 0; throw new SkipItem(TooOften("방 검색", silent, "")); }
                if (!silent) searchFrom = clock.Now + Rules.RetryPause;
            }
        }
        // At once, in the same tick: what the list says of a room is as old as the answer it came with.
        static void Read(Answer a, int count)
        {
            a.Rooms.Clear();
            for (int i = 0; i < count; i++)
            {
                CSteamID room = SteamMatchmaking.GetLobbyByIndex(i);
                if (room.m_SteamID == 0) continue;
                a.Rooms.Add(new Found
                {
                    Room = room.m_SteamID, People = SteamMatchmaking.GetNumLobbyMembers(room), Limit = SteamMatchmaking.GetLobbyMemberLimit(room),
                    Number = SteamMatchmaking.GetLobbyData(room, "num")
                });
            }
        }

        public IEnumerator Make(ELobbyType type, int limit, Done into)
        {
            while (true)
            {
                while (clock.Now < makeFrom) { InTime(); yield return null; }
                double sent = clock.Now; int lately = Lately(makes, sent);
                var call = new Waiting<LobbyCreated_t>(SteamMatchmaking.CreateLobby(type, limit), LeaveLate);
                kept.Add(call);
                while (!call.Done && clock.Now - sent < Rules.NoAnswer) yield return null;
                makeFrom = clock.Now + Rules.BetweenRooms;
                if (call.Done && !call.Failed && call.Value.m_eResult == EResult.k_EResultOK && call.Value.m_ulSteamIDLobby != 0)
                {
                    kept.Remove(call); makeFails = 0; into.Room = call.Value.m_ulSteamIDLobby; into.Took = clock.Now - sent; Made.Add(into.Took);
                    raw.Row("방 만들기", sent, into.Took, "", "", "", "", "", "됨");
                    yield break;
                }
                bool silent = !call.Done; string why = silent ? "" : call.Failed ? "까닭 없는 실패" : Words.Of(call.Value.m_eResult);
                if (silent) call.Drop(); else kept.Remove(call);
                RoomsLost++;
                raw.Row("방 만들기", sent, clock.Now - sent, "", "", "", "", "", silent ? "답이 없어 버림" : "안 됨: " + why);
                if (!silent && !call.Failed && call.Value.m_eResult == EResult.k_EResultLimitExceeded)
                    throw new SkipItem(TooMany = "Steam이 방을 너무 많이 만들었다고 거절함(답 25). 지난 1분에 " + lately + "번 만듦");
                if (++makeFails >= Rules.FailsInARow) { makeFails = 0; throw new SkipItem(TooOften("방 만들기", silent, why)); }
                if (!silent) makeFrom = clock.Now + 2 * Rules.RetryPause;
            }
        }
        static void LeaveLate(LobbyCreated_t c) { if (c.m_eResult == EResult.k_EResultOK && c.m_ulSteamIDLobby != 0) SteamMatchmaking.LeaveLobby(new CSteamID(c.m_ulSteamIDLobby)); }

        // Only ever for the room the two PCs talk in.
        public IEnumerator Enter(ulong room, Done into)
        {
            bool late = false;
            while (true)
            {
                double sent = clock.Now; int lately = Lately(entries, sent);
                var call = new Waiting<LobbyEnter_t>(SteamMatchmaking.JoinLobby(new CSteamID(room)), e => { if (closed && Welcome(e)) SteamMatchmaking.LeaveLobby(new CSteamID(room)); else late |= Welcome(e); });
                kept.Add(call);
                while (!call.Done && !late && clock.Now - sent < Rules.NoAnswer) yield return null;
                if (late || call.Done && !call.Failed && Welcome(call.Value))
                {
                    if (call.Done) kept.Remove(call);
                    enterFails = 0; into.Room = room; into.Took = clock.Now - sent;
                    if (!late) Entered.Add(into.Took);
                    raw.Row("이야기 방 입장", sent, into.Took, "", "", "", "", "", late ? "늦게 온 답으로 들어감" : "됨");
                    yield break;
                }
                bool silent = !call.Done; string why = silent ? "" : call.Failed ? "까닭 없는 실패" : Words.Of((EChatRoomEnterResponse)call.Value.m_EChatRoomEnterResponse);
                if (silent) call.Drop(); else kept.Remove(call);
                EntriesLost++;
                raw.Row("이야기 방 입장", sent, clock.Now - sent, "", "", "", "", "", silent ? "답이 없어 버림" : "안 됨: " + why);
                if (!silent && !call.Failed && call.Value.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseRatelimitExceeded)
                    throw new SkipItem(TooMany = "Steam이 너무 자주 들어온다고 거절함(답 15). 지난 1분에 " + lately + "번 들어감");
                if (++enterFails >= Rules.FailsInARow) { enterFails = 0; throw new SkipItem(TooOften("이야기 방 입장", silent, why)); }
                double again = clock.Now + (silent ? 0 : 2 * Rules.RetryPause);
                while (clock.Now < again) yield return null;
            }
        }
        static int Lately(Queue<double> times, double now)
        {
            while (times.Count > 0 && now - times.Peek() > 60) times.Dequeue();
            times.Enqueue(now);
            return times.Count;
        }
        static bool Welcome(LobbyEnter_t e) { return e.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess; }

        static string TooOften(string what, bool silent, string why)
        {
            return what + "에 Steam이 다섯 번 잇달아 " + (silent ? "20초 동안 답하지 않음" : why == "" ? "실패라고 답함" : "안 된다고 답함(" + why + ")");
        }
    }

    // Steam's own reasons, in Korean.
    static class Words
    {
        public static string Of(EResult r)
        {
            switch (r)
            {
                case EResult.k_EResultFail: return "까닭 없는 실패";
                case EResult.k_EResultNoConnection: return "이 PC의 Steam이 서버에 이어져 있지 않음";
                case EResult.k_EResultAccessDenied: return "이 계정은 이 앱의 방을 만들 수 없음";
                case EResult.k_EResultTimeout: return "Steam 서버가 답하지 않음";
                case EResult.k_EResultLimitExceeded: return "방을 너무 많이 만들었다고 거절함";
                default: return "답 번호 " + ((int)r).ToString(CultureInfo.InvariantCulture);
            }
        }
        public static string Of(EChatRoomEnterResponse r)
        {
            switch (r)
            {
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist: return "방이 이미 없음";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed: return "들어갈 수 없는 방";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseFull: return "방이 꽉 참";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseError: return "까닭 없는 실패";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseLimited: return "5달러를 쓴 적이 없는 제한 계정이라 방에 들어갈 수 없음";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseCommunityBan: return "이 계정은 커뮤니티 이용이 막혀 있음";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseMemberBlockedYou: return "상대 계정이 이 계정을 차단해 둠";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseYouBlockedMember: return "이 계정이 상대 계정을 차단해 둠";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseRatelimitExceeded: return "너무 자주 들어온다고 거절함";
                default: return "답 번호 " + ((int)r).ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}
