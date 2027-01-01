using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    // R1197 (2026-12-27, the user on the capacity study's advice: "그냥 추천대로 진행해"; Docs/Network/CAPACITY_STUDY.md 8-1,
    // SESSION §22, whose letters the gaps below go by). Two things about the answers Steam gives to this PC's calls:
    //   - they are written down, in every build. The study had to guess how fast Steam answers, how many joins a minute it takes
    //     from one PC and what its list of rooms says of the people in them; Player.log now tells. No name, no Steam ID and no
    //     room's number is in these lines;
    //   - what the game does when Steam answers badly, or not at all, and which rooms it asks for when there are more of them
    //     than Steam lists. All of this is behind MatchFixes: off, the session does what it did before.
    public sealed partial class SteamSession
    {
        // ---- What Steam answered ----

        // The call on its way (one at a time, `pending`), and when each join and each room of the last minute was asked for.
        string calling = ""; float calledAt;
        readonly Queue<float> joinTimes = new Queue<float>(), makeTimes = new Queue<float>();
        // The same list again is only counted, for a minute.
        const float SameListEvery = 60f, SlowAnswer = 3f;
        readonly Dictionary<string, (string said, int again, float at)> lists = new Dictionary<string, (string said, int again, float at)>();

        // (A member goes where its leader is, and cannot tell yet what kind of room that is.)
        string RoomWord(bool match) => !match ? "파티 방" : rejoining ? "하던 경기 방" : joinedByNumber ? "번호로 들어간 방"
            : way != Way.None ? (way == Way.Quick ? "빠른 입장 방" : way == Way.List ? "목록에서 고른 방" : "예약한 방")   // R1223
            : !IsLeader ? "파티장이 간 방" : privateRoom ? "만든 방" : "매칭 방";

        // Without Unity's stack trace, fifteen times as long as the line itself: a test build sends its log to the others.
        static void Say(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);
        void Answered(string what, float asked)
        {
            float now = Time.realtimeSinceStartup, still = 0;
            foreach (var s in stalls) if (s.at > asked) still += s.length;
            Say($"[ChessFight] Steam의 답: {what} | {now - asked:0.00}초{(still > 0 ? $"(이 PC가 멈춰 있던 {still:0.0}초 포함)" : "")} | t {now:0.0}");
        }

        // An answer is taken when this PC polls: one that waited for a scene to load would look like a slow Steam. The polls that
        // came Stall or more after the one before (or after the call itself, for the first), and by how much.
        const float Stall = 1f;
        readonly Queue<(float at, float length)> stalls = new Queue<(float at, float length)>();
        float tickAt;
        void NoteStall()
        {
            float now = Time.realtimeSinceStartup, gap = now - Math.Max(tickAt, calledAt);
            tickAt = now;
            if (gap < Stall) return;
            stalls.Enqueue((now, gap));
            if (stalls.Count > 8) stalls.Dequeue();
        }

        // The moment of a join, or of a room asked for: kept for a minute.
        static float Counted(Queue<float> times)
        {
            float now = Time.realtimeSinceStartup;
            while (times.Count > 0 && now - times.Peek() > 60f) times.Dequeue();
            times.Enqueue(now);
            return now;
        }
        static int Lately(Queue<float> times, float seconds)
        {
            float now = Time.realtimeSinceStartup;
            return times.Count(t => now - t <= seconds);
        }

        void AnsweredMake(string what, bool failed, EResult result, float asked) =>
            Answered(what + " 만들기 " + (failed ? "답을 받지 못함" : result == EResult.k_EResultOK ? "됨" : $"안 됨({result})"), asked);

        void AnsweredJoin(string what, bool failed, uint answer, float asked)
        {
            string said = failed ? "답을 받지 못함"
                : answer == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess ? "됨" : $"안 됨({answer}, {(EChatRoomEnterResponse)answer})";
            if (TooMany(failed, answer))
                said += $", 지난 10초에 입장 {Lately(joinTimes, 10)}번, 1분에 입장 {Lately(joinTimes, 60)}번과 방 만들기 {Lately(makeTimes, 60)}번";
            Answered($"{what} 입장 {said}", asked);
        }

        // The rooms of a search's answer, by what Steam's list says of the people in them (GetNumLobbyMembers of a room this PC is
        // not in; 0: it does not say). True when one has somebody in it and a place free.
        bool AnsweredList(string what, uint listed, Func<ulong, int> seats, ulong own, float asked)
        {
            int unknown = 0, full = 0, free = 0; bool ours = false;
            for (int i = 0; i < listed; i++)
            {
                ulong l = SteamMatchmaking.GetLobbyByIndex(i).m_SteamID;
                if (l == own) { ours = true; continue; }
                int there = Standing(l);
                if (there <= 0) unknown++; else if (there < seats(l)) free++; else full++;
            }
            AnsweredSearch(what, $"방 {listed}개(자리 있음 {free}, 꽉 참 {full}, 사람 수 모름 {unknown}{(ours ? ", 내 방 1" : "")})", asked);
            return free > 0;
        }
        void AnsweredSearch(string what, string said, float asked)
        {
            float now = Time.realtimeSinceStartup;
            lists.TryGetValue(what, out var last);
            if (last.said == said && now - last.at < SameListEvery && now - asked < SlowAnswer) { lists[what] = (said, last.again + 1, last.at); return; }
            Answered($"{what} 검색 {said}" + (last.again > 0 ? $", 앞의 답과 같은 답이 {last.again}번 더 있었음" : ""), asked);
            lists[what] = (said, 0, now);
        }
        static int Standing(ulong l) => SteamMatchmaking.GetNumLobbyMembers(Id(l));
        static int SeatsOf(ulong l) => 2 * MatchFormat.Room(Data(l, "size"));

        // This PC's random matching, from the press on: how long it took, what it asked of Steam, and whether the match began with
        // the whole party (gap AB: a member that comes in as the room changes hosts can be left behind. It is only counted for
        // now: the study's own mend for it was wrong three times).
        float matchingSince = -1;
        int matchingLists, matchingJoins, matchingRooms;
        static readonly string[] matchingSearches = { "매칭 방", "매칭 방 한 무리", "옮길 방" };
        string MatchingSaid(float now) =>
            $"누른 지 {now - matchingSince:0}초, 검색 {matchingLists}번, 입장 {matchingJoins}번, 방 만들기 {matchingRooms}번";
        void NoteStart(float now)
        {
            if (matchingSince < 0 || !Started) return;
            int missing = queuedHumans.Count(id => !Roster.ContainsKey(id)), bots = Roster.Keys.Count(BotIdentity.IsBot);
            Say($"[ChessFight] 매칭 끝, 경기 시작: {MatchingSaid(now)}, 방 {Roster.Count - bots}명{(bots > 0 ? $"과 봇 {bots}" : "")}, 파티 {queuedHumans.Length}명" +
                (missing > 0 ? $" 가운데 {missing}명이 시작 명단에 없음" : "") + $" | t {now:0.0}");
            matchingSince = -1;
        }
        // (Leave: the matching ended without a match.)
        void NoteMatchingOff()
        {
            float now = Time.realtimeSinceStartup;
            if (matchingSince >= 0 && !Started) Say($"[ChessFight] 매칭 끝, 경기 없이: {MatchingSaid(now)} | t {now:0.0}");
            matchingSince = -1;
        }

        // A press on 매칭 시작 (or a room of one's own made): what went wrong before it counts no more - but a rest Steam asked for
        // goes on (JoinsRest).
        void FreshMatching(bool random)
        {
            float now = Time.realtimeSinceStartup;
            matchingSince = random ? now : -1; matchingLists = matchingJoins = matchingRooms = 0;
            foreach (string what in matchingSearches) lists.Remove(what);   // (its first answer is written down, the same as the last or not)
            Array.Clear(inVain, 0, inVain.Length); roomSeen.Clear(); failedMakes = 0; makeWait = 0; makeAt = -100; manyRooms = false;
            restRooms = Math.Min(restRooms, 1);
            FreshReach(random);   // (R1230, SteamSession.Distance.cs)
        }

        // ---- Steam says nothing, or cannot make a room (gap U) ----

        // Twenty seconds without an answer ended the matching, and took a seated party out of its room - or out of the match that
        // had begun in it meanwhile - when it was only a search for a fuller one that Steam had not answered. Only that one call is
        // given up now: a seated party keeps its seat and a match goes on, a searching one goes on a moment later. The fourth of
        // its kind in a row - Steam may answer the searches, and no join - ends the matching as before. For the PC that does the
        // asking in random matching: a member on its way after its leader still tells the party (Fail), and so does a room asked
        // for by its number.
        // The next searches leave that room out for SilentRoomFor: they go to another one, should there be any. No longer: more likely
        // the answer was lost than the room. Of ten players the one that kept away from the others' for a minute and a half
        // (AvoidRoomFor) had a room of its own meanwhile, the nine came over to it one by one, and it was three minutes until they played.
        public const int UnansweredMost = 4; public const float SilentRoomFor = 10f;
        enum Asked { Search, Join, Make }
        Asked asking; readonly int[] inVain = new int[3]; ulong joining;
        void AnswerCame(Asked what) { pending = false; inVain[(int)what] = 0; }
        bool GaveUpCall(float now)
        {
            Answered(calling + "에 답이 없음", calledAt);
            ulong room = joining; DropJoin();
            if (room != 0 && TurnedAway(room, "Steam이 답하지 않음")) return true;   // R1223
            if (!MatchFixes.MendHoles) return false;
            if (Match != 0) return true;   // (a search for a fuller room: the one thing asked from inside a room)
            if (!Searching || privateRoom || joinedByNumber || !IsLeader || ++inVain[(int)asking] >= UnansweredMost) return false;
            if (room != 0) avoidRooms[room] = now + SilentRoomFor;
            nextSearch = now + 4f;
            return true;
        }

        // A join this PC waits for no more: given up, called off, its party's leader on the way elsewhere. Steam may have let this PC
        // into that room all the same, its answer late (Join) or lost: out of it. It stood on the room's list, and on its roster, as
        // somebody who is there: a match would have begun with a player who is not. `joining`: the room of the join on its way, if any.
        void DropJoin()
        {
            ulong room = joining; joining = 0;
            if (MatchFixes.MendHoles && room != 0 && room != Match && room != Party) SteamMatchmaking.LeaveLobby(Id(room));
        }

        // One room Steam would not make ended the matching. The search goes on instead, and the next room is asked for 2, 4, 8 ...
        // seconds later (30 at most); the seventh failure in a row ends it as before.
        public const int MakeTries = 7;
        int failedMakes; float makeWait, makeAt = -100;
        bool MakeLater()
        {
            if (!MatchFixes.MendHoles || privateRoom || !IsLeader || !Searching || ++failedMakes >= MakeTries) return false;
            float now = Time.realtimeSinceStartup;
            makeAt = now + Later(ref makeWait);
            nextSearch = now + UnityEngine.Random.Range(1f, 3f);
            Say($"[ChessFight] 방 만들기를 {makeAt - now:0}초 미루고 계속 찾음(잇달아 {failedMakes}번째 실패) | t {now:0.0}");
            return true;
        }
        void MadeRoom() { failedMakes = 0; makeWait = 0; makeAt = -100; if (JoinsRest) restRooms++; }
        static float Later(ref float last, float most = 30f)
        {
            last = last <= 0 ? 2f : Math.Min(most, last * 2f);
            return last * UnityEngine.Random.Range(1f, 1.5f);
        }

        // ---- The party's room is gone (gap Q) ----

        // Steam can take this PC out of its party's room while its connection is down. The room's number stayed: no leader, so 매칭
        // 시작 did nothing until the game was started again (the 12-07 test has the trace of one). Not on the list of its own
        // party's room for PartyGoneFor, neither matching nor in a match: it makes a party anew. By this player's own name on
        // the list, not by the number of people: friends may still be in that room. Counted afresh once Steam is back after a
        // drop (Tick): the list may take a few seconds then, and a party that is still whole must not be left. Should Steam not
        // list this player in the new room either, the next one waits twice as long, and so on.
        public const float PartyGoneFor = 6f, PartyGoneMost = 60f;
        float partyGoneSince = -1, partyGoneWait = PartyGoneFor;
        void KeepPartyRoom(float now)
        {
            if (!MatchFixes.MendHoles || Party == 0 || Match != 0 || Searching || Started || pending) { partyGoneSince = -1; return; }
            if (Members(Party).Contains(Self)) { partyGoneSince = -1; partyGoneWait = PartyGoneFor; if (Error == Loc.T(LoggedOffMessage)) Error = ""; return; }
            if (partyGoneSince < 0) partyGoneSince = now;
            if (now - partyGoneSince <= partyGoneWait) return;
            partyGoneSince = -1; partyGoneWait = Math.Min(partyGoneWait * 2f, PartyGoneMost);
            Diagnose("Steam이 이 PC를 파티 방에서 빼서 파티를 새로 만듦");
            LeavePartyInternal();
            // Why the matching ended stays on the screen - but not that Steam is gone: it is back.
            carriedError = Error == Loc.T(LoggedOffMessage) ? null : Error;
            partyRetryAt = now;   // (Tick makes it in this very poll)
        }

        // ---- A waiting room nobody can run (gap Z) ----

        // Its host is gone, nobody seated is left to take it, and Steam gave the room to a PC that had just come in: the room stayed
        // on the list and drew the next ones in. That PC shuts it once there has been nobody for HeirlessFor. Should one step in
        // after all, the room's host opens it again (OpenDoor).
        public const float HeirlessFor = 1f;
        ulong orphanShut; float heirlessSince = -1;
        void ShutOrphanedRoom(HashSet<ulong> present, float now)
        {
            if (!MatchFixes.MendHoles) return;
            if (WaitingHeirs(present).Count > 0) heirlessSince = -1; else if (heirlessSince < 0) heirlessSince = now;
            if (Data(Match, "private") == "1" || orphanShut == Match || heirlessSince < 0 || now - heirlessSince < HeirlessFor || Owner(Match) != Self) return;
            orphanShut = Match;
            Diagnose("이어받을 사람이 없는 방의 문을 닫음");
            Set(Match, "open", "0"); SteamMatchmaking.SetLobbyJoinable(Id(Match), false);
        }

        // The door of a waiting room, on its host while it owns the room (PollMatch). Steam's own flag (SetLobbyJoinable) changes at
        // once; "open" and "phase" are words in the room and come later, or are lost when the PC that wrote them goes or has given
        // the room away. A room shut like that - as its match began, by the PC above, by a leader on its way out - said "open" and let
        // nobody in, and its people sat there until they moved on a minute later. So its door is opened as the room becomes the
        // host's own, whatever the room says, and again should it say that it is shut (doorOf: the room it was opened for).
        ulong doorOf;
        void OpenDoor()
        {
            if (!MatchFixes.MendHoles || Data(Match, "phase") != "waiting") return;
            bool shut = !privateRoom && Data(Match, "open") == "0";
            if (doorOf == Match && !shut) return;
            doorOf = Match;
            if (shut) { Set(Match, "open", "1"); Diagnose("닫혔던 기다리는 방의 문을 다시 엶"); }
            SteamMatchmaking.SetLobbyJoinable(Id(Match), true);
        }

        // ---- "Too many joins" (gaps S and V) ----

        // Steam's answer 15 to a join: this PC has tried too often in a short time. (To a room being made 15 is another word:
        // k_EResultAccessDenied.) It used to count as "the room is full", so the PC knocked at the next one, and the next: with a
        // Steam that takes ten a minute it knocked two or three hundred times. Now it makes a room of its own at once - others
        // come to it - and neither joins nor moves for a while; RestRooms rooms of its own in one rest. Calling the matching off
        // and pressing again does not end the rest. The practice yard's joins count with Steam as the match's do: one rest for
        // both (SteamSession.Yard.cs).
        // How long Steam keeps a player out nobody outside Valve knows (its header: "in a very short period of time"). A rest is
        // RestFirst long, four tries a minute, for the first RestsAlike in a row, and then each one RestGrows times the last,
        // RestMost at the most: soon back in where it is over in seconds, hardly a knock where it goes on for ten minutes. (It
        // was a minute from the first one on: of ten players the one turned away once sat in its own room that long, and the
        // others, standing still at nine meanwhile, came to it one by one - Search, sideways - for minutes.) A join that works,
        // the match's or the yard's, ends the row, and so does RestForgotten without one.
        public const string TooManyJoinsMessage = "입장을 너무 자주 시도해 Steam이 잠시 막았습니다. 1분 뒤에 다시 시도하세요.";
        public const float RestFirst = 15f, RestGrows = 1.5f, RestMost = 120f, RestForgotten = 120f;
        public const int RestsAlike = 4, RestRooms = 2;
        // A member turned away so comes after its leader all the same, only slower (FollowAgain): six tries a minute at most.
        const float RestFollow = 8f;
        float joinsRestUntil = -1; int rests, restRooms;
        // Steam has turned this PC away so in this matching and let it in nowhere since, and most likely its party with it: a room of
        // its own waits for members that may not come in yet. After three such rooms the matching ended in the middle of the limit;
        // now after three times as many (SearchAgain).
        bool LimitMet => MatchFixes.RestAfterLimit && rests > 0 && matchingSince >= 0 && joinsRestUntil > matchingSince;
        static bool TooMany(bool failed, uint answer) => !failed && answer == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseRatelimitExceeded;
        bool JoinsRest => MatchFixes.RestAfterLimit && Time.realtimeSinceStartup < joinsRestUntil;
        void StartRest()
        {
            float now = Time.realtimeSinceStartup;
            rests = now > joinsRestUntil + RestForgotten ? 1 : rests + 1;
            float rest = Math.Min(RestMost, RestFirst * (float)Math.Pow(RestGrows, Math.Max(0, rests - RestsAlike)));
            joinsRestUntil = now + rest * UnityEngine.Random.Range(0.8f, 1.2f);
            restRooms = 0;
            Say($"[ChessFight] Steam이 입장을 너무 잦다고 해서 {joinsRestUntil - now:0}초 동안 남의 방에 들어가지 않음 | t {now:0.0}");
        }
        // Why a room of this PC's own is made, for the log.
        const string Resting = "입장을 쉬는 중";
        // The searching leader's own join: a room of its own at once - or, when Steam has just refused to make one, after that wait.
        void RestAndMake()
        {
            StartRest(); candidates.Clear(); refusals = 0;
            if (Time.realtimeSinceStartup >= makeAt) CreateLobby(true); else nextSearch = makeAt;
        }
        // The next step of a searching party without a room (Tick): a search - or, while joins rest, a room of its own.
        void SearchOn(float now)
        {
            if (!JoinsRest || !IsLeader) { Search(); return; }
            if (restRooms >= RestRooms) nextSearch = joinsRestUntil;
            else if (now < makeAt) nextSearch = makeAt;
            else CreateLobby(true);   // (counted once it is there, MadeRoom)
        }

        // ---- More rooms than Steam lists ----

        // Steam answers with fifty rooms at most, and with the same fifty to everybody: with more than that in a region, everybody
        // knocked at the same few. Random matching's rooms carry one of RoomParts numbers, by chance ("part"). After an answer
        // with ManyRooms or more the next search asks for one of the parts only, each PC and each time another; one with fewer than
        // ManyInPart (or none), and the search after it asks for all rooms again. ManyRooms is less than fifty because Steam may
        // answer with fewer than it was asked for. A press on 매칭 시작 begins with all rooms: a room that still keeps the
        // party's seats is found as before (KeepsOurSeats). An empty answer of one part counts like any other (emptySearches):
        // where every part has rooms and none has seats, a party that did not count them would never open a room of its own.
        public const int RoomParts = 4, ManyRooms = 30, ManyInPart = 15;
        bool manyRooms;
        static string RandomPart() => UnityEngine.Random.Range(0, RoomParts).ToString(CultureInfo.InvariantCulture);

        // ---- Full rooms still on the list (gap AA) ----

        // Steam is asked for rooms with places free, but that filter may be as late as the rest of the list, and then everybody
        // knocks at rooms that have filled. The head count that comes with the answer is looked at too, against the room's own
        // seats (Steam's limit of twelve would call a full room of ten free). Carefully:
        //   - "gone": a PC that died stands in Steam's room for a minute or two more. Its room, nearly full and with that seat free on
        //     the roster, is the best of all, and looked full. Its host has let that PC go and writes how many of those there are;
        //   - countsKnown: only once an answer has shown a room with somebody in it and a place free. Should Steam say one number of
        //     every room, all of them would look full and nobody would ever find a match;
        //   - blindSearch / blindMove: when it was only the counts that left nothing to go to, the next search of that kind (a
        //     first room, or a fuller one) goes without them;
        //   - HasUs: a room that still has this player on its roster or keeps the party's seats (R1138) is not passed over, whoever
        //     else stands in it by now.
        bool countsKnown, blindSearch, blindMove;
        bool StandsFull(ulong l)
        {
            int there = Standing(l);
            return there > 0 && SeatsOf(l) - there + Math.Max(0, ParseInt(Data(l, "gone"))) < queuedHumans.Length;
        }
        // The host, with every roster it writes. A room nobody died in says nothing.
        void TellGone()
        {
            if (!MatchFixes.PassFullRooms) return;
            int gone = Members(Match).Count(id => id == ghost || lostPeers.Contains(id));
            if (gone > 0 || Data(Match, "gone") != "") SetChanged("gone", gone.ToString(CultureInfo.InvariantCulture));
        }
        bool HasUs(ulong l) => KeepsOurSeats(l) || Data(l, "roster").Contains(Self.ToString(CultureInfo.InvariantCulture));
    }
}
