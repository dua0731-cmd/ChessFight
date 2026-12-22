using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush.Editor
{
    // R1131: bots cross the Royal Chapel (Late_3-6_RoyalChapel) alone in Play Mode, from the loft to the gate, to measure the
    // grey box: how long each part takes and where people fall, wait and jam. The lifecycle and the bodies are the
    // wardrobe's (RoyalWardrobeBotTest); real ragdoll pawns with Pawn Rush's movement and the 8 m drop rule, in three tempers:
    //   Run      no sprint, no timing: goes at every device as it comes, never jumps a bell's wave
    //   Sprint   sprints whenever the stamina holds, jumps the wave late
    //   Careful  runs, sprints where it counts, changes drum when its own is busy, jumps the wave in time
    // Every place and moment they decide by is RoyalChapelRules' or what a player sees of a device (its phase).
    //   -executeMethod ChessFight.PawnRush.Editor.RoyalChapelBotTest.RunBatch
    //   -chapelBots n (12)   -chapelSeconds n (300, each run's limit)   -chapelRuns n (2)   -chapelSeed n (7)   -chapelFrom n (0: CP n)
    //   -chapelNoCapture
    // Results: Logs/RoyalChapelBots (bots.txt, crossings.csv, beats.csv, hits.csv, trace.csv of the first run, *.png).
    // Bots are not people: a proxy for time and for what jams, no test of fun, not online, not verification.
    [InitializeOnLoad]
    public static class RoyalChapelBotTest
    {
        const string ActiveKey = "ChessFight.R1131.ChapelBots.Play", ExitKey = "ChessFight.R1131.ChapelBots.Exit", CodeKey = "ChessFight.R1131.ChapelBots.Code";
        const string Folder = "Logs/RoyalChapelBots", Report = "bots.txt";
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const int MostBots = 12, Slot = 4, TeamSize = 6;
        const float RuntimeLimit = 3600f, SettleSeconds = 1f, TraceStep = .25f;

        enum Policy { Run, Sprint, Careful }
        enum Step { Pass, Drum, Pedal, Leaf, Pipes, Bell }

        struct Node
        {
            public Step Kind;
            public Vector3 At;
            public float Reach;
            public int Which;
        }

        sealed class Bot
        {
            public int Index, Team;
            public Policy Policy;
            public GameObject Body;
            public ICharacterDriver Driver;
            public IMiniGamePawn Mini;
            public Component Pawn;
            public Rigidbody Hips;
            public readonly List<Node> Route = new List<Node>();
            public int Next, Pick = -1, HighestNumber, Beat = -1, FootBeat = -1, FallRun;
            public bool Running, Done, Feet, Waiting, Grab, Held, Riding, FallPending, RespawnQueued;
            public float Started, FinishedAt, RespawnAt, LastJump = -9f, PressSince = -1f, CheckTime, LastHitAt = -9f, ReleasedAt = -9f, SettledAt, WaitSince = -1f, OpenHandsUntil = -9f;
            public Vector3 CheckAt, Was;
            public string LastHit, WaitKind;
            public CourseCheckpoint Highest;
            public int Falls, Hits, Downs, Stuck, Flung, Rang, Rides, Thrown;
            public readonly Dictionary<int, float> BeatTime = new Dictionary<int, float>();
            public readonly Dictionary<int, int> FallsAt = new Dictionary<int, int>();
            public readonly Dictionary<string, float> WaitBy = new Dictionary<string, float>();
        }

        sealed class Crossing
        {
            public int Run, Index, Falls, Hits, Downs, Stuck, Flung, Rang, Rides, Thrown;
            public Policy Policy;
            public bool Finished;
            public float Seconds;
            public Dictionary<int, float> BeatTime;
            public Dictionary<int, int> FallsAt;
            public Dictionary<string, float> WaitBy;
        }

        static readonly List<Bot> bots = new List<Bot>();
        static readonly List<Crossing> crossings = new List<Crossing>();
        static readonly List<string> errors = new List<string>(), anomalies = new List<string>(), falls = new List<string>();
        static readonly Dictionary<string, int> hitsBy = new Dictionary<string, int>();
        static readonly StringBuilder trace = new StringBuilder(), hitRows = new StringBuilder();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static readonly Dictionary<int, CourseCheckpoint> checkpoints = new Dictionary<int, CourseCheckpoint>();
        static readonly RaycastHit[] under = new RaycastHit[16];
        static PawnRushSection section;
        static Transform root;
        static ChapelDrum[] drums;
        static ChapelPedal[] pedals;
        static ChapelLeaf[] leaves;
        static ChapelBell[] bells;
        static ChapelWax wax;
        static ChapelPipes pipes;
        static bool[] seenTrue = new bool[RC.BellCount];   // a rope some bot has seen lit green this run (it stays green when still)
        static float[] lastRing = new float[RC.BridgeCount]; // when a bell over the bridge last swung or rested (this run's clock)
        static Camera captureCamera;
        static int phase, run, runs, seed, botCount, from;
        static float runLimit, runBegan, startAt, lastTick, nextTrace;
        static double beganAt, playRequestedAt, editorIdleAt;
        static bool stopping;

        static RoyalChapelBotTest()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += CompleteExit;
        }

        // ------------------------------------------------------------------ the lifecycle (RoyalWardrobeBotTest's)

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Chapel Bots (Play)", false, 215)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "Royal Chapel bot test (R1131): ragdoll pawns cross the chapel from the loft to the gate in Play Mode (" +
                              DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ").\nBot proxies: not people, not online, not verification.\n");
            AssetDatabase.ImportAsset(RoyalChapelValidation.SectionPrefab, ImportAssetOptions.ForceUpdate);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 0);
            playRequestedAt = editorIdleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - playRequestedAt > 120f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Log("FAIL: Editor startup did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { editorIdleAt = now; return; }
            if (now - editorIdleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static int Arg(string name, int fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int value) ? value : fallback;
        }

        static bool NoCapture => Array.IndexOf(Environment.GetCommandLineArgs(), "-chapelNoCapture") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                phase = run = 0;
                bots.Clear(); crossings.Clear(); errors.Clear(); anomalies.Clear(); falls.Clear(); hitsBy.Clear(); trace.Clear(); hitRows.Clear(); pictures.Clear(); checkpoints.Clear();
                hitRows.Append("run,bot,policy,t,kind,down,push,x,y,z,beat\n");
                trace.Append("bot,policy,t,x,y,z,beat,step,feet,waiting,stamina,climbing\n");
                nextTrace = lastTick = 0f;
                stopping = false;
                beganAt = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                YardKit.HitGiven += OnHit;
                KillVolume.Entered += OnFall;
                FallDistanceRespawn.Fell += OnDrop;
                Checkpoint.Reached += OnCheckpoint;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || stopping) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit) throw new InvalidOperationException("the bot test exceeded " + RuntimeLimit + " seconds");
                if (pictures.Count > 0) { pictures.Dequeue()(); return; }
                float now = Time.time, dt = Mathf.Max(0f, now - lastTick);
                lastTick = now;
                switch (phase)
                {
                    case 0:
                        Build();
                        phase = 1;
                        return;
                    case 1:
                        if (now < startAt) return;
                        StartRun(now);
                        phase = 2;
                        return;
                    case 2:
                        Respawns(now);
                        Drive(now, dt);
                        if (bots.All(b => b.Done) || now - runBegan > runLimit)
                        {
                            EndRun(now);
                            run++;
                            if (run >= runs) { phase = 3; return; }
                            PlaceAll();
                            phase = 1;
                        }
                        return;
                    default:
                        Finish();
                        return;
                }
            }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                StopPlay(1);
            }
        }

        static void Build()
        {
            runs = Mathf.Clamp(Arg("-chapelRuns", 2), 1, 10);
            seed = Arg("-chapelSeed", 7);
            botCount = Mathf.Clamp(Arg("-chapelBots", MostBots), 1, MostBots);
            runLimit = Mathf.Clamp(Arg("-chapelSeconds", 300), 30, 900);
            from = Mathf.Clamp(Arg("-chapelFrom", 0), 0, RC.CheckpointZ.Length - 1);
            Log(runs + " run(s), " + botCount + " bots, seed " + seed + ", from CP" + from + ", each run at most " + runLimit + " s");
            new GameObject("Physics profile (bot test)").AddComponent<PhysicsProfile>();
            CourseSkills.PawnRush = true;
            var skills = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ChessFight.RagdollLab.PawnRushCourseSkills")).FirstOrDefault(t => t != null);
            if (skills == null) throw new InvalidOperationException("PawnRushCourseSkills not found: the bots would not move as Pawn Rush pawns");
            new GameObject("Pawn Rush skills (bot test)").AddComponent(skills);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            DynamicGI.UpdateEnvironment();
            var sun = new GameObject("Bot test sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.2f; sun.color = Color.white; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.sun = sun;
            captureCamera = new GameObject("Bot test camera").AddComponent<Camera>();
            captureCamera.clearFlags = CameraClearFlags.Skybox;
            captureCamera.nearClipPlane = .1f; captureCamera.farClipPlane = 600f;
            captureCamera.gameObject.AddComponent<AudioListener>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalChapelValidation.SectionPrefab);
            if (prefab == null) throw new InvalidOperationException("no section prefab at " + RoyalChapelValidation.SectionPrefab);
            var holder = new GameObject("Royal Chapel (bot test)");
            holder.SetActive(false);
            var go = Object.Instantiate(prefab, holder.transform);
            section = go.GetComponent<PawnRushSection>();
            root = section.transform;
            section.Configure(Slot, seed, TeamSize, ObstacleClock.Now);
            holder.SetActive(true);
            foreach (var cp in root.GetComponentsInChildren<CourseCheckpoint>(true)) checkpoints[cp.Number] = cp;
            drums = root.GetComponentsInChildren<ChapelDrum>(true);
            pedals = root.GetComponentsInChildren<ChapelPedal>(true).OrderBy(p => p.Index).ToArray();
            leaves = root.GetComponentsInChildren<ChapelLeaf>(true).OrderBy(l => l.Index).ToArray();
            bells = root.GetComponentsInChildren<ChapelBell>(true).OrderBy(b => b.BellIndex).ToArray();
            wax = root.GetComponentInChildren<ChapelWax>(true);
            pipes = root.GetComponentInChildren<ChapelPipes>(true);
            if (drums.Length != RC.DrumCount || pedals.Length != RC.PedalCount || leaves.Length != RC.LeafCount || bells.Length != RC.BellCount || wax == null || pipes == null)
                throw new InvalidOperationException("the chapel's devices are not all there");
            Log("checkpoints " + string.Join(" ", checkpoints.Keys.OrderBy(k => k).Select(k => "CP" + k)));
            // Where bots that are through stand: off the course, behind the loft.
            var park = GameObject.CreatePrimitive(PrimitiveType.Cube);
            park.name = "Bot test park";
            park.transform.SetPositionAndRotation(World(new Vector3(0f, -.5f, -40f)), root.rotation);
            park.transform.localScale = new Vector3(30f, 1f, 12f);
            var pawn = AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath);
            if (pawn == null) throw new InvalidOperationException("no pawn prefab at " + PawnPath);
            for (int i = 0; i < botCount; i++)
            {
                var body = Object.Instantiate(pawn, World(Spot(i)), root.rotation);
                body.name = "Bot " + (i + 1);
                if (body.GetComponentInChildren<FallDistanceRespawn>() == null) body.AddComponent<FallDistanceRespawn>();
                var bot = Make(i, body);
                if (bot.Driver == null) throw new InvalidOperationException("the pawn prefab has no ICharacterDriver");
                if (bot.Driver is ITeamAssignable member) member.AssignTeam(bot.Team);
                bots.Add(bot);
            }
            FindClimbReader();
            foreach (var bot in bots) bot.Pawn = bot.Body.GetComponentInChildren(pawnType);
            PlaceAll();
        }

        static Bot Make(int i, GameObject body)
        {
            var bot = new Bot { Index = i, Team = i % 2 == 0 ? Teams.White : Teams.Black, Body = body, Driver = body.GetComponentInChildren<ICharacterDriver>(), Policy = (Policy)(i % 3) };
            bot.Mini = bot.Driver as IMiniGamePawn;
            bot.Hips = bot.Driver != null && bot.Driver.FollowTarget != null ? bot.Driver.FollowTarget.GetComponent<Rigidbody>() : null;
            return bot;
        }

        // The round's start on the loft: each team three across, white to the west.
        static Vector3 Spot(int index)
        {
            int k = index / 2;
            float x = 1.3f * (1 + k % 3), z = k < 3 ? 3.6f : 1.6f;
            return new Vector3(index % 2 == 0 ? -x : x, F(RC.Ground), z);
        }

        static void PlaceAll()
        {
            var rng = new System.Random(seed * 7919 + run * 131);
            for (int i = 0; i < bots.Count; i++)
            {
                var old = bots[i];
                var bot = bots[i] = Make(i, old.Body);
                bot.Pawn = old.Pawn;
                if (bots.Count == 1) bot.Policy = (Policy)(run % 3);
                bot.HighestNumber = from;
                bot.Highest = checkpoints.TryGetValue(from, out var cp) ? cp : null;
                bot.Driver.Teleport(from == 0 || cp == null ? World(Spot(i)) : cp.SpotWorld(i % 6), root.rotation);
                bot.Driver.SetCommand(default);
                WayFrom(bot, from);
            }
            startAt = Time.time + SettleSeconds + (float)rng.NextDouble() * 3f;
        }

        static void StartRun(float now)
        {
            runBegan = now;
            foreach (var bot in bots)
            {
                bot.Running = true;
                bot.Started = bot.CheckTime = now;
                bot.CheckAt = bot.Was = Local(bot.Hips.position);
            }
            Log("Run " + (run + 1) + " started (clock " + ObstacleClock.Now.ToString("0.0", CultureInfo.InvariantCulture) + ")");
            seenTrue = new bool[RC.BellCount];
            for (int k = 0; k < lastRing.Length; k++) lastRing[k] = -100f;
            if (run > 0 || NoCapture || from > 0) return;
            foreach (float at in new[] { 4f, 9f, 15f })
                Later(at, "bots_" + at.ToString("00") + "s_drums", new Vector3(0f, 7f, -3f), new Vector3(0f, 0f, F(RC.ScreenZ) + 1f), 66f);
            foreach (float at in new[] { 15f, 22f, 30f })
                Later(at, "bots_" + at.ToString("00") + "s_chute", new Vector3(9f, 6f, F(RC.ChuteZ0) - 2f), new Vector3(0f, -5f, F(RC.ChuteZ1)), 66f);
            foreach (float at in new[] { 28f, 38f, 48f, 60f })
                Later(at, "bots_" + at.ToString("00") + "s_organ", new Vector3(11f, F(RC.NaveY) + 7f, F(RC.ForecourtZ0) - 2f), new Vector3(0f, F(RC.NaveY) + 3f, F(RC.OrganZ)), 66f);
            foreach (float at in new[] { 45f, 60f, 75f, 90f })
                Later(at, "bots_" + at.ToString("00") + "s_book", new Vector3(-12f, 10f, F(RC.LeafZ0) - 5f), new Vector3(0f, 1.5f, F(RC.GutterZ1)), 62f);
            foreach (float at in new[] { 45f, 55f, 65f, 80f })
                Later(at, "bots_" + at.ToString("00") + "s_pipes", new Vector3(-6f, F(RC.NorthPageY) + 6f, F(RC.PipeWallZ) - 10f), new Vector3(0f, F(RC.PipeLedgeY), F(RC.PipeWallZ)), 66f);
            foreach (float at in new[] { 65f, 80f, 95f, 110f })
            {
                RC.BridgePoint(0, 2, -6, out double x, out double y, out double z);
                RC.BridgePoint(0, RC.GlassAlong + 2, 0, out double x2, out double y2, out double z2);
                Later(at, "bots_" + at.ToString("000") + "s_bridge0", new Vector3(F(x), F(y) + 6f, F(z)), new Vector3(F(x2), F(y2), F(z2)), 62f);
            }
            foreach (float at in new[] { 85f, 100f, 115f, 130f })
            {
                RC.BridgePoint(1, 2, 6, out double x, out double y, out double z);
                RC.BridgePoint(1, RC.GlassAlong + 2, 0, out double x2, out double y2, out double z2);
                Later(at, "bots_" + at.ToString("000") + "s_bridge1", new Vector3(F(x), F(y) + 6f, F(z)), new Vector3(F(x2), F(y2), F(z2)), 62f);
            }
        }

        // ------------------------------------------------------------------ the way

        static void Add(Bot bot, Step kind, int which = 0) => bot.Route.Add(new Node { Kind = kind, Which = which });
        static void Pass(Bot bot, double x, double y, double z, float reach = .8f) => bot.Route.Add(new Node { Kind = Step.Pass, At = new Vector3(F(x), F(y), F(z)), Reach = reach });

        static float Spread(Bot bot) => (bot.Index % 5 - 2) * .6f;

        static void WayFrom(Bot bot, int cp)
        {
            bot.Route.Clear();
            bot.Next = 0;
            bot.Pick = -1;
            bot.WaitSince = -1f;
            bot.Riding = false;
            float spread = Spread(bot);
            if (cp <= 0)
            {
                Add(bot, Step.Drum, bot.Index % RC.DrumCount);
                Pass(bot, spread * 1.5, RC.Ground, RC.ChuteZ0 - 1);
                Pass(bot, spread * 1.2, RC.ChuteY((RC.ChuteZ0 + RC.ChuteZ1) / 2), (RC.ChuteZ0 + RC.ChuteZ1) / 2, 1.2f);
                Pass(bot, spread, RC.NaveY, RC.ChuteZ1 + 2, 1.2f);
            }
            if (cp <= 1)
            {
                Pass(bot, spread * 2, RC.NaveY, RC.ForecourtZ0 + 3, 1.2f);
                Add(bot, Step.Pedal, (bot.Index + run) % RC.PedalCount);
            }
            if (cp <= 2) Add(bot, Step.Leaf, bot.Index % RC.LeafCount);
            if (cp <= 3)
            {
                Pass(bot, LaneSpot(bot), RC.NorthPageY, RC.PipeWallZ - 2.5, 1f);
                Add(bot, Step.Pipes);
            }
            if (cp <= 4)
            {
                // Off the rood loft east, back south down the east tribune to bridge 1, over it, onto the west tribune.
                Pass(bot, RC.PipeHalf + .5, RC.RoodY, (RC.PipeWallZ2 + RC.RoodZ1) / 2, 1f);
                Pass(bot, 15 + spread * .4, RC.TribuneY, RC.PipeWallZ + 2, 1f);
                Pass(bot, 15 + spread * .4, RC.TribuneY, RC.BridgeZ0[0] + 1.5, 1f);
                Add(bot, Step.Bell, 0);
                Pass(bot, -15, RC.TribuneY, RC.BridgeZ0[0] + 2, 1f);
            }
            if (cp <= 5)
            {
                Pass(bot, -15 + spread * .3, RC.TribuneY, RC.WestCornerZ0, 1f);
                Pass(bot, RC.BridgeX0[1] + spread * .4, RC.TribuneY, RC.BridgeZ0[1], 1f);
                Add(bot, Step.Bell, 1);
            }
            Pass(bot, spread * .8, RC.BridgeY1[1], RC.StairsZ0 - .5, 1f);
            Pass(bot, spread * .6, RC.ExitY, RC.ExitZ - .4, .1f);
        }

        // ------------------------------------------------------------------ driving

        static void Drive(float now, float dt)
        {
            bool tracing = run == 0 && now >= nextTrace;
            if (tracing) nextTrace = now + TraceStep;
            foreach (var bot in bots)
            {
                if (!bot.Running || bot.Hips == null || bot.Done) { if (bot.Done) bot.Driver.SetCommand(default); continue; }
                if (bot.FallPending) { bot.Driver.SetCommand(default); continue; }
                var p = Local(bot.Hips.position);
                bot.Feet = OnFeet(bot);
                int beat = RC.BeatAt(p.x, p.y, p.z);
                if (beat >= 0) bot.Beat = beat;
                if (bot.Feet && bot.Beat >= 0) bot.FootBeat = bot.Beat;
                if (bot.Beat >= 0) bot.BeatTime[bot.Beat] = (bot.BeatTime.TryGetValue(bot.Beat, out float s) ? s : 0f) + dt;
                bot.Waiting = bot.Grab = false;
                bot.WaitKind = null;
                Vector3 dir = Vector3.zero;
                bool jump = false;
                var step = Step.Pass;
                for (int guard = 0; guard < 8 && bot.Next < bot.Route.Count; guard++)
                {
                    var node = bot.Route[bot.Next];
                    step = node.Kind;
                    dir = Vector3.zero;
                    jump = false;
                    if (Act(bot, node, p, now, ref dir, ref jump)) break;
                    bot.Next++;
                    bot.Pick = -1;
                    bot.WaitSince = -1f;
                }
                if (step == Step.Pass || step == Step.Leaf) jump |= Unstick(bot, dir, now);
                if (bot.Waiting && bot.WaitKind != null) bot.WaitBy[bot.WaitKind] = (bot.WaitBy.TryGetValue(bot.WaitKind, out float w) ? w : 0f) + dt;
                if (jump && now - bot.LastJump < .45f) jump = false;
                if (jump) bot.LastJump = now;
                bool sprint = Sprinting(bot, step);
                var move = root.TransformDirection(Vector3.ClampMagnitude(Flat(dir), 1f));
                var aim = move.sqrMagnitude > 1e-4f ? move.normalized : root.forward;
                bot.Driver.SetCommand(new CharacterCommand { Move = move, Sprint = sprint, Jump = jump, Grab = bot.Grab, Aim = aim });
                Watch(bot, p, now);
                bot.Was = p;
                if (tracing)
                    trace.Append(string.Join(",", bot.Index + 1, bot.Policy, N(now - bot.Started), N(p.x), N(p.y), N(p.z), bot.Beat, step, bot.Feet ? 1 : 0, bot.Waiting ? bot.WaitKind : "",
                                             bot.Mini != null ? N(bot.Mini.Stamina01) : "", PawnClimbing(bot) ? 1 : 0)).Append('\n');
                if (p.z >= RC.ExitZ - 1.2 && p.y > RC.ExitY - .3)
                {
                    bot.Done = true;
                    bot.FinishedAt = now;
                    var b = bot;
                    EditorApplication.delayCall += () => { if (EditorApplication.isPlaying && b.Done && bots.Contains(b)) b.Driver.Teleport(World(new Vector3(-11f + 2f * b.Index, 0f, -40f)), root.rotation); };
                }
            }
        }

        static bool Sprinting(Bot bot, Step step)
        {
            if (bot.Waiting || bot.Held || (bot.Mini != null && bot.Mini.Stamina01 < .12f)) return false;
            if (bot.Policy == Policy.Run || step == Step.Pipes) return false;   // nobody sprints at the face it climbs
            if (bot.Policy == Policy.Sprint) return true;
            return step == Step.Pass || step == Step.Bell;
        }

        static void Wait(Bot bot, string kind, float now)
        {
            bot.Waiting = true;
            bot.WaitKind = kind;
            if (bot.WaitSince < 0f) bot.WaitSince = now;
        }

        static bool Act(Bot bot, Node node, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            switch (node.Kind)
            {
                case Step.Drum: return Drum(bot, node.Which, p, now, ref dir);
                case Step.Pedal: return Pedal(bot, node.Which, p, now, ref dir);
                case Step.Leaf: return Leaf(bot, node.Which, p, now, ref dir, ref jump);
                case Step.Pipes: return Pipes(bot, p, now, ref dir);
                case Step.Bell: return Bell(bot, node.Which, p, now, ref dir, ref jump);
                default:
                    if (bot.Next < bot.Route.Count - 1 && Flat(node.At - p).magnitude < node.Reach) return false;
                    dir = Toward(p, node.At);
                    return true;
            }
        }

        // ① A drum: into the half open to the loft, onto its cushion, and ride the half turn (ejected onto the far side).
        // A drum that is turning is waited for in front of it; the careful change to an idle one after 2 s.
        static bool Drum(Bot bot, int k, Vector3 p, float now, ref Vector3 dir)
        {
            if (bot.Pick < 0) bot.Pick = k;
            float screen = F(RC.ScreenZ);
            // North of the screen: ride on while the drum it is in turns or throws, then walk straight out of its north
            // half before the way on (not back to the cushion, nor across into the half's wall).
            if (p.z > screen + .1f)
            {
                int near = 0;
                for (int i = 1; i < drums.Length; i++)
                    if (Mathf.Abs(p.x - F(RC.DrumX[i])) < Mathf.Abs(p.x - F(RC.DrumX[near]))) near = i;
                if (drums[near].Phase != RC.DrumIdle && p.z < screen + F(RC.DrumRadius))
                {
                    Wait(bot, "drum (riding)", now);
                    return true;
                }
                var outside = new Vector3(F(RC.DrumX[near]), 0f, screen + F(RC.DrumRadius) + .8f);
                if (p.z < outside.z - .3f)
                {
                    dir = Toward(p, outside);
                    return true;
                }
                return false;
            }
            var drum = drums[bot.Pick];
            float x = F(RC.DrumX[bot.Pick]);
            bool inside = Flat(p - new Vector3(x, 0f, screen)).magnitude < F(RC.DrumRadius) - .2f;
            if (drum.Phase == RC.DrumIdle || (inside && drum.Phase == RC.DrumWarn))
            {
                var cushion = new Vector3(x + Spread(bot) * .5f, 0f, screen - .6f);
                if (Flat(cushion - p).magnitude > .3f) dir = Toward(p, cushion);
                else Wait(bot, "drum (cushion)", now);
                return true;
            }
            if (inside)
            {
                Wait(bot, "drum (riding)", now);
                return true;
            }
            if (bot.Policy == Policy.Careful && bot.WaitSince > 0f && now - bot.WaitSince > 2f)
                for (int i = 0; i < drums.Length; i++)
                    if (drums[i].Phase == RC.DrumIdle) { bot.Pick = i; bot.WaitSince = -1f; break; }
            var front = new Vector3(x + Spread(bot), 0f, screen - F(RC.DrumRadius) - 1.4f);
            if (Flat(front - p).magnitude > .4f) dir = Toward(p, front);
            Wait(bot, "drum (turning)", now);
            return true;
        }

        // ③ A bellows pedal: stand on it until it blows; carried up and over onto the deck.
        static bool Pedal(Bot bot, int k, Vector3 p, float now, ref Vector3 dir)
        {
            if (p.y > F(RC.DeckY) - .4f && p.z > F(RC.OrganZ) + .3f) return false;
            if (p.y > F(RC.NaveY) + 1.6f)
            {
                if (!bot.Riding) { bot.Riding = true; bot.Rides++; }
                Wait(bot, "updraft (carried)", now);
                return true;
            }
            var pad = new Vector3(F(RC.PedalX[k]) + Spread(bot) * .4f, F(RC.NaveY), F(RC.PedalZ0[k] + RC.PedalZ1[k]) * .5f);
            if (Flat(pad - p).magnitude > .35f) dir = Toward(p, pad);
            else Wait(bot, "pedal", now);
            return true;
        }

        // ④ A leaf of the great book: over it while it lies across the gutter with time to spare, else onto its clasp to be
        // thrown over with whoever stands on it.
        static bool Leaf(Bot bot, int k, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            float north = F(RC.NorthPageY), mid = F(RC.LeafMid(k)), g0 = F(RC.GutterZ0), g1 = F(RC.GutterZ1);
            if (p.z > g1 + .6f && p.y > north - .4f) return false;
            var leaf = leaves[k];
            var on = new Vector3(Mathf.Clamp(p.x, F(RC.LeafX0[k]) + .6f, F(RC.LeafX1[k]) - .6f), north, g1 + 3f);
            if (p.z > g0 - .3f || p.y > F(RC.SouthPageY) + 1.2f) { dir = Toward(p, on); return true; }
            float pace = bot.Policy == Policy.Run ? F(RC.RunSpeed) : F(RC.SprintSpeed);
            float need = (Flat(new Vector3(mid, 0f, g0) - p).magnitude + (g1 - g0) + 1f) / (pace * .8f);
            if (leaf.Phase == RC.LeafHold && F(RC.LeafHoldSeconds) - leaf.Since > need)
            {
                dir = Toward(p, new Vector3(mid, 0f, g0 + 1f));
                return true;
            }
            var clasp = new Vector3(mid + Spread(bot) * .4f, F(RC.SouthPageY), F(RC.LeafZ0) + 1f);
            if (leaf.Phase != RC.LeafIdle && leaf.Phase != RC.LeafWarn)
            {
                // Swinging or back over the gutter: wait beside the leaf's foot.
                var by = new Vector3(mid + Spread(bot) * .4f, 0f, F(RC.LeafZ0) - 1.5f);
                if (Flat(by - p).magnitude > .4f) dir = Toward(p, by);
                Wait(bot, "leaf (swinging)", now);
                return true;
            }
            if (Flat(clasp - p).magnitude > .35f) dir = Toward(p, clasp);
            else Wait(bot, "leaf (clasp)", now);
            return true;
        }

        // ⑤ The pipes' screen: to the foot of the bot's lane (the careful a silent one at an end, the others a speaking lane by
        // their number), there till its breath is back, then up. On a speaking lane, just under its mouth's reach it hangs
        // still until a climb past the mouth meets no breath - but the Run temper climbs blind until blown off three times (its
        // tries came round in step with the tune and missed for good). Over the top; on the ledge,
        // to the second face and the same again; done on the rood loft.
        // Bots sharing a lane take its two halves, 1.1 m apart (the careful ones share a silent lane, 0.6 m apart, and queue).
        static float LaneSpot(Bot bot)
        {
            if (bot.Policy == Policy.Careful)
            {
                int side = bot.Index % 2 == 0 ? -1 : 1, slot = bots.Count(o => o.Policy == Policy.Careful && o.Index < bot.Index && o.Index % 2 == bot.Index % 2);
                return side * F(RC.PipeHalf - RC.SilentWide / 2 + (slot % 2 == 0 ? .3 : -.3));
            }
            int lane = (bot.Index + run) % RC.PipeLanes, mate = bots.Count(o => o.Policy != Policy.Careful && o.Index < bot.Index && (o.Index + run) % RC.PipeLanes == lane);
            return F(RC.LaneX(lane)) + (mate % 2 == 0 ? -.55f : .55f);
        }

        static void LaneBounds(Bot bot, out float lo, out float hi)
        {
            float x = LaneSpot(bot), half = bot.Policy == Policy.Careful ? F(RC.SilentWide / 2) : F(RC.LaneWide / 2);
            float mid = bot.Policy == Policy.Careful ? Mathf.Sign(x) * F(RC.PipeHalf - RC.SilentWide / 2) : F(RC.LaneX((bot.Index + run) % RC.PipeLanes));
            lo = mid - half + .35f;
            hi = mid + half - .35f;
        }

        // Another pawn between this one and the face it is about to grab (or shoulder to shoulder with it, the lower number
        // going first): a grab would take hold of that pawn, not the wall.
        static Bot InTheWay(Bot bot, Vector3 p, float face) => bots.FirstOrDefault(o =>
        {
            if (o == bot || !o.Running || o.Done || o.Hips == null) return false;
            var q = Local(o.Hips.position);
            return Mathf.Abs(q.x - p.x) < .75f && Mathf.Abs(q.y - p.y) < 1.5f && q.z < face + .5f && (q.z > p.z + .1f || (q.z > p.z - .35f && o.Index < bot.Index));
        });

        // A climber just over this one's head on the face.
        static bool Above(Bot bot, Vector3 p) => bots.Any(o =>
        {
            if (o == bot || !o.Running || o.Done || o.Hips == null || !PawnClimbing(o)) return false;
            var q = Local(o.Hips.position);
            return Mathf.Abs(q.x - p.x) < .8f && q.y > p.y + .2f && q.y < p.y + 1.8f && Mathf.Abs(q.z - p.z) < .8f;
        });

        static bool Pipes(Bot bot, Vector3 p, float now, ref Vector3 dir)
        {
            float x = LaneSpot(bot);
            // Caught hold of another pawn instead of the wall: let go a moment.
            if (bot.Mini != null && (bot.Mini.Held(0) != null || bot.Mini.Held(1) != null)) bot.OpenHandsUntil = now + .6f;
            if (PawnClimbing(bot))
            {
                bot.Grab = true;
                int st = p.z < RC.PipeWallZ + .3 ? 0 : 1, lane = RC.LaneAt(p.x);
                if (Above(bot, p))
                {
                    Wait(bot, "pipes (under another)", now);
                    dir = Vector3.zero;
                    return true;
                }
                float below = F(RC.MouthY[st] - RC.GustHalf) - .2f;
                if (lane >= 0 && (bot.Policy != Policy.Run || bot.Hits >= 3) && p.y < below && p.y > below - .5f && !ClearPast(st, lane, p.y))
                {
                    Wait(bot, "pipes (mouth)", now);
                    dir = Vector3.zero;
                    return true;
                }
                dir = Vector3.forward + Vector3.right * Mathf.Clamp(x - p.x, -1f, 1f) * .4f;
                return true;
            }
            if (bot.Feet && p.y > RC.RoodY - .5) return false;
            if (!bot.Feet) return true;
            int stage = p.y > RC.PipeLedgeY - .5 ? 1 : 0;
            float face = F(RC.StageFace(stage));
            LaneBounds(bot, out float lo, out float hi);
            // In its lane a bot stays where it stands across it (it may have stepped aside); else to its own spot.
            float sx = p.x > lo && p.x < hi && Mathf.Abs(p.z - (face - .55f)) < .6f ? p.x : x;
            var spot = new Vector3(sx, 0f, face - .55f);
            float far = Flat(spot - p).magnitude;
            if (far > .3f) { dir = Toward(p, spot) * Mathf.Clamp(far * 2f, .35f, 1f); return true; }
            var other = InTheWay(bot, p, face);
            if (other != null)
            {
                float ox = Local(other.Hips.position).x, side = p.x >= ox ? 1f : -1f;
                if (p.x + side * .3f > hi || p.x + side * .3f < lo) side = -side;
                if (p.x + side * .3f <= hi && p.x + side * .3f >= lo) dir = Vector3.right * side * .6f;
                Wait(bot, "pipes (queue)", now);
                return true;
            }
            if (bot.Mini != null && bot.Mini.Stamina01 < .9f) { Wait(bot, "breath", now); return true; }
            if (now < bot.OpenHandsUntil) { Wait(bot, "pipes (hands)", now); return true; }
            bot.Grab = true;
            dir = Vector3.forward;
            return true;
        }

        // Whether a climb from hips at y past the top of the mouth's reach, at a little under a pawn's speed on a wall, ends
        // before the lane's pipe speaks again (with 0.3 s to spare).
        static bool ClearPast(int stage, int lane, float y)
        {
            double climb = (RC.MouthY[stage] + RC.GustHalf + .3 - y) / (RC.ClimbUp * .85);
            return RC.PipeUntil(ObstacleClock.Now, stage, lane) > climb + .3;
        }

        // A bell swinging or resting, or one another bot hangs on.
        static bool Busy(Bot bot, ChapelBell bell) => bell.Phase != RC.BellIdle || bots.Any(o => o != bot && o.Running && !o.Done && Holds(o, bell));

        // The bells over bridge k, by rope.
        static ChapelBell[] BellsOn(int k) => bells.Where(b => b.Bridge == k).OrderBy(b => RC.BellRope[b.BellIndex]).ToArray();

        // What a bot sees of a rope on bridge 2: its lamp green (the true one, found), red (cracked, found) or dark (amber
        // while it swings - so the first swing tells nothing until it ends).
        static bool Found(ChapelBell b) => b.Bridge == 1 && b.Cue == RC.Cue.Go;
        static bool Cracked(ChapelBell b) => b.Bridge == 1 && b.Cue == RC.Cue.Stop;

        // Jump the wave: it leaves the rope as the bell rings and runs at 14 m/s, so a pawn standing a few metres on jumps
        // as it sets off (the hips stay over its height for about 0.7 s of the jump).
        static bool JumpWave(int k, ChapelBell glassBell, double s)
        {
            double wave = RC.WaveFront(k, glassBell.Phase, glassBell.Since);
            return !double.IsNaN(wave) && s - wave > 1.1 && s - wave < 7;
        }

        // ⑥ ⑦ A bridge's bell: to the rope (on bridge 2 the green one if someone found it, else one not known cracked - the
        // bots spread over them by number), hang on it and ring it (joining a rope that has just begun to swing); whoever
        // finds it busy waits just short of the glass and jumps the wave as the bell rings (the Run temper waits behind the
        // rope, where the wave does not reach); when the glass breaks, through.
        static bool Bell(Bot bot, int k, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            RC.BridgeFrame(k, p.x, p.y, p.z, out double s, out double d, out double h);
            // Past the glass (it closed behind): on, not back to the rope through it.
            if (s > RC.GlassAlong + RC.GlassThick / 2 + .2)
            {
                bot.Held = false;
                return false;
            }
            var mine = BellsOn(k);
            bool glassOpen = mine.Any(b => b.GlassOpen), waveComing = mine.Any(b => b.IsTrue && JumpWave(k, b, s));
            if (mine.Any(b => b.Phase != RC.BellIdle)) lastRing[k] = now;
            if (bot.Pick >= 0 && (Cracked(bells[bot.Pick]) || RC.BellBridge[bot.Pick] != k)) bot.Pick = -1;
            foreach (var b in mine) if (Found(b)) seenTrue[b.BellIndex] = true;
            var found = mine.FirstOrDefault(b => seenTrue[b.BellIndex]);
            if (found != null) bot.Pick = found.BellIndex;
            if (bot.Pick < 0)
            {
                var left = mine.Where(b => !Cracked(b)).ToArray();
                bot.Pick = (left.Length > 0 ? left[(bot.Index + run) % left.Length] : mine[0]).BellIndex;
            }
            // Bridge 1's two ropes both ring it: a bot whose rope is busy takes the other if it hangs still and free.
            if (RC.AllTrue(k) && !Holds(bot, bells[bot.Pick]) && Busy(bot, bells[bot.Pick]))
            {
                var other = mine.FirstOrDefault(b => b.BellIndex != bot.Pick && !Busy(bot, b));
                if (other != null) bot.Pick = other.BellIndex;
            }
            // Two at one rope's grip catch hold of each other: the one farther from it takes the other rope if no one is at it.
            if (RC.AllTrue(k) && !mine.Any(b => Holds(bot, b)))
            {
                Vector3 GripOf(int i) => At(RC.RopeAlong - RC.RopeGripRadius - .25, RC.BellD[i]);
                float mineFar = Flat(GripOf(bot.Pick) - p).magnitude;
                var other = mine.FirstOrDefault(b => b.BellIndex != bot.Pick);
                if (mineFar < 2.5f && other != null && !Busy(bot, other)
                    && bots.Any(o => o != bot && o.Running && !o.Done && Flat(GripOf(bot.Pick) - o.Was).magnitude < mineFar)
                    && !bots.Any(o => o != bot && o.Running && !o.Done && Flat(GripOf(other.BellIndex) - o.Was).magnitude < 2.5f))
                    bot.Pick = other.BellIndex;
            }
            var bell = bells[bot.Pick];
            double ropeD = RC.BellD[bot.Pick];
            bool holds = mine.Any(b => Holds(bot, b));
            if (holds)
            {
                if (!bot.Held) bot.Rang++;
                bot.Held = true;
                bot.Grab = true;
                Wait(bot, "bell (ringing)", now);
                return true;
            }
            if (bot.Held)
            {
                bot.Held = false;
                bot.ReleasedAt = now;
                bot.Thrown++;
            }
            bool letGo = now - bot.ReleasedAt < 2f;
            Vector3 At(double along, double across)
            {
                RC.BridgePoint(k, along, across, out double x, out double y, out double z);
                return new Vector3(F(x), F(y), F(z));
            }
            if (glassOpen)
            {
                dir = Toward(p, At(RC.GlassAlong + 3, Mathf.Clamp(F(d), -1.5f, 1.5f)));
                if (bot.Policy != Policy.Run && bot.Feet && waveComing) jump = true;
                return true;
            }
            bool busy = Busy(bot, bell);
            // On bridge 1 (both ropes ring it) one who already waits between the ropes and the glass stays there while the
            // bells are being rung, rather than run back to a rope that has just come free - the first run with two ropes
            // had the careful and the sprinters running to and fro through the waves (82 knocked back, bridge 1 53 s).
            bool stay = RC.AllTrue(k) && bot.Policy != Policy.Run && s > RC.RopeAlong + .8 && now - lastRing[k] < 3f;
            // A rope that has just begun to swing takes more hands: all who hold it at the swing's end go on together (on
            // bridge 2 only a rope known true).
            var grip = At(RC.RopeAlong - RC.RopeGripRadius - .25, ropeD);
            if (bell.Phase == RC.BellSwing && bell.Since < RC.SwingOutSeconds - .4 && (k == 0 || seenTrue[bell.BellIndex])
                && Flat(grip - p).magnitude < 1.4f && !letGo && now >= bot.OpenHandsUntil)
            {
                dir = Toward(p, At(RC.RopeAlong, ropeD)) * .5f;
                bot.Grab = true;
                if (bot.Feet && now - bot.LastJump > .5f) jump = true;
                return true;
            }
            if (busy || letGo || stay)
            {
                // v2: the glass is open 2 s, too short from behind the rope. The careful and the sprinters wait just short of
                // the glass and jump the wave as it comes; the Run temper waits behind the rope as in v1 (and mostly rings).
                if (bot.Policy != Policy.Run)
                {
                    var near = At(RC.GlassAlong - 1.4, Spread(bot) * .9f);
                    float gap = Flat(near - p).magnitude;
                    if (gap > .4f) dir = Toward(p, near) * Mathf.Clamp01(gap);
                    if (bot.Feet && waveComing) jump = true;
                }
                else
                {
                    var behind = At(RC.RopeAlong - 2.2, ropeD + Spread(bot) * .5f);
                    if (s > RC.RopeAlong - 1.2 || Flat(behind - p).magnitude > 1.2f) dir = Toward(p, behind);
                }
                Wait(bot, "bell (busy)", now);
                return true;
            }
            // Stand just short of the grip (not under it, where a jump only bumps the head on it) and lean in as it jumps.
            var rope = At(RC.RopeAlong - RC.RopeGripRadius - .25, ropeD);
            float far = Flat(rope - p).magnitude;
            dir = far > .3f ? Toward(p, rope) * Mathf.Clamp01(far) : Toward(p, At(RC.RopeAlong, ropeD)) * .3f;
            // Caught hold of another pawn at the rope instead: let go a moment and try again.
            if (bot.Mini != null && (bot.Mini.Held(0) != null || bot.Mini.Held(1) != null)) bot.OpenHandsUntil = now + .6f;
            if (far < 1.1f && now >= bot.OpenHandsUntil)
            {
                bot.Grab = true;
                if (bot.Feet && now - bot.LastJump > 1.1f) jump = true;
            }
            return true;
        }

        static bool Holds(Bot bot, ChapelBell bell)
        {
            if (bot.Mini == null) return false;
            for (int hand = 0; hand < 2; hand++)
            {
                var held = bot.Mini.Held(hand);
                if (held != null && held.transform.IsChildOf(bell.transform)) return true;
            }
            return false;
        }

        static bool Unstick(Bot bot, Vector3 dir, float now)
        {
            if (bot.Waiting || dir.sqrMagnitude < .25f || !bot.Feet || Vector3.Dot(Flat(root.InverseTransformDirection(bot.Hips.linearVelocity)), dir) > .7f) { bot.PressSince = -1f; return false; }
            if (bot.PressSince < 0f) bot.PressSince = now;
            return now - bot.PressSince > .7f && now - bot.LastJump > 1.2f;
        }

        // ------------------------------------------------------------------ watching

        static void Watch(Bot bot, Vector3 p, float now)
        {
            if (now < bot.SettledAt) { bot.CheckAt = p; bot.CheckTime = now; return; }
            float speed = bot.Hips.linearVelocity.magnitude;
            if ((speed > 22f || Mathf.Abs(p.x) > F(RC.HallHalf) + .5f || p.z < -2f || p.z > F(RC.ExitZ) + 2f) && now - bot.CheckTime > .5f)
            {
                bot.Flung++;
                Note(bot, "flung: " + N(speed) + " m/s", p, now);
                bot.CheckTime = now;
            }
            if (bot.Waiting) { bot.CheckAt = p; bot.CheckTime = now; return; }
            if (now - bot.CheckTime < 6f) return;
            if ((p - bot.CheckAt).magnitude < .5f && bot.Stuck++ < 3) Note(bot, "stuck 6 s", p, now);
            bot.CheckAt = p;
            bot.CheckTime = now;
        }

        static void Note(Bot bot, string what, Vector3 p, float now)
        {
            if (anomalies.Count < 80)
                anomalies.Add("run " + (run + 1) + " bot " + (bot.Index + 1) + " " + bot.Policy + " at " + N(now - bot.Started) + " s: " + what + " at " + V(p) + ", step " +
                              (bot.Next < bot.Route.Count ? bot.Route[bot.Next].Kind + " " + bot.Route[bot.Next].Which : "-") + ", " + BeatName(bot.Beat) + (now - bot.LastHitAt < 4f ? ", hit by " + bot.LastHit : ""));
        }

        static Bot Find(ICharacterDriver driver) => driver == null ? null : bots.FirstOrDefault(b => b.Driver == driver);

        static void OnHit(ICharacterDriver driver, Component source, Vector3 push, float down)
        {
            var bot = Find(driver);
            if (bot == null || !bot.Running || bot.Done || root == null) return;
            string kind = "?";
            for (var t = source != null ? source.transform : null; t != null && t != root; t = t.parent)
                if (t.name.StartsWith("RC ", StringComparison.Ordinal)) kind = new string(t.name.Substring(3).Where(c => !char.IsDigit(c)).ToArray()).Trim();
            if (kind == "?" && source != null && source.GetComponentInParent<ICharacterDriver>() != null) kind = "another pawn";
            bot.Hits++;
            if (down > 0f) bot.Downs++;
            bot.LastHit = kind;
            bot.LastHitAt = Time.time;
            var p = Local(bot.Hips.position);
            hitRows.Append(string.Join(",", run + 1, bot.Index + 1, bot.Policy, N(Time.time - bot.Started), kind, N(down), N(push.magnitude), N(p.x), N(p.y), N(p.z), BeatName(RC.BeatAt(p.x, p.y, p.z)))).Append('\n');
            string key = kind + (down > 0f ? " (down)" : "");
            hitsBy[key] = (hitsBy.TryGetValue(key, out int n) ? n : 0) + 1;
        }

        static void OnFall(ICharacterDriver driver, KillVolume volume) => Fell(driver, volume.RespawnDelay, "kill volume");

        static void OnDrop(ICharacterDriver driver, FallDistanceRespawn rule) => Fell(driver, rule.RespawnDelay, "8 m drop");

        static void Fell(ICharacterDriver driver, float delay, string how)
        {
            var bot = Find(driver);
            if (bot == null || !bot.Running || bot.Done || bot.FallPending || root == null) return;
            float now = Time.time;
            int beat = bot.FootBeat;
            bot.Falls++;
            bot.FallsAt[beat] = (bot.FallsAt.TryGetValue(beat, out int n) ? n : 0) + 1;
            falls.Add(BeatName(beat) + " | " + how + " | " + (now - bot.LastHitAt < 4f ? "after a hit by " + bot.LastHit : "by itself") + " | " + bot.Policy);
            bot.FallPending = true;
            bot.RespawnQueued = false;
            bot.RespawnAt = now + delay;
            bot.FallRun = run;
        }

        static void Respawns(float now)
        {
            foreach (var bot in bots)
            {
                if (!bot.FallPending || bot.RespawnQueued || now < bot.RespawnAt) continue;
                bot.RespawnQueued = true;
                var b = bot;
                EditorApplication.delayCall += () => Respawn(b);
            }
        }

        static void Respawn(Bot bot)
        {
            if (!EditorApplication.isPlaying || stopping || bot.FallRun != run || !bot.FallPending || !bots.Contains(bot)) return;
            bot.Driver.Teleport(bot.Highest != null ? bot.Highest.SpotWorld(bot.Index % 6) : World(Spot(bot.Index)), root.rotation);
            bot.Driver.SetCommand(default);
            bot.FallPending = bot.RespawnQueued = bot.Held = false;
            bot.SettledAt = Time.time + .6f;
            bot.FootBeat = -1;
            WayFrom(bot, bot.HighestNumber);
        }

        static void OnCheckpoint(ICharacterDriver driver, Checkpoint checkpoint)
        {
            if (checkpoint == null || root == null) return;
            var bot = Find(driver);
            if (bot == null || !bot.Running || bot.Done) return;
            var course = checkpoint.GetComponent<CourseCheckpoint>();
            if (course == null || !course.transform.IsChildOf(root) || (bot.Highest != null && course.Number <= bot.HighestNumber)) return;
            bot.HighestNumber = course.Number;
            bot.Highest = course;
        }

        // ------------------------------------------------------------------ the body

        static Type pawnType;
        static PropertyInfo climbingInfo;

        static void FindClimbReader()
        {
            pawnType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ChessFight.RagdollLab.RagdollPawn")).FirstOrDefault(t => t != null);
            climbingInfo = pawnType != null ? pawnType.GetProperty("Climbing") : null;
            if (climbingInfo == null) throw new InvalidOperationException("RagdollPawn.Climbing not found");
        }

        static bool PawnClimbing(Bot bot) => bot.Pawn != null && (bool)climbingInfo.GetValue(bot.Pawn);

        static bool OnFeet(Bot bot)
        {
            if (Mathf.Abs(bot.Hips.linearVelocity.y) > 2.5f || (bot.Mini != null && bot.Mini.Down)) return false;
            int n = Physics.RaycastNonAlloc(bot.Hips.position + Vector3.up * .1f, Vector3.down, under, 1f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (under[i].collider.GetComponentInParent<ICharacterDriver>() == null) best = Mathf.Min(best, under[i].distance - .1f);
            return best < .5f;
        }

        static float F(double v) => (float)v;
        static Vector3 Local(Vector3 world) => root.InverseTransformPoint(world);
        static Vector3 World(Vector3 local) => root.TransformPoint(local);
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static string N(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "(" + N(v.x) + " " + N(v.y) + " " + N(v.z) + ")";
        static string BeatName(int beat) => beat >= 0 && beat < RC.BeatLabel.Length ? RC.BeatLabel[beat] : "(none)";

        static Vector3 Toward(Vector3 from, Vector3 to)
        {
            var d = Flat(to - from);
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.zero;
        }

        // ------------------------------------------------------------------ pictures

        static void Later(float after, string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            float at = Time.time + after;
            EditorApplication.CallbackFunction wait = null;
            wait = () =>
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= wait; return; }
                if (Time.time < at) return;
                EditorApplication.update -= wait;
                pictures.Enqueue(() => Picture(name, eye, target, fieldOfView));
            };
            EditorApplication.update += wait;
        }

        static void Picture(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            if (captureCamera == null || root == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            const int width = 1536, height = 1024;
            captureCamera.transform.SetPositionAndRotation(World(eye), Quaternion.LookRotation(World(target) - World(eye), Vector3.up));
            captureCamera.fieldOfView = fieldOfView;
            captureCamera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(captureCamera, request)) RenderPipeline.SubmitRenderRequest(captureCamera, request);
                else { captureCamera.targetTexture = texture; captureCamera.Render(); captureCamera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // ------------------------------------------------------------------ the report

        static void EndRun(float now)
        {
            foreach (var bot in bots)
            {
                bot.Running = false;
                bot.Driver.SetCommand(default);
                crossings.Add(new Crossing
                {
                    Run = run, Index = bot.Index, Policy = bot.Policy, Finished = bot.Done, Seconds = (bot.Done ? bot.FinishedAt : now) - bot.Started, Falls = bot.Falls, Hits = bot.Hits,
                    Downs = bot.Downs, Stuck = bot.Stuck, Flung = bot.Flung, Rang = bot.Rang, Rides = bot.Rides, Thrown = bot.Thrown, BeatTime = new Dictionary<int, float>(bot.BeatTime),
                    FallsAt = new Dictionary<int, int>(bot.FallsAt), WaitBy = new Dictionary<string, float>(bot.WaitBy),
                });
                if (!bot.Done) Note(bot, "never finished", Local(bot.Hips.position), now);
            }
            Log("Run " + (run + 1) + ": " + bots.Count(b => b.Done) + " of " + bots.Count + " through, " +
                string.Join(" ", bots.Where(b => b.Done).OrderBy(b => b.FinishedAt).Select(b => (b.Index + 1) + b.Policy.ToString().Substring(0, 1) + " " + N(b.FinishedAt - b.Started))));
        }

        static float Median(List<float> a)
        {
            if (a.Count == 0) return float.NaN;
            a.Sort();
            return a.Count % 2 == 1 ? a[a.Count / 2] : (a[a.Count / 2 - 1] + a[a.Count / 2]) * .5f;
        }

        static void Row(string what, List<Crossing> set)
        {
            if (set.Count == 0) return;
            var done = set.Where(c => c.Finished).Select(c => c.Seconds).ToList();
            Log("  " + what.PadRight(10) + " through " + done.Count + "/" + set.Count + (done.Count > 0 ? ", median " + N(Median(done)) + " s (" + N(done.Min()) + "-" + N(done.Max()) + ")" : "") +
                ", falls " + N(set.Average(c => (float)c.Falls)) + ", hits " + N(set.Average(c => (float)c.Hits)) + ", downs " + N(set.Average(c => (float)c.Downs)) + ", rang " +
                N(set.Average(c => (float)c.Rang)) + ", stuck " + set.Sum(c => c.Stuck) + ", flung " + set.Sum(c => c.Flung));
        }

        static void Finish()
        {
            Log("");
            Log("RESULTS: " + runs + " run(s) x " + botCount + " bots, seed " + seed + ", from CP" + from);
            Row("all", crossings);
            foreach (Policy policy in Enum.GetValues(typeof(Policy))) Row(policy.ToString(), crossings.Where(c => c.Policy == policy).ToList());
            Log("Beats (those who were there: median seconds in it, falls in all):");
            for (int b = 0; b < RC.BeatLabel.Length; b++)
            {
                int beat = b;
                var there = crossings.Where(c => c.BeatTime.ContainsKey(beat)).ToList();
                if (there.Count == 0) continue;
                Log("  " + BeatName(beat) + ": " + there.Count + " there, median " + N(Median(there.Select(c => c.BeatTime[beat]).ToList())) + " s (" + N(there.Min(c => c.BeatTime[beat])) + "-" +
                    N(there.Max(c => c.BeatTime[beat])) + "), falls " + there.Sum(c => c.FallsAt.TryGetValue(beat, out int n) ? n : 0));
            }
            Log("Waits (mean seconds of those who waited there): " + string.Join(", ", crossings.SelectMany(c => c.WaitBy).GroupBy(w => w.Key).OrderBy(g => g.Key).Select(g => g.Key + " " + N(g.Average(w => w.Value)) + " (" + g.Count() + ")")));
            Log("Devices: drums turned " + string.Join("/", drums.Select(d => d.Turns)) + " (ejected " + drums.Sum(d => d.Ejected) + "); pedals blew " + string.Join("/", pedals.Select(p => p.Blown)) +
                " (lifted " + pedals.Sum(p => p.Lifted) + "); leaves flipped " + string.Join("/", leaves.Select(l => l.Flips)) + " (flung " + leaves.Sum(l => l.Flung) + ", swatted " + leaves.Sum(l => l.Swatted) +
                "); bells swung " + string.Join("/", bells.Select(b => b.Rings + (b.IsTrue ? "" : "x"))) + " (x: cracked; ringers thrown on " + bells.Sum(b => b.Ringers) + ", back " +
                bells.Sum(b => b.Kicked) + ", struck by the wave " + bells.Sum(b => b.Struck) + "); pipes blew " + pipes.Blown + " off the screen; wax dripped on " + wax.Dripped + ", wicks threw " + wax.Thrown);
            Log("Falls: " + falls.Count);
            foreach (var g in falls.GroupBy(f => f).OrderByDescending(g => g.Count())) Log("  " + g.Count() + " x " + g.Key);
            Log("Hits: " + string.Join(", ", hitsBy.OrderByDescending(h => h.Value).Select(h => h.Key + " " + h.Value)));
            Log("Anomalies: " + anomalies.Count);
            foreach (string a in anomalies) Log("  " + a);
            foreach (string e in errors.Select(e => e.Split('\n')[0]).Distinct()) Log("ERROR logged in Play: " + e);
            var rows = new StringBuilder("run,bot,policy,finished,seconds,falls,hits,downs,stuck,flung,rang,thrown\n");
            var beats = new StringBuilder("run,bot,policy,beat,seconds,falls\n");
            foreach (var c in crossings)
            {
                rows.Append(string.Join(",", c.Run + 1, c.Index + 1, c.Policy, c.Finished ? 1 : 0, N(c.Seconds), c.Falls, c.Hits, c.Downs, c.Stuck, c.Flung, c.Rang, c.Thrown)).Append('\n');
                foreach (var b in c.BeatTime) beats.Append(string.Join(",", c.Run + 1, c.Index + 1, c.Policy, BeatName(b.Key), N(b.Value), c.FallsAt.TryGetValue(b.Key, out int n) ? n : 0)).Append('\n');
            }
            File.WriteAllText(Path.Combine(Folder, "crossings.csv"), rows.ToString());
            File.WriteAllText(Path.Combine(Folder, "beats.csv"), beats.ToString());
            File.WriteAllText(Path.Combine(Folder, "trace.csv"), trace.ToString());
            File.WriteAllText(Path.Combine(Folder, "hits.csv"), hitRows.ToString());
            Log("Bot test result: " + (errors.Count == 0 ? "DONE" : "DONE with " + errors.Count + " errors in Play") + " (bot proxies)");
            CourseSkills.PawnRush = false;
            StopPlay(errors.Count == 0 ? 0 : 1);
        }

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            Debug.Log("[ChapelBots] " + value);
        }

        static void StopPlay(int code)
        {
            stopping = true;
            Application.logMessageReceived -= OnLog;
            YardKit.HitGiven -= OnHit;
            KillVolume.Entered -= OnFall;
            FallDistanceRespawn.Fell -= OnDrop;
            Checkpoint.Reached -= OnCheckpoint;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, code);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}
