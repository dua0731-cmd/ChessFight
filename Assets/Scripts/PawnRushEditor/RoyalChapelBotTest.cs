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
    // R1131: bots cross the Royal Chapel (Late_3-6_RoyalChapel, v8 of 12-25) alone in Play Mode, from the entry balcony to the
    // gate, to measure the grey box: how long each part takes and where people fall, wait and jam. The lifecycle and the
    // bodies are the wardrobe's (RoyalWardrobeBotTest); real ragdoll pawns with Pawn Rush's movement and the 8 m drop rule, in
    // three tempers:
    //   Run      no sprint, no timing: goes at every device as it comes, walks up the stair as if there were no waves until one has
    //            taken it (then a shell a wave, slow to set off), dives straight down among the votive candles without looking,
    //            goes into the door it comes by first and waits in it, runs after the organ's key that is down (not yet for the amber one),
    //            leaps for a censer where it saw it a moment ago, changes dishes only for a much better one, and on the bridge of light runs for
    //            whatever pane is lit ahead (after two falls it learns to look at either)
    //   Sprint   sprints whenever the stamina holds, hops on from dish to dish, goes on past a shell when there is time for the next,
    //            dives where the wax lies clear longest
    //   Careful  runs, sprints where it counts, leaves itself room before a wave, walks down between the candles
    // Over the font each bot sets out one of three ways by its number and the run - for the east landing, for the west one, or for the
    // angel's basin to wait for the jet - and takes whatever dish it can reach that looks quicker by what a player sees (Ahead: the
    // ring, which way the whirl runs it just now, the walls of water, its candles when it is about to turn). It is told of no way by the
    // inner ring only that nobody gets through a wall: a leap from shell to shell is as good to it as any. The water kills: it starts
    // again from the entry. On the bridge of light the two that read the window go by
    // RoyalChapelLightPlan. Every other place and moment they decide by is RoyalChapelRules' or what a player sees of a device
    // (its phase, its lamp).
    //   -executeMethod ChessFight.PawnRush.Editor.RoyalChapelBotTest.RunBatch
    //   -chapelBots n (12)   -chapelSeconds n (300, each run's limit)   -chapelRuns n (2)   -chapelSeed n (7; each run one more)
    //   -chapelFrom n (0: CP n)   -chapelSplit n (half of the bots, two in every four, start from CP n: one short run
    //   measures both halves of the course)   -chapelUntil n (whoever gets to CP n is through: from 1 until 3 the stairs alone, half of them on each)   -chapelNoCapture
    //   -chapelRealtime: at the clock's pace. Without it a frame is FrameSeconds of the game however long it takes to work out
    //               (Time.captureDeltaTime, as the project's other bot runs have it): the same steps, sooner
    //   -chapelJet: no run; five pawns are dropped into the font's water one after another - each one life, the fifth sends the
    //               jet up - and then pawns are put round the angel just before its jet, to see where it puts each down
    //   -chapelWaves: no run; pawns are put on the stairs, by turns, between two waves and stand, run, jump and dive as the next one comes, and stand
    //               two and three to a shell: whom it takes, how far down and how long after each stands again
    //   -chapelWalls: no run; pawns are put on dishes that are about to go through a wall of water, standing, knocked down and leaping at it, and
    //               on the inner ring that goes round it: whom it takes and to which side it throws them before they are put back
    //   -chapelPins: no run; every bot goes down the votive candles again and again, -chapelSeconds (15) for every pattern of empty
    //               sockets: how long it takes, how often one is thrown, how many end in a socket
    // Results: Logs/RoyalChapelBots (bots.txt, crossings.csv, beats.csv, hits.csv, trace.csv, hops.csv: every jump over the font, how far
    // it had to go and went, flings.txt: whoever was thrown and the first jumps that fell short, washed.csv: whom the waves took and where, leaps.csv: every leap over the censers, slides.csv: every way
    // down of -chapelPins, waves.csv: every pawn of -chapelWaves, *.png).
    // Bots are not people: a proxy for time and for what jams, no test of fun, not online, not verification.
    [InitializeOnLoad]
    public static class RoyalChapelBotTest
    {
        const string ActiveKey = "ChessFight.R1131.ChapelBots.Play", ExitKey = "ChessFight.R1131.ChapelBots.Exit", CodeKey = "ChessFight.R1131.ChapelBots.Code";
        const string Folder = "Logs/RoyalChapelBots", Report = "bots.txt";
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const int MostBots = 12, Slot = 4, TeamSize = 6;
        const float RuntimeLimit = 3600f, SettleSeconds = 1f, TraceStep = .25f, FrameSeconds = 1f / 60f;

        enum Policy { Run, Sprint, Careful }
        enum Step { Pass, Font, Stair, Drum, Chute, Keys, Trumpets, Light, Censers }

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
            public int Next, Pick = -1, HighestNumber, Beat = -1, FootBeat = -1, FallRun, HopTo = NoHop, LastDish = -1, Fancy = NoHop, Slides, Goal = NoGoal, Washed, Side, Leaps, Rides, Rings;
            public bool Running, Done, Feet, Waiting, Grab, Held, FallPending, RespawnQueued, HopFast, Flew, Dive, Riding;
            public float Started, FinishedAt, RespawnAt, LastJump = -9f, PressSince = -1f, CheckTime, LastHitAt = -9f, ReleasedAt = -9f, SettledAt, WaitSince = -1f, OpenHandsUntil = -9f, Perch, BasinSince = -1f;
            // The votive candles: where along the chute's mouth it goes over (NaN: not chosen yet), when it did (-1: not yet), and when for the
            // first time.
            public float Mouth = float.NaN, OverAt = -1f, FirstOver = -1f, LastDive = -9f;
            // ... and for the bench: the glasses that threw it on this way down, and where across it came by each row (NaN: not yet).
            public readonly HashSet<int> Glasses = new HashSet<int>();
            public readonly float[] Rows = Enumerable.Repeat(float.NaN, RC.VotiveRows).ToArray();
            public Vector3 CheckAt, Was, Carry, LeapFrom;
            public float LeapAt = -1f;
            public float OnSince, OnSeen = -9f;               // since when it has been on the dish it is on, and when it was last seen there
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
            public int Run, Index, From, Falls, Hits, Downs, Stuck, Flung, Thrown, Hops, Way, Washed, Side, Rides, Rings;
            public Policy Policy;
            public bool Finished, Flew;
            public float Seconds;
            public Dictionary<int, float> BeatTime, CpAt;
            public Dictionary<int, int> FallsAt;
            public Dictionary<string, float> WaitBy;
        }

        // Where a hop is meant to come down: a dish's number, or one of these.
        const int NoHop = -1, ToLanding = -2, ToBasin = -3;
        // Where it is on the stair, and where it is going: a shell's number (ScallopCount: up past the waves), or one of these.
        const int AtFoot = -1, OnSteps = -2, NoGoal = -3;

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
        static ChapelKey[] keys;
        static ChapelTrumpets trumpets;
        static ChapelFont font;
        static ChapelWave[] waves;
        static ChapelVotives votives;
        static int glassThrows;
        static RoyalChapelLightPlan running, sprinting;    // the ways over the bridge of light for this run's shutters
        static int planned = -1;
        static Camera captureCamera;
        static int phase, run, runs, seed, firstSeed, botCount, from, until, split, volley, volleyStage, carried, stood, kicked, fellShort;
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
        static bool PinsOnly => Array.IndexOf(Environment.GetCommandLineArgs(), "-chapelPins") >= 0;
        static bool WavesOnly => Array.IndexOf(Environment.GetCommandLineArgs(), "-chapelWaves") >= 0;
        static bool WallsOnly => Array.IndexOf(Environment.GetCommandLineArgs(), "-chapelWalls") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                phase = run = volley = volleyStage = carried = stood = kicked = fellShort = glassThrows = 0;
                slides.Clear();
                slideWays.Clear();
                washed.Clear();
                washRows.Clear();
                bots.Clear(); crossings.Clear(); errors.Clear(); anomalies.Clear(); falls.Clear(); hitsBy.Clear(); trace.Clear(); hops.Clear(); hitRows.Clear(); flings.Clear(); pictures.Clear(); checkpoints.Clear();
                leaps.Clear();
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
                        phase = JetOnly ? 6 : PinsOnly ? 7 : WavesOnly ? 8 : WallsOnly ? 9 : 1;
                        return;
                    case 4:
                        JetTrial();
                        return;
                    case 6:
                        LifeTrial(now);
                        return;
                    case 7:
                        Pins(now, dt);
                        return;
                    case 8:
                        Waves(now);
                        return;
                    case 9:
                        Walls(now);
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
                        Throws();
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
            until = Mathf.Clamp(Arg("-chapelUntil", 0), 0, RC.CheckpointZ.Length - 1);
            firstSeed = seed;
            Log(runs + " run(s), " + botCount + " bots, seed " + seed + ", from CP" + from + (split > from ? " and half of them from CP" + split : "") + (until > 0 ? " until CP" + until : "") + ", each run at most " + runLimit + " s");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-chapelRealtime") < 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                Time.captureDeltaTime = FrameSeconds;
            }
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
            keys = root.GetComponentsInChildren<ChapelKey>(true).OrderBy(b => b.Index).ToArray();
            trumpets = root.GetComponentInChildren<ChapelTrumpets>(true);
            font = root.GetComponentInChildren<ChapelFont>(true);
            waves = root.GetComponentsInChildren<ChapelWave>(true).OrderBy(w => w.Side).ToArray();
            foreach (var w in waves) w.Took += OnWave;
            votives = root.GetComponentInChildren<ChapelVotives>(true);
            if (drums.Length != RC.DrumCount || keys.Length != RC.AllKeys || font == null || waves.Length != RC.StairCount || votives == null || trumpets == null)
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

        // (From the one landing: half of them from the other.)
        static int StartOf(int index) => split > from && index % 4 >= 2 ? split : from == 1 && index % 2 == 1 ? 2 : from;

        // Which of a checkpoint's six spots it gets.
        static int SpotOf(Bot bot) => (bot.From == 1 || bot.From == 2 ? bot.Index / 2 : bot.Index) % 6;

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
                bot.Driver.Teleport(bot.From == 0 || cp == null ? World(Spot(i)) : cp.SpotWorld(SpotOf(bot)), cp != null ? cp.transform.rotation : root.rotation);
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
                (RC.ShutterWay(seed) > 0 ? "+" : "-") + ", score " + RC.ScoreOf(seed) + ", votives " + RC.VotivePattern(seed) + ", tunes " + string.Join("/", Enumerable.Range(0, RC.KeyboardCount).Select(b => RC.TuneOf(seed, b))) + ")");
            if (run > 0 || NoCapture) return;
            Vector3 In(RC.Turned f, double right, double on, double y)
            {
                f.To(right, on, out double x, out double z);
                return new Vector3(F(x), F(y), F(z));
            }
            Vector3 stairEye = new Vector3(3f, 9.5f, 20f), stairAt = Stand(9.5, 19.4, 1f);
            void Shots(string name, Vector3 eye, Vector3 target, float view, params float[] times)
            {
                foreach (float at in times) Later(at, "bots_" + at.ToString("000") + "s_" + name, eye, target, view);
            }
            Vector3 fontEye = new Vector3(-13.5f, 10.5f, 5.5f), fontAt = new Vector3(1.5f, -1.5f, F(RC.FontZ) + 1f);
            Vector3 lightEye = In(RC.LightFrame, 1, -4.5, RC.GalleryY + 4), lightAt = In(RC.LightFrame, 0, 22, RC.GalleryY + 1), sideEye = new Vector3(2f, 17f, 55.7f), sideAt = In(RC.LightFrame, 0, 19, RC.GalleryY - 1);
            Vector3 organEye = In(RC.OrganFrame, 4, -9, RC.NaveY + 6), organAt = In(RC.OrganFrame, 0, 2, 1.5), hornEye = new Vector3(-13f, 9.5f, 76.7f), hornAt = new Vector3(-26f, 5.5f, 79.2f);
            Vector3 swingEye = new Vector3(-20.5f, 11f, 102.7f), swingAt = new Vector3(-1f, 8f, 108.7f), wayEye = In(RC.BridgeFrame, 0, -4.2, RC.GalleryY + 3.4), wayAt = In(RC.BridgeFrame, 0, 14, RC.GalleryY + 1.2);
            if (from == 0)
            {
                Shots("font", fontEye, fontAt, 72f, 3f, 6f, 10f, 15f, 21f, 28f);
                Shots("stair", stairEye, stairAt, 66f, 14f, 20f, 26f, 33f, 41f);
                Shots("stair_west", East(1, stairEye), East(1, stairAt), 66f, 16f, 24f, 31f, 38f);
                Shots("doors", new Vector3(-4.5f, F(RC.LoftY) + 5f, F(RC.TerraceZ0) - 1f), new Vector3(1f, F(RC.LoftY) + 1f, F(RC.FacadeZ)), 78f, 18f, 24f, 30f, 36f, 42f, 50f);
                Shots("porch", new Vector3(3f, F(RC.LoftY) + 4f, F(RC.NaveZ0) + 1f), new Vector3(-1f, F(RC.LoftY), F(RC.ScreenZ)), 80f, 27f, 39f);
                Shots("chute", In(RC.ChuteFrame, 2, -3, RC.LoftY + 6.5), In(RC.ChuteFrame, 0, 13, 0), 70f, 26f, 34f, 42f, 54f);
                Shots("organ", organEye, organAt, 72f, 45f, 60f, 75f);
                Shots("light", lightEye, lightAt, 68f, 60f, 75f, 90f);
                Shots("nave", sideEye, sideAt, 75f, 60f, 75f, 90f, 105f, 120f);
                Shots("trumpets", hornEye, hornAt, 70f, 50f, 65f, 80f);
                Shots("censers", swingEye, swingAt, 75f, 95f, 110f, 125f, 140f);
            }
            if (from == 1)
            {
                Shots("stair", stairEye, stairAt, 66f, 2f, 4f, 6f, 8.5f, 11f, 14f, 18f);
                Shots("stair_west", East(1, stairEye), East(1, stairAt), 66f, 3f, 7f, 12f);
                Shots("stair_foot", Stand(-3.4, 18.6, 2.7f), Stand(9.5, 19.2, 1.2f), 68f, 3f, 5f, 7f, 10f);
                Shots("stair_down", Stand(19.5, 19, 2.9f), Stand(6.7, 19, .3f), 72f, 6f, 9f, 12f, 16f);
            }
            if (from >= 6 && from <= 8 || split >= 6 && split <= 8)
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
                foreach (double r in new[] { 6.5, 10.9 })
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
                Log("Jet trial result: " + (ok ? "PASS" : "FAIL") + " - of " + stood + " pawns " + carried + " came down on the terrace");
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
                string where = p.y > RC.LoftY - .2 && p.z > RC.TerraceZ0 - .3 ? "over" : p.y > RC.RimY - .2 ? "RIM" : "WATER";
                stood++;
                if (where == "over") carried++;
                lines.Add(N(Angle(i)) + ": " + where + " " + V(p) + " top " + N(bots[i].Was.y) + (bots[i].Mini != null && bots[i].Mini.Down ? " DOWN" : ""));
            }
            Log("Jet, " + count + " " + v.what + " (" + N(v.radius) + " m out) - " + string.Join("; ", lines));
            volley++;
            volleyStage = 0;
        }

        // ------------------------------------------------------------------ the walls of water's trial

        // A pawn put on a dish: when that dish's middle comes to the wall, when the wall took it and where that threw it.
        sealed class Ferried
        {
            public int Bot, Dish;
            public bool Took, Water, Past, ThrownPast;
            public float Meets, TookAt, TookOut, Delay;
            public Vector3 Land;
        }

        static readonly string[] ferries = { "standing", "knocked down", "leaping at it", "on the inner ring" };
        static readonly List<Ferried> ferried = new List<Ferried>();
        static readonly List<string> astray = new List<string>();      // what went wrong
        static int ferriedInto, sweptAway;
        const int FerryTurns = 4, InnerWay = 3;
        const float FerryOver = 5.5f, InnerOver = 10f;

        static void WallTook(ICharacterDriver driver, KillVolume volume, bool wall)
        {
            var bot = Find(driver);
            var f = bot == null ? null : ferried.FirstOrDefault(x => x.Bot == bot.Index);
            if (f == null || f.Took || f.Water) return;
            var p = Local(bot.Hips.position);
            f.Took = wall;
            f.Water = !wall;
            f.TookAt = Time.time;
            f.Delay = volume.RespawnDelay;
            f.TookOut = Flat(p - new Vector3(F(RC.FontX), 0f, F(RC.FontZ))).magnitude;
        }

        static void Walls(float now)
        {
            if (volley == ferries.Length * FerryTurns)
            {
                foreach (string e in errors.Select(e => e.Split('\n')[0]).Distinct()) Log("ERROR logged in Play: " + e);
                foreach (string wrong in astray) Log("  WRONG " + wrong);
                bool ok = astray.Count == 0 && errors.Count == 0 && ferriedInto > 0;
                Log("Wall trial result: " + (ok ? "PASS" : "FAIL") + " - of " + ferriedInto + " pawns ferried into a wall of water " + sweptAway + " taken by it; the inner ring's left alone");
                CourseSkills.PawnRush = false;
                StopPlay(ok ? 0 : 1);
                return;
            }
            int way = volley / FerryTurns;
            double t = ObstacleClock.Now;
            if (volleyStage == 0)
            {
                ferried.Clear();
                for (int k = 0; k < RC.DishCount && ferried.Count < bots.Count; k++)
                {
                    var at = DishAt(k, t);
                    bool inner = RC.DishAtTime(t, seed, k).Out < (RC.InnerR + RC.OuterR) / 2;
                    if (way == InnerWay)
                    {
                        if (inner) ferried.Add(new Ferried { Bot = ferried.Count, Dish = k });
                        continue;
                    }
                    if (inner || RC.WallOff(at.x, at.z, out _, out bool past) < RC.DishR + .5) continue;
                    for (double u = 1.1; u <= 1.5; u += .05)
                    {
                        var then = DishAt(k, t + u);
                        if (RC.WallOff(then.x, then.z, out double along, out _) > .12 || along < RC.WallIn + .8) continue;
                        ferried.Add(new Ferried { Bot = ferried.Count, Dish = k, Meets = now + F(u), Past = past });
                        break;
                    }
                }
                if (ferried.Count < (way == InnerWay ? 4 : 2)) return;
                foreach (var bot in bots)
                {
                    var f = ferried.FirstOrDefault(x => x.Bot == bot.Index);
                    bot.Driver.SetCommand(default);
                    bot.Driver.Teleport(World(f != null ? DishAt(f.Dish, t) + Vector3.up * .03f : new Vector3(-11f + 2f * bot.Index, 0f, -40f)), root.rotation * (f != null ? Quaternion.LookRotation(Flat(DishAt(f.Dish, t + 1) - DishAt(f.Dish, t))) : Quaternion.identity));
                }
                startAt = now;
                volleyStage = 1;
                if (NoCapture || volley % FerryTurns != 0 || way == InnerWay) return;
                var mine = ferried[0];
                Vector3 into = DishAt(mine.Dish, t + (mine.Meets - now)), middle = new Vector3(F(RC.FontX), into.y, F(RC.FontZ));
                Vector3 eye = into + Quaternion.Euler(0f, 200f, 0f) * (into - middle).normalized * 5.5f + (DishAt(mine.Dish, t) - into).normalized * 3f + Vector3.up * 2.6f;
                foreach (float after in new[] { -.15f, .15f, .45f, .9f }) Later(mine.Meets - now + after, "walls_" + way + "_" + Mathf.RoundToInt(after * 100f + 20f).ToString("000"), eye, into + Vector3.up * .8f, 68f);
                return;
            }
            float since = now - startAt;
            foreach (var f in ferried)
            {
                var bot = bots[f.Bot];
                var p = Local(bot.Hips.position);
                float left = f.Meets - now;
                if (way == 1 && since > .3f && left > 0f && bot.Mini != null && !bot.Mini.Down) (bot.Driver as IHitReceiver)?.ApplyHit(Vector3.up * .5f, 3f, 0f, true);
                bool leap = way == 2 && !f.Took && left < .75f && left > 0f;
                bot.Driver.SetCommand(leap ? new CharacterCommand { Move = root.TransformDirection(Flat(DishAt(f.Dish, t + .5) - DishAt(f.Dish, t)).normalized), Jump = left < .45f } : default);
                // (Nobody puts a pawn back here: a run's bots are put back after the volume's delay, as in the game.)
                if (!f.Took || now > f.TookAt + f.Delay) continue;
                RC.WallOff(p.x, p.z, out _, out f.ThrownPast);
                f.Land = p;
            }
            if (since < (way == InnerWay ? InnerOver : FerryOver)) return;
            var lines = new List<string>();
            foreach (var f in ferried)
            {
                string who = ferries[way] + ", dish " + f.Dish + (f.Past ? " from the landing's side" : " from the entry's side");
                if (way == InnerWay)
                {
                    if (f.Took && f.TookOut < RC.WallIn - .3) astray.Add(who + ": taken " + N(f.TookOut) + " m out");
                    lines.Add(f.Dish + ": " + (f.Took ? "taken " + N(f.TookOut) + " m out" : f.Water ? "in the water" : "left alone"));
                    continue;
                }
                ferriedInto++;
                if (f.Took) sweptAway++;
                if (!f.Took) astray.Add(who + ": " + (f.Water ? "in the water before it" : "NOT TAKEN, now at " + V(Local(bots[f.Bot].Hips.position))));
                else if (f.ThrownPast != f.Past) astray.Add(who + ": thrown through to the other side, " + V(f.Land));
                lines.Add(f.Dish + (f.Past ? " (landing's side)" : "") + ": " + (f.Took ? "taken " + N(f.TookAt - f.Meets) + " s after its middle met it, last seen at " + V(f.Land) : f.Water ? "WATER" : "NOT TAKEN"));
            }
            Log("Walls, " + ferries[way] + " - " + string.Join("; ", lines));
            volley++;
            volleyStage = 0;
        }

        // ------------------------------------------------------------------ the votive candles' bench

        // Every bot goes down again and again, for each pattern of empty sockets PinSeconds long; whoever drops into a socket begins again at the top, as
        // in a round. One row of slides.csv for every way from the porch's edge to the foot: the pattern, the falls on the way, how often it was thrown,
        // how long the last slide took and the whole of it.
        static readonly List<(int pattern, Policy policy, bool leaper, int slides, int throws, float slide, float all)> slides = new List<(int, Policy, bool, int, int, float, float)>();
        static float pinsBegan;
        const float PinsAfter = 25f;
        const int Porch = 4;

        static void Descend(int i, float now)
        {
            var old = bots[i];
            var bot = bots[i] = Make(i, old.Body);
            bot.Pawn = old.Pawn;
            bot.Parts = old.Parts;
            bot.Bodies = old.Bodies;
            foreach (var body in bot.Bodies ?? new Rigidbody[0]) if (body.TryGetComponent<Ear>(out var ear)) ear.Owner = bot;
            bot.HighestNumber = bot.From = Porch;
            bot.Highest = checkpoints[Porch];
            bot.Slides = old.Slides;
            bot.Hops = bot.Slides;                    // how many it had been down before
            bot.Driver.Teleport(bot.Highest.SpotWorld(i % 6), bot.Highest.transform.rotation);
            bot.Driver.SetCommand(default);
            WayFrom(bot, Porch);
            bot.Started = bot.CheckTime = now;
            bot.SettledAt = now + .6f;
            bot.CheckAt = bot.Was = Local(bot.Hips.position);
            bot.Running = true;
        }

        static void Pins(float now, float dt)
        {
            float each = Mathf.Clamp(Arg("-chapelSeconds", 15), 5, 300);
            if (volleyStage == 0)
            {
                if (volley == RC.VotivePatternCount) { PinsDone(); return; }
                seed = firstSeed;
                while (RC.VotivePattern(seed) != volley) seed++;
                section.Configure(Slot, seed, TeamSize, ObstacleClock.Now);
                for (int i = 0; i < bots.Count; i++) Descend(i, now);
                pinsBegan = now;
                volleyStage = 1;
                if (NoCapture || volley % 2 != 0) return;
                Vector3 In(double right, double on, double y)
                {
                    RC.ChuteFrame.To(right, on, out double x, out double z);
                    return new Vector3(F(x), F(y), F(z));
                }
                Later(2.2f, "pins_" + volley + "_a", In(0, -3.4, RC.LoftY + 6), In(0, 11, 1), 72f);
                Later(4.4f, "pins_" + volley + "_b", In(1.5, 3, RC.ChuteY(3) + 2), In(0, 14, RC.ChuteY(14)), 70f);
                Later(6.4f, "pins_" + volley + "_c", In(-3.5, RC.ChuteRun + 4, 3), In(0, 12, 0), 70f);
                return;
            }
            Respawns(now);
            Drive(now, dt);
            Throws();
            for (int i = 0; i < bots.Count; i++)
            {
                var bot = bots[i];
                if (!bot.Running || bot.Next < 1) continue;
                slides.Add((volley, bot.Policy, Leaper(bot), bot.Slides - bot.Hops, bot.Thrown, now - bot.OverAt, now - bot.FirstOver));
                if (now - pinsBegan < each) { Descend(i, now); continue; }
                bot.Running = false;
                bot.Driver.SetCommand(default);
                bot.Driver.Teleport(World(new Vector3(-11f + 2f * i, 0f, -40f)), root.rotation);
            }
            if (bots.Any(b => b.Running) && now - pinsBegan < each + PinsAfter) return;
            foreach (var bot in bots) if (bot.Running) Note(bot, "still on its way down after " + N(now - bot.Started) + " s", Local(bot.Hips.position), now);
            volley++;
            volleyStage = 0;
        }

        // Whom the glasses threw since the last look (the last of them, should there be several).
        static void Throws()
        {
            if (votives.Thrown == glassThrows) return;
            var bot = Find(votives.LastThrown);
            if (bot != null)
            {
                bot.Thrown += votives.Thrown - glassThrows;
                if (PinsOnly) bot.Glasses.Add(votives.LastGlass);
            }
            glassThrows = votives.Thrown;
        }

        static void SlideEnds(Bot bot, float now, bool fell)
        {
            if (!PinsOnly || slideWays.Length > 2000000) return;
            var p = Local(bot.Hips.position);
            RC.ChuteFrame.From(p.x, p.z, out double u, out double on);
            slideWays.Append(string.Join(",", volley, bot.Policy, Leaper(bot) ? 1 : 0, fell ? 1 : 0, N(F(u)), N(F(on * RC.ChuteLong / RC.ChuteRun)), N(now - bot.OverAt), string.Join(" ", bot.Glasses), string.Join(" ", bot.Rows.Select(x => float.IsNaN(x) ? "-" : N(x))))).Append('\n');
            bot.Glasses.Clear();
            for (int r = 0; r < RC.VotiveRows; r++) bot.Rows[r] = float.NaN;
        }

        // Where it came by each row of candles, the first time.
        static void ByRows(Bot bot, double u, double w)
        {
            for (int r = 0; r < RC.VotiveRows; r++)
                if (float.IsNaN(bot.Rows[r]) && w >= RC.VotiveW[Array.IndexOf(RC.VotiveRow, r)]) bot.Rows[r] = F(u);
        }

        static readonly StringBuilder slideWays = new StringBuilder();

        static void PinsDone()
        {
            Log("");
            Log("Down the votive candles (the porch's edge to the foot; bots, not people):");
            void Say(string what, Func<(int pattern, Policy policy, bool leaper, int slides, int throws, float slide, float all), bool> which)
            {
                var set = slides.Where(which).ToList();
                if (set.Count == 0) return;
                int ways = set.Sum(s => s.slides), falls = ways - set.Count;
                var slide = set.Select(s => s.slide).OrderBy(x => x).ToList();
                var all = set.Select(s => s.all).OrderBy(x => x).ToList();
                float At(List<float> a, float share) => a[Mathf.Clamp(Mathf.RoundToInt(share * (a.Count - 1)), 0, a.Count - 1)];
                Log("  " + what.PadRight(22) + set.Count + " down, of " + ways + " slides " + falls + " fell (" + (100f * falls / ways).ToString("0", CultureInfo.InvariantCulture) + " %), thrown " + N(set.Sum(s => (float)s.throws) / ways) +
                    " a slide, a slide " + N(At(slide, .1f)) + " / " + N(At(slide, .5f)) + " / " + N(At(slide, .9f)) + " s, with the falls " + N(At(all, .5f)) + ", nine of ten in " + N(At(all, .9f)));
            }
            foreach (Policy policy in Enum.GetValues(typeof(Policy)))
            {
                Say(policy.ToString(), s => s.policy == policy);
                if (policy != Policy.Careful) foreach (bool leaper in new[] { true, false }) Say(leaper ? "  with a jump first" : "  without", s => s.policy == policy && s.leaper == leaper);
            }
            for (int k = 0; k < RC.VotivePatternCount; k++)
            {
                int pattern = k;
                Say("pattern " + k + " Run", s => s.pattern == pattern && s.policy == Policy.Run);
                Say("pattern " + k + " Sprint", s => s.pattern == pattern && s.policy == Policy.Sprint);
            }
            Log("Anomalies: " + anomalies.Count);
            foreach (string a in anomalies) Log("  " + a);
            foreach (string e in errors.Select(e => e.Split('\n')[0]).Distinct()) Log("ERROR logged in Play: " + e);
            var rows = new StringBuilder("pattern,policy,leaper,slides,throws,slide,all\n");
            foreach (var s in slides) rows.Append(string.Join(",", s.pattern, s.policy, s.leaper ? 1 : 0, s.slides, s.throws, N(s.slide), N(s.all))).Append('\n');
            File.WriteAllText(Path.Combine(Folder, "slides.csv"), rows.ToString());
            File.WriteAllText(Path.Combine(Folder, "slideways.csv"), "pattern,policy,leaper,fell,u,w,after,glasses,rows\n" + slideWays);
            File.WriteAllText(Path.Combine(Folder, "trace.csv"), trace.ToString());
            File.WriteAllText(Path.Combine(Folder, "flings.txt"), flings.Length > 0 ? flings.ToString() : "nobody was thrown\n");
            Log("Votive bench result: " + (errors.Count == 0 ? "DONE" : "DONE with " + errors.Count + " errors in Play") + " (bot proxies)");
            CourseSkills.PawnRush = false;
            StopPlay(errors.Count == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------ the waves' bench

        // Pawns put on the stair between two waves, each in another place, all doing one thing as the next one comes, once on the east stair and once on the west one: whom it takes,
        // how far down each stands again and after how long. Nobody may be left above it unharmed or go over the balustrade; nobody may be taken
        // who stands two to a shell.
        static readonly (string what, float speed, float jumps, float dives, bool down, bool hollow)[] washes =
        {
            ("standing", 0f, 0f, 0f, false, false), ("running up at it", 2.5f, 0f, 0f, false, false), ("sprinting at it", 3.6f, 0f, 0f, false, false), ("jumping where it stands", 0f, .3f, 0f, false, false),
            ("jumping early", 2.5f, .4f, 0f, false, false), ("jumping late", 2.5f, .2f, 0f, false, false), ("diving at it", 2.5f, 0f, .3f, false, false), ("diving late", 3.6f, 0f, .12f, false, false),
            ("jumping, then diving", 3.6f, .45f, .2f, false, false), ("knocked down before", 0f, 0f, 0f, true, false), ("in the shells", 0f, 0f, 0f, false, true),
        };
        const int WashTurns = RC.StairCount;
        const float WashPlaced = 3.35f, WashLong = 5.6f;      // they are put there so long after the wave before; so long after theirs came down it is over

        sealed class Wash
        {
            public bool Took, Stood, Jumped, Dived, Knocked;
            public bool Dry;                                  // as the wave came to it it had got into a shell's hollow, or lay down at the grating
            public int With;                                  // how many share its shell
            public float TookAt, TookS, StoodAt, StoodS, Top = -9f, PlacedS, PlacedR;
            public string Wrong;
        }

        static Wash[] wash = new Wash[0];
        static float washBegan;                               // when the wave they wait for comes down on the steps
        static readonly List<(int kind, int bot, Wash was)> washed = new List<(int, int, Wash)>();
        static readonly StringBuilder washRows = new StringBuilder();     // whom the waves took in a run

        static void Waves(float now)
        {
            if (volley >= washes.Length * WashTurns) { WavesDone(); return; }
            int kind = volley % washes.Length, turn = volley / washes.Length;
            var v = washes[kind];
            double since = RC.WaveSince(ObstacleClock.Now, seed, turn);
            if (volleyStage == 0)
            {
                if (since < WashPlaced || since > WashPlaced + .1) return;
                washBegan = now + F(RC.WavePeriod - since);
                wash = bots.Select(b => new Wash()).ToArray();
                for (int i = 0; i < bots.Count; i++)
                {
                    double s, r;
                    if (v.hollow)
                    {
                        int k = i % RC.ScallopCount;
                        wash[i].With = bots.Count / RC.ScallopCount + (k < bots.Count % RC.ScallopCount ? 1 : 0);
                        var place = Rooms[Mathf.Min(i / RC.ScallopCount, Rooms.Length - 1)];
                        RC.FromScallop(k, place.c, place.d, out s, out r);
                    }
                    else
                    {
                        s = 1.4 + (v.speed > 0f ? 11.2 : 15.4) * ((i + .5 * turn + .13 * kind) % bots.Count) / bots.Count;     // (whoever runs up meets it on the stair, not on the balcony)
                        double across = (i * .618 + kind * .37 + turn * .21) % 1;
                        r = RC.StairIn + .45 + across * (RC.WallAt(RC.StairAngle(s)) - RC.StairIn - .9);
                        for (int k = 0; k < RC.ScallopCount; k++)
                        {
                            RC.ByScallop(k, s, r, out double c, out double d);
                            if (Math.Abs(c) < 1.35 && d > -1 && d < 1.1) r = RC.LaneR(s);
                        }
                    }
                    wash[i].PlacedS = F(s);
                    wash[i].PlacedR = F(r);
                    bots[i].Driver.SetCommand(default);
                    bots[i].Side = turn;
                    bots[i].Driver.Teleport(World(East(turn, Stand(s, r, .05f))), root.rotation * Quaternion.LookRotation(East(turn, Toward(Stand(s, r, 0f), Stand(s + 1, r, 0f)))));
                }
                volleyStage = 1;
                if (NoCapture || turn != 0) return;
                string name = "waves_" + kind.ToString("00") + "_" + v.what.Replace(" ", "_").Replace(",", "");
                foreach (float at in new[] { .6f, 1.5f, 2.6f }) Later(washBegan - now + at, name + "_" + (at * 10f).ToString("00"), new Vector3(3f, 9.5f, 20f), Stand(9.5, 19.4, 1f), 60f);
                // As the first of them sees it whose wave it is: the follow camera, five metres down the stair's bend from him, and the window kept open before him.
                MiniGameBase.LocalDriver = bots[0].Driver;
                var mine = Stand(wash[0].PlacedS, wash[0].PlacedR, .65f);
                var eye = Stand(wash[0].PlacedS - 4.83, 18.7, 0f);
                eye.y = mine.y + 1.3f;
                float comes = F((RC.WaveS0 - wash[0].PlacedS) / RC.WaveSpeed);
                foreach (float at in new[] { -.25f, 0f, .12f, .25f, .45f, .7f }) Later(washBegan - now + comes + at, name + "_mine_" + Mathf.RoundToInt(comes * 100f + at * 100f).ToString("000"), eye, mine, 60f);
                return;
            }
            float into = now - washBegan;
            for (int i = 0; i < bots.Count; i++)
            {
                var bot = bots[i];
                var w = wash[i];
                var p = East(turn, Local(bot.Hips.position));
                double s = StairPlace(p, out double r);
                float over = p.y - F(RC.StairY(RC.StairAngle(s))), off = F(RC.WaveS0 - RC.WaveSpeed * into - s), meets = off / (F(RC.WaveSpeed) + v.speed);
                bot.Feet = OnFeet(bot);
                if (Mathf.Abs(off) < 1f) w.Top = Mathf.Max(w.Top, over);
                if (Mathf.Abs(off) < .4f && (RC.WaveRoof(s, r) > over || s < RC.WaveS1 + 1.1)) w.Dry = true;
                if (w.Wrong == null && s > 1.7 && s < RC.StairLong && r < RC.StairIn - .15) w.Wrong = "over the balustrade at " + V(p);
                if (w.Wrong == null && s > 0 && r > RC.StairIn && over < -.35f) w.Wrong = "under the steps at " + V(p);
                var ahead = root.TransformDirection(East(turn, Toward(p, Stand(s + 1.5, RC.LaneR(s + 1.5), 0f))));
                var command = new CharacterCommand { Aim = ahead };
                if (!w.Took && !v.hollow && into > -.8f)
                {
                    if (v.speed > 0f && meets < 1.2f && meets > -.3f) { command.Move = ahead; command.Sprint = v.speed > 3f; }
                    if (v.jumps > 0f && !w.Jumped && meets < v.jumps) command.Jump = w.Jumped = true;
                    if (v.dives > 0f && !w.Dived && meets < v.dives) command.Shove = w.Dived = true;
                    if (v.down && !w.Knocked && meets < 1f) { w.Knocked = true; (bot.Driver as IHitReceiver)?.ApplyHit(Vector3.up * .5f, 2f, 0f, true); }
                }
                bot.Driver.SetCommand(command);
                if (!w.Took || w.Stood || now - w.TookAt < .3f || !bot.Feet || bot.Mini == null || bot.Mini.Down) continue;
                w.Stood = true;
                w.StoodAt = now;
                w.StoodS = F(s);
            }
            if (into < WashLong) return;
            for (int i = 0; i < bots.Count; i++) washed.Add((kind, i, wash[i]));
            volley++;
            volleyStage = 0;
        }

        static void WavesDone()
        {
            MiniGameBase.LocalDriver = null;
            Log("");
            Log("Pawns before the waves (" + RC.WaveTall.ToString("0.0", CultureInfo.InvariantCulture) + " m high, " + RC.WaveSpeed + " m/s, one every " + RC.WavePeriod.ToString("0.0", CultureInfo.InvariantCulture) + " s; bots, not people):");
            float At(List<float> a, float share) => a[Mathf.Clamp(Mathf.RoundToInt(share * (a.Count - 1)), 0, a.Count - 1)];
            string Spread(IEnumerable<float> all, string unit)
            {
                var a = all.OrderBy(x => x).ToList();
                return a.Count == 0 ? "-" : N(At(a, .1f)) + " / " + N(At(a, .5f)) + " / " + N(At(a, .9f)) + unit;
            }
            int unharmed = 0, wrong = 0, wet = 0, lying = 0;
            for (int k = 0; k < washes.Length; k++)
            {
                var set = washed.Where(x => x.kind == k).Select(x => x.was).ToList();
                var up = set.Where(w => w.Took && w.Stood).ToList();
                string line = "  " + washes[k].what.PadRight(24);
                if (washes[k].hollow)
                {
                    foreach (var g in set.GroupBy(w => w.With).OrderBy(g => g.Key)) line += g.Key + " to a shell: " + g.Count(w => w.Took) + " of " + g.Count() + " taken; ";
                    wet += set.Count(w => w.Took && w.With <= 2);
                }
                else
                {
                    int dry = set.Count(w => !w.Took && w.Dry);
                    line += set.Count(w => w.Took) + " of " + set.Count + " taken" + (dry > 0 ? " (" + dry + " had got into a shell or lay at the grating)" : "") + "; stand again after " + Spread(up.Select(w => w.StoodAt - w.TookAt), " s") + ", " + Spread(up.Select(w => w.TookS - w.StoodS), " m down") + "; hips up to " +
                            N(set.Max(w => w.Top)) + " m over the steps before it";
                    unharmed += set.Count(w => !w.Took && !w.Dry);
                }
                lying += set.Count(w => w.Took && !w.Stood);
                wrong += set.Count(w => w.Wrong != null);
                Log(line);
            }
            foreach (var x in washed.Where(x => x.was.Wrong != null || x.was.Took && !x.was.Stood || !x.was.Took && !x.was.Dry && !washes[x.kind].hollow))
                Log("  " + washes[x.kind].what + ", put at " + N(x.was.PlacedS) + " m up, " + N(x.was.PlacedR) + " out: " + (x.was.Wrong ?? (x.was.Took ? "taken and not up again" : "NOT TAKEN, hips " + N(x.was.Top) + " m up")));
            var rows = new StringBuilder("kind,bot,with,s,r,took,dry,took_s,top,stood,after,down,wrong\n");
            foreach (var x in washed)
                rows.Append(string.Join(",", washes[x.kind].what.Replace(",", ""), x.bot + 1, x.was.With, N(x.was.PlacedS), N(x.was.PlacedR), x.was.Took ? 1 : 0, x.was.Dry ? 1 : 0, N(x.was.TookS), N(x.was.Top), x.was.Stood ? 1 : 0,
                                        N(x.was.StoodAt - x.was.TookAt), N(x.was.TookS - x.was.StoodS), x.was.Wrong)).Append('\n');
            File.WriteAllText(Path.Combine(Folder, "waves.csv"), rows.ToString());
            foreach (string e in errors.Select(e => e.Split('\n')[0]).Distinct()) Log("ERROR logged in Play: " + e);
            bool ok = unharmed == 0 && wrong == 0 && wet == 0 && lying == 0 && errors.Count == 0;
            Log("Wave bench result: " + (ok ? "PASS" : "FAIL") + " - left standing above a wave " + unharmed + ", out of bounds " + wrong + ", taken two to a shell " + wet + ", not up again " + lying + " (bot proxies)");
            CourseSkills.PawnRush = false;
            StopPlay(ok ? 0 : 1);
        }

        // A wave takes somebody: in a run, where he was, where he was going and with how many (washed.csv).
        static void OnWave(ICharacterDriver driver, double s)
        {
            var bot = Find(driver);
            if (bot == null || root == null) return;
            float now = Time.time;
            if (WavesOnly)
            {
                var w = bot.Index < wash.Length ? wash[bot.Index] : null;
                if (w == null || w.Took || volleyStage == 0) return;
                w.Took = true;
                w.TookAt = now;
                w.TookS = F(s);
                return;
            }
            if (!bot.Running || bot.Done) return;
            var p = East(bot.Side, Local(bot.Hips.position));
            StairPlace(p, out double r);
            int k = Mathf.Clamp(Mathf.FloorToInt(F((s + .8) / RC.ScallopGap)) - 1, 0, RC.ScallopCount - 1);      // the shell over it, or the one it is beside
            RC.ByScallop(k, s, r, out double c, out double d);
            bot.Washed++;
            washRows.Append(string.Join(",", run + 1, bot.Index + 1, bot.Policy, bot.Side == 0 ? "east" : "west", N(now - bot.Started), N(F(s)), N(F(r)), bot.Goal, k, F(c).ToString("0.00", CultureInfo.InvariantCulture), F(d).ToString("0.00", CultureInfo.InvariantCulture), Crowd(bot, k),
                                        bot.Mini != null && bot.Mini.Down ? 1 : 0)).Append('\n');
            bot.Goal = NoGoal;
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
            bot.Mouth = float.NaN;
            bot.OverAt = -1f;
            bot.Goal = NoGoal;
            bot.LeapAt = -1f;
            if (cp == 1 || cp == 2) bot.Side = cp - 1;
            float spread = Spread(bot);
            if (cp <= 0) Add(bot, Step.Font);
            if (cp <= 2) Add(bot, Step.Stair);
            if (cp <= 3) Add(bot, Step.Drum);
            if (cp <= 4) Add(bot, Step.Chute);
            if (cp <= 5)
            {
                RC.OrganFrame.To(spread * 2.2, -2.4, out double x, out double z);
                Pass(bot, x, RC.NaveY, z, 1.4f);
                Add(bot, Step.Keys);
            }
            if (cp <= 6) Add(bot, Step.Trumpets);
            if (cp <= 7) Pass(bot, -27 + spread * .4, RC.GalleryY, 64.7, 1f);
            if (cp <= 8) Add(bot, Step.Light);
            if (cp <= 9)
            {
                Pass(bot, 1.2 + spread * .5, RC.GalleryY, 88.3, 1.2f);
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
                bot.Waiting = bot.Grab = bot.Dive = false;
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
                if (step == Step.Pass || step == Step.Stair) jump |= Unstick(bot, dir, now);
                if (bot.Waiting && bot.WaitKind != null) bot.WaitBy[bot.WaitKind] = (bot.WaitBy.TryGetValue(bot.WaitKind, out float w) ? w : 0f) + dt;
                if (jump && now - bot.LastJump < .45f) jump = false;
                if (jump) bot.LastJump = now;
                bool sprint = Sprinting(bot, step);
                var move = root.TransformDirection(Vector3.ClampMagnitude(Flat(dir), 1f));
                var aim = move.sqrMagnitude > 1e-4f ? move.normalized : root.forward;
                bool dive = bot.Dive && now - bot.LastDive > .3f;
                if (dive) bot.LastDive = now;
                bot.Driver.SetCommand(new CharacterCommand { Move = move, Sprint = sprint, Jump = jump, Shove = dive, Grab = bot.Grab, Aim = aim });
                Watch(bot, p, now);
                HopEnds(bot, p, now);
                bot.Was = p;
                if (tracing)
                    trace.Append(string.Join(",", bot.Index + 1, bot.Policy, N(now - bot.Started), N(p.x), N(p.y), N(p.z), bot.Beat, step, bot.Feet ? 1 : 0, bot.Waiting ? bot.WaitKind : "",
                                             bot.Mini != null ? N(bot.Mini.Stamina01) : "", PawnClimbing(bot) ? 1 : 0, run + 1)).Append('\n');
                if (p.z >= RC.ExitZ - 1.2 && p.y > RC.ExitY - .3) Through(bot, now);
            }
        }

        static void Through(Bot bot, float now)
        {
            bot.Done = true;
            bot.FinishedAt = now;
            EditorApplication.delayCall += () => { if (EditorApplication.isPlaying && bot.Done && bots.Contains(bot)) bot.Driver.Teleport(World(new Vector3(-11f + 2f * bot.Index, 0f, -40f)), root.rotation); };
        }

        static bool Sprinting(Bot bot, Step step)
        {
            if (bot.Waiting || bot.Held || (bot.Mini != null && bot.Mini.Stamina01 < .12f)) return false;
            // Nobody sprints about on a dish, a trumpet or a censer - but for a hop at a sprint -, nor before the keys but to one far off; on the stair
            // whoever is in a hurry.
            if (step == Step.Font || step == Step.Stair || step == Step.Censers || step == Step.Keys) return bot.HopFast;
            if (bot.Policy == Policy.Run || step == Step.Trumpets) return false;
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
                case Step.Stair: return Stair(bot, p, now, ref dir, ref jump);
                case Step.Chute: return Chute(bot, p, now, ref dir, ref jump);
                case Step.Keys: return Keys(bot, p, now, ref dir, ref jump);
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

        // Which way it sets out over the font: 0 the wide ring round to the east landing, 1 the outer ring to the west one, 2 the angel's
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

        // How many seconds from a landing a dish looks to be at t, by what a player sees: which way the whirl runs just now and how long it has
        // been doing so, its ring's pace, the walls of water, its candles when it is about to change rings. A hop from ring to ring counts for
        // RingHop. Each sets out for one of the two landings and takes the other if that is nearer.
        const float RingHop = 4f;

        static float Ahead(Bot bot, int k, double t)
        {
            var at = RC.DishAtTime(t, seed, k);
            bool outer = !at.Wide && (at.Turning == 0 && at.Until <= RC.ChangeWarn ? !at.Outer : at.Outer);
            float cost = Mathf.Max(0, font.Riders(k) - 1) * 1.5f, left = F(RC.WhirlTurns(t, seed, out int way));
            // One that is about to go into a wall has to be left again at once.
            if (at.Wide || outer || at.Turning != 0)
                for (float u = 0f; u < 3.5f; u += .5f)
                    if (RC.DishInWall(t + u, seed, k)) { cost += (3.5f - u) * 2f; break; }
            int go = FontWay(bot);
            if (go == 2 && bot.BasinSince < 0f) return cost + (at.Wide ? 2f * RingHop : outer ? RingHop : 0f);     // for the basin: any dish of the inner ring
            double a = at.Angle, wide = -360 / RC.WideTurn * way, mid = 360 / RC.OuterTurn * way, inn = -360 / RC.InnerTurn * way;
            if (Math.Min(a, 360 - a) > RC.WallA)
            {
                // Between the walls and the entry: only the inner ring gets past them.
                float pass = F((inn > 0 ? 360 - RC.WallA - a : a - RC.WallA) / Math.Abs(inn));
                return cost + pass + 2f * RingHop + (at.Wide ? 2f * RingHop : outer ? RingHop : 0f);
            }
            // (or on from dish to dish: the nearer to a landing the sooner)
            float round = F(Math.Min(a, 360 - a)), onWide = Mathf.Min(Round(a, wide, left, go, true), RingHop + 3f + .05f * Mathf.Max(F(RC.LandingA0) - round, round - F(RC.LandingA1), 0f));
            if (at.Wide) return cost + onWide;
            float onOuter = RingHop + Mathf.Min(onWide, Round(a, mid, left, go, true));
            return cost + (outer ? onOuter : RingHop + Mathf.Min(onOuter, RingHop + Round(a, inn, left, go, false)));
        }

        // Seconds until something `a` degrees round, at `rate` degrees a second for `left` seconds yet and then back, comes by a landing (one it did not
        // set out for counts a little more); a wall on its way: never.
        static float Round(double a, double rate, float left, int go, bool walls)
        {
            double at = a > 180 ? a - 360 : a, spent = 0;
            float best = 99f;
            for (int leg = 0; leg < 2; leg++)
            {
                for (int side = 0; side < RC.StairCount; side++)
                {
                    double lo = side == 0 ? RC.LandingA0 + 1 : 1 - RC.LandingA1, hi = side == 0 ? RC.LandingA1 - 1 : -1 - RC.LandingA0, way = at >= lo && at <= hi ? 0 : rate > 0 ? lo - at : at - hi;
                    if (way < 0 && !walls) way += 360;
                    if (way >= 0 && way / Math.Abs(rate) <= left) best = Mathf.Min(best, F(spent + way / Math.Abs(rate)) + (go == side || go == 2 ? 0f : 1.5f));
                }
                at += rate * left;
                if (walls && Math.Abs(at) > RC.WallA - 8) break;
                spent += left;
                rate = -rate;
                left = F((RC.WhirlShort + RC.WhirlLong) / 2);
            }
            return best;
        }

        // Whoever has seen what the walls do: the Run temper not before the water has had it once.
        static bool Looks(Bot bot) => bot.Policy != Policy.Run || bot.Falls > 0;

        // Whether a dish is no place to come down on at t: it is in a wall, or (whoever looks) about to go into one.
        static bool Doused(Bot bot, int k, double t) => RC.DishInWall(t, seed, k) || RC.DishInWall(t + (Looks(bot) ? 1.2 : .5), seed, k);

        // Whether it is time to look for a way off the dish it rides: a dish of the next ring comes by every two seconds or so, and whoever waits
        // for its rim to blink has one chance or none.
        static bool Leaving(Bot bot, int k, double t)
        {
            for (double u = 0; u <= (Looks(bot) ? 2.7 : 1.2); u += .3)
                if (RC.DishInWall(t + u, seed, k)) return true;
            return false;
        }

        // Whether the straight way there leads through a wall of water, or too close by one.
        static bool Through(Vector3 from, Vector3 to)
        {
            for (int i = 0; i <= 12; i++)
            {
                var at = Vector3.Lerp(from, to, i / 12f);
                if (RC.WallOff(at.x, at.z) < RC.WallHalf + RC.BodyHalf + .1) return true;
            }
            return false;
        }

        const double LandingMiddle = (RC.LandingA0 + RC.LandingA1) / 2;

        static bool Font(Bot bot, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            if (p.y > F(RC.LoftY) - .5f && bot.Feet && p.z > F(RC.TerraceZ0) - .4f) return false;
            double t = ObstacleClock.Now;
            RC.FontPolar(p.x, p.z, out double a, out double r);
            int on = p.y > F(RC.DishTop) - .05f && p.y < F(RC.DishTop) + 1.2f ? RC.DishAt(t, seed, p.x, p.z) : -1;
            // It has jumped, but the ray under it still finds the floor for a step or two: in the air already (it forgot there where
            // it was going and braked in mid-air, a quarter of all hops).
            bool aloft = !bot.Feet || bot.HopTo != NoHop && now - bot.LastJump < .25f;
            if (!aloft) bot.HopFast = false;
            if (bot.Feet && on >= 0)
            {
                if (on != bot.LastDish || now - bot.OnSeen > 1f) bot.OnSince = now;
                bot.OnSeen = now;
            }
            if (bot.Feet && on >= 0 && on != bot.LastDish)
            {
                bot.LastDish = on;
                bot.Hops++;
                var ring = RC.DishAtTime(t, seed, on);
                bot.Rings |= ring.Wide ? 1 : ring.Out > (RC.OuterR + RC.InnerR) / 2 ? 2 : 4;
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
            // On a landing, or a stair: that is over.
            if (r > RC.LandingIn - .15 && Math.Min(a, 360 - a) <= RC.LandingA1 + 3 && on < 0)
            {
                bot.HopTo = NoHop;
                bot.Side = p.x < F(RC.FontX) ? 1 : 0;
                return false;
            }
            if (r > RC.WaterR - .1 && p.y > RC.RimY - .1 && p.z > RC.BalconyZ1) { dir = Toward(p, new Vector3(F(RC.FontX), 0f, F(RC.FontZ))); return true; }
            if (p.z < RC.BalconyZ1 + .4 && p.y > -.2 && on < 0) return Board(bot, p, now, t, ref dir, ref jump);
            bot.HopTo = NoHop;
            // (the rings are 4.4 m apart, a run and a jump 4.55: with -.2 the careful ones never went from one to the other, 12-25)
            float sloppy = bot.Policy == Policy.Run ? .15f : bot.Policy == Policy.Sprint ? 0f : -.05f;
            bool basin = r < RC.BasinR + .25 && on < 0;
            if (basin)
            {
                // Waits for the jet as long as it has the patience, longer when candles are lit.
                if (bot.BasinSince < 0f) bot.BasinSince = now;
                bot.Rings |= 8;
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
                // Off to a landing as a shell of the wide ring passes it, as long as a jump reaches it. It goes on with the shell in the
                // air: straight out from where that carries it.
                if (r > RC.OuterR + 1 && Math.Abs(Math.Min(a, 360 - a) - LandingMiddle) < 24 && Hop(bot, p, on, ToLanding, u => LandingFor(p + DishDrift(from_, p) * F(u - t)), .3f, sloppy + .1f, ref dir, ref jump)) return true;
                // To the basin: whoever set out for it, and whoever sees the jet rise.
                bool rising = font.Phase == RC.JetRising && font.Since < RC.JetWarn - .7;
                if ((FontWay(bot) == 2 && bot.BasinSince < 0f || rising && bot.Policy != Policy.Run) &&
                    Hop(bot, p, on, ToBasin, u => BasinFor(p + DishDrift(from_, p) * F(u - t)), .5f, sloppy + .2f, ref dir, ref jump)) return true;
            }
            // Another dish that looks quicker by more than a hop is worth, among those a jump reaches; it keeps to the one it went for.
            // Off a dish that is about to go into a wall: to whatever it can reach, and by a leap it would not be sure of rather than with it.
            bool leaving = !basin && Leaving(bot, on, t);
            if (leaving) sloppy = Mathf.Max(sloppy, 0f);
            // (Nobody sits on one dish for ever: a shell to the north swings to and fro with the whirl and may never come by a landing.)
            float bored = basin ? 0f : Mathf.Max(0f, now - bot.OnSince - (bot.Policy == Policy.Careful ? 6f : 4f)) * .6f;
            float mine = basin || leaving ? 60f : Ahead(bot, on, t) + bored, worth = bot.Policy == Policy.Run ? 2.2f : 1.4f, best = mine - worth, soonest = mine - worth;
            bool passing = !basin && on < RC.RingDishes && Math.Abs(Math.Min(a, 360 - a) - LandingMiddle) < 26;      // a landing just now: out to the wide ring at once
            int pick = NoHop, look = NoHop;
            // (off one that is about to go into a wall everybody sprints, as long as the breath is there)
            bool pickFast = false, breath = Fast(bot) || leaving && Looks(bot) && bot.Mini != null && bot.Mini.Stamina01 > .25f;
            for (int k = 0; k < RC.DishCount; k++)
            {
                if (k == on) continue;
                int dish = k;
                bool near = Reaches(p, on, u => DishAt(dish, u), F(RC.DishR) - .2f, sloppy, false, out _, out _, out float after), fast = false;
                if (!near && breath) near = fast = Reaches(p, on, u => DishAt(dish, u), F(RC.DishR) - .2f, sloppy, true, out _, out _, out after);
                if (after > 2.6f || Doused(bot, k, t + after) || Through(p, DishAt(k, t + after))) continue;
                float cost = Ahead(bot, k, t + after) + after - (k == bot.Fancy ? 1f : 0f) - (passing && k >= RC.RingDishes ? worth : 0f);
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
            // Ride: at the dish's middle, a little to the side the next hop will go - out while a landing comes, towards the dish
            // it has its eye on.
            var middle = DishAt(on, t + .1);
            var state = RC.DishAtTime(t, seed, on);
            var side = state.Wide && Math.Abs(Math.Min(a, 360 - a) - LandingMiddle) < 35 ? Toward(new Vector3(F(RC.FontX), 0f, F(RC.FontZ)), middle) * .5f : look >= 0 ? Toward(middle, DishAt(look, t + .5)) * .5f : Vector3.zero;
            var stand = middle + side + new Vector3(Mathf.Sin(bot.Index * 2.4f), 0f, Mathf.Cos(bot.Index * 2.4f)) * (font.Riders(on) > 1 ? .35f : .1f);
            float off = Flat(stand - p).magnitude;
            if (off > .2f) dir = Toward(p, stand) * Mathf.Clamp01(off * 1.4f);
            Wait(bot, state.Wide ? "dish (wide)" : state.Outer ? "dish (outer)" : "dish (inner)", now);
            return true;
        }

        // From the entry balcony onto the wide ring: each waits in its own line, and goes for the shell that comes by near it and is longest yet on
        // its way to a wall (whoever does not look: the straightest).
        static bool Board(Bot bot, Vector3 p, float now, double t, ref Vector3 dir, ref bool jump)
        {
            bot.HopTo = NoHop;
            float x = ((bot.Index * 5) % 12 - 5.5f) * .33f;
            var spot = new Vector3(x, 0f, F(RC.BalconyZ1) - .9f - (bot.Index % 2) * .5f);
            float far = Flat(spot - p).magnitude;
            if (p.z < spot.z - .6f || Mathf.Abs(p.x - x) > 1f) { dir = Toward(p, spot); return true; }
            int best = -1;
            float good = float.NegativeInfinity;
            for (int k = 0; k < RC.DishCount; k++)
            {
                int dish = k;
                var need = Meet(p, Vector3.zero, F(RC.RunSpeed), u => DishAt(dish, u), out float after);
                if (k < RC.RingDishes) continue;
                float dry = 0f;
                while (dry < 6f && !RC.DishInWall(t + after + dry, seed, k)) dry += .5f;
                if (dry < (Looks(bot) ? 3f : .5f)) continue;
                float aside = Mathf.Abs(need.x) / need.z, worth = (Looks(bot) ? dry * .3f : 0f) - aside - font.Riders(k) * .3f;
                if (after > 2f || aside > .8f || font.Riders(k) > (bot.Policy == Policy.Careful ? 1 : 3) || worth <= good) continue;
                good = worth;
                best = k;
            }
            if (best >= 0 && Hop(bot, p, NoHop, best, u => DishAt(best, u), F(RC.DishR) - .15f, 0f, ref dir, ref jump)) return true;
            if (far > .25f) dir = Toward(p, spot) * Mathf.Clamp01(far * 1.5f);
            Wait(bot, "font (boarding)", now);
            return true;
        }

        // ---- the stairs of the waves

        // A point or a direction of the section seen from the stair on that side as if it were the east one (0), and back.
        static Vector3 East(int side, Vector3 p) => side == 0 ? p : new Vector3(2f * F(RC.FontX) - p.x, p.y, p.z);

        // A point of the east stair, `over` its slope; where on it a point is.
        static Vector3 Stand(double s, double r, float over)
        {
            RC.FontPoint(RC.StairAngle(s), r, out double x, out double z);
            return new Vector3(F(x), F(RC.StairY(RC.StairAngle(s))) + over, F(z));
        }

        static double StairPlace(Vector3 p, out double r)
        {
            RC.FontPolar(p.x, p.z, out double a, out r);
            return RC.StairS(a > 180 ? a - 360 : a);
        }

        // Where one stands in a shell's hollow (its c and d): deep in it, by the wall or the balustrade; beside whoever does; in what is left of it.
        static readonly (double c, double d)[] Rooms = { (-.5, .2), (.2, .1), (.62, .25) };

        // Whether a pawn is in shell k's hollow, and how far out in it (c).
        static bool InShell(Vector3 p, int k, out double c)
        {
            double s = StairPlace(p, out double r);
            RC.ByScallop(k, s, r, out c, out double d);
            return Math.Abs(c) < 1 && d > RC.ScallopCup(c) && d < .8 && p.y < RC.StairY(RC.StairAngle(s)) + 1.2;
        }

        // How many others are in it; how many of them deeper than `out_`.
        static int Crowd(Bot bot, int k, double out_ = 9)
        {
            int n = 0;
            foreach (var o in bots)
                if (o != bot && o.Hips != null && !o.Done && !o.FallPending && InShell(East(bot.Side, Local(o.Hips.position)), k, out double c) && c < out_) n++;
            return n;
        }

        // How many others will be in it before this one: on their way to it and nearer, or in it and not on their way out.
        static int Ahead(Bot bot, int k, float mine)
        {
            int n = 0;
            foreach (var o in bots)
            {
                if (o == bot || o.Hips == null || o.Done || o.FallPending || o.Side != bot.Side) continue;
                var q = East(bot.Side, Local(o.Hips.position));
                if (InShell(q, k, out _) ? o.Goal != NoGoal && o.Goal != k : o.Goal != k) continue;
                if (Flat(q - Hollow(k)).magnitude < mine) n++;
            }
            return n;
        }

        static Vector3 Hollow(int k)
        {
            RC.FromScallop(k, Rooms[1].c, Rooms[1].d, out double s, out double r);
            return Stand(s, r, 0f);
        }

        // Too many before it for shell k (two have room in one).
        static bool Full(Bot bot, Vector3 p, int k) => k >= 0 && k < RC.ScallopCount && Ahead(bot, k, Flat(p - Hollow(k)).magnitude) > 1;

        // The way from s up the stair, r out, into shell `to`'s hollow (ScallopCount: up past the waves): past a shell by its open side, out from under it
        // first. How long it is, and the next point of it.
        static float StairWay(Bot bot, double s, double r, int to, (double c, double d) place, out Vector3 next)
        {
            Vector3 first = Vector3.zero, was = Stand(s, r, 0f);
            bool any = false;
            float far = 0f;
            double wide = 1.35 + .12 * (bot.Index % 3);
            void By(double ps, double pr)
            {
                var at = Stand(ps, pr, 0f);
                if (!any) first = at;
                any = true;
                far += Flat(at - was).magnitude;
                was = at;
            }
            void Off(int k, double c, double d)
            {
                RC.FromScallop(k, c, d, out double ps, out double pr);
                By(ps, pr);
            }
            for (int k = 0; k < to && k < RC.ScallopCount; k++)
            {
                RC.ByScallop(k, s, r, out double c, out double d);
                if (d < -.6) continue;
                // Straight on past its side, or that is in the way: out from under it first.
                double side = d <= .25 ? 0 : c + (wide - c) * (d - .25) / (d + .65);
                if (d > .25 ? side < 1.15 : c < .95 && d > RC.ScallopCup(c)) Off(k, 1.1, Math.Max(.66, Math.Min(d, .9)));
                Off(k, wide, -.65);
            }
            if (to >= RC.ScallopCount) By(RC.WaveTop + 1, 18.8);
            else
            {
                RC.ByScallop(to, s, r, out double c, out double d);
                bool behind = c < 1.1 && d < RC.ScallopCup(c);
                if (behind) Off(to, wide, d);
                if (behind || c > .75 && d < .6) Off(to, 1.2, .85);
                Off(to, place.c, place.d);
            }
            next = first;
            return far;
        }

        // Seconds to spare if it set off for shell k's hollow (up past the waves; back to the stair's foot) now: till the front of the next wave is there,
        // less the way at `speed`. `next`: till it comes to where the pawn is.
        static float Spare(Bot bot, double s, double r, int k, float next, float speed)
        {
            if (k == AtFoot) return next + F((s - StairFrom) / RC.WaveSpeed) - F(s + .5) / speed;
            bool top = k >= RC.ScallopCount;
            float way = StairWay(bot, s, r, k, Rooms[1], out _) - (top ? .8f : .3f);
            return next - F(((top ? RC.WaveS0 : RC.ScallopS(k) + RC.ScallopBack) - Math.Max(s, StairFrom)) / RC.WaveSpeed) - way / speed;
        }

        // The waves die at the grating: from the landing it goes by when they come to the first steps.
        const double StairFrom = .3;

        // The furthest of the next `most` shells up (past the last: the terrace) it has `margin` seconds to spare for and that has room; `pushy`: one
        // without, should there be no other.
        static int Further(Bot bot, Vector3 p, double s, double r, float next, float speed, float margin, int most, bool pushy)
        {
            int up = 0, best = NoGoal, full = NoGoal;
            while (up < RC.ScallopCount && RC.ScallopS(up) < s + .6) up++;
            for (int k = up; k < up + most && k <= RC.ScallopCount; k++)
            {
                if (Spare(bot, s, r, k, next, speed) < margin) continue;
                if (Full(bot, p, k)) full = k;
                else best = k;
            }
            return best != NoGoal || !pushy ? best : full;
        }

        // The shell it has most time to spare for, up the stair or down, or the stair's foot; one with no room only if it must.
        static int Nearest(Bot bot, Vector3 p, double s, double r, float next, float speed)
        {
            int best = NoGoal;
            float most = -99f;
            for (int k = AtFoot; k <= RC.ScallopCount; k++)
            {
                float left = Spare(bot, s, r, k, next, speed) - (Full(bot, p, k) ? 1f : 0f);
                if (left <= most) continue;
                most = left;
                best = k;
            }
            return best;
        }

        // Up the stair it is at from shell to shell between the waves.
        static bool Stair(Bot bot, Vector3 at, float now, ref Vector3 dir, ref bool jump)
        {
            bot.Side = at.x < F(RC.FontX) ? 1 : 0;
            bot.HopFast = false;
            var p = East(bot.Side, at);
            double s = StairPlace(p, out double r);
            // Up past the waves (the jet's riders come down there at once).
            if (bot.Feet && p.y > F(RC.LoftY) - .3f && (s > RC.WaveTop + .2 || p.z > F(RC.TerraceZ0) + .3f)) return false;
            // Shoved off the landing: over the dishes again.
            if (r < RC.LandingIn - .15) { if (!Font(bot, at, now, ref dir, ref jump)) dir = East(bot.Side, Toward(p, Stand(-2, 18.4, 0f))); return true; }
            bot.HopTo = NoHop;
            var d = Vector3.zero;
            bool busy = StairUp(bot, p, s, r, now, ref d);
            dir = East(bot.Side, d);
            return busy;
        }

        static bool StairUp(Bot bot, Vector3 p, double s, double r, float now, ref Vector3 dir)
        {
            if (bot.Mini != null && bot.Mini.Down) { bot.Goal = NoGoal; return true; }
            // Over the balustrade on the rim: back along it and down onto the landing.
            if (r < RC.StairIn - .1 && s > .3) { dir = Toward(p, Stand(s - 1.8, (RC.WaterR + RC.StairIn) / 2, 0f)); return true; }
            int here = s < RC.WaveS1 ? AtFoot : OnSteps;
            for (int k = 0; k < RC.ScallopCount && here == OnSteps; k++) if (InShell(p, k, out _)) here = k;
            float next = F(RC.WaveUntil(ObstacleClock.Now, seed, Math.Max(s, StairFrom), bot.Side)), past = F(RC.WavePeriod) - next;
            bool breath = bot.Policy != Policy.Run && bot.Mini != null && bot.Mini.Stamina01 > .25f;
            const float run_ = 2.25f, sprint = 3.3f;          // up the slope, round the shells
            float speed = breath && bot.Policy == Policy.Sprint ? sprint : run_, margin = bot.Policy == Policy.Careful ? .35f : bot.Policy == Policy.Sprint ? .1f : 0f;
            // The Run temper walks up as if there were nothing until a wave has taken it once - but that it sees one coming, and a shell.
            bool knows = bot.Policy != Policy.Run || bot.Washed > 0;
            if (!knows)
            {
                bool sees = next < 1f || past < F(RC.WaveSeconds) + .3f;
                if (here == OnSteps && next < 1f) bot.Goal = Nearest(bot, p, s, r, next, speed);
                else bot.Goal = here >= 0 && sees ? here : RC.ScallopCount;
            }
            else if (here != OnSteps && (bot.Goal == NoGoal || bot.Goal == here))
            {
                // In a shell, or at the stair's foot: on as soon as the wave has run by (and it has seen so), if there is time to get anywhere.
                // The slow one is quicker the longer it has sat there. Only the Run temper goes where there is no room.
                float slow = bot.Policy == Policy.Run ? (bot.WaitSince >= 0f && now - bot.WaitSince > RC.WavePeriod ? .2f : .45f + .1f * (bot.Index % 4)) : bot.Policy == Policy.Sprint ? .1f : .25f;
                bot.Goal = NoGoal;
                if (past > RC.WaveSeconds + slow)
                {
                    bot.Goal = Further(bot, p, s, r, next, speed, margin, bot.Policy == Policy.Run ? 1 : bot.Policy == Policy.Careful ? 2 : RC.ScallopCount + 1, bot.Policy == Policy.Run);
                    if (bot.Goal == NoGoal && breath && bot.Policy == Policy.Careful) bot.Goal = Further(bot, p, s, r, next, sprint, margin, 1, false);
                }
            }
            else if (here == OnSteps && (bot.Goal == NoGoal || bot.Policy != Policy.Run && Full(bot, p, bot.Goal) || Spare(bot, s, r, bot.Goal, next, breath ? sprint : run_) < -.25f))
            {
                // Out on the steps with nowhere to go, too late for where it was going, or others are there first: the best that is left.
                bot.Goal = Further(bot, p, s, r, next, breath ? sprint : run_, 0f, 2, false);
                if (bot.Goal == NoGoal) bot.Goal = Nearest(bot, p, s, r, next, breath ? sprint : run_);
            }
            if (bot.Goal == NoGoal || bot.Goal == here)
            {
                Vector3 stand;
                if (here >= 0)
                {
                    InShell(p, here, out double c);
                    var room = Rooms[Mathf.Min(Crowd(bot, here, c), Rooms.Length - 1)];
                    RC.FromScallop(here, room.c, room.d, out double hs, out double hr);
                    stand = Stand(hs, hr, 0f);
                }
                else stand = Stand(-.9 - .5 * (bot.Index % 3), 18.5 + Spread(bot) * .8, 0f);
                float off = Flat(stand - p).magnitude;
                if (off > .15f) dir = Toward(p, stand) * Mathf.Clamp(off * 2f, .3f, 1f);
                Wait(bot, here >= 0 ? "stair (shell)" : "stair (foot)", now);
                return true;
            }
            bot.WaitSince = -1f;
            if (bot.Goal == AtFoot)
            {
                dir = Toward(p, Stand(-.8, r, 0f));
                bot.HopFast = breath;
                return true;
            }
            var to = bot.Goal < RC.ScallopCount ? Rooms[Mathf.Min(Crowd(bot, bot.Goal), Rooms.Length - 1)] : (0, 0);
            StairWay(bot, s, r, bot.Goal, to, out var leg);
            dir = Toward(p, leg);
            bot.HopFast = breath && (bot.Policy == Policy.Sprint || Spare(bot, s, r, bot.Goal, next, run_) < .35f);
            return true;
        }

        // Where to come down on the landing on one's side, straight out from where one stands; on the angel's basin, on the near side.
        static Vector3 LandingFor(Vector3 p)
        {
            int side = p.x < F(RC.FontX) ? 1 : 0;
            RC.FontPolar(p.x, p.z, out double a, out _);
            RC.FontPoint(Math.Max(RC.LandingA0 + 2.5, Math.Min(RC.LandingA1 - 2.5, Math.Min(a, 360 - a))), RC.LandingIn + .45, out double x, out double z);
            return East(side, new Vector3(F(x), F(RC.LandingY), F(z)));
        }

        static Vector3 BasinFor(Vector3 p)
        {
            var c = new Vector3(F(RC.FontX), F(RC.BasinTop), F(RC.FontZ));
            var off = Flat(p - c);
            return c + (off.sqrMagnitude > .01f ? off.normalized : Vector3.back) * 1.05f;
        }

        // ---- ② the chapel's three doors

        // Into one of the three from the terrace, round with it, out on the porch's side. The Run temper goes to the door it comes by first and
        // stands in it till it turns, however long that is. The others go by what they see and have learnt: the lamps' amber, that the middle one follows
        // every outer one, and how many are in it already: whichever turns soonest of those they get into in time.
        static bool Drum(Bot bot, int k, Vector3 p, float now, ref Vector3 dir)
        {
            double t = ObstacleClock.Now;
            float screen = F(RC.ScreenZ), radius = F(RC.DrumRadius);
            Vector3 Middle(int i) => new Vector3(F(RC.DrumX[i]), 0f, screen);
            int at = -1, near = 0;
            for (int i = 0; i < RC.DrumCount; i++)
            {
                if (Flat(p - Middle(i)).magnitude < radius - .1f) at = i;
                if (Mathf.Abs(p.x - F(RC.DrumX[i])) < Mathf.Abs(p.x - F(RC.DrumX[near]))) near = i;
            }
            if (at >= 0 && RC.DrumTurns(t, seed, at))
            {
                if (!bot.Riding) bot.Rides++;
                bot.Riding = true;
                Wait(bot, "door (riding)", now);
                return true;
            }
            bot.Riding = false;
            if (p.z > screen + .1f)
            {
                // In the chapel: straight out of the half open to the porch before the way on.
                if (p.z >= screen + radius + .3f) return false;
                dir = Toward(p, Middle(near) + Vector3.forward * (radius + .8f));
                return true;
            }
            var stands = Middle(at >= 0 ? at : 0) + new Vector3(Spread(bot) * .55f, 0f, -.75f - .35f * (bot.Index % 3));
            if (at >= 0)
            {
                float off = Flat(stands - p).magnitude;
                if (off > .2f) dir = Toward(p, stands) * Mathf.Clamp(off * 2f, .3f, 1f);
                Wait(bot, "door (in it)", now);
                return true;
            }
            // Whether it gets into door i before that turns, and not before it has stopped.
            float speed = F(Fast(bot) ? RC.SprintSpeed : RC.RunSpeed), early = bot.Policy == Policy.Careful ? .5f : .2f;
            bool InTime(int i, out float turns)
            {
                turns = F(RC.DrumUntil(t, seed, i));
                return Flat(Middle(i) + Vector3.back * 1.3f - p).magnitude / speed + early < turns;
            }
            if (bot.Policy == Policy.Run) { if (bot.Pick < 0) bot.Pick = near; }
            else if (bot.Pick < 0 || !InTime(bot.Pick, out _))
            {
                float soonest = 99f;
                for (int i = 0; i < RC.DrumCount; i++)
                {
                    if (!InTime(i, out float turns)) continue;
                    int door = i, full = bots.Count(o => o != bot && o.Hips != null && !o.Done && Flat(Local(o.Hips.position) - Middle(door)).magnitude < radius && Local(o.Hips.position).z < screen);
                    turns += full > 4 ? 3f : 0f;
                    if (turns >= soonest) continue;
                    soonest = turns;
                    bot.Pick = i;
                }
                if (bot.Pick < 0) bot.Pick = near;
            }
            var to = Middle(bot.Pick);
            var front = new Vector3(to.x + Spread(bot) * .8f, 0f, F(RC.FacadeZ) - 1.1f);
            bool shut = RC.DrumTurns(t, seed, bot.Pick), before = Mathf.Abs(p.x - to.x) < 1.2f;
            if (shut || !before && p.z > front.z + .4f)
            {
                float off = Flat(front - p).magnitude;
                if (off > .3f) dir = Toward(p, front);
                if (shut && off < 1f) Wait(bot, "door (before it)", now);
                return true;
            }
            dir = Toward(p, before ? to + new Vector3(Spread(bot) * .55f, 0f, -1.1f) : front);
            return true;
        }

        // ---- ③ the votive candles, on the chute's own slope: u to the right of its middle, w down along it

        // As people go down: a run, a jump off the edge and a dive in the air (every other one of a temper dives without the jump). The Run temper goes
        // straight down wherever it stands and dives again as soon as it is up: whoever does not look. Sprint goes over the edge where the
        // way stays clear longest and dives along that. Careful keeps its feet and walks between the candles.
        static bool Leaper(Bot bot) => bot.Index / 3 % 2 == 0;

        static bool Chute(Bot bot, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            RC.ChuteFrame.From(p.x, p.z, out double u, out double on);
            if (on > RC.ChuteRun + .6)
            {
                SlideEnds(bot, now, false);
                return false;
            }
            double w = on * RC.ChuteLong / RC.ChuteRun, way = 0;
            bool looks = bot.Policy != Policy.Run, dives = bot.Policy != Policy.Careful, up = bot.Feet && bot.Mini != null && !bot.Mini.Diving && !bot.Mini.Down;
            // (the porch's corner west of the mouth lies past the mouth's line too, but beside the chute: whoever comes out of the west door there
            // is not over the edge)
            if ((on < 0 || Math.Abs(u) > RC.ChuteHalf) && bot.OverAt < 0f)
            {
                if (float.IsNaN(bot.Mouth)) bot.Mouth = looks ? Clearest(bot) : (bot.Index * 5 + run * 3 + bot.Falls * 4 + bot.Slides * 2) % 9 * .9f - 3.6f;
                if (Math.Abs(u - bot.Mouth) > .45 && up)
                {
                    RC.ChuteFrame.To(bot.Mouth, -1.7, out double x, out double z);
                    dir = Toward(p, new Vector3(F(x), 0f, F(z)));
                    return true;
                }
                // Straight to the edge; which way is best counts from there.
                bool leaves = dives && up && on > -.35;
                if (looks && leaves) way = Look(bot.Mouth, 0, out _, out _);
                dir = Down(way);
                if (leaves)
                {
                    if (Leaper(bot)) jump = true;
                    else bot.Dive = true;
                }
                return true;
            }
            if (bot.OverAt < 0f)
            {
                bot.OverAt = now;
                if (bot.FirstOver < 0f) bot.FirstOver = now;
                bot.Slides++;
            }
            if (PinsOnly) ByRows(bot, u, w);
            if (!dives)
            {
                dir = Steered(u, w);
                return true;
            }
            double far = 9;
            if (looks) way = Look(u, w, out far, out _);
            dir = Down(way);
            // Off the edge with a jump: the dive in the air. Up again on the wax: the next one, unless something stands right there.
            if (!up) bot.Dive = bot.Mini != null && !bot.Mini.Diving && now - bot.LastJump > .12f && now - bot.LastJump < .5f;
            else bot.Dive = far > 1.6 && now - bot.LastJump > .3f;
            return true;
        }

        // `way` degrees off straight down the chute, in the section.
        static Vector3 Down(double way)
        {
            double right = RC.Sin(way), on = RC.Cos(way);
            return new Vector3(F(RC.ChuteFrame.Fx * on + RC.ChuteFrame.Fz * right), 0f, F(RC.ChuteFrame.Fz * on - RC.ChuteFrame.Fx * right));
        }

        // The way down from (u, w) that stays clear longest, and best with no open socket at its end, by what one sees from there: degrees
        // off straight down; how far it does, and what it is worth.
        static double Look(double u, double w, out double far, out double best)
        {
            double way = 0;
            best = double.NegativeInfinity;
            far = 0;
            for (int a = -56; a <= 56; a += 4)
            {
                double clear = RC.VotiveClear(seed, u, w, a, 9, out int meets), worth = clear * RC.Cos(a) - Math.Abs(a) * .01 - (meets == RC.MeetsSocket ? 6 : 0);
                if (worth <= best) continue;
                best = worth;
                way = a;
                far = clear;
            }
            return way;
        }

        // Where on the edge that is best - one of the five best, so that not all of them go over there in a heap; as good on the left as on the
        // right.
        static float Clearest(Bot bot)
        {
            var spots = new List<(double worth, double at)>();
            for (double at = -4; at <= 4; at += .5)
            {
                Look(at, 0, out _, out double worth);
                spots.Add((worth, at));
            }
            int left = (bot.Index / 3 + bot.Slides) % 2 == 0 ? -1 : 1;
            var good = spots.OrderByDescending(s => Math.Round(s.worth, 1)).ThenBy(s => s.at * left).Take(5).ToList();
            return F(good[(bot.Index + bot.Slides) % good.Count].at);
        }

        // On its feet, the wax carrying it: which way to walk so that it comes past the glasses and the sockets.
        static Vector3 Steered(double u, double w)
        {
            double best = double.NegativeInfinity, turn = 0;
            for (int a = 0; a < 360; a += 15)
            {
                double across = RC.RunSpeed * RC.Sin(a), down = RC.WaxFlow + RC.RunSpeed * RC.Cos(a), way = Math.Atan2(across, down) * RC.Rad;
                double clear = RC.VotiveClear(seed, u, w, way, 5, out int meets), worth = clear * RC.Cos(way) + .12 * down - (meets == RC.MeetsSocket ? 4 : 0);
                if (worth <= best) continue;
                best = worth;
                turn = a;
            }
            return Down(turn);
        }

        // ---- ④ the organ, in its own frame: x along its face (north), z into it

        static Vector3 InOrgan(Vector3 p)
        {
            RC.OrganFrame.From(p.x, p.z, out double right, out double on);
            return new Vector3(F(right), p.y, F(on));
        }

        static Vector3 OutOfOrgan(Vector3 d) =>
            new Vector3(F(RC.OrganFrame.Fx) * d.z + F(RC.OrganFrame.Fz) * d.x, 0f, F(RC.OrganFrame.Fz) * d.z - F(RC.OrganFrame.Fx) * d.x);

        // Act 1: a keyboard at a time. Before the next one it goes to the key that is down if it gets there before that comes up again,
        // else to the one that glows amber, and waits before it; on a key that is down it stands at the back, out of the way of whoever comes after, and
        // rides up. The Run temper runs for what is down even when it is too far, and only learns the amber on the way (after its first
        // keyboard).
        static bool Keys(Bot bot, Vector3 at, float now, ref Vector3 dir, ref bool jump)
        {
            var d = Vector3.zero;
            bool busy = KeysIn(bot, InOrgan(at), now, ref d, ref jump);
            dir = OutOfOrgan(d);
            return busy;
        }

        static bool KeysIn(Bot bot, Vector3 p, float now, ref Vector3 dir, ref bool jump)
        {
            double t = ObstacleClock.Now;
            float feet = p.y - F(RC.PawnHips);
            bot.HopFast = false;
            if (feet > RC.LedgeY - .3 && (p.z > RC.StripOn(RC.KeyboardCount - 1) + .3 || p.x < -RC.OrganHalf - .1)) return false;
            // The first keyboard it is not up on yet, and whether it stands on one of its keys: then it rides.
            int board = 0;
            while (board < RC.KeyboardCount && feet > RC.KeyRestY(board) - .5) board++;
            if (board == RC.KeyboardCount) { dir = Vector3.forward; return true; }
            int on = RC.KeyAt(p.x, p.z);
            float back = F(board * RC.KeyDeep);     // the keyboard's front
            if (on >= 0 && RC.KeyBoard(on) == board && Math.Abs(RC.KeyTop(t, seed, on) - feet) < .5)
            {
                var spot = new Vector3(F(RC.KeyX(RC.KeyPlace(on))) - .15f + (bot.Index % 3 - 1) * .2f, 0f, back + F(RC.KeyLong) * (.4f + .25f * (bot.Index % 2)));
                float off = Flat(spot - p).magnitude;
                if (off > .15f) dir = Toward(p, spot) * Mathf.Clamp(off * 2f, .3f, 1f);
                Wait(bot, "keys " + (board + 1) + " (riding)", now);
                return true;
            }
            if (!bot.Feet) { dir = bot.HopTo == board ? Vector3.forward : Vector3.zero; return true; }
            bot.HopTo = NoHop;
            long n = RC.KeyNote(t, seed, board, out double into);
            int green = RC.TuneKey(seed, board, n), amber = RC.TuneKey(seed, board, n + 1);
            float left = F(RC.KeyBeat(board) - into), speed = F(Fast(bot) ? RC.SprintSpeed : RC.RunSpeed);
            bool lit = left <= RC.KeyGlow[board], knows = bot.Policy != Policy.Run || board > 0;
            float There(int key) => Mathf.Max(0f, Mathf.Abs(F(RC.KeyX(key)) - p.x) - .35f) / speed;
            // The one it has its eye on: the green one, the amber one, or - nothing in reach - the green one it is too late for, from whose side the next is
            // never far.
            int go = left > There(green) + (knows ? .4f : 0f) ? green : lit && knows ? amber : bot.Pick >= 0 ? bot.Pick : green;
            bot.Pick = go;
            float x = F(RC.KeyX(go)), over = F(RC.KeyTop(t, seed, RC.KeyIndex(board, go))) - feet;
            bool before = Mathf.Abs(p.x - x) < RC.KeyWide / 2 - .22f;
            if (before && over < .26f) { dir = new Vector3(Mathf.Clamp(x - p.x, -.3f, .3f), 0f, 1f); return true; }
            if (before && go == green && over < .7f && bot.Policy == Policy.Sprint && p.z > back - .7f)
            {
                // Just coming up: over its edge with a jump.
                dir = Vector3.forward;
                jump = true;
                bot.HopTo = board;
                return true;
            }
            // Before it, side by side with who else waits there: on the floor three abreast, on the strip that never moves all in a row.
            int ahead = bots.Count(o => o != bot && o.Running && !o.Done && o.Index < bot.Index && o.Next < o.Route.Count && o.Route[o.Next].Kind == Step.Keys && o.Pick == go);
            var stand = new Vector3(x + (ahead % 3 == 0 ? 0f : ahead % 3 == 1 ? .4f : -.4f), 0f, back - .5f - ahead / 3 * .5f);
            if (board > 0) stand = new Vector3(Mathf.Clamp(x + (ahead + 1) / 2 * (ahead % 2 == 0 ? -.62f : .62f), .35f - F(RC.OrganHalf), F(RC.OrganHalf) - .35f), 0f, back - F(RC.KeySlip) * .5f);
            float far = Flat(stand - p).magnitude;
            if (far > .15f) dir = Toward(p, stand) * Mathf.Clamp(far * 2.5f, .3f, 1f);
            bot.HopFast = far > 1.6f && Fast(bot);
            if (far < .6f) Wait(bot, "keys " + (board + 1) + " (before)", now);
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

        // The middle of a censer's plate at a time.
        static Vector3 Plate(int i, double t)
        {
            RC.CenserAt(t, seed, i, out double d, out double top, out _);
            return new Vector3(F(d), F(top), F(RC.CenserMid(i)));
        }

        // From the ledge's edge (-1), or off censer `i`, to a place: as Reaches, for heights that differ.
        static bool Leaps(Vector3 p, int i, Func<double, Vector3> place, float wide, float sloppy, bool fast, out Vector3 way, out float edge)
        {
            double t = ObstacleClock.Now;
            float speed = F(fast ? RC.SprintSpeed : RC.RunSpeed), r = F(RC.PlateR), after = .9f, air = Flight, runup = 0f, rise = Mathf.Sqrt(2f * Falls * F(RC.JumpRise));
            Vector3 drift = i < 0 ? Vector3.zero : (Plate(i, t + .02) - Plate(i, t - .02)) / .04f, off = i < 0 ? Vector3.zero : Flat(p - Plate(i, t)), need = Vector3.zero;
            way = Vector3.forward;
            edge = 0f;
            for (int n = 0; n < 6; n++)
            {
                var to = place(t + after);
                need = Flat(to - p) - Flat(drift) * after;
                way = need.normalized;
                if (i < 0) edge = way.z > .2f ? (F(RC.CenserLedge) - p.z) / way.z : 9f;
                else
                {
                    float along = Vector3.Dot(off, way);
                    edge = Mathf.Sqrt(Mathf.Max(0f, r * r - (off.sqrMagnitude - along * along))) - along;
                }
                runup = Mathf.Max(0f, edge - .15f);
                // Up to a higher place one is in the air for less.
                float up = to.y - (i < 0 ? F(RC.GalleryY) : Plate(i, t + runup / speed).y);
                air = Flight + (Mathf.Sqrt(Mathf.Max(0f, rise * rise - 2f * Falls * up)) - rise) / Falls;
                after = Mathf.Clamp(runup / speed + air, .3f, 3f);
            }
            return need.magnitude <= runup + (fast ? LeapSprint : LeapRun) * air / Flight + wide + sloppy;
        }

        // On the ledge, or on a bowl, until a leap reaches the next one where it will be then - as the two draw level -, and off the last one to the
        // altar's ledge. The Run temper leaps for a plate where it saw it a moment ago until it has fallen here twice, short or far (the others hardly
        // miss, which says nothing of people).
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
            if (p.z > RC.BridgeRun - RC.CenserLedge + .3 && feet > RC.AltarY - .3) return false;
            const double Late = .2;                     // what one sees is that old
            const int last = RC.CenserCount - 1;
            bool eye = bot.Policy == Policy.Run && (bot.FallsAt.TryGetValue(RC.BeatCensers, out int n) ? n : 0) < 2;
            float side = (bot.Index % 3 - 1) * .35f;
            Vector3 Target(int i, double u) => i > last ? new Vector3(Mathf.Clamp(p.x, F(RC.LedgeLeft) + .6f, F(RC.LedgeRight) - .6f), F(RC.AltarY), F(RC.BridgeRun - RC.CenserLedge) + .6f) : Plate(i, eye ? t - Late : u);
            int place = -1;
            float nearest = F(RC.CenserR) + .1f;
            for (int i = 0; i <= last; i++)
            {
                var plate = Plate(i, t);
                float off = Flat(p - plate).magnitude;
                if (off > nearest || Mathf.Abs(feet - plate.y) > .5f) continue;
                nearest = off;
                place = i;
            }
            if (!bot.Feet || bot.HopTo != NoHop && now - bot.LastJump < .25f)
            {
                if (bot.HopTo >= 0) dir = SteerTo(bot, p, u => Target(bot.HopTo, u) + Vector3.right * (bot.HopTo > last ? 0f : side));
                return true;
            }
            if (bot.HopTo >= 0) LeapEnds(bot, p, place, now);
            bot.HopTo = NoHop;
            bot.HopFast = false;
            float sloppy = eye ? ((bot.Index * 7 + bot.Falls * 3) % 5 - 1) * .2f : bot.Policy == Policy.Run ? .2f : bot.Policy == Policy.Sprint ? .05f : -.15f;
            int to = place + 1;
            Func<double, Vector3> where = u => Target(to, u);
            float wide = to <= last ? F(RC.PlateR) - .3f : .3f;
            bool fast = false, near = Leaps(p, place, where, wide, sloppy, false, out var way, out float edge);
            if (!near && Fast(bot)) near = fast = Leaps(p, place, where, wide, sloppy, true, out way, out edge);
            if (near)
            {
                dir = way;
                bot.HopFast = fast;
                if (edge < .2f)
                {
                    jump = true;
                    bot.HopTo = to;
                    bot.Carry = place < 0 ? Vector3.zero : Flat((Plate(place, t + .02) - Plate(place, t - .02)) / .04f);
                    bot.Leaps++;
                    bot.LeapFrom = p;
                    bot.LeapAt = now;
                }
                return true;
            }
            // Before the next one's way: at the ledge's edge, or on the bowl a little towards the altar, against its slope.
            var stand = place < 0 ? new Vector3((bot.Index % 5 - 2) * .6f, 0f, F(RC.CenserLedge) - .5f - bot.Index % 3 * .5f) : Plate(place, t + .05) + new Vector3(side, 0f, .4f);
            float far = Flat(stand - p).magnitude;
            if (far > .2f) dir = Toward(p, stand) * Mathf.Clamp(far * 1.6f, .3f, 1f);
            if (far < 1.5f) Wait(bot, place < 0 ? "censers (ledge)" : "censers (on one)", now);
            return true;
        }

        // Every leap over the crossing (leaps.csv): off which bowl (-1: the ledge) for which, how far it went and for how long, where it ended.
        static readonly StringBuilder leaps = new StringBuilder();

        static void LeapEnds(Bot bot, Vector3 p, int place, float now)
        {
            if (bot.LeapAt < 0f) return;
            string end = place == bot.HopTo ? "there" : place >= 0 ? "censer " + place : p.z > F(RC.BridgeRun - RC.CenserLedge) ? "altar" : p.z < F(RC.CenserLedge) + .2f ? "ledge" : "fell";
            leaps.Append(string.Join(",", run + 1, bot.Index + 1, bot.Policy, N(bot.LeapAt - bot.Started), bot.HopTo - 1, bot.HopTo, N(Flat(p - bot.LeapFrom).magnitude), (now - bot.LeapAt).ToString("0.00", CultureInfo.InvariantCulture), end)).Append('\n');
            bot.LeapAt = -1f;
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
            float fastest = 0f, mass = 0f, climb = 0f;
            string fast = "-";
            foreach (var body in bot.Bodies)
            {
                if (body == null || body.isKinematic) continue;
                mass += body.mass;
                climb += body.mass * body.linearVelocity.y;
                if (body.linearVelocity.magnitude > fastest) { fastest = body.linearVelocity.magnitude; fast = body.name; }
            }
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
            bot.Memory.Enqueue(string.Join(" | ", (now - bot.Started).ToString("0.00", CultureInfo.InvariantCulture), V(p), "up " + p.y.ToString("0.000", CultureInfo.InvariantCulture) + " at " + (climb / Mathf.Max(.01f, mass)).ToString("0.00", CultureInfo.InvariantCulture), N(speed) + " m/s", "fastest " + fast + " " + N(fastest),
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

        // (Whoever slides down on its front may not have stood on the wax once: a socket's fall is the chute's all the same.)
        static void OnFall(ICharacterDriver driver, KillVolume volume)
        {
            bool socket = volume.name.Contains("sockets"), wall = volume.name.Contains("water wall");
            if (WallsOnly) { WallTook(driver, volume, wall); return; }
            Fell(driver, volume.RespawnDelay, socket ? "a socket" : wall ? "a wall of water" : "kill volume", socket ? RC.BeatChute : wall ? RC.BeatFont : -1);
        }

        static void OnDrop(ICharacterDriver driver, FallDistanceRespawn rule) => Fell(driver, rule.RespawnDelay, "8 m drop", -1);

        static void Fell(ICharacterDriver driver, float delay, string how, int where)
        {
            var bot = Find(driver);
            if (bot == null || !bot.Running || bot.Done || bot.FallPending || root == null) return;
            float now = Time.time;
            int beat = where >= 0 ? where : bot.FootBeat;
            if (where == RC.BeatChute) SlideEnds(bot, now, true);
            if (bot.LeapAt >= 0f) LeapEnds(bot, OnWay(Local(bot.Hips.position)), -1, now);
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
            bot.Driver.Teleport(bot.Highest != null ? bot.Highest.SpotWorld(SpotOf(bot)) : World(Spot(bot.Index)), bot.Highest != null ? bot.Highest.transform.rotation : root.rotation);
            bot.Driver.SetCommand(default);
            bot.FallPending = bot.RespawnQueued = bot.Held = false;
            bot.LastDish = -1;
            bot.BasinSince = -1f;
            if (bot.HighestNumber == 0) bot.Rings = 0;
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
            if (until > 0 && course.Number >= until) Through(bot, Time.time);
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
                    Downs = bot.Downs, Stuck = bot.Stuck, Flung = bot.Flung, Thrown = bot.Thrown, Hops = bot.Hops, Way = FontWay(bot), Flew = bot.Flew, Washed = bot.Washed, Side = bot.Side, Rides = bot.Rides, Rings = bot.Rings,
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

        // The checkpoint over the stairs' heads.
        const int Up3 = 3;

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
                    var set = all.Where(c => c.CpAt.ContainsKey(Up3)).ToList();
                    if (set.Count == 0) return;
                    var times = set.Select(c => c.CpAt[Up3]).ToList();
                    Log("Font and stair, " + what + ": " + set.Count + " of " + all.Count + " up on the terrace, median " + N(Median(times)) + " s (" + N(times.Min()) + "-" + N(times.Max()) + "), on a landing after " + N(Median(set.Select(c => Mathf.Min(c.CpAt.TryGetValue(1, out float e) ? e : 999f, c.CpAt.TryGetValue(2, out float w) ? w : 999f)).Where(f => f < 999f).DefaultIfEmpty(float.NaN).ToList())) + " s, falls " + N(all.Average(FontFalls)) + " (without one " +
                        all.Count(c => FontFalls(c) == 0) + "), dishes " + N(set.Average(c => (float)c.Hops)) + ", by the middle ring " + set.Count(c => (c.Rings & 2) != 0) + ", by the inner one or the basin " + set.Count(c => (c.Rings & 12) != 0));
                }
                Over("all", c => true);
                foreach (Policy policy in Enum.GetValues(typeof(Policy))) Over(policy.ToString(), c => c.Policy == policy);
                string[] ways = { "set out for the east landing", "set out for the west landing", "set out for the basin" };
                for (int w = 0; w < 3; w++) { int way = w; Over(ways[w], c => c.Way == way); }
                Over("up the jet", c => c.Flew);
                Over("by the east stair", c => !c.Flew && c.Side == 0);
                Over("by the west stair", c => !c.Flew && c.Side == 1);
            }
            if (from <= 2)
            {
                // From the landing (its checkpoint, or the start) to the terrace.
                float Foot(Crossing c) => c.From > 0 ? 0f : Mathf.Min(c.CpAt.TryGetValue(1, out float e) ? e : 999f, c.CpAt.TryGetValue(2, out float w) ? w : 999f);
                void Up(string what, Func<Crossing, bool> which)
                {
                    var set = crossings.Where(c => c.From <= 2 && c.CpAt.ContainsKey(Up3) && Foot(c) < c.CpAt[Up3] && which(c)).ToList();
                    if (set.Count == 0) return;
                    var times = set.Select(c => c.CpAt[Up3] - Foot(c)).ToList();
                    string median = N(Median(times));             // (it sorts them)
                    Log("Stair, " + what + ": " + set.Count + " up, median " + median + " s (" + N(times[0]) + "-" + N(times[times.Count - 1]) + ", nine of ten in " + N(times[Mathf.RoundToInt(.9f * (times.Count - 1))]) + "), washed down " +
                        set.Average(c => (float)c.Washed).ToString("0.00", CultureInfo.InvariantCulture) + " times (never " + set.Count(c => c.Washed == 0) + ")");
                }
                Up("all", c => true);
                foreach (Policy policy in Enum.GetValues(typeof(Policy))) Up(policy.ToString(), c => c.Policy == policy);
                Up("the east one", c => c.Side == 0);
                Up("the west one", c => c.Side == 1);
                Log("Stair, washed down in all: " + crossings.Where(c => c.From <= 2).Sum(c => c.Washed) + " (washed.csv)");
            }
            var doors = crossings.Where(c => c.Rides > 0).ToList();
            if (doors.Count > 0) Log("Doors: " + doors.Count + " went through, " + doors.Sum(c => c.Rides) + " rides; more than one " + doors.Count(c => c.Rides > 1));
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
            Log("Devices, the last run's: the font threw " + font.Thrown + " up its jet; the waves took " + waves[0].Taken + " in the east and " + waves[1].Taken + " in the west; the votive glasses threw " + votives.Thrown + ", the trumpets " + trumpets.Thrown);
            var leapt = leaps.ToString().Split('\n').Where(l => l.Length > 0).Select(l => l.Split(',')).ToList();
            if (leapt.Count > 0)
                Log("Leaps over the censers: " + leapt.Count + ", ended " + string.Join(", ", leapt.GroupBy(l => l[8].StartsWith("censer", StringComparison.Ordinal) ? "on another" : l[8]).Select(g => g.Key + " " + g.Count())) +
                    "; fell going for " + string.Join(" ", leapt.Where(l => l[8] == "fell").GroupBy(l => l[5]).OrderBy(g => g.Key).Select(g => g.Key + ":" + g.Count())));
            Log("Falls: " + falls.Count);
            foreach (var g in falls.GroupBy(f => f).OrderByDescending(g => g.Count())) Log("  " + g.Count() + " x " + g.Key);
            Log("Hits: " + string.Join(", ", hitsBy.OrderByDescending(h => h.Value).Select(h => h.Key + " " + h.Value)));
            Log("Thrown faster than " + N(KickSpeed) + " m/s: " + kicked + (kicked > 0 ? " (flings.txt)" : ""));
            Log("Anomalies: " + anomalies.Count);
            foreach (string a in anomalies) Log("  " + a);
            foreach (string e in errors.Select(e => e.Split('\n')[0]).Distinct()) Log("ERROR logged in Play: " + e);
            var rows = new StringBuilder("run,bot,policy,from,finished,seconds,falls,hits,downs,stuck,flung,thrown,fontway,flew,hops,washed," + string.Join(",", Enumerable.Range(1, RC.CheckpointX.Length - 1).Select(n => "cp" + n)) + "\n");
            var beats = new StringBuilder("run,bot,policy,beat,seconds,falls\n");
            foreach (var c in crossings)
            {
                rows.Append(string.Join(",", c.Run + 1, c.Index + 1, c.Policy, c.From, c.Finished ? 1 : 0, N(c.Seconds), c.Falls, c.Hits, c.Downs, c.Stuck, c.Flung, c.Thrown, c.Way, c.Flew ? 1 : 0, c.Hops, c.Washed)).Append(',')
                    .Append(string.Join(",", Enumerable.Range(1, RC.CheckpointX.Length - 1).Select(n => c.CpAt.TryGetValue(n, out float at) ? N(at) : ""))).Append('\n');
                foreach (var b in c.BeatTime) beats.Append(string.Join(",", c.Run + 1, c.Index + 1, c.Policy, BeatName(b.Key), N(b.Value), c.FallsAt.TryGetValue(b.Key, out int n) ? n : 0)).Append('\n');
            }
            File.WriteAllText(Path.Combine(Folder, "crossings.csv"), rows.ToString());
            File.WriteAllText(Path.Combine(Folder, "beats.csv"), beats.ToString());
            File.WriteAllText(Path.Combine(Folder, "trace.csv"), trace.ToString());
            File.WriteAllText(Path.Combine(Folder, "hops.csv"), "run,bot,policy,t,off,for,sprint,need,after,startspeed,went,air,miss,end\n" + hops);
            File.WriteAllText(Path.Combine(Folder, "hits.csv"), hitRows.ToString());
            File.WriteAllText(Path.Combine(Folder, "washed.csv"), "run,bot,policy,side,t,s,r,goal,shell,c,d,others,down\n" + washRows);
            File.WriteAllText(Path.Combine(Folder, "leaps.csv"), "run,bot,policy,t,from,for,went,air,end\n" + leaps);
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
            Time.captureDeltaTime = 0f;
            Log("(" + N(Time.time) + " s of the game in " + N((float)(EditorApplication.timeSinceStartup - beganAt)) + " s)");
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
