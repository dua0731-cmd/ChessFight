using System;
using System.Collections.Generic;

namespace SteamLobbyProbe
{
    // One answer of a search during a turn, and what it said of the room that is measured.
    sealed class Look
    {
        public double Sent, Came; public int Misses, Got;       // Misses: tries just before this one that got no answer
        public bool Seats = true, World, Seen; public int People, Limit; public string Number;     // Seats: with the filter for a free seat; World: from everywhere, not from near by
        // When Steam looked at its rooms for this answer: somewhere on the way, so the middle of it.
        public double At { get { return (Sent + Came) / 2; } }
    }

    // Between which two moments something was noticed: the last search with the old state, the first with the new one.
    sealed class Span
    {
        public double From, To; public bool Broken, Early;      // Broken: a search in between got no answer; Early: the new state was here well before the word that Steam has it
        public double Least, Most;                              // the same, everything in doubt: a search looked at any moment on its way, the change was made at any moment since "change it" was first said
        public double Middle { get { return (From + To) / 2; } }
    }

    // One change of the room by A, and the answers B got around it.
    //
    // Zero is when B hears that the change is at Steam (Talk.News). It was there one way earlier, from Steam to B; Signal is how long
    // "change it" and "changed" took in the chat, four such ways: B to Steam, Steam to A, A to Steam, Steam to B. From the change to
    // the first search that knows of it is Steam's own delay, the study's number. It can be off by as much as the signal took, no more.
    //
    // "Changed" itself is mostly here before Zero, by Held: so long the change lay at A's PC, since Steam gathers what the owner of a
    // room writes. That is no part of the delay: a room that people walk into, as in the game, has nothing to wait for.
    sealed class Turn
    {
        public int Number; public string OldNumber = "", NewNumber = ""; public int OldLimit, NewLimit;        // the limits: 0 where this turn changes none
        public bool Vanishes;                                   // the room is to go from the list, not to come back to it
        public readonly List<Look> Looks = new List<Look>();
        public double First = -1, Zero = -1, Signal, Held, Noticed = -1; public int Asked = 1;     // First: "change it" was said; Noticed: the first answer with the new state came
        public string Spoiled;                                  // why this turn does not count
        public Span List, Data, Limit;                          // null: never noticed (in this turn)
        public bool Ahead;                                      // the change was at Steam before its number was: Zero may be too late, by up to Held
        public bool Good { get { return Clear(List); } }
        // Nothing went wrong, the word was heard the first time it was said, and no search in between was lost.
        public bool Clear(Span s) { return Spoiled == null && s != null && !s.Broken && Asked <= 1; }

        public void Judge(bool byList)
        {
            Data = Notice(l => !l.Seen ? null : (bool?)(l.Number == NewNumber));
            // (A limit that comes with a number from before the last change is news of an earlier turn, whatever it says.)
            Limit = NewLimit <= 0 ? null : Notice(l => !l.Seen || l.Limit == 0 ? null : (bool?)(l.Limit == NewLimit && (l.Number == NewNumber || l.Number == OldNumber)));
            List = byList ? Notice(l => !l.Seats ? null : (bool?)(l.Seen != Vanishes)) : Data;
            if (List != null) Noticed = Zero - Signal / 4 + List.To;
            // The news of the room overtook the word of them, which has the same way to go; or the new limit came with the old number.
            foreach (var s in new[] { List, Data, Limit }) Ahead |= s != null && s.Early;
            foreach (var l in Looks) Ahead |= l.Seen && NewLimit > 0 && NewLimit != OldLimit && l.Limit == NewLimit && l.Number == OldNumber;
        }
        // The last time the answers went over from the old state to the new one. `known`: true new, false old, null does not tell.
        Span Notice(Func<Look, bool?> known)
        {
            Look last = null, first = null; bool broken = false, brokenHere = false;
            foreach (var l in Looks)
            {
                if (l.Misses > 0) brokenHere = true;
                bool? now = known(l);
                if (now == null) continue;
                if (now == false) { last = l; first = null; brokenHere = false; }
                else if (first == null) { first = l; broken = brokenHere; }
            }
            if (first == null) return null;
            double changed = Zero - Signal / 4, from = last == null ? 0 : Math.Max(0, last.At - changed);
            return new Span
            {
                From = from, To = Math.Max(from, first.At - changed), Broken = broken, Early = first.Came < Zero - Math.Max(.1, Signal / 2),
                Least = last == null ? 0 : Math.Max(0, last.Sent - Zero), Most = Math.Max(0, first.Came - First)
            };
        }
    }

    // Twenty (or three) times "only one, please" with two rooms open.
    sealed class Round { public int Number, Older, Newer, Nothing; public bool PublicFirst, Long; public int Asked { get { return Older + Newer + Nothing; } } }

