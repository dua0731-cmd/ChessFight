using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Steamworks;

namespace SteamLobbyProbe.Test
{
    // Both PCs of the probe in one program, on the made-up Steam of FakeSteamworks.cs and a clock that runs as fast as it can.
    // Every case puts something in (how late a full room goes, in which order rooms come, ...) and looks whether the lines of the
    // report say just that. Test-SteamLobbyProbe.ps1 builds and runs it:
    //   ProbeTests.exe all <folder> <repo>  every case; the reports go to the folder; the game's own search is read from the repository
    //   ProbeTests.exe console 1|2          the console program itself for a few real seconds, its keys coming from a pipe
    //   ProbeTests.exe console keys <log>   the same in a console window of its own, with real keys and an Enter after each word
    //   ProbeTests.exe drawn <n> <m>        only the worlds drawn by lot, from the n-th to the m-th: thousands of them now and then
    static class ProbeTests
    {
        sealed class Shifted : IClock { readonly double by; public Shifted(double by) { this.by = by; } public double Now { get { return World.Now + by; } } }
        sealed class Page : IScreen { public readonly List<string> Lines = new List<string>(); public void Say(string line) { Lines.Add(line); } }

        sealed class Bench
        {
            public Opener A; public Finder B; public User UserA, UserB; public readonly Page PageA = new Page(), PageB = new Page();
            // Seconds after the two have met (never, if not set).
            public double KillA = 1e9, KillB = 1e9, StopA = 1e9, StopB = 1e9, StallB = 1e9, StallFor = 2, CutA = 1e9, CutB = 1e9; public bool SameAccount;    // Cut: its line is down from then on
            public string Code = "4821", Until; public int PlaceB; public double Met = -1, Over = -1; double now = 1000; int read;     // Until: B's user stops it when this item begins
            public double MetToEnd { get { return Met < 0 ? 0 : Over - Met; } }

            public void Run(int seed, Action put)
            {
                World.Time = () => now; World.Reset(seed);
                put();
                World.MakeStrangers();
                UserA = World.NewUser("A"); UserB = World.NewUser("B"); UserB.Place = PlaceB; if (SameAccount) UserB.Id = UserA.Id;
                double guest = World.GuestAt, empty = World.EmptyAt, late = World.LateFrom, begins = now + 4; World.GuestAt = World.EmptyAt = World.LateFrom = double.MaxValue;
                string head = "2026-12-27 15:30 · 프로그램 판 " + Rules.Version + " · 앱 번호 480 · ";
                // The clocks of two PCs have nothing to do with each other.
                World.Me = UserA; A = new Opener(new Shifted(5000), PageA, "4821", "1a2b3c4d", head + "여는 쪽(A)");
                while (now < 1000 + 45 * 60 && !((A.Finished || UserA.Dead) && B != null && (B.Finished || UserB.Dead)))
                {
                    now += .015;
                    if (B == null && now >= begins) { World.Me = UserB; B = new Finder(new Shifted(-300), PageB, Code, head + "찾는 쪽(B)이 잼"); }
                    if (Met < 0 && PageB.Lines.Any(l => l.Contains("이어졌습니다"))) { Met = now; if (guest < 1e8) World.GuestAt = now + guest; if (empty < 1e8) World.EmptyAt = now + empty; if (late < 1e8) World.LateFrom = now + late; }
                    double t = Met < 0 ? -1 : now - Met;
                    if (t >= KillA && !UserA.Dead) World.Kill(UserA);
                    if (t >= KillB && !UserB.Dead) World.Kill(UserB);
                    UserA.Offline = t >= CutA; UserB.Offline = t >= CutB;
                    for (; Until != null && read < PageB.Lines.Count; read++) if (PageB.Lines[read].EndsWith("[" + Until + "]", StringComparison.Ordinal)) StopB = t;
                    if (!UserA.Dead && !A.Finished) { World.Me = UserA; SteamAPI.RunCallbacks(); if (t >= StopA) A.Stop("사용자가 멈춤"); else A.Tick(); }
                    if (B != null && !UserB.Dead && !B.Finished && !(t >= StallB && t < StallB + StallFor)) { World.Me = UserB; SteamAPI.RunCallbacks(); if (t >= StopB) B.Stop("사용자가 멈춤"); else B.Tick(); }
                    if (Over < 0 && B != null && (B.Finished || UserB.Dead)) Over = now;
                }
                // Late answers still come in: a room Steam made after all is left again.
                for (double end = now + 30; now < end; now += .1) foreach (var u in new[] { UserA, UserB }) if (!u.Dead) { World.Me = u; SteamAPI.RunCallbacks(); }
            }

            // The line of the report that has these words, and the middle value in it.
            public string Line(string words) { return (B.Text ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains(words)) ?? ""; }
            public double Seconds(string words)
            {
                var m = Regex.Match(Line(words), @"가운데값 ([\d.]+)초"); return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : double.NaN;
            }
        }

        // What must hold in every run, whatever Steam does. In the worlds `drawn` by lot two things can be otherwise for a reason:
        // searches of three seconds make one time look like several, the program stood still.
        static List<string> Always(Bench b, bool drawn = false)
        {
            var bad = new List<string>(World.Wrong.Distinct());
            foreach (var u in new[] { b.UserA, b.UserB })
            {
                if (u.Overlaps > 0) bad.Add(u.Name + ": 검색을 겹쳐 부름 " + u.Overlaps + "번");
                if (u.Soonest < .25 - 1e-9) bad.Add(u.Name + ": 답 뒤 " + u.Soonest.ToString("0.000") + "초 만에 다시 검색");
                if (InAMinute(u) > 120) bad.Add(u.Name + ": 1분에 검색 " + InAMinute(u) + "번");
                if (!u.Offline && World.RoomsOf(u).Any()) bad.Add(u.Name + ": 끝난 뒤에도 방 " + World.RoomsOf(u).Count() + "개에 남아 있음");
            }
            foreach (string q in b.UserB.Asked.Except(MayAsk)) bad.Add("정하지 않은 검색을 함: " + q);
            if (b.UserA.Asked.Count > 0) bad.Add("A가 검색을 함");
            foreach (var t in b.B.Found.Turns.SelectMany(x => x))
            {
                if (t.Good && t.List.Broken || t.Clear(t.Data) && t.Data.Broken) bad.Add("그사이 답이 안 온 번을 셈");
                if (t.Asked > 1 && (t.Good || t.Clear(t.Data))) bad.Add("다시 물은 번을 셈");
                if (t.Asked > 1 && t.Signal < Rules.AskAgain) bad.Add("다시 물은 번의 신호를 처음 물은 때부터 재지 않음");
            }
            foreach (var t in b.B.Found.Turns.SelectMany(x => x).Where(x => x.Good))
            {
                if (World.Changed(t.NewNumber).People > 1) bad.Add("남이 들어와 있던 번을 셈");
                if (t.Vanishes && !t.Looks.Any(l => l.Seen && l.Came <= t.First)) bad.Add("바꾸기 전에 나오는 것을 못 본 번을 셈");
                if (b.StallB < 1e8 && b.StallFor > Rules.Stall && t.Looks[0].Sent + 300 < b.Met + b.StallB + b.StallFor && t.Looks.Last().Came + 300 > b.Met + b.StallB + .03) bad.Add("프로그램이 멈칫한 번을 셈");
            }
            double rest = Rested(b.B.Csv); if (rest < 10) bad.Add("방 둘을 열고 " + Rules.S(rest) + "초 만에 찾기 시작함");
            if (!b.UserB.Dead) FirstLines(bad, b);
            foreach (ulong id in b.UserB.Joined) if (World.Room(id).Last.Data["kind"] != Rules.TalkKind) bad.Add("B가 재는 방에 들어감");
            if (b.MetToEnd > 20 * 60) bad.Add("20분을 넘김: " + b.MetToEnd.ToString("0") + "초");
            if (!b.UserA.Dead && !b.A.Finished || !b.UserB.Dead && !b.B.Finished) bad.Add("끝나지 않음");
            double fill = Spent(b.B.Csv, "꽉 찬 방"); if (fill > 3 * 60 + (drawn && b.StallB < 1e8 ? b.StallFor : 0)) bad.Add("꽉 찬 방 항목이 3분을 넘김: " + fill.ToString("0") + "초");
            string all = b.A.Text + b.A.Csv + b.B.Text + b.B.Csv + string.Join("\n", b.PageA.Lines) + string.Join("\n", b.PageB.Lines);
            foreach (ulong n in World.Numbers) if (all.Contains(n.ToString(CultureInfo.InvariantCulture))) { bad.Add("결과나 화면에 Steam ID나 방 번호가 있음"); break; }
            if (!drawn && World.OtherServer == 0 && World.FullMore == 0 && World.EmptyAt > 1e8 && !b.B.Found.Flickers && !ByChance && b.B.Text.Contains("번마다 나온 시간이 달라")) bad.Add("늘 같은 시간인데 번마다 다르다고 함");
            // Turn by turn: what the made-up Steam really took lies in the stretch that the probe takes for certain. (An answer that is empty for
            // no reason looks just like a room that went. Such a turn is wrong, and the middle of all the turns has to bear it.)
            // Nor does it matter what nobody ever read: B's PC gone as well, before it could write its report without what came after A's last word.
            double unread = b.UserB.Dead ? b.Met + Math.Min(b.KillA, Math.Min(b.CutA, b.StopA)) : double.MaxValue;
            Func<Turn, bool> blank = t => t.Noticed + 300 > unread || World.EmptyAt < 1e8 && t.Looks.Any(l => l.Came + 300 >= World.EmptyAt && l.Sent + 300 <= World.EmptyAt + World.EmptyFor);
            if (World.OtherServer == 0 && !b.B.Found.Flickers && !ByChance)
            {
                foreach (var t in b.B.Found.Gone) if (t.Good && !blank(t)) Caught(bad, "꽉 찬 방", t, t.List, World.Filled(t.NewNumber));
                foreach (var t in b.B.Found.Shut) if (t.Good && !blank(t)) Caught(bad, "문 닫은 방", t, t.List, World.DoorLag);
                foreach (var t in b.B.Found.Begun) if (t.Good && !blank(t)) Caught(bad, "경기를 시작한 방", t, t.List, World.OpenStays ? World.DoorLag : Math.Min(World.DoorLag, World.TextLag));
                foreach (var t in b.B.Found.Info) if (t.Clear(t.Data) && !blank(t)) Caught(bad, "방 정보", t, t.Data, World.InfoLag);
            }
            if (all.Contains("프로그램 안의 오류")) bad.Add(Regex.Match(all, "프로그램 안의 오류[^\r\n]*").Value.Trim());
            return bad;
        }

        // Our room is in an answer by chance only: turn by turn anything can be seen there (Flickering looks at what the runs make of it).
        static bool ByChance { get { return World.Filters == Filters.AllAfterCut && World.Sort == Sort.Shuffled; } }

