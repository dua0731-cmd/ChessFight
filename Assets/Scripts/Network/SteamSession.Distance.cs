using System;
using System.Collections.Generic;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    // R1230 (GLOBAL_LATENCY_STUDY 8.4 and 8.5, SESSION §25; the numbers and what a room says are Core/MatchReach.cs): random matching
    // goes only into rooms whose host is near enough, and looks farther the longer it waits.
    //   - a waiting room's host writes where its PC is into the room ("near": the nearest relay city, and its ping to it);
    //   - whoever searches adds its own ping to that city - its party's farthest member's - and passes over what is too far;
    //   - a party, a room somebody made, one come to by its number and the way back into a match are never looked at. Friends that are
    //     far from each other are told, once.
    // Off (MatchReach.On) none of this runs. Should anything here fail, it is off until the game is started again (ReachFails) and the
    // matching goes on as it was without it.
    // R1260: a room on the public list (SteamSession.Rooms.cs, SESSION §24) says where its PC is by the same word, "near": anybody can
    // read it there, so never more than a relay city and a ping to the nearest ten. The list shows every room and marks the far ones,
    // and only 빠른 입장 keeps to a line. Off, its rooms have their pings all the same, and no marks and no line.
    public sealed partial class SteamSession
    {
        bool reachBroken;
        bool Reaches => MatchReach.On && !reachBroken;
        void ReachFails(Exception e)
        {
            if (reachBroken) return;
            reachBroken = true; farAsked = false;
            Debug.LogException(e);
            Say($"[ChessFight] 매칭 거리: 오류가 나서, 게임을 다시 켤 때까지 거리를 보지 않고 예전처럼 찾음 | t {Time.realtimeSinceStartup:0.0}");
        }

        // ---- Where this PC is, and its friends ----

        // Its pings to Valve's relay cities, as Steam has measured them for itself. Read at every press of 매칭 시작 and every PingsFor:
        // the first reading of all used to stand until the game was closed (LocalPingLocation), whatever the PC was busy with then.
        const float PingsFor = 300f, PingsAgain = 5f;
        Dictionary<string, int> ownPings = new Dictionary<string, int>();
        string ownWord = "", ownWords = "";
        float pingsAt = -1000f;
        void ReadPings(bool fresh = false)
        {
            float now = Time.realtimeSinceStartup;
            if (!fresh && now - pingsAt < (ownPings.Count > 0 ? PingsFor : PingsAgain)) return;
            pingsAt = now;
            string city = MatchReach.Pretended; int ping = PretendAway;
            var read = ping > 0 ? new Dictionary<string, int> { { city, ping } } : SteamRegion.Pings();
            if (read.Count == 0) return;   // (Steam has not measured yet, or cannot say just now: what is known stands)
            ownPings = read; ownWords = MatchReach.Words(read);
            if (ping > 0 || SteamRegion.Nearest(out city, out ping)) ownWord = MatchReach.Word(city, ping);
        }

        /// <summary>A team's build plays at being this many ms away from everybody, so that two PCs in one house show what the matching
        /// does with distance (the lobby's F11); 0: where it is.</summary>
        public int PretendAway { get; private set; }
        public void Pretend(int ms)
        {
            PretendAway = Math.Max(0, ms);
            ownPings = new Dictionary<string, int>(); ownWord = ownWords = "";
            if (Reaches && Online) try { ReadPings(true); } catch (Exception e) { ReachFails(e); }
            RefreshRooms();   // (R1260: the public list's pings are told from here too)
        }

        // R1260: the public list is opened: how far its rooms are is told from where this PC is now, with MatchReach or without.
        void FreshPings()
        {
            if (reachBroken || !Online) return;
            try { ReadPings(true); } catch (Exception e) { ReachFails(e); }
        }

        // The host of random matching's waiting room, while the room is its own to write (PollMatch, CreateLobby).
        void TellNear()
        {
            if (!Reaches || privateRoom) return;
            try { ReadPings(); SetChanged("near", ownWord); }
            catch (Exception e) { ReachFails(e); }
        }

        // R1260: and a room on the public list, for as long as it is on it, whoever runs it (PublishListing), with MatchReach or without:
        // the list has a ping for every room. It used to say the whole of where Steam places the PC, its ping to every city, to
        // everybody who opened the list - and as it was when the game was started.
        void TellWhere()
        {
            if (reachBroken) return;
            try { ReadPings(); SetChanged("near", ownWord); }
            catch (Exception e) { ReachFails(e); }
        }

        // Everybody in a party of two or more, and in a room somebody made, writes all its pings there (a member's own word, "pings"):
        // the leader reckons with its farthest member, and friends hear who is far. R1260: in a room strangers come to by the public
        // list it is the one word a room says of its own PC (Core MatchReach.Word), which reads the same way.
        ulong pingsParty, pingsRoom; string pingsPartyTold = "", pingsRoomTold = "";
        void TellPings(ulong room, string words, ref ulong where, ref string told)
        {
            if (where != room) { where = room; told = ""; }
            if (room == 0 || told == words) return;
            told = words;
            SteamMatchmaking.SetLobbyMemberData(Id(room), "pings", words);
        }
        readonly Dictionary<ulong, KeyValuePair<string, Dictionary<string, int>>> memberPings = new Dictionary<ulong, KeyValuePair<string, Dictionary<string, int>>>();
        Dictionary<string, int> PingsOf(ulong room, ulong id)
        {
            if (id == Self) return ownPings;
            string words = MemberData(room, id, "pings") ?? "";
            if (!memberPings.TryGetValue(id, out var known) || known.Key != words)
                memberPings[id] = known = new KeyValuePair<string, Dictionary<string, int>>(words, MatchReach.ReadAll(words));
            return known.Value;
        }

        // The round trip, as well as it can be told, between a room's host and this party's farthest member; -1 when it cannot. A
        // member that does not say where it is holds nobody up.
        int RoomAway(ulong l) => RoomAway(l, Queued);
        int RoomAway(ulong l, IEnumerable<ulong> party)
        {
            if (!MatchReach.Read(Data(l, "near"), out string city, out int there)) return -1;
            return party.Max(id => MatchReach.Away(PingsOf(Party, id), city, there));
        }
        // And between the two members of the party that are farthest from each other.
        int Apart() => Apart(Queued);
        int Apart(IEnumerable<ulong> party) => party.Max(a => party.Max(b => a < b ? MatchReach.Between(PingsOf(Party, a), PingsOf(Party, b)) : 0));
        IEnumerable<ulong> Queued => queuedHumans.DefaultIfEmpty(Self);

        // R1260: a room of the public list as Steam named it: how far it is from this party, and what that means (PublicRooms.Weigh).
        void WeighRoom(PublicRoom room, ulong[] party)
        {
            if (reachBroken) return;
            try
            {
                ReadPings();
                var who = party.Length > 0 ? party : new[] { Self };
                room.Ping = RoomAway(room.Id, who);
                if (MatchReach.On) PublicRooms.Weigh(room, Apart(who));
            }
            catch (Exception e) { ReachFails(e); }
        }
        // What a look at the public list has found, by distance: for Player.log, once until it changes.
        readonly Dictionary<string, string> roomsSaid = new Dictionary<string, string>();
        void NoteRooms(string what, List<PublicRoom> rooms)
        {
            if (!Reaches) return;
            var far = rooms.Where(r => r.Stage > MatchReach.Usual && r.Ping >= 0).ToList();
            int unknown = rooms.Count(r => r.Ping < 0);
            string said = $"{what}: 방 {rooms.Count}개, 가까움 {rooms.Count(r => r.Stage == MatchReach.Near && r.Ping >= 0)}, 빠른 입장이 가는 거리 {rooms.Count(r => r.Stage == MatchReach.Usual)}, " +
                          $"그보다 멂 {far.Count}{(far.Count > 0 ? $"(가장 가까운 것이 어림 {far.Min(r => r.Ping)} ms)" : "")}{(unknown > 0 ? $", 거리 모름 {unknown}" : "")} | 내 자리 {(ownWord == "" ? "모름" : ownWord)}";
            if (roomsSaid.TryGetValue(what, out string last) && last == said) return;
            roomsSaid[what] = said;
            Say($"[ChessFight] 공개방 거리: {said} | t {Time.realtimeSinceStartup:0.0}");
        }

        // ---- How far this matching looks ----

        bool farAsked, nearAgain;
        int reachSaid, apart, tooFar, nearestTooFar, unheard;
        // Of the last answer, the stage that lets each room in; and the rooms Steam has listed as near ones in this matching.
        readonly Dictionary<ulong, int> stageOf = new Dictionary<ulong, int>();
        readonly HashSet<ulong> nearListed = new HashSet<ulong>();
        string farSaid = ""; float farSaidAt;

        // A press on 매칭 시작 (FreshMatching).
        void FreshReach(bool random)
        {
            farAsked = nearAgain = false; reachSaid = MatchReach.Near; nearListed.Clear(); farSaid = "";
            if (!Reaches) return;
            try
            {
                localLoc = "";   // (read again for the election too)
                ReadPings(true);
                if (IsLeader && Data(Party, "reach") != "") Set(Party, "reach", "");
                if (random) Say($"[ChessFight] 매칭 거리: 처음 {MatchReach.UsualAfter:0}초는 {Limit(MatchReach.Near)} | 내 자리 {(ownWord == "" ? "모름(거르지 않음)" : ownWord)} | t {Time.realtimeSinceStartup:0.0}");
            }
            catch (Exception e) { ReachFails(e); }
        }
        string Limit(int stage) => $"어림 왕복 {MatchReach.Line(PartyMode.Key, stage) - MatchReach.Margin} ms 안의 방만";

        // A party that sits with others looks no farther than at first: near ones that have come together would go over to a far room,
        // one after another. Its room has stood still for StandsStill when that is not what is happening.
        int ReachAt(float now)
        {
            if (farAsked) return MatchReach.Asked;
            bool alone = Match == 0 || PeopleIn(Match) <= queuedMembers.Length;
            if (!alone && now - roomChangedAt < MatchReach.StandsStill) return MatchReach.Near;
            return matchingSince < 0 ? MatchReach.Near : MatchReach.Stage(now - matchingSince, false);
        }
        // As a search is asked for: how far it goes (-1: nobody looks), and whether Steam is to look beyond the near regions, which is all
        // it lists by itself. Not without this PC's own pings: everything would be let through, from anywhere.
        int LookNow(out bool wide)
        {
            wide = false;
            if (!Reaches) return -1;
            try
            {
                float now = Time.realtimeSinceStartup;
                ReadPings();
                int reach = ReachAt(now);
                wide = reach > MatchReach.Near && ownPings.Count > 0 && !nearAgain;
                nearAgain = false; apart = Apart();
                stageOf.Clear(); tooFar = unheard = 0; nearestTooFar = int.MaxValue;
                if (reach > reachSaid && ownPings.Count > 0)
                {
                    reachSaid = reach;
                    Say($"[ChessFight] 매칭 거리: 누른 지 {now - matchingSince:0}초, 이제 {Limit(reach)} | t {now:0.0}");
                    if (reach >= MatchReach.Late && PartyMembers.Length > 1) Set(Party, "reach", reach.ToString());
                    if (reach == MatchReach.Late) TellFar(Loc.T(LateMessage));
                }
                return reach;
            }
            catch (Exception e) { ReachFails(e); return -1; }
        }
        // A room of the answer, whether it is passed over. One that keeps this party's seats never is. One that does not say where it is
        // counts as near, as before - but for those only a wide search has brought up: the next search is not wide then.
        bool TooFar(ulong l, int reach, bool wide)
        {
            if (reach < 0 || reachBroken) return false;
            try
            {
                int away = RoomAway(l), stage = MatchReach.StageOf(queuedMode, away, apart);
                stageOf[l] = stage;
                if (!wide) nearListed.Add(l);
                bool unknown = wide && away < 0 && !nearListed.Contains(l);
                if ((stage <= reach && !unknown) || KeepsOurSeats(l)) return false;
                if (unknown) { unheard++; return true; }
                tooFar++; nearestTooFar = Math.Min(nearestTooFar, away);
                return true;
            }
            catch (Exception e) { ReachFails(e); return false; }
        }
        // The nearest first: a farther room only when there is no nearer one, or it lets nobody in. Within a stage, as before.
        IEnumerable<ulong> NearestFirst(List<ulong> found) =>
            Reaches ? found.GroupBy(l => stageOf.TryGetValue(l, out int stage) ? stage : 0).OrderBy(g => g.Key).SelectMany(g => InOrder(g.ToList())).ToList() : InOrder(found);
        void NoteFar(string what, int found)
        {
            if (!Reaches) return;
            if (found == 0 && unheard > 0) nearAgain = true;
            if (tooFar == 0 && unheard == 0) return;
            float now = Time.realtimeSinceStartup;
            string said = $"{what} 검색에서 멀어서 뺀 방 {tooFar}개{(tooFar > 0 ? $"(가장 가까운 것이 어림 {nearestTooFar} ms)" : "")}{(unheard > 0 ? $", 어디인지 모르는 먼 방 {unheard}개" : "")}, 남은 방 {found}개";
            if (said == farSaid && now - farSaidAt < SameListEvery) return;
            farSaid = said; farSaidAt = now;
            Say($"[ChessFight] 매칭 거리: {said} | t {now:0.0}");
        }
        // The room this party has gone into.
        void NoteRoomAway()
        {
            if (!Reaches || (privateRoom && way == Way.None) || rejoining || joinedByNumber || !IsLeader || queuedHumans == null) return;
            try
            {
                int away = RoomAway(Match);
                Say($"[ChessFight] {(way == Way.None ? "매칭" : "공개방")} 거리: 들어간 방의 호스트까지 {(away < 0 ? "모름" : $"어림 왕복 {away} ms")} | t {Time.realtimeSinceStartup:0.0}");
            }
            catch (Exception e) { ReachFails(e); }
        }

        // ---- 먼 방도 찾기 ----

        /// <summary>The leader may ask for rooms farther than the matching goes by itself: once it has waited MatchReach.LateAfter, for this
        /// matching alone.</summary>
        public bool CanLookFar => Reaches && IsLeader && Searching && !Started && !Leaving && !privateRoom && !joinedByNumber && !farAsked && ownPings.Count > 0 &&
                                  matchingSince >= 0 && Time.realtimeSinceStartup - matchingSince >= MatchReach.LateAfter;
        /// <summary>It has: the party's matching looks as far as it can.</summary>
        public bool LooksFar => Reaches && !Started && (IsLeader ? farAsked && Searching : Party != 0 && Busy && Data(Party, "reach") == MatchReach.Asked.ToString());
        public void LookFar()
        {
            if (!CanLookFar) return;
            farAsked = true;
            float now = Time.realtimeSinceStartup;
            mergeAt = Math.Min(mergeAt, now); nextSearch = Math.Min(nextSearch, now);
        }

        // ---- What the player is told ----

        // The newest line about distance, for whichever screen is there to show it once - the lobby or the yard - while it is news.
        string farNote = ""; float farNoteUntil;
        void TellFar(string text) { farNote = text; farNoteUntil = Time.realtimeSinceStartup + 10f; }
        public bool TakeFarNote(out string text)
        {
            text = farNote; farNote = "";
            return text != "" && Time.realtimeSinceStartup < farNoteUntil;
        }
        const string LateMessage = "가까운 상대가 없어 조금 먼 상대까지 찾습니다. 움직임이 조금 늦게 보일 수 있습니다.";

        string reachHeard = "";
        readonly Dictionary<ulong, int> farFriends = new Dictionary<ulong, int>();
        ulong farParty, farRoom; int farRoomTold; float farStepAt;
        // Every poll (Tick).
        void StepReach(float now)
        {
            if (!Reaches || now < farStepAt) return;
            farStepAt = now + 1f;
            try
            {
                ReadPings();
                bool party = Party != 0 && PartyMembers.Length > 1, made = Match != 0 && privateRoom && !Started;
                TellPings(party ? Party : 0, ownWords, ref pingsParty, ref pingsPartyTold);
                TellPings(made ? Match : 0, OpenedToAll ? ownWord : ownWords, ref pingsRoom, ref pingsRoomTold);
                // A member hears from its leader that the matching looks farther now.
                string reach = party && !IsLeader && Busy ? Data(Party, "reach") : "";
                if (reach != reachHeard) { reachHeard = reach; if (reach == MatchReach.Late.ToString() && !Started) TellFar(Loc.T(LateMessage)); }
                TellOfFriends(party, made, now);
            }
            catch (Exception e) { ReachFails(e); }
        }
        // Friends far from this PC, once each: as the party comes together, and in a room somebody made, where it is the host's PC that
        // counts (and to the host, whoever is farthest).
        void TellOfFriends(bool party, bool made, float now)
        {
            if (farParty != Party) { farParty = Party; farFriends.Clear(); }
            if (party && !Started)
                foreach (ulong id in PartyMembers)
                {
                    if (id == Self) continue;
                    int far = MatchReach.Told(PartyMode.Key, MatchReach.Between(ownPings, PingsOf(Party, id)));
                    if (far == 0 || farFriends.TryGetValue(id, out int told) && told >= far) continue;
                    farFriends[id] = far;
                    string text = Loc.F(far == 1 ? "{0}님이 멀리 있습니다. 함께하면 움직임이 조금 늦게 보일 수 있습니다."
                                                 : "{0}님이 아주 멀리 있습니다. 함께하면 움직임이 많이 늦게 보일 수 있습니다.", Name(id));
                    TellFar(text);
                    Chat.Add(ChatChannel.Party, 0, "", text, true, false, now);
                }
            if (farRoom != Match) { farRoom = Match; farRoomTold = 0; }
            if (!made || !Roster.ContainsKey(Self)) return;
            var others = IsHost ? Roster.Keys.Where(id => id != Self && !BotIdentity.IsBot(id)).ToArray() : new[] { Host };
            int away = others.Length == 0 ? -1 : others.Max(id => MatchReach.Between(ownPings, PingsOf(Match, id)));
            int grade = MatchReach.Told((MatchMode ?? PartyMode).Key, away);
            if (grade <= farRoomTold) return;
            farRoomTold = grade;
            Note = Loc.T(grade == 1 ? "방에 멀리 있는 플레이어가 있어 움직임이 조금 늦게 보일 수 있습니다" : "방에 아주 멀리 있는 플레이어가 있어 움직임이 많이 늦게 보일 수 있습니다");
            noteUntil = now + 8;
            Chat.Add(ChatChannel.All, 0, "", Note, true, false, now);
        }
    }
}
