// Research tool, never in a build (README.md, R1198): one match, frame by frame - every PC runs its own frame loop in the order the
// game's links run theirs (SteamPawnRushLink for "rush", LabNetLink for "lab" and "sword"), with the game's own Core classes doing all
// the deciding: SendSchedule, InputSendGate, InputChange, SnapshotRate, SendOrder, SkillsTurn, FastSnapshotGuard, LineTrial,
// PlaybackDelay, SkillLag, PressTimer, RagdollWire.AckAge, AutoPilot. Only the PCs' frames and the lines between them are modelled.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.Network;

sealed class Cfg
{
    public string Name = "", Link = "rush";
    public int People = 2, Bots;
    public double Seconds = 120, Warm = 20, StartAt = 8;
    public ulong Seed = 1;
    public double HostFps = 60, StepMs = 1.5, UpdateMs = 0.3, FrameJit = 0.03, HostHitches, HostHitchMs = 60;
    public double[] Fps = { 60 }; public double ClientHitches, ClientHitchMs = 60;
    /// <summary>Per client: the round trip between the two PCs with nothing else on the line (ms).</summary>
    public double[] Rtt = { 20 };
    public string HostLine = "none"; public string[] Lines = { "none" };
    /// <summary>The route between the homes: a slow swell of its own and single losses.</summary>
    public double RouteSwell, RouteLoss;
    public double UpKb, BufferMs = 100, OtherKb;
    /// <summary>auto: the game's own rule; 30 or 60: held there.</summary>
    public string Rate = "auto";
    public double SkillBytes = 60, StateBytes = 180, SwordBytes = 150, Overhead = 60;
    // ---- what is tried instead of the game's own way (defaults: the game's)
    public bool OwnLead, StampJitter; public string Buffer = "game"; public double BufferMax = 160, BufferGain = 2.5, BufferQ = 0.98, BufferWindow = 8, BufferMargin = 4;
    public double RewindMost = 0.25; public int Dup; public double TrialSteady; public double HostHold;
    public double ProbeEvery = 0.6;
    public bool Pilot = true;
    public string Before = ""; public bool Pairs; public double FrameTail, FrameTailMs = 20;
    public double StallAt = -1, StallMs; public bool StallLoses, Rotate; public string StallWho = "host"; public string Motion = ""; public string Rides = "auto"; public bool Trace; public int StopsK; public double RouteRun; public int DupGap; public bool TakeLate; public double RouteStepAt = -1, RouteStepMs, RouteStepFor, RouteStepShare = 1, RouteStepAgain = -1, GuardForget, Reach, FloorK = 2, FloorSlack = PlaybackDelay.FloorSlackMs, LossyAdds = 1, GuardRuns = 6, GuardPast = 33, GuardOver = 10, GuardOff = 60; public bool GuardKeeps, FrameDump, ReachFile, Centre, NoBack, FrameAdds; public string GuardKind = "runs"; public double GuardShare = 4, MidK = 2; // the recorded tracks for the content numbers

    public static Cfg Parse(string line)
    {
        var c = new Cfg();
        foreach (var token in line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = token.IndexOf('='); string k = token.Substring(0, eq), v = token.Substring(eq + 1);
            double D() => double.Parse(v, CultureInfo.InvariantCulture); double[] L() => v.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            switch (k)
            {
                case "name": c.Name = v; break; case "link": c.Link = v; break; case "people": c.People = (int)D(); break; case "bots": c.Bots = (int)D(); break;
                case "seconds": c.Seconds = D(); break; case "warm": c.Warm = D(); break; case "startAt": c.StartAt = D(); break; case "seed": c.Seed = (ulong)D(); break;
                case "hostFps": c.HostFps = D(); break; case "stepMs": c.StepMs = D(); break; case "updateMs": c.UpdateMs = D(); break; case "frameJit": c.FrameJit = D(); break;
                case "hostHitches": c.HostHitches = D(); break; case "hostHitchMs": c.HostHitchMs = D(); break; case "clientHitches": c.ClientHitches = D(); break; case "clientHitchMs": c.ClientHitchMs = D(); break;
                case "fps": c.Fps = L(); break; case "rtt": c.Rtt = L(); break; case "hostLine": c.HostLine = v; break; case "lines": c.Lines = v.Split(','); break;
                case "routeSwell": c.RouteSwell = D(); break; case "routeLoss": c.RouteLoss = D(); break;
                case "upKb": c.UpKb = D(); break; case "bufferMs": c.BufferMs = D(); break; case "otherKb": c.OtherKb = D(); break; case "rate": c.Rate = v; break;
                case "skillBytes": c.SkillBytes = D(); break; case "stateBytes": c.StateBytes = D(); break; case "swordBytes": c.SwordBytes = D(); break; case "overhead": c.Overhead = D(); break;
                case "ownLead": c.OwnLead = v == "1"; break; case "stampJitter": c.StampJitter = v == "1"; break; case "buffer": c.Buffer = v; break; case "bufferMax": c.BufferMax = D(); break;
                case "bufferGain": c.BufferGain = D(); break; case "bufferQ": c.BufferQ = D(); break; case "bufferWindow": c.BufferWindow = D(); break; case "bufferMargin": c.BufferMargin = D(); break;
                case "rewindMost": c.RewindMost = D(); break; case "dup": c.Dup = (int)D(); break; case "trialSteady": c.TrialSteady = D(); break; case "hostHold": c.HostHold = D(); break;
                case "probeEvery": c.ProbeEvery = D(); break; case "pilot": c.Pilot = v == "1"; break; case "motion": c.Motion = v; break; case "stallAt": c.StallAt = D(); break; case "rides": c.Rides = v; break; case "stopsK": c.StopsK = (int)D(); break; case "routeRun": c.RouteRun = D(); break; case "dupGap": c.DupGap = (int)D(); break; case "takeLate": c.TakeLate = v == "1"; break; case "routeStepAt": c.RouteStepAt = D(); break; case "routeStepMs": c.RouteStepMs = D(); break; case "routeStepFor": c.RouteStepFor = D(); break; case "routeStepShare": c.RouteStepShare = D(); break; case "routeStepAgain": c.RouteStepAgain = D(); break; case "guardForget": c.GuardForget = D(); break; case "reach": c.Reach = D(); break; case "guardRuns": c.GuardRuns = D(); break; case "guardPast": c.GuardPast = D(); break; case "guardOver": c.GuardOver = D(); break; case "guardOff": c.GuardOff = D(); break; case "reachFile": c.ReachFile = v == "1"; break; case "floorK": c.FloorK = D(); break; case "centre": c.Centre = v == "1"; break; case "frameDump": c.FrameDump = v == "1"; break; case "guardKeeps": c.GuardKeeps = v == "1"; break; case "frameAdds": c.FrameAdds = v == "1"; break; case "noBack": c.NoBack = v == "1"; break; case "guardKind": c.GuardKind = v; break; case "guardShare": c.GuardShare = D(); break; case "midK": c.MidK = D(); break; case "floorSlack": c.FloorSlack = D(); break; case "lossyAdds": c.LossyAdds = D(); break; case "trace": c.Trace = v == "1"; break; case "stallMs": c.StallMs = D(); break; case "stallLoses": c.StallLoses = v == "1"; break; case "stallWho": c.StallWho = v; break; case "rotate": c.Rotate = v == "1"; break; case "before": c.Before = v; break; case "pairs": c.Pairs = v == "1"; break; case "frameTail": c.FrameTail = D(); break; case "frameTailMs": c.FrameTailMs = D(); break;
                default: throw new Exception("unknown key " + k);
            }
        }
        return c;
    }
    public double At(double[] a, int i) => a[i % a.Length];
    public string At(string[] a, int i) => a[i % a.Length];
}

