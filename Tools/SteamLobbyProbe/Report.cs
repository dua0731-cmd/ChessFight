using System;
using System.Collections.Generic;
using System.Text;

namespace SteamLobbyProbe
{
    // The results in words, for people who have not seen the code: one line per answer first, the numbers below. Every number of
    // people in here is the capacity study's own (Docs/Network/CAPACITY_STUDY.md, chapter 9, 4-3, 4-4 and 8-1); the probe only
    // says which of them its measurements point at.
    static class Report
    {
        // `brief`: without the numbers below (what A is sent along the way).
        public static string Write(Findings f, string head, string ending, string length, bool brief = false)
        {
            var t = new StringBuilder();
            t.AppendLine("Steam 로비 시험 결과");
            t.AppendLine(head);
            t.AppendLine((ending == null ? "끝까지 잼" : "도중에 끝남: " + ending) + " · 걸린 시간 " + length);
            t.AppendLine();
            t.AppendLine("[한 줄 결론]");
            t.AppendLine(Off(f));
            t.AppendLine(On(f));
            t.AppendLine();
            foreach (string line in Lines(f)) t.AppendLine("- " + line);
            t.AppendLine();
            if (f.Skipped.Count == 0 && ending == null) t.AppendLine("못 잰 것: 없음");
            foreach (string s in f.Skipped) t.AppendLine("못 재거나 덜 잰 것: " + s);
            if (ending != null) t.AppendLine("도중에 끝나서, 위에 \"못 잼\"이라고 적힌 것은 재기 전임");
            t.AppendLine();
            if (!brief) Details(f, t);
            return t.ToString();
        }

        // ---- at a glance: the study's two answers ----

        static bool AgeDoesNotCount(Findings f) { return f.Way == Order.Newest || f.Way == Order.Fixed || f.Way == Order.Mixed; }

        // What a run tells of the study's answers, the first of these that is so: the ones further up leave nothing to build the ones
        // below on. Half to Longer is which of the study's times the full room's is.
        enum Case
        {
            Apart,          // the two PCs are in different regions: nothing was measured
            Flickers,       // rooms with a place free are not in every answer either
            AllAfter,       // Steam cuts the list before it looks at the strings, and our rooms are lost among the others
            Stays,          // the full room never went
            VerySlow,       // Steam is as slow as on the study's worst day, which has an answer of its own
            Missed, Few,    // the full room's time was not measured, or not often enough to change an answer by it
            Blurred,        // the words between the two PCs or the searches took so long, or so few turns count, that it can be one of these as well as another:
            Half, Between, One, Longer
        }
        static Case Of(Findings f)
        {
            if (f.Apart) return Case.Apart;
            if (f.Flickers) return Case.Flickers;
            if (f.Cut == Place.After) return Case.AllAfter;
            if (f.FillStays) return Case.Stays;
            double m = Findings.Time(f.Gone); int turns = Counted(f.Gone);
            if (VerySlow(f)) return turns >= Rules.EnoughTurns && m - Either(f) > Rules.VerySlowLonger ? Case.Longer : Case.VerySlow;
            if (turns < Rules.EnoughTurns) return turns == 0 ? Case.Missed : Case.Few;
            Case time = Of(m);
            return !Wide(f) && time == Of(m + Longer(f)) && time == Of(m - Either(f)) ? time : Case.Blurred;
        }
        // All the turns together leave it open from one of the study's answers over the next one to a third.
        static bool Wide(Findings f) { double from, to; return Findings.Wide(f.Gone, out from, out to) && Of(to) - Of(from) > 1; }
        static string Width(Findings f) { double from, to; Findings.Wide(f.Gone, out from, out to); return "셀 수 있는 " + Counted(f.Gone) + "번에 모두 맞는 값이 " + Rules.S(from) + " ~ " + Rules.S(to) + "초로 넓음"; }
        static Case Of(double m) { return m < Rules.AboutHalf ? Case.Half : m < Rules.AboutOne ? Case.Between : m <= Rules.Longer ? Case.One : Case.Longer; }
        static int Counted(List<Turn> turns) { return Findings.Good(turns, x => x.List).Count; }
        static bool VerySlow(Findings f) { return f.Searched.Count >= Rules.EnoughSearches && Findings.Middle(f.Searched) >= Rules.VerySlow; }

        // How far off a time can well be: longer than it looks by half of what the words took to and fro, when that is much, and by
        // what the change lay at A's PC, when it was at Steam before its number; and longer or shorter by a third of a search, when
        // those are long (Steam looks at its rooms somewhere on the way, and the next search is that much later).
        static double Either(Findings f) { double s = Findings.Middle(f.Searched); return s > Rules.SlowSearch ? s / 3 : 0; }
        static double Words(Findings f) { double s = Findings.Middle(f.Signals); return s > Rules.SlowSignal ? s / 2 : 0; }
        static double Early(Findings f) { return f.Ahead ? f.Held : 0; }
        static double Longer(Findings f) { return Words(f) + Early(f) + Either(f); }
        static string Slow(Findings f)
        {
            double e = Either(f), u = Words(f), a = Early(f);
            return (u > 0 ? ". 두 PC의 신호가 오가는 데 가운데값 " + Rules.S(2 * u) + "초가 걸려, 실제로는 이보다 " + Rules.S(u) + "초쯤 더 길 수 있음" : "") +
                   (a > 0 ? ". 바뀐 방이 바꾼 번호보다 먼저 Steam에 닿은 번이 있어, 실제로는 이보다 " + Rules.S(a) + "초쯤 더 길 수 있음" : "") +
                   (e > 0 ? ". 검색 하나에 가운데값 " + Rules.S(3 * e) + "초가 걸려, 실제와 " + Rules.S(e) + "초쯤 어긋날 수 있음" : "");
        }