    // Ten times each, by turns: one room, please, of part number 0 or 1. Was it ours?
    sealed class Pass
    {
        public readonly int[] Asked = new int[2], Came = new int[2];
        public bool Always(int part) { return Asked[part] > 0 && Came[part] >= .85 * Asked[part]; }
        public bool Never(int part) { return Asked[part] > 0 && Came[part] <= .15 * Asked[part]; }
        // The rooms are cut to the number asked for before the strings are looked at, or after? Two rooms that both come when fifty are
        // asked for tell it. That a room of ours never came at all does not: there are other reasons for that.
        public Place Cut
        {
            get
            {
                if (Always(0) && Always(1)) return Place.Before;
                if (Never(0) && Never(1)) return Place.After;
                // Cut first, one of two rooms goes: every other search at best. Well above that is neither the one nor the other.
                return Came[0] + Came[1] <= .65 * (Asked[0] + Asked[1]) ? Place.OnlyPart : Place.Unknown;
            }
        }
    }

    // Once without any string and once with a single one of ours: how many rooms came, and was ours among them?
    sealed class Plain { public double Came; public int Rooms; public bool Ours, OneOurs; }

    enum Place { Unknown, Before, OnlyPart, After }
    enum Order { Unknown, Oldest, Newest, Kind, Fixed, Mixed }

    // Everything B found out. The report is made from this alone.
    sealed class Findings
    {
        // Full and not full any more; the news in the answers; the door shut and opened; a match begun (door and data) and undone.
        public readonly List<Turn> Gone = new List<Turn>(), Back = new List<Turn>(), Info = new List<Turn>(), Shut = new List<Turn>(), Open = new List<Turn>(), Begun = new List<Turn>(), Undone = new List<Turn>();
        public readonly List<double> Searched = new List<double>(), Made = new List<double>(), Entered = new List<double>(), NewRooms = new List<double>(), Signals = new List<double>(), Helds = new List<double>();
        public IEnumerable<List<Turn>> Turns { get { return new[] { Gone, Back, Info, Shut, Open, Begun, Undone }; } }
        public int SearchesLost, RoomsLost, EntriesLost;
        public bool FillStays, DoorStays, BegunStays, InfoStays;        // the room was still in the answers (or their news of it still the old one) when the turn's time was over

        // How long a change lay at A's PC before Steam had it. And were there turns in which the room had changed before its number did?
        public double Held { get { return Helds.Count == 0 ? 0 : Math.Max(0, Middle(Helds)); } }
        public bool Ahead { get { int n = 0; foreach (var turns in new[] { Gone, Back, Info }) foreach (var t in turns) if (t.Spoiled == null && t.Ahead) n++; return n >= 2; } }

        // The searches with our strings while a room stood open with a place free all the time (the measured one; the pair, once both
        // had come): all of them should give it. If many do not (and some do), a room that is not in an answer says nothing about being
        // full. It must be missing again and again: several times running is one gap, a moment's trouble at Steam or on the line.
        public readonly List<Look> Stood = new List<Look>();
        public int Missing { get { int n = 0; foreach (var l in Stood) if (!l.Seen) n++; return n; } }
        public int Gaps
        {
            get
            {
                int n = 0; double since = double.MinValue; bool there = true;
                foreach (var l in Stood) { if (!l.Seen && there && l.At - since >= Rules.GapApart) { n++; since = l.At; } there = l.Seen; }
                return n;
            }
        }
        public bool Flickers { get { return Gaps >= Rules.Gaps && Missing >= Rules.GapShare * Stood.Count && Missing < Stood.Count; } }

        // How many people an answer gave a room with one person in it that B has never been in, and when: 0, 1, more.
        public readonly List<KeyValuePair<double, int>> Counts = new List<KeyValuePair<double, int>>();
        public int[] People { get { var n = new int[3]; foreach (var c in Counts) n[Math.Min(2, Math.Max(0, c.Value))]++; return n; } }
        // The same of the rooms of others (App ID 480 is shared by everybody who tries Steam out), and of the talk room, seen from outside.
        public readonly int[] Others = new int[3], BeenIn = new int[3];
        public int FullPlain, FullPlainSeen; public readonly List<int> FullPeople = new List<int>(), FullLimits = new List<int>();     // searches without the seat filter while the room was full
        public int Guests;                                      // so often somebody walked into the measured room