/// <summary>One snapshot as it travels. The poses are not simulated: which physics steps it holds is all the timing needs.</summary>
sealed class Snap { public double SentAt; public uint Tick, HostMs; public ushort[] Ack; }

/// <summary>One press that is followed all the way (a probe): when the key went down, the frame that read it, the host's step that played it.</summary>
sealed class Probe { public double KeyAt, FrameAt; public uint NowMs; public double PictureHostMs; public bool Answered, Applied; public uint AnswerHostMs; public double AppliedHostMs, Lag; public int Count; }

sealed class ClientStats
{
    public readonly Hist Seen = new Hist(0, 3000, 0.5), SeenKey = new Hist(0, 3000, 0.5), Answered = new Hist(0, 3000, 0.5), Age = new Hist(0, 3000, 0.5), Delay = new Hist(0, 1500, 0.5),
        PictureAge = new Hist(0, 3000, 0.5), Short = new Hist(-500, 3000, 0.5), Trip = new Hist(0, 3000, 1), Wait = new Hist(0, 1000, 0.25), Stop = new Hist(0, 5000, 1), PtAnswered = new Hist(0, 3000, 1), PtSeen = new Hist(0, 3000, 1), Lead = new Hist(0, 3000, 0.5), NewestAge = new Hist(0, 3000, 0.5), Reached = new Hist(0, 400, 1), RunOn = new Hist(0, 400, 1); public double RunOnNow; public readonly List<(float age, float lag)> Pairs = new List<(float, float)>();
    public int Stops20, Stops50, Stops100, Stops250, Jumps, Probes, ProbesSeen, Silences; public double FastMs, SlowMs, DrawnMs, SilentMs, StoppedMs;
    public double LostShare; public int LostShareN; public int Backs, Switches; public double BackMost, QuickMs, BackSum; public bool WasQuick = true;
}

sealed partial class Client
{
    public int I; public ulong Id; public double Offset, Fps, NextAt, PrevAt = double.NaN, HitchAt; public Access Line; public double Rtt;
    // on its own PC
    public DelayBox Delay; public double Playback; public uint LastPose; public readonly List<Snap> Buffer = new List<Snap>(); public float RoundTrip; public uint Sequence;
    public InputSendGate Gate; public readonly PressTimer Presses = new PressTimer(); public AutoPilot Pilot;
    public float Mx, My, SentX, SentY; public bool Sprint, SentSprint; public int Counts, SentCounts, ProbeCount; public double KeyAt; public double DrawnHostMs;
    public readonly System.Text.StringBuilder Fresh = new System.Text.StringBuilder(); public readonly List<Probe> Open = new List<Probe>(); public double StopLost; public bool Stopping;
    public readonly Queue<(double at, Snap snap)> Inbox = new Queue<(double, Snap)>(); public double LastDown, LastUp;
    // as the host knows it
    public readonly Queue<Input> ToHost = new Queue<Input>(); public double InputAt = -1, PlayedAt = -1, ArrivedAt = -1; public uint HeardSeq, ClientTime, PlayedTime; public int HeardCounts, Pending, TakenCounts;
    public bool Synced, Silent; public int ReportRtt, ReportDelay, ReportLoss; public double Lag;
    // as the host's Steam knows it
    public int Ping = -1; public double Ping0 = -1, Ping1 = -1, Ping2 = -1, PingAt = -1, DownTrip = -1, HostOut, HomeIn, HomeOut, HostIn; public float Delivered = 1f; public double NextReport; public int WindowSent, WindowGot, LastSent, LastGot;
    public readonly ClientStats Stats = new ClientStats();
}

struct Input { public double At, Trip; public uint Seq, ClientTime; public int Counts; public int Rtt, Delay, Loss; }