        const string OldNews = ". 다만 답에 실린 방 정보가 연구가 돌려 본 것보다 낡아서, 이 값으로 모의를 다시 돌려 볼 것";
        public static string Off(Findings f)
        {
            string say; bool better = AgeDoesNotCount(f);
            switch (Of(f))
            {
                case Case.Apart: say = "두 PC의 Steam 지역이 달라 못 재서, 연구의 약 5만 명을 그대로 둠"; break;
                case Case.Flickers:
                    say = f.Cut == Place.Before ? "자리가 있는 방도 검색에 나왔다 안 나왔다 해서 꽉 찬 방의 시간을 믿을 수 없음. 연구의 약 5만 명을 그대로 두고 다시 돌릴 것"
                        : "약 5만 명부터 다시 셈해야 함(자리가 있는 방도 검색에 나왔다 안 나왔다 함)";
                    break;
                case Case.AllAfter: say = "약 5만 명부터 다시 셈해야 함(모드 · 버전을 고르는 글자 필터까지 자른 뒤에 걸리는 모양)"; break;
                case Case.Stays: say = "모의를 다시 돌려야 함(꽉 찬 방이 15초가 지나도 사라지지 않음)"; break;
                case Case.VerySlow: say = "지금은 Steam이 몹시 느린 때라(검색 가운데값 " + Rules.S(Findings.Middle(f.Searched)) + "초) 연구의 '아주 느린 Steam'의 답이 맞음: 한계 약 2만 ~ 3만 명이고, 5천 명도 열에 아홉이 71초. 평소의 답은 다른 시각에 다시 돌려서 낼 것"; break;
                case Case.Missed: say = "꽉 찬 방의 시간을 못 재서, 연구의 약 5만 명을 그대로 둠"; break;
                case Case.Few: say = "꽉 찬 방을 " + Counted(f.Gone) + "번밖에 못 재서, 연구의 약 5만 명을 그대로 둠(잰 값은 " + Rules.S(Findings.Time(f.Gone)) + "초쯤). 다시 돌릴 것"; break;
                case Case.Blurred: say = "꽉 찬 방의 시간을 가릴 수 없어서(" + (Words(f) + Either(f) > 0 ? "두 PC의 신호나 Steam의 답이 느린 때" : Wide(f) ? Width(f) : "방이 언제 바뀌었는지 확실하지 않음") + "), 연구의 약 5만 명을 그대로 둠"; break;
                case Case.Longer: say = "모의를 다시 돌려야 함(꽉 찬 방이 연구가 놓은 1 ~ 1.5초보다 늦게 사라짐). 그때까지는 약 5만 명보다 적다고 볼 것"; break;
                case Case.One: say = better ? "약 10만 명(꽉 찬 방은 연구가 놓은 만큼 늦게 사라지지만, 방이 오래된 순서로 오지 않는 쪽. 순서는 방 둘로 본 짐작)" : "약 5만 명 그대로"; break;
                case Case.Between: say = better ? "약 10만 명(순서는 방 둘로 본 짐작)" : "약 5만 명과 약 10만 명 사이"; break;
                default: say = better ? "약 10만 ~ 15만 명(꽉 찬 방이 빨리 사라지고, 방이 오래된 순서로 오지도 않는 쪽. 순서는 방 둘로 본 짐작)" : "약 10만 명"; break;
            }
            if (Of(f) >= Case.Half && Uneven(f.Gone) != "") say += ". 꽉 찬 방의 시간이 번마다 달라 어림이니, 한 번 더 돌려 두 결과를 함께 볼 것";
            if (Of(f) >= Case.Half && Of(f) <= Case.One && Old(f)) say += OldNews;
            return "한눈에, 고침을 끈 코드(한 지역에서 매칭을 도는 사람): " + say;
        }

        // The study's 150,000 and 80,000 stand on a full room that goes after 1 to 1.5 seconds and on a Steam that is not very slow:
        // without those two they say nothing.
        public static string On(Findings f)
        {
            Case now = Of(f); string say, parts = f.Cut == Place.Before ? "방 나눠 보기는 통함" : f.Cut == Place.OnlyPart ? "방 나눠 보기는 통하지 않음" : "방 나눠 보기가 통하는지는 못 가림";
            if (now == Case.Apart) say = "두 PC의 Steam 지역이 달라 못 재서, 연구의 약 15만 명(방 나눠 보기가 통할 때)과 약 8만 명(통하지 않을 때)을 그대로 둠";
            else if (now == Case.Flickers && f.Cut != Place.Before) say = "고침을 끈 코드의 답부터 다시 셈해야 함";
            else if (now == Case.AllAfter) say = "방 나눠 보기가 통하지 않고, 고침을 끈 코드의 답부터 다시 셈해야 함";
            else if (now == Case.Stays || now == Case.Longer) say = "고침을 켠 코드도 이 값으로 모의를 다시 돌려야 함(연구의 약 15만 명은 꽉 찬 방이 1 ~ 1.5초에 사라진다고 놓은 값. " + parts + ")";
            else if (now == Case.VerySlow) say = "지금처럼 Steam이 몹시 느리면 고침을 켜고 방 나눠 보기가 통해도 5만 명의 열에 아홉이 75초라 1분을 넘음(" + parts + "). 평소의 답은 다른 시각에 다시 돌려서 낼 것";
            else if (now == Case.Blurred && MaybeLonger(f)) say = "꽉 찬 방이 1.5초보다 늦게 사라지는지 가릴 수 없어서, 연구의 약 15만 명(방 나눠 보기가 통할 때)과 약 8만 명(통하지 않을 때)이 맞는지도 가릴 수 없음(" + parts + ")";
            else
            {
                if (f.Cut == Place.OnlyPart) say = AgeDoesNotCount(f) ? "약 8만 명보다 나은 쪽(방 나눠 보기는 통하지 않지만, 방이 오래된 순서로 오지 않아 그것이 없어도 1분 안. 순서는 방 둘로 본 짐작)" : "약 8만 명 쪽";
                else if (f.Cut == Place.Before) say = !WrongPeople(f) ? "약 15만 명 쪽" + (f.Counts.Count == 0 ? "(사람 수를 주는지는 못 잼)" : "")
                    : "약 10만 명과 약 15만 명 사이(방 나눠 보기는 통하지만 들어가지 않은 방의 사람 수를 " + (f.People[0] >= .9 * f.Counts.Count ? "주지 않음)" : "맞게 주지 않음)");
                else say = "방 나눠 보기를 못 가려서, 연구의 약 15만 명(통할 때)과 약 8만 명(통하지 않을 때)을 그대로 둠";
                if (Old(f)) say += OldNews;
                if (now == Case.Missed || now == Case.Few || now == Case.Flickers) say += ". 다만 꽉 찬 방의 시간은 " + (now == Case.Flickers ? "믿을 수 없어서" : now == Case.Few ? "덜 재서" : "못 재서") + " 연구가 놓은 1 ~ 1.5초로 봄";
            }
            return "한눈에, 늘렸을 때(고침을 켠 코드): " + say;
        }

