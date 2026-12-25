using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    // R1150 - calling the matching off in the very moment its match starts (the list of 12-22, BUGS_FOUND_R1134 R7: gap R of
    // the load simulation; the user 12-23: "매칭 취소 겹치는 문제도 고쳐 주고" - the cancel is undone and the party goes in).
    //
    // A room matchmaking made starts the instant its last seat fills, and what its host writes reaches the others 0.1 - 0.5 s
    // later. A player who pressed 매칭 취소 in that gap walked out of a room that had started with it: a party's leader alone,
    // the rest playing without it, or its whole party, the match that many short from its first second.
    //
    // So a player in a waiting room it does not host asks the host before it goes (Cancel -> AskToLeave):
    //   the ask       "leave" in the room's chat, as a seat's request is, under a token of its own, again every half second;
    //   the host      while the room waits: it says so in the room ("leaving"), and does not start it while the one who asked
    //                 or any of its party in the same seats is still there, LeaveHold at the longest, once a cancel and LeaveHolds
    //                 times a player until it has not for LeaveHoldsFor (one with no seat is answered and waited for by
    //                 nobody). A host after it reads that from the room and waits as long
    //                 again, and starts nothing for a second: what was asked between the two reached neither. A room that has
    //                 started does not answer;
    //   the one asking  the answer there: it goes, exactly as it always did. The room started first: it stays - the cancel is
    //                 undone and it goes into the match with its party. Neither within LeaveWait (the room is changing hosts, or
    //                 its host is gone): it goes, as it always did.
    // Out at once as before: the host itself (nobody starts the room behind its back), a room a player made, a search with no
    // room yet, and every way out that is no choice - thrown out, Steam gone, the party left, the game closed.
    public sealed partial class SteamSession
    {
        public const float LeaveWait = 2f, LeaveAskEvery = .5f, LeaveHold = 3f, LeaveUndoneShows = 30f;
        // (A start is held up for LeaveHold * LeaveHolds by one player at the longest: a room that can start and waits for nobody starts.)
        public const int LeaveHolds = 3;
        public const float LeaveHoldsFor = 30f;
        public const string LeavingMessage = "매칭을 취소하는 중...",
                            LeaveUndoneMessage = "방금 경기가 시작되어 매칭을 취소하지 못했습니다";

        // ---- The one leaving ----

        string leaveToken = "", leaveWhy = "", leaveStatus;
        ulong leaveRoom;
        bool leaveSeated;
        float leaveUntil, leaveNext, leaveUndoneUntil;

        // A cancel is on its way: the screens say so and take no second one.
        public bool Leaving => leaveToken != "";
        // A cancel was undone a moment ago: the match's loading screen says so.
        public string LeaveUndone => Started && Time.realtimeSinceStartup < leaveUndoneUntil ? Loc.T(LeaveUndoneMessage) : "";

        // The matching screens' 매칭 취소. Pressed once the match has started - before its loading screen is up, on the walk out
        // of the lobby to it - it is too late as well (it used to be taken for leaving the match), and the screens say so.
        public void CancelMatching()
        {
            if (Started) leaveUndoneUntil = Time.realtimeSinceStartup + LeaveUndoneShows;
            else Cancel();
        }

        // A party whose invite was accepted while the cancel was on its way: gone into as it ends (JoinParty). Undone, the
        // player is in a match and the invite stays on its card.
        ulong joinAfterLeaving;

        // The first step of a cancel: true when the room's host is being asked (already or from now on), false when there is
        // nobody to ask and the player goes at once. `status`: the line to show once it has gone (null: the usual one).
        bool AskToLeave(string why, string status)
        {
            if (Leaving) return true;
            if (!Online || Match == 0 || Started || IsHost || privateRoom || rejoining || !SteamUser.BLoggedOn() || Data(Match, "phase") == "closed") return false;
            float now = Time.realtimeSinceStartup;
            leaveToken = Guid.NewGuid().ToString("N").Substring(0, 8);
            leaveRoom = Match; leaveSeated = seenRoster;
            leaveWhy = why; leaveStatus = status;
            leaveUntil = now + LeaveWait; leaveNext = 0;
            Diagnose("매칭 취소를 물리 담당 PC에 물음(" + why + ")");
            Status = Loc.T(LeavingMessage);
            StepLeaving(now);
            return true;
        }

        // Every poll while a cancel is on its way, before the party and the room are read.
        void StepLeaving(float now)
        {
            if (!Leaving) return;
            if (Match != leaveRoom)
            {
                // Out of that room some other way meanwhile (it closed, the seats were given up, the leader went on). A leader
                // that is searching again still means to stop, and so does a member that had no seat yet (its cancel calls the
                // party's search off); a member that had one is out of the room it wanted to leave, and goes with its party.
                if (IsLeader ? Searching : !leaveSeated && Party != 0 && Route(Party) != "idle") FinishLeaving();
                else
                {
                    ulong join = joinAfterLeaving;
                    ForgetLeaving();
                    JoinAfterLeaving(join);
                }
                return;
            }
            string phase = Data(Match, "phase");
            if (Started || phase == "playing")
            {
                var starters = StartersOf();
                if (Started || Starters.SeatOf(starters, Self, out _)) { UndoLeaving(now); return; }
                if (starters.Count > 0) { FinishLeaving(); return; }   // it started without this player: nothing to go into
            }
            else if (IsHost || phase == "closed" || LeaveAnswered()) { FinishLeaving(); return; }
            if (now >= leaveUntil) { Diagnose("매칭 취소의 답이 없어 그대로 나감"); FinishLeaving(); return; }
            if (now < leaveNext) return;
            leaveNext = now + LeaveAskEvery;
            SendRequest(new Request { kind = "leave", ticket = leaveToken, party = PartyMark, members = IsLeader && Searching && queuedHumans != null ? queuedHumans : new[] { Self } });
        }

        void ForgetLeaving() { leaveToken = leaveWhy = ""; leaveStatus = null; leaveRoom = joinAfterLeaving = 0; }

        void FinishLeaving()
        {
            string why = leaveWhy, status = leaveStatus;
            ulong join = joinAfterLeaving;
            ForgetLeaving();
            Quit(why);
            if (status != null) Status = status;
            JoinAfterLeaving(join);
        }

        void JoinAfterLeaving(ulong lobby)
        {
            if (lobby == 0) return;
            if (!Busy) AcceptInvite(lobby);
            else JoinParty(lobby);   // (a member whose party matches on without it: refused with the reason, as ever, the invite still on its card)
        }

        void UndoLeaving(float now)
        {
            ForgetLeaving();
            leaveUndoneUntil = now + LeaveUndoneShows;
            Diagnose("매칭 취소를 무름: 그사이 경기가 시작되어 파티와 함께 들어감");
        }

        bool LeaveAnswered()
        {
            foreach (var l in DecodeLeavers(Data(Match, "leaving"))) if (l.Id == Self && l.Token == leaveToken) return true;
            return false;
        }

        // ---- The host ----

        // Who asked to go: under which token, who goes with it, and until when the start waits for them (Held: it does, once).
        sealed class Leaver { public ulong Id; public string Token; public ulong[] With; public float Until; public bool Held; }
        readonly List<Leaver> leavers = new List<Leaver>();
        // How often this room's start has waited for each of them of late, and when last. A modified game may ask, or come and go, as
        // often as it likes; somebody who calls off again and again in the one room there is has all of them back after a while.
        readonly Dictionary<ulong, (int Times, float Last)> leaveHolds = new Dictionary<ulong, (int, float)>();
        // A host that has just taken the room over starts nothing until those who asked its predecessor have asked it too.
        float leaversHeardFrom;

        // (Only a host that owns the room and has its books hears a request: OnChat.)
        void HearLeaving(ulong sender, Request request, float now)
        {
            if (Started || privateRoom || !PlainToken(request.ticket)) return;
            var l = leavers.Find(x => x.Id == sender);
            if (l == null) leavers.Add(l = new Leaver { Id = sender, With = new[] { sender }, Until = now });
            // A token is one cancel's, and who calls off goes: under another one it has been out and come back. The host need not have
            // seen it gone (its own PC stood still, or one of the party was slow to follow: KeepLeavers) - it waited for nobody then.
            if (l.Token != request.ticket) { l.Token = request.ticket; l.Held = false; }
            // (A party that has not all come in yet: the room cannot start with it, and its seats stay taken for the rest of their 25
            // seconds, as when its leader went at once. Let go here, a modified game could take seats for nobody and let them go for
            // ever, without the minute its sender waits out: TeamReservations.Cooldown.)
            var group = reservations.Find(sender);
            int held = leaveHolds.TryGetValue(sender, out var waited) && now - waited.Last < LeaveHoldsFor ? waited.Times : 0;
            if (group != null && !l.Held && held < LeaveHolds)
            {
                // Those of the ones it names that sit in its own seats' group: its party, or itself alone.
                var with = new List<ulong> { sender };
                if (request.members != null)
                    foreach (ulong id in group.Members)
                        if (id != sender && !BotIdentity.IsBot(id) && Array.IndexOf(request.members, id) >= 0) with.Add(id);
                l.With = with.ToArray();
                l.Until = now + LeaveHold;
                l.Held = true;
                leaveHolds[sender] = (held + 1, now);
                Diagnose($"매칭 취소를 받음: {Who(sender)} 님" + (with.Count > 1 ? $" 파티 {with.Count}명" : "") + "이 나갈 때까지 시작을 미룸");
            }
            PublishLeavers();   // (asked again: answered again, and waited for no longer than the first time)
        }

        // The start waits for them (HostCanStart), and the host does not change under them (ElectWaiting).
        bool HoldingLeavers
        {
            get
            {
                float now = Time.realtimeSinceStartup;
                if (!privateRoom && now < leaversHeardFrom) return true;
                if (leavers.Count == 0) return false;
                HashSet<ulong> here = null;
                foreach (var l in leavers)
                {
                    if (now >= l.Until) continue;
                    if (here == null) here = Members(Match);
                    if (l.With.Any(here.Contains)) return true;
                }
                return false;
            }
        }

        // Every poll of a waiting room's host: those who have gone are taken off, and those waited for long enough, a second later (one
        // who is still here then has come back, or was never going).
        void KeepLeavers()
        {
            if (leavers.Count == 0) return;
            var here = Members(Match);
            float now = Time.realtimeSinceStartup;
            leavers.RemoveAll(l => now >= l.Until + 1 || !l.With.Any(here.Contains));
            PublishLeavers();
        }

        // A host that has just taken the waiting room over (its books read) goes on with what the last one promised, and hears
        // first who asked while the room changed hands: an ask reached neither of the two then, and the new host started the
        // room in the same poll, with a player among its starters who was walking out of it.
        void AdoptLeavers(float now)
        {
            leavers.Clear();
            leaversHeardFrom = now + LeaveAskEvery * 2;
            var here = Members(Match);
            foreach (var l in DecodeLeavers(Data(Match, "leaving")))
                if (l.With.Any(here.Contains))
                {
                    l.Held = reservations.Find(l.Id) != null;
                    l.Until = l.Held ? now + LeaveHold : now;
                    if (l.Held) leaveHolds[l.Id] = (1, now);
                    leavers.Add(l);
                }
            PublishLeavers();
        }

        void PublishLeavers() => SetChanged("leaving", EncodeLeavers(leavers));

        static string EncodeLeavers(List<Leaver> list) =>
            string.Join(",", list.Select(l => l.Id.ToString(CultureInfo.InvariantCulture) + ":" + l.Token + ":" +
                                              string.Join(".", l.With.Select(id => id.ToString(CultureInfo.InvariantCulture)))));

        static List<Leaver> DecodeLeavers(string text)
        {
            var list = new List<Leaver>();
            if (string.IsNullOrEmpty(text) || text.Length > 4096) return list;
            foreach (string entry in text.Split(','))
            {
                var p = entry.Split(':');
                if (p.Length != 3 || !PlainToken(p[1]) || !ulong.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) || id == 0) continue;
                var with = new List<ulong>();
                foreach (string m in p[2].Split('.'))
                    if (ulong.TryParse(m, NumberStyles.None, CultureInfo.InvariantCulture, out ulong who) && who != 0) with.Add(who);
                if (with.Count > 0) list.Add(new Leaver { Id = id, Token = p[1], With = with.ToArray() });
            }
            return list;
        }

        static bool PlainToken(string token) =>
            !string.IsNullOrEmpty(token) && token.Length <= 16 && token.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));
    }
}