/// <summary>The playback buffer: the game's own PlaybackDelay, or one of the ways tried against it.</summary>
abstract class DelayBox
{
    public abstract void Arrived(double localMs, uint hostMs, int lost, double receivedMs, bool racingBig);
    public abstract double Milliseconds { get; }
    public abstract double LossShare { get; }
    public virtual bool IsQuick => false; public virtual void Frame(double pastMs, double frameMs, double nowMs) { } public virtual double LeadMs => 0; public virtual double Reach(double asked) => asked; public virtual void Ran(double pastMs, double nowMs) { }
    public virtual double Target(double localNowMs, double newestHostMs) => newestHostMs - Milliseconds;
}
sealed class GameDelay : DelayBox
{
    public readonly PlaybackDelay D = new PlaybackDelay();
    public override void Arrived(double localMs, uint hostMs, int lost, double receivedMs, bool racingBig) { D.RidesStops = racingBig; D.Arrived(localMs, hostMs, lost, receivedMs); }
    public override double Milliseconds => D.Milliseconds; public override double LossShare => D.LossShare; public override double LeadMs => D.LeadMs;
}

sealed class OneMatch
{
    readonly Cfg c; readonly Rng rng; readonly Client[] clients; readonly Access hostLine; readonly Uplink up; readonly double[] route;
    const double Dt = 1000.0 / 120, InputTimeout = 350;
    public readonly Hist HostSeen = new Hist(0, 1000, 0.25); public double SnapsPerSecond, UploadKb, UploadPeakKb, PacketsPerSecond, FastShare; public int Trips, TrialFails, TrialVoids; public double QueueMax, Dropped; public bool Held; public string TripReason = "", TrialReason = "";
    readonly bool rush, sword, old1, old2, old3, old5; readonly int pawns, receivers; readonly double hostOffset;
    public ClientStats[] Stats => clients.Select(x => x.Stats).ToArray();
    public Cfg Config => c;

    public OneMatch(Cfg cfg, Dictionary<string, LineSpec> lines)
    {
        c = cfg; rng = new Rng(c.Seed); rush = c.Link == "rush"; old1 = c.Before.Contains("1"); old2 = c.Before.Contains("2"); old3 = c.Before.Contains("3"); old5 = c.Before.Contains("5"); sword = c.Link == "sword"; receivers = c.People - 1; pawns = c.People + c.Bots;
        double horizon = (c.Seconds + 30) * 1000; LineSpec Spec(string n) => lines.TryGetValue(n, out var s) ? s : throw new Exception("no line " + n);
        hostLine = new Access(Spec(c.HostLine), horizon, rng); up = new Uplink(c.UpKb, c.OtherKb, c.BufferMs); hostOffset = rng.Range(1e4, 1e6);
        if (c.StallAt >= 0 && c.StallWho == "host") hostLine.Stop(c.StallAt * 1000, c.StallMs, c.StallLoses); clients = new Client[receivers]; route = new double[receivers];
        for (int i = 0; i < receivers; i++)
        {
            var x = clients[i] = new Client { I = i, Id = (ulong)(i + 2), Offset = rng.Range(1e4, 1e6), Fps = c.At(c.Fps, i), Rtt = c.At(c.Rtt, i), Line = new Access(Spec(c.At(c.Lines, i)), horizon, rng) };
            if (c.StallAt >= 0 && c.StallWho == i.ToString()) x.Line.Stop(c.StallAt * 1000, c.StallMs, c.StallLoses); x.NextAt = rng.Range(0, 1000 / x.Fps); x.HitchAt = c.ClientHitches > 0 ? rng.Exp(60000 / c.ClientHitches) : double.MaxValue; x.Pilot = new AutoPilot((uint)rng.Bits() | 1); x.KeyAt = rng.Range(500, 1500);
            x.Delay = c.Buffer == "game" ? new GameDelay() : Tried.Make(c); x.NextReport = rng.Range(20000, 30000);
        }
    }

    double HostClock(double t) => t + hostOffset;
    // Each leg keeps the order of what goes through it (one queue): a packet never overtakes the one before it.
    double OneWayDown(Client x, double leavesAt, out bool lost)
    {
        lost = hostLine.Loses(leavesAt, 0, rng) || RouteLoses(x, 0, leavesAt);
        double a = x.HostOut = Math.Max(x.HostOut, hostLine.Through(leavesAt, 0, rng)), t = a + x.Rtt / 2 + RouteSwell(x, leavesAt);
        lost |= x.Line.Loses(t, 1, rng);
        return x.HomeIn = Math.Max(x.HomeIn, x.Line.Through(t, 1, rng));
    }
    double OneWayUp(Client x, double leavesAt, out bool lost)
    {
        lost = x.Line.Loses(leavesAt, 0, rng) || RouteLoses(x, 1, leavesAt);
        double a = x.HomeOut = Math.Max(x.HomeOut, x.Line.Through(leavesAt, 0, rng)), t = a + x.Rtt / 2 + RouteSwell(x, leavesAt);
        lost |= hostLine.Loses(t, 1, rng);
        return x.HostIn = Math.Max(x.HostIn, hostLine.Through(t, 1, rng));
    }
    // The route between the homes: single losses, or (routeRun, ms) bad spells of that mean length that lose everything.
    bool RouteLoses(Client x, int dir, double t)
    {
        if (c.RouteLoss <= 0) return false; if (c.RouteRun <= 0) return rng.U() < c.RouteLoss;
        while (t >= x.RouteFlip[dir]) { x.RouteBad[dir] = !x.RouteBad[dir]; x.RouteFlip[dir] += Math.Max(0.01, rng.Exp(x.RouteBad[dir] ? c.RouteRun : c.RouteRun * (1 - c.RouteLoss) / c.RouteLoss)); }
        return x.RouteBad[dir];
    }
    // What Steam calls the ping (GameNetworkingSockets, steamnetworkingsockets_stats.cpp): the least of each 100 ms, the newest three of
    // those without the largest, averaged and cut to whole ms.
    static void PingSample(Client x, double t, double ms)
    {
        if (x.PingAt < 0 || t - x.PingAt >= 100) { x.Ping2 = x.Ping1; x.Ping1 = x.Ping0; x.Ping0 = ms; x.PingAt = t; } else if (ms < x.Ping0) x.Ping0 = ms;
        x.Ping = (int)(x.Ping2 >= 0 ? (x.Ping0 + x.Ping1 + x.Ping2 - Math.Max(x.Ping0, Math.Max(x.Ping1, x.Ping2))) / 2 : x.Ping1 >= 0 ? (x.Ping0 + x.Ping1) / 2 : x.Ping0);
    }
    double Stepped(Client x, double t) { if (c.RouteStepAt < 0 || x.I >= Math.Ceiling(c.RouteStepShare * clients.Length - 1e-9)) return 0; bool In(double at) => at >= 0 && t >= at * 1000 && (c.RouteStepFor <= 0 || t < (at + c.RouteStepFor) * 1000); return In(c.RouteStepAt) || In(c.RouteStepAgain) ? c.RouteStepMs / 2 : 0; }
    double RouteSwell(Client x, double t) => Stepped(x, t) + Swell(x, t);
    double Swell(Client x, double t) => c.RouteSwell <= 0 ? 0 : c.RouteSwell * (1 + Math.Sin(2 * Math.PI * (t / 47000 + x.I * 0.37)));