        static bool MaybeLonger(Findings f) { double from, to; return Of(Findings.Time(f.Gone) + Longer(f)) == Case.Longer || Findings.Wide(f.Gone, out from, out to) && Of(to) == Case.Longer; }
        // Do the study's two numbers for the code with the fixes stand on what was found here?
        static bool Stands(Findings f) { Case now = Of(f); return now != Case.Stays && now != Case.Longer && now != Case.VerySlow && !(now == Case.Blurred && MaybeLonger(f)); }
        static bool WrongPeople(Findings f) { return f.Counts.Count > 0 && f.People[1] < .9 * f.Counts.Count; }

        // ---- one line per answer ----

        static IEnumerable<string> Lines(Findings f)
        {
            yield return Full(f);
            if (f.FillStays || Counted(f.Gone) > 0) yield return "위의 꽉 찬 방은 정원을 2에서 1로 줄여 만든 것(계정이 둘뿐이라서). 사람이 들어와서 찬 방도 똑같은 시간에 사라지는지는 이 시험으로 모름";
            yield return People(f);
            yield return Parts(f);
            yield return Way(f);
            yield return Cut(f);
            yield return Door(f);
            yield return Info(f);
            yield return Speed(f);
            if (f.Guests > 0) yield return "모르는 사람이 재는 방에 " + f.Guests + "번 들어옴 → 그때의 번은 빼고 새 방으로 다시 쟀음(480은 누구나 쓰는 시험용 번호라 있을 수 있는 일)";
            if (f.TooMany != null) yield return f.TooMany + " → 연구 5-3의 횟수 제한이 실제로 있음. 이 프로그램은 거기서 더 두드리지 않음";
        }

        static string Took(List<Turn> turns, Func<Turn, Span> what)
        {
            double low = double.MaxValue, high = 0;
            var used = Findings.Good(turns, what);
            foreach (var t in turns) { var s = what(t); if (t.Clear(s)) { low = Math.Min(low, s.From); high = Math.Max(high, s.To); } }
            return "가운데값 " + Rules.S(Findings.Middle(used)) + "초(" + Rules.S(low) + " ~ " + Rules.S(high) + "초" + (used.Count < 3 ? ", " + used.Count + "번만 잼" : "") + ")";
        }
        static double Lag(List<Turn> turns) { return Findings.Middle(Findings.Good(turns, x => x.List)); }
        // The time that fits every turn. With none that does, it is another one every time, and the middle of a few turns hangs on luck.
        static string Fits(List<Turn> turns)
        {
            double time; return Findings.Same(turns, out time) ? Findings.Good(turns, x => x.List).Count + "번 모두에 맞는 값은 약 " + Rules.S(time) + "초" : "";
        }
        static string Uneven(List<Turn> turns)
        {
            double time, sum = 0; var good = Findings.Good(turns, x => x.List);
            if (good.Count < 2 || Findings.Same(turns, out time)) return "";
            foreach (double s in good) sum += s;
            return ". 번마다 나온 시간이 달라(평균 " + Rules.S(sum / good.Count) + "초) 가운데값은 어림임: 한 번 더 돌려 두 결과를 함께 볼 것";
        }
        // Where that time lies for certain, everything in doubt counted against it.
        static string Certain(List<Turn> turns)
        {
            double least = 0, most = double.MaxValue;
            foreach (var t in turns) if (t.Good) { least = Math.Max(least, t.List.Least); most = Math.Min(most, t.List.Most); }
            string fits = Fits(turns); return fits == "" || least > most ? "" : fits + ", 아무리 어긋나도 " + Rules.S(least) + " ~ " + Rules.S(most) + "초 사이";
        }
        static string Aside(params string[] words)
        {
            var some = new List<string>(); foreach (string w in words) if (w != "") some.Add(w);
            return some.Count == 0 ? "" : "(" + string.Join(", ", some.ToArray()) + ")";
        }
        // Not measured: was it never tried, or did something always come between?
        static string Blurred(List<Turn> turns) { return turns.Count == 0 ? "" : "(" + turns.Count + "번 했지만 셀 수 있는 번이 없음. 번마다의 까닭은 아래 [자세히]에)"; }

