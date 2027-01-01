using System;
using System.Globalization;
using System.Text;

namespace ChessFight.Network
{
    /// <summary>
    /// R1225 (GLOBAL_LATENCY_STUDY 8.8): the switch of the one line a match leaves in this PC's own Player.log about its line -
    /// region, ping, jitter, loss, send rate. On in every build, the released one too (the user 12-28); it names nobody and goes
    /// nowhere of itself (a test build that shares its Player.log, R1013, shares this line in it). Off: <see cref="Shipped"/> false, or "-noLineLog" when the game is started; then nothing is measured.
    /// </summary>
    public static class MatchLineSwitch
    {
        public const bool Shipped = true;
        public const string OffArgument = "-noLineLog";

        public static bool On(string[] args) => Shipped && (args == null || Array.IndexOf(args, OffArgument) < 0);
    }

    /// <summary>R1225: how a number was spread over a match, in half steps up to a thousand (more counts as the most). One array,
    /// made once: nothing is allocated while the match runs.</summary>
    public sealed class Spread
    {
        const double Step = 0.5;
        readonly int[] bins = new int[2001];
        public int Count { get; private set; }

        public void Add(double value)
        {
            if (double.IsNaN(value) || value < 0) return;
            bins[(int)Math.Min(bins.Length - 1, Math.Round(value / Step))]++;
            Count++;
        }

        /// <summary>The value this share (0..1) of them does not pass; -1 when there is none.</summary>
        public double At(double share)
        {
            if (Count == 0) return -1;
            long wanted = Math.Max(1, (long)Math.Ceiling(share * Count)), seen = 0;
            for (int i = 0; i < bins.Length; i++) if ((seen += bins[i]) >= wanted) return i * Step;
            return (bins.Length - 1) * Step;
        }
    }

    /// <summary>R1225: which snapshots of the numbered stream came: how many are missing, in how long runs, how many came after a
    /// newer one (those are not missing), and how unevenly they came against the host's own stamps. A second copy of one
    /// (LineTrial's) counts for nothing.</summary>
    public sealed class SnapshotCount
    {
        /// <summary>Runs of missing ones: one, two, three to five, six and more.</summary>
        public readonly int[] Runs = new int[4];
        public readonly Spread Jitter = new Spread();
        public int Came { get; private set; }
        public int Late { get; private set; }
        public long Missing { get; private set; }
        public double LossShare => Came + Missing > 0 ? (double)Missing / (Came + Missing) : -1;
        bool any;
        uint newest, newestHostMs;
        double newestAtMs;
        ulong seen;   // bit n: the one n before the newest came (or is from before the count began)

        /// <summary>A new stream (another host): its numbers follow on from nothing.</summary>
        public void Restart() => any = false;

        public void Add(uint tick, uint hostMs, double receivedMs)
        {
            int ahead = any ? unchecked((int)(tick - newest)) : 1;
            if (ahead <= 0)
            {
                int back = -ahead;
                if (back >= 64 || (seen >> back & 1) != 0) return;
                seen |= 1UL << back;
                Late++;
                Came++;
                if (Missing > 0) Missing--;
                return;
            }
            if (any)
            {
                int run = ahead - 1;
                Missing += run;
                if (run > 0) Runs[run == 1 ? 0 : run == 2 ? 1 : run <= 5 ? 2 : 3]++;
                seen = ahead < 64 ? seen << ahead | 1 : 1;
                Jitter.Add(Math.Abs(receivedMs - newestAtMs - unchecked((int)(hostMs - newestHostMs))));
            }
            else seen = ulong.MaxValue;
            any = true;
            Came++;
            newest = tick;
            newestHostMs = hostMs;
            newestAtMs = receivedMs;
        }
    }

    /// <summary>R1225: a second of a match as its link counted it.</summary>
    public struct LineSecond
    {
        /// <summary>This PC runs the physics.</summary>
        public bool Host;
        /// <summary>Steam's ping (ms): to the host, on the host its players' worst; -1 unknown.</summary>
        public int PingMs;
        /// <summary>Players met over Valve's relays and straight.</summary>
        public int Relayed, Direct;
        /// <summary>A client: the game's own round trip and the playback delay (ms).</summary>
        public double TripMs, DelayMs;
        /// <summary>Snapshots a second - got, on the host sent - and the rate the host aims at (30 or 60).</summary>
        public int Snapshots, Target;
        public int SentBytes, ReceivedBytes;
        /// <summary>A development build's fake line, "" for none: those numbers are no real line's.</summary>
        public string Fake;
        /// <summary>R1228: what running on has come to in the match so far; all zero where it is off.</summary>
        public RunOnCount RunOn;
    }