    // ---- the host
    double hostNext, hostGame, hostFixed, hostPrev = double.NaN, hostHitchAt; uint tick; SendSchedule snapshotSchedule, stateSchedule; SkillsTurn skillsTurn; double snapshotInterval = SnapshotRate.Normal, matchSentAt = -1e9;
    bool ownBudget, bundled; int copies; double copiesAt, guardReadAt; FastSnapshotGuard guard; readonly LineTrial trial = new LineTrial(); readonly List<LinkLoad> loads = new List<LinkLoad>(); readonly List<Snap> history = new List<Snap>(); Snap last;
    double snapsWarm, sentBytesWarm, sentPacketsWarm, fastMs, countedMs, secondBytes; int secondAt; double hostKeyAt = 700, hostPressAt = -1; bool hostPressSet;

    double Frame(double fps) { double f = 1000 / fps * (1 + (rng.U() * 2 - 1) * c.FrameJit); if (c.FrameTail <= 0) return f; double cut = Math.Min(c.FrameTail * c.FrameTailMs, 500 / fps); return f - cut + (rng.U() < c.FrameTail ? rng.Exp(c.FrameTailMs) : 0); }
    bool Started(double t) => t >= c.StartAt * 1000;

    void HostReceive(double t)
    {
        foreach (var x in clients)
            while (x.ToHost.Count > 0 && x.ToHost.Peek().At <= t)
            {
                var m = x.ToHost.Dequeue(); if (m.Trip >= 0) PingSample(x, m.At, m.Trip);
                if (x.HeardSeq != 0 && unchecked((int)(m.Seq - x.HeardSeq)) <= 0) continue;
                if (!x.Synced) { x.Synced = true; x.HeardCounts = x.TakenCounts = m.Counts; }
                x.Pending = Math.Min(4, x.Pending + (m.Counts - x.HeardCounts)); x.HeardCounts = m.Counts; x.HeardSeq = m.Seq; x.ClientTime = m.ClientTime; x.InputAt = t;
                x.ReportRtt = m.Rtt; x.ReportDelay = m.Delay; x.ReportLoss = m.Loss; if (x.ArrivedAt < 0) x.ArrivedAt = rush ? m.At : t;
            }
    }

    void HostFrame(double t)
    {
        double warm = c.Warm * 1000; double dt = double.IsNaN(hostPrev) ? 0 : t - hostPrev; hostPrev = t;
        hostGame += Math.Min(dt, 333.33); int steps = 0;
        while (hostFixed + Dt <= hostGame + 1e-9) { hostFixed += Dt; steps++; }
        double at = t + 0.05; bool read = false;
        for (int s = 0; s < steps; s++, at += c.StepMs)
        {
            if (!read && !old3) { HostReceive(at); read = true; }
            foreach (var x in clients)
            {
                if (x.InputAt < 0 || at - x.InputAt > InputTimeout)
                {
                    x.Lag = 0; if (x.InputAt >= 0 && at > warm) { x.Stats.SilentMs += Dt; if (!x.Silent) x.Stats.Silences++; } x.Silent = true; continue;
                }
                x.Silent = false; x.Lag = c.RewindMost == 0.25 ? SkillLag.Seconds(x.ReportRtt, x.ReportDelay) : x.ReportRtt <= 0 && x.ReportDelay <= 0 ? 0 : Math.Min(c.RewindMost, (x.ReportRtt + x.ReportDelay + SkillLag.ExtraMs) / 1000);
                x.PlayedTime = x.ClientTime; x.PlayedAt = at; if (x.ArrivedAt >= 0) { if (at > warm) x.Stats.Wait.Add(at - x.ArrivedAt); x.ArrivedAt = -1; }
                if (x.Pending > 0)
                {
                    x.Pending--; x.TakenCounts++;
                    foreach (var p in x.Open) if (!p.Applied && p.Count <= x.TakenCounts) { p.Applied = true; p.AppliedHostMs = HostClock(at); p.Lag = x.Lag * 1000; if (p.FrameAt > warm) { x.Stats.PictureAge.Add(p.AppliedHostMs - p.PictureHostMs); x.Stats.Short.Add(p.AppliedHostMs - p.PictureHostMs - p.Lag); if (x.Stats.Pairs.Count < 400) x.Stats.Pairs.Add(((float)(p.AppliedHostMs - p.PictureHostMs), (float)p.Lag)); } }
                }
            }
        }
        if (hostPressSet && steps > 0) { if (hostPressAt > warm) HostSeen.Add(at + c.UpdateMs - hostPressAt); hostPressSet = false; }
        double tu = at + c.UpdateMs; if (!read) HostReceive(tu);
        if (hostKeyAt <= t && !hostPressSet) { hostPressAt = tu; hostPressSet = true; hostKeyAt = t + 600 + rng.Range(0, 700); }
        double now = HostClock(tu) / 1000;
        SteamNumbers(tu);
        if (copies > 0 && now >= copiesAt) { for (int i = 0; i < copies; i++) Put(clients[ownBudget ? SendOrder.At(tick, i % receivers, receivers) : i % receivers], tu, SnapshotRate.SnapshotBytes(pawns) + c.Overhead, last, true); copies = 0; }
        if (dt > 0 && t > warm) { countedMs += dt; if (snapshotInterval < SnapshotRate.Normal) fastMs += dt; }
        if (snapshotSchedule.Due(now, snapshotInterval, old1 ? 0d : SendSchedule.Early)) { if (rush) SendRush(tu, now); else SendLab(tu, now); }
        double frame = Frame(c.HostFps); if (c.HostHitches > 0) { if (hostHitchAt <= 0) hostHitchAt = t + rng.Exp(60000 / c.HostHitches); if (t >= hostHitchAt) { frame += c.HostHitchMs * rng.Range(0.6, 1.4); hostHitchAt = t + rng.Exp(60000 / c.HostHitches); } }
        hostNext = Math.Max(t + frame, tu + 0.5);
    }

