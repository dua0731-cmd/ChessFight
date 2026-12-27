using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Steamworks;

namespace SteamLobbyProbe
{
    // One PC's part of the run. Tick() is called right after SteamAPI.RunCallbacks(), many times a second; once Finished, Text and
    // Csv hold the results and every room has been left.
    abstract class Side
    {
        protected readonly IClock clock; readonly IScreen screen;
        protected readonly Raw raw; protected readonly Requests requests; protected readonly Talk talk; protected readonly string head;
        Script script; double lastTick;
        protected int stalls;                   // how often this program itself stood still for a moment (a turn measured then does not count)
        protected double start = -1;            // when the two PCs heard each other
        public bool Finished { get; private set; }
        public string Ending { get; private set; }      // why it ended early; null: went through
        public string Text { get; protected set; }
        public string Csv { get { return raw.ToString(); } }

        protected Side(IClock clock, IScreen screen, string me, string head)
        {
            this.clock = clock; this.screen = screen; this.head = head;
            raw = new Raw(clock); requests = new Requests(clock, raw); talk = new Talk(clock, me);
            lastTick = clock.Now; Text = "";
        }

        protected abstract IEnumerator Steps();
        protected abstract void Close(string ending);       // leaves every room, writes Text

        protected void Say(string line) { screen.Say(line == "" ? "" : Rules.Clock(start < 0 ? 0 : clock.Now - start) + "  " + line); }
        protected string Length { get { double s = start < 0 ? 0 : clock.Now - start; return (int)(s / 60) + "분 " + (int)(s % 60) + "초"; } }

        public void Tick()
        {
            if (Finished) return;
            double now = clock.Now;
            if (now - lastTick > Rules.Stall) { stalls++; raw.Note("이 프로그램이 멈춰 있었음", Rules.S2(now - lastTick) + "초"); }
            lastTick = now;
            try
            {
                talk.Tick();
                if (talk.Fault != null) { End(Broken(talk.Fault)); return; }
                if (talk.Ended != null) { End(talk.Ended == "ok" ? null : talk.Ended); return; }
                if (script == null) script = new Script(Steps());
                script.Step();
                if (script.Done) End(null);
            }
            catch (StopRun stop) { End(stop.Message); }
            catch (Exception e) { End(Broken(e)); }
        }
        public void Stop(string why) { if (!Finished) End(why); }

        void End(string why)
        {
            Finished = true; Ending = why;
            try { Close(why); } catch (Exception e) { Text += "\r\n" + Broken(e); }
            requests.Close(); talk.Dispose();
        }
        // No message of the exception and no path: those can hold the name of the Windows account.
        static string Broken(Exception e)
        {
            var frame = new StackTrace(e).GetFrame(0); var method = frame == null ? null : frame.GetMethod();
            return "프로그램 안의 오류: " + e.GetType().Name + (method == null ? "" : " (" + (method.DeclaringType == null ? "" : method.DeclaringType.Name + ".") + method.Name + ")");
        }
    }

    // A: opens the rooms that are measured, and changes them when B says so. Everything is done and answered in the moment the
    // word arrives; only opening a room takes a while.
    sealed class Opener : Side
    {
        public readonly string Code; readonly string run;
        // 0: the public room for two that is made full and shut. 1 and 2: a public and a hidden room with different part numbers.
        // With the talk room that is what one account may stand in: one regular lobby and two invisible ones (isteammatchmaking.h).
        readonly ulong[] rooms = new ulong[3];
        static readonly string[] Names = { "재는 방", "공개 방(번호 0)", "보이지 않는 방(번호 1)" };
        ulong talkRoom; double madeTalk, whole = -1, guestAt = -1, guestTold; int waiting; string order, opened; string[] pieces; string received;     // guestAt: a stranger walked into the measured room; opened: the number that one was opened with
        readonly Callback<LobbyChatUpdate_t> comings;

        public Opener(IClock clock, IScreen screen, string code, string run, string head) : base(clock, screen, "A", head)
        {
            Code = code; this.run = run;
            talk.OnAsk = Asked;
            comings = Callback<LobbyChatUpdate_t>.Create(Came);
        }

