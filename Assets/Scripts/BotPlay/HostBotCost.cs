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
    public sealed class HostBotCost
    {
        public const float Every = 10f;

        readonly string label;
        readonly string[] names;
        readonly long[] window;      // ticks a part, this window
        readonly double[] extra;     // milliseconds of named counters, this window (Extra)
        readonly string[] extraNames;

        int frame = -1;              // Time.frameCount being added up
        long frameTicks;             // that frame's bot ticks so far
        int frameSteps;              // that frame's physics steps (Step)
        float windowStart = -1f;     // Time.realtimeSinceStartup
        int frames, stepFrames, stepsSum, stepsMax, over33, over50, botsLast, seatsLast, gc0, skipsSum;
        long botTicks, botMax;
        double frameMsSum, frameMsMax;
        public int Skips;            // bot thinks put off to a later frame this frame (the host's slicing)

        static readonly double MsPerTick = 1000.0 / Stopwatch.Frequency;

        public HostBotCost(string label, string[] parts, string[] extras = null)
        {
            this.label = label;
            names = parts;
            window = new long[parts.Length];
            extraNames = extras ?? Array.Empty<string>();
            extra = new double[extraNames.Length];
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
            frameTicks += d;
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
            frameSteps = 0;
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
            float wall = Time.realtimeSinceStartup - windowStart;
            if (wall >= Every) Write(wall);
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
              .Append(" max ").Append(stepsMax)
              .Append(" | bots ").Append(botsLast).Append(" people ").Append(seatsLast)
              .Append(" | bot work a frame avg ").Append((botTicks * MsPerTick / n).ToString("0.00", inv))
              .Append(" max ").Append((botMax * MsPerTick).ToString("0.0", inv)).Append(" ms:");
            for (int i = 0; i < names.Length; i++)
                sb.Append(' ').Append(names[i]).Append(' ').Append((window[i] * MsPerTick / n).ToString("0.00", inv));
            for (int i = 0; i < extraNames.Length; i++)
                sb.Append(i == 0 ? " (of which " : ", ").Append(extraNames[i]).Append(' ').Append((extra[i] / n).ToString("0.00", inv))
                  .Append(i == extraNames.Length - 1 ? ")" : "");
            if (skipsSum > 0) sb.Append(" | thinks put off a frame avg ").Append(((double)skipsSum / n).ToString("0.0", inv));
            sb.Append(" | gc ").Append(GC.CollectionCount(0) - gc0);
            Debug.Log(sb.ToString());
            Array.Clear(window, 0, window.Length);
            Array.Clear(extra, 0, extra.Length);
            frames = stepFrames = stepsSum = stepsMax = over33 = over50 = skipsSum = 0;
            botTicks = botMax = 0;
            frameMsSum = frameMsMax = 0;
            windowStart = Time.realtimeSinceStartup;
            gc0 = GC.CollectionCount(0);
        }

        /// <summary>A one-off cost (the race start's eyes and maps), in its own line.</summary>
        public void Once(string what, double ms)
        {
            Debug.Log("[BotPlay] host cost (R1128) " + label + ": " + what + " " + ms.ToString("0", CultureInfo.InvariantCulture) + " ms");
        }
    }
}