    Snap Pack(double tu, double now)
    {
        if (tu > c.Warm * 1000) snapsWarm++; var s = new Snap { SentAt = tu, Tick = ++tick, HostMs = (uint)HostClock(tu), Ack = new ushort[receivers] };
        for (int i = 0; i < receivers; i++) { var x = clients[i]; s.Ack[i] = x.PlayedAt >= 0 && tu - x.PlayedAt < RagdollWire.AckFreshSeconds * 1000 ? (ushort)x.PlayedTime : (ushort)0; }
        return s;
    }

    void Put(Client x, double t, double bytes, Snap snap, bool copy = false, Snap old = null)
    {
        int second = (int)(t / 1000); if (second != secondAt) { if (secondAt * 1000 > c.Warm * 1000) UploadPeakKb = Math.Max(UploadPeakKb, secondBytes / 1024); secondAt = second; secondBytes = 0; } secondBytes += bytes;
        if (t > c.Warm * 1000) { sentBytesWarm += bytes; sentPacketsWarm++; }
        x.WindowSent++; double leaves = up.Send(t, bytes); if (double.IsNaN(leaves)) return;
        double arrives = OneWayDown(x, leaves, out bool lost); if (lost) return; x.WindowGot++;
        if (snap == null) return;
        arrives = Math.Max(arrives, x.LastDown + 0.005); x.LastDown = arrives; if (old != null) x.Inbox.Enqueue((arrives, old)); x.Inbox.Enqueue((arrives, snap));
        if (c.Dup > 0 && !copy) { }
    }

    // SteamPawnRushLink.SendSnapshot
    void SendRush(double tu, double now)
    {
        bundled = snapshotInterval < SnapshotRate.Normal; last = Pack(tu, now); history.Add(last); if (history.Count > 16) history.RemoveAt(0); Snap older = c.DupGap > 0 && history.Count > c.DupGap ? history[history.Count - 1 - c.DupGap] : null; double snapBytes = SnapshotRate.SnapshotBytes(pawns);
        bool withState = !bundled || stateSchedule.Due(now, SnapshotRate.Normal), withSkills = skillsTurn.Due(now, bundled && ownBudget, withState, 0), trying = ownBudget && trial.Ramping, together = bundled || trying;
        double rest = (withSkills ? c.SkillBytes : 0) + (withState ? c.StateBytes : 0);
        for (int i = 0; i < receivers; i++) { var x = clients[(ownBudget && together) || c.Rotate ? SendOrder.At(tick, i, receivers) : i]; Put(x, tu, snapBytes * (older != null ? 2 : 1) + c.Overhead + (bundled ? rest : 0), last, false, older); }
        if (!bundled)
        {
            if (ownBudget) { if (rest > 0) for (int i = 0; i < receivers; i++) Put(clients[i], tu, rest + c.Overhead, null); }
            else { if (withSkills) for (int i = 0; i < receivers; i++) Put(clients[i], tu, c.SkillBytes + c.Overhead, null); if (withState) for (int i = 0; i < receivers; i++) Put(clients[i], tu, c.StateBytes + c.Overhead, null); }
        }
        snapshotInterval = NextInterval(now, tu); copiesAt = now + snapshotInterval * 0.5 - 0.004;
        if (c.Dup > 0 && copies == 0) { copies = receivers * c.Dup; }
    }

