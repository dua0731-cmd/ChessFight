// Research tool, never in a build (README.md, R1198): the playback buffers tried against the game's own.
using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;

static class Tried
{
    public static DelayBox Make(Cfg c)
    {
        switch (c.Buffer)
        {
            case "tuned": return new TunedDelay(c.BufferGain, c.BufferMax, c.StopsK) { FloorK = c.FloorK, FloorSlack = c.FloorSlack, LossyAdds = c.LossyAdds };
            case "guarded": return new GuardedDelay(c); case "steps": return new StepsDelay(c); case "guard3": return new Guard3(c);
            case "clock": return new ClockDelay(c.BufferQ, c.BufferWindow, c.BufferMargin, c.BufferMax);
            default: throw new Exception("no buffer " + c.Buffer);
        }
    }
}

/// <summary>The game's PlaybackDelay line for line, with its 2.5 and its 160 ms left open (checked against the class itself with
/// both at the game's numbers: Program.CheckTuned).</summary>
sealed class TunedDelay : DelayBox
{
    public double FloorK = 2, FloorSlack = PlaybackDelay.FloorSlackMs, LossyAdds = 1; readonly double gain, max; double lastLocal = -1, jitter, loss, interval = PlaybackDelay.DefaultIntervalMs, longerMs; int longerRun; bool lossy; uint lastHost; double ms = PlaybackDelay.MinMs;
    readonly PlaybackDelay stops = new PlaybackDelay();
    readonly int stopsK; readonly List<(uint at, double ms)> held = new List<(uint, double)>(); double heldFloor, lastReceived = -1;
    public TunedDelay(double gain, double max, int stopsK = 0) { this.gain = gain; this.max = max; this.stopsK = stopsK; }
    // The k-th longest silence of the last minute in place of the second (R1134's NoteStop with its 2 left open).
    void Hold(double silent, uint hostMs, bool racingBig)
    {
        if (!racingBig) { held.Clear(); heldFloor = 0; return; }
        held.RemoveAll(h => unchecked(hostMs - h.at) > PlaybackDelay.StopsKeptMs);
        if (interval < 0.75 * PlaybackDelay.DefaultIntervalMs && silent > 2 * interval + PlaybackDelay.FloorSlackMs) { if (held.Count == 16) held.RemoveAt(0); held.Add((hostMs, silent)); }
        heldFloor = held.Count >= stopsK ? Math.Min(PlaybackDelay.MinMs, held.OrderByDescending(h => h.ms).ElementAt(stopsK - 1).ms + PlaybackDelay.FloorSlackMs) : 0;
    }
    public override double Milliseconds => ms; public override double LossShare => loss;
    public override void Arrived(double localMs, uint hostMs, int lost, double receivedMs, bool racingBig)
    {
        stops.RidesStops = racingBig; stops.Arrived(localMs, hostMs, lost, receivedMs); // only its StopsFloorMs is read
        double fade = PlaybackDelay.Share(PlaybackDelay.JitterFade, interval), weight = PlaybackDelay.Share(1.0 / PlaybackDelay.LossAverage, interval);
        if (lastLocal >= 0)
        {
            int hostGap = unchecked((int)(hostMs - lastHost)); double d = Math.Abs((localMs - lastLocal) - hostGap); jitter += (d - jitter) * (d > jitter ? 0.25 : fade); double gap = hostGap / (double)(Math.Max(0, lost) + 1);
            if (stopsK > 0) { double silent = Math.Max(hostGap, lastReceived >= 0 && receivedMs >= 0 ? receivedMs - lastReceived : 0); bool burst = lost >= PlaybackDelay.BurstLost && silent <= PlaybackDelay.LongestGapMs && loss < PlaybackDelay.LossyOffShare; Hold(burst ? silent : silent / (Math.Max(0, lost) + 1), hostMs, racingBig); }
            if (gap > 0 && gap <= PlaybackDelay.LongestGapMs)
            {
                longerRun = gap >= interval * PlaybackDelay.LongerGap ? longerRun + 1 : 0; longerMs = longerRun > 0 ? longerMs + gap : 0;
                if (longerRun >= PlaybackDelay.LongerRun) { interval = longerMs / longerRun; longerRun = 0; longerMs = 0; } else interval += (gap - interval) / 16;
            }
            else { longerRun = 0; longerMs = 0; }
        }
        for (int i = 0; i < Math.Min(Math.Max(0, lost), 10); i++) loss += (1 - loss) * weight;
        loss -= loss * weight; if (loss > PlaybackDelay.LossyShare) lossy = true; else if (loss < PlaybackDelay.LossyOffShare) lossy = false;
        lastLocal = localMs; lastHost = hostMs; lastReceived = receivedMs;
        double floor = Math.Max(Math.Min(PlaybackDelay.MinMs, FloorK * interval + FloorSlack), stopsK > 0 ? heldFloor : stops.StopsFloorMs);
        ms = Math.Max(floor, Math.Min(max, floor + gain * Math.Max(0, jitter - PlaybackDelay.FreeJitterMs) + (lossy ? LossyAdds * Math.Min(PlaybackDelay.DefaultIntervalMs, interval) : 0)));
    }
}

