// Compiled only where the ML-Agents package is present (asmdef versionDefines CF_MLAGENTS). RL_DRUMS_SPEC.md sections 1, 7, 8.
// The runner's IRlBody for the drums: one DrumsBodyAgent per learning bot, episodes without a scene reload, and the
// ML-Agents academy stepped by hand once a runner frame (the runner owns the clock: Time.captureDeltaTime = 1/30).
//
// Switches (absent: RlBody stays null and the runner plays as before):
//   -botRL train|play|heuristic|record
//                                 train: Default behaviour (talks to mlagents-learn when it started this player);
//                                 play: Inference Only with -botRLModel (deterministic); heuristic: the head's own keys
//                                 straight through, for checks; record: the head's keys through the action space,
//                                 written as demonstrations to -botRLDemo <folder> ("out": <-botOut>/demo)
//   -botRLAgents N                bots 0..N-1 carry the body (default: every bot)
//   -botRLModel name              a ModelAsset under Resources/RL/ (play)
//   -botRLSend                    training: sent to the west landing at race start and after each crossing
using System;
using System.Collections.Generic;
using System.Reflection;
using ChessFight.RagdollLab;
using Unity.InferenceEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Demonstrations;
using Unity.MLAgents.Policies;
using UnityEngine;

namespace ChessFight.BotPlay.RL
{
    public sealed class DrumsBody : MonoBehaviour, IRlBody
    {
        public static float Clock { get; private set; }

        // Checkpoint 2, the west landing (RoyalWaterGardenBuilder.Beats.cs:178), and where sends land around it.
        static readonly Vector3 WestLanding = new Vector3(-30f, 1.8f, 3.5f);
        const float SendHipsUp = 0f;            // the runner's own checkpoint 2 respawn is at this height (rl1h)
        const float SendWaitMax = 2f;           // a random wait so the drums' phase differs between crossings

        enum Mode { Off, Train, Play, Heuristic, Record }

        Mode mode;
        int agentCount = int.MaxValue;
        bool send;
        string demoDir;
        ModelAsset model;
        GardenModel garden;
        System.Random rng = new System.Random(1);

        DrumsBodyAgent[] agents = new DrumsBodyAgent[0];
        DemonstrationRecorder[] recorders = new DemonstrationRecorder[0];

        // rl4rec: the recorders wrote their headers but no step - the agent's writer set was empty at every decision.
        // Each frame the recorder's own writer is put back into the agent's (internal) set when it is missing.
        static readonly FieldInfo AgentWriters = typeof(Agent).GetField("DemonstrationWriters", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly FieldInfo RecorderWriter = typeof(DemonstrationRecorder).GetField("m_DemoWriter", BindingFlags.NonPublic | BindingFlags.Instance);
        static int writerReadds;
        RagdollPawn[] pawns = new RagdollPawn[0];
        float[] sendAt = new float[0];
        static DrumsBody instance;
        int frame, steppedFrame = -1;
        bool headJump = true, deterministic = true;
        InferenceDevice device = InferenceDevice.Burst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            string m = Arg(args, "-botRL");
            if (m == null || Arg(args, "-botMatch") != "pawnrush") return;
            var go = new GameObject("BotPlay RL drums");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DrumsBody>();
            instance.mode = m == "play" ? Mode.Play : m == "heuristic" ? Mode.Heuristic : m == "record" ? Mode.Record : Mode.Train;
            instance.demoDir = Arg(args, "-botRLDemo");
            // "out": this player's own -botOut folder (several instances at once write apart)
            if (instance.demoDir == "out") instance.demoDir = System.IO.Path.Combine(Arg(args, "-botOut") ?? ".", "demo");
            if (instance.mode == Mode.Record && string.IsNullOrEmpty(instance.demoDir))
            {
                Debug.LogError("[BotPlay RL] record without -botRLDemo: heuristic");
                instance.mode = Mode.Heuristic;
            }
            if (int.TryParse(Arg(args, "-botRLAgents"), out int n) && n > 0) instance.agentCount = n;
            if (int.TryParse(Arg(args, "--mlagents-port"), out int port)) instance.rng = new System.Random(port);
            instance.send = Array.IndexOf(args, "-botRLSend") >= 0;
            instance.headJump = Arg(args, "-botRLJump") != "learn";
            DrumsBodyAgent.RewardV1 = Arg(args, "-botRLReward") == "v1";
            // rl7play ran at .69x real time with Burst + deterministic: both switchable to measure the cost
            instance.deterministic = Arg(args, "-botRLDeterministic") != "0";
            instance.device = Arg(args, "-botRLDevice") == "default" ? InferenceDevice.Default : InferenceDevice.Burst;
            string name = Arg(args, "-botRLModel");
            if (instance.mode == Mode.Play)
            {
                instance.model = name != null ? Resources.Load<ModelAsset>("RL/" + name) : null;
                if (instance.model == null) { Debug.LogError("[BotPlay RL] no model RL/" + name + ": heuristic"); instance.mode = Mode.Heuristic; }
            }
            Academy.Instance.AutomaticSteppingEnabled = false;
            PawnRushBotRunner.RlBody = instance;
            Debug.Log($"[BotPlay RL] drums body: {instance.mode}, agents {(instance.agentCount == int.MaxValue ? "all" : instance.agentCount.ToString())}, send {instance.send}, communicator {Academy.Instance.IsCommunicatorOn}, jump {(instance.headJump ? "head" : "learned")}, reward {(DrumsBodyAgent.RewardV1 ? "v1" : "v2 band+dives")}, inference {instance.device}{(instance.deterministic ? " deterministic" : "")}");
        }

