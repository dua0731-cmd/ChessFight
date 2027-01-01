using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// Pawn Rush course 01 online (R92): the lobby's 폰 러쉬 match. Like the sword fight's link, the host
    /// runs the only simulation - every roster pawn's ragdoll (players and bots), their checkpoints and
    /// falls, the mission stations' mini-games - and everyone else sends inputs and draws what the host
    /// sends: ragdoll snapshots (the lab's format) and the course state (PawnRushNetState: the round's two
    /// games and each station's progress and look). It boots in a match scene that has a PawnRushCourse
    /// and a PlaytestSpawner (whose character it spawns for everyone; the spawner itself stays off in a
    /// match). The scene's offline playtest HUD follows the local pawn (Course01Playtest.NetworkDriver).
    ///
    /// R125: the piece skills, the promotion pads and the crown finish, the same rules as the skill test's
    /// online (Docs/Network/SKILLS_ONLINE.md) on this link's own channel:
    /// <list type="bullet">
    /// <item>a client's input is the lab's (RagdollLabInput): the presses as counts, F as the skill press, and the
    /// skill moments it has had; the host plays the presses one per physics step;</item>
    /// <item>with every snapshot (R1134: a big match at 60 a second, about every second one - SkillsTurn) the host sends each
    /// client a skills packet: the busy pieces' states, the bishops' wires and the moments that client has not confirmed; a
    /// client writes the states into its puppets at once,
    /// plays the moments with the bodies (a measured playback delay), and draws its own press and aim at once;</item>
    /// <item>the host judges the pads (a promotion travels in the snapshot's piece) and the crown platform; the
    /// course state carries the pads, the race clock, the finishers and the winner (CFP2). When a team wins the
    /// host closes the room to new players (SteamSession.EndMatch), every PC shows the winner, loads its result
    /// scene, and from there leaves the match for the lobby (PawnRushResultFlow).</item>
    /// </list>
    ///
    /// R126 (mini-games v1.0, the 5-player test: "on every PC but the host, physics acted differently from what
    /// the screen showed"):
    /// <list type="bullet">
    /// <item>obstacles: the host runs them on the shared clock advanced with its physics steps and stamps that time
    /// into every snapshot; a client runs them at the stamp interpolated at the moment whose pawns it draws
    /// (HostObstacleClock, as the lab since R51). Before, a client drew the obstacles "now" and the pawns 100-200 ms
    /// ago, so a hammer was drawn hitting where the host's had long passed;</item>
    /// <item>only the host's obstacles push anyone (ObstacleClock.Authority; they pushed nobody anywhere before);</item>
    /// <item>the start bar sinks at the match's shared start on every PC (StartBar.ReleaseAtClock);</item>
    /// <item>the course state carries the host's time and each station's game block (CFP3; CFP4 adds the pads' choosers); a client applies it when
    /// its playback reaches that time, so gates, bridges, capstans and carried planks move with the bodies.</item>
    /// </list>
    ///
    /// R502 (host changes): every PC keeps each pawn's checkpoint from what its own physics sees (a client's puppets
    /// touch the same triggers), so a new host puts a fallen pawn back where the old host would have, not on the start
    /// square; a moment after taking over it also puts back whoever the old host had waiting in the water, a kill volume,
    /// an enemy team's zone or a long fall (Rearm).
    ///
    /// R508 (the match on sections): the lobby's 폰 러쉬 now loads PawnRush_Round, a PawnRushRound with a crown
    /// finish on the war room's goal. As the scene loads, before anything starts, this link builds the round from the
    /// match's number (PawnRushSections.MatchSeed: every PC draws the same sections and seeds, nothing is sent) and
    /// moves its start to the lobby's go once that is known (MatchCourse.StartAt). The course state names the round's
    /// stations (each mini-game section's white then black) and carries the sections' own state (ISectionNetPart:
    /// the guess bridge's squares, the tilting pads, the carriage yard's final gate). Course 01 still works the same
    /// way through MatchCourse (its draw and its pads).
    ///
    /// R1124 (bots that play): while the room's test rules are on, the host gives the match's bots the bot code's brains
    /// (MatchBotBrains.Race, SteamPawnRushLink.Bots.cs) once the race goes: they play through a player's door (SetInput)
    /// and this link stops standing them still. Without the bot code, or the rules off, the bots stand at the start as
    /// before. The crown still counts people only (Register's counts: !r.Bot).
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public sealed partial class SteamPawnRushLink : MonoBehaviour
    {
        const int Channel = 34;                 // 31 capsule motion, 32 lab, 33 sword fight
        // R306: the snapshots go on a schedule at the host's rate (SnapshotRate: 60 a second for a few players, else 30), the
        // course state at 30 whatever it; a client's input 60 times a second and at once when it changes (InputSendGate).
        // InputInterval: the input's timing before R306 ("-latencyBefore=12").
        const float InputInterval = 1f / 60f;
        const double StateInterval = 1.0 / 30;
        const float InputTimeout = .35f, SilenceTimeout = 12f, FallLimit = -40f;
        /// <summary>R306 [6]: a development build's switch for drawing this PC's pawn sooner, and its command-line form.</summary>
        const KeyCode OwnLeadKey = KeyCode.F7;
        const string OwnLeadArgument = "-ownLead";
        /// <summary>R508: a round's start until the lobby's go is known (s ahead on the obstacle clock). Under an hour:
        /// the yard's carriages take a start more than RoamingFleet.Leap away for a clock leap and set off at once.</summary>
        const double ProvisionalStart = 600;

        // This PC's own switches while a match plays the room's (Attach, OnDestroy): the fun test's (12-05) and 폰 러쉬 추가판's (R1257).
        static bool switchesKept, funTestOwn, plusOwn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            Attach();
        }

        static void OnScene(Scene scene, LoadSceneMode mode) => Attach();

        static void Attach()
        {
            var runtime = NetworkRuntime.Instance;
            if (runtime == null || runtime.Session == null || !runtime.Session.Started || runtime.Session.Match == 0) return;
            var session = runtime.Session;
            var course = FindFirstObjectByType<PawnRushCourse>();
            var round = course == null ? FindFirstObjectByType<PawnRushRound>() : null;
            var spawner = FindFirstObjectByType<PlaytestSpawner>(FindObjectsInactive.Include);
            if ((course == null && round == null) || spawner == null || FindFirstObjectByType<SteamPawnRushLink>() != null) return;
            // R508: the match's round, built here (the scene has loaded, nothing has started) from the match's number,
            // the same sections and seeds on every PC; its start is the lobby's go (ArmMatchStart), which comes after
            // every PC has loaded, so until then a start ProvisionalStart ahead holds the gates shut and the carriages
            // at home.
            // R703: the round's flow rules, as the room's manager set them (none in a room random matching found).
            PawnRushRules.Current = PawnRushRules.Decode(session.RoomRules);
            Debug.Log("[ChessFight] 폰 러쉬: 이번 판의 규칙 - " + PawnRushRules.Current);
            // R1117: the sections the room's manager picked (none in a room random matching found), pinned as the round
            // draws its sections - on every PC alike, and the entrance screen revealed them the same way.
            PawnRushCoursePicks.Current = session.PlayedCourse;
            Debug.Log("[ChessFight] 폰 러쉬: 방이 고른 구간 - " + PawnRushCoursePicks.Describe(PawnRushCoursePicks.Current));
            // R1124 follow-up: the bots' play types and levels the room's manager picked (the settings window's bot page),
            // on every PC, so whichever PC hosts the bots - now or after a handover - plays them (BotPlay reads it).
            BotSeatPicks.Current = session.RoomBotPicks;
            if (BotSeatPicks.Any(BotSeatPicks.Current)) Debug.Log("[ChessFight] 폰 러쉬: 방이 고른 봇 성격 - " + BotSeatPicks.Describe(BotSeatPicks.Current, false));
            // The room's mode decides on every PC of the match whether it is 폰 러쉬 추가판 (R1257, PawnRushPlus; the room's "plus",
            // written from the same mode, only while the mode reads empty for a moment) - the host decides the game, and what every PC
            // works out alike must agree. The old fun test (PawnRushFunTest) has no mode of its own any more: off in every match. This
            // PC's own switches come back with the match's end (OnDestroy).
            string roomMode = session.MatchMode?.Key;
            if (!switchesKept) { funTestOwn = PawnRushFunTest.On; plusOwn = PawnRushPlus.On; switchesKept = true; }
            PawnRushFunTest.On = false;
            PawnRushPlus.On = GameModes.PawnRush(roomMode) ? GameModes.PawnRushPlusMode(roomMode) : session.RoomPlus == 1;
            Debug.Log("[ChessFight] 폰 러쉬: " + (PawnRushPlus.On ? "추가판 (새 시제품이 켜진 판)" : "기본판"));
            // R965: every round plays the skill system (PawnRushRound raises it): the room's manager alone changes it in the
            // skill tree (a room a player made; nobody in a random match), the host sends it to everyone.
            Debug.Log("[ChessFight] 폰 러쉬: 스킬트리(F2) - " + (session.PrivateRoom ? "방장만 열고 바꾸며 모두에게 똑같이 적용" : "랜덤 매칭이라 기본 구성 그대로"));
            if (round != null)
            {
                // R543 (user 11-11: "몇 대 몇이냐에 따라 미니게임 규모를 정할거야"): the round is built for the size the
                // teams started with (the room's "seats", the same on every PC), so every PC builds the same mini-games
                // - the board, the towers, the statues, the king's road - for three to six a side. Until now a match's
                // round kept the scene's six.
                int teamSize = session.StartTeamSize;
                round.SetTeamSize(teamSize);
                int scale = MiniGameScale.Clamp(teamSize);   // one or two a side (a test) plays three a side's games
                Debug.Log($"[ChessFight] 폰 러쉬: 시작 인원 {teamSize} 대 {teamSize} - 미니게임은 {scale} 대 {scale} 규모로 만듭니다 (방 기록 seats \"{session.StartSeats}\").");
                round.BuildForMatch(PawnRushSections.MatchSeed(session.Match, session.RoomRound),
                                    session.StartAt > 0 ? session.StartAt : ObstacleClock.Now + ProvisionalStart);
            }
            var go = new GameObject("ChessFight Pawn Rush Net");
            SceneManager.MoveGameObjectToScene(go, (course != null ? course.gameObject : round.gameObject).scene);   // gone with the match scene
            var link = go.AddComponent<SteamPawnRushLink>();
            link.match = course != null ? MatchCourse.Of(course) : MatchCourse.Of(round);
            link.spawner = spawner;
        }

        sealed class Runner
        {
            public ulong Id;
            public int Team, Slot;
            public bool Bot;
            public RagdollPawn Pawn;
            public RagdollDriver Driver;
            // Where it comes back: on every PC (R502, OnCheckpoint), so a new host has it.
            public int Checkpoint = int.MinValue;
            public Vector3 RespawnAt;
            public Quaternion RespawnRotation;
            // Host only: when.
            public float RespawnTime = -1f;
            // Host only (R1149): where the takeover found it (null: flung since, and put back there once).
            public Vector3? TookAt;
            public Vector3 TookFacing;
            // Host only: the owner's latest input, the presses it has counted and those waiting for a physics step.
            public RagdollLabInput Input;
            public uint Sequence, ClientTimeMs;
            public float InputAt = -1f;
            public bool Synced, AckSet, InteractLatch;
            public byte Jumps, Shoves, Abilities, Abilities2, Skills, Abilities3;
            public int Jump, Shove, Ability, Ability2, Skill, Ability3;
            // R1227: the wheel's count taken, and the notches waiting for a physics step (the bishop's rope).
            public byte Wheels;
            public float Wheel;
            // R306: the newest input a physics step has played (the snapshots echo its send time), and when the first
            // input since then arrived.
            public uint PlayedTimeMs;
            public float PlayedAt = -1f;
            public double ArrivedAt = -1d;
            // The last promotion choice heard (R130: the lab input's pieceSeq).
            public byte PieceSeq;
            // Host only (R967): the last emote ask heard (the lab input's emoteSeq).
            public byte EmoteSeq;
            // Host only (R1183): what is left of this player's emotes, skill-tree changes and ways back.
            public AskBudget EmoteAsks, LoadoutAsks, UnstuckAsks;
            public ushort EventAck;
            // Host only (R525): the last mini-game cheat press heard from this player (TypeDevClear's number).
            public byte DevClearSeq;
            // Host only (R529): the last flight cheat press heard from this player (TypeDevFly's number).
            public byte DevFlySeq;
            // R786 (SteamPawnRushLink.Unstuck.cs): host only - how long it has pushed without getting anywhere, the last
            // ask heard, when it last went back, and the way back waiting (when, where).
            public readonly StuckWatch Stuck = new StuckWatch();
            public byte UnstuckSeq;
            public float UnstuckUsed = -1f, UnstuckTime = -1f;
            public Vector3 UnstuckAt;
            public Quaternion UnstuckRotation;
            // JY-skill-lab: the number of this player's last change to the skill loadout taken.
            public byte LoadoutSeq;
            // R1260: the number of its rook's last ask taken (SteamPawnRushLink.RookBlocks.cs).
            public byte RookSeq;
        }

        // What the match runs on (R508): course 01 or a section round.
        MatchCourse match;
        bool matchStartSet;
        // R514: this PC's stamina bar (the offline playtest's, which a match switches off).
        MatchStaminaBar staminaBar;
        PlaytestSpawner spawner;
        NetworkRuntime runtime;
        SteamSession session;
        RagdollPawn prefab;
        OrbitCamera orbit;
        // R697 (the user 2026-11-17: "3단계 진행"): a spectator - a room member in a spectator's seat, not on the
        // roster. It has no pawn: the host sends it what the players get, it answers with what it has heard (so the
        // skills' moments reach it once), and its camera follows a player it picks (left / right or A / D).
        // R1134: and when it was last heard, with the share of the snapshots it missed (Heard).
        sealed class Watcher { public ushort EventAck; public bool AckSet; public float HeardAt = -1f; public byte LossPercent; }
        readonly Dictionary<ulong, Watcher> watchers = new Dictionary<ulong, Watcher>();
        readonly List<Runner> watchOrder = new List<Runner>();
        ulong watchId;
        readonly List<PawnRushWatchBar.Seat> watchSeats = new List<PawnRushWatchBar.Seat>();
        bool Spectating => !session.Roster.ContainsKey(session.Self);
        IMoveInputSource controls;
        Material white, black;
        bool authority;
        // The host this PC follows, to notice a change of it on every PC (R295, SetAuthority).
        readonly HostWatch hostWatch = new HostWatch();
        // R502: when a new host looks for the respawns the old one had waiting (Rearm), -1 when it does not.
        float rearmAt = -1f;
        const float RearmDelay = .3f;
        Callback<SteamNetworkingMessagesSessionRequest_t> requests;
        CrownFinish finish;

        readonly Dictionary<ulong, Runner> runners = new Dictionary<ulong, Runner>();
        readonly Dictionary<ICharacterDriver, Runner> byDriver = new Dictionary<ICharacterDriver, Runner>();
        readonly Dictionary<RagdollPawn, Runner> byPawn = new Dictionary<RagdollPawn, Runner>();
        readonly List<ulong> gone = new List<ulong>();
        // R538: the seats of players who are away (a match keeps a leaver's seat for them alone, SteamSession): the
        // checkpoint each had reached and the piece it was, by seat (SkillWire.Ref). Kept on every PC - from its own
        // runner when the player leaves, or from the host's course state (a PC that was away itself then) - so
        // whoever hosts when the player comes back puts them there.
        struct AwaySeat { public int Checkpoint; public PieceKind Piece; }
        readonly Dictionary<byte, AwaySeat> away = new Dictionary<byte, AwaySeat>();
        // The course's checkpoints, found once (the round is built before anyone runs).
        Checkpoint[] checkpoints;
        // The host's seat table (PawnRushNetState.Seat*): what it sent last, and how many more states carry it.
        int sentSeats, seatRepeats;
        const int SeatEvery = 15, SeatRepeat = 3;
        readonly IntPtr[] incoming = new IntPtr[64];
        // Every message read into one reused array of its length (R297): nothing here keeps one past its turn.
        readonly PacketPool inbound = new PacketPool(RagdollNetProtocol.MaxBytes);
        readonly Dictionary<ulong, RagdollPose> poses = new Dictionary<ulong, RagdollPose>();
        readonly Dictionary<ulong, int> snaps = new Dictionary<ulong, int>();
        readonly List<RagdollPose> outgoing = new List<RagdollPose>();
        readonly List<RagdollSnapshot> buffer = new List<RagdollSnapshot>();
        readonly Stack<RagdollSnapshot> spare = new Stack<RagdollSnapshot>();
        readonly RagdollPose blend = new RagdollPose();
        readonly PawnRushNetState state = new PawnRushNetState(), received = new PawnRushNetState();
        uint tick, stateTick, inputSequence, lastPose, lastState;
        float sentAt, inputAt;
        // R306 [1] [2] [5]: the host's snapshot and course state schedules and its rate, a client's input gate and the
        // input it last sent.
        SendSchedule snapshotSchedule, stateSchedule;
        double snapshotInterval = SnapshotRate.Normal;
        // R1134: big matches at 60 snapshots a second. ownBudget: this match can go at 60 only by Pawn Rush's own budget (by
        // the shared one it goes at 30: 4 v 4 to 6 v 6, four people and eight bots, a watched 3 v 3) - then it does from the
        // shared start on, once lineTrial has shown that this PC's line has the room and while fastGuard, reading the players'
        // links at guardReadAt, finds no fault with it. bundled: this tick goes at 60, each player's messages in one packet.
        // Such a match also sends to another player first every tick (Receiver), and at 60 the skills and the course state by
        // turns (skillsTurn), at 30 the two of them in one packet.
        readonly FastSnapshotGuard fastGuard = FastSnapshotGuard.ForPawnRush();
        readonly LineTrial lineTrial = new LineTrial();
        readonly List<LinkLoad> linkLoads = new List<LinkLoad>();
        readonly List<ulong> receivers = new List<ulong>();
        double guardReadAt;
        bool ownBudget, bundled;
        SkillsTurn skillsTurn;
        // The trial's copies: how many, of the last snapshot's bytes, and when they go out (halfway to the next snapshot).
        int copies;
        byte[] copied;
        double copiesAt;
        // R1134: this PC's sending as the host, for one line of Player.log at its end (NoteSending): the seconds of the match
        // it hosted, those at 60, and its bytes a second - all together and the most.
        int hostSeconds, fastSeconds, sentMost;
        long sentSum;
        InputSendGate inputGate;
        RagdollLabInput lastSent;
        // R306 [3]: the frame whose packets were read (the host reads in the frame's first physics step).
        int receivedFrame = -1;
        // R306 [0]: the host's inputs' wait from arriving to a physics step playing them, a client's presses timed, and
        // how the packets go (read once a second).
        readonly LatencyAverage applyWait = new LatencyAverage(64);
        readonly PressTimer presses = new PressTimer();
        string routeLine = "";
        // R521: the same routes as numbers, and the players the host's last snapshot went to (the metrics box's card).
        RouteSummary routes = RouteSummary.None;
        int snapshotReceivers;
        // R306 [6] (HOST_AUTHORITY P3): this PC's own pawn drawn the lost-snapshot margin sooner (PlaybackDelay.LeadMs),
        // and the obstacles with it - a development build's A/B switch, off unless F7 or -ownLead turns it on.
        bool ownLead;
        double ownLeadMs;
        static LatencyBefore Before => LatencyTest.Before;
        // A client: how long the host has been silent (R295: from its first packet in this scene or the shared start).
        readonly HostSilence hostSilence = new HostSilence();
        float enteredAt;   // R1134: when this scene was up, and whether a host was heard in it (OverWithoutUs)
        bool heardHost;
        double playback;
        // R1134: at 60 snapshots a second it covers a host that keeps stopping and a line that holds them back, once they run
        // (PlaybackDelay.RidesStops, ReceiveSnapshot) - in a match the shared budget sends at 30 (bigMatch, UpdateStats).
        readonly PlaybackDelay delay = new PlaybackDelay();
        bool bigMatch;
        float roundTripMs;
        // R297: the match's metrics box (NetMetricsOverlay, a development build, F3): what went out and came in, a second.
        int sentBytes, receivedBytes, snapshotsOut, snapshotsIn, snapshotBytesLast;
        int sentRate, receivedRate, snapshotOutRate, snapshotInRate;
        float statsAt;
        // R297: a development build's autopilot (-autopilot, AutoPilot) plays this PC's pawn.
        AutoPilot pilot;

        // A client's own presses, counted (D-S7), and the rest of its input waiting for the next send.
        RagdollLabInput pending;
        byte myJumps, myShoves, myAbilities, myAbilities2, mySkills, myAbilities3;
        WheelCount myWheel;
        bool grabWasDown, useWasDown;

        // The skills (R125, as LabNetLink R111).
        readonly SkillEventLog eventLog = new SkillEventLog();
        readonly SkillEventInbox inbox = new SkillEventInbox();
        readonly SkillWirePacket skillOut = new SkillWirePacket(), skillIn = new SkillWirePacket();
        readonly List<SkillWireEvent> eventBatch = new List<SkillWireEvent>();
        readonly List<SkillWireEvent> eventQueue = new List<SkillWireEvent>();
        readonly Dictionary<ushort, SkillTripwire> remoteWires = new Dictionary<ushort, SkillTripwire>();
        readonly HashSet<ushort> seenWires = new HashSet<ushort>();
        readonly HashSet<RagdollPawn> seenStates = new HashSet<RagdollPawn>();
        readonly List<ushort> goneWires = new List<ushort>();
        // R1134: the seat lookups the skills' packets are written and read with, made once (Awake), not for each piece in each.
        Func<RagdollPawn, byte> refOf;
        Func<byte, RagdollPawn> pawnOf;
        uint lastSkillsTime;
        bool skillsApplied, replaying, ended;

        // The obstacle clock (R126): the shared clock the runtime set, advanced with the physics steps on the host,
        // the host's stamps on a client.
        Func<double> sharedClock;
        const double StrangeClock = 600;   // R1183 (s)
        readonly HostObstacleClock hostObstacles = new HostObstacleClock();
        double obstacleOffset;
        bool obstacleSynced, startBarSet;

        // Course states waiting for the playback to reach their host time (a client), oldest first.
        readonly List<PawnRushNetState> stateQueue = new List<PawnRushNetState>();
        readonly Stack<PawnRushNetState> statePool = new Stack<PawnRushNetState>();

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            Live = this;   // R1116: the play recorder's way in (SteamPawnRushLink.Record.cs)
            runtime = NetworkRuntime.Instance;
            session = runtime.Session;
            hostSilence.Enter(enteredAt = Time.realtimeSinceStartup);
            refOf = RefOf;
            pawnOf = PawnOf;
            requests = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(c =>
            {
                if (session.IsPeer(c.m_identityRemote.GetSteamID64())) SteamPeer.Accept(session, ref c.m_identityRemote);
            });
        }

        void Start()
        {
            prefab = spawner.CharacterPrefab != null ? spawner.CharacterPrefab.GetComponent<RagdollPawn>() : null;
            orbit = spawner.Orbit != null ? spawner.Orbit : FindFirstObjectByType<OrbitCamera>();
            if (prefab == null)
            {
                Debug.LogError("[PawnRush] 경기용 래그돌 프리팹이 없습니다 (PlaytestSpawner의 캐릭터 프리팹).");
                enabled = false;
                return;
            }
            // JY 11-12 ("팀 구분은 체스처럼 흑/백으로"): white is the pawn's own material, black the black set's pawn
            // (Resources/PieceModels/Black/Pawn: a lighter charcoal with the same eyes); a dark slate tint only if that
            // is missing. A tint darkened the whole pawn, its eyes and blush with it.
            white = new Material(prefab.skin.sharedMaterial);
            var blackSet = Resources.Load<Material>("PieceModels/Black/Pawn");
            black = blackSet != null ? new Material(blackSet) : new Material(prefab.skin.sharedMaterial) { color = new Color(.15f, .18f, .24f) };
            controls = MoveInputSources.Create();
            controls.Enable();
            authority = session.IsHost;
            hostWatch.Changed(session.Host, authority);
            MiniGameBase.Remote = !authority;
            finish = match != null ? match.Finish : null;
            if (finish != null)
            {
                finish.Authority = authority;
                finish.Decided += OnDecided;
            }
            if (PawnRushCourseSkills.Current != null) PawnRushCourseSkills.Current.Online = true;
            // JY-skill-lab: the developers' skill tree goes over the match (the loadout from the host, the changes to it).
            loadoutAskSeq = (byte)UnityEngine.Random.Range(1, 255);
            HookLoadout();
            // The obstacle clock: this link's from now on (MatchObstacleTime), the runtime's shared one underneath.
            sharedClock = ObstacleClock.Source ?? (() => Time.timeAsDouble);
            SyncObstacleClock();
            ObstacleClock.Use(MatchObstacleTime);
            ObstacleClock.Authority = authority;
            // The mini-games name pawns by their roster seat on the wire.
            MiniGameBase.SeatOf = d => d != null && byDriver.TryGetValue(d, out var r) ? RefOf(r) : MiniGameBase.NoSeat;
            MiniGameBase.DriverOf = seat =>
            {
                var pawn = PawnOf(seat);
                return pawn != null && byPawn.TryGetValue(pawn, out var r) ? r.Driver : null;
            };
            // R130: a client's promotion choice rides its input (pieceAsk / pieceSeq) to the host.
            PromotionChooser.Asked = authority ? null : (Action<PieceKind>)AskPiece;
            Checkpoint.Reached += OnCheckpoint;
            KillVolume.Entered += OnKill;
            FallDistanceRespawn.Fell += OnFell;
            WaterZone.Entered += OnWater;
            TeamZone.Intruded += OnIntruded;
            RagdollPawn.SkillFx += OnPawnRushFx;
            RagdollPawn.SkillFx += OnRecordFx;
            // R514: this PC's stamina, the bar the offline playtest shows (the playtest is off in a match); on once the race goes.
            staminaBar = gameObject.AddComponent<MatchStaminaBar>();
            staminaBar.enabled = false;
            SyncRoster();
            NetMetricsOverlay.Attach(gameObject, CurrentMetrics);
            if (Debug.isDebugBuild && AutoPilot.Requested(Environment.GetCommandLineArgs(), session.Self, out uint seed))
                pilot = new AutoPilot(seed);
            ownLead = Debug.isDebugBuild && Array.IndexOf(Environment.GetCommandLineArgs(), OwnLeadArgument) >= 0;
            StartLine();   // R1225
            StartRunOn();   // R1228
        }

        /// <summary>R297: the numbers of the match's metrics box (NetMetricsOverlay).</summary>
        NetMetrics CurrentMetrics() => new NetMetrics
        {
            Host = authority, Players = runners.Count, SentBytes = sentRate, ReceivedBytes = receivedRate,
            SnapshotBytes = snapshotBytesLast, SnapshotsSent = snapshotOutRate, SnapshotsReceived = snapshotInRate,
            RoundTripMs = roundTripMs, PlaybackDelayMs = delay.Milliseconds, LossShare = delay.LossShare,
            Piloted = pilot != null, PilotSeed = pilot != null ? pilot.Seed : 0u,
            SnapshotRateTarget = (int)Math.Round(1d / snapshotInterval), JitterMs = delay.JitterMs, IntervalMs = delay.IntervalMs,
            ApplyWaitMs = applyWait.Average, Answered = presses.Answered.Average, AnsweredLast = presses.Answered.Last,
            Seen = presses.Seen.Average, PressesTimed = presses.Seen.Count, PressesLost = presses.Lost, Route = routeLine,
            OwnLead = authority ? "" : ownLead ? $"내 폰 먼저 그리기 (P3, F7): 켜짐 · {ownLeadMs:F1} ms 먼저 (장애물도 내 폰 시각)"
                                                : "내 폰 먼저 그리기 (P3, F7): 꺼짐",
            Receivers = snapshotReceivers, Routes = routes, RunOn = RunOnLine(),
        };

        void UpdateStats()
        {
            if (Time.realtimeSinceStartup < statsAt) return;
            statsAt = Time.realtimeSinceStartup + 1f;
            sentRate = sentBytes;
            receivedRate = receivedBytes;
            snapshotOutRate = snapshotsOut;
            snapshotInRate = snapshotsIn;
            sentBytes = receivedBytes = snapshotsOut = snapshotsIn = 0;
            // To how many PCs the host sends (ListReceivers): people, not the bots it runs itself.
            int people = 0;
            foreach (var id in session.Roster.Keys) if (id != session.Host && !BotIdentity.IsBot(id)) people++;
            foreach (var id in session.Spectators) if (id != session.Host && !session.Roster.ContainsKey(id)) people++;
            bigMatch = SnapshotRate.Interval(people, runners.Count) >= SnapshotRate.Normal;
            if (authority && !ended && Started())   // R1134: for NoteSending
            {
                hostSeconds++;
                if (snapshotInterval < SnapshotRate.Normal) fastSeconds++;
                sentSum += sentRate;
                sentMost = Math.Max(sentMost, sentRate);
            }
            if (Recording)   // R1225
                record.Second(new LineSecond
                {
                    Host = authority, TripMs = roundTripMs, DelayMs = delay.Milliseconds, Snapshots = authority ? snapshotOutRate : snapshotInRate,
                    Target = authority ? (int)Math.Round(1d / snapshotInterval) : NetHealth.TargetFromInterval(delay.IntervalMs),
                    SentBytes = sentRate, ReceivedBytes = receivedRate, Fake = fakeProfile.ToString(), RunOn = runOn.Count,
                });
            // R306 [0]: straight or through Steam's relays (a development build's metrics box).
            routes = Debug.isDebugBuild ? SteamRoute.Summary(session) : RouteSummary.None;
            routeLine = Debug.isDebugBuild ? SteamRoute.Line(session, routes) : "";
            // R1100: the performance line (settings → 정보 표시): Steam's ping to the PC running the match and the snapshots
            // lost - neither on that PC itself.
            int ping = -1;
            if (!authority && PerfLine.WantsPing && session.Match != 0 && SteamRoute.Read(session.Host, out _, out int ms)) ping = ms;
            PerfLine.Report(authority, ping, authority ? -1d : delay.LossShare);
        }

        // R736: this player's match record. Armed once the match has started with this player seated (a spectator has
        // none); the race's end writes it (CrownFinish), and the link going away before that writes "나감".
        void NoteRecord()
        {
            if (Spectating || !Started() || !runners.TryGetValue(session.Self, out var me)) return;
            // R745: with whether it is a ranked match (the room's word, the same on every PC), and the "나감" held from now.
            // R1017, R1257: 폰 러쉬 추가판's matches are recorded as 폰 러쉬's and never ranked (as Sword Fight's versions).
            // R1052: a room a player made's match is counted apart and never left as "탈주"; its round tells it from the
            // room's next match.
            MatchRecords.Arm(session.Match, GameModes.KingRush.Key,
                             session.RankedMatch && !GameModes.PawnRushPlusMode(session.MatchMode?.Key), session.PrivateRoom, session.RoomRound);
            MatchRecords.Running(session.StartAt > 0 ? SteamUtils.GetServerRealTime() - session.StartAt : double.NaN);   // R1183
            int ours = 0, theirs = 0;
            foreach (var r in runners.Values) { if (r.Team == me.Team) ours++; else theirs++; }
            MatchRecords.Note(me.Pawn != null ? me.Pawn.Piece : PieceKind.Pawn, ours, theirs);
        }

        // R742: this player's skill uses, dives and grabs for the match record's detail. Every PC sees each moment once
        // (the host where it happens, a client as the host's moment is played back to it).
        void OnRecordFx(SkillFxEvent e)
        {
            var log = MatchRecords.Log;
            if (log == null || e.by == null || !runners.TryGetValue(session.Self, out var me) || me.Pawn != e.by) return;
            switch (e.kind)
            {
                case SkillFxKind.CourseDive: log.Dives++; break;
                case SkillFxKind.CourseGrab: if (e.count == 0) log.Grabs++; break;   // count 1, 2: the held pawn's '뿍' and the ledge's '톡탁', not grabs
                case SkillFxKind.QueenBlast:
                case SkillFxKind.RookThrow:
                case SkillFxKind.BishopRopeThrow:
                case SkillFxKind.KnightLeap:
                case SkillFxKind.PawnStep:
                case SkillFxKind.KingCall:
                    log.Skills++;
                    break;
            }
        }

        void OnDestroy()
        {
            if (Live == this) Live = null;
            EndLine();   // R1225
            NoteSending();   // R1134
            DropBotBrains();   // R1124
            MatchRecords.Abandon();
            requests?.Dispose();
            controls?.Disable();
            Checkpoint.Reached -= OnCheckpoint;
            KillVolume.Entered -= OnKill;
            FallDistanceRespawn.Fell -= OnFell;
            WaterZone.Entered -= OnWater;
            TeamZone.Intruded -= OnIntruded;
            RagdollPawn.SkillFx -= OnPawnRushFx;
            RagdollPawn.SkillFx -= OnRecordFx;
            if (finish != null) finish.Decided -= OnDecided;
            // R704: the room's flow rules end with its match (an offline course after it plays the game as it was).
            PawnRushRules.Current = default;
            PawnRushCoursePicks.Current = 0;   // R1117: and its course picks
            BotSeatPicks.Current = "";          // R1124 follow-up: and its bot picks
            // This PC's own switches again (the room's played the match).
            if (switchesKept)
            {
                switchesKept = false;
                PawnRushFunTest.On = funTestOwn;
                PawnRushPlus.On = plusOwn;
            }
            if (PawnRushCourseSkills.Current != null)
            {
                PawnRushCourseSkills.Current.LoadoutAsk = null;
                PawnRushCourseSkills.Current.LoadoutManager = null;
            }
            Course01Playtest.NetworkDriver = null;
            SectionPlaytest.NetworkDriver = null;
            MiniGameBase.LocalDriver = null;
            MissionStation.LocalTeam = Teams.White;
            MiniGameBase.Remote = false;
            PromotionChooser.Asked = null;
            MiniGameBase.SeatOf = null;
            MiniGameBase.DriverOf = null;
            if (sharedClock != null) ObstacleClock.Use(sharedClock);
            ObstacleClock.Authority = true;
            MatchPieces.Clear();
            // Do not close the peer sessions: the lobby's motion transport owns them.
        }

        // ------------------------------------------------------------------ roster

        float nextNameRefresh;
        void SyncRoster()
        {
            bool refreshNames = Time.unscaledTime >= nextNameRefresh;
            if (refreshNames) nextNameRefresh = Time.unscaledTime + 1f;
            gone.Clear();
            foreach (var id in runners.Keys) if (!session.Roster.ContainsKey(id)) gone.Add(id);
            foreach (var id in gone) Remove(id);
            foreach (var e in session.Roster)
            {
                if (!runners.TryGetValue(e.Key, out var runner)) Spawn(e.Key, Mathf.Clamp(e.Value.Team, 0, 1), Mathf.Max(0, e.Value.Slot));
                else if (refreshNames) runner.Pawn.DisplayName = session.Name(e.Key);
            }
        }

        void Spawn(ulong id, int team, int slot)
        {
            SpawnSpot(team, slot, out var at, out var rotation);
            // R538 (user 11-10: "나간 사람만 돌아올 수 있어야 하며 나간 시점의 구간의 체크포인트에서 시작되어야 해"): a player who
            // comes back starts where its seat left off - on the checkpoint it had reached when it left, the spot a fall
            // would have put it back on - and as the piece it was. A seat nobody has left starts on the start square.
            int reached = int.MinValue;
            var piece = PieceKind.Pawn;
            if (away.TryGetValue(SkillWire.Ref(team, slot), out var was))
            {
                away.Remove(SkillWire.Ref(team, slot));
                piece = was.Piece;
                if (CheckpointSpot(was.Checkpoint, team, slot, out var spot, out var facing)) { reached = was.Checkpoint; at = spot; rotation = facing; }
            }
            var stand = authority && reached != int.MinValue ? FreeSpot.Near(at) : at;   // R1149 (the start's spots are the course's own)
            var pawn = Instantiate(prefab, stand + Vector3.up * .02f, rotation);
            string name = session.Name(id);
            pawn.name = name;
            pawn.DisplayName = name;
            pawn.Team = team;
            pawn.IsSelf = id == session.Self;
            if (!BotIdentity.IsBot(id)) CourtAppearance.Bind(pawn, pawn.IsSelf, id);   // R1135: the spray it wears (꾸미기)
            MatchNameplate.Attach(pawn);
            SpeakingPiece.Attach(pawn, id);
            pawn.skin.sharedMaterial = team == Teams.White ? white : black;
            var driver = pawn.GetComponent<RagdollDriver>();
            if (driver == null) driver = pawn.gameObject.AddComponent<RagdollDriver>();
            // R1098: the 8 m drop rule on every pawn, as on every PC's - it measures only where a section has put it (the
            // clock tower; FallDistanceRespawn.Cover), and only the host's report puts the pawn back (CheckRespawn).
            if (pawn.GetComponentInChildren<FallDistanceRespawn>() == null) pawn.gameObject.AddComponent<FallDistanceRespawn>();
            driver.Teleport(stand, rotation);
            if (!authority) pawn.SetNetworkPuppet(true);
            var r = new Runner { Id = id, Team = team, Slot = slot, Bot = BotIdentity.IsBot(id), Pawn = pawn, Driver = driver,
                                 Checkpoint = reached, RespawnAt = at, RespawnRotation = rotation };
            runners[id] = r;
            byDriver[driver] = r;
            byPawn[pawn] = r;
            if (piece != PieceKind.Pawn) pawn.SetPiece(piece);
            if (finish != null) finish.Register(driver, team, name, counts: !r.Bot, self: id == session.Self, seat: RefOf(r), host: id == session.Host);
            if (id == session.Self)
            {
                Course01Playtest.NetworkDriver = driver;
                Course01Playtest.NetworkTeam = team;
                SectionPlaytest.NetworkDriver = driver;
                SectionPlaytest.NetworkTeam = team;
                // Whose fanfare is loud, whose aiming arc shows (R508: the match's own pawn, as the playtests do offline).
                MissionStation.LocalTeam = team;
                MiniGameBase.LocalDriver = driver;
                if (staminaBar != null)
                {
                    staminaBar.Follow(driver);
                    staminaBar.Piece = () => runners.TryGetValue(session.Self, out var me) && me.Pawn != null ? me.Pawn.Piece : PieceKind.Pawn;
                    staminaBar.Team = () => runners.TryGetValue(session.Self, out var me) && me.Pawn != null ? me.Pawn.Team : 0;
                }
                if (PawnRushCourseSkills.Current != null) PawnRushCourseSkills.Current.Local = pawn;
                if (orbit != null) orbit.Follow(driver.FollowTarget, pawn.transform, rotation * Vector3.forward);
            }
        }

        void Remove(ulong id)
        {
            if (!runners.TryGetValue(id, out var r)) return;
            // R1134: its skills end first, while every PC still knows whose they are: a wall it was building stands its own few
            // seconds instead of a minute (and stops growing on the other PCs), and whoever it held, called or tied is let go.
            if (authority && r.Pawn != null && r.Pawn.PawnRushSkills != null)
            {
                try { r.Pawn.ResetSkill(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            // R538: the seat stays that player's - where it had got to and what it was, for when it comes back.
            if (!r.Bot) away[RefOf(r)] = new AwaySeat { Checkpoint = r.Checkpoint, Piece = r.Pawn != null ? r.Pawn.Piece : PieceKind.Pawn };
            BotSeatGone(id);   // R1124: before its pawn goes (SteamPawnRushLink.Bots.cs)
            runners.Remove(id);
            byDriver.Remove(r.Driver);
            if (r.Pawn != null) byPawn.Remove(r.Pawn);
            poses.Remove(id);
            snaps.Remove(id);
            fastGuard.Forget(id);   // R1134
            runOn.Forget(id);   // R1228
            if (finish != null) finish.Unregister(r.Driver);
            if (r.Pawn != null) Destroy(r.Pawn.gameObject);
        }

        // R538: where a seat comes back on the checkpoint of this order (its own team's, or a shared one): the same
        // spot a fall puts it back on (OnCheckpoint). False when it has reached none, or the course has no such one.
        bool CheckpointSpot(int order, int team, int slot, out Vector3 at, out Quaternion rotation)
        {
            at = default; rotation = Quaternion.identity;
            if (order == int.MinValue) return false;
            // Twice at most: the checkpoints found before, then the course looked over again (a round built since).
            for (int pass = 0; pass < 2; pass++)
            {
                if (checkpoints == null || pass == 1)
                    checkpoints = FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (var checkpoint in checkpoints)
                {
                    if (checkpoint == null || checkpoint.Order != order) continue;
                    var spots = checkpoint.GetComponent<CourseCheckpoint>();
                    if (spots != null && !spots.Shared && spots.Team != team) continue;
                    at = spots != null && spots.SpotCount > 0 ? spots.SpotWorld(slot % spots.SpotCount) : checkpoint.RespawnPosition;
                    rotation = checkpoint.transform.rotation;
                    return true;
                }
            }
            return false;
        }

        // R538: a seat's checkpoint as the host has it, on a PC whose own physics did not see it reached (it was away,
        // or its puppet skipped the trigger): never back to an earlier one.
        void TakeCheckpoint(Runner r, int order)
        {
            if (order <= r.Checkpoint || !CheckpointSpot(order, r.Team, r.Slot, out var at, out var rotation)) return;
            r.Checkpoint = order;
            r.RespawnAt = at;
            r.RespawnRotation = rotation;
        }

        // The start square's spot for this team and slot (six a team, built by the course), else the spawner.
        void SpawnSpot(int team, int slot, out Vector3 at, out Quaternion rotation)
        {
            foreach (var point in FindObjectsByType<SpawnPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (point.Team != team || point.Index != slot % 6) continue;
                at = point.transform.position;
                rotation = point.transform.rotation;
                return;
            }
            at = spawner.transform.position + new Vector3((team == Teams.White ? -1f : 1f) * (2f + slot % 3 * 2f), 0f, -(slot / 3) * 4f);
            rotation = spawner.transform.rotation;
        }

        // A piece by its roster place (one byte on the wire: the roster is the same on every PC).
        static byte RefOf(Runner r) => r != null ? SkillWire.Ref(r.Team, r.Slot) : SkillWire.None;

        byte RefOf(RagdollPawn pawn) => pawn != null && byPawn.TryGetValue(pawn, out var r) ? RefOf(r) : SkillWire.None;

        RagdollPawn PawnOf(byte reference)
        {
            if (reference == SkillWire.None) return null;
            SkillWire.Place(reference, out int team, out int slot);
            foreach (var r in runners.Values)
                if (r.Team == team && r.Slot == slot) return r.Pawn;
            return null;
        }

        // ------------------------------------------------------------------ host change

        // The host changed, or this PC's role in it (R295: on every PC, hostWatch; it used to run only on the two PCs
        // whose roles swapped, and a third PC kept the old host's numbers and dropped the new host's course states and
        // skills as old ones, so its race clock, pads and skills stood still). Every PC starts the stream from the host
        // over; the new host carries on the old one's numbering.
        void SetAuthority(bool host)
        {
            NoteSending();   // R1134: while the guard still has the reason
            // R504: the obstacle time this PC showed as the host, for HostObstacleClock.Hold below.
            bool wasHost = authority;
            double shownObstacles = HostObstacleTime();
            authority = host;
            MiniGameBase.Remote = !host;
            ObstacleClock.Authority = host;
            // JY-skill-lab: the skill loadout is the new host's to send (from the one it last heard), everyone else's to
            // hear afresh; changes are asked of whoever hosts now.
            if (host) loadoutRev = loadoutHeard;
            loadoutSent = -1;
            loadoutHeard = 0;
            if (host) prayerNumber = prayerHeard;   // R1251: the new host goes on with the list it was told
            prayerKnown = false;
            prayerLast = 6;
            PrayerThings.Follows = !host;
            // R1149: what the manager asked of the host that is gone may have gone with it, and the match was played on the game's
            // loadout to its end: the new one is asked again (what it has already changes nothing).
            var course = PawnRushCourseSkills.Current;
            if (managerReplayed && course != null && course.PlaysOwn && sharedClock() <= SharedStart + ReplayAgain) managerReplayed = false;
            HookLoadout();
            // R1134: the promotion's cards answer to whoever hosts now (set at the start alone, the old host's own click went
            // nowhere and the new host's waited for a host that was itself).
            PromotionChooser.Asked = host ? null : (Action<PieceKind>)AskPiece;
            // R1134: the walls standing on the course go on every PC: only the old host's were solid, so the pictures left stopped
            // nobody (one being built stood up to a minute).
            foreach (var wall in PawnRushKitWall.All) if (wall != null) wall.Break();
            if (finish != null) finish.Authority = host;
            if (host)
            {
                // The newest pose, not the drawn one (the playback delay behind), and the skills from where they were.
                if (buffer.Count > 0)
                {
                    var newest = buffer[buffer.Count - 1];
                    for (int i = 0; i < newest.count; i++)
                    {
                        var pose = newest.At(i);
                        if (runners.TryGetValue(pose.id, out var r) && r.Pawn != null) r.Pawn.ApplyNetworkPose(pose);
                    }
                }
                foreach (var r in runners.Values)
                    if (r.Pawn != null)
                    {
                        r.Pawn.SetNetworkPuppet(false);
                        r.Pawn.AdoptSkillNet();
                        r.TookAt = r.Pawn.Hips.position;
                        r.TookFacing = r.Pawn.Facing;
                    }
                tookOverAt = Time.time;
                ushort highest = 0;
                foreach (var pair in remoteWires)
                {
                    if (pair.Value == null) continue;
                    pair.Value.Adopt();
                    if (pair.Key > highest) highest = pair.Key;
                }
                SkillTripwire.ReserveIds(highest);
                remoteWires.Clear();
                SkillRope.TakeOver();   // R1250: the bishops' tied ropes lie on
                RookBlocksHost(true);   // R1260: the rooks' blocks stand on
                // R1134: never under this PC's own numbers - hosting again before it heard the host in between, it began at 1,
                // and whoever had missed the change waited until the numbers passed the old ones.
                tick = Math.Max(tick, lastPose);
                stateTick = Math.Max(stateTick, lastState);
            }
            else
            {
                RagdollPawn.ResetSetThree();   // R1134: no puddle of its own hosting waits here for the next time
                foreach (var r in runners.Values) if (r.Pawn != null) r.Pawn.SetNetworkPuppet(true);
                foreach (var wire in SkillTripwire.LiveWires)
                {
                    if (wire == null || wire.Remote) continue;
                    wire.Yield();
                    remoteWires[wire.NetId] = wire;
                }
                SkillRope.HandOver();
                RookBlocksHost(false);
                lastPose = lastState = 0;
            }
            while (buffer.Count > 0) { spare.Push(buffer[0]); buffer.RemoveAt(0); }
            foreach (var r in runners.Values)
            {
                r.InputAt = r.PlayedAt = -1f;
                r.ArrivedAt = -1d;
                r.Sequence = 0;
                r.RespawnTime = -1f;
                r.Synced = r.AckSet = false;
                r.UnstuckTime = -1f;   // R786: the way back waiting went with the old host, like its respawns
                r.Stuck.Reset();
                r.Jump = r.Shove = r.Ability = r.Ability2 = r.Skill = r.Ability3 = 0;
                r.Wheel = 0f;
            }
            pending = default;
            snapshotSchedule.Reset();
            stateSchedule.Reset();
            snapshotInterval = SnapshotRate.Normal;
            fastGuard.Reset();   // R1134: another PC's line now
            lineTrial.Reset();
            guardReadAt = 0d;
            copies = 0;
            copied = null;
            ownBudget = false;
            skillsTurn.Reset();
            inputGate.Reset();
            lastSent = default;
            presses.Reset();
            applyWait.Clear();
            // R504: the obstacles never step back at a host change (HostObstacleClock: that shakes anyone standing on a
            // platform). Clearing the clock here moved them 100-200 ms back on every client and on the old host: the new
            // host's first snapshot is drawn the playback delay behind. A client keeps its clock, which holds still until
            // the new stream passes it; a host that became a client holds from the time it showed.
            if (wasHost && !host) hostObstacles.Hold(shownObstacles, Time.timeAsDouble);
            obstacleSynced = false;
            while (stateQueue.Count > 0) { statePool.Push(stateQueue[0]); stateQueue.RemoveAt(0); }
            eventLog.Clear();
            inbox.Clear();
            eventQueue.Clear();
            skillsApplied = false;
            playback = 0d;
            runOn.NewHost(!host);   // R1228
            roundTripMs = 0f;
            delay.Reset();
            hostSilence.Enter(Time.realtimeSinceStartup);
            // R502: the respawns waiting on the old host went with it (only a host schedules them); a moment from now,
            // once this PC's own physics has moved the bodies on from the newest pose, Rearm finds them again.
            rearmAt = host ? Time.time + RearmDelay : -1f;
        }

        // ------------------------------------------------------------------ frame

        // R1134: the race ended without this PC (its scene still loading on the way back into the match, or its window held), and
        // whoever ran it has gone on to the result: nothing comes here any more. It goes where the others go - back to the room's
        // screen, or to the lobby after a random match. It stood in the still course for good, and the room could not start
        // again ("결과를 보는 1명"), or it was thrown out of the room after SilenceTimeout.
        const float OverWait = 3f;
        bool OverWithoutUs()
        {
            if (ended || session.Match == 0) return false;
            // The room is open again already; or the match is over by the room's word and no host was ever heard in this scene (a
            // host lost in the moment of the decision was: the next one decides it again). The room's word is read last: only a
            // PC that has heard nobody for its first seconds asks for it.
            if (!session.AwayInResult &&
                (authority || heardHost || Time.realtimeSinceStartup - enteredAt < OverWait || !session.Started || !session.MatchEnded)) return false;
            session.Cancel("이 PC가 들어오는 동안 경기가 끝나 있어 돌아감");
            return true;
        }

        void Update()
        {
            if (OverWithoutUs()) return;
            if (!session.Started || session.Match == 0) return;
            if (hostWatch.Changed(session.Host, session.IsHost) || session.IsHost != authority) SetAuthority(session.IsHost);
            SyncRoster();
            SyncObstacleClock();
            ArmStartBar();
            ArmMatchStart();
            CountIn();
            // R514: shown from the shared start on (before it the loading screen is up), until the race is decided.
            // QA 24 (2026-12-09: "스테미너 바 업데이트된게 반영되지 않았음"): R1010's bar in every match - the skill system's
            // match (SkillTree) showed the skill lab's old ring beside the piece instead (the skill bar left the bottom
            // middle for the bottom right in R1010, so the bar has its place again).
            if (staminaBar != null) staminaBar.enabled = Started() && !ended && !Spectating;
            // R697: a spectator's camera.
            if (orbit != null) orbit.Watching = Spectating;
            if (Spectating) Watch();
            // The match sheet's piece icons (VoiceHud, R131): who has been promoted, as this PC draws them.
            foreach (var r in runners.Values) MatchPieces.Set(r.Id, r.Pawn != null ? r.Pawn.Piece : PieceKind.Pawn);
            NoteRecord();
            // A client's skill timers run before this frame's packets overwrite them.
            if (!authority)
                foreach (var r in runners.Values)
                    if (r.Pawn != null && r.Pawn.NetworkPuppet) r.Pawn.AdvanceSkillView(Time.unscaledDeltaTime);
            FakeLineKeys();   // R1225
            RunOnKeys();   // R1228
            ReceiveOnce();
            var local = ReadLocalInput();
            // R697: a spectator plays nothing - its packets only confirm what it has heard.
            if (Spectating) local = default;
            float now = Time.realtimeSinceStartup;
            // R525 (user 11-09: "미니게임 즉시 클리어 치트 필요"): a development build's F6 finishes this player's team's next
            // mini-game - on the host at once, from a client through the host (only the host judges the mini-games).
            if (Debug.isDebugBuild && LegacyKeys.Down(KeyCode.F6) && !ChatBox.KeysHeld) AskMiniGameDone();
            if (Debug.isDebugBuild && DevCheats.FlightKey != KeyCode.None && LegacyKeys.Down(DevCheats.FlightKey) && !ChatBox.KeysHeld) AskFlight();
            // R786: stuck pawns (the host watches all, this PC its own for the prompt) and the way back.
            StepUnstuck(local);
            SyncBotBrains();   // R1124: the bots' brains on the host (SteamPawnRushLink.Bots.cs)
            if (authority)
            {
                if (runners.TryGetValue(session.Self, out var self)) self.Pawn.SetInput(local);
                if (rearmAt >= 0f && Time.time >= rearmAt) { rearmAt = -1f; Rearm(); }
                foreach (var r in runners.Values) CheckRespawn(r);
                SendCopies();
                if (SnapshotDue(now)) SendSnapshot();   // the course state goes with it, 30 a second at most
                SendLoadout(now);
                SendPrayer(now);
                SendRookBlocks(now);
                ReplayManager();
                session.ReportHostSilence(0f);
                // R1052: and how long each seated player this host has heard has been silent (the waiting room's stream
                // says the same there, SteamMotion): the session hands the match to nobody it stopped hearing - a PC that
                // left or died while Steam still lists it. Players not heard yet (a scene still loading) are left out.
                foreach (var r in runners.Values)
                    if (!r.Bot && r.Id != session.Self && r.InputAt >= 0f) session.ReportPeerSilence(r.Id, now - r.InputAt);
            }
            else
            {
                if (Debug.isDebugBuild && LegacyKeys.Down(OwnLeadKey) && !ChatBox.KeysHeld) ownLead = !ownLead;
                ClientInput(local, now);
                SendTeamGuard(now);   // 팀원 방해 막기 (SteamPawnRushLink.TeamGuard.cs)
                ReplayManager();
                Playback();
                ApplyDueStates();
                DispatchEvents();
                // R295: counted from the host's first packet in this scene or the shared start, whichever comes first.
                // The session hands a silent host's role on (HOST.md); the lobby's motion stream that used to tell it
                // stops in this scene, so this link tells it instead. Leaving is the last resort.
                float silence = hostSilence.Seconds(now, Started());
                session.ReportHostSilence(silence);
                if (silence > SilenceTimeout && !ended) session.Abort(SteamEdition.TellsHost ? "물리 계산을 맡은 PC와 연결이 끊어졌습니다." : Loc.T("경기와 연결이 끊어졌습니다."));
            }
            UpdateStats();
            if (Recording) record.Frame();   // R1225
        }

        // R306 [1]: the host's snapshot on its schedule ("-latencyBefore=1": an interval since the last one, as before).
        bool SnapshotDue(float now) => Before.Slipping ? now - sentAt >= snapshotInterval
            : snapshotSchedule.Due(Time.realtimeSinceStartupAsDouble, snapshotInterval);

        // R306 [3]: this frame's packets, read once - by the host in the frame's first physics step, so an input that
        // arrived since the last frame plays in this frame's physics instead of the next frame's; else in Update.
        void ReceiveOnce()
        {
            if (receivedFrame == Time.frameCount) return;
            receivedFrame = Time.frameCount;
            Receive();
            PumpFakeLine();   // R1225
        }

        // Host: every other player's latest input, the presses one per physics step, or standing still once it is
        // stale. Bots stand, unless their brain gives their input (R1124, BotDriven).
        void FixedUpdate()
        {
            if (!authority) return;
            // R306 [3]: not while a host change is still on its way to this PC's roles (Update's SetAuthority): the new
            // host's snapshots would be read as inputs and dropped.
            if (!Before.ReadInUpdate && session.IsHost && session.Started && session.Match != 0) ReceiveOnce();
            float now = Time.realtimeSinceStartup;
            foreach (var r in runners.Values)
            {
                if (r.Id == session.Self)
                {
                    if (r.Pawn != null) r.Pawn.SkillViewLag = 0f;
                    continue;
                }
                if (r.Bot && BotDriven(r.Id))
                {
                    // R1124: its brain sets its input every frame (PawnRushBotRunner.Host.cs), as a client's packet would.
                    if (r.Pawn != null) r.Pawn.SkillViewLag = 0f;
                    continue;
                }
                if (r.Bot || r.InputAt < 0f || now - r.InputAt > InputTimeout)
                {
                    r.Pawn.SkillViewLag = 0f;
                    r.Pawn.SetInput(default);
                    continue;
                }
                // R819: how old this player's picture of the others is (its round trip and playback delay, as it reports them):
                // the skills' target searches look that far back too (RagdollPawn.SkillLag.cs).
                r.Pawn.SkillViewLag = SkillLag.Seconds(r.Input.roundTripMs, r.Input.delayMs);
                Played(r, now);
                var input = r.Input.Held();
                input.interact = false;   // F is the skill key on this course
                input.jump = Take(ref r.Jump);
                input.shove = Take(ref r.Shove);
                input.ability = Take(ref r.Ability);
                input.ability2 = Take(ref r.Ability2);
                input.ability3 = Take(ref r.Ability3);
                input.skill = Take(ref r.Skill);
                input.reel = r.Wheel;
                r.Wheel = 0f;
                r.Pawn.SetInput(input);
            }
        }

        static bool Take(ref int presses)
        {
            if (presses <= 0) return false;
            presses--;
            return true;
        }

        // R306 [0]: this player's newest input is in this physics step - the snapshots echo it from now on (the round trip
        // and the press timing include the wait for the step) - and how long it waited since it arrived.
        void Played(Runner r, float now)
        {
            r.PlayedTimeMs = r.ClientTimeMs;
            r.PlayedAt = now;
            if (r.ArrivedAt < 0d) return;
            applyWait.Add((Time.realtimeSinceStartupAsDouble - r.ArrivedAt) * 1000d);
            r.ArrivedAt = -1d;
        }

        // The local player's keys against the orbit camera, as the offline playtest reads them. Read every
        // frame (edges are not kept for later) and dropped while the loading screen or the chat holds input.
        // F (the use key) is the skill key on this course (R125).
        PawnInput ReadLocalInput()
        {
            var intent = controls.Read();
            if (pilot != null) return Piloted();
            bool blocked = runtime.InputBlocked || !Application.isFocused || (orbit != null && orbit.FreeFly);
            LocalKeys = intent.Move;   // R1116: the play recorder's "cam" row - the raw keys and whether they were held back
            bool waiting = CountingIn;
            LocalBlocked = blocked || waiting;
            bool use = !blocked && intent.Interact;
            bool skill = use && !useWasDown;
            useWasDown = use;
            if (blocked) return default;
            Vector3 move = orbit != null ? orbit.FlatRight * intent.Move.x + orbit.FlatForward * intent.Move.y
                                         : new Vector3(intent.Move.x, 0f, intent.Move.y);
            var local = new PawnInput
            {
                move = Vector3.ClampMagnitude(move, 1f),
                aim = orbit != null ? orbit.AimForward : Vector3.forward,
                jump = intent.Jump, shove = intent.Shove, shoveHeld = intent.ShoveHeld, grab = intent.Grab,
                sprint = intent.Sprint, ability = intent.Ability, ability2 = intent.Ability2, ability3 = intent.Ability3, skill = skill,
                emote = intent.Emote,   // R967: Ctrl+1 .. (the host's own pawn plays it; a client asks the host, ClientInput)
                reel = intent.Reel,
                skillHeld = use, abilityHeld = intent.AbilityHeld, ability3Held = intent.Ability3Held,   // R1251: a prayer lasts as long as its key is down; R1250: held, the key ties the bishop's end of the rope, tapped it yanks
            };
            // 12-05, the tease loop: the tease key (C) rides the emote ask (PawnRushTease.Ask), so it goes the emotes' way.
            if (intent.Emote == 0) local.emote = PawnRushTease.AskFor(intent.Tease && CourseSkills.SkillTree);
            // R1148: until the start only looking round and the emotes
            return waiting ? new PawnInput { aim = local.aim, emote = local.emote } : local;
        }

        // R297: the autopilot's keys in place of the player's - a walk against the orbit camera, a sprint, a jump, a click
        // and the skill key - whether the window is in front or not; nothing behind the loading screen or the chat.
        PawnInput Piloted()
        {
            var f = pilot.Step(Time.unscaledDeltaTime);
            if (runtime.InputBlocked || CountingIn) return default;
            Vector3 move = orbit != null ? orbit.FlatRight * f.MoveX + orbit.FlatForward * f.MoveY : new Vector3(f.MoveX, 0f, f.MoveY);
            return new PawnInput
            {
                move = Vector3.ClampMagnitude(move, 1f),
                aim = orbit != null ? orbit.AimForward : Vector3.forward,
                jump = f.Jump, shove = f.Click, sprint = f.Sprint, skill = f.Skill,
            };
        }

        // ------------------------------------------------------------------ host: checkpoints and falls

        bool Find(ICharacterDriver who, out Runner r) => Known(who, out r) && authority;

        bool Known(ICharacterDriver who, out Runner r)
        {
            r = null;
            return who != null && byDriver.TryGetValue(who, out r);
        }

        // R502: on every PC, not only the host's: a client's puppets pass through the same triggers, and a new host
        // used to start everyone's checkpoints over, so the next fall went back to the start square.
        void OnCheckpoint(ICharacterDriver who, Checkpoint checkpoint)
        {
            if (!Known(who, out var r) || checkpoint.Order <= r.Checkpoint) return;
            var spots = checkpoint.GetComponent<CourseCheckpoint>();
            if (spots != null && !spots.Shared && spots.Team != r.Team) return;
            r.Checkpoint = checkpoint.Order;
            r.RespawnAt = spots != null && spots.SpotCount > 0 ? spots.SpotWorld(r.Slot % spots.SpotCount) : checkpoint.RespawnPosition;
            r.RespawnRotation = checkpoint.transform.rotation;
        }

        void Schedule(ICharacterDriver who, float delay)
        {
            if (Find(who, out var r) && r.RespawnTime < 0f) r.RespawnTime = Time.time + Mathf.Max(0f, delay);
        }

        void OnKill(ICharacterDriver who, KillVolume volume) => Schedule(who, volume.RespawnDelay);
        void OnFell(ICharacterDriver who, FallDistanceRespawn rule) => Schedule(who, rule.RespawnDelay);
        void OnWater(ICharacterDriver who, WaterZone water) => Schedule(who, water.RespawnDelay);
        void OnIntruded(ICharacterDriver who, TeamZone zone) => Schedule(who, 0f);

        // R502: the respawns the old host had waiting. A zone tells only of its first touch, and this PC had that touch
        // while it was a client (the zones count the puppets' limbs in and out too), so it never told again: a pawn in
        // the water or a kill volume stayed there for good. A moment after the takeover (a pawn the old host had just put
        // back is out of the zone by then) whoever is still in one, in an enemy team's zone, or falling past the drop
        // rule is put back after that rule's delay, counted from now.
        void Rearm()
        {
            var kills = FindObjectsByType<KillVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var waters = FindObjectsByType<WaterZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var zones = FindObjectsByType<TeamZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var r in runners.Values)
            {
                if (r.Pawn == null || r.Driver == null || r.RespawnTime >= 0f) continue;
                foreach (var volume in kills) if (volume.Holds(r.Driver)) Schedule(r.Driver, volume.RespawnDelay);
                foreach (var water in waters) if (water.Report && water.Holds(r.Driver)) Schedule(r.Driver, water.RespawnDelay);
                Vector3 hips = r.Pawn.Hips.position;
                foreach (var zone in zones) if (zone.Team != r.Team && zone.Bounds.Contains(hips)) Schedule(r.Driver, 0f);
                var drop = r.Pawn.GetComponentInChildren<FallDistanceRespawn>();
                if (drop != null && drop.Falling) Schedule(r.Driver, drop.RespawnDelay);
            }
        }

        const float TakeoverCalm = .5f;
        float tookOverAt = float.NegativeInfinity;

        void CheckRespawn(Runner r)
        {
            if (r.Pawn == null) return;
            // R531: and a pawn the physics engine has flung (PawnRushRunaway), at once - one was left in the sky. Not one a
            // skill flies (the king's call).
            var v = r.Pawn.Hips.linearVelocity;
            bool flung = !r.Pawn.OuterFlying && PawnRushRunaway.Flung(v.x, v.y, v.z), broken = !r.Pawn.IsFinite();
            // R1149: flung in the first moment after this PC took the match over: back where the takeover found it, once - not to a
            // checkpoint far behind (12-22: two of ten pawns).
            if (flung && !broken && r.TookAt.HasValue && Time.time - tookOverAt < TakeoverCalm)
            {
                Debug.Log($"[PawnRush] 물리를 이어받은 직후 튕김: {PlayerLog.Who(r.Id, r.Pawn.DisplayName)} {v.magnitude:0} m/s, 이어받은 자리로 되돌림");
                Vector3 at = r.TookAt.Value;
                r.TookAt = null;
                r.Pawn.Teleport(at, r.TookFacing);
                if ((r.Id == session.Self || (Spectating && r.Id == watchId)) && orbit != null) orbit.Cut();
                return;
            }
            bool fell = r.Pawn.Hips.position.y < FallLimit || broken || flung;
            if (!fell && (r.RespawnTime < 0f || Time.time < r.RespawnTime)) return;
            if (flung || broken) Debug.Log($"[PawnRush] 튕겨 나가 되살림: {PlayerLog.Who(r.Id, r.Pawn.DisplayName)} " + (broken ? "좌표 깨짐" : $"{v.magnitude:0} m/s") + FlungNote(r));
            r.RespawnTime = -1f;
            BotMovesOn(r, false);   // R1199: a bot that falls and falls comes back a checkpoint further on
            r.Driver.Teleport(FreeSpot.Near(r.RespawnAt, r.Driver), r.RespawnRotation);   // marks the next snapshot as a jump cut
            r.Pawn.RespawnGuard();   // R1034: every hindrance gone and 2 s clear of the skills, blinking on the enemies' screens
            var drop = r.Pawn.GetComponentInChildren<FallDistanceRespawn>();
            if (drop != null) drop.Forget();
            if ((r.Id == session.Self || (Spectating && r.Id == watchId)) && orbit != null) orbit.Cut();
            BotRespawned(r.Id);   // R1124: the bots' brains hear of it (SteamPawnRushLink.Bots.cs)
        }

        // R1199: what a flung pawn was doing and who was by it, for its log line: 12-26 had one at 52 m/s at the ice pond's exit
        // beside another player, and the line said nothing its cause could be told from.
        string FlungNote(Runner r)
        {
            string Doing(RagdollPawn p) => $"{p.Piece} {p.State}" + (p.Climbing ? " climbing" : "") + (p.BeingHeld ? " held" : "") + (p.Grabbing ? " holding" : "")
                + (p.Diving ? " diving" : "") + (p.Riding ? " riding" : "") + (p.OnRope ? " rope" : "") + (p.Hips.isKinematic ? " kinematic" : "") + (p.Grounded ? " ground" : "");
            Vector3 at = r.Pawn.Hips.position, v = r.Pawn.Hips.linearVelocity;
            var note = new System.Text.StringBuilder($" | at {at.x:0.0},{at.y:0.0},{at.z:0.0} v {v.x:0},{v.y:0},{v.z:0} {Doing(r.Pawn)}");
            foreach (var o in runners.Values)
            {
                if (o == r || o.Pawn == null || o.Pawn.Hips == null) continue;
                float far = Vector3.Distance(o.Pawn.Hips.position, at);
                if (far < 4f) note.Append($" | {Teams.Name(o.Team)}{o.Slot + 1} {far:0.0} m {o.Pawn.Hips.linearVelocity.magnitude:0} m/s {Doing(o.Pawn)}");
            }
            return note.ToString();
        }

        // ------------------------------------------------------------------ a spectator (R697)

        // The camera follows one of the players: the first of white's to begin with, the next or the one before on
        // right / left (or D / A), in the order white's seats then black's. A player that leaves passes it on.
        void Watch()
        {
            if (orbit == null) return;
            watchOrder.Clear();
            foreach (var r in runners.Values) if (r.Pawn != null && r.Driver != null) watchOrder.Add(r);
            if (watchOrder.Count == 0) return;
            watchOrder.Sort((a, b) => a.Team != b.Team ? a.Team.CompareTo(b.Team) : a.Slot.CompareTo(b.Slot));
            int at = watchOrder.FindIndex(r => r.Id == watchId);
            int step = 0;
            if (!ChatBox.KeysHeld && !GameMenu.IsOpen)
            {
                if (LegacyKeys.Down(KeyCode.RightArrow) || LegacyKeys.Down(KeyCode.D) || GamePad.Pressed(GamePad.RB)) step = 1;
                else if (LegacyKeys.Down(KeyCode.LeftArrow) || LegacyKeys.Down(KeyCode.A) || GamePad.Pressed(GamePad.LB)) step = -1;
            }
            int next = at < 0 ? 0 : (at + step + watchOrder.Count) % watchOrder.Count;
            if (next == at) { PawnRushStandingsHud.Watched = watchOrder[at].Driver; return; }
            var to = watchOrder[next];
            watchId = to.Id;
            PawnRushStandingsHud.Watched = to.Driver;   // R1160: marked in the live ranking
            orbit.Follow(to.Driver.FollowTarget, to.Pawn.transform, to.Pawn.transform.forward);
            orbit.Cut();
        }

        void OnGUI()
        {
            UnstuckGui();   // R786
            CornerGui();   // R1225, R1228
            if (session == null || !session.Started || session.Match == 0 || !Spectating || ended || !Started() || LoadingScreenView.Showing) return;
            if (Event.current.type != EventType.Repaint || GameMenu.IsOpen || SettingsWindow.IsOpen) return;
            // R1160 ("3-B"): every player in a row, the watched one opened (PawnRushWatchBar).
            watchSeats.Clear();
            int at = -1;
            foreach (var r in watchOrder)
            {
                if (r.Pawn == null) continue;
                if (r.Id == watchId) at = watchSeats.Count;
                watchSeats.Add(new PawnRushWatchBar.Seat { Name = r.Pawn.DisplayName, Piece = r.Pawn.Piece, Team = r.Team });
            }
            PawnRushWatchBar.Draw(watchSeats, at);
        }

        // ------------------------------------------------------------------ the race's end

        // A team has a majority on the crown platform (the host decided it, or a client heard it).
        void OnDecided(int team)
        {
            ended = true;
            record?.End("결과까지");   // R1225
            // R533: from the result on, leaving is not a desertion (on every PC, before the room's own mark arrives).
            session.SawResult();
            // The result scene goes back to the lobby by leaving the match (the runtime loads the lobby then).
            var s = session;
            // R1048: from a room a player made, back to its screen (the session keeps the room).
            PawnRushResultFlow.ToRoom = session.PrivateRoom;
            PawnRushResultFlow.Leave = () =>
            {
                if (s != null && s.Match != 0) s.Cancel();
                else SceneManager.LoadScene(SceneNames.Lobby);
            };
            if (!authority) return;
            // Nobody is let into the empty seats of a decided race; the winner goes out reliably as well.
            session.EndMatch();
            ListReceivers();
            SendState(NowMs(), true);
        }

        // ------------------------------------------------------------------ host: sending

        static uint NowMs() => (uint)(Time.realtimeSinceStartupAsDouble * 1000);

        void SendSnapshot()
        {
            sentAt = Time.realtimeSinceStartup;
            uint stamp = NowMs();
            if (Recording) record.Stamp();   // R1225
            ++tick;
            bundled = snapshotInterval < SnapshotRate.Normal;   // R1134
            outgoing.Clear();
            foreach (var r in runners.Values)
            {
                if (r.Pawn == null) continue;
                if (!poses.TryGetValue(r.Id, out var pose)) poses[r.Id] = pose = new RagdollPose();
                r.Pawn.CaptureNetworkPose(pose);
                pose.id = r.Id;
                // The newest input time a physics step has played from that player, for its round trip (0 = none yet, or
                // played too long ago for the 16-bit echo, R297; played rather than heard since R306).
                pose.ack = r.PlayedAt >= 0f && sentAt - r.PlayedAt < RagdollWire.AckFreshSeconds ? r.PlayedTimeMs : 0u;
                // R1134: half a second of them, however many that is (JumpCut).
                if (r.Pawn.NetworkSnap) { snaps[r.Id] = JumpCut.Snapshots(snapshotInterval); r.Pawn.NetworkSnap = false; }
                snaps.TryGetValue(r.Id, out int n);
                pose.snap = n > 0;
                snaps[r.Id] = Mathf.Max(0, n - 1);
                outgoing.Add(pose);
            }
            // The obstacle time these poses were simulated at: clients draw the obstacles at it.
            byte[] bytes = RagdollNetProtocol.Snapshot(session.Match, tick, stamp, outgoing, ObstacleClock.Now);
            snapshotBytesLast = bytes.Length;
            snapshotsOut++;
            ListReceivers();
            snapshotReceivers = receivers.Count;
            // The course state 30 times a second whatever the snapshots' rate (R306 [5]): its stations and pads change
            // slowly, and the clients play it at its host time.
            double now = Time.realtimeSinceStartupAsDouble;
            bool withState = match != null && (!bundled || stateSchedule.Due(now, StateInterval));
            // R1134: the skills go with every snapshot too, but where they take turns with the state (SkillsTurn). Either way
            // something follows the snapshot, and the last of a tick's messages to a player takes the ones before it along.
            bool withSkills = skillsTurn.Due(now, bundled && ownBudget, withState, eventLog.Next);
            // While the line is tried as well: with a short queue in front of it the copies would else cost everybody the
            // messages that come last, the course's state (the gates and pads up to a second and a half late).
            bool trying = ownBudget && lineTrial.Ramping, together = bundled || trying;
            for (int i = 0; i < receivers.Count; i++) Post(ownBudget && together ? Receiver(i) : receivers[i], bytes, false, together);
            // At 30 such a match's skills and state go in one packet as well, behind everybody's snapshots: the third round of
            // packets found no room in a short queue tick after tick (simulated: gates and pads up to 18 s late behind 20 ms or
            // 12 to 16 KB of queue; well under a second now, and the snapshots no later than they were).
            if (withSkills) SendSkills(stamp, (bundled || ownBudget) && withState);
            if (withState) SendState(stamp);
            snapshotInterval = NextInterval(now);
            if (copies > 0)
            {
                // (Its own array: a packet's is written over by the next one of its length - PacketPool.)
                if (copied == null || copied.Length != bytes.Length) copied = new byte[bytes.Length];
                Buffer.BlockCopy(bytes, 0, copied, 0, bytes.Length);
            }
            copiesAt = now + snapshotInterval * 0.5 - 0.004;   // a frame's own unevenness early rather than a frame late
        }

        // R1134: the line's trial (LineTrial): the last snapshot once more to some of the players, or to all of them, for them
        // to drop - halfway to the next, so that they queue up behind nothing but each other.
        void SendCopies()
        {
            if (copies <= 0 || Time.realtimeSinceStartupAsDouble < copiesAt) return;
            for (int i = 0; i < copies && receivers.Count > 0; i++) Send(Receiver(i % receivers.Count), copied, false);
            copies = 0;
        }

        // R306 [5]: 60 snapshots a second while they cost little enough (SnapshotRate), else 30. R1134: Pawn Rush's own budget
        // takes a whole 6 v 6. A match that needs it goes at 60 from the shared start on, once its host's line has passed for
        // it (LineTrial, behind the loading screens or in the race) and unless that line has fallen behind since
        // (FastSnapshotGuard); else at 30, as it always was. A match the shared budget sends at 60 does as before, the guard
        // only watching.
        double NextInterval(double now)
        {
            double wanted = SnapshotRate.Interval(receivers.Count, outgoing.Count, SnapshotRate.PawnRushBudgetBytes);
            if (Before.Always30) wanted = SnapshotRate.Normal;
            ownBudget = wanted < SnapshotRate.Normal && SnapshotRate.Interval(receivers.Count, outgoing.Count) >= SnapshotRate.Normal;
            int load = receivers.Count * SnapshotRate.SnapshotBytes(outgoing.Count);
            GuardLine(now);
            copies = ownBudget && !fastGuard.Slow && !ended && !lineTrial.Holds(load) ? TryLine(now, load) : 0;
            if (!ownBudget) return wanted;
            double next = Started() && lineTrial.Holds(load) && !fastGuard.Slow ? SnapshotRate.Fast : SnapshotRate.Normal;
            if (next < snapshotInterval) Debug.Log($"[ChessFight] 스냅샷 초당 30 → 60: 받는 사람 {receivers.Count}명");
            return next;
        }

        /// <summary>R1134: this PC's reading of its players' links for FastSnapshotGuard (as LabNetLink's, R1054, with what the
        /// players' own games measure); why the rate goes down is written to Player.log.</summary>
        void GuardLine(double now)
        {
            if (now < guardReadAt) return;
            guardReadAt = now + FastSnapshotGuard.PawnRushCheckSeconds;
            linkLoads.Clear();
            foreach (ulong id in receivers) if (SteamRoute.Load(id, out var load)) linkLoads.Add(load);
            // Fewer than half of them connected (a new host's first moment): no word on this PC's line yet.
            if (linkLoads.Count * 2 < receivers.Count) linkLoads.Clear();
            HearPlayers();
            if (fastGuard.Check(now, linkLoads, bundled && ownBudget) >= 0) return;
            lineTrial.Again();
            Debug.Log($"[ChessFight] 스냅샷 초당 60 → 30 (물리 담당 보내기 밀림, 이 판 {fastGuard.Trips}번째): {fastGuard.TripReason} — "
                      + (fastGuard.Stays ? "이 판은 끝까지 30" : $"밀림이 {fastGuard.Hold:0}초 없으면 회선을 다시 시험"));
        }

        // R1134: one step of the line's trial; how many copies of this snapshot it wants sent.
        int TryLine(double now, int load)
        {
            HearPlayers();
            int fails = lineTrial.Fails;
            int more = lineTrial.Step(now, receivers.Count, load, linkLoads);
            if (record != null && (lineTrial.Fails > fails || lineTrial.Holds(load)))   // R1225
                record.Trial(lineTrial.Fails <= fails, SharedStart > 0 && sharedClock != null ? SharedStart - sharedClock() : double.NaN);
            if (lineTrial.Fails > fails)
                Debug.Log($"[ChessFight] 초당 60번 회선 시험 {lineTrial.Fails}번째 실패: {lineTrial.Reason} — "
                          + (lineTrial.GivenUp ? "이 판은 끝까지 30" : $"{LineTrial.AgainSeconds:0}초 뒤 한 번 더"));
            else if (lineTrial.Holds(load)) Debug.Log($"[ChessFight] 초당 60번 회선 시험 통과: 받는 사람 {receivers.Count}명");
            return more;
        }

        // R1134: Steam's numbers of the last reading (linkLoads) with what the players' newest inputs say.
        void HearPlayers()
        {
            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < linkLoads.Count; i++)
            {
                var load = linkLoads[i];
                load.TripMs = 0;
                load.Lost = -1f;
                Heard(load.Id, now, ref load);
                linkLoads[i] = load;
            }
        }

        // R1134: what a player's own game says of the line with its newest input: its round trip and the share of the snapshots
        // it missed over its last seconds. Nothing when none came lately (the guard then goes by Steam's numbers alone).
        void Heard(ulong id, float now, ref LinkLoad load)
        {
            if (runners.TryGetValue(id, out var r))
            {
                if (r.InputAt < 0f || now - r.InputAt > InputTimeout) return;
                load.TripMs = r.Input.roundTripMs;
                load.Lost = r.Input.lossPercent / 100f;
            }
            else if (watchers.TryGetValue(id, out var w) && w.HeardAt >= 0f && now - w.HeardAt <= InputTimeout) load.Lost = w.LossPercent / 100f;
        }

        // R1134: who the host's packets go to now, once a tick: the match's players, then its spectators.
        void ListReceivers()
        {
            receivers.Clear();
            foreach (var id in session.Roster.Keys) if (Reaches(id)) receivers.Add(id);
            foreach (var id in session.Spectators) if (Reaches(id) && !receivers.Contains(id)) receivers.Add(id);
        }

        // The i-th of them to be sent to: another one first every tick (SendOrder) in a match that is close to what a home line
        // carries (ownBudget) - but its snapshots at 30 a second keep the list's own order (all but those a trial of the line
        // adds its copies to), and so does all of a smaller match.
        ulong Receiver(int i) => ownBudget ? receivers[SendOrder.At(tick, i, receivers.Count)] : receivers[i];

        // R1134: they run: the shared start is over, and the start bar is down where a course has one (a match's has none).
        bool Racing() => Started() && (StartBar.Current == null || StartBar.Current.Remaining <= 0f);

        // R1134: one line of Player.log about what this PC sent as the host, at the end of its hosting: whether its line held 60.
        void NoteSending()
        {
            if (hostSeconds > 0)
                Debug.Log($"[ChessFight] 물리 담당으로 보낸 {hostSeconds}초 중 초당 60번 {fastSeconds}초 · 60 → 30 {fastGuard.Trips}번"
                          + (fastGuard.Trips > 0 ? $" ({fastGuard.TripReason})" : "")
                          + (lineTrial.Fails > 0 ? $" · 회선 시험 실패 {lineTrial.Fails}번 ({lineTrial.Reason})" : "")
                          + $" · 업로드 평균 {sentSum / hostSeconds / 1024} KB/s, 최대 {sentMost / 1024} KB/s");
            hostSeconds = fastSeconds = sentMost = 0;
            sentSum = 0;
        }

        /// <summary>The skills packet, to each client with every snapshot or on its own turns (SkillsTurn): the busy pieces, the
        /// bishops' wires, and the moments that client has not confirmed yet (as many as fit; the rest go in the next one).
        /// <paramref name="more"/>: this tick's course state follows, and takes them along (R1134).</summary>
        void SendSkills(uint stamp, bool more)
        {
            eventLog.Expire(stamp);
            skillOut.Clear();
            skillOut.HostTimeMs = stamp;
            foreach (var r in runners.Values)
            {
                var pawn = r.Pawn;
                if (pawn == null || pawn.SkillNetIdle || skillOut.States.Count >= SkillWire.MaxStates) continue;
                var s = new SkillWireState { Pawn = RefOf(r) };
                pawn.CaptureSkillNet(ref s, refOf);
                skillOut.States.Add(s);
            }
            foreach (var wire in SkillTripwire.LiveWires)
            {
                if (wire == null || wire.Remote || skillOut.Wires.Count >= SkillWire.MaxWires) continue;
                var o = new SkillWireObject();
                wire.CaptureNet(ref o, refOf);
                skillOut.Wires.Add(o);
            }
            int budget = RagdollNetProtocol.MaxBytes - RagdollNetProtocol.HeaderBytes;
            SkillRope.Capture(skillOut, budget, refOf);
            int fit = SkillWire.EventsThatFit(budget, skillOut.States.Count, skillOut.Wires.Count, 0, 255, SkillWire.RopesSize(skillOut));
            for (int i = 0; i < receivers.Count; i++)
            {
                ulong id = Receiver(i);
                ushort acked = unchecked((ushort)(eventLog.First - 1));
                if (runners.TryGetValue(id, out var r)) { if (r.AckSet) acked = r.EventAck; }
                else
                {
                    // R697: and to each spectator, from the moment it last confirmed.
                    if (!watchers.TryGetValue(id, out var w)) watchers[id] = w = new Watcher();
                    if (w.AckSet) acked = w.EventAck;
                }
                eventLog.After(acked, fit, eventBatch);
                skillOut.FirstSeq = eventLog.FirstAfter(acked);
                skillOut.Events.Clear();
                skillOut.Events.AddRange(eventBatch);
                Post(id, RagdollNetProtocol.Skills(session.Match, skillOut), false, more);
            }
        }

        // The host's own skills, recorded as they happen (the effects on its own screen listen to the same events).
        void OnPawnRushFx(SkillFxEvent e)
        {
            if (!authority || replaying) return;
            eventLog.Add(new SkillWireEvent
            {
                Mode = SkillWire.ModePawnRush, Kind = (byte)e.kind, By = RefOf(e.by), Target = RefOf(e.target),
                X = e.at.x, Y = e.at.y, Z = e.at.z, Dx = e.dir.x, Dy = e.dir.y, Dz = e.dir.z,
                Ux = e.normal.x, Uy = e.normal.y, Uz = e.normal.z,
                Count = (byte)Mathf.Clamp(e.count, 0, 255), Size = e.size,
                Source = e.source is SkillTripwire wire && wire != null ? wire.NetId : (ushort)0,
                KeepMs = e.Keep,
            }, NowMs());
        }

        void SendState(uint stamp, bool reliable = false)
        {
            if (match == null) return;
            state.Tick = ++stateTick;
            state.HostTimeMs = stamp;
            // The course's own fields (course 01: its draw and pads; a round: its sections' bytes), from a clean slate.
            state.First = state.Second = -1;
            state.PadFirst = state.PadSecond = state.PadsUsed = 0;
            for (int i = 0; i < state.PadChooser.Length; i++) state.PadChooser[i] = PawnRushNetState.NoChooser;
            state.PartsLength = 0;
            match.Write(state);
            state.StationCount = Mathf.Min(match.StationCount, PawnRushNetState.MaxStations);
            for (int k = 0; k < state.StationCount; k++)
            {
                var station = match.Station(k);
                var game = station != null ? station.Game : null;
                state.Game[k] = (sbyte)(station != null ? station.GameIndex : -1);
                state.Progress[k] = game != null ? game.Progress01 : 0f;
                state.Completed[k] = game != null && game.Completed;
                // R704: the gate itself (under "모여서 발판" it opens after the game's done, when the team has gathered).
                state.GateOpen[k] = station != null && station.Gate != null && station.Gate.IsOpen;
                var block = new NetBlock(state.Block[k], 0, PawnRushNetState.BlockBytes);
                if (game != null) game.WriteNet(ref block);
                state.BlockLength[k] = block.Written;
            }
            state.Winner = (sbyte)(finish != null ? finish.Winner : PawnRushFinish.None);
            state.Clock = finish != null ? (finish.Winner != PawnRushFinish.None ? finish.WinClock : finish.Clock) : 0f;
            state.FinisherCount = 0;
            if (finish != null)
                foreach (var r in finish.Runners)
                {
                    if (r.FirstOn < 0f || r.Seat == SkillWire.None || state.FinisherCount >= PawnRushNetState.MaxFinishers) continue;
                    state.FinisherSeat[state.FinisherCount] = r.Seat;
                    state.FinisherTime[state.FinisherCount] = r.FirstOn;
                    state.FinisherCount++;
                }
            // A decided race goes out reliably every time, so a client that missed some still hears who won.
            reliable |= finish != null && finish.Winner != PawnRushFinish.None;
            WriteSeats(reliable);
            byte[] bytes = state.Write(session.Match);
            for (int i = 0; i < receivers.Count; i++) Post(Receiver(i), bytes, reliable, false);
        }

        // R538: each seat's checkpoint and piece into this state - the players in the match and those away - when
        // they have changed (then SeatRepeat states running: the states go unreliably), every SeatEvery-th state
        // (a PC that has just come in), and with a reliable one.
        void WriteSeats(bool always)
        {
            int count = 0, hash = 17;
            foreach (var r in runners.Values)
            {
                if (count >= PawnRushNetState.MaxSeats) break;
                state.SeatRef[count] = RefOf(r);
                state.SeatCheckpoint[count] = PawnRushNetState.CheckpointOf(r.Checkpoint);
                state.SeatPiece[count] = (byte)(r.Pawn != null ? r.Pawn.Piece : PieceKind.Pawn);
                count++;
            }
            foreach (var pair in away)
            {
                if (count >= PawnRushNetState.MaxSeats) break;
                state.SeatRef[count] = pair.Key;
                state.SeatCheckpoint[count] = PawnRushNetState.CheckpointOf(pair.Value.Checkpoint);
                state.SeatPiece[count] = (byte)pair.Value.Piece;
                count++;
            }
            for (int k = 0; k < count; k++)
                hash = unchecked((hash * 31 + state.SeatRef[k]) * 31 + state.SeatCheckpoint[k] * 7 + state.SeatPiece[k]);
            if (hash != sentSeats) { sentSeats = hash; seatRepeats = SeatRepeat; }
            bool carry = always || seatRepeats > 0 || stateTick % SeatEvery == 0;
            if (seatRepeats > 0) seatRepeats--;
            state.SeatCount = carry ? count : 0;
        }

        bool Reaches(ulong id) => id != session.Self && !BotIdentity.IsBot(id) && session.IsPeer(id);

        /// <summary>False when <paramref name="id"/> is no one to send to (this PC, a bot, not in the room).</summary>
        bool Send(ulong id, byte[] bytes, bool reliable)
        {
            if (!Reaches(id)) return false;
            Post(id, bytes, reliable, false);
            return true;
        }

        /// <summary>R1134: one message to somebody who is there (<see cref="Reaches"/>). <paramref name="more"/>: another one to
        /// the same player follows in this tick and takes this one along (SteamSend.Held).</summary>
        void Post(ulong id, byte[] bytes, bool reliable, bool more)
        {
            sentBytes += bytes.Length;
            if (!FakeSend(id, bytes, reliable, more)) PostNow(id, bytes, reliable, more);   // R1225
        }

        void PostNow(ulong id, byte[] bytes, bool reliable, bool more)
        {
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                SteamPeer.Send(session, id, handle.AddrOfPinnedObject(), bytes.Length,
                    more && !reliable ? SteamSend.Held : SteamSend.Flags(reliable), Channel);
            }
            finally { handle.Free(); }
        }

        // ------------------------------------------------------------------ receiving

        void Receive()
        {
            // Everything that arrived, not one buffer's worth (R297, as the other links): eleven players send 660 inputs a
            // second, so a host below about ten frames a second read them later and later.
            for (int round = 0; round < 8; round++)
            {
                int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, incoming, incoming.Length);
                // R306 [0]: the host times each input from Steam's receipt (its wait for the physics step), on this clock. R1134:
                // a client each snapshot (PlaybackDelay.RidesStops).
                double nowSeconds = Time.realtimeSinceStartupAsDouble;
                long nowUs = count > 0 ? SteamNetworkingUtils.GetLocalTimestamp().m_SteamNetworkingMicroseconds : 0L;
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var msg = SteamNetworkingMessage_t.FromIntPtr(incoming[i]);
                        ulong id = msg.m_identityPeer.GetSteamID64();
                        if (!session.IsPeer(id) || msg.m_cbSize <= 0 || msg.m_cbSize > RagdollNetProtocol.MaxBytes) continue;
                        receivedBytes += msg.m_cbSize;
                        byte[] bytes = inbound.Get(msg.m_cbSize);
                        Marshal.Copy(msg.m_pData, bytes, 0, bytes.Length);
                        long receivedUs = msg.m_usecTimeReceived.m_SteamNetworkingMicroseconds;   // (0: Steam did not say, so now)
                        double arrivedAt = nowSeconds - (receivedUs > 0L ? Math.Max(0L, nowUs - receivedUs) : 0L) / 1e6;
                        // R1134: left from the match before in this room (R1048: the same number; nobody reads the channel on the
                        // room's screen, while the players still on the result send on). Its numbers were thousands up: one old
                        // input, and the new ones were turned away as older - the pawn stood still as long as the last match
                        // had gone - and so were a new host's snapshots after one of the old host's.
                        if (arrivedAt < session.StartedHere) continue;
                        if (FakeReceive(id, bytes, arrivedAt, (msg.m_nFlags & Constants.k_nSteamNetworkingSend_Reliable) != 0)) continue;   // R1225
                        Handle(id, bytes, arrivedAt);
                    }
                    catch (Exception e)
                    {
                        // One message that throws must not cost the others, nor leave them unreleased (R297).
                        ReceiveErrors.Log(Channel, e);
                    }
                    finally
                    {
                        SteamNetworkingMessage_t.Release(incoming[i]);
                        incoming[i] = IntPtr.Zero;
                    }
                }
                if (count < incoming.Length) break;
            }
        }

        // One message from somebody in the room, received at arrivedAt.
        void Handle(ulong id, byte[] bytes, double arrivedAt)
        {
            if (authority) ReceiveInput(id, bytes, arrivedAt);
            else if (id == session.Host)
            {
                if (PawnRushNetState.Read(bytes, session.Match, received))
                {
                    if (lastState != 0 && !RagdollNetProtocol.Newer(received.Tick, lastState)) return;
                    lastState = received.Tick;
                    hostSilence.Heard(Time.realtimeSinceStartup);
                    heardHost = true;
                    QueueState(received);
                    return;
                }
                byte type = RagdollNetProtocol.TypeOf(bytes);
                if (type == RagdollNetProtocol.TypeSkills) ReceiveSkills(bytes);
                else if (type == RagdollNetProtocol.TypeSnapshot) ReceiveSnapshot(bytes, arrivedAt);
                else if (type == RagdollNetProtocol.TypeLoadout) ReceiveLoadout(bytes);
                else if (type == RagdollNetProtocol.TypePrayer) ReceivePrayer(bytes);
                else if (type == RagdollNetProtocol.TypeRookBlocks) ReceiveRookBlocks(bytes);
            }
        }

        // ------------------------------------------------------------------ the developers' skill tree (JY-skill-lab)

        // The loadout every piece plays by (PawnRushCourseSkills.skills.loadout) is the host's: it sends it to everyone at once
        // when it changes and every LoadoutEvery seconds besides (a PC that has just come in, a packet that crossed a host
        // change). Since R965 (the user 2026-11-30: "개발자 스킬트리는 남겨놓되 방장만 열 수 있고, 방장만 각 기물의 스킬들을
        // 자유롭게 넣었다 뺐다 할 수 있고 그게 모든 유저한테 적용돼. 오른쪽 패널에 치트들도 마찬가지") only the manager of a room a
        // player made opens the skill tree: its changes are asked of the host - reliably, numbered so they are taken once -
        // and the host makes them for everyone; a random match has nobody to change it. As the match begins the manager
        // plays the loadout it kept over the game's (ReplayManager).
        const float LoadoutEvery = 2f;
        byte loadoutRev, loadoutHeard, loadoutAskSeq;
        int loadoutSent = -1;
        float loadoutAt = -1f;
        readonly PawnRushLoadout loadoutIn = new PawnRushLoadout();

        void HookLoadout()
        {
            var course = PawnRushCourseSkills.Current;
            if (course == null) return;
            // R1226: the skill tree (F2) is a test build's: nobody opens it in the Steam submission, and every room plays the game's loadout.
            course.LoadoutManager = () => session.IsManager && session.PrivateRoom && PawnRushCourseSkills.LoadoutEdits;
            course.LoadoutAsk = authority ? null : (Action<int, int>)AskLoadout;
        }

        // Host: the loadout to everyone, with a number that goes up when it has changed.
        void SendLoadout(float now)
        {
            var course = PawnRushCourseSkills.Current;
            // (JY-skill-test-mode: only the skill test's round plays a loadout of the host's; the others play the skills as
            // they are on every PC.)
            if (course == null || !PawnRushCourseSkills.SkillTest) return;
            bool changed = course.LoadoutVersion != loadoutSent || loadoutRev == 0;
            if (!changed && now < loadoutAt) return;
            if (changed)
            {
                loadoutSent = course.LoadoutVersion;
                loadoutRev = (byte)(loadoutRev == 255 ? 1 : loadoutRev + 1);
            }
            loadoutAt = now + LoadoutEvery;
            byte[] bytes = RagdollNetProtocol.Loadout(session.Match, loadoutRev, course.skills.loadout, course.TeamGames(0), course.TeamGames(1));
            foreach (var id in session.Roster.Keys) Send(id, bytes, true);
            foreach (var id in session.Spectators) Send(id, bytes, true);
        }

        // ------------------------------------------------------------------ the bishop's prayer (R1251)

        // What the prayers have left in the match and what each bishop has drawn (PrayerThings): the host steps them and tells the
        // whole list - fifteen times a second while there is anything, three while a drawn result only waits, and six times more
        // once all is gone, so nobody keeps a thing that is over. The moments (a hit, a sneeze) go with the skills' own events.
        const float PrayerEvery = 1f / 15f, PrayerWaits = 1f / 3f;
        byte prayerNumber, prayerHeard;
        bool prayerKnown;
        float prayerAt = -1f;
        int prayerLast;
        readonly List<RagdollPawn> prayerPawns = new List<RagdollPawn>();

        void PrayerPieces()
        {
            prayerPawns.Clear();
            foreach (var r in runners.Values) if (r.Pawn != null) prayerPawns.Add(r.Pawn);
        }

        void SendPrayer(float now)
        {
            PrayerThings.Follows = false;
            bool things = PrayerThings.All.Count > 0, waits = false;
            foreach (var r in runners.Values) if (r.Pawn != null && r.Pawn.PrayerHeld != 0) { waits = true; break; }
            if (things || waits) prayerLast = 6;
            else if (prayerLast <= 0) return;
            if (now < prayerAt) return;
            prayerAt = now + (things ? PrayerEvery : PrayerWaits);
            if (!things && !waits) prayerLast--;
            PrayerPieces();
            byte[] bytes = RagdollNetProtocol.Prayer(session.Match, PrayerThings.Write(++prayerNumber, prayerPawns, p => RefOf(p)));
            foreach (var id in session.Roster.Keys) Send(id, bytes, false);
            foreach (var id in session.Spectators) Send(id, bytes, false);
        }

        // Not the host: its list, one overtaken on the way dropped.
        void ReceivePrayer(byte[] bytes)
        {
            var list = RagdollNetProtocol.ReadPrayer(bytes, session.Match);
            if (list == null || prayerKnown && (byte)(list[0] - prayerHeard) > 127) return;
            PrayerThings.Follows = true;
            PrayerPieces();
            if (!PrayerThings.Read(list, prayerPawns, n => PawnOf((byte)n))) return;
            prayerHeard = list[0];
            prayerKnown = true;
        }

        // Not the host: the host's loadout. One overtaken on the way is dropped; the same number again only mends a copy
        // that has drifted from it.
        void ReceiveLoadout(byte[] bytes)
        {
            var course = PawnRushCourseSkills.Current;
            if (course == null || !RagdollNetProtocol.ReadLoadout(bytes, session.Match, out byte rev, loadoutIn, out int games0, out int games1)) return;
            if (loadoutHeard != 0 && rev != loadoutHeard && (byte)(rev - loadoutHeard) > 127) return;
            loadoutHeard = rev;
            course.TakeLoadout(loadoutIn);
            course.TakeTeamGames(games0, games1);
        }

        // The room's manager, once its match has begun (offline the course plays what this PC kept by itself): the loadout it
        // kept in the skill tree, played over the game's - made at once by a manager that hosts, asked of the host by one
        // that does not. Once a match (a new host goes on with the loadout it heard).
        const float ReplayWithin = 30f;   // (s after the go: who came to manage it while it loaded, still loading then)
        const float ReplayAgain = 10f;    // (s after the go: a new host in that time is asked once more, SetAuthority)
        bool managerReplayed;

        void ReplayManager()
        {
            var course = PawnRushCourseSkills.Current;
            // (R1149: a manager in a spectator's seat plays nothing of its own either: kept over its own, what it changes there)
            if (course != null && Spectating) course.PlaysOwn = false;
            // (R1149: from the start being told, 5 s before the go and the loading screen still up - at the go everybody had seen the
            // game's skills in the bar through the 3, 2, 1. Not before the course has taken the match's loadout, or it would take it over this)
            if (managerReplayed || course == null || !PawnRushCourseSkills.SkillTest || Spectating || SharedStart <= 0 || !course.PlaysMatch) return;
            if (!runners.TryGetValue(session.Self, out var me)) return;
            // R1149: looked at once, as the match begins for this PC, by whoever manages the room then. A player the room came to
            // later (its manager gone; 12-22: 28 changes at once in the middle of a match) or a manager who comes back into a match
            // under way goes on with the loadout being played - and what that one changes is kept over its own, not over this.
            managerReplayed = true;
            course.PlaysOwn = PawnRushCourseSkills.LoadoutEdits && session.PrivateRoom && session.IsManager && (session.ManagedStart || sharedClock() <= SharedStart + ReplayWithin);
            if (!course.PlaysOwn) return;
            if (authority) course.ReplaySaved((op, value) => course.EditLoadout(op, value, true, me.Pawn));
            else course.ReplaySaved(AskLoadout);
        }

        // Not the host: one change made in this PC's skill tree, asked of the host.
        void AskLoadout(int op, int value)
        {
            loadoutAskSeq = (byte)(loadoutAskSeq == 255 ? 1 : loadoutAskSeq + 1);
            bool sent = Send(session.Host, RagdollNetProtocol.LoadoutAsk(session.Match, loadoutAskSeq, (byte)Mathf.Clamp(op, 0, 255), (byte)Mathf.Clamp(value, 0, 255)), true);
            if (!sent) Debug.Log("[PawnRush] 스킬트리: 바꾸기 요청을 방장에게 보내지 못함");
        }

        // Host: a player's change, made if that player may make it.
        void ReceiveLoadoutAsk(Runner r, byte[] bytes)
        {
            var course = PawnRushCourseSkills.Current;
            if (course == null || !PawnRushCourseSkills.LoadoutEdits || !RagdollNetProtocol.ReadLoadoutAsk(bytes, session.Match, out byte seq, out byte op, out byte value) || seq == r.LoadoutSeq) return;
            r.LoadoutSeq = seq;
            if (!r.LoadoutAsks.Take(Time.realtimeSinceStartup, 30, 15)) return;   // R1183
            bool taken = course.EditLoadout(op, value, r.Id == session.Manager && session.PrivateRoom, r.Bot ? null : r.Pawn);
            Debug.Log($"[PawnRush] 스킬트리: {session.LogName(r.Id)} 님이 바꿈 ({op} = {value})" + (taken ? "" : " - 받지 않음 (방장이 아니거나 같은 값)"));
        }

        // R525: the mini-game cheat (development builds). The host finishes its own team's next mini-game; a client asks
        // the host, reliably, with a new number (the host takes a number once).
        byte devClearSent;
        void AskMiniGameDone()
        {
            var round = PawnRushRound.Current;
            if (round == null || !runners.TryGetValue(session.Self, out var self)) return;
            if (authority) { round.CompleteNextMiniGame(self.Team, session.Name(session.Self)); return; }
            devClearSent = (byte)(devClearSent == 255 ? 1 : devClearSent + 1);
            bool sent = Send(session.Host, RagdollNetProtocol.DevClear(session.Match, devClearSent), true);
            Debug.Log($"[PawnRush] 치트(F6): 방장에게 {Teams.Name(self.Team)}팀 다음 미니게임 완료를 요청" + (sent ? "" : " (보내지 못함)"));
        }

        // R529: the flight cheat (development builds, F1): the host flies its own pawn; a client asks the host, reliably,
        // with a new number, for the state it wants (so a lost or repeated ask cannot flip it twice).
        byte devFlySent;
        bool flightAsked;
        void AskFlight()
        {
            if (!runners.TryGetValue(session.Self, out var self) || self.Pawn == null) return;
            if (authority)
            {
                self.Pawn.CheatFlying = !self.Pawn.CheatFlying;
                Debug.Log("[PawnRush] 치트(F1): 캐릭터 비행 " + (self.Pawn.CheatFlying ? "켬" : "끔"));
                return;
            }
            flightAsked = !flightAsked;
            devFlySent = (byte)(devFlySent == 255 ? 1 : devFlySent + 1);
            bool sent = Send(session.Host, RagdollNetProtocol.DevFly(session.Match, devFlySent, flightAsked), true);
            Debug.Log("[PawnRush] 치트(F1): 방장에게 캐릭터 비행 " + (flightAsked ? "켜기" : "끄기") + "를 요청" + (sent ? "" : " (보내지 못함)"));
        }

        void ReceiveDevFly(Runner r, byte[] bytes)
        {
            if (!Debug.isDebugBuild || !RagdollNetProtocol.ReadDevFly(bytes, session.Match, out byte seq, out bool on) || seq == r.DevFlySeq) return;
            r.DevFlySeq = seq;
            if (r.Pawn != null) r.Pawn.CheatFlying = on;
            Debug.Log($"[PawnRush] 치트(F1): {session.LogName(r.Id)} 님의 캐릭터 비행 " + (on ? "켬" : "끔"));
        }

        void ReceiveDevClear(Runner r, byte[] bytes)
        {
            if (!Debug.isDebugBuild || !RagdollNetProtocol.ReadDevClear(bytes, session.Match, out byte seq) || seq == r.DevClearSeq) return;
            r.DevClearSeq = seq;
            PawnRushRound.Current?.CompleteNextMiniGame(r.Team, session.Name(r.Id));
        }

        // Host: a player's input. The presses are counts: what is new since the last one heard waits for the physics.
        // arrivedAt: when Steam received it, on Time.realtimeSinceStartupAsDouble's clock (R306 [0]).
        void ReceiveInput(ulong id, byte[] bytes, double arrivedAt)
        {
            if (!runners.TryGetValue(id, out var r))
            {
                // R697: a spectator's packet carries only what it has heard of the skills' moments.
                if (session.IsSpectator(id) && RagdollNetProtocol.ReadLabInput(bytes, session.Match, out _, out _, out var heard))
                {
                    if (!watchers.TryGetValue(id, out var w)) watchers[id] = w = new Watcher();
                    SkillWire.TakeAck(heard.eventAck, ref w.EventAck, ref w.AckSet);
                    w.HeardAt = Time.realtimeSinceStartup;
                    w.LossPercent = heard.lossPercent;
                }
                return;
            }
            if (RagdollNetProtocol.TypeOf(bytes) == RagdollNetProtocol.TypeDevClear) { ReceiveDevClear(r, bytes); return; }
            if (RagdollNetProtocol.TypeOf(bytes) == RagdollNetProtocol.TypeDevFly) { ReceiveDevFly(r, bytes); return; }
            if (RagdollNetProtocol.TypeOf(bytes) == RagdollNetProtocol.TypeTeamGuard) { ReceiveTeamGuard(r, bytes); return; }
            if (RagdollNetProtocol.TypeOf(bytes) == RagdollNetProtocol.TypeUnstuck) { ReceiveUnstuck(r, bytes); return; }
            if (RagdollNetProtocol.TypeOf(bytes) == RagdollNetProtocol.TypeLoadoutAsk) { ReceiveLoadoutAsk(r, bytes); return; }
            if (RagdollNetProtocol.TypeOf(bytes) == RagdollNetProtocol.TypeRookAsk) { ReceiveRookAsk(r, bytes); return; }
            if (!RagdollNetProtocol.ReadLabInput(bytes, session.Match, out uint sequence, out uint clientTime, out var fresh)) return;
            if (r.Sequence != 0 && !RagdollNetProtocol.Newer(sequence, r.Sequence))
            {
                if (!InputRestart.Is(sequence, r.Sequence, Time.realtimeSinceStartup - r.InputAt)) return;   // overtaken: its counts are stale
                r.Synced = r.AckSet = false;   // R1134: its game began again: its counts from here, and every moment kept
                r.UnstuckSeq = r.LoadoutSeq = r.DevClearSeq = r.DevFlySeq = r.RookSeq = 0;   // (its asks count from 1 again as well)
            }
            if (!r.Synced)
            {
                // Counts start where they are when the host first hears the player (after a host change too).
                r.Synced = true;
                r.Jumps = fresh.jumps;
                r.Shoves = fresh.shoves;
                r.Abilities = fresh.abilities;
                r.Abilities2 = fresh.abilities2;
                r.Abilities3 = fresh.abilities3;
                r.Skills = fresh.skills;
                r.Wheels = fresh.wheel;
                r.PieceSeq = fresh.pieceSeq;
                r.EmoteSeq = fresh.emoteSeq;   // an emote asked for before the host heard this player is not played late
            }
            // A new promotion choice: the pad it is for checks that this pawn is the one choosing.
            if (fresh.pieceSeq != 0 && fresh.pieceSeq != r.PieceSeq)
            {
                r.PieceSeq = fresh.pieceSeq;
                if (r.Driver != null) StationPromotion.Choose(r.Driver, (PieceKind)fresh.pieceAsk);
            }
            // R967: a new emote ask (Ctrl+1 ..): the pawn plays it if it can now (RagdollPawn.PlayEmote), and the moment that
            // raises reaches every PC with the others (OnPawnRushFx), which all play it (GameEmotes).
            if (fresh.emoteSeq != 0 && fresh.emoteSeq != r.EmoteSeq)
            {
                r.EmoteSeq = fresh.emoteSeq;
                if (r.Pawn != null && r.EmoteAsks.Take(Time.realtimeSinceStartup, 10, 10)) r.Pawn.PlayEmote(fresh.emoteAsk);   // R1183
            }
            r.Jump = Mathf.Min(4, r.Jump + PressCount.Take(fresh.jumps, ref r.Jumps));
            r.Shove = Mathf.Min(4, r.Shove + PressCount.Take(fresh.shoves, ref r.Shoves));
            r.Ability = Mathf.Min(4, r.Ability + PressCount.Take(fresh.abilities, ref r.Abilities));
            r.Ability2 = Mathf.Min(4, r.Ability2 + PressCount.Take(fresh.abilities2, ref r.Abilities2));
            r.Ability3 = Mathf.Min(4, r.Ability3 + PressCount.Take(fresh.abilities3, ref r.Abilities3));
            r.Skill = Mathf.Min(4, r.Skill + PressCount.Take(fresh.skills, ref r.Skills));
            r.Wheel = Mathf.Clamp(r.Wheel + WheelCount.Take(fresh.wheel, ref r.Wheels), -32f, 32f);
            r.Input = fresh;
            r.Sequence = sequence;
            r.ClientTimeMs = clientTime;
            r.InputAt = Time.realtimeSinceStartup;
            if (r.ArrivedAt < 0d) r.ArrivedAt = arrivedAt;
            SkillWire.TakeAck(fresh.eventAck, ref r.EventAck, ref r.AckSet);
        }

        // Not the host: my promotion choice, sent in every input from now on with a new number (never 0).
        void AskPiece(PieceKind piece)
        {
            pending.pieceAsk = (byte)piece;
            pending.pieceSeq = (byte)(pending.pieceSeq == 255 ? 1 : pending.pieceSeq + 1);
        }

        // Not the host (R967): my emote key, an ask like the promotion's - in every input from now on with a new number,
        // so a lost packet does not lose it. The host decides; the emote shows here when its moment comes back.
        void AskEmote(int slot)
        {
            pending.emoteAsk = (byte)slot;
            pending.emoteSeq = (byte)(pending.emoteSeq == 255 ? 1 : pending.emoteSeq + 1);
        }

        // Not the host: count my presses, draw my own press and aim at once (D-S3), send 60 times a second and at once
        // when the input changes (R306 [2]).
        void ClientInput(PawnInput local, float now)
        {
            if (local.emote != 0) AskEmote(local.emote);
            if (local.jump) myJumps = PressCount.Add(myJumps);
            if (local.shove) myShoves = PressCount.Add(myShoves);
            if (local.ability) myAbilities = PressCount.Add(myAbilities);
            if (local.ability2) myAbilities2 = PressCount.Add(myAbilities2);
            if (local.ability3) myAbilities3 = PressCount.Add(myAbilities3);
            if (local.skill) mySkills = PressCount.Add(mySkills);
            if (local.jump || local.shove || local.ability || local.ability2 || local.ability3 || local.skill) presses.Pressed(NowMs());
            pending.Hold(local);
            if (runners.TryGetValue(session.Self, out var me) && me.Pawn != null)
            {
                float hold = Mathf.Clamp(roundTripMs / 1000f + 0.25f, 0.25f, 0.8f);
                if (local.skill) me.Pawn.PredictPress(0, hold);
                bool builds = me.Pawn.RookBuilding;   // R1260: both clicks are the builder's then
                if (local.shove && !builds) me.Pawn.PredictPress(1, hold);
                if (local.grab && !grabWasDown && !builds) me.Pawn.PredictPress(2, hold);
                me.Pawn.ViewAim(local.aim);
                RookBuildClient(me.Pawn, local);
                if (me.Pawn.WheelOnSkill) myWheel.Add(local.reel);
            }
            grabWasDown = local.grab;
            // The counts every frame: the gate compares them with the ones last sent.
            pending.jumps = myJumps;
            pending.shoves = myShoves;
            pending.abilities = myAbilities;
            pending.abilities2 = myAbilities2;
            pending.abilities3 = myAbilities3;
            pending.skills = mySkills;
            pending.wheel = myWheel.Count;
            if (!InputDue(now)) return;
            inputAt = now;
            pending.eventAck = inbox.Started ? inbox.Acked : (ushort)0;
            pending.roundTripMs = (ushort)Mathf.Clamp(Mathf.RoundToInt(roundTripMs), 0, ushort.MaxValue);
            pending.delayMs = (byte)Mathf.Clamp((int)Math.Round(delay.Milliseconds), 0, 255);
            pending.lossPercent = (byte)Mathf.Clamp((int)Math.Round(delay.LossShare * 100d), 0, 100);
            // Unreliable like the lab's: a lost packet only delays a press (the counts carry it), never drops it.
            Send(session.Host, RagdollNetProtocol.LabInput(session.Match, ++inputSequence, NowMs(), pending), false);
            lastSent = pending;
        }

        // R306 [2]: on the 60 Hz schedule, and at once when the input changed (InputSendGate). "-latencyBefore=2": the
        // slots only; with 1 as well, the old "1/60 s since the last send" (slipping a frame each time, as before).
        bool InputDue(float now)
        {
            if (Before.SlotsOnly && Before.Slipping) return now - inputAt >= InputInterval;
            bool changed = !Before.SlotsOnly && pending.DiffersFrom(lastSent);
            return inputGate.Due(Time.realtimeSinceStartupAsDouble, changed, Before.SlotsOnly ? 0d : SendSchedule.Early);
        }

        // arrivedAt: when Steam received it, on Time.realtimeSinceStartupAsDouble's clock (R1134, as an input's).
        void ReceiveSnapshot(byte[] bytes, double arrivedAt)
        {
            var snap = spare.Count > 0 ? spare.Pop() : new RagdollSnapshot();
            bool read = RagdollNetProtocol.ReadSnapshot(bytes, session.Match, snap);
            if (read && Recording) record.Snapshot(snap.tick, snap.hostTimeMs, arrivedAt * 1000d);   // R1225: a late one too
            if (!read || (lastPose != 0 && !RagdollNetProtocol.Newer(snap.tick, lastPose)))
            {
                spare.Push(snap);
                return;
            }
            // R1183: every PC's obstacles run by the one server clock, so an honest host's is within seconds of this PC's own. One
            // that is not would set every obstacle elsewhere, or have this PC plan hours of them at once: the pose stands, the time is
            // this PC's.
            double shared = sharedClock != null ? sharedClock() : 0;
            if (shared > 1e9 && Math.Abs(snap.obstacleTime - shared) > StrangeClock) snap.obstacleTime = shared;
            // R1134: all of them (it was 30 at most): a line away for two seconds is not a host that stopped (PlaybackDelay).
            int lost = lastPose != 0 ? (int)Math.Min(100000u, snap.tick - lastPose - 1) : 0;
            lastPose = snap.tick;
            snapshotsIn++;
            snapshotBytesLast = bytes.Length;
            hostSilence.Heard(Time.realtimeSinceStartup);
            heardHost = true;
            // R1134: the loading's stops say nothing about the race, and a match that went at 60 before stays as it was.
            delay.RidesStops = bigMatch && Racing();
            delay.Arrived(Time.realtimeSinceStartupAsDouble * 1000d, snap.hostTimeMs, lost, arrivedAt * 1000d);
            // Round trip: my input's time as the host echoes it (the newest one its physics played, R306).
            uint nowMs = NowMs();
            double echoMs = -1d;
            for (int i = 0; i < snap.count; i++)
            {
                var pose = snap.At(i);
                if (pose.id != session.Self || pose.ack == 0) continue;
                int sample = RagdollWire.AckAge(nowMs, pose.ack);
                if (sample < 0 || sample >= 10000) continue;
                roundTripMs = roundTripMs <= 0f ? sample : Mathf.Lerp(roundTripMs, sample, 0.2f);
                echoMs = nowMs - (double)sample;
            }
            // R306 [0]: a press being timed is answered by the first snapshot echoing its input or a later one.
            presses.Arrived(nowMs, echoMs, snap.hostTimeMs);
            buffer.Add(snap);
        }

        // Not the host: the host's draw (course 01), each station's progress and look, the course's own state (course
        // 01's pads, a round's sections) and the race.
        void ApplyState(PawnRushNetState s)
        {
            if (match == null) return;
            match.ApplyBefore(s);
            int stations = Mathf.Min(s.StationCount, match.StationCount);
            for (int k = 0; k < stations; k++)
            {
                var station = match.Station(k);
                var game = station != null ? station.Game : null;
                if (game == null || station.GameIndex != s.Game[k]) continue;
                var block = new NetBlock(s.Block[k], 0, s.BlockLength[k]);
                game.ReadNet(ref block);
                game.ApplyRemote(s.Progress[k], s.Completed[k]);
                if (s.GateOpen[k]) station.OpenGateNow();
            }
            match.ApplyAfter(s);
            if (finish != null) finish.ApplyRemote(s.Winner, s.Clock, s.FinisherSeat, s.FinisherTime, s.FinisherCount);
            ApplySeats(s);
        }

        // R538: the host's word on each seat's checkpoint and piece. A seat in play here takes the checkpoint if it
        // is further on than this PC knew (its piece comes with its pose); a seat nobody sits in here is a player who
        // is away, kept for when they come back.
        void ApplySeats(PawnRushNetState s)
        {
            for (int k = 0; k < s.SeatCount && k < PawnRushNetState.MaxSeats; k++)
            {
                byte seat = s.SeatRef[k];
                if (seat == SkillWire.None) continue;
                int order = s.SeatCheckpoint[k] == PawnRushNetState.NoCheckpoint ? int.MinValue : s.SeatCheckpoint[k];
                SkillWire.Place(seat, out int team, out int slot);
                Runner runner = null;
                foreach (var r in runners.Values)
                    if (r.Team == team && r.Slot == slot) { runner = r; break; }
                if (runner != null) { TakeCheckpoint(runner, order); continue; }
                var piece = ChessPieces.IsValid(s.SeatPiece[k]) ? (PieceKind)s.SeatPiece[k] : PieceKind.Pawn;
                int known = away.TryGetValue(seat, out var was) ? was.Checkpoint : int.MinValue;
                away[seat] = new AwaySeat { Checkpoint = Math.Max(order, known), Piece = piece };
            }
        }

        // A client keeps the course states until the pawns it draws reach their host time (R126).
        void QueueState(PawnRushNetState s)
        {
            var copy = statePool.Count > 0 ? statePool.Pop() : new PawnRushNetState();
            copy.CopyFrom(s);
            stateQueue.Add(copy);
            // Never more than a second's worth: the oldest are applied at once (a stalled playback).
            while (stateQueue.Count > 32) ApplyQueued(0);
        }

        void ApplyDueStates()
        {
            // Before the first snapshot there is no playback to wait for.
            while (stateQueue.Count > 0 && (playback <= 0d || stateQueue[0].HostTimeMs <= playback + 0.5d)) ApplyQueued(0);
        }

        void ApplyQueued(int index)
        {
            var s = stateQueue[index];
            stateQueue.RemoveAt(index);
            try { ApplyState(s); }
            catch (Exception e) { Debug.LogException(e); }
            statePool.Push(s);
        }

        // ------------------------------------------------------------------ the obstacle clock (R126)

        // The shared clock advanced with the physics steps: the runtime's shared clock reads real time, which
        // moves a whole frame at once, so several physics steps of a frame would see the same time and the
        // obstacles would move in jerks. Only the offset to the shared clock is measured, eased in a little each
        // frame (jumps on the first frame or a hitch).
        void SyncObstacleClock()
        {
            double target = sharedClock() - Time.fixedTimeAsDouble;
            double error = target - obstacleOffset;
            if (!obstacleSynced || Math.Abs(error) > 0.25)
            {
                obstacleOffset = target;
                obstacleSynced = true;
                ObstacleClock.Jumped();
            }
            else obstacleOffset += Math.Max(-0.002, Math.Min(0.002, error));
        }

        double HostObstacleTime() => Time.fixedTimeAsDouble + obstacleOffset;

        // What the obstacles read: the host its own clock; a client the host's stamp at the moment it draws (until
        // the first snapshot, the shared clock).
        double MatchObstacleTime() => authority || !hostObstacles.HasSample ? HostObstacleTime() : hostObstacles.Now(Time.timeAsDouble);

        // The start bar sinks at the match's shared start plus its countdown, by the obstacle clock, on every PC.
        void ArmStartBar()
        {
            if (startBarSet || StartBar.Current == null || SharedStart <= 0) return;
            startBarSet = true;
            // QA 16 · 17 (2026-12-09): the fly-over of the course from the throne to the start comes first, then the 3, 2, 1
            // (both drawn by PawnRushIntroFly; the entrance screen no longer counts). Protocol v83 (R1051; the 12.9-test
            // build's v80): a v82 PC sinks it sooner.
            StartBar.Current.ReleaseAtClock(SharedStart + PawnRushIntroFly.FlySeconds + StartBar.Current.Countdown);
            PawnRushIntroFly.Ensure();
        }

        // R1148: the shared start is known and still ahead: the screen has opened for the 3, 2, 1 (MatchStart.OpensAhead) and this
        // PC's player stands. Each PC holds its own, as its loading screen did until the start: nothing on the wire. (A match
        // whose start never came - 0 - holds nobody.)
        bool CountingIn => SharedStart > 0 && sharedClock != null && sharedClock() < SharedStart;

        // 3, 2, 1 and "출발!" over the match, where no start bar does it (PawnRushIntroFly; a match's course has none).
        void CountIn()
        {
            if (StartBar.Current != null || SharedStart <= 0 || sharedClock == null || ended) return;
            double left = SharedStart - sharedClock();
            if (left > 0) MatchCount.Warm(Loc.T("출발!"));
            if (left > MatchStart.CountSeconds || left <= -MatchCount.GoSeconds || LoadingScreenView.Showing || SettingsWindow.IsOpen) return;
            MatchCount.Show((float)left, (float)MatchStart.CountSeconds, Loc.T("출발!"));
        }

        // R508: the round's sections count from the lobby's go once it is known (before the race: the mini-games are
        // built again from it), on every PC.
        void ArmMatchStart()
        {
            if (matchStartSet || match == null || SharedStart <= 0) return;
            matchStartSet = true;
            match.StartAt(SharedStart);
            if (finish != null) finish.StartAtClock(SharedStart);   // R1138: the race's clock counts from here too, not from the scene's start
            lineTrial.Anew();   // R1134: every PC stops for a moment to build them, and nobody's round trip is the line's then
        }

        // R295: the match's shared start has passed, by the runtime's shared clock: from then on at the latest a client
        // counts its host's silence.
        bool Started() => SharedStart > 0 && sharedClock != null && sharedClock() >= SharedStart;

        // R1134: the match's shared start (0: not announced yet), out of the room's text once a frame: it is read several times
        // in each, and each reading made the text anew.
        double SharedStart
        {
            get
            {
                if (sharedStartRead != Time.frameCount)
                {
                    sharedStartRead = Time.frameCount;
                    sharedStart = session.StartAt;
                }
                return sharedStart;
            }
        }
        double sharedStart;
        int sharedStartRead = -1;

        /// <summary>The host's skills packet: the states at once (D-S4), the moments queued to play with the bodies.</summary>
        void ReceiveSkills(byte[] bytes)
        {
            if (!RagdollNetProtocol.ReadSkills(bytes, session.Match, skillIn)) return;
            bool newer = !skillsApplied || unchecked((int)(skillIn.HostTimeMs - lastSkillsTime)) > 0;
            if (newer)
            {
                skillsApplied = true;
                lastSkillsTime = skillIn.HostTimeMs;
                ApplyStates();
                ApplyWires();
                SkillRope.Apply(skillIn, pawnOf);
            }
            inbox.Window(skillIn.FirstSeq);
            foreach (var e in skillIn.Events)
            {
                if (!inbox.AcceptNext(e.Seq)) continue;
                int at = eventQueue.Count;
                while (at > 0 && unchecked((int)(eventQueue[at - 1].TimeMs - e.TimeMs)) > 0) at--;
                eventQueue.Insert(at, e);
            }
        }

        void ApplyStates()
        {
            seenStates.Clear();
            foreach (var s in skillIn.States)
            {
                var pawn = PawnOf(s.Pawn);
                if (pawn == null || !pawn.NetworkPuppet) continue;
                pawn.ApplySkillNet(s, pawnOf);
                seenStates.Add(pawn);
            }
            foreach (var r in runners.Values)
                if (r.Pawn != null && r.Pawn.NetworkPuppet && !seenStates.Contains(r.Pawn)) r.Pawn.ClearSkillNet();
        }

        void ApplyWires()
        {
            seenWires.Clear();
            foreach (var o in skillIn.Wires)
            {
                seenWires.Add(o.Id);
                if (!remoteWires.TryGetValue(o.Id, out var wire) || wire == null)
                {
                    var owner = PawnOf(o.Owner);
                    var skills = owner != null && owner.PawnRushSkills != null ? owner.PawnRushSkills
                               : PawnRushCourseSkills.Current != null ? PawnRushCourseSkills.Current.skills : null;
                    if (skills == null) continue;
                    float yaw = o.Yaw * Mathf.Deg2Rad;
                    wire = SkillTripwire.SpawnRemote(owner, o.Id, new Vector3(o.X, o.Y, o.Z), new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)), skills);
                    remoteWires[o.Id] = wire;
                }
                wire.ApplyNet(o);
                if (!wire.NetFxShown && o.Age > 0.6f)
                {
                    // Joined after it was laid (its moment is gone): its squares are drawn now instead.
                    wire.NetFxShown = true;
                    replaying = true;
                    try
                    {
                        RagdollPawn.RaiseSkillFx(new SkillFxEvent
                        {
                            kind = SkillFxKind.BishopWire, by = wire.Owner, at = new Vector3(o.X, o.Y, o.Z), dir = wire.Forward, size = wire.LineLength, source = wire,
                        });
                    }
                    finally { replaying = false; }
                }
            }
            goneWires.Clear();
            foreach (var pair in remoteWires)
                if (!seenWires.Contains(pair.Key)) goneWires.Add(pair.Key);
            foreach (ushort id in goneWires)
            {
                if (remoteWires.TryGetValue(id, out var wire) && wire != null) wire.RemoveRemote();
                remoteWires.Remove(id);
            }
        }

        /// <summary>The moments whose time the bodies drawn have reached (in step with the poses).</summary>
        void DispatchEvents()
        {
            if (eventQueue.Count == 0 || playback <= 0d) return;
            int n = 0;
            while (n < eventQueue.Count && eventQueue[n].TimeMs <= playback + 0.5d) n++;
            // Taken off the queue first: an effect that throws must not hold up the ones after it.
            eventBatch.Clear();
            for (int i = 0; i < n; i++) eventBatch.Add(eventQueue[i]);   // not GetRange: a new list every frame (R297)
            eventQueue.RemoveRange(0, n);
            foreach (var e in eventBatch)
            {
                if (e.Mode != SkillWire.ModePawnRush) continue;
                try { Play(e, playback - e.TimeMs); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        // late: how long after the poses it belongs to (ms).
        void Play(SkillWireEvent w, double late)
        {
            var kind = (SkillFxKind)w.Kind;
            SkillTripwire wire = null;
            if (w.Source != 0) remoteWires.TryGetValue(w.Source, out wire);
            var fx = new SkillFxEvent
            {
                kind = kind, by = PawnOf(w.By), target = PawnOf(w.Target), at = new Vector3(w.X, w.Y, w.Z),
                dir = new Vector3(w.Dx, w.Dy, w.Dz), normal = new Vector3(w.Ux, w.Uy, w.Uz), count = w.Count, size = w.Size, source = wire,
            };
            if (!fx.Told(late)) return;   // (over a second late - but something still standing, as far on as it is: R1134)
            if (kind == SkillFxKind.BishopWire)
            {
                if (wire == null || wire.NetFxShown) return;
                wire.NetFxShown = true;
            }
            replaying = true;
            try { RagdollPawn.RaiseSkillFx(fx); }
            finally { replaying = false; }
        }

        // Not the host: the pawns drawn the measured playback delay behind the newest snapshot, blended between two;
        // far behind (the host stopped a moment), it jumps (R123).
        void Playback()
        {
            if (buffer.Count == 0) return;
            if (RunOnDraws()) return;   // R1228: past the newest snapshot, and the moment after (SteamPawnRushLink.RunOn.cs)
            var newest = buffer[buffer.Count - 1];
            double target = newest.hostTimeMs - delay.Milliseconds;
            if (playback <= 0d) playback = target;
            double shown = playback;
            playback = PlaybackDelay.Advance(playback, target, newest.hostTimeMs, Time.unscaledDeltaTime * 1000d, out double rate, out _);
            if (Recording) record.Picture(playback - shown);   // R1225
            // R306 [6] (P3, a development build's F7): this PC's own pawn drawn up to the lost-snapshot margin sooner
            // (PlaybackDelay.LeadMs), never past the newest snapshot, and the obstacles at its time - the course it runs on
            // where the host had it for that pose; the others are drawn that much behind the obstacles. Off by default.
            ownLeadMs = ownLead ? delay.LeadMs : 0d;
            double own = Math.Min(playback + ownLeadMs, newest.hostTimeMs);
            Bracket(playback, out var from, out var to, out float t);
            Bracket(own, out var ownFrom, out var ownTo, out float ownT);
            // Obstacles on the same timeline as the pawns drawn this frame (with the lead, as this PC's own).
            hostObstacles.Sample(HostObstacleClock.Interpolate(ownFrom.obstacleTime, ownTo.obstacleTime, ownT), Time.timeAsDouble, rate);
            bool lead = ownLeadMs > 0d;
            for (int i = 0; i < to.count; i++)
                if (!lead || to.At(i).id != session.Self) Draw(to.At(i), from, to, t);
            if (lead)
                for (int i = 0; i < ownTo.count; i++)
                    if (ownTo.At(i).id == session.Self) { Draw(ownTo.At(i), ownFrom, ownTo, ownT); break; }
            presses.Drawn(NowMs(), own);
            TrimBuffer();
        }

        // The two buffered snapshots around host time `time`, and how far between them it is.
        void Bracket(double time, out RagdollSnapshot from, out RagdollSnapshot to, out float t)
        {
            from = buffer[0];
            to = from;
            foreach (var snapshot in buffer)
            {
                to = snapshot;
                if (snapshot.hostTimeMs >= time) break;
                from = snapshot;
            }
            t = Mathf.Clamp01((float)((time - from.hostTimeMs) / Math.Max(1, (double)to.hostTimeMs - from.hostTimeMs)));
        }

        // One pawn drawn: its pose in the later snapshot, blended from the earlier one's (as it is when the pawn was put
        // there in between, R1134: JumpCut).
        void Draw(RagdollPose b, RagdollSnapshot from, RagdollSnapshot to, float t)
        {
            if (!runners.TryGetValue(b.id, out var r) || r.Pawn == null) return;
            RagdollPose a = b;
            for (int j = 0; j < from.count; j++) if (from.At(j).id == b.id) { a = from.At(j); break; }
            if (JumpCut.Cuts(a.snap, b.snap, Vector3.Distance(a.hips, b.hips), (double)to.hostTimeMs - from.hostTimeMs)) r.Pawn.ApplyNetworkPose(b);
            else
            {
                RagdollPose.Blend(a, b, t, blend);
                r.Pawn.ApplyNetworkPose(blend);
            }
        }
    }
}
