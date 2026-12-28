using System;
using System.Collections.Generic;
using ChessFight.Network;

namespace ChessFight.NetSim
{
    /// <summary>One line of a run list: what a match is like.</summary>
    public sealed class Scenario
    {
        public string Name = "";
        /// <summary>People, the host among them, and bots, who are drawn but see nothing.</summary>
        public int Players = 10, Bots, HostGrade = 2;
        /// <summary>The players' lines, one after another and then again from the first: the study's mixed one (2.5).</summary>
        public int[] Grades = { 1, 2, 3, 2, 1, 2, 3, 2, 1, 2, 4 };
        public double RoundTripMs = 150, Seconds = 100, WarmSeconds = 20, LostBetween;
        /// <summary>Snapshots a second: 60, or 30 where the host's line does not carry 60.</summary>
        public int Rate = 60;
        public double HostFps = 60, Fps = 60, LongShare = .01, LongMs = 12;
        /// <summary>The game's own fake line on every player's PC, over the real one (F11: Core FakeLine).</summary>
        public FakeLineProfile Fake;
        public int Stage = 1;
    }

    /// <summary>What one player saw, or the sum over some.</summary>
    public sealed class Seen
    {
        public double Minutes, Stops20, Stops50, Stops100, Jumps, Age, Delay, PawnMinutes, Kicks;
        public RunOnCount RunOn;

        public void Add(Seen s)
        {
            Minutes += s.Minutes; Stops20 += s.Stops20; Stops50 += s.Stops50; Stops100 += s.Stops100; Jumps += s.Jumps; Age += s.Age; Delay += s.Delay;
            PawnMinutes += s.PawnMinutes; Kicks += s.Kicks;
            RunOn.Ms += s.RunOn.Ms; RunOn.PawnMs += s.RunOn.PawnMs; RunOn.Over10Ms += s.RunOn.Over10Ms; RunOn.Over20Ms += s.RunOn.Over20Ms; RunOn.Over33Ms += s.RunOn.Over33Ms;
            RunOn.Mends5 += s.RunOn.Mends5; RunOn.Mends10 += s.RunOn.Mends10; RunOn.Mends25 += s.RunOn.Mends25; RunOn.Stops += s.RunOn.Stops;
        }
    }

    /// <summary>A host's snapshots: when it sent each, what time it says it is, and where its pawns were.</summary>
    public sealed class Stream
    {
        public readonly List<double> SentMs = new List<double>(), Obstacles = new List<double>();
        public readonly List<uint> Stamp = new List<uint>();
        public readonly List<float[]> Hips = new List<float[]>();
        public readonly List<bool[]> Put = new List<bool[]>();
        public readonly Motion[] Pawns;
        /// <summary>The host's clock over the match's (its game has been running for a while).</summary>
        public const double Ahead = 60000;
        const double StepWorkMs = 1.5;

        // The host's frames as SteamPawnRushLink.Update has them: this frame's physics steps, then the snapshot when it is due
        // (SendSchedule), stamped with the time by now; its poses are drawn between the last two steps, a step behind the frame.
        public Stream(Scenario s, int seed)
        {
            double end = s.Seconds * 1000;
            Pawns = new Motion[s.Players + s.Bots];
            for (int p = 0; p < Pawns.Length; p++) Pawns[p] = new Motion(end + 200, seed * 31 + p);
            var frames = new Frames(s.HostFps, s, seed + 17); var due = new SendSchedule(); double interval = 1.0 / s.Rate; long steps = 0;
            for (double now = 20; now < end; now += frames.Next())
            {
                long before = steps; steps = (long)(now / Motion.StepMs);
                double sent = now + (steps - before) * StepWorkMs;
                if (!due.Due((sent + Ahead) / 1000, interval)) continue;
                SentMs.Add(sent);
                Stamp.Add((uint)(sent + Ahead));
                Obstacles.Add(steps * Motion.StepMs / 1000);
                var hips = new float[3 * Pawns.Length]; var put = new bool[Pawns.Length];
                for (int p = 0; p < Pawns.Length; p++)
                {
                    Pawns[p].At(now - Motion.StepMs, out double x, out double y, out double z);
                    hips[3 * p] = (float)x; hips[3 * p + 1] = (float)y; hips[3 * p + 2] = (float)z;
                    put[p] = Pawns[p].Put(now - Motion.StepMs);
                }
                Hips.Add(hips); Put.Add(put);
            }
        }
    }