        public static string Full(Findings f)
        {
            const string ask = "꽉 찬 방이 몇 초 만에 사라지는지: "; Case now = Of(f);
            if (now == Case.Apart) return ask + "못 잼(두 PC의 Steam 지역이 다름) → 연구가 놓은 1 ~ 1.5초와 약 5만 명을 그대로 둠";
            if (now == Case.Flickers) return ask + "믿을 수 없음. 자리가 있는 우리 방도 " + f.Stood.Count + "번 찾는 가운데 " + f.Missing + "번은 안 나옴(서로 떨어진 때에 " + f.Gaps + "번) → " +
                (f.Cut == Place.Before ? "번호로 고른 방은 늘 왔으므로 글자 필터가 자른 뒤에 걸리는 것은 아니고, Steam이 그때마다 방의 일부만 보거나 그때 흔들린 모양. 다시 돌릴 것"
                    : "글자 필터가 자른 뒤에 걸리거나, Steam이 그때마다 방의 일부만 보는 모양. 고침을 끈 코드의 약 5만 명부터 다시 셈해야 함");
            if (f.FillStays) return "꽉 찬 방이 15초가 지나도 검색에서 사라지지 않음 → 연구가 놓은 1 ~ 1.5초보다 훨씬 김. 이 값으로 모의를 다시 돌려야 함. 그 전에 사람이 들어와서 찬 방도 그런지 계정 셋으로 먼저 볼 것";
            if (Counted(f.Gone) == 0) return ask + "못 잼" + Blurred(f.Gone) + " → 연구가 놓은 1 ~ 1.5초와 약 5만 명을 그대로 둠";
            string what = "꽉 찬 방은 " + Took(f.Gone, x => x.List) + " 만에 검색에서 사라짐" + Aside(Fits(f.Gone)) + " → ";
            switch (now)
            {
                case Case.AllAfter: what += "글자 필터가 자른 뒤에 걸리는 모양이라 이 값만으로는 답을 낼 수 없음"; break;
                case Case.VerySlow: what += "Steam이 몹시 느린 때의 값(연구도 그런 때는 3초로 놓았음). 평소의 값은 다른 시각에 다시 돌려서 낼 것"; break;
                case Case.Few: what += Counted(f.Gone) + "번밖에 못 재서 이것으로는 답을 바꾸지 않음. 고침을 끈 코드의 약 5만 명을 그대로 두고 다시 돌릴 것"; break;
                case Case.Blurred: what += "연구가 돌려 본 값(0.5 · 1 · 1.5초) 가운데 어느 쪽인지 가릴 수 없음" + (Wide(f) ? "(" + Width(f) + ")" : "") + ". 고침을 끈 코드의 답은 약 5만 명을 그대로 두고, 다른 때에 한 번 더 돌려 볼 것"; break;
                case Case.Half: what += "연구가 놓은 1 ~ 1.5초보다 빠름(0.5초 안팎이거나 그보다 빠른 쪽). 고침을 끈 코드의 답이 약 5만 명에서 약 10만 명으로 올라감"; break;
                case Case.Between: what += "연구가 놓은 1초보다 조금 빠름(0.8초 언저리). 고침을 끈 코드의 답은 약 5만 명과 약 10만 명 사이"; break;
                case Case.One: what += "연구가 놓은 1 ~ 1.5초와 비슷함. 고침을 끈 코드의 답은 약 5만 명 그대로"; break;
                default: what += "연구가 놓은 1 ~ 1.5초보다 김. 이 값으로 모의를 다시 돌려야 함(고침을 켠 코드도)"; break;
            }
            return what + Uneven(f.Gone) + Slow(f);
        }

        public static string People(Findings f)
        {
            int came = f.Counts.Count; int[] people = f.People;
            if (came == 0) return "들어가지 않은 방의 사람 수를 Steam이 주는지: 못 잼";
            string count = "한 사람이 있는 방을 " + came + "번 받아 0이 " + people[0] + "번, 1이 " + people[1] + "번, 2 이상이 " + people[2] + "번";
            if (people[1] >= .9 * came)
                return "들어가지 않은 방의 사람 수를 줌(" + count + ") → \"꽉 찬 방 거르기\"가 " + (f.Others[2] > 0 ? "통함. 남의 방은 2명 이상으로도 와서, 늘 1만 주는 것은 아님"
                    : "통할 것으로 보임. 다만 2명 이상인 방을 못 봐서, 늘 1만 주는 것인지는(그러면 효과가 없음) 게임의 기록으로 더 볼 것");
            if (people[0] >= .9 * came)
                return "들어가지 않은 방의 사람 수를 주지 않음(" + count + ") → \"꽉 찬 방 거르기\"는 효과 없음(해는 없음). 방 나눠 보기만으로 10만 명의 열에 아홉이 56초, 15만 명은 62초라, 늘렸을 때의 답이 약 10만 명과 약 15만 명 사이로 내려옴";
            return "들어가지 않은 방의 사람 수가 맞지 않거나 들쭉날쭉함(" + count + ") → \"꽉 찬 방 거르기\"를 믿을 수 없음. 게임의 기록으로 더 볼 것";
        }

        // Of all passes together. When only the last one was whole, that one goes by itself, and the one before it is told of.
        static string PartCount(Findings f)
        {
            Pass last = f.Passes[f.Passes.Count - 1]; bool whole = f.Cut == Place.Before; int[] asked = new int[2], came = new int[2];
            foreach (var p in f.Passes) if (p == last || !whole) for (int i = 0; i < 2; i++) { asked[i] += p.Asked[i]; came[i] += p.Came[i]; }
            return "번호 0은 " + asked[0] + "번 가운데 " + came[0] + "번, 번호 1은 " + asked[1] + "번 가운데 " + came[1] + "번 옴" +
                (whole && f.Passes.Count > 1 ? ". 그 앞에는 " + f.Passes[0].Asked[0] + "번에 " + f.Passes[0].Came[0] + "번과 " + f.Passes[0].Came[1] + "번만 와서 한 번 더 잼" : "");
        }

