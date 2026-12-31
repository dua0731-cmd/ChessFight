using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // AI bot test, path B, stage 0: Pawn Rush matches with bots only, offline, one after another (no Steam, no lobby).
    //
    // What a match host does in SteamPawnRushLink, done here for bots: the round built from a seed (BuildForMatch),
    // twelve pawns on the start spots, the crown finish counting all of them, the checkpoints each one reaches, the
    // respawn after a kill volume, a long fall, the water, the other team's zone, a fall below the world or a flung body.
    // On top: the stage 0 stand-in for the mini-games (a team's game is done MiniGameSeconds after its first pawn
    // arrives: the bots cannot play them yet), the safety net (no progress for StuckSeconds: "stuck", for
    // RescueSeconds: moved to the next checkpoint, "rescue"), a time limit, and a JSONL log a match. When a team wins
    // (or time runs out) the scene is loaded again with the next seed; after the last match the program ends.
    [DefaultExecutionOrder(-100)]
    public sealed partial class PawnRushBotRunner : MonoBehaviour
    {
        public const string SceneName = "PawnRush_Round";
        const float StartLead = 3f;          // the race starts this long after the round is built
        const float FallLimit = -40f;        // as SteamPawnRushLink
        const float Lookahead = 3.5f;        // metres along the route the bots steer at
        const float ChooseDelay = 1.5f;      // a bot picks its promotion card this long after the cards come up
        const float PlaceEvery = .25f;       // how often a standing bot's section and beat are noted (where a fall began)

        sealed class Bot
        {
            public int Index, Team, Slot;
            public string Name;
            public RagdollPawn Pawn;
            public RagdollDriver Driver;
            public RouteBot Brain;
            public SmartBot Smart;            // -botBrain smart (the default): the water garden pilot's brain
            public int Checkpoint = int.MinValue;
            public Vector3 RespawnAt;
            public Quaternion RespawnRotation;
            public float RespawnTime = -1f;
            public int Section = -1, MaxSection = -1;
            public bool InCorridor, Waiting;
            public float Along, RouteLength;
            public double Best = double.NegativeInfinity;
            public float ProgressAt, NetAt = -1f;   // NetAt: the safety net's last look at it
            public bool StuckLogged;
            public int Falls, Downs, Stucks, Rescues, Respawns;
            // Falls since its last new best: a bot that keeps falling at one spot makes no progress either (a fall loop).
            public int FallsSinceBest;
            public float QueueHeld;   // s the safety net's clock has stood still for a boat queue since the last best
            // The net's best moved down to where the bot is (SafetyNet): times this section, the section, since when low.
            public int Rebases, RebaseSection = -1;
            public float LowSince = -1f;
            public readonly Dictionary<string, int> FallsBy = new Dictionary<string, int>();
            public PawnState LastState = PawnState.Active;
            public float ChoosingSince = -1f;
            public float FirstOn = -1f;
            public Vector3 Spread;
            public readonly Unstick Unstick = new Unstick();   // R1156 (PawnRushBotRunner.Unstick.cs)
            public readonly ChessFight.Network.BotFallNet FallNet = new ChessFight.Network.BotFallNet();   // R1199 (.FallNet.cs)
            public int FallNetAt = int.MinValue, Moved;   // the checkpoint its count is of; how often it was moved on
            public Vector3 FallNetSeen;                   // where it was a frame ago, for a device's own way back
            public float FallNetSeenAt = -1f;
            public int FallNetRespawns;
            public bool Loops;                            // round and round a device's own way back: the host is to put it back
            public float BackAt = -1f;   // since when it wants to go back the way it came, and the way it ran then (.Hand.cs)
            public Vector3 BackFrom;
            public KnightRun Knight;   // 왕궁 세탁장's knight road after the team's game (PawnRushBotRunner.Knight.cs)
            public VaultCoinRun Coins;   // 왕실 금고실's coin field of stacks, pistons, gems and guards (PawnRushBotRunner.VaultCoins.cs)
            public VaultBridgeRun Bridge;   // 왕실 금고실's bridge of turning coins and dial hammers (PawnRushBotRunner.VaultBridge.cs)
            public VaultClimbRun Climb;   // 왕실 금고실's climb face (PawnRushBotRunner.VaultClimb.cs)
            public VaultScaleRun Scale;   // 왕실 금고실's great scales (PawnRushBotRunner.VaultScales.cs)
            public RoomTurn Room;                 // a team's room, the throne, the eagle (PawnRushBotRunner.Brawl.cs)
            public bool Brawls;                   // it is among the others there: its skills are for them, busy or not (.Skills.cs)
            public MissionStation DepartedFrom;   // -botDepart: the station it last left (PawnRushBotRunner.Depart.cs)
            public bool PartialRoute;             // -botWayPartial: at or over its section's way's break, by the route's rules
            // The last place the bot stood on the course (every PlaceEvery s while not ragdolled): a fall into a kill
            // volume far below is put down to the section and beat it fell from, not to the empty space it died in.
            public string PlaceSection, PlaceBeat;
            public Vector3 PlaceAt;
            public float NextPlace;
            // -botSeat / -botRecord (PawnRushBotRunner.Seat.cs): a person plays it; the input it was given this frame; its
            // presses since the last record sample (jump, shove, skill, ability, ability2, ability3, emote) and in the match.
            public bool IsSeat;
            public PawnInput LastInput;
            public readonly int[] Presses = new int[7];
            public readonly int[] PressTotals = new int[7];
            // -botEyes (EYES_SPEC.md): the route the bot follows this frame (Navigate), its metres along it, the route's
            // section; Own holds a two-point way to a target off every route (the crown's middle, a last exit)
            public List<Vector3> EyesRoute;
            public float EyesAlong;
            public int EyesSection = -1;
            public readonly List<Vector3> EyesOwn = new List<Vector3>(2);
        }

        readonly List<Bot> bots = new List<Bot>();

        // The learned body (RL_DRUMS_SPEC.md): set by ChessFight.BotPlay.RL under -botRL only; null = today's play.
        public static IRlBody RlBody;
        readonly Dictionary<ICharacterDriver, Bot> byDriver = new Dictionary<ICharacterDriver, Bot>();
        readonly Dictionary<long, List<Vector3>> routes = new Dictionary<long, List<Vector3>>();
        readonly Dictionary<MissionStation, float> arrivals = new Dictionary<MissionStation, float>();
        readonly HashSet<MiniGameBase> finishedGames = new HashSet<MiniGameBase>();
        readonly Dictionary<string, int> errorCounts = new Dictionary<string, int>();
        // Errors raised while no match log is open (the scene loading, the round being built): written after match_start.
        readonly List<(string Type, string Msg, string Stack)> pendingErrors = new List<(string, string, string)>();
        readonly List<string> sectionNames = new List<string>();
        // The smart bots' obstacle memories, kept from match to match in a run by bot name (and on disk: -botMemory).
        readonly Dictionary<string, BotMemory> memories = new Dictionary<string, BotMemory>();
        BotPeople people;                    // -botPeople: the numbers, read once a run
        BotGait gait;                        // -botGait: the numbers, read once a run
        bool reliefGiven;                    // -botPilotRelief: given this match
        BotWorld world;
        BotOverlay overlay;
        int seedSkips;                       // -botPilot garden: rounds passed over (no garden first)
        int pilotIdx = -1;                   // -botPilot <section key>: the section piloted this match, else -1
        static readonly bool PilotReady = System.Array.IndexOf(BotPlayConfig.Args, "-botPilotReady") >= 0;
        readonly Checkpoint[] pilotCheckpoints = new Checkpoint[2];   // each team's start checkpoint there (null: the route's start)

        BotPlayConfig config;
        BotPlayLog log;
        PawnRushRound round;
        CrownFinish finish;
        RagdollPawn prefab;
        Material white, black;
        static readonly bool FixedOrder = System.Array.IndexOf(BotPlayConfig.Args, "-botFixedOrder") >= 0;
        int matchIndex, seed, fixedSteps, errorsThisMatch, headlessSkips, samples;
        bool settingUp, racing, ending, eyesMade;
        float raceAt, nextSample, nextSweep, nextMove;
        double wallStart;
        readonly Stopwatch wall = new Stopwatch();
        System.Random random;

        float RaceClock => racing ? Time.time - raceAt : 0f;

        // -nographics: no graphics device. What renders on its own there crashes the program (the ballroom mirror's
        // cube map, 12-04), so it is taken out (HeadlessSweep).
        static bool Headless => SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

        // ------------------------------------------------------------------ boot

        // A fit file's name without its folder (a folder can hold the PC's user name; records go to JY from teammates).
        static string FileOnly(string source)
        {
            if (string.IsNullOrEmpty(source) || source == "built-in") return source;
            const string missing = "missing:";
            bool gone = source.StartsWith(missing, System.StringComparison.Ordinal);
            string path = gone ? source.Substring(missing.Length) : source;
            return (gone ? missing : "") + System.IO.Path.GetFileName(path);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            // R1124: the brains a real match's host gives its bots (MatchBotBrains; HostedBots.cs) - in every game, from here
            // (this class's start-up hook is the one every build lists).
            HostedBots.Register();
            var config = BotPlayConfig.Current;
            // (sw2 12-19: a [RuntimeInitializeOnLoadMethod] added after the build is never called - the player lists them
            // when it is built, and the PC swaps only the bot DLL - so Sword Fight's runner starts from here)
            if (config.Mode == "sword") { SwordBotRunner.Boot(); return; }
            if (!config.Active) return;
            // The match scene's offline playtest pawn (the keyboard's) stays out, as in a networked match.
            PlaytestSpawner.NetworkDriven = true;
            Application.runInBackground = true;
            // (real time, a person's seat or a window to watch: the game's own v-sync and frame limit, as in a real match)
            if (!config.Realtime)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            else if (config.Fps > 0) Application.targetFrameRate = config.Fps;
            // Fixed game time a frame however long the frame takes: the run goes as fast as this PC can simulate.
            Time.captureDeltaTime = config.Realtime ? 0f : 1f / config.FrameRate;
            Mute(config);
            var go = new GameObject("BotPlay Runner");
            DontDestroyOnLoad(go);
            go.AddComponent<PawnRushBotRunner>().config = config;
            Debug.Log("[BotPlay] " + config);
            // (a player built without the sound system logs an error when its sample rate is asked for)
            string note = BuildNote();
            string output = note.Contains("audio=off") ? "none (built without the sound system)" : AudioSettings.outputSampleRate + " Hz";
            Debug.Log($"[BotPlay] build: {(note.Length > 0 ? note : "no note")}; sound output {output}");
        }

        // What BotPlayBatch.BuildPlayer wrote into this player's data folder, e.g. "audio=off product=ChessFighterBots
        // built=2026-12-12T00:40 main=5265500f" (empty in the Editor and in a player built before 2026-12-12).
        public const string BuildNoteFile = "botplay_build.txt";
        static string buildNote;

        static string BuildNote()
        {
            if (buildNote != null) return buildNote;
            try
            {
                string file = Path.Combine(Application.dataPath, BuildNoteFile);
                buildNote = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
            }
            catch (Exception) { buildNote = ""; }
            return buildNote;
        }

        void Awake()
        {
            // (R1124, hosted: the host's game errors and scene loads are not this runner's - PawnRushBotRunner.Host.cs)
            if (!hosted)
            {
                Application.logMessageReceived += OnLog;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
            Checkpoint.Reached += OnCheckpoint;
            KillVolume.Entered += OnKill;
            FallDistanceRespawn.Fell += OnFell;
            WaterZone.Entered += OnWater;
            TeamZone.Intruded += OnIntruded;
            StationPromotion.Promoted += OnPromoted;
            RagdollPawn.SkillHitTaken += OnSkillHit;
            RagdollPawn.SkillFx += OnSkillFx;
        }

        void Start()
        {
            if (hosted) return;   // (R1124: set up by Host, in the match scene the link loaded)
            if (config == null) config = BotPlayConfig.Current;
            AfterGameSettings();
            seed = config.Seed;
            Directory.CreateDirectory(config.Out);
            // The scene this program started in: the match scene's objects have had their Awake, not their Start.
            var active = SceneManager.GetActiveScene();
            if (active.name == SceneName && round == null) SetUpMatch();
            else if (active.name != SceneName) SceneManager.LoadScene(SceneName);
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Checkpoint.Reached -= OnCheckpoint;
            KillVolume.Entered -= OnKill;
            FallDistanceRespawn.Fell -= OnFell;
            WaterZone.Entered -= OnWater;
            TeamZone.Intruded -= OnIntruded;
            StationPromotion.Promoted -= OnPromoted;
            RagdollPawn.SkillHitTaken -= OnSkillHit;
            RagdollPawn.SkillFx -= OnSkillFx;
            seatPlayer?.Dispose();
            if (settingsHooked) GameSettings.Changed -= OnSettingsChanged;
            log?.Dispose();
            log = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            AfterGameSettings();
            if (scene.name == SceneName) SetUpMatch();
        }

        // No sound unless -botSound: several players at once are loud, and a run in the background has to be silent
        // from its first frame. Three layers:
        //  1. the bots' player is built without Unity's sound system (BotPlayBatch.BuildPlayer, unless -botBuildAudio):
        //     there nothing below matters, it cannot make a sound;
        //  2. the game's own volume writers are taken away (AfterGameSettings): its screen overlay, which writes the saved
        //     volume back on a window focus change and on a settings change (ScreenOverlay.Apply), is destroyed, and a
        //     settings change (GameSettings.Saved writes the volume too) is followed by the mute at once;
        //  3. AudioListener.volume is set to 0 at boot, on every scene load and before and after every frame's updates.
        // In a built player GameSettings.Load runs after this class's Boot (RuntimeInitializeOnLoads.json lists Boot
        // first) and writes the saved volume again: the match scene holds no sound source and the round is built after
        // the scene-load mute below, so nothing can sound in between. With layers 2 and 3 the sources still play
        // (silently), so nothing that waits for a sound behaves differently.
        static void Mute(BotPlayConfig config)
        {
            if (config != null && !config.Sound && AudioListener.volume != 0f) AudioListener.volume = 0f;
        }

        bool settingsHooked;

        // Once the game's settings are loaded (GameSettings.Load: after Boot, before the first scene): what they set
        // that a bot run sets its own way. A saved frame limit, v-sync or quality preset would cap a fast run.
        void AfterGameSettings()
        {
            if (config != null && !config.Realtime)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            else if (config != null && config.Fps > 0) Application.targetFrameRate = config.Fps;
            Mute(config);
            if (config == null || config.Sound) return;
            var overlay = FindFirstObjectByType<ScreenOverlay>();
            if (overlay != null) Destroy(overlay.gameObject);
            if (!settingsHooked)
            {
                settingsHooked = true;
                GameSettings.Changed += OnSettingsChanged;
            }
        }

        void OnSettingsChanged() => Mute(config);

        void LateUpdate()
        {
            if (!hosted) Mute(config);   // (R1124: a host's game keeps its sound)
        }

        // ------------------------------------------------------------------ a match

        void SetUpMatch()
        {
            if (settingUp) return;
            settingUp = true;
            try { SetUpMatchInner(); }
            finally { settingUp = false; }
        }

        void SetUpMatchInner()
        {
            bots.Clear();
            byDriver.Clear();
            routes.Clear();
            arrivals.Clear();
            finishedGames.Clear();
            sectionNames.Clear();
            // errorCounts, errorsThisMatch and pendingErrors are reset when a match ends: the scene load before this
            // set-up and the round build below belong to this match.
            headlessSkips = 0;
            samples = 0;
            nextSweep = 0f;
            racing = ending = eyesMade = false;
            fixedSteps = 0;
            seed = config.Seed + matchIndex + seedSkips;
            random = new System.Random(seed);

            round = FindFirstObjectByType<PawnRushRound>();
            if (round == null) { Fail("no PawnRushRound in " + SceneName); return; }
            // The scene's offline extras: the section test's keys and its CSV.
            foreach (var extra in FindObjectsByType<SectionPlaytest>(FindObjectsInactive.Include, FindObjectsSortMode.None)) extra.enabled = false;
            var spawner = FindFirstObjectByType<PlaytestSpawner>(FindObjectsInactive.Include);
            prefab = spawner != null && spawner.CharacterPrefab != null ? spawner.CharacterPrefab.GetComponent<RagdollPawn>() : null;
            if (prefab == null) { Fail("no ragdoll prefab on the scene's PlaytestSpawner"); return; }

            // As the match host does (SteamPawnRushLink.Attach): the size first, then the round from the seed.
            round.SetTeamSize(config.TeamSize);
            PinPilotSection();
            round.BuildForMatch(seed, ObstacleClock.Now + StartLead);
            HeadlessSweep();
            world = new BotWorld { Garden = GardenModel.Find(round), Pilot = config.GardenPilot };
            if (config.People.Length > 0) world.People = people ?? (people = BotPeople.Load(config.People, config.PeopleFile));
            if (config.Gait) world.Gait = gait ?? (gait = BotGait.Load(config.GaitFile));
            reliefGiven = false;
            if (config.GardenPilot && (world.Garden == null || world.Garden.Index != 0))
            {
                // The pilot is the water garden: a round that does not start with it is passed over.
                if (++seedSkips > 400) { Fail("no round starting with the royal water garden in 400 seeds"); return; }
                Debug.Log($"[BotPlay] seed {seed}: no water garden first, next seed");
                round = null;
                bots.Clear();
                pendingErrors.Clear();
                SceneManager.LoadScene(SceneName);
                return;
            }
            pilotIdx = config.SectionPilot ? PilotSection() : -1;
            pilotCheckpoints[0] = pilotCheckpoints[1] = null;
            if (config.SectionPilot && pilotIdx < 0)
            {
                // -botPilot <section key>: a round without that section is passed over.
                if (++seedSkips > 400) { Fail("no round with a section matching -botPilot " + config.Pilot + " in 400 seeds"); return; }
                Debug.Log($"[BotPlay] seed {seed}: no section matching '{config.Pilot}', next seed");
                round = null;
                bots.Clear();
                pendingErrors.Clear();
                SceneManager.LoadScene(SceneName);
                return;
            }
            finish = round.Finish;
            // (a section pilot decides no winner: the crown's On still counts for first_on, EYES_SPEC.md)
            if (finish != null) finish.Authority = !config.SectionPilot || ThroneRace && !ThroneOpen;
            foreach (var s in round.Sections) sectionNames.Add(s != null ? s.DisplayName : "?");

            string file = Path.Combine(config.Out, $"pr_{seed}_{DateTime.Now:yyyyMMdd_HHmmss}.jsonl");
            log?.Dispose();
            log = new BotPlayLog(file);
            log.Line("match_start", 0f).I("match", matchIndex).I("seed", seed).I("team_size", config.TeamSize)
               .S("tag", config.Tag).S("version", Application.version).S("unity", Application.unityVersion)
               .B("batch", Application.isBatchMode).B("headless", Headless).B("realtime", config.Realtime).I("frame", config.FrameRate)
               .F("minigame_s", config.MiniGameSeconds).Strings("sections", sectionNames)
               .Strings("skipped", round.Skipped)
               // (which game this is: the player's build note, and main's start-up switches - all off is plain Pawn Rush)
               .S("build", BuildNote()).B("fun_test", PawnRushFunTest.On).S("pawn_step", PawnStepFeel.Current.ToString())
               .I("cooldowns", PawnRushSkillTiming.Selected).End();
            if (PawnRushFunTest.On || !PawnStepFeel.Plain)
                Debug.LogWarning("[BotPlay] the fun test or a pawn step feel is on (-funTest, -pawnStep): this run is not plain Pawn Rush");
            foreach (var e in pendingErrors)
                log.Line("error", 0f).S("type", e.Type).S("msg", e.Msg).S("stack", e.Stack).S("when", "setup").End();
            pendingErrors.Clear();
            world.Log = log;
            log.Line("brain_info", 0f).S("brain", config.Smart ? "smart" : "route").S("pilot", config.Pilot)
               .S("personas", config.Personas).B("memory_on_disk", !string.IsNullOrEmpty(config.Memory))
               .I("garden_idx", world.Garden != null ? world.Garden.Index : -1)
               .Strings("garden_problems", world.Garden != null ? world.Garden.Problems : new List<string> { "no garden" })
               .S("boat_lanes", world.Garden != null ? world.Garden.LanesText() : "-")
               .S("human", config.Human.ToString()).F("mv", config.Human.MoveLogHz, "0.##")
               .S("human_unknown", string.IsNullOrEmpty(config.Human.Unknown) ? null : config.Human.Unknown).End();
            if (world.People != null)
                log.Line("people_info", 0f).S("mode", config.People).S("file", FileOnly(world.People.Source)).S("numbers", world.People.Text())
                   .F("relief_at", config.PilotRelief, "0.#").B("fresh_memory", string.IsNullOrEmpty(config.Memory)).End();
            if (world.Gait != null) log.Line("gait_info", 0f).S("file", FileOnly(world.Gait.Source)).S("numbers", world.Gait.Text()).End();
            for (int i = 0; i < round.Sections.Count; i++)
            {
                var s = round.Sections[i];
                var path = s != null ? s.GetComponentInChildren<ProgressPath>(true) : null;
                var whiteRoute = Route(i, Teams.White);
                log.Line("section_info", 0f).I("idx", i).S("name", s != null ? s.DisplayName : "?")
                   .S("kind", s != null ? s.Kind.ToString() : "?").B("path", path != null && path.Count >= 2)
                   .F("route_m", ProgressPath.Length(whiteRoute), "0.#")
                   .V("route_end", whiteRoute.Count > 0 ? whiteRoute[whiteRoute.Count - 1] : Vector3.zero)
                   .B("minigame", s != null && s.GetComponent<MiniGameSection>() != null).End();
            }
            log.Line("finish_info", 0f).B("found", finish != null && finish.Found)
               .V("middle", finish != null ? finish.Middle : Vector3.zero).F("radius", finish != null ? finish.Radius : 0f).End();

            white = new Material(prefab.skin.sharedMaterial);
            var blackSet = Resources.Load<Material>("PieceModels/Black/Pawn");
            black = blackSet != null ? new Material(blackSet) : new Material(prefab.skin.sharedMaterial) { color = new Color(.15f, .18f, .24f) };
            for (int team = 0; team < 2; team++)
                for (int slot = 0; slot < config.TeamSize; slot++) Spawn(team, slot);
            if (pilotIdx >= 0) PilotInfo();

            if (config.Realtime)
            {
                var orbit = FindFirstObjectByType<OrbitCamera>();
                var watched = SeatBot() ?? (bots.Count > 0 ? bots[0] : null);
                if (orbit != null && watched != null) orbit.Follow(watched.Driver.FollowTarget, watched.Pawn.transform, watched.Pawn.transform.forward);
                if (config.HasSeat) BindSeat(orbit);
                // (with a person in a seat the overlay only comes with -botOverlay, and quiet: BotOverlay.SeatMode)
                if (!Headless && (config.HasSeat ? config.Overlay : config.Overlay || config.Smart))
                {
                    if (overlay == null) overlay = gameObject.AddComponent<BotOverlay>();
                    overlay.SeatMode = config.HasSeat;
                    var follow = new List<(SmartBot, RagdollDriver)>();
                    foreach (var b in bots) if (b.Smart != null) follow.Add((b.Smart, b.Driver));
                    overlay.Show(world, follow, $"seed {seed}");
                    overlay.Shots(config.Shots, config.ShotEvery);
                }
            }
            raceAt = Time.time + StartLead;
            nextSample = 0f;
            nextMove = 0f;
            wall.Restart();
            Debug.Log($"[BotPlay] match {matchIndex + 1}/{config.Matches}, seed {seed}: {string.Join(" / ", sectionNames)}");
        }

        void Spawn(int team, int slot)
        {
            SpawnSpot(team, slot, out var at, out var rotation);
            if (pilotIdx >= 0) PilotSpot(team, slot, ref at, ref rotation);
            var pawn = Instantiate(prefab, at + Vector3.up * .02f, rotation);
            string name = (team == Teams.White ? "W" : "B") + (slot + 1);
            pawn.name = "Bot " + name;
            pawn.DisplayName = name;
            pawn.Team = team;
            pawn.skin.sharedMaterial = team == Teams.White ? white : black;
            if (config.Realtime) MatchNameplate.Attach(pawn);
            var driver = pawn.GetComponent<RagdollDriver>();
            if (driver == null) driver = pawn.gameObject.AddComponent<RagdollDriver>();
            // (R1098, as SteamPawnRushLink.Spawn: the 8 m drop rule - without it the bench's bots fell from the clock tower's drums on
            // to the causeways under them and walked all the way back up, 12-25)
            if (pawn.GetComponentInChildren<FallDistanceRespawn>() == null) pawn.gameObject.AddComponent<FallDistanceRespawn>();
            driver.Teleport(at, rotation);
            var bot = new Bot
            {
                Index = bots.Count, Team = team, Slot = slot, Name = name, Pawn = pawn, Driver = driver,
                Brain = new RouteBot(seed * 31 + bots.Count), RespawnAt = at, RespawnRotation = rotation,
                Spread = new Vector3((slot % 3 - 1) * 1.6f, 0f, (slot / 3) * 1.6f),
            };
            if (config.IsSeat(team, slot))
            {
                // A person plays this seat (PawnRushBotRunner.Seat.cs): the bots' world gets a stand-in that mirrors it.
                bot.IsSeat = true;
                pawn.IsSelf = true;
                var persona = BotPersona.ForSlot(seed, team, slot, config.Personas);
                bot.Smart = SmartBot.ForSeat(world, name, team, slot, bots.Count, persona, seed * 31 + bots.Count);
                bot.Smart.H = config.Human;
                world.Bots.Add(bot.Smart);
                log.Line("seat_info", 0f).S("bot", name).I("team", team).B("human", true)
                   .S("input", Seat().Scripted ? "script:" + config.SeatScript : "keyboard_mouse").End();
            }
            else if (config.Smart)
            {
                var persona = BotPersona.ForSlot(seed, team, slot, config.Personas);
                BotPersona.WithMotion(ref persona, seed, team, slot, config.Human);
                if (!memories.TryGetValue(name, out var memory)) memories[name] = memory = BotMemory.Load(config.Memory, name);
                // (-botPeople without -botMemory: every match is a newcomer's evening, from fresh memories)
                if (config.People.Length > 0 && string.IsNullOrEmpty(config.Memory)) memories[name] = memory = new BotMemory(name);
                bot.Smart = new SmartBot(world, name, team, slot, bots.Count, persona, memory, seed * 31 + bots.Count);
                bot.Smart.H = config.Human;
                world.Bots.Add(bot.Smart);
                log.Line("bot_info", 0f).S("bot", name).I("team", team).S("skill", persona.Skill).S("style", persona.Style)
                   .F("reaction", persona.Reaction).F("timing", persona.TimingNoise).F("margin", persona.Margin)
                   .F("aggression", persona.Aggression).F("patience", persona.Patience).F("wary", persona.Wary, "0.##").F("dodge", persona.Dodge, "0.##").I("memory_matches", memory.Matches)
                   .I("memory_fails", memory.Fails).S("social", persona.Social).F("feud", persona.Feud, "0.##").F("revenge", persona.Revenge, "0.##")
                   .F("toy", persona.Toy, "0.##").F("camp", persona.Camp, "0.##").F("play", persona.Play, "0.##").F("grab_love", persona.GrabLove, "0.##")
                   .F("tilt", persona.Tilt, "0").F("budget", persona.Budget, "0.#").F("give_up", persona.ChaseGiveUp, "0.#")
                   .F("revenge_far", persona.RevengeFar, "0.##").F("skill_press", persona.SkillPress, "0.##").F("dash_every", persona.DashEvery, "0")
                   // Stage 2b (STAGE2B_SPEC.md 2.1): the motion numbers, the gang join chance, the skill jitter drawn, mrng's first draws
                   .F("gang_join", persona.GangJoin, "0.###").F("start_react", persona.StartReact, "0.###").F("late_start", persona.LateStart, "0.##")
                   .F("cam_rate", persona.CamRate, "0").F("tap_cool", persona.TapCool, "0.##").F("lane_habit", persona.LaneHabit, "0.###")
                   .F("drift_tau", persona.DriftTau, "0.##").F("route_look", persona.RouteLook, "0.##").I("round_bias", persona.RoundBias)
                   .F("queue_gap", persona.QueueGap, "0.###").F("first_look_bot", persona.FirstLookBot, "0.###").F("look_again", persona.LookAgain, "0.###").F("window_margin", persona.WindowMargin, "0.##").F("hop_mean", persona.HopMean, "0.##").F("sprint_use", persona.SprintUse, "0.##").I("sprint_habit", persona.SprintHabit)
                   .F("late_lean", persona.LateLean, "0.###").F("flick_pace", persona.FlickPace, "0.###").F("flick_at", persona.FlickAt, "0.#")
                   .F("pursuit_tau", persona.PursuitTau, "0.###").F("cam_noise", persona.CamNoise, "0.##").F("key_hold", persona.KeyHold, "0.###")
                   .F("strafe_use", persona.StrafeUse, "0.###").F("stop_slop", persona.StopSlop, "0.###").F("glance_rate", persona.GlanceRate, "0.##")
                   .S("jitter", persona.Jitter).F("m_lane0", bot.Smart.MotorLane0, "0.####").F("m_cam0", bot.Smart.MotorCam0, "0.####").End();
            }
            bots.Add(bot);
            byDriver[driver] = bot;
            // Every bot counts toward the majority here (in a real match the room's rule says: PawnRushRules.Finish).
            if (finish != null) finish.Register(driver, team, name, counts: true, self: bot.IsSeat, seat: SkillWire.Ref(team, slot));
        }

        void SpawnSpot(int team, int slot, out Vector3 at, out Quaternion rotation)
        {
            foreach (var point in FindObjectsByType<SpawnPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (point.Team != team || point.Index != slot % 6) continue;
                at = point.transform.position;
                rotation = point.transform.rotation;
                return;
            }
            var entry = round.Sections.Count > 0 ? round.Sections[0].EntryWorld : new Pose(round.transform.position, round.transform.rotation);
            at = entry.position + entry.rotation * new Vector3((team == Teams.White ? -1f : 1f) * (2f + slot % 3 * 2f), 0f, 4f + slot / 3 * 4f);
            rotation = entry.rotation;
        }

        // ------------------------------------------------------------------ the frame

        void FixedUpdate()
        {
            if (round != null && !ending) fixedSteps++;
            if (world != null && world.Eyes != null) world.Eyes.Stepped();
        }

        // Real time: how smoothly the game runs, every 5 s of the wall clock (frame_stats): frames a second, the worst frame,
        // frames over 33 and 50 ms, game seconds a wall second, and the way planner's milliseconds a wall second. JY's first
        // whole match (12-18) ran at about 13 - 20 frames a second and 0.7x in the carriage yard: this puts lag in numbers.
        float statsWall, statsGame0 = -1f, statsWorst;
        int statsFrames, statsOver33, statsOver50;
        double statsWay0, statsSoc0, statsTick0, statsPlan0, statsBuild0;
        readonly long[] statsParts0 = new long[WayMap.Spent.Length];

        // slow_frame: a frame of 150 ms or more - the way's and the social layer's share of it, and whether the GC ran (12-18,
        // rtd_7651 and rtd_4242: frames of 0.57 and 0.78 s in the carriage yard at 72 - 75 s with no way spike there).
        double frameWay0, frameSoc0, frameTick0, framePlan0, frameBuild0;
        int frameGc0 = -1;
        long botsTicks, eyesTicks, frameBots0, frameEyes0;   // (all the bots' work of the race's frames, the eyes' tick of it)

        void SlowFrame(float dt)
        {
            var way = world != null ? world.Way : null;
            double w = WayMs(), soc = SmartBot.SocialMs, tick = way != null ? way.TickMs : 0, plan = way != null ? way.PlanMs : 0,
                   build = way != null ? way.BuildMs : 0;
            int gc = System.GC.CollectionCount(0);
            if (frameGc0 >= 0 && dt >= .15f)
                log.Line("slow_frame", racing ? Time.time - raceAt : 0f).F("ms", dt * 1000f, "0").F("way_ms", (float)(w - frameWay0), "0")
                   .F("tick_ms", (float)(tick - frameTick0), "0").F("plan_ms", (float)(plan - framePlan0), "0").F("build_ms", (float)(build - frameBuild0), "0")
                   .F("soc_ms", (float)(soc - frameSoc0), "0").F("bots_ms", (float)((botsTicks - frameBots0) * 1000.0 / Stopwatch.Frequency), "0")
                   .F("eyes_ms", (float)((eyesTicks - frameEyes0) * 1000.0 / Stopwatch.Frequency), "0")
                   .I("gc", gc - frameGc0).F("heap_mb", System.GC.GetTotalMemory(false) / 1048576f, "0").End();
            frameWay0 = w; frameSoc0 = soc; frameTick0 = tick; framePlan0 = plan; frameBuild0 = build; frameGc0 = gc;
            frameBots0 = botsTicks; frameEyes0 = eyesTicks;
        }

        void FrameStats()
        {
            if (!config.Realtime || log == null) return;
            float dt = Time.unscaledDeltaTime;
            SlowFrame(dt);
            if (statsGame0 < 0f) { statsGame0 = Time.time; statsWay0 = WayMs(); statsSoc0 = SmartBot.SocialMs; WayParts0(); return; }
            statsWall += dt;
            statsFrames++;
            if (dt > statsWorst) statsWorst = dt;
            if (dt > .0334f) statsOver33++;
            if (dt > .05f) statsOver50++;
            if (statsWall < 5f) return;
            double way = WayMs();
            log.Line("frame_stats", racing ? Time.time - raceAt : 0f).I("frames", statsFrames).F("fps", statsFrames / statsWall, "0.#")
               .F("worst_ms", statsWorst * 1000f, "0").I("over33", statsOver33).I("over50", statsOver50)
               .F("speed", (Time.time - statsGame0) / statsWall, "0.##").F("way_ms_s", (float)((way - statsWay0) / statsWall), "0")
               .F("soc_ms_s", (float)((SmartBot.SocialMs - statsSoc0) / statsWall), "0.#").S("way_parts", WayParts(statsWall)).End();
            statsSoc0 = SmartBot.SocialMs;
            WayParts0();
            statsWall = 0f;
            statsFrames = statsOver33 = statsOver50 = 0;
            statsWorst = 0f;
            statsGame0 = Time.time;
            statsWay0 = way;
        }

        double WayMs() => world != null && world.Way != null ? world.Way.SpentMs : 0.0;

        // The way's milliseconds a wall second by part (frame_stats' way_parts): the maps' ticks and the plans, and inside
        // the ticks WayMap.Spent's parts of a millisecond a second or more (danger holds fill, fresh and loose).
        void WayParts0()
        {
            Array.Copy(WayMap.Spent, statsParts0, statsParts0.Length);
            statsTick0 = world != null && world.Way != null ? world.Way.TickMs : 0.0;
            statsPlan0 = world != null && world.Way != null ? world.Way.PlanMs : 0.0;
            statsBuild0 = world != null && world.Way != null ? world.Way.BuildMs : 0.0;
        }

        string WayParts(float wall)
        {
            if (world == null || world.Way == null || wall <= 0f) return "";
            var sb = new System.Text.StringBuilder();
            sb.Append("tick=").Append(((world.Way.TickMs - statsTick0) / wall).ToString("0"))
              .Append(" plan=").Append(((world.Way.PlanMs - statsPlan0) / wall).ToString("0"));
            double build = (world.Way.BuildMs - statsBuild0) / wall;
            if (build >= 1.0) sb.Append(" build=").Append(build.ToString("0"));
            for (int i = 0; i < statsParts0.Length; i++)
            {
                double ms = (WayMap.Spent[i] - statsParts0[i]) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / wall;
                if (ms >= 1.0) sb.Append(' ').Append(WayMap.SpentName(i)).Append('=').Append(ms.ToString("0"));
            }
            return sb.ToString();
        }

        void Update()
        {
            // R1124: on a real match's host, the bots' loop only (PawnRushBotRunner.Host.cs; keep its loop in step with the
            // one below).
            if (hosted) { HostedFrame(); return; }   // (HostedUpdate, timed in a bench)
            Mute(config);
            FrameStats();
            // The skills: the game's default loadout (PawnRushLoadout.GameDefault, as a random match plays it) on every PC.
            // Offline the course would start from the loadout this PC last saved in the skill tree (PlayerPrefs,
            // PawnRushCourseSkills.cs:354-362); a manager hook makes it take the match's instead. Set before the early
            // return below: a round that is passed over (-botPilot garden, no garden first) has a course for a frame too.
            var course = PawnRushCourseSkills.Current;
            if (course != null && course.LoadoutManager == null) course.LoadoutManager = () => true;
            if (round == null || bots.Count == 0 || ending) return;
            float now = Time.time;
            if (now >= nextSweep) { nextSweep = now + 1f; HeadlessSweep(); }
            if (!racing)
            {
                foreach (var b in bots) if (b.Pawn != null) b.Pawn.SetInput(default);
                // (-botWayEarly, real time: the eyes and the maps made in the last 0.4 s of the wait - the game would stop for
                // them there, 2.7 s, and not at the go; but some sections are set at the go and their maps came out wrong, rt5
                // 12-18, so it is off)
                if (!eyesMade && config.WayEarly && config.Eyes && config.Smart && world != null && now >= raceAt - .4f)
                {
                    MakeEyes();
                    eyesMade = true;
                }
                if (now < raceAt) return;
                racing = true;
                raceAt = now;
                RlBody?.MatchStart(world != null ? world.Garden : null, bots.Count);
                if (finish != null) finish.Restart();
                if (config.Eyes && config.Smart && world != null && !eyesMade) MakeEyes();
                foreach (var b in bots) b.ProgressAt = now;
                // The boat lanes are rolled when the round sets its sections: known by now, not at brain_info.
                var first = bots[0].Pawn;
                log.Line("race_start", 0f).S("boat_lanes", world != null && world.Garden != null ? world.Garden.LanesText() : "-")
                   .B("course_skills", course != null).I("slot0", first != null ? first.SlotSkill(0) : -1).I("slot1", first != null ? first.SlotSkill(1) : -1)
                   .B("slot0_locked", first != null && first.SlotLocked(0)).B("slot1_locked", first != null && first.SlotLocked(1)).End();
                RaceStartSeatAndRecord();
                ThronePiecesOut();   // (-botThroneRace)
                return;
            }
            float clock = RaceClock;
            float dt = Time.deltaTime;
            long botsT0 = Stopwatch.GetTimestamp();
            if (world != null) { world.Clock = clock; world.Roles(ObstacleClock.Now); }
            if (world != null && world.Eyes != null) world.Eyes.Tick(world.Bots);
            eyesTicks += Stopwatch.GetTimestamp() - botsT0;
            if (world != null && world.Way != null) world.Way.Tick();
            // (the skill chat, r24-mr37..39: team 0 won 24 of 36 - the bots stepped in one order every frame, team 0's
            // first, so team 0 always had the frame's planning room (WayWorld.PlanRoom) and the first claim on a rope, a
            // robe or a pad. Now the order turns by one each frame. -botFixedOrder: as before)
            int nBots = bots.Count, turn = FixedOrder || nBots == 0 ? 0 : fixedSteps % nBots;
            for (int bi = 0; bi < nBots; bi++)
            {
                var b = bots[(bi + turn) % nBots];
                if (b.Pawn == null) continue;
                if (ThroneWaits(b, clock, now)) continue;   // (-botThroneRace)
                if (RlBody != null && !b.IsSeat && world != null && world.Garden != null && RlBody.TakeSend(b.Index, out var rlAt))
                {
                    // Training: back to the west landing through the runner's own respawn path, this frame.
                    b.RespawnAt = world.Garden.W(rlAt);
                    b.RespawnRotation = Quaternion.LookRotation(world.Garden.WDir(Vector3.right));
                    b.RespawnTime = Time.time;
                }
                CheckRespawn(b, clock);
                NotePlace(b, now);
                Navigate(b, clock, out var target, out bool wait);
                b.Waiting = wait;
                if (b.Smart != null && world.Eyes != null) b.Smart.EyesRoute(b.EyesRoute, b.EyesAlong, b.EyesSection, b.EyesRoute == b.EyesOwn);
                var input = b.IsSeat ? SeatInput(b, target, clock, dt)
                          : b.Smart != null ? b.Smart.Step(b.Pawn, target, wait, clock, dt) : b.Brain.Step(b.Pawn, target, wait, clock, dt);
                bool free = !b.IsSeat && (b.Smart == null || !b.Pawn.BeingHeld);   // (one that is held struggles, and nothing else has its body: .Host.cs)
                if (free && !StablesStep(b, clock, ref input) && !RampartTowerStep(b, clock, ref input) && !RampartCraneStep(b, clock, ref input)) RouteClimbStep(b, clock, ref input);   // (route-walked: .Stables.cs, .Rampart.cs, .RouteClimb.cs)
                if (free) KnightStep(b, clock, ref input);   // (the laundry's knight road after the team's game)
                if (free) VaultCoinsStep(b, clock, ref input);   // (the vault's coin field: timed hops, the guards' shots dodged)
                if (free) VaultBridgeStep(b, clock, ref input);   // (the vault's bridge: the hammers' clear windows, calm coins)
                if (free) VaultClimbStep(b, clock, ref input);   // (the vault's climb face: Grab, on the file's green)
                if (free) VaultScalesStep(b, clock, ref input);   // (the vault's great scales: a jump and a dive a hop)
                if (free) RoomSteps(b, clock, ref input);   // (the throne, a promotion pad, the team's mini-game and the others in its room: .Brawl.cs)
                if (RlBody != null && !b.IsSeat) input = RlBody.Body(b.Index, b.Pawn, input, clock, dt);
                if (!b.IsSeat) MindStep(b, clock, dt, ref input);   // (bots as people, -botMind: .Mind.cs)
                if (!b.IsSeat) HumanTouch(b, clock, dt, ref input);   // (the look of a person: .Human.cs)
                if (!b.IsSeat && RlBody == null) SkillStep(b, clock, ref input);
                UnstickStep(b, now, dt, ref input);   // (R1156: pinned or lost: .Unstick.cs)
                HopOffTheCloth(b, ref input);         // (R1156: the banquet's cloth as it is pulled: .Cloth.cs)
                if (!b.IsSeat) HumanStill(b, dt, input);
                if (!b.IsSeat) b.Pawn.RunHome(ref input);   // (R1259, 폰 러쉬 추가판: on the 7th rank)
                if (b.IsSeat || Recording) NoteInput(b, input);
                b.Pawn.SetInput(input);
                WatchState(b, clock);
                if (!b.IsSeat) Promote(b, now, clock);   // (the person picks a card in the game's own chooser)
                SafetyNet(b, now, clock);
                // (offline the runner is the host: a person's R, StuckWatch.BackDelay later, on its last checkpoint)
                if (WantsBack(b)) { b.RespawnTime = now + StuckWatch.BackDelay; b.Unstick.Ladder.Reset(); }
            }
            RlBody?.FrameEnd(clock);
            if (world != null && world.Way != null) world.Way.Builds();
            botsTicks += Stopwatch.GetTimestamp() - botsT0;
            // (a pilot of a mini-game's section has its stand-in too: -botMiniGameSeconds)
            if (!config.GardenPilot && (!config.SectionPilot || MiniGameAt(pilotIdx))) { MiniGameStandIns(now, clock); FinishGames(clock); }
            Sample(clock);
            MoveLog(clock);
            Record(clock);
            PilotRelief(clock);
            if (config.GardenPilot)
            {
                // The pilot is over when every bot is past the garden.
                bool all = true;
                foreach (var b in bots) all &= b.MaxSection > world.Garden.Index || (b.Smart != null && b.Smart.GardenOut >= 0f);
                if (all) EndMatch("pilot_done", PawnRushFinish.None, clock);
                else if (clock > config.PilotSeconds) EndMatch("pilot_timeout", PawnRushFinish.None, clock);
            }
            else if (ThroneRace && pilotIdx >= 0) ThroneRaceEnd(clock);
            else if (pilotIdx >= 0)
            {
                // The section pilot is over when every bot is past its section (the last one: on the crown).
                bool all = true, final = pilotIdx == round.Sections.Count - 1;
                foreach (var b in bots) all &= final ? b.FirstOn >= 0f : b.MaxSection > pilotIdx;
                if (all) EndMatch("pilot_done", PawnRushFinish.None, clock);
                else if (clock > config.PilotSeconds) EndMatch("pilot_timeout", PawnRushFinish.None, clock);
            }
            else if (finish != null && finish.Winner != PawnRushFinish.None) EndMatch("crown", finish.Winner, finish.WinClock);
            else if (clock > config.MaxMatchSeconds) EndMatch("timeout", PawnRushFinish.None, clock);
        }

        // Where a bot heads now and whether it stands: the route of the section it is in, the next section's entry from
        // a corridor or the end of a route, its team's mini-game station while that game is not done, the crown platform
        // in the last section.
        void Navigate(Bot b, float clock, out Vector3 target, out bool wait)
        {
            wait = false;
            Vector3 hips = b.Pawn.Hips.position;
            int count = round.Sections.Count;
            bool eyes = world != null && world.Eyes != null;
            if (eyes) b.EyesRoute = null;
            if (round.TryLocate(hips, out int si, out bool inCorridor))
            {
                b.InCorridor = inCorridor;
                if (si != b.Section) b.Section = si;
                if (!b.InCorridor && si > b.MaxSection)
                {
                    b.MaxSection = si;
                    log.Line("section", clock).S("bot", b.Name).I("team", b.Team).I("idx", si).S("name", sectionNames[si]).End();
                    b.Smart?.NoteSection(si);
                }
            }
            else if (b.Section < 0) b.Section = 0;
            si = Mathf.Clamp(b.Section, 0, Mathf.Max(0, count - 1));
            if (count == 0) { target = hips; wait = true; return; }
            // -botPilotReady: a section pilot's bots wait at its start till its map is made (in real time a map is made a piece
            // at a time, 70 - 77 s for 왕실 금고실's, and its route is walked meanwhile: a pilot of the planner there would
            // try the route on the very beats it is about)
            if (PilotReady && pilotIdx >= 0 && si == pilotIdx && world != null && world.Way != null && world.Way.Unready(si, b.Team))
            {
                target = hips;
                wait = true;
                return;
            }
            bool routeOnly = RouteOnlyFor(b, si);
            if (b.Smart != null) b.Smart.RouteOnlySection = eyes && !b.InCorridor && routeOnly ? si : -1;
            if (b.InCorridor && si + 1 < count)
            {
                target = AheadOnRoute(si + 1, b.Team, hips);
                if (eyes && !RouteOnly(si, b.Team) && !RouteOnly(si + 1, b.Team)) EyesOn(b, si + 1, hips);
                return;
            }

            var section = round.Sections[si];
            // The last section: once on the crown platform, stay there.
            bool last = si == count - 1 && finish != null && finish.Found;
            if (last)
            {
                var r = finish.Find(b.Driver);
                bool on = r != null && r.On;
                if (on && b.FirstOn < 0f) b.FirstOn = clock;
                if (on) { target = finish.Middle + b.Spread * .5f; wait = true; return; }
            }
            // A mini-game the team has not done: stand on its station's entry strip (the stand-in plays it).
            var station = TeamStation(section, b.Team);
            if (station != null && station.Game != null && !station.Game.Completed && InStation(station, hips))
            {
                if (!arrivals.ContainsKey(station))
                {
                    arrivals[station] = Time.time;
                    log.Line("minigame_arrive", clock).I("team", b.Team).I("idx", si).S("name", sectionNames[si])
                       .S("game", station.Game.GetType().Name).S("bot", b.Name).End();
                }
                target = StationSpot(station, b);
                wait = true;
                return;
            }
            // (-botDepart: a moment of its own on its spot after the game is done)
            if (DepartHold(b, station, si, hips, clock, out var spot)) { target = spot; wait = true; return; }
            var route = Route(si, b.Team);
            b.RouteLength = ProgressPath.Length(route);
            b.Along = ProgressPath.Along(route, hips, out _);
            if (last)
            {
                // The crown platform: along the section's route first (it can climb: the giant's throne is reached by
                // its stairs, and bots heading straight for the middle stood against the platform's 1.2 m side until
                // the time ran out), onto the middle from the route's end or once level with the platform nearby.
                Vector3 flat = hips - finish.Middle;
                flat.y = 0f;
                bool near = flat.magnitude < finish.Radius + 2f && Mathf.Abs(hips.y - finish.Middle.y) < 1f;
                target = near || b.Along >= b.RouteLength - 1.5f ? finish.Middle + b.Spread * .5f : PointAt(route, b.Along + Lookahead);
                if (eyes)
                {
                    if (near || b.Along >= b.RouteLength - 1.5f) EyesTo(b, hips, target, si);
                    else EyesOn(b, si, route, b.Along);
                }
                return;
            }
            if (b.Along >= b.RouteLength - 1.5f)
            {
                target = si + 1 < count ? AheadOnRoute(si + 1, b.Team, hips) : section.ExitWorld.position + section.ExitWorld.rotation * Vector3.forward * 3f;
                if (eyes)
                {
                    if (si + 1 < count) { if (!routeOnly && !RouteOnly(si + 1, b.Team)) EyesOn(b, si + 1, hips); }
                    else EyesTo(b, hips, target, si);
                }
            }
            else
            {
                if (eyes && !routeOnly) EyesOn(b, si, route, b.Along);
                float look = Lookahead;
                var sb = b.Smart;
                if (sb != null && sb.H.Lane && SmartBot.LaneStage(sb.Stage))
                {
                    // (flag lane: the bot's own lookahead, and its route frame for the lane offset)
                    look = LaneLook(route, b.Along, sb.P.RouteLook);
                    sb.RouteFrame(PointAt(route, b.Along), PointAt(route, b.Along + .5f) - PointAt(route, Mathf.Max(0f, b.Along - .5f)), b.Along);
                }
                target = PointAt(route, b.Along + look);
            }
        }

        // Stage 2b-6 (flag lane): the bot's own route lookahead (P.RouteLook, 3-4.5 m), held at 3.5 m where the route turns
        // more than 30 degrees within it (skeptic correction S10: a longer look cuts the canal-to-ramp corner).
        static float LaneLook(List<Vector3> route, float along, float look)
        {
            if (look <= Lookahead) return look;
            var a = PointAt(route, along + .5f) - PointAt(route, Mathf.Max(0f, along - .5f));
            a.y = 0f;
            if (a.sqrMagnitude < 1e-6f) return Lookahead;
            for (float s = 1f; s <= look + .01f; s += .5f)
            {
                var d = PointAt(route, along + s + .25f) - PointAt(route, along + s - .25f);
                d.y = 0f;
                if (d.sqrMagnitude > 1e-6f && Vector3.Angle(a, d) > 30f) return Lookahead;
            }
            return look;
        }

        // Lookahead metres past the bot's own spot on section si's route. From a corridor or the end of the previous
        // route this leads into the section: a fixed point just past its entry could still lie inside the previous
        // section's ground (the royal library's route ends 4 m past the observatory's entry), where the bots stood
        // still until their rescue.
        Vector3 AheadOnRoute(int si, int team, Vector3 hips)
        {
            var route = Route(si, team);
            float along = ProgressPath.Along(route, hips, out _);
            return PointAt(route, Mathf.Max(0f, along) + Lookahead);
        }

        // ------------------------------------------------------------------ -botEyes and -botPilot <section> (EYES_SPEC.md)

        // The first section whose Id or name holds the pilot key (any case), or -1.
        // PLAN_1219 W2: a section pilot pins its section with the room's course picks (R1117, ChessFight.Network.
        // PawnRushCoursePicks.Current, read by PawnRushRound's draw), so a draft or a rarely drawn section needs no seed
        // search. By reflection: a game from before R1117 has no picks (nor RoomList) and keeps the seed search.
        void PinPilotSection()
        {
            if (!config.SectionPilot || round == null || round.Set == null) return;
            System.Type picks = null;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                if ((picks = asm.GetType("ChessFight.Network.PawnRushCoursePicks")) != null) break;
            var roomList = typeof(PawnRushSectionSet).GetMethod("RoomList");
            var with = picks != null ? picks.GetMethod("With") : null;
            var current = picks != null ? picks.GetField("Current") : null;
            if (roomList == null || with == null || current == null) return;
            string key = config.Pilot;
            // A call by name must be handed every parameter, those with a default too: RoomList has one more since R1226.
            var asked = System.Array.ConvertAll(roomList.GetParameters(), p => p.DefaultValue);
            for (int slot = 0; slot < round.Set.SlotCount; slot++)
            {
                asked[0] = slot;
                var list = roomList.Invoke(round.Set, asked) as List<GameObject>;
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i] != null ? list[i].GetComponent<PawnRushSection>() : null;
                    if (s == null) continue;
                    if (!(s.Id ?? "").ToLowerInvariant().Contains(key) && !(s.DisplayName ?? "").ToLowerInvariant().Contains(key)) continue;
                    current.SetValue(null, (int)with.Invoke(null, new object[] { 0, slot, i + 1 }));
                    Debug.Log($"[BotPlay] pilot '{key}': pinned slot {slot} choice {i + 1} ({s.Id})");
                    return;
                }
            }
        }

        int PilotSection()
        {
            string key = config.Pilot;
            for (int i = 0; i < round.Sections.Count; i++)
            {
                var s = round.Sections[i];
                if (s == null) continue;
                if ((s.Id ?? "").ToLowerInvariant().Contains(key) || (s.DisplayName ?? "").ToLowerInvariant().Contains(key)) return i;
            }
            return -1;
        }

        // Where a bot starts a section pilot: the section's first checkpoint for its team (the lowest number, shared or the
        // team's), the slot's spot on it - on a shared one the black team 1.2 m behind, where there is floor - else beside the
        // start of the team's route.
        void PilotSpot(int team, int slot, ref Vector3 at, ref Quaternion rotation)
        {
            var section = round.Sections[pilotIdx];
            CourseCheckpoint best = null;
            foreach (var cp in section.GetComponentsInChildren<CourseCheckpoint>(true))
            {
                if (cp == null || (!cp.Shared && cp.Team != team)) continue;
                if (config.PilotFrom >= 0 && cp.Number == config.PilotFrom) { best = cp; break; }
                if (best == null || cp.Number < best.Number) best = cp;
            }
            if (best != null && best.SpotCount > 0)
            {
                at = best.SpotWorld(slot % best.SpotCount);
                rotation = best.transform.rotation;
                if (best.Shared && team == Teams.Black
                    && Physics.Raycast(at - rotation * Vector3.forward * 1.2f + Vector3.up, Vector3.down, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                    at = hit.point;
                pilotCheckpoints[team] = best.GetComponent<Checkpoint>();
                return;
            }
            var route = Route(pilotIdx, team);
            var dir = route.Count > 1 ? route[1] - route[0] : Vector3.forward;
            dir.y = 0f;
            rotation = Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward);
            at = route[0] + rotation * new Vector3((slot % 3 - 1) * 1.6f, 0f, -(slot / 3) * 1.6f - (team == Teams.Black ? 3.2f : 0f));
            if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out var ground, 5f, ~0, QueryTriggerInteraction.Ignore)) at = ground.point;
        }

        void PilotInfo()
        {
            var s = round.Sections[pilotIdx];
            var line = log.Line("pilot_info", 0f).S("key", config.Pilot).I("idx", pilotIdx).S("id", s != null ? s.Id : null)
                          .S("name", s != null ? s.DisplayName : null).B("final", pilotIdx == round.Sections.Count - 1).I("seed_skips", seedSkips);
            for (int team = 0; team < 2; team++)
            {
                var route = Route(pilotIdx, team);
                Bot first = null;
                foreach (var b in bots) if (b.Team == team) { first = b; break; }
                var cp = pilotCheckpoints[team] != null ? pilotCheckpoints[team].GetComponent<CourseCheckpoint>() : null;
                string t = team == Teams.White ? "_w" : "_b";
                line.S("start" + t, cp != null ? "checkpoint" + cp.Number + (cp.Shared ? "_shared" : "") : "route")
                    .F("start_along" + t, first != null ? ProgressPath.Along(route, first.RespawnAt, out _) : -1f, "0.#")
                    .F("route_m" + t, ProgressPath.Length(route), "0.#");
            }
            line.End();
        }

        // -botEyes: the eyes are made when the race starts (every section has woken and set itself up by then).
        void MakeEyes()
        {
            // (eyes_made: what the eyes cost at the go, before the way's maps; 12-18, a frame of 2 s there besides them)
            var eyesWatch = Stopwatch.StartNew();
            world.Eyes = new BotEyes(world, round);
            log.Line("eyes_made", 0f).F("ms", (float)eyesWatch.Elapsed.TotalMilliseconds, "0").End();
            if (config.Way) world.Way = new WayWorld(world, round, Route) { Only = EyesDumpSection >= 0 && (config.GardenPilot || config.SectionPilot) ? EyesDumpSection : -1 };
            // (real time: the maps go on with the clock 30 times a second, as in the simulated runs they were measured in -
            // a match costs about 6 ms a tick, and an uncapped frame rate would pay that every frame)
            if (config.Way && config.Realtime) world.Way.TickGap = 1.0 / 30.0;
            // (real time: the way's work of a frame kept to about 5 ms, a fresh danger's batch laid 3 ms a tick - 12-18, JY's
            // first look at build_play1 stuttered; simulated runs keep none, so they play as they did)
            // (-botWayBudgets: the same budgets in a simulated run, to see what they cost the bots; -botWayBudget plan|cut|fresh|solve|build:
            // that one only)
            var args = BotPlayConfig.Args;
            int one = System.Array.IndexOf(args, "-botWayBudget");
            string only = one >= 0 && one + 1 < args.Length ? args[one + 1] : "";
            bool budgets = config.Way && (config.Realtime || System.Array.IndexOf(args, "-botWayBudgets") >= 0);
            WayWorld.PlanBudgetMs = budgets || only == "plan" ? 5.0 : 0.0;
            WayWorld.WarmBudgetMs = budgets ? 3.0 : 0.0;
            WayMap.SearchCutMs = budgets || only == "cut" ? 20.0 : 0.0;     // (12 ms cut 4-10 % of the carriage yard's searches and
                                                                           // a cut one rests: 17 s on a match, f9c 12-18)
            WayMap.FreshBudgetMs = budgets || only == "fresh" ? 3.0 : 0.0;
            WayMap.FreshCapMs = 0.0;   // (R1128: a host's own, HostBudgets - as its WantedBuildMs)
            WayWorld.WantedBuildMs = 8.0;
            // (the decks' once-a-second solve 3 ms a tick: 30-42 ms at once in 왕실 금고실 stalled JY's game of 12-18 twice
            // a second; -botWayBudget solve: that one only)
            WayMap.SolveBudgetMs = budgets || only == "solve" ? 3.0 : 0.0;
            if (System.Array.IndexOf(args, "-botWaySolveAll") >= 0) WayMap.SolveBudgetMs = 0.0;   // (all at once, as before: to compare)
            // (the later sections' maps made 3 ms a frame while the race runs, not all at the go: JY's second game of 12-18
            // stopped 9.2 s there; -botWayBudget build: that one only; -botWayBuildAll: all at the go, as before)
            WayWorld.BuildBudgetMs = (budgets || only == "build") && System.Array.IndexOf(args, "-botWayBuildAll") < 0 ? 3.0 : 0.0;
            if (config.Way && config.WayPrebuild) world.Way.Prebuild();
            float height = 0f;
            var p0 = bots.Count > 0 ? bots[0].Pawn : null;
            if (p0 != null && p0.Hips != null)
            {
                float feet = p0.Hips.position.y - p0.standHeight;
                foreach (var c in p0.GetComponentsInChildren<Collider>())
                    if (c != null && !c.isTrigger) height = Mathf.Max(height, c.bounds.max.y - feet);
            }
            log.Line("eyes_info", 0f).S("reach", EyesPilot.ReachText()).F("capsule_r", EyesPilot.Radius, "0.##")
               .F("capsule_h", EyesPilot.Height, "0.##").F("capsule_lift", EyesPilot.Lift, "0.##").F("pawn_height", height, "0.##")
               .I("movers", world.Eyes.Movers.Count).End();
            if (config.EyesDump.Length > 0 && EyesDumpSection >= 0)
                world.Eyes.Dump(config.EyesDump, EyesDumpSection, Route(EyesDumpSection, Teams.White), Route(EyesDumpSection, Teams.Black), seed.ToString());
        }

        int EyesDumpSection => pilotIdx >= 0 ? pilotIdx : world != null && world.Garden != null ? world.Garden.Index : -1;

        // The eyes and the way planner cross race sections. A mini-game section (each team's station; the stand-in plays the
        // game), the corridor into it and the way out of it are walked by the route's rules, as before the eyes: whole
        // matches f1 (12-18) had every bot stand at the entry of the moat drawbridge's and the front plaza's games until its
        // rescue (the way map has no way to the stations), and f2 had them fall 46 times a team from the drawbridge and the
        // east wing's planks once the next section's eyes took them from the station.
        bool MiniGameAt(int si) => si >= 0 && si < round.Sections.Count && round.Sections[si] != null
                                   && round.Sections[si].GetComponent<MiniGameSection>() != null;

        // ... and so is a race section whose way map knows no way across (WayWorld.NoWay): in the royal library the eyes
        // stood at every checkpoint until a rescue, six in a row (f4, 12-18).
        // (a section whose map is still being made - real time, WayWorld.Unready - is walked by the route till it is done)
        bool RouteOnly(int si, int team) => MiniGameAt(si) || (world != null && world.Way != null && si >= 0 && si < round.Sections.Count
                                                               && (world.Way.Unready(si, team) || world.Way.NoWay(si, team)));

        // -botWayPartial: a section whose map has no way across, but a way to its break (WayMap.FindPartial), is the planner's
        // for a bot on that way (before the break and not yet at it) or past the break on the way to the end; at the break and
        // over it (no way under it, or within 0.6 s of the break's seconds) the route's rules have it - till it is on a way
        // again, or 3 s back from the break (a fall). Riding a deck or in a change, the planner keeps it.
        bool RouteOnlyFor(Bot b, int si)
        {
            if (ForcedRoute(b)) return true;   // (R1156: the planner did not get it on: .Unstick.cs)
            if (!RouteOnly(si, b.Team)) { b.PartialRoute = false; return false; }
            if (!WayWorld.Partial || MiniGameAt(si) || world == null || world.Way == null || b.Pawn == null || b.Pawn.Hips == null) return true;
            var wp = b.Smart != null ? b.Smart.WayPilotOf : null;
            if (!b.PartialRoute && wp != null && (wp.OnDeck != null || wp.Going != null)) return false;
            float v = world.Way.PartialValue(si, b.Team, b.Pawn.Hips.position - Vector3.up * b.Pawn.standHeight, out float at, out float from, out float along);
            if (at < 0f) return true;
            // (no floor under it and off the ground - a hop on to a turning coin, a fall: the planner keeps one it has)
            if (!b.PartialRoute && v >= WayMap.Reached && !b.Pawn.Grounded) return false;
            // (before the break by the route's metres too: a node past it with no way of its own has the seconds of the way
            // back down to the break, and the planner would lead the bot back there)
            bool before = v < WayMap.Reached && v > at + (b.PartialRoute ? 3f : .6f) && along < from, past = v < at - .01f;
            bool route = StageTrust(b, si, v, !(before || past));   // (the planner only while it gets on: PawnRushBotRunner.Stages.cs)
            if (b.PartialRoute && !route) b.Smart?.WayReset("route");   // (its plan from before the break is long gone)
            if (route != b.PartialRoute)
                log.Line("way_partial_route", RaceClock).S("bot", b.Name).I("sec", si).B("route", route).F("v", v < WayMap.Reached ? v : -1f, "0.#")
                   .F("at", at, "0.#").F("along", along, "0.#").F("from", from, "0.#").End();
            b.PartialRoute = route;
            return route;
        }

        void EyesOn(Bot b, int si, Vector3 hips)
        {
            var route = Route(si, b.Team);
            EyesOn(b, si, route, ProgressPath.Along(route, hips, out _));
        }

        static void EyesOn(Bot b, int si, List<Vector3> route, float along)
        {
            b.EyesRoute = route;
            b.EyesAlong = along;
            b.EyesSection = si;
        }

        // A way to a point off every route (the crown's middle, the last exit): straight from the bot.
        static void EyesTo(Bot b, Vector3 hips, Vector3 target, int si)
        {
            b.EyesOwn.Clear();
            b.EyesOwn.Add(hips);
            b.EyesOwn.Add(target);
            EyesOn(b, si, b.EyesOwn, 0f);
        }

        void NotePlace(Bot b, float now)
        {
            if (now < b.NextPlace || b.Pawn.State == PawnState.Ragdoll) return;
            b.NextPlace = now + PlaceEvery;
            Vector3 hips = b.Pawn.Hips.position;
            var section = round.SectionAt(hips, out string beat);
            if (section == null) return;
            b.PlaceSection = section.DisplayName;
            b.PlaceBeat = beat;
            b.PlaceAt = hips;
        }

        // A section's route for a team: its ProgressPath, else the straight line from its entry to its exit.
        List<Vector3> Route(int si, int team)
        {
            long key = si * 4L + team;
            if (routes.TryGetValue(key, out var route)) return route;
            var s = round.Sections[si];
            var path = s != null ? s.GetComponentInChildren<ProgressPath>(true) : null;
            if (path != null && path.Count >= 2) route = path.World(team);
            else route = s != null ? new List<Vector3> { s.EntryWorld.position, s.ExitWorld.position } : new List<Vector3> { Vector3.zero, Vector3.forward };
            routes[key] = route;
            return route;
        }

        static Vector3 PointAt(List<Vector3> route, float metres)
        {
            if (route.Count == 0) return Vector3.zero;
            float walked = 0f;
            for (int i = 1; i < route.Count; i++)
            {
                float len = Vector3.Distance(route[i - 1], route[i]);
                if (walked + len >= metres && len > 1e-4f) return Vector3.Lerp(route[i - 1], route[i], (metres - walked) / len);
                walked += len;
            }
            return route[route.Count - 1];
        }

        static MissionStation TeamStation(PawnRushSection section, int team)
        {
            var games = section != null ? section.GetComponent<MiniGameSection>() : null;
            if (games == null || games.Stations == null) return null;
            foreach (var s in games.Stations) if (s != null && s.Team == team) return s;
            return null;
        }

        // Where a bot waits on its team's station for the stand-in: along the entry strip, 2.4 m from the next, in two staggered
        // rows, each a little off its mark. (On three marks 1.5 m apart, two bots to a mark, a team stood in one heap for the
        // stand-in's 60 s: 70 - 76 % of their time there within 1.5 m of another, the two games' stations half of all the
        // bots' bunching - rth_1234 and rtg_4242, 12-18; people are within 1.5 m of another 12 - 22 % of the time.)
        Vector3 StationSpot(MissionStation station, Bot b)
        {
            int n = Mathf.Max(1, config.TeamSize);
            float gap = n > 1 ? Mathf.Min(2.4f, 15f / (n - 1)) : 0f;
            int h = (b.Slot * 7919 + b.Team * 104729 + seed * 31) & 1023;
            float jx = (h & 31) / 31f * .6f - .3f, jz = ((h >> 5) & 31) / 31f * .4f;
            float x = (b.Slot - (n - 1) * .5f) * gap + jx;
            float z = 1f + (b.Slot % 2) * 1.1f + jz;
            return station.transform.TransformPoint(new Vector3(Mathf.Clamp(x, -8f, 8f), 0f, z));
        }

        // On the station's square (its 20 m by 20 m, from just before its entry strip).
        static bool InStation(MissionStation station, Vector3 world)
        {
            var local = station.transform.InverseTransformPoint(world);
            return Mathf.Abs(local.x) <= MissionStation.Half && local.z >= -1f && local.z <= MissionStation.Size && local.y > -4f && local.y < 14f;
        }

        // ------------------------------------------------------------------ falls and respawns (as SteamPawnRushLink)

        void OnCheckpoint(ICharacterDriver who, Checkpoint checkpoint)
        {
            if (who == null || !byDriver.TryGetValue(who, out var b) || checkpoint.Order <= b.Checkpoint) return;
            var spots = checkpoint.GetComponent<CourseCheckpoint>();
            if (spots != null && !spots.Shared && spots.Team != b.Team) return;
            b.Checkpoint = checkpoint.Order;
            b.RespawnAt = spots != null && spots.SpotCount > 0 ? spots.SpotWorld(b.Slot % spots.SpotCount) : checkpoint.RespawnPosition;
            b.RespawnRotation = checkpoint.transform.rotation;
            log?.Line("checkpoint", RaceClock).S("bot", b.Name).I("order", checkpoint.Order).I("idx", b.Section).End();
        }

        void Schedule(ICharacterDriver who, float delay, string cause)
        {
            if (who == null || !byDriver.TryGetValue(who, out var b) || b.RespawnTime >= 0f) return;
            b.RespawnTime = Time.time + Mathf.Max(0f, delay);
            NoteFall(b, cause);
        }

        void OnKill(ICharacterDriver who, KillVolume volume) => Schedule(who, volume.RespawnDelay, "kill");
        void OnFell(ICharacterDriver who, FallDistanceRespawn rule) => Schedule(who, rule.RespawnDelay, "drop");
        void OnWater(ICharacterDriver who, WaterZone water) => Schedule(who, water.RespawnDelay, "water");
        void OnIntruded(ICharacterDriver who, TeamZone zone) => Schedule(who, 0f, "enemy_zone");

        void NoteFall(Bot b, string cause)
        {
            b.Falls++;
            b.FallsSinceBest++;
            b.FallsBy.TryGetValue(cause, out int n);
            b.FallsBy[cause] = n + 1;
            Vector3 at = b.Pawn != null ? b.Pawn.Hips.position : Vector3.zero;
            string beat = null;
            var section = round != null ? round.SectionAt(at, out beat) : null;
            // Where it died is often below every beat (a kill volume under the course): then the last place it stood.
            bool here = section != null;
            // (put down by another bot in the 6 s before: its name's team and the act - for the report's "falls after a shove")
            string by = null;
            Bot byFoe = null;
            if (b.Smart != null)
                foreach (var o in bots)
                    if (o != b && o.Smart != null && o.Smart.LandedOn == b.Smart && o.Smart.LandedAt >= 0 && o.Smart.Now - o.Smart.LandedAt < 6.0)
                    { by = o.Team == b.Team ? "mate" : "foe"; if (o.Team != b.Team) byFoe = o; break; }
            MindFall(b, byFoe, RaceClock);
            log?.Line("fall", RaceClock).S("bot", b.Name).I("team", b.Team).S("cause", cause).I("idx", b.Section).S("by", by ?? "none")
                .S("section", here ? section.DisplayName : b.PlaceSection).S("beat", here ? beat : b.PlaceBeat)
                .S("place", here ? "here" : b.PlaceSection != null ? "last_stood" : "unknown").V("pos", at)
                .V("from", b.PlaceSection != null ? b.PlaceAt : at).End();
            if (b.IsSeat) b.Smart?.SeatFall(cause);
            else b.Smart?.OnFall(cause);
        }

        void CheckRespawn(Bot b, float clock)
        {
            var hips = b.Pawn.Hips;
            var v = hips.linearVelocity;
            string cause = hips.position.y < FallLimit ? "below_world" : !b.Pawn.IsFinite() ? "not_finite"
                : !b.Pawn.OuterFlying && PawnRushRunaway.Flung(v.x, v.y, v.z) ? "flung" : null;
            if (cause != null && b.RespawnTime < 0f) NoteFall(b, cause);
            if (cause == null && (b.RespawnTime < 0f || Time.time < b.RespawnTime)) return;
            b.RespawnTime = -1f;
            BenchMovesOn(b);   // (R1199: as the link asks, .HostBench.cs)
            b.Driver.Teleport(b.RespawnAt, b.RespawnRotation);
            // R1034, as SteamPawnRushLink.CheckRespawn: every hindrance gone and 2 s clear of the skills.
            b.Pawn.RespawnGuard();
            var drop = b.Pawn.GetComponentInChildren<FallDistanceRespawn>();
            if (drop != null) drop.Forget();
            b.Respawns++;
            if (b.IsSeat) b.Smart?.SeatRespawn();
            else b.Smart?.OnRespawn();
            // The no-progress clock runs on through falls: falling again and again at one spot is no progress either.
            log.Line("respawn", clock).S("bot", b.Name).I("checkpoint", b.Checkpoint == int.MinValue ? -1 : b.Checkpoint).V("pos", b.RespawnAt).End();
        }

        // A bot knocked over (its body went limp): where.
        void WatchState(Bot b, float clock)
        {
            var state = b.Pawn.State;
            if (state == PawnState.Ragdoll && b.LastState == PawnState.Active)
            {
                b.Downs++;
                Vector3 at = b.Pawn.Hips.position;
                var section = round.SectionAt(at, out string beat);
                log.Line("down", clock).S("bot", b.Name).I("team", b.Team).I("idx", b.Section)
                   .S("section", section != null ? section.DisplayName : null).S("beat", beat).V("pos", at).End();
            }
            b.LastState = state;
        }

        // The promotion cards: a bot that stood on a pad long enough picks one a moment later (any of the four).
        void Promote(Bot b, float now, float clock)
        {
            var pad = StationPromotion.ChoosingFor(b.Driver);
            if (pad == null) { b.ChoosingSince = -1f; return; }
            if (b.ChoosingSince < 0f) { b.ChoosingSince = now; return; }
            if (now - b.ChoosingSince < ChooseDelay) return;
            var pieces = new[] { PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };
            StationPromotion.Choose(b.Driver, pieces[random.Next(pieces.Length)]);
            b.ChoosingSince = -1f;
        }

        void OnPromoted(StationPromotion pad, ICharacterDriver who, PieceKind piece)
        {
            if (who == null || !byDriver.TryGetValue(who, out var b)) return;
            log?.Line("promotion", RaceClock).S("bot", b.Name).I("team", b.Team).S("piece", piece.ToString()).I("idx", b.Section).End();
        }

        // Main's exact signal (R1034, RagdollPawn.PlayLog.cs): a skill's hit settled on a piece - who, on whom, which
        // skill and what came of it (the game's own words). A target inside its respawn guard raises nothing.
        void OnSkillHit(RagdollPawn by, RagdollPawn on, string cause, string result)
        {
            if (log == null || !racing || ending) return;
            log.Line("skill_hit", RaceClock).S("bot", by != null ? by.DisplayName : null).S("on", on != null ? on.DisplayName : null)
               .S("cause", cause).S("result", result).End();
        }

        // ------------------------------------------------------------------ the safety net and the mini-game stand-in

        void SafetyNet(Bot b, float now, float clock)
        {
            float step = b.NetAt >= 0f ? Mathf.Clamp(now - b.NetAt, 0f, .5f) : 0f;
            b.NetAt = now;
            double progress = b.Section * 100000.0 + (b.InCorridor ? 99999.0 : Math.Min(b.Along, 99998f));
            b.FallNet.At(progress, now);   // (R1199: its own clock - no wait stops it)
            DeviceReturns(b, now);
            if (progress > b.Best + 1.0)
            {
                b.Best = progress;
                b.ProgressAt = now;
                b.StuckLogged = false;
                b.FallsSinceBest = 0;
                b.QueueHeld = 0f;
                b.Smart?.Progressed();
                return;
            }
            // A bot 20 m or more behind its best with no fall since, for 2 s, gets its best moved down to where it is, so the
            // way back counts as progress: a person walks back. Two cases in the banquet (mr15, 12 of 28 no_progress):
            // a queen rider under the ropes whose route projection jumped to along 249-271 and back, and bots that fell
            // off the loft into the screens passage (not a kill floor) and climbed the west wall again, 85-100 s, moved
            // on by the net at 60 s. At most twice a section, so a bot that keeps dropping and climbing is still moved on.
            if (b.RebaseSection != b.Section) { b.RebaseSection = b.Section; b.Rebases = 0; }
            if (b.FallsSinceBest == 0 && !double.IsNegativeInfinity(b.Best) && progress < b.Best - 20.0 && b.Rebases < 2)
            {
                if (b.LowSince < 0f) b.LowSince = now;
                else if (now - b.LowSince > 2f)
                {
                    log?.Line("net_rebase", clock).S("bot", b.Name).I("idx", b.Section)
                       .F("best", (float)(b.Best - b.Section * 100000.0), "0.#").F("along", b.Along, "0.#")
                       .F("idle_s", now - b.ProgressAt, "0.#").I("n", b.Rebases + 1).End();
                    b.Best = progress;
                    b.ProgressAt = now;
                    b.StuckLogged = false;
                    b.Rebases++;
                    b.LowSince = -1f;
                    return;
                }
            }
            else b.LowSince = -1f;
            if (b.Waiting) { b.ProgressAt = now; b.StuckLogged = false; return; }
            // A bot chasing, camping or toying with someone (the person layer) is not stuck: its clock stops while that lasts,
            // up to 40 s a stretch of course (SmartBot.SocialHold), so a feud cannot hold a bot back for ever. It stops but no
            // longer starts again from zero: two bots hunting each other in a pocket at the plaza's canal end kept resetting
            // it for 114 s (s2_a_v2 seed 2001).
            if (b.Smart != null && b.Smart.SocialHold) { b.ProgressAt = Mathf.Min(now, b.ProgressAt + step); return; }
            // Nor is one queued at a boat (the deck takes three; the quay wait grew to ~20 s a bot as the stages before it got
            // faster): its clock stops while it waits. Two bots that fell from the boats after 125 s were moved on by the net
            // while waiting their turn on the quay (s2_a_v4b 2000 W6 at 177 s, 3001 B4 at 185 s).
            // Up to 40 s a stretch: a bot that cannot find a boat at all (seed 4004 on the 12-05 game, whose neighbouring
            // lanes could run the same way and never meet; R1025 ended that) or waits in a loop is still moved on.
            // (r13-s33: holding the net up to 130 s for a bot waiting on a picked robe pass left 9 of 12 bots in the wardrobe
            // at the sweep's end, against 1 of 12 with the 40 s pause - the queue at the rails is the limit, not the net)
            if (b.Smart != null && (b.Smart.BoatQueued || b.Smart.ConveyorQueued) && b.QueueHeld < 40f)
            {
                b.QueueHeld += step;
                b.ProgressAt = Mathf.Min(now, b.ProgressAt + step);
                return;
            }
            float idle = now - b.ProgressAt;
            if (idle > config.StuckSeconds && !b.StuckLogged)
            {
                b.StuckLogged = true;
                b.Stucks++;
                Vector3 at = b.Pawn.Hips.position;
                var section = round.SectionAt(at, out string beat);
                log.Line("stuck", clock).S("bot", b.Name).I("team", b.Team).I("idx", b.Section)
                   .S("why", b.FallsSinceBest > 0 ? "fall_loop" : "no_progress").I("falls_since", b.FallsSinceBest)
                   .S("section", section != null ? section.DisplayName : null).S("beat", beat).V("pos", at)
                   .V("target", b.Smart != null ? b.Smart.RouteTarget : b.Brain.Target).F("along", b.Along, "0.#").F("route_m", b.RouteLength, "0.#")
                   .S("state", b.Pawn.State.ToString()).S("intent", b.Smart?.Intent)
                   .V("goal", b.Smart != null ? b.Smart.LastGoal : Vector3.zero).V("move", b.Smart != null ? b.Smart.LastMove : Vector3.zero).End();
            }
            // (no rescue teleport for a person's seat: its stuck line is written, nothing more; nor on a real match's host,
            // R1124 - a teleport there is a cheat anyone watching sees: the progress clocks above still run, the bots' own.
            // R1156: they do now - HostStep did not call this before, so a bot online never heard that it got on: after two
            // scuffles in a match it started no more, SmartBot.WsBrawled)
            if (idle > config.RescueSeconds && !b.IsSeat && !hosted) Rescue(b, clock);
        }

        // The next checkpoint ahead of the bot's own (not past a mini-game its team has not done), its spot for the bot.
        void Rescue(Bot b, float clock)
        {
            // (a section pilot plays no mini-game: its rescues go on past them, never back before its own start)
            int limit = pilotIdx >= 0 ? -1 : FirstOpenGameSection(b.Team);
            Checkpoint best = null;
            CourseCheckpoint bestSpots = null;
            foreach (var c in FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c == null || c.Order <= b.Checkpoint) continue;
                var start = pilotIdx >= 0 ? pilotCheckpoints[b.Team] : null;
                if (start != null && c.Order < start.Order) continue;
                var spots = c.GetComponent<CourseCheckpoint>();
                if (spots != null && !spots.Shared && spots.Team != b.Team) continue;
                if (limit >= 0 && SectionIndex(c.transform.position) > limit) continue;
                if (best == null || c.Order < best.Order) { best = c; bestSpots = spots; }
            }
            Vector3 from = b.Pawn.Hips.position;
            string why = b.FallsSinceBest > 0 ? "fall_loop" : "no_progress";
            int fallsSince = b.FallsSinceBest;
            b.Rescues++;
            b.FallsSinceBest = 0;
            b.ProgressAt = Time.time;
            b.StuckLogged = false;
            b.Best = double.NegativeInfinity;
            if (best == null)
            {
                log.Line("rescue", clock).S("bot", b.Name).I("team", b.Team).I("idx", b.Section).S("why", why)
                   .I("falls_since", fallsSince).V("from", from).S("to", "none").End();
                return;
            }
            b.Checkpoint = best.Order;
            b.RespawnAt = bestSpots != null && bestSpots.SpotCount > 0 ? bestSpots.SpotWorld(b.Slot % bestSpots.SpotCount) : best.RespawnPosition;
            b.RespawnRotation = best.transform.rotation;
            b.Driver.Teleport(b.RespawnAt, b.RespawnRotation);
            // (a fall respawn still waiting would teleport it a second time to the same spot, with a second guard: 16 of
            // 55 rescues in the 12-13 full match - review_runner_build.md item 7)
            b.RespawnTime = -1f;
            b.Pawn.RespawnGuard();   // (R1034: a way back is a respawn too - SteamPawnRushLink.PutBack)
            var drop = b.Pawn.GetComponentInChildren<FallDistanceRespawn>();
            if (drop != null) drop.Forget();
            // (as CheckRespawn does: a rescued bot kept its hop, its drum phase, Riding and any open act - Stage 2b-2)
            b.Smart?.OnRespawn();
            log.Line("rescue", clock).S("bot", b.Name).I("team", b.Team).I("idx", b.Section).S("why", why)
               .I("falls_since", fallsSince).V("from", from)
               .I("checkpoint", best.Order).V("to", b.RespawnAt).End();
        }

        int SectionIndex(Vector3 world)
        {
            for (int i = 0; i < round.Sections.Count; i++)
                if (round.Sections[i] != null && round.Sections[i].BeatAt(world) != null) return i;
            return -1;
        }

        // The first section whose mini-game this team has not done, or -1.
        int FirstOpenGameSection(int team)
        {
            for (int i = 0; i < round.Sections.Count; i++)
            {
                var station = TeamStation(round.Sections[i], team);
                if (station != null && station.Game != null && !station.Game.Completed) return i;
            }
            return -1;
        }

        // Stage 0: the bots cannot play the mini-games yet. A team's game is done MiniGameSeconds after its first bot
        // reached the station (the development cheat's path, R525).
        void MiniGameStandIns(float now, float clock)
        {
            foreach (var pair in arrivals)
            {
                var station = pair.Key;
                if (station == null || station.Game == null || station.Game.Completed) continue;
                // (a game the bots play themselves, PawnRushBotRunner.Mg.cs: the stand-in is only its cap, MgPlayCap s)
                if (now - pair.Value < MgStandInSeconds(station.Game)) continue;
                MgRescue(station, clock);   // (mg_rescue, when the bots were playing it)
                station.Game.ForceComplete();
                var section = station.GetComponentInParent<PawnRushSection>();
                log.Line("minigame_standin", clock).I("team", station.Team).S("name", section != null ? section.DisplayName : null)
                   .S("game", station.Game.GetType().Name).F("waited", now - pair.Value, "0.#").End();
                break;   // one a frame: the dictionary is not changed while it is read
            }
        }

        // A game completed without being played - by the stand-in, or by the gate opening late for the slower team
        // (MiniGameBase.CompleteLate) - is left the way the host's completion shows on another PC (MiniGameBase.ApplyRemote):
        // the drawbridge down, the capstan done. The plank bridge has no such step: its slots are laid here. Without it the
        // bridge stood up and the chasm stayed open after a stand-in, and every bot fell there 4 - 8 times until its rescue
        // (whole matches f2, f3, 12-18: 46 falls a team at the drawbridge, 55 at the east wing's planks); a person's seat,
        // which has no rescue, could not have gone on at all. A game played to its end is already like this.
        void FinishGames(float clock)
        {
            if ((Time.frameCount & 15) != 0 || round == null) return;
            for (int si = 0; si < round.Sections.Count; si++)
            {
                var section = round.Sections[si];
                if (section == null || section.GetComponent<MiniGameSection>() == null) continue;
                for (int team = 0; team < 2; team++)
                {
                    var station = TeamStation(section, team);
                    var game = station != null ? station.Game : null;
                    if (game == null || !game.Completed || !finishedGames.Add(game)) continue;
                    string how = "remote";
                    try
                    {
                        game.ApplyRemote(1f, true);
                        if (game is MgPlanks planks)
                        {
                            // (the laid boards are shown, colliders and all, only when ShowSlots runs: on a lay, a reset or
                            // the host's block)
                            const System.Reflection.BindingFlags inside = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                            var prop = typeof(MgPlanks).GetProperty("board", inside);
                            var show = typeof(MgPlanks).GetMethod("ShowSlots", inside, null, Type.EmptyTypes, null);
                            if (prop != null && show != null && prop.GetValue(planks) is PlankBoard board)
                            {
                                board.Laid = board.Layout.AllLaid;
                                show.Invoke(planks, null);
                                how = "planks_laid";
                            }
                            else how = "planks_unreachable";
                        }
                    }
                    catch (Exception e) { how = "error " + e.GetType().Name + ": " + e.Message; }
                    log.Line("minigame_finish", clock).I("team", team).I("idx", si).S("name", sectionNames[si]).S("game", game.GetType().Name)
                       .B("late", game.Late).S("how", how).End();
                }
            }
        }

        // ------------------------------------------------------------------ headless

        // The ballroom mini-game's mirror (MiniGameMirrorProbe) renders a cube map one frame after it is made: with no
        // graphics device that is a native crash. Destroyed before it runs (its coroutine goes with it).
        void HeadlessSweep()
        {
            if (!Headless) return;
            foreach (var probe in FindObjectsByType<MiniGameMirrorProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Destroy(probe);
                headlessSkips++;
                log?.Line("headless_skip", RaceClock).S("what", "MiniGameMirrorProbe").S("on", probe.gameObject.name).End();
            }
        }

        // ------------------------------------------------------------------ samples, errors, the end

        void Sample(float clock)
        {
            if (clock < nextSample) return;
            nextSample = clock + config.SampleSeconds;
            var sb = new System.Text.StringBuilder(bots.Count * 32);
            sb.Append('[');
            for (int i = 0; i < bots.Count; i++)
            {
                var b = bots[i];
                if (i > 0) sb.Append(',');
                Vector3 p = b.Pawn != null ? b.Pawn.Hips.position : Vector3.zero;
                sb.Append('[').Append(BotPlayLog.Num(p.x)).Append(',').Append(BotPlayLog.Num(p.y)).Append(',').Append(BotPlayLog.Num(p.z))
                  .Append(',').Append(b.Section).Append(',').Append(b.Pawn != null ? (int)b.Pawn.State : -1)
                  .Append(',').Append(b.Waiting ? 1 : 0).Append(',').Append(BotPlayLog.Num(Mathf.Round(b.Along * 10f) / 10f)).Append(']');
            }
            sb.Append(']');
            log.Line("pos", clock).Raw("p", sb.ToString()).F("sim_per_wall", SimPerWall(), "0.00").End();
            if (++samples % 5 == 0) log.Flush();
        }

        // -botMoveLog <Hz>: every bot's motion (STAGE2B_SPEC.md 2b-2), [x, z, bodyYaw, moveYaw or -1, camYaw, speed, motor,
        // grounded, act] in the garden frame (null for a bot with no smart brain).
        void MoveLog(float clock)
        {
            float hz = config.Human.MoveLogHz;
            if (hz <= 0f || clock < nextMove) return;
            nextMove = clock + 1f / hz;
            var sb = new System.Text.StringBuilder(bots.Count * 48);
            sb.Append('[');
            for (int i = 0; i < bots.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (bots[i].Smart != null && !bots[i].IsSeat) bots[i].Smart.MoveRow(sb);
                else sb.Append("null");
            }
            sb.Append(']');
            log.Line("mv", clock).Raw("m", sb.ToString()).End();
        }

        float SimPerWall()
        {
            double w = wall.Elapsed.TotalSeconds;
            return w > 1e-3 ? (float)(fixedSteps * Time.fixedDeltaTime / w) : 0f;
        }

        void OnLog(string condition, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            string key = condition.Length > 200 ? condition.Substring(0, 200) : condition;
            errorCounts.TryGetValue(key, out int n);
            errorCounts[key] = n + 1;
            errorsThisMatch++;
            if (n != 0) return;
            string trace = stack != null && stack.Length > 600 ? stack.Substring(0, 600) : stack;
            if (log != null) log.Line("error", RaceClock).S("type", type.ToString()).S("msg", key).S("stack", trace).End();
            else pendingErrors.Add((type.ToString(), key, trace));
        }

        // -botPilotRelief: the garden section's relief, through the game's own SectionRelief, that long after the go (the
        // pilot has no mini-game stand-ins, so it never opens otherwise). Logged as pilot_relief with what it did.
        void PilotRelief(float clock)
        {
            if (reliefGiven || !config.GardenPilot || config.PilotRelief < 0f || clock < config.PilotRelief) return;
            if (world == null || world.Garden == null || world.Garden.Section == null) return;
            reliefGiven = true;
            SectionRelief.EasyWays = true;   // R1131: the bots walk the garden's easy way (they do not ride the eagles)
            string did = SectionRelief.Apply(world.Garden.Section);
            SectionRelief.EasyWays = false;
            log?.Line("pilot_relief", clock).F("at", config.PilotRelief, "0.#").S("section", world.Garden.Section.DisplayName)
               .S("did", did).B("given", world.Garden.Relief).End();
        }

        void EndMatch(string reason, int winner, float clock)
        {
            ending = true;
            // The result scenes stay out: the next match follows at once.
            if (finish != null) finish.enabled = false;
            float sim = fixedSteps * Time.fixedDeltaTime;
            double wallSeconds = wall.Elapsed.TotalSeconds;
            foreach (var b in bots)
            {
                var r = finish != null ? finish.Find(b.Driver) : null;
                float courseProgress = b.Section + (b.RouteLength > 0f ? Mathf.Clamp01(b.Along / b.RouteLength) : 0f);
                var falls = new List<string>();
                foreach (var pair in b.FallsBy) falls.Add(pair.Key + ":" + pair.Value);
                log.Line("bot_summary", clock).S("bot", b.Name).I("team", b.Team).I("max_idx", b.MaxSection)
                   .F("progress", courseProgress, "0.00").I("falls", b.Falls).Strings("falls_by", falls).I("downs", b.Downs)
                   .I("stucks", b.Stucks).I("rescues", b.Rescues).I("respawns", b.Respawns)
                   .I("jumps", b.IsSeat ? b.PressTotals[0] : b.Smart != null ? b.Smart.Jumps + b.Smart.RouteJumps : b.Brain.Jumps)
                   .F("first_on", r != null && !(pilotIdx >= 0 && r.FirstOn < 0f) ? r.FirstOn : b.FirstOn, "0.#").S("piece", b.Pawn != null ? b.Pawn.Piece.ToString() : null).End();
                var s = b.Smart;
                if (s == null) continue;
                if (b.IsSeat)
                {
                    // (a person's seat: its garden times and what the bots saw of it; no persona, memory or motor numbers)
                    log.Line("seat_summary", clock).S("bot", b.Name).I("team", b.Team)
                       .F("garden_in", s.GardenIn, "0.#").F("garden_out", s.GardenOut, "0.#")
                       .F("garden_s", s.GardenOut >= 0f ? s.GardenOut - Mathf.Max(0f, s.GardenIn) : -1f, "0.#")
                       .S("stage", s.Stage.ToString()).I("fails", s.Fails).I("dives", s.Dives).I("tackles", s.Tackles)
                       .I("knockoffs", s.Knockoffs).Raw("presses", PressText(b.PressTotals)).End();
                    continue;
                }
                s.EndMatch();
                log.Line("smart_summary", clock).S("bot", b.Name).I("team", b.Team).S("skill", s.P.Skill).S("style", s.P.Style)
                   .F("garden_in", s.GardenIn, "0.#").F("garden_out", s.GardenOut, "0.#")
                   .F("garden_s", s.GardenOut >= 0f ? s.GardenOut - Mathf.Max(0f, s.GardenIn) : -1f, "0.#")
                   .S("stage", s.Stage.ToString()).I("fails", s.Fails).I("dives", s.Dives).I("tackles", s.Tackles)
                   .I("knockoffs", s.Knockoffs).I("dodges", s.Dodges).I("waits", s.Waits).F("wait_s", s.WaitSeconds, "0.#")
                   .I("memory_matches", s.Memory.Matches).I("memory_fails", s.Memory.Fails);
                s.SocialSummary(log);
                s.MotorSummary(log);
                s.GaitSummary(log);
                log.End();
                if (!string.IsNullOrEmpty(config.Memory)) s.Memory.Save(config.Memory);
            }
            if (world != null && world.Eyes != null)
            {
                world.Eyes.Finish(clock);
                world.Way?.Finish();
                if (config.EyesDump.Length > 0 && EyesDumpSection >= 0) world.Eyes.DumpWatched(config.EyesDump, EyesDumpSection, seed.ToString());
                foreach (var b in bots) if (b.Smart != null && !b.IsSeat) b.Smart.EyesSummary(log.Line("eyes_summary", clock));
            }
            MindSummary(clock);
            HumanSummary(clock);
            log.Line("match_end", clock).S("reason", reason).I("winner", winner).F("clock", clock, "0.#")
               .F("sim_s", sim, "0.#").F("wall_s", (float)wallSeconds, "0.#").F("sim_per_wall", SimPerWall(), "0.00")
               .I("fixed_steps", fixedSteps).I("errors", errorsThisMatch).I("error_kinds", errorCounts.Count).I("headless_skips", headlessSkips).End();
            log.Flush();
            string summary = $"{{\"seed\":{seed},\"match\":{matchIndex},\"reason\":\"{reason}\",\"winner\":{winner}," +
                             $"\"clock\":{BotPlayLog.Num(clock)},\"wall_s\":{BotPlayLog.Num((float)wallSeconds)}," +
                             $"\"sim_per_wall\":{BotPlayLog.Num(SimPerWall())},\"errors\":{errorsThisMatch}," +
                             $"\"file\":\"{Path.GetFileName(log.Path)}\",\"tag\":\"{config.Tag.Replace("\"", "'")}\"}}";
            File.AppendAllText(Path.Combine(config.Out, "matches.jsonl"), summary + "\n");
            Debug.Log($"[BotPlay] match {matchIndex + 1} over: {reason}, winner {winner}, {clock:0.0} s race, {wallSeconds:0.0} s wall ({SimPerWall():0.00}x)");
            log.Dispose();
            log = null;
            UnbindSeat();
            errorCounts.Clear();
            errorsThisMatch = 0;
            pendingErrors.Clear();
            matchIndex++;
            RlBody?.MatchEnd();
            round = null;
            if (matchIndex >= config.Matches) { Quit(0); return; }
            SceneManager.LoadScene(SceneName);
        }

        void Fail(string why)
        {
            Debug.LogError("[BotPlay] " + why);
            File.AppendAllText(Path.Combine(config.Out, "matches.jsonl"), $"{{\"seed\":{seed},\"match\":{matchIndex},\"reason\":\"setup_failed\",\"why\":\"{why}\"}}\n");
            Quit(2);
        }

        static void Quit(int code)
        {
#if UNITY_EDITOR
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(code);
            else UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(code);
#endif
        }
    }
}