        public readonly List<Plain> Plains = new List<Plain>();
        public bool BareDone { get { return Plains.Count >= 3; } }
        public int BareTurns { get { return Plains.Count; } }
        public int BareMost { get { int n = 0; foreach (var p in Plains) n = Math.Max(n, p.Rooms); return n; } }
        public int BareLeast { get { int n = int.MaxValue; foreach (var p in Plains) n = Math.Min(n, p.Rooms); return n; } }
        public int BareOurs { get { int n = 0; foreach (var p in Plains) if (p.Ours) n++; return n; } }
        public int OneOurs { get { int n = 0; foreach (var p in Plains) if (p.OneOurs) n++; return n; } }

        public bool Apart;                                      // the two PCs are in different regions of Steam's: a search near by gives nothing of A's
        public bool RoomsUnseen;                                // rooms of ours stood open for half a minute and no search with our strings gave them, nor one of the whole world
        // Both rooms every time: that cannot come by luck, and one pass is enough. Anything else would change the study's answer, and a few
        // seconds in which Steam gave nothing look just like it: then there is a second pass, and it has to say the same.
        public bool PartsDone; public readonly List<Pass> Passes = new List<Pass>();
        public Place Cut
        {
            get
            {
                if (!PartsDone || Passes.Count == 0) return Place.Unknown;
                Place last = Passes[Passes.Count - 1].Cut;
                return last == Place.Before || Passes.TrueForAll(p => p.Cut == last) ? last : Place.Unknown;
            }
        }
        public readonly List<Round> Rounds = new List<Round>();

        public readonly List<string> Skipped = new List<string>();
        public string TooMany;

        // What was seen of the measured room after this does not count: somebody had walked in by then, or A's PC may have been gone.
        public void Forget(double after)
        {
            Stood.RemoveAll(l => l.Came > after); Plains.RemoveAll(p => p.Came > after); Counts.RemoveAll(c => c.Key > after);
        }

        // The turns that count, each by the middle of its span. A blurred one (Turn.Clear) is shown in the report and never counted.
        public static List<double> Good(List<Turn> turns, Func<Turn, Span> what)
        {
            var clean = new List<double>();
            foreach (var t in turns) { Span s = what(t); if (t.Clear(s)) clean.Add(s.Middle); }
            return clean;
        }

        // Every turn names the two moments its time lies between. If the room takes the same time every turn, that time is where all
        // of them overlap, and the middle of the overlap is about twice as close to it as the middle of the turns. (Half of what
        // the signal took on either side: a turn whose signal was slow has less of a say.) False: no single time fits them.
        public static bool Same(List<Turn> turns, out double time) { double from, to; int n = Overlap(turns, .5, out from, out to); time = (from + to) / 2; return n >= 2 && from <= to; }
        static int Overlap(List<Turn> turns, double words, out double from, out double to)
        {
            int n = 0; from = 0; to = double.MaxValue;
            foreach (var t in turns) if (t.Good) { from = Math.Max(from, t.List.From - words * t.Signal); to = Math.Min(to, t.List.To + words * t.Signal); n++; }
            return n;
        }
        // With few turns, or long searches, the overlap itself can be a second wide: then its middle says little.
        public static bool Wide(List<Turn> turns, out double from, out double to) { return Overlap(turns, 0, out from, out to) >= 2 && to - from >= Rules.Step; }
        // The time that the conclusions go by: the one that fits every turn, or the middle turn's where there is none.
        public static double Time(List<Turn> turns) { double time; return Same(turns, out time) ? time : Middle(Good(turns, t => t.List)); }

        // Which of two rooms comes when only one is asked for.
        public Order Way
        {
            get
            {
                int older = 0, newer = 0, publics = 0, hidden = 0, rounds = 0, longs = 0, torn = 0;
                foreach (var r in Rounds)
                {
                    int came = r.Older + r.Newer;
                    if (came == 0) continue;
                    if (r.Long) longs++;
                    bool old = r.Older >= .9 * came, young = r.Newer >= .9 * came;
                    if (!old && !young) { torn += r.Long ? 2 : 1; continue; }       // one short round that is not of one mind is no proof yet
                    rounds++;
                    if (old) older++; else newer++;
                    if (old == r.PublicFirst) publics++; else hidden++;
                }
                if (longs < 2) return Order.Unknown;
                if (torn >= 2) return Order.Mixed;
                return older == rounds ? Order.Oldest : newer == rounds ? Order.Newest : publics == rounds || hidden == rounds ? Order.Kind : Order.Fixed;
            }
        }
        public static double Middle(List<double> values) { return Share(values, .5); }
        // The middle one (of an even number: between the two), or the one that so many are not above.
        public static double Share(List<double> values, double share)
        {
            var v = new List<double>(values); v.Sort();
            if (v.Count == 0) return double.NaN;
            if (share == .5) return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
            return v[Math.Min(v.Count - 1, Math.Max(0, (int)Math.Ceiling(share * v.Count) - 1))];
        }
    }
}