    /// <summary>
    /// R1225 (GLOBAL_LATENCY_STUDY 8.8): a match's line on this PC, added up from the shared start to the result, for one line of
    /// Player.log. No name, Steam number, room number or address goes in - there is no place here to put one. Numbers only:
    /// nothing in the game reads them back.
    /// </summary>
    public sealed class MatchLineLog
    {
        readonly SnapshotCount snapshots = new SnapshotCount();
        readonly Spread ping = new Spread(), trip = new Spread(), delay = new Spread(), frame = new Spread(), stamp = new Spread(), worst = new Spread();
        int playedSeconds, hostedSeconds, fast, slow, hostedFast, rateChanges, lastTarget, handovers, stalls, frames, relayed, direct;
        long got, sent, playedIn, playedOut, hostedOut;
        int hostedMost;
        double frameSum, standing, stampLeast = double.PositiveInfinity;
        string fake = "", trial = "";
        RunOnCount runOn;
        ulong host;
        bool hostKnown;

        public int Seconds => playedSeconds + hostedSeconds;
        public SnapshotCount Snapshots => snapshots;
        public int Stalls => stalls;

        /// <summary>Who runs the physics now (told apart only; not written).</summary>
        public void Host(ulong id)
        {
            if (hostKnown && id != host) { handovers++; snapshots.Restart(); standing = 0; }
            host = id;
            hostKnown = true;
        }

        public void Snapshot(uint tick, uint hostMs, double receivedMs) => snapshots.Add(tick, hostMs, receivedMs);

        public void Frame(double ms)
        {
            frames++;
            frameSum += ms;
            frame.Add(ms);
        }

        /// <summary>A client's frame of <paramref name="frameMs"/> moved the picture <paramref name="movedMs"/> on. Frames that move
        /// it less than half their length in a row are one stop; it counts from 50 ms (the study's 5.4).</summary>
        public void Picture(double frameMs, double movedMs)
        {
            if (movedMs >= frameMs * 0.5) { standing = 0; return; }
            double before = standing;
            standing += frameMs - Math.Max(0, movedMs);
            if (before <= 50 && standing > 50) stalls++;
        }

        /// <summary>The host's stamp on a snapshot against the start of its frame (ms; the study's 8.2). Kept as how much later
        /// than the soonest one it was: the two clocks need not begin together, and an even lateness harms nothing.</summary>
        public void Stamp(double ms)
        {
            stampLeast = Math.Min(stampLeast, ms);
            stamp.Add(ms - stampLeast);
        }

        /// <summary>The 60-a-second trial of the host's line answered (LineTrial), so long before the start (below 0: after it;
        /// NaN: the start was not known yet). The last answer stays.</summary>
        public void Trial(bool passed, double beforeStart)
        {
            string when = double.IsNaN(beforeStart) ? "출발 시각 전" : beforeStart >= 0 ? "출발 " + N(beforeStart) + "초 전" : "출발 " + N(-beforeStart) + "초 뒤";
            trial = (passed ? "통과" : "떨어짐") + "(" + when + ")";
        }

        public void Second(LineSecond s)
        {
            if (!string.IsNullOrEmpty(s.Fake)) fake = s.Fake;
            runOn = s.RunOn;
            relayed = Math.Max(relayed, s.Relayed);
            direct = Math.Max(direct, s.Direct);
            if (s.Target > 0)
            {
                if (lastTarget != 0 && s.Target != lastTarget) rateChanges++;
                lastTarget = s.Target;
            }
            if (s.Host)
            {
                hostedSeconds++;
                if (s.Target >= 45) hostedFast++;
                sent += s.Snapshots;
                hostedOut += s.SentBytes;
                hostedMost = Math.Max(hostedMost, s.SentBytes);
                worst.Add(s.PingMs);
                return;
            }
            playedSeconds++;
            if (s.Target >= 45) fast++; else slow++;
            got += s.Snapshots;
            playedIn += s.ReceivedBytes;
            playedOut += s.SentBytes;
            ping.Add(s.PingMs);
            if (s.TripMs > 0) trip.Add(s.TripMs);
            delay.Add(s.DelayMs);
        }