    double NextInterval(double now, double tu)
    {
        if (c.Rate == "30") { ownBudget = false; copies = 0; return SnapshotRate.Normal; }
        if (c.Rate == "60") { ownBudget = SnapshotRate.Interval(receivers, pawns) >= SnapshotRate.Normal; copies = 0; return SnapshotRate.Fast; }
        if (c.Rate != "auto" && c.Rate != "noguard") return 1 / double.Parse(c.Rate, CultureInfo.InvariantCulture);
        double wanted = SnapshotRate.Interval(receivers, pawns, SnapshotRate.PawnRushBudgetBytes); ownBudget = wanted < SnapshotRate.Normal && SnapshotRate.Interval(receivers, pawns) >= SnapshotRate.Normal;
        int load = receivers * SnapshotRate.SnapshotBytes(pawns);
        if (now >= guardReadAt)
        {
            guardReadAt = now + FastSnapshotGuard.PawnRushCheckSeconds; ReadLoads(); if (loads.Count * 2 < receivers) loads.Clear(); Hear(tu);
            if (guard.Check(now, Rolled(now), bundled && ownBudget) < 0) { trial.Again(); TripReason = guard.TripReason; }
        }
        copies = 0; if (ownBudget && !guard.Slow && !trial.Holds(load)) { Hear(tu); copies = trial.Step(now, receivers, load, loads); TrialReason = trial.Reason; }
        if (!ownBudget) return wanted;
        return Started(tu) && trial.Holds(load) && !guard.Slow ? SnapshotRate.Fast : SnapshotRate.Normal;
    }
    readonly Dictionary<ulong, List<(double at, int ping, int trip)>> lows = new Dictionary<ulong, List<(double, int, int)>>(); readonly List<LinkLoad> shifted = new List<LinkLoad>();
    List<LinkLoad> Rolled(double now)
    {
        if (c.GuardForget <= 0) return loads; shifted.Clear();
        foreach (var l in loads)
        {
            if (!lows.TryGetValue(l.Id, out var q)) lows[l.Id] = q = new List<(double, int, int)>(); q.Add((now, l.PingMs, l.TripMs > 0 ? l.TripMs : int.MaxValue)); q.RemoveAll(e => now - e.at > c.GuardForget);
            var m = l; int lowPing = q.Min(e => e.ping), lowTrip = q.Min(e => e.trip); m.PingMs = 1000 + l.PingMs - lowPing; if (l.TripMs > 0) m.TripMs = 1000 + l.TripMs - lowTrip; shifted.Add(m);
        }
        return shifted;
    }
    void ReadLoads() { loads.Clear(); foreach (var x in clients) if (x.Ping >= 0) loads.Add(new LinkLoad { Id = x.Id, PingMs = x.Ping, QueuedBytes = 0, QueueMs = 0, Delivered = x.Delivered, Lost = -1f }); }
    void Hear(double tu)
    {
        for (int i = 0; i < loads.Count; i++)
        {
            var l = loads[i]; var x = clients[(int)(l.Id - 2)]; l.TripMs = 0; l.Lost = -1f;
            if (x.InputAt >= 0 && tu - x.InputAt <= InputTimeout) { l.TripMs = x.ReportRtt; l.Lost = x.ReportLoss / 100f; }
            loads[i] = l;
        }
    }

    // LabNetLink.SendWorld (the lab's Pawn Rush rules, or Sword Fight)
    void SendLab(double tu, double now)
    {
        last = Pack(tu, now); bundled = false; double snapBytes = SnapshotRate.SnapshotBytes(pawns);
        for (int i = 0; i < receivers; i++) Put(clients[i], tu, snapBytes + c.Overhead, last);
        double wanted = c.Rate == "30" || old5 ? SnapshotRate.Normal : c.Rate == "60" ? SnapshotRate.Fast : SnapshotRate.Interval(receivers, pawns, sword ? SnapshotRate.SwordBudgetBytes : SnapshotRate.FastBudgetBytes);
        if (now >= guardReadAt) { guardReadAt = now + FastSnapshotGuard.CheckSeconds; ReadLoads(); if (guard.Check(now, Rolled(now), wanted < SnapshotRate.Normal) < 0) TripReason = guard.TripReason; }
        snapshotInterval = guard.Slow && c.Rate == "auto" ? SnapshotRate.Normal : wanted;
        for (int i = 0; i < receivers; i++) Put(clients[i], tu, c.SkillBytes + c.Overhead, null);
        if (now - matchSentAt >= (sword ? 0.1 : 0.5)) { matchSentAt = now; for (int i = 0; i < receivers; i++) Put(clients[i], tu, 120 + c.Overhead, null); }
        if (sword) for (int i = 0; i < receivers; i++) Put(clients[i], tu, c.SwordBytes + c.Overhead, null);
    }

    // What the host's Steam says of each connection: its own ping about once a second, the newest three averaged; the share the other
    // side got over its last five seconds, told every 20 to 30 s.
    void SteamNumbers(double t)
    {
        foreach (var x in clients)
        {
            if ((int)(t / 5000) != (int)((t - 1000 / c.HostFps) / 5000)) { x.LastSent = x.WindowSent; x.LastGot = x.WindowGot; x.WindowSent = x.WindowGot = 0; }
            if (t >= x.NextReport) { x.NextReport = t + rng.Range(20000, 30000); x.Delivered = x.LastSent > 0 ? (float)x.LastGot / x.LastSent : 1f; }
        }
    }

    // PlaybackDelay.Advance line for line, with the two switches.
    static double Step(double playbackMs, double targetMs, double newestMs, double frameMs, bool centre, bool noBack, out double rate, out bool jumped)
    {
        double was = playbackMs; jumped = targetMs - playbackMs > PlaybackDelay.JumpBehindMs; if (jumped) playbackMs = targetMs;
        double behind = targetMs - playbackMs - (centre ? frameMs : 0); rate = behind > 60d ? 1.15d : behind > 12d ? 1.04d : behind < -60d ? 0.9d : behind < -12d ? 0.96d : 1d;
        playbackMs += frameMs * rate; if (playbackMs > newestMs) playbackMs = newestMs; return noBack ? Math.Max(was, playbackMs) : playbackMs;
    }