    /// <summary>A PC's frames: near its rate, a few longer.</summary>
    public sealed class Frames
    {
        readonly double ms, share, more;
        readonly Random dice;
        public Frames(double fps, Scenario s, int seed) { ms = 1000 / fps; share = s.LongShare; more = s.LongMs; dice = new Random(seed); }
        public double Next()
        {
            double bell = Math.Sqrt(-2 * Math.Log(1 - dice.NextDouble())) * Math.Cos(2 * Math.PI * dice.NextDouble());
            return ms * Math.Max(.5, 1 + .05 * bell) + (dice.NextDouble() < share ? -more * Math.Log(1 - dice.NextDouble()) : 0);
        }
    }

    /// <summary>
    /// One player's picture of a stream: SteamPawnRushLink's buffer and clock with the game's own Core classes (PlaybackDelay,
    /// RunOnPicture, JumpCut) - Playback, Bracket and Draw line by line, and RunOnDraws in front of them; hips only.
    /// </summary>
    public sealed class Picture : IRunOnLink
    {
        readonly Stream stream;
        readonly Scenario scenario;
        readonly bool big;
        readonly List<int> buffer = new List<int>();
        readonly PlaybackDelay delay = new PlaybackDelay();
        readonly RunOnPicture runOn;
        readonly float[] drawn, last;
        readonly float[][] speed;
        readonly List<double> ages = new List<double>(), delays = new List<double>();
        double playback, shown, standing, moved, sinceJump = 1e9;
        int newestSeen = -1;
        bool first = true;
        public readonly Seen Seen = new Seen();

        public Picture(Stream stream, Scenario scenario, int stage)
        {
            this.stream = stream; this.scenario = scenario;
            // RidesStops: in the matches the shared budget sends at 30 (bigMatch).
            big = SnapshotRate.Interval(scenario.Players - 1, scenario.Players + scenario.Bots) > SnapshotRate.Fast;
            runOn = new RunOnPicture(0, stage);
            drawn = new float[3 * stream.Pawns.Length]; last = new float[drawn.Length];
            speed = new float[stream.Pawns.Length][];
            for (int p = 0; p < speed.Length; p++) speed[p] = new float[4];
        }

        public void Came(int snapshot, double nowMs, double cameMs)
        {
            if (snapshot <= newestSeen) return;
            delay.RidesStops = big;
            delay.Arrived(nowMs, stream.Stamp[snapshot], newestSeen >= 0 ? snapshot - newestSeen - 1 : 0, cameMs);
            newestSeen = snapshot;
            buffer.Add(snapshot);
        }

        public void Frame(double nowMs, double deltaMs)
        {
            if (buffer.Count == 0) return;
            double newest = TimeMs(buffer.Count - 1), before = playback > 0 ? playback : newest - delay.Milliseconds;
            bool ready = false, ran = false, jumped = false;
            if (!runOn.Idle)
            {
                ready = runOn.Stage > 0 && runOn.Stopped == "";
                ran = runOn.Frame(this, ref playback, delay.Milliseconds, deltaMs, nowMs, true);
            }
            if (!ran)
            {
                double target = newest - delay.Milliseconds;
                if (playback <= 0) playback = target;
                playback = PlaybackDelay.Advance(playback, target, newest, deltaMs, out _, out jumped);
                Bracket(playback, out int from, out int to, out float t);
                for (int p = 0; p < stream.Pawns.Length; p++) Old(from, to, p, t);
            }
            while (buffer.Count > 2 && ((TimeMs(1) < playback && !(ready && RunOnPicture.Keeps(newest, TimeMs(1)))) || buffer.Count > 32)) buffer.RemoveAt(0);
            Note(nowMs, deltaMs, playback - before, jumped);
        }

