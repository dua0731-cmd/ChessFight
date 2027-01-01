using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    // R1223 - the public room list, Steam's side (dy's words and the list's rules: Core/PublicRooms.cs; SESSION §24).
    //
    // A room on the list is a room a player made (방 생성): its manager, seats, bots, rules and start are the same, and it opens
    // again after its match (R1048). What it has more:
    //   on the list    Steam's searches find it (an invisible lobby, not a private one), and the PC that runs it writes what the
    //                  list shows of it ("listed", "title", "count", "boss", "busy", "near", and "beat" while it waits too). Its
    //                  manager takes it off the list and puts it back ("listed" "0" and "1"; the ask "list"). A room that never
    //                  was on it has no "listed" at all;
    //   in progress    it stays on the list while its match runs, and for that its door stays open to Steam: a lobby nobody may
    //                  join is in no search's answer. Nobody new gets a seat in a running match all the same (R538, SeatLate);
    //   strangers      whoever is not of this player's party is met on Valve's relays only (R1183): a room that has been on the
    //                  list is nobody's own (InOwnRoom), its maker's neither;
    //   newcomers      sit on the side with fewer people, and a bot gives its seat to them (TeamReservations.ReserveOverBots).
    //                  They are never put among the spectators: Sword Fight does not start with one there.
    // The ways in, all of them this PC's own doing: a row of the list (JoinListed); 빠른 입장 (QuickMatch: the fullest room that
    // gathers people, or a new one); and the booking of a room's next match (Book: this PC looks at the room now and then and
    // goes in once it waits with seats for the party; the room itself does not know).
    // R1260, how far away (SteamSession.Distance.cs, Core/MatchReach.cs): the list shows far rooms too, after the near ones and marked
    // (PublicRoom.Far); 빠른 입장 goes into none past the round trip random matching stops at by itself, and opens a room of its
    // own instead; a row picked, a booking and a room's number go anywhere. With MatchReach off: as before it.
    public sealed partial class SteamSession
    {
        // ---- A room on the list ----

        // The name and the place of the room being made (MakeRoom; read as Steam answers, CreateLobby).
        string madeTitle = "", nextTitle = "";
        bool madeListed, nextListed;

        public bool RoomListed => Match != 0 && privateRoom && Data(Match, "listed") == "1";
        // Its maker's name for it; "" goes by its manager's.
        public string RoomTitle => Match == 0 || !privateRoom ? "" : PublicRooms.CleanTitle(Data(Match, "title"));

        // It is on the list or has been: people nobody of this party knows may sit in it. This PC keeps that by itself - the
        // room's word is its owner's to write, and its owner may be one of them.
        ulong openedToAll;
        bool OpenedToAll
        {
            get
            {
                if (Match == 0) return false;
                if (openedToAll != Match && Data(Match, "listed") != "") openedToAll = Match;
                return openedToAll == Match;
            }
        }

        // 방 만들기: a room of one's own under a name, on the list or only for those who have its number.
        public void MakeRoom(string title, int size, bool listed)
        {
            if (!Online || !IsLeader || Busy) return;
            nextTitle = PublicRooms.CleanTitle(title); nextListed = listed;
            FindMatch(true, size);
            nextTitle = ""; nextListed = false;
        }

        // The manager's switch between 공개 and 비공개, while the room waits.
        public bool CanSetListed => CanSetRules && ManagesRoom;
        public void SetListed(bool on)
        {
            if (!CanSetListed || on == RoomListed) return;
            if (IsHost) SetListedNow(on); else Ask("list", 0, on ? 1 : 0);
        }
        void SetListedNow(bool on)
        {
            if (!RunsRoom || !privateRoom || on == RoomListed) return;
            Set(Match, "listed", on ? "1" : "0");
            if (!on) SetChanged("near", "");   // (R1260: where its PC is, is for the list)
            if (on) SteamMatchmaking.SetLobbyMemberLimit(Id(Match), PublicRooms.MemberLimit);
            SteamMatchmaking.SetLobbyType(Id(Match), on ? ELobbyType.k_ELobbyTypeInvisible : ELobbyType.k_ELobbyTypePrivate);
            PublishListing(Time.realtimeSinceStartup);
            Diagnose(on ? "방을 공개로 바꿈(방 목록에 올림)" : "방을 비공개로 바꿈(방 목록에서 내림)");
        }

        // What the list shows of the room, kept by the PC that runs it and owns it (PollMatch) and written as it changes.
        float nextRoomBeat;
        void PublishListing(float now)
        {
            if (!RoomListed) return;
            var n = new int[4];
            // (A waiting room's books: whoever is still on the way has the seat already.)
            if (Started) foreach (var p in Roster.Values) n[(p.Team == 0 ? 0 : 2) + (BotIdentity.IsBot(p.Id) ? 1 : 0)]++;
            else foreach (var g in reservations.Groups) foreach (ulong id in g.Members) n[(g.Team == 0 ? 0 : 2) + (BotIdentity.IsBot(id) ? 1 : 0)]++;
            SetChanged("count", PublicRooms.SeatText(n[0], n[1], n[2], n[3], Spectators.Count));
            SetChanged("busy", Started ? "1" : "0");
            ulong manager = ParseId(Data(Match, "manager"));
            SetChanged("boss", manager == 0 ? "" : RealName(manager));
            TellWhere();
            // That somebody still runs it: a match does so itself until it is decided (Beat), and people read its result then.
            if (Started && !MatchEnded || now < nextRoomBeat && Data(Match, "beat") != "") return;
            nextRoomBeat = now + PublicRooms.BeatEvery;
            Set(Match, "beat", ((long)ServerNow()).ToString(CultureInfo.InvariantCulture));
        }

        // ---- The list ----

        // The rows (RoomBoard), whether Steam is being asked, whether the last time it did not answer, when it last did (-1: not
        // since the list was opened), and a number that moves with every answer.
        public RoomBoard Rooms { get; } = new RoomBoard();
        public bool RoomsAsking { get; private set; }
        public bool RoomsFailed { get; private set; }
        public float RoomsAt { get; private set; } = -1;
        public int RoomsVersion { get; private set; }
        // The pointer is over the rows: they stay where they are (RoomBoard.Take).
        public bool HoldRooms { get; set; }
        bool browsing, sortRooms;
        float nextBrowse, nextBeyond;
        int roomsOp;

        // The list's screen is open: Steam is asked now and every RefreshEvery from here on.
        public void OpenRooms()
        {
            if (browsing) return;
            browsing = true; RoomsFailed = false; RoomsAt = -1; Rooms.Clear(); RoomsVersion++;
            FreshPings();
            RefreshRooms();
        }
        public void CloseRooms() => browsing = false;
        // Asked again at once, and in the list's order from the top.
        public void RefreshRooms() { nextBrowse = nextBeyond = 0; sortRooms = true; }

        void StepBrowse(float now)
        {
            if (!browsing || pending || Listing || Match != 0 || now < nextBrowse) return;
            if (RoomsAsking) { RoomsFailed = true; RoomsVersion++; }   // (the last one was never answered)
            int op = ++roomsOp;
            RoomsAsking = true; nextBrowse = now + 21;
            LookForRooms("방 목록", () => op == roomsOp, near =>
            {
                // The near ones do not wait for the far ones as the list opens. The far ones are looked for now and then, and not while
                // the player is on its way into a match: its own search is next.
                if (RoomsAt < 0) TakeRooms(near, false);
                return Searching || !browsing || Time.realtimeSinceStartup < nextBeyond;
            }, (found, all) =>
            {
                float at = Time.realtimeSinceStartup;
                RoomsAsking = false; RoomsVersion++;
                nextBrowse = at + PublicRooms.RefreshEvery;
                RoomsFailed = found == null;
                if (found == null) return;
                if (all) nextBeyond = at + PublicRooms.BeyondEvery;
                TakeRooms(found, all);
                sortRooms = false;
                if (all) NoteRooms("방 목록", found);
            });
        }
        void TakeRooms(List<PublicRoom> found, bool all)
        {
            RoomsAt = Time.realtimeSinceStartup; RoomsVersion++;
            Rooms.Take(found, sortRooms || !HoldRooms, all);
        }

        // R1260: Steam's own near regions first, and past them after that - unless the near ones are `enough`, or there are more of
        // them than Steam names (a far room must never take a near one's place), or this PC does not know its own pings: nobody could
        // say then how far such a room is. `then` hears of all of them at once, and whether they are all: false when the look past the
        // near regions was left out or not answered. Null: Steam did not answer at all.
        void LookForRooms(string what, Func<bool> wanted, Func<List<PublicRoom>, bool> enough, Action<List<PublicRoom>, bool> then) =>
            AskRooms(what, false, wanted, near =>
            {
                if (near == null || !Reaches || ownPings.Count == 0 || roomsNamed >= RoomsNamedMost) { then(near, true); return; }
                if (enough(near)) { then(near, false); return; }
                AskRooms(what + "(먼 지역까지)", true, wanted, far =>
                    then(far == null ? near : near.Concat(far.Where(r => near.All(n => n.Id != r.Id))).ToList(), far != null));
            });

        // One look at Steam's list; null when Steam did not answer. Only while no other search is on its way (Listing): Steam
        // runs one at a time and drops the older one's answer (R918).
        const int RoomsNamedMost = 50;
        uint roomsNamed;   // (how many it named the last time)
        void AskRooms(string what, bool beyond, Func<bool> wanted, Action<List<PublicRoom>> then)
        {
            float asked = Time.realtimeSinceStartup;
            listingUntil = asked + 21;
            SteamMatchmaking.AddRequestLobbyListStringFilter("protocol", Protocol, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("build", Build, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("kind", "match", ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("listed", "1", ELobbyComparison.k_ELobbyComparisonEqual);
            // Steam names fifty at most: those that gather people before those that play (a near value sorts, it leaves none out).
            SteamMatchmaking.AddRequestLobbyListNearValueFilter("busy", 0);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(beyond ? ELobbyDistanceFilter.k_ELobbyDistanceFilterFar : ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(RoomsNamedMost);
            var call = CallResult<LobbyMatchList_t>.Create(); calls.Add(call);
            call.Set(SteamMatchmaking.RequestLobbyList(), (c, failed) =>
            {
                listingUntil = -1;
                calls.Remove(call); call.Dispose();
                if (disposed || !wanted()) { if (!disposed) Answered(what + " 검색, 기다리지 않게 된 뒤에 온 답", asked); return; }
                if (failed) { AnsweredSearch(what, "답을 받지 못함", asked); then(null); return; }
                AnsweredList(what, c.m_nLobbiesMatching, l => PublicRooms.MemberLimit, Match, asked);
                roomsNamed = c.m_nLobbiesMatching;
                var party = PartyMembers;
                var found = new List<PublicRoom>();
                for (int i = 0; i < c.m_nLobbiesMatching; i++)
                {
                    var room = ReadRoom(SteamMatchmaking.GetLobbyByIndex(i).m_SteamID, party, beyond);
                    if (room != null) found.Add(room);
                }
                then(found);
            });
        }

        // A room as its own data tell of it; null for one that has nothing to do on the list (any more).
        PublicRoom ReadRoom(ulong l, ulong[] party, bool beyond = false)
        {
            string phase = Data(l, "phase");
            if (l == 0 || Data(l, "listed") != "1" || (phase != "waiting" && phase != "playing") || Incompatibility(l, "match") != null ||
                !Told(Data(l, "beat"), PublicRooms.BeatStale)) return null;
            ulong manager = ParseId(Data(l, "manager"));
            string boss = PlayerNames.FromSteam(Data(l, "boss"));
            var room = new PublicRoom
            {
                Id = l, Title = PublicRooms.CleanTitle(Data(l, "title")), Mode = GameModes.Resolve(Data(l, "mode")).Key, Size = MatchFormat.Room(Data(l, "size")),
                Manager = manager, ManagerName = StreamerMode.Name(manager, boss != "" ? boss : Loc.T(Nameless), manager == Self),
                Playing = phase == "playing", PutOut = KickedIds(l).Overlaps(party), Beyond = beyond
            };
            if (!PublicRooms.ReadSeats(Data(l, "count"), room.Size, room)) return null;
            WeighRoom(room, party);
            double begun = room.Playing ? MatchStart.ParseTime(Data(l, "begun")) : 0;
            if (begun > 0) room.Seconds = Math.Max(0, ServerNow() - begun);
            ulong friend = RosterIds(Data(l, "roster")).FirstOrDefault(id => id != Self && SteamFriends.HasFriend(Id(id), EFriendFlags.k_EFriendFlagImmediate));
            if (friend != 0) room.FriendName = Name(friend);
            return room;
        }
        // A time the room's PC wrote no longer than that ago (nor one from the future: BeatFresh).
        static bool Told(string beat, float within) =>
            long.TryParse(beat, NumberStyles.Integer, CultureInfo.InvariantCulture, out long at) && Math.Abs(ServerNow() - at) <= within;
        static IEnumerable<ulong> RosterIds(string roster)
        {
            if (string.IsNullOrEmpty(roster) || roster.Length > 4096) return Array.Empty<ulong>();
            try { return JsonUtility.FromJson<RosterData>(roster)?.members?.Where(m => m != null).Select(m => m.id) ?? Array.Empty<ulong>(); }
            catch (ArgumentException) { return Array.Empty<ulong>(); }
        }

        // ---- The ways in ----

        // How this party is on its way into a room of the list, until it has its seats there (StepWay) or gives up (Leave).
        enum Way { None, List, Quick, Booking }
        Way way;
        // For the screens: 빠른 입장 is looking for a room; the party is on its way into one it picked or booked.
        public bool FindingRoom => Searching && way == Way.Quick;
        public bool EnteringRoom => Searching && (way == Way.List || way == Way.Booking);

        // A row of the list.
        public void JoinListed(ulong lobby)
        {
            if (lobby == 0 || !MayGoIn()) return;
            if (JoinsRest) { Error = Loc.T(TooManyJoinsMessage); return; }
            GoIn(Way.List, Loc.T("방에 들어가는 중..."));
            Join(lobby, false);
        }

        bool MayGoIn()
        {
            if (!Online || !IsLeader || Busy) return false;
            string why = PartyStillPlaying ? PartyPlayingMessage : CanRejoin ? RejoinFirstMessage : null;
            if (why != null) Error = Loc.T(why);
            return why == null;
        }
        void GoIn(Way by, string status)
        {
            if (by != Way.Booking) DropBooking();
            Error = ""; Searching = true; privateRoom = true; joinedByNumber = false; way = by;
            FreshMatching(false);
            // The party's own bots stay behind: they would take seats from people in somebody else's room.
            FreezeQueue(); queuedMembers = queuedHumans; ticket = Guid.NewGuid().ToString("N");
            SteamMatchmaking.SetLobbyJoinable(Id(Party), false); Set(Party, "route", "search");
            Status = status;
        }

        // Why a room this party came to by the list does not take it in; null when it does (Join, as Steam lets it in).
        string NotForUs(ulong lobby)
        {
            if (way == Way.None || !IsLeader || !Searching) return null;
            if (KickedIds(lobby).Overlaps(queuedHumans)) return Loc.T(PutOutMessage);
            if (Data(lobby, "listed") != "1") return Loc.T("방장이 방을 비공개로 바꾸어 들어갈 수 없습니다.");
            return Live(lobby) ? Loc.T("방금 경기가 시작되었습니다. 다음 판을 예약할 수 있습니다.") : null;
        }
        public const string PutOutMessage = "방장이 내보낸 방에는 다시 들어갈 수 없습니다.";

        // No seat in that room after all (Join, RetryAdmission). True when that is dealt with: 빠른 입장 goes on to the next one, a
        // booking goes on waiting. A room picked from the list ends it, with the reason, as a room of its number does.
        bool TurnedAway(ulong lobby, string why, bool limited = false)
        {
            if (way == Way.None || !IsLeader || !Searching) return false;
            if (limited) StartRest();
            if (way == Way.List) return false;
            Diagnose($"방 {lobby}에 자리를 얻지 못함: {why}");
            if (way == Way.Booking)
            {
                bool again = ++bookedTries < BookingTries;
                Leave();
                nextBookedLook = Time.realtimeSinceStartup + PublicRooms.BookingEvery;
                if (!again) DropBooking(Loc.T("예약한 방에 들어가지 못했습니다."));
                return true;
            }
            avoidRooms[lobby] = Time.realtimeSinceStartup + AvoidRoomFor;
            LeaveMatchInternal(withParty: true); Set(Party, "route", "search");
            Status = Loc.T(FindingMessage); nextSearch = Time.realtimeSinceStartup + UnityEngine.Random.Range(.2f, .6f);
            return true;
        }

        // Every poll: seated is arrived.
        void StepWay()
        {
            if (way == Way.None || Match == 0 || !admitted) return;
            if (way == Way.Booking) DropBooking();
            way = Way.None;
        }

        // ---- 빠른 입장 ----

        const string FindingMessage = "들어갈 방을 찾는 중...";
        string quickMode; bool quickCard;
        int quickTried, quickEmpty, quickFar;   // (quickFar: those the last look left out for their distance alone, R1260)
        readonly Queue<ulong> quickRooms = new Queue<ulong>();

        // Into the fullest room that gathers people and seats the whole party on one side (PublicRooms.Quick), or, when two looks
        // at the list find none, a new one on the list. `mode`: that mode only, null for any; `card`: with its other versions.
        public void QuickMatch(string mode = null, bool card = false)
        {
            if (!MayGoIn()) return;
            GoIn(Way.Quick, Loc.T(FindingMessage));
            // (The room it may have to open is of the mode asked for, whatever the lobby's card shows: R1260.)
            if (mode != null && (card ? GameModes.CardKey(queuedMode) : queuedMode) != mode && GameModes.Find(mode)?.Playable == true) queuedMode = mode;
            quickMode = mode; quickCard = card; quickTried = quickEmpty = quickFar = 0; quickRooms.Clear(); nextSearch = 0;
        }

        // (Tick, in place of random matching's SearchOn.)
        void StepQuick(float now)
        {
            if (!JoinsRest && quickTried < PublicRooms.QuickTries && quickRooms.Count > 0) { quickTried++; Join(quickRooms.Dequeue(), false); return; }
            if (JoinsRest || quickTried >= PublicRooms.QuickTries || quickEmpty >= 2) { OpenQuickRoom(); return; }
            if (Listing) return;   // (the yard's search, or the list's: the next poll)
            int op = ++generation; pending = true; deadline = now + 20;
            calling = "빠른 입장 방 검색"; asking = Asked.Search; calledAt = now;
            LookForRooms("빠른 입장 방", () => op == generation, near => QuickRooms(near).Count > 0, (found, all) =>
            {
                AnswerCame(Asked.Search);
                float at = Time.realtimeSinceStartup;
                if (found == null) { nextSearch = at + 4; Status = Loc.T("Steam 검색 실패. 다시 시도합니다..."); return; }
                var fits = QuickFits(found);
                NoteRooms("빠른 입장", fits);
                quickFar = fits.Count(r => r.Stage > MatchReach.Usual);
                foreach (var room in QuickRooms(found)) quickRooms.Enqueue(room.Id);
                nextSearch = 0;
                if (quickRooms.Count > 0) return;
                // Two who press at the same time do not both open a room: the second look comes a little later, not for both alike.
                quickEmpty++; nextSearch = at + UnityEngine.Random.Range(1f, 3f);
            });
        }
        // Those of an answer this press could go into, however far they are; and those it does, the first one first.
        List<PublicRoom> QuickFits(List<PublicRoom> found) =>
            found.Where(r => r.Id != Match && (quickMode == null || (quickCard ? PublicRooms.Under(quickMode, r) : r.Mode == quickMode)) &&
                             !(avoidRooms.TryGetValue(r.Id, out float until) && Time.realtimeSinceStartup < until) && PublicRooms.Takes(r, queuedHumans.Length)).ToList();
        List<PublicRoom> QuickRooms(List<PublicRoom> found) => PublicRooms.Quick(QuickFits(found), queuedHumans.Length);

        void OpenQuickRoom()
        {
            bool far = !JoinsRest && quickTried < PublicRooms.QuickTries && quickFar > 0;
            Say($"[ChessFight] 빠른 입장: {(JoinsRest ? "Steam이 입장을 잠시 받지 않아" : quickTried >= PublicRooms.QuickTries ? $"방 {quickTried}곳에 자리를 얻지 못해" : far ? $"들어갈 만한 방 {quickFar}개가 모두 멀어" : "들어갈 만한 방이 없어")} 새 방을 엶 | t {Time.realtimeSinceStartup:0.0}");
            // (Its own bots come along into a room of its own.)
            queuedMembers = queuedHumans.Concat(BotIdentity.Fill(Self, PartyBots)).ToArray();
            madeRoomSize = MatchFormat.Queue(queuedMode, queuedSize, queuedMembers.Length);
            madeTitle = ""; madeListed = true;
            Status = Loc.T(far ? "가까운 방이 없어 새 방을 만드는 중..." : "모집 중인 방이 없어 새 방을 만드는 중...");
            CreateLobby(true);
        }

        // Two rooms opened by 빠른 입장 at the same time, one player in each, would wait side by side. So the party goes on looking
        // while nobody has come to the room it opened, and goes over to a fuller one, or the older of two alike (one order over
        // all rooms, Gathers: no two ever swap). Not once somebody of it has touched the room (KeepRoom): it is theirs then.
        public const float GatherAgain = 10f;
        ulong quickMade;
        float nextGather;
        public void KeepRoom() => quickMade = 0;
        void OpenedQuickRoom() { quickMade = Match; nextGather = Time.realtimeSinceStartup + GatherAgain; }
        void StepGather(float now)
        {
            if (quickMade == 0) return;
            if (quickMade != Match || Started || !IsLeader || !Members(Match).IsSubsetOf(queuedHumans)) { quickMade = 0; return; }
            if (now < nextGather || pending || Listing || JoinsRest || !admitted) return;
            nextGather = now + GatherAgain + UnityEngine.Random.Range(0f, 4f);
            ulong mine = Match;
            List<PublicRoom> Better(List<PublicRoom> rooms) =>
                QuickRooms(rooms).Where(r => r.People > queuedHumans.Length || (r.People == queuedHumans.Length && r.Id < mine)).ToList();
            LookForRooms("옮길 공개방", () => quickMade == mine && Match == mine && !Started, near => Better(near).Count > 0, (found, all) =>
            {
                if (found == null || !Members(Match).IsSubsetOf(queuedHumans)) return;
                var better = Better(found);
                if (better.Count == 0) return;
                Diagnose("빠른 입장으로 연 빈 방을 닫고 사람이 더 모인 방으로 옮김");
                quickMade = 0; quickTried = quickEmpty = 0; quickRooms.Clear();
                foreach (var room in better) quickRooms.Enqueue(room.Id);
                LeaveMatchInternal(withParty: true); Set(Party, "route", "search");
                queuedMembers = queuedHumans; way = Way.Quick; nextSearch = 0;
                Status = Loc.T("사람이 더 모인 방으로 옮기는 중...");
            });
        }

        // ---- A booking ----

        public const int BookingTries = 3;
        ulong booked;
        PublicRoom bookedRoom;
        float bookedAt, nextBookedLook, bookedQuietSince = -1;
        int bookedTries;
        bool bookedGone, bookedHeard;
        public ulong Booked => booked;
        // The room as it was when this PC last looked, and since when it is booked (seconds).
        public PublicRoom BookedRoom => bookedRoom;
        public float BookedFor => booked == 0 ? 0 : Time.realtimeSinceStartup - bookedAt;

        // The next match of a room that plays now (or has no seats for the party): it goes in by itself as soon as it can.
        public void Book(PublicRoom room)
        {
            if (room == null || room.Id == 0 || room.Id == booked || !MayGoIn()) return;
            DropBooking();
            booked = room.Id; bookedRoom = room; bookedAt = Time.realtimeSinceStartup;
            nextBookedLook = 0; bookedTries = 0; bookedGone = bookedHeard = false; bookedQuietSince = -1;
            Error = "";
            Diagnose($"방 {booked}의 다음 판을 예약함");
        }
        public void Unbook() => DropBooking();
        void DropBooking(string told = null)
        {
            if (booked == 0) return;
            if (told != null) { Diagnose("예약이 풀림: " + told); Error = told; }
            booked = 0; bookedRoom = null;
        }

        // Steam's word on a room this PC is not in (LobbyDataUpdate_t): it has read it now, or there is none.
        void HeardOf(ulong lobby, bool there) { if (lobby != 0 && lobby == booked) { bookedGone = !there; bookedHeard = true; } }

        void StepBooking(float now)
        {
            if (booked == 0 || way == Way.Booking) return;
            // The party has gone elsewhere, or has another leader.
            if (!IsLeader || Busy) { DropBooking(); return; }
            if (bookedHeard)
            {
                bookedHeard = false;
                var room = bookedGone ? null : ReadRoom(booked, PartyMembers, bookedRoom.Beyond);
                if (room != null) { bookedRoom = room; bookedQuietSince = -1; }
                else if (!bookedGone && Data(booked, "listed") == "0") { DropBooking(Loc.T("예약한 방이 비공개로 바뀌었습니다.")); return; }
                // Gone, or nobody runs it any more. (A room can be silent for a moment: its host has just changed.)
                else if (bookedGone || bookedQuietSince >= 0 && now - bookedQuietSince > PublicRooms.BeatStale) { DropBooking(Loc.T("예약한 방이 사라졌습니다.")); return; }
                else if (bookedQuietSince < 0) bookedQuietSince = now;
                if (room != null && room.PutOut) { DropBooking(Loc.T(PutOutMessage)); return; }
                if (room != null && !room.Playing && room.Fits(PartyMembers.Length) && !JoinsRest && !PartyStillPlaying && !CanRejoin)
                {
                    GoIn(Way.Booking, Loc.T("예약한 방에 들어가는 중..."));
                    Join(booked, false);
                    return;
                }
            }
            if (now < nextBookedLook) return;
            nextBookedLook = now + PublicRooms.BookingEvery;
            SteamMatchmaking.RequestLobbyData(Id(booked));
        }
    }
}