        // Whatever else Steam does, the lines on top must not say what is not so. They may always say that it could not be told.
        static void FirstLines(List<string> bad, Bench b)
        {
            Findings f = b.B.Found; string off = b.Line(Off), on = b.Line(On), text = b.B.Text; bool near = b.PlaceB <= 1;
            if (off == "" || on == "") { bad.Add("첫 줄이 없음"); return; }
            if (f.Apart && near) bad.Add("같은 지역인데 지역이 다르다고 함");
            if (World.Filters != Filters.AllAfterCut && (off.Contains("다시 셈해야 함") || on.Contains("다시 셈해야 함") || text.Contains("자른 뒤에 걸리는 모양"))) bad.Add("글자 필터가 먼저 걸리는데 자른 뒤에 걸린다고 함");
            if (World.Filters == Filters.BeforeCut && (on.Contains("통하지 않고") || f.Cut == Place.OnlyPart || f.Cut == Place.After)) bad.Add("방 나눠 보기가 통하는데 안 통한다고 함");
            if (World.Filters == Filters.BeforeCut && f.PartsDone && f.Cut == Place.Unknown && World.EmptyAt > 1e8) bad.Add("방 나눠 보기가 늘 통하는데 가릴 수 없다고 함");
            if (World.Filters != Filters.BeforeCut && (f.Cut == Place.Before || on.Contains("약 15만 명 쪽"))) bad.Add("방 나눠 보기가 통하지 않는데 통한다고 함");
            if (World.Heads == Heads.Right && f.Counts.Count > 0 && f.People[1] < f.Counts.Count) bad.Add("사람 수를 주는데 틀리게 셈: 0이 " + f.People[0] + ", 2 이상이 " + f.People[2]);
            if (f.FillStays && World.FullLag < 11) bad.Add("꽉 찬 방이 사라지는데 안 사라진다고 함");
            if (World.Filters == Filters.BeforeCut && near && World.EmptyAt > 1e8 && World.TextLag < 20)
            {
                if (f.RoomsUnseen) bad.Add("우리 방이 나오는데 아예 안 나온다고 함");
                if (World.OtherServer == 0 && f.OneOurs < f.BareTurns) bad.Add("글자 필터 하나로 찾으면 늘 나오는데 " + f.BareTurns + "번 가운데 " + f.OneOurs + "번이라고 함");
            }
            if (World.FullMore > 0 || World.OtherServer > 0 || World.FullLag > 1e5 || ByChance) return;
            // Which stretch the first line names, and how far outside of it the made-up Steam's own time lies.
            if (off.Contains(". 다만 답에 실린")) { if (World.InfoLag < 1.4 && World.EmptyAt > 1e8) bad.Add("답에 실린 방 정보가 " + Rules.S2(World.InfoLag) + "초 낡았을 뿐인데 연구보다 낡았다고 함"); off = off.Substring(0, off.IndexOf(". 다만 답에 실린", StringComparison.Ordinal)); }
            if (off.Contains(Guessed)) return;              // (it says itself that no single time fits its turns; Always looks whether that is so)
            double low = off.EndsWith(": 약 10만 명", StringComparison.Ordinal) || off.Contains(": 약 10만 ~ 15만 명") ? 0 : off.EndsWith("사이", StringComparison.Ordinal) || off.Contains(": 약 10만 명(순서는") ? Rules.AboutHalf : off.EndsWith("그대로", StringComparison.Ordinal) || off.Contains("(꽉 찬 방은 연구가 놓은 만큼") ? Rules.AboutOne : off.Contains("연구가 놓은 1 ~ 1.5초보다 늦게") ? Rules.Longer : -1;
            if (low < 0) return;
            double high = low == 0 ? Rules.AboutHalf : low == Rules.AboutHalf ? Rules.AboutOne : low == Rules.AboutOne ? Rules.Longer : 1e9, by = Math.Max(0, Math.Max(low - World.FullLag, World.FullLag - high));
            told++; furthest = Math.Max(furthest, by);
            // (A limit that is at Steam a moment before its number makes the time that much shorter. If it is a short moment, no search falls into it and nothing shows it.)
            double unseen = World.LimitAhead ? Math.Min(.25, World.Hold) : 0;
            if (by > .25 + Findings.Middle(f.Searched) / 3 + Findings.Middle(f.Signals) / 4 + unseen) bad.Add("첫 줄이 " + Rules.S2(World.FullLag) + "초를 " + Rules.S2(low) + " ~ " + Rules.S2(high) + "초의 답으로 봄: " + off);
        }
        static int told; static double furthest; const string Guessed = ". 꽉 찬 방의 시간이 번마다 달라 어림이니";

        // What B may ask Steam for: these lists of calls, in this order (SteamSession.Search has the same kinds in the same order).
        static string Asks(string mode, bool seats = true, int part = -1, int number = 50, string distance = "Default")
        {
            return "protocol=" + Rules.Protocol + " build=1 kind=probe open=1 private=0 mode=" + mode + "-1a2b3c4d size=5" + (seats ? " slots=1" : "") + (part >= 0 ? " part=" + part : "") + " distance=" + distance + " count=" + number;
        }
        static readonly string[] EveryRun =
        {
            "protocol=" + Rules.Protocol + " kind=probe-talk code=4821 distance=Worldwide count=50",
            Asks("m"), Asks("m", false), Asks("p"), Asks("p", true, 0, 1), Asks("p", true, 1, 1), Asks("p", true, -1, 1),
            "distance=Default count=50", "protocol=" + Rules.Protocol + " distance=Default count=50"
        };
        static readonly string Everywhere = Asks("m", true, -1, 50, "Worldwide"), WrongCode = EveryRun[0].Replace("4821", "1111");
        static readonly HashSet<string> MayAsk = new HashSet<string>(EveryRun.Concat(new[] { Everywhere, WrongCode }));
        static Func<Bench, string> AsksAll { get { return b => b.UserB.Asked.SetEquals(EveryRun) ? null : "검색의 목록이 다름. 안 한 것: " + string.Join(" / ", EveryRun.Except(b.UserB.Asked)) + " 더 한 것: " + string.Join(" / ", b.UserB.Asked.Except(EveryRun)); } }

