using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    // R918 - the waiting room is the practice yard (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md §4-A; the rules: YardRoom).
    // The user 11-29: "폰 러쉬랑 소드 파이트를 돌린 사람이 이 미니게임 둘러보기 씬에 같이 들어 올 수 있음 (매칭 중 화면은 각자
    // 폰 러쉬 소드 파이트)", "매칭이 잡힌 사람들은 각자 폰 러쉬 들어가고 누구는 소드파이트 경기에 들어가게", "그냥 각자 매칭이
    // 되고 각자 알아서 되게 하는거야 단 파티는 함께 같이 움직임", "파티장이 누르면 다같이 들어감 연습장 정원은 최대 12명
    // 오버워치 매칭 처럼", "파티와 나가기를 누르면 파티랑 방장이랑 같이 나가고 안누르면 나만 나가게", "파티원은 못키고
    // 파티장만 킬 수 있게", "파티방은 로비방이고 대기방=연습장방이야".
    //
    // R895 shared the yard among the players of one match room. Now the yard has a Steam room of its own (the yard's
    // room: invisible, twelve, no mode) that the matching never looks at: the party's room (the lobby), the match room
    // that puts a match together (never shown) and the yard's room are three. Whoever is matching - Pawn Rush or Sword
    // Fight, any match room, or none yet - waits in one yard; a match found takes its own players out of it and leaves
    // the others there.
    //   Going in: the party's leader (a player alone leads a party of one) looks for the oldest yard with seats for the
    //   whole party, else makes one, holds seats for its members (member data "hold"), and calls the party in (party
    //   room data "yard" = room:number). Every member that is matching follows the call - the lobby takes it into the
    //   yard's scene (YardWanted). A party alone in its yard moves to an older one with seats for it (MergeEvery), as
    //   waiting rooms merge. A member that could not get in says so (party member data "yfail") and the leader takes the
    //   party to another yard.
    //   Going out: the yard's menu. The leader with 파티와 나가기 clears the call and the party goes back with it; anyone
    //   else goes alone (a member is not pulled back in until the leader calls again, and may go back by itself). A
    //   match found, or the matching ended, takes the player out.
    //   Who simulates: YardRoom.Owner - the PC that has it keeps it; one about to leave ("soon": its match starts within
    //   YardRoom.SoonLead, or it is going out) or that most of the others have stopped hearing ("deaf") gives it up to the
    //   best machine left. One that simulates and leaves says "soon" first and goes YardRoom.HandOverSeconds later.
    //   Steam runs one lobby search at a time (a new one cancels the older, whose answer never comes): the match's search
    //   and the yard's take turns (Listing).
    //   R1009 (the user 12-05): players not matching go in too (the mode screen's 연습장 card, or following their
    //   leader's call) and meet the matching ones in the same rooms; they stay until they go out themselves (yardVisit).
    public sealed partial class SteamSession
    {
        // What the lobby's matching card offers for the yard: nothing; 미니게임 둘러보기 (the party's leader, or a player
        // alone); 파티가 있는 연습장으로 (a member whose party is in the yard while it is not); or, for a member, only the
        // line that it goes with its leader.
        public enum YardOffer { None, Browse, JoinParty, WithLeader }

        // The yard's room this PC is in (0: none - not in the yard, on its way, or alone in the yard for now).
        public ulong Yard { get; private set; }
        // This PC belongs in the yard right now: the lobby takes it there (a member as soon as its leader calls), and the
        // yard's scene goes back to the lobby once it does not without a match (PracticeYardBootstrap).
        public bool YardWanted => yardWanted;
        // The yard's scene is up on this PC (PracticeYardBootstrap sets it): only then does it count as in the yard.
        public bool YardScene { get => yardScene; set => yardScene = value; }
        // The yard the party is in, as its leader called it (0: none).
        public ulong PartyYard => YardRoom.ParseCall(Data(Party, "yard"), out ulong room, out _) ? room : 0;
        // This PC is about to leave the yard (its match starts, or it is going out): it hands the yard on meanwhile.
        public bool YardSoon => yardBye || MatchSoon;
        // This PC's number as the yard's simulating PC (0: not it), for the tests and the log.
        public int YardLead => yardLead;

        bool yardWanted, yardScene, yardPending, yardBye, yardRelocate;
        // The room this PC is on its way into, or in; 0: the leader (or a player alone) finds one.
        ulong yardTarget;
        int yardGeneration;
        float yardDeadline, yardNextSearch = -1, yardMergeAt, yardLeaveAt = -1, yardRetryAt = -1, yardCalledAt = -100;
        readonly Queue<ulong> yardCandidates = new Queue<ulong>();
        readonly Dictionary<ulong, float> yardAvoid = new Dictionary<ulong, float>();
        // The leader: how many times it has called the party in, the party that number is of, the members it holds seats
        // for and until when (Steam's clock), and whether the next room's hold is for everyone (a new call) or only for
        // those already in the yard (the party moving).
        int yardCall;
        ulong yardLeading;
        readonly HashSet<ulong> yardExpected = new HashSet<ulong>();
        long yardHoldUntil;
        bool yardExpectAll;
        // A member: the party's call it has acted on (or turned down by leaving on its own), and the room it could not get into.
        string yardCallSeen = "";
        ulong yardCallParty, yardFailed;
        // In the room: this PC's Lead, when its scene came up there, the simulating PCs it has stopped hearing.
        int yardLead;
        long yardSince;
        readonly HashSet<ulong> yardDeaf = new HashSet<ulong>();
        // What this PC last wrote as its member data in the yard's room (all written again in a new room) and in the party.
        readonly Dictionary<string, string> yardPublished = new Dictionary<string, string>();
        ulong yardPublishedIn, yardPartyPublishedIn;
        string yardPartyRoom = "", yardPartyFail = "";
        // A lobby search (the match's or the yard's) is on its way until then: Steam runs one at a time.
        float listingUntil = -1;
        bool Listing => listingUntil > Time.realtimeSinceStartup;

        // Whether this PC's matching is one the yard waits on: a random match looked for or waited for (in its match
        // room or before one), not started, not a room a player made, not left on its own (WaitingForParty), not a way
        // back into a match it left. R1009: also the lobby's, whose mode screen stays open over such a matching.
        public bool YardMatching => Online && Party != 0 && Busy && !Started && !WaitingForParty && !JoiningLive && !rejoining && !CanRejoin
                                    && !(IsLeader ? privateRoom : Match != 0 && privateRoom);

        // R1009 (the user 12-05: "매칭을 안돌린 사람이랑 매칭 돌린 사람도 같이 들어 올 수 있게"): a player that is not matching
        // goes into the yard as well - the lobby's mode screen has a 연습장 card - into the same yard rooms as the matching
        // ones (the same search, the same call for its party). Such a visit lasts until the player goes out itself (or a
        // match, a room of its own, a way back into a match or Steam gone takes it), matching or not meanwhile - its
        // leader may start a matching from the lobby while it waits. A player that went in matching goes back once that
        // matching ends without a match, as before (R918).
        bool yardVisit;
        // Free to visit the yard: online, in its party (a player alone leads one), nothing under way - no matching, no
        // match room, no match to go back into.
        bool YardIdle => Online && Party != 0 && !Busy && !Started && !JoiningLive && !rejoining && !CanRejoin;
        // May go into the yard now: matching, or free to visit.
        bool YardCanGo => YardMatching || YardIdle;
        // May stay in the yard now: matching, or on a visit while free.
        bool YardAllowed => YardMatching || (yardVisit && YardIdle);
        // This PC is in the yard (or on its way) without having gone in matching (R1009), for the tests and the log.
        public bool YardVisit => yardWanted && yardVisit;

        // The matching (R1009: or the visit) as the yard goes by it: over only once it has looked so for YardRoom.EndedFor
        // (R908), or at once when its match has started.
        float yardIdleSince = -1;
        bool SteadyMatching(float now)
        {
            if (YardAllowed) { yardIdleSince = -1; return true; }
            if (Started) return false;
            if (yardIdleSince < 0) yardIdleSince = now;
            return now - yardIdleSince < YardRoom.EndedFor;
        }

        // The player's match is about to start (YardRoom.SoonLead): started, its match room full, or a public room with
        // even sides about to start by itself (QuickStartDue). Every PC of a match room reads the same from the room.
        public bool MatchSoon
        {
            get
            {
                if (Started) return true;
                if (Match == 0 || privateRoom || Data(Match, "phase") != "waiting") return false;
                int a = TeamCount(0), b = TeamCount(1);
                return a + b >= 2 * RoomSize;   // R962: a room starts when it is full for its size, never on its age
            }
        }

        public YardOffer YardOfferNow
        {
            get
            {
                // R1009: matching or not. R1150: not while the matching is being called off - who went in then had come "matching",
                // and was sent out again once it had ended.
                if (!YardCanGo || yardWanted || Leaving) return YardOffer.None;
                if (IsLeader) return YardOffer.Browse;
                return PartyYard != 0 ? YardOffer.JoinParty : YardOffer.WithLeader;
            }
        }

        // The players in the yard as this PC's Steam lists its room - those whose scene is up - by number, this PC too
        // once its own is. The yard's link spawns a pawn for each.
        public List<ulong> YardMembers() => YardPeople().Where(p => p.Ready).Select(p => p.Id).OrderBy(id => id).ToList();
        // Who simulates the yard (YardRoom.Owner), 0 for nobody.
        public ulong YardOwner() => YardRoom.Owner(YardPeople());
        // In the yard's room with this PC: the yard's link takes and sends packets to them only.
        public bool IsYardPeer(ulong id) => Yard != 0 && id != 0 && id != Self && !BotIdentity.IsBot(id) && Members(Yard).Contains(id);

        // The lobby's 미니게임 둘러보기 (the leader, or a player alone): into the yard, with the party - every member that is
        // matching follows the call. A member's 파티가 있는 연습장으로: back into its party's yard, alone.
        public bool GoToYard()
        {
            var offer = YardOfferNow;
            if (offer != YardOffer.Browse && offer != YardOffer.JoinParty) return false;
            yardWanted = true;
            yardVisit = !YardMatching;   // R1009: gone in without a matching - it stays once one ends
            yardBye = yardRelocate = false; yardLeaveAt = -1; yardFailed = 0; yardMissed = 0; yardMakeWait = 0;
            if (offer == YardOffer.Browse)
            {
                AdoptCall();
                yardCall++;
                // The party's yard while some of it is still there (the leader went back to the lobby alone), else a yard
                // with seats for all of it.
                ulong party = PartyYard;
                yardTarget = party != 0 && PartyInYard(party) ? party : Yard != 0 ? Yard : 0;
                yardExpectAll = true;
                if (Yard != 0 && Yard == yardTarget) HoldFor(true);
                YardDiagnose($"연습장으로 감(부름 {yardCall})");
            }
            else
            {
                yardTarget = PartyYard;
                yardCallSeen = Data(Party, "yard");
                YardDiagnose("파티가 있는 연습장으로 감");
            }
            PublishYardParty();
            return true;
        }

        // The yard's menu, 로비로 가기: this PC out of the yard; the matching goes on. The party's leader with 파티와
        // 나가기 takes the whole party out (the call goes); anyone else goes alone - a member's choice is never the party's.
        public void LeaveYard(bool withParty)
        {
            if (!yardWanted) return;
            yardWanted = yardVisit = false;
            bool all = withParty && IsLeader && Party != 0;
            if (all && Data(Party, "yard") != "") Set(Party, "yard", "");
            if (!IsLeader) yardCallSeen = Data(Party, "yard");
            YardDiagnose(all ? "파티와 함께 연습장을 나감" : "연습장을 혼자 나감");
            PublishYardParty();
        }

        // From the yard's link (SteamPracticeYardLink): a packet from `id` has come - it is heard.
        public void YardHeard(ulong id)
        {
            if (id != 0) yardDeaf.Remove(id);
        }

        // From the yard's link: how long since this PC last heard the PC it takes to simulate the yard. Past
        // YardRoom.SilenceSeconds it says so ("deaf"); once most of the others say the same, the yard goes to the next one.
        public void YardOwnerSilence(ulong owner, float seconds)
        {
            if (Yard == 0 || owner == 0 || owner == Self || seconds < YardRoom.SilenceSeconds) return;
            if (yardDeaf.Add(owner)) YardDiagnose($"물리 담당 {Who(owner)} 님이 {seconds:0.0}초 동안 들리지 않음");
        }

        // Every poll, after the match's own (Tick).
        float yardGoneSince = -1;
        void PollYard(float now)
        {
            if (yardPending && now > yardDeadline)
            {
                yardGeneration++; yardPending = false; yardNextSearch = now + YardRoom.SearchEvery;
                Answered("연습장 방 " + yardAsking + "에 답이 없음", yardAskedAt);   // R1197
                YardDiagnose("Steam 응답이 없어 연습장 방을 다시 찾음");
            }
            // R1197 (gap Q, the yard): Steam has this PC out of the yard's room - it has not been on the room's list for
            // PartyGoneFor. The others do not see it any more; it leaves here too, and goes in again (yardTarget is still that room).
            if (!MatchFixes.MendHoles || Yard == 0 || yardPending || yardLeaveAt >= 0 || Members(Yard).Contains(Self)) yardGoneSince = -1;
            else if (yardGoneSince < 0) yardGoneSince = now;
            else if (now - yardGoneSince > PartyGoneFor) { yardGoneSince = -1; LeaveYardRoom("Steam의 명단에 이 PC가 없음"); }
            bool matching = SteadyMatching(now);
            if (yardWanted && !matching)
            {
                YardDiagnose(Started ? "경기를 찾아 연습장을 떠남"
                    : yardVisit ? $"연습장에 머물 수 없어 떠남 (Steam {Online} · 방 {Match} · 파티 길 {Route(Party)})"
                    : $"매칭이 끝나 연습장을 떠남 (찾는 중 {Searching} · 방 {Match} · 파티 길 {Route(Party)})");
                yardWanted = yardVisit = false;
            }
            // R1009: who may go in now - matching, or free to visit - for the leader's call and a member's following.
            bool canGo = matching || YardCanGo;
            if (Party != 0)
            {
                if (IsLeader) LeadYard(now, canGo);
                else { yardLeading = 0; FollowYard(now, canGo); }
            }
            if (yardWanted)
            {
                bool moving = Yard != 0 && (yardRelocate || (yardTarget != 0 && yardTarget != Yard));
                if (moving) ExitYardRoom(now, yardRelocate ? "파티 전체가 들어갈 다른 방을 찾음" : "다른 연습장 방으로 옮김");
                else if (Yard != 0) { yardBye = false; yardLeaveAt = -1; }
                else if (!yardPending)
                {
                    // (R1197: a member that may not join for a while waits for the end of that, JoinsRest.)
                    if (yardTarget != 0) { if (IsLeader || !JoinsRest) JoinYardRoom(yardTarget); }
                    else if (IsLeader) { if (!Listing && now >= yardNextSearch) SearchYard(false); }
                    else if (now >= yardRetryAt && PartyYard != 0) yardTarget = PartyYard;
                }
            }
            else if (Yard != 0 || yardPending) ExitYardRoom(now, Started ? "경기를 찾음" : "연습장을 나감");
            if (Yard != 0)
            {
                KeepYardRoom();
                PublishYardMember();
                // A party alone in its yard tries an older one with seats for it, as waiting rooms merge (Tick).
                if (yardWanted && IsLeader && !yardPending && !yardRelocate && yardLeaveAt < 0 && now >= yardMergeAt && AloneWithParty())
                {
                    if (!Listing) { yardMergeAt = now + YardRoom.MergeEvery; SearchYard(true); }
                }
            }
            PublishYardParty();
        }

        // The leader: the party's call names the yard it is in; a member that could not get in moves the party; out of
        // the yard itself, the call stands while some of the party is still there. R1009: `canGo` - the leader could be
        // in the yard now (matching, or free to visit): a matching ended no longer clears the call by itself, as members on
        // a visit stay; those that went in matching come out with their own matching's end, and the call goes once none
        // of the party is left in the yard.
        void LeadYard(float now, bool canGo)
        {
            AdoptCall();
            string call = Data(Party, "yard");
            YardRoom.ParseCall(call, out ulong called, out _);
            if (!yardWanted)
            {
                if (call != "" && (!canGo || (now - yardCalledAt > 3f && !PartyInYard(called))))
                {
                    Set(Party, "yard", "");
                    YardDiagnose(canGo ? "파티원이 아무도 연습장에 없어 부르기를 지움" : "파티장이 연습장에 갈 수 없는 상태라 파티의 연습장 부르기를 지움");
                }
                return;
            }
            if (Yard == 0 || PartyMembers.Length < 2) return;
            string want = YardRoom.Call(Yard, yardCall);
            if (call != want)
            {
                Set(Party, "yard", want); yardCalledAt = now;
                YardDiagnose("파티를 연습장으로 부름 (" + want + ")");
            }
            if (yardRelocate || yardLeaveAt >= 0) return;
            foreach (ulong id in PartyMembers)
            {
                if (id == Self || ParseId(MemberData(Party, id, "yfail")) != Yard) continue;
                yardAvoid[Yard] = now + YardRoom.AvoidFor;
                yardRelocate = true; yardExpectAll = false;
                YardDiagnose($"{Who(id)} 님이 이 연습장 방에 못 들어와 파티 전체가 들어갈 방으로 옮김");
                break;
            }
        }

        // A new leader carries the party's call on from its number (a call with a lower one would pull every member in).
        void AdoptCall()
        {
            if (yardLeading == Party) return;
            yardLeading = Party;
            YardRoom.ParseCall(Data(Party, "yard"), out _, out int number);
            yardCall = Math.Max(yardCall, number);
        }

        // A member: the leader's call. R1009: `canGo` - matching, or free to visit (a member not matching follows a call
        // too, and stays as a visit).
        void FollowYard(float now, bool canGo)
        {
            // A new party: its call so far is not this PC's to follow (only a new one is).
            if (yardCallParty != Party) { yardCallParty = Party; yardCallSeen = Data(Party, "yard"); }
            if (Leaving) return;   // (R1150: heard once the matching is called off - it goes along as a visitor then, YardOfferNow)
            string call = Data(Party, "yard");
            if (call != yardCallSeen)
            {
                string before = yardCallSeen;
                yardCallSeen = call;
                YardRoom.ParseCall(call, out ulong room, out int number);
                YardRoom.ParseCall(before, out ulong was, out int wasNumber);
                if (room == 0)
                {
                    if (yardWanted) { yardWanted = yardVisit = false; YardDiagnose("파티장이 파티와 함께 연습장을 나가 같이 나감"); }
                }
                else if (number != wasNumber)
                {
                    if (canGo && !yardWanted)
                    {
                        yardWanted = true; yardVisit = !YardMatching; yardTarget = room; yardFailed = 0; yardBye = false; yardLeaveAt = -1;
                        YardDiagnose(yardVisit ? "파티장을 따라 연습장으로 감 (매칭 없이)" : "파티장을 따라 연습장으로 감");
                    }
                    else if (yardWanted && room != was) { yardTarget = room; yardFailed = 0; }
                }
                else if (yardWanted && room != was) { yardTarget = room; yardFailed = 0; YardDiagnose("파티를 따라 다른 연습장 방으로 옮김"); }
            }
        }

        void ExitYardRoom(float now, string why)
        {
            if (yardPending) { yardGeneration++; yardPending = false; }
            yardCandidates.Clear();
            if (Yard == 0) { if (!yardWanted) yardTarget = 0; return; }
            if (yardLeaveAt < 0)
            {
                // The PC that simulates the yard says it is going and stays a moment, for its last word to reach the next.
                // Also one that had it until this very poll (its match has just started, so it already counts as about to
                // leave): its yard link has not handed over yet.
                if ((yardLead > 0 || YardOwner() == Self) && YardMembers().Count > 1)
                {
                    yardBye = true; yardLeaveAt = now + YardRoom.HandOverSeconds;
                    PublishYardMember();
                    YardDiagnose(why + " · 물리 계산을 넘기고 나감");
                    return;
                }
                LeaveYardRoom(why);
                return;
            }
            if (now >= yardLeaveAt) LeaveYardRoom(why);
        }

        void LeaveYardRoom(string why)
        {
            if (Yard != 0)
            {
                YardDiagnose("연습장 방에서 나옴: " + why);
                SteamMatchmaking.LeaveLobby(Id(Yard));
            }
            Yard = 0; yardLead = 0; yardSince = 0; yardBye = yardRelocate = false; yardLeaveAt = -1; yardHoldUntil = 0;
            yardDeaf.Clear(); yardPublished.Clear(); yardPublishedIn = 0;
            if (!yardWanted || (yardTarget != 0 && yardAvoid.TryGetValue(yardTarget, out float until) && Time.realtimeSinceStartup < until)) yardTarget = 0;
        }

        // Steam's list of the yard rooms open to this build with seats for the party: the busiest first, then the oldest;
        // none, a room of its own. `merge` (a party alone in its yard): only a yard YardRoom.MoveTo says to move to, and
        // none found leaves it where it is.
        void SearchYard(bool merge)
        {
            float now = Time.realtimeSinceStartup;
            if (JoinsRest) { if (!merge) CreateYardRoom(Resting); return; }   // R1197 (gap V): a room of its own, nobody else's
            int op = ++yardGeneration; yardPending = true; yardDeadline = now + 20; listingUntil = now + 21; yardAsking = "검색"; yardAskedAt = now;
            int size = Math.Max(1, PartyMembers.Length);
            SteamMatchmaking.AddRequestLobbyListStringFilter("kind", "yard", ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("protocol", Protocol, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("build", Build, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("yardv", YardRoom.Version, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(size);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(50);
            var call = CallResult<LobbyMatchList_t>.Create(); calls.Add(call);
            call.Set(SteamMatchmaking.RequestLobbyList(), (c, failed) =>
            {
                listingUntil = -1;
                calls.Remove(call); call.Dispose();
                if (disposed || op != yardGeneration) { if (!disposed) Answered("연습장 방 검색, 기다리지 않게 된 뒤에 온 답", now); return; }
                yardPending = false;
                float at = Time.realtimeSinceStartup;
                if (failed) { AnsweredSearch("연습장 방", "답을 받지 못함", now); yardNextSearch = at + YardRoom.SearchEvery; return; }
                AnsweredList("연습장 방", c.m_nLobbiesMatching, l => YardRoom.Capacity, Yard, now);
                var found = new List<(ulong id, int free, int groups)>();
                for (int i = 0; i < c.m_nLobbiesMatching; i++)
                {
                    ulong l = SteamMatchmaking.GetLobbyByIndex(i).m_SteamID;
                    if (l == 0 || l == Yard) continue;
                    if (yardAvoid.TryGetValue(l, out float until) && at < until) continue;
                    // Seats held for parties on their way count as taken ("free", the room's owner keeps it).
                    int free = YardRoom.Order(Data(l, "free"));
                    if (free < size) continue;
                    found.Add((l, free, Math.Max(1, ParseInt(Data(l, "groups")))));
                }
                // The busiest yard first (most players to play with), then the oldest.
                found.Sort((x, y) => x.free != y.free ? x.free.CompareTo(y.free) : x.id.CompareTo(y.id));
                yardCandidates.Clear();
                if (merge)
                {
                    if (!yardWanted || Yard == 0 || !AloneWithParty()) return;
                    int mine = YardRoom.Order(Data(Yard, "free"));
                    if (mine >= YardRoom.Capacity) mine = YardRoom.Capacity - Members(Yard).Count;
                    foreach (var r in found)
                    {
                        if (!YardRoom.MoveTo(Yard, mine, r.id, r.free, r.groups, size)) continue;
                        yardTarget = r.id; yardExpectAll = false;
                        YardDiagnose($"우리 파티뿐인 연습장 방에서 사람이 더 있는 방 {r.id}(으)로 옮김 (남은 자리 {mine} → {r.free})");
                        return;
                    }
                    return;
                }
                // R1197 (gap V): by chance among those as busy: everybody knocked at the oldest one, and it was full. But before one has
                // turned this PC away only where many are listed: going to the oldest is what brings a few players together in one.
                if (MatchFixes.RestAfterLimit && (yardMissed > 0 || found.Count > ManyYards)) found = found.OrderBy(r => r.free).ThenBy(r => UnityEngine.Random.Range(0f, 1f)).ToList();
                foreach (var r in found) yardCandidates.Enqueue(r.id);
                if (!yardWanted || Yard != 0) { yardCandidates.Clear(); return; }
                if (yardCandidates.Count > 0) JoinYardRoom(yardCandidates.Dequeue());
                else CreateYardRoom();
            });
        }

        // (R1197: the call on its way, and since when, for the log.)
        string yardAsking = ""; float yardAskedAt;
        void CreateYardRoom(string why = "찾은 방이 없음")
        {
            int op = ++yardGeneration; yardPending = true; yardDeadline = Time.realtimeSinceStartup + 20;
            yardAsking = "만들기"; float asked = yardAskedAt = Counted(makeTimes);
            var call = CallResult<LobbyCreated_t>.Create(); calls.Add(call);
            call.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeInvisible, YardRoom.Capacity), (c, failed) =>
            {
                calls.Remove(call); call.Dispose();
                bool ok = !failed && c.m_eResult == EResult.k_EResultOK;
                if (!disposed) AnsweredMake("연습장 방", failed, c.m_eResult, asked);
                if (disposed || op != yardGeneration) { if (ok) SteamMatchmaking.LeaveLobby(Id(c.m_ulSteamIDLobby)); return; }
                yardPending = false;
                if (!ok)
                {
                    yardNextSearch = Time.realtimeSinceStartup + (MatchFixes.RestAfterLimit ? Later(ref yardMakeWait, 8f) + 2f : YardRoom.SearchEvery);
                    YardDiagnose("연습장 방을 만들지 못함: " + c.m_eResult);
                    return;
                }
                ulong room = c.m_ulSteamIDLobby;
                Set(room, "kind", "yard"); Set(room, "protocol", Protocol); Set(room, "build", Build); Set(room, "yardv", YardRoom.Version);
                Set(room, "born", ((long)ServerNow()).ToString(CultureInfo.InvariantCulture));
                Entered(room, $"연습장 방을 만듦({why})");
                KeepYardRoom();
            });
        }

        void JoinYardRoom(ulong room)
        {
            int op = ++yardGeneration; yardPending = true; yardDeadline = Time.realtimeSinceStartup + 20;
            yardAsking = "입장"; float asked = yardAskedAt = Counted(joinTimes);
            var call = CallResult<LobbyEnter_t>.Create(); calls.Add(call);
            call.Set(SteamMatchmaking.JoinLobby(Id(room)), (c, failed) =>
            {
                calls.Remove(call); call.Dispose();
                bool success = !failed && c.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
                if (!disposed) AnsweredJoin("연습장 방", failed, c.m_EChatRoomEnterResponse, asked);
                if (disposed || op != yardGeneration) { if (success && room != Yard) SteamMatchmaking.LeaveLobby(Id(room)); return; }
                yardPending = false; yardLimited = TooMany(failed, c.m_EChatRoomEnterResponse);
                string problem = yardLimited ? "Steam이 입장을 너무 잦다고 함" : !success ? "방이 가득 찼거나 닫힘" : YardIncompatible(room) ?? (YardFits(room) ? null : "파티가 들어갈 자리가 없음");
                if (problem != null)
                {
                    if (success) SteamMatchmaking.LeaveLobby(Id(room));
                    Missed(room, problem);
                    return;
                }
                rests = 0;   // (a join that worked, StartRest)
                Entered(room, "연습장 방에 들어감");
            });
        }

        // R1197 (gap V): Steam's answer to the last join was "too many joins"; the rooms in a row this leader could not get into;
        // how long it waited after a room Steam would not make.
        bool yardLimited; int yardMissed; float yardMakeWait;
        public const int YardMissedMost = 3, ManyYards = 8;
        void Entered(ulong room, string why)
        {
            yardMissed = 0; yardMakeWait = 0;
            Yard = yardTarget = room;
            yardLead = 0; yardSince = 0; yardBye = yardRelocate = false; yardLeaveAt = -1; yardFailed = 0;
            yardDeaf.Clear(); yardPublished.Clear(); yardPublishedIn = room; yardCandidates.Clear();
            yardMergeAt = Time.realtimeSinceStartup + YardRoom.MergeEvery;
            if (IsLeader) HoldFor(yardExpectAll);
            YardDiagnose(why);
            PublishYardMember();
            PublishYardParty();
        }

        // A room not got into: the next one found, else - the leader - another search (or a room of its own); a member
        // tells its party (the leader takes the party elsewhere) and tries the party's room again a little later.
        void Missed(ulong room, string why)
        {
            float now = Time.realtimeSinceStartup;
            yardAvoid[room] = now + YardRoom.AvoidFor;
            YardDiagnose($"연습장 방 {room}에 못 들어감: {why}");
            if (IsLeader)
            {
                // R1197: Steam wants fewer joins of this PC, or the list is out of date: a room of its own.
                if (MatchFixes.RestAfterLimit && (yardLimited || ++yardMissed >= YardMissedMost))
                {
                    if (yardLimited) StartRest(); else yardMissed = 0;
                    yardCandidates.Clear(); yardTarget = 0; CreateYardRoom(yardLimited ? Resting : "찾은 방에 잇달아 못 들어감");
                    return;
                }
                if (yardCandidates.Count > 0) { JoinYardRoom(yardCandidates.Dequeue()); return; }
                yardTarget = 0; yardNextSearch = now;
                return;
            }
            // R1197: "too many joins" is no fault of that room: the party need not look for another (its leader made one after the
            // other). This PC comes after it once its rest is over.
            if (MatchFixes.RestAfterLimit && yardLimited) { StartRest(); yardTarget = 0; yardRetryAt = joinsRestUntil; return; }
            yardFailed = room; yardTarget = 0; yardRetryAt = now + YardRoom.RetryEvery;
            PublishYardParty();
        }

        string YardIncompatible(ulong room)
        {
            if (Data(room, "kind") != "yard") return "연습장 방이 아님";
            if (Data(room, "protocol") != Protocol || Data(room, "build") != Build || Data(room, "yardv") != YardRoom.Version) return "게임 버전이 다름";
            return null;
        }

        // The leader (or a player alone) fits in the room it has just come into, with the members on their way and the
        // seats others hold. A member comes on the seat its leader holds (Steam refuses it when there is none).
        bool YardFits(ulong room)
        {
            if (!IsLeader) return true;
            var inRoom = Members(room);
            long t = (long)ServerNow();
            int held = 0;
            foreach (ulong id in inRoom) if (id != Self) held += YardRoom.Held(MemberData(room, id, "hold"), inRoom, t);
            int coming = ComingMembers().Count(id => !inRoom.Contains(id));
            return YardRoom.Fits(inRoom.Count, held, coming);
        }

        // The members the leader takes along: every one on a new call (R1009: matching or not - one not free to come lets
        // its held seat lapse); on a move only those in the yard.
        IEnumerable<ulong> ComingMembers() =>
            PartyMembers.Where(id => id != Self && !BotIdentity.IsBot(id) && (yardExpectAll || MemberData(Party, id, "yroom") != ""));

        void HoldFor(bool all)
        {
            yardExpectAll = all;
            yardExpected.Clear();
            foreach (ulong id in ComingMembers()) yardExpected.Add(id);
            yardHoldUntil = yardExpected.Count > 0 ? (long)ServerNow() + (long)YardRoom.HoldSeconds : 0;
        }

        // The seats this leader still holds. A member that has come in is done with: should it go back to the lobby on its
        // own later, its seat is not held for it again.
        string OwnHold()
        {
            if (!IsLeader || Yard == 0 || yardHoldUntil == 0 || (long)ServerNow() >= yardHoldUntil) return "";
            var inRoom = Members(Yard);
            yardExpected.RemoveWhere(id => inRoom.Contains(id));
            return YardRoom.Hold(yardExpected, yardHoldUntil);
        }

        // The room's owner (Steam's) keeps its seats left up to date ("free"): its players and the seats held for those on
        // their way - a search reads it, so a party's seats are not taken by somebody else meanwhile - and how many parties
        // are in it ("groups": a party alone in its yard moves to a yard of several, YardRoom.MoveTo).
        void KeepYardRoom()
        {
            if (Yard == 0 || Owner(Yard) != Self) return;
            var inRoom = Members(Yard);
            long t = (long)ServerNow();
            int held = 0;
            var parties = new HashSet<string>();
            foreach (ulong id in inRoom)
            {
                held += YardRoom.Held(id == Self ? OwnHold() : MemberData(Yard, id, "hold"), inRoom, t);
                string party = id == Self ? (Party != 0 ? PartyMark.ToString(CultureInfo.InvariantCulture) : "") : MemberData(Yard, id, "party");
                parties.Add(party != "" ? party : "#" + id.ToString(CultureInfo.InvariantCulture));
            }
            string free = YardRoom.Free(inRoom.Count, held).ToString(CultureInfo.InvariantCulture);
            if (Data(Yard, "free") != free) Set(Yard, "free", free);
            string groups = parties.Count.ToString(CultureInfo.InvariantCulture);
            if (Data(Yard, "groups") != groups) Set(Yard, "groups", groups);
        }

        // Every member of the yard's room is of this PC's party.
        bool AloneWithParty()
        {
            if (Yard == 0 || Party == 0) return Yard != 0;
            var party = new HashSet<ulong>(PartyMembers);
            return Members(Yard).All(id => id == Self || party.Contains(id));
        }

        // Somebody of the party (not this PC) is in that yard or on the way there.
        bool PartyInYard(ulong room)
        {
            if (room == 0 || Party == 0) return false;
            string name = room.ToString(CultureInfo.InvariantCulture);
            return PartyMembers.Any(id => id != Self && (MemberData(Party, id, "yroom") == name || MemberData(Party, id, "yroom") == "0"));
        }

        List<YardRoom.Person> YardPeople()
        {
            var list = new List<YardRoom.Person>();
            if (Yard == 0) return list;
            bool self = false;
            foreach (ulong id in Members(Yard))
            {
                if (id == 0 || BotIdentity.IsBot(id)) continue;
                if (id == Self) { list.Add(SelfPerson()); self = true; continue; }
                list.Add(new YardRoom.Person
                {
                    Id = id,
                    Ready = MemberData(Yard, id, "ready") == "1",
                    Soon = MemberData(Yard, id, "soon") == "1",
                    Lead = ParseInt(MemberData(Yard, id, "lead")),
                    Fit = ParseInt(MemberData(Yard, id, "fit")),
                    Since = long.TryParse(MemberData(Yard, id, "since"), NumberStyles.None, CultureInfo.InvariantCulture, out long since) ? since : 0,
                    Deaf = YardRoom.ParseIds(MemberData(Yard, id, "deaf")),
                });
            }
            if (!self) list.Add(SelfPerson());
            return list;
        }

        // This PC as it is now (its member data may not have come back from Steam yet).
        YardRoom.Person SelfPerson() => new YardRoom.Person
        {
            Id = Self, Ready = yardScene, Soon = YardSoon, Lead = yardLead, Fit = LocalFitness, Since = yardSince, Deaf = yardDeaf.ToArray(),
        };

        // This PC's member data in the yard's room. The Lead is taken when the yard has come to this PC and given up once
        // it has gone to another.
        void PublishYardMember()
        {
            if (Yard == 0) return;
            if (yardPublishedIn != Yard) { yardPublished.Clear(); yardPublishedIn = Yard; }
            if (!yardScene) yardSince = 0;
            else if (yardSince == 0) yardSince = (long)ServerNow();
            var inRoom = Members(Yard);
            yardDeaf.RemoveWhere(id => !inRoom.Contains(id));
            var people = YardPeople();
            ulong owner = YardRoom.Owner(people);
            if (owner != Self) yardLead = 0;
            else if (yardLead == 0)
            {
                yardLead = YardRoom.NextLead(people);
                YardDiagnose($"이 PC가 연습장의 물리 계산을 맡음({yardLead})");
            }
            PutYard("ready", yardScene ? "1" : "");
            PutYard("since", yardSince > 0 ? yardSince.ToString(CultureInfo.InvariantCulture) : "");
            PutYard("soon", YardSoon ? "1" : "");
            PutYard("lead", yardLead > 0 ? yardLead.ToString(CultureInfo.InvariantCulture) : "");
            PutYard("fit", LocalFitness > 0 ? LocalFitness.ToString(CultureInfo.InvariantCulture) : "");
            PutYard("deaf", YardRoom.Ids(yardDeaf));
            PutYard("nick", localName);
            PutYard("hold", OwnHold());
            // Which party this player is of: the room's owner counts the parties in it ("groups").
            PutYard("party", Party != 0 ? PartyMark.ToString(CultureInfo.InvariantCulture) : "");
        }

        void PutYard(string key, string value)
        {
            if (yardPublished.TryGetValue(key, out string old) && old == value) return;
            yardPublished[key] = value;
            SteamMatchmaking.SetLobbyMemberData(Id(Yard), key, value);
        }

        // The party sees where each member is: "yroom" - the yard's room it is in or on its way into ("0": not got one
        // yet), "" when it is not in the yard; "yfail" - the party's room it could not get into.
        void PublishYardParty()
        {
            if (Party == 0) { yardPartyPublishedIn = 0; return; }
            string room = yardWanted ? (Yard != 0 ? Yard : yardTarget).ToString(CultureInfo.InvariantCulture) : "";
            string fail = yardWanted && yardFailed != 0 ? yardFailed.ToString(CultureInfo.InvariantCulture) : "";
            bool fresh = yardPartyPublishedIn != Party;
            if (fresh || room != yardPartyRoom) SteamMatchmaking.SetLobbyMemberData(Id(Party), "yroom", room);
            if (fresh || fail != yardPartyFail) SteamMatchmaking.SetLobbyMemberData(Id(Party), "yfail", fail);
            yardPartyPublishedIn = Party; yardPartyRoom = room; yardPartyFail = fail;
        }

        // The game closes: out of the yard's room as well.
        void LeaveYardForGood()
        {
            yardWanted = yardVisit = false;
            if (yardPending) { yardGeneration++; yardPending = false; }
            if (Yard != 0) LeaveYardRoom("게임 종료");
        }

        void YardDiagnose(string what)
        {
            string room = Yard == 0 ? (yardTarget != 0 ? $"연습장 방 {yardTarget}(으)로 가는 중" : "연습장 방 없음")
                : $"연습장 방 {Yard} · 인원 {Members(Yard).Count} · 물리 담당 {Who(YardOwner())}";
            string party = Party == 0 ? "" : IsLeader ? " · 파티장" : " · 파티원";
            Debug.Log($"[ChessFight] 연습장: {what} | {room}{party} | t {Time.realtimeSinceStartup:0.0}");
        }
    }
}
