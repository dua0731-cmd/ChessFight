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
    // R1131: bots cross the Royal Chapel (Late_3-6_RoyalChapel, v4 of 12-24) alone in Play Mode, from the entry balcony to the
    // gate, to measure the grey box: how long each part takes and where people fall, wait and jam. The lifecycle and the
    // bodies are the wardrobe's (RoyalWardrobeBotTest); real ragdoll pawns with Pawn Rush's movement and the 8 m drop rule, in
    // three tempers:
    //   Run      no sprint, no timing: goes at every device as it comes, leaps for a censer where it sees it, changes dishes only for a much
    //            better one, and on the bridge of light runs for whatever pane is lit ahead (after two falls it learns to read
    //            the window)
    //   Sprint   sprints whenever the stamina holds, hops on from dish to dish
    //   Careful  runs, sprints where it counts, changes drum when its own is busy
    // Over the font each bot sets out one of three ways by its number and the run - the outer ring round to the stair, the
    // inner ring back to it, or the angel's basin to wait for the jet - and takes whatever dish it can reach that looks quicker
    // by what a player sees: which way it goes round, and its candles when it is about to turn. The water kills: it starts
    // again from the entry. On the bridge of light the two that read the window go by
    // RoyalChapelLightPlan. Every other place and moment they decide by is RoyalChapelRules' or what a player sees of a device
    // (its phase, its lamp).
    //   -executeMethod ChessFight.PawnRush.Editor.RoyalChapelBotTest.RunBatch
    //   -chapelBots n (12)   -chapelSeconds n (300, each run's limit)   -chapelRuns n (2)   -chapelSeed n (7; each run one more)
    //   -chapelFrom n (0: CP n)   -chapelSplit n (half of the bots, two in every four, start from CP n: one short run
    //   measures both halves of the course)   -chapelNoCapture
    //   -chapelJet: no run; five pawns are dropped into the font's water one after another - each one life, the fifth sends the
    //               jet up - and then pawns are put round the angel just before its jet, to see where it puts each down
    // Results: Logs/RoyalChapelBots (bots.txt, crossings.csv, beats.csv, hits.csv, trace.csv, hops.csv: every jump over the font, how far
    // it had to go and went, flings.txt: whoever was thrown and the first jumps that fell short, *.png).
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
        enum Step { Pass, Font, Drum, Pipes, Trumpets, Light, Censers }

        struct Node
        {
            public Step Kind;
            public Vector3 At;
            public float Reach;
            public int Which;
        }

        sealed class Bot
        {
            public int Index, Team, From;
            public Policy Policy;
            public GameObject Body;
            public ICharacterDriver Driver;
            public IMiniGamePawn Mini;
            public Component Pawn;
            public Rigidbody Hips;
            public readonly List<Node> Route = new List<Node>();
            public int Next, Pick = -1, HighestNumber, Beat = -1, FootBeat = -1, FallRun, HopTo = NoHop, LastDish = -1, Fancy = NoHop, OnPipe = -1, Shun = -1;
            public bool Running, Done, Feet, Waiting, Grab, Held, FallPending, RespawnQueued, HopFast, Flew;
            public float Started, FinishedAt, RespawnAt, LastJump = -9f, PressSince = -1f, CheckTime, LastHitAt = -9f, ReleasedAt = -9f, SettledAt, WaitSince = -1f, OpenHandsUntil = -9f, Perch, BasinSince = -1f;
            public Vector3 CheckAt, Was, Carry;
            // The hop it is on (hops.csv): when it jumped, off what, from where and how fast, and how long it reckoned with.
            public float HopAt = -1f, HopAfter;
            public int HopOff, HopFor;
            public Vector3 HopFrom, HopNeed, HopSpeed;
            public string LastHit, WaitKind;
            public CourseCheckpoint Highest;
            public int Falls, Hits, Downs, Stuck, Flung, Thrown, Hops;
            // Its last two seconds, for flings.txt (Remember).
            public Collider[] Parts;
            public Rigidbody[] Bodies;
            public readonly Queue<string> Memory = new Queue<string>();
            public float RememberedAt = -9f, Impulse, FlungAt = -9f, AfterAt = -1f;
            public string ImpulseBy;
            public int AfterLines;
            public readonly Dictionary<int, float> BeatTime = new Dictionary<int, float>(), CpAt = new Dictionary<int, float>();
            public readonly Dictionary<int, int> FallsAt = new Dictionary<int, int>();
            public readonly Dictionary<string, float> WaitBy = new Dictionary<string, float>();
        }

        sealed class Crossing
        {
            public int Run, Index, From, Falls, Hits, Downs, Stuck, Flung, Thrown, Hops, Way;
            public Policy Policy;
            public bool Finished, Flew;
            public float Seconds;
            public Dictionary<int, float> BeatTime, CpAt;
            public Dictionary<int, int> FallsAt;
            public Dictionary<string, float> WaitBy;
        }

        // Where a hop is meant to come down: a dish's number, or one of these.
        const int NoHop = -1, ToLanding = -2, ToBasin = -3;

        static readonly List<Bot> bots = new List<Bot>();
        static readonly List<Crossing> crossings = new List<Crossing>();
        static readonly List<string> errors = new List<string>(), anomalies = new List<string>(), falls = new List<string>();
        static readonly Dictionary<string, int> hitsBy = new Dictionary<string, int>();
        static readonly StringBuilder trace = new StringBuilder(), hops = new StringBuilder(), hitRows = new StringBuilder(), flings = new StringBuilder();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static readonly Dictionary<int, CourseCheckpoint> checkpoints = new Dictionary<int, CourseCheckpoint>();
        static readonly RaycastHit[] under = new RaycastHit[16];
        static PawnRushSection section;
        static Transform root;
        static ChapelDrum[] drums;
        static ChapelPipe[] pipes;
        static ChapelTrumpets trumpets;
        static ChapelFont font;
        static ChapelWax wax;
        static RoyalChapelLightPlan running, sprinting;    // the ways over the bridge of light for this run's shutters
        static int planned = -1;
        static Camera captureCamera;
        static int phase, run, runs, seed, firstSeed, botCount, from, split, volley, volleyStage, carried, stood, kicked, fellShort;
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
            File.WriteAllText(Path.Combine(Folder, Report), "Royal Chapel bot test (R1131): ragdoll pawns cross the chapel from the entry to the gate in Play Mode (" +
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
        static bool JetOnly => Array.IndexOf(Environment.GetCommandLineArgs(), "-chapelJet") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                phase = run = volley = volleyStage = carried = stood = kicked = fellShort = 0;
                bots.Clear(); crossings.Clear(); errors.Clear(); anomalies.Clear(); falls.Clear(); hitsBy.Clear(); trace.Clear(); hops.Clear(); hitRows.Clear(); flings.Clear(); pictures.Clear(); checkpoints.Clear();
                hitRows.Append("run,bot,policy,t,kind,down,push,x,y,z,beat\n");
                trace.Append("bot,policy,t,x,y,z,beat,step,feet,waiting,stamina,climbing,run\n");
                nextTrace = lastTick = 0f;
                blewAt = -1f;
                fountain.Clear();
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
                        phase = JetOnly ? 6 : 1;
                        return;
                    case 4:
                        JetTrial();
                        return;
                    case 6:
                        LifeTrial(now);
                        return;
                    case 1:
                        if (now < startAt)
                        {
                            Settling(now);
                            return;
                        }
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
            split = Mathf.Clamp(Arg("-chapelSplit", 0), 0, RC.CheckpointZ.Length - 1);
            firstSeed = seed;
            Log(runs + " run(s), " + botCount + " bots, seed " + seed + ", from CP" + from + (split > from ? " and half of them from CP" + split : "") + ", each run at most " + runLimit + " s");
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
            pipes = root.GetComponentsInChildren<ChapelPipe>(true).OrderBy(b => b.Index).ToArray();
            trumpets = root.GetComponentInChildren<ChapelTrumpets>(true);
            font = root.GetComponentInChildren<ChapelFont>(true);
            wax = root.GetComponentInChildren<ChapelWax>(true);
            if (drums.Length != RC.DrumCount || pipes.Length != RC.PipeCount || font == null || wax == null || trumpets == null)
                throw new InvalidOperationException("the chapel's devices are not all there");
            Log("checkpoints " + string.Join(" ", checkpoints.Keys.OrderBy(k => k).Select(k => "CP" + k)));
            // Where bots that are through stand: off the course, behind the entry.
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
            foreach (var bot in bots) if (bot.Hips != null) Remember(bot, Local(bot.Hips.position), 0f, 0f);
        }

        static Bot Make(int i, GameObject body)
        {
            var bot = new Bot { Index = i, Team = i % 2 == 0 ? Teams.White : Teams.Black, Body = body, Driver = body.GetComponentInChildren<ICharacterDriver>(), Policy = (Policy)(i % 3) };
            bot.Mini = bot.Driver as IMiniGamePawn;
            bot.Hips = bot.Driver != null && bot.Driver.FollowTarget != null ? bot.Driver.FollowTarget.GetComponent<Rigidbody>() : null;
            return bot;
        }

        // The round's start on the entry balcony: each team three across, white to the west.
        static Vector3 Spot(int index)
        {
            int k = index / 2;
            float x = 1.3f * (1 + k % 3), z = k < 3 ? 3.6f : 1.6f;
            return new Vector3(index % 2 == 0 ? -x : x, F(RC.Ground), z);
        }

        static int StartOf(int index) => split > from && index % 4 >= 2 ? split : from;

        static void PlaceAll()
        {
            // Each run is another round: its own seed, every device back as it was.
            seed = firstSeed + run;
            var rng = new System.Random(seed * 7919 + run * 131);
            if (run > 0) section.Configure(Slot, seed, TeamSize, ObstacleClock.Now);
            int shutters = RC.ShutterPattern(seed) * 2 + (RC.ShutterWay(seed) > 0 ? 1 : 0);
            if (planned != shutters)
            {
                planned = shutters;
                running = new RoyalChapelLightPlan(RC.ShutterPattern(seed), RC.ShutterWay(seed), RC.RunSpeed, .2);
                sprinting = new RoyalChapelLightPlan(RC.ShutterPattern(seed), RC.ShutterWay(seed), RC.SprintSpeed, .4);
            }
            for (int i = 0; i < bots.Count; i++)
            {
                var old = bots[i];
                var bot = bots[i] = Make(i, old.Body);
                bot.Pawn = old.Pawn;
                if (bots.Count == 1) bot.Policy = (Policy)(run % 3);
                bot.HighestNumber = bot.From = StartOf(i);
                bot.Highest = checkpoints.TryGetValue(bot.From, out var cp) ? cp : null;
                bot.Driver.Teleport(bot.From == 0 || cp == null ? World(Spot(i)) : cp.SpotWorld(i % 6), cp != null ? cp.transform.rotation : root.rotation);
                bot.Driver.SetCommand(default);
                WayFrom(bot, bot.From);
            }
            startAt = Time.time + SettleSeconds + (float)rng.NextDouble() * 3f;
        }

        // Whoever will not stand still where it was put: once a start.
        static void Settling(float now)
        {
            foreach (var bot in bots)
            {
                if (bot.Hips == null || bot.Flung > 0) continue;
                Remember(bot, Local(bot.Hips.position), now, bot.Hips.linearVelocity.magnitude);
                if (bot.Hips.linearVelocity.magnitude < 5f) continue;
                bot.Flung = 1;
                Recall(bot, now, bot.Hips.linearVelocity.magnitude, "thrown before the start");
                Note(bot, "thrown before the start: " + N(bot.Hips.linearVelocity.magnitude) + " m/s, " + N(startAt - now) + " s to go", Local(bot.Hips.position), now);
            }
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
            Log("Run " + (run + 1) + " started (clock " + ObstacleClock.Now.ToString("0.0", CultureInfo.InvariantCulture) + ", seed " + seed + ": shutters " + RC.ShutterPattern(seed) +
                (RC.ShutterWay(seed) > 0 ? "+" : "-") + ", score " + RC.ScoreOf(seed) + ")");
            if (run > 0 || NoCapture) return;
            Vector3 In(RC.Turned f, double right, double on, double y)
            {
                f.To(right, on, out double x, out double z);
                return new Vector3(F(x), F(y), F(z));
            }
            void Shots(string name, Vector3 eye, Vector3 target, float view, params float[] times)
            {
                foreach (float at in times) Later(at, "bots_" + at.ToString("000") + "s_" + name, eye, target, view);
            }
            Vector3 fontEye = new Vector3(-9.5f, 8.5f, 5.5f), fontAt = new Vector3(1.5f, -1.5f, F(RC.FontZ) + 1f);
            Vector3 lightEye = In(RC.LightFrame, 1, -4.5, RC.GalleryY + 4), lightAt = In(RC.LightFrame, 0, 22, RC.GalleryY + 1), sideEye = new Vector3(2f, 17f, 50f), sideAt = In(RC.LightFrame, 0, 19, RC.GalleryY - 1);
            Vector3 organEye = In(RC.OrganFrame, 4, -9, RC.NaveY + 6), organAt = In(RC.OrganFrame, 0, 2, 1.5), hornEye = new Vector3(-13f, 9.5f, 71f), hornAt = new Vector3(-26f, 5.5f, 73.5f);
            Vector3 swingEye = new Vector3(-20.5f, 11f, 97f), swingAt = new Vector3(-1f, 8f, 103f), wayEye = In(RC.BridgeFrame, 0, -4.2, RC.GalleryY + 3.4), wayAt = In(RC.BridgeFrame, 0, 14, RC.GalleryY + 1.2);
            if (from == 0)
            {
                Shots("font", fontEye, fontAt, 72f, 3f, 6f, 10f, 15f, 21f, 28f);
                Shots("drums", new Vector3(-4f, F(RC.LoftY) + 5f, F(RC.NorthZ0) + .8f), new Vector3(1f, F(RC.LoftY), F(RC.ScreenZ)), 75f, 18f, 30f, 42f);
                Shots("chute", In(RC.ChuteFrame, 3.5, -3, RC.LoftY + 5), In(RC.ChuteFrame, 0, 18, RC.NaveY), 70f, 30f, 42f, 54f);
                Shots("organ", organEye, organAt, 72f, 45f, 60f, 75f);
                Shots("light", lightEye, lightAt, 68f, 60f, 75f, 90f);
                Shots("nave", sideEye, sideAt, 75f, 60f, 75f, 90f, 105f, 120f);
                Shots("trumpets", hornEye, hornAt, 70f, 50f, 65f, 80f);
                Shots("censers", swingEye, swingAt, 75f, 95f, 110f, 125f, 140f);
            }
            if (from >= 3 && from <= 5 || split >= 3 && split <= 5)
            {
                Shots("trumpets", hornEye, hornAt, 70f, 2f, 5f, 9f);
                Shots("censers", swingEye, swingAt, 75f, 24f, 32f, 40f);
                Shots("way", wayEye, wayAt, 75f, 28f, 36f);
                Shots("light", lightEye, lightAt, 68f, 3f, 8f, 14f, 20f);
                Shots("nave", sideEye, sideAt, 75f, 6f, 11f, 17f, 24f);
            }
        }

        // ------------------------------------------------------------------ the jet's trial

        // Five pawns dropped into the open water one after another: each is one life however many limbs go in, four leave the
        // angel still, the fifth sends its jet up, and that spends them.
        static readonly List<string> fountain = new List<string>();     // what went wrong
        const float DropPause = 1.2f;

        static void LifeTrial(float now)
        {
            if (volleyStage == 0) startAt = now;
            float since = now - startAt;
            if (volleyStage < RC.JetSouls)
            {
                if (since < volleyStage * DropPause) return;
                Heard();
                var bot = bots[volleyStage % bots.Count];
                bot.Driver.SetCommand(default);
                bot.Driver.Teleport(World(OpenWater()), root.rotation * Quaternion.Euler(0f, 70f * volleyStage, 0f));
                volleyStage++;
                return;
            }
            if (volleyStage == RC.JetSouls)
            {
                if (since < volleyStage * DropPause) return;
                Heard();
                if (font.Phase != RC.JetRising || font.Souls != RC.JetSouls) fountain.Add("after " + RC.JetSouls + " lives the jet is in phase " + font.Phase + " with " + font.Souls);
                volleyStage++;
                return;
            }
            if (since < volleyStage * DropPause + F(RC.JetWarn + RC.JetBlow)) return;
            if (font.Blows != 1 || font.Souls != 0 || font.Phase != RC.JetRest) fountain.Add("then it blew " + font.Blows + " time(s), " + font.Souls + " lives left, phase " + font.Phase);
            foreach (string wrong in fountain) Log("FAIL lives: " + wrong);
            Log("Lives: " + (fountain.Count == 0 ? "PASS - of five pawns dropped into the water each counted once, four left the angel still, the fifth sent its jet up" : "FAIL"));
            volleyStage = 0;
            phase = 4;
        }

        // As many lives as have been dropped, the angel still until the fifth.
        static void Heard()
        {
            if (font.Drowned != volleyStage) fountain.Add(volleyStage + " pawn(s) dropped in, " + font.Drowned + " lives counted");
            if (volleyStage < RC.JetSouls && font.Phase != RC.JetRest) fountain.Add("the jet rises after " + volleyStage);
        }

        // Over the pool where no dish comes for a second.
        static Vector3 OpenWater()
        {
            double t = ObstacleClock.Now;
            var best = Vector3.zero;
            float room = 0f;
            for (int a = 0; a < 360; a += 10)
                foreach (double r in new[] { 6.5, 10.2 })
                {
                    if (r > 10 && a > 75 && a < 285) continue;
                    RC.FontPoint(a, r, out double x, out double z);
                    var at = new Vector3(F(x), F(RC.DishTop) + .2f, F(z));
                    float near = 99f;
                    for (int k = 0; k < RC.DishCount; k++)
                        for (double u = 0; u <= 1; u += .25) near = Mathf.Min(near, Flat(DishAt(k, t + u) - at).magnitude);
                    if (near <= room) continue;
                    room = near;
                    best = at;
                }
            return best;
        }

        // Volleys of pawns put round the angel a second before its jet, so many of them, the first `turn` degrees from north,
        // `radius` from its middle; some run at it (and keep the key pressed in the air), some dive into it as it comes, some
        // have been knocked down.
        static readonly (string what, int count, float turn, float radius, bool runs, bool down, bool dives)[] volleys =
        {
            ("standing off the angel", 4, 0f, 1.05f, false, false, false), ("against its plinth", 4, 0f, .62f, false, false, false), ("the same, between", 4, 45f, .62f, false, false, false),
            ("running at it", 4, 0f, .9f, true, false, false), ("diving at it", 4, 0f, 1.35f, true, false, true), ("knocked down", 4, 0f, 1.05f, false, true, false),
            ("all at once", MostBots, 0f, 1.15f, true, false, false),
        };

        static float blewAt = -1f;      // when the jet came up last

        static void JetTrial()
        {
            // The checks light the candles themselves here (ChapelFont.Pay), all five at once.
            if (font.Phase == RC.JetBlowing && blewAt < 0f) blewAt = Time.time - font.Since;
            double until = font.Phase == RC.JetRising ? RC.JetWarn - font.Since : 99, since = blewAt >= 0f ? Time.time - blewAt : 99;
            if (volley >= volleys.Length)
            {
                foreach (string e in errors.Select(e => e.Split('\n')[0]).Distinct()) Log("ERROR logged in Play: " + e);
                bool ok = carried == stood && errors.Count == 0 && fountain.Count == 0;
                Log("Jet trial result: " + (ok ? "PASS" : "FAIL") + " - of " + stood + " pawns " + carried + " came down on the north balcony");
                CourseSkills.PawnRush = false;
                StopPlay(ok ? 0 : 1);
                return;
            }
            var v = volleys[volley];
            int count = Mathf.Min(v.count, bots.Count);
            float Angle(int i) => v.turn + 360f / count * i;
            Vector3 Out(int i) => Quaternion.Euler(0f, Angle(i), 0f) * Vector3.forward;
            if (volleyStage == 0)
            {
                if (font.Phase == RC.JetRest && font.Souls == 0)
                {
                    blewAt = -1f;
                    font.Pay(RC.JetSouls);
                }
                if (until > 1.2) return;
                for (int i = 0; i < bots.Count; i++)
                {
                    bots[i].Driver.SetCommand(default);
                    if (i < count) bots[i].Driver.Teleport(World(new Vector3(F(RC.FontX), F(RC.BasinTop), F(RC.FontZ)) + Out(i) * v.radius), root.rotation * Quaternion.LookRotation(-Out(i)));
                    else bots[i].Driver.Teleport(World(new Vector3(-11f + 2f * i, 0f, -40f)), root.rotation);
                    bots[i].Was = Vector3.zero;
                }
                volleyStage = 1;
                return;
            }
            for (int i = 0; i < count; i++)
            {
                var bot = bots[i];
                var move = v.runs && (until < .6 || since < 1.6) ? root.TransformDirection(-Out(i)) : Vector3.zero;
                bool dive = v.dives && volleyStage == 1 && until < .3 && bot.Mini != null && !bot.Mini.Diving;
                bot.Driver.SetCommand(new CharacterCommand { Move = move, Shove = dive, Aim = root.TransformDirection(-Out(i)) });
                if (v.down && volleyStage == 1 && until < .5 && bot.Mini != null && !bot.Mini.Down) (bot.Driver as IHitReceiver)?.ApplyHit(Vector3.up * .5f, 2f, 0f, true);
                bot.Was.y = Mathf.Max(bot.Was.y, Local(bot.Hips.position).y);   // how high it flew
            }
            if (volleyStage == 1)
            {
                if (since < 1) volleyStage = 2;
                return;
            }
            if (since < 2.7) return;
            var lines = new List<string>();
            for (int i = 0; i < count; i++)
            {
                var p = Local(bots[i].Hips.position);
                string where = p.y > RC.LoftY - .2 && p.z > RC.NorthZ0 - .3 ? "over" : p.y > RC.RimY - .2 ? "RIM" : "WATER";
                stood++;
                if (where == "over") carried++;
                lines.Add(N(Angle(i)) + ": " + where + " " + V(p) + " top " + N(bots[i].Was.y) + (bots[i].Mini != null && bots[i].Mini.Down ? " DOWN" : ""));
            }
            Log("Jet, " + count + " " + v.what + " (" + N(v.radius) + " m out) - " + string.Join("; ", lines));
            volley++;
            volleyStage = 0;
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
            bot.HopTo = NoHop;
            float spread = Spread(bot);
            void Down(double on, float reach)
            {
                RC.ChuteFrame.To(spread * 1.2, on, out double x, out double z);
                Pass(bot, x, RC.ChuteY(on), z, reach);
            }
            if (cp <= 0) Add(bot, Step.Font);
            if (cp <= 1)
            {
                int drum = bot.Index % RC.DrumCount;
                Pass(bot, Mathf.Clamp(F(RC.DrumX[drum]) + spread * .5f, F(RC.NorthX0) + 1f, F(RC.DoorX1) - 1f), RC.LoftY, RC.RoomZ1 + .9, 1f);
                Add(bot, Step.Drum, drum);
                Down(-.5, 1f);
                Down(RC.ChuteRun / 2, 1.2f);
                Down(RC.ChuteRun + 1, 1.4f);
            }
            if (cp <= 2)
            {
                RC.OrganFrame.To(spread * 2.2, -2, out double x, out double z);
                Pass(bot, x, RC.NaveY, z, 1f);
                Add(bot, Step.Pipes);
            }
            if (cp <= 3) Add(bot, Step.Trumpets);
            if (cp <= 4) Pass(bot, -27 + spread * .4, RC.GalleryY, 59, 1f);
            if (cp <= 5) Add(bot, Step.Light);
            if (cp <= 6)
            {
                Pass(bot, 1.2 + spread * .5, RC.GalleryY, 82.6, 1.2f);
                Add(bot, Step.Censers);
            }
            Pass(bot, RC.AltarX + spread * .8, RC.AltarY, RC.StairsZ0 - .5, 1f);
            Pass(bot, RC.AltarX + spread * .6, RC.ExitY, RC.ExitZ - .4, .1f);
        }

        // ------------------------------------------------------------------ driving

        static void Drive(float now, float dt)
        {
            bool tracing = now >= nextTrace;
            if (tracing) nextTrace = now + TraceStep;
            foreach (var bot in bots)
            {
                if (!bot.Running || bot.Hips == null || bot.Done) { if (bot.Done) bot.Driver.SetCommand(default); continue; }
                if (bot.FallPending) { bot.Driver.SetCommand(default); continue; }
                var p = Local(bot.Hips.position);
                // Balanced on an edge with its hips past it, the ray under them finds nothing: still there after a moment it is
                // on its feet all the same (bots stood for good on the font's rim and on the entry balcony's lip).
                bool floor = OnFeet(bot), hangs = PawnClimbing(bot) || (bot.Mini != null && (bot.Mini.Down || bot.Mini.Held(0) != null || bot.Mini.Held(1) != null));
                bot.Perch = floor || hangs || Mathf.Abs(bot.Hips.linearVelocity.y) > .3f ? 0f : bot.Perch + dt;
                bot.Feet = floor || bot.Perch > .3f;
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
                if (step == Step.Pass) jump |= Unstick(bot, dir, now);
                if (bot.Waiting && bot.WaitKind != null) bot.WaitBy[bot.WaitKind] = (bot.WaitBy.TryGetValue(bot.WaitKind, out float w) ? w : 0f) + dt;
                if (jump && now - bot.LastJump < .45f) jump = false;
                if (jump) bot.LastJump = now;
                bool sprint = Sprinting(bot, step);
                var move = root.TransformDirection(Vector3.ClampMagnitude(Flat(dir), 1f));
                var aim = move.sqrMagnitude > 1e-4f ? move.normalized : root.forward;
                bot.Driver.SetCommand(new CharacterCommand { Move = move, Sprint = sprint, Jump = jump, Grab = bot.Grab, Aim = aim });
                Watch(bot, p, now);
                HopEnds(bot, p, now);
                bot.Was = p;
                if (tracing)
                    trace.Append(string.Join(",", bot.Index + 1, bot.Policy, N(now - bot.Started), N(p.x), N(p.y), N(p.z), bot.Beat, step, bot.Feet ? 1 : 0, bot.Waiting ? bot.WaitKind : "",
                                             bot.Mini != null ? N(bot.Mini.Stamina01) : "", PawnClimbing(bot) ? 1 : 0, run + 1)).Append('\n');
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
            // Nobody sprints about on a dish, a pipe, a trumpet or a censer - but for a hop at a sprint.
            if (step == Step.Font || step == Step.Censers) return bot.HopFast;
            if (bot.Policy == Policy.Run || step == Step.Pipes || step == Step.Trumpets) return false;
            if (step == Step.Light) return Fast(bot);
            if (bot.Policy == Policy.Sprint) return true;
            return step == Step.Pass;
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
                case Step.Font: return Font(bot, p, now, ref dir, ref jump);
                case Step.Pipes: return Pipes(bot, p, now, ref dir, ref jump);
                case Step.Trumpets: return Trumpets(bot, p, now, ref dir, ref jump);
                case Step.Light: return Light(bot, p, now, ref dir);
                case Step.Censers: return Censers(bot, p, now, ref dir, ref jump);
                default:
                    if (bot.Next < bot.Route.Count - 1 && Flat(node.At - p).magnitude < node.Reach) return false;
                    dir = Toward(p, node.At);
                    return true;
            }
        }

        // ---- ① the font

        // Which way it sets out over the font: 0 the outer ring round to the stair, 1 the inner ring back to it, 2 the angel's
        // basin - every temper gets each, and each run changes them round.
        static int FontWay(Bot bot) => (bot.Index + bot.Index / 3 + run) % 3;

        static Vector3 DishAt(int k, double t)
        {
            RC.DishPoint(t, seed, k, out double x, out double z);
            return new Vector3(F(x), F(RC.DishTop), F(z));
        }

        // How a point of dish k moves: with the dish's middle, and round it.
        static Vector3 DishDrift(int k, Vector3 p)
        {
            if (k < 0) return Vector3.zero;
            double t = ObstacleClock.Now;
            float w = F(RC.DishAtTime(t, seed, k).Rate) * Mathf.Deg2Rad;
            var off = Flat(p - DishAt(k, t));
            return (DishAt(k, t + .02) - DishAt(k, t - .02)) / .04f + new Vector3(off.z, 0f, -off.x) * w;
        }

        // Which way to run now, off a floor that moves at `drift`, to come down where `place` will be then; how long it takes.
        static Vector3 Meet(Vector3 p, Vector3 drift, float speed, Func<double, Vector3> place, out float after)
        {
            double t = ObstacleClock.Now;
            var need = Vector3.zero;
            after = .8f;
            for (int i = 0; i < 7; i++)
            {
                need = Flat(place(t + after) - p) - drift * after;
                after = Mathf.Clamp(need.magnitude / speed, .1f, 3f);
            }
            return need;
        }

        // A jump off a dish is Flight seconds in the air and goes this far, at a run and at a sprint, over and above the floor's own
        // way (a pawn keeps the speed of what it stood on) - as hops.csv measured them, 12-23.
        const float Flight = .6f, LeapRun = 1.9f, LeapSprint = 2.35f, Falls = 12.8f;

        // Off dish `on` (NoHop: the balcony, ToBasin: the basin) to a target of radius `wide`: whether running to the edge and
        // jumping there comes down on it, which way, how far on the edge is and how long it all takes. `sloppy` thinks it
        // reaches a little further than it does, a negative one leaves itself room.
        static bool Reaches(Vector3 p, int on, Func<double, Vector3> place, float wide, float sloppy, bool fast, out Vector3 way, out float edge, out float after)
        {
            double t = ObstacleClock.Now;
            float speed = F(fast ? RC.SprintSpeed : RC.RunSpeed), r = F(on == ToBasin ? RC.BasinR : RC.DishR), along = 1f;
            Vector3 drift = DishDrift(on, p), need = Vector3.zero, off = on == NoHop ? Vector3.zero : Flat(p - (on == ToBasin ? new Vector3(F(RC.FontX), 0f, F(RC.FontZ)) : DishAt(on, t)));
            way = Vector3.zero;
            edge = 0f;
            after = Flight + .3f;
            float runup = 0f;
            for (int i = 0; i < 6; i++)
            {
                need = Flat(place(t + after) - p) - drift * after;
                way = need.normalized;
                if (on == NoHop) edge = way.z > .2f ? (F(RC.BalconyZ1) - p.z) / way.z : 9f;
                else
                {
                    along = Vector3.Dot(off, way);
                    edge = Mathf.Sqrt(Mathf.Max(0f, r * r - (off.sqrMagnitude - along * along))) - along;
                }
                runup = Mathf.Max(0f, edge - .15f);
                after = Mathf.Clamp(runup / speed + Flight, Flight, 4f);
            }
            // Not through the angel.
            if (on == ToBasin && along < .1f) return false;
            return need.magnitude <= runup + (fast ? LeapSprint : LeapRun) + wide + sloppy;
        }

        // In the air: towards where the target will be when it comes down, at full pace unless that is more than it takes.
        static Vector3 Steer(Bot bot, Vector3 p, Func<double, Vector3> place)
        {
            float vy = bot.Hips.linearVelocity.y, over = p.y - F(RC.DishTop + RC.PawnHips);
            float left = Mathf.Max(.08f, (vy + Mathf.Sqrt(Mathf.Max(0f, vy * vy + 2f * Falls * over))) / Falls);
            var need = Flat(place(ObstacleClock.Now + left) - p) - bot.Carry * left;
            return need.magnitude < .3f ? need : Vector3.ClampMagnitude(need * 1.6f / (left * F(bot.HopFast ? RC.SprintSpeed : RC.RunSpeed)), 1f);
        }

        // Go for it if it can be reached, and jump at the edge; true while it goes.
        static bool Hop(Bot bot, Vector3 p, int on, int to, Func<double, Vector3> place, float wide, float sloppy, ref Vector3 dir, ref bool jump, bool fast = false)
        {
            if (!Reaches(p, on, place, wide, sloppy, fast, out var way, out float edge, out float after)) return false;
            dir = way;
            bot.HopFast = fast;
            if (edge < .2f && bot.Feet)
            {
                jump = true;
                bot.HopTo = to;
                bot.Carry = DishDrift(on, p);
                if (bot.HopAt < 0f)
                {
                    bot.HopAt = Time.time;
                    bot.HopAfter = after;
                    bot.HopOff = on;
                    bot.HopFor = to;
                    bot.HopFrom = p;
                    bot.HopNeed = Flat(place(ObstacleClock.Now + after) - p) - bot.Carry * after;
                    bot.HopSpeed = root.InverseTransformDirection(bot.Hips.linearVelocity) - bot.Carry;
                }
            }
            return true;
        }

        // How a hop ended: on its feet somewhere, or in the water. Both speeds are over the floor's own.
        static void HopEnds(Bot bot, Vector3 p, float now)
        {
            if (bot.HopAt < 0f || now - bot.HopAt < .3f) return;
            bool drowned = p.y < RC.DishTop - .25;
            if (!bot.Feet && !drowned && !bot.FallPending && now - bot.HopAt < 3f) return;
            RC.FontPolar(p.x, p.z, out _, out double r);
            int on = RC.DishAt(ObstacleClock.Now, seed, p.x, p.z);
            string end = drowned || bot.FallPending ? "water" : on >= 0 ? on == bot.HopFor ? "there" : on == bot.HopOff ? "back" : "dish" : r < RC.BasinR + .4 ? "basin" : r > RC.LandingIn - .3 ? "land" : "edge";
            var to = bot.HopFor >= 0 ? DishAt(bot.HopFor, ObstacleClock.Now) : bot.HopFor == ToLanding ? LandingFor(p) : BasinFor(p);
            var went = Flat(p - bot.HopFrom) - Flat(bot.Carry) * (now - bot.HopAt);
            hops.Append(string.Join(",", run + 1, bot.Index + 1, bot.Policy, N(bot.HopAt - bot.Started), bot.HopOff, bot.HopFor, bot.HopFast ? 1 : 0, N(bot.HopNeed.magnitude), N(bot.HopAfter),
                                    N(Vector3.Dot(bot.HopSpeed, bot.HopNeed.normalized)), N(Vector3.Dot(went, bot.HopNeed.normalized)), N(now - bot.HopAt), N(Flat(to - p).magnitude), end)).Append('\n');
            if (end == "water" && ++fellShort <= 12) Recall(bot, now, bot.HopAt - bot.Started, "fell short off " + bot.HopOff + " for " + bot.HopFor);
            bot.HopAt = -1f;
        }

        // How many seconds from the landing a dish looks to be at t: round with the outer ring till it passes it, back with the
        // inner one and out again from there; one whose candles flare counts as being where it turns to.
        static float Ahead(Bot bot, int k, double t)
        {
            var at = RC.DishAtTime(t, seed, k);
            bool outer = at.Turning == 0 && at.Until <= RC.ChangeWarn ? !at.Outer : at.Outer;
            double left = RC.Wrap(RC.LandingA0 + 8 - at.Angle, 360);
            float crowd = Mathf.Max(0, font.Riders(k) - 1) * 1.5f;
            int way = FontWay(bot);
            if (way == 2 && bot.BasinSince < 0f) return crowd + (outer ? 6f : 0f);     // for the basin: any dish of the inner ring
            if (outer) return crowd + (left > 350 ? 0f : F(left * RC.OuterTurn / 360));
            return crowd + F((360 - left) * RC.InnerTurn / 360) + (way == 0 ? 9f : 4f);
        }

        static bool Font(Bot bot, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            if (p.y > F(RC.LoftY) - .5f && bot.Feet && p.z > F(RC.NorthZ0) - .4f) return false;
            double t = ObstacleClock.Now;
            RC.FontPolar(p.x, p.z, out double a, out double r);
            int on = p.y > F(RC.DishTop) - .05f && p.y < F(RC.DishTop) + 1.2f ? RC.DishAt(t, seed, p.x, p.z) : -1;
            // It has jumped, but the ray under it still finds the floor for a step or two: in the air already (it forgot there where
            // it was going and braked in mid-air, a quarter of all hops).
            bool aloft = !bot.Feet || bot.HopTo != NoHop && now - bot.LastJump < .25f;
            if (!aloft) bot.HopFast = false;
            if (bot.Feet && on >= 0 && on != bot.LastDish)
            {
                bot.LastDish = on;
                bot.Hops++;
            }
            if (aloft)
            {
                // In the air: hold for where the hop is meant to come down; thrown by the jet, let it fly. Balanced on the
                // rim's edge (its hips past it, so not on its feet): on into the water.
                if (p.y > F(RC.RimY) + 1f)
                {
                    bot.HopTo = NoHop;
                    if (r < 6) bot.Flew = true;
                }
                if (bot.HopTo == ToLanding) dir = Steer(bot, p, u => LandingFor(p + bot.Carry * F(u - t)));
                else if (bot.HopTo == ToBasin) dir = Steer(bot, p, u => BasinFor(p + bot.Carry * F(u - t)));
                else if (bot.HopTo >= 0) dir = Steer(bot, p, u => DishAt(bot.HopTo, u));
                else if (r > RC.WaterR - .6 && p.y < RC.RimY + 1 && p.z > RC.BalconyZ1 + 1) dir = Toward(p, new Vector3(F(RC.FontX), 0f, F(RC.FontZ)));
                return true;
            }
            // The landing and the stair; over the stair's side onto the rim's ledge: back along it, down to where the stair is no
            // higher, and across.
            if (r > RC.LandingIn - .15 && (a <= RC.LandingA1 + 3 || a > 350) && on < 0)
            {
                bot.HopTo = NoHop;
                bool ledge = r < RC.StairIn - .1 && a < RC.StairA0 - 1 && p.y < RC.StairY(a) - .15;
                double aim = ledge ? a + 7 : a > RC.StairA0 + 4 ? RC.StairA0 - 2 : Math.Max(RC.StairA1 - 6, a - 7);
                RC.FontPoint(aim, ledge ? (RC.WaterR + RC.StairIn) / 2 : RC.StairMid + Spread(bot) * .5, out double x, out double z);
                dir = Toward(p, new Vector3(F(x), 0f, F(z)));
                return true;
            }
            if (r > RC.WaterR - .1 && p.y > RC.RimY - .1 && p.z > RC.BalconyZ1) { dir = Toward(p, new Vector3(F(RC.FontX), 0f, F(RC.FontZ))); return true; }
            if (p.z < RC.BalconyZ1 + .4 && p.y > -.2 && on < 0) return Board(bot, p, now, t, ref dir, ref jump);
            bot.HopTo = NoHop;
            float sloppy = bot.Policy == Policy.Run ? .15f : bot.Policy == Policy.Sprint ? 0f : -.2f;
            bool basin = r < RC.BasinR + .25 && on < 0;
            if (basin)
            {
                // Waits for the jet as long as it has the patience, longer when candles are lit.
                if (bot.BasinSince < 0f) bot.BasinSince = now;
                float patience = bot.Policy == Policy.Run ? 8f : bot.Policy == Policy.Sprint ? 14f : 22f;
                if (font.Phase != RC.JetRest || now - bot.BasinSince < patience + 5f * font.Souls)
                {
                    var spot = BasinFor(p);
                    if (Flat(spot - p).magnitude > .3f) dir = Toward(p, spot) * .6f;
                    Wait(bot, "jet", now);
                    return true;
                }
                on = ToBasin;
            }
            else if (on < 0) { dir = Toward(p, new Vector3(F(RC.FontX), 0f, F(RC.FontZ))); return true; }
            int from_ = on;
            if (!basin)
            {
                // Off to the landing as the dish passes it, as long as a jump still reaches it (its far end lies 16 degrees on).
                // It goes on with the dish in the air: straight out from where that carries it.
                double toLanding = RC.Wrap(RC.LandingA0 + 8 - a, 360);   // degrees to go
                if ((toLanding < 24 || toLanding > 332) && Hop(bot, p, on, ToLanding, u => LandingFor(p + DishDrift(from_, p) * F(u - t)), .3f, sloppy + .1f, ref dir, ref jump)) return true;
                // To the basin: whoever set out for it, and whoever sees the jet rise.
                bool rising = font.Phase == RC.JetRising && font.Since < RC.JetWarn - .7;
                if ((FontWay(bot) == 2 && bot.BasinSince < 0f || rising && bot.Policy != Policy.Run) &&
                    Hop(bot, p, on, ToBasin, u => BasinFor(p + DishDrift(from_, p) * F(u - t)), .5f, sloppy + .2f, ref dir, ref jump)) return true;
            }
            // Another dish that looks quicker by more than a hop is worth, among those a jump reaches; it keeps to the one it went for.
            float mine = basin ? 60f : Ahead(bot, on, t), worth = bot.Policy == Policy.Run ? 3.5f : 1.8f, best = mine - worth, soonest = mine - worth;
            int pick = NoHop, look = NoHop;
            bool pickFast = false, breath = bot.Policy != Policy.Run && Fast(bot);
            for (int k = 0; k < RC.DishCount; k++)
            {
                if (k == on) continue;
                int dish = k;
                bool near = Reaches(p, on, u => DishAt(dish, u), F(RC.DishR) - .2f, sloppy, false, out _, out _, out float after), fast = false;
                if (!near && bot.Policy == Policy.Sprint && breath) near = fast = Reaches(p, on, u => DishAt(dish, u), F(RC.DishR) - .2f, sloppy, true, out _, out _, out after);
                if (after > 2.6f) continue;
                float cost = Ahead(bot, k, t + after) + after - (k == bot.Fancy ? 1f : 0f);
                if (cost < soonest) { soonest = cost; look = k; }
                if (!near || after > 2.1f || cost >= best) continue;
                best = cost;
                pick = k;
                pickFast = fast;
            }
            bot.Fancy = pick;
            if (pick >= 0 && Hop(bot, p, on, pick, u => DishAt(pick, u), F(RC.DishR) - .2f, sloppy + .1f, ref dir, ref jump, pickFast)) return true;
            if (basin)
            {
                Wait(bot, "basin (leaving)", now);
                return true;
            }
            // Ride: at the dish's middle, a little to the side the next hop will go - out while the landing comes, towards the dish
            // it has its eye on.
            var middle = DishAt(on, t + .1);
            var state = RC.DishAtTime(t, seed, on);
            double left = RC.Wrap(RC.LandingA0 + 8 - a, 360);
            var side = state.Outer && (left < 40 || left > 330) ? Toward(new Vector3(F(RC.FontX), 0f, F(RC.FontZ)), middle) * .5f : look >= 0 ? Toward(middle, DishAt(look, t + .5)) * .5f : Vector3.zero;
            var stand = middle + side + new Vector3(Mathf.Sin(bot.Index * 2.4f), 0f, Mathf.Cos(bot.Index * 2.4f)) * (font.Riders(on) > 1 ? .35f : .1f);
            float off = Flat(stand - p).magnitude;
            if (off > .2f) dir = Toward(p, stand) * Mathf.Clamp01(off * 1.4f);
            Wait(bot, state.Outer ? "dish (outer)" : "dish (inner)", now);
            return true;
        }

        // From the entry balcony onto the ring: each in its own line, when a dish comes by it.
        static bool Board(Bot bot, Vector3 p, float now, double t, ref Vector3 dir, ref bool jump)
        {
            bot.HopTo = NoHop;
            float x = ((bot.Index * 5) % 12 - 5.5f) * .33f;
            var spot = new Vector3(x, 0f, F(RC.BalconyZ1) - .9f - (bot.Index % 2) * .5f);
            float far = Flat(spot - p).magnitude;
            if (p.z < spot.z - .6f || Mathf.Abs(p.x - x) > 1f) { dir = Toward(p, spot); return true; }
            int best = -1;
            float straight = bot.Policy == Policy.Run ? .55f : .3f;
            for (int k = 0; k < RC.DishCount; k++)
            {
                int dish = k;
                var need = Meet(p, Vector3.zero, F(RC.RunSpeed), u => DishAt(dish, u), out float after);
                if (RC.DishAtTime(t + after, seed, k).Out < RC.OuterR - .6) continue;
                if (after > 2f || Mathf.Abs(need.x) > need.z * straight || font.Riders(k) > (bot.Policy == Policy.Careful ? 1 : 3)) continue;
                straight = Mathf.Abs(need.x) / need.z;
                best = k;
            }
            if (best >= 0 && Hop(bot, p, NoHop, best, u => DishAt(best, u), F(RC.DishR) - .15f, 0f, ref dir, ref jump)) return true;
            if (far > .25f) dir = Toward(p, spot) * Mathf.Clamp01(far * 1.5f);
            Wait(bot, "font (boarding)", now);
            return true;
        }

        // Where to come down on the east landing, straight out from where one stands; on the angel's basin, on the near side.
        static Vector3 LandingFor(Vector3 p)
        {
            RC.FontPolar(p.x, p.z, out double a, out _);
            RC.FontPoint(Math.Max(RC.LandingA0 + 2.5, Math.Min(RC.LandingA1 - 2.5, a > 270 ? 0 : a)), RC.LandingIn + .45, out double x, out double z);
            return new Vector3(F(x), F(RC.LandingY), F(z));
        }

        static Vector3 BasinFor(Vector3 p)
        {
            var c = new Vector3(F(RC.FontX), F(RC.BasinTop), F(RC.FontZ));
            var off = Flat(p - c);
            return c + (off.sqrMagnitude > .01f ? off.normalized : Vector3.back) * 1.05f;
        }

        // ---- ② the drums

        // A drum: into the half open to the loft, onto its cushion, and ride the half turn (ejected onto the far side).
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
                var outside = new Vector3(F(RC.DrumX[near]), 0f, screen + F(RC.DrumRadius) + .7f);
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
                // From the side (another drum's front): round to its opening first, not against its shell.
                if (!inside && Mathf.Abs(p.x - x) > 1.1f) dir = Toward(p, new Vector3(x, 0f, screen - F(RC.DrumRadius) - 1.1f));
                else if (Flat(cushion - p).magnitude > .3f) dir = Toward(p, cushion);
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

        // ---- ④ the organ, in its own frame: x along its face (north), z into it

        static Vector3 InOrgan(Vector3 p)
        {
            RC.OrganFrame.From(p.x, p.z, out double right, out double on);
            return new Vector3(F(right), p.y, F(on));
        }

        static Vector3 OutOfOrgan(Vector3 d) =>
            new Vector3(F(RC.OrganFrame.Fx) * d.z + F(RC.OrganFrame.Fz) * d.x, 0f, F(RC.OrganFrame.Fz) * d.z - F(RC.OrganFrame.Fx) * d.x);

        // Act 1: to the pipe of the first rank that will be down soonest, up on it, and over onto the one behind that has come down by
        // then: it stands at its pipe's back, before whichever of the next rank's two is on its way down. Blown off, it begins
        // again from the floor (or from the pipe it lands on). Whoever is not careful jumps up while the next is still a little
        // too high to step on. The pipe of the first rank that blew it off led nowhere: it learns that, and takes another.
        static bool Pipes(Bot bot, Vector3 at, float now, ref Vector3 dir, ref bool jump)
        {
            var d = Vector3.zero;
            bool busy = PipesIn(bot, InOrgan(at), now, ref d, ref jump);
            dir = OutOfOrgan(d);
            return busy;
        }

        const float Lip = .24f;     // what a pawn walks up without a jump

        static bool PipesIn(Bot bot, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            double t = ObstacleClock.Now;
            float feet = p.y - F(RC.PawnHips);
            if (feet > RC.LedgeY - .3 && (p.z > RC.LedgeOn + .1 || p.x < -RC.PipesHalf - .1)) return false;
            if (!bot.Feet)
            {
                // Over onto the pipe it jumped for; blown off, let it fly.
                if (bot.HopTo < 0 && bot.OnPipe >= 0 && RC.PipeRank(bot.OnPipe) == 0)
                {
                    double since = RC.PipeSince(t, seed, bot.OnPipe) - (RC.PipeRest + RC.PipeRise + RC.PipeHold - RC.PipeBlow);
                    if (since > 0 && since < .6) bot.Shun = bot.OnPipe;
                }
                if (bot.HopTo >= 0) dir = Toward(p, new Vector3(p.x, 0f, F(RC.PipeOn(RC.PipeRank(bot.HopTo)))));
                return true;
            }
            if (now - bot.LastJump > .3f) bot.HopTo = NoHop;
            int on = p.z > -.05 ? RC.PipeAt(p.x, p.z) : -1;
            if (on >= 0) bot.OnPipe = on;
            if (on < 0 || Mathf.Abs(F(RC.PipeTop(t, seed, on)) - feet) > .5f || on == bot.Shun && feet < RC.NaveY + .5)
            {
                // On the floor: the pipe one waits least for, the way there counted, and whoever rides it.
                float best = float.PositiveInfinity;
                int pick = 0;
                for (int c = 0; c < RC.PipeColumns[0]; c++)
                {
                    if (c == bot.Shun) continue;
                    float there = (Mathf.Abs(F(RC.PipeX(0, c)) - p.x) + Mathf.Max(0f, .9f - p.z)) / F(RC.RunSpeed);
                    double since = RC.PipeSince(t, seed, c);
                    float wait = since + there < RC.PipeRest - .1 ? there : Mathf.Max(there, F(RC.PipePeriod - since));
                    float cost = wait + bots.Count(o => o != bot && o.Running && !o.Done && o.Pick == c && o.Next < o.Route.Count && o.Route[o.Next].Kind == Step.Pipes) * .5f - (bot.Pick == c ? .6f : 0f);
                    if (cost < best) { best = cost; pick = c; }
                }
                bot.Pick = pick;
                float x = F(RC.PipeX(0, pick)) + (bot.Index % 3 - 1) * .5f;
                bool down = RC.PipeSince(t, seed, pick) < RC.PipeRest - .25 && Mathf.Abs(p.x - F(RC.PipeX(0, pick))) < RC.PipeWide / 2 - .2;
                var spot = new Vector3(down ? p.x : x, 0f, down ? F(RC.PipeOn(0)) : -.7f - bot.Index % 2 * .4f);
                float far = Flat(spot - p).magnitude;
                if (down || far > .25f) dir = Toward(p, spot) * Mathf.Clamp(far * 2f, .4f, 1f);
                if (!down) Wait(bot, "pipes (floor)", now);
                return true;
            }
            int rank = RC.PipeRank(on);
            float top = F(RC.PipeTop(t, seed, on)), back = F(RC.PipeOn(rank) + RC.PipeDeep / 2) - .42f, high, mid, half;
            if (rank == RC.PipeRanks - 1)
            {
                high = F(RC.LedgeY);
                mid = F(RC.PipeX(rank, RC.PipeColumn(on)));
                half = F(RC.PipeWide / 2);
            }
            else
            {
                // Whichever it touches behind it that will be the lower in a moment.
                int behind = -1;
                double low = double.PositiveInfinity;
                for (int c = 0; c < RC.PipeColumns[rank + 1]; c++)
                {
                    if (Math.Abs(RC.PipeX(rank + 1, c) - RC.PipeX(rank, RC.PipeColumn(on))) > RC.PipeWide * .75) continue;
                    double then = RC.PipeTop(t + .5, seed, RC.PipeIndex(rank + 1, c));
                    if (then < low) { low = then; behind = RC.PipeIndex(rank + 1, c); }
                }
                high = F(RC.PipeTop(t, seed, behind));
                mid = F(RC.PipeX(rank + 1, RC.PipeColumn(behind)));
                half = F(RC.PipeWide / 2);
                bot.Pick = behind;
            }
            // Where it can stand on its own pipe before the next one.
            float own = F(RC.PipeX(rank, RC.PipeColumn(on))), lo = Mathf.Max(mid - half, own - F(RC.PipeWide / 2)) + .35f, hi = Mathf.Min(mid + half, own + F(RC.PipeWide / 2)) - .35f;
            float sx = Mathf.Clamp(p.x, lo, hi);
            bool before = Mathf.Abs(sx - p.x) < .12f;
            if (before && high - top < Lip) { dir = Vector3.forward; return true; }
            if (before && p.z > back - .2f && high - top < .6f && bot.Policy != Policy.Careful)
            {
                dir = Vector3.forward;
                jump = true;
                bot.HopTo = rank == RC.PipeRanks - 1 ? NoHop : bot.Pick;
                return true;
            }
            var stand = new Vector3(sx, 0f, back);
            float off = Flat(stand - p).magnitude;
            if (off > .12f) dir = Toward(p, stand) * Mathf.Clamp(off * 2f, .3f, 1f);
            Wait(bot, "pipes (riding)", now);
            return true;
        }

        // Act 2: from the ledge's walk along the trumpets to the gallery, by what one sees: a trumpet that does not tremble, or one
        // whose blast will be over by the time one is there, is a way on. On one that trembles it leaves in time, back if the
        // way on is no better. The Run temper only runs until it has fallen here twice.
        const float Airborne = .72f;

        static Vector3 Stand(Bot bot, int k)
        {
            float x = F(RC.TrumpetMid) + Mathf.Clamp(Spread(bot) * .6f, -.7f, .7f);
            // The gallery is beside the grille: from the last two one keeps to the case's side.
            float open = F(RC.GalleryX1) - .9f + Spread(bot) * .3f;
            return k < 0 ? new Vector3(x, F(RC.LedgeY), F(RC.LedgeSouth) + .5f) : k >= RC.TrumpetCount ? new Vector3(open, F(RC.GalleryY), F(RC.GalleryZ1) - .7f)
                : new Vector3(k >= RC.TrumpetCount - 2 ? Mathf.Min(x, open + .2f) : x, F(RC.TrumpetTop(k)), F(RC.TrumpetZ(k)));
        }

        static bool Trumpets(Bot bot, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            double t = ObstacleClock.Now;
            float feet = p.y - F(RC.PawnHips);
            if (p.z < RC.GalleryZ1 - .1 && feet > RC.GalleryY - .3) return false;
            if (!bot.Feet || bot.HopTo != NoHop && now - bot.LastJump < .25f)
            {
                if (bot.HopTo != NoHop) dir = SteerTo(bot, p, u => Stand(bot, bot.HopTo == ToLanding ? -1 : bot.HopTo));
                return true;
            }
            bot.HopTo = NoHop;
            if (p.z > RC.LedgeSouth + RC.LedgeWalk + .1)
            {
                // Down the ledge behind the pipes to the walk.
                dir = Toward(p, new Vector3(F(RC.OrganX - RC.LedgeOn - RC.LedgeDeep / 2), 0f, F(RC.LedgeSouth + RC.LedgeWalk / 2)));
                return true;
            }
            int on = -1;
            for (int k = 0; k < RC.TrumpetCount; k++)
                if (Mathf.Abs(p.z - F(RC.TrumpetZ(k))) < RC.TrumpetWide / 2 + .25 && Mathf.Abs(feet - F(RC.TrumpetTop(k))) < .3f) on = k;
            var at = Stand(bot, on);
            bool blind = bot.Policy == Policy.Run && (bot.FallsAt.TryGetValue(RC.BeatTrumpets, out int n) ? n : 0) < 2;
            // Seconds until it blares as far as one sees it: what does not tremble says nothing.
            float Seen(int k)
            {
                if (k < 0 || k >= RC.TrumpetCount) return 9f;
                double until = RC.TrumpetUntil(t, seed, k);
                return until > RC.TrumpetWarn ? 3f : F(until);
            }
            bool Good(int k) => blind || Seen(k) > Airborne + .15f || Seen(k) + F(RC.TrumpetBlast) < Airborne - .05f;
            float mine = Seen(on);
            bool flee = !blind && mine < .5f, straight = Mathf.Abs(p.x - at.x) < .8f;
            int to = Good(on + 1) || flee && !(on > 0 && Good(on - 1)) ? on + 1 : flee && on > 0 ? on - 1 : -9;
            if (to == -9 || !straight)
            {
                float off = Flat(at - p).magnitude;
                if (off > .15f) dir = Toward(p, at) * Mathf.Clamp(off * 2f, .3f, 1f);
                if (straight) Wait(bot, on < 0 ? "trumpets (ledge)" : "trumpets (on one)", now);
                return true;
            }
            float way = to > on ? -1f : 1f, edge = on < 0 ? F(RC.LedgeSouth) : F(RC.TrumpetZ(on)) + way * F(RC.TrumpetWide / 2);
            dir = new Vector3(Mathf.Clamp(at.x - p.x, -.3f, .3f), 0f, way);
            if ((edge - p.z) * way < .16f)
            {
                jump = true;
                bot.HopTo = to < 0 ? ToLanding : to;
                bot.HopFast = false;
                bot.Carry = Vector3.zero;
            }
            return true;
        }

        // In the air towards a place of any height, where it will be when it comes down there; no faster than that takes.
        static Vector3 SteerTo(Bot bot, Vector3 p, Func<double, Vector3> place)
        {
            double t = ObstacleClock.Now;
            float vy = bot.Hips.linearVelocity.y, left = .3f;
            for (int i = 0; i < 3; i++)
            {
                float over = p.y - F(RC.PawnHips) - place(t + left).y;
                left = Mathf.Max(.08f, (vy + Mathf.Sqrt(Mathf.Max(0f, vy * vy + 2f * Falls * over))) / Falls);
            }
            var need = Flat(place(t + left) - p) - bot.Carry * left;
            return need.magnitude < .2f ? need : Vector3.ClampMagnitude(need * 1.6f / (left * F(bot.HopFast ? RC.SprintSpeed : RC.RunSpeed)), 1f);
        }

        // ---- ⑤ the bridge of light

        // On the sprinters' plan while the breath lasts, else on the runners'.
        static bool Fast(Bot bot) => bot.Policy == Policy.Sprint && bot.Mini != null && bot.Mini.Stamina01 > .25f;

        // Reading the window: where the plan has one a moment on, no faster than it asks. The Run temper does not until it has
        // fallen here twice: it runs for the lit pane farthest on beside its own, off its own when that cracks.
        static bool Light(Bot bot, Vector3 p, float now, ref Vector3 dir)
        {
            RC.LightFrame.From(p.x, p.z, out double d, out double s);
            if (s > RC.LightLong + .3 && p.y > RC.GalleryY - .4) return false;
            double t = ObstacleClock.Now;
            double toS, toD;
            float want;
            bool blind = bot.Policy == Policy.Run && (bot.FallsAt.TryGetValue(RC.BeatLight, out int n) ? n : 0) < 2;
            if (blind && RC.PaneAt(s, d) < 0 && s < 6 && (Math.Abs(d) > 4.4 || s < -1.6))
            {
                // Still about on the gallery: to the bridge's start first.
                toS = -.7;
                toD = Math.Max(-3.5, Math.Min(3.5, d));
                want = 1f;
            }
            else if (blind) want = Follow(t, s, d, out toS, out toD) ? 1f : 0f;
            else
            {
                const int steps = 4;
                bool fast = Fast(bot);
                var plan = fast ? sprinting : running;
                bool sure = plan.Ahead(RC.WheelTime(t + .08, seed), s, d, steps, out toS, out toD);
                float speed = F(fast ? RC.SprintSpeed : RC.RunSpeed), far = Mathf.Sqrt(F((toS - s) * (toS - s) + (toD - d) * (toD - d)));
                want = sure ? Mathf.Clamp01(far / (speed * steps * F(RoyalChapelLightPlan.Step)) * 1.1f) : 1f;
                if (sure && far < .3f) want = far;
            }
            RC.LightFrame.To(toD, toS, out double x, out double z);
            dir = Toward(p, new Vector3(F(x), 0f, F(z))) * want;
            if (want < .25f) Wait(bot, s < 1 ? "light (start)" : "light (on it)", now);
            return true;
        }

        // The one who does not read the window: from its pane to the one of the eight round it that is lit now and farthest on.
        static bool Follow(double t, double s, double d, out double toS, out double toD)
        {
            toS = s;
            toD = d;
            int here = RC.PaneAt(s, d);
            bool lit = here < 0 || RC.PaneLit(t, seed, here);
            double best = lit && here >= 0 ? .2 : double.NegativeInfinity;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    if (i == 0 && j == 0) continue;
                    double ps = (Math.Floor(Math.Max(s, -.99) / RC.PaneSize) + i + .5) * RC.PaneSize, pd = (Math.Floor((d + RC.LightHalf) / RC.PaneSize) + j + .5) * RC.PaneSize - RC.LightHalf;
                    int pane = RC.PaneAt(ps, pd);
                    bool floor = ps > RC.LightLong || ps < 0 && here < 0;
                    if (!floor && (pane < 0 || !RC.PaneLit(t, seed, pane))) continue;
                    double score = (ps - s) - .3 * Math.Abs(pd - d) + (lit ? 0 : 5 - Math.Abs(ps - s));
                    if (score <= best) continue;
                    best = score;
                    toS = ps;
                    toD = pd;
                }
            return toS != s || toD != d;
        }

        // ---- ⑥ the censers, in the frame of the way over: x to its right, z along it

        static Vector3 OnWay(Vector3 p)
        {
            RC.OnBridge(p.x, p.z, out double s, out double d);
            return new Vector3(F(d), p.y, F(s));
        }

        static Vector3 OffWay(Vector3 d) =>
            new Vector3(F(RC.BridgeFrame.Fx) * d.z + F(RC.BridgeFrame.Fz) * d.x, 0f, F(RC.BridgeFrame.Fz) * d.z - F(RC.BridgeFrame.Fx) * d.x);

        // The middle of a line's plate at a time; past the last one, a pawn's place on the altar's apron.
        static Vector3 Plate(int line, int i, double t)
        {
            if (i >= RC.CenserCount) return new Vector3(F(RC.LineD[line]), F(RC.AltarY), F(RC.BridgeRun) + .6f);
            RC.CenserAt(t, seed, line, i, out double s, out double top);
            return new Vector3(F(RC.LineD[line]), F(top), F(s));
        }

        // From the gallery's edge, or off plate `i` of `line`, to a place: as Reaches, for heights that differ.
        static bool Leaps(Vector3 p, int line, int i, Func<double, Vector3> place, float wide, float sloppy, bool fast, out Vector3 way, out float edge)
        {
            double t = ObstacleClock.Now;
            float speed = F(fast ? RC.SprintSpeed : RC.RunSpeed), r = F(RC.PlateR), after = .9f, air = Flight, runup = 0f, rise = Mathf.Sqrt(2f * Falls * F(RC.JumpRise));
            Vector3 drift = i < 0 ? Vector3.zero : (Plate(line, i, t + .02) - Plate(line, i, t - .02)) / .04f, off = i < 0 ? Vector3.zero : Flat(p - Plate(line, i, t)), need = Vector3.zero;
            way = Vector3.forward;
            edge = 0f;
            for (int n = 0; n < 6; n++)
            {
                var to = place(t + after);
                need = Flat(to - p) - Flat(drift) * after;
                way = need.normalized;
                if (i < 0) edge = way.z > .2f ? -p.z / way.z : 9f;
                else
                {
                    float along = Vector3.Dot(off, way);
                    edge = Mathf.Sqrt(Mathf.Max(0f, r * r - (off.sqrMagnitude - along * along))) - along;
                }
                runup = Mathf.Max(0f, edge - .15f);
                // Up to a higher place one is in the air for less.
                float up = to.y - (i < 0 ? F(RC.GalleryY) : Plate(line, i, t + runup / speed).y);
                air = Flight + (Mathf.Sqrt(Mathf.Max(0f, rise * rise - 2f * Falls * up)) - rise) / Falls;
                after = Mathf.Clamp(runup / speed + air, .3f, 3f);
            }
            return need.magnitude <= runup + (fast ? LeapSprint : LeapRun) * air / Flight + wide + sloppy;
        }

        // To the edge of the gallery before the line it chose, or the other when that one's first censer comes in sooner; over as soon
        // as a leap reaches the plate where it will be then; on it, forward, and the same again; off the last one to the altar. The
        // Run temper reckons with nothing until it has fallen here twice: it leaps for the plate where it saw it a moment ago,
        // short or far by its eye - what somebody new to it does (12-24: the others never miss, which says nothing of people).
        static bool Censers(Bot bot, Vector3 at, float now, ref Vector3 dir, ref bool jump)
        {
            var d = Vector3.zero;
            bool busy = CensersIn(bot, OnWay(at), now, ref d, ref jump);
            dir = OffWay(d);
            return busy;
        }

        static bool CensersIn(Bot bot, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            double t = ObstacleClock.Now;
            float feet = p.y - F(RC.PawnHips);
            if (p.z > RC.BridgeRun + .15 && feet > RC.AltarY - .3) return false;
            const int across = RC.CenserCount + 1;      // HopTo: line * across + place
            const double Late = .2;                     // what one sees is that old
            bool eye = bot.Policy == Policy.Run && (bot.FallsAt.TryGetValue(RC.BeatCensers, out int fell) ? fell : 0) < 2;
            if (!bot.Feet || bot.HopTo != NoHop && now - bot.LastJump < .25f)
            {
                if (bot.HopTo >= 0) dir = SteerTo(bot, p, u => Plate(bot.HopTo / across, bot.HopTo % across, eye ? t - Late : u));
                return true;
            }
            bot.HopTo = NoHop;
            bot.HopFast = false;
            int line = -1, place = -1;
            for (int l = 0; l < RC.LineCount; l++)
                for (int i = 0; i < RC.CenserCount; i++)
                {
                    var plate = Plate(l, i, t);
                    if (Flat(p - plate).magnitude < RC.PlateR + .25 && Mathf.Abs(feet - plate.y) < .5f) { line = l; place = i; }
                }
            float sloppy = eye ? ((bot.Index * 7 + bot.Hops * 3) % 5 - 1) * .2f : bot.Policy == Policy.Run ? .2f : bot.Policy == Policy.Sprint ? .05f : -.15f;
            int mine = line >= 0 ? line : (bot.Index + run) % RC.LineCount;
            for (int n = 0; n < RC.LineCount; n++)
            {
                int to = (mine + n) % RC.LineCount, next = place + 1;
                if (line < 0 && Mathf.Abs(p.x - F(RC.LineD[to])) > 1.6f) continue;
                Func<double, Vector3> where = u => Plate(to, next, eye ? t - Late : u);
                float wide = next < RC.CenserCount ? F(RC.PlateR) - .3f : .15f;
                bool fast = false, near = Leaps(p, line, place, where, wide, sloppy, false, out var way, out float edge);
                if (!near && bot.Policy == Policy.Sprint && Fast(bot)) near = fast = Leaps(p, line, place, where, wide, sloppy, true, out way, out edge);
                if (!near) continue;
                dir = way;
                bot.HopFast = fast;
                if (edge < .2f)
                {
                    jump = true;
                    bot.HopTo = to * across + next;
                    bot.Carry = line < 0 ? Vector3.zero : Flat((Plate(line, place, t + .02) - Plate(line, place, t - .02)) / .04f);
                }
                return true;
            }
            var stand = line < 0 ? new Vector3(F(RC.LineD[mine]) + (bot.Index / 2 % 3 - 1) * .8f, 0f, -.9f - bot.Index % 3 * .4f)
                                 : Plate(line, place, t + .1) + new Vector3((bot.Index % 3 - 1) * .3f, 0f, .45f);
            float far = Flat(stand - p).magnitude;
            if (far > .2f) dir = Toward(p, stand) * Mathf.Clamp(far * 1.6f, .3f, 1f);
            if (far < 1.5f) Wait(bot, line < 0 ? "censers (edge)" : "censers (riding)", now);
            return true;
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
            Remember(bot, p, now, speed);
            if (bot.AfterAt > 0f && now >= bot.AfterAt) { After(bot); bot.AfterAt = -1f; }
            if (speed > KickSpeed)
            {
                if (now - bot.FlungAt > 2f) { kicked++; Recall(bot, now, speed); bot.AfterAt = now + .6f; bot.AfterLines = 0; }
                bot.FlungAt = now;
            }
            if ((speed > 22f || p.x < F(RC.NaveX0) - .5f || p.x > F(RC.RoomIn) + .5f || p.z < -2f || p.z > F(RC.ExitZ) + 2f) && now - bot.CheckTime > .5f)
            {
                if (bot.Flung++ < 4) Note(bot, "flung: " + N(speed) + " m/s", p, now);
                bot.CheckTime = now;
            }
            if (bot.Waiting) { bot.CheckAt = p; bot.CheckTime = now; return; }
            if (now - bot.CheckTime < 6f) return;
            if ((p - bot.CheckAt).magnitude < .5f && bot.Stuck++ < 3) Note(bot, "stuck 6 s", p, now);
            bot.CheckAt = p;
            bot.CheckTime = now;
        }

        // The last two seconds of every bot, step by step: where its hips were and how fast, whether it climbed or stood, what
        // it held, the hardest contact since the last look (a contact's impulse, and with what) and the deepest any of its bodies
        // lay in something else - written out for whoever is thrown faster than the jet or a fall goes (flings.txt; as in
        // RoyalWardrobeBotTest, R1063, where such throws turned out to be the pawns' own: PITFALLS 150).
        const float KickSpeed = 16f;
        static readonly Collider[] nearby = new Collider[32];

        sealed class Ear : MonoBehaviour
        {
            public Bot Owner;
            void OnCollisionEnter(Collision c) => Heard(c);
            void OnCollisionStay(Collision c) => Heard(c);
            void Heard(Collision c)
            {
                if (Owner == null || c.collider.transform.IsChildOf(Owner.Body.transform)) return;
                float impulse = c.impulse.magnitude;
                if (impulse <= Owner.Impulse) return;
                Owner.Impulse = impulse;
                Owner.ImpulseBy = name + " by " + Called(c.collider);
            }
        }

        // What a collider is: whose body, or which part of the map; "moving" - kinematic, so no push moves it.
        static string Called(Collider c)
        {
            string who = "";
            foreach (var bot in bots)
                if (bot.Body != null && c.transform.IsChildOf(bot.Body.transform)) who = "bot " + (bot.Index + 1) + "'s ";
            var dish = c.GetComponentInParent<ChapelDish>();
            return who + (dish != null ? "dish " + dish.Index + " " : "") + c.name + (c.attachedRigidbody != null && c.attachedRigidbody.isKinematic ? " (moving)" : "");
        }

        static void Remember(Bot bot, Vector3 p, float now, float speed)
        {
            if (bot.Parts == null)
            {
                bot.Parts = bot.Body.GetComponentsInChildren<Collider>();
                bot.Bodies = bot.Body.GetComponentsInChildren<Rigidbody>();
                foreach (var body in bot.Bodies) body.gameObject.AddComponent<Ear>().Owner = bot;
            }
            if (now - bot.RememberedAt < .009f) return;
            bot.RememberedAt = now;
            float fastest = 0f;
            string fast = "-";
            foreach (var body in bot.Bodies)
                if (body != null && !body.isKinematic && body.linearVelocity.magnitude > fastest) { fastest = body.linearVelocity.magnitude; fast = body.name; }
            string held = "";
            for (int hand = 0; hand < 2; hand++)
            {
                var grip = bot.Mini?.Held(hand);
                var on = grip != null ? grip.GetComponent<Collider>() : null;
                if (grip != null) held += (hand == 0 ? " L holds " : " R holds ") + (on != null ? Called(on) : grip.name);
            }
            string deepest = "-";
            float depth = 0f;
            foreach (var part in bot.Parts)
            {
                if (part == null || !part.enabled || part.isTrigger) continue;
                var box = part.bounds;
                int n = Physics.OverlapBoxNonAlloc(box.center, box.extents, nearby, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var other = nearby[i];
                    if (other.transform.IsChildOf(bot.Body.transform)) continue;
                    if (!Physics.ComputePenetration(part, part.transform.position, part.transform.rotation, other, other.transform.position, other.transform.rotation, out _, out float d) || d <= depth) continue;
                    depth = d;
                    deepest = part.name + " in " + Called(other);
                }
            }
            bot.Memory.Enqueue(string.Join(" | ", (now - bot.Started).ToString("0.00", CultureInfo.InvariantCulture), V(p), N(speed) + " m/s", "fastest " + fast + " " + N(fastest),
                                           (PawnClimbing(bot) ? "climbing" : bot.Feet ? "feet" : "air") + held + (bot.Hips.isKinematic ? " kinematic" : "") + (bot.Mini != null && bot.Mini.Down ? " down" : ""),
                                           bot.Impulse > .5f ? "impulse " + N(bot.Impulse) + " " + bot.ImpulseBy : "-",
                                           depth > .005f ? (depth * 100f).ToString("0", CultureInfo.InvariantCulture) + " cm " + deepest : "-"));
            bot.Impulse = 0f;
            bot.ImpulseBy = null;
            bot.AfterLines++;
            while (bot.Memory.Count > 120) bot.Memory.Dequeue();
        }

        static void Recall(Bot bot, float now, float speed, string what = "thrown")
        {
            if (flings.Length > 400000) return;
            flings.Append("run " + (run + 1) + " bot " + (bot.Index + 1) + " " + bot.Policy + " " + what + " at " + N(now - bot.Started) + " s, " + N(speed) + " m/s (t | hips | their speed | the fastest body | state, grips | the hardest contact since | the deepest overlap):\n");
            foreach (string line in bot.Memory) flings.Append("  ").Append(line).Append('\n');
        }

        // Where it went, 0.6 s on: a speed of one step that goes nowhere is the solver's, not a throw.
        static void After(Bot bot)
        {
            if (flings.Length > 400000) return;
            flings.Append("  ... and after:\n");
            foreach (string line in bot.Memory.Skip(Math.Max(0, bot.Memory.Count - bot.AfterLines))) flings.Append("  ").Append(line).Append('\n');
            flings.Append('\n');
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
            bot.Driver.Teleport(bot.Highest != null ? bot.Highest.SpotWorld(bot.Index % 6) : World(Spot(bot.Index)), bot.Highest != null ? bot.Highest.transform.rotation : root.rotation);
            bot.Driver.SetCommand(default);
            bot.FallPending = bot.RespawnQueued = bot.Held = false;
            bot.LastDish = -1;
            bot.BasinSince = -1f;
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
            bot.CpAt[course.Number] = Time.time - bot.Started;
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
                    Run = run, Index = bot.Index, From = bot.From, Policy = bot.Policy, Finished = bot.Done, Seconds = (bot.Done ? bot.FinishedAt : now) - bot.Started, Falls = bot.Falls, Hits = bot.Hits,
                    Downs = bot.Downs, Stuck = bot.Stuck, Flung = bot.Flung, Thrown = bot.Thrown, Hops = bot.Hops, Way = FontWay(bot), Flew = bot.Flew,
                    BeatTime = new Dictionary<int, float>(bot.BeatTime), CpAt = new Dictionary<int, float>(bot.CpAt),
                    FallsAt = new Dictionary<int, int>(bot.FallsAt), WaitBy = new Dictionary<string, float>(bot.WaitBy),
                });
                if (!bot.Done) Note(bot, "never finished", Local(bot.Hips.position), now);
            }
            Log("Run " + (run + 1) + ": " + bots.Count(b => b.Done) + " of " + bots.Count + " through, " +
                string.Join(" ", bots.Where(b => b.Done).OrderBy(b => b.FinishedAt).Select(b => (b.Index + 1) + b.Policy.ToString().Substring(0, 1) + " " + N(b.FinishedAt - b.Started))));
            Log("  the font took " + font.Drowned + " lives, its jet came up " + font.Blows + " time(s) and threw " + font.Thrown + ", " + font.Souls + " candle(s) left lit");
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
                ", falls " + N(set.Average(c => (float)c.Falls)) + ", hits " + N(set.Average(c => (float)c.Hits)) + ", downs " + N(set.Average(c => (float)c.Downs)) + ", stuck " + set.Sum(c => c.Stuck) + ", flung " + set.Sum(c => c.Flung));
        }

        static void Finish()
        {
            Log("");
            Log("RESULTS: " + runs + " run(s) x " + botCount + " bots, seed " + seed + ", from CP" + from);
            Row("all", crossings);
            foreach (Policy policy in Enum.GetValues(typeof(Policy))) Row(policy.ToString(), crossings.Where(c => c.Policy == policy).ToList());
            if (split > from) foreach (int start in new[] { from, split }) Row("from CP" + start, crossings.Where(c => c.From == start).ToList());
            Log("Checkpoints reached (seconds after the start: first / median / last of a run, the runs' means; how many got there):");
            foreach (int start in crossings.Select(c => c.From).Distinct().OrderBy(f => f))
                for (int n = start + 1; n < RC.CheckpointX.Length; n++)
                {
                    int cp = n;
                    var byRun = crossings.Where(c => c.From == start && c.CpAt.ContainsKey(cp)).GroupBy(c => c.Run).Select(g => g.Select(c => c.CpAt[cp]).ToList()).ToList();
                    if (byRun.Count > 0)
                        Log("  " + (split > from ? "from CP" + start + ", " : "") + "CP" + cp + ": " + N(byRun.Average(g => g.Min())) + " / " + N(byRun.Average(g => Median(g))) + " / " + N(byRun.Average(g => g.Max())) + " (" +
                            byRun.Sum(g => g.Count) + " of " + crossings.Count(c => c.From == start) + ")");
                }
            if (from == 0)
            {
                float FontFalls(Crossing c) => (c.FallsAt.TryGetValue(RC.BeatFont, out int n) ? n : 0) + (c.FallsAt.TryGetValue(RC.BeatStair, out int m) ? m : 0);
                void Over(string what, Func<Crossing, bool> which)
                {
                    var all = crossings.Where(c => c.From == 0 && which(c)).ToList();
                    var set = all.Where(c => c.CpAt.ContainsKey(1)).ToList();
                    if (set.Count == 0) return;
                    var times = set.Select(c => c.CpAt[1]).ToList();
                    Log("Font, " + what + ": " + set.Count + " of " + all.Count + " over, median " + N(Median(times)) + " s (" + N(times.Min()) + "-" + N(times.Max()) + "), falls " + N(all.Average(FontFalls)) + " (without one " +
                        all.Count(c => FontFalls(c) == 0) + "), dishes " + N(set.Average(c => (float)c.Hops)));
                }
                Over("all", c => true);
                foreach (Policy policy in Enum.GetValues(typeof(Policy))) Over(policy.ToString(), c => c.Policy == policy);
                string[] ways = { "set out along the outer ring", "set out along the inner ring", "set out for the basin" };
                for (int w = 0; w < 3; w++) { int way = w; Over(ways[w], c => c.Way == way); }
                Over("up the jet", c => c.Flew);
                Over("by the landing", c => !c.Flew);
            }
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
            Log("Devices, the last run's: the font threw " + font.Thrown + " up its jet; drums turned " + string.Join("/", drums.Select(d => d.Turns)) + " (ejected " + drums.Sum(d => d.Ejected) +
                "); the pipes blew off " + string.Join("/", pipes.Select(b => b.Blown)) + ", the trumpets " + trumpets.Thrown + "; wax dripped on " + wax.Dripped + ", wicks threw " + wax.Thrown);
            Log("Falls: " + falls.Count);
            foreach (var g in falls.GroupBy(f => f).OrderByDescending(g => g.Count())) Log("  " + g.Count() + " x " + g.Key);
            Log("Hits: " + string.Join(", ", hitsBy.OrderByDescending(h => h.Value).Select(h => h.Key + " " + h.Value)));
            Log("Thrown faster than " + N(KickSpeed) + " m/s: " + kicked + (kicked > 0 ? " (flings.txt)" : ""));
            Log("Anomalies: " + anomalies.Count);
            foreach (string a in anomalies) Log("  " + a);
            foreach (string e in errors.Select(e => e.Split('\n')[0]).Distinct()) Log("ERROR logged in Play: " + e);
            var rows = new StringBuilder("run,bot,policy,from,finished,seconds,falls,hits,downs,stuck,flung,thrown,fontway,flew,hops,cp1,cp2,cp3,cp4,cp5,cp6,cp7\n");
            var beats = new StringBuilder("run,bot,policy,beat,seconds,falls\n");
            foreach (var c in crossings)
            {
                rows.Append(string.Join(",", c.Run + 1, c.Index + 1, c.Policy, c.From, c.Finished ? 1 : 0, N(c.Seconds), c.Falls, c.Hits, c.Downs, c.Stuck, c.Flung, c.Thrown, c.Way, c.Flew ? 1 : 0, c.Hops)).Append(',')
                    .Append(string.Join(",", Enumerable.Range(1, 7).Select(n => c.CpAt.TryGetValue(n, out float at) ? N(at) : ""))).Append('\n');
                foreach (var b in c.BeatTime) beats.Append(string.Join(",", c.Run + 1, c.Index + 1, c.Policy, BeatName(b.Key), N(b.Value), c.FallsAt.TryGetValue(b.Key, out int n) ? n : 0)).Append('\n');
            }
            File.WriteAllText(Path.Combine(Folder, "crossings.csv"), rows.ToString());
            File.WriteAllText(Path.Combine(Folder, "beats.csv"), beats.ToString());
            File.WriteAllText(Path.Combine(Folder, "trace.csv"), trace.ToString());
            File.WriteAllText(Path.Combine(Folder, "hops.csv"), "run,bot,policy,t,off,for,sprint,need,after,startspeed,went,air,miss,end\n" + hops);
            File.WriteAllText(Path.Combine(Folder, "hits.csv"), hitRows.ToString());
            File.WriteAllText(Path.Combine(Folder, "flings.txt"), flings.Length > 0 ? flings.ToString() : "nobody was thrown\n");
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