        static string Arg(string[] args, string key)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : i >= 0 ? "" : null;
        }

        // ------------------------------------------------------------------ IRlBody

        public void MatchStart(GardenModel g, int botCount)
        {
            garden = g;
            if (agents.Length < botCount)
            {
                Array.Resize(ref agents, botCount);
                Array.Resize(ref recorders, botCount);
                Array.Resize(ref pawns, botCount);
                Array.Resize(ref sendAt, botCount);
            }
            for (int i = 0; i < botCount; i++)
            {
                pawns[i] = null;
                sendAt[i] = send && Learner(i) ? 0f : -1f;
                if (Learner(i) && agents[i] == null) agents[i] = MakeAgent(i);
            }
            Debug.Log($"[BotPlay RL] match start: garden {(g != null ? "found" : "MISSING")}, bots {botCount}");
        }

        public void MatchEnd()
        {
            foreach (var a in agents) a?.Cut();
            // Close the demonstration files now: a file is complete only once its recorder is closed.
            foreach (var r in recorders) if (r != null) { r.Record = false; r.Close(); }   // (Record on reopened an empty file: rl5t)
            if (mode == Mode.Record) Debug.Log($"[BotPlay RL] recorders closed; writer put back {writerReadds} times");
        }

        public bool TakeSend(int bot, out Vector3 local)
        {
            local = default;
            if (garden == null || bot >= sendAt.Length || sendAt[bot] < 0f || Clock < sendAt[bot]) return false;
            sendAt[bot] = -1f;
            agents[bot]?.Cut();
            local = WestLanding + new Vector3((float)(rng.NextDouble() * 4 - 2), SendHipsUp, (float)(rng.NextDouble() * 4 - 2));
            return true;
        }

        public PawnInput Body(int bot, RagdollPawn pawn, PawnInput head, float clock, float dt)
        {
            Clock = clock;
            if (bot >= pawns.Length) return head;
            pawns[bot] = pawn;
            var a = agents[bot];
            if (a == null || garden == null) return head;
            if (!a.BoundTo(garden, pawn)) a.Bind(garden, pawn, 1000 + bot + 7919 * frame);   // a new pawn after a reload
            bool was = a.Crossing;
            var input = a.Drive(head, clock);
            // Training: after a finished or timed-out crossing, back to the west landing (a fall respawns there already).
            if (send && was && !a.Crossing && a.LastEnd != DrumsBodyAgent.EndKind.Fall)
                sendAt[bot] = clock + 1f + (float)rng.NextDouble() * SendWaitMax;
            return input;
        }

        public void FrameEnd(float clock)
        {
            Clock = clock;
            frame++;
            for (int i = 0; i < recorders.Length; i++) KeepWriter(agents[i], recorders[i]);
            for (int i = 0; i < agents.Length; i++)
            {
                var a = agents[i];
                if (a == null || !a.Crossing) continue;
                // 10 decisions a second at 30 frames, staggered by bot; the action is repeated in between.
                if ((frame + i) % 3 == 0) a.RequestDecision(); else a.RequestAction();
            }
            Academy.Instance.EnvironmentStep();
            steppedFrame = Time.frameCount;
        }

        // Before the race (setup, the pilot's round skipping, scene loads) the runner calls no FrameEnd: the academy is
        // stepped here so the trainer hears from this player at once (bc1: a 300 s timeout before the first step).
        void LateUpdate()
        {
            if (mode == Mode.Train && steppedFrame != Time.frameCount)
            {
                Academy.Instance.EnvironmentStep();
                steppedFrame = Time.frameCount;
            }
        }

        // ------------------------------------------------------------------ crossings: a log line each, a summary a minute

        static int ends, finishes, falls, timeouts;
        static float secondsFinished, rewardSum, nextSummary = 60f;
        static DrumsBodyAgent.Stats all;

