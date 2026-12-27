using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ChessFight.BotPlay
{
    // R1128 (user 12-21 "봇이 한 프레임에 시간을 얼마나 쓰는지, 어디가 무거운지 재서 숫자로 알려 줘"; JY's 3v3 on a Steam host
    // lagged with the bots of R1124): what a real match's bots cost the host's frames, in numbers. The host's bot loops
    // (PawnRushBotRunner.HostedUpdate, SwordHostBots.FixedUpdate) time their parts with the Stopwatch (a few tens of ns a
    // look) and every Every seconds of the wall clock one line goes to the Player.log, e.g.
    //   [BotPlay] host cost (R1128) pawnrush: 10.0 s, 612 frames (61.2 fps), frame avg 16.3 max 41 ms, over 33 ms 3, ...
    // Only numbers: no name, no Steam ID, no seat of a person. The frame's own time and its physics steps are there too, so
    // a slow frame can be told from slow bots (a frame longer than the physics step runs more physics steps after it).
    // R1128 (JY's Steam games of 12-21 stopped 0.5 - 1.9 s at a time, 86 "[끊김]" lines, where a bot run on this PC with the
    // same course and seed never stopped 0.1 s but at a map made at once): the physics loop's own time too (HostFrameClock:
    // every FixedUpdate and the physics steps of a frame), and each frame of 0.1 s or more in a line of its own, e.g.
    //   [BotPlay] host slow frame (R1128) pawnrush: 523 ms - physics loop 470 ms (40 steps, 11.8 ms a step), bot work 12.3 ms
    //   (most way_build 10.1), the rest 41 ms (drawing, the other scripts), gc +1, at 181.2 s
    // so the next Steam game says which of the three a stop is.
    public sealed class HostBotCost
    {
        public const float Every = 10f;
        const double SlowMs = 100.0;    // as the game's "[끊김]" line (SectionPlaytest.HitchSeconds)
        const int MaxSlowLines = 60;    // a meter's slow-frame lines (one match's runner)

        readonly string label;
        readonly string[] names;
        readonly long[] window;      // ticks a part, this window
        readonly double[] extra;     // milliseconds of named counters, this window (Extra)
        readonly string[] extraNames;

        int frame = -1;              // Time.frameCount being added up
        long frameTicks;             // that frame's bot ticks so far
        int frameSteps;              // that frame's physics steps (Step)
        readonly long[] framePart;   // that frame's ticks a part (a slow frame's biggest part)
        readonly bool lapsInFixed;   // the laps are taken in FixedUpdate (in the physics loop's time) - Sword Fight's brains
        int slowLines, gcClose = -1;
        double fixedMsSum, fixedMsMax;
        int fixedFrames, fixedStepsSum;
        float windowStart = -1f;     // Time.realtimeSinceStartup
        int frames, stepFrames, stepsSum, stepsMax, over33, over50, botsLast, seatsLast, gc0, skipsSum;
        long botTicks, botMax;
        double frameMsSum, frameMsMax;
        public int Skips;            // bot thinks put off to a later frame this frame (the host's slicing)
        // R1216: a frame whose bots alone took SpikeMs or more is told in a line of its own, however short the frame: the one longest
        // piece of work in it (a part, one bot's), what was going on inside (Inside) and the collections that fell in it.
        const double SpikeMs = 20.0;
        const int MaxSpikeLines = 80;
        int spikeLines, longPart, gcAtBots;
        long longLap;
        double allocSum;
        int allocFrames;
        static string insideWhat = "";
        static long insideTicks;
        static int insideFrame = -1;

        /// <summary>The longest of the named pieces inside the bots' steps this frame, for the spike line.</summary>
        public static void Inside(string what, long since)
        {
            long d = Stopwatch.GetTimestamp() - since;
            int f = Time.frameCount;
            if (insideFrame != f) { insideFrame = f; insideTicks = 0; insideWhat = ""; }
            if (d <= insideTicks + insideTicks / 2) return;   // (one that only holds the piece already named does not take its place)
            insideTicks = d;
            insideWhat = what;
        }

        /// <summary>The bots' loop of a frame begins and ends (its collections and what it left on the heap).</summary>
        public void Begin()
        {
            Open();
            gcAtBots = GC.CollectionCount(0);
            heapAt = GC.GetTotalMemory(false);
        }
        long heapAt;

        public void End()
        {
            int gcs = GC.CollectionCount(0) - gcAtBots;
            long grown = GC.GetTotalMemory(false) - heapAt;
            if (gcs == 0 && grown >= 0) { allocSum += grown; allocFrames++; }
            double ms = frameTicks * MsPerTick;
            if (ms < SpikeMs || spikeLines >= MaxSpikeLines) return;
            spikeLines++;
            var inv = CultureInfo.InvariantCulture;
            string note = SlowNote?.Invoke(frame);
            Debug.Log("[BotPlay] host bot spike (R1216) " + label + ": " + ms.ToString("0.0", inv) + " ms, longest " + names[longPart] + " "
                      + (longLap * MsPerTick).ToString("0.0", inv) + " ms, inside " + (insideFrame == frame && insideTicks > 0
                          ? insideWhat + " " + (insideTicks * MsPerTick).ToString("0.0", inv) + " ms" : "-")
                      + ", gc in it " + gcs + ", heap " + (GC.GetTotalMemory(false) / 1048576.0).ToString("0", inv) + " MB, at "
                      + Time.time.ToString("0.0", inv) + " s" + (string.IsNullOrEmpty(note) ? "" : " | " + note));
        }

        public Func<int, string> SlowNote;   // a word on a slow frame (its Time.frameCount), from the brains: the way's spike

        static readonly double MsPerTick = 1000.0 / Stopwatch.Frequency;

        public HostBotCost(string label, string[] parts, string[] extras = null, bool lapsInFixed = false)
        {
            this.label = label;
            names = parts;
            window = new long[parts.Length];
            framePart = new long[parts.Length];
            extraNames = extras ?? Array.Empty<string>();
            extra = new double[extraNames.Length];
            this.lapsInFixed = lapsInFixed;
            HostFrameClock.Ensure();
        }

        public static long Now => Stopwatch.GetTimestamp();

        /// <summary>Adds the time since <c>since</c> to a part; returns now (the next part's start).</summary>
        public long Lap(int part, long since)
        {
            long now = Stopwatch.GetTimestamp();
            long d = now - since;
            if (d < 0) d = 0;
            Open();
            window[part] += d;
            framePart[part] += d;
            frameTicks += d;
            if (d > longLap) { longLap = d; longPart = part; }
            return now;
        }

        /// <summary>Milliseconds of a counter kept elsewhere (its growth this window: the way's plans, the social layer).</summary>
        public void Extra(int which, double ms)
        {
            if (which >= 0 && which < extra.Length && ms > 0) extra[which] += ms;
        }

        /// <summary>A frame went by (Update): counted even when no bot worked in it (a loop in FixedUpdate has frames with no
        /// physics step at a high frame rate).</summary>
        public void Frame() => Open();

        /// <summary>One physics step of this frame (for the physics steps a frame).</summary>
        public void Step()
        {
            Open();
            frameSteps++;
        }

        /// <summary>The bots and the people the brains had this frame (the line's counts).</summary>
        public void Seats(int bots, int seats)
        {
            botsLast = bots;
            seatsLast = seats;
        }

        void Open()
        {
            int f = Time.frameCount;
            if (f == frame) return;
            if (frame >= 0) Close();
            frame = f;
            frameTicks = 0;
            longLap = 0;
            frameSteps = 0;
            Array.Clear(framePart, 0, framePart.Length);
            Skips = 0;
            if (windowStart < 0f)
            {
                windowStart = Time.realtimeSinceStartup;
                gc0 = GC.CollectionCount(0);
            }
        }

        // The frame before this one is over: its numbers into the window, and the window's line when it is full.
        void Close()
        {
            frames++;
            botTicks += frameTicks;
            if (frameTicks > botMax) botMax = frameTicks;
            // (the frame's own length: the time from the last frame to this one, read in the next frame)
            double ms = Time.unscaledDeltaTime * 1000.0;
            frameMsSum += ms;
            if (ms > frameMsMax) frameMsMax = ms;
            if (ms > 33.4) over33++;
            if (ms > 50.0) over50++;
            stepsSum += frameSteps;
            if (frameSteps > stepsMax) stepsMax = frameSteps;
            stepFrames++;
            skipsSum += Skips;
            // (the physics loop of the frame closed: from its first FixedUpdate to its first Update - HostFrameClock)
            long fixedTicks = HostFrameClock.FixedTicksOf(frame);
            double fixedMs = fixedTicks >= 0 ? fixedTicks * MsPerTick : -1.0;
            if (fixedTicks >= 0)
            {
                fixedMsSum += fixedMs;
                if (fixedMs > fixedMsMax) fixedMsMax = fixedMs;
                fixedFrames++;
                fixedStepsSum += frameSteps;
            }
            int gc = GC.CollectionCount(0);
            if (ms >= SlowMs && slowLines < MaxSlowLines) WriteSlow(ms, fixedMs, gcClose >= 0 ? gc - gcClose : 0);
            gcClose = gc;
            float wall = Time.realtimeSinceStartup - windowStart;
            if (wall >= Every) Write(wall);
        }

        // One frame of 0.1 s or more: its physics loop, its bots (and their biggest part), the rest - drawing and every
        // other script - and the collections since the frame before.
        void WriteSlow(double ms, double fixedMs, int gcs)
        {
            slowLines++;
            var inv = CultureInfo.InvariantCulture;
            double botMs = frameTicks * MsPerTick;
            int top = 0;
            for (int i = 1; i < framePart.Length; i++) if (framePart[i] > framePart[top]) top = i;
            var sb = new StringBuilder(260);
            sb.Append("[BotPlay] host slow frame (R1128) ").Append(label).Append(": ").Append(ms.ToString("0", inv)).Append(" ms - ");
            if (fixedMs >= 0)
            {
                sb.Append("physics loop ").Append(fixedMs.ToString("0", inv)).Append(" ms (").Append(frameSteps).Append(" steps");
                if (frameSteps > 0) sb.Append(", ").Append((fixedMs / frameSteps).ToString("0.0", inv)).Append(" ms a step");
                sb.Append(lapsInFixed ? ", the bots' share in it" : "").Append("), ");
            }
            else sb.Append("physics loop not kept (").Append(frameSteps).Append(" steps), ");
            sb.Append("bot work ").Append(botMs.ToString("0.0", inv)).Append(" ms");
            if (framePart.Length > 1 && framePart[top] > 0)
                sb.Append(" (most ").Append(names[top]).Append(' ').Append((framePart[top] * MsPerTick).ToString("0.0", inv)).Append(')');
            if (fixedMs >= 0)
            {
                double rest = ms - fixedMs - (lapsInFixed ? 0.0 : botMs);
                sb.Append(", the rest ").Append(Math.Max(0.0, rest).ToString("0", inv)).Append(" ms (drawing, the other scripts)");
            }
            sb.Append(", gc +").Append(gcs).Append(", at ").Append(Time.time.ToString("0.0", inv)).Append(" s");
            string note = SlowNote?.Invoke(frame);
            if (!string.IsNullOrEmpty(note)) sb.Append(" | ").Append(note);
            if (slowLines == MaxSlowLines) sb.Append(" - the last such line of this match");
            Debug.Log(sb.ToString());
        }

        void Write(float wall)
        {
            var sb = new StringBuilder(400);
            var inv = CultureInfo.InvariantCulture;
            int n = Math.Max(1, frames);
            sb.Append("[BotPlay] host cost (R1128) ").Append(label).Append(": ")
              .Append(wall.ToString("0.0", inv)).Append(" s, ").Append(frames).Append(" frames (")
              .Append((frames / Math.Max(.001f, wall)).ToString("0.0", inv)).Append(" fps), frame avg ")
              .Append((frameMsSum / n).ToString("0.0", inv)).Append(" max ").Append(frameMsMax.ToString("0", inv))
              .Append(" ms, over 33 ms ").Append(over33).Append(", over 50 ms ").Append(over50)
              .Append(", physics steps a frame avg ").Append(((double)stepsSum / Math.Max(1, stepFrames)).ToString("0.0", inv))
              .Append(" max ").Append(stepsMax);
            if (fixedFrames > 0)
                sb.Append(", physics loop a frame avg ").Append((fixedMsSum / fixedFrames).ToString("0.0", inv))
                  .Append(" max ").Append(fixedMsMax.ToString("0", inv)).Append(" ms (")
                  .Append((fixedStepsSum > 0 ? fixedMsSum / fixedStepsSum : 0.0).ToString("0.00", inv)).Append(" ms a step")
                  .Append(lapsInFixed ? ", the bots' in it" : "").Append(')');
            sb.Append(" | bots ").Append(botsLast).Append(" people ").Append(seatsLast)
              .Append(" | bot work a frame avg ").Append((botTicks * MsPerTick / n).ToString("0.00", inv))
              .Append(" max ").Append((botMax * MsPerTick).ToString("0.0", inv)).Append(" ms:");
            for (int i = 0; i < names.Length; i++)
                sb.Append(' ').Append(names[i]).Append(' ').Append((window[i] * MsPerTick / n).ToString("0.00", inv));
            for (int i = 0; i < extraNames.Length; i++)
                sb.Append(i == 0 ? " (of which " : ", ").Append(extraNames[i]).Append(' ').Append((extra[i] / n).ToString("0.00", inv))
                  .Append(i == extraNames.Length - 1 ? ")" : "");
            if (skipsSum > 0) sb.Append(" | thinks put off a frame avg ").Append(((double)skipsSum / n).ToString("0.0", inv));
            sb.Append(" | gc ").Append(GC.CollectionCount(0) - gc0);
            sb.Append(" | bots' heap a frame ").Append((allocFrames > 0 ? allocSum / allocFrames / 1024.0 : 0.0).ToString("0.0", inv)).Append(" KB");
            allocSum = 0;
            allocFrames = 0;
            Debug.Log(sb.ToString());
            Array.Clear(window, 0, window.Length);
            Array.Clear(extra, 0, extra.Length);
            frames = stepFrames = stepsSum = stepsMax = over33 = over50 = skipsSum = 0;
            botTicks = botMax = 0;
            frameMsSum = frameMsMax = 0;
            fixedMsSum = fixedMsMax = 0;
            fixedFrames = fixedStepsSum = 0;
            windowStart = Time.realtimeSinceStartup;
            gc0 = GC.CollectionCount(0);
        }

        /// <summary>A one-off cost (the race start's eyes and maps), in its own line.</summary>
        public void Once(string what, double ms)
        {
            Debug.Log("[BotPlay] host cost (R1128) " + label + ": " + what + " " + ms.ToString("0", CultureInfo.InvariantCulture) + " ms");
        }
    }

    // R1128: how long a frame's physics loop takes - every script's FixedUpdate and the physics steps, from the frame's
    // first FixedUpdate to its first Update (this runs first in both) - for HostBotCost's lines. Made with the first meter
    // and kept for the game (two clock reads a frame and one a physics step); the last four frames are kept.
    [DefaultExecutionOrder(-32000)]
    sealed class HostFrameClock : MonoBehaviour
    {
        static HostFrameClock instance;
        readonly long[] fixedTicks = new long[4];
        readonly int[] fixedFrame = { -1, -1, -1, -1 };
        long fixedFrom;
        int steps;

        internal static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("BotPlay frame clock (R1128)") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HostFrameClock>();
        }

        /// <summary>Frame <c>frame</c>'s physics loop in Stopwatch ticks (0: no physics step in it), -1 when not kept.</summary>
        internal static long FixedTicksOf(int frame)
        {
            if (instance == null || frame < 0) return -1;
            int i = frame & 3;
            return instance.fixedFrame[i] == frame ? instance.fixedTicks[i] : -1;
        }

        void FixedUpdate()
        {
            if (steps++ == 0) fixedFrom = Stopwatch.GetTimestamp();
        }

        void Update()
        {
            int f = Time.frameCount, i = f & 3;
            fixedTicks[i] = steps > 0 ? Stopwatch.GetTimestamp() - fixedFrom : 0;
            fixedFrame[i] = f;
            steps = 0;
        }
    }
}