        void Bracket(double time, out int from, out int to, out float t)
        {
            from = to = 0;
            for (int i = 0; i < buffer.Count; i++) { to = i; if (TimeMs(i) >= time) break; from = i; }
            t = (float)Math.Max(0, Math.Min(1, (time - TimeMs(from)) / Math.Max(1, TimeMs(to) - TimeMs(from))));
        }

        void Old(int from, int to, int p, float t)
        {
            float[] a = stream.Hips[buffer[from]], b = stream.Hips[buffer[to]]; int k = 3 * p;
            double dx = a[k] - (double)b[k], dy = a[k + 1] - (double)b[k + 1], dz = a[k + 2] - (double)b[k + 2];
            if (JumpCut.Cuts(Snap(from, p), Snap(to, p), Math.Sqrt(dx * dx + dy * dy + dz * dz), TimeMs(to) - TimeMs(from))) t = 1;
            for (int i = k; i < k + 3; i++) drawn[i] = a[i] + (b[i] - a[i]) * t;
        }

        // What is counted: from WarmSeconds on, as the study counts it (5.4).
        void Note(double nowMs, double deltaMs, double movedMs, bool jumped)
        {
            bool counts = nowMs >= scenario.WarmSeconds * 1000;
            // MatchLineLog.Picture's rule: a stop is a run of frames in each of which the picture went less than half the frame on.
            if (movedMs < .5 * deltaMs) { standing += deltaMs; moved += movedMs; }
            else
            {
                double stood = standing - moved;
                if (counts && stood > 20) Seen.Stops20++;
                if (counts && stood > 50) Seen.Stops50++;
                if (counts && stood > 100) Seen.Stops100++;
                standing = moved = 0;
            }
            sinceJump += deltaMs;
            if (jumped) { if (counts && sinceJump > 500) Seen.Jumps++; sinceJump = 0; }
            // A kick: a pawn on the screen changes its speed by over 2 m/s from one frame to the next, and nothing happened to it then:
            // it is the picture's own.
            double at = playback - Stream.Ahead - 1.5 * Motion.StepMs;
            for (int p = 0; p < speed.Length; p++)
            {
                int k = 3 * p; float[] v = speed[p]; double seconds = Math.Max(1, deltaMs) / 1000;
                float x = (float)((drawn[k] - last[k]) / seconds), y = (float)((drawn[k + 1] - last[k + 1]) / seconds), z = (float)((drawn[k + 2] - last[k + 2]) / seconds);
                double step = Math.Sqrt(x * (double)x + y * (double)y + z * (double)z) * seconds, change = Math.Sqrt((x - v[0]) * (double)(x - v[0]) + (y - v[1]) * (double)(y - v[1]) + (z - v[2]) * (double)(z - v[2]));
                bool put = step > 3;
                if (counts && !first && !put && v[3] == 0 && change > 2 && stream.Pawns[p].CalmAt(at)) Seen.Kicks++;
                v[0] = x; v[1] = y; v[2] = z; v[3] = put ? 1 : 0;
            }
            Array.Copy(drawn, last, drawn.Length);
            first = false;
            if (!counts) { runOn.Count = default; return; }
            Seen.Minutes += deltaMs / 60000;
            Seen.PawnMinutes += deltaMs / 60000 * speed.Length;
            ages.Add(nowMs + Stream.Ahead - playback);
            delays.Add(delay.Milliseconds);
        }

        public Seen Done()
        {
            ages.Sort(); delays.Sort();
            Seen.Age = ages[ages.Count / 2]; Seen.Delay = delays[delays.Count / 2];
            Seen.RunOn = runOn.Count;
            return Seen;
        }

        public string Stopped => runOn.Stopped;