/// <summary>The short buffer and the run-on, with the game's own delay kept beside it. GuardRuns runs of over GuardPast ms within GuardOver seconds: the game's own
/// way for GuardOff seconds, twice as long the next time (at most five minutes).</summary>
sealed class GuardedDelay : DelayBox
{
    readonly GameDelay own = new GameDelay(); readonly TunedDelay quick; readonly Cfg c; readonly Queue<double> runs = new Queue<double>(); double most, backAt = -1, off; public bool Quick = true;
    public GuardedDelay(Cfg c) { this.c = c; off = c.GuardOff * 1000; quick = new TunedDelay(c.BufferGain, c.BufferMax, c.StopsK) { FloorK = c.FloorK, FloorSlack = c.FloorSlack, LossyAdds = c.LossyAdds }; }
    public override void Arrived(double localMs, uint hostMs, int lost, double receivedMs, bool racingBig) { own.Arrived(localMs, hostMs, lost, receivedMs, racingBig); quick.Arrived(localMs, hostMs, lost, receivedMs, false); }
    public override double Milliseconds => Quick ? quick.Milliseconds : own.Milliseconds; public override double LossShare => own.LossShare;
    public override double Reach(double asked) => Quick || c.GuardKeeps ? asked : 0; public override bool IsQuick => Quick;
    public override void Ran(double pastMs, double nowMs)
    {
        if (!Quick) { if (nowMs >= backAt) { Quick = true; runs.Clear(); most = 0; } return; }
        if (pastMs > 0.5) { most = Math.Max(most, pastMs); return; }
        if (most > c.GuardPast) { runs.Enqueue(nowMs); while (runs.Count > 0 && nowMs - runs.Peek() > c.GuardOver * 1000) runs.Dequeue(); if (runs.Count >= c.GuardRuns) { Quick = false; backAt = nowMs + off; off = Math.Min(300000, off * 2); } }
        most = 0;
    }
}

sealed class StepsDelay : DelayBox
{
    readonly GameDelay own = new GameDelay(); readonly TunedDelay quick, mid; readonly Cfg c; readonly Queue<double> runs = new Queue<double>(); readonly double[] off = new double[2]; double most, backAt = -1; public int Level;
    public StepsDelay(Cfg c) { this.c = c; off[0] = off[1] = c.GuardOff * 1000; quick = new TunedDelay(c.BufferGain, c.BufferMax, c.StopsK) { FloorK = c.FloorK, FloorSlack = c.FloorSlack, LossyAdds = c.LossyAdds }; mid = new TunedDelay(c.BufferGain, c.BufferMax, c.StopsK) { FloorK = c.MidK, FloorSlack = c.FloorSlack, LossyAdds = 0 }; }
    public override void Arrived(double localMs, uint hostMs, int lost, double receivedMs, bool racingBig) { own.Arrived(localMs, hostMs, lost, receivedMs, racingBig); quick.Arrived(localMs, hostMs, lost, receivedMs, false); mid.Arrived(localMs, hostMs, lost, receivedMs, false); }
    public override double Milliseconds => Level == 0 ? quick.Milliseconds : Level == 1 ? mid.Milliseconds : own.Milliseconds; public override double LossShare => own.LossShare;
    public override double Reach(double asked) => asked; public override bool IsQuick => Level == 0;
    public override void Ran(double pastMs, double nowMs)
    {
        if (Level > 0 && nowMs >= backAt) { Level--; runs.Clear(); most = 0; backAt = Level > 0 ? nowMs + off[0] : -1; return; }
        if (Level == 2) return; if (pastMs > 0.5) { most = Math.Max(most, pastMs); return; }
        if (most > c.GuardPast) { runs.Enqueue(nowMs); while (runs.Count > 0 && nowMs - runs.Peek() > c.GuardOver * 1000) runs.Dequeue(); if (runs.Count >= c.GuardRuns) { backAt = nowMs + off[Level]; off[Level] = Math.Min(300000, off[Level] * 2); Level++; runs.Clear(); } }
        most = 0;
    }
}

