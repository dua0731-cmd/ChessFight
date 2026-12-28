using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChessFight.Network
{
    /// <summary>
    /// R1228 (GLOBAL_LATENCY_STUDY 7.2, 8.2; the user 12-28: "폰 러쉬에 1단계만 넣고 멈춰"): when the next snapshot is late, a client's
    /// picture goes on for a moment instead of standing still. The switch: 0 as before - nothing of it runs - and 1, the study's
    /// first stage: the playback delay stays what it was, and the picture may go on past the newest snapshot. The second and the
    /// third (a shorter delay on top) are not here; the user says when. It is this PC's drawing alone - no packet, no judgement
    /// and nobody else's screen - so each PC of a match may have its own.
    /// </summary>
    public static class RunOnSwitch
    {
        /// <summary>What a released build draws with: as before, until the user has seen it on two PCs and says so.</summary>
        public const int Shipped = 0;
        /// <summary>And a development build, for that test.</summary>
        public const int Development = 1;
        public const int Most = 1;
        /// <summary>"-runOn=0" or "-runOn=1" when the game is started, in any build.</summary>
        public const string Argument = "-runOn=";

        public static int Stage(string[] args, bool development)
        {
            int stage = development ? Development : Shipped;
            if (args != null)
                foreach (string arg in args)
                    if (arg != null && arg.StartsWith(Argument, StringComparison.Ordinal)
                        && int.TryParse(arg.Substring(Argument.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int asked))
                        stage = Math.Min(Most, asked);
            return stage;
        }
    }

    /// <summary>What <see cref="RunOnPicture"/> draws from and on: a link's buffered snapshots, oldest first, and its pawns.</summary>
    public interface IRunOnLink
    {
        int Snapshots { get; }
        double TimeMs(int snapshot);
        double ObstacleTime(int snapshot);
        int Pawns(int snapshot);
        ulong Id(int snapshot, int pawn);
        /// <summary>It was put somewhere else at once, not long before (<see cref="JumpCut"/>).</summary>
        bool Snap(int snapshot, int pawn);
        /// <summary>Its pose: the hips' place (x y z), then each body's turn (x y z w).</summary>
        void Read(int snapshot, int pawn, float[] pose);
        /// <summary>How high that pawn's hips stand on the floor under (x, y, z), looked for from there down to where it would stand
        /// <paramref name="down"/> lower; NaN when there is none.</summary>
        float Standing(ulong id, float x, float y, float z, float down);
        /// <summary>The host's obstacle time this frame shows and the rate it goes at, before its pawns are drawn.</summary>
        void Obstacles(double time, double rate);
        /// <summary>Draws it in <paramref name="pose"/>; the rest of it (its state, its gauges) as between the two snapshots.</summary>
        void Draw(int from, int to, int pawn, float t, float[] pose);
    }

    /// <summary>R1228: what running on came to in a match, for its line in Player.log (MatchLineLog) and the metrics box.</summary>
    public struct RunOnCount
    {
        /// <summary>The time it was on, that time summed over the pawns, and the parts of it drawn so far past the newest snapshot.</summary>
        public double Ms, PawnMs, Over10Ms, Over20Ms, Over33Ms;
        /// <summary>Times a pawn turned out to be this far (cm) from where it had been run on to.</summary>
        public int Mends5, Mends10, Mends25;
        /// <summary>Times it switched itself off.</summary>
        public int Stops;

        public void Mend(double metres)
        {
            if (metres > 0.05) Mends5++;
            if (metres > 0.10) Mends10++;
            if (metres > 0.25) Mends25++;
        }

        /// <summary>That many a minute for one pawn (the study's 8.9 asks for under 0.1 over 25 cm).</summary>
        public double PerPawnMinute(int mends) => PawnMs > 0 ? mends * 60000.0 / PawnMs : 0;

        /// <summary>For the match's line and the metrics box.</summary>
        public override string ToString() =>
            $"10 ms 넘게 {S(Over10Ms)}초, 20 ms {S(Over20Ms)}초, 33 ms {S(Over33Ms)}초 · 고침 5 cm 넘게 {Mends5}번, 10 cm {Mends10}번, 25 cm {Mends25}번"
            + $" (말 하나에 분당 {PerPawnMinute(Mends25).ToString("0.00", CultureInfo.InvariantCulture)}번) · 스스로 끔 {Stops}번";

        static string S(double ms) => (ms / 1000).ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// R1228: a client's picture that goes on past the newest snapshot (the study's 8.2). It draws only the frames where that
    /// happens and the tenth of a second after them; every other frame is the link's own old drawing, to the bit - and so is
    /// everything while it is off. In a frame of its own:
    /// <list type="bullet">
    /// <item>the clock is the old one (<see cref="PlaybackDelay.Advance"/>), let go on <see cref="ReachMs"/> past the newest
    /// snapshot, and the obstacles' time goes on by as much. It never steps back under one host;</item>
    /// <item>every pawn alike - held, down or flying - goes on straight at its average speed of the last <see cref="SpeedMs"/>,
    /// its limbs as they were, never down through a floor. One that was put somewhere else at once in that time, or has only
    /// just come, stands;</item>
    /// <item>when the next snapshot comes, the way from the pose really drawn to what it says of that moment is mixed away over a
    /// tenth of a second (<see cref="FadeMs"/>);</item>
    /// <item>once nothing has come for <see cref="SilentMs"/> (the host is gone), the pawns go back to where they were last seen,
    /// over <see cref="BackMs"/>; the clock stays where it is.</item>
    /// </list>
    /// It switches itself off for the rest of the match (<see cref="Stop"/>) when mends are too long too often, a number is none,
    /// or its link says that it threw. Switched off while ahead, the clock stands until the snapshots have caught up.
    /// Numbers only (no Unity), so that the tests and Tools/NetSim run what the game does; nothing is allocated while it runs.
    /// </summary>
    public sealed class RunOnPicture
    {
        /// <summary>How far past the newest snapshot the picture goes (ms); there it stands, as it did at the snapshot before.</summary>
        public const double ReachMs = 80;
        /// <summary>The stretch before the newest snapshot a pawn's speed is taken over (ms), and so what a link keeps of them
        /// (<see cref="Keeps"/>).</summary>
        public const double SpeedMs = 50;
        /// <summary>A mend fades to 1/e of itself in this long (ms), and is done with under <see cref="LeastShare"/>.</summary>
        public const double FadeMs = 40, LeastShare = 0.005;
        /// <summary>No snapshot for so long (ms), and how long the pawns take back to the newest one's places then.</summary>
        public const double SilentMs = 250, BackMs = 200;
        /// <summary>A mend longer than this (m) is no guess gone a little wrong: the pawn is put there at once, and snapshots with
        /// such a one <see cref="WildTimes"/> times within <see cref="WildMs"/> switch it off.</summary>
        public const double WildMetres = 1, WildMs = 10000;
        public const int WildTimes = 3;
        const float Beyond = 100000f;   // no place and no turn is a number past it

        sealed class Body
        {
            /// <summary>As it was last drawn past the newest snapshot, and in which frame.</summary>
            public readonly float[] Drawn;
            public int DrawnIn = -1;
            /// <summary>The way from the snapshots' pose to the one drawn when the mend began: metres, then turns.</summary>
            public readonly float[] Mend;
            public bool Mending;
            /// <summary>What was added of it in the last frame drawn here (m), and whether that frame's snapshot had the pawn put
            /// somewhere else (<see cref="IRunOnLink.Snap"/>).</summary>
            public double AddedX, AddedY, AddedZ;
            public bool Snap;

            public Body(int length) { Drawn = new float[length]; Mend = new float[length]; }
        }

        readonly Dictionary<ulong, Body> bodies = new Dictionary<ulong, Body>();
        readonly float[] pose, other;
        readonly double[] wildAt = new double[WildTimes];
        int frame, wilds;
        double seen = double.NaN, seenAtMs, share;
        bool ahead, carried;

        /// <summary><paramref name="parts"/>: the bodies of a pawn whose turns a pose holds.</summary>
        public RunOnPicture(int parts, int stage)
        {
            pose = new float[3 + 4 * parts];
            other = new float[pose.Length];
            Stage = stage;
        }

        /// <summary><see cref="RunOnSwitch"/>'s.</summary>
        public int Stage { get; private set; }
        /// <summary>Why it switched itself off for the rest of this match; "" while it has not.</summary>
        public string Stopped { get; private set; } = "";
        public RunOnCount Count;

        /// <summary>Of the last frame it drew: how far past the newest snapshot that was, and how far the clock went in it (ms).</summary>
        public double OverMs { get; private set; }
        public double MovedMs { get; private set; }
        /// <summary>Switched off, and nothing of it left on the screen: its link need not ask.</summary>
        public bool Idle => (Stage == 0 || Stopped != "") && !ahead;

        /// <summary>Whether a link has to keep its oldest snapshot, though the picture is past the second one: while the second is
        /// not <see cref="SpeedMs"/> before the newest, the oldest is what a pawn's speed is taken from.</summary>
        public static bool Keeps(double newestMs, double secondMs) => newestMs - secondMs < SpeedMs;

        /// <summary>By hand (a development build's key): switched on again, it also forgets that it had stopped itself.</summary>
        public void Switch(int stage)
        {
            Stage = Math.Max(0, Math.Min(RunOnSwitch.Most, stage));
            Stopped = "";
            wilds = 0;
        }

        /// <summary>Something went wrong with it: the old way for the rest of the match, from the next frame on (once the snapshots
        /// have caught up with the clock; said again, at once).</summary>
        public void Stop(string why)
        {
            if (Stopped != "") { ahead = false; return; }
            Stopped = string.IsNullOrEmpty(why) ? "?" : why;
            Count.Stops++;
            share = 0;
            carried = false;
            ahead = true;   // (the next frame looks where the clock is)
        }

        /// <summary>Another PC runs the physics from now on. One that still draws somebody else's snapshots starts the new ones
        /// from the poses it had run on to, mended like any other: they are up to <see cref="ReachMs"/> past the last snapshot the
        /// new host goes on from, and every pawn stepped back.</summary>
        public void NewHost(bool draws)
        {
            carried = draws && (carried || ahead);
            ahead = false;
            share = 0;
            seen = double.NaN;
            OverMs = 0;
            wilds = 0;
        }

        /// <summary>That pawn has left.</summary>
        public void Forget(ulong id) => bodies.Remove(id);

        /// <summary>One frame of <paramref name="frameMs"/>, at <paramref name="nowMs"/> on this PC's clock. The time shown goes on
        /// (<paramref name="playback"/>, the host's ms; 0 for a stream not drawn yet) and the pawns are drawn; or false: nothing
        /// here to do, and nothing touched - the link draws this frame as it always did. <paramref name="wanted"/>: the race is
        /// on, this PC plays in it and draws somebody else's snapshots (there is at least one).</summary>
        public bool Frame(IRunOnLink link, ref double playback, double delayMs, double frameMs, double nowMs, bool wanted)
        {
            frame++;
            bool on = wanted && Stage > 0 && Stopped == "";
            int last = link.Snapshots - 1;
            double newest = link.TimeMs(last);
            bool came = newest != seen;
            if (came) { seen = newest; seenAtMs = nowMs; }
            if (on)
            {
                Count.Ms += frameMs;
                Count.PawnMs += frameMs * link.Pawns(last);
            }
            else if (!ahead) return Leave();

            double target = newest - delayMs, before = playback > 0 ? playback : target, next = before, rate = 1;
            bool jumped = false;
            if (on) next = PlaybackDelay.Advance(before, target, newest + ReachMs, frameMs, out rate, out jumped);
            else if (before <= newest) return Leave();   // the snapshots have caught up
            if (jumped) return Leave();   // far behind: everything is somewhere else at once, as before
            bool mends = on && (carried || (came && ahead));
            if (!mends && share <= 0 && next <= newest) return Leave();

            playback = next;
            MovedMs = next - before;
            OverMs = Math.Max(0, next - newest);
            if (on && OverMs > 10) Count.Over10Ms += frameMs;
            if (on && OverMs > 20) Count.Over20Ms += frameMs;
            if (on && OverMs > 33) Count.Over33Ms += frameMs;
            double back = Math.Max(0, Math.Min(1, (nowMs - seenAtMs - SilentMs) / BackMs));
            double goneOnMs = on ? OverMs * (1 - back) : 0;
            // A mend begins at the moment the last frame showed, so this frame has gone a frame of its way already - but after a
            // change of host, whose clock is another: there this frame is the moment itself.
            share = !on ? 0 : carried ? 1 : (mends ? 1 : share) * Math.Exp(-frameMs / FadeMs);
            if (share < LeastShare) share = 0;

            Bracket(link, next, out int from, out int to, out float t);
            link.Obstacles(HostObstacleClock.Interpolate(link.ObstacleTime(from), link.ObstacleTime(to), t) + OverMs / 1000, rate);
            bool wild = false;
            int pawns = link.Pawns(to);
            for (int i = 0; i < pawns; i++)
            {
                ulong id = link.Id(to, i);
                if (!bodies.TryGetValue(id, out var b)) bodies[id] = b = new Body(pose.Length);
                if (mends) wild |= StartMend(link, id, b, carried ? next : before);
                bool snap = link.Snap(to, i);
                bool cut = Model(link, from, to, i, t, goneOnMs);
                if (cut || (snap && !b.Snap) || share <= 0) b.Mending = false;
                b.Snap = snap;
                b.AddedX = b.AddedY = b.AddedZ = 0;
                if (b.Mending) Add(b);
                if (!AllNumbers(pose))
                {
                    Stop("숫자가 아닌 값");
                    link.Read(to, i, pose);
                }
                if (OverMs > 0)
                {
                    Array.Copy(pose, b.Drawn, pose.Length);
                    b.DrawnIn = frame;
                }
                link.Draw(cut ? to : from, to, i, t, pose);
            }
            carried = false;
            ahead = OverMs > 0 || Stopped != "";
            if (wild && TooWild(nowMs)) Stop($"{WildMetres:0} m 넘는 고침이 {WildMs / 1000:0}초에 {WildTimes}번");
            return true;
        }

        bool Leave()
        {
            ahead = carried = false;
            share = 0;
            OverMs = 0;
            return false;
        }

        bool TooWild(double nowMs)
        {
            wildAt[wilds++ % WildTimes] = nowMs;
            return wilds >= WildTimes && nowMs - wildAt[wilds % WildTimes] <= WildMs;
        }

        // The pose drawn in the last frame against what the snapshots now say of that moment. True: too far apart to be a guess of
        // a few hundredths of a second gone wrong.
        bool StartMend(IRunOnLink link, ulong id, Body b, double at)
        {
            b.Mending = false;
            if (b.DrawnIn != frame - 1) return false;   // a pawn that was not there
            Bracket(link, at, out int from, out int to, out float t);
            int i = Find(link, to, id);
            if (i < 0) return false;
            bool cut = Model(link, from, to, i, t, Math.Max(0, at - link.TimeMs(link.Snapshots - 1)));
            if (cut || (link.Snap(to, i) && !b.Snap)) return false;   // put somewhere else in between
            double x = b.Drawn[0] - pose[0], y = b.Drawn[1] - pose[1], z = b.Drawn[2] - pose[2];
            if (!carried) Count.Mend(Length(x - b.AddedX, y - b.AddedY, z - b.AddedZ));   // (what is left of an older mend is no news)
            if (Length(x, y, z) > WildMetres) return !carried;
            b.Mend[0] = (float)x;
            b.Mend[1] = (float)y;
            b.Mend[2] = (float)z;
            for (int k = 3; k < pose.Length; k += 4) (Turn.At(b.Drawn, k) * Turn.At(pose, k).Back).To(b.Mend, k);
            b.Mending = true;
            return false;
        }

        // The mend's share of this frame, onto the pose.
        void Add(Body b)
        {
            b.AddedX = b.Mend[0] * share;
            b.AddedY = b.Mend[1] * share;
            b.AddedZ = b.Mend[2] * share;
            pose[0] += (float)b.AddedX;
            pose[1] += (float)b.AddedY;
            pose[2] += (float)b.AddedZ;
            for (int k = 3; k < pose.Length; k += 4) (Turn.None.Towards(Turn.At(b.Mend, k), share) * Turn.At(pose, k)).To(pose, k);
        }

        // Where the snapshots have that pawn: between the two, or gone on for `goneOnMs` from the newest. True when it was put there
        // at once in between, so that only the later one's pose counts (as the link draws it: JumpCut).
        bool Model(IRunOnLink link, int from, int to, int pawn, float t, double goneOnMs)
        {
            link.Read(to, pawn, pose);
            if (from == to)
            {
                if (goneOnMs > 0) GoOn(link, to, pawn, goneOnMs / 1000);
                return false;
            }
            int earlier = Find(link, from, link.Id(to, pawn));
            if (earlier < 0) return false;
            link.Read(from, earlier, other);
            double metres = Length(pose[0] - other[0], pose[1] - other[1], pose[2] - other[2]);
            if (JumpCut.Cuts(link.Snap(from, earlier), link.Snap(to, pawn), metres, link.TimeMs(to) - link.TimeMs(from))) return true;
            for (int k = 0; k < 3; k++) pose[k] = other[k] + (pose[k] - other[k]) * t;
            for (int k = 3; k < pose.Length; k += 4) Turn.At(other, k).Towards(Turn.At(pose, k), t).To(pose, k);
            return false;
        }

        // The pose, the newest snapshot's, on for so long at the pawn's average speed of the last SpeedMs.
        void GoOn(IRunOnLink link, int last, int pawn, double seconds)
        {
            ulong id = link.Id(last, pawn);
            double newest = link.TimeMs(last), at = newest;
            float x = pose[0], y = pose[1], z = pose[2];
            bool snap = link.Snap(last, pawn);
            for (int s = last - 1; s >= 0 && newest - at < SpeedMs; s--)
            {
                int i = Find(link, s, id);
                if (i < 0) return;   // it has only just come
                link.Read(s, i, other);
                double metres = Length(x - other[0], y - other[1], z - other[2]), ms = at - link.TimeMs(s);
                // Put somewhere else at once: told (its flag), or as no pawn goes by itself.
                if (JumpCut.Cuts(link.Snap(s, i), snap, metres, ms) || JumpCut.Cuts(true, true, metres, ms)) return;
                x = other[0];
                y = other[1];
                z = other[2];
                snap = link.Snap(s, i);
                at = link.TimeMs(s);
            }
            if (at >= newest) return;
            double way = seconds * 1000 / (newest - at), top = pose[1], down = (y - pose[1]) * way;
            pose[0] += (float)((pose[0] - x) * way);
            pose[2] += (float)((pose[2] - z) * way);
            pose[1] = (float)(top - down);
            if (down <= 0) return;
            // Never through the floor: no lower than it stands there, or than it was (one lying has its hips lower than that).
            float stands = link.Standing(id, pose[0], (float)top, pose[2], (float)down);
            if (!float.IsNaN(stands)) pose[1] = (float)Math.Max(top - down, Math.Min(top, stands));
        }

        // The two snapshots around a time and how far between them it is (as the link's own Bracket); the newest twice past it.
        static void Bracket(IRunOnLink link, double time, out int from, out int to, out float t)
        {
            from = to = 0;
            for (int i = 0; i < link.Snapshots; i++)
            {
                to = i;
                if (link.TimeMs(i) >= time) break;
                from = i;
            }
            t = (float)Math.Max(0, Math.Min(1, (time - link.TimeMs(from)) / Math.Max(1, link.TimeMs(to) - link.TimeMs(from))));
        }

        static int Find(IRunOnLink link, int snapshot, ulong id)
        {
            for (int i = 0; i < link.Pawns(snapshot); i++) if (link.Id(snapshot, i) == id) return i;
            return -1;
        }

        static double Length(double x, double y, double z) => Math.Sqrt(x * x + y * y + z * z);

        static bool AllNumbers(float[] pose)
        {
            foreach (float v in pose) if (!(v > -Beyond && v < Beyond)) return false;
            return true;
        }

        /// <summary>A body's turn (a unit quaternion, put together as Unity's).</summary>
        readonly struct Turn
        {
            public static readonly Turn None = new Turn(0, 0, 0, 1);
            readonly double x, y, z, w;
            Turn(double x, double y, double z, double w) { this.x = x; this.y = y; this.z = z; this.w = w; }

            public static Turn At(float[] pose, int k) => new Turn(pose[k], pose[k + 1], pose[k + 2], pose[k + 3]);
            public Turn Back => new Turn(-x, -y, -z, w);

            /// <summary><paramref name="b"/>, then <paramref name="a"/>.</summary>
            public static Turn operator *(Turn a, Turn b) => new Turn(
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
                a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

            /// <summary>So much of the way to <paramref name="b"/>, the short way round.</summary>
            public Turn Towards(Turn b, double t)
            {
                double dot = x * b.x + y * b.y + z * b.z + w * b.w, mine = 1 - t, its = dot < 0 ? -t : t;
                double angle = Math.Acos(Math.Min(1, Math.Abs(dot)));
                if (angle > 0.01)
                {
                    double sine = Math.Sin(angle);
                    mine = Math.Sin(mine * angle) / sine;
                    its = Math.Sin(its * angle) / sine;
                }
                return new Turn(x * mine + b.x * its, y * mine + b.y * its, z * mine + b.z * its, w * mine + b.w * its);
            }

            public void To(float[] pose, int k)
            {
                double length = Math.Sqrt(x * x + y * y + z * z + w * w);
                pose[k] = (float)(x / length);
                pose[k + 1] = (float)(y / length);
                pose[k + 2] = (float)(z / length);
                pose[k + 3] = (float)(w / length);
            }
        }
    }
}
