// Scenes for the switches of improve.patch that the repository's own session tests do not play (Test-Improve.ps1). Most are played
// twice, as the game is now and with the switch on, so that they also show that the fault is there to be mended.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChessFight.Network;
using Steamworks;

public static partial class SessionFlowTests
{
    static readonly Dictionary<string, object> asBuilt = typeof(Improve).GetFields().Where(f => f.IsStatic && !f.IsInitOnly && !f.IsLiteral).ToDictionary(f => f.Name, f => f.GetValue(null));
    // Every switch as it was built (off), then these: "Name=value".
    public static void Switches(params string[] on)
    {
        foreach (var kv in asBuilt) typeof(Improve).GetField(kv.Key).SetValue(null, kv.Value);
        foreach (string s in on)
        {
            var p = s.Split('='); var f = typeof(Improve).GetField(p[0]); if (f == null || p.Length != 2) throw new Exception("no switch " + s);
            f.SetValue(null, f.FieldType == typeof(bool) ? (object)(p[1] == "1") : f.FieldType == typeof(int) ? (object)int.Parse(p[1], CultureInfo.InvariantCulture) : float.Parse(p[1], CultureInfo.InvariantCulture));
        }
    }
    static void Scene(string name, Action<bool> play, params string[] on)
    {
        Test("now: " + name, () => { Switches(); play(false); });
        Test("with " + string.Join(" ", on) + ": " + name, () => { Switches(on); play(true); });
        Switches();
    }
    static float Moment => UnityEngine.Time.realtimeSinceStartup;
    static int Joins(SteamSession c) => FakeSteam.JoinCount.TryGetValue(c.Self, out int n) ? n : 0;
    static string DataOf(ulong room, string key) => FakeSteam.Lobbies.TryGetValue(room, out var l) && l.Data.TryGetValue(key, out var v) ? v : null;