/// <summary>Tried: the host's clock is tracked by the quickest trips of the last seconds, and the delay behind it is what the slow ones
/// (all but 1 - q of them) needed, one interval and a margin on top. The playback then does not chase each late snapshot.</summary>
sealed class ClockDelay : DelayBox
{
    readonly double q, windowMs, margin, max; readonly Queue<(double at, double trip)> trips = new Queue<(double, double)>(); readonly List<double> sorted = new List<double>();
    double loss, interval = PlaybackDelay.DefaultIntervalMs, best = double.NaN, late = 30, ms = PlaybackDelay.MinMs, nextSort, silence; uint lastHost; bool any; double lastAt = double.NaN;
    public ClockDelay(double q, double windowSeconds, double margin, double max) { this.q = q; windowMs = windowSeconds * 1000; this.margin = margin; this.max = max; }
    public override double Milliseconds => ms; public override double LossShare => loss;
    public override void Arrived(double localMs, uint hostMs, int lost, double receivedMs, bool racingBig)
    {
        double at = receivedMs >= 0 ? receivedMs : localMs, trip = at - hostMs, weight = PlaybackDelay.Share(1.0 / PlaybackDelay.LossAverage, interval);
        if (any) { double gap = unchecked((int)(hostMs - lastHost)) / (double)(Math.Max(0, lost) + 1); if (gap > 0 && gap <= PlaybackDelay.LongestGapMs) interval += (gap - interval) / 16; }
        for (int i = 0; i < Math.Min(Math.Max(0, lost), 10); i++) loss += (1 - loss) * weight; loss -= loss * weight;
        // A snapshot lost is one the next must be waited for: the wait is this trip and the gap before it.
        silence = any ? Math.Max(0, unchecked((int)(hostMs - lastHost)) - interval) : 0; any = true; lastHost = hostMs;
        trips.Enqueue((at, trip + silence)); while (trips.Count > 0 && at - trips.Peek().at > windowMs) trips.Dequeue();
        if (at >= nextSort || double.IsNaN(best))
        {
            nextSort = at + 100; sorted.Clear(); foreach (var x in trips) sorted.Add(x.trip); sorted.Sort(); best = sorted[(int)(0.05 * (sorted.Count - 1))]; double slow = sorted[(int)Math.Ceiling(q * (sorted.Count - 1))] - best;
            late = slow > late ? slow : late + (slow - late) * 0.05;
        }
        ms = Math.Min(max, Math.Max(interval + margin, interval + margin + late));
        lastAt = at;
    }
    // The host's clock now by the quick trips, less the delay: steady from frame to frame.
    public override double Target(double localNowMs, double newestHostMs) => double.IsNaN(best) ? newestHostMs - ms : localNowMs - best - ms;
}

/// <summary>Tried: the same short buffer, watched by time and not by finished runs: of the last GuardOver seconds, more than GuardShare per cent drawn over 20 ms past the newest: first MidK intervals
/// (still with the run-on), then the game's own way; back one step at a time after GuardOff seconds, twice as long the next time, and half as long again after a quiet while.</summary>
sealed class Guard3 : DelayBox
{
    readonly GameDelay own = new GameDelay(); readonly TunedDelay quick, mid; readonly Cfg c; readonly Queue<(double at, double ms)> over = new Queue<(double, double)>(); double overMs, backAt = -1, off, since; public int Level;
    public Guard3(Cfg c) { this.c = c; off = c.GuardOff * 1000; quick = new TunedDelay(c.BufferGain, c.BufferMax, c.StopsK) { FloorK = c.FloorK, FloorSlack = c.FloorSlack, LossyAdds = c.LossyAdds }; mid = new TunedDelay(c.BufferGain, c.BufferMax, c.StopsK) { FloorK = c.MidK, FloorSlack = c.FloorSlack, LossyAdds = c.LossyAdds }; Level = c.GuardKind == "mid" ? 1 : 0; }
    public override void Arrived(double localMs, uint hostMs, int lost, double receivedMs, bool racingBig) { own.Arrived(localMs, hostMs, lost, receivedMs, racingBig); quick.Arrived(localMs, hostMs, lost, receivedMs, false); mid.Arrived(localMs, hostMs, lost, receivedMs, false); }
    public override double Milliseconds => Level == 0 ? quick.Milliseconds : Level == 1 ? Math.Min(mid.Milliseconds, own.Milliseconds) : own.Milliseconds; public override double LossShare => own.LossShare; public override bool IsQuick => Level < 2;
    public override double Reach(double asked) => Level < 2 ? asked : 0;
    public override void Frame(double pastMs, double frameMs, double nowMs)
    {
        if (pastMs > 20) { over.Enqueue((nowMs, frameMs)); overMs += frameMs; } while (over.Count > 0 && nowMs - over.Peek().at > c.GuardOver * 1000) overMs -= over.Dequeue().ms;
        if (Level < 2 && overMs > c.GuardShare / 100 * c.GuardOver * 1000) { Level++; over.Clear(); overMs = 0; backAt = nowMs + off; if (Level == 2) off = Math.Min(300000, off * 2); since = nowMs; return; }
        int lowest = c.GuardKind == "mid" ? 1 : 0; if (Level > lowest && nowMs >= backAt) { Level--; over.Clear(); overMs = 0; since = nowMs; backAt = nowMs + off; }
        else if (Level == lowest && nowMs - since > 120000) { off = Math.Max(c.GuardOff * 1000, off / 2); since = nowMs; }
    }
}