        // IRunOnLink, as SteamPawnRushLink.RunOnSide.
        public int Snapshots => buffer.Count;
        public double TimeMs(int s) => stream.Stamp[buffer[s]];
        public double ObstacleTime(int s) => stream.Obstacles[buffer[s]];
        public int Pawns(int s) => stream.Pawns.Length;
        public ulong Id(int s, int p) => (ulong)p + 1;
        public bool Snap(int s, int p) => stream.Put[buffer[s]][p];
        public void Read(int s, int p, float[] pose) => Array.Copy(stream.Hips[buffer[s]], 3 * p, pose, 0, 3);
        // The course is flat.
        public float Standing(ulong id, float x, float y, float z, float down) => y - down < Motion.Stand ? (float)Motion.Stand : float.NaN;
        public void Obstacles(double time, double rate) { }
        public void Draw(int from, int to, int p, float t, float[] pose) => Array.Copy(pose, 0, drawn, 3 * p, 3);
    }

    /// <summary>One match, seen by every player but the host in both ways at once: the same snapshots at the same frames.</summary>
    public static class Match
    {
        /// <summary>The sums over the players: [0] as before, [1] with <see cref="Scenario.Stage"/>.</summary>
        public static Seen[] Run(Scenario s, int seed)
        {
            var stream = new Stream(s, seed);
            var sums = new[] { new Seen(), new Seen() };
            int count = stream.Stamp.Count;
            // The host's own line holds all its snapshots up together.
            var up = new Leg(s.HostGrade, seed + 101); var left = new double[count];
            for (int i = 0; i < count; i++) { double late = up.Late(stream.SentMs[i]); left[i] = late < 0 ? double.NaN : stream.SentMs[i] + late; }
            Keep(left);
            for (int c = 0; c < s.Players - 1; c++)
            {
                var between = new Between(s.RoundTripMs, s.LostBetween, seed + 211 + c); var down = new Leg(s.Grades[c % s.Grades.Length], seed + 307 + 13 * c); var came = new double[count];
                for (int i = 0; i < count; i++)
                {
                    came[i] = double.NaN;
                    if (double.IsNaN(left[i])) continue;
                    double way = between.Takes(left[i]);
                    if (way < 0) continue;
                    double late = down.Late(left[i] + way);
                    if (late >= 0) came[i] = left[i] + way + late;
                }
                Keep(came);
                if (s.Fake.Active)
                {
                    var fake = new FakeWay<int>(seed + 401 + c) { Profile = s.Fake };
                    for (int i = 0; i < count; i++) if (!double.IsNaN(came[i]) && !fake.Push(i, came[i] / 1000, false)) came[i] = double.NaN;
                    while (fake.Take(double.PositiveInfinity, out int i, out double due)) came[i] = 1000 * due;
                }
                var pictures = new[] { new Picture(stream, s, 0), new Picture(stream, s, s.Stage) };
                var frames = new Frames(s.Fps, s, seed + 503 + 7 * c); double delta = 1000 / s.Fps; int next = 0;
                for (double now = 25 + 1.3 * c; now < s.Seconds * 1000; )
                {
                    while (next < count && (double.IsNaN(came[next]) || came[next] <= now))
                    {
                        if (!double.IsNaN(came[next])) foreach (var p in pictures) p.Came(next, now, came[next]);
                        next++;
                    }
                    foreach (var p in pictures) p.Frame(now, delta);
                    delta = frames.Next();
                    now += delta;
                }
                for (int k = 0; k < 2; k++) sums[k].Add(pictures[k].Done());
            }
            foreach (var sum in sums) { sum.Age /= s.Players - 1; sum.Delay /= s.Players - 1; }
            return sums;
        }

        // Packets keep their order (5.3): one is there no sooner than the one before it.
        static void Keep(double[] at)
        {
            double last = double.NegativeInfinity;
            for (int i = 0; i < at.Length; i++) if (!double.IsNaN(at[i])) at[i] = last = Math.Max(last, at[i]);
        }
    }
}