        protected override IEnumerator Steps()
        {
            Say("두 PC가 이야기할 방을 여는 중입니다.");
            // For four, not two: 480 is everybody's test app, and a stranger's program may walk in before B does.
            var made = new Done(); yield return requests.Make(ELobbyType.k_ELobbyTypeInvisible, 4, made);
            talkRoom = made.Room; madeTalk = made.Took;
            talk.Enter(talkRoom);
            if (!(Set(talkRoom, "protocol", Rules.Protocol) & Set(talkRoom, "kind", Rules.TalkKind) & Set(talkRoom, "code", Code))) throw new StopRun("Steam이 방 정보를 받지 않음");
            Say("준비됐습니다. 다른 PC에서 이 프로그램을 켜고 2를 누른 뒤 이 암호를 치세요.");
            Say("");
            Say("        암호  " + Code);
            Say("");
            double opened = clock.Now, said = clock.Now;
            while (!talk.Met)
            {
                if (clock.Now - opened > Rules.WaitForB) throw new StopRun("30분 동안 B가 오지 않음");
                if (clock.Now - said > 60) { said = clock.Now; Say("B를 기다리는 중입니다. 암호 " + Code); }
                yield return null;
            }
            start = clock.Now;
            Say("B가 왔습니다. 이제 저절로 됩니다. 끝날 때까지 두 PC를 그대로 두세요(보통 4 ~ 10분, 길어도 20분).");
            while (true)
            {
                if (order != null)
                {
                    int number = waiting; string[] words = order.Split(' '); order = null;
                    yield return new Guarded(Open(number, words), why => { Say("방을 열지 못했습니다: " + why); talk.Answer(number, "no " + why); });
                }
                if (guestAt >= 0 && clock.Now - guestTold >= Rules.GuestAgain) Guest();
                if (whole >= 0 && clock.Now - whole > Rules.AskAgain) yield break;      // all of it is here, only B's goodbye got lost
                if (clock.Now - start > Rules.WholeRun + 60) throw new StopRun("20분이 지났는데 B가 끝났다고 하지 않음");
                yield return null;
            }
        }

        void Asked(int number, string text)
        {
            string[] w = text.Split(new[] { ' ' }, 4);
            switch (w[0])
            {
                case "hello": talk.Answer(number, "hello " + Rules.Version + " " + run + " " + madeTalk.ToString("0.000", CultureInfo.InvariantCulture)); break;
                case "open": waiting = number; order = text; break;                     // Steps does it
                case "limit": Change(number, w, room => SteamMatchmaking.SetLobbyMemberLimit(room, Int(w[2])), w[2] == "1" ? "정원을 1로(꽉 참)" : w[2] == "3" ? "정원을 3으로" : "정원을 " + w[2] + "로"); break;
                case "door": Change(number, w, room => SteamMatchmaking.SetLobbyJoinable(room, w[2] == "1"), w[2] == "1" ? "문을 엶" : "문을 닫음"); break;
                // As the game does when a match starts: "open" goes to 0 in the room's data, then the door shuts (SteamSession.PublishSeats).
                case "begin": Change(number, w, room => SteamMatchmaking.SetLobbyData(room, "open", w[2]) & SteamMatchmaking.SetLobbyJoinable(room, w[2] == "1"), w[2] == "1" ? "경기 전으로 되돌림" : "경기를 시작한 것처럼 바꿈"); break;
                case "close": foreach (char slot in w[1]) Drop(slot - '0'); talk.Answer(number, "ok"); break;
                case "out": case "there": talk.Answer(number, "ok"); break;             // B steps out of the talk room and comes back, to time it; or only wants to know that A is there
                case "text": case "last":                                               // B's results: so far, or all of them
                    int i = Int(w[1]), n = Int(w[2]);
                    if (i == 1) pieces = new string[n];
                    if (pieces != null && pieces.Length == n)
                    {
                        pieces[i - 1] = w[3];
                        if (i == n && Array.IndexOf(pieces, null) < 0) { received = string.Concat(pieces); if (w[0] == "last") whole = clock.Now; }
                    }
                    talk.Answer(number, "ok");
                    break;
                default: talk.Answer(number, "no 모르는 말"); break;
            }
        }
        static int Int(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }

        // The room changes, its number goes up with it, and B hears of it: at once that it was done, and by the talk room's own data
        // when Steam has it (Talk). That number is written last, so it is never there before the change.
        void Change(int number, string[] w, Func<CSteamID, bool> change, string what)
        {
            int slot = Int(w[1]);
            if (rooms[slot] == 0) { talk.Answer(number, "no 그 방이 열려 있지 않음"); return; }
            var room = new CSteamID(rooms[slot]);
            bool done = change(room); done &= SteamMatchmaking.SetLobbyData(room, "num", w[3]); done &= talk.Tell(w[3]);
            talk.Answer(number, done ? "ok " + SteamMatchmaking.GetNumLobbyMembers(room) : "no Steam이 받지 않음(방의 주인이 아니거나 연결이 끊김)");
            raw.Item = Names[slot]; raw.Row(what, -1, -1, "", "", "", "", w[3], done ? "" : "Steam이 받지 않음");
            Say(Names[slot] + ": " + what);
        }

