// Matchmaking load simulation (R1035): the game's own SteamSession, one per simulated player, against FakeSteamLoad (Steam
// with assumed delays). Players come alone or in parties, pick 폰 러쉬 6 대 6 or 소드 파이트 4 대 4 (the release plan,
// the user 12-09), press 매칭 시작, some go to the practice yard while they wait, some give up and search again, a few
// games die. The simulation watches every match that starts and every room on the way, and counts what goes wrong.
// It measures the matching code under the delays it assumes - not Steam (Docs/Network/SESSION.md §15).
//
//   LoadSim.exe <name> key=value ...      one run; prints a summary and appends one JSON line to out=<file>
//   LoadSim.exe table <file.jsonl>        the runs of a file as a Markdown table
// Keys: players, over (seconds they come over), rate (players a second; then players = rate * for), for (seconds run on
// after the last arrival), pr (share of parties on 폰 러쉬), pr5 (share of 폰 러쉬 parties at 5 대 5), yard, crash
// (chance a queued player's game dies, per minute), patience (mean seconds before a party gives up a search, 0 never),
// requeue, mix (party sizes 1..6, e.g. 50,25,12,8,3,2), seed, order (oldest|newest|random), cap, data, mdata, owner,
// view, lag (Steam delays in seconds), warm (seconds before waits count), out.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ChessFight.Network;
using Steamworks;

public static class LoadSim
{
    sealed class Config
    {
        public string Name = "run";
        public int Players = 600;
        public double Over = 60, Rate = 0, RunFor = 240, Warm = 0;
        public double PawnRushShare = 0.6, PawnRush5Share = 1, YardShare = 0.4, CrashPerMinute = 0.002, Patience = 300, Requeue = 0.7;
        public double[] Mix = { 50, 25, 12, 8, 3, 2 };
        public int Seed = 1, MaxAlive = 0;
        public string Out = "";
    }
    // Steady flows: players matched between `warm` and the last arrival, and how many were waiting at each end (a queue
    // that only grows means matching cannot keep up with the flow). A run whose players pass `maxalive` stops there.
    static int aliveAtWarm = -1, matchedAtWarm, aliveAtLast = -1, matchedAtLast;
    static double overflowAt = -1;

    sealed class Player
    {
        public ulong Id; public SteamSession S; public Party P; public int Slot;
        public bool Off, Done;
        public double StartedAt = -1, OffAt = -1; public ulong StartedRoom;
        public double YardWantedAt = -1, YardLoad, NextTry;
        public string LastError = "";
    }

    sealed class Party
    {
        public int Id; public readonly List<Player> Members = new List<Player>();
        public string Mode; public int Size;
        public double Arrived, Queued = -1, FirstQueued = -1, Matched = -1, RequeueAt = -1, Patience, YardAt = -1;
        public bool Formed, WantYard, YardAsked, Left, Stopping;
        public int Searches, Cancels, Stops;
        public ulong Room, LastMatch;
        // What its leaders did with Steam until the match (FakeSteam.Hook, the session's own lines) and where the wait went.
        public int SteamSearches, Joins, JoinsFull, JoinsDenied, JoinsGone, Created, RoomsEntered;
        public double Outside, Inside;
        public Player Leader => Members.FirstOrDefault(m => !m.Off && !m.Done && m.S.Online && m.S.IsLeader);
        public int Alive => Members.Count(m => !m.Off);
    }

    sealed class Room
    {
        public ulong Id; public double First; public readonly HashSet<ulong> Started = new HashSet<ulong>(); public bool Closed;
    }

