using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Steamworks;

namespace SteamLobbyProbe
{
    // B: looks for A's rooms the way the game looks for rooms, and drives the whole run. It never enters a room that is measured:
    // the only room it ever joins is the one the two PCs talk in.
    sealed class Finder : Side
    {
        readonly string code; readonly Findings found = new Findings();
        readonly ulong[] rooms = new ulong[3];              // as A has them: the measured room, the public and the hidden one
        readonly HashSet<ulong> gone = new HashSet<ulong>();
        ulong talkRoom; string run = "", opened = "", had = ""; string final;   // opened: the number that the measured room was opened with
        int number, reopened, limit; double phase, alone; bool guest, mainSeen, pairReady, cameNear;      // had, limit: the measured room's, as last asked for; guest: somebody walked into it; alone: A was the only one in it then, for certain; cameNear: a search near by has given a room of A's once
        public bool NotFound { get; private set; }          // no room with this number: the caller may ask for the number again
        public Findings Found { get { return found; } }

        public Finder(IClock clock, IScreen screen, string code, string head) : base(clock, screen, "B", head)
        {
            this.code = code;
            talk.OnEvent = text =>
            {
                string[] w = text.Split(' ');
                if (w[0] != "guest") return;
                if (w.Length < 4) raw.Note("남이 번호 있는 방에 들어옴", "재는 데 지장 없음");
                else if (w[2] == opened) Walked(clock.Now - Parse(w[3]) - talk.Slowest - 1);
            };
        }

        protected override IEnumerator Steps()
        {
            yield return Meet();
            yield return Item("꽉 찬 방", Rules.FillItemEnds, Fill());
            yield return Item("답에 실린 방 정보", 90, Info());
            yield return Item("문 닫은 방", 200, Door());
            yield return Item("조건 없이 찾기", 90, Bare());
            yield return Item("방 나눠 보기", 180, Parts());
            yield return Item("순서", 330, Orders());
            yield return Item("입장 시간", 150, Enter());
            final = Compose(null);
            Say("다 쟀습니다. 결과를 A에게도 보냅니다.");
            if (talk.In) yield return new Guarded(Send(final, "last"), why => { });
        }

        // ---- the frame ----

        IEnumerator Meet()
        {
            Say("암호 " + code + "인 방을 찾는 중입니다.");
            raw.Item = "준비";
            double since = clock.Now; ulong room = 0;
            while (room == 0)
            {
                var a = new Answer(); yield return requests.Search(new Query { What = "이야기 방", Talk = code }, a);
                raw.Row("이야기 방 검색", a.Sent, a.Came - a.Sent, Text0(a.Rooms.Count), "", "", "", "", "");
                if (a.Rooms.Count > 1) throw new StopRun("같은 암호를 쓰는 방이 둘 이상 있음. A를 껐다 켜서 새 암호로 할 것");
                if (a.Rooms.Count == 1) room = a.Rooms[0].Room;
                else if (clock.Now - since > Rules.FindTalk) { NotFound = true; throw new StopRun("암호 " + code + "인 방을 찾지 못함"); }
                else yield return requests.Pause(1.5);
            }
            yield return requests.Enter(room, new Done());
            if (SteamMatchmaking.GetLobbyOwner(new CSteamID(room)).m_SteamID == SteamUser.GetSteamID().m_SteamID)
            {
                SteamMatchmaking.LeaveLobby(new CSteamID(room));
                throw new StopRun("두 PC가 같은 Steam 계정으로 들어가 있음. 서로 다른 계정이어야 함");
            }
            talkRoom = room; talk.Enter(room); talk.Met = true;
            var hello = talk.Put("hello " + Rules.Version, clock.Now);
            while (!hello.Done) yield return null;          // (a minute of silence ends the run)
            string[] w = hello.Reply.Split(' ');
            if (w.Length < 4 || w[1] != Rules.Version) throw new StopRun("두 PC의 프로그램이 서로 다른 판임. 같은 zip에서 푼 것을 두 PC에서 쓸 것");
            run = w[2]; found.Made.Add(Parse(w[3])); start = clock.Now;
            Say("A와 이어졌습니다. 이제 저절로 됩니다. 끝날 때까지 두 PC를 그대로 두세요(보통 4 ~ 10분, 길어도 20분).");
        }