        public static string Parts(Findings f)
        {
            if (!f.PartsDone) return "방 나눠 보기가 통하는지: 못 잼" + (f.Apart ? "(두 PC의 Steam 지역이 다름)" : f.RoomsUnseen ? "(우리 방이 검색에 아예 나오지 않음)" : "") + " → 연구의 약 15만 명(통할 때)과 약 8만 명(통하지 않을 때)을 그대로 둠";
            string count = PartCount(f); const string look = ". 다만 이 숫자가 지금도 맞는지는 맨 위의 둘째 줄을 볼 것";
            switch (f.Cut)
            {
                case Place.Before: return "방 나눠 보기가 통함(" + count + ") → 늘렸을 때의 답 약 15만 명 쪽" + (Stands(f) ? "" : look);
                case Place.After: return "방 나눠 보기가 통하지 않음(" + count + ". 50개를 달라고 하면 두 방이 다 옴) → 글자 필터가 모두 자른 뒤에 걸리는 모양. 고침을 끈 코드의 약 5만 명부터 다시 셈해야 함";
                case Place.OnlyPart:
                    bool one = f.Passes.TrueForAll(p => p.Always(0) && p.Never(1)) || f.Passes.TrueForAll(p => p.Always(1) && p.Never(0));
                    return "방 나눠 보기가 통하지 않음(" + count + (one ? "" : ": 어느 번호나 들쭉날쭉") + ") → 늘렸을 때의 답은 약 15만 명이 아니라 약 8만 명 쪽" + (Stands(f) ? "" : look) + ". \"가까운 값부터 정렬하기\"도 같은 방법으로 재 볼 것" +
                        (StringsFirst(f) ? "" : ". 모드 · 버전의 글자 필터까지 자른 뒤에 걸리는지는 이 시험으로 못 가림(그렇다면 고침을 끈 코드의 약 5만 명부터 다시 셈해야 함)");
                default: return "방 나눠 보기가 통하는지 가릴 수 없음(" + count + ": 늘 오지도, 늘 한쪽만 오지도 않음) → 연구의 약 15만 명(통할 때)과 약 8만 명(통하지 않을 때)을 그대로 두고 한 번 더 돌려 볼 것";
            }
        }

        static string Tally(Findings f)
        {
            var s = new StringBuilder();
            foreach (var r in f.Rounds) if (r.Older + r.Newer > 0) s.Append(s.Length > 0 ? ", " : "").Append(r.Older).Append(" 대 ").Append(r.Newer);
            return "먼저 만든 방 대 나중 방: " + s;
        }

        public static string Way(Findings f)
        {
            const string guess = ". 방 둘로 본 짐작이라, 방이 50개를 넘을 때의 순서는 출시 뒤에 한 번 더 볼 것";
            switch (f.Way)
            {
                case Order.Oldest: return "방이 많을 때는 가장 오래된 방부터 주는 것으로 보임(" + Tally(f) + ") → 연구가 놓은 나쁜 쪽 그대로" + guess;
                case Order.Newest: return "방이 많을 때는 새 방부터 주는 것으로 보임(" + Tally(f) + ") → 연구가 놓은 것보다 나은 쪽(이것만 나아도 고침을 끈 코드로 약 10만 명)" + guess;
                case Order.Mixed: return "방이 많을 때는 섞어서 주는 것으로 보임(" + Tally(f) + ") → 연구가 놓은 것보다 나은 쪽(이것만 나아도 고침을 끈 코드로 약 10만 명)" + guess;
                case Order.Fixed: return "방이 많을 때는 방마다 정해진 순서로 주는데 만든 때와는 상관없어 보임(" + Tally(f) + ") → 연구가 놓은 것보다 나은 쪽(이것만 나아도 고침을 끈 코드로 약 10만 명)" + guess;
                case Order.Kind: return "방이 많을 때의 순서를 가릴 수 없음: 만든 때가 아니라 방의 종류(공개 · 보이지 않는 방)를 따라 옴(" + Tally(f) + ") → 연구가 놓은 나쁜 쪽(가장 오래된 방부터)을 그대로 둠";
                default: return "방이 많을 때의 순서: 못 잼 → 연구가 놓은 나쁜 쪽(가장 오래된 방부터)을 그대로 둠";
            }
        }

        // Our room comes for one of our strings, and not among fifty without any: strings are looked at before the cut.
        static bool StringsFirst(Findings f) { return f.BareDone && f.OneOurs >= .8 * f.BareTurns && f.BareOurs <= .2 * f.BareTurns; }

        public static string Cut(Findings f)
        {
            const string ask = "글자 필터를 50개로 자르기 전에 거르는지: ";
            if (!f.BareDone) return ask + "못 잼";
            string most = f.BareLeast == f.BareMost ? f.BareMost.ToString() : f.BareLeast + " ~ " + f.BareMost;
            string bare = "조건 없이 찾으면 방 " + most + "개가 오고, 그 안에 우리 방은 " + f.BareTurns + "번 가운데 " + f.BareOurs + "번. 우리 글자 필터 하나를 더하면 " + f.BareTurns + "번 가운데 " + f.OneOurs + "번";
            if (StringsFirst(f)) return "글자 필터는 자르기 전에 걸림(" + bare + ") → 연구가 놓은 그대로";
            if (f.OneOurs >= .8 * f.BareTurns) return ask + "이 방법으로는 가릴 수 없음(" + bare + ": 거르지 않아도 우리 방이 오는 때) → 방 나눠 보기의 결과로 볼 것";
            if (f.Cut == Place.After) return "글자 필터가 자른 뒤에 걸리는 모양(" + bare + ") → 고침을 끈 코드의 약 5만 명부터 다시 셈해야 함";
            // Cut first, the room the two PCs talk in would hardly have been found either: that search goes by our strings as well.
            if (f.BareOurs == 0 && f.OneOurs == 0) return ask + "가릴 수 없음(" + bare + ". 두 PC가 이야기하는 방은 글자 필터로 찾았으므로 자른 뒤에 걸린다고 볼 수도 없음) → 연구가 놓은 그대로 두고, 결과 파일 둘을 만든 사람에게 보일 것";
            return ask + "가릴 수 없음(" + bare + ")";
        }