        // open <room> <part> <number> <mode>
        IEnumerator Open(int number, string[] w)
        {
            int slot = Int(w[1]); bool hidden = slot == 2;
            Drop(slot); if (!hidden) { Drop(0); Drop(1); }
            raw.Item = Names[slot];
            var made = new Done(); yield return requests.Make(hidden ? ELobbyType.k_ELobbyTypeInvisible : ELobbyType.k_ELobbyTypePublic, slot == 0 ? 2 : 12, made);
            ulong room = rooms[slot] = made.Room;
            bool done = Set(room, "protocol", Rules.Protocol) & Set(room, "build", Rules.Build) & Set(room, "kind", Rules.RoomKind) & Set(room, "open", "1") & Set(room, "private", "0") &
                Set(room, "mode", w[4]) & Set(room, "size", "5") & Set(room, "part", w[2]) & Set(room, "num", w[3]) & talk.Tell(w[3]);
            if (!done) throw new SkipItem("Steam이 방 정보를 받지 않음");
            if (slot == 0) opened = w[3];
            talk.Answer(number, "ok " + room.ToString(CultureInfo.InvariantCulture) + " " + made.Took.ToString("0.000", CultureInfo.InvariantCulture) + " " + requests.RoomsLost);
            Say(Names[slot] + ": 열음(" + Rules.S2(made.Took) + "초)");
            if (SteamMatchmaking.GetNumLobbyMembers(new CSteamID(room)) > 1) Strange(slot);        // he was quicker than Steam's answer to this PC
        }
        static bool Set(ulong room, string key, string value) { return SteamMatchmaking.SetLobbyData(new CSteamID(room), key, value); }
        void Drop(int slot) { if (rooms[slot] != 0) SteamMatchmaking.LeaveLobby(new CSteamID(rooms[slot])); rooms[slot] = 0; if (slot == 0) guestAt = -1; }

        // A stranger in a measured room (480 is everybody's test app, and some programs walk into any room they find).
        void Came(LobbyChatUpdate_t c)
        {
            if (Finished || (c.m_rgfChatMemberStateChange & (uint)EChatMemberStateChange.k_EChatMemberStateChangeEntered) == 0 || c.m_ulSteamIDUserChanged == SteamUser.GetSteamID().m_SteamID) return;
            int slot = c.m_ulSteamIDLobby == 0 ? -1 : Array.IndexOf(rooms, c.m_ulSteamIDLobby);
            if (slot >= 0) Strange(slot);
        }
        void Strange(int slot)
        {
            raw.Item = Names[slot]; raw.Note("남이 들어옴", "");
            Say(Names[slot] + ": 모르는 사람이 들어왔습니다. " + (slot == 0 ? "B가 새 방으로 다시 잽니다." : "재는 데 지장은 없습니다."));
            if (slot != 0) talk.Event("guest " + slot); else if (guestAt < 0) { guestAt = clock.Now; Guest(); }
        }
        // Nobody answers an event, so B is told until it has this room closed: which room, and how long ago it was.
        void Guest() { guestTold = clock.Now; talk.Event("guest 0 " + opened + " " + (clock.Now - guestAt).ToString("0.00", CultureInfo.InvariantCulture)); }

        protected override void Close(string ending)
        {
            if (ending != null && ending != talk.Ended) talk.Bye("상대 PC에서 끝냄: " + ending);
            for (int i = 0; i < rooms.Length; i++) Drop(i);
            talk.Leave(); comings.Dispose();
            var t = new StringBuilder();
            t.AppendLine("Steam 로비 시험, 여는 쪽(A)의 기록");
            t.AppendLine(head);
            t.AppendLine((ending == null ? "끝까지 잼" : "도중에 끝남: " + ending) + " · 걸린 시간 " + Length);
            t.AppendLine(received == null ? "B에게서 결과를 받지 못함. B PC의 results 폴더를 볼 것." : "아래는 B에게서 마지막으로 받은 결과.");
            if (received != null) { t.AppendLine("------------------------------------------------------------"); t.Append(received); }
            Text = t.ToString();
        }
    }
}
