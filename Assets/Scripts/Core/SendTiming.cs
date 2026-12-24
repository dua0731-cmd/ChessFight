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
        /// <summary>R1134: Pawn Rush's budget: its whole 6 v 6 goes at 60 (11 clients x 834 B x 60 = 538 KB/s; with the skills,
        /// the course state and the packets' own bytes 680 to 840, 5.6 to 6.9 Mbps), twelve clients of twelve pawns at 30. A
        /// match the shared budget already sends at 60 (up to 3 v 3, three people and nine bots) stays as it was; one that
        /// needs this one (4 v 4 and up, four people and eight bots, a watched 3 v 3) goes at 60 once
        /// <see cref="LineTrial"/> has shown the host's line to have the room and while <see cref="FastSnapshotGuard"/> finds it
        /// does, else at 30 as before.</summary>
        public const int PawnRushBudgetBytes = 560 * 1024;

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

    /// <summary>
    /// R1134: whom a tick's packets go to first. They leave the host back to back, and a line whose queue is full drops what
    /// comes last: in one fixed order that is the same player every time (simulated, eleven clients: at 60 a second on 4 Mbps
    /// the last ones stood still for 20 s; at 30 on 6 Mbps behind a small queue the last one's course state - its gates and
    /// pads - for 40). So each tick starts a few places further on and everyone loses the same small share. Three places:
    /// with one, a player stays among the last for several ticks running (four snapshots missed in a row, two with three);
    /// the more it is, the more unevenly each player's snapshots arrive on a thin line. At 30 a second the snapshots
    /// themselves keep the list's order, as before: they go before all the rest and find room - but not while LineTrial's
    /// copies go with them.
    /// </summary>
    public static class SendOrder
    {
        /// <summary>The place in the list of the player who is <paramref name="i"/>-th (from 0) to be sent to in tick
        /// <paramref name="tick"/>, of <paramref name="count"/>.</summary>
        public static int At(uint tick, int i, int count) =>
            count <= 0 ? 0 : (int)(((ulong)tick * (ulong)Step(count) + (ulong)Math.Max(0, i)) % (ulong)count);

        /// <summary>Places a tick: three, or the next number that shares no factor with the count (with three players, three
        /// places on is the same place again), so everyone takes every place in turn.</summary>
        public static int Step(int count)
        {
            if (count < 2) return 1;
            int step = 3;
            while (Common(step, count) > 1) step++;
            return step;
        }

        static int Common(int a, int b)
        {
            while (b != 0) { int rest = a % b; a = b; b = rest; }
            return a;
        }
    }

    /// <summary>
    /// R1134: where the 60 snapshots a second come from Pawn Rush's own budget, the skills' packet takes turns with the course
    /// state's: each goes some 30 times a second, as in the same match at 30, and what a tick sends a player fits one packet
    /// on the wire (while most pieces' skills are busy the host's upload is a seventh smaller). It goes beside the state all
    /// the same when a new moment waits, or when the last one went over <see cref="GapSeconds"/> ago - so a host of few
    /// frames sends it no less often than before.
    /// </summary>
    public struct SkillsTurn
    {
        public const double GapSeconds = 0.025;

        double sentAt;
        ushort newest;
        bool sent;

        /// <summary>Whether this tick sends the skills. <paramref name="turns"/>: they take turns at all;
        /// <paramref name="withState"/>: the course state goes this tick; <paramref name="moment"/>: the number the next moment
        /// will have. A tick without the state always sends them.</summary>
        public bool Due(double now, bool turns, bool withState, ushort moment)
        {
            if (turns && withState && sent && moment == newest && now - sentAt <= GapSeconds) return false;
            sentAt = now;
            newest = moment;
            sent = true;
            return true;
        }

        public void Reset() { sent = false; }
    }

    /// <summary>
    /// R1134: a pawn put somewhere else at once (a respawn, a teleport) is not drawn gliding there. The host flags it in its
    /// snapshots for <see cref="Seconds"/>, and a client cuts where the flag begins, or where a flagged pawn is somewhere no
    /// pawn gets to by itself (put away twice running); between two flagged snapshots it blends as ever. Until then the flag
    /// was on four snapshots, each drawn unblended: 0.13 s at 30 a second and half that at 60, and a burst of lost packets
    /// that took all four drew the pawn sliding through the walls to its checkpoint.
    /// </summary>
    public static class JumpCut
    {
        public const double Seconds = 0.5;
        /// <summary>Farther apart than this, and faster than <see cref="MetresPerSecond"/>: put there. PawnRushRunaway puts a
        /// pawn back at 50 m/s.</summary>
        public const double Metres = 2, MetresPerSecond = 60;

        /// <summary>The snapshots that carry the flag, <paramref name="interval"/> seconds apart: 15 at 30 a second, 30 at
        /// 60.</summary>
        public static int Snapshots(double interval) => Math.Max(4, (int)Math.Round(Seconds / Math.Max(interval, SnapshotRate.Fast)));

        /// <summary>Whether the later of two snapshots is drawn as it is, not blended from the earlier one:
        /// <paramref name="before"/> and <paramref name="after"/> are their flags, <paramref name="metres"/> and
        /// <paramref name="ms"/> how far apart they are.</summary>
        public static bool Cuts(bool before, bool after, double metres, double ms) =>
            after && (!before || (metres > Metres && metres * 1000 > MetresPerSecond * ms));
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
        /// <summary>R1134: the share of the host's snapshots that player's own game has missed over its last 4 s or so (0..1,
        /// PlaybackDelay.LossShare), as every input it sends says; negative = not known. Pawn Rush's link fills it in, Sword
        /// Fight's does not.</summary>
        public float Lost;
        /// <summary>R1134: the round trip (ms) that player's own game measures - from its input to the snapshot that echoes it -
        /// as every input says: it follows a filling queue within a few snapshots, Steam's ping some second later. 0 = not
        /// known (Sword Fight's link leaves it at that).</summary>
        public int TripMs;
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
    /// R1134, Pawn Rush's (<see cref="ForPawnRush"/>; Sword Fight's is as it was): a big match goes at 60 only once LineTrial has
    /// shown that the line has the room, and this watches for a line that gets worse later in the race. It reads twice as
    /// often and hears, besides Steam's ping, the round trip and the share of missed snapshots from the players' own games
    /// (<see cref="LinkLoad.TripMs"/>, <see cref="LinkLoad.Lost"/>), which show a filling queue some second sooner; a smaller
    /// rise counts too when it stays for two seconds. Only readings since the snapshots went to 60 make a trip: a bad one at
    /// 30 says nothing of 60. After a trip the match is at 30 until a minute has gone by without a bad reading, and then it
    /// is LineTrial's again; the second trip keeps it at 30 to its end.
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

        /// <summary>R1134: Pawn Rush's own numbers: how often it reads, how far Steam's ping and the players' own round trip
        /// may rise over their lowest, and the smaller rise that counts from the <see cref="PawnRushLongReadings"/>-th reading
        /// in a row that shows it.</summary>
        public const double PawnRushCheckSeconds = 0.25, PawnRushHoldSeconds = 60;
        public const int PawnRushPingRiseMs = 50, PawnRushTripRiseMs = 60, PawnRushLongRiseMs = 40, PawnRushLongReadings = 7, PawnRushTripsToStay = 2;
        /// <summary>R1134: a player's missed share this much over what it was at 30 a second is a bad sign. What a line loses
        /// at any rate (a weak wireless) is none: at 30 each snapshot lost shows more.</summary>
        public const float LostRise = 0.1f;

        readonly bool pawnRush;

        /// <summary>Sword Fight's (R1054).</summary>
        public FastSnapshotGuard() : this(false) { }

        FastSnapshotGuard(bool pawnRush)
        {
            this.pawnRush = pawnRush;
            Hold = FirstHold;
        }

        /// <summary>R1134: Pawn Rush's.</summary>
        public static FastSnapshotGuard ForPawnRush() => new FastSnapshotGuard(true);

        double FirstHold => pawnRush ? PawnRushHoldSeconds : FirstHoldSeconds;

        /// <summary>What the guard keeps of one player: the lowest ping of the match, and Steam's last delivered share with
        /// whether it is a new report of this rate.</summary>
        sealed class Seen
        {
            public int BestPing = int.MaxValue;
            public float Delivered;
            public bool Fresh;
            /// <summary>R1134: the lowest round trip its own game told of, and the missed share at 30 a second (its lowest
            /// since, at 60).</summary>
            public int BestTrip = int.MaxValue;
            public float BaseLost;
        }

        readonly Dictionary<ulong, Seen> seen = new Dictionary<ulong, Seen>();
        int badInRow, longInRow;
        double holdUntil = double.NegativeInfinity, backAt = double.NegativeInfinity, since = double.NegativeInfinity;
        /// <summary>R1134: the snapshots went at 60 at the last reading.</summary>
        bool atFast;

        /// <summary>Snapshots go at 30 a second for the host's line now.</summary>
        public bool Slow { get; private set; }
        /// <summary>Times this match went back to 30.</summary>
        public int Trips { get; private set; }
        /// <summary>The hold after the last trip (seconds).</summary>
        public double Hold { get; private set; }
        /// <summary>At 30 to the end of the match (<see cref="TripsToStay"/> trips; R1134: Pawn Rush's two).</summary>
        public bool Stays => Trips >= (pawnRush ? PawnRushTripsToStay : TripsToStay);
        /// <summary>What the last bad reading saw ("" before any).</summary>
        public string Reason { get; private set; } = "";
        /// <summary>R1134: what the last trip saw ("" before any): a bad reading at 30, or while the guard only watches, is not
        /// why the snapshots went back.</summary>
        public string TripReason { get; private set; } = "";

        /// <summary>One reading at <paramref name="now"/> (seconds) of the players the snapshots go to: -1 when it puts the
        /// snapshots back to 30 a second, +1 when they may go at 60 again, else 0. <paramref name="fastWanted"/>: the budget
        /// alone would send 60 a second now (R1134, Pawn Rush's: they do go at 60 now); a reading while it would not still
        /// learns the pings and the shares and keeps a hold going.</summary>
        public int Check(double now, IReadOnlyList<LinkLoad> links, bool fastWanted)
        {
            // R1134: Pawn Rush's counts from here on.
            if (pawnRush && fastWanted && !atFast && !Slow) { badInRow = longInRow = 0; Switched(now); }
            int change = Step(now, links, fastWanted);
            atFast = fastWanted && !Slow;
            return change;
        }

        int Step(double now, IReadOnlyList<LinkLoad> links, bool fastWanted)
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
            TripReason = why;
            Hold = now - backAt <= RetrySeconds ? Math.Min(MaxHoldSeconds, Hold * 2) : FirstHold;
            holdUntil = now + Hold;
            badInRow = 0;
            Slow = true;
            Switched(now);
            return -1;
        }

        /// <summary>What makes a reading bad (for the log), null when it is not.</summary>
        string Bad(double now, IReadOnlyList<LinkLoad> links)
        {
            if (links == null || links.Count == 0) { longInRow = 0; return null; }
            int risen = 0, risenLong = 0, starved = 0, lossy = 0, queued = 0, queueBytes = 0, queueMs = 0;
            foreach (var link in links)
            {
                // The share Steam had when the guard first saw the player is old news; a changed one is a new report, of
                // this rate once it came ReportSpanSeconds after the first reading or the last switch.
                if (!seen.TryGetValue(link.Id, out var s)) seen[link.Id] = s = new Seen { Delivered = link.Delivered };
                else if (link.Delivered != s.Delivered) { s.Delivered = link.Delivered; s.Fresh = now - since >= ReportSpanSeconds; }
                bool rose = false;
                if (link.PingMs > 0)
                {
                    if (link.PingMs < s.BestPing) s.BestPing = link.PingMs;
                    rose = link.PingMs - s.BestPing >= (pawnRush ? PawnRushPingRiseMs : PingRiseMs);
                    if (link.PingMs - s.BestPing >= PawnRushLongRiseMs) risenLong++;
                }
                if (link.TripMs > 0)
                {
                    if (link.TripMs < s.BestTrip) s.BestTrip = link.TripMs;
                    rose |= link.TripMs - s.BestTrip >= PawnRushTripRiseMs;
                }
                if (rose) risen++;
                if (s.Fresh && s.Delivered > 0f && s.Delivered < DeliveredLow) starved++;
                if (link.Lost >= 0f)
                {
                    if (!atFast || link.Lost < s.BaseLost) s.BaseLost = link.Lost;
                    if (link.Lost - s.BaseLost >= LostRise) lossy++;
                }
                if (link.QueuedBytes > QueuedBytesHigh || link.QueueMs > QueueMsHigh)
                {
                    queued++;
                    queueBytes = Math.Max(queueBytes, link.QueuedBytes);
                    queueMs = Math.Max(queueMs, link.QueueMs);
                }
            }
            int n = links.Count, need = n <= 2 ? n : (n + 1) / 2;
            longInRow = pawnRush && risenLong >= need ? longInRow + 1 : 0;
            if (risen >= need)
                return pawnRush ? "핑이 " + PawnRushPingRiseMs + " ms 또는 왕복이 " + PawnRushTripRiseMs + " ms 넘게 그 판의 가장 낮은 값보다 오름 " + risen + "/" + n + "명"
                    : "핑이 그 판의 가장 낮은 값보다 " + PingRiseMs + " ms 넘게 오름 " + risen + "/" + n + "명";
            if (longInRow >= PawnRushLongReadings) return "핑이 그 판의 가장 낮은 값보다 " + PawnRushLongRiseMs + " ms 넘게 오른 채 이어짐 " + risenLong + "/" + n + "명";
            if (starved >= need) return "새 보고의 받은 비율 " + (int)Math.Round(DeliveredLow * 100) + "% 밑 " + starved + "/" + n + "명";
            if (lossy >= need) return "참가자가 놓친 스냅샷이 초당 30번일 때보다 " + (int)Math.Round(LostRise * 100) + "%p 넘게 늘어남 " + lossy + "/" + n + "명";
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

        /// <summary>R1134: a player left: its lowest ping says nothing of the line it may come back on.</summary>
        public void Forget(ulong id) => seen.Remove(id);

        /// <summary>A new match or a new host: everything learned goes.</summary>
        public void Reset()
        {
            seen.Clear();
            badInRow = longInRow = 0;
            holdUntil = backAt = since = double.NegativeInfinity;
            Slow = atFast = false;
            Trips = 0;
            Hold = FirstHold;
            Reason = TripReason = "";
        }
    }

    /// <summary>
    /// R1134: the host's line is tried before a big match goes at 60 snapshots a second. The host is picked by CPU and
    /// frames, nobody knows its upload, and a 6 v 6 takes some 6 to 7 Mbps of it; a match runs as soon as its loading screen
    /// lifts, so there is no quiet time to try it in. So this does it where nobody can tell: the snapshots still go at 30,
    /// and after a calm second the newest one goes out again halfway to the next, one player's at first and over
    /// <see cref="RampSeconds"/> <see cref="MostCopies"/> of everyone's - as much as the race's fullest seconds at 60. A client
    /// drops them (their number is not newer). A line without that room lets them queue, and the round trips the players'
    /// own games measure (<see cref="LinkLoad.TripMs"/>; Steam's ping is some second late) say so: with half of them
    /// <see cref="RiseMs"/> over their calm ones for <see cref="RisenSeconds"/> it stops at once, and is tried once more
    /// <see cref="AgainSeconds"/> later; the second time is the last. A line whose queue is short, or full all along, shows in
    /// the snapshots they miss instead: <see cref="LostRise"/> more than in the calm counts the same, and one that loses
    /// <see cref="LossyShare"/> of them already is not tried. A host that stops for a moment raises everybody's round trip as
    /// well: such a trial is void and starts over. It runs behind the loading screens and in the race alike, and again where
    /// more players come than it has passed for.
    /// Simulated with eleven clients: from 8 Mbps up they are at 60 some five seconds into the race, at 7 and under they stay at
    /// 30, and on no line did a trial hold anybody up for longer than three frames more than 30 a second did.
    /// </summary>
    public sealed class LineTrial
    {
        public const double CalmSeconds = 1, RampSeconds = 4, AfterSeconds = 0.4, RisenSeconds = 0.06, StoodSeconds = 0.08, AgainSeconds = 10;
        public const int MostCopies = 2, SteadyMs = 25, RiseMs = 20, FailsToStay = 2;
        /// <summary>Of the snapshots missed (<see cref="LinkLoad.Lost"/>, whole percents): a player's rise that counts, and
        /// the players' average that leaves the line untried.</summary>
        public const float LostRise = 0.025f, LossyShare = 0.05f, MostOfOne = 0.1f;

        /// <summary>One number of a player's over the calm second.</summary>
        struct Level
        {
            int count, low, high;
            double sum;

            public void Add(int ms)
            {
                if (ms <= 0) return;   // not known
                low = count == 0 ? ms : Math.Min(low, ms);
                high = count == 0 ? ms : Math.Max(high, ms);
                sum += ms;
                count++;
            }

            /// <summary>Known nearly every time, and the same within <see cref="SteadyMs"/>.</summary>
            public bool Steady(int readings) => count > 0 && count * 10 >= readings * 9 && high - low <= SteadyMs;
            public bool Rose(int ms) => ms > 0 && ms - sum / count >= RiseMs;
        }

        sealed class Player
        {
            public Level Trip, Ping;
            /// <summary>Whether they were steady: only then a rise means something.</summary>
            public bool ByTrip, ByPing;
            /// <summary>The share it missed as the calm second ended, below 0 when not known.</summary>
            public float Lost = -1f;
        }

        readonly Dictionary<ulong, Player> players = new Dictionary<ulong, Player>();
        double lastAt = double.NegativeInfinity, calmSince = double.NegativeInfinity, rampSince = double.NegativeInfinity;
        double risenSince = double.NegativeInfinity, againAt = double.NegativeInfinity;
        int readings, passedLoad;

        /// <summary>Copies are going out now.</summary>
        public bool Ramping { get; private set; }
        /// <summary>Trials the line did not carry.</summary>
        public int Fails { get; private set; }
        /// <summary>Trials cut short by something else (the host stood still, players gone quiet).</summary>
        public int Voids { get; private set; }
        /// <summary>No more trials: the match stays at 30, unless one had passed for as much as it has now.</summary>
        public bool GivenUp => Fails >= FailsToStay;
        /// <summary>What the last failed one saw ("" before any).</summary>
        public string Reason { get; private set; } = "";

        /// <summary>Whether the line has been shown to carry a match of this many bytes a snapshot (receivers times its
        /// size).</summary>
        public bool Holds(int load) => passedLoad > 0 && load <= passedLoad;

        /// <summary>After each snapshot sent at 30 a second that would go at 60 if the line allows it: how many copies of it to
        /// send, all players' together, before the next one. <paramref name="links"/>: the players it went to, as the host
        /// knows them now.</summary>
        public int Step(double now, int receivers, int load, IReadOnlyList<LinkLoad> links)
        {
            bool stood = now - lastAt > StoodSeconds;
            lastAt = now;
            if (GivenUp || now < againAt) return 0;
            if (receivers <= 0 || links == null || links.Count < receivers || stood || double.IsNegativeInfinity(calmSince)) { Restart(now); return 0; }
            return Ramping ? Ramp(now, receivers, load, links) : Settle(now, receivers, links);
        }

        // The calm second: what everybody's numbers are with nothing more going out.
        int Settle(double now, int receivers, IReadOnlyList<LinkLoad> links)
        {
            readings++;
            foreach (var link in links)
            {
                if (!players.TryGetValue(link.Id, out var p)) players[link.Id] = p = new Player();
                p.Trip.Add(link.TripMs);
                p.Ping.Add(link.PingMs);
                p.Lost = link.Lost;
            }
            if (now - calmSince < CalmSeconds) return 0;
            int steady = 0, told = 0;
            float lost = 0f;
            foreach (var p in players.Values)
            {
                p.ByTrip = p.Trip.Steady(readings);
                p.ByPing = p.Ping.Steady(readings);
                if (p.ByTrip) steady++;
                // R1183: one player's loss is its own word: of three or more, no single one stops the line for everybody.
                if (p.Lost >= 0f) { told++; lost += receivers > 2 ? Math.Min(p.Lost, MostOfOne) : p.Lost; }
            }
            if (steady * 2 < receivers || steady < Math.Min(2, receivers) || lost > told * LossyShare) { Restart(now); return 0; }
            Ramping = true;
            rampSince = now;
            return 0;
        }

        int Ramp(double now, int receivers, int load, IReadOnlyList<LinkLoad> links)
        {
            int heard = 0, risen = 0;
            foreach (var link in links)
            {
                if (!players.TryGetValue(link.Id, out var p) || !p.ByTrip || link.TripMs <= 0) continue;
                heard++;
                if (p.Trip.Rose(link.TripMs) || (p.ByPing && p.Ping.Rose(link.PingMs)) || (p.Lost >= 0f && link.Lost - p.Lost >= LostRise)) risen++;
            }
            if (heard * 2 < receivers) { Restart(now); return 0; }
            double into = now - rampSince;
            int copies = into >= RampSeconds ? 0 : (int)(MostCopies * receivers * into / RampSeconds);
            if (risen < (heard <= 2 ? heard : (heard + 1) / 2)) risenSince = double.NegativeInfinity;
            else if (double.IsNegativeInfinity(risenSince)) risenSince = now;
            else if (now - risenSince >= RisenSeconds)
            {
                Fails++;
                Reason = "초당 " + Math.Round(Math.Min(MostCopies * receivers, MostCopies * receivers * into / RampSeconds) * load / receivers / SnapshotRate.Normal / 1024)
                         + " KB를 더 보내자 왕복이 " + RiseMs + " ms 넘게 늘거나 놓친 스냅샷이 늘어남 " + risen + "/" + heard + "명";
                againAt = now + AgainSeconds;
                Ramping = false;
                Restart(double.NegativeInfinity);
                return 0;
            }
            if (into < RampSeconds + AfterSeconds) return copies;
            passedLoad = Math.Max(passedLoad, load);
            Ramping = false;
            Restart(double.NegativeInfinity);
            return 0;
        }

        void Restart(double now)
        {
            if (Ramping) Voids++;
            Ramping = false;
            calmSince = now;
            risenSince = double.NegativeInfinity;
            readings = 0;
            players.Clear();
        }

        /// <summary>Everybody's PC is about to stop for a moment (the shared start: each builds its mini-games again): one under
        /// way begins with its calm second again, no failure of the line's.</summary>
        public void Anew() => Restart(double.NegativeInfinity);

        /// <summary>The line did not hold 60 after all (FastSnapshotGuard): it has to pass again.</summary>
        public void Again()
        {
            passedLoad = 0;
            Restart(double.NegativeInfinity);
        }

        /// <summary>A new match or a new host: another line.</summary>
        public void Reset()
        {
            Ramping = false;
            Restart(double.NegativeInfinity);
            lastAt = againAt = double.NegativeInfinity;
            passedLoad = Fails = Voids = 0;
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