    const double SlotSeconds = 0.0525; const int Slots = 5;   // every player polls every 0.2625 s, the five slots staggered
    static Config cfg;
    static System.Random rng;
    static readonly List<Player>[] wheel = Enumerable.Range(0, Slots).Select(_ => new List<Player>()).ToArray();
    static readonly Dictionary<ulong, Player> players = new Dictionary<ulong, Player>();
    static readonly List<Party> parties = new List<Party>();
    static readonly Dictionary<ulong, Room> rooms = new Dictionary<ulong, Room>();
    static List<(double at, int size, string mode, int teamSize)> plan;
    static int planNext, slotNext, partyNext;
    static ulong nextId = 76561198000000000UL;
    static readonly List<(double at, ulong id)> drops = new List<(double, ulong)>();
    // what happened, by kind
    static readonly Dictionary<string, int> diag = new Dictionary<string, int>(), errors = new Dictionary<string, int>(), stops = new Dictionary<string, int>();
    static readonly Dictionary<string, int> violations = new Dictionary<string, int>();
    static readonly Dictionary<string, List<string>> examples = new Dictionary<string, List<string>>();
    static readonly HashSet<ulong> twoRooms = new HashSet<ulong>();
    static readonly Dictionary<ulong, double> twoSince = new Dictionary<ulong, double>();
    static int matches, matchesPR, matchesSF, matchedPlayers, shortStarts, gaveUp, crashed, alivePeak;
    static readonly List<double> waitsPR = new List<double>(), waitsSF = new List<double>();
    static readonly Dictionary<int, List<double>> waitsBySize = new Dictionary<int, List<double>>();
    static readonly StringBuilder series = new StringBuilder();
    static double now;

    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length >= 2 && args[0] == "table") { Table(args[1]); return 0; }
        cfg = Parse(args);
        var watch = Stopwatch.StartNew();
        Run();
        Report(watch.Elapsed.TotalSeconds);
        return 0;
    }

    static Config Parse(string[] args)
    {
        var c = new Config();
        if (args.Length > 0 && !args[0].Contains("=")) c.Name = args[0];
        foreach (string a in args.Where(a => a.Contains("=")))
        {
            string k = a.Substring(0, a.IndexOf('=')), v = a.Substring(a.IndexOf('=') + 1);
            double d() => double.Parse(v, CultureInfo.InvariantCulture);
            float f() => float.Parse(v, CultureInfo.InvariantCulture);
            switch (k)
            {
                case "players": c.Players = int.Parse(v); break;
                case "over": c.Over = d(); break;
                case "rate": c.Rate = d(); break;
                case "for": c.RunFor = d(); break;
                case "warm": c.Warm = d(); break;
                case "pr": c.PawnRushShare = d(); break;
                case "pr5": c.PawnRush5Share = d(); break;
                case "yard": c.YardShare = d(); break;
                case "crash": c.CrashPerMinute = d(); break;
                case "patience": c.Patience = d(); break;
                case "requeue": c.Requeue = d(); break;
                case "mix": c.Mix = v.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); break;
                case "seed": c.Seed = int.Parse(v); break;
                case "maxalive": c.MaxAlive = int.Parse(v); break;
                case "trace": FakeSteam.Tracing = v == "1"; break;
                case "order": FakeSteam.Order = v == "newest" ? ResultOrder.Newest : v == "random" ? ResultOrder.Random : ResultOrder.Oldest; break;
                case "cap": FakeSteam.ResultCap = int.Parse(v); break;
                case "data": FakeSteam.DataDelay = f(); break;
                case "mdata": FakeSteam.MemberDataDelay = f(); break;
                case "owner": FakeSteam.OwnerDelay = f(); break;
                case "view": FakeSteam.MemberViewDelay = f(); break;
                case "lag": FakeSteam.SearchLag = f(); break;
                case "search": FakeSteam.SearchDelayMin = f() / 3; FakeSteam.SearchDelayMax = f(); break;
                case "limit": FakeSteam.EnforceDataLimit = v != "0"; break;
                // R1197: random matching's fixes (Core MatchFixes), all of them or one bundle: fixes=0 is the game started with -oldMatching.
                case "fixes": MatchFixes.On = v != "0"; break;
                case "holes": MatchFixes.Holes = v != "0"; break;
                case "fullrooms": MatchFixes.FullRooms = v != "0"; break;
                case "parts": MatchFixes.Parts = v != "0"; break;
                case "rest": MatchFixes.Rest = v != "0"; break;
                case "out": c.Out = v; break;
                default: throw new ArgumentException("unknown key " + k);
            }
        }
        return c;
    }

    // ---- the run ----
    static void Run()
    {
        FakeSteam.Reset(cfg.Seed * 7919 + 13);
        rng = new System.Random(cfg.Seed);
        if (FakeSteam.Tracing && cfg.Out != "")
        { traceFile = Path.ChangeExtension(cfg.Out, null) + "_" + cfg.Name + "_s" + cfg.Seed + "_trace.txt"; File.WriteAllText(traceFile, "", new UTF8Encoding(false)); }
        UnityEngine.Debug.Sink = Heard;
        FakeSteam.Hook = SteamUse;
        Plan();
        double last = plan.Count > 0 ? plan[plan.Count - 1].at : 0, end = last + cfg.RunFor, nextHouse = 0, nextSeries = 0;
        series.AppendLine("t,alive,queuedParties,inRooms,waitingRooms,matches,matchedPlayers,searchesPerSec,roomsFill0_25,roomsFill25_50,roomsFill50_75,roomsFill75_100,memMB");
        long searchesBefore = 0;
        for (long step = 0; ; step++)
        {
            now = step * SlotSeconds;
            UnityEngine.Time.realtimeSinceStartup = (float)now;
            FakeSteam.Advance();
            while (planNext < plan.Count && plan[planNext].at <= now) Spawn(plan[planNext++]);
            while (drops.Count > 0 && drops[0].at <= now) { FakeSteam.Crash(drops[0].id); drops.RemoveAt(0); }
            var list = wheel[step % Slots];
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                if (p.Done || p.Off) continue;
                FakeSteam.User = p.Id;
                p.S.Tick();
                Drive(p);
            }
            if (now >= nextHouse)
            {
                nextHouse = now + 1;
                House();
                if (aliveAtWarm < 0 && now >= cfg.Warm) { aliveAtWarm = AliveQueued(); matchedAtWarm = matchedPlayers; }
                if (aliveAtLast < 0 && planNext >= plan.Count && now >= last) { aliveAtLast = AliveQueued(); matchedAtLast = matchedPlayers; }
                if (cfg.MaxAlive > 0 && players.Count > cfg.MaxAlive) { overflowAt = now; aliveAtLast = AliveQueued(); matchedAtLast = matchedPlayers; break; }
                if (now >= nextSeries)
                {
                    nextSeries = now + 10;
                    long searches = FakeSteam.Searches;
                    var fill = Fill();
                    long mem = GC.GetTotalMemory(false) / (1024 * 1024);
                    if (mem > memPeak) memPeak = mem;
                    series.AppendLine(string.Join(",", F0(now), players.Count, parties.Count(p => p.Queued >= 0 && p.Matched < 0 && !p.Left),
                        players.Values.Count(p => !p.Off && p.S.Match != 0 && p.StartedAt < 0), fill.Sum(), matches, matchedPlayers,
                        ((searches - searchesBefore) / 10.0).ToString("0.0", CultureInfo.InvariantCulture), fill[0], fill[1], fill[2], fill[3], mem));
                    searchesBefore = searches;
                    if (players.Count > alivePeak) alivePeak = players.Count;
                    Console.Error.Write($"\r  t={now,6:0}s 살아 있는 {players.Count,6} · 경기 {matches,6} · 잡힌 {matchedPlayers,7}   ");
                }
                if (now >= end || (planNext >= plan.Count && parties.All(p => p.Matched >= 0 || p.Left || p.Alive == 0) && now > last + 10)) break;
            }
        }
        Console.Error.WriteLine();
    }

    // Parties and when they come. Sword Fight takes parties of four at most (R1011), so five and six play 폰 러쉬.
    static void Plan()
    {
        plan = new List<(double, int, string, int)>();
        int total = 0, target = cfg.Rate > 0 ? (int)Math.Round(cfg.Rate * cfg.Over) : cfg.Players;
        double sum = cfg.Mix.Sum(), t = 0;
        double mean = cfg.Mix.Select((w, i) => w * (i + 1)).Sum() / sum;
        while (total < target)
        {
            double r = rng.NextDouble() * sum; int size = 1;
            for (int i = 0; i < cfg.Mix.Length; i++) { r -= cfg.Mix[i]; if (r < 0) { size = i + 1; break; } }
            if (total + size > target) size = target - total;
            // R1147: 폰 러쉬 takes parties of five at most for now (MatchFormat.PawnRushSix).
            size = Math.Min(size, MatchFormat.MostParty(GameModes.KingRush.Key));
            bool pr = size > MatchFormat.SwordFightSize || rng.NextDouble() < cfg.PawnRushShare;
            string mode = pr ? GameModes.KingRush.Key : GameModes.SwordFight.Key;
            int teamSize = pr ? (rng.NextDouble() < cfg.PawnRush5Share && size <= 5 ? 5 : 6) : MatchFormat.SwordFightSize;
            double at;
            if (cfg.Rate > 0) { t += -Math.Log(1 - rng.NextDouble()) * mean / cfg.Rate; at = t; }
            else at = cfg.Over <= 0 ? 0 : rng.NextDouble() * cfg.Over;
            plan.Add((at, size, mode, teamSize));
            total += size;
        }
        plan.Sort((a, b) => a.at.CompareTo(b.at));
    }

    static void Spawn((double at, int size, string mode, int teamSize) planned)
    {
        var party = new Party { Id = ++partyNext, Mode = planned.mode, Size = planned.teamSize, Arrived = now, WantYard = rng.NextDouble() < cfg.YardShare };
        party.Patience = Patience();
        for (int i = 0; i < planned.size; i++)
        {
            var p = new Player { Id = nextId++, P = party, Slot = slotNext++ % Slots };
            FakeSteam.User = p.Id;
            // A release build (TestRulesInEveryBuild false): no bots in public rooms, three a side at least.
            p.S = new SteamSession("0.1.0", allowPublicBots: false);
            p.S.LocalFitness = 800 + rng.Next(2400);
            p.S.Initialize();
            party.Members.Add(p); players[p.Id] = p; wheel[p.Slot].Add(p);
        }
        parties.Add(party);
    }

    // Players whose party has pressed 매칭 시작 and is not in a match yet (or waits to press it again).
    static int AliveQueued() => parties.Where(p => p.FirstQueued >= 0 && p.Matched < 0 && !p.Left).Sum(p => p.Alive);

    static double Patience() => cfg.Patience <= 0 ? double.MaxValue : 60 + -Math.Log(1 - rng.NextDouble()) * Math.Max(1, cfg.Patience - 60);

    // ---- what a player does ----
    static void Drive(Player p)
    {
        var s = p.S; var party = p.P;
        if (!s.Online) return;
        if (s.Error != p.LastError) { p.LastError = s.Error; if (s.Error != "") Count(errors, Norm(s.Error)); }
        if (s.Started && p.StartedAt < 0) { p.StartedAt = now; p.StartedRoom = s.Match; Begin(p); }
        Scene(p);
        if (p.StartedAt >= 0 || party.Left) return;
        // A game that dies while its player waits: Steam drops it from its rooms a while later.
        if (party.Queued >= 0 && cfg.CrashPerMinute > 0 && rng.NextDouble() < cfg.CrashPerMinute * Slots * SlotSeconds / 60)
        { PowerOff(p); return; }
        if (!party.Formed) { Form(p); return; }
        if (s.IsLeader) Lead(p);
    }

    // Friends come into the first player's party (an invite taken) once their own games have made theirs.
    static void Form(Player p)
    {
        var party = p.P; var s = p.S; var first = party.Members[0];
        if (p == first)
        {
            if (s.Party != 0 && !s.Busy && s.PartyMembers.Length == party.Alive && party.Members.Where(m => !m.Off).All(m => m.S.Party == s.Party))
                party.Formed = true;
            return;
        }
        if (first.Off || first.S.Party == 0 || s.Party == first.S.Party || s.Party == 0 || s.Busy || now < p.NextTry) return;
        s.JoinParty(first.S.Party); p.NextTry = now + 3;
    }

    static void Lead(Player p)
    {
        var s = p.S; var party = p.P;
        // Where the wait goes: outside any room (searching, asking at doors) or inside one (seated, or asking for seats).
        if (party.Queued >= 0 && party.Matched < 0)
        {
            if (s.Match == 0) party.Outside += Slots * SlotSeconds; else party.Inside += Slots * SlotSeconds;
            if (s.Match != 0 && s.Match != party.LastMatch) party.RoomsEntered++;
            party.LastMatch = s.Match;
        }
        // R1150: 매칭 취소 asks the room's host first (SteamSession.Leaving). Once it has gone through most search again; one
        // whose match had started meanwhile is in it with its party (StartedAt).
        if (party.Stopping)
        {
            if (s.Leaving) return;
            party.Stopping = false; party.Cancels++;
            if (rng.NextDouble() < cfg.Requeue) party.RequeueAt = now + 3 + rng.NextDouble() * 12;
            else { party.Left = true; gaveUp += party.Alive; foreach (var m in party.Members.Where(m => !m.Off && !m.Done)) Quit(m); }
            return;
        }
        if (party.Queued < 0)
        {
            if (now < party.RequeueAt || s.Busy) return;
            s.SetMode(party.Mode);
            s.SetSize(party.Size);
            s.FindMatch();
            if (!s.Searching) { Count(stops, "매칭 시작이 안 됨: " + Norm(s.Error)); party.RequeueAt = now + 5; return; }
            party.Queued = now; if (party.FirstQueued < 0) party.FirstQueued = now; party.Searches++;
            party.YardAt = party.WantYard ? now + 3 + rng.NextDouble() * 12 : -1; party.YardAsked = false;
            return;
        }
        // The matching stopped by itself (the screen shows why): the player presses 매칭 시작 again a few seconds later.
        if (!s.Searching)
        {
            party.Stops++; Count(stops, Norm(s.Error != "" ? s.Error : s.Status));
            party.Queued = -1; party.RequeueAt = now + 2 + rng.NextDouble() * 4;
            return;
        }
        if (party.WantYard && !party.YardAsked && now >= party.YardAt) { party.YardAsked = true; s.GoToYard(); }
        // Tired of waiting: 매칭 취소.
        if (now - party.Queued > party.Patience && !s.MatchSoon) { s.Cancel(); party.Stopping = true; party.Queued = -1; party.Patience = Patience(); }
    }

    // The practice yard's scene comes up a few seconds after the session wants it, and goes once the session lets go.
    static void Scene(Player p)
    {
        var s = p.S;
        if (s.YardWanted)
        {
            if (p.YardWantedAt < 0) { p.YardWantedAt = now; p.YardLoad = 2 + rng.NextDouble() * 3; }
            if (!s.YardScene && now - p.YardWantedAt >= p.YardLoad) s.YardScene = true;
        }
        else { p.YardWantedAt = -1; if (s.YardScene && s.Yard == 0) s.YardScene = false; }
    }

    static void PowerOff(Player p)
    {
        p.Off = true; p.OffAt = now; crashed++;
        drops.Add((now + 10 + rng.NextDouble() * 30, p.Id)); drops.Sort((a, b) => a.at.CompareTo(b.at));
    }

    static void Quit(Player p)
    {
        if (p.Done) return;
        FakeSteam.User = p.Id; p.S.Dispose(); p.Done = true;
        FakeSteam.Forget(p.Id);
    }

    // ---- matches ----
    static void Begin(Player p)
    {
        if (!rooms.TryGetValue(p.StartedRoom, out var room)) rooms[p.StartedRoom] = room = new Room { Id = p.StartedRoom, First = now };
        room.Started.Add(p.Id);
    }

    // Once a second: rooms whose start has settled are checked and their players leave the simulation (they play), rooms
    // and rosters are looked over, the yard scenes and the dead are tidied.
    static void House()
    {
        foreach (var room in rooms.Values.Where(r => !r.Closed).ToList())
        {
            var l = FakeSteam.Lobbies.TryGetValue(room.Id, out var lobby) ? lobby : null;
            var starters = Starters.Decode(l != null && l.Data.TryGetValue("starters", out var st) ? st : "");
            bool all = starters.Count > 0 && starters.All(x => room.Started.Contains(x.Id) || !players.TryGetValue(x.Id, out var q) || q.Off);
            if (now - room.First < 3 || (!all && now - room.First < 30)) continue;
            Close(room, l, starters);
        }
        TwoRooms();
        foreach (var list in wheel) list.RemoveAll(p => p.Done || (p.Off && now - p.OffAt > 60));
        foreach (var id in players.Where(x => x.Value.Done || (x.Value.Off && now - x.Value.OffAt > 60)).Select(x => x.Key).ToList()) players.Remove(id);
        int rooms0 = FakeSteam.Lobbies.Values.Count(x => FakeSteam.MatchRooms.Contains(x.Id));
        if (rooms0 > FakeSteam.PeakMatchRooms) FakeSteam.PeakMatchRooms = rooms0;
    }

    static void Close(Room room, FakeSteam.Lobby l, List<Starters.Seat> starters)
    {
        room.Closed = true;
        var data = l?.Data ?? new Dictionary<string, string>();
        string mode = data.TryGetValue("mode", out var m) ? m : "?";
        int size = MatchFormat.Room(data.TryGetValue("size", out var sz) ? sz : "");
        bool priv = data.TryGetValue("private", out var pv) && pv == "1";
        string where = $"{(GameModes.PawnRush(mode) ? "폰 러쉬" : "소드 파이트")} {size}대{size} 방 {room.Id % 100000} t={now:0}";
        if (starters.Count == 0) { Violation("시작 기록(starters)이 방에 없음", where); starters = room.Started.Select(id => new Starters.Seat { Id = id, Team = -1 }).ToList(); }
        matches++; if (GameModes.PawnRush(mode)) matchesPR++; else matchesSF++;
        if (!priv && starters.Count < 2 * size) { shortStarts++; Violation("덜 찬 시작(공개 방이 정원보다 적게 시작)", $"{where}: {starters.Count}/{2 * size}명", new[] { room.Id }); }
        var ids = new HashSet<ulong>(starters.Select(x => x.Id));
        foreach (ulong id in room.Started.Where(id => !ids.Contains(id))) Violation("시작 명단 밖인데 경기에 들어감", where, new[] { room.Id }, new[] { id });
        foreach (var seat in starters.Where(x => !room.Started.Contains(x.Id) && players.TryGetValue(x.Id, out var q) && !q.Off))
        {
            var q = players[seat.Id];
            Violation("시작 명단에 있는데 30초 안에 경기에 못 들어감",
                $"{where}: {Who(q)} · Steam 방 안 {(l != null && l.Members.Contains(q.Id) ? "예" : "아니오")} · 세션의 방 {(q.S.Match == room.Id ? "이 방" : q.S.Match == 0 ? "없음" : "다른 방 " + q.S.Match % 100000)} · 시작 {q.S.Started} · 매칭 중 {q.S.Searching} · 파티장 {q.S.IsLeader} · 포기 {q.P.Left} · 「{q.S.Error}」 「{q.S.Status}」", new[] { room.Id }, q.P.Members.Select(mm => mm.Id).ToArray());
        }
        // Parties: one side, one room, the room they asked for.
        foreach (var party in starters.Select(x => players.TryGetValue(x.Id, out var q) ? q.P : null).Where(x => x != null).Distinct())
        {
            var mine = starters.Where(x => party.Members.Any(mm => mm.Id == x.Id)).ToList();
            if (mine.Select(x => x.Team).Distinct().Count() > 1) Violation("파티가 두 편으로 갈라짐", where, new[] { room.Id }, party.Members.Select(mm => mm.Id).ToArray());
            var missing = party.Members.Where(mm => !mm.Off && !ids.Contains(mm.Id)).ToList();
            if (missing.Count > 0) Violation("파티원 일부만 경기에 들어감(방 갈라짐)", $"{where}: 파티 {party.Members.Count}명 중 {missing.Count}명 빠짐", new[] { room.Id }, party.Members.Select(mm => mm.Id).ToArray());
            if (party.Mode != mode || party.Size != size) Violation("고른 모드 · 인원과 다른 방에서 시작", $"{where}: 파티는 {party.Mode} {party.Size}");
            if (party.Matched < 0)
            {
                party.Matched = room.First; party.Room = room.Id;
                double wait = room.First - party.FirstQueued;
                if (party.FirstQueued >= cfg.Warm)
                {
                    (GameModes.PawnRush(party.Mode) ? waitsPR : waitsSF).Add(wait);
                    if (!waitsBySize.TryGetValue(party.Members.Count, out var w)) waitsBySize[party.Members.Count] = w = new List<double>();
                    w.Add(wait);
                }
            }
        }
        foreach (ulong id in room.Started) if (players.TryGetValue(id, out var q) && !q.Done) { matchedPlayers++; Quit(q); }
    }

    // A player on the rosters of two rooms at once for three seconds or more (each room's data as Steam's servers hold it).
    static readonly Regex rosterId = new Regex("\"id\":(\\d+)", RegexOptions.Compiled);
    static readonly Dictionary<string, ulong[]> rosterCache = new Dictionary<string, ulong[]>();
    static void TwoRooms()
    {
        var where = new Dictionary<ulong, List<FakeSteam.Lobby>>();
        foreach (var l in FakeSteam.Lobbies.Values)
        {
            if (!l.Data.TryGetValue("roster", out var text) || string.IsNullOrEmpty(text)) continue;
            if (!rosterCache.TryGetValue(text, out var ids))
            {
                if (rosterCache.Count > 20000) rosterCache.Clear();
                rosterCache[text] = ids = rosterId.Matches(text).Cast<Match>().Select(x => ulong.Parse(x.Groups[1].Value)).ToArray();
            }
            foreach (ulong id in ids) { if (!where.TryGetValue(id, out var list)) where[id] = list = new List<FakeSteam.Lobby>(1); list.Add(l); }
        }
        var both = new HashSet<ulong>(where.Where(x => x.Value.Count > 1).Select(x => x.Key));
        foreach (ulong id in twoSince.Keys.Where(id => !both.Contains(id)).ToList()) twoSince.Remove(id);
        foreach (ulong id in both)
        {
            if (!twoSince.TryGetValue(id, out double since)) twoSince[id] = now;
            else if (now - since >= 3 && twoRooms.Add(id))
            {
                string who = players.TryGetValue(id, out var q) ? $"{Who(q)} · 세션의 방 {q.S.Match % 100000}" : $"P{id % 10000}(시뮬레이션 밖)";
                Violation("두 방 명단에 3초 넘게 함께 있음", $"t={now:0} {who}: " + string.Join(" / ", where[id].Select(l =>
                    $"방 {l.Id % 100000}({(l.Data.TryGetValue("phase", out var ph) ? ph : "?")} · Steam 방 안 {(l.Members.Contains(id) ? "예" : "아니오")} · 주인 {(l.Owner == id ? "본인" : "다른 사람")} · {l.Members.Count}명 · {now - l.Created:0}초 된 방)")),
                    where[id].Select(l => l.Id).ToArray(), new[] { id });
            }
        }
    }
    static string Who(Player q) => $"P{q.Id % 10000} 파티{q.P.Id}({q.P.Members.Count}인 {(GameModes.PawnRush(q.P.Mode) ? "폰" : "소드")})";

    // Public waiting rooms by how full they are (seated over both sides' seats, as the room's data says): under a quarter,
    // under half, under three quarters, more.
    static int[] Fill()
    {
        var count = new int[4];
        foreach (var l in FakeSteam.Lobbies.Values)
        {
            if (!FakeSteam.MatchRooms.Contains(l.Id) || !l.Data.TryGetValue("phase", out var ph) || ph != "waiting") continue;
            if (l.Data.TryGetValue("private", out var pv) && pv == "1") continue;
            int size = MatchFormat.Room(l.Data.TryGetValue("size", out var sz) ? sz : "");
            int free = (int.TryParse(l.Data.TryGetValue("free0", out var a) ? a : "", out int x) ? x : size) + (int.TryParse(l.Data.TryGetValue("free1", out var b) ? b : "", out int y) ? y : size);
            double f = size <= 0 ? 0 : (2.0 * size - free) / (2.0 * size);
            count[f < 0.25 ? 0 : f < 0.5 ? 1 : f < 0.75 ? 2 : 3]++;
        }
        return count;
    }
    static long memPeak;

    // Per party: what its leader did with Steam (searches and joins into match rooms).
    static void SteamUse(string what, ulong user)
    {
        if (!players.TryGetValue(user, out var p)) return;
        var party = p.P;
        switch (what)
        {
            case "search": party.SteamSearches++; break;
            case "join:ok": party.Joins++; break;
            case "join:full": party.Joins++; party.JoinsFull++; break;
            case "join:denied": party.Joins++; party.JoinsDenied++; break;
            case "join:gone": party.Joins++; party.JoinsGone++; break;
        }
    }

    // ---- counting ----
    static void Heard(string line)
    {
        const string session = "[ChessFight] 세션: ";
        string key;
        if (line.StartsWith(session, StringComparison.Ordinal))
        {
            int bar = line.IndexOf(" | ", StringComparison.Ordinal);
            key = "세션: " + Norm(bar > 0 ? line.Substring(session.Length, bar - session.Length) : line.Substring(session.Length));
        }
        else key = Norm(line.Length > 60 ? line.Substring(0, 60) : line);
        diag[key] = diag.TryGetValue(key, out int n) ? n + 1 : 1;
        if (key.StartsWith("세션: 대기실을 만듦(", StringComparison.Ordinal) && players.TryGetValue(FakeSteam.User, out var p)) p.P.Created++;
        if (FakeSteam.Tracing)
        {
            if (!said.TryGetValue(FakeSteam.User, out var lines)) said[FakeSteam.User] = lines = new Queue<string>();
            lines.Enqueue($"{now,7:0.00} {(line.Length > 220 ? line.Substring(0, 220) : line)}");
            while (lines.Count > 60) lines.Dequeue();
        }
    }
    static readonly Regex digits = new Regex("[0-9]+(\\.[0-9]+)?", RegexOptions.Compiled);
    static string Norm(string text)
    {
        text = digits.Replace(text ?? "", "#").Replace("Player #", "P").Replace("나", "나");
        return text.Length > 90 ? text.Substring(0, 90) : text;
    }
    static void Count(Dictionary<string, int> map, string key) => map[key] = map.TryGetValue(key, out int n) ? n + 1 : 1;
    static void Violation(string kind, string example, ulong[] rooms = null, ulong[] who = null)
    {
        Count(violations, kind);
        if (!examples.TryGetValue(kind, out var list)) examples[kind] = list = new List<string>();
        if (list.Count >= 3) return;
        list.Add(example);
        if (!FakeSteam.Tracing || traceFile == "") return;
        // The rooms' own story and what the players' sessions said, for the first examples of each kind.
        var t = new StringBuilder();
        t.AppendLine($"==== {kind} · {example}");
        foreach (ulong room in rooms ?? new ulong[0])
        {
            t.AppendLine($"  -- 방 {room % 100000}");
            if (FakeSteam.Trace.TryGetValue(room, out var events)) foreach (string e in events) t.AppendLine("     " + e);
        }
        foreach (ulong id in who ?? new ulong[0])
        {
            t.AppendLine($"  -- {FakeSteam.P(id)}의 세션 기록");
            if (said.TryGetValue(id, out var lines)) foreach (string line in lines) t.AppendLine("     " + line);
        }
        File.AppendAllText(traceFile, t.ToString(), new UTF8Encoding(false));
    }
    // trace=1: each player's last session lines (Heard), for the violations' traces.
    static readonly Dictionary<ulong, Queue<string>> said = new Dictionary<ulong, Queue<string>>();
    static string traceFile = "";

    // What the parties still waiting at the end could have played among themselves: per mode and size, the matches their
    // sizes make up (two sides of exactly `size`, parties whole) - each one a match the matching missed.
    static int Missed(List<Party> waiting, out string detail)
    {
        int missed = 0; var notes = new List<string>();
        foreach (var g in waiting.GroupBy(p => (p.Mode, p.Size)))
        {
            var counts = new int[7];
            foreach (var p in g) counts[Math.Min(6, p.Alive)]++;
            int made = 0;
            while (TakeMatch(counts, g.Key.Size)) made++;
            if (made > 0)
            {
                missed += made;
                var rooms = g.Select(p => p.Leader?.S.Match ?? 0).Where(r => r != 0).Distinct().Count();
                notes.Add($"{(GameModes.PawnRush(g.Key.Mode) ? "폰 러쉬" : "소드")} {g.Key.Size}대{g.Key.Size} {made}경기 (기다리는 파티 {g.Count()}개가 방 {rooms}개에 흩어짐)");
            }
        }
        detail = string.Join(" · ", notes);
        return missed;
    }
    // The rooms the waiting parties sit in at the end, as their record says: who sits on which side, the room's "fit",
    // who hosts and owns it, and what each party's screen says - why they never came together.
    static string Stuck(List<Party> waiting)
    {
        var o = new StringBuilder();
        foreach (var g in waiting.GroupBy(p => (p.Mode, p.Size)))
        {
            o.AppendLine($"     [{(GameModes.PawnRush(g.Key.Mode) ? "폰 러쉬" : "소드")} {g.Key.Size}대{g.Key.Size}] 기다리는 파티 {g.Count()}개");
            foreach (var r in g.GroupBy(p => p.Leader?.S.Match ?? 0).OrderBy(r => r.Key))
            {
                if (r.Key == 0) { o.AppendLine($"       방 없음: " + string.Join(" · ", r.Select(p => $"파티{p.Id}({p.Alive}인) 「{p.Leader?.S.Status}」"))); continue; }
                var l = FakeSteam.Lobbies.TryGetValue(r.Key, out var lobby) ? lobby : null;
                if (l == null) { o.AppendLine($"       방 {r.Key % 100000}: Steam에 없음"); continue; }
                string d(string k) => l.Data.TryGetValue(k, out var v) ? v : "?";
                var roster = rosterId.Matches(d("roster")).Cast<Match>().Select(x => ulong.Parse(x.Groups[1].Value)).ToList();
                var teams = Regex.Matches(d("roster"), "\"id\":(\\d+),\"team\":(\\d)").Cast<Match>().ToDictionary(x => ulong.Parse(x.Groups[1].Value), x => x.Groups[2].Value);
                string side(Party p) => string.Join("", p.Members.Where(m => teams.ContainsKey(m.Id)).Select(m => teams[m.Id]).Distinct());
                var inRoom = l.Members.Select(id => players.TryGetValue(id, out var q) ? q.P : null).Where(p => p != null).Distinct().ToList();
                ulong.TryParse(d("host"), out ulong host);
                o.AppendLine($"       방 {r.Key % 100000} ({now - l.Created:0}초 된 방 · Steam {l.Members.Count}명 · 명단 {roster.Count}명 · fit {d("fit")} · free {d("free0")}/{d("free1")} · 물리 담당 {FakeSteam.P(host)} · 주인 {FakeSteam.P(l.Owner)} · 검색에 보임 {(l.Bucket != null && l.Joinable ? "예" : "아니오")}): " +
                    string.Join(" · ", inRoom.Select(p => $"파티{p.Id}({p.Alive}인, 편 {side(p)}{(p.Members.Any(m => m.Id == host) ? ", 물리 담당 파티" : "")}{(p.Members.Any(m => m.Id == l.Owner) ? ", 주인 파티" : "")}) 「{p.Leader?.S.Status}」")));
            }
        }
        return o.ToString();
    }

    static bool TakeMatch(int[] counts, int size)
    {
        foreach (var a in Teams(counts, size, 6))
        {
            for (int i = 1; i <= 6; i++) counts[i] -= a[i];
            foreach (var b in Teams(counts, size, 6))
            {
                for (int i = 1; i <= 6; i++) counts[i] -= b[i];
                return true;
            }
            for (int i = 1; i <= 6; i++) counts[i] += a[i];
        }
        return false;
    }
    // Every way to make a side of exactly `left` from the parties in `counts` (largest parties first, none above `max`).
    static IEnumerable<int[]> Teams(int[] counts, int left, int max)
    {
        if (left == 0) { yield return new int[7]; yield break; }
        for (int s = Math.Min(left, max); s >= 1; s--)
        {
            if (counts[s] == 0) continue;
            counts[s]--;
            foreach (var rest in Teams(counts, left - s, s)) { rest[s]++; counts[s]++; yield return rest; counts[s]--; }
            counts[s]++;
        }
    }

    // ---- the summary ----
    static string F0(double v) => v.ToString("0", CultureInfo.InvariantCulture);
    static string P(List<double> list, double q)
    {
        if (list.Count == 0) return "-";
        var sorted = list.OrderBy(x => x).ToList();
        return sorted[Math.Min(sorted.Count - 1, (int)Math.Floor(q * sorted.Count))].ToString("0", CultureInfo.InvariantCulture);
    }

    static void Report(double wall)
    {
        int arrived = parties.Sum(p => p.Members.Count);
        var waiting = parties.Where(p => p.FirstQueued >= 0 && p.Matched < 0 && !p.Left && p.Alive > 0).ToList();
        int waitingPlayers = waiting.Sum(p => p.Alive);
        var neverQueued = parties.Where(p => p.FirstQueued < 0 && !p.Left && p.Alive > 0).ToList();
        int joinsMatch = (int)FakeSteam.JoinsMatch;
        double refused = joinsMatch == 0 ? 0 : 100.0 * (FakeSteam.JoinsMatchFull + FakeSteam.JoinsMatchNotAllowed + FakeSteam.JoinsMatchGone) / joinsMatch;
        var o = new StringBuilder();
        o.AppendLine($"== {cfg.Name}: 플레이어 {arrived:N0} (파티 {parties.Count:N0}) · 모의 {now:0}초 · 실제 {wall:0}초 · 씨앗 {cfg.Seed}");
        o.AppendLine($"   경기 {matches:N0} (폰 러쉬 {matchesPR:N0} · 소드 파이트 {matchesSF:N0}) · 경기에 들어간 {matchedPlayers:N0}명 · 끝까지 못 잡힌 {waitingPlayers:N0}명 (파티 {waiting.Count:N0}) · 매칭 시작 전 {neverQueued.Sum(p => p.Alive)}명 · 포기 {gaveUp:N0}명 · 게임 꺼짐 {crashed:N0}명");
        double lastAt = plan.Count > 0 ? plan[plan.Count - 1].at : 0, window = (overflowAt >= 0 ? overflowAt : lastAt) - cfg.Warm;
        string throughput = "-", growth = "-";
        if (aliveAtWarm >= 0 && aliveAtLast >= 0 && window > 30)
        {
            throughput = ((matchedAtLast - matchedAtWarm) / window).ToString("0.0", CultureInfo.InvariantCulture);
            growth = ((aliveAtLast - aliveAtWarm) / window).ToString("0.0", CultureInfo.InvariantCulture);
            o.AppendLine($"   {cfg.Warm:0}~{cfg.Warm + window:0}초: 도착 초당 {(cfg.Rate > 0 ? cfg.Rate : cfg.Players / Math.Max(1, cfg.Over)):0.0}명 · 경기로 나감 초당 {throughput}명 · 기다리는 사람 {aliveAtWarm:N0} → {aliveAtLast:N0}명 (초당 {growth}명씩 늘어남)" + (overflowAt >= 0 ? $" · 살아 있는 플레이어가 {cfg.MaxAlive:N0}명을 넘어 {overflowAt:0}초에 멈춤" : ""));
        }
        o.AppendLine($"   대기 초 p50/p90/p99/max: 폰 러쉬 {P(waitsPR, .5)}/{P(waitsPR, .9)}/{P(waitsPR, .99)}/{P(waitsPR, 1)} ({waitsPR.Count}) · 소드 파이트 {P(waitsSF, .5)}/{P(waitsSF, .9)}/{P(waitsSF, .99)}/{P(waitsSF, 1)} ({waitsSF.Count})");
        o.AppendLine("   파티 크기별 대기 p50/p90: " + string.Join(" · ", waitsBySize.OrderBy(x => x.Key).Select(x => $"{x.Key}인 {P(x.Value, .5)}/{P(x.Value, .9)} ({x.Value.Count})")));
        int missed = Missed(waiting, out string missedDetail);
        o.AppendLine($"   끝에 남은 파티들끼리 만들 수 있었던 경기: {(missed == 0 ? "없음" : $"{missed}경기 - {missedDetail}")}");
        if (missed > 0) o.Append(Stuck(waiting));
        if (waiting.Count > 0)
            o.AppendLine("   못 잡힌 파티: " + string.Join(" · ", waiting.GroupBy(p => $"{(GameModes.PawnRush(p.Mode) ? "폰 러쉬" : "소드")} {p.Size}v{p.Size} {p.Members.Count}인").OrderBy(g => g.Key)
                .Select(g => $"{g.Key} {g.Count()}개(기다린 p50 {P(g.Select(p => now - p.FirstQueued).ToList(), .5)}초)")));
        o.AppendLine($"   Steam: 경기 방 입장 {joinsMatch:N0} · 거절 {refused:0.0}% (가득 {FakeSteam.JoinsMatchFull:N0} · 막힘 {FakeSteam.JoinsMatchNotAllowed:N0} · 없어짐 {FakeSteam.JoinsMatchGone:N0}) · 다른 방 입장 거절 {FakeSteam.JoinsOtherRefused:N0}/{FakeSteam.JoinsOther:N0} · 검색 {FakeSteam.Searches:N0} (50개 넘김 {FakeSteam.SearchesCapped:N0} · 취소된 검색 {FakeSteam.SearchesSuperseded:N0}) · 방 데이터 최대 {FakeSteam.PeakBytes:N0}B · 8KB 넘어 실패한 쓰기 {FakeSteam.WritesTooBig:N0} · 주인 아닌 쓰기 {FakeSteam.WritesOwnerless:N0} · 사라진 쓰기 {FakeSteam.WritesLost:N0} · 방 최대 {FakeSteam.PeakLobbies:N0} (경기 방 {FakeSteam.PeakMatchRooms:N0}) · 한 방 최대 인원 {FakeSteam.PeakMembers}");
        foreach (var g in parties.Where(p => p.Matched >= 0 && p.FirstQueued >= cfg.Warm).GroupBy(p => GameModes.PawnRush(p.Mode) ? "폰 러쉬" : "소드 파이트"))
        {
            double avg(Func<Party, double> f) => g.Average(f);
            o.AppendLine($"   잡힌 파티 평균({g.Key} {g.Count():N0}개): 방 밖 {avg(p => p.Outside):0}초 · 방 안 {avg(p => p.Inside):0}초 · 들어간 방 {avg(p => p.RoomsEntered):0.0}개 · 방 만듦 {avg(p => p.Created):0.00} · Steam 검색 {avg(p => p.SteamSearches):0.0} · 방 입장 시도 {avg(p => p.Joins):0.0} (가득 {avg(p => p.JoinsFull):0.0} · 막힘 {avg(p => p.JoinsDenied):0.0} · 없어짐 {avg(p => p.JoinsGone):0.0})");
        }
        o.AppendLine($"   사라진 방 데이터 쓰기(키별): {string.Join(" · ", FakeSteam.LostKeys.OrderByDescending(x => x.Value).Take(10).Select(x => $"{x.Key} {x.Value:N0}"))}");
        o.AppendLine($"   주인 아닌 쓰기(키별): {string.Join(" · ", FakeSteam.OwnerlessKeys.OrderByDescending(x => x.Value).Take(10).Select(x => $"{x.Key} {x.Value:N0}"))} · 메모리 최대 {memPeak}MB");
        o.AppendLine($"   위반: " + (violations.Count == 0 ? "없음" : string.Join(" · ", violations.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))));
        foreach (var e in examples) o.AppendLine($"     예) {e.Key}: {string.Join(" / ", e.Value)}");
        o.AppendLine("   매칭이 저절로 멈춤(화면 글): " + (stops.Count == 0 ? "없음" : string.Join(" · ", stops.OrderByDescending(x => x.Value).Take(8).Select(x => $"「{x.Key}」 {x.Value}"))));
        o.AppendLine("   화면 오류 글: " + (errors.Count == 0 ? "없음" : string.Join(" · ", errors.OrderByDescending(x => x.Value).Take(8).Select(x => $"「{x.Key}」 {x.Value}"))));
        o.AppendLine("   세션 기록 많은 순: " + string.Join(" · ", diag.OrderByDescending(x => x.Value).Take(14).Select(x => $"{x.Key} {x.Value}")));
        Console.WriteLine(o.ToString());
        if (cfg.Out != "")
        {
            var json = new StringBuilder("{");
            void add(string k, object v) { if (json.Length > 1) json.Append(','); json.Append('"').Append(k).Append("\":").Append(v is string str ? "\"" + str.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" : Convert.ToString(v, CultureInfo.InvariantCulture)); }
            add("name", cfg.Name); add("seed", cfg.Seed); add("players", arrived); add("parties", parties.Count); add("simSeconds", F0(now)); add("wallSeconds", F0(wall));
            add("matches", matches); add("matchesPR", matchesPR); add("matchesSF", matchesSF); add("matched", matchedPlayers); add("unmatched", waitingPlayers);
            add("unmatchedParties", waiting.Count); add("notQueued", neverQueued.Sum(p => p.Alive)); add("gaveUp", gaveUp); add("crashed", crashed);
            add("prP50", P(waitsPR, .5)); add("prP90", P(waitsPR, .9)); add("prP99", P(waitsPR, .99)); add("sfP50", P(waitsSF, .5)); add("sfP90", P(waitsSF, .9)); add("sfP99", P(waitsSF, .99));
            add("refusedPct", refused.ToString("0.0", CultureInfo.InvariantCulture)); add("joinsMatch", joinsMatch); add("searches", FakeSteam.Searches); add("capped", FakeSteam.SearchesCapped);
            add("superseded", FakeSteam.SearchesSuperseded); add("peakBytes", FakeSteam.PeakBytes); add("tooBig", FakeSteam.WritesTooBig); add("lostWrites", FakeSteam.WritesLost);
            add("peakRooms", FakeSteam.PeakMatchRooms); add("alivePeak", alivePeak); add("shortStarts", shortStarts);
            add("rate", (cfg.Rate > 0 ? cfg.Rate : cfg.Players / Math.Max(1, cfg.Over)).ToString("0.0", CultureInfo.InvariantCulture));
            add("throughput", throughput); add("queueGrowth", growth); add("aliveAtWarm", aliveAtWarm); add("aliveAtLast", aliveAtLast);
            add("overflowAt", F0(overflowAt)); add("memPeakMB", memPeak); add("missed", missed); add("missedDetail", missedDetail);
            var done = parties.Where(p => p.Matched >= 0 && p.FirstQueued >= cfg.Warm).ToList();
            if (done.Count > 0)
            {
                add("outside", done.Average(p => p.Outside).ToString("0", CultureInfo.InvariantCulture)); add("inside", done.Average(p => p.Inside).ToString("0", CultureInfo.InvariantCulture));
                add("joinsPerParty", done.Average(p => p.Joins).ToString("0.0", CultureInfo.InvariantCulture)); add("searchesPerParty", done.Average(p => p.SteamSearches).ToString("0.0", CultureInfo.InvariantCulture));
                add("createdPerParty", done.Average(p => p.Created).ToString("0.00", CultureInfo.InvariantCulture));
            }
            add("lostKeys", string.Join(" · ", FakeSteam.LostKeys.OrderByDescending(x => x.Value).Take(6).Select(x => $"{x.Key} {x.Value}")));
            add("violations", string.Join(" · ", violations.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}")));
            add("stops", string.Join(" · ", stops.OrderByDescending(x => x.Value).Take(6).Select(x => $"{x.Key} {x.Value}")));
            add("errors", string.Join(" · ", errors.OrderByDescending(x => x.Value).Take(6).Select(x => $"{x.Key} {x.Value}")));
            add("waitingKinds", string.Join(" · ", waiting.GroupBy(p => $"{(GameModes.PawnRush(p.Mode) ? "PR" : "SF")}{p.Size} {p.Members.Count}인").OrderBy(g => g.Key).Select(g => $"{g.Key}×{g.Count()}")));
            json.Append('}');
            File.AppendAllText(cfg.Out, json + "\n", new UTF8Encoding(false));
            File.WriteAllText(Path.ChangeExtension(cfg.Out, null) + "_" + cfg.Name + "_s" + cfg.Seed + "_series.csv", series.ToString(), new UTF8Encoding(false));
            File.AppendAllText(Path.ChangeExtension(cfg.Out, ".txt"), o + "\n", new UTF8Encoding(false));
        }
    }

    static void Table(string file)
    {
        var rows = File.ReadAllLines(file).Where(x => x.Trim().StartsWith("{")).Select(x => new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(x)).ToList();
        string g(Dictionary<string, object> r, string k) => r.TryGetValue(k, out var v) ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
        Console.WriteLine("| 판 | 씨앗 | 플레이어 | 경기(폰/소드) | 못 잡힌 | 포기 | 폰 러쉬 대기 p50/p90/p99 | 소드 대기 p50/p90/p99 | 입장 거절 | 50개 넘김 | 방 데이터 최대 | 위반 |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var r in rows)
            Console.WriteLine($"| {g(r, "name")} | {g(r, "seed")} | {g(r, "players")} | {g(r, "matches")} ({g(r, "matchesPR")}/{g(r, "matchesSF")}) | {g(r, "unmatched")} | {g(r, "gaveUp")} | {g(r, "prP50")}/{g(r, "prP90")}/{g(r, "prP99")} | {g(r, "sfP50")}/{g(r, "sfP90")}/{g(r, "sfP99")} | {g(r, "refusedPct")}% | {g(r, "capped")} | {g(r, "peakBytes")} | {(g(r, "violations") == "" ? "없음" : g(r, "violations"))} |");
    }
}