        public static void NoteEnd(int bot, DrumsBodyAgent.EndKind kind, float seconds, float reward, DrumsBodyAgent.Stats s)
        {
            ends++; rewardSum += reward;
            if (kind == DrumsBodyAgent.EndKind.Finish) { finishes++; secondsFinished += seconds; }
            else if (kind == DrumsBodyAgent.EndKind.Fall) falls++;
            else timeouts++;
            all.Frames += s.Frames; all.Stand += s.Stand; all.Moving += s.Moving; all.Sprint += s.Sprint;
            all.Dives += s.Dives; all.DivesAir += s.DivesAir;
            Debug.Log($"[BotPlay RL] crossing bot={bot} end={kind} s={seconds:0.00} reward={reward:0.000} t={Clock:0.0} " +
                      $"frames={s.Frames} stand={s.Stand} moving={s.Moving} sprint={s.Sprint} dives={s.Dives} dives_air={s.DivesAir}");
            if (Clock >= nextSummary)
            {
                nextSummary = Clock + 60f;
                float minutes = all.Frames / 30f / 60f;
                Debug.Log($"[BotPlay RL] summary t={Clock:0} crossings={ends} finished={finishes} falls={falls} timeouts={timeouts} " +
                          $"finish_s={(finishes > 0 ? secondsFinished / finishes : 0f):0.0} reward_mean={rewardSum / ends:0.000} " +
                          $"dives_min={(minutes > 0 ? all.Dives / minutes : 0f):0.0} dives_air={(all.Dives > 0 ? 100f * all.DivesAir / all.Dives : 0f):0}% " +
                          $"stand={(all.Frames > 0 ? 100f * all.Stand / all.Frames : 0f):0.0}% sprint={(all.Moving > 0 ? 100f * all.Sprint / all.Moving : 0f):0}%");
            }
        }

        // ------------------------------------------------------------------ helpers

        bool Learner(int bot) => bot < agentCount;

        static void KeepWriter(DrumsBodyAgent a, DemonstrationRecorder r)
        {
            if (a == null || r == null || AgentWriters == null || RecorderWriter == null) return;
            var w = RecorderWriter.GetValue(r) as DemonstrationWriter;
            if (w == null) return;
            var set = AgentWriters.GetValue(a) as ISet<DemonstrationWriter>;
            if (set != null && set.Add(w) && writerReadds++ < 3) Debug.Log("[BotPlay RL] demonstration writer put back on bot " + a.Bot);
        }

        DrumsBodyAgent MakeAgent(int bot)
        {
            var go = new GameObject("DrumsBody " + bot);
            go.SetActive(false);   // the Agent reads its BehaviorParameters on enable
            go.transform.SetParent(transform, false);
            var bp = go.AddComponent<BehaviorParameters>();
            bp.BehaviorName = DrumsBodyAgent.Behavior;
            bp.BrainParameters.VectorObservationSize = DrumsBodyAgent.ObsSize;
            bp.BrainParameters.NumStackedVectorObservations = 1;
            bp.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(DrumsBodyAgent.Branches);
            bp.BehaviorType = mode == Mode.Heuristic || mode == Mode.Record ? BehaviorType.HeuristicOnly
                            : mode == Mode.Play ? BehaviorType.InferenceOnly : BehaviorType.Default;
            if (mode == Mode.Play) { bp.Model = model; bp.InferenceDevice = device; bp.DeterministicInference = deterministic; }
            if (mode == Mode.Record)
            {
                System.IO.Directory.CreateDirectory(demoDir);
                var rec = go.AddComponent<DemonstrationRecorder>();
                rec.Record = true;
                rec.DemonstrationName = "DrumsRule" + bot;
                rec.DemonstrationDirectory = demoDir;
                recorders[bot] = rec;
            }
            var agent = go.AddComponent<DrumsBodyAgent>();
            agent.Bot = bot;
            agent.MaxStep = 0;
            agent.Passthrough = mode == Mode.Heuristic;
            agent.HeadJump = headJump;
            go.SetActive(true);
            return agent;
        }

        // The two nearest other pawns within reach, garden-local: dx, dz, vx, vz, down (zeros where none).
        public static int NearestOthers(float[] o, int k, int self, RagdollPawn me, GardenModel g, float reach)
        {
            int best1 = -1, best2 = -1;
            float d1 = reach * reach, d2 = reach * reach;
            var pawns = instance != null ? instance.pawns : null;
            Vector3 p = me.Hips.position;
            for (int i = 0; pawns != null && i < pawns.Length; i++)
            {
                if (i == self || pawns[i] == null) continue;
                float d = (pawns[i].Hips.position - p).sqrMagnitude;
                if (d < d1) { best2 = best1; d2 = d1; best1 = i; d1 = d; }
                else if (d < d2) { best2 = i; d2 = d; }
            }
            k = Other(o, k, best1 >= 0 ? pawns[best1] : null, p, g);
            return Other(o, k, best2 >= 0 ? pawns[best2] : null, p, g);
        }

        static int Other(float[] o, int k, RagdollPawn other, Vector3 p, GardenModel g)
        {
            if (other == null) { for (int n = 0; n < 5; n++) o[k++] = 0f; return k; }
            Vector3 d = g.LDir(other.Hips.position - p), v = g.LDir(other.Hips.linearVelocity);
            o[k++] = d.x / 6f; o[k++] = d.z / 6f; o[k++] = v.x / 8f; o[k++] = v.z / 8f;
            o[k++] = other.State != PawnState.Active ? 1f : 0f;
            return k;
        }
    }
}