        // The game's own search, read from its source: which filters, in which order, with which distance and number.
        static void LikeTheGame(string repo)
        {
            string file = repo == null ? null : Path.Combine(repo, "Assets/Scripts/Network/SteamSession.cs"), bad = null, said = "건너뜀(게임의 소스를 찾지 못함)";
            if (file != null && File.Exists(file))
            {
                string source; using (var r = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))) source = r.ReadToEnd();
                var body = Regex.Match(source, @"void Search\(bool.*?RequestLobbyList\(\)", RegexOptions.Singleline);
                var calls = Regex.Matches(body.Value, @"SteamMatchmaking\.AddRequestLobbyList(\w+)\(\s*([^,)\r\n]*)").Cast<Match>().Select(m =>
                    m.Groups[1].Value == "StringFilter" ? m.Groups[2].Value.Trim('"') : m.Groups[1].Value == "FilterSlotsAvailable" ? "slots" :
                    m.Groups[1].Value == "DistanceFilter" ? "distance=" + Regex.Match(m.Groups[2].Value, @"k_ELobbyDistanceFilter(\w+)").Groups[1].Value : m.Groups[1].Value == "ResultCountFilter" ? "count=" + m.Groups[2].Value.Trim() : m.Groups[1].Value);
                string game = string.Join(" ", calls), ours = Regex.Replace(Asks("m", true, 0), @"(?<!distance|count)=\S+", "");
                said = game; if (game != ours) bad = "게임의 검색이 달라짐. 이 프로그램의 Query.Ask와 시험의 목록도 같은 차례로 고칠 것. 이 프로그램: " + ours;
            }
            Row("게임의 검색(SteamSession.Search)에서 읽은 필터의 이름과 차례", said, bad == null ? new List<string>() : new List<string> { bad }, "");
        }

        static void Caught(List<string> bad, string what, Turn t, Span s, double real)
        {
            caught++;
            if (real < s.Least || real > s.Most) bad.Add(what + " " + t.Number + "번째: 가짜 Steam은 " + Rules.S2(real) + "초였는데 " + Rules.S2(s.Least) + " ~ " + Rules.S2(s.Most) + "초로 봄");
        }
        static int InAMinute(User u) { int most = 0; for (int i = 0, j = 0; j < u.Searches.Count; j++) { while (u.Searches[j] - u.Searches[i] >= 60) i++; most = Math.Max(most, j - i + 1); } return most; }
        // The seconds between the opening of the second room with a part number and the first search for the two.
        static double Rested(string csv)
        {
            double opened = -1;
            foreach (var c in csv.Split('\n').Select(l => l.Split(',')).Where(c => c.Length > 4 && c[1] == "방 나눠 보기"))
                if (c[3] == "A가 방을 엶") opened = double.Parse(c[0], CultureInfo.InvariantCulture); else if (c[3] == "두 방 확인 검색" && opened >= 0) return double.Parse(c[4], CultureInfo.InvariantCulture) - opened;
            return 1e9;
        }
        // From the first to the last search of an item in the raw data.
        static double Spent(string csv, string item)
        {
            var at = csv.Split('\n').Select(l => l.Split(',')).Where(c => c.Length > 3 && c[1] == item && c[3].EndsWith("검색", StringComparison.Ordinal)).Select(c => double.Parse(c[0], CultureInfo.InvariantCulture)).ToList();
            return at.Count == 0 ? 0 : at.Max() - at.Min();
        }

        // ---- the cases ----

        static readonly StringBuilder table = new StringBuilder(); static int failed, count, busiest, caught; static double longest; static string samples;

        static void Print(string line) { table.AppendLine(line); Console.WriteLine(line); }
        static void Row(string put, string came, ICollection<string> bad, string time)
        {
            count++; if (bad.Count > 0) failed++;
            Print(count.ToString("00") + " " + (bad.Count == 0 ? "통과" : "실패") + " | 넣음: " + put + " | 나옴: " + came + time + (bad.Count == 0 ? "" : "\r\n       !! " + string.Join("\r\n       !! ", bad.Take(40))));
        }
        static void Case(string put, Action set, Func<Bench, string> came, params Func<Bench, string>[] checks) { Case(put, 1, b => { }, set, came, checks); }
        static void Case(string put, int seed, Action<Bench> prepare, Action set, Func<Bench, string> came, params Func<Bench, string>[] checks)
        {
            var b = new Bench(); prepare(b); var bad = new List<string>(); string said = "";
            try { b.Run(seed, set); bad.AddRange(Always(b)); foreach (var c in checks) { string w = c(b); if (w != null) bad.Add(w); } said = came(b); }
            catch (Exception e) { bad.Add("시험이 멈춤: " + e); }
            longest = Math.Max(longest, b.MetToEnd); if (b.UserB != null) busiest = Math.Max(busiest, InAMinute(b.UserB));
            Row(put, said, bad, " | " + Rules.Clock(b.MetToEnd));
            if (b.B == null) return;
            string name = Path.Combine(samples, count.ToString("00")); var utf8 = new UTF8Encoding(true);
            File.WriteAllText(name + "_B.txt", b.B.Text + "\r\n\r\n[넣은 값] " + put + "\r\n\r\n[B 화면]\r\n" + string.Join("\r\n", b.PageB.Lines), utf8); File.WriteAllText(name + "_B.csv", b.B.Csv, utf8);
            File.WriteAllText(name + "_A.txt", b.A.Text + "\r\n\r\n[A 화면]\r\n" + string.Join("\r\n", b.PageA.Lines), utf8); File.WriteAllText(name + "_A.csv", b.A.Csv, utf8);
        }
        static Func<Bench, string> Says(params string[] words) { return b => words.All(w => b.B.Text.Contains(w)) ? null : "이 말이 없음: " + words.First(w => !b.B.Text.Contains(w)); }
        static Func<Bench, string> SaysNot(params string[] words) { return b => words.Any(w => b.B.Text.Contains(w)) ? "없어야 할 말이 있음: " + words.First(w => b.B.Text.Contains(w)) : null; }
        static Func<Bench, string> Between(string line, double least, double most) { return b => { double v = b.Seconds(line); return v >= least && v <= most ? null : "\"" + line + "\" " + (double.IsNaN(v) ? "없음" : v.ToString("0.0", CultureInfo.InvariantCulture) + "초") + ", " + least + " ~ " + most + "초여야 함"; }; }
        // "However far off, between x and y seconds": the first of these lines is the full room's.
        static Func<Bench, string> Surely(double real)
        {
            return b =>
            {
                var m = Regex.Match(b.B.Text, @"아무리 어긋나도 ([\d.]+) ~ ([\d.]+)초 사이"); Func<int, double> n = g => double.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
                return m.Success && n(1) - .05 <= real && real <= n(2) + .05 ? null : "\"아무리 어긋나도\"가 " + Rules.S(real) + "초를 담지 않음: " + m.Value;
            };
        }
        static Func<Bench, string> Whole { get { return b => b.B.Ending == null && b.A.Ending == null ? null : "끝까지 가지 못함: B " + (b.B.Ending ?? "-") + " / A " + (b.A.Ending ?? "-"); } }
        static Func<Bench, string> SameOnA { get { return b => b.A.Text.EndsWith(b.B.Text, StringComparison.Ordinal) ? null : "A의 결과가 B의 것과 다름"; } }
        static Func<Bench, string> Ends(string a, string b) { return x => x.A.Ending == a && x.B.Ending == b ? null : "끝난 까닭이 다름: A " + x.A.Ending + " / B " + x.B.Ending; }

        // The lines of the report that matter to a case, cut short.
        static string Short(Bench b, params string[] lines)
        {
            return string.Join(" / ", lines.Select(b.Line).Where(l => l != "").Distinct().Select(l => l.StartsWith("- ") ? l.Substring(2) : l).Select(l => l.Length > 130 ? l.Substring(0, 130) + "..." : l));
        }
        const string Full = "꽉 찬 방은", Begun = "경기를 시작한 방은", Shut = "문만 닫은 뒤 사라지기까지", Part = "방 나눠 보기가", Order = "- 방이 많을 때", People = "- 들어가지 않은 방의 사람 수", Cut = "글자 필터", Info = "답에 실린 방 정보는", Off = "한눈에, 고침을 끈", On = "한눈에, 늘렸을 때";

        static int Main(string[] args)
        {
            if (args.Length > 1 && args[0] == "console") return OnTheConsole(args[1], args.Length > 2 ? args[2] : null);
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch (IOException) { }
            if (args.Length > 2 && args[0] == "drawn") { int first = int.Parse(args[1]); Drawn(Enumerable.Range(first, int.Parse(args[2]) - first + 1)); return failed == 0 ? 0 : 1; }
            samples = args.Length > 1 ? args[1] : "samples"; Directory.CreateDirectory(samples);
            var watch = Stopwatch.StartNew();

            Print("[꽉 찬 방과 문 닫은 방이 사라지는 시간]");
            Case("꽉 찬 방 1.2초(기본: 문 1초 · 사람 수 줌 · 거른 다음에 자름 · 오래된 방부터 · 남의 방 120개)", () => { }, b => Short(b, Full, Off, On), Whole, SameOnA, Between(Full, 1, 1.4), Surely(1.2), Between(Shut, .8, 1.3), Between(Begun, .4, .8),
                Says("약 5만 명 그대로", "\"꽉 찬 방 거르기\"가 통함", "늘 1만 주는 것은 아님", "방 나눠 보기가 통함", "약 15만 명 쪽", "가장 오래된 방부터 주는 것으로 보임", "글자 필터는 자르기 전에 걸림", "못 잰 것: 없음", "필터를 빼도 꽉 찬 방은 주지 않음",
                    "사람이 들어와서 찬 방도 똑같은 시간에 사라지는지는 이 시험으로 모름", "이 시험으로 모르는 것: 사람이 들어와서 찬 방도", "닿기까지 \"바꿨다\"는 말보다 더 걸린 시간: 가운데값 0.2"), AsksAll);
            LikeTheGame(args.Length > 2 ? args[2] : null);
            Case("꽉 찬 방 0.5초", () => { World.FullLag = .5; }, b => Short(b, Full, Off), Whole, SameOnA, Between(Full, .35, .65), Says("약 10만 명으로 올라감"));
            Case("꽉 찬 방 3초", () => { World.FullLag = 3; }, b => Short(b, Full, Off), Whole, SameOnA, Between(Full, 2.7, 3.6), Says("늘렸을 때(고침을 켠 코드): 고침을 켠 코드도 이 값으로 모의를 다시 돌려야 함", "사라짐). 그때까지는 약 5만 명보다 적다고 볼 것"), SaysNot("약 15만 명 쪽\r\n"));
            Case("꽉 찬 방 0.8초", () => { World.FullLag = .8; }, b => Short(b, Full, Off), Whole, Between(Full, .65, .95), Says("약 5만 명과 약 10만 명 사이"));
            Case("꽉 찬 방 0초(곧바로)", () => { World.FullLag = 0; }, b => Short(b, Full), Whole, Between(Full, 0, .3), Says("약 10만 명으로 올라감"));
            Case("꽉 찬 방이 그때마다 0.6 ~ 2.3초로 들쭉날쭉", 101, b => { }, () => { World.FullLag = .6; World.FullMore = 1.7; }, b => Short(b, Full), Whole, Between(Full, .9, 1.9), Says("번마다 나온 시간이 달라"));
            Case("검색 서버가 둘(하나는 0.5초, 하나는 2초 늦음)", () => { World.FullLag = .5; World.OtherServer = 1.5; }, b => Short(b, Full), Whole, Between(Full, .7, 2.4), Says("번마다 나온 시간이 달라"));
            Case("꽉 찬 방이 끝까지 안 사라짐", () => { World.FullLag = 1e6; }, b => Short(b, "꽉 찬 방이 15초", Off), Whole, Says("꽉 찬 방이 15초가 지나도 검색에서 사라지지 않음", "모의를 다시 돌려야 함", "고침을 켠 코드도 이 값으로"));
            Case("문 0.2초 · 방 데이터 0.6초 · 꽉 찬 방 1.5초", () => { World.DoorLag = .2; World.FullLag = 1.5; }, b => Short(b, Full, Begun), Whole, Between(Full, 1.3, 1.75), Between(Shut, 0, .45), Between(Begun, 0, .45), Says("약 5만 명 그대로", "곧바로 사라짐)에 가까움"));
            Case("문 1.5초 · 방 데이터 0.1초 · 꽉 찬 방 0.5초", () => { World.DoorLag = 1.5; World.TextLag = .1; World.FullLag = .5; }, b => Short(b, Full, Begun), Whole, Between(Full, .35, .65), Between(Shut, 1.25, 1.75), Between(Begun, 0, .4), Says("곧바로 사라짐)에 가까움"));
            Case("문 2.6초 · 방 데이터 0.2초(앞 번에 닫은 문이 다음 번에 뒤늦게 걸리는 Steam)", () => { World.DoorLag = 2.6; World.TextLag = .2; World.SearchLeast = .1; World.SearchMost = .4; }, b => Short(b, Begun, Shut), Whole, Between(Shut, 2.3, 2.9), Between(Begun, 0, .45), Says("곧바로 사라짐)에 가까움"));
            Case("문 1.3초 · 방 데이터 1.3초 · 꽉 찬 방 0.5초", () => { World.DoorLag = World.TextLag = 1.3; World.FullLag = .5; }, b => Short(b, Full, Begun), Whole, Between(Shut, 1.05, 1.55), Between(Begun, 1.05, 1.55), Says("약 6만 5천 명까지 내려옴"));
            Case("문을 닫아도 안 사라짐 · 방 데이터 1초", () => { World.DoorLag = 1e6; World.TextLag = 1; }, b => Short(b, Begun, Shut), Whole, Between(Begun, .8, 1.25), Says("문만 닫으면 15초가 지나도 안 사라짐,"));
            Case("경기를 시작해도 안 사라짐", () => { World.DoorLag = 1e6; World.OpenStays = true; }, b => Short(b, "경기를 시작한 방이"), Whole, Says("경기를 시작한 방이 15초가 지나도 검색에서 사라지지 않음"));

            Print(""); Print("[답에 실린 사람 수와 방 정보]");
            Case("사람 수를 안 줌(0)", () => { World.Heads = Heads.Nothing; }, b => Short(b, People, On), Whole, Says("주지 않음", "효과 없음", "약 10만 명과 약 15만 명 사이"), SaysNot("거르기\"가 통"));
            Case("사람 수를 늘 1로 줌", () => { World.Heads = Heads.AlwaysOne; }, b => Short(b, People), Whole, Says("통할 것으로 보임", "늘 1만 주는 것인지는"));
            Case("사람 수 대신 정원을 줌", () => { World.Heads = Heads.Limit; }, b => Short(b, People, On), Whole, Says("맞지 않거나 들쭉날쭉", "맞게 주지 않음"));
            Case("방 정보가 1초 낡음 · 꽉 찬 방 1초", () => { World.InfoLag = World.FullLag = 1; }, b => Short(b, Info), Whole, Between(Info, .8, 1.25), Says("비슷하게 늦음"));
            Case("방 정보가 0.1초 낡음 · 꽉 찬 방 1.5초", () => { World.InfoLag = .1; World.FullLag = 1.5; }, b => Short(b, Info), Whole, Between(Info, 0, .35), Says("사라지는 것보다 먼저"));
            Case("빈자리 필터를 빼면 꽉 찬 방도 줌", () => { World.FullComes = true; }, b => Short(b, "빈자리 필터를 빼고"), Whole, b => Regex.IsMatch(b.Line("빈자리 필터를 빼고"), "꽉 찬 방이 옴\\. 답에 실린 사람 수는 1이 \\d+번, 정원은 1이 \\d+번$") ? null : "꽉 찬 방의 사람 수 1과 정원 1이 안 적힘");

            Print(""); Print("[거른 다음에 자르나, 자른 다음에 거르나]");
            Case("번호만 자른 뒤에 거름 · 오래된 방부터", () => { World.Filters = Filters.PartAfterCut; }, b => Short(b, Part, On), Whole, Says("방 나눠 보기가 통하지 않음(번호 0은 20번 가운데 20번, 번호 1은 20번 가운데 0번", "약 8만 명 쪽"));
            Case("번호만 자른 뒤에 거름 · 새 방부터", () => { World.Filters = Filters.PartAfterCut; World.Sort = Sort.Newest; }, b => Short(b, Part, On), Whole, Says("방 나눠 보기가 통하지 않음(번호 0은 20번 가운데 0번, 번호 1은 20번 가운데 20번", "약 8만 명보다 나은 쪽"));
            Case("모두 자른 뒤에 거름 · 새 방부터(우리 방이 늘 맨 앞)", () => { World.Filters = Filters.AllAfterCut; World.Sort = Sort.Newest; }, b => Short(b, Part) + " / " + Short(b, "글자 필터를 50개로"), Whole, Says("방 나눠 보기가 통하지 않음", "이 시험으로 못 가림", "이 방법으로는 가릴 수 없음"));
            Case("번호만 자른 뒤에 거름 · 섞어서", () => { World.Filters = Filters.PartAfterCut; World.Sort = Sort.Shuffled; }, b => Short(b, Part), Whole, Says("방 나눠 보기가 통하지 않음", "들쭉날쭉"));
            Case("모두 자른 뒤에 거름 · 남의 방 20개", () => { World.Filters = Filters.AllAfterCut; World.Strangers = 20; }, b => Short(b, Part, Off), Whole, Says("50개를 달라고 하면 두 방이 다 옴", "다시 셈해야 함"));
            Case("모두 자른 뒤에 거름 · 남의 방 120개 · 이야기 방만은 찾음", () => { World.Filters = Filters.AllAfterCut; World.CodeFound = true; }, b => Short(b, Cut, Part, Off), Whole, Says("글자 필터로 찾았으므로 자른 뒤에 걸린다고 볼 수도 없음", "검색에 아예 나오지 않음", "거리를 전 세계로 넓히면 3번 가운데 0번 나옴", "연구의 약 5만 명을 그대로 둠"), SaysNot("다시 셈해야 함", "지역이 달라"));
            Case("모두 자른 뒤에 거름 · 남의 방 120개 · 이야기 방도 못 찾음", () => { World.Filters = Filters.AllAfterCut; }, b => "B: " + b.B.Ending, b => b.B.NotFound ? null : "못 찾았다고 하지 않음");
            Case("모두 자른 뒤에 거름 · 섞어서 · 남의 방 120개(우리 방이 나왔다 안 나왔다 함)", () => { World.Filters = Filters.AllAfterCut; World.Sort = Sort.Shuffled; World.CodeFound = true; }, b => Short(b, "꽉 찬 방이 몇 초", Off, On), Whole, Says("믿을 수 없음. 자리가 있는 우리 방도", "나왔다 안 나왔다 함", "약 5만 명부터 다시 셈해야 함"), SaysNot("약 10만 명", "약 15만 명 쪽"));
            Case("거른 다음에 자름 · 남의 방 20개뿐(50개가 안 참)", () => { World.Strangers = 20; }, b => Short(b, Cut, Part), Whole, Says("이 방법으로는 가릴 수 없음", "방 나눠 보기가 통함"));

            Flickering();

            Print(""); Print("[두 PC의 Steam 지역]");
            Case("B가 이웃 지역", 1, b => { b.PlaceB = 1; }, () => { }, b => Short(b, Full, On), Whole, Between(Full, 1, 1.4), Says("약 5만 명 그대로", "약 15만 명 쪽"), AsksAll);
            Case("B가 먼 지역(이야기 방은 전 세계로 찾으니 만나지만, 재는 방은 게임처럼 가까운 곳만 찾으면 안 나옴)", 1, b => { b.PlaceB = 3; }, () => { }, b => "B: " + b.B.Ending + " / " + Short(b, Off, On), b => b.B.Found.Apart && b.MetToEnd < 60 ? null : "지역이 다름을 1분 안에 알지 못함",
                Says("도중에 끝남: 두 PC의 Steam 지역이 달라 못 잼", "두 PC의 Steam 지역이 달라 못 재서, 연구의 약 5만 명을 그대로 둠", "다운로드 지역을 같게 하고"), SaysNot("다시 셈해야 함", "자른 뒤에 걸리는"),
                b => b.A.Text.Contains("상대 PC에서 끝냄: 두 PC의 Steam 지역이 달라 못 잼") ? null : "A에는 까닭이 안 적힘", b => b.UserB.Asked.Contains(Everywhere) ? null : "전 세계로는 안 찾아 봄");
            Case("1분 뒤부터 가까운 곳만 찾으면 아무 방도 안 나옴(전 세계로 넓히면 나옴)", () => { World.EmptyAt = 60; World.EmptyFor = 1e6; World.EmptyNear = true; }, b => Short(b, Full, Part) + " / " + Short(b, "못 재거나 덜 잰 것"), Whole, Between(Full, 1, 1.4), Says("거리를 전 세계로 넓히면 3번 가운데 3번 나옴"), SaysNot("지역이 달라"));
            Several("우리 방이 드물게만 나오는 Steam(모두 자른 뒤에 거름 · 섞어서 · 남의 방 600개 · 느린 검색). 전 세계로 넓혔을 때 마침 나와도 지역 탓이 아님", 24, () => { World.Filters = Filters.AllAfterCut; World.Sort = Sort.Shuffled; World.CodeFound = true; World.Strangers = 600; World.SearchLeast = 1; World.SearchMost = 2; },
                "전 세계로 넓혔을 때 나옴", b => b.B.Csv.Split('\n').Any(l => l.Contains(",전 세계로 넓혀서 검색,") && l.Contains(",있음,")), 4);

            Print(""); Print("[방을 바꾼 것이 Steam에 늦게 닿을 때]");
            Case("채팅보다 0.5초 늦게 닿음 · 꽉 찬 방 1.2초", () => { World.Hold = .5; }, b => Short(b, Full, "말보다 더 걸린 시간"), Whole, Between(Full, 1, 1.4), Surely(1.2), Says("약 5만 명 그대로"), b => Within(b.Seconds("말보다 더 걸린 시간"), .4, .6));
            Case("글은 0.5초 늦게 닿는데 정원은 바로 닿음 · 꽉 찬 방 1초", () => { World.FullLag = 1; World.Hold = .5; World.LimitAhead = true; }, b => Short(b, Full, Off), Whole, Surely(1), Says("번호보다 먼저 Steam에 닿은 번이 있어", "가릴 수 없어서(방이 언제 바뀌었는지 확실하지 않음), 연구의 약 5만 명을 그대로 둠"), SaysNot("약 10만 명으로"));
            Case("이야기 방의 정보가 끝내 안 옴", () => { World.Deaf = true; }, b => Short(b, "꽉 찬 방이 몇 초", Off), Says("꽉 찬 방이 몇 초 만에 사라지는지: 못 잼", "뺌(바꾼 것이 Steam에 닿은 때를 모름)", "못 재서, 연구의 약 5만 명을 그대로 둠"), SaysNot("15초가 지나도", "다시 셈해야 함"));

            Print(""); Print("[어느 방부터 주나]");
            Case("새 방부터 · 꽉 찬 방 1.2초", () => { World.Sort = Sort.Newest; }, b => Short(b, Order, Off), Whole, Says("새 방부터 주는 것으로 보임", "약 10만 명(꽉 찬 방은"));
            Case("검색할 때마다 섞음 · 꽉 찬 방 0.5초", () => { World.Sort = Sort.Shuffled; World.FullLag = .5; }, b => Short(b, Order, Off), Whole, Says("섞어서 주는 것으로 보임", "약 10만 ~ 15만 명"));
            Case("방마다 정해진 순서(나이와 상관없음)", () => { World.Sort = Sort.Fixed; }, b => Short(b, Order), Whole, Says("만든 때와는 상관없어 보임"));
            Case("공개 방이 늘 먼저", () => { World.Sort = Sort.PublicFirst; }, b => Short(b, Order), Whole, Says("방의 종류", "가릴 수 없음"));

            Print(""); Print("[답이 안 오거나 느릴 때]");
            Case("답이 안 옴 3 % · 실패라고 함 2 %", () => { World.NoAnswer = .03; World.Fails = .02; }, b => Short(b, Full, Part, Order), Between(Full, .95, 1.5), Says("방 나눠 보기가 통함", "가장 오래된 방부터"));
            Case("답이 안 옴 10 %", 5, b => { }, () => { World.NoAnswer = .1; }, b => Short(b, Full, Part), Between(Full, .8, 1.7), Says("방 나눠 보기가 통함"));
            Case("답이 안 옴 30 %", 5, b => { }, () => { World.NoAnswer = .3; }, b => Short(b, Full, "꽉 찬 방이 몇 초", Part) + " / 못 재거나 덜 잰 것 " + Regex.Matches(b.B.Text, "못 재거나 덜 잰 것").Count + "개");
            Case("2분 뒤부터 검색 답이 하나도 안 옴", 1, b => { }, () => { World.SilentFrom = 1000 + 120; }, b => Short(b, "못 재거나 덜 잰 것") + " / A: " + (b.A.Ending ?? "끝까지"), Whole, SameOnA, Says("방 검색에 Steam이 다섯 번 잇달아 20초 동안 답하지 않음"), Between(Full, 1, 1.4));
            Case("채팅 지연 1초(신호가 오가는 데 2초)", () => { World.ChatDelay = 1; }, b => Short(b, Full, Off), Whole, Says("가릴 수 없음", "약 5만 명을 그대로 둠"));
            Case("채팅 지연 1초 · 꽉 찬 방 1.6초(더 늦을 수도 있음)", () => { World.ChatDelay = 1; World.FullLag = 1.6; }, b => Short(b, Full, On), Whole, Says("꽉 찬 방이 1.5초보다 늦게 사라지는지 가릴 수 없어서"), SaysNot("약 15만 명 쪽\r\n"));
            Case("신호가 열에 하나꼴로 1초 늦음", 3, b => { }, () => { World.ChatSpikes = .1; }, b => Short(b, Full), Whole, Between(Full, .8, 1.6), Says("약 5만 명"));
            Case("채팅 지연 0.3초 · 말 10 %가 사라짐 · 꽉 찬 방 3초", () => { World.ChatDelay = .3; World.ChatLost = .1; World.FullLag = 3; }, b => Short(b, Full), Between(Full, 2.5, 3.5));
            Case("아주 느린 Steam(검색 1 ~ 3.5초) · 꽉 찬 방 · 문 · 글자 3초", () => { World.SearchLeast = 1; World.SearchMost = 3.5; World.MakeLeast = World.JoinLeast = .5; World.MakeMost = World.JoinMost = 1.5; World.FullLag = World.DoorLag = World.TextLag = 3; }, b => Short(b, Full, "Steam의 답은"), Whole, Between(Full, 1.8, 4.2), Surely(3), Says("어긋날 수 있음", "방 나눠 보기가 통함", "사람): 지금은 Steam이 몹시 느린 때라", "한계 약 2만 ~ 3만 명", "코드): 지금처럼 Steam이 몹시 느리면"), SaysNot("약 15만 명 쪽\r\n"));
            Case("아주 느린 Steam(검색 1 ~ 3.5초) · 꽉 찬 방 1초", () => { World.FullLag = 1; World.SearchLeast = 1; World.SearchMost = 3.5; World.MakeLeast = World.JoinLeast = .5; World.MakeMost = World.JoinMost = 1.5; }, b => Short(b, Full, Off), Whole, Surely(1), Says("검색 하나에 가운데값", "어긋날 수 있음", "사람): 지금은 Steam이 몹시 느린 때라", "코드): 지금처럼 Steam이 몹시 느리면"));
            Case("연구의 아주 느린 Steam만큼 느림(검색 가운데값 1초) · 꽉 찬 방 3초", () => { World.SearchLeast = .6; World.SearchMost = 1.4; World.FullLag = World.DoorLag = World.TextLag = 3; }, b => Short(b, Off, On), Whole, Says("사람): 지금은 Steam이 몹시 느린 때라", "코드): 지금처럼 Steam이 몹시 느리면", "연구의 '아주 느린 Steam'"));
            Case("연구의 이전 가정만큼 느림(검색 가운데값 0.65초) · 꽉 찬 방 1.5초", () => { World.SearchLeast = .3; World.SearchMost = 1; World.FullLag = 1.5; }, b => Short(b, Off, On), Whole, Says("약 5만 명 그대로", "약 15만 명 쪽"), SaysNot("몹시 느린"));
            Case("입장이 1분에 4번뿐", () => { World.JoinsAMinute = 4; }, b => Short(b, "너무 자주 들어온다고"), Says("너무 자주 들어온다고 거절함(답 15)"));

            Print(""); Print("[누가 나가거나 들어올 때]");
            Case("B가 1분 만에 꺼짐", 1, b => { b.KillB = 60; }, () => { }, b => "A: " + b.A.Ending + ", 결과 글에 꽉 찬 방 " + (b.A.Text.Contains("꽉 찬 방은 가운데값") ? "있음" : "없음"), b => b.A.Ending == "상대 PC가 1분 동안 말이 없음" && b.A.Text.Contains("꽉 찬 방은 가운데값") ? null : "A가 그때까지의 결과를 남기지 않음");
            Case("A가 1분 만에 꺼짐", 1, b => { b.KillA = 60; }, () => { }, b => "B: " + b.B.Ending + ", 결과 글에 꽉 찬 방 " + (b.B.Text.Contains("꽉 찬 방은 가운데값") ? "있음" : "없음"), b => b.B.Ending == "상대 PC가 1분 동안 말이 없음" && b.B.Text.Contains("꽉 찬 방은 가운데값") ? null : "B가 그때까지의 결과를 남기지 않음");
            Case("꽉 찬 방이 끝까지 안 사라지는데 A가 25초 만에 꺼짐", 1, b => { b.KillA = 25; }, () => { World.FullLag = 1e6; }, b => "B: " + b.B.Ending + " / " + Short(b, "꽉 찬 방이 몇 초"), Says("뺌(여는 쪽 PC가 아직 있었는지 모름)", "꽉 찬 방이 몇 초 만에 사라지는지: 못 잼"), SaysNot("꽉 찬 방은 가운데값"));
            Case("〃, 그 20초 뒤에 B도 창을 닫음", 1, b => { b.KillA = 25; b.StopB = 45; }, () => { World.FullLag = 1e6; }, b => "B: " + b.B.Ending + " / " + Short(b, "꽉 찬 방이 몇 초"), Says("뺌(여는 쪽 PC가 아직 있었는지 모름)", "꽉 찬 방이 몇 초 만에 사라지는지: 못 잼"), SaysNot("꽉 찬 방은 가운데값"));
            Case("B의 인터넷이 1분 만에 끊김", 1, b => { b.CutB = 60; }, () => { }, b => "B: " + b.B.Ending + " / A: " + b.A.Ending, Ends("상대 PC가 1분 동안 말이 없음", "상대 PC가 1분 동안 말이 없음(이 PC의 Steam 연결도 끊긴 상태)"), Between(Full, 1, 1.4));
            Case("A의 인터넷이 1분 만에 끊김", 1, b => { b.CutA = 60; }, () => { }, b => "B: " + b.B.Ending + " / A: " + b.A.Ending, Ends("상대 PC가 1분 동안 말이 없음(이 PC의 Steam 연결도 끊긴 상태)", "상대 PC가 1분 동안 말이 없음"), Between(Full, 1, 1.4));
            Case("20초 뒤부터 Steam이 방을 바꾸는 것을 받지 않음", () => { World.RefuseFrom = 1000 + 20; }, b => Short(b, "못 재거나 덜 잰 것: 꽉 찬 방", Off), Says("꽉 찬 방: 여는 쪽 PC에서 안 됨: Steam이 받지 않음(방의 주인이 아니거나 연결이 끊김)", "문 닫은 방: 여는 쪽 PC에서 안 됨: Steam이 방 정보를 받지 않음"));
            Case("B에서 창을 닫음(1분 30초)", 1, b => { b.StopB = 90; }, () => { }, b => "B: " + b.B.Ending + " / A: " + b.A.Ending, Ends("상대 PC에서 끝냄: 사용자가 멈춤", "사용자가 멈춤"));
            Case("A에서 창을 닫음(30초)", 1, b => { b.StopA = 30; }, () => { }, b => "A: " + b.A.Ending + " / B: " + b.B.Ending, Ends("사용자가 멈춤", "상대 PC에서 끝냄: 사용자가 멈춤"));
            Case("모르는 사람이 재는 방에 들어옴(10초)", 1, b => { }, () => { World.GuestAt = 10; }, b => Short(b, Full) + " / 뺀 번 " + Regex.Matches(b.B.Text, "뺌\\(남이 방에 들어옴").Count, Whole, Between(Full, 1, 1.4), Says("뺌(남이 방에 들어옴)", "모르는 사람이 재는 방에 1번 들어옴"));
            Case("B의 프로그램이 2초 멈칫함(15초)", 1, b => { b.StallB = 15; }, () => { }, b => Short(b, Full) + " / 뺀 번 " + Regex.Matches(b.B.Text, "뺌\\(프로그램이 잠깐 멈춤").Count, Whole, Between(Full, 1, 1.4));
            Case("두 PC가 같은 Steam 계정", 1, b => { b.SameAccount = true; }, () => { }, b => "B: " + b.B.Ending, b => b.B.Ending != null && b.B.Ending.Contains("서로 다른 계정이어야 함") ? null : "같은 계정임을 모름");
            Case("암호를 잘못 침", 1, b => { b.Code = "1111"; }, () => { }, b => "B: " + b.B.Ending, b => b.B.NotFound ? null : "못 찾았다고 하지 않음");
            Sweep("A가 꺼지는 때를 5 ~ 100초에서 1초씩, 230초까지 10초씩 바꿈", Every(1, 5, 100).Concat(Every(10, 110, 230)), (b, at) => b.KillA = at, at => { });
            Sweep("모르는 사람이 들어오는 때를 0 ~ 90초에서 1초씩 바꿈", Every(1, 0, 90), (b, at) => { }, at => World.GuestAt = at, null, AllThere);
            Sweep("〃, A에게 알려 주는 것이 없어서 방의 사람 수로만 알 때(처음 3초는 0.1초씩)", Every(.1, 0, 2.9).Concat(Every(1, 3, 90)), (b, at) => { }, at => { World.GuestAt = at; World.QuietGuest = true; }, null, AllThere);
            Sweep("〃, A보다 먼저 새 방에 들어와 있음: 첫째부터 여섯째 방까지 하나씩(문을 닫아도 안 사라져 새 방을 자주 여는 Steam)", Every(1, 1, 6), (b, at) => { }, at => { World.GuestAtBirth = (int)at; World.DoorLag = 1e6; World.TextLag = .1; }, null, b => AllThere(b) ?? Heard(b));
            Sweep("〃 3초씩, 두 PC의 말이 셋에 하나꼴로 사라질 때", Every(3, 0, 90), (b, at) => { }, at => { World.GuestAt = at; World.ChatLost = .33; });
            Sweep("A에서 창을 닫는 때를 0 ~ 1.5초에서 0.015초씩 바꿈(방을 만드는 답이 막 온 순간도)", Every(.015, 0, 1.5), (b, at) => b.StopA = at, at => { });
            Sweep("〃 30 ~ 130초에서 0.25초씩, 잘 가라는 말이 3초 늦을 때(말은 0.8초 걸림. 빈 방은 곧바로 사라지고, 닫은 문은 6초 걸림)", Every(.25, 30, 130), (b, at) => b.StopA = at, at => { World.DoorLag = World.TextLag = 6; World.ChatDelay = .8; World.GoneLag = 0; World.LateFrom = at; });
            Sweep("B의 프로그램이 2초 멈칫하는 때를 5 ~ 60초에서 1초씩 바꿈", Every(1, 5, 60), (b, at) => b.StallB = at, at => { }, null, AllThere);
            Sweep("Steam이 5초 동안 빈 목록만 주는 때를 0 ~ 120초에서 1초씩 바꿈", Every(1, 0, 120), (b, at) => { }, at => { World.EmptyAt = at; World.EmptyFor = 5; });
            Sweep("Steam이 처음 29 ~ 33초 동안 빈 목록만 줌, 0.25초씩 바꿈(30초를 기다리고 전 세계로 넓히는 사이에 나옴)", Every(.25, 29, 33), (b, at) => { }, at => { World.EmptyAt = 0; World.EmptyFor = at; }, null, AllThere);
            Sweep("〃 34 ~ 38초", Every(.25, 34, 38), (b, at) => { }, at => { World.EmptyAt = 0; World.EmptyFor = at; });

            Sweep("정원은 바로 닿고 글만 0.1 ~ 3초 늦게 닿음, 0.1초씩 바꿈", Every(.1, .1, 3), (b, at) => { }, at => { World.Hold = at; World.LimitAhead = true; });
            Sweep("〃 꽉 찬 방이 곧바로 사라질 때", Every(.1, .1, 3), (b, at) => { }, at => { World.Hold = at; World.LimitAhead = true; World.FullLag = 0; });

            // What does not show within a turn's time still comes, and must not pass for the next turn's doing.
            Print(""); Print("[한 번에 보는 15초보다 늦게 바뀌는 Steam]");
            const string rerun = "모의를 다시 돌려야 함";
            Sweep("꽉 찬 방이 사라지기까지를 4 ~ 40초에서 1초씩 바꿈", Every(1, 4, 40), (b, at) => { }, at => World.FullLag = at, rerun, Says("고침을 켠 코드): 고침을 켠 코드도 이 값으로"));
            Sweep("닫은 문과 바뀐 글자가 걸리기까지를 4 ~ 24초에서 2초씩 바꿈", Every(2, 4, 24), (b, at) => { }, at => World.DoorLag = World.TextLag = at, null, b => b.Line("- 경기를 시작한 방").Contains(rerun) ? null : b.Line("- 경기를 시작한 방"));
            Sweep("닫은 문이 걸리기까지를 4 ~ 40초에서 2초씩 바꿈(글자는 0.1초)", Every(2, 4, 40), (b, at) => { }, at => { World.DoorLag = at; World.TextLag = .1; }, null, b => AllThere(b) ?? Says("곧바로 사라짐)에 가까움")(b));
            Sweep("〃 글자는 1.5초, 검색 하나에 0.5 ~ 1초", Every(2, 4, 40), (b, at) => { }, at => { World.DoorLag = at; World.TextLag = 1.5; World.SearchLeast = .5; World.SearchMost = 1; }, null, AllThere);
            Sweep("자리가 난 방이 돌아오기까지를 2 ~ 40초에서 2초씩 바꿈, 끝내 안 돌아오는 것도", Every(2, 2, 40).Concat(new[] { 1e6 }), (b, at) => { }, at => World.BackLag = at, null, AllThere);
            Sweep("답에 실린 방 정보가 낡은 만큼을 2 ~ 40초에서 2초씩 바꿈", Every(2, 2, 40), (b, at) => { }, at => World.InfoLag = at, "사람): 약 10만 명. 다만 답에 실린 방 정보가 연구가 돌려 본 것보다 낡아서", b => Says("연구가 돌려 본 것(가장 낡아야 꽉 찬 방이 사라지는 1 ~ 1.5초만큼)보다 낡음", "코드): 약 15만 명 쪽. 다만 답에 실린 방 정보가")(b) ?? SaysNot("먼저 보인 번")(b));

            Judgement();

            Print(""); Print("[씨앗을 스무 번 바꿔서: 나온 값이 넣은 값에서 얼마나 벗어나나]");
            const string half = "약 10만 명으로 올라감", between = "사이", one = "약 5만 명 그대로", longer = "모의를 다시 돌려야 함";
            // Right beside where one answer ends and the next begins a run may fall on either side, but not often on the wrong one.
            foreach (var p in new[] { new { lag = .5, says = half, least = 18 }, new { lag = .6, says = half, least = 12 }, new { lag = .7, says = between, least = 12 }, new { lag = .8, says = between, least = 17 }, new { lag = 1.0, says = one, least = 17 }, new { lag = 1.5, says = one, least = 20 }, new { lag = 1.6, says = one, least = 17 }, new { lag = 1.9, says = longer, least = 16 }, new { lag = 3.0, says = longer, least = 20 } })
                Again("꽉 찬 방 " + Rules.S(p.lag) + "초", () => { World.FullLag = p.lag; }, p.lag, .3, p.says, p.least);
            // What the owner writes lies at his PC for a moment: that must not show in the time, however long it is.
            foreach (double hold in new[] { 0, .5 })
                foreach (var p in new[] { new { lag = .5, says = half, least = 18 }, new { lag = .8, says = between, least = 17 }, new { lag = 1.0, says = one, least = 17 } })
                    Again("꽉 찬 방 " + Rules.S(p.lag) + "초 · 바꾼 것이 Steam에 " + Rules.S(hold) + "초 늦게 닿음", () => { World.FullLag = p.lag; World.Hold = hold; }, p.lag, .3, p.says, p.least);
            Again("꽉 찬 방 1.5초 · 검색 0.3 ~ 1초(이전 가정)", () => { World.FullLag = 1.5; World.SearchLeast = .3; World.SearchMost = 1; }, 1.5, .4, one, 18);
            Again("꽉 찬 방 1.0초 · 검색 1 ~ 3.5초(아주 느린 Steam)", () => { World.FullLag = 1; World.SearchLeast = 1; World.SearchMost = 3.5; }, 1, 1.2, "몹시 느린 때의 값", 20);
            Again("꽉 찬 방이 그때마다 0.6 ~ 2.3초(가운데 1.45초)", () => { World.FullLag = .6; World.FullMore = 1.7; }, 1.45, .8, one, 14);

            Print(""); Print("[값을 제비로 뽑은 세상: 결론은 흐려도 되지만 규칙은 어느 판에서나 지켜져야 함]");
            Drawn(Enumerable.Range(1, 400).Concat(OnceWrong));

            Print("");
            Print("시험 " + count + "개 가운데 " + (count - failed) + "개 통과, " + failed + "개 실패. 가장 긴 판 " + Rules.Clock(longest) + "(가짜 시계), 1분에 가장 많이 보낸 검색 " + busiest + "번. 넣은 시간이 적은 구간 안에 있는지 견준 번 " + caught + "번, 첫 줄의 답이 넣은 시간과 맞는지 견준 판 " + told + "판(가장 멀리 벗어난 것 " + Rules.S2(furthest) + "초). 시험에 걸린 진짜 시간 " + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "초");
            File.WriteAllText(Path.Combine(samples, "result.txt"), table.ToString(), new UTF8Encoding(true));
            return failed == 0 ? 0 : 1;
        }

        // Worlds with everything drawn by lot, many of them far worse than Steam on its worst day.
        static void Draw(Bench b, int seed)
        {
            var d = new Random(seed); Func<double, double, double> R = (from, to) => from + d.NextDouble() * (to - from); Func<double, bool> P = p => d.NextDouble() < p;
            if (P(.1)) b.KillA = R(0, 400); if (P(.1)) b.KillB = R(0, 400); if (P(.1)) b.StopA = R(0, 400); if (P(.1)) b.StopB = R(0, 400); if (P(.2)) { b.StallB = R(0, 300); b.StallFor = R(.1, 20); }
            if (P(.05)) b.CutA = R(0, 400); if (P(.05)) b.CutB = R(0, 400); if (P(.15)) b.PlaceB = d.Next(1, 4);
            b.Run(seed, () =>
            {
                World.FullLag = P(.1) ? 1e6 : R(0, 4); World.FullMore = P(.3) ? R(0, 2) : 0; World.OtherServer = P(.1) ? R(0, 2) : 0; World.DoorLag = P(.1) ? 1e6 : R(0, 3); World.TextLag = R(0, 3); World.InfoLag = R(0, 2); World.GoneLag = R(0, 4);
                World.Heads = (Heads)d.Next(4); World.Filters = P(.6) ? Filters.BeforeCut : (Filters)d.Next(3); World.CodeFound = P(.8); World.Sort = (Sort)d.Next(5); World.Strangers = d.Next(200); World.FullComes = P(.3); World.OpenStays = P(.1);
                if (P(.5)) { World.NoAnswer = R(0, .3); World.Fails = R(0, .3); } if (P(.1)) World.SilentFrom = 1000 + R(0, 500);
                // (A word on its way to the other PC has to pass Steam: Up is a part of its time.)
                World.ChatDelay = P(.7) ? R(.03, .3) : R(.3, 2); World.ChatLost = P(.3) ? R(0, .3) : 0; World.Up = R(.1, .6) * World.ChatDelay;
                World.SearchLeast = R(.05, 1); World.SearchMost = World.SearchLeast + R(0, 3); World.MakeLeast = R(.05, 1); World.MakeMost = World.MakeLeast + R(0, 3); World.JoinLeast = R(.05, 1); World.JoinMost = World.JoinLeast + R(0, 3); World.Looked = R(.2, .8);
                if (P(.15)) World.JoinsAMinute = d.Next(1, 8); if (P(.2)) World.GuestAt = R(0, 300);
                World.Hold = P(.2) ? 0 : R(0, 1); World.LimitAhead = P(.1); World.Deaf = P(.03); if (P(.05)) World.RefuseFrom = 1000 + R(5, 400); if (P(.15)) { World.EmptyAt = R(0, 300); World.EmptyFor = R(.5, 10); }
            });
        }
        // Among 25,000 of these worlds the ones in which the probe has said something wrong before. (The same worlds only as long as Draw is left alone.)
        static readonly int[] OnceWrong = { 443, 559, 594, 626, 1154, 1614, 2193, 3328, 3529, 3734, 3851, 4056, 4769, 4786, 5352, 5521, 5783, 5991, 6380, 9914, 12940, 13251, 15928, 24327, 39771, 47941, 52219, 54478, 54575, 74861, 84391, 85295, 108462, 126627, 152732 };
        static void Drawn(IEnumerable<int> seeds)
        {
            var bad = new List<string>(); int whole = 0, wrong = 0, most = 0, runs = 0, was = caught; double longs = 0;
            foreach (int seed in seeds)
            {
                var b = new Bench(); List<string> now;
                try
                {
                    Draw(b, seed);
                    if (b.B == null) continue;                  // A could not even open the room to talk in
                    now = Always(b, true);
                }
                catch (Exception e) { now = new List<string> { "시험이 멈춤: " + e }; }
                runs++; longs = Math.Max(longs, b.MetToEnd); most = Math.Max(most, InAMinute(b.UserB)); if (!b.UserB.Dead && b.B.Ending == null) whole++;
                if (now.Count > 0) { wrong++; foreach (string w in now.Distinct()) bad.Add("씨앗 " + seed + ": " + w); }
            }
            count++; if (wrong > 0) failed++; longest = Math.Max(longest, longs); busiest = Math.Max(busiest, most);
            Print(count.ToString("00") + " " + (wrong == 0 ? "통과" : "실패") + " | 넣음: 제비로 뽑은 세상 " + runs + "개(시간마다 0 ~ 4초, 신호 ~ 2초, 검색 ~ 4초, 답 안 옴과 실패 ~ 30 %씩, 말 잃음 ~ 30 %, 도중에 꺼짐 · 멈춤 · 멈칫 · 끊김 · 거절 · 빈 목록 · 다른 지역 · 모르는 사람 · 입장 제한) | 나옴: 규칙을 어긴 판 " + wrong + "개, 끝까지 간 판 " + whole + "개, 가장 긴 판 " + Rules.Clock(longs) + ", 1분에 가장 많은 검색 " + most + "번, 넣은 시간이 적은 구간 안에 있는지 견준 번 " + (caught - was) + "번" +
                (wrong == 0 ? "" : "\r\n       !! " + string.Join("\r\n       !! ", bad.Take(40))));
        }

        // The same with other dice: the answers must not hang on luck.
        static void Again(string put, Action set, double lag, double most, string verdict, int least)
        {
            List<double> values = new List<double>(), middles = new List<double>(); int right = 0, even = 0; var bad = new List<string>();
            for (int seed = 101; seed <= 120; seed++)
            {
                var b = new Bench { Until = "답에 실린 방 정보" }; b.Run(seed, set);         // (the full room's time is known by then)
                if (World.FullMore > 0 && !b.Line(Full).Contains("번마다 나온 시간이 달라")) even++;
                bad.AddRange(Always(b)); values.Add(Findings.Time(b.B.Found.Gone)); middles.Add(Findings.Middle(Findings.Good(b.B.Found.Gone, x => x.List))); if (b.Line(Full).Contains(verdict)) right++;
                busiest = Math.Max(busiest, InAMinute(b.UserB));
            }
            values.Sort(); middles.Sort(); double mean = values.Average();
            if (Math.Abs(mean - lag) > (World.SearchMost > 1 || World.FullMore > 0 ? .3 : .12)) bad.Add("평균이 넣은 값에서 벗어남");      // (another time every turn: the middles alone are spread by .3)
            if (values[0] < lag - most || values[19] > lag + most) bad.Add(Rules.S(most) + "초 넘게 벗어난 판이 있음");
            if (right < least) bad.Add("결론이 맞은 판이 " + least + "판보다 적음");
            Row(put, "평균 " + Rules.S2(mean) + "초, 가장 작은 " + Rules.S2(values[0]) + " ~ 가장 큰 " + Rules.S2(values[19]) + "초(가운데값으로는 " + Rules.S2(middles[0]) + " ~ " + Rules.S2(middles[19]) + "초) · 결론 \"" + verdict + "\"가 20판 가운데 " + right + "판" + (World.FullMore > 0 ? ", \"번마다 다르니 한 번 더\"라고 한 것이 " + (20 - even) + "판" : ""), bad.Distinct().ToList(), "");
        }
        static string Within(double v, double least, double most) { return v >= least && v <= most ? null : Rules.S2(v) + "초, " + least + " ~ " + most + "초여야 함"; }

        // One thing goes wrong for a moment, at every second of a run in turn, or one of Steam's times is another in every run. The room
        // is full after half a second in this world (if `set` leaves it so), and the strings are looked at first: whatever the moment
        // was, the lines on top must not blame the strings (Always looks at that). `says`: the first line that is right, if another one;
        // `also`: what must hold on top of that, and then a run that was not measured to its end is no good either.
        static void Sweep(string put, IEnumerable<double> when, Action<Bench, double> prepare, Action<double> set, string says = null, Func<Bench, string> also = null)
        {
            var bad = new List<string>(); int runs = 0, right = 0, kept = 0;
            foreach (double at in when)
            {
                var b = new Bench(); prepare(b, at); b.Run(1, () => { World.FullLag = .5; set(at); }); runs++;
                Action<string> wrong = w => bad.Add(at.ToString("0.###", CultureInfo.InvariantCulture) + "초: " + w);
                foreach (string w in Always(b)) wrong(w); busiest = Math.Max(busiest, InAMinute(b.UserB)); longest = Math.Max(longest, b.MetToEnd);
                string off = b.Line(Off), more = also == null ? null : Whole(b) ?? also(b); if (more != null) wrong(more);
                if (says == null ? off.EndsWith(": 약 10만 명", StringComparison.Ordinal) || World.EmptyAt < 1e8 && off.Contains(": 약 10만 명" + Guessed) : off.Contains(says)) right++; else if (also == null && (off.Contains("그대로 둠") || off.Contains("그대로 두고"))) kept++; else wrong(off);
            }
            Row(put, "첫 줄이 맞은 판 " + right + (also == null ? ", 못 재서 연구의 답을 그대로 둔 판 " + kept : "") + " (모두 " + runs + "판)", bad, "");
        }
        static IEnumerable<double> Every(double step, double from, double to) { for (int i = 0; from + i * step < to + step / 2; i++) yield return from + i * step; }
        // B knows of a stranger who was in a new room from the first as soon as it has that room.
        static string Heard(Bench b)
        {
            double opened = -1e9;
            foreach (var c in b.B.Csv.Split('\n').Select(l => l.Split(',')).Where(c => c.Length > 3))
                if (c[3] == "A가 방을 엶") opened = double.Parse(c[0], CultureInfo.InvariantCulture);
                else if (c[3] == "남이 재는 방에 들어옴") { double late = double.Parse(c[0], CultureInfo.InvariantCulture) - opened; return late < 3 ? null : "남이 있는 것을 " + Rules.S(late) + "초 뒤에야 앎"; }
            return "남이 있는 것을 끝내 모름";
        }
        // Nobody walked in for good, and nothing is missing for it.
        static string AllThere(Bench b) { var f = b.B.Found; return f.BareDone && f.PartsDone && f.Skipped.Count == 0 && f.Gone.Count(t => t.Good) >= 4 ? null : "덜 잰 것이 있음: " + string.Join(" / ", f.Skipped) + (f.BareDone ? "" : " 조건 없이 찾기"); }

        // The same world with other dice. What could be mistaken happens now and then only: often enough, or the case tells nothing.
        static void Several(string put, int runs, Action set, string what, Func<Bench, bool> happens, int least)
        {
            var bad = new List<string>(); int met = 0;
            for (int seed = 1; seed <= runs; seed++) { var b = new Bench(); b.Run(seed, set); bad.AddRange(Always(b).Select(w => "씨앗 " + seed + ": " + w)); if (happens(b)) met++; }
            if (met < least) bad.Add(what + ": " + met + "판뿐이라 이 시험이 아무것도 말하지 않음");
            Row(put, runs + "판 가운데 " + met + "판에서 " + what + ", 규칙을 어긴 판 " + bad.Count + "개", bad, "");
        }
        // Our rooms are now in the answers and now not: whatever else is read out of such a run would be wrong.
        static void Flickering()
        {
            var bad = new List<string>(); int seen = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var b = new Bench(); b.Run(seed, () => { World.Filters = Filters.AllAfterCut; World.Sort = Sort.Shuffled; World.CodeFound = true; });
                bad.AddRange(Always(b).Select(w => "씨앗 " + seed + ": " + w)); if (b.B.Found.Flickers) seen++;
                if (!b.Line(Off).Contains("약 5만 명부터 다시 셈해야 함") || b.Line(On).Contains("약 15만 명 쪽")) bad.Add("씨앗 " + seed + ": " + b.Line(Off));
            }
            if (seen < 16) bad.Add("들쭉날쭉한 것을 " + seen + "판에서만 알아봄");
            Row("모두 자른 뒤에 거름 · 섞어서 · 남의 방 120개, 씨앗 스무 번", "들쭉날쭉함을 알아본 판 " + seen + ", 나머지는 방 나눠 보기로 앎", bad, "");

            // The same, and A's user stops it after 40 to 140 seconds: only the full room was tried by then, and it has to show in that.
            bad = new List<string>(); seen = 0; int guessed = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                var b = new Bench { StopA = 40 + 100 * (seed * .618 % 1) }; b.Run(seed, () => { World.Filters = Filters.AllAfterCut; World.Sort = Sort.Shuffled; World.CodeFound = true; });
                bad.AddRange(Always(b).Select(w => "씨앗 " + seed + ": " + w)); string off = b.Line(Off);
                if (off.Contains("약 5만 명부터 다시 셈해야 함")) seen++; else if (off.Contains(Guessed) || off.Contains("그대로 둠")) guessed++;
            }
            if (seen < 45) bad.Add("들쭉날쭉한 것을 " + seen + "판에서만 알아봄"); if (seen + guessed < 57) bad.Add("틀린 답을 잘라 말한 판이 " + (60 - seen - guessed));
            Row("〃, A가 40 ~ 140초에 창을 닫음, 씨앗 예순 번", "들쭉날쭉함을 알아본 판 " + seen + ", 어림이라고 하거나 연구의 답을 그대로 둔 판 " + guessed, bad, "");
        }

        // The conclusions alone, on results made by hand: right on either side of every line that parts two answers.
        static Findings Results(double lag, int turns = 6, double search = .27, double held = .2)
        {
            var f = new Findings { PartsDone = true }; f.Passes.Add(Came(10, 10));
            for (int i = 1; i <= turns; i++) f.Gone.Add(Took(i, lag));
            for (int i = 0; i < 30; i++) { f.Searched.Add(search); f.Signals.Add(.3); f.Helds.Add(held); f.Counts.Add(new KeyValuePair<double, int>(i, 1)); f.Stood.Add(new Look { Sent = i, Came = i, Seen = true }); }
            f.Rounds.Add(new Round { Number = 1, Older = 20, PublicFirst = true, Long = true }); f.Rounds.Add(new Round { Number = 2, Older = 20, Long = true });
            return f;
        }
        static Pass Came(int zero, int one) { var p = new Pass(); p.Asked[0] = p.Asked[1] = 10; p.Came[0] = zero; p.Came[1] = one; return p; }
        static Turn Took(int number, double lag, double open = .2) { var s = new Span { From = lag - open, To = lag + open, Most = lag + 1 }; return new Turn { Number = number, Vanishes = true, First = 0, Zero = .5, Signal = .3, List = s, Data = s }; }
        static void Judgement()
        {
            var bad = new List<string>(); int asked = 0;
            Action<string, Findings, string, string, string> says = (what, f, off, on, not) =>
            {
                asked++; string a = Report.Off(f), b = Report.On(f);
                if (!a.Contains(off)) bad.Add(what + ": 첫 줄에 \"" + off + "\"가 없음: " + a);
                if (!b.Contains(on)) bad.Add(what + ": 둘째 줄에 \"" + on + "\"가 없음: " + b);
                if (not != null && (a + b).Contains(not)) bad.Add(what + ": \"" + not + "\"가 있음: " + a + " / " + b);
            };
            const string good = "코드): 약 15만 명 쪽", again = "고침을 켠 코드도 이 값으로 모의를 다시 돌려야 함", slow = "몹시 느린 때라", slowOn = "지금처럼 Steam이 몹시 느리면";
            says("0.64초", Results(.64), "사람): 약 10만 명", good, "사이"); says("0.66초", Results(.66), "약 5만 명과 약 10만 명 사이", good, null);
            says("0.89초", Results(.89), "약 5만 명과 약 10만 명 사이", good, null); says("0.91초", Results(.91), "약 5만 명 그대로", good, null);
            says("1.74초", Results(1.74), "약 5만 명 그대로", good, null); says("1.76초", Results(1.76), "모의를 다시 돌려야 함", again, good);
            says("두 번만 잰 0.6초", Results(.6, 2), "꽉 찬 방을 2번밖에 못 재서, 연구의 약 5만 명을 그대로 둠(잰 값은 0.6초쯤). 다시 돌릴 것", good + ". 다만 꽉 찬 방의 시간은 덜 재서", "약 10만 명");
            says("한 번만 잰 3초", Results(3, 1), "꽉 찬 방을 1번밖에 못 재서, 연구의 약 5만 명을 그대로 둠(잰 값은 3.0초쯤)", good, "모의를"); says("세 번 잰 0.6초", Results(.6, 3), "사람): 약 10만 명", good, null);
            // Three turns that all of a whole second would do for; and as many whose common stretch is no wider than it mostly is.
            foreach (var p in new[] { new { from = .5, to = 1.5, off = "가릴 수 없어서(셀 수 있는 3번에 모두 맞는 값이 0.5 ~ 1.5초로 넓음), 연구의 약 5만 명을 그대로 둠", on = good }, new { from = .6, to = 1.9, off = "0.6 ~ 1.9초로 넓음", on = "1.5초보다 늦게 사라지는지 가릴 수 없어서" }, new { from = .7, to = 1.3, off = "약 5만 명 그대로", on = good }, new { from = .6, to = 1.0, off = "약 5만 명과 약 10만 명 사이", on = good } })
            { var f = Results(1, 0); for (int i = 1; i <= 3; i++) f.Gone.Add(Took(i, (p.from + p.to) / 2, (p.to - p.from) / 2)); says("세 번 모두 " + p.from + " ~ " + p.to + "초", f, p.off, p.on, p.off.Contains("넓음") ? "명 그대로" : "넓음"); }
            // Four turns that no single time fits: the middle one's answer, and that it is a guess.
            foreach (var p in new[] { new { times = new[] { .2, .2, .2, 2 }, off = "약 10만 명" }, new { times = new[] { .4, 1, 1.2, 2 }, off = "약 5만 명 그대로" }, new { times = new[] { .6, 2.2, 2.4, 3 }, off = "약 5만 명보다 적다고 볼 것" } })
            { var f = Results(1, 0); foreach (double s in p.times) f.Gone.Add(Took(f.Gone.Count + 1, s)); says("번마다 다른 시간 " + string.Join(" · ", p.times) + "초", f, p.off + Guessed, "코드): ", null); }
            // The news in the answers three seconds old: measured twice it changes nothing, three times it does.
            foreach (int turns in new[] { 2, 3 })
            {
                var f = Results(1); for (int i = 1; i <= turns; i++) f.Info.Add(Took(i, 3)); says("3초 낡은 방 정보를 " + turns + "번 잼", f, turns == 2 ? "약 5만 명 그대로" : "약 5만 명 그대로. 다만 답에 실린", turns == 2 ? good : good + ". 다만 답에 실린", turns == 2 ? "다만" : null);
                asked++; if (!Report.Info(f).Contains(turns == 2 ? "2번밖에 못 재서 이것으로는 답을 바꾸지 않음" : "이 값으로 모의를 다시 돌려야 함")) bad.Add("3초 낡은 방 정보를 " + turns + "번 잼: " + Report.Info(f));
            }
            says("한 번도 못 잼", Results(1, 0), "꽉 찬 방의 시간을 못 재서, 연구의 약 5만 명을 그대로 둠", good + ". 다만", null);
            says("검색 0.79초", Results(1.5, 6, .79), "약 5만 명 그대로", good, "몹시"); says("검색 0.81초", Results(1.5, 6, .81), slow, slowOn, good); says("검색 1.0초 · 3초", Results(3, 6, 1), slow, slowOn, good);
            says("검색 1.0초 · 4초", Results(4, 6, 1), "모의를 다시 돌려야 함", again, good); says("검색 1.0초 · 한 번도 못 잼", Results(1, 0, 1), slow, slowOn, good);
            var stays = Results(1, 0); stays.FillStays = true; says("안 사라짐", stays, "모의를 다시 돌려야 함(꽉 찬 방이 15초가 지나도", again, good);
            var ahead = Results(.6); foreach (var t in ahead.Gone) t.Ahead = true; says("정원이 먼저 닿음", ahead, "가릴 수 없어서", good, "약 10만 명"); ahead = Results(1.6); foreach (var t in ahead.Gone) t.Ahead = true; says("정원이 먼저 닿음 · 1.6초", ahead, "가릴 수 없어서", "1.5초보다 늦게 사라지는지 가릴 수 없어서", good);
            var apart = Results(1, 0); apart.PartsDone = false; apart.Apart = true; says("지역이 다름", apart, "지역이 달라 못 재서", "지역이 달라 못 재서", "다시 셈");
            // Missing five times: in one go, in two, and at five moments apart from each other. With the part numbers that all came, the strings are not to blame.
            foreach (var p in new[] { new { gone = new[] { 3, 4, 5, 6, 7 }, off = "약 5만 명 그대로" }, new { gone = new[] { 3, 4, 5, 15, 16 }, off = "약 5만 명 그대로" }, new { gone = new[] { 3, 5, 7, 14, 16 }, off = "약 5만 명 그대로" }, new { gone = new[] { 1, 7, 13, 19, 25 }, off = "꽉 찬 방의 시간을 믿을 수 없음" } })
            {
                var f = Results(1); foreach (int i in p.gone) f.Stood[i].Seen = false; says("자리가 있는데 안 나온 때 " + string.Join(" · ", p.gone) + "초", f, p.off, good, "다시 셈");
                f.PartsDone = false; says("〃, 방 나눠 보기는 못 잼", f, p.off == "약 5만 명 그대로" ? p.off : "약 5만 명부터 다시 셈해야 함", p.off == "약 5만 명 그대로" ? "방 나눠 보기를 못 가려서" : "다시 셈해야 함", null);
            }
            // Only one of the two part numbers comes, or now this and now that: the second pass has to say the same as the first.
            foreach (var p in new[] { new { zero = new[] { 10, 10 }, one = new[] { 0, 0 }, on = "코드): 약 8만 명 쪽" }, new { zero = new[] { 10, 10 }, one = new[] { 0, 10 }, on = good }, new { zero = new[] { 7, 10 }, one = new[] { 8, 0 }, on = "코드): 방 나눠 보기를 못 가려서" }, new { zero = new[] { 0, 10 }, one = new[] { 0, 0 }, on = "코드): 방 나눠 보기를 못 가려서" }, new { zero = new[] { 0, 0 }, one = new[] { 0, 0 }, on = "코드): 방 나눠 보기가 통하지 않고, 고침을 끈" } })
            {
                var f = Results(1); f.Passes.Clear(); for (int i = 0; i < 2; i++) f.Passes.Add(Came(p.zero[i], p.one[i]));
                says("번호 0이 " + string.Join("번 · ", p.zero) + "번, 번호 1이 " + string.Join("번 · ", p.one) + "번", f, p.on.Contains("고침을 끈") ? "약 5만 명부터 다시 셈해야 함" : "약 5만 명 그대로", p.on, null);
            }
            // A match begun: the room is 0.3 seconds in the list after its change is at Steam, and the change waits at the host's before that.
            foreach (var p in new[] { new { held = .1, says = "곧바로 사라짐)에 가까움" }, new { held = .3, says = "꽉 찬 방처럼 늦게 사라지는 쪽" } })
            {
                var f = Results(1, 6, .27, p.held); for (int i = 1; i <= 3; i++) f.Begun.Add(Took(i, .3)); asked++;
                if (!Report.Door(f).Contains(p.says)) bad.Add("경기를 시작한 방 0.3초 + " + p.held + "초: " + Report.Door(f));
            }
            foreach (var p in new[] { new { search = .29, says = "'실측 속도'" }, new { search = .31, says = "'중간'" }, new { search = .79, says = "'중간'" }, new { search = .81, says = "'아주 느린 Steam'" } })
            { asked++; if (!Report.Speed(Results(1, 6, p.search)).Contains(p.says)) bad.Add("검색 " + p.search + "초: " + Report.Speed(Results(1, 6, p.search))); }
            // Was the change at Steam before its number? The word of it is here at 12; searches of 0.2 seconds came at these moments (below zero: with the room still there).
            foreach (var p in new[] { new { came = new[] { -11, -11.6, 12.4, 13 }, ahead = false }, new { came = new[] { -11, 11.6, 12.2 }, ahead = true }, new { came = new[] { 11, 11.6, 12.2 }, ahead = true }, new { came = new[] { 11.95, 12.5, 13 }, ahead = false } })
            {
                var t = new Turn { OldNumber = "1", NewNumber = "2", Vanishes = true, First = 10.5, Zero = 12, Signal = .3 }; asked++;
                foreach (double c in p.came) t.Looks.Add(new Look { Sent = Math.Abs(c) - .2, Came = Math.Abs(c), Seen = c < 0, Number = "1", Limit = 2 });
                t.Judge(true); if (t.Ahead != p.ahead || t.List == null) bad.Add("검색이 온 때 " + string.Join(" · ", p.came) + ": 번호보다 먼저 닿았" + (t.Ahead ? "다고 함" : "는데 모름"));
            }
            Print(""); Print("[결론만 따로: 손으로 만든 결과로 문턱의 바로 양쪽을 봄]");
            Row("0.64/0.66 · 0.89/0.91 · 1.74/1.76초, 1 ~ 3번, 넓은 구간, 번마다 다른 시간, 낡은 방 정보 2 · 3번, 검색 0.29/0.31 · 0.79/0.81초, 안 사라짐, 지역, 빠진 때, 방 나눠 보기 두 번, 경기 시작, 번호보다 먼저 닿은 때", asked + "가지를 봄", bad, "");
        }

        // ---- the console program itself ----

        sealed class Listener : TextWriter
        {
            readonly TextWriter to; readonly StringBuilder all = new StringBuilder();
            public Listener(TextWriter to) { this.to = to; }
            public string Text { get { lock (all) return all.ToString(); } }
            public override Encoding Encoding { get { return to.Encoding; } }
            void Hear(string s) { lock (all) all.Append(s); }
            public override void Write(char c) { to.Write(c); Hear(c.ToString()); }
            public override void Write(string s) { to.Write(s); Hear(s); }
            public override void WriteLine(string s) { to.WriteLine(s); Hear(s + "\n"); }
            public override void WriteLine() { to.WriteLine(); Hear("\n"); }
            public override void Flush() { to.Flush(); }
        }

        // Keys as a keyboard gives them, into the console window of this program.
        [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)] struct KeyRecord { [FieldOffset(0)] public ushort Type; [FieldOffset(4)] public int Down; [FieldOffset(8)] public ushort Repeat; [FieldOffset(10)] public ushort Key; [FieldOffset(14)] public char Char; [FieldOffset(16)] public uint State; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr like);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "WriteConsoleInputW")] static extern bool WriteConsoleInput(IntPtr console, KeyRecord[] keys, int count, out int written);
        static bool Press(string keys)
        {
            IntPtr console = CreateFile("CONIN$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); int written;
            var r = keys.SelectMany(c => new[] { 1, 0 }.Select(down => new KeyRecord { Type = 1, Down = down, Repeat = 1, Key = (ushort)char.ToUpperInvariant(c), Char = c })).ToArray();
            return WriteConsoleInput(console, r, r.Length, out written) && written == r.Length;
        }

        // The user of B, who ends every word with Enter and presses it once more while the program works. The window has to wait
        // for him at the end all the same: he wants to read the results.
        static volatile bool over; static bool waited;
        static void Typist(Listener screen)
        {
            Func<string, bool> comes = words => { for (int i = 0; i < 600; i++, Thread.Sleep(50)) if (screen.Text.Contains(words)) return true; return false; };
            if (!comes("1 또는 2를 누르세요") || !Press("2\r") || !comes("암호 네 자리를 치세요") || !Press("4821\r") || !comes("이제 저절로 됩니다") || !Press("\r") || !comes("아무 키나 누르면 닫힙니다")) return;
            Thread.Sleep(1500); waited = !over; Press(" ");
        }

        // Program.Main as it is, on the made-up Steam and the real clock. The other PC lives inside its RunCallbacks and stops
        // the run after a few seconds; the results must lie next to the program then.
        static int OnTheConsole(string how, string log)
        {
            bool opens = how == "1", keys = how == "keys"; Console.OutputEncoding = new UTF8Encoding(false);
            var watch = Stopwatch.StartNew(); World.Time = () => watch.Elapsed.TotalSeconds; World.Reset(1); World.MakeStrangers();
            User me = World.NewUser("이 PC"), other = World.NewUser("상대 PC"); World.Me = me;
            var heard = new Listener(Console.Out); Console.SetOut(heard);
            Side side = null; double stop = double.MaxValue; var page = new Page();
            World.Other = () =>
            {
                World.Me = other;
                if (side == null && opens) { var m = Regex.Match(heard.Text, @"암호  (\d{4})"); if (m.Success) side = new Finder(new Shifted(0), page, m.Groups[1].Value, "상대 PC"); }
                if (side == null && !opens) side = new Opener(new Shifted(0), page, "4821", "1a2b3c4d", "상대 PC");
                if (side == null || side.Finished) return;
                SteamAPI.RunCallbacks();
                if (stop == double.MaxValue && page.Lines.Any(l => l.Contains("이어졌습니다") || l.Contains("B가 왔습니다"))) stop = World.Now + 6;
                if (World.Now > stop) side.Stop("사용자가 멈춤"); else side.Tick();
            };
            string results = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "results"); if (Directory.Exists(results)) Directory.Delete(results, true);
            if (keys) new Thread(() => Typist(heard)) { IsBackground = true }.Start();
            Program.Main(); over = true;

            var bad = new List<string>(); string screen = heard.Text;
            if (keys && !waited) bad.Add("키를 누르기 전에 닫힘");
            string[] text = Directory.Exists(results) ? Directory.GetFiles(results, "probe_*_" + (opens ? "A" : "B") + ".txt") : new string[0], csv = Directory.Exists(results) ? Directory.GetFiles(results, "*.csv") : new string[0];
            if (text.Length != 1 || csv.Length != 1) bad.Add("결과 파일이 둘이 아님");
            else if (!File.ReadAllText(text[0]).Contains("상대 PC에서 끝냄: 사용자가 멈춤")) bad.Add("결과 글에 끝난 까닭이 없음");
            foreach (string w in new[] { "Steam에 이어졌습니다", "이제 저절로 됩니다", "results\\probe_", "아무 키나 누르면 닫힙니다" }) if (!screen.Contains(w)) bad.Add("화면에 없음: " + w);
            foreach (ulong n in World.Numbers) if (screen.Contains(n.ToString(CultureInfo.InvariantCulture))) bad.Add("화면에 번호가 있음");
            if (World.RoomsOf(me).Any()) bad.Add("끝난 뒤에도 방에 남아 있음");
            string verdict = "콘솔 시험(" + (opens ? "1, 여는 쪽" : "2, 찾는 쪽") + (keys ? ", 치는 것마다 Enter" : "") + "): " + (bad.Count == 0 ? "통과" : "실패: " + string.Join(", ", bad));
            Console.WriteLine(); Console.WriteLine(verdict);
            if (log != null) File.WriteAllText(log, screen + "\r\n" + verdict, new UTF8Encoding(true));
            return bad.Count == 0 ? 0 : 1;
        }
    }
}
