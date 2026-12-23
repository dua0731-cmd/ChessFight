using System;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1128: the bench's own frame (PawnRushBotRunner.HostBench.cs) - waits for the go, hands the seats over, plays the link
    // and quits after -botHostBench seconds.
    public sealed class BotHostBench : MonoBehaviour
    {
        PawnRushBotRunner offline;
        float handedAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (PawnRushBotRunner.BenchSeconds <= 0f || !BotPlayConfig.Current.Active) return;
            var go = new GameObject("BotPlay Host Bench");
            DontDestroyOnLoad(go);
            go.AddComponent<BotHostBench>();
            // -botOnlineSize: the obstacles' clock at a Steam match's size (today's Unix seconds, as Steam's server time) - the
            // bots' clock with it (GardenModel.Now). With -botOnlineClock it runs on real time from there.
            if (Array.IndexOf(BotPlayConfig.Args, "-botOnlineSize") >= 0)
            {
                ObstacleClock.UseOnlineSize(true);
                Debug.Log("[BotPlay] host bench (R1128): -botOnlineSize - the obstacles' clock at a Steam match's size");
            }
            if (Array.IndexOf(BotPlayConfig.Args, "-botOnlineClock") >= 0)
            {
                go.AddComponent<BenchOnlineClock>();
                Debug.Log("[BotPlay] host bench (R1128): -botOnlineClock - the obstacles read real time, as a Steam match's clock");
            }
        }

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
                handedAt = Time.realtimeSinceStartup;
                return;
            }
            if (offline != null) offline.BenchLinkStep();
            if (Time.realtimeSinceStartup - handedAt < PawnRushBotRunner.BenchSeconds) return;
            if (offline != null) offline.BenchReport();
            Debug.Log("[BotPlay] host bench (R1128): done");
            if (offline != null) offline.BenchClose();
            enabled = false;
            Application.Quit(0);
        }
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
