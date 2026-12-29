// Capacity simulation: how many players at once the game's matching holds. The game's own SteamSession, one per waiting
// player, against SteamWorld (Steam with assumed delays, regions and brakes).
//
// Two ways to bring players:
//   ccu=N            a population of N that lives: lobby -> matching -> match (its players are only a note meanwhile) ->
//                    result -> matching again or the lobby -> ... -> home, and somebody new in its place. So N players at
//                    once are really N, not "arrivals a second times a guess" (that was the old way);
//   rate= over=      arrivals a second (the old simulation's way, kept to hold the two against each other).
//
// Waits are read with a survival estimate (Kaplan-Meier): a party that gave up, or was still waiting at the end, counts as
// "waited at least this long". The old way read only parties that got a match, so few players looked better than they were.
//
//   dotnet CrowdSim.dll <name> key=value ...     (keys: Parse below)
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

public static class CrowdSim
{
    sealed class Cfg
    {
        public string Name = "run", Out = "", Args = "";
        public int Seed = 1, MaxAlive = 0, Players = 0;
        public double Ccu = 0, Rate = 0, Over = 60, RunFor = 240, Warm = 120, Measure = 240, Tail = 90, MaxWall = 0;
        public double PawnRushShare = .6, PawnRush5Share = 1, YardShare = .4, CrashPerMinute = .002, Patience = 300, PatienceMin = 60, Requeue = .7;
        public double[] Mix = { 50, 25, 12, 8, 3, 2 };
        // The round trip of a player (closed loop).
        public double MatchPR = 606, MatchSF = 294, MatchSpread = .2, Again = .6, AgainMin = 6, AgainMean = 8, LobbyMin = 15, LobbyMean = 440, Session = 5400;
        public double[] Shares = { 1 }; public string Near = "";
        // R1230: a world of places (World.cs) in place of regions=: who lives where, how far Steam's own filter looks by default and at "Far"
        // (ms between relays: nobody knows, so a list has both), the share of friends who live elsewhere, and of leaders who press 먼 방도 찾기.
        public string World = ""; public double SteamNear = 100, SteamFar = 230, Abroad = 0, Ask = 0;
        public double OutageAt = -1, OutageFor = 60, BackSpread = 30;
        public double StuckRestart = 0;    // a player whose party room Steam took away starts the game again after 20 s and this many more on average (0: never; only an outage does it)
        public double DropMin = 10, DropMax = 40;
        public double Surge = 0, SurgeAt = 0, SurgeOver = 60;    // extra players that log in and press at once
        public bool KeepSize = true;       // those who go home are replaced by whole parties (off: only by as many as one party left behind, which wears parties down to single players)
        public double Fun = 0;             // the share of Pawn Rush players that queue for its second version (a queue of its own)
        public bool Diag, Progress;
    }

    sealed class Party
    {
        public int Id, Region, Size; public string Mode; public bool Broken, Gone; public ulong[] People; public int[] Fit, Where; public double[] Homes; public double AskAt = -1;
        public double LeaveAt, Patience, Born; public int Trip, Playing; public bool Again;
        public readonly List<Player> Live = new List<Player>();
        public double Spawned, Queued = -1, FirstQueued = -1, RequeueAt = -1, YardAt = -1;
        public bool Formed, WantYard, YardAsked, Stopping, Matched, Left;
        public int Searches, Cancels, Stops, Rounds;
        public double Outside, Inside; public int RoomsEntered; public ulong LastRoom; public bool Knocked, SeatSeen;
        public Player Leader { get { foreach (var m in Live) if (!m.Off && !m.Done && m.S.Online && m.S.IsLeader) return m; return null; } }
        public int Alive { get { int n = 0; foreach (var m in Live) if (!m.Off) n++; return n; } }
    }
    sealed class Player
    {
        public SimUser U; public SteamSession S; public Party P; public int Slot;
        public bool Off, Done; public double StartedAt = -1, OffAt = -1; public ulong StartedRoom;
        public double YardWantedAt = -1, YardLoad, NextTry, StuckSince = -1, StuckFor; public string LastError = "";
    }
    sealed class Room { public ulong Id; public double First; public readonly HashSet<ulong> Started = new HashSet<ulong>(); }

    static double SlotSeconds = 0.0175; static int Slots = 15;    // each session looks at its state every Slots x SlotSeconds (tick=<s> slots=<n>); the game does every frame
    static Cfg cfg; static System.Random rng;
    static List<Player>[] wheel;
    static readonly Dictionary<ulong, Player> players = new Dictionary<ulong, Player>();
    static readonly Dictionary<ulong, Room> rooms = new Dictionary<ulong, Room>();
    static readonly PriorityQueue<Action, double> events = new PriorityQueue<Action, double>();
    static void At(double t, Action a) => events.Enqueue(a, t);
    static int slotNext, partyNext; static ulong nextId = 76561198000000000UL; static double now;

