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
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush.Editor
{
    // R1057: twelve bots cross the Royal Wardrobe (Late_3-4_RoyalWardrobe) alone in Play Mode, from the doorway to the gate, to
    // measure it while it is a grey box: how long each part takes and where people fall, wait and jam. The lifecycle and the
    // bodies are the vault's (RoyalVaultBotTest), everything else is kept small: real ragdoll pawns with Pawn Rush's movement,
    // half of them down each lane of chests (-wardrobeBotLane west|east: all of them down one), in three tempers:
    //   Run      no sprint, no timing: goes at every machine as it comes - until it has failed at one twice, then it times it
    //   Sprint   sprints whenever the stamina holds, times loosely
    //   Careful  runs, sprints where it counts, waits for the right moment
    // Every place and moment they decide by is RoyalWardrobeRules'; the wardrobes they read live, as a player sees them. When to
    // jump at a ring they have from the ring probe (RingGoes), not from the Rules' geometry.
    //   -executeMethod ChessFight.PawnRush.Editor.RoyalWardrobeBotTest.RunPlayBatch
    //   -wardrobeBotRuns n (2)   -wardrobeBotSeed n (7)   -wardrobeBotLane both|west|east   -wardrobeBotNoCapture
    //   -wardrobeBotFrom n (0)   they start at checkpoint n (1: the fork, 2: the landing before the shears)   -wardrobeBotCount n (12)   1: alone
    //   -wardrobeBotTemper run|sprint|careful   all of them that temper   -wardrobeBotProbe   the blind dive at a ring every
    //   other time, at whatever moment: what gets through a ring when (ringjumps.csv), not a crossing to time
    // Results: Logs/RoyalWardrobeBots (report.txt, crossings.csv, beats.csv, hits.csv, ringjumps.csv, trace.csv of the first run, *.png).
    // Bots are not people: a proxy for time and for what jams, no test of fun, not online, not verification.
    [InitializeOnLoad]
    public static class RoyalWardrobeBotTest
    {
        const string ActiveKey = "ChessFight.R1057.WardrobeBots.Play", ExitKey = "ChessFight.R1057.WardrobeBots.Exit", CodeKey = "ChessFight.R1057.WardrobeBots.Code";
        const string Folder = "Logs/RoyalWardrobeBots", Report = "report.txt", CrossingsFile = "crossings.csv", BeatsFile = "beats.csv", HitsFile = "hits.csv", TraceFile = "trace.csv", JumpsFile = "ringjumps.csv";
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const int MostBots = 12, Slot = 4, TeamSize = 6;
        const float RuntimeLimit = 3600f, RunLimit = 300f, SettleSeconds = 1f, TraceStep = .25f;
        // A bot that stands reaches its take-off line about this much later than at a run from the first step (measured at the
        // rings, 12-13: it was there 0.12 s sooner than 0.2 had it).
        const double Startup = .08;

        enum Policy { Run, Sprint, Careful }
        enum Step { Pass, Doors, Fork, Ring, Pad, Staff, Scepter, Crown, Tiara, Earrings, Trunk, Shears, Robe, Board }

        struct Node
        {
            public Step Kind;
            public Vector3 At;
            public float Reach;
            public int Which;
        }

        sealed class Bot
        {
            public int Index, Team, Lane;
            public Policy Policy;
            public GameObject Body;
            public ICharacterDriver Driver;
            public IMiniGamePawn Mini;
            public Component Pawn;
            public Rigidbody Hips;
            public readonly List<Node> Route = new List<Node>();
            public int Next;
            public bool Running, Done, Feet, Waiting, Going, Dive, Grab, FallPending, RespawnQueued;
            public float Started, FinishedAt, RespawnAt, GoingAt, LastJump = -9f, DiveAt = -1f, PressSince = -1f, CheckTime, LastHitAt = -9f, ReleasedAt = -9f, Ground, SettledAt;
            public Vector3 CheckAt;
            public string LastHit, WaitKind;
            public readonly List<Vector2> Seen = new List<Vector2>();   // where it was (time, x): what a player reacts to
            public int Steer;
            public float BackUntil, DoorsAt, TapUntil, SteerUntil;
            public int Stage, Blade;   // the shears: how far over them it is, and which of the second pair's blades it came down on
            public Vector3 DoorsWas;
            public Vector3 Aim;        // on a robe: the way into the face it hangs on (section frame)
            public bool AimSet;
            public int Hidden;         // times it went behind a robe from a puff of scent
            public Collider[] Parts;   // its own colliders and bodies, and its last two seconds (Remember) for a fling's account
            public Rigidbody[] Bodies;
            public readonly Queue<string> Memory = new Queue<string>();
            public float FlungAt = -9f, RememberedAt = -9f, Impulse, AfterAt = -1f;   // AfterAt: when to write where the fling took it
            public int AfterLines;
            public string ImpulseBy;
            public int HighestNumber;
            public CourseCheckpoint Highest;
            public int Gallery, Pick = -1, Side, Robe = -1, Falls, Hits, Downs, Stuck, Flung, Rides, Spilled, Beat = -1, FootBeat = -1, FallRun;
            public readonly HashSet<int> False = new HashSet<int>();
            public readonly Dictionary<int, float> BeatTime = new Dictionary<int, float>();
            public readonly Dictionary<int, int> FallsAt = new Dictionary<int, int>();
            public readonly Dictionary<string, float> WaitBy = new Dictionary<string, float>();

            public bool Blind => Policy == Policy.Run && !(Beat >= 0 && FallsAt.TryGetValue(Beat, out int n) && n >= 2);
        }

        // One bot's crossing, kept for the report.
        sealed class Crossing
        {
            public int Run, Index, Lane, Falls, Hits, Downs, Stuck, Flung, Rides, Spilled;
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
        static readonly StringBuilder trace = new StringBuilder(), hitRows = new StringBuilder(), jumpRows = new StringBuilder(), flings = new StringBuilder();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static readonly Dictionary<int, CourseCheckpoint> checkpoints = new Dictionary<int, CourseCheckpoint>();
        static readonly RaycastHit[] under = new RaycastHit[16];
        static PawnRushSection section;
        static Transform root;
        static WardrobeDoors doors;
        static WardrobeTrunk trunk;
        static Camera captureCamera;
        static int phase, run, runs, seed, botCount, from, hides;
        static string laneArg, temperArg;
        static float runBegan, startAt, lastTick, nextTrace;
        static double beganAt, playRequestedAt, editorIdleAt;
        static bool stopping;

        static RoyalWardrobeBotTest()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += CompleteExit;
        }

        // ------------------------------------------------------------------ the lifecycle (RoyalVaultBotTest's)

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Wardrobe Bots (Play)", false, 211)]
        public static void RunMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "Royal Wardrobe bot test (R1062): twelve ragdoll pawns cross the wardrobe from the doorway to the gate in Play Mode.\n" +
                              "Bot proxies: not people, not online, not verification.\n");
            AssetDatabase.ImportAsset(RoyalWardrobeValidation.SectionPrefab, ImportAssetOptions.ForceUpdate);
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

        static int Arg(string name, int fallback) => int.TryParse(ArgText(name, ""), out int value) ? value : fallback;

        static string ArgText(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("-") ? args[at + 1] : fallback;
        }

        static bool NoCapture => Array.IndexOf(Environment.GetCommandLineArgs(), "-wardrobeBotNoCapture") >= 0;
        static bool Probe => Array.IndexOf(Environment.GetCommandLineArgs(), "-wardrobeBotProbe") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                phase = run = 0;
                bots.Clear(); crossings.Clear(); errors.Clear(); anomalies.Clear(); falls.Clear(); hitsBy.Clear(); trace.Clear(); hitRows.Clear(); pictures.Clear(); checkpoints.Clear();
                hitRows.Append("run,bot,policy,t,kind,down,push,x,y,z,beat\n");
                jumpRows.Clear();
                flings.Clear();
                jumpRows.Append("run,bot,policy,blind,ring,t,pace,face,lean,from,dive,speed,way,lead,opens\n");
                trace.Append("bot,policy,lane,t,x,y,z,beat,step,feet,climbing,waiting\n");
                nextTrace = lastTick = 0f;
                stopping = false;
                beganAt = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                YardKit.HitGiven += OnHit;
                KillVolume.Entered += OnFall;
                Checkpoint.Reached += OnCheckpoint;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            // The render pipeline's editor package about its own shader on the first capture in batch mode (R516): not the game's.
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || stopping) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;   // R516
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
                        if (bots.All(b => b.Done) || now - runBegan > RunLimit)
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
            runs = Mathf.Clamp(Arg("-wardrobeBotRuns", 2), 1, 10);
            seed = Arg("-wardrobeBotSeed", 7);
            laneArg = ArgText("-wardrobeBotLane", "both").ToLowerInvariant();
            temperArg = ArgText("-wardrobeBotTemper", "").ToLowerInvariant();
            botCount = Mathf.Clamp(Arg("-wardrobeBotCount", MostBots), 1, MostBots);
            from = Mathf.Clamp(Arg("-wardrobeBotFrom", 0), 0, R.CheckpointZ.Length - 1);
            Log(runs + " run(s), " + botCount + " bots, seed " + seed + ", lanes " + laneArg + ", from CP" + from + (temperArg.Length > 0 ? ", all " + temperArg : "") + (Probe ? ", ring probe" : ""));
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
            captureCamera.nearClipPlane = .1f; captureCamera.farClipPlane = 500f;
            captureCamera.gameObject.AddComponent<AudioListener>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalWardrobeValidation.SectionPrefab);
            if (prefab == null) throw new InvalidOperationException("no section prefab at " + RoyalWardrobeValidation.SectionPrefab);
            var holder = new GameObject("Royal Wardrobe (bot test)");
            holder.SetActive(false);
            var go = Object.Instantiate(prefab, holder.transform);
            section = go.GetComponent<PawnRushSection>();
            root = section.transform;
            section.Configure(Slot, seed, TeamSize, ObstacleClock.Now);
            holder.SetActive(true);
            foreach (var cp in root.GetComponentsInChildren<CourseCheckpoint>(true)) checkpoints[cp.Number] = cp;
            doors = root.GetComponentInChildren<WardrobeDoors>(true);
            trunk = root.GetComponentInChildren<WardrobeTrunk>(true);
            if (doors == null || trunk == null) throw new InvalidOperationException("the wardrobe has no doors or no trunk");
            Log("checkpoints " + string.Join(" ", checkpoints.Keys.OrderBy(k => k).Select(k => "CP" + k)));
            // Where bots that are through stand: off the course.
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
            var bot = new Bot
            {
                Index = i, Team = i % 2 == 0 ? Teams.White : Teams.Black, Body = body, Driver = body.GetComponentInChildren<ICharacterDriver>(), Policy = (Policy)(i % 3),
                Lane = laneArg == "west" ? R.LaneWest : laneArg == "east" ? R.LaneEast : (i / 3) % 2,
            };
            bot.Mini = bot.Driver as IMiniGamePawn;
            bot.Hips = bot.Driver != null && bot.Driver.FollowTarget != null ? bot.Driver.FollowTarget.GetComponent<Rigidbody>() : null;
            return bot;
        }

        // The round's start: each team three across, white to the west.
        static Vector3 Spot(int index)
        {
            int k = index / 2;
            float x = 1.4f * (1 + k % 3), z = k < 3 ? 3.4f : 1.6f;
            return new Vector3(index % 2 == 0 ? -x : x, F(R.Ground), z);
        }

        static void PlaceAll()
        {
            var rng = new System.Random(seed * 7919 + run * 131);
            for (int i = 0; i < bots.Count; i++)
            {
                var old = bots[i];
                var bot = bots[i] = Make(i, old.Body);
                bot.Pawn = old.Pawn;
                // Alone: each temper down both lanes (runs 1-2 Run, 3-4 Sprint, 5-6 Careful).
                if (bots.Count == 1) bot.Policy = (Policy)(run / 2 % 3);
                if (temperArg == "run") bot.Policy = Policy.Run;
                else if (temperArg == "sprint") bot.Policy = Policy.Sprint;
                else if (temperArg == "careful") bot.Policy = Policy.Careful;
                // The other lane the second time, so each temper tries both.
                if (laneArg == "both" && run % 2 == 1) bot.Lane = 1 - bot.Lane;
                bot.HighestNumber = from;
                bot.Highest = checkpoints.TryGetValue(from, out var cp) ? cp : null;
                bot.Driver.Teleport(from == 0 || cp == null ? World(Spot(i)) : cp.SpotWorld(i % 6) + root.forward * (i < 6 ? .5f : -.5f), root.rotation);
                bot.Driver.SetCommand(default);
                bot.Gallery = from > 0 ? R.Storeys : 0;
                WayFrom(bot, from);
            }
            startAt = Time.time + SettleSeconds + (float)rng.NextDouble() * 6f;
        }

        static void StartRun(float now)
        {
            runBegan = now;
            foreach (var bot in bots)
            {
                bot.Running = true;
                bot.Started = bot.CheckTime = now;
                bot.CheckAt = Local(bot.Hips.position);
            }
            Log("Run " + (run + 1) + " started (clock " + ObstacleClock.Now.ToString("0.0", CultureInfo.InvariantCulture) + ")");
            if (run > 0 || NoCapture) return;
            float y = F(R.ChestY);
            // Where it starts: 0 the doorway, 1 the lanes, 2 the landing, 3 past the shears.
            int start = RoyalWardrobeBotTest.from, from = start < R.CheckpointLanding ? Math.Min(start, 1) : start == R.CheckpointLanding ? 2 : 3;
            if (from == 0) foreach (float at in new[] { 8f, 16f }) Later(at, "bots_" + at.ToString("00") + "s_wardrobes", new Vector3(0f, 6f, -4f), new Vector3(0f, 3.4f, 14f), 66f);
            foreach (float at in from == 0 ? new[] { 24f, 32f, 40f, 50f, 62f } : from == 1 ? new[] { 3f, 7f, 11f, 16f, 24f, 34f } : new float[0])
                Later(at, "bots_" + at.ToString("00") + "s_lanes", new Vector3(0f, y + 13f, 8f), new Vector3(0f, y - 3f, 38f), 72f);
            // The hat boxes of both lanes and the staff chest (R1101).
            foreach (float at in from == 0 ? new[] { 34f, 42f, 50f, 60f, 72f } : from == 1 ? new[] { 9f, 14f, 20f, 27f, 35f, 45f } : new float[0])
            {
                Later(at, "bots_" + at.ToString("00") + "s_hats", new Vector3(0f, y + 9f, F(R.ChestZ1[0][0]) - 4f), new Vector3(0f, y - 1f, F(R.VanityZ)), 72f);
                Later(at + .4f, "bots_" + at.ToString("00") + "s_staff", new Vector3(-1.5f, y + 9f, F(R.ChestZ0[0][1]) - 2f), new Vector3(F(R.LaneMid(R.LaneWest)), y - 1f, F(R.StaffZ)), 66f);
            }
            foreach (float at in from == 0 ? new[] { 52f, 60f, 68f, 76f, 86f, 98f } : from == 1 ? new[] { 30f, 38f, 46f, 54f, 64f, 76f } : new[] { 4f, 9f, 14f, 19f, 26f, 34f, 44f })
            {
                Later(at, "bots_" + at.ToString("00") + "s_shears", new Vector3(13f, y + 19f, F(R.LandZ1) - 6f), new Vector3(0f, y, F(R.LandZ1 + R.TableZ0) * .5f), 62f);
                Later(at + .4f, "bots_" + at.ToString("00") + "s_rail_1", new Vector3(9f, y + 14f, F(R.TableZ0) - 6f), new Vector3(0f, y + 4f, F(R.RailZ(0))), 70f);
            }
            // The first rail and its maids, the ironing board, the second rail.
            foreach (float at in from == 0 ? new[] { 80f, 95f, 110f, 125f, 140f, 160f } : from == 1 ? new[] { 60f, 75f, 90f, 105f, 120f } : from == 2 ? new[] { 30f, 42f, 54f, 66f, 80f } : new[] { 5f, 10f, 16f, 22f, 30f, 40f, 52f })
            {
                Later(at, "bots_" + at.ToString("00") + "s_board", new Vector3(14f, F(R.BoardY) + 15f, F(R.BoardZ0) - 5f), new Vector3(0f, F(R.BoardY), F(R.BoardZ0 + R.NoseZ0) * .5f), 62f);
                Later(at + .4f, "bots_" + at.ToString("00") + "s_rail_2", new Vector3(-9f, F(R.BoardY) + 12f, F(R.NoseZ0) - 4f), new Vector3(0f, F(R.BoardY) + 4f, F(R.RailZ(1))), 70f);
                Later(at + .8f, "bots_" + at.ToString("00") + "s_rail_1_side", new Vector3(-13f, y + 6f, F(R.RailZ(0)) - 10f), new Vector3(3f, y + 5f, F(R.RailZ(0))), 66f);
            }
        }

        // ------------------------------------------------------------------ the way

        static float LaneX(Bot bot) => F(R.LaneMid(bot.Lane));

        static void Add(Bot bot, Step kind, int which = 0) => bot.Route.Add(new Node { Kind = kind, Which = which });
        static void Pass(Bot bot, float x, double y, double z, float reach = .7f) => bot.Route.Add(new Node { Kind = Step.Pass, At = new Vector3(x, F(y), F(z)), Reach = reach });

        static void WayFrom(Bot bot, int cp)
        {
            bot.Route.Clear();
            bot.Next = 0;
            bot.Going = false;
            bot.Pick = -1;
            bot.Stage = bot.Blade = 0;
            float spread = (bot.Index % 5 - 2) * .5f, x = LaneX(bot);
            if (cp <= 0) Add(bot, Step.Doors);
            bool west = bot.Lane == R.LaneWest;
            if (cp <= R.CheckpointFork)
            {
                Add(bot, Step.Fork);
                if (west) for (int i = 0; i < R.RingCount; i++) Add(bot, Step.Ring, i);
                else for (int i = 0; i < R.TiaraCount; i++) Add(bot, Step.Tiara, i);
                Pass(bot, x, R.ChestY, R.ChestZ1[bot.Lane][0] - 1.6);
                foreach (int k in R.PadIn[bot.Lane]) Add(bot, Step.Pad, k);
                Add(bot, Step.Pad, OntoTray);
            }
            if (cp <= R.CheckpointTray)
            {
                Pass(bot, x < 0f ? -3.6f : 3.6f, R.ChestY, R.VanityZ);   // round the jar, clear of the bottles
                foreach (int k in R.PadOn[bot.Lane]) Add(bot, Step.Pad, k);
                Add(bot, Step.Pad, OntoSecond);
                Add(bot, west ? Step.Staff : Step.Earrings);
                Add(bot, Step.Scepter);
            }
            if (cp <= R.CheckpointCushion)
            {
                foreach (int k in R.PadOff[bot.Lane]) Add(bot, Step.Pad, k);
                Add(bot, Step.Pad, OntoThird);
                Add(bot, west ? Step.Crown : Step.Trunk);
                Pass(bot, x * .8f, R.ChestY, R.LandZ0 + 1.4);
            }
            if (cp <= R.CheckpointLanding) Add(bot, Step.Shears);
            if (cp <= R.CheckpointTable)
            {
                Pass(bot, spread, R.RestY(0), R.RestZ1(0) - 1.2, 1f);
                Add(bot, Step.Robe, 0);
            }
            if (cp <= R.CheckpointBoard) Add(bot, Step.Board);
            if (cp <= R.CheckpointNose)
            {
                Pass(bot, spread * .6f, R.BoardY, R.BoardZ1 - 1.2, 1f);
                Add(bot, Step.Robe, 1);
            }
            Pass(bot, spread, R.ExitY, R.ExitZ - .4, .1f);
        }

        // ------------------------------------------------------------------ driving

        static void Drive(float now, float dt)
        {
            double clock = ObstacleClock.Now;
            bool tracing = run == 0 && now >= nextTrace;
            if (tracing) nextTrace = now + TraceStep;
            foreach (var bot in bots)
            {
                if (!bot.Running || bot.Hips == null || bot.Done) { if (bot.Done) bot.Driver.SetCommand(default); continue; }
                if (bot.FallPending) { bot.Driver.SetCommand(default); continue; }
                var p = Local(bot.Hips.position);
                bot.Feet = OnFeet(bot);
                bot.Ground = GroundY(bot.Hips.position);
                int beat = R.BeatAt(p.x, p.y, p.z);
                if (beat >= 0) bot.Beat = beat;
                if (bot.Feet && bot.Beat >= 0) bot.FootBeat = bot.Beat;
                if (bot.Beat >= 0) bot.BeatTime[bot.Beat] = (bot.BeatTime.TryGetValue(bot.Beat, out float s) ? s : 0f) + dt;
                bot.Waiting = bot.Grab = bot.AimSet = false;
                bot.WaitKind = null;
                // Down in a wardrobe again (through a roof door that stood open): up its ladder as before.
                if (bot.Feet && !float.IsNaN(bot.Ground) && bot.Ground < F(R.TopY) - 1f && p.z < F(R.TopZ1) && bot.Next < bot.Route.Count &&
                    bot.Route[bot.Next].Kind != Step.Doors && !PawnClimbing(bot))
                    WayFrom(bot, 0);
                Vector3 dir = Vector3.zero;
                bool jump = false;
                var step = Step.Pass;
                for (int guard = 0; guard < 8 && bot.Next < bot.Route.Count; guard++)
                {
                    var node = bot.Route[bot.Next];
                    step = node.Kind;
                    dir = Vector3.zero;
                    jump = false;
                    if (Act(bot, node, p, now, clock, ref dir, ref jump)) break;
                    bot.Next++;
                    bot.Going = false;
                    bot.Side = bot.Steer = 0;
                    bot.TapUntil = bot.SteerUntil = 0f;
                    bot.Seen.Clear();
                }
                bool climbing = PawnClimbing(bot);
                if (step == Step.Pass || step == Step.Doors || step == Step.Fork || step == Step.Trunk || step == Step.Tiara || step == Step.Board)
                    jump |= Unstick(bot, dir, now) && step != Step.Doors;
                if (bot.Waiting && bot.WaitKind != null) bot.WaitBy[bot.WaitKind] = (bot.WaitBy.TryGetValue(bot.WaitKind, out float w) ? w : 0f) + dt;
                if (jump && now - bot.LastJump < .45f) jump = false;
                if (jump) bot.LastJump = now;
                // Every jump at a ring: how the ring stood and how fast the bot went (which of them the ring then caught is hits.csv's).
                if (jump && step == Step.Ring && bot.Next < bot.Route.Count)
                {
                    int ring = bot.Route[bot.Next].Which;
                    jumpRows.Append(string.Join(",", run + 1, bot.Index + 1, bot.Policy, bot.Blind ? 1 : 0, ring + 1, N(now - bot.Started), R.RingPace(ring, clock, seed),
                                    N(F(R.RingFace(ring, clock, seed))), N(F(R.RingLean(ring, clock, seed))), (p.z - F(R.RingZ[ring])).ToString("0.00", CultureInfo.InvariantCulture), bot.Dive ? 1 : 0,
                                    N(root.InverseTransformDirection(bot.Hips.linearVelocity).z), R.RingWay(ring, seed), N(F(RingLead(ring, clock))), RingOpensIn(ring, clock).ToString("0.00", CultureInfo.InvariantCulture))).Append('\n');
                }
                bool dive = bot.DiveAt > 0f && now >= bot.DiveAt;
                if (dive) bot.DiveAt = -1f;
                bool sprint = Sprinting(bot, step);
                var move = root.TransformDirection(Vector3.ClampMagnitude(Flat(dir), 1f));
                var aim = climbing && step == Step.Staff && bot.AimSet ? root.TransformDirection(bot.Aim) :
                          climbing && step == Step.Robe ? root.TransformDirection(bot.AimSet ? bot.Aim : Toward(p, new Vector3(0f, 0f, F(R.RailZ(bot.Route[bot.Next].Which))))) :
                          move.sqrMagnitude > 1e-4f ? move.normalized : root.forward;
                if (climbing && step == Step.Doors) { aim = root.forward; move = root.forward; }
                bot.Driver.SetCommand(new CharacterCommand { Move = move, Sprint = sprint, Jump = jump, Shove = dive, Grab = bot.Grab, Aim = aim });
                Watch(bot, p, now);
                if (tracing)
                    trace.Append(string.Join(",", bot.Index + 1, bot.Policy, bot.Lane == 0 ? "W" : "E", N(now - bot.Started), N(p.x), N(p.y), N(p.z), bot.Beat, step, bot.Feet ? 1 : 0, climbing ? 1 : 0,
                                 bot.Waiting ? bot.WaitKind : "")).Append('\n');
                if (p.z >= R.ExitZ - 1.2 && p.y > R.ExitY - .2)
                {
                    bot.Done = true;
                    bot.FinishedAt = now;
                    var b = bot;
                    // Not one a new run has put at its start meanwhile (the last one through, 12-13: parked for the whole next run).
                    EditorApplication.delayCall += () => { if (EditorApplication.isPlaying && b.Done && bots.Contains(b)) b.Driver.Teleport(World(new Vector3(-11f + 2f * b.Index, 0f, -40f)), root.rotation); };
                }
            }
        }

        static bool Sprinting(Bot bot, Step step)
        {
            if (bot.Waiting || (bot.Mini != null && bot.Mini.Stamina01 < .12f) || step == Step.Staff) return false;
            // A run's jump barely makes a hat box: everyone sprints at them (R1101).
            if (step == Step.Pad) return true;
            if (bot.Policy == Policy.Run || step == Step.Doors || step == Step.Fork) return false;
            if (bot.Policy == Policy.Sprint) return step != Step.Ring;
            return step == Step.Trunk || step == Step.Crown || step == Step.Earrings || step == Step.Board;
        }

        static double Pace(Bot bot, Step step) => Sprinting(bot, step) ? R.SprintSpeed : R.RunSpeed;

        static void Wait(Bot bot, string kind)
        {
            bot.Waiting = true;
            bot.WaitKind = kind;
        }

        // What the bot does at its step now; false: it is through it.
        static bool Act(Bot bot, Node node, Vector3 p, float now, double clock, ref Vector3 dir, ref bool jump)
        {
            switch (node.Kind)
            {
                case Step.Doors: return InWardrobes(bot, p, ref dir);
                case Step.Fork: return Fork(bot, p, ref dir);
                case Step.Ring: return Ring(bot, node.Which, p, now, clock, ref dir, ref jump);
                case Step.Pad: return Pad(bot, node.Which, p, ref dir, ref jump);
                case Step.Staff: return Staff(bot, p, clock, ref dir);
                case Step.Scepter: return Scepter(bot, p, clock, ref dir);
                case Step.Crown: return Crown(bot, p, clock, ref dir);
                case Step.Tiara: return Tiara(bot, node.Which, p, now, clock, ref dir, ref jump);
                case Step.Earrings: return Earrings(bot, p, clock, ref dir);
                case Step.Trunk: return Trunk(bot, p, clock, ref dir);
                case Step.Shears: return Shears(bot, p, clock, ref dir, ref jump);
                case Step.Robe: return Robe(bot, node.Which, p, now, clock, ref dir, ref jump);
                case Step.Board: return Board(bot, p, clock, ref dir, ref jump);
                default:
                    if (bot.Next < bot.Route.Count - 1 && Flat(node.At - p).magnitude < node.Reach) return false;
                    dir = Toward(p, node.At);
                    return true;
            }
        }

        // ① A wardrobe of the storey, up its ladder; one that spilled is never tried again; one that stands open (someone was
        // right) is gone to rather than another - but by the blind.
        static bool InWardrobes(Bot bot, Vector3 p, ref Vector3 dir)
        {
            if (PawnClimbing(bot)) { bot.Grab = true; dir = Vector3.forward; return true; }
            if (bot.Feet && !float.IsNaN(bot.Ground)) bot.Gallery = Mathf.Clamp(Mathf.RoundToInt(bot.Ground / F(R.TerraceRise)), 0, R.Storeys);
            int k = bot.Gallery;
            if (k >= R.Storeys) return false;
            if (bot.Pick >= 0 && R.WardrobeStorey(bot.Pick) != k) bot.Pick = -1;
            if (bot.Pick >= 0 && doors.Spilling(bot.Pick))
            {
                if (bot.False.Add(bot.Pick)) bot.Spilled++;
                bot.Pick = -1;
            }
            if (bot.Pick < 0)
            {
                var left = Enumerable.Range(0, R.WardrobeCount[k]).Select(s => R.WardrobeIndex(k, s)).Where(i => !bot.False.Contains(i) && !doors.Spilling(i)).ToList();
                if (left.Count == 0) { Wait(bot, "wardrobes"); return true; }
                var open = left.Where(i => doors.Open(i)).ToList();
                if (bot.Policy != Policy.Run && open.Count > 0) left = open;
                left = left.OrderBy(i => Mathf.Abs(F(R.WardrobeX[k][R.WardrobeSlot(i)]) - p.x)).ToList();
                bot.Pick = bot.Index % 2 == 0 || left.Count == 1 ? left[0] : left[(bot.Index / 2 + run) % left.Count];
            }
            float x = F(R.WardrobeX[k][R.WardrobeSlot(bot.Pick)]), front = F(R.StoreyFrontZ(k)), now = Time.time;
            float ax = x + ((bot.Index % 3) - 1) * .5f;
            // Three seconds on one spot (a roof door's panel, a rack, a crowd): back off and look again.
            if (now < bot.BackUntil) { dir = Vector3.back; return true; }
            if ((p - bot.DoorsWas).magnitude > .5f) { bot.DoorsWas = p; bot.DoorsAt = now; }
            else if (now - bot.DoorsAt > 3f) { bot.DoorsAt = now; bot.BackUntil = now + .9f; bot.Pick = -1; return true; }
            if (Mathf.Abs(p.x - x) > 1.1f && p.z > front - .25f) { dir = Vector3.back; return true; }   // out of the wrong one first
            // Along the gallery between the open roof doors behind and the wardrobes before.
            if (Mathf.Abs(p.x - ax) > .35f && p.z < front - .25f)
            {
                float along = front - .45f;
                dir = k > 0 && p.z < along - .3f ? Vector3.forward : Toward(p, new Vector3(ax, 0f, along));
                return true;
            }
            dir = Toward(p, new Vector3(ax, 0f, front + F(R.WardrobeIn)));
            bot.Grab = p.z > front + F(R.WardrobeIn) - 1.1f;
            return true;
        }

        // The fork: to the gallery's back strip first - behind the roof doors, which are holes while they stand open, their
        // boards walls beside them - and along it to its lane's board.
        static bool Fork(Bot bot, Vector3 p, ref Vector3 dir)
        {
            float strip = F(R.TopZ1) - .42f, x = LaneX(bot) + (bot.Index % 5 - 2) * .5f;
            if (p.z > R.TopZ1 + .3) return false;
            if (Mathf.Abs(p.x - x) < .8f) { dir = Toward(p, new Vector3(x, 0f, F(R.ForkZ1) + .5f)); return true; }
            if (p.z < strip - .15f) { dir = Vector3.forward; return true; }
            dir = Toward(p, new Vector3(x, 0f, strip));
            return true;
        }

        // West ①: to its spot before the ring - out of its sweep: 1.5 m before a ring its band caught whoever stood waiting
        // (12-13) -, there until a jump (or a jump and a dive) from it would pass, then through.
        static bool Ring(Bot bot, int i, Vector3 p, float now, double clock, ref Vector3 dir, ref bool jump)
        {
            float x = F(R.RingX(i)) + (bot.Index % 2 == 0 ? -.2f : .2f), z = F(R.RingZ[i]), slot = F(R.RingSlot), takeoff = z - slot - .16f, stand = z - slot - 1.3f;
            if (p.z > z + slot + .1f) return false;
            if (p.z > z - slot - .05f) { dir = Toward(p, new Vector3(x, 0f, z + 1.5f)); return true; }   // over the slot
            // Caught on the way (or two seconds gone): it times its jump anew, as it did the first.
            if (bot.Going && (now - bot.GoingAt > 2f || bot.LastHitAt > bot.GoingAt)) bot.Going = false;
            if (!bot.Going)
            {
                var spot = new Vector3(x, 0f, stand);
                if (Flat(spot - p).magnitude > .22f) { dir = Toward(p, spot) * Mathf.Clamp(Flat(spot - p).magnitude * 2f, .35f, 1f); return true; }
                if (bot.Blind) { bot.Dive = Probe && (bot.Index + i + Mathf.FloorToInt(now * 3f)) % 2 == 0; }
                else if (!RingGoes(i, clock, p.z, bot.Policy == Policy.Careful, out bot.Dive)) { Wait(bot, "ring"); return true; }
                bot.Going = true;
                bot.GoingAt = now;
            }
            dir = Toward(p, new Vector3(x, 0f, z + 1.5f));
            if (bot.Feet && p.z >= takeoff)
            {
                jump = true;
                if (bot.Dive && now - bot.LastJump > .45f) bot.DiveAt = now + .15f;
            }
            return true;
        }

        // The degrees a ring has yet to turn at `clock` until its hole next faces the way (0..180).
        static double RingLead(int i, double clock)
        {
            double face = R.Wrap(R.RingFace(i, clock, seed), 180);
            return R.RingWay(i, seed) > 0 ? R.Wrap(180 - face, 180) : face;
        }

        // Whether setting off now from a standing start at `from` gets through ring i - by what the ring probes measured
        // (12-13, 214 jumps of ragdoll pawns: Logs/RoyalWardrobeBots/r5_ringprobe, r6_westcheck, r7_solo), not by geometry.
        // It depends on which way the ring turns over:
        //   its top comes over toward the pawn first (RingWay 1)   a jump 0.15 to 0.9 s before the hole faces the way went
        //       through 32 times of 35, a jump and a dive 0 to 0.9 s before it 23 of 23;
        //   its bottom comes up from the pawn's side (RingWay -1)  a jump 0.6 to 1.35 s before it faces went through 23 of
        //       26 - the pawn goes over the low band -, later ones mostly not (as it faces: 0 of 9), a dive hardly ever.
        // Either way a jump 0.6 to 0.9 s before it faces: 26 of 29. At whatever moment: about half.
        // The careful jump, well inside the time, and let a fast ring be (its lamp is red: its time comes thrice as often,
        // and what is early for one turn is late for the turn before); the others take the whole time, and dive where a
        // dive fits.
        static bool RingGoes(int i, double clock, double from, bool careful, out bool dive)
        {
            double takeoff = R.RingZ[i] - R.RingSlot - .12, at = clock + Startup + Math.Max(0, takeoff - from) / R.RunSpeed, opens = RingOpensIn(i, at);
            bool over = R.RingWay(i, seed) > 0;
            dive = false;
            if (careful) return R.RingPace(i, at, seed) != R.RingFast && (over ? opens >= .35 && opens <= .7 : opens >= .75 && opens <= 1.15);
            if (over ? opens >= .2 && opens <= .85 : opens >= .65 && opens <= 1.3) return true;
            dive = over && opens >= .03 && opens < .2;
            return dive;
        }

        // Seconds from `clock` until ring i's hole next faces the way.
        static double RingOpensIn(int i, double clock)
        {
            double before = RingLead(i, clock);
            for (double wait = .01; wait < 6; wait += .01)
            {
                double lead = RingLead(i, clock + wait);
                if (lead > before + 90) return wait;   // from nearly there to half a turn off: it faced the way
                before = lead;
            }
            return 6;
        }

        // West ②: along the scepter's top, as a person with a keyboard goes: straight on, or straight on and to one side, in
        // taps. It sees where it is a moment late, leans back toward the middle from where it reckons it is by now, and -
        // those who read the rolling, each as well as its temper does - against the roll as well. The blind only steer back.
        static bool Scepter(Bot bot, Vector3 p, double clock, ref Vector3 dir)
        {
            int lane = bot.Lane;
            float mid = F(R.LaneMid(lane)), out1 = F(R.ChestZ1[lane][1]), along = F(R.ScepterAlong(lane, p.x, p.z)), off = F(R.ScepterAcross(lane, p.x, p.z));
            if (along > R.ScepterLong(lane) + .6) return false;
            // Out through the end wall's doorway onto the porch, then to the shaft's near end.
            if (p.z < out1 + .3f) { dir = Toward(p, new Vector3(mid, 0f, p.z < out1 - .8f && Mathf.Abs(p.x - mid) > .3f ? out1 - .6f : out1 + .8f)); return true; }
            if (along < -.2f && Mathf.Abs(off) > .2f) { dir = Toward(p, new Vector3(F(R.ScepterX(lane, -.25)), 0f, F(R.ScepterZ(lane, -.25)))); return true; }
            bool careful = bot.Policy == Policy.Careful;
            const float span = .15f, settle = .35f;
            float late = careful ? .22f : .32f, tap = careful ? .16f : .24f, reads = bot.Blind ? 0f : careful ? .8f : .45f, now = Time.time;
            bot.Seen.Add(new Vector2(now, off));
            while (bot.Seen.Count > 2 && bot.Seen[1].x <= now - late - span) bot.Seen.RemoveAt(0);
            if (now >= bot.TapUntil)
            {
                int j = 0;
                while (j + 1 < bot.Seen.Count && bot.Seen[j + 1].x <= now - late) j++;
                float seen = bot.Seen[j].y, drift = j > 0 ? (bot.Seen[j].y - bot.Seen[0].y) / Mathf.Max(.02f, bot.Seen[j].x - bot.Seen[0].x) : 0f;
                // The speed the rolling shaft carried it sideways when it last looked (its top goes left while it rolls on).
                float carry = -F(R.ScepterRate(lane, clock - late) * Math.PI / 180 * (R.ScepterRadius + R.PawnHips));
                float want = -(seen + drift * late * (careful ? 1f : .5f)) / settle - carry * reads;
                float across = F(Pace(bot, Step.Scepter)) * .7071f, share = Mathf.Clamp01(Mathf.Abs(want) / across);
                bot.Steer = share < .15f ? 0 : want > 0f ? 1 : -1;
                bot.SteerUntil = now + tap * share;
                bot.TapUntil = now + tap;
            }
            dir = Quaternion.Euler(0f, F(R.ScepterYaw(lane)), 0f) * new Vector3(now < bot.SteerUntil ? bot.Steer : 0, 0f, 1f).normalized;
            return true;
        }

        // Where the lanes meet (R1202): a jump at a sprint from the floor it stands on - a chest's, the tray's, the cushion's or a
        // hat box's lid - onto hat box `k` (RoyalWardrobeRules.PadX), or onto one of the three below, a stride before the edge:
        // where the floor ends ahead. Out of breath it runs at them (Sprinting): a run's jump makes the gap as well.
        const int OntoTray = 100, OntoSecond = 101, OntoThird = 102;
        static bool Pad(Bot bot, int k, Vector3 p, ref Vector3 dir, ref bool jump)
        {
            int lane = bot.Lane, side = R.LaneSide(lane);
            float mid = LaneX(bot), y = F(R.ChestY);
            bool stands = bot.Feet && Mathf.Abs(bot.Ground - y) < .2f;
            Vector3 at;
            if (k == OntoTray)
            {
                if (stands && Flat(p - new Vector3(0f, 0f, F(R.VanityZ))).magnitude < R.VanityRadius - .1) return false;
                at = new Vector3(side * 3.4f, 0f, F(R.VanityZ) - 1f);
            }
            else if (k == OntoSecond || k == OntoThird)
            {
                float z = F(R.ChestZ0[lane][k == OntoSecond ? 1 : 2]);
                if (bot.Feet && p.z > z + .3f) return false;
                at = new Vector3(mid, 0f, z + 1.2f);
            }
            else
            {
                at = new Vector3(F(R.PadX[k]), 0f, F(R.PadZ[k]));
                if (stands && Flat(p - at).magnitude < R.PadRadius - .1) return false;
            }
            dir = Toward(p, at);
            float ahead = GroundY(p + dir * .45f + Vector3.up * .3f);
            if (stands && !(Mathf.Abs(ahead - y) < .3f)) jump = true;
            return true;
        }

        // West ②, the staff chest (R1101): down onto the tray, to its spot by the wall it climbs (the even bots the west wall,
        // where the staff's heads go its way; the odd the east wall, where they come at it); there until its breath is back,
        // then onto the wall; up the wall as it goes on to the middle's edge; there until a climb past the middle meets no
        // head (the blind go at once); on to over the ledge, and down onto it.
        static bool Staff(Bot bot, Vector3 p, double clock, ref Vector3 dir)
        {
            const int lane = R.LaneWest;
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), z0 = F(R.ChestZ0[lane][1]), t1 = F(R.TrayZ1), p1 = F(R.PitZ1);
            int side = bot.Index % 2 == 0 ? R.SideWest : R.SideEast;
            bot.Aim = new Vector3(side, 0f, 0f);
            bot.AimSet = true;
            if (PawnClimbing(bot))
            {
                bot.Grab = true;
                // Over the ledge: let go onto it.
                if (p.z > p1 + .45f) { bot.Grab = false; return true; }
                bool up = p.y < y + .45f;
                // Before the heads' reach: up and on together (a move costs the same either way); at its edge, wait for a way
                // past that no head crosses.
                float near = F(R.StaffZ) - 1.75f;
                if (p.z < near && p.z > near - .25f && !bot.Blind && !ClearPast(side, p.z, clock))
                {
                    Wait(bot, "staff");
                    dir = up ? bot.Aim : Vector3.zero;
                    return true;
                }
                dir = up ? (Vector3.forward + bot.Aim).normalized : Vector3.forward;
                return true;
            }
            if (bot.Feet && Mathf.Abs(bot.Ground - y) < .2f && p.z > p1) return false;   // on the ledge
            if (!bot.Feet) return true;
            // Through the end wall's opening onto the tray, then to the spot.
            if (p.z < z0 + .7f) { dir = Toward(p, new Vector3(mid, 0f, z0 + 1.2f)); return true; }
            var spot = new Vector3(mid + side * (F(R.ChestIn) - .45f), 0f, t1 - .5f);
            if (Flat(spot - p).magnitude > .25f) { dir = Toward(p, spot) * Mathf.Clamp(Flat(spot - p).magnitude * 2f, .3f, 1f); return true; }
            if (bot.Mini != null && bot.Mini.Stamina01 < .97f) { Wait(bot, "breath"); return true; }
            bot.Grab = true;
            dir = bot.Aim;
            return true;
        }

        // Whether a climb along the wall on `side` from `z` past the staff's middle, at a little under a pawn's speed on a
        // wall, meets no head of it - with a quarter of a second to spare either way.
        static bool ClearPast(int side, float z, double clock)
        {
            double v = R.ClimbSide * .9, end = R.StaffZ + 1.9;
            for (double t = 0; z + v * t < end; t += .05)
                for (double spare = -.25; spare <= .25; spare += .25)
                    if (R.StaffSweeps(side, z + v * t, clock + t + spare)) return false;
            return true;
        }

        // West ③: under the crown while it hangs up - the blind as soon as it is off the floor.
        static bool Crown(Bot bot, Vector3 p, double clock, ref Vector3 dir)
        {
            float mid = F(R.LaneMid(R.LaneWest)), near = F(R.CrownZ - R.CrownOuter), far = F(R.CrownZ + R.CrownOuter), x = mid + (bot.Index % 3 - 1) * .7f;
            if (p.z > far + .4f) return false;
            double v = Pace(bot, Step.Crown), need = R.PawnTall + .12;
            bool Up(double from, double to)
            {
                for (double t = from; t <= to; t += .05)
                    if (R.CrownHeight(clock + t) < need) return false;
                return true;
            }
            float band = F(R.CrownBand) + .35f;
            if (p.z < near - .35f)
            {
                double toFar = (far - p.z) / v;
                bool go = bot.Blind ? Up(0, .25) : Up(0, .6) && Up(toFar - band / v - .2, toFar + .3 / v + .25);
                if (p.z < near - .75f || go) { dir = Toward(p, new Vector3(x, 0f, go ? far + 1f : near - .55f)); return true; }
                Wait(bot, "crown");
                return true;
            }
            if (p.z < near + band + .15f) { dir = Toward(p, new Vector3(x, 0f, far + 1f)); return true; }   // under the near rim: through
            if (p.z < far - band - .25f) { dir = Toward(p, new Vector3(x, 0f, far + 1f)); return true; }    // inside
            if (Up(0, (far + .35 - p.z) / v + .1)) { dir = Vector3.forward; return true; }
            if (p.z > far - band) { dir = Vector3.forward; return true; }
            Wait(bot, "crown (trapped)");
            return true;
        }

        // East ①: past the tiara by the side its gap will be at, or over its low end.
        static bool Tiara(Bot bot, int i, Vector3 p, float now, double clock, ref Vector3 dir, ref bool jump)
        {
            float mid = F(R.LaneMid(R.LaneEast)), z = F(R.TiaraZ[i]);
            if (p.z > z + .45f) return false;
            if (bot.Side == 0)
            {
                double at = clock + Math.Max(0, z - p.z) / R.RunSpeed;
                bot.Side = bot.Blind ? (bot.Index + i) % 2 == 0 ? -1 : 1 : R.TiaraGap(i, -1, at) > R.TiaraGap(i, 1, at) ? -1 : 1;
            }
            float x = mid + bot.Side * (F(R.ChestIn) - .42f);
            if (Mathf.Abs(p.x - x) > .4f && p.z > z - 1.2f && p.z < z - .5f) { dir = new Vector3(Mathf.Sign(x - p.x), 0f, 0f); return true; }
            dir = Toward(p, new Vector3(x, 0f, Mathf.Abs(p.x - x) > .4f ? z - 1f : z + 1.5f));
            double gap = R.TiaraGap(i, bot.Side, clock + .25);
            if (p.z > z - 1f && p.z < z - .3f && Mathf.Abs(p.x - x) < .5f && bot.Feet && (bot.Blind || gap < .85)) jump = true;
            if (bot.PressSince > 0f && now - bot.PressSince > .4f) bot.Side = -bot.Side;   // stopped by its middle: the other side
            return true;
        }

        // East ②: by the rim's side of the creeping drops.
        static bool Earrings(Bot bot, Vector3 p, double clock, ref Vector3 dir)
        {
            float z = F(R.EarringZ), mid = F(R.LaneMid(R.LaneEast)), side = bot.Index % 2 == 0 ? -1f : 1f, x = mid + side * 2.55f;
            if (p.z > z + 2.6f) return false;
            float from = z - 2.45f;
            if (p.z < from)
            {
                double v = Pace(bot, Step.Earrings), arrive = Math.Max(0, (from + .3 - p.z) / v), leave = (z + 2.0 - p.z) / v + (bot.Policy == Policy.Careful ? .25 : 0);
                bool go = true;
                for (double t = arrive; t <= leave && go; t += .1) go = R.EarringShare(clock + t) < .3;
                if (!bot.Blind && !go && p.z > from - .7f) { Wait(bot, "earrings"); if (Mathf.Abs(p.x - x) > .3f) dir = new Vector3(Mathf.Sign(x - p.x), 0f, 0f); return true; }
            }
            dir = Toward(p, new Vector3(x, 0f, Mathf.Abs(p.x - x) > .5f && p.z < from ? from : z + 3.2f));
            return true;
        }

        // East ③: through the gaps from whichever room it stands in.
        static bool Trunk(Bot bot, Vector3 p, double clock, ref Vector3 dir)
        {
            float mid = F(R.LaneMid(R.LaneEast));
            if (p.z > R.TrunkZ1 + .2) return false;
            if (p.z < R.TrunkZ0 - .1)
            {
                bool shut = R.TrunkShutAt(clock) || R.TrunkLid(clock) > .5, late = R.TrunkCueAt(clock) == R.Cue.Warn;
                if (p.z > R.TrunkZ0 - 1.2 && (shut || (late && bot.Policy == Policy.Careful))) { Wait(bot, "trunk"); return true; }
                dir = Toward(p, new Vector3(mid + (bot.Index % 3 - 1) * .5f, 0f, F(R.TrunkZ0) + .6f));
                return true;
            }
            for (int d = 0; d < R.DividerZ.Length; d++)
            {
                float gz = F(R.DividerZ[d]), gx = F(R.DividerGapX(d)) + (bot.Index % 2 == 0 ? -.2f : .2f);
                if (p.z > gz + .35f) continue;
                dir = Toward(p, Mathf.Abs(p.x - gx) > .3f && p.z < gz - .35f ? new Vector3(gx, 0f, gz - .5f) : new Vector3(gx, 0f, gz + .9f));
                return true;
            }
            dir = Toward(p, Mathf.Abs(p.x - mid) > 1.1f && p.z < R.TrunkZ1 - .6 ? new Vector3(mid, 0f, F(R.TrunkZ1) - .9f) : new Vector3(mid, 0f, F(R.TrunkZ1) + 1.5f));
            return true;
        }

        // ③ The two pairs of shears, by stages: 0 on the landing, to its mouth, and onto a loop of the first pair when it is
        // near enough; 1 round the loop's eye and up the shank to the boss; 2 on the boss until a run along the blade would
        // come to its point as the two pairs' points meet; 3 along the blade and over to the second pair's; 4 down that
        // blade to its boss; 5 there until its loops will be near the table; 6 down the shank, round the eye and off the
        // loop onto the table. The blind go at once at every stage and jump when a jump might do; the careful want a step.
        static bool Shears(Bot bot, Vector3 p, double clock, ref Vector3 dir, ref bool jump)
        {
            int east = bot.Index % 2 == 0 ? -1 : 1;
            float y = F(R.ShearY);
            if (p.z > R.TableZ0 + .5 && bot.Feet && Mathf.Abs(bot.Ground - y) < .3f) return false;
            double pace = Pace(bot, Step.Shears), a0 = R.ShearAngle(0, clock), a1 = R.ShearAngle(1, clock);
            bool careful = bot.Policy == Policy.Careful;
            // A point of pair i's arm whose loop (or blade) lies on the bot's side, as the pair stands at `t`.
            Vector3 OnLoop(int i, double x, double z, double t)
            {
                int side = -R.ShearFace[i] * east;
                double a = R.ShearAngle(i, t);
                return new Vector3(F(R.ArmX(i, side, x, z, a)), 0f, F(R.ArmZ(i, x, z, a)));
            }
            Vector3 OnBlade(int i, int toward, double x, double z, double t)
            {
                double a = R.ShearAngle(i, t);
                return new Vector3(F(R.ArmX(i, R.ArmOn(i, toward), x, z, a)), 0f, F(R.ArmZ(i, x, z, a)));
            }
            double far = -R.LoopAlong - (R.LoopHalfLong + R.EyeHalfLong) / 2, inner = -R.LoopAside + (R.EyeHalfWide + R.LoopHalfWide) / 2, tip = R.BladeLength - .4;
            // The middle of a shank, a little out from the boss (R1102: the handles longer, the boss wider).
            double shankX = -(R.HandleSlit + R.ShankWide) / 2, shankZ = -(R.BossRadius + .9);
            float From(int i) => Flat(p - new Vector3(F(R.ShearX), 0f, F(R.ShearZ[i]))).magnitude;
            // Back on the landing after a fall, or carried somewhere it did not mean to be: the stage is where it stands.
            if (p.z < R.LandZ1 + .1) bot.Stage = bot.Blade = 0;
            switch (bot.Stage)
            {
                case 0:
                {
                    var mouth = new Vector3(east * 1.3f, 0f, F(R.LandZ1) - .55f);
                    if (Flat(mouth - p).magnitude > .45f && p.z < R.LandZ1 - .2) { dir = Toward(p, mouth); return true; }
                    var board = OnLoop(0, -R.LoopAside, far, clock);
                    double gap = R.HandleGap(a0), want = bot.Blind ? 1.9 : careful ? .45 : 1.1;
                    bool opening = R.ShearRate(0, clock) > 1;
                    // R1102: HandleGap is how far the nearest handle lies from the mouth, wherever the loop has swung to. The mouth
                    // is narrower and railed beyond, so a loop swinging away is not to be chased: those who look ask that it will
                    // still be near when they get there.
                    double there = R.HandleGap(R.ShearAngle(0, clock + Startup + Flat(board - p).magnitude / pace));
                    if (gap > want || (careful && opening) || (!bot.Blind && there > want + .3)) { Wait(bot, "shears (to board)"); return true; }
                    dir = Toward(p, board);
                    if (gap > .3 && bot.Feet && p.z > R.LandZ1 - .3) jump = true;
                    if (p.z > R.LandZ1 + .5) bot.Stage = 1;
                    return true;
                }
                case 1:
                {
                    float r = From(0);
                    dir = Toward(p, r > R.LoopAlong + .4 ? OnLoop(0, inner, -R.LoopAlong, clock) : r > R.BossRadius + 1.2 ? OnLoop(0, shankX, shankZ, clock) : new Vector3(0f, 0f, F(R.ShearZ[0])));
                    if (r < 1.3f) bot.Stage = 2;
                    return true;
                }
                case 2:
                {
                    var stand = OnBlade(0, east, .6, 1.5, clock);
                    if (Flat(stand - p).magnitude > .4f) { dir = Toward(p, stand) * Mathf.Clamp(Flat(stand - p).magnitude * 2f, .35f, 1f); return true; }
                    double run = Startup + (tip - 1.5) / pace, want = careful ? .6 : 1.0;
                    if (!bot.Blind && !(R.TipDistanceAt(clock + run) <= want && R.TipDistanceAt(clock + run + .35) <= want + .4)) { Wait(bot, "shears (for the points)"); return true; }
                    bot.Stage = 3;
                    return true;
                }
                case 3:
                {
                    var point = OnBlade(0, east, .5, tip, clock);
                    if (Flat(point - p).magnitude > .5f && From(0) < tip - .2f) { dir = Toward(p, point); return true; }
                    double apart = R.TipDistance(a0, a1), reach = bot.Blind ? 1.7 : careful ? 1.0 : 1.4;
                    if (apart > reach) { Wait(bot, "shears (at the points)"); dir = Toward(p, point) * .4f; return true; }
                    // The first pair's blade carries it toward the middle line as it shuts, and so does its jump: it aims as
                    // much farther out on the second pair's blade.
                    double drift = Math.Max(0, -R.ShearRate(0, clock)) * Math.PI / 180 * tip * .3;
                    var over = OnBlade(1, east, Math.Min(.9, .5 + drift), tip - .3, clock);
                    dir = Toward(p, over);
                    if (apart > .35 && bot.Feet && From(0) > R.BladeLength - .55) jump = true;
                    if (Flat(over - p).magnitude < .7f || From(1) < R.BladeLength - .3) bot.Stage = 4;
                    return true;
                }
                case 4:
                {
                    // Down the blade it came down on (the two are a widening gap apart): whichever side of the middle line.
                    if (bot.Blade == 0 && bot.Feet) bot.Blade = p.x >= 0f ? 1 : -1;
                    float r = From(1);
                    dir = Toward(p, r > R.BossRadius + 1.7 ? OnBlade(1, bot.Blade != 0 ? bot.Blade : east, .6, R.BossRadius + .9, clock) : new Vector3(0f, 0f, F(R.ShearZ[1])));
                    if (r < 1.3f) bot.Stage = 5;
                    return true;
                }
                case 5:
                {
                    var stand = OnLoop(1, -.7, -1.5, clock);
                    if (Flat(stand - p).magnitude > .4f) { dir = Toward(p, stand) * Mathf.Clamp(Flat(stand - p).magnitude * 2f, .35f, 1f); return true; }
                    double run = Startup + (-far - 1.5 + .8) / pace, want = careful ? .5 : bot.Policy == Policy.Sprint ? 1.6 : 1.1;
                    if (!bot.Blind && !(R.HandleGap(R.ShearAngle(1, clock + run)) <= want && R.HandleGap(R.ShearAngle(1, clock + run + .4)) <= want + .3)) { Wait(bot, "shears (to leave)"); return true; }
                    bot.Stage = 6;
                    return true;
                }
                default:
                {
                    float r = From(1);
                    var end = OnLoop(1, -R.LoopAside, far, clock);
                    if (r < R.BossRadius + .8) { dir = Toward(p, OnLoop(1, shankX, shankZ - .2, clock)); return true; }
                    if (r < R.LoopAlong - .1) { dir = Toward(p, OnLoop(1, inner, -R.LoopAlong, clock)); return true; }
                    if (Flat(end - p).magnitude > .45f && p.z < end.z - .1f) { dir = Toward(p, end); return true; }
                    double gap = R.HandleGap(a1), reach = bot.Blind ? 1.8 : careful ? .8 : bot.Policy == Policy.Sprint ? 2.0 : 1.3;
                    if (gap > reach) { Wait(bot, "shears (on the loop)"); dir = Toward(p, end) * .4f; return true; }
                    // Into the table's mouth (R1102: railed beyond it).
                    dir = Toward(p, new Vector3(Mathf.Clamp(p.x, -F(R.TableMouth) + .7f, F(R.TableMouth) - .7f), 0f, F(R.TableZ0) + 1.5f));
                    if (gap > .3 && bot.Feet) jump = true;
                    return true;
                }
            }
        }

        // ④ A robe: from the tongue, a jump onto one as it goes by with the hands out; hanging on it round to the upper tongue; there it lets go.
        static bool Robe(Bot bot, int rail, Vector3 p, float now, double clock, ref Vector3 dir, ref bool jump)
        {
            float low = F(R.RestY(rail)), high = F(R.RestY(rail + 1)), rz = F(R.RailZ(rail));
            if (bot.Feet && Mathf.Abs(bot.Ground - high) < .3f && p.z > rz + F(R.TongueHigh) - .4f) return false;
            if (PawnClimbing(bot))
            {
                if (!bot.Going) { bot.Rides++; bot.Going = true; bot.Side = 0; bot.Hidden = 0; }
                double deg = R.RailDegrees(rail, p.x, p.z);
                // Round the far side with a spare few degrees: whoever hangs at the robe's edge still comes down on the tongue.
                bot.Grab = !(deg > 168 && deg < 200);
                if (!bot.Grab) bot.ReleasedAt = now;
                // The robe it hangs on: the nearest one. It looks into the face it is on - toward the robe's own middle.
                double near = 999, at = deg;
                for (int k = 0; k < R.RobeCount; k++)
                {
                    if (R.RobeEmpty(rail, k, seed)) continue;
                    double a = R.RobeAngle(rail, k, clock), off = Math.Abs(R.Wrap(a - deg + 180, 360) - 180);
                    if (off < near) { near = off; at = a; }
                }
                var middle = new Vector3(F(R.RailPointX(rail, at)), 0f, F(R.RailPointZ(rail, at)));
                float yaw = F(R.RailYaw(rail, at)) * Mathf.Deg2Rad;
                var across = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
                float along = Vector3.Dot(Flat(p - middle), across);
                bot.Aim = Toward(p, middle);
                bot.AimSet = bot.Aim.sqrMagnitude > .01f;
                // The scent (R1062): if a puff comes while its robe passes the maid, round the robe's edge and behind it - the
                // blind hang where they took hold.
                int maid = R.RailUpSide(rail);
                double rate = 360 / R.RailTurn[rail], past = 90 + R.SprayHalf;
                if (!bot.Blind && bot.Grab && bot.AimSet && deg < past + 3)
                {
                    double into = clock + Math.Max(0, (90 - R.SprayHalf - deg) / rate) - .5, leaves = clock + Math.Max(0, past - deg) / rate + .4;
                    bool behind = R.BehindRobe(rail, p.x, p.y, p.z, clock, seed) && Mathf.Abs(along) < .45f;
                    if (bot.Side == 0 && !behind && R.SpraysWithin(rail, maid, Math.Max(clock, into), leaves))
                    {
                        // Toward the nearer edge: on the outer face a pawn's right is the robe's left.
                        bot.Side = along >= 0f ? -1 : 1;
                        if (bot.Hidden++ == 0) hides++;
                    }
                    if (behind) bot.Side = 0;
                    // Up a little first: taken hold of at its hem, a robe's edge is turned with the chest at the cloth's very foot.
                    if (bot.Side != 0) dir = p.y < F(R.Hem(rail, at)) + .8f ? bot.Aim : Vector3.Cross(Vector3.up, bot.Aim) * bot.Side;
                }
                return true;
            }
            if (now - bot.ReleasedAt < 1.2f) { bot.Going = false; dir = p.z < R.RestZ0(rail + 1) ? Vector3.forward : Vector3.zero; return true; }
            if (bot.Going && now - bot.GoingAt < 1f)
            {
                double a = R.RobeAngle(rail, Mathf.Max(0, bot.Robe), clock + .08);
                bot.Grab = true;
                dir = Toward(p, new Vector3(F(R.RailPointX(rail, a)), 0f, F(R.RailPointZ(rail, a))));
                return true;
            }
            bot.Going = false;
            if (!bot.Feet) { bot.Grab = !float.IsNaN(bot.Ground) ? false : true; dir = Vector3.forward * .3f; return true; }
            if (Mathf.Abs(bot.Ground - low) > .6f && bot.Ground > low + 1f) { dir = Vector3.zero; return true; }   // up on a shelf: ride on
            // (12-13: with all of them on the side the robes come from fewer fell - 23 times of 107 crossings, 41 before -, but
            // two stood stuck at a rail for minutes and one was flung out of the hall; spread either side, as it was, one
            // fell 35 times running at the rail that turns the other way. Neither is the rails' measure: a bot's grab is.)
            var spot = new Vector3((bot.Index % 4 - 1.5f) * .9f, 0f, rz - F(R.RailRadius + R.RobeThick / 2) - .47f);
            if (Flat(spot - p).magnitude > .3f) { dir = Toward(p, spot) * Mathf.Clamp(Flat(spot - p).magnitude * 1.5f, .3f, 1f); return true; }
            Wait(bot, "robe " + (rail + 1));
            // Out of breath (a sprint over the ironing board) a pawn takes hold and lets go again: it gets its breath back first.
            if (bot.Mini != null && bot.Mini.Stamina01 < .7f) { bot.WaitKind = "breath"; return true; }
            for (int k = 0; k < R.RobeCount; k++)
            {
                if (R.RobeEmpty(rail, k, seed)) continue;
                double a = R.RobeAngle(rail, k, clock + .26);
                float x = F(R.RailPointX(rail, a)), z = F(R.RailPointZ(rail, a));
                if (z > rz - F(R.RailRadius) * .9f || Mathf.Abs(x - p.x) > .4f) continue;
                if (bots.Count(o => o != bot && o.Robe == k && o.Going && PawnClimbing(o) && o.Next < o.Route.Count && o.Route[o.Next].Kind == Step.Robe && o.Route[o.Next].Which == rail) >= 2) continue;
                bot.Robe = k;
                bot.Going = true;
                bot.GoingAt = now;
                bot.Grab = jump = true;
                dir = Vector3.forward;
                break;
            }
            return true;
        }

        // ⑤ The ironing board: from its south strip to its nose in four goes - over the south shuttle's lane, through the
        // oval's ground, over the north shuttle's lane - each begun when no iron will be on its line while it is on it (the
        // blind just go), with a jump at every wrinkle that stands.
        static bool Board(Bot bot, Vector3 p, double clock, ref Vector3 dir, ref bool jump)
        {
            float y = F(R.BoardY);
            if (bot.Feet && p.z > F(R.NoseZ0) + 1.2f && Mathf.Abs(bot.Ground - y) < .3f) return false;
            double lane0 = R.IronShuttleZ[0], lane2 = R.IronShuttleZ[2], half = R.IronWide / 2, oval0 = R.IronOvalZ - R.IronOvalDeep - half, oval1 = R.IronOvalZ + R.IronOvalDeep + half;
            double[] stop = { R.RidgeZ(0) - R.RidgeThick / 2 - .45, (lane0 + half + oval0) / 2, (oval1 + R.RidgeZ(4) - R.RidgeThick / 2) / 2, lane2 + half + 1.1, R.NoseZ0 + 1.6 };
            float x = Mathf.Clamp((bot.Index % 6 - 2.5f) * 2.2f, -6f, 6f);
            // Where it is: the last stop it has reached.
            int stage = 0;
            for (int i = 0; i < stop.Length; i++)
                if (p.z > stop[i] - .4) stage = i;
            if (stage >= stop.Length - 1) { dir = Toward(p, new Vector3(Mathf.Clamp(p.x, -3f, 3f), 0f, F(R.NoseZ0) + 2.4f)); return true; }
            if (!bot.Feet) { dir = bot.Going ? Vector3.forward : Vector3.zero; return true; }
            // Off the first rail's tongue onto the board through the gap in its south rail.
            if (p.z < F(R.BoardZ0) + .7f) { bot.Going = false; dir = Toward(p, new Vector3(Mathf.Clamp(p.x, -2f, 2f), 0f, F(R.BoardZ0) + 1.3f)); return true; }
            float here = F(stop[stage]), there = F(stop[stage + 1]);
            if (bot.Going && bot.Stage == stage)
            {
                // On its way to the next stop: straight on, hopping the wrinkles.
                dir = Toward(p, new Vector3(x, 0f, there + .3f));
                for (int row = 0; row < R.RidgeRows; row++)
                {
                    float gap = F(R.RidgeZ(row) - R.RidgeThick / 2) - p.z;
                    int col = Mathf.Clamp(Mathf.FloorToInt((p.x + F(R.BoardHalf)) / F(R.RidgeCell)), 0, R.RidgeCols - 1);
                    if (gap > .15f && gap < .75f && R.RidgeFlat(row, col, clock + .15) < .6) jump = true;
                }
                return true;
            }
            bot.Going = false;
            // To its stop, on its own line.
            var stand = new Vector3(x, 0f, here);
            if (Flat(stand - p).magnitude > .35f) { dir = Toward(p, stand) * Mathf.Clamp(Flat(stand - p).magnitude * 1.5f, .4f, 1f); return true; }
            // The next go: no iron on its line while it is on it, nor where it will stand.
            double pace = Pace(bot, Step.Board), time = (there - here) / pace + .5;
            bool clear = true;
            if (!bot.Blind)
                for (double tau = 0; tau <= time + .8 && clear; tau += .1)
                {
                    double z = here + (there - here) * Math.Min(1.0, tau / time);
                    clear = !R.IronNear(x, z, clock + tau, .65) && !R.IronNear(x, z + .5, clock + tau, .65);
                }
            if (!clear) { Wait(bot, "iron " + (stage + 1)); return true; }
            bot.Going = true;
            bot.Stage = stage;
            dir = Vector3.forward;
            return true;
        }

        // Pushing on (not waiting) and not getting anywhere for half a second: a jump.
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
            if ((speed > 22f || Mathf.Abs(p.x) > F(R.HalfAt(p.z)) + .2f || p.z < -2f || p.z > F(R.HallZ1) + 1f || p.y > F(R.ShellTop) + 2f) && now - bot.CheckTime > .5f)
            {
                bot.Flung++;
                Note(bot, "flung: " + N(speed) + " m/s", p, now);
                if (now - bot.FlungAt > 2f) { Recall(bot, now); bot.AfterAt = now + .6f; bot.AfterLines = 0; }
                bot.FlungAt = now;
                bot.CheckTime = now;
            }
            if (bot.Waiting || PawnClimbing(bot)) { bot.CheckAt = p; bot.CheckTime = now; return; }
            if (now - bot.CheckTime < 6f) return;
            if ((p - bot.CheckAt).magnitude < .5f)
            {
                if (bot.Stuck++ < 3) Note(bot, "stuck 6 s", p, now);
            }
            bot.CheckAt = p;
            bot.CheckTime = now;
        }

        // The last second of every bot, frame by frame: where its hips were and how fast, whether it climbed or stood, and the
        // deepest any of its bodies lay in something not of itself (a robe, a floor) - written out for whoever is flung
        // (flings.txt), as the bots that were thrown off rail 1's tongue were (R1062).
        static readonly Collider[] nearby = new Collider[24];

        // On each of a bot's bodies: the hardest push it took from anything since the last look (a contact's impulse), and
        // from what.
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
                Owner.ImpulseBy = name + " by " + c.collider.name + (c.rigidbody != null && c.rigidbody.isKinematic ? " (moving)" : "");
            }
        }

        static void Remember(Bot bot, Vector3 p, float now, float speed)
        {
            if (bot.Parts == null)
            {
                bot.Parts = bot.Body.GetComponentsInChildren<Collider>();
                bot.Bodies = bot.Body.GetComponentsInChildren<Rigidbody>();
                foreach (var body in bot.Bodies) body.gameObject.AddComponent<Ear>().Owner = bot;
            }
            if (now - bot.RememberedAt < .02f) return;
            bot.RememberedAt = now;
            float fastest = 0f;
            string fast = "-";
            foreach (var body in bot.Bodies)
                if (body != null && !body.isKinematic && body.linearVelocity.magnitude > fastest) { fastest = body.linearVelocity.magnitude; fast = body.name; }
            string held = "";
            for (int hand = 0; hand < 2; hand++)
            {
                var grip = bot.Mini?.Held(hand);
                if (grip != null) held += (hand == 0 ? " L holds " : " R holds ") + grip.name;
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
                    deepest = part.name + " in " + other.name + (other.attachedRigidbody != null && other.attachedRigidbody.isKinematic ? " (moving)" : "");
                }
            }
            bot.Memory.Enqueue(string.Join(" | ", (now - bot.Started).ToString("0.00", CultureInfo.InvariantCulture), V(p), N(speed) + " m/s", "fastest " + fast + " " + N(fastest),
                                           (PawnClimbing(bot) ? "climbing" : bot.Feet ? "feet" : "air") + held + (bot.Hips.isKinematic ? " kinematic" : ""),
                                           bot.Impulse > .5f ? "impulse " + N(bot.Impulse) + " " + bot.ImpulseBy : "-",
                                           depth > .005f ? (depth * 100f).ToString("0", CultureInfo.InvariantCulture) + " cm " + deepest : "-"));
            bot.Impulse = 0f;
            bot.ImpulseBy = null;
            bot.AfterLines++;
            while (bot.Memory.Count > 100) bot.Memory.Dequeue();
        }

        // Where the fling took it, 0.6 s on: a hips speed of one frame that goes nowhere is the solver's, not a throw.
        static void After(Bot bot)
        {
            if (flings.Length > 400000) return;
            flings.Append("  ... and after:\n");
            foreach (string line in bot.Memory.Skip(Math.Max(0, bot.Memory.Count - bot.AfterLines))) flings.Append("  ").Append(line).Append('\n');
            flings.Append('\n');
        }

        static void Recall(Bot bot, float now)
        {
            if (flings.Length > 400000) return;
            flings.Append("run " + (run + 1) + " bot " + (bot.Index + 1) + " " + bot.Policy + " flung at " + N(now - bot.Started) + " s (t | hips | its speed | the fastest body | state, grips | the hardest contact since | the deepest overlap):\n");
            foreach (string line in bot.Memory) flings.Append("  ").Append(line).Append('\n');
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
                if (t.name.StartsWith("RW ", StringComparison.Ordinal)) kind = new string(t.name.Substring(3).Where(c => !char.IsDigit(c)).ToArray()).Trim();
            bot.Hits++;
            if (down > 0f) bot.Downs++;
            bot.LastHit = kind;
            bot.LastHitAt = Time.time;
            var p = Local(bot.Hips.position);
            hitRows.Append(string.Join(",", run + 1, bot.Index + 1, bot.Policy, N(Time.time - bot.Started), kind, N(down), N(push.magnitude), N(p.x), N(p.y), N(p.z), BeatName(R.BeatAt(p.x, p.y, p.z)))).Append('\n');
            string key = kind + (down > 0f ? " (down)" : "");
            hitsBy[key] = (hitsBy.TryGetValue(key, out int n) ? n : 0) + 1;
        }

        static void OnFall(ICharacterDriver driver, KillVolume volume)
        {
            var bot = Find(driver);
            if (bot == null || !bot.Running || bot.Done || bot.FallPending || root == null) return;
            float now = Time.time;
            int beat = bot.FootBeat;
            bot.Falls++;
            bot.FallsAt[beat] = (bot.FallsAt.TryGetValue(beat, out int n) ? n : 0) + 1;
            falls.Add(BeatName(beat) + " | " + (now - bot.LastHitAt < 4f ? "after a hit by " + bot.LastHit : "by itself") + " | " + bot.Policy);
            bot.FallPending = true;
            bot.RespawnQueued = false;
            bot.RespawnAt = now + volume.RespawnDelay;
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
            bot.FallPending = bot.RespawnQueued = false;
            bot.SettledAt = Time.time + .6f;
            bot.Gallery = 0;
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

        // RagdollPawn lives in RagdollLab, which this assembly does not reference: whether it climbs, by reflection.
        static Type pawnType;
        static PropertyInfo climbingInfo;

        static void FindClimbReader()
        {
            pawnType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ChessFight.RagdollLab.RagdollPawn")).FirstOrDefault(t => t != null);
            climbingInfo = pawnType != null ? pawnType.GetProperty("Climbing") : null;
            if (climbingInfo == null) throw new InvalidOperationException("RagdollPawn.Climbing not found");
        }

        static bool PawnClimbing(Bot bot) => bot.Pawn != null && (bool)climbingInfo.GetValue(bot.Pawn);

        // How high the ground under the hips is (section frame), NaN: none within 3 m.
        static float GroundY(Vector3 hips)
        {
            int n = Physics.RaycastNonAlloc(hips + Vector3.up * .1f, Vector3.down, under, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, y = float.NaN;
            for (int i = 0; i < n; i++)
            {
                if (under[i].distance >= best || under[i].collider.GetComponentInParent<ICharacterDriver>() != null) continue;
                best = under[i].distance;
                y = Local(under[i].point).y;
            }
            return y;
        }

        static bool OnFeet(Bot bot)
        {
            if (Mathf.Abs(bot.Hips.linearVelocity.y) > 2.5f || (bot.Mini != null && bot.Mini.Down)) return false;
            int n = Physics.RaycastNonAlloc(bot.Hips.position + Vector3.up * .1f, Vector3.down, under, 1f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (under[i].collider.GetComponentInParent<ICharacterDriver>() == null) best = Mathf.Min(best, under[i].distance - .1f);
            return best < .5f && !(Vector3.Angle(bot.Hips.transform.up, Vector3.up) > 60f && best < .31f);
        }

        static float F(double v) => (float)v;
        static Vector3 Local(Vector3 world) => root.InverseTransformPoint(world);
        static Vector3 World(Vector3 local) => root.TransformPoint(local);
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static string N(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "(" + N(v.x) + " " + N(v.y) + " " + N(v.z) + ")";
        static string BeatName(int beat) => beat >= 0 && beat < R.BeatLabel.Length ? R.BeatLabel[beat] : "(none)";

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
                    Run = run, Index = bot.Index, Lane = bot.Lane, Policy = bot.Policy, Finished = bot.Done, Seconds = (bot.Done ? bot.FinishedAt : now) - bot.Started, Falls = bot.Falls,
                    Hits = bot.Hits, Downs = bot.Downs, Stuck = bot.Stuck, Flung = bot.Flung, Rides = bot.Rides, Spilled = bot.Spilled, BeatTime = new Dictionary<int, float>(bot.BeatTime),
                    FallsAt = new Dictionary<int, int>(bot.FallsAt), WaitBy = new Dictionary<string, float>(bot.WaitBy),
                });
                if (!bot.Done) Note(bot, "never finished", Local(bot.Hips.position), now);
            }
            Log("Run " + (run + 1) + ": " + bots.Count(b => b.Done) + " of " + bots.Count + " through, " +
                string.Join(" ", bots.Where(b => b.Done).OrderBy(b => b.FinishedAt).Select(b => (b.Index + 1) + (b.Lane == 0 ? "W" : "E") + N(b.FinishedAt - b.Started))));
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
            Log("  " + what.PadRight(16) + " through " + done.Count + "/" + set.Count + (done.Count > 0 ? ", median " + N(Median(done)) + " s (" + N(done.Min()) + "-" + N(done.Max()) + ")" : "") +
                ", falls " + N(set.Average(c => (float)c.Falls)) + ", hits " + N(set.Average(c => (float)c.Hits)) + ", downs " + N(set.Average(c => (float)c.Downs)) + ", robe rides " +
                N(set.Average(c => (float)c.Rides)) + ", wrong wardrobes " + N(set.Average(c => (float)c.Spilled)) + ", stuck " + set.Sum(c => c.Stuck) + ", flung " + set.Sum(c => c.Flung));
        }

        static void Finish()
        {
            Log("");
            Log("RESULTS: " + runs + " run(s) x " + botCount + " bots, seed " + seed + ", lanes " + laneArg);
            Row("all", crossings);
            foreach (int lane in new[] { 0, 1 }) Row(lane == 0 ? "west lane" : "east lane", crossings.Where(c => c.Lane == lane).ToList());
            foreach (Policy policy in Enum.GetValues(typeof(Policy))) Row(policy.ToString(), crossings.Where(c => c.Policy == policy).ToList());
            Log("Beats (those who were there: median seconds in it, falls and waits in all):");
            for (int b = 0; b < R.BeatLabel.Length; b++)
            {
                int beat = b;
                var there = crossings.Where(c => c.BeatTime.ContainsKey(beat)).ToList();
                if (there.Count == 0) continue;
                Log("  " + BeatName(beat) + ": " + there.Count + " there, median " + N(Median(there.Select(c => c.BeatTime[beat]).ToList())) + " s (" + N(there.Min(c => c.BeatTime[beat])) + "-" +
                    N(there.Max(c => c.BeatTime[beat])) + "), by temper " + string.Join(" / ", Enum.GetValues(typeof(Policy)).Cast<Policy>().Select(q => N(Median(there.Where(c => c.Policy == q).Select(c => c.BeatTime[beat]).ToList())))) +
                    ", falls " + there.Sum(c => c.FallsAt.TryGetValue(beat, out int n) ? n : 0));
            }
            Log("Waits (mean seconds of those who waited there): " + string.Join(", ", crossings.SelectMany(c => c.WaitBy).GroupBy(w => w.Key).OrderBy(g => g.Key).Select(g => g.Key + " " + N(g.Average(w => w.Value)) + " (" + g.Count() + ")")));
            Log("The scent: " + hides + " times a bot went round its robe's edge to hide from a puff; hit by one " + hitsBy.Where(h => h.Key.StartsWith("perfume", StringComparison.Ordinal)).Sum(h => h.Value) + " times");
            Log("Falls: " + falls.Count);
            foreach (var g in falls.GroupBy(f => f).OrderByDescending(g => g.Count())) Log("  " + g.Count() + " x " + g.Key);
            Log("Hits: " + string.Join(", ", hitsBy.OrderByDescending(h => h.Value).Select(h => h.Key + " " + h.Value)));
            Log("The big trunk: " + trunk.Slams + " slams, " + trunk.Shoves + " shoves, " + trunk.Moved + " put somewhere else; the wardrobes opened " + doors.Opened + " times, spilled " + doors.Spills);
            Log("Anomalies: " + anomalies.Count);
            foreach (string a in anomalies) Log("  " + a);
            foreach (string e in errors.Select(e => e.Split('\n')[0]).Distinct()) Log("ERROR logged in Play: " + e);
            var rows = new StringBuilder("run,bot,policy,lane,finished,seconds,falls,hits,downs,stuck,flung,rides,spilled\n");
            var beats = new StringBuilder("run,bot,policy,lane,beat,seconds,falls\n");
            foreach (var c in crossings)
            {
                rows.Append(string.Join(",", c.Run + 1, c.Index + 1, c.Policy, c.Lane == 0 ? "W" : "E", c.Finished ? 1 : 0, N(c.Seconds), c.Falls, c.Hits, c.Downs, c.Stuck, c.Flung, c.Rides, c.Spilled)).Append('\n');
                foreach (var b in c.BeatTime) beats.Append(string.Join(",", c.Run + 1, c.Index + 1, c.Policy, c.Lane == 0 ? "W" : "E", BeatName(b.Key), N(b.Value), c.FallsAt.TryGetValue(b.Key, out int n) ? n : 0)).Append('\n');
            }
            File.WriteAllText(Path.Combine(Folder, CrossingsFile), rows.ToString());
            File.WriteAllText(Path.Combine(Folder, BeatsFile), beats.ToString());
            File.WriteAllText(Path.Combine(Folder, TraceFile), trace.ToString());
            File.WriteAllText(Path.Combine(Folder, HitsFile), hitRows.ToString());
            File.WriteAllText(Path.Combine(Folder, JumpsFile), jumpRows.ToString());
            File.WriteAllText(Path.Combine(Folder, "flings.txt"), flings.Length > 0 ? flings.ToString() : "nobody was flung\n");
            Log("Bot test result: " + (errors.Count == 0 ? "DONE" : "DONE with " + errors.Count + " errors in Play") + " (bot proxies)");
            CourseSkills.PawnRush = false;
            StopPlay(errors.Count == 0 ? 0 : 1);
        }

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            Debug.Log("[WardrobeBots] " + value);
        }

        static void StopPlay(int code)
        {
            stopping = true;
            Application.logMessageReceived -= OnLog;
            YardKit.HitGiven -= OnHit;
            KillVolume.Entered -= OnFall;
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