    // A party of three (clients 0 - 2, 0 leads) and solos in one public waiting room of six a side.
    static SteamSession PartyOfThree(int solos)
    {
        Setup(3 + solos, i => new SteamSession("r", false)); JoinParty(1, 0); JoinParty(2, 0);
        for (int i = 3; i < clients.Count; i++) { var x = clients[i]; As(x, () => x.FindMatch()); Step(20); }
        var a = clients[0]; As(a, () => a.FindMatch()); Step(30);
        Check(a.Match != 0 && clients.All(c => c.Match == a.Match) && a.Roster.Count == clients.Count, "the room did not gather"); return a;
    }
    static void MemberLeavesAlone(bool cancels)
    {
        var a = PartyOfThree(2); var member = clients[2]; ulong room = a.Match; var host = clients.First(c => c.IsHost);
        if (cancels) As(member, member.Cancel);
        else { for (int i = 0; i < 14; i++) { float s = i * .3f; As(host, () => host.ReportPeerSilence(member.Self, s)); Step(1); } As(host, () => host.ReportPeerSilence(member.Self, 0)); }
        for (int i = 0; i < 240; i++) { Step(1); Check(a.Match == room && clients[1].Match == room, "the party left a good room because one of it had gone by itself (R644)"); if (cancels) Check(i < 8 || member.Match == 0, "the member who called it off was pulled back"); }
    }
    // Three a side: a party of two whose second member comes in after the room lost its host, and with it the party's record of seats.
    // The last two seats are then filled one after the other (the leader sees a roster without its member in time) or by one party.
    static void LateMember(bool pair, bool stays)
    {
        Setup(8, i => new SteamSession("r", false)); foreach (var c in clients) c.LocalFitness = 500;
        SteamSession a = clients[0], late = clients[1], h = clients[2], n1 = clients[6], n2 = clients[7]; JoinParty(1, 0); if (pair) JoinParty(7, 6);
        foreach (var c in clients.ToArray()) if (c != late && !(pair && c == n2)) { var x = c; As(x, () => x.SetSize(3)); }
        for (int i = 2; i < 6; i++) { var x = clients[i]; As(x, () => x.FindMatch()); Step(20); }
        As(a, () => a.FindMatch()); for (int i = 0; i < 80 && !(a.Match != 0 && a.Roster.ContainsKey(a.Self)); i++) { Step(1); if (late.Match == 0 && !Paused.Contains(late) && a.Match != 0 && a.Match == h.Match) Pause(late); }
        Check(Paused.Contains(late), "the member was not late"); ulong room = a.Match;
        FakeSteam.Lobbies[room].Data.Remove("resv"); PowerOff(h); FakeSteam.Crash(h.Self); Step(4); Resume(); Step(10);
        As(n1, () => n1.FindMatch()); if (!pair) { Step(12); As(n2, () => n2.FindMatch()); }
        bool torn = false; for (int i = 0; i < 60; i++) { Step(1); torn |= a.Started && !late.Started && a.Match == room; }
        Check(torn != stays, stays ? "the leader went into the match without its member" : "the fault is not there any more: the switch is not needed (or does more than is written)");
        if (stays) Check(a.Match != 0 && a.Match == late.Match, "the party is not together");
    }
    // A member has just come in and has found itself on the roster (a seat of an earlier visit); the host is seating the party anew,
    // and one roster written before the member was in the room goes by. (Written by hand: this Steam has no delays.)
    static void OneRosterWithoutIt(bool on, bool forGood)
    {
        Setup(3, i => new SteamSession("r", false)); JoinParty(1, 0); SteamSession a = clients[0], b = clients[1], h = clients[2];
        As(h, () => h.FindMatch()); Step(30); As(a, () => a.FindMatch()); for (int i = 0; i < 80 && !(b.Match != 0 && b.Roster.ContainsKey(b.Self)); i++) Step(1);
        ulong room = a.Match; Check(room != 0 && b.Match == room && h.Match == room && b.Roster.ContainsKey(b.Self), "the party did not come in"); Pause(h);
        var data = FakeSteam.Lobbies[room].Data; string seated = data["roster"], without = System.Text.RegularExpressions.Regex.Replace(seated, "\\{[^{}]*" + b.Self + "[^{}]*\\},?", "").Replace(",]", "]");
        Check(without != seated, "the roster did not name it"); data["roster"] = without; Step(3); bool stayed = b.Match == room;
        if (forGood) { Step(30); Check(b.Match == 0 && a.Match == room, "a member whose seat is gone for good must still go, alone (R644)"); return; }
        data["roster"] = seated; Resume(); Step(10); Check(stayed == on && (b.Match == room) == on, on ? "the member left the room its party sits in" : "the fault is not there any more");
    }
    // A party of three whose two members come in one after the other (the second gapMember polls later) while somebody else comes in too
    // (gapSolo polls later), on a Steam that is late with room data: everybody gets a seat, so nobody may leave the room.
    static void MembersOneByOne(float late, int gapMember, int gapSolo)
    {
        Setup(6, i => new SteamSession("r", false)); foreach (var c in clients) c.LocalFitness = 500;
        SteamSession a = clients[0], m1 = clients[1], m2 = clients[2], h = clients[3], solo = clients[5]; JoinParty(1, 0); JoinParty(2, 0);
        foreach (var c in clients.ToArray()) if (c != m1 && c != m2) { var x = c; As(x, () => x.SetSize(5)); }
        As(h, () => h.FindMatch()); Step(20); As(clients[4], () => clients[4].FindMatch()); Step(20); FakeSteam.DataDelay = late;
        As(a, () => a.FindMatch()); for (int i = 0; i < 100 && a.Match == 0; i++) Step(1); ulong room = a.Match; Check(room != 0 && room == h.Match, "the leader did not come in");
        Pause(m1, m2); for (int i = 0; i < 40 && DataOf(a.Party, "route") != room.ToString(); i++) Step(1); Step(2);
        for (int t = 0; t < 90; t++)
        {
            if (t == gapSolo) As(solo, () => solo.FindMatch()); if (t == 4) Paused.Remove(m1); if (t == 4 + gapMember) Paused.Remove(m2);
            foreach (var m in new[] { m1, m2 }) if (!Paused.Contains(m) && !clients.Contains(m)) clients.Add(m);
            Step(1); Check(a.Match == room, $"the party left a good room (room data {late:0.0} s late, the second member {gapMember} polls after the first, somebody else after {gapSolo})");
        }
        FakeSteam.DataDelay = 0; Step(10); Check(new[] { a, m1, m2 }.All(c => c.Match == room && c.Roster.ContainsKey(c.Self)), "the party has not all its seats");
    }
    // The party sat in this room a moment ago, called its matching off and is back in it: its old seats are still on the roster of a host
    // that stands still. Then that host dies, the seat of the member not yet in the room is given up, and the member comes in without one.
    static void SameRoomAgain(bool stays)
    {
        Setup(9, i => new SteamSession("r", false)); foreach (var c in clients) c.LocalFitness = 500;
        SteamSession a = clients[0], m = clients[1], h = clients[2], next = clients[3]; h.LocalFitness = 900; next.LocalFitness = 700; JoinParty(1, 0);
        foreach (var c in clients.ToArray()) if (c != m) { var x = c; As(x, () => x.SetSize(3)); }
        As(h, () => h.FindMatch()); Step(20); As(next, () => next.FindMatch()); Step(20); As(a, () => a.FindMatch()); for (int i = 0; i < 100 && !(m.Match != 0 && a.Roster.ContainsKey(m.Self)); i++) Step(1);
        ulong room = a.Match; Step(4); Check(room != 0 && m.Match == room && h.Match == room && h.IsHost && Owner(h) == h.Self && a.Roster.Count == 4, "the party did not sit down");
        Pause(h); CallOff(a, true); Step(3); Check(a.Match == 0 && m.Match == 0, "the party did not go"); Pause(m); As(a, () => a.FindMatch()); for (int i = 0; i < 20 && a.Match == 0; i++) Step(1);
        Check(a.Match == room && DataOf(room, "roster").Contains("\"id\":" + m.Self), "not back in the same room with its old seats"); for (int i = 0; i < 60 && DataOf(a.Party, "route") != room.ToString(); i++) Step(1);
        Step(2); Paused.Remove(h); FakeSteam.Crash(h.Self); Step(16); Resume(); Step(8);
        for (int i = 4; i < 8; i++) { var x = clients.First(c => c.Self == (ulong)i + 1); As(x, () => x.FindMatch()); Step(12); }
        bool torn = false; for (int i = 0; i < 40; i++) { Step(1); torn |= a.Started && !m.Started; }
        Check(torn != stays, stays ? "the leader went into the match without its member" : "the fault is not there any more: the switch is not needed"); if (stays) Check(a.Match != 0 && a.Match == m.Match, "the party is not together");
    }
    // A member that has sat in the room for a while hangs: the host hears it no more and gives its seat up, but Steam still lists it in the room.
    static void SeatedMemberHangs()
    {
        Setup(7, i => new SteamSession("r", false)); JoinParty(1, 0); JoinParty(2, 0); SteamSession a = clients[0], b = clients[1], member = clients[2]; var later = new[] { clients[5], clients[6] };
        for (int i = 3; i < 5; i++) { var x = clients[i]; As(x, () => x.FindMatch()); Step(20); }
        As(a, () => a.FindMatch()); Step(50); ulong room = a.Match; var host = clients.First(c => c.IsHost); Check(room != 0 && host != member && b.Match == room && member.Match == room && a.Roster.Count == 5, "the room did not gather"); Pause(member);
        for (int i = 0; i < 200; i++)
        {
            float silent = i * .3f; As(host, () => host.ReportPeerSilence(member.Self, silent)); if (i == 60 || i == 90) { var x = later[i == 60 ? 0 : 1]; As(x, () => x.FindMatch()); }
            Step(1); Check(a.Match == room && b.Match == room, "the party left a good room because one of it hangs (R644)");
        }
        Check(!a.Roster.ContainsKey(member.Self) && FakeSteam.Lobbies[room].Members.Contains(member.Self) && later.All(c => a.Roster.ContainsKey(c.Self)), "this scene shows nothing: the member must be in the room, without a seat, and new rosters must have come");
    }
    static void FullRoomThins(bool on, int size, bool crash)
    {
        Setup(2 * size + 2, i => new SteamSession("r", false)); foreach (var c in clients.ToArray()) { var x = c; x.DefaultMatchSize = size; x.LocalFitness = 500; As(x, () => x.SetSize(size)); }
        clients[2 * size - 1].LocalFitness = 0;   // the one that fills the room has no machine score yet, so the start waits for it
        for (int i = 0; i < 2 * size - 1; i++) { var x = clients[i]; As(x, () => x.FindMatch()); Step(20); }
        var last = clients[2 * size - 1]; As(last, () => last.FindMatch()); for (int i = 0; i < 60 && clients[0].Roster.Count < 2 * size; i++) Step(1);
        var host = clients.First(c => c.IsHost); Check(host.Roster.Count == 2 * size && !host.Started, "the start did not wait");
        SteamSession Of(int team) => clients.First(c => c != host && c != last && host.Roster.TryGetValue(c.Self, out var p) && p.Team == team);
        foreach (var x in new[] { Of(0), Of(1) }) if (crash) { PowerOff(x); FakeSteam.Crash(x.Self); } else CallOff(x, true);
        Step(40); Check(host.Started == !on, on ? "started with fewer than the room seats" : "the fault is not there any more: the switch is not needed");
        if (!on) { Check(host.Roster.Count < 2 * size, "the start had everybody"); return; }
        foreach (var x in clients.Where(c => c.Match == 0 && !c.Searching).ToArray().Take(2)) { As(x, () => x.FindMatch()); Step(20); }
        for (int i = 0; i < 60 && !host.Started; i++) Step(1); Check(host.Started && host.Roster.Count == 2 * size, "the room filled again and did not start");
    }
    static void TooManyJoins(bool on)
    {
        Setup(3, i => new SteamSession("r", false)); SteamSession a = clients[0], x = clients[2]; As(a, () => a.FindMatch()); Step(30);
        FakeSteam.Limited.Add(x.Self); float t = Moment; As(x, () => x.FindMatch()); Step(20);
        if (on) Check(Joins(x) == 1 && x.Match != 0 && x.Match != a.Match, "no room of its own after the first answer 15");
        As(x, x.Cancel); Step(10); As(x, () => x.FindMatch()); while (Moment - t < 44) Step(1);
        if (on) Check(Joins(x) == 1 && x.Match != 0, "it knocked again during the rest: " + Joins(x)); else Check(Joins(x) >= 4, "the fault is not there any more: " + Joins(x));
        FakeSteam.Limited.Clear(); if (!on) return;
        while (Moment - t < 200) Step(1); Check(x.Match == a.Match && x.Match != 0, "after the rest the two did not come together");
    }
    static void OneFullList(int rooms)
    {
        for (ulong i = 1; i <= (ulong)rooms; i++)
        {
            var l = new FakeSteam.Lobby { Id = 500 + i, Owner = 9000 + i, Limit = 12, Type = ELobbyType.k_ELobbyTypePublic }; l.Members.Add(9000 + i);
            foreach (var kv in FakeSteam.Lobbies[clients[0].Match].Data) l.Data[kv.Key] = kv.Value;
            l.Data["fit"] = "0"; l.Data["free0"] = "0"; l.Data["free1"] = "0"; l.Data["host"] = l.Owner.ToString(); l.Data.Remove("resv"); FakeSteam.Lobbies[l.Id] = l;
        }
    }
    public static int PlayScenes()
    {
        try
        {
            foreach (bool cancels in new[] { true, false })
                Test("PartyWhole: a member that " + (cancels ? "calls its matching off" : "was cut off for a few seconds") + " has left alone, and the party stays in its room", () => { Switches("PartyWhole=2"); MemberLeavesAlone(cancels); });
            Scene("a member comes in after the room lost its host and the party's seats, and the room fills one by one: no match without it", on => LateMember(false, on), "PartyWhole=2");
            Scene("a member just in sees one roster without it, written while the host was seating its party anew: it stays", on => OneRosterWithoutIt(on, false), "PartyWhole=2");
            Test("PartyWhole: a member just in whose seat is gone for good still leaves the room", () => { Switches("PartyWhole=2"); OneRosterWithoutIt(true, true); });
            Test("PartyWhole: a party of three whose members come in one by one, on a Steam late with room data, keeps its room", () =>
            { foreach (float late in new[] { 0, 1.2f, 1.8f, 2.4f }) for (int member = 1; member <= 12; member += 2) for (int solo = 0; solo <= 12; solo += 3) { Switches("PartyWhole=2"); MembersOneByOne(late, member, solo); } });
            Scene("a party is back in a room that still has its old seats, the host dies and one of the two seats is gone: no match without the member", SameRoomAgain, "PartyWhole=2");
            Test("PartyWhole: a member that has sat in the room and hangs has left alone, and the party stays in its room", () => { Switches("PartyWhole=2"); SeatedMemberHangs(); });
            Test("PartyWhole does not help when the last seats fill at once: the match starts with the very roster that would have told the leader", () => { Switches("PartyWhole=2"); LateMember(true, false); });
            foreach (int size in new[] { 4, 5 }) foreach (bool crash in new[] { false, true }) { int s = size; bool c = crash; Scene($"{s} a side, full, its start waiting for a score, and one of each side {(c ? "crashes" : "goes")}", on => FullRoomThins(on, s, c), "HoldFull=1"); }
            Scene("Steam turns a player's joins away as too many", TooManyJoins, "Backoff=1");
            Scene("Steam fails twice to make a match room", on =>
            {
                Setup(1, i => new SteamSession("r", false)); var a = clients[0]; FakeSteam.CreateFails = 2; As(a, () => a.FindMatch()); Step(120); FakeSteam.CreateFails = 0;
                Check((a.Match != 0) == on && a.Searching == on, on ? "the matching did not get over it" : "the fault is not there any more");
            }, "CreateRetry=1");
            Scene("Steam drops everybody and takes them out of their party rooms: the leader can match again", on =>
            {
                Setup(2, i => new SteamSession("r", false)); JoinParty(1, 0); var a = clients[0]; Step(3);
                foreach (var c in clients) FakeSteam.LoggedOff.Add(c.Self);
                foreach (var c in clients) foreach (var l in FakeSteam.Lobbies.Values.ToList()) { l.Members.Remove(c.Self); if (l.Owner == c.Self) l.Owner = l.Members.FirstOrDefault(); if (l.Members.Count == 0) FakeSteam.Lobbies.Remove(l.Id); }
                Step(4); foreach (var c in clients) FakeSteam.LoggedOff.Remove(c.Self); Step(30);
                Check(FakeSteam.Lobbies.ContainsKey(a.Party) == on, on ? "no new party room" : "the fault is not there any more"); if (!on) return;
                As(a, () => a.FindMatch()); Step(40); Check(a.Match != 0, "still cannot match");
            }, "PartyBack=1");
            Test("Shards: random matching's rooms carry a number from 0 to 3, a room a player makes carries none, and with the switch off no room does", () =>
            {
                foreach (int shards in new[] { 4, 0 })
                {
                    Switches("Shards=" + shards); Setup(2, i => new SteamSession("r", false)); As(clients[0], () => clients[0].FindMatch()); As(clients[1], () => clients[1].FindMatch(true)); Step(30);
                    string open = DataOf(clients[0].Match, "part"), shut = DataOf(clients[1].Match, "part"); Check(clients[0].Match != 0 && clients[1].Match != 0 && shut == null, "a made room has a number");
                    Check(shards == 0 ? open == null : open != null && "0123".Contains(open) && open.Length == 1, "the number of a public room: " + open);
                }
            });
            Test("Shards: only a search after an answer with thirty rooms or more asks for one part, and a new press starts with all rooms again", () =>
            {
                Switches("Shards=4"); Setup(2, i => new SteamSession("r", false)); As(clients[0], () => clients[0].FindMatch()); Step(30); OneFullList(29); As(clients[0], clients[0].Cancel); Step(4);
                var x = clients[1]; Improve.Spreads = 0; As(x, () => x.FindMatch()); Step(40); Check(Improve.Spreads == 0, "twenty-nine rooms are not a full list"); As(x, x.Cancel); Step(4);
                OneFullList(0); foreach (ulong i in Enumerable.Range(600, 12).Select(n => (ulong)n)) { var from = FakeSteam.Lobbies[501]; var l = new FakeSteam.Lobby { Id = i, Owner = from.Owner, Limit = 12, Type = from.Type }; l.Members.AddRange(from.Members); foreach (var kv in from.Data) l.Data[kv.Key] = kv.Value; FakeSteam.Lobbies[i] = l; }
                int asked = 0; string part = null; FakeSteam.Listing = (user, filters) => { if (user != x.Self || !filters.TryGetValue("kind", out var k) || k != "match") return; asked++; filters.TryGetValue("part", out part); };
                As(x, () => x.FindMatch()); while (asked < 1) Step(1); Check(part == null, "the first search of a press asked for one part"); while (asked < 2) Step(1); Check(part != null, "the search after a full answer asked for all rooms");
                As(x, x.Cancel); Step(4); asked = 0; As(x, () => x.FindMatch()); while (asked < 1) Step(1); Check(part == null, "a new press did not start over"); FakeSteam.Listing = null;
            });
            Console.WriteLine(passed + " scenes passed."); return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }
}

public static class ImproveTests
{
    // "scenes": the scenes above; otherwise the repository's session tests with these switches ("Name=value ..."; none: the game as it is).
    public static int Main(string[] a)
    {
        if (a.Length == 1 && a[0] == "scenes") return SessionFlowTests.PlayScenes();
        SessionFlowTests.Switches(a); return SessionFlowTests.Main();
    }
}