    // ---- a client
    void ClientFrame(Client x, double t)
    {
        double warm = c.Warm * 1000, tr = t + 0.2, local = tr + x.Offset, frameMs = double.IsNaN(x.PrevAt) ? 0 : t - x.PrevAt; x.PrevAt = t; uint nowMs = (uint)local; bool counted = t > warm;
        while (x.Inbox.Count > 0 && x.Inbox.Peek().at <= tr)
        {
            var (arrivedAt, s) = x.Inbox.Dequeue(); x.DownTrip = arrivedAt - s.SentAt; if (x.LastPose != 0 && unchecked((int)(s.Tick - x.LastPose)) <= 0) { if (c.DupGap > 0 || c.TakeLate) TakeLate(x, s); continue; }
            int lost = x.LastPose != 0 ? (int)Math.Min(rush ? 100000u : 30u, s.Tick - x.LastPose - 1) : 0; x.LastPose = s.Tick;
            bool big = c.Rides == "on" ? Started(t) : c.Rides != "off" && rush && SnapshotRate.Interval(receivers, pawns) >= SnapshotRate.Normal && Started(t);
            x.Delay.Arrived(c.StampJitter ? arrivedAt + x.Offset : local, s.HostMs, lost, rush ? arrivedAt + x.Offset : -1, big);
            double echo = -1; int sample = RagdollWire.AckAge(nowMs, s.Ack[x.I]);
            if (s.Ack[x.I] != 0 && sample >= 0 && sample < 10000) { x.RoundTrip = x.RoundTrip <= 0f ? sample : x.RoundTrip + (sample - x.RoundTrip) * 0.2f; echo = nowMs - (double)sample; }
            int had = x.Presses.Answered.Count; x.Presses.Arrived(nowMs, echo, s.HostMs); if (counted && x.Presses.Answered.Count > had) x.Stats.PtAnswered.Add(x.Presses.Answered.Last);
            if (echo >= 0) foreach (var p in x.Open) if (!p.Answered && echo >= p.NowMs) { p.Answered = true; p.AnswerHostMs = s.HostMs; if (p.FrameAt > warm) x.Stats.Answered.Add(tr - p.FrameAt); }
            x.Buffer.Add(s); if (c.FrameDump && x.I < 3) { if (x.Fresh.Length > 0) x.Fresh.Append(';'); x.Fresh.Append(s.HostMs); }
        }
        // the keys
        bool pressed = false;
        if (c.Pilot) { var f = x.Pilot.Step((float)(frameMs / 1000)); x.Mx = f.MoveX; x.My = f.MoveY; x.Sprint = f.Sprint; int n = (f.Jump ? 1 : 0) + (f.Skill ? 1 : 0) + (f.Click ? 1 : 0); if (n > 0) { x.Counts += n; pressed = true; if (c.ProbeEvery <= 0) Follow(x, tr, tr, nowMs); } }
        if (c.ProbeEvery > 0 && x.KeyAt <= t) { x.Counts++; pressed = true; Follow(x, x.KeyAt, tr, nowMs); x.KeyAt = t + c.ProbeEvery * 1000 * rng.Range(0.5, 1.5); }
        if (pressed) x.Presses.Pressed(nowMs);
        bool changed = x.Counts != x.SentCounts || x.Sprint != x.SentSprint || InputChange.Moved(x.SentX, x.SentY, x.Mx, x.My);
        if (x.Gate.Due(local / 1000, !old2 && changed, old2 ? 0d : SendSchedule.Early))
        {
            x.SentCounts = x.Counts; x.SentSprint = x.Sprint; x.SentX = x.Mx; x.SentY = x.My; ++x.Sequence;
            double arrives = OneWayUp(x, tr, out bool gone);
            if (!gone) { arrives = Math.Max(arrives, x.LastUp + 0.005); x.LastUp = arrives; x.ToHost.Enqueue(new Input { At = arrives, Trip = x.DownTrip < 0 ? -1 : arrives - tr + x.DownTrip, Seq = x.Sequence, ClientTime = nowMs, Counts = x.Counts, Rtt = Math.Max(0, Math.Min(65535, (int)Math.Round(x.RoundTrip))), Delay = Math.Max(0, Math.Min(255, (int)Math.Round(x.Delay.Milliseconds))), Loss = Math.Max(0, Math.Min(100, (int)Math.Round(x.Delay.LossShare * 100))) }); }
        }
        // the playback
        if (x.Buffer.Count > 0)
        {
            var newest = x.Buffer[x.Buffer.Count - 1]; double target = x.Delay.Target(local, newest.HostMs) - (c.FrameAdds ? Math.Max(0, 1000 / x.Fps - 1000.0 / 60) : 0); if (x.Playback <= 0) x.Playback = target; double was = x.Playback;
            x.Playback = Step(x.Playback, target, newest.HostMs + x.Delay.Reach(c.Reach), frameMs, c.Centre, c.NoBack, out double rate, out bool jumped); x.Delay.Frame(x.Playback - newest.HostMs, frameMs, HostClock(tr)); if (counted) { if (x.Playback < was - 0.5) { x.Stats.Backs++; x.Stats.BackSum += was - x.Playback; x.Stats.BackMost = Math.Max(x.Stats.BackMost, was - x.Playback); } bool q = x.Delay.IsQuick; if (q) x.Stats.QuickMs += frameMs; if (q != x.Stats.WasQuick) { x.Stats.WasQuick = q; x.Stats.Switches++; } }
            double own = Math.Min(x.Playback + (c.OwnLead ? x.Delay.LeadMs : 0), newest.HostMs + x.Delay.Reach(c.Reach)), moved = x.Playback - was; x.Delay.Ran(x.Playback - newest.HostMs, HostClock(tr)); if (counted) { double past = Math.Max(0, x.Playback - newest.HostMs); x.Stats.Reached.Add(past); if (past > 0.5) x.Stats.RunOnNow = Math.Max(past, x.Stats.RunOnNow); else if (x.Stats.RunOnNow > 0) { x.Stats.RunOn.Add(x.Stats.RunOnNow); x.Stats.RunOnNow = 0; } }
            int seenHad = x.Presses.Seen.Count; x.Presses.Drawn(nowMs, own); if (counted && x.Presses.Seen.Count > seenHad) x.Stats.PtSeen.Add(x.Presses.Seen.Last);
            for (int i = 0; i < x.Open.Count; i++) { var p = x.Open[i]; if (p.Answered && own >= p.AnswerHostMs) { if (p.FrameAt > warm) { x.Stats.Seen.Add(tr - p.FrameAt); x.Stats.SeenKey.Add(tr - p.KeyAt); x.Stats.ProbesSeen++; } x.Open.RemoveAt(i--); } else if (tr - p.FrameAt > 5000) x.Open.RemoveAt(i--); }
            if (counted)
            {
                x.Stats.Age.Add(HostClock(tr) - x.Playback); x.Stats.NewestAge.Add(HostClock(tr) - newest.HostMs); int since = RagdollWire.AckAge(nowMs, newest.Ack[x.I]); if (newest.Ack[x.I] != 0 && since >= 0 && since < 10000) x.Stats.Lead.Add(since); x.Stats.Delay.Add(x.Delay.Milliseconds); x.Stats.Trip.Add(x.RoundTrip); x.Stats.LostShare += x.Delay.LossShare; x.Stats.LostShareN++; x.Stats.DrawnMs += frameMs;
                if (jumped) x.Stats.Jumps++; if (rate > 1.1) x.Stats.FastMs += frameMs; if (rate < 0.95) x.Stats.SlowMs += frameMs;
                // A stop: the drawn moment moved less than half of what the frame lasted; how much of the game's time it lost in one go.
                if (!jumped && moved < frameMs * 0.5) { x.Stopping = true; x.StopLost += frameMs - moved; }
                else if (x.Stopping) { double lostMs = x.StopLost; x.Stopping = false; x.StopLost = 0; x.Stats.Stop.Add(lostMs); x.Stats.StoppedMs += lostMs; if (lostMs >= 20) x.Stats.Stops20++; if (lostMs >= 50) x.Stats.Stops50++; if (lostMs >= 100) x.Stats.Stops100++; if (lostMs >= 250) x.Stats.Stops250++; }
            }
            if (c.Trace) { int sec = (int)(t / 1000); if (sec != x.TraceSecond) { FlushTrace(x); x.TraceSecond = sec; } x.TraceAge += HostClock(tr) - x.Playback; x.TraceDelay += x.Delay.Milliseconds; x.TraceN++; if (jumped) x.TraceJumps++; if (!jumped && moved < frameMs * 0.5) x.TraceStopped += frameMs - moved; x.TraceLag += x.Lag * 1000; x.TraceTrip += x.RoundTrip; }
            x.DrawnHostMs = x.Playback; if (c.FrameDump && x.I < 3) { FrameOut.Append(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:0.###},{4:0.###},{5}\n", c.Name, c.Seed, x.I, t, x.Playback, x.Fresh)); x.Fresh.Clear(); }
            while (x.Buffer.Count > 2 && (x.Buffer[1].HostMs < x.Playback || x.Buffer.Count > 32)) x.Buffer.RemoveAt(0);
        }
        double frame = Frame(x.Fps); if (t >= x.HitchAt) { frame += c.ClientHitchMs * rng.Range(0.6, 1.4); x.HitchAt = t + rng.Exp(60000 / c.ClientHitches); }
        x.NextAt = t + frame;
    }
    // Tried only: a snapshot older than the newest still fills its place among those not drawn yet.
    static void TakeLate(Client x, Snap s) { for (int i = x.Buffer.Count - 1; i >= 0; i--) { if (x.Buffer[i].Tick == s.Tick) return; if (x.Buffer[i].Tick < s.Tick) { x.Buffer.Insert(i + 1, s); return; } } }
    void Follow(Client x, double keyAt, double frameAt, uint nowMs) { if (frameAt > c.Warm * 1000) x.Stats.Probes++; x.Open.Add(new Probe { KeyAt = keyAt, FrameAt = frameAt, NowMs = nowMs, PictureHostMs = x.DrawnHostMs, Count = x.Counts }); }

    public readonly StringBuilder TraceOut = new StringBuilder(), FrameOut = new StringBuilder();
    void FlushTrace(Client x) { if (x.TraceN > 0) TraceOut.Append(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:0.#},{5:0.#},{6:0.#},{7},{8:0.#},{9:0.#},{10}\n", c.Name, c.Seed, x.I, x.TraceSecond, x.TraceAge / x.TraceN, x.TraceDelay / x.TraceN, x.TraceStopped, x.TraceJumps, x.TraceLag / x.TraceN, x.TraceTrip / x.TraceN, snapshotInterval < SnapshotRate.Normal ? 60 : 30)); x.TraceAge = x.TraceDelay = x.TraceStopped = x.TraceLag = x.TraceTrip = 0; x.TraceN = x.TraceJumps = 0; }
    public void Run()
    {
        guard = rush ? FastSnapshotGuard.ForPawnRush() : new FastSnapshotGuard(); snapshotInterval = rush ? SnapshotRate.Normal : SnapshotRate.Interval(receivers, pawns, sword ? SnapshotRate.SwordBudgetBytes : SnapshotRate.FastBudgetBytes);
        double end = c.Seconds * 1000; hostNext = rng.Range(0, 1000 / c.HostFps);
        for (;;)
        {
            Client first = null; double t = hostNext; foreach (var x in clients) if (x.NextAt < t) { t = x.NextAt; first = x; }
            if (t > end) break;
            if (first == null) HostFrame(t); else ClientFrame(first, t);
        }
        double span = (end - c.Warm * 1000) / 1000; UploadKb = sentBytesWarm / 1024 / span; PacketsPerSecond = sentPacketsWarm / span; SnapsPerSecond = snapsWarm / span; FastShare = countedMs > 0 ? fastMs / countedMs : 0; Trips = guard.Trips; TrialFails = trial.Fails; TrialVoids = trial.Voids; QueueMax = up.QueueMax; Dropped = up.Taken > 0 ? (double)up.Dropped / up.Taken : 0;
        Held = trial.Holds(receivers * SnapshotRate.SnapshotBytes(pawns));
    }
}

sealed partial class Client { public readonly bool[] RouteBad = { true, true }; public readonly double[] RouteFlip = new double[2]; public int TraceSecond = -1, TraceN, TraceJumps; public double TraceAge, TraceDelay, TraceStopped, TraceLag, TraceTrip; }
