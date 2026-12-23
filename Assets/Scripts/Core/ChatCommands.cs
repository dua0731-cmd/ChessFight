using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // R1024 (12-07 build test, the user: "채팅 통합, 친구에게 언제든 채팅 보낼 수 있게 ex. 채팅에서 명령어 등"; Docs/Architecture/UI.md
    // "채팅 명령어"): what a line typed in the chat box asks for when it starts with "/". Pure, so the tests can pin it; the
    // runtime (Bootstrap/ChatRouter) carries it out with the Steam friend chat.
    //
    //   /w 이름 할 말     a Steam friend, by the start of their name (also /귓, /귓속말, /whisper, /msg, /ㅈ - w with the
    //                      Korean keyboard on)
    //   /r 할 말          the friend who last wrote to this player (also /답, /답장, /reply, /ㄱ)
    //   /? or /도움       the list of commands (also /help, /명령어, /h)
    //   //할 말           a line that starts with "/" itself, sent as it is
    public enum ChatCommandKind { None, Whisper, Reply, Help, Unknown }

    public struct ChatCommand
    {
        public ChatCommandKind Kind;
        // The command word as typed, without the "/" (for "모르는 명령어").
        public string Word;
        // Whisper: everything after the word (a name, then the line). Reply: the line. None: the line to send.
        public string Rest;
    }

    public enum FriendPick { Found, NoText, NotFound, Ambiguous }

    public static class ChatCommands
    {
        static readonly string[] WhisperWords = { "w", "귓", "귓속말", "whisper", "msg", "tell", "ㅈ" };
        static readonly string[] ReplyWords = { "r", "답", "답장", "reply", "ㄱ" };
        static readonly string[] HelpWords = { "?", "h", "help", "도움", "도움말", "명령어" };

        // The help notice, one line per command (Strings.txt has each).
        public static readonly string[] HelpLines =
        {
            "/w 친구이름 할 말: 친구에게 귓속말을 보냅니다 (Steam 친구 메시지)",
            "/r 할 말: 마지막으로 말을 건 친구에게 답장합니다",
            "Tab으로 '친구' 채널을 고르면 최근 대화한 친구에게 이어서 말합니다",
        };

        public static ChatCommand Parse(string typed)
        {
            string text = (typed ?? "").Trim();
            if (text.Length == 0 || text[0] != '/') return new ChatCommand { Kind = ChatCommandKind.None, Rest = text };
            // "//..." sends the line with one "/" less.
            if (text.Length > 1 && text[1] == '/') return new ChatCommand { Kind = ChatCommandKind.None, Rest = text.Substring(1) };
            int space = 1;
            while (space < text.Length && !char.IsWhiteSpace(text[space])) space++;
            string word = text.Substring(1, space - 1);
            string rest = space < text.Length ? text.Substring(space).Trim() : "";
            string key = word.ToLowerInvariant();
            var kind = Array.IndexOf(WhisperWords, key) >= 0 ? ChatCommandKind.Whisper
                     : Array.IndexOf(ReplyWords, key) >= 0 ? ChatCommandKind.Reply
                     : Array.IndexOf(HelpWords, key) >= 0 ? ChatCommandKind.Help
                     : ChatCommandKind.Unknown;
            return new ChatCommand { Kind = kind, Word = word, Rest = rest };
        }

        // Which friend "/w" names, and the line after the name. Names may hold spaces, so the longest friend name the
        // text starts with wins ("Pawn King hi" → "Pawn King"); a name in quotes is taken whole. Failing that, the first
        // word may be the start of one friend's name ("/w 캐슬 ㄱㄱ" → 캐슬링). Case is ignored. `names` gets the
        // friends that matched when it is Ambiguous.
        public static FriendPick PickFriend(string rest, IEnumerable<KeyValuePair<ulong, string>> friends,
                                            out ulong friend, out string line, List<string> names = null)
        {
            friend = 0; line = "";
            rest = (rest ?? "").Trim();
            if (rest.Length == 0) return FriendPick.NotFound;
            // A friend may come more than once (their Steam name and the name they chose in the game).
            var list = new List<KeyValuePair<ulong, string>>();
            foreach (var f in friends)
                if (f.Key != 0 && !string.IsNullOrWhiteSpace(f.Value)) list.Add(new KeyValuePair<ulong, string>(f.Key, f.Value.Trim()));

            string wanted = null, after = null;
            if (rest[0] == '"')
            {
                int close = rest.IndexOf('"', 1);
                if (close > 1) { wanted = rest.Substring(1, close - 1).Trim(); after = rest.Substring(close + 1).Trim(); }
            }
            if (wanted != null)
            {
                foreach (var f in list)
                    if (string.Equals(f.Value, wanted, StringComparison.OrdinalIgnoreCase)) { friend = f.Key; line = after; break; }
                if (friend == 0)
                {
                    var starts = OnePerFriend(list.FindAll(f => f.Value.StartsWith(wanted, StringComparison.OrdinalIgnoreCase)));
                    if (starts.Count == 1) { friend = starts[0].Key; line = after; }
                    else if (starts.Count > 1) return Many(starts, names);
                }
            }
            else
            {
                int best = -1;
                foreach (var f in list)
                {
                    string name = f.Value;
                    if (name.Length <= best || !rest.StartsWith(name, StringComparison.OrdinalIgnoreCase)) continue;
                    if (rest.Length > name.Length && !char.IsWhiteSpace(rest[name.Length])) continue;
                    best = name.Length; friend = f.Key; line = rest.Substring(name.Length).Trim();
                }
                if (friend == 0)
                {
                    int space = 0;
                    while (space < rest.Length && !char.IsWhiteSpace(rest[space])) space++;
                    string first = rest.Substring(0, space);
                    var starts = OnePerFriend(list.FindAll(f => f.Value.StartsWith(first, StringComparison.OrdinalIgnoreCase)));
                    if (starts.Count == 1) { friend = starts[0].Key; line = rest.Substring(space).Trim(); }
                    else if (starts.Count > 1) return Many(starts, names);
                }
            }
            if (friend == 0) return FriendPick.NotFound;
            return line.Length == 0 ? FriendPick.NoText : FriendPick.Found;
        }

        static List<KeyValuePair<ulong, string>> OnePerFriend(List<KeyValuePair<ulong, string>> found)
        {
            var seen = new HashSet<ulong>();
            return found.FindAll(f => seen.Add(f.Key));
        }

        static FriendPick Many(List<KeyValuePair<ulong, string>> starts, List<string> names)
        {
            if (names != null) foreach (var f in starts) names.Add(f.Value);
            return FriendPick.Ambiguous;
        }
    }
}
