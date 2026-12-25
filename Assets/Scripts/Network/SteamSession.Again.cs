using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    // R1048 - a room a player made (방 생성) goes on after its match (the user 12-09: "커스텀 매치 끝나고 게임 재시작 시 그 인원
    // 그대로 다시 커스텀 맵 화면으로 돌아오는거"). Until now every PC left the room when its result was over and stood in the
    // lobby with its own party; the people had to make a room and pass its number round again.
    //
    // Now the same Steam room opens again, under the same number, with the same seats, spectators, manager, rules, size
    // and test bots:
    //   Going back: a player done with the result (the result's 로비로 or its countdown, Sword Fight's end card, the menu
    //   after the result) goes back to the room's screen instead of out of the room (Cancel -> BackToRoom). It stays in the
    //   Steam room the whole time. Its own match state goes (Started), and the lobby shows the room (NetworkRuntime,
    //   BackInRoom).
    //   The room opens again: once the PC that runs the room (its host, the room's owner) is back itself. It writes the
    //   room a waiting room again (phase "waiting", the match's own keys emptied, host record numbered on), raises the
    //   room's round ("round"), and reads its seats from the record the waiting room kept ("resv", LoadReservations): a
    //   player who closed the game meanwhile has given up the seat. Every other PC sees the new round and starts afresh
    //   in the waiting room (EnterRound) - those still on their result as well, which stay there until they go back.
    //   A player back before that waits on the room's screen ("결과를 보는 중"), and does not go into the finished match
    //   again (HeldOut).
    //   The start: every player and spectator in the room must be back on its screen (member data "back" = the round),
    //   so nobody is left on a result screen when the next match loads. The screen shows who is not yet.
    // Public rooms (random matching) are left as before: their match ends and everyone goes back to the lobby.
    public sealed partial class SteamSession
    {
        // How many times the room has been opened again (room data "round"; none: 0).
        // R1183: only of a room a player made - random matchmaking's never opens again, and its host raising the number sent
        // everyone through EnterRound in the middle of the match.
        public int RoomRound => Match == 0 || !privateRoom ? 0 : ParseInt(Data(Match, "round"));
        // The room and round of the last match this PC played (or watched), and whether it has gone back to the room's
        // screen since.
        ulong playedIn;
        int playedRound = -1;
        bool wentBack;
        // The round this PC last saw of its room (EnterRound when it moves on).
        ulong roundRoom;
        int seenRound;
        // What this PC last wrote as its "back".
        ulong backRoom;
        string publishedBack;

        // This PC has gone back to the room's screen, and the room is not open again yet: it waits there and does not go
        // into the finished match again.
        bool HeldOut => Match != 0 && wentBack && playedIn == Match && RoomRound == playedRound;
        // This PC played the room's last match and is still on its result (the room may be open again meanwhile).
        public bool AwayInResult => Match != 0 && playedIn == Match && !wentBack && !Started && RoomRound != playedRound;
        // For the runtime: the match is over for this PC and it is on its room's screen (load the lobby).
        public bool BackInRoom => Match != 0 && wentBack && playedIn == Match && !Started;
        // A player in the room that is back on its screen (bots always are); in a room never opened again, everyone.
        public bool InRoomNow(ulong id)
        {
            int round = RoomRound;
            if (round == 0 || BotIdentity.IsBot(id)) return true;
            if (id == Self) return !AwayInResult && !HeldOut;
            return MemberData(Match, id, "back") == round.ToString(CultureInfo.InvariantCulture);
        }
        // How many players and spectators in the room are still on their result.
        public int AwayCount => Match == 0 || RoomRound == 0 ? 0
            : Members(Match).Count(id => (Roster.ContainsKey(id) || Spectators.Contains(id)) && !InRoomNow(id));
        // The room has been played in and its host is not back yet: the room's screen says so.
        public bool RoomReopening => HeldOut;
        bool EveryoneBack => AwayCount == 0;

        // Leaving now goes back to the room's screen: a room a player made whose match this PC played or watched to its
        // result.
        bool GoesBackToRoom =>
            Match != 0 && privateRoom && (Roster.ContainsKey(Self) || IsSpectator(Self)) &&
            ((Started && (MatchEnded || resultSeen == Match)) || AwayInResult);

        // Out of the room for good, from wherever this PC is in it (not back to its screen).
        public void LeaveRoom() => Quit("방을 나감");

        void BackToRoom(string why)
        {
            Diagnose($"경기가 끝나 방 화면으로 돌아감({why})");
            ForgetJoinRefusal();   // R1150
            // R1134: the round this PC last saw, not the one the room says now: when its host had opened the room again since
            // this PC's last poll, it took the new round for the one it had played, waited on the room's screen for a room that
            // was open already, and nobody could start. And the result is seen of the match it leaves only: one going back
            // after the room had opened (AwayInResult) marked the next match, under the same number, as over from its start -
            // a new host then ended it, and a player who fell out of it was not offered the way back.
            if (Started) { playedIn = Match; playedRound = roundRoom == Match ? seenRound : RoomRound; SawResult(); }
            wentBack = true;
            Started = false;
            hostSilence = 0;
            loadPercent = 0; publishedLoad = -1; readySince = -1;
            Status = Loc.T("방으로 돌아왔습니다.");
            nextPoll = 0;
            PublishPlaying();
            SessionChanged?.Invoke();
        }

        // Once per poll of the room (PollMatch): the round it is in, and what this PC tells the room of itself.
        void FollowRound()
        {
            int round = RoomRound;
            if (roundRoom != Match) { roundRoom = Match; seenRound = round; }
            else if (round != seenRound) EnterRound(round);
            if (Started && (playedIn != Match || playedRound != round)) { playedIn = Match; playedRound = round; wentBack = false; }
            PublishBack(round);
        }

        void PublishBack(int round)
        {
            if (round == 0 || Started) return;
            string value = AwayInResult || HeldOut ? "" : round.ToString(CultureInfo.InvariantCulture);
            if (backRoom == Match && publishedBack == value) return;
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "back", value);
            backRoom = Match; publishedBack = value;
        }

        // This PC starts afresh in the room opened again: the host on record, the waiting room's host numbers, nothing of
        // the last match - no loading, no pick, no host claims (the next match numbers its hosts from 1 again, and an old
        // claim of 2 would outrank its record).
        void EnterRound(int round)
        {
            seenRound = round;
            ulong host = ParseId(Data(Match, "host"));
            ResetHostState();
            Host = host; wepoch = Math.Max(1, ParseInt(Data(Match, "wepoch")));
            if (!wentBack && playedIn == Match) Started = false;
            resultSeen = 0; rankedFor = 0; ownPick = ""; ownPickMatch = 0;
            loadPercent = 0; publishedLoad = -1; readySince = -1;
            stalledIn = 0;   // (R1149: every match weighs the machines anew)
            chatMatchLive = false;
            foreach (string key in MatchMemberKeys) SteamMatchmaking.SetLobbyMemberData(Id(Match), key, "");
            // R1134: the record may name this PC the host already: the one that opened the room has left it again before this PC
            // looked (its lobby loading, its window held). It takes the role as one that is handed it does (ChangeWaitingHost);
            // without that it had no seats in its books and closed the room under everybody, or, with the room still another's,
            // never answered for it, and nobody could start or come in any more.
            if (Host == Self)
            {
                ReadRoster();
                adoptReservations = true;
                ownWClaim = wepoch;
                SteamMatchmaking.SetLobbyMemberData(Id(Match), "wclaim", ownWClaim.ToString(CultureInfo.InvariantCulture));
            }
            Diagnose($"방이 다시 열림({round}번째): 같은 사람들로 다음 경기를 기다림");
            SessionChanged?.Invoke();
        }
        // What a PC writes of itself in a match (load, pick, the running match's host claims) and in the waiting room
        // before it (its host claims there, older than the room's new number).
        static readonly string[] MatchMemberKeys = { "load", "pick", "claim", "past", "quiet", "wclaim", "wpast", "wquiet" };

        // PollMatch, while this PC is back on the room's screen and the room is not open again: the room's host opens it
        // (once the room is its own: only the owner writes it); anyone else shows who is there and waits.
        void WaitToReopen()
        {
            if (IsHost && Owner(Match) == Self) { ReopenRoom(); return; }
            ReadRoster();
            Status = Loc.T("다른 플레이어가 결과를 보는 중이에요. 곧 방이 다시 열려요.");
        }

        // The room's host, back on the room's screen and owning the room: the room becomes a waiting room again.
        void ReopenRoom()
        {
            int round = RoomRound + 1;
            int number = Math.Max(Math.Max(1, wepoch), ParseInt(Data(Match, "wepoch"))) + 1;
            foreach (string key in MatchRoomKeys) SetChanged(key, "");
            Set(Match, "host", Self.ToString(CultureInfo.InvariantCulture));
            Set(Match, "wepoch", number.ToString(CultureInfo.InvariantCulture));
            Set(Match, "round", round.ToString(CultureInfo.InvariantCulture));
            Set(Match, "phase", "waiting");
            SteamMatchmaking.SetLobbyJoinable(Id(Match), true);
            EnterRound(round);
            Host = Self; wepoch = number;
            // The seats come from the waiting room's record (the next poll): a host that took the match over never had them.
            adoptReservations = true;
            Diagnose($"방 생성 방을 다시 엶({round}번째): 물리 담당 {Who(Self)}");
        }
        // What a started match wrote to the room (StartNow, PublishSeats, the shared start, the end and the beat).
        // R1052: and the spectators it started with ("watchers").
        static readonly string[] MatchRoomKeys = { "ended", "seats", "starters", "watchers", "begun", "go", "beat", "successors", "free0", "free1" };
    }
}