        IEnumerator Item(string name, double seconds, IEnumerator steps)
        {
            double end = start + Rules.LastItemEnds, own = clock.Now + seconds;
            raw.Item = name; raw.Turn = "";
            if (clock.Now >= end) { Skip(name, "20분 안에 끝내려고 건너뜀"); yield break; }
            if (own < end) requests.Limit(own, "이 항목에 쓰기로 한 " + (seconds % 60 == 0 ? (int)(seconds / 60) + "분이" : (int)seconds + "초가") + " 다 됨"); else requests.Limit(end, "20분 안에 끝내려고 멈춤");
            Say("[" + name + "]");
            yield return new Guarded(steps, why => Skip(name, why));
            requests.Limit(double.MaxValue, "");
            // A keeps what there is so far: if this PC goes away now, the results are not gone with it.
            if (talk.In) yield return new Guarded(Send(Compose("재는 도중에 보낸 글(\"" + name + "\"까지)", true), "text"), why => { });
        }
        void Skip(string name, string why)
        {
            found.Skipped.Add(name + ": " + why); raw.Note("그만둠", why); Say("  그만두고 다음으로 갑니다: " + why);
            Forget(0); pairReady = false;           // left half way, full or shut: the next item opens rooms of its own
        }

        string Compose(string ending, bool brief = false)
        {
            found.Searched.Clear(); found.Searched.AddRange(requests.Searched); found.SearchesLost = requests.SearchesLost;
            found.Entered.Clear(); found.Entered.AddRange(requests.Entered); found.EntriesLost = requests.EntriesLost;
            found.TooMany = requests.TooMany;
            return Report.Write(found, head, ending, Length, brief);
        }

        // The report goes to A in pieces: one chat message holds 4 KB.
        IEnumerator Send(string text, string word)
        {
            const int piece = 900; int n = (text.Length + piece - 1) / piece;
            for (int i = 0; i < n; i++)
            {
                var ask = talk.Put(word + " " + (i + 1) + " " + n + " " + text.Substring(i * piece, Math.Min(piece, text.Length - i * piece)), clock.Now);
                while (!ask.Done) { if (clock.Now - ask.Due > 30 || clock.Now > start + Rules.WholeRun - 5) throw new SkipItem("A가 결과를 받지 못함"); yield return null; }
            }
        }

        // Asks A for something and waits for it. What A could not do ends the item.
        IEnumerator Order(string text, Action<Talk.Ask> done)
        {
            var ask = talk.Put(text, clock.Now);
            while (!ask.Done) { requests.InTime(); yield return null; }
            Heed(ask);
            if (done != null) done(ask);
        }
        static void Heed(Talk.Ask ask) { if (!ask.Reply.StartsWith("ok", StringComparison.Ordinal)) throw new SkipItem("여는 쪽 PC에서 안 됨: " + (ask.Reply.Length > 3 ? ask.Reply.Substring(3) : "")); }

