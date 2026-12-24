using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1024 (12-07 build test, the user: "채팅 통합, 친구에게 언제든 채팅 보낼 수 있게 ex. 채팅에서 명령어 등"; Docs/Architecture/UI.md
    // "채팅 명령어"): what the chat box (ChatBox) sends goes through here. The match / room / party lines go on to the session
    // as before (SteamSession.Say); a line on the 친구 channel, "/w 이름 할 말" and "/r 할 말" go as Steam friend messages
    // (SteamFriendChat.Send) from any channel, so a friend can be reached from wherever the chat box is - a match, a room's
    // waiting screen, the practice yard - and what is sent shows in the lobby's 1:1 window too (one conversation, two views).
    // The rules of the commands are Core ChatCommands.
    public sealed class ChatRouter
    {
        readonly NetworkRuntime runtime;

        public ChatRouter(NetworkRuntime owner) { runtime = owner; }

        SteamSession Session => runtime.Session;
        SteamFriendChat Friends => runtime.FriendChat;
        bool FriendsReady => Friends != null && Session != null && Session.Online;

        // The 친구 channel is there whenever Steam friend messages are (with nobody talked to yet, it says how to start).
        public bool CanUse(ChatChannel channel) =>
            channel == ChatChannel.Friend ? FriendsReady : Session != null && Session.CanChat(channel);

        // The friend a line on the 친구 channel goes to, as the screen may show them (streamer mode, R792); "" for none.
        public string Target()
        {
            ulong partner = FriendsReady ? Friends.Book.Partner : 0;
            return partner == 0 ? "" : StreamerMode.Name(partner, Session.RealName(partner), false);
        }

        // "" once the line is on its way (or it was a command that needed nothing sent), otherwise why not.
        public string Say(ChatChannel channel, string typed)
        {
            var command = ChatCommands.Parse(typed);
            switch (command.Kind)
            {
                case ChatCommandKind.Help:
                    foreach (var line in ChatCommands.HelpLines) Notice(Loc.T(line));
                    return "";
                case ChatCommandKind.Unknown:
                    return Loc.F("/{0} 명령어는 없어요. /?를 입력하면 목록을 볼 수 있어요.", command.Word);
                case ChatCommandKind.Reply:
                {
                    ulong friend = FriendsReady ? Friends.Book.LastFrom : 0;
                    if (friend == 0) return Loc.T("답장할 친구가 없어요.");
                    return command.Rest == "" ? Loc.T("보낼 말을 써 주세요.") : ToFriend(friend, command.Rest);
                }
                case ChatCommandKind.Whisper:
                    return Whisper(command.Rest);
            }
            if (channel != ChatChannel.Friend) return Session != null ? Session.Say(channel, command.Rest) : Loc.T("채팅에 연결되지 않았어요.");
            ulong partner = FriendsReady ? Friends.Book.Partner : 0;
            return partner == 0 ? Loc.T("먼저 /w 친구이름 할 말 로 친구에게 말을 걸어 주세요.") : ToFriend(partner, command.Rest);
        }

        string Whisper(string rest)
        {
            if (!FriendsReady) return Loc.T("지금은 친구에게 메시지를 보낼 수 없어요.");
            if (rest == "") return Loc.T("/w 친구이름 할 말 로 써 주세요.");
            // Each friend by the name the friends card shows and by the name they chose in the game, if another.
            var names = new List<KeyValuePair<ulong, string>>();
            foreach (var friend in Session.Friends())
            {
                names.Add(new KeyValuePair<ulong, string>(friend.Id, friend.Name));
                string real = Session.RealName(friend.Id);
                if (!string.IsNullOrEmpty(real) && real != friend.Name) names.Add(new KeyValuePair<ulong, string>(friend.Id, real));
            }
            var many = new List<string>();
            switch (ChatCommands.PickFriend(rest, names, out ulong id, out string line, many))
            {
                case FriendPick.Found: return ToFriend(id, line);
                case FriendPick.NoText: return Loc.T("보낼 말을 써 주세요.");
                case FriendPick.Ambiguous:
                    return Loc.F("이름이 겹쳐요: {0}", string.Join(", ", many.Count > 3 ? many.GetRange(0, 3) : many) + (many.Count > 3 ? " …" : ""));
                default:
                    return Loc.T("그런 이름의 Steam 친구가 없어요.");
            }
        }

        string ToFriend(ulong friend, string text) =>
            FriendsReady ? Friends.Send(friend, text) : Loc.T("지금은 친구에게 메시지를 보낼 수 없어요.");

        // A line only this PC sees (the command list), on the 친구 channel so every tab shows it.
        void Notice(string text) =>
            Session?.Chat.Add(ChatChannel.Friend, 0, "", text, true, true, Time.realtimeSinceStartup);
    }
}