    // ---- what is measured ----
    struct Spell { public bool PR; public string Mode; public int People, Region; public double Wait; public bool Got, Open; }
    static readonly List<Spell> spells = new List<Spell>();           // from a press of 매칭 시작 to a match, or to giving up
    static readonly List<Spell> whole = new List<Spell>();            // from the first press to a match, whatever came between
    static readonly Dictionary<string, int> diag = new Dictionary<string, int>(), errors = new Dictionary<string, int>(), stops = new Dictionary<string, int>(), violations = new Dictionary<string, int>();
    static readonly Dictionary<string, List<string>> examples = new Dictionary<string, List<string>>();
    static int matches, matchesPR, matchesSF, matchedPlayers, crashed, gaveUp, pressed, pressedParties, alivePeak, inQueue, inMatch, population;
    static bool counting; static double countFrom, countTo;
    static int matchedCounted, pressedCounted, givenUpCounted, matchesCounted; static double queueSum, matchSum; static int samples;
    static int queueAtFrom = -1, queueAtTo = -1; static readonly List<(double t, int q)> queueLine = new List<(double, int)>();
    static readonly List<double> roomFill = new List<double>();       // seconds from a room's making to its start
    static readonly StringBuilder series = new StringBuilder();
    static long ticks; static int shortStart, emptySeats;
    static int startedInQueue; static double startedSum;              // of those counted in the queue: already in a started match, a few seconds before the driver takes them out
    // A party leader's knocks: let in or not, and seated in the room or out again without a seat. And who pressed 매칭 취소 at least once.
    static long leadTries, leadRefused, leadIn, leadSeated; static long quitOnce;
    static void Tried(ulong id, bool ok)
    {
        if (!counting || !players.TryGetValue(id, out var q) || q.P.Live.Count == 0 || !ReferenceEquals(q.P.Live[0], q)) return;
        leadTries++; if (!ok) leadRefused++;
    }
    // The most a player asked of Steam in any 10 / 60 seconds of its time in the matching.
    static readonly List<int> joins10 = new List<int>(), joins60 = new List<int>(), searches10 = new List<int>(), searches60 = new List<int>(), creates60 = new List<int>(), writes10 = new List<int>(), roomsIn = new List<int>();
    static long sessionsMade, denied15, denied25, searchDenied; static double sessionSeconds, joinsAll, searchesAll, writesAll, createsAll, chatsAll;
    static double sumOutside, sumInside; static long sumRooms; static int gotParties;

    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        cfg = Parse(args);
        wheel = Enumerable.Range(0, Slots).Select(_ => new List<Player>()).ToArray();
        var watch = Stopwatch.StartNew();
        Run(watch);
        Report(watch.Elapsed.TotalSeconds);
        return 0;
    }

    static Cfg Parse(string[] args)
    {
        var c = new Cfg(); c.Args = string.Join(" ", args);
        if (args.Length > 0 && !args[0].Contains("=")) c.Name = args[0];
        foreach (string a in args.Where(a => a.Contains("=")))
        {
            string k = a.Substring(0, a.IndexOf('=')), v = a.Substring(a.IndexOf('=') + 1);
            double d() => double.Parse(v, CultureInfo.InvariantCulture);
            switch (k)
            {
                case "ccu": c.Ccu = d(); break;
                case "players": c.Players = int.Parse(v); break;
                case "over": c.Over = d(); break;
                case "rate": c.Rate = d(); break;
                case "for": c.RunFor = d(); break;
                case "warm": c.Warm = d(); break;
                case "measure": c.Measure = d(); break;
                case "tail": c.Tail = d(); break;
                case "maxwall": c.MaxWall = d(); break;
                case "pr": c.PawnRushShare = d(); break;
                case "pr5": c.PawnRush5Share = d(); break;
                case "yard": c.YardShare = d(); break;
                case "crash": c.CrashPerMinute = d(); break;
                case "patience": c.Patience = d(); break;
                case "patiencemin": c.PatienceMin = d(); break;
                case "requeue": c.Requeue = d(); break;
                case "mix": c.Mix = v.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); break;
                case "seed": c.Seed = int.Parse(v); break;
                case "maxalive": c.MaxAlive = int.Parse(v); break;
                case "matchpr": c.MatchPR = d(); break;
                case "matchsf": c.MatchSF = d(); break;
                case "matchspread": c.MatchSpread = d(); break;
                case "again": c.Again = d(); break;
                case "againmin": c.AgainMin = d(); break;
                case "againmean": c.AgainMean = d(); break;
                case "lobbymin": c.LobbyMin = d(); break;
                case "lobbymean": c.LobbyMean = d(); break;
                case "session": c.Session = d(); break;
                case "regions": c.Shares = v.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); break;
                case "near": c.Near = v; break;
                case "world": if (v == "table") { Console.WriteLine(global::World.Table()); Environment.Exit(0); } c.World = v; c.Shares = global::World.Crowds[v]; break;
                case "steamnear": c.SteamNear = d(); break;
                case "steamfar": c.SteamFar = d(); break;
                case "abroad": c.Abroad = d(); break;
                case "ask": c.Ask = d(); break;
                case "outage": { var p = v.Split(':'); c.OutageAt = double.Parse(p[0], CultureInfo.InvariantCulture); if (p.Length > 1) c.OutageFor = double.Parse(p[1], CultureInfo.InvariantCulture); if (p.Length > 2) c.BackSpread = double.Parse(p[2], CultureInfo.InvariantCulture); break; }
                case "keepsize": c.KeepSize = v == "1"; break;
                case "fun": c.Fun = d(); break;
                case "stuck": c.StuckRestart = double.Parse(v, CultureInfo.InvariantCulture); break;
                case "drop": { var p = v.Split('-'); c.DropMin = double.Parse(p[0], CultureInfo.InvariantCulture); c.DropMax = double.Parse(p[1], CultureInfo.InvariantCulture); break; }
                case "surge": { var p = v.Split(':'); c.Surge = double.Parse(p[0], CultureInfo.InvariantCulture); c.SurgeAt = double.Parse(p[1], CultureInfo.InvariantCulture); c.SurgeOver = double.Parse(p[2], CultureInfo.InvariantCulture); break; }
                case "diag": c.Diag = v == "1"; break;
                case "progress": c.Progress = v == "1"; break;
                case "steam": SteamPace(v); break;
                case "tick": SlotSeconds = d(); break;
                case "slots": Slots = int.Parse(v); break;
                case "wake": Steam.Waking = v == "1"; SlotSeconds = Steam.Waking ? 0.0175 : 0.0525; Slots = Steam.Waking ? 15 : 5; break;
                case "half": Steam.HalfWay = v == "1"; break;
                case "fresh": Steam.Fresh = v == "1"; break;
                case "round": { double hold = c.PawnRushShare * c.MatchPR + (1 - c.PawnRushShare) * c.MatchSF, rest = d() - hold - 18, quick = c.AgainMin + c.AgainMean; c.LobbyMean = Math.Max(5, (rest - c.Again * quick) / Math.Max(.01, 1 - c.Again) - c.LobbyMin); break; }
                case "holdroom": HoldRoom = d(); break;
                case "oneframe": Steam.OneFrame = v == "1"; break;
                case "trace": Steam.Tracing = v == "1"; break;
                case "ghosts": Steam.Ghosts = v == "1"; break;
                case "room": roomAsked = 109775240000000000UL + ulong.Parse(v); Steam.Tracing = true; break;
                case "order": Steam.Order = v == "newest" ? ResultOrder.Newest : v == "random" ? ResultOrder.Random : v == "shuffled" ? ResultOrder.Shuffled : ResultOrder.Oldest; break;
                case "cap": Steam.ResultCap = int.Parse(v); break;
                case "doorlag": Steam.DoorLag = (float)d(); break;
                case "partlate": Steam.PartLate = v == "1"; break;
                case "alllate": Steam.AllLate = v == "1"; break;
                case "data": Steam.DataDelay = Delay.Parse(v); break;
                case "mdata": Steam.MemberDataDelay = Delay.Parse(v); break;
                case "owner": Steam.OwnerDelay = Delay.Parse(v); break;
                case "chat": Steam.ChatDelay = Delay.Parse(v); break;
                case "view": Steam.MemberViewDelay = (float)d(); break;
                case "lag": Steam.SearchLag = (float)d(); break;
                case "say": sayTo = v; break;
                case "ordered": Steam.Ordered = v == "1"; break;
                case "slotlag": Steam.SlotLag = (float)d(); break;
                case "uncut": Steam.Uncut = v == "1"; break;
                case "headcount": Steam.Headcount = (int)d(); break;
                case "headseen": Steam.HeadSeen = d() == 1; break;
                case "datagap": Steam.DataGap = (float)d(); break;
                case "search": Steam.SearchDelay = Delay.Parse(v); break;
                case "join": Steam.JoinDelay = Delay.Parse(v); break;
                case "create": Steam.CreateDelay = Delay.Parse(v); break;
                case "joinlimit": Steam.JoinBrake = Brake.Parse(v); break;
                case "createlimit": Steam.CreateBrake = Brake.Parse(v); break;
                case "searchgap": { var p = v.Split(':'); Steam.SearchGap = float.Parse(p[0], CultureInfo.InvariantCulture); Steam.SearchGapFails = p.Length > 1 && p[1] == "fail"; break; }
                case "createfail": Steam.CreateFailShare = d(); break;
                case "searchfail": Steam.SearchFailShare = d(); break;
                case "joinfail": Steam.JoinFailShare = d(); break;
                case "flicker": Steam.FlickerShare = d(); break;
                case "person": Steam.PersonShare = d(); break;
                case "out": c.Out = v; break;
                default: if (!Extra(k, v)) throw new ArgumentException("unknown key " + k); break;
            }
        }
        return c;
    }
    // How fast Steam is: as measured with a dozen players (R: 11-15 ~ 12-22), as the old simulation assumed, between the two, and crowded.
    static void SteamPace(string v)
    {
        void Set(string search, string join, string create, string data, string mdata, string owner, string chat, float view, float lag)
        { Steam.SearchDelay = Delay.Parse(search); Steam.JoinDelay = Delay.Parse(join); Steam.CreateDelay = Delay.Parse(create); Steam.DataDelay = Delay.Parse(data); Steam.MemberDataDelay = Delay.Parse(mdata); Steam.OwnerDelay = Delay.Parse(owner); Steam.ChatDelay = Delay.Parse(chat); Steam.MemberViewDelay = view; Steam.SearchLag = lag; }
        switch (v)
        {
            case "measured": Set("0.2~0.3", "0.18~0.25", "0.15~0.25", "0.18~0.35", "0.35~0.5", "0.4~0.7", "0.2~0.3", .2f, .5f); break;
            case "mixed": Set("0.35~1", "0.25~0.6", "0.25~0.7", "0.3~0.6", "0.25~0.5", "0.6~1.2", "0.12~0.25", .25f, 1f); break;
            case "old": Set("0.3-1", "0.2-0.6", "0.3-0.8", "0.5", "0.3", "1", "0.15", .3f, 1.5f); break;
            case "crowded": Set("1~3.5", "0.5~1.5", "0.6~2", "0.8~1.6", "0.6~1.2", "1.5~3", "0.3~0.6", .6f, 3f); break;
            default: throw new ArgumentException("steam=" + v);
        }
    }
    // Switches of a changed copy of the game's session (the ways to hold more players): set by name on the class
    // ChessFight.Network.Improve when this build has one.
    static int Count(string name) => (int?)typeof(SteamSession).Assembly.GetType("ChessFight.Network.Improve")?.GetField(name)?.GetValue(null) ?? 0;
    // And the game's own of R1197 (Core/MatchFixes.cs): "fixes=0" plays without them, as the game was when the study was made,
    // "fixes=1" with them; "holes=0", "fullrooms=0", "parts=0" and "rest=0" leave one of the four parts out.
    static bool Extra(string key, string value)
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.IgnoreCase;
        var fixes = typeof(SteamSession).Assembly.GetType("ChessFight.Network.MatchFixes");
        var own = fixes?.GetField(key == "fixes" ? "On" : key, any);
        if (own != null && !own.IsLiteral && own.FieldType == typeof(bool)) { own.SetValue(null, value == "1"); return true; }
        // R1230 (Core/MatchReach.cs): "reach=0" plays without the distance, as before it, "reach=1" with it; its numbers by their names.
        var far = typeof(SteamSession).Assembly.GetType("ChessFight.Network.MatchReach")?.GetField(key == "reach" ? "On" : key, any);
        if (far != null && !far.IsLiteral) { far.SetValue(null, far.FieldType == typeof(bool) ? value == "1" : (object)float.Parse(value, CultureInfo.InvariantCulture)); return true; }
        if (key == "fixes" && fixes == null) return value == "0";   // (the study's own copy of the session, -Improved, has none of them)
        var t = typeof(SteamSession).Assembly.GetType("ChessFight.Network.Improve");
        var f = t?.GetField(key, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.IgnoreCase);
        if (f == null) return false;
        if (f.Name == "Spread" && value == "1") Steam.NearKey = "rnd";
        if (f.Name == "BotAfter" && value != "0") shortStarts = true;
        f.SetValue(null, f.FieldType == typeof(bool) ? value == "1" : f.FieldType == typeof(int) ? int.Parse(value) : f.FieldType == typeof(string) ? value : (object)float.Parse(value, CultureInfo.InvariantCulture));
        return true;
    }

    // ---- the run ----
    static void Run(Stopwatch watch)
    {
        Steam.Reset(cfg.Seed * 7919 + 13); rng = new System.Random(cfg.Seed); Steam.OnTry = Tried;
        UnityEngine.Debug.Sink = cfg.Diag || Steam.Tracing || sayTo != "" ? Heard : (Action<string>)null;
        Steam.Regions = cfg.Shares.Length; Steam.Distance = new double[Steam.Regions, Steam.Regions];
        for (int a = 0; a < Steam.Regions; a++) for (int b = 0; b < Steam.Regions; b++) Steam.Distance[a, b] = a == b ? 0 : 2;
        // near=0-1,2-3   those pairs see each other with the Default filter
        foreach (string pair in cfg.Near.Split(',').Where(x => x.Contains('-'))) { int a = int.Parse(pair.Split('-')[0]), b = int.Parse(pair.Split('-')[1]); Steam.Distance[a, b] = Steam.Distance[b, a] = 1; }
        if (cfg.World != "")
            for (int a = 0; a < Steam.Regions; a++) for (int b = 0; b < Steam.Regions; b++)
            { int ms = global::World.Relays(a, b); Steam.Distance[a, b] = a == b ? 0 : ms <= cfg.SteamNear ? 1 : ms <= cfg.SteamFar ? 2 : 3; }
        double end;
        if (cfg.Ccu > 0) { countFrom = cfg.Warm; countTo = cfg.Warm + cfg.Measure; end = countTo + cfg.Tail; Populate(); }
        else { double last = PlanArrivals(); countFrom = cfg.Warm; countTo = last; end = last + cfg.RunFor; }
        if (cfg.Surge > 0) for (int n = 0; n < cfg.Surge;) { var p = NewParty(); n += p.People.Length; double at = cfg.SurgeAt + rng.NextDouble() * cfg.SurgeOver; population += p.People.Length; At(at, () => Spawn(p)); }
        if (cfg.OutageAt >= 0) At(cfg.OutageAt, Outage);
        series.AppendLine("t,alive,queue,inMatch,population,matches,matched,waitingRoomsPR,waitingRoomsSF,searchesPerSec,joinsPerSec,refusedPct");
        double nextHouse = 0, nextSeries = 0; long searches0 = 0, joins0 = 0, refused0 = 0;
        for (long step = 0; ; step++)
        {
            now = step * SlotSeconds; UnityEngine.Time.realtimeSinceStartup = (float)now;
            counting = now >= countFrom && now < countTo;
            Steam.Advance();
            while (events.TryPeek(out var act, out double at) && at <= now) { events.Dequeue(); act(); }
            while (Steam.Wakes.TryPeek(out var woken, out float due) && due <= now)
            { Steam.Wakes.Dequeue(); if (players.TryGetValue(woken.Id, out var w) && !w.Done && !w.Off) { Steam.Me = w.U; w.S.Tick(); ticks++; } }
            var list = wheel[step % Slots];
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i]; if (p.Done || p.Off) continue;
                Steam.Me = p.U; p.S.Tick(); ticks++;
                Drive(p);
            }
            if (now < nextHouse) continue;
            nextHouse = now + 1;
            House();
            if (queueAtFrom < 0 && now >= countFrom) queueAtFrom = inQueue;
            if (queueAtTo < 0 && now >= countTo) queueAtTo = inQueue;
            if (counting) { startedSum += startedInQueue; queueSum += inQueue; matchSum += inMatch; samples++; queueLine.Add((now, inQueue)); }
            if (players.Count > alivePeak) alivePeak = players.Count;
            if (now >= nextSeries)
            {
                nextSeries = now + 5;
                long refused = Steam.JoinsMatchFull + Steam.JoinsMatchNotAllowed + Steam.JoinsMatchGone + Steam.JoinsMatch15;
                int pr = 0, sf = 0; for (int r = 0; r < Steam.Regions; r++) { pr += Steam.Open(r, GameModes.KingRush.Key, "5") + Steam.Open(r, GameModes.KingRush.Key, "6") + Steam.Open(r, GameModes.PawnRushFun.Key, "5"); sf += Steam.Open(r, GameModes.SwordFight.Key, "4"); }
                series.AppendLine(string.Join(",", F0(now), players.Count, inQueue, inMatch, population, matches, matchedPlayers, pr, sf, F1((Steam.SearchesMatch - searches0) / 5.0), F1((Steam.JoinsMatch - joins0) / 5.0),
                    F1(Steam.JoinsMatch == joins0 ? 0 : 100.0 * (refused - refused0) / (Steam.JoinsMatch - joins0))));
                searches0 = Steam.SearchesMatch; joins0 = Steam.JoinsMatch; refused0 = refused;
                if (cfg.Progress) Console.Error.Write($"\r  t={now,6:0} 살아 있는 {players.Count,7} · 줄 {inQueue,7} · 경기 중 {inMatch,7} · 경기 {matches,6}  {watch.Elapsed.TotalSeconds,5:0}초  ");
            }
            if (now >= end) break;
            if (cfg.Ccu <= 0 && events.Count == 0 && inQueue == 0 && now > countTo + 10) break;
            if (cfg.MaxAlive > 0 && players.Count > cfg.MaxAlive) { stopped = "살아 있는 세션이 " + cfg.MaxAlive + "개를 넘음"; break; }
            if (cfg.MaxWall > 0 && watch.Elapsed.TotalSeconds > cfg.MaxWall) { stopped = "시간 상한"; break; }
        }
        if (queueAtTo < 0) { queueAtTo = inQueue; countTo = Math.Min(countTo, now); }
        if (cfg.Progress) Console.Error.WriteLine();
    }
    static string stopped = ""; static bool shortStarts;

    static int DrawSize()
    {
        double r = rng.NextDouble() * cfg.Mix.Sum(); int size = 1;
        for (int i = 0; i < cfg.Mix.Length; i++) { r -= cfg.Mix[i]; if (r < 0) { size = i + 1; break; } }
        return Math.Min(size, MatchFormat.MostParty(GameModes.KingRush.Key));
    }
    static int DrawRegion() { double r = rng.NextDouble() * cfg.Shares.Sum(); for (int i = 0; i < cfg.Shares.Length; i++) { r -= cfg.Shares[i]; if (r < 0) return i; } return 0; }
    static void PickMode(Party p)
    {
        bool pr = p.People.Length > MatchFormat.SwordFightSize || rng.NextDouble() < cfg.PawnRushShare;
        p.Mode = pr ? GameModes.KingRush.Key : GameModes.SwordFight.Key;
        if (pr && cfg.Fun > 0 && rng.NextDouble() < cfg.Fun) p.Mode = GameModes.PawnRushFun.Key;
        p.Size = pr ? (rng.NextDouble() < cfg.PawnRush5Share && p.People.Length <= 5 ? 5 : 6) : MatchFormat.SwordFightSize;
    }
    static Party NewParty(int size = 0)
    {
        if (size == 0) size = DrawSize();
        var p = new Party { Id = ++partyNext, Region = DrawRegion(), People = new ulong[size], Fit = new int[size], LeaveAt = now + -Math.Log(1 - rng.NextDouble()) * cfg.Session, Born = now };
        for (int i = 0; i < size; i++) { p.People[i] = nextId++; p.Fit[i] = 800 + rng.Next(2400); }
        if (cfg.World != "")
        {
            p.Where = new int[size]; p.Homes = new double[size];
            for (int i = 0; i < size; i++) { p.Where[i] = i > 0 && cfg.Abroad > 0 && rng.NextDouble() < cfg.Abroad ? DrawRegion() : p.Region; p.Homes[i] = global::World.DrawHome(p.Where[i], rng); }
        }
        PickMode(p); return p;
    }
    static double Exp(double mean) => -Math.Log(1 - rng.NextDouble()) * mean;
    static double Patience() => cfg.Patience <= 0 ? double.MaxValue : cfg.PatienceMin + Exp(Math.Max(1, cfg.Patience - cfg.PatienceMin));
    static double MatchTime(string mode) { double m = GameModes.PawnRush(mode) ? cfg.MatchPR : cfg.MatchSF; return m * (1 + cfg.MatchSpread * (2 * rng.NextDouble() - 1)); }
    static double Between() => rng.NextDouble() < cfg.Again ? cfg.AgainMin + Exp(cfg.AgainMean) : cfg.LobbyMin + Exp(cfg.LobbyMean);

    // The population as it stands in the middle of an evening: each party somewhere on its round trip.
    static void Populate()
    {
        double between = cfg.Again * (cfg.AgainMin + cfg.AgainMean) + (1 - cfg.Again) * (cfg.LobbyMin + cfg.LobbyMean);
        while (population < cfg.Ccu)
        {
            var p = NewParty(); if (population + p.People.Length > cfg.Ccu) { p.People = p.People.Take((int)(cfg.Ccu - population)).ToArray(); p.Fit = p.Fit.Take(p.People.Length).ToArray(); }
            population += p.People.Length;
            double match = GameModes.PawnRush(p.Mode) ? cfg.MatchPR : cfg.MatchSF, round = match + between + 20, r = rng.NextDouble() * round;
            if (r < match) Plays(p, p.People.Length, match - r);
            else if (r < match + 20) At(r - match, () => Spawn(p));       // those in the queue just now: back in it over the first seconds
            else At(Rest(between), () => Spawn(p));
        }
    }
    // What is left of the time between two matches for somebody met in the middle of it (longer ones are met more often).
    static double Rest(double between)
    {
        bool quick = rng.NextDouble() * between < cfg.Again * (cfg.AgainMin + cfg.AgainMean);
        double least = quick ? cfg.AgainMin : cfg.LobbyMin, mean = quick ? cfg.AgainMean : cfg.LobbyMean;
        return rng.NextDouble() * (least + mean) < least ? rng.NextDouble() * least + Exp(mean) : Exp(mean);
    }
    static double PlanArrivals()
    {
        int total = 0, target = cfg.Rate > 0 ? (int)Math.Round(cfg.Rate * cfg.Over) : cfg.Players; double t = 0, last = 0;
        double sum = cfg.Mix.Sum(), mean = cfg.Mix.Select((w, i) => w * (i + 1)).Sum() / sum;
        while (total < target)
        {
            int size = DrawSize(); if (total + size > target) size = target - total;
            var p = NewParty(size); double at;
            if (cfg.Rate > 0) { t += Exp(mean / cfg.Rate); at = t; } else at = cfg.Over <= 0 ? 0 : rng.NextDouble() * cfg.Over;
            At(at, () => { population += p.People.Length; Spawn(p); }); total += size; if (at > last) last = at;
        }
        return last;
    }
    static readonly HashSet<Party> playing = new HashSet<Party>();
    static void Plays(Party p, int n, double length)
    {
        inMatch += n; p.Playing = n; playing.Add(p); int trip = ++p.Trip;
        At(now + length, () => { if (p.Trip != trip) return; playing.Remove(p); inMatch -= n; Back(p); });
    }
    // Out of a match: again, or home (and somebody new comes in its place).
    static void Back(Party p)
    {
        if (p.Broken || now > p.LeaveAt) { Replace(p.People.Length); p.Gone = true; return; }
        if (rng.NextDouble() < .25) PickMode(p);
        At(now + Between(), () => Spawn(p));
    }
    static int owed, nextSize;
    static void Replace(int people)
    {
        if (cfg.KeepSize)
        {
            owed += people;
            while (true)
            {
                if (nextSize == 0) nextSize = DrawSize(); if (owed < nextSize) return;
                owed -= nextSize; var np = NewParty(nextSize); nextSize = 0; At(now + cfg.LobbyMin + Exp(cfg.LobbyMean), () => Spawn(np));
            }
        }
        while (people > 0) { int size = Math.Min(DrawSize(), people); people -= size; var p = NewParty(size); At(now + cfg.LobbyMin + Exp(cfg.LobbyMean), () => Spawn(p)); }
    }

    static void Spawn(Party p)
    {
        if (Steam.Down) { At(now + 5 + rng.NextDouble() * cfg.BackSpread, () => Spawn(p)); return; }
        // In the game while Steam was away: its session still holds the number of a party room that is gone, and 매칭 시작 does nothing.
        if (cfg.OutageAt >= 0 && now > cfg.OutageAt && p.Born < cfg.OutageAt && !p.Again && !PartyBack)
        {
            p.Again = true; stuckPeople += p.People.Length; if (cfg.StuckRestart <= 0) { stuckNow += p.People.Length; return; }
            At(now + 20 + Exp(cfg.StuckRestart), () => Spawn(p)); return;
        }
        p.Live.Clear(); p.Spawned = now; p.Queued = p.FirstQueued = p.RequeueAt = p.YardAt = -1; p.Formed = p.YardAsked = p.Stopping = p.Matched = p.Left = false;
        p.WantYard = rng.NextDouble() < cfg.YardShare; p.Patience = Patience(); p.Searches = p.Cancels = p.Stops = p.RoomsEntered = 0; p.Outside = p.Inside = 0; p.LastRoom = 0;
        for (int i = 0; i < p.People.Length; i++)
        {
            var u = new SimUser(p.People[i], p.Where == null ? p.Region : p.Where[i]); Steam.Users[u.Id] = u;
            if (p.Where != null) { u.Place = p.Where[i]; u.Home = p.Homes[i]; u.Ping = global::World.Text(u.Place, u.Home); }
            var q = new Player { U = u, P = p, Slot = slotNext++ % Slots };
            Steam.Me = u;
            q.S = new SteamSession("0.1.0", allowPublicBots: false); q.S.LocalFitness = p.Fit[i]; q.S.Initialize();
            p.Live.Add(q); players[u.Id] = q; wheel[q.Slot].Add(q); sessionsMade++;
        }
    }

    // ---- what a player does (as the old simulation has it) ----
    static void Drive(Player p)
    {
        var s = p.S; var party = p.P;
        if (!s.Online) return;
        if (!ReferenceEquals(s.Error, p.LastError)) { if (s.Error != p.LastError && s.Error != "") Count(errors, Norm(s.Error)); p.LastError = s.Error; }
        if (s.Started && p.StartedAt < 0) { p.StartedAt = now; p.StartedRoom = s.Match; Begin(p); }
        Scene(p);
        if (p.StartedAt >= 0 || party.Left) return;
        if (party.Queued >= 0 && cfg.CrashPerMinute > 0 && rng.NextDouble() < cfg.CrashPerMinute * Slots * SlotSeconds / 60) { PowerOff(p); return; }
        if (!party.Formed) { Form(p); return; }
        if (s.IsLeader) Lead(p);
    }
    static void Form(Player p)
    {
        var party = p.P; var s = p.S; var first = party.Live[0];
        if (p == first)
        {
            if (s.Party != 0 && !s.Busy && s.PartyMembers.Length == party.Alive && party.Live.All(m => m.Off || m.S.Party == s.Party)) party.Formed = true;
            return;
        }
        if (first.Off || first.S.Party == 0 || s.Party == first.S.Party || s.Party == 0 || s.Busy || now < p.NextTry) return;
        s.JoinParty(first.S.Party); p.NextTry = now + 3;
    }
    static void Lead(Player p)
    {
        var s = p.S; var party = p.P;
        if (party.Queued >= 0)
        {
            if (s.Match == 0) party.Outside += Slots * SlotSeconds; else party.Inside += Slots * SlotSeconds;
            if (s.Match != party.LastRoom)
            {
                if (party.Knocked && counting) { leadIn++; if (party.SeatSeen) leadSeated++; }
                party.Knocked = s.Match != 0 && Steam.Lobbies.TryGetValue(s.Match, out var came) && came.Owner != p.U.Id; party.SeatSeen = false;
            }
            if (s.Match != 0 && s.Roster.ContainsKey(p.U.Id)) party.SeatSeen = true;
            if (s.Match != 0 && s.Match != party.LastRoom) { party.RoomsEntered++; if (cfg.World != "") Entered(party, s.Match); }
            party.LastRoom = s.Match;
        }
        if (party.Stopping)
        {
            if (s.Leaving) return;
            party.Stopping = false; party.Cancels++;
            if (rng.NextDouble() < cfg.Requeue) party.RequeueAt = now + 3 + rng.NextDouble() * 12;
            else GiveUp(party);
            return;
        }
        if (party.Queued < 0)
        {
            if (now < party.RequeueAt || s.Busy) return;
            s.SetMode(party.Mode); s.SetSize(party.Size); s.FindMatch();
            if (!s.Searching) { Count(stops, "매칭 시작이 안 됨: " + Norm(s.Error)); party.RequeueAt = now + 5; return; }
            party.AskAt = cfg.Ask > 0 && rng.NextDouble() < cfg.Ask ? 2 + rng.NextDouble() * 10 : -1;
            party.Queued = now; if (party.FirstQueued < 0) { party.FirstQueued = now; inQueue += party.Alive; }
            party.Searches++; pressed += party.Alive; pressedParties++; if (counting) pressedCounted += party.Alive;
            party.YardAt = party.WantYard ? now + 3 + rng.NextDouble() * 12 : -1; party.YardAsked = false;
            return;
        }
        if (!s.Searching)
        {
            party.Stops++; Count(stops, Norm(s.Error != "" ? s.Error : s.Status));
            Spent(party, false);
            party.Queued = -1; party.RequeueAt = now + 2 + rng.NextDouble() * 4;
            return;
        }
        if (party.AskAt >= 0 && CanLookFar(s)) { if (party.AskAt < 1000) party.AskAt += 1000 + now; else if (now >= party.AskAt - 1000) { party.AskAt = -2; LookFar(s); asked++; } }
        if (party.WantYard && !party.YardAsked && now >= party.YardAt) { party.YardAsked = true; s.GoToYard(); }
        if (now - party.Queued > party.Patience && !s.MatchSoon) { if (party.Cancels == 0 && party.FirstQueued >= countFrom && party.FirstQueued < countTo) quitOnce += party.Alive; Spent(party, false); s.Cancel(); party.Stopping = true; party.Queued = -1; party.Patience = Patience(); }
    }
    // R1230: how far away matches bring people. (By name: the study's own copy of the session, -Improved, has no such button.)
    static readonly System.Reflection.PropertyInfo canLookFar = typeof(SteamSession).GetProperty("CanLookFar"); static readonly System.Reflection.MethodInfo lookFar = typeof(SteamSession).GetMethod("LookFar");
    static bool CanLookFar(SteamSession s) => canLookFar != null && (bool)canLookFar.GetValue(s); static void LookFar(SteamSession s) => lookFar.Invoke(s, null);
    static int asked, overAtEntry, enteredFar, enteredAll;
    sealed class Reached { public string Mode; public int Farthest; public readonly List<(int away, bool asked, bool friends)> People = new List<(int, bool, bool)>(); }
    static readonly List<Reached> reached = new List<Reached>();
    // The farthest pair of a party's own friends, and its farthest member from a PC.
    static int Apart(Party p) { int m = 0; foreach (var a in p.Live) foreach (var b in p.Live) if (!a.Off && !b.Off) m = Math.Max(m, global::World.Between(a.U, b.U)); return m; }
    static int From(Party p, SimUser host) { int m = -1; foreach (var a in p.Live) if (!a.Off) m = Math.Max(m, global::World.Between(a.U, host)); return m; }
    static SimUser HostOf(Steam.Lobby l) => l != null && l.Data.TryGetValue("host", out var h) && ulong.TryParse(h, out ulong id) && players.TryGetValue(id, out var q) ? q.U : null;
    static int LateLine(string mode) => GameModes.PawnRush(mode) ? 150 : 130;
    static int UsualLine(string mode) => GameModes.PawnRush(mode) ? 130 : 120;
    static void Entered(Party p, ulong room)
    {
        var host = Steam.Lobbies.TryGetValue(room, out var l) ? HostOf(l) : null;
        if (host == null || p.Live.Any(m => m.U.Id == host.Id)) return;
        int away = From(p, host); enteredAll++;
        if (away > UsualLine(p.Mode)) enteredFar++;
        if (away > (p.AskAt == -2 ? 200 : LateLine(p.Mode)) && away > Apart(p)) overAtEntry++;
    }
    static void Measure(Steam.Lobby l, string mode, List<Starters.Seat> starters)
    {
        var host = HostOf(l); if (host == null || now < countFrom || now >= countTo) return;
        var r = new Reached { Mode = mode };
        foreach (var seat in starters)
        {
            if (seat.Id == host.Id || !players.TryGetValue(seat.Id, out var q)) continue;
            int away = global::World.Between(q.U, host); r.Farthest = Math.Max(r.Farthest, away);
            r.People.Add((away, q.P.AskAt == -2, away <= Apart(q.P)));
        }
        if (r.People.Count > 0) reached.Add(r);
    }
    static List<Reached> Of(bool pr) => reached.Where(r => GameModes.PawnRush(r.Mode) == pr).ToList();
    static int Point(List<int> sorted, double q) => sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];
    static string Reach(bool pr)
    {
        var list = Of(pr); if (list.Count == 0) return "경기 없음";
        int usual = UsualLine(list[0].Mode), late = LateLine(list[0].Mode);
        var far = list.Select(r => r.Farthest).OrderBy(x => x).ToList(); var all = list.SelectMany(r => r.People).ToList(); var each = all.Select(x => x.away).OrderBy(x => x).ToList();
        string Over(int line) => F1(100.0 * all.Count(x => x.away > line && !x.friends) / all.Count) + "%";
        return $"경기 {list.Count} · 가장 먼 사람의 왕복 50/90/100%: {Point(far, .5)}/{Point(far, .9)}/{far[far.Count - 1]} ms · 사람마다 {Point(each, .5)}/{Point(each, .9)}/{each[each.Count - 1]} ms · {usual} 넘는 사람 {Over(usual)} · {late} 넘는 {Over(late)} · 200 넘는 {Over(200)} · 가장 먼 사람이 {usual} 넘는 경기 {F1(100.0 * far.Count(x => x > usual) / far.Count)}%";
    }
    static object[] ReachNumbers(bool pr)
    {
        var list = Of(pr); if (list.Count == 0) return new object[0];
        var far = list.Select(r => r.Farthest).OrderBy(x => x).ToList(); var all = list.SelectMany(r => r.People).ToList(); string mode = list[0].Mode;
        double Over(int line) => Math.Round(100.0 * all.Count(x => x.away > line && !x.friends) / all.Count, 1);
        return new object[] { list.Count, Point(far, .5), Point(far, .9), far[far.Count - 1], Over(UsualLine(mode)), Over(LateLine(mode)), Over(200) };
    }

    static void Spent(Party p, bool got)
    { if (p.Queued >= countFrom && p.Queued < countTo) spells.Add(new Spell { PR = GameModes.PawnRush(p.Mode), People = p.People.Length, Region = p.Region, Wait = now - p.Queued, Got = got }); }
    static void GiveUp(Party party)
    {
        party.Left = true; int n = party.Alive; gaveUp += n; inQueue -= n; if (counting) givenUpCounted += n;
        if (party.FirstQueued >= countFrom && party.FirstQueued < countTo) whole.Add(new Spell { PR = GameModes.PawnRush(party.Mode), Mode = party.Mode, People = party.People.Length, Region = party.Region, Wait = now - party.FirstQueued, Got = false });
        foreach (var m in party.Live.ToList()) if (!m.Off && !m.Done) Quit(m);
        if (cfg.Ccu <= 0) return;
        if (rng.NextDouble() < .5) { Replace(n); party.Gone = true; } else At(now + 60 + Exp(120), () => { if (rng.NextDouble() < .5) PickMode(party); Spawn(party); });
    }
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
        p.Off = true; p.OffAt = now; crashed++; if (p.P.Queued >= 0 || p.P.FirstQueued >= 0) inQueue--;
        p.P.Broken = true; var u = p.U; var s = p.S; var held = new[] { s.Party, s.Match, s.Yard }.Where(x => x != 0).ToArray();
        At(now + cfg.DropMin + rng.NextDouble() * (cfg.DropMax - cfg.DropMin), () => Steam.Crash(u, Steam.Lobbies.Values.Where(l => l.Members.Contains(u.Id)).Select(l => l.Id)));
        if (cfg.Ccu > 0) { Replace(1); population += 0; p.P.People = p.P.People.Where(x => x != u.Id).ToArray(); if (p.P.People.Length == 0) p.P.Gone = true; }
    }
    static void Quit(Player p)
    {
        if (p.Done) return;
        var u = p.U; Steam.Me = u;
        joins10.Add(u.Joins.Most10); joins60.Add(u.Joins.Most60); searches10.Add(u.Searches.Most10); searches60.Add(u.Searches.Most60); creates60.Add(u.Creates.Most60); writes10.Add(u.Writes.Most10); roomsIn.Add(u.MaxIn);
        denied15 += u.Denied15; denied25 += u.Denied25; searchDenied += u.SearchDenied; sessionSeconds += now - p.P.Spawned;
        joinsAll += u.Joins.Total; searchesAll += u.Searches.Total; writesAll += u.Writes.Total; createsAll += u.Creates.Total; chatsAll += u.Chats.Total;
        p.S.Dispose(); p.Done = true; Steam.Forget(u);
    }

    // Steam's matchmaking gone for a while: every room is gone at once, everyone is logged off, and they come back a few at a time.
    static int stuckPeople, stuckNow, thrownOut;
    static bool PartyBack => typeof(SteamSession).Assembly.GetType("ChessFight.Network.Improve")?.GetField("PartyBack")?.GetValue(null) is true
        || typeof(SteamSession).Assembly.GetType("ChessFight.Network.MatchFixes")?.GetProperty("MendHoles")?.GetValue(null) is true;
    static void Outage()
    {
        Steam.Wipe(); Steam.Down = true;
        foreach (var p in players.Values) p.U.LoggedOff = true;
        // Their matching is over with their rooms; the party has to come together again (the wait goes on from the first press).
        foreach (var p in players.Values.Select(x => x.P).Distinct()) { p.Formed = false; p.Stopping = false; if (p.Queued >= 0) { Spent(p, false); p.Queued = -1; } }
        // LogoffGrace: after 10 s without Steam the game leaves the match by itself (SteamSession.WaitOutLogoff); back once Steam is.
        double until = now + cfg.OutageFor;
        if (cfg.OutageFor > 10) At(now + 10, () =>
        {
            foreach (var p in playing.ToList()) { p.Trip++; inMatch -= p.Playing; thrownOut += p.Playing; At(until + rng.NextDouble() * cfg.BackSpread + 3 + rng.NextDouble() * 12, () => Spawn(p)); }
            playing.Clear();
        });
        At(now + cfg.OutageFor, () =>
        {
            Steam.Down = false;
            foreach (var p in players.Values.Where(p => p.U.LoggedOff).ToList()) { var u = p.U; At(now + rng.NextDouble() * cfg.BackSpread, () => u.LoggedOff = false); }
        });
    }

    // ---- matches ----
    static void Begin(Player p)
    {
        if (!rooms.TryGetValue(p.StartedRoom, out var room)) rooms[p.StartedRoom] = room = new Room { Id = p.StartedRoom, First = now };
        if (room.Started.Add(p.U.Id)) startedInQueue++;
    }
    static readonly List<Room> settled = new List<Room>();
    static ulong roomAsked;
    static readonly Dictionary<ulong, double> orphanSince = new Dictionary<ulong, double>(); static readonly List<double> orphanFor = new List<double>(); static double orphanSum; static int orphanLooks;
    static void FindOrphans()
    {
        foreach (var l in Steam.Lobbies.Values) if (l.IsMatch && Steam.Orphan(l) && !orphanSince.ContainsKey(l.Id)) orphanSince[l.Id] = now;
        foreach (ulong id in orphanSince.Keys.ToList()) if (!Steam.Lobbies.TryGetValue(id, out var l) || !Steam.Orphan(l)) { orphanFor.Add(now - orphanSince[id]); orphanSince.Remove(id); }
        if (counting) { orphanSum += orphanSince.Count; orphanLooks++; }
    }
    static void House()
    {
        settled.Clear();
        if (Steam.Ghosts) FindOrphans();
        foreach (var room in rooms.Values)
        {
            if (now - room.First < HoldRoom) continue;
            var l = Steam.Lobbies.TryGetValue(room.Id, out var lobby) ? lobby : null;
            var starters = Starters.Decode(l != null && l.Data.TryGetValue("starters", out var st) ? st : "");
            bool all = starters.Count > 0 && starters.All(x => room.Started.Contains(x.Id) || !players.TryGetValue(x.Id, out var q) || q.Off);
            if (!all && now - room.First < 30) continue;
            Close(room, l, starters); settled.Add(room);
        }
        foreach (var room in settled) rooms.Remove(room.Id);
        TwoRooms();
        if (cfg.OutageAt >= 0 && now > cfg.OutageAt) FindStuck();
        for (int i = 0; i < Slots; i++) wheel[i].RemoveAll(p => p.Done || (p.Off && now - p.OffAt > 60));
        gone.Clear(); foreach (var x in players) if (x.Value.Done || (x.Value.Off && now - x.Value.OffAt > 60)) gone.Add(x.Key);
        foreach (ulong id in gone) players.Remove(id);
    }
    static void FindStuck()
    {
        foreach (var p in players.Values.ToList())
        {
            if (p.Done || p.Off || p.U.LoggedOff || p.StartedAt >= 0) continue;
            Steam.Me = p.U; if (p.S.Party == 0 || p.S.PartyLeader != 0 || p.S.Busy) { p.StuckSince = -1; continue; }
            if (p.StuckSince < 0) { p.StuckSince = now; p.StuckFor = cfg.StuckRestart > 0 ? 20 + Exp(cfg.StuckRestart) : double.MaxValue; }
            if (now - p.StuckSince >= 5 && !p.P.Again) { p.P.Again = true; stuckPeople += p.P.Alive; if (cfg.StuckRestart <= 0) stuckNow += p.P.Alive; }
            if (now - p.StuckSince < p.StuckFor || p.P.Left) continue;
            // The player closes the game and opens it again: the whole party with it.
            var party = p.P; int n = party.Alive; if (party.FirstQueued >= 0) inQueue -= n; foreach (var m in party.Live.ToList()) if (!m.Off && !m.Done) Quit(m);
            At(now + 20, () => Spawn(party));
        }
    }
    static readonly List<ulong> gone = new List<ulong>(); static double HoldRoom = 3;

    static void Close(Room room, Steam.Lobby l, List<Starters.Seat> starters)
    {
        var data = l?.Data; string g(string k) => data != null && data.TryGetValue(k, out var v) ? v : "";
        string mode = g("mode"); int size = MatchFormat.Room(g("size")); bool priv = g("private") == "1";
        string where = $"{(GameModes.PawnRush(mode) ? "폰 러쉬" : "소드 파이트")} {size}대{size} 방 {room.Id % 1000000} t={now:0}";
        if (starters.Count == 0) { Violation("시작 기록(starters)이 방에 없음", where); starters = room.Started.Select(id => new Starters.Seat { Id = id, Team = -1 }).ToList(); }
        matches++; if (GameModes.PawnRush(mode)) matchesPR++; else matchesSF++;
        if (counting) matchesCounted++;
        if (l != null) roomFill.Add(room.First - l.Created);
        if (cfg.World != "") Measure(l, mode, starters);
        if (starters.Count < 2 * size) { shortStart++; emptySeats += 2 * size - starters.Count; }
        if (!priv && !shortStarts && starters.Count < 2 * size) Violation("덜 찬 시작(공개 방이 정원보다 적게 시작)", $"{where}: {starters.Count}/{2 * size}명", room.Id);
        var ids = new HashSet<ulong>(starters.Select(x => x.Id));
        foreach (ulong id in room.Started.Where(id => !ids.Contains(id))) Violation("시작 명단 밖인데 경기에 들어감", where, room.Id, id);
        foreach (var seat in starters.Where(x => !room.Started.Contains(x.Id) && players.TryGetValue(x.Id, out var q) && !q.Off))
        {
            var q = players[seat.Id];
            Violation("시작 명단에 있는데 30초 안에 경기에 못 들어감", $"{where}: P{q.U.Id % 1000000} 파티{q.P.Id}({q.P.People.Length}인) · Steam 방 안 {(l != null && l.Members.Contains(q.U.Id) ? "예" : "아니오")} · 세션의 방 {(q.S.Match == room.Id ? "이 방" : q.S.Match == 0 ? "없음" : "다른 방")} · 포기 {q.P.Left} · 「{q.S.Error}」 「{q.S.Status}」", room.Id, q.U.Id);
        }
        double length = MatchTime(mode); var after = new List<Party>();
        foreach (var party in starters.Select(x => players.TryGetValue(x.Id, out var q) ? q.P : null).Where(x => x != null).Distinct().ToList())
        {
            var mine = starters.Where(x => party.Live.Any(m => m.U.Id == x.Id)).ToList();
            if (mine.Select(x => x.Team).Distinct().Count() > 1) Violation("파티가 두 편으로 갈라짐", where, room.Id);
            int missing = party.Live.Count(m => !m.Off && !ids.Contains(m.U.Id));
            if (missing > 0) Violation("파티원 일부만 경기에 들어감(방 갈라짐)", $"{where}: 파티 {party.Live.Count}명 중 {missing}명 빠짐", room.Id, party.Live.First(m => !m.Off && !ids.Contains(m.U.Id)).U.Id);
            if (party.Mode != mode || party.Size != size) Violation("고른 모드 · 인원과 다른 방에서 시작", where, room.Id);
            if (party.Matched) continue;
            party.Matched = true; double wait = room.First - party.Queued, all = room.First - party.FirstQueued;
            if (party.Queued >= countFrom && party.Queued < countTo) spells.Add(new Spell { PR = GameModes.PawnRush(party.Mode), People = party.People.Length, Region = party.Region, Wait = wait, Got = true });
            if (party.FirstQueued >= countFrom && party.FirstQueued < countTo)
            { whole.Add(new Spell { PR = GameModes.PawnRush(party.Mode), Mode = party.Mode, People = party.People.Length, Region = party.Region, Wait = all, Got = true }); sumOutside += party.Outside; sumInside += party.Inside; sumRooms += party.RoomsEntered; gotParties++; }
            after.Add(party);
        }
        startedInQueue -= room.Started.Count;
        // Everyone who started leaves the simulation (it plays); its party comes back when the match is over.
        foreach (ulong id in room.Started) if (players.TryGetValue(id, out var q) && !q.Done) { matchedPlayers++; if (counting) matchedCounted++; inQueue--; Quit(q); }
        foreach (var party in after)
        {
            // Those of the party that did not get in (a violation above) go home.
            foreach (var m in party.Live.ToList()) if (!m.Done && !m.Off) { inQueue--; Quit(m); }
            if (cfg.Ccu <= 0) { party.Gone = true; continue; }
            party.Rounds++; int n = party.People.Length; if (n == 0) continue;
            Plays(party, n, length);
        }
    }

    // A player on the rosters of two rooms at once for three seconds or more.
    static readonly HashSet<ulong> twoRooms = new HashSet<ulong>(); static readonly Dictionary<ulong, double> twoSince = new Dictionary<ulong, double>();
    static readonly Dictionary<ulong, Steam.Lobby> seenIn = new Dictionary<ulong, Steam.Lobby>(); static readonly HashSet<ulong> both = new HashSet<ulong>();
    static void TwoRooms()
    {
        seenIn.Clear(); both.Clear();
        foreach (var l in Steam.Lobbies.Values)
        {
            if (l.Type == ELobbyType.k_ELobbyTypePrivate || !l.Data.TryGetValue("roster", out var text) || string.IsNullOrEmpty(text)) continue;
            if (!ReferenceEquals(text, l.RosterText)) { l.RosterText = text; l.RosterIds = Ids(text); }
            foreach (ulong id in l.RosterIds) if (!seenIn.TryAdd(id, l)) both.Add(id);
        }
        if (twoSince.Count > 0) foreach (ulong id in twoSince.Keys.Where(id => !both.Contains(id)).ToList()) twoSince.Remove(id);
        foreach (ulong id in both)
        {
            if (!twoSince.TryGetValue(id, out double since)) twoSince[id] = now;
            else if (now - since >= 3 && twoRooms.Add(id)) Violation("두 방 명단에 3초 넘게 함께 있음", $"t={now:0} P{id % 1000000}" + (players.TryGetValue(id, out var q) ? $" 파티 {q.P.People.Length}인 {(q.Off ? "(게임 꺼짐)" : "")}" : "(시뮬레이션 밖)"), seenIn[id].Id, id);
        }
    }
    static ulong[] Ids(string text)
    {
        var list = new List<ulong>(12); int i = 0;
        while ((i = text.IndexOf("\"id\":", i, StringComparison.Ordinal)) >= 0) { i += 5; ulong v = 0; while (i < text.Length && text[i] >= '0' && text[i] <= '9') v = v * 10 + (ulong)(text[i++] - '0'); list.Add(v); }
        return list.ToArray();
    }

    // ---- counting ----
    static void Heard(string line)
    {
        const string session = "[ChessFight] 세션: "; string key;
        if (line.StartsWith(session, StringComparison.Ordinal)) { int bar = line.IndexOf(" | ", StringComparison.Ordinal); key = "세션: " + Norm(bar > 0 ? line.Substring(session.Length, bar - session.Length) : line.Substring(session.Length)); }
        else key = Norm(line.Length > 60 ? line.Substring(0, 60) : line);
        diag[key] = diag.TryGetValue(key, out int n) ? n + 1 : 1;
        if (sayTo != "") sayAll.Append(now.ToString("0.00", CultureInfo.InvariantCulture)).Append(" P").Append(Steam.User % 1000000).Append(" ").AppendLine(line.Length > 260 ? line.Substring(0, 260) : line);
        if (!Steam.Tracing) return;
        if (!said.TryGetValue(Steam.User, out var lines)) said[Steam.User] = lines = new Queue<string>();
        lines.Enqueue($"{now,7:0.00} {(line.Length > 220 ? line.Substring(0, 220) : line)}"); while (lines.Count > 60) lines.Dequeue();
    }
    static string sayTo = ""; static readonly StringBuilder sayAll = new StringBuilder();
    static readonly Dictionary<ulong, Queue<string>> said = new Dictionary<ulong, Queue<string>>();
    static readonly Regex digits = new Regex("[0-9]+(\\.[0-9]+)?", RegexOptions.Compiled);
    static string Norm(string text) { text = digits.Replace(text ?? "", "#"); return text.Length > 90 ? text.Substring(0, 90) : text; }
    static void Count(Dictionary<string, int> map, string key) => map[key] = map.TryGetValue(key, out int n) ? n + 1 : 1;
    static void Violation(string kind, string example, ulong room = 0, ulong who = 0)
    {
        Count(violations, kind);
        if (!examples.TryGetValue(kind, out var list)) examples[kind] = list = new List<string>();
        if (list.Count >= 3) return;
        list.Add(example);
        if (!Steam.Tracing || cfg.Out == "") return;
        var t = new StringBuilder($"==== {kind} · {example}\n");
        if (Steam.Trace.TryGetValue(room, out var ev)) foreach (string e in ev) t.AppendLine("     " + e);
        if (said.TryGetValue(who, out var lines)) { t.AppendLine($"  -- P{who % 1000000}의 세션 기록"); foreach (string line in lines) t.AppendLine("     " + line); }
        File.AppendAllText(Path.ChangeExtension(cfg.Out, null) + "_trace.txt", t.ToString(), new UTF8Encoding(false));
    }

    // ---- the summary ----
    static string F0(double v) => v.ToString("0", CultureInfo.InvariantCulture); static string F1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture); static string F2(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    // Kaplan-Meier: the wait by which a share q of the parties has a match, those who gave up or still wait counted as
    // "at least this long". -1: never within what was seen.
    static double Km(IEnumerable<Spell> list, double q, bool byPeople = false)
    {
        var a = list.OrderBy(x => x.Wait).ThenBy(x => x.Got ? 0 : 1).ToList(); double n = a.Sum(x => byPeople ? x.People : 1.0), s = 1; if (n <= 0) return double.NaN;
        foreach (var x in a) { double w = byPeople ? x.People : 1; if (x.Got) { s *= 1 - w / n; if (s <= 1 - q + 1e-9) return x.Wait; } n -= w; }
        return -1;
    }
    static double Plain(IEnumerable<Spell> list, double q) { var a = list.Where(x => x.Got).Select(x => x.Wait).OrderBy(x => x).ToList(); return a.Count == 0 ? double.NaN : a[Math.Min(a.Count - 1, (int)(q * a.Count))]; }
    static string W(double v) => double.IsNaN(v) ? "-" : v < 0 ? "못 구함" : F0(v);
    static double Above(List<int> list, int n) => list.Count == 0 ? 0 : 100.0 * list.Count(x => x > n) / list.Count;    // percent of players that asked more than n times
    static int Pct(List<int> list, double q) { if (list.Count == 0) return 0; list.Sort(); return list[Math.Min(list.Count - 1, (int)(q * list.Count))]; }

    static void Report(double wall)
    {
        if (sayTo != "") File.WriteAllText(sayTo, sayAll.ToString(), new UTF8Encoding(false));
        // Those still waiting count as "at least this long".
        foreach (var party in players.Values.Select(p => p.P).Distinct().Where(p => !p.Left && !p.Matched && p.Alive > 0).ToList())
        {
            if (party.Queued >= countFrom && party.Queued < countTo) spells.Add(new Spell { PR = GameModes.PawnRush(party.Mode), People = party.People.Length, Region = party.Region, Wait = now - party.Queued, Open = true });
            if (party.FirstQueued >= countFrom && party.FirstQueued < countTo) whole.Add(new Spell { PR = GameModes.PawnRush(party.Mode), Mode = party.Mode, People = party.People.Length, Region = party.Region, Wait = now - party.FirstQueued, Open = true });
        }
        double window = Math.Max(1, countTo - countFrom), arrive = pressedCounted / window, served = matchedCounted / window;
        // The queue's slope over the window (least squares), people a second.
        double slope = 0; if (queueLine.Count > 5) { double mt = queueLine.Average(x => x.t), mq = queueLine.Average(x => (double)x.q); slope = queueLine.Sum(x => (x.t - mt) * (x.q - mq)) / Math.Max(1e-9, queueLine.Sum(x => (x.t - mt) * (x.t - mt))); }
        long refused = Steam.JoinsMatchFull + Steam.JoinsMatchNotAllowed + Steam.JoinsMatchGone + Steam.JoinsMatch15; double refusedPct = Steam.JoinsMatch == 0 ? 0 : 100.0 * refused / Steam.JoinsMatch;
        var pr = whole.Where(x => x.PR).ToList(); var sf = whole.Where(x => !x.PR).ToList();
        var kr = whole.Where(x => x.Mode == GameModes.KingRush.Key).ToList(); var fn = whole.Where(x => x.Mode == GameModes.PawnRushFun.Key).ToList();
        double giveUpPct = whole.Count == 0 ? 0 : 100.0 * whole.Where(x => !x.Got && !x.Open).Sum(x => x.People) / whole.Sum(x => x.People);
        double queueMean = samples == 0 ? 0 : queueSum / samples, waitingShare = population == 0 ? 0 : 100 * queueMean / Math.Max(1, population);
        long mem = GC.GetTotalMemory(false) / (1024 * 1024); double minutes = Math.Max(1e-9, sessionSeconds / 60);
        double over60 = Share(whole, 60), over120 = Share(whole, 120), over180 = Share(whole, 180);
        var o = new StringBuilder();
        o.AppendLine($"== {cfg.Name} · 씨앗 {cfg.Seed} · {(cfg.Ccu > 0 ? $"동시 접속 {cfg.Ccu:N0}명" : cfg.Rate > 0 ? $"초당 {cfg.Rate}명 도착" : $"{cfg.Players:N0}명")} · 모의 {now:0}초 · 실제 {wall:0}초{(stopped != "" ? " · 멈춤: " + stopped : "")}");
        o.AppendLine($"   {countFrom:0}~{countTo:0}초: 매칭 누름 초당 {arrive:0.0}명 · 경기로 나감 초당 {served:0.0}명 · 줄 {queueAtFrom:N0} → {queueAtTo:N0}명 (평균 {queueMean:N0}, 기울기 초당 {slope:0.00}명) · 기다리는 사람의 비율 {waitingShare:0.0}% · 경기 중 평균 {(samples == 0 ? 0 : matchSum / samples):N0}명");
        o.AppendLine($"   대기(생존 추정) p50/p90/p99: 폰 러쉬 {W(Km(pr, .5))}/{W(Km(pr, .9))}/{W(Km(pr, .99))} · 소드 파이트 {W(Km(sf, .5))}/{W(Km(sf, .9))}/{W(Km(sf, .99))} · 사람 기준 전체 {W(Km(whole, .5, true))}/{W(Km(whole, .9, true))}/{W(Km(whole, .99, true))}");
        o.AppendLine($"   대기(잡힌 파티만, 이전 방식): 폰 러쉬 {W(Plain(pr, .5))}/{W(Plain(pr, .9))}/{W(Plain(pr, .99))} · 소드 파이트 {W(Plain(sf, .5))}/{W(Plain(sf, .9))}/{W(Plain(sf, .99))} · 매칭을 끝내 포기 {giveUpPct:0.0}% · 60/120/180초 넘게 기다림 {over60:0.0}/{over120:0.0}/{over180:0.0}%");
        o.AppendLine($"   경기 {matches:N0} (폰 {matchesPR:N0} · 소드 {matchesSF:N0}) · 방 입장 {Steam.JoinsMatch:N0} · 거절 {refusedPct:0.0}% (가득 {Steam.JoinsMatchFull:N0} · 막힘 {Steam.JoinsMatchNotAllowed:N0} · 없어짐 {Steam.JoinsMatchGone:N0} · 횟수 제한 {Steam.JoinsMatch15:N0}) · 연습장 입장 {Steam.JoinsYard:N0} (거절 {Steam.JoinsYardRefused:N0}) · 검색 {Steam.Searches:N0} (매칭 {Steam.SearchesMatch:N0} · 결과 잘림 {Steam.SearchesCapped:N0} · 실패 {Steam.SearchesFailed:N0}) · 방 만들기 {Steam.Creates:N0} (경기 {Steam.CreatesMatch:N0} · 연습장 {Steam.CreatesYard:N0} · 거절 {Steam.CreatesRefused:N0})");
        o.AppendLine($"   한 사람이 Steam에 부른 횟수(매칭 동안 분당 평균): 입장 {joinsAll / minutes:0.0} · 검색 {searchesAll / minutes:0.0} · 방 만들기 {createsAll / minutes:0.00} · 방 데이터 쓰기 {writesAll / minutes:0.0} · 채팅 {chatsAll / minutes:0.0} | 10초 안 최다 입장 p50/p99/최대 {Pct(joins10, .5)}/{Pct(joins10, .99)}/{Pct(joins10, 1)} · 60초 안 최다 입장 {Pct(joins60, .5)}/{Pct(joins60, .99)}/{Pct(joins60, 1)} · 10초 안 검색 {Pct(searches10, .5)}/{Pct(searches10, .99)}/{Pct(searches10, 1)} · 60초 안 검색 {Pct(searches60, .5)}/{Pct(searches60, .99)}/{Pct(searches60, 1)} · 60초 안 방 만들기 {Pct(creates60, .99)}/{Pct(creates60, 1)} · 10초 안 쓰기 {Pct(writes10, .5)}/{Pct(writes10, .99)}/{Pct(writes10, 1)} · 동시에 든 방 {Pct(roomsIn, .5)}/{Pct(roomsIn, 1)}");
        o.AppendLine($"   잡힌 파티 평균: 방 밖 {(gotParties == 0 ? 0 : sumOutside / gotParties):0.0}초 · 방 안 {(gotParties == 0 ? 0 : sumInside / gotParties):0.0}초 · 들어간 방 {(gotParties == 0 ? 0 : (double)sumRooms / gotParties):0.00}개 · 방이 차는 데 {(roomFill.Count == 0 ? 0 : roomFill.Average()):0}초 · 게임 꺼짐 {crashed} · 살아 있는 세션 최대 {alivePeak:N0} · 방 데이터 최대 {Steam.PeakBytes:N0}B · 사라진 쓰기 {Steam.WritesLost:N0} · 메모리 {mem}MB · 틱 {ticks:N0}");
        if (cfg.World != "")
        {
            o.AppendLine($"   거리({cfg.World}, Steam 기본 {cfg.SteamNear} · Far {cfg.SteamFar} ms) 폰 러쉬: {Reach(true)}");
            o.AppendLine($"   거리 소드 파이트: {Reach(false)}");
            o.AppendLine($"   방에 들어간 {enteredAll:N0}번 가운데 130(120) 넘는 방 {enteredFar} · 갈 수 있는 선(150/130, 누른 사람 200)을 넘은 방 {overAtEntry} · 먼 방도 찾기 누름 {asked}");
        }
        if (UnityEngine.Debug.Exceptions > 0) o.AppendLine($"   코드 오류 {UnityEngine.Debug.Exceptions}번 (첫 셋은 .err 파일)");
        o.AppendLine("   위반: " + (violations.Count == 0 ? "없음" : string.Join(" · ", violations.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))));
        foreach (var e in examples) o.AppendLine($"     예) {e.Key}: {string.Join(" / ", e.Value)}");
        o.AppendLine("   저절로 멈춤: " + (stops.Count == 0 ? "없음" : string.Join(" · ", stops.OrderByDescending(x => x.Value).Take(8).Select(x => $"「{x.Key}」 {x.Value}"))));
        o.AppendLine("   화면 오류 글: " + (errors.Count == 0 ? "없음" : string.Join(" · ", errors.OrderByDescending(x => x.Value).Take(8).Select(x => $"「{x.Key}」 {x.Value}"))));
        if (cfg.Diag) o.AppendLine("   세션 기록: " + string.Join(" · ", diag.OrderByDescending(x => x.Value).Take(16).Select(x => $"{x.Key} {x.Value}")));
        if (Steam.Regions > 1)
            for (int r = 0; r < Steam.Regions; r++) { if (cfg.Shares[r] <= 0) continue; var w = whole.Where(x => x.Region == r).ToList(); o.AppendLine($"   {(cfg.World != "" ? global::World.Places[r].Name : "지역 " + r)} (몫 {cfg.Shares[r]}): 폰 {W(Km(w.Where(x => x.PR), .5))}/{W(Km(w.Where(x => x.PR), .9))} · 소드 {W(Km(w.Where(x => !x.PR), .5))}/{W(Km(w.Where(x => !x.PR), .9))} · 파티 {w.Count:N0} · 끝내 포기 {(w.Count == 0 ? 0 : 100.0 * w.Count(x => !x.Got) / w.Count):0.0}%"); }
        Console.WriteLine(o.ToString());
        if (cfg.Out == "") return;
        var j = new Dictionary<string, object>
        {
            ["name"] = cfg.Name, ["args"] = cfg.Args, ["seed"] = cfg.Seed, ["ccu"] = cfg.Ccu, ["rate"] = cfg.Rate, ["wall"] = Math.Round(wall, 1), ["stopped"] = stopped,
            ["arrive"] = Math.Round(arrive, 3), ["served"] = Math.Round(served, 3), ["queueFrom"] = queueAtFrom, ["queueTo"] = queueAtTo, ["queueMean"] = Math.Round(queueMean, 1), ["slope"] = Math.Round(slope, 3), ["waitingShare"] = Math.Round(waitingShare, 2), ["inMatch"] = samples == 0 ? 0 : Math.Round(matchSum / samples),
            ["pr50"] = J(Km(pr, .5)), ["pr90"] = J(Km(pr, .9)), ["pr99"] = J(Km(pr, .99)), ["sf50"] = J(Km(sf, .5)), ["sf90"] = J(Km(sf, .9)), ["sf99"] = J(Km(sf, .99)), ["all50"] = J(Km(whole, .5, true)), ["all90"] = J(Km(whole, .9, true)), ["all99"] = J(Km(whole, .99, true)),
            ["oldPr50"] = J(Plain(pr, .5)), ["oldPr90"] = J(Plain(pr, .9)), ["oldSf50"] = J(Plain(sf, .5)), ["oldSf90"] = J(Plain(sf, .9)), ["parties"] = whole.Count, ["pressedParties"] = pressedParties, ["giveUpPct"] = Math.Round(giveUpPct, 2), ["over60"] = Math.Round(over60, 2), ["over120"] = Math.Round(over120, 2), ["over180"] = Math.Round(over180, 2),
            ["reachPr"] = ReachNumbers(true), ["reachSf"] = ReachNumbers(false), ["overAtEntry"] = overAtEntry, ["enteredFar"] = enteredFar, ["asked"] = asked,
            ["matches"] = matches, ["joins"] = Steam.JoinsMatch, ["refusedPct"] = Math.Round(refusedPct, 2), ["full"] = Steam.JoinsMatchFull, ["denied"] = Steam.JoinsMatchNotAllowed, ["goneRooms"] = Steam.JoinsMatchGone, ["join15"] = Steam.JoinsMatch15, ["yardJoins"] = Steam.JoinsYard, ["yardRefused"] = Steam.JoinsYardRefused, ["searches"] = Steam.SearchesMatch, ["capped"] = Steam.SearchesCapped, ["createsRefused"] = Steam.CreatesRefused,
            ["joinsMin"] = Math.Round(joinsAll / minutes, 2), ["searchesMin"] = Math.Round(searchesAll / minutes, 2), ["writesMin"] = Math.Round(writesAll / minutes, 2), ["createsMin"] = Math.Round(createsAll / minutes, 3), ["chatsMin"] = Math.Round(chatsAll / minutes, 2),
            ["joins10p50"] = Pct(joins10, .5), ["joins10p99"] = Pct(joins10, .99), ["joins10max"] = Pct(joins10, 1), ["joins60p50"] = Pct(joins60, .5), ["joins60p99"] = Pct(joins60, .99), ["joins60max"] = Pct(joins60, 1), ["joins10over"] = string.Join("/", new[] { 5, 10, 20, 30 }.Select(k => F2(Above(joins10, k)))), ["joins60over"] = string.Join("/", new[] { 10, 20, 30, 60 }.Select(k => F2(Above(joins60, k)))), ["searches10p99"] = Pct(searches10, .99), ["searches10max"] = Pct(searches10, 1), ["searches60p99"] = Pct(searches60, .99), ["searches60max"] = Pct(searches60, 1), ["creates60p99"] = Pct(creates60, .99), ["creates60max"] = Pct(creates60, 1), ["writes10p99"] = Pct(writes10, .99), ["writes10max"] = Pct(writes10, 1), ["roomsInMax"] = Pct(roomsIn, 1),
            ["outside"] = gotParties == 0 ? 0 : Math.Round(sumOutside / gotParties, 1), ["inside"] = gotParties == 0 ? 0 : Math.Round(sumInside / gotParties, 1), ["roomsEntered"] = gotParties == 0 ? 0 : Math.Round((double)sumRooms / gotParties, 2), ["roomFill"] = roomFill.Count == 0 ? 0 : Math.Round(roomFill.Average(), 1),
            ["shortStarts"] = shortStart, ["emptySeats"] = emptySeats, ["crashed"] = crashed, ["alivePeak"] = alivePeak, ["peakBytes"] = Steam.PeakBytes, ["peakLobbies"] = Steam.PeakLobbies, ["lostWrites"] = Steam.WritesLost, ["spreads"] = Count("Spreads"), ["shortParties"] = Count("ShortParties"), ["memMB"] = mem, ["ticks"] = ticks,
            ["queueWaiting"] = samples == 0 ? 0 : Math.Round((queueSum - startedSum) / samples, 1), ["leadTries"] = leadTries, ["leadRefusedPct"] = leadTries == 0 ? 0 : Math.Round(100.0 * leadRefused / leadTries, 2), ["leadNoSeatPct"] = leadTries == 0 ? 0 : Math.Round(100.0 * Math.Max(0, leadIn - leadSeated) / leadTries, 2), ["quitOncePct"] = whole.Count == 0 ? 0 : Math.Round(100.0 * quitOnce / whole.Sum(x => x.People), 2),
            ["kr50"] = J(Km(kr, .5)), ["kr90"] = J(Km(kr, .9)), ["fn50"] = J(Km(fn, .5)), ["fn90"] = J(Km(fn, .9)), ["krOver"] = Math.Round(Share(kr, 60), 2), ["fnOver"] = Math.Round(Share(fn, 60), 2), ["sfOver"] = Math.Round(Share(sf, 60), 2), ["fnParties"] = fn.Count,
            ["sizes"] = string.Join(" ", new[] { true, false }.SelectMany(m => Enumerable.Range(1, 5).Select(k => { var w = whole.Where(x => x.People == k && x.PR == m).ToList(); return (m ? "p" : "s") + k + ":" + w.Count + ":" + J(Km(w, .5)) + ":" + J(Km(w, .9)) + ":" + F1(Share(w, 60)); }))),
            ["stuckPeople"] = stuckPeople, ["stuckNow"] = stuckNow, ["thrownOut"] = thrownOut,
            ["violations"] = string.Join(" · ", violations.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}")), ["violationCount"] = violations.Values.Sum(), ["stops"] = string.Join(" · ", stops.OrderByDescending(x => x.Value).Take(6).Select(x => $"{x.Key} {x.Value}")), ["stopCount"] = stops.Values.Sum(), ["errors"] = string.Join(" · ", errors.OrderByDescending(x => x.Value).Take(6).Select(x => $"{x.Key} {x.Value}")),
        };
        if (Steam.Ghosts)
        {
            foreach (double since in orphanSince.Values) orphanFor.Add(now - since);
            j["orphans5"] = orphanFor.Count(x => x >= 5); j["orphans20"] = orphanFor.Count(x => x >= 20); j["orphans60"] = orphanFor.Count(x => x >= 60); j["orphanMax"] = orphanFor.Count == 0 ? 0 : Math.Round(orphanFor.Max(), 1);
            j["orphanMean"] = orphanLooks == 0 ? 0 : Math.Round(orphanSum / orphanLooks, 2); j["orphanJoins"] = Steam.JoinsOrphan;
        }
        if (roomAsked != 0 && Steam.Trace.TryGetValue(roomAsked, out var events1)) File.WriteAllLines(Path.ChangeExtension(cfg.Out, null) + "_room.txt", events1, new UTF8Encoding(false));
        if (Steam.Regions > 1) j["regions"] = string.Join("|", Enumerable.Range(0, Steam.Regions).Select(r => { var w = whole.Where(x => x.Region == r).ToList(); return $"{cfg.Shares[r]}:{W(Km(w, .5, true))}/{W(Km(w, .9, true))}/{w.Count}/{(w.Count == 0 ? 0 : 100.0 * w.Count(x => !x.Got) / w.Count):0.0}"; }));
        File.AppendAllText(cfg.Out, System.Text.Json.JsonSerializer.Serialize(j, new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n", new UTF8Encoding(false));
        File.WriteAllText(Path.ChangeExtension(cfg.Out, null) + "_series.csv", series.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Path.ChangeExtension(cfg.Out, ".txt"), o.ToString(), new UTF8Encoding(false));
    }
    static object J(double v) => double.IsNaN(v) ? null : Math.Round(v, 1);
    // The share (%) of players that had no match yet after t seconds (survival estimate).
    static double Share(List<Spell> list, double t)
    {
        var a = list.OrderBy(x => x.Wait).ThenBy(x => x.Got ? 0 : 1).ToList(); double n = a.Sum(x => (double)x.People), s = 1; if (n <= 0) return 0;
        foreach (var x in a) { if (x.Wait > t) break; if (x.Got) s *= 1 - x.People / n; n -= x.People; }
        return 100 * s;
    }
}