        string Next() { return Text0(++number); }
        static string Text0(int n) { return n.ToString(CultureInfo.InvariantCulture); }
        static double Parse(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        // ---- the room that is measured ----

        IEnumerator Open(int slot)
        {
            if (rooms[slot] != 0) gone.Add(rooms[slot]);
            if (slot == 1) Forget(0); if (slot == 0) { Forget(1); pairReady = false; }
            Forget(slot);
            yield return Order("open " + slot + " " + (slot == 2 ? 1 : 0) + " " + Next() + " " + (slot == 0 ? "m-" : "p-") + run, ask =>
            {
                string[] w = ask.Reply.Split(' ');
                rooms[slot] = ulong.Parse(w[1], CultureInfo.InvariantCulture); found.Made.Add(Parse(w[2])); found.RoomsLost = int.Parse(w[3], CultureInfo.InvariantCulture);
                if (slot == 0) { guest = false; limit = 2; opened = had = Text0(number); alone = clock.Now; }
                raw.Row("A가 방을 엶", -1, Parse(w[2]), "", "", "", "", Text0(number), slot == 2 ? "보이지 않는 방" : "공개 방");
            });
        }
        void Forget(int slot) { if (rooms[slot] != 0) gone.Add(rooms[slot]); rooms[slot] = 0; if (slot == 0) mainSeen = guest = false; }

        // Somebody walked into the measured room, at that time or later: what the answers have said of it since may be his doing.
        void Walked(double since)
        {
            found.Forget(since);
            foreach (var turns in found.Turns) foreach (var t in turns) if (t.Spoiled == null && t.Noticed > since) t.Spoiled = "남이 방에 들어옴";
            if (guest || rooms[0] == 0) return;
            guest = true; found.Guests++; raw.Note("남이 재는 방에 들어옴", "새 방으로 다시 함");
        }
        void Reopen() { Forget(0); if (++reopened > Rules.ExtraTurns) throw new SkipItem("모르는 사람이 자꾸 방에 들어와 잴 수 없음"); }
        // Every change of it comes back with the number of people in there.
        bool Lonely(Talk.Ask ask) { if (ask.Reply == "ok 1") alone = ask.First; else Walked(alone); return ask.Reply == "ok 1"; }
        // Is A there, and alone in the measured room? A room that nobody looks after any more, or with a stranger in it, may well be missing.
        IEnumerator Alone() { limit = 2; had = Next(); return Order("limit 0 2 " + had, ask => Lonely(ask)); }

        // The game's search for the measured room: is it in the answer, and what does the answer say of it?
        IEnumerator LookAt(Look l)
        {
            var a = new Answer(); string what = l.World ? "전 세계로 넓혀서" : l.Seats ? "게임처럼" : "빈자리 필터 없이";
            yield return requests.Search(new Query { What = what, Mode = "m-" + run, Seats = l.Seats, World = l.World }, a);
            l.Sent = a.Sent; l.Came = a.Came; l.Misses = a.Misses; l.Got = a.Rooms.Count;
            Found r = a.Of(rooms[0]); l.Seen = r != null;
            if (r != null)
            {
                l.People = r.People; l.Limit = r.Limit; l.Number = r.Number;
                if (!guest) found.Counts.Add(new KeyValuePair<double, int>(l.Came, r.People));
                cameNear |= !l.World;
            }
            raw.Row(what + " 검색", l.Sent, l.Came - l.Sent, Text0(l.Got), r != null ? "있음" : "없음", r != null ? Text0(l.People) : "", r != null ? Text0(l.Limit) : "", l.Number ?? "", "");
        }

        // The measured room is open, with nobody but A in it, and in the answers.
        IEnumerator NeedMain()
        {
            while (true)
            {
                if (guest) Reopen();
                bool fresh = rooms[0] == 0;
                if (fresh) yield return Open(0);
                if (mainSeen) yield break;
                double patience = found.RoomsUnseen ? Rules.NewRoomWithin / 3 : Rules.NewRoomWithin;
                var t = new Turn { NewNumber = Text0(number) };
                yield return Shows(t, patience);
                if (mainSeen && !guest)
                {
                    // How late a new room comes, counted like everything else from when Steam had its data.
                    if (fresh && talk.News == t.NewNumber)
                    {
                        t.First = t.Zero = talk.NewsAt; if (found.Signals.Count > 0) t.Signal = Findings.Middle(found.Signals);
                        t.Judge(true); if (t.Good) found.NewRooms.Add(t.List.Middle);
                    }
                    yield break;
                }
                if (!guest) yield return Alone();
                if (guest) continue;
                int far = 0; yield return Everywhere(() => far++);
                if (guest) continue;
                if (mainSeen) yield break;
                found.RoomsUnseen |= fresh && far == 0; Forget(0);
                throw new SkipItem("열린 방이 " + (int)patience + "초가 지나도 검색에 나오지 않음(거리를 전 세계로 넓히면 " + Rules.WorldTries + "번 가운데 " + far + "번 나옴)");
            }
        }

        // Looks for the measured room as the game does, until it is in an answer or for so long.
        IEnumerator Shows(Turn t, double patience)
        {
            double since = clock.Now;
            while (!mainSeen && !guest && clock.Now - since <= patience)
            {
                var l = new Look(); yield return LookAt(l);
                t.Looks.Add(l); mainSeen = l.Seen;
                if (l.Seen && !guest) found.Stood.Add(l);
            }
        }

        // Near by, as the game asks, the room does not come. With the same strings from the whole world? If it comes from there every
        // time and from near by still not once, turn about, the two PCs are in different regions, as Steam sees it, and there is
        // nothing that could be measured between them. (Now and then only: a room that is not in every answer, wherever it is. And
        // where a room of A's has come from near by before, in this very run, the regions are not to blame.)
        IEnumerator Everywhere(Action came)
        {
            Say("  방이 나오지 않습니다. 거리를 전 세계로 넓혀 찾아 봅니다."); int far = 0;
            for (int i = 0; i < Rules.WorldTries && !guest; i++)
            {
                var wide = new Look { World = true }; yield return LookAt(wide);
                if (wide.Seen) { far++; came(); }
                var near = new Look(); yield return LookAt(near);
                if (near.Seen) { mainSeen = true; yield break; }
            }
            if (guest || cameNear || far < Rules.WorldTries) yield break;
            found.Apart = true;
            throw new StopRun("두 PC의 Steam 지역이 달라 못 잼(A의 방이 게임처럼 가까운 곳만 찾으면 안 나오고, 전 세계로 넓히면 나옴). 두 PC에서 Steam의 설정 → 다운로드 → 다운로드 지역을 같게 하고, Steam을 껐다 켠 뒤 다시 돌릴 것. 그래도 이러면 두 PC를 같은 인터넷에 이어서 할 것");
        }

        // One change by A, and the searches around it until they know of it.
        IEnumerator Change(Turn t, string order, bool byList, bool plainToo)
        {
            int stood = stalls; bool heeded = false;
            // Nothing can be seen to go that was not there till then: one search more before the word goes out. (The last ones of the
            // turn before were picked for having the room. This one is not, and tells whether it is there every time.)
            if (t.Vanishes)
            {
                var before = new Look(); yield return LookAt(before);
                t.Looks.Add(before); if (guest) { t.Spoiled = "남이 방에 들어옴"; yield break; }
                found.Stood.Add(before); if (!before.Seen) { mainSeen = false; t.Spoiled = "바꾸기 전부터 안 나옴"; yield break; }
            }
            t.OldNumber = had; had = t.NewNumber; t.OldLimit = limit; if (t.NewLimit > 0) limit = t.NewLimit;
            phase = (phase + .618) % 1;                     // a little later each time: or every change would fall on the same beat of the searches
            var ask = talk.Put(order, clock.Now + phase * Rules.BetweenSearches);
            int settled = 0, after = 0; bool plain = false;
            while (true)
            {
                // Every other search goes without the seat filter, once the game's own has lost the room: does the full room come
                // then? (Before that, the game's own searches are all needed to catch the moment.)
                plain = plainToo && t.Zero >= 0 && settled > 0 && !plain;
                var l = new Look { Seats = !plain };
                yield return LookAt(l);
                t.Looks.Add(l);
                if (guest) break;
                if (!byList) { found.Stood.Add(l); settled = l.Seen && l.Number == t.NewNumber && (l.Limit == 0 || l.Limit == t.NewLimit) ? settled + 1 : 0; }
                else if (l.Seats) settled = l.Seen != t.Vanishes ? settled + 1 : 0;
                else { after++; found.FullPlain++; if (l.Seen) { found.FullPlainSeen++; found.FullPeople.Add(l.People); found.FullLimits.Add(l.Limit); } }
                if (!ask.Done)
                {
                    if (ask.First >= 0 && clock.Now - ask.First > 30) throw new SkipItem("여는 쪽 PC가 바꿨다는 답을 하지 않음");
                    continue;
                }
                if (!heeded)
                {
                    Heed(ask); heeded = true;
                    t.First = ask.First; t.Signal = ask.Took; t.Asked = ask.Times; if (ask.Times <= 1) found.Signals.Add(ask.Took);
                    raw.Row("바꿈", ask.First, ask.Took, "", "", "", t.NewLimit > 0 ? Text0(t.NewLimit) : "", t.NewNumber, "보냄 ~ 바꿨다는 답" + (ask.Times > 1 ? ", " + ask.Times + "번 보냄" : ""));
                    if (!Lonely(ask)) break;
                }
                if (t.Zero < 0)
                {
                    // The clock starts when Steam has the change, not when A has made it (Talk).
                    if (talk.News != t.NewNumber)
                    {
                        if (clock.Now - ask.Came <= Rules.NewsWithin) continue;
                        t.Spoiled = "바꾼 것이 Steam에 닿은 때를 모름"; break;
                    }
                    t.Zero = talk.NewsAt; t.Held = t.Zero - ask.Came; if (ask.Times <= 1) found.Helds.Add(t.Held);
                    raw.Row("바꾼 것이 Steam에 닿음", ask.First, t.Zero - ask.First, "", "", "", "", t.NewNumber, "보냄 ~ 이야기 방에 쓴 번호가 옴. 바꿨다는 답보다 " + Rules.S2(t.Held) + "초 뒤");
                }
                if (settled >= 2 && l.Came > t.Zero && (!plainToo || after >= 2)) break;
                if (clock.Now - t.Zero > Rules.NoticeWithin) break;
            }
            if (guest) t.Spoiled = "남이 방에 들어옴"; else if (stalls > stood) t.Spoiled = "프로그램이 잠깐 멈춤";
            if (!guest && t.Zero >= 0) t.Judge(byList);
        }
        static int Clean(List<Turn> turns) { int n = 0; foreach (var t in turns) if (t.Good) n++; return n; }
        void Tell(string what, Turn t)
        {
            Say("  " + t.Number + "번째: " + (t.Spoiled != null ? "뺌(" + t.Spoiled + ")" : t.List == null ? "15초 안에 " + what + " 않음" :
                Rules.S(t.List.Middle) + "초 만에 " + what + (t.Good ? "" : ", 그사이 답이 안 온 것이 있어 세지 않음")));
        }

        // ---- the items ----

        // The room goes away (full, or shut) and comes back, again and again. A change that no answer has shown when the turn's time is
        // over may still come, and would look like the next turn's doing: that one gets a new room.
        IEnumerator Cycle(int turns, List<Turn> away, List<Turn> back, string gives, string takes, int limitGone, int limitBack, string wentWord, string backWord, Action stays, double rest = 0)
        {
            int still = 0, lost = 0;
            for (int i = 1; i <= turns + Rules.ExtraTurns && (Clean(away) < turns || Clean(back) < turns); i++)
            {
                yield return NeedMain();
                raw.Turn = i + " " + wentWord;
                var go = new Turn { Number = i, Vanishes = true, NewNumber = Next(), NewLimit = limitGone };
                yield return Change(go, gives + go.NewNumber, true, limitGone > 0);
                away.Add(go); Tell(go.List == null ? "사라지지" : wentWord, go);
                if (guest || !mainSeen) continue;
                if (go.List == null)
                {
                    Forget(0);
                    if (go.Zero >= 0 && ++still >= 2 && Clean(away) == 0) { stays(); yield break; }
                    continue;
                }
                if (lost >= 2 && Clean(back) == 0) { Forget(0); continue; }        // here such a room does not come back in time: nobody waits for it again
                raw.Turn = i + " " + backWord;
                var come = new Turn { Number = i, Vanishes = false, NewNumber = Next(), NewLimit = limitBack };
                yield return Change(come, takes + come.NewNumber, true, false);
                back.Add(come); Tell(come.List == null ? "다시 나오지" : backWord, come);
                if (guest) continue;
                if (come.List == null)
                {
                    yield return Alone();
                    if (guest) { come.Spoiled = "남이 방에 들어옴"; continue; }
                    Forget(0); if (come.Zero >= 0) lost++;
                }
                else if (rest > Rules.NoticeWithin) Forget(0);
                else if (rest > 0) { yield return requests.Pause(Math.Max(0, come.Zero + rest - clock.Now)); mainSeen = false; }
            }
        }
        IEnumerator Fill() { return Cycle(Rules.FillTurns, found.Gone, found.Back, "limit 0 1 ", "limit 0 2 ", 1, 2, "사라짐(꽉 참)", "다시 나옴(자리 남)", () => found.FillStays = true); }
        // The door alone, then all that changes when a match begins: that room goes as soon as Steam knows of the one or the other.
        // If Steam is quick with the data and slow with the door, the shut door of one turn would still come through in the next:
        // between those turns it waits as long as the door was seen to take, and if that was too long to see, every turn has a new room.
        IEnumerator Door()
        {
            yield return Cycle(Rules.DoorTurns, found.Shut, found.Open, "door 0 0 ", "door 0 1 ", 0, 0, "사라짐(문만 닫음)", "다시 나옴(문 엶)", () => found.DoorStays = true);
            double door = found.DoorStays ? double.MaxValue : 0; foreach (var turns in new[] { found.Shut, found.Open }) foreach (var t in turns) if (t.List != null) door = Math.Max(door, t.List.Most);
            yield return Cycle(Rules.DoorTurns, found.Begun, found.Undone, "begin 0 0 ", "begin 0 1 ", 0, 0, "사라짐(경기 시작)", "다시 나옴(되돌림)", () => found.BegunStays = true, door);
        }

        // The room stays open with a place free all the while; only its number and its limit (2 and 3) change.
        IEnumerator Info()
        {
            int still = 0;
            for (int i = 1; i <= Rules.InfoTurns + Rules.ExtraTurns && Clean(found.Info) < Rules.InfoTurns; i++)
            {
                yield return NeedMain();
                raw.Turn = Text0(i);
                var t = new Turn { Number = i, NewNumber = Next(), NewLimit = i % 2 == 1 ? 3 : 2 };
                yield return Change(t, "limit 0 " + t.NewLimit + " " + t.NewNumber, false, false);
                found.Info.Add(t); Tell(t.List == null ? "새 정보가 보이지" : "새 정보가 보임", t);
                // (The room can stay: news that come late carry a number of their own.)
                if (!guest && t.List == null && t.Zero >= 0 && ++still >= 2 && Clean(found.Info) == 0) { found.InfoStays = true; yield break; }
            }
        }

        // No string at all, then only the first of ours: does our room come although fifty others would do?
        IEnumerator Bare()
        {
            while (true)
            {
                if (guest) Reopen();
                if (rooms[0] == 0) { yield return Open(0); yield return Shows(new Turn(), found.RoomsUnseen ? Rules.PairRest : Rules.NewRoomWithin); }
                int most = -1; found.Plains.Clear();
                for (int i = 1; i <= Rules.BareTurns && !guest; i++)
                {
                    raw.Turn = Text0(i);
                    var bare = new Answer(); yield return requests.Search(new Query { What = "조건 없이", Bare = true }, bare);
                    bool ours = bare.Of(rooms[0]) != null; int n = bare.Rooms.Count;
                    raw.Row("조건 없이 검색", bare.Sent, bare.Came - bare.Sent, Text0(n), ours ? "있음" : "없음", "", "", "", "");
                    if (n > most)
                    {
                        most = n; found.Others[0] = found.Others[1] = found.Others[2] = 0;
                        foreach (var r in bare.Rooms) if (r.Room != rooms[0] && r.Room != talkRoom && !gone.Contains(r.Room)) found.Others[Math.Min(2, Math.Max(0, r.People))]++;
                    }
                    var one = new Answer(); yield return requests.Search(new Query { What = "글자 필터 하나로", OneString = true }, one);
                    bool came = one.Of(rooms[0]) != null;
                    raw.Row("글자 필터 하나로 검색", one.Sent, one.Came - one.Sent, Text0(one.Rooms.Count), came ? "있음" : "없음", "", "", "", "");
                    if (guest) break;
                    found.Plains.Add(new Plain { Came = one.Came, Rooms = n, Ours = ours, OneOurs = came });
                    found.Stood.Add(new Look { Sent = one.Sent, Came = one.Came, Seen = came });
                }
                if (!guest) yield return Alone();           // or that our room did not come would prove nothing
                if (!guest) break;
            }
            Say("  조건 없이 찾으면 방 " + found.BareMost + "개, 우리 방은 " + found.BareTurns + "번 가운데 " + found.BareOurs + "번. 글자 필터 하나를 더하면 " + found.OneOurs + "번");
        }

        // Two rooms with different part numbers, one after the other, and ten seconds of rest.
        IEnumerator OpenPair(bool publicFirst)
        {
            pairReady = false; Forget(0); Forget(1); Forget(2);
            yield return Order("close 012", null);
            yield return Open(publicFirst ? 1 : 2);
            yield return requests.Pause(Rules.PairApart);
            yield return Open(publicFirst ? 2 : 1);
            Say("  방 둘을 열었습니다. 10초 기다립니다.");
            yield return requests.Pause(Rules.PairRest);
            yield return BothThere();
            pairReady = true;
        }
        // Fifty, please: both rooms come, and none that is closed already. Twice running.
        IEnumerator BothThere()
        {
            double since = clock.Now; int good = 0; bool shown = false, hidden = false;
            while (good < 2)
            {
                var a = new Answer(); yield return requests.Search(new Query { What = "두 방 확인", Mode = "p-" + run }, a);
                bool one = a.Of(rooms[1]) != null, two = a.Of(rooms[2]) != null, old = false;
                foreach (var r in a.Rooms) old |= gone.Contains(r.Room);
                if (shown && hidden) found.Stood.Add(new Look { Sent = a.Sent, Came = a.Came, Seen = one && two });
                shown |= one; hidden |= two; good = one && two && !old ? good + 1 : 0;
                raw.Row("두 방 확인 검색", a.Sent, a.Came - a.Sent, Text0(a.Rooms.Count), one && two ? "둘 다" : one ? "공개 방만" : two ? "보이지 않는 방만" : "없음", "", "", "", old ? "닫은 방이 아직 나옴" : "");
                if (good < 2 && clock.Now - since > Rules.NewRoomWithin)
                {
                    yield return Order("there", null);          // (A's PC gone, the run ends in here: its rooms are gone with it, and prove nothing)
                    found.RoomsUnseen |= !shown && !hidden;
                    throw new SkipItem(shown && hidden ? "닫은 방이 30초가 지나도 검색에서 사라지지 않거나, 연 방 둘이 들쭉날쭉하게 나옴"
                        : "연 방 둘이 30초가 지나도 함께 나오지 않음(공개 방 " + (shown ? "나옴" : "안 나옴") + ", 보이지 않는 방 " + (hidden ? "나옴" : "안 나옴") + ")");
                }
            }
        }

        IEnumerator Parts()
        {
            yield return OpenPair(true);
            for (int n = 0; n < 2; n++)
            {
                var pass = new Pass(); found.Passes.Add(pass);
                for (int i = 1; i <= Rules.PartTurns; i++)
                    for (int part = 0; part < 2; part++)
                    {
                        raw.Turn = Text0(n * Rules.PartTurns + i);
                        var a = new Answer(); yield return requests.Search(new Query { What = "번호 " + part + "만 한 개", Mode = "p-" + run, Part = part, Count = 1 }, a);
                        bool came = a.Of(rooms[1 + part]) != null;
                        pass.Asked[part]++; if (came) pass.Came[part]++;
                        raw.Row("번호 " + part + "만 한 개 검색", a.Sent, a.Came - a.Sent, Text0(a.Rooms.Count), came ? "있음" : "없음", "", "", "", !came && a.Rooms.Count > 0 ? "다른 방이 옴" : "");
                    }
                Say("  번호 0은 " + pass.Asked[0] + "번 가운데 " + pass.Came[0] + "번, 번호 1은 " + pass.Asked[1] + "번 가운데 " + pass.Came[1] + "번 옴");
                raw.Turn = "";
                yield return BothThere();                   // still there: a room that went away meanwhile is no proof of anything
                if (pass.Cut == Place.Before) break;
                if (n == 0) Say("  다 오지 않아서 한 번 더 합니다.");
            }
            found.PartsDone = true;
        }

        // Without the part, only one, please: the older room or the newer? Twice at length, as the study asks. Then a few short
        // rounds more: by chance alone the older one would win twice running once in four.
        IEnumerator Orders()
        {
            if (!pairReady) yield return OpenPair(true);
            yield return OneOnly(1, true, Rules.OrderTurns, true);
            yield return OpenPair(false);
            yield return OneOnly(2, false, Rules.OrderTurns, true);
            bool publicFirst = false;
            for (int i = 0; i < Rules.ShortRounds; i++)
            {
                // The older room closes and a new one of its kind opens: what was the newer room is the older one now.
                yield return Open(publicFirst ? 1 : 2);
                publicFirst = !publicFirst;
                yield return requests.Pause(Rules.PairApart);
                yield return BothThere();
                yield return OneOnly(3 + i, publicFirst, Rules.ShortOrderTurns, false);
            }
        }
        IEnumerator OneOnly(int number, bool publicFirst, int times, bool full)
        {
            var r = new Round { Number = number, PublicFirst = publicFirst, Long = full }; found.Rounds.Add(r);
            raw.Turn = number + "째 판";
            ulong older = rooms[publicFirst ? 1 : 2], newer = rooms[publicFirst ? 2 : 1];
            for (int i = 0; i < times; i++)
            {
                var a = new Answer(); yield return requests.Search(new Query { What = "번호 없이 한 개", Mode = "p-" + run, Count = 1 }, a);
                bool old = a.Of(older) != null, young = a.Of(newer) != null;
                if (old) r.Older++; else if (young) r.Newer++; else r.Nothing++;
                raw.Row("번호 없이 한 개 검색", a.Sent, a.Came - a.Sent, Text0(a.Rooms.Count), old ? "먼저 만든 방" : young ? "나중 방" : "없음", "", "", "", "");
            }
            Say("  " + number + "째 판(" + (publicFirst ? "공개 방" : "보이지 않는 방") + "을 먼저 엶): 먼저 만든 방 " + r.Older + "번, 나중 방 " + r.Newer + "번" + (r.Nothing > 0 ? ", 안 옴 " + r.Nothing + "번" : ""));
        }

        // Out of the talk room and back in, a few times and slowly (six entries a minute, as many as one player's matching makes).
        // While it is out, the talk room is a room it knows with one person in it: what does the list say of that?
        IEnumerator Enter()
        {
            for (int i = 1; i <= Rules.EnterTurns; i++)
            {
                raw.Turn = Text0(i);
                yield return Order("out", null);
                talk.Leave();
                // A gives up on a PC it has not heard for a minute: outside, nobody waits for Steam as long as elsewhere.
                requests.Hurry(clock.Now + 2 * Rules.EnterEvery);
                yield return new Guarded(Outside(clock.Now), why => raw.Note("밖에서 찾기를 그만둠", why));
                requests.Hurry(double.MaxValue);
                var done = new Done(); yield return requests.Enter(talkRoom, done);
                talk.Enter(talkRoom);
                Say("  이야기 방에 다시 들어감 " + i + "번째: " + Rules.S2(done.Took) + "초");
            }
        }

        IEnumerator Outside(double from)
        {
            yield return requests.Pause(Rules.EnterEvery / 2);
            var a = new Answer(); yield return requests.Search(new Query { What = "이야기 방", Talk = code }, a);
            Found r = a.Of(talkRoom);
            if (r != null) found.BeenIn[Math.Min(2, Math.Max(0, r.People))]++;
            raw.Row("이야기 방 검색", a.Sent, a.Came - a.Sent, Text0(a.Rooms.Count), r != null ? "있음" : "없음", r != null ? Text0(r.People) : "", r != null ? Text0(r.Limit) : "", "", "나와 있는 동안");
            yield return requests.Pause(Math.Max(0, from + Rules.EnterEvery - clock.Now));
        }

        protected override void Close(string ending)
        {
            // It ended before all was measured, and A may have been gone since its last word, whoever ended it: a room that vanished
            // after that may just have gone with A, and so may one that did not come.
            if (final == null)
            {
                foreach (var turns in found.Turns) foreach (var t in turns) if (t.Spoiled == null && t.Noticed > talk.LastSure) t.Spoiled = "여는 쪽 PC가 아직 있었는지 모름";
                found.Forget(talk.LastSure);
            }
            Text = final ?? Compose(ending);
            if (ending == null) talk.Bye("ok"); else if (ending != talk.Ended) talk.Bye("상대 PC에서 끝냄: " + ending);
            talk.Leave();
            if (talkRoom != 0) SteamMatchmaking.LeaveLobby(new CSteamID(talkRoom));     // an entry that Steam let through late
        }
    }
}
