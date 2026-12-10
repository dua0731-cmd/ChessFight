using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    /// <summary>
    /// R306 (HOST_AUTHORITY §5): a development build can put the latency changes back as they were, item by item, so the
    /// before and after are measured with one build on the same PC and line: "-latencyBefore=1235" - [1] Pawn Rush's
    /// snapshots on "an interval since the last send" (the lab's on its schedule without the early quarter), [2] a client's
    /// input on its old 60 Hz timing only, [3] the host reading its players' inputs in Update, [5] 30 snapshots a second
    /// whatever the players. "-latencyBefore" alone is all four. The measurements ([0]) stay as they are.
    /// </summary>
    public struct LatencyBefore
    {
        public const string Argument = "-latencyBefore";
        public bool Slipping, SlotsOnly, ReadInUpdate, Always30;
        public bool Any => Slipping || SlotsOnly || ReadInUpdate || Always30;

        /// <summary>The command line's ask; nothing when it is absent.</summary>
        public static LatencyBefore Parse(string[] args)
        {
            var before = new LatencyBefore();
            if (args == null) return before;
            foreach (string arg in args)
            {
                if (arg == Argument) return new LatencyBefore { Slipping = true, SlotsOnly = true, ReadInUpdate = true, Always30 = true };
                if (arg == null || !arg.StartsWith(Argument + "=", StringComparison.Ordinal)) continue;
                string items = arg.Substring(Argument.Length + 1);
                before.Slipping = items.IndexOf('1') >= 0;
                before.SlotsOnly = items.IndexOf('2') >= 0;
                before.ReadInUpdate = items.IndexOf('3') >= 0;
                before.Always30 = items.IndexOf('5') >= 0;
            }
            return before;
        }

        /// <summary>The items put back, for the metrics box ("" when none).</summary>
        public string Items => (Slipping ? "[1]" : "") + (SlotsOnly ? "[2]" : "") + (ReadInUpdate ? "[3]" : "") + (Always30 ? "[5]" : "");
    }

    /// <summary>
    /// R306 (HOST_AUTHORITY §5): a send on a fixed schedule - every interval from the last due time - rather than "an
    /// interval since the last send". The second form slips to the next frame every time: Pawn Rush's 30 Hz snapshots went
    /// out about every 50 ms at 60 fps until R306. It sends once a frame at most, so a host below the rate sends every
    /// frame. A frame late by less than an interval keeps the beat, so the next frame may take the next send; a longer
    /// hitch starts the schedule over instead of bursting to catch up. A frame up to a quarter interval early sends too:
    /// at 60 sends a second and 60 fps a frame a hair early otherwise skipped its send and the next one's.
    /// </summary>
    public struct SendSchedule
    {
        /// <summary>How early (a share of the interval) a frame may take its send.</summary>
        public const double Early = 0.25;
        double next;

        /// <summary>Whether a send is due at <paramref name="now"/> (seconds); when it is, the next one is booked.
        /// <paramref name="early"/>: how early a frame may take it (0: the schedule before R306).</summary>
        public bool Due(double now, double interval, double early = Early)
        {
            if (now < next - interval * early) return false;
            next = Book(next, now, interval, early);
            return true;
        }

        /// <summary>The send after one due at <paramref name="due"/> and taken at <paramref name="now"/>. Starting over
        /// after any late frame (the schedule before R306, early 0) halved the rate in uneven frames near it - a short
        /// frame, then a long one: the long one started over and the short one after it was too early (a loopback host
        /// at about 57 fps sent 30 snapshots a second of 60). Now only a frame late by more than an interval starts over.</summary>
        internal static double Book(double due, double now, double interval, double early)
        {
            double next = due + interval;
            return next <= now - (early > 0d ? interval : 0d) ? now + interval : next;
        }

        public void Reset() { next = 0; }
    }

    /// <summary>
    /// R306 [2]: when a client sends its input. On the 60 Hz schedule, and in the frame the input changes (a new press, a
    /// button let go, the move started, stopped or turned: InputChange) instead of waiting up to 1/60 s for the next slot.
    /// Never two within 1/120 s; a send out of turn books the next slot a whole interval on. No new packet: the host takes
    /// these like any other input.
    /// </summary>
    public struct InputSendGate
    {
        public const double Interval = 1.0 / 60, MinGap = 1.0 / 120;
        double next, last;
        bool sent;

        /// <summary>Whether to send at <paramref name="now"/> (seconds, once a frame); <paramref name="changed"/>: the input
        /// differs from the last one sent. <paramref name="early"/>: as SendSchedule's (0: the slots before R306).</summary>
        public bool Due(double now, bool changed, double early = SendSchedule.Early)
        {
            bool scheduled = now >= next - Interval * early;
            bool outOfTurn = !scheduled && changed && (!sent || now - last >= MinGap);
            if (!scheduled && !outOfTurn) return false;
            next = scheduled ? SendSchedule.Book(next, now, Interval, early) : now + Interval;
            last = now;
            sent = true;
            return true;
        }

        public void Reset()
        {
            next = last = 0;
            sent = false;
        }
    }

    /// <summary>R306 [2]: whether the move held now is a new one against the one last sent - it started or stopped, or it
    /// turned by <see cref="TurnDegrees"/> or more. A camera turning under a held key changes the move a little every frame;
    /// that waits for the schedule.</summary>
    public static class InputChange
    {
        /// <summary>A move shorter than this is standing still.</summary>
        public const float DeadZone = 0.1f;
        public const double TurnDegrees = 20;

        public static bool Moved(float sentX, float sentY, float x, float y)
        {
            bool was = sentX * sentX + sentY * sentY > DeadZone * DeadZone;
            bool now = x * x + y * y > DeadZone * DeadZone;
            if (was != now) return true;
            if (!now) return false;
            double turn = Math.Abs(Math.Atan2((double)sentX * y - (double)sentY * x, (double)sentX * x + (double)sentY * y));
            return turn * (180 / Math.PI) >= TurnDegrees;
        }
    }

    /// <summary>
    /// R306 [5] (HOST_AUTHORITY P2): how often the host sends its snapshots. 60 a second while its snapshots alone cost its
    /// upload no more than <see cref="FastBudgetBytes"/> at that rate - up to six players (5 clients x 432 B x 60 = 127
    /// KB/s, half of a full twelve's 269 KB/s at 30), or two to three players with bots filling up to twelve - else 30.
    /// R541: a pawn grew from 65 to 67 bytes (WirePoint), and six players still fit; a 68-byte pawn would not.
    /// A client's snapshot wait halves (17 to 8 ms) and its playback floor with it (70 to 37 ms, PlaybackDelay). Clients
    /// read the rate from the snapshots' host times: nothing on the wire changes.
    /// R1054 (BUILD_TEST 12-09 §13-1): Sword Fight spends <see cref="SwordBudgetBytes"/>, so its 4 v 4 - the only public
    /// size since R1011 - goes at 60 too (7 clients x 566 B x 60 = 232 KB/s; with the sword state about 320 to 370 KB/s),
    /// 5 v 5 and up at 30. The host is picked by CPU, not by its upload: FastSnapshotGuard puts it back to 30 while its
    /// line falls behind.
    /// </summary>
    public static class SnapshotRate
    {
        public const double Fast = 1.0 / 60, Normal = 1.0 / 30;
        public const int FastBudgetBytes = 128 * 1024;
        /// <summary>R1054: Sword Fight's budget (snapshots alone, at 60 a second).</summary>
        public const int SwordBudgetBytes = 256 * 1024;

        /// <summary>The interval for snapshots of <paramref name="pawns"/> pawns (bots too) to <paramref name="receivers"/>
        /// clients.</summary>
        public static double Interval(int receivers, int pawns) => Interval(receivers, pawns, FastBudgetBytes);

        /// <summary>R1054: the same against <paramref name="budgetBytes"/> a second (<see cref="SwordBudgetBytes"/> for
        /// Sword Fight).</summary>
        public static double Interval(int receivers, int pawns, int budgetBytes) =>
            (long)Math.Max(0, receivers) * SnapshotBytes(pawns) * 60 <= budgetBytes ? Fast : Normal;

        /// <summary>A ragdoll snapshot of <paramref name="pawns"/> pawns with every hook put away (RagdollWire).</summary>
        public static int SnapshotBytes(int pawns) => RagdollWire.HeaderBytes + Math.Max(0, pawns) * RagdollWire.PoseBytes;
    }

    /// <summary>R1054: one player's connection as the host's Steam reports it (Network SteamRoute.Load), for
    /// <see cref="FastSnapshotGuard"/>. A number not known is negative; a ping or a share of 0 is taken as not known
    /// either (what Steam may say before it has measured).</summary>
    public struct LinkLoad
    {
        public ulong Id;
        /// <summary>Steam's ping to that player (ms).</summary>
        public int PingMs;
        /// <summary>Unreliable bytes (the snapshots, the sword state) waiting in Steam's queue to that player. Steam paces
        /// each connection at a fixed 256 KB/s by default (no bandwidth estimate; this project sets no send rate), so the
        /// host's own uplink filling up does not show here.</summary>
        public int QueuedBytes;
        /// <summary>How long a message queued now would wait before it goes on the wire (Steam's estimate, ms): the queued
        /// data over that fixed rate.</summary>
        public int QueueMs;
        /// <summary>The share of this PC's packets that player got, as that player's Steam reports it (0..1). Its Steam
        /// sends one report every 20 to 30 s, of its last 5 s, and counts packets out of order as not delivered.</summary>
        public float Delivered;
    }

    /// <summary>
    /// R1054 (BUILD_TEST 12-09 §13-1): the safety under 60 snapshots a second where the host's upload pays for it - Sword
    /// Fight's 4 v 4 (<see cref="SnapshotRate.SwordBudgetBytes"/>). The host is picked by CPU and frames (HostFitness), not
    /// by its upload, so a host on a thin line would make everyone see lag and stutter. Every <see cref="CheckSeconds"/> the
    /// host reads Steam's numbers for each player; <see cref="BadInRow"/> bad readings in a row put the snapshots back to
    /// 30 a second, until <see cref="Hold"/> seconds after the last bad reading. A reading is bad when at least half the
    /// players (both of two, the one of one) show one of these - one player's own bad link is not the host's line:
    /// <list type="bullet">
    /// <item>a ping <see cref="PingRiseMs"/> over its lowest in the match - a full uplink queues in the router, and Steam
    /// measures the ping all the time (the main sign);</item>
    /// <item>under <see cref="DeliveredLow"/> of the host's packets in a new report - each player's Steam reports every 20
    /// to 30 s, of its last 5 s, so only a share that changed <see cref="ReportSpanSeconds"/> or more after the guard's
    /// first reading or the last switch speaks of this rate: one read before neither trips at a match's start nor keeps
    /// a hold going;</item>
    /// <item>Steam's queue to them backed up - a backstop: Steam paces each connection at a fixed 256 KB/s by default, far
    /// over a 4 v 4's ~50 KB/s a player, so the host's uplink filling up does not show there.</item>
    /// </list>
    /// A trip within <see cref="RetrySeconds"/> of going back to 60 doubles the hold (up to <see cref="MaxHoldSeconds"/>),
    /// and <see cref="TripsToStay"/> trips keep the match at 30 to its end. Clients need nothing: they read the rate from
    /// the snapshots' host times (PlaybackDelay, which takes a slower rate at once - its LongerRun).
    /// </summary>
    public sealed class FastSnapshotGuard
    {
        public const double CheckSeconds = 0.5;
        public const int QueuedBytesHigh = 8 * 1024, QueueMsHigh = 150;
        public const int PingRiseMs = 80;
        public const float DeliveredLow = 0.9f;
        /// <summary>A player's Steam reports the share of its last 5 s: one seen sooner than this after the guard's first
        /// reading or a switch still covers the time before.</summary>
        public const double ReportSpanSeconds = 5.5;
        public const int BadInRow = 2;
        public const double FirstHoldSeconds = 15, MaxHoldSeconds = 120, RetrySeconds = 60;
        public const int TripsToStay = 3;

        /// <summary>What the guard keeps of one player: the lowest ping of the match, and Steam's last delivered share with
        /// whether it is a new report of this rate.</summary>
        sealed class Seen
        {
            public int BestPing = int.MaxValue;
            public float Delivered;
            public bool Fresh;
        }

        readonly Dictionary<ulong, Seen> seen = new Dictionary<ulong, Seen>();
        int badInRow;
        double holdUntil = double.NegativeInfinity, backAt = double.NegativeInfinity, since = double.NegativeInfinity;

        /// <summary>Snapshots go at 30 a second for the host's line now.</summary>
        public bool Slow { get; private set; }
        /// <summary>Times this match went back to 30.</summary>
        public int Trips { get; private set; }
        /// <summary>The hold after the last trip (seconds).</summary>
        public double Hold { get; private set; } = FirstHoldSeconds;
        /// <summary>At 30 to the end of the match (<see cref="TripsToStay"/> trips).</summary>
        public bool Stays => Trips >= TripsToStay;
        /// <summary>What the last bad reading saw ("" before any).</summary>
        public string Reason { get; private set; } = "";

        /// <summary>One reading at <paramref name="now"/> (seconds) of the players the snapshots go to: -1 when it puts the
        /// snapshots back to 30 a second, +1 when they may go at 60 again, else 0. <paramref name="fastWanted"/>: the budget
        /// alone would send 60 a second now; a reading while it would not still learns the pings and the shares and keeps
        /// a hold going.</summary>
        public int Check(double now, IReadOnlyList<LinkLoad> links, bool fastWanted)
        {
            if (double.IsNegativeInfinity(since)) since = now;
            string why = Bad(now, links);
            badInRow = why != null ? badInRow + 1 : 0;
            if (why != null) Reason = why;
            if (Slow)
            {
                if (why != null) holdUntil = Math.Max(holdUntil, now + Hold);
                if (Stays || now < holdUntil) return 0;
                Slow = false;
                backAt = now;
                Switched(now);
                return 1;
            }
            if (!fastWanted || badInRow < BadInRow) return 0;
            Trips++;
            Hold = now - backAt <= RetrySeconds ? Math.Min(MaxHoldSeconds, Hold * 2) : FirstHoldSeconds;
            holdUntil = now + Hold;
            badInRow = 0;
            Slow = true;
            Switched(now);
            return -1;
        }

        /// <summary>What makes a reading bad (for the log), null when it is not.</summary>
        string Bad(double now, IReadOnlyList<LinkLoad> links)
        {
            if (links == null || links.Count == 0) return null;
            int risen = 0, starved = 0, queued = 0, queueBytes = 0, queueMs = 0;
            foreach (var link in links)
            {
                // The share Steam had when the guard first saw the player is old news; a changed one is a new report, of
                // this rate once it came ReportSpanSeconds after the first reading or the last switch.
                if (!seen.TryGetValue(link.Id, out var s)) seen[link.Id] = s = new Seen { Delivered = link.Delivered };
                else if (link.Delivered != s.Delivered) { s.Delivered = link.Delivered; s.Fresh = now - since >= ReportSpanSeconds; }
                if (link.PingMs > 0)
                {
                    if (link.PingMs < s.BestPing) s.BestPing = link.PingMs;
                    if (link.PingMs - s.BestPing >= PingRiseMs) risen++;
                }
                if (s.Fresh && s.Delivered > 0f && s.Delivered < DeliveredLow) starved++;
                if (link.QueuedBytes > QueuedBytesHigh || link.QueueMs > QueueMsHigh)
                {
                    queued++;
                    queueBytes = Math.Max(queueBytes, link.QueuedBytes);
                    queueMs = Math.Max(queueMs, link.QueueMs);
                }
            }
            int n = links.Count, need = n <= 2 ? n : (n + 1) / 2;
            if (risen >= need) return "핑이 그 판의 가장 낮은 값보다 " + PingRiseMs + " ms 넘게 오름 " + risen + "/" + n + "명";
            if (starved >= need) return "새 보고의 받은 비율 " + (int)Math.Round(DeliveredLow * 100) + "% 밑 " + starved + "/" + n + "명";
            if (queued >= need) return "Steam 보내기 대기열 " + (queueBytes + 1023) / 1024 + " KB · " + queueMs + " ms " + queued + "/" + n + "명";
            return null;
        }

        /// <summary>A switch either way: the shares reported before it, and for <see cref="ReportSpanSeconds"/> after, say
        /// nothing of the new rate.</summary>
        void Switched(double now)
        {
            since = now;
            foreach (var s in seen.Values) s.Fresh = false;
        }

        /// <summary>A new match or a new host: everything learned goes.</summary>
        public void Reset()
        {
            seen.Clear();
            badInRow = 0;
            holdUntil = backAt = since = double.NegativeInfinity;
            Slow = false;
            Trips = 0;
            Hold = FirstHoldSeconds;
            Reason = "";
        }
    }

    /// <summary>R306 [0]: the last few of a latency (ms) for the metrics box, and their average.</summary>
    public sealed class LatencyAverage
    {
        readonly double[] ring;
        int next, count;

        public LatencyAverage(int size) { ring = new double[Math.Max(1, size)]; }

        public int Count => count;
        /// <summary>The newest sample, -1 = none yet.</summary>
        public double Last { get; private set; } = -1;

        /// <summary>The samples kept, averaged (-1 = none yet).</summary>
        public double Average
        {
            get
            {
                int n = Math.Min(count, ring.Length);
                if (n == 0) return -1;
                double sum = 0;
                for (int i = 0; i < n; i++) sum += ring[i];
                return sum / n;
            }
        }

        public void Add(double ms)
        {
            ring[next] = ms;
            next = (next + 1) % ring.Length;
            count++;
            Last = ms;
        }

        public void Clear()
        {
            next = count = 0;
            Last = -1;
        }
    }

    /// <summary>
    /// R306 [0]: a client's press timed for the metrics box, one at a time, on the local clock (ms). Answered: the first
    /// snapshot whose echoed input time - the newest input the host has played in a physics step (RagdollWire.AckAge) - is
    /// the press's or later: the input's wait to be sent, its way there, the host's wait for its physics step and for its
    /// next snapshot, the way back. Seen: the moment this PC draws its pawn at that snapshot's host time, the playback
    /// delay on top. A press the host does not answer within <see cref="GiveUpMs"/> is dropped (counted in Lost).
    /// </summary>
    public sealed class PressTimer
    {
        public const double GiveUpMs = 1500;
        public readonly LatencyAverage Answered = new LatencyAverage(16), Seen = new LatencyAverage(16);
        public int Lost { get; private set; }
        double pressAt = -1;
        uint answerHostMs;
        bool answered;

        /// <summary>A press at <paramref name="nowMs"/>; one while another is still timed is not timed.</summary>
        public void Pressed(double nowMs)
        {
            if (pressAt >= 0) return;
            pressAt = nowMs;
            answered = false;
        }

        /// <summary>A snapshot stamped <paramref name="hostMs"/> arrived at <paramref name="nowMs"/>, echoing this PC's input sent
        /// at <paramref name="echoMs"/> (negative: no echo).</summary>
        public void Arrived(double nowMs, double echoMs, uint hostMs)
        {
            if (pressAt < 0 || answered) return;
            if (echoMs >= pressAt)
            {
                Answered.Add(nowMs - pressAt);
                answerHostMs = hostMs;
                answered = true;
            }
            else GiveUp(nowMs);
        }

        /// <summary>This frame draws this PC's pawn at host time <paramref name="drawnHostMs"/>.</summary>
        public void Drawn(double nowMs, double drawnHostMs)
        {
            if (pressAt < 0) return;
            if (answered && drawnHostMs >= answerHostMs)
            {
                Seen.Add(nowMs - pressAt);
                pressAt = -1;
                answered = false;
            }
            else GiveUp(nowMs);
        }

        void GiveUp(double nowMs)
        {
            if (nowMs - pressAt <= GiveUpMs) return;
            Lost++;
            pressAt = -1;
            answered = false;
        }

        public void Reset()
        {
            pressAt = -1;
            answered = false;
            Lost = 0;
            Answered.Clear();
            Seen.Clear();
        }
    }
}
