using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // 12-27 (R1194): -onlineFar, the same comparison over a far line. What a match of five a side and up sends (30 snapshots and 30
    // course states a second) comes a tenth of a second later and now and then as much again, one in twenty never; and every 7.3 s
    // nothing comes for half a second - in turn lost for good and brought all at once afterwards. The client plays it as the game's
    // does (Core's PlaybackDelay): it waits as long as the jitter asks, stands still when it has run out, jumps when it is far behind.
    // While no word of the course has come, and for Settle s after, what the host decides cannot be the same here: how far off it
    // was is told, and held against nothing; so it is till the next word where a single one was lost (Missed). At all other times the limits are those
    // of the good line, but for the first moment of what the host sets off at once (Passing). A sound may be left out where the clock jumped; one that sounds more often than on the host is wrong.
    // The host leaves as a lost one does: no word for Quits or Lost s (SteamSession.MigrateAfterSilence), and the new one goes on at
    // the course's time by then with the clock told to have jumped (SteamPawnRushLink.SyncObstacleClock), not at the time last drawn.
    public static partial class SectionOnlineCheck
    {
        static bool OverFar => Has("-onlineFar");
        // 12-28 (R1228): -onlineRunOn beside it, the client's picture goes on past its newest snapshot when the next is late (FarPlay).
        static bool RunsOn => Has("-onlineRunOn");

        // A kick (32 degrees in 0.16 s) or a flag that runs up (10 m/s) is heard of with the next word: 30 a second here, not 60, and
        // one in twenty is lost. So over a far line its first moment is drawn up to .07 s behind the host's, and a kick is eased in
        // from there (BuckingKnights.BuckIn). That passes by itself: told, but no difference while it is gone within a tenth of a
        // second (as Looks.Blink) and never more than `most`. What stays off is one, here as on a good line.
        static bool Passing(int frames, float worst, float most) => frames <= 6 && worst < most;

        static float TurnMay(Plan plan, Component mover) => plan.turnMay != null ? plan.turnMay(mover) : 4f;

        // Which of the host's frames come, and when (s after its first).
        sealed class FarLine
        {
            public const double Settle = .3, Quits = .3, Gone = 4.1;
            // (Every: no device's own period. At 8 s every stall fell on the forge chimneys' gust.)
            const double Way = .1, Every = 7.3, Stall = .5, Loss = .05, Usual = .012, Late = .06, Lates = .03;
            readonly Dictionary<int, double> shots, words;

            public FarLine(int frames)
            {
                var random = new System.Random(1194);
                shots = Arrive(frames, random);
                words = Arrive(frames, random);
            }

            static Dictionary<int, double> Arrive(int frames, System.Random random)
            {
                var came = new List<(int frame, double at)>();
                for (int i = 0; i < frames; i += 2)
                {
                    double sent = i / 60.0, at = sent + Way - Usual * Math.Log(1.0 - random.NextDouble());
                    if (random.NextDouble() < Lates) at += Late;
                    if (random.NextDouble() < Loss && i > 2) continue;
                    int round = (int)(sent / Every);
                    if (round > 0 && sent - round * Every < Stall)
                    {
                        if (round % 2 == 1) continue;
                        at = Math.Max(at, round * Every + Stall + Way);
                    }
                    came.Add((i, at));
                }
                // (one that comes after a newer one is turned away: RagdollNetProtocol.Newer)
                double soonest = double.MaxValue;
                var kept = new Dictionary<int, double>();
                for (int k = came.Count - 1; k >= 0; k--)
                {
                    if (came[k].at > soonest) continue;
                    soonest = came[k].at;
                    kept[came[k].frame] = came[k].at;
                }
                return kept;
            }

            public bool Shot(int frame) => shots.ContainsKey(frame);
            public bool Word(int frame) => words.ContainsKey(frame);
            public (int frame, double at)[] Shots => shots.OrderBy(s => s.Key).Select(s => (s.Key, s.Value)).ToArray();
            public double[] Words => words.OrderBy(s => s.Key).Select(s => s.Value).ToArray();
        }

        // The client's end of it: one Step a drawn frame, as SteamPawnRushLink.Playback - and with -onlineRunOn as its RunOnDraws in
        // front of that. This looks at the machines and the sounds, whose clock goes on: so RunOnPicture is shown no pawn (they stand
        // at the newest snapshot meanwhile and are not compared; how they go on is numbers, and Core's tests have them).
        sealed class FarPlay : IRunOnLink
        {
            const double Since = 100000;                          // (the host's ms at its first frame: 0 is "nothing yet" to the game)
            readonly PlaybackDelay delay = new PlaybackDelay();
            readonly (int frame, double at)[] shots;
            readonly double[] words, stamps;
            readonly double quiet;
            readonly RunOnPicture runOn = RunsOn ? new RunOnPicture(0, 1) : null;
            double playback, hushedTill;
            int got, frames, stood, jumps, hushed, ranOn;
            bool stands;
            double longest;

            public int From { get; private set; }
            public double Play { get; private set; }
            public double Rate { get; private set; } = 1.0;
            public double Local { get; private set; }

            // `until`: the last obstacle time the host sent anything at; `silence`: how long after its last snapshot this goes on.
            public FarPlay(FarLine line, double[] stamps, double first, double until, double silence)
            {
                shots = line.Shots; words = line.Words;
                this.stamps = stamps;
                quiet = silence;
                int start = Array.FindIndex(stamps, s => s >= first);
                while (count < shots.Length && stamps[count] <= until) count++;
                got = start;
                while (got < start + 2) Take();
                Local = shots[start + 1].at;
                From = start;
            }
            readonly int count;

            double Ms(int k) => Since + shots[k].frame * 1000 / 60;

            void Take()
            {
                int lost = got > 0 ? (shots[got].frame - shots[got - 1].frame) / 2 - 1 : 0;
                delay.Arrived(shots[got].at * 1000.0, (uint)Ms(got), lost, shots[got].at * 1000.0);
                got++;
            }

            public bool Step()
            {
                Local += 1.0 / 60.0;
                frames++;
                while (got < count && shots[got].at <= Local) Take();
                if (got >= count && Local > shots[count - 1].at + quiet) return false;
                double newest = Ms(got - 1), target = newest - delay.Milliseconds, was = playback;
                bool ran = runOn != null && runOn.Frame(this, ref playback, delay.Milliseconds, 1000.0 / 60.0, Local * 1000.0, true), jumped = false;
                if (!ran)
                {
                    if (playback <= 0.0) playback = target;
                    playback = PlaybackDelay.Advance(playback, target, newest, 1000.0 / 60.0, out double rate, out jumped);
                    Rate = rate;
                }
                PastNewest = ran && playback > newest;
                if (PastNewest) ranOn++;
                if (jumped) { jumps++; hushedTill = Local + FarLine.Settle; }
                stands = was > 0.0 && playback - was < 1.0;
                if (stands) stood++;
                longest = Math.Max(longest, delay.Milliseconds);
                while (From < got - 2 && Ms(From + 1) < playback) From++;
                if (!ran) Play = HostObstacleClock.Interpolate(stamps[From], stamps[From + 1], (playback - Ms(From)) / Math.Max(1.0, Ms(From + 1) - Ms(From)));
                return true;
            }

            /// <summary>This frame is drawn past the newest snapshot (-onlineRunOn).</summary>
            public bool PastNewest { get; private set; }

            int IRunOnLink.Snapshots => got - From;
            double IRunOnLink.TimeMs(int snapshot) => Ms(From + snapshot);
            double IRunOnLink.ObstacleTime(int snapshot) => stamps[From + snapshot];
            int IRunOnLink.Pawns(int snapshot) => 0;
            ulong IRunOnLink.Id(int snapshot, int pawn) => 0;
            bool IRunOnLink.Snap(int snapshot, int pawn) => false;
            void IRunOnLink.Read(int snapshot, int pawn, float[] pose) { }
            float IRunOnLink.Standing(ulong id, float x, float y, float z, float down) => float.NaN;
            void IRunOnLink.Obstacles(double time, double rate) { Play = time; Rate = rate; }
            void IRunOnLink.Draw(int from, int to, int pawn, float t, float[] pose) { }

            public bool Came(int word) => words[word] <= Local;

            // A word of the course that should be here by now is not: 30 a second, and what the host has begun since is not known.
            public bool Missed(double lastWord) => Play - lastWord > .04;

            // No word of the course for a tenth of a second, or none of anything (the clock stands), or not long since there is again.
            public bool Hushed(double lastWord)
            {
                if (Play - lastWord > .1 || stands) hushedTill = Local + FarLine.Settle;
                bool now = Local < hushedTill;
                if (now) hushed++;
                return now;
            }

            public string Said() => "drawn up to " + F(longest) + " ms behind the newest snapshot; stood still " + F(stood / 60f) + " s, jumped " + jumps + " times; " + F(hushed / 60f)
                + " s of " + F(frames / 60f) + " with no word of the course, or just after"
                + (runOn == null ? "" : "; ran on past the newest snapshot for " + F(ranOn / 60f) + " s" + (runOn.Stopped != "" ? ", then switched itself off: " + runOn.Stopped : ""));
        }

        // Where the host's course clock is when a new host takes over from a lost one (NaN: goes on at the time last drawn).
        static double farClock = double.NaN;

        // Over a far line a sound may be left out where the clock jumped, and come late by as much; it may not come again and again.
        static void FarSounds(Plan plan, Hearing host, Hearing client)
        {
            string Named(string n) { n = plan.soundName != null ? plan.soundName(n) : n; return n == null ? null : TakeOff(n); }
            var a = host.noises.Where(n => Named(n.name) != null).GroupBy(n => Named(n.name)).ToDictionary(g => g.Key, g => g.Count());
            var b = client.noises.Where(n => Named(n.name) != null).GroupBy(n => Named(n.name)).ToDictionary(g => g.Key, g => g.Count());
            var said = new List<string>(); var often = new List<string>();
            foreach (var name in a.Keys.Union(b.Keys).OrderBy(n => n))
            {
                a.TryGetValue(name, out int h); b.TryGetValue(name, out int c);
                bool own = plan.soundOwn != null && plan.soundOwn(name);
                if (c != h) said.Add(name + " " + h + " / " + c + (own ? " (each PC's own)" : ""));
                if (!own && c > h + Math.Max(2, h / 5)) often.Add(name + ": host " + h + ", client " + c);
            }
            Log("      one-offs, host / client, where they are not as many: " + (said.Count > 0 ? string.Join(", ", said) : "none") + " (" + a.Keys.Union(b.Keys).Count() + " kinds)");
            Check("no sound comes again and again", often.Count == 0, often.Count == 0 ? "none sounds more often than on the host" : string.Join("; ", often));
            Check("the client raises no hit sound by itself", client.raisedAgain == 0, "hits the host raised " + host.hits.Count + ", the client by itself " + client.raisedAgain);
        }
    }
}
