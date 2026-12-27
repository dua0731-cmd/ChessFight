using System;
using System.Globalization;
using System.Text;
using Steamworks;

namespace SteamLobbyProbe
{
    // The two PCs talk through the chat of one hidden room that nothing is measured on. B asks, A answers under the same number;
    // a question without an answer is asked again, and a question A has answered already gets the same answer once more.
    //
    // A word in the chat goes out at once. What the owner of a room writes about it does not: Steam gathers it for a moment and
    // sends it together (SetLobbyData: "a slight delay before sending the data"). So "changed" can be here before the change is
    // at Steam. A therefore writes the number of every change into this room's data as well, in the same moment and last; it has
    // the same wait and the same way, and when it is here the change is at Steam (News).
    sealed class Talk : IDisposable
    {
        public sealed class Ask
        {
            public int Number, Times; public string Text, Reply;
            public double Due, First = -1, Last = -1, Came = -1;    // by this PC's clock
            public bool Done { get { return Came >= 0; } }
            public double Took { get { return Came - First; } }     // from the first time it was sent to the answer: how far off "now" can be
        }

        const string Mark = "LP1";
        readonly IClock clock; readonly string me; readonly Callback<LobbyChatMsg_t> chat; readonly byte[] buffer = new byte[4096];
        CSteamID room; double heard, said, slowest;
        Ask open; int asked;                    // B
        int answered; string reply;             // A
        public bool In { get; private set; }
        public bool Met;                        // the other side was heard at least once
        // The other side was there then, for certain: at its last word (its goodbye aside), less the longest that a word took to and fro.
        public double LastSure { get { return heard - slowest; } }
        public double Slowest { get { return slowest; } }
        public string Ended;                    // why there is nobody to talk to any more
        public string News = ""; public double NewsAt = -1;     // B: the number of the last change that is at Steam, and when that got here
        public Exception Fault;                 // from inside a callback, where an exception would be swallowed
        public Action<int, string> OnAsk; public Action<string> OnEvent;

        public Talk(IClock clock, string me) { this.clock = clock; this.me = me; chat = Callback<LobbyChatMsg_t>.Create(Heard); }
        public void Dispose() { chat.Dispose(); }

        public void Enter(ulong talkRoom) { room = new CSteamID(talkRoom); In = true; heard = clock.Now; said = double.MinValue; }
        public void Leave() { if (In) SteamMatchmaking.LeaveLobby(room); In = false; }
        public bool Tell(string number) { return SteamMatchmaking.SetLobbyData(room, "num", number); }      // A, after the change itself

        // One question at a time, sent when it is due.
        public Ask Put(string text, double due)
        {
            if (open != null && !open.Done) open = null;            // given up: a late answer to it is not taken for this one's
            return open = new Ask { Number = ++asked, Text = text, Due = due };
        }
        public void Answer(int number, string text) { if (number != answered) return; reply = text; Send("=", number, text); }
        public void Event(string text) { Send("!", 0, text); }
        public void Bye(string why) { if (In) Send("x", 0, why); }

        public void Tick()
        {
            if (!In) return;
            double now = clock.Now;
            // (Whoever is in a room has its data as soon as it arrives. This runs right after SteamAPI.RunCallbacks, many times a second.)
            string news = SteamMatchmaking.GetLobbyData(room, "num");
            if (news != News) { News = news; NewsAt = now; }
            if (open != null && !open.Done && now >= open.Due && (open.Last < 0 || now - open.Last >= Rules.AskAgain))
            {
                bool gone = Send("?", open.Number, open.Text);
                open.Last = gone ? now : now - Rules.AskAgain + 1;  // Steam did not take it: once more in a second
                if (gone) { open.Times++; if (open.First < 0) open.First = now; }
            }
            if (now - said >= Rules.Alive && !Send(".", 0, "")) said = now - Rules.Alive + 1;
            if (Met && now - heard > Rules.OtherSilent && Ended == null)
                Ended = "상대 PC가 1분 동안 말이 없음" + (SteamUser.BLoggedOn() ? "" : "(이 PC의 Steam 연결도 끊긴 상태)");
        }

        bool Send(string kind, int number, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Mark + "|" + me + "|" + kind + "|" + number.ToString(CultureInfo.InvariantCulture) + "|" + text);
            if (!In || !SteamMatchmaking.SendLobbyChatMsg(room, bytes, bytes.Length)) return false;
            said = clock.Now;
            return true;
        }

        void Heard(LobbyChatMsg_t m)
        {
            try
            {
                if (!In || m.m_ulSteamIDLobby != room.m_SteamID) return;
                CSteamID who; EChatEntryType type;
                int length = SteamMatchmaking.GetLobbyChatEntry(room, (int)m.m_iChatID, out who, buffer, buffer.Length, out type);
                if (length <= 0 || type != EChatEntryType.k_EChatEntryTypeChatMsg) return;
                string[] p = Encoding.UTF8.GetString(buffer, 0, length).Split(new[] { '|' }, 5);
                int number;
                if (p.Length < 5 || p[0] != Mark || p[1] == me || !int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out number)) return;
                if (p[2] != "x") heard = clock.Now;
                Met = true;
                switch (p[2])
                {
                    case "?":
                        if (number == answered && reply != null) Send("=", number, reply);
                        else if (number > answered) { answered = number; reply = null; if (OnAsk != null) OnAsk(number, p[4]); }
                        break;
                    case "=":
                        if (open != null && !open.Done && open.Number == number) { open.Reply = p[4]; open.Came = clock.Now; if (open.Times <= 1) slowest = Math.Max(slowest, open.Took); }
                        break;
                    case "!": if (OnEvent != null) OnEvent(p[4]); break;
                    case "x": if (Ended == null) Ended = p[4]; break;
                }
            }
            catch (Exception e) { Fault = e; }
        }
    }
}