        // A room whose match began. The door alone stands in for it when that was not measured: with the data too it can only go sooner.
        public static string Door(Findings f)
        {
            if (f.Flickers) return "경기를 시작한 방이 몇 초 만에 사라지는지: 믿을 수 없음(자리가 있는 방도 나왔다 안 나왔다 해서)";
            double both = Findings.Time(f.Begun), door = Findings.Time(f.Shut); bool begun = f.BegunStays || !double.IsNaN(both);
            string room = begun ? "경기를 시작한 방" : "문만 닫은 방";
            if (begun ? f.BegunStays : f.DoorStays) return room + "이 15초가 지나도 검색에서 사라지지 않음 → 연구가 놓은 것보다 훨씬 김. 모의를 다시 돌려야 함";
            double m = begun ? both : door;
            if (double.IsNaN(m)) return "경기를 시작한 방이 몇 초 만에 사라지는지: 못 잼" + Blurred(f.Begun.Count > 0 ? f.Begun : f.Shut);
            // The game has to write to shut a room, too: what the writing waits at the host's PC belongs to this time (not to a full room's).
            double held = f.Held; m += held;
            string what = room + "은 " + Took(begun ? f.Begun : f.Shut, x => x.List) + " 만에 검색에서 사라짐" +
                Aside(Fits(begun ? f.Begun : f.Shut), !begun ? "" : f.DoorStays ? "문만 닫으면 15초가 지나도 안 사라짐" : double.IsNaN(door) ? "" : "문만 닫으면 " + Rules.S(door) + "초",
                    held >= .05 ? "여기에 방장이 바꾼 것이 Steam에 닿기까지 " + Rules.S(held) + "초가 더 붙어 모두 " + Rules.S(m) + "초" : "") + " → ";
            double least = m - Either(f), most = m + Words(f) + Either(f);
            if (least > Rules.Longer) what += "연구가 돌려 본 1 ~ 1.5초보다 김. 모의를 다시 돌려야 함";
            else if (most > Rules.Longer || least < Rules.AtOnce && most >= Rules.AtOnce) what += "곧바로인지 늦는 쪽인지 가릴 수 없음. 어느 쪽이든 답 둘(약 5만 명 · 약 15만 명)은 그대로";
            else if (m < Rules.AtOnce) what += "연구의 표가 놓은 것(곧바로 사라짐)에 가까움. 답은 그대로";
            else what += "꽉 찬 방처럼 늦게 사라지는 쪽. 답 둘(약 5만 명 · 약 15만 명)은 그대로이고, 고침을 끈 코드의 한계만 약 6만 5천 명까지 내려옴" + (begun ? "" : ". 다만 게임은 문을 닫으며 방 데이터도 함께 바꾸므로 실제는 더 빠를 수 있음");
            return what + Uneven(begun ? f.Begun : f.Shut) + Slow(f);
        }

        // The news of a room in the answers are older than in anything the study ran (at the most as late as a full room goes).
        static bool Old(Findings f) { return f.InfoStays || Older(f) && Findings.Good(f.Info, x => x.Data).Count >= Rules.EnoughTurns; }
        static bool Older(Findings f) { return Findings.Middle(Findings.Good(f.Info, x => x.Data)) - Either(f) > (VerySlow(f) ? Rules.VerySlowLonger : Rules.Longer); }

        public static string Info(Findings f)
        {
            const string old = " → 연구가 돌려 본 것(가장 낡아야 꽉 찬 방이 사라지는 1 ~ 1.5초만큼)보다 낡음. 이 값으로 모의를 다시 돌려야 함(고침을 켠 코드도)";
            var good = Findings.Good(f.Info, x => x.Data);
            if (f.InfoStays) return "답에 실린 방 정보는 바뀐 지 15초가 지나도 옛것" + old;
            if (good.Count == 0) return "답에 실린 방 정보가 얼마나 새것인지: 못 잼" + Blurred(f.Info);
            double m = Findings.Middle(good), full = Lag(f.Gone);
            string what = "답에 실린 방 정보는 바뀐 지 " + Took(f.Info, x => x.Data) + " 뒤부터 새것";
            if (Older(f)) return what + (Old(f) ? old : " → 연구가 돌려 본 것(가장 낡아야 꽉 찬 방이 사라지는 1 ~ 1.5초만큼)보다 낡아 보이지만, " + good.Count + "번밖에 못 재서 이것으로는 답을 바꾸지 않음. 다시 돌릴 것");
            what += " → ";
            if (double.IsNaN(full)) return what + (m < Rules.AboutHalf ? "연구가 놓은 것(답을 만드는 순간의 값)에 가까움" : "연구가 놓은 것(답을 만드는 순간의 값)보다 늦음");
            if (m <= Math.Max(.35, full * .6)) return what + "꽉 찬 방이 사라지는 것보다 먼저. 연구가 놓은 것(답을 만드는 순간의 값)에 가까움";
            return what + "꽉 찬 방이 사라지는 것과 비슷하게 늦음. 꽉 찬 방이 빨리 사라질 때만 대기가 달라짐(10만 명의 열에 아홉이 31초가 아니라 56초). 사람 수까지 이만큼 낡았어도 늘렸을 때의 약 15만 명은 1분 안";
        }

        public static string Speed(Findings f)
        {
            if (f.Searched.Count == 0) return "Steam이 답하는 빠르기: 못 잼";
            double m = Findings.Middle(f.Searched);
            string like = m < Rules.Measured ? "연구의 '실측 속도'(검색 0.2 ~ 0.3초)와 비슷함" : m < Rules.VerySlow ? "연구의 '중간' · '이전 가정'(검색 0.3 ~ 1초)과 비슷함" : "연구의 '아주 느린 Steam'(검색 1 ~ 3.5초)에 가까움. 다른 시각에 한 번 더 돌려 볼 것";
            return "Steam의 답은 검색 " + Three(f.Searched) + (f.Made.Count > 0 ? ", 방 만들기 " + Three(f.Made) : "") + (f.Entered.Count > 0 ? ", 입장 " + Three(f.Entered) : "") + " → " + like;
        }
        static string Three(List<double> v) { return Rules.S2(Findings.Middle(v)) + "초(열에 아홉 " + Rules.S2(Findings.Share(v, .9)) + "초, 가장 긴 " + Rules.S2(Findings.Share(v, 1)) + "초)"; }

