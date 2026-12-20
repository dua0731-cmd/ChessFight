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
            Debug.Log("[BotPlay] host bench (R1128): done");
            enabled = false;
            Application.Quit(0);
        }
    }
}
