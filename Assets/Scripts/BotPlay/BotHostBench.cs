using System;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1128: the bench's own frame (PawnRushBotRunner.HostBench.cs) - waits for the go, hands the seats over, plays the link
    // and quits after -botHostBench seconds.
    // R1156: two ways to run it. Real time (-botRealtime, a window): what a host's frames are like - the seconds are this
    // PC's. Simulated time (no -botRealtime; -batchmode -nographics, -botFrame 60): how the bots get on - the seconds are
    // the game's, several runs side by side, and over as soon as every bot is past -botPilot's section.
    // First of all scripts in a frame: the length of the frame before it (unscaledDeltaTime) and that frame's bot work go together.
    [DefaultExecutionOrder(-31000)]
    public sealed class BotHostBench : MonoBehaviour
    {
        PawnRushBotRunner offline;
        float handedAt = -1f;
        BenchFrames frames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var marks = BotPlayConfig.Current.Active ? RouteAnnotator.Asked() : null;   // (R1152, -botRouteAnnotate: no bench)
            if (marks == null && (PawnRushBotRunner.BenchSeconds <= 0f || !BotPlayConfig.Current.Active)) return;
            var go = new GameObject("BotPlay Host Bench");
            DontDestroyOnLoad(go);
            var bench = go.AddComponent<BotHostBench>();
            if (marks != null)
            {
                bench.enabled = false;
                bench.StartCoroutine(marks.Run());
                return;
            }
            // -botNoDraw: no window, so nobody looks: no camera draws, and the banquet hall's shows move what a player's PC would
            // (in a batch run they moved all of it, seen or not: half of a run's time in every match with the hall in it). The
            // frames' lengths in bench.json are then not to be compared with a run's without it; the bots' work is.
            if (Array.IndexOf(BotPlayConfig.Args, "-botNoDraw") >= 0)
            {
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 1 << 20;
                ChessFight.PawnRush.BanquetShowKit.SeeEverythingSet = false;
            }
            // -botOnlineSize: the obstacles' clock at a Steam match's size (today's Unix seconds, as Steam's server time) - the
            // bots' clock with it (GardenModel.Now). With -botOnlineClock it runs on real time from there.
            if (Array.IndexOf(BotPlayConfig.Args, "-botOnlineSize") >= 0)
            {
                ObstacleClock.UseOnlineSize(true);
                Debug.Log("[BotPlay] host bench (R1128): -botOnlineSize - the obstacles' clock at a Steam match's size");
            }
            if (Array.IndexOf(BotPlayConfig.Args, "-botOnlineClock") >= 0 && BotPlayConfig.Current.Realtime)
            {
                go.AddComponent<BenchOnlineClock>();
                Debug.Log("[BotPlay] host bench (R1128): -botOnlineClock - the obstacles read real time, as a Steam match's clock");
            }
        }

        static float Now => BotPlayConfig.Current.Realtime ? Time.realtimeSinceStartup : Time.time;

        void Update()
        {
            if (handedAt < 0f)
            {
                if (offline == null) offline = PawnRushBotRunner.BenchOffline();
                if (offline == null || !offline.BenchReady) return;
                if (!offline.BenchHandOver())
                {
                    Debug.LogWarning("[BotPlay] host bench (R1128): no round for the hosted runner - quitting");
                    Application.Quit(3);
                    enabled = false;
                    return;
                }
                handedAt = Now;
                frames = new BenchFrames();
                BotFilm.Begin(gameObject, offline.BenchActors());   // (-botFilm only)
                return;
            }
            frames.Frame(Time.unscaledDeltaTime, PawnRushBotRunner.BenchBotTicks);
            if (offline != null) offline.BenchLinkStep();
            if (Now - handedAt < PawnRushBotRunner.BenchSeconds && (offline == null || !offline.BenchAllThrough())) return;
            if (offline != null)
            {
                offline.BenchReport();
                offline.BenchWrite(frames, Now - handedAt);
            }
            Debug.Log("[BotPlay] host bench (R1128): done");
            if (offline != null) offline.BenchClose();
            enabled = false;
            Application.Quit(0);
        }

        void FixedUpdate()
        {
            if (handedAt >= 0f && offline != null) offline.BenchTraceStep();
        }
    }

    // R1156: the length of every frame of a bench and the bots' work in it, whatever bots they are - nothing here reads a
    // bot's own meters, so two builds of the bots, and a run without brains, are measured alike.
    sealed class BenchFrames
    {
        readonly System.Collections.Generic.List<float> ms = new System.Collections.Generic.List<float>(1 << 16);
        readonly System.Collections.Generic.List<float> bot = new System.Collections.Generic.List<float>(1 << 16);
        long ticks0 = -1;

        public void Frame(float seconds, long botTicks)
        {
            if (ticks0 >= 0)
            {
                ms.Add(seconds * 1000f);
                bot.Add((float)((botTicks - ticks0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency));
            }
            ticks0 = botTicks;
        }

        // {"n":..,"avg":..,"p50":..,"p95":..,"p99":..,"max":..,"over33":..,"over50":..,"over100":..,"over250":..}
        static string Of(System.Collections.Generic.List<float> v)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (v.Count == 0) return "{\"n\":0}";
            var s = v.ToArray();
            Array.Sort(s);
            double sum = 0;
            int o33 = 0, o50 = 0, o100 = 0, o250 = 0;
            foreach (float x in s)
            {
                sum += x;
                if (x > 33.4f) o33++;
                if (x > 50f) o50++;
                if (x > 100f) o100++;
                if (x > 250f) o250++;
            }
            string P(double q) => s[Math.Min(s.Length - 1, (int)(q * s.Length))].ToString("0.00", inv);
            return "{\"n\":" + s.Length + ",\"avg\":" + (sum / s.Length).ToString("0.00", inv) + ",\"p50\":" + P(.5) + ",\"p95\":" + P(.95)
                   + ",\"p99\":" + P(.99) + ",\"max\":" + s[s.Length - 1].ToString("0.0", inv) + ",\"over33\":" + o33 + ",\"over50\":" + o50
                   + ",\"over100\":" + o100 + ",\"over250\":" + o250 + "}";
        }

        public string Frames => Of(ms);
        public string BotWork => Of(bot);
    }

    // R1128: -botOnlineClock (with -botHostBench) - the obstacles read real time, as a Steam match's shared clock has them
    // (NetworkRuntime.SharedClock: Steam's server second and this PC's real-time fraction), not the scene's. Offline a long
    // frame slows the scene clock with the physics (Time.maximumDeltaTime), so an obstacle never gets ahead of the pawns;
    // on a real host the clock runs on, and the first physics step after a long frame moves an obstacle as far as the frame
    // was long (JY's Steam games of 12-21: "[Obstacle] ... 한 물리 단계에 5.9 m" lines, one pawn's hips 3.6 m a step for 0.3 s
    // and then 146 m). ObstacleClock is not made Shared - the carriages and gates would wait for a network plan - its scene
    // offset follows real time instead, set first in every physics step and every frame. Bench only.
    [DefaultExecutionOrder(-32001)]
    sealed class BenchOnlineClock : MonoBehaviour
    {
        double baseOffset;   // ObstacleClock.Now = real time + baseOffset (no jump at the switch)
        bool on;

        void Follow()
        {
            double real = Time.realtimeSinceStartupAsDouble;
            if (!on)
            {
                baseOffset = ObstacleClock.Now - real;
                on = true;
            }
            ObstacleClock.SceneOffset = real + baseOffset - Time.timeAsDouble;
        }

        void FixedUpdate() => Follow();
        void Update() => Follow();
        void OnDestroy() => ObstacleClock.SceneOffset = 0.0;
    }
}