        // ---- the numbers ----

        static void Details(Findings f, StringBuilder t)
        {
            t.AppendLine("[자세히]");
            t.AppendLine("시간은 모두 찾는 쪽(B) PC의 시계로 잼. 0초는 여는 쪽이 바꾼 것이 Steam에 닿은 때: 여는 쪽은 방을 바꾸는 순간 두 PC가 이야기하는 방에도 같은 번호를 쓰고, 찾는 쪽은 그 번호가 온 때에서 신호가 오간 시간의 1/4(Steam에서 B까지 오는 길)을 뺌.");
            t.AppendLine("Steam은 방장이 바꾼 것을 잠깐 모았다가 보내므로, 채팅으로 하는 \"바꿨다\"는 말이 그보다 먼저 옴. 그만큼은 사람이 들어와서 차는 방에는 없는 늦음이라 시간에 넣지 않고 \"나\"에 따로 적음.");
            t.AppendLine("검색 하나는 보낸 때와 답이 온 때의 가운데에 방을 본 것으로 침. \"1.1초(0.8 ~ 1.4)\"는 0.8초에 본 검색에는 아직 그대로였고 1.4초에 본 검색부터 바뀌어 있었다는 뜻.");
            t.AppendLine("결론은 \"모두에 맞는 값\"으로 냄. 각 번의 구간이 모두 겹치는 곳의 가운데라 가운데값보다 정확함. 겹치는 곳이 없으면(번마다 시간이 다르면) 가운데값으로 냄.");
            t.AppendLine();

            t.AppendLine("가. Steam이 답하는 빠르기(절반이 이 안 · 열에 아홉이 이 안 · 가장 긴 것)");
            SpeedRow(t, "검색", f.Searched, f.SearchesLost, "0.27 · 0.47초");
            SpeedRow(t, "방 만들기(여는 쪽 PC)", f.Made, f.RoomsLost, "0.27 · 0.39초");
            SpeedRow(t, "이야기 방 입장", f.Entered, f.EntriesLost, "0.27 · 0.44초");
            if (f.NewRooms.Count > 0) t.AppendLine("  새로 연 방이 검색에 처음 나오기까지: 가운데값 " + Rules.S(Findings.Middle(f.NewRooms)) + "초(" + f.NewRooms.Count + "번. 연구가 놓은 값 0.5 · 1 · 1.5초)");
            t.AppendLine();

            t.AppendLine("나. 꽉 찬 방(정원 2 → 1 → 2, VALIDATION R1196의 2번)");
            Turns(t, "사라지기까지", f.Gone, x => x.List);
            if (Certain(f.Gone) != "") t.AppendLine("    " + Certain(f.Gone));
            Turns(t, "자리가 난 뒤 다시 나오기까지", f.Back, x => x.List);
            if (f.FullPlain > 0)
                t.AppendLine("  빈자리 필터를 빼고 찾은 검색: 사라진 뒤 " + f.FullPlain + "번 가운데 " + f.FullPlainSeen + "번 꽉 찬 방이 옴" + (f.FullPlainSeen > 0 ? ". 답에 실린 사람 수는 " + Set(f.FullPeople) + ", 정원은 " + Set(f.FullLimits) : " → 필터를 빼도 꽉 찬 방은 주지 않음"));
            if (f.Signals.Count > 0)
                t.AppendLine("  신호(바꿔 → 바꿨다)가 오간 시간: 가운데값 " + Rules.S2(Findings.Middle(f.Signals)) + "초, 가장 긴 " + Rules.S2(Findings.Share(f.Signals, 1)) + "초. 이 결과 글의 시간은 많아야 이것과 검색 하나의 절반을 더한 만큼까지 틀릴 수 있음");
            if (f.Helds.Count > 0)
                t.AppendLine("  바꾼 것이 Steam에 닿기까지 \"바꿨다\"는 말보다 더 걸린 시간: 가운데값 " + Rules.S2(f.Held) + "초, 가장 긴 " + Rules.S2(Math.Max(0, Findings.Share(f.Helds, 1))) + "초(위의 시간에 넣지 않음)" + (f.Ahead ? ". 바뀐 방이 바꾼 번호보다 먼저 보인 번이 있어, 이만큼은 더 길 수도 있음" : ""));
            t.AppendLine();

            t.AppendLine("다. 들어가지 않은 방의 사람 수(찾는 쪽은 재는 방에 한 번도 들어가지 않음)");
            int[] people = f.People;
            t.AppendLine("  재는 방(여는 쪽 혼자, 맞는 값 1): 0이 " + people[0] + "번, 1이 " + people[1] + "번, 2 이상이 " + people[2] + "번");
            if (f.Others[0] + f.Others[1] + f.Others[2] > 0) t.AppendLine("  조건 없이 찾아서 온 남의 방: 0이 " + f.Others[0] + "개, 1이 " + f.Others[1] + "개, 2 이상이 " + f.Others[2] + "개");
            if (f.BeenIn[0] + f.BeenIn[1] + f.BeenIn[2] > 0) t.AppendLine("  들어갔다 나온 방(이야기 방, 맞는 값 1): 0이 " + f.BeenIn[0] + "번, 1이 " + f.BeenIn[1] + "번, 2 이상이 " + f.BeenIn[2] + "번");
            t.AppendLine("  사람이 드나들 때 이 수가 얼마나 늦게 바뀌는지는 못 잼(계정이 셋 있어야 함). 아래의 '답에 실린 정원'이 그 대신");
            t.AppendLine();

            t.AppendLine("라. 문 닫은 방과 경기를 시작한 방(게임은 경기를 시작할 때 방 데이터를 바꾸고 문을 닫음)");
            Turns(t, "문만 닫은 뒤 사라지기까지", f.Shut, x => x.List);
            Turns(t, "문을 연 뒤 다시 나오기까지", f.Open, x => x.List);
            Turns(t, "경기를 시작한 것처럼 바꾼 뒤 사라지기까지", f.Begun, x => x.List);
            if (Certain(f.Begun) != "") t.AppendLine("    " + Certain(f.Begun));
            Turns(t, "경기 전으로 되돌린 뒤 다시 나오기까지", f.Undone, x => x.List);
            t.AppendLine();

            t.AppendLine("답에 실린 방 정보(방은 내내 자리가 있고, 번호와 정원만 바꿈)");
            Turns(t, "새 번호가 보이기까지", f.Info, x => x.Data);
            Turns(t, "새 정원이 보이기까지", f.Info, x => x.Limit);
            Turns(t, "꽉 차서 사라지기 전에 새 정원을 본 때", f.Gone, x => x.Limit);
            t.AppendLine();

            t.AppendLine("마. 방 나눠 보기(번호가 다른 방 둘을 열고 한 개만 달라고 함, VALIDATION R1196의 3번 ②)");
            foreach (var p in f.Passes) t.AppendLine("  번호 0은 " + p.Asked[0] + "번 가운데 " + p.Came[0] + "번, 번호 1은 " + p.Asked[1] + "번 가운데 " + p.Came[1] + "번 옴");
            if (f.Passes.Count == 0) t.AppendLine("  못 잼"); else if (!f.PartsDone) t.AppendLine("  끝까지 못 해서 결론에는 쓰지 않음");
            t.AppendLine();

            t.AppendLine("바. 번호 없이 한 개만 달라고 하면 어느 방이 오나(VALIDATION R1196의 4번)");
            foreach (var r in f.Rounds)
                t.AppendLine("  " + r.Number + "째 판(" + (r.PublicFirst ? "공개 방 먼저, 보이지 않는 방 나중" : "보이지 않는 방 먼저, 공개 방 나중") + "): 먼저 만든 방 " + r.Older + "번, 나중 방 " + r.Newer + "번" + (r.Nothing > 0 ? ", 안 옴 " + r.Nothing + "번" : ""));
            if (f.Rounds.Count == 0) t.AppendLine("  못 잼");
            t.AppendLine();

            t.AppendLine("사. 조건 없이 찾기(VALIDATION R1196의 3번 ①)");
            t.AppendLine(f.BareDone ? "  조건 없이: 방 " + (f.BareLeast == f.BareMost ? "" : f.BareLeast + " ~ ") + f.BareMost + "개, 우리 방은 " + f.BareTurns + "번 가운데 " + f.BareOurs + "번 · 글자 필터 하나를 더하면 " + f.BareTurns + "번 가운데 " + f.OneOurs + "번" : "  못 잼");
            t.AppendLine();
            t.AppendLine("이 시험으로 모르는 것: 사람이 들어와서 찬 방도 똑같은 시간에 사라지는지(여기서는 정원을 2에서 1로 줄여 꽉 차게 했음), 사람이 몰린 날의 빠르기, 몇 번부터 \"너무 잦다\"고 막는지(일부러 찾지 않음), 방이 정말 50개를 넘을 때의 순서, 우리 App ID에서도 같은지.");
        }