        /// <summary>The match's line; "" when it had not begun. <paramref name="mode"/>, <paramref name="end"/>: which game, how it
        /// ended; <paramref name="region"/>: this PC's nearest relay; <paramref name="guessMs"/>: Steam's guess of the round trip to
        /// the host from before they were connected (-1 unknown).</summary>
        public string Line(string mode, string end, int people, int bots, bool watching, string region, int guessMs)
        {
            if (Seconds == 0) return "";
            var b = new StringBuilder("[ChessFight] 경기 회선: ");
            b.Append(mode).Append(" · ").Append(Seconds).Append("초 · ").Append(end).Append(" · 사람 ").Append(people).Append(" 봇 ").Append(bots);
            b.Append(" · 지역 ").Append(string.IsNullOrEmpty(region) ? "모름" : region);
            b.Append(" · 연결 중계 ").Append(relayed).Append(" 직접 ").Append(direct);
            if (playedSeconds > 0)
            {
                var c = snapshots;
                b.Append(watching ? " | 관전 " : " | 참가자 ").Append(playedSeconds).Append("초: 핑 ").Append(Two(ping));
                b.Append(" · 어림 ").Append(guessMs >= 0 ? guessMs + " ms" : "모름");
                b.Append(" · 게임 왕복 ").Append(Two(trip)).Append(" · 지터 ").Append(Two(c.Jitter));
                b.Append(" · 손실 ").Append(c.LossShare < 0 ? "모름" : (c.LossShare * 100).ToString("0.00", CultureInfo.InvariantCulture) + "%");
                b.Append(" (이어서 빠짐 1개 ").Append(c.Runs[0]).Append(", 2개 ").Append(c.Runs[1]).Append(", 3~5개 ").Append(c.Runs[2])
                 .Append(", 6개+ ").Append(c.Runs[3]).Append(" · 순서 바뀜 ").Append(c.Late).Append(")");
                b.Append(" · 전송률 초당 ").Append(N((double)got / playedSeconds)).Append("번 (60번 ").Append(fast).Append("초, 30번 ").Append(slow).Append("초)");
                b.Append(" · 받기 ").Append(N(playedIn / 1024.0 / playedSeconds)).Append(" 보내기 ").Append(N(playedOut / 1024.0 / playedSeconds)).Append(" KB/s");
                b.Append(" · 재생 지연 ").Append(Two(delay)).Append(" · 50 ms 넘는 멈칫 ").Append(stalls).Append("번");
                if (runOn.Ms > 0) b.Append(" · 이어 그리기 ").Append(N(runOn.Ms / 1000)).Append("초 켜짐: ").Append(runOn);
            }
            if (hostedSeconds > 0)
            {
                b.Append(" | 호스트 ").Append(hostedSeconds).Append("초: 가장 먼 핑 ").Append(Two(worst));
                b.Append(" · 전송률 초당 ").Append(N((double)sent / hostedSeconds)).Append("번 (60번 ").Append(hostedFast).Append("초, 30번 ")
                 .Append(hostedSeconds - hostedFast).Append("초)");
                b.Append(" · 업로드 ").Append(N(hostedOut / 1024.0 / hostedSeconds)).Append(" 최대 ").Append(N(hostedMost / 1024.0)).Append(" KB/s");
                if (stamp.Count > 0) b.Append(" · 도장 흔들림 ").Append(Two(stamp));
                if (trial != "") b.Append(" · 회선 시험 ").Append(trial);
            }
            b.Append(" | 전송률 바뀜 ").Append(rateChanges).Append("번 · 호스트 바뀜 ").Append(handovers).Append("번 · 내 프레임 ");
            b.Append(frameSum > 0 ? N(frames * 1000 / frameSum) + " fps, 느린 1% " + N(frame.At(0.99)) + " ms" : "모름");
            if (fake != "") b.Append(" | 흉내 낸 회선: ").Append(fake).Append(" (진짜 회선의 숫자가 아님)");
            return b.ToString();
        }

        // The middle and the 95th of a hundred.
        static string Two(Spread s) => s.Count == 0 ? "모름" : N(s.At(0.5)) + "/" + N(s.At(0.95)) + " ms";
        static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