        static void SpeedRow(StringBuilder t, string what, List<double> v, int lost, string others)
        {
            t.AppendLine("  " + what + ": " + (v.Count == 0 ? "못 잼" : Rules.S2(Findings.Middle(v)) + " · " + Rules.S2(Findings.Share(v, .9)) + " · " + Rules.S2(Findings.Share(v, 1)) + "초(" + v.Count + "번)") +
                (lost > 0 ? ", 답이 없거나 실패 " + lost + "번" : "") + " [다른 게임들의 공개 기록 " + others + "]");
        }
        static void Turns(StringBuilder t, string what, List<Turn> turns, Func<Turn, Span> span)
        {
            var good = Findings.Good(turns, span);
            if (turns.Count == 0) { t.AppendLine("  " + what + ": 못 잼"); return; }
            bool never = turns.TrueForAll(x => x.Spoiled == null && span(x) == null);
            t.AppendLine("  " + what + ": " + (never ? "15초가 지나도 한 번도 못 봄" : good.Count == 0 ? "셀 수 있는 번이 없음" : Took(turns, span) + ", " + good.Count + "번"));
            var row = new StringBuilder("   ");
            foreach (var x in turns)
            {
                var s = span(x);
                row.Append(row.Length > 3 ? " · " : " ").Append(x.Spoiled != null ? "뺌(" + x.Spoiled + ")" : s == null ? "못 봄" : Rules.S(s.Middle) + "초(" + Rules.S(s.From) + " ~ " + Rules.S(s.To) + ")" + (s.Broken || x.Asked > 1 ? "*" : ""));
            }
            t.AppendLine(row + (row.ToString().IndexOf('*') >= 0 ? " (*: 그사이 답이 안 온 검색이나 못 들은 신호가 있어 세지 않음)" : ""));
        }
        static string Set(List<int> values)
        {
            var seen = new SortedDictionary<int, int>();
            foreach (int v in values) { int n; seen.TryGetValue(v, out n); seen[v] = n + 1; }
            var s = new StringBuilder();
            foreach (var p in seen) s.Append(s.Length > 0 ? ", " : "").Append(p.Key).Append("이 ").Append(p.Value).Append("번");
            return s.ToString();
        }
    }
}
