using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.Network;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.Game
{
    // The single owner of the Steam session, created once and kept across scene
    // loads. Before this, the lobby scene owned the session, so loading any other
    // scene would have shut Steam down and dropped the party and the match.
    //
    // It also runs the scene flow:
    //   Intro -> Lobby            the title screen, on any key
    //   Lobby -> mode scene       when the match starts (every client sees phase=playing);
    //                             the scene comes from the match room's game mode
    //   mode scene -> Lobby       when the match ends or the player leaves
    //
    // Scene objects never reference this Steam-gated assembly. Each scene is
    // given its controller here, when it loads.
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class NetworkRuntime : MonoBehaviour
    {
        public static NetworkRuntime Instance { get; private set; }

        public SteamSession Session { get; private set; }
        public SteamMotion Motion { get; private set; }
        // Voice chat (Docs/Architecture/UI.md "음성 채팅", R131): Steam's microphone and the speakers.
        public SteamVoice Voice { get; private set; }
        // R862: one-to-one chat with a Steam friend (Docs/Architecture/UI.md "친구 1:1 대화"), as Steam friend messages;
        // the lobby's friends card opens it (LobbyBootstrap, FriendChatWindow), a match's chat box shows what arrives.
        public SteamFriendChat FriendChat { get; private set; }
        bool friendChatFailed;
        // R1013 (Docs/Network/PLAY_LOGS.md): the play-log share, test builds only (TestRules, TestSwitch.Logs): this PC's logs go to every
        // player in its party, match or practice yard who turned on 게임플레이 → 플레이 로그 → "다른 플레이어 로그 받기";
        // with that on, this PC takes theirs. Null until Steam is up, and in a release build.
        public SteamPlayLogs PlayLogs { get; private set; }
        float playLogsResume;
        public IMoveInputSource Controls { get; private set; }

        // The active scene says whether local input may move the pawn: false while
        // typing a lobby number, or with the window in the background.
        public Func<bool> MovementGate { get; set; }

        // True while nobody may move: the loading screen before the shared start, or the chat open.
        // A scene that reads its own input (a match it simulates itself) checks this.
        public bool InputBlocked => loading || loader == null || loader.Blocking || ChatBox.KeysHeld || GameMenu.IsOpen;

        bool inMatchScene, loading, customSimulation, escapeLeaves, waitingStreamHere;
        // The scene the running match loaded, from its game mode.
        string matchScene = "";
        readonly SharedClock clock = new SharedClock();
        // Lobby -> match behind the loading screen, and the shared start.
        MatchLoader loader;
        // The chat, one panel for every scene (Docs/Architecture/UI.md "채팅").
        ChatBox chat;
        // The voice chat's sound and its match HUD (talkers top left, the P sheet).
        VoicePlayback speakers;
        VoiceHud voiceHud;
        // R1193: what is said, over the pieces: my own words are read on this PC.
        SpeechBubbles bubbles;
        SpeechToText speech;
        bool speechTried, speechTold;
        string speechLang;
        ushort toldNumber;
        readonly List<(ulong id, VoiceChannel channel)> talkers = new List<(ulong id, VoiceChannel channel)>();
        readonly SheetData sheet = new SheetData();

        // Only scenes that belong to the online flow start Steam. A course or test
        // scene opened on its own stays offline and runs its local playtest.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string first = SceneManager.GetActiveScene().name;
            if (first == SceneNames.Intro || first == SceneNames.Lobby) Ensure();
            // A course played offline goes on to its result scene and then the lobby (R125): the lobby
            // loaded later starts the session then, as if the game had started there.
            SceneManager.sceneLoaded -= LateStart;
            SceneManager.sceneLoaded += LateStart;
        }

        static void LateStart(Scene scene, LoadSceneMode mode)
        {
            if (Instance == null && (scene.name == SceneNames.Intro || scene.name == SceneNames.Lobby)) Ensure();
        }

        // Player Settings > Version, plus "-dev" for the Editor and development builds and (R1197) "-test" for a plain build that
        // stays with the team (TestSwitch.TeamBuild): it knows a mode that a shipped build does not, and its rooms take bots and
        // start with fewer. The three never meet, neither in a search nor in a party.
        // Raise the version for every build handed to testers, so stale copies
        // are told to update instead of desyncing.
        // R1226: nor do the two branches' editors and development builds: their course maps are not numbered alike.
        public static string BuildTag => Application.version + (Debug.isDebugBuild ? (SteamEdition.On ? "-steamdev" : "-dev") : TeamBuild ? "-test" : "");
        public static bool TeamBuild => TestSwitch.TeamBuild(Debug.isDebugBuild);
        // R540 (user 11-10: "지금 빌드 파일에서는 AI봇 추가나 1대1일 경우에 게임을 시작하지 못해서 테스트가 불가능해. 나중에 제거하면
        // 되니까 우선 1대1이상인 경우에도 게임이 가능하도록"): TEMPORARY. The team tests with plain (release) builds, where a
        // public room started only from three a side and took no bots - four people could not start a match. While
        // this is true a release build has the development build's room rules: the manager starts from one a side
        // with the sides even (SteamSession.MinTeamToStart), the room takes bots (the entrance screen's "봇 추가 +"),
        // and F9 in the lobby wipes this player's desertions (a test leaves matches again and again).
        // TO REMOVE: set TestSwitch.InEveryBuild (Core/TestSwitch.cs, R1183) to false. Release builds go back to three a side,
        // people only, and the launch options and the free camera that change a match go with it.
        public const bool TestRulesInEveryBuild = TestSwitch.InEveryBuild;
        public static bool TestRules => Debug.isDebugBuild || TestRulesInEveryBuild;

        public static NetworkRuntime Ensure()
        {
            if (Instance != null) return Instance;
            var host = new GameObject("ChessFight Network Runtime");
            DontDestroyOnLoad(host);
            return host.AddComponent<NetworkRuntime>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.runInBackground = true;

            Controls = MoveInputSources.Create();
            Controls.Enable();
            // R1197, before the session: what only the team's builds have. 폰 러쉬 추가판 on the mode card (R1257; the user 12-27: "기본판으로
            // 출시를 할 거고"), and random matching's fixes until they have been seen over Steam - a test build started with
            // -oldMatching plays without them, to compare.
            GameModes.PlusOffered = TeamBuild;
            MatchFixes.On = TeamBuild ? Array.IndexOf(Environment.GetCommandLineArgs(), MatchFixes.OffArgument) < 0 : MatchFixes.Shipped;
            Debug.Log($"[ChessFight] 매칭 고침(R1197): {(MatchFixes.On ? "켜짐" : "꺼짐")}");
            // R1230: and how far away an opponent random matching brings: on in the team's builds until it has been seen over Steam.
            MatchReach.On = TeamBuild ? Array.IndexOf(Environment.GetCommandLineArgs(), MatchReach.OffArgument) < 0 : MatchReach.Shipped;
            Debug.Log($"[ChessFight] 매칭 거리(R1230): {(MatchReach.On ? "켜짐" : "꺼짐")}");
            // Development and release builds never meet: the build tag differs,
            // and only development builds may take bots into public matches - or, while TestRulesInEveryBuild
            // is on (R540), every build.
            Session = new SteamSession(BuildTag, TestRules);
            CourtSignals.ReadPeer = Session.ReadCourtLook;
            // The name chosen on the name screen (R84), shown and published by the session.
            Session.LocalName = PlayerProfile.Name;
            // R502: the host writes the shared start ("go") on the same clock every PC starts by.
            Session.SharedClock = clock.Now;
            // R533 (user 11-10, rule 3: "빌드용, 에디터는 미적용"): desertions are counted and matchmaking stopped in builds
            // only; the list is kept between runs, one for each Steam account on this PC.
            // R538: the started match this player may come back to, kept between runs (a crash, a closed game).
            Session.LoadRejoin = () => PlayerPrefs.GetString(RejoinKey, "");
            Session.SaveRejoin = text => { PlayerPrefs.SetString(RejoinKey, text); PlayerPrefs.Save(); };
            // R1224 (the user 12-28): the team's test builds count no desertions; a build with TestSwitch.InEveryBuild off does.
            Session.LeavePenaltyOn = !Application.isEditor && !TestSwitch.InEveryBuild;
            // Every online match's Esc menu (this one's, Sword Fight's own) says what leaving would cost just now.
            GameMenu.OnlineCost = () => Session != null ? Session.LeaveWarning : "";
            // R1157: and which match it is. (Sword Fight's one size is written nowhere.)
            GameMenu.OnlineHead = () =>
            {
                var mode = Session?.MatchMode;
                if (mode == null) return ("", "");
                int size = Session.StartTeamSize;
                return (Loc.T(mode.Name), size > 0 && MatchFormat.Fixed(mode.Key) == 0 ? Loc.F("{0} 대 {1}", size, size) : "");
            };
            PawnRushResultFlow.Rematch = RematchNow;
            PawnRushResultFlow.AskRematch = () => Session != null && Session.AskRematch();
            Session.LoadLeaves = () => PlayerPrefs.GetString(LeavesKey, "");
            Session.SaveLeaves = text => { PlayerPrefs.SetString(LeavesKey, text); PlayerPrefs.Save(); };
            // R674, settings → 소셜 → 파티 초대 받기: 모두 / Steam 친구만 / 받지 않기.
            Session.TakesInviteFrom = from => GameSettings.InvitesFrom == 0 || (GameSettings.InvitesFrom == 1 && Session.IsFriend(from));
            PlayerProfile.Changed += OnNameChanged;
            // R1226: a copy on its way out, started again by Steam (SteamRelaunch), does not go online for its last frames.
            if (!SteamRelaunch.Leaving) Session.Initialize();
            if (Session.Online) Motion = new SteamMotion(Session);
            // R1236: under the test App ID Steam keeps the player's controller from the game.
            XInputPad.PastSteam = Session.Online && SteamUtils.GetAppID().m_AppId == SteamSession.DevAppId;
            // R747: Steam's language for this game (the one the player set in its Properties), followed until the player
            // picks one in the settings window - only a language the string table marks ready (GameLanguage).
            // R785: under the test App ID (480, English only) Steam's own client language instead.
            if (Session.Online)
                GameLanguage.UseSteam(Languages.SteamName(SteamUtils.GetAppID().m_AppId == SteamSession.DevAppId,
                    SteamApps.GetCurrentGameLanguage(), SteamUtils.GetSteamUILanguage()));
            // Measures this PC in the background so the host role can go to the
            // machine that simulates fastest (Docs/Network/HOST.md).
            HostFitnessProbe.Start();
            // The settings window's top bar shows who is playing (R77).
            SettingsWindow.Identity = () => Session.Online ? Session.Name(Session.Self) : null;
            // R1013: the play-log page, in test builds only.
            if (TestRules && TestSwitch.Logs)
                SettingsWindow.PlayLogs = new SettingsWindow.PlayLogHooks
                {
                    Sending = () => PlayLogs != null ? PlayLogs.SendingLine() : Loc.T("Steam 연결 시 사용 가능"),
                    Taking = () => PlayLogs != null ? PlayLogs.TakingLine() : "",
                    OpenFolder = SteamPlayLogs.OpenFolder,
                    Folder = SteamPlayLogs.Folder,
                };
            // R842: the settings window's "튜토리얼 다시 하기" - from the lobby, alone and not matching.
            SettingsWindow.TutorialReplay = () =>
            {
                if (SceneManager.GetActiveScene().name != SceneNames.Lobby || SceneTransition.Busy) return false;
                if (!Application.CanStreamedLevelBeLoaded(SceneNames.Tutorial)) return false;
                if (Session != null && Session.Online && (Session.Busy || TutorialGuard.WithOthers())) return false;
                SettingsWindow.Close();
                SceneTransition.ToTutorial(new Vector2(.5f, .5f));
                return true;
            };
            loader = new MatchLoader(this, clock.Now);
            // A chat that fails to build must not take the session down with it.
            // On an object of its own: a UI document on this object would make the
            // loading screen's document (a child of this object) its child, and
            // Unity then refuses the loading screen's own panel settings.
            try
            {
                var chatHost = new GameObject("Chat");
                chatHost.transform.SetParent(transform, false);
                chat = chatHost.AddComponent<ChatBox>();
                chat.Build();
                // R1024: through the router - the 친구 channel and the "/w" · "/r" commands go as Steam friend messages.
                var router = new ChatRouter(this);
                chat.Connect(Session.Chat, router.CanUse, router.Say);
                chat.FriendTarget = router.Target;
            }
            catch (Exception e) { Debug.LogException(e); }
            // The voice chat (R131), built the same way: speakers and its HUD on objects of their own,
            // and a failure here leaves the session and the chat running.
            try
            {
                var voiceHost = new GameObject("Voice");
                voiceHost.transform.SetParent(transform, false);
                speakers = voiceHost.AddComponent<VoicePlayback>();
                speakers.PieceOf = id => id == Session.Self ? GameSettings.EchoKind : SpeakingPieces.Of(id)?.Kind ?? PieceKind.Pawn;
                bubbles = voiceHost.AddComponent<SpeechBubbles>();
                var hudHost = new GameObject("Voice HUD");
                hudHost.transform.SetParent(transform, false);
                voiceHud = hudHost.AddComponent<VoiceHud>();
                voiceHud.Build();
                voiceHud.NameOf = id => Session.Name(id);
                voiceHud.Sheet = FillSheet;
                StartVoice();
            }
            catch (Exception e) { Debug.LogException(e); }

            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach(SceneManager.GetActiveScene());
        }

        string LeavesKey => SteamEdition.SavedKey("ChessFight.Leaves.") + (Session != null ? Session.Self : 0);
        string RejoinKey => SteamEdition.SavedKey("ChessFight.Rejoin.") + (Session != null ? Session.Self : 0);

        // The in-game menu's 나가기 in a network match (R533): the player's own choice, a desertion while the match is
        // under way; the menu's warning says first what this one would cost.
        // R1157: the result screens' 다시 매칭 in both modes (SteamSession.Rematch.cs).
        RematchView RematchNow()
        {
            if (Session == null) return default;
            if (Session.Rematching) return new RematchView(RematchState.Going);
            if (!Session.CanRematch) return default;
            if (!Session.IsLeader) return new RematchView(Session.PartyGoesAgain ? RematchState.Called : RematchState.Waiting);
            double left = Session.PenaltySeconds;
            if (left > 0) return new RematchView(RematchState.Stopped, Loc.F("매칭 정지, {0} 남음", LeavePenalty.Clock(left)));
            return string.IsNullOrEmpty(Session.PenaltyNotice) ? new RematchView(RematchState.Ready)
                                                               : new RematchView(RematchState.Stopped, Loc.T("파티원이 매칭 정지 중입니다"));
        }

        GameMenu MatchMenu(GameObject host) => GameMenu.Use(host, () => Session.LeaveByChoice(), true);
        public static GameMenu UseMatchMenu(GameObject host) => Instance != null ? Instance.MatchMenu(host) : null;

        void OnNameChanged()
        {
            if (Session != null) Session.LocalName = PlayerProfile.Name;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            loading = false;
            Attach(scene);
            loader?.SceneLoaded(scene.name);
            // R1134: the match's scene has come up after its room opened again (SteamSession.Again.cs): the match was decided and
            // its host back in the room while this PC was still loading. Nothing runs that scene (the links are made for a
            // started match only): the player was left in a course without its piece, and the room could not start its next
            // match ("결과를 보는 1명"). Back to the room's screen at once. Only here, as the scene comes up: one that played on
            // to the end has its own end and result to see.
            if (inMatchScene && scene.name == matchScene && Session != null && Session.AwayInResult)
                Session.Cancel("경기 씬이 켜지기 전에 경기가 끝나고 방이 다시 열려 있어 돌아감");
        }

        void Attach(Scene scene)
        {
            customSimulation = escapeLeaves = false;
            // R895: the practice yard is a scene with a simulation of its own (its scene is a copy of the tutorial's, flag
            // and all) but it is entered from a waiting room - whose stream (SteamMotion, channel 31) must go on there.
            waitingStreamHere = scene.name == SceneNames.PracticeYard;
            foreach (var root in scene.GetRootGameObjects())
            {
                var config = root.GetComponentInChildren<GameSceneConfig>(true);
                if (config == null || !config.customMatchSimulation) continue;
                customSimulation = true;
                escapeLeaves |= config.escapeLeavesMatch;
            }
            switch (scene.name)
            {
                case SceneNames.Intro: Host(scene).AddComponent<IntroController>(); break;
                case SceneNames.Lobby: Host(scene).AddComponent<LobbyBootstrap>(); break;
                // R841: the first-run tutorial gives way to an invite or a friend joining (TutorialGuard).
                case SceneNames.Tutorial: Host(scene).AddComponent<TutorialGuard>(); break;
                // R870: the matchmaking practice yard - the matching on its card, back to the lobby when it ends (PracticeYardBootstrap).
                case SceneNames.PracticeYard: Host(scene).AddComponent<PracticeYardBootstrap>(); break;
            }
            // A mode scene opened as the match scene shows the networked pawns
            // instead of its offline playtest.
            if (inMatchScene && scene.name == matchScene && !customSimulation) Host(scene).AddComponent<MatchSceneView>();
            // A match scene without a menu of its own: Esc is the in-game menu, and leaving it leaves the match.
            if (inMatchScene && scene.name == matchScene && escapeLeaves) MatchMenu(Host(scene));
        }

        // The scene's GameSceneConfig object when it has one, so the controller
        // sits next to the Inspector wiring; otherwise a fresh object in that scene.
        static GameObject Host(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var config = root.GetComponentInChildren<GameSceneConfig>(true);
                if (config != null) return config.gameObject;
            }
            var host = new GameObject("ChessFight Scene Controller");
            SceneManager.MoveGameObjectToScene(host, scene);
            return host;
        }

        // R736: whose match records the lobby shows and the matches write (one book for each Steam account on this PC).
        ulong recordsOwner = ulong.MaxValue;
        // R743: the 순위 tab's Steam leaderboards (this player's line up, the boards down).
        SteamLeaderboards leaderboards;

        void Update()
        {
            if (Session.Self != recordsOwner)
            {
                recordsOwner = Session.Self;
                MatchRecords.Owner = recordsOwner.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            // What the host election reads: this machine's best score so far (the probe
            // sits again while the player waits in the lobby, R294), and every frame's
            // time (a slow host hands the match on).
            int fitness = HostFitnessProbe.BaseScore();
            if (fitness > Session.LocalFitness)
            {
                Session.LocalFitness = fitness;
                // R533: the graphics card's time and what it leaves of the score (HostFitness.GpuFactor).
                double gpu = HostFitnessProbe.GpuMs;
                Debug.Log($"[ChessFight] 이 PC 성능 점수: {fitness} (벤치마크 {HostFitnessProbe.BenchMs:0.0}ms · 코어 {SystemInfo.processorCount} · 메모리 {SystemInfo.systemMemorySize}MB" +
                          (gpu > 0 ? $" · 그래픽 {gpu:0.0}ms ×{HostFitness.GpuFactor(gpu):0.00} {SystemInfo.graphicsDeviceName}" : " · 그래픽 측정 없음") +
                          $"{(Application.isEditor ? " · 에디터" : "")})");
            }
            Session.ReportFrame(Time.unscaledDeltaTime * 1000f);
            Session.Tick();
            if (Session.Online && (Session.YardScene ? Session.Yard : Session.Match) != 0)
                Session.PublishCourtLook(CourtSignals.Local);
            else Session.ResetCourtLook();
            // A successful Steam retry needs the movement layer built after the fact.
            if (Motion == null && Session.Online) Motion = new SteamMotion(Session);
            if (Voice == null && Session.Online) StartVoice();
            if (FriendChat == null && Session.Online && !friendChatFailed)
            {
                try { FriendChat = new SteamFriendChat(Session); }
                catch (Exception e) { friendChatFailed = true; Debug.LogException(e); }
            }
            try { UpdateVoice(); }
            catch (Exception e) { Debug.LogException(e); }
            // A leaderboard that fails must not take the session down with it.
            try
            {
                if (leaderboards == null && Session.Online && SteamEdition.KeepsCount(SteamUtils.GetAppID().m_AppId, SteamSession.DevAppId))
                    leaderboards = new SteamLeaderboards(Session);
                leaderboards?.Tick();
            }
            catch (Exception e) { Debug.LogException(e); }
            UpdatePlayLogs();

            // Read every frame so an edge-triggered jump is never buffered across
            // the frames where movement is suppressed.
            var intent = Controls.Read();
            if (MovementGate != null && !MovementGate()) intent = default;
            // Nobody moves before the shared start behind the loading screen, nor
            // while typing a chat line.
            if (loader.Blocking || ChatBox.KeysHeld || GameMenu.IsOpen) intent = default;
            // R295: nor is a host silent then: it may still be loading, or already in a scene that sends its own stream.
            if (Motion != null) Motion.Loading = loading || loader.Blocking;
            if (!customSimulation)
                Motion?.Update(Mathf.Clamp(intent.Move.x, -1f, 1f), Mathf.Clamp(intent.Move.y, -1f, 1f), intent.Jump);
            // R895: in the practice yard the waiting room's stream goes on, standing still (the pawn played there is the
            // yard's own). Without it a seated player that went to look round stopped being heard: the room's host took
            // its seat away after SteamSession.PeerLostAfter (3 s), and a host that went there stopped sending and the room
            // was handed on. Found by reading the code before the yard's own sync; never seen in a run.
            else if (waitingStreamHere)
                Motion?.Update(0f, 0f, false);
            // R148: a scene that runs its own match without a menu (Pawn Rush course 01) no longer leaves on Esc:
            // Esc opens the in-game menu (GameMenu, installed in Attach), whose "게임 나가기" asks first.

            // Development aid for the network review: F8 cycles extra delay and
            // loss on this machine, so one tester can play on a bad connection.
            if (Debug.isDebugBuild && Motion != null && LegacyKeys.Down(KeyCode.F8))
            {
                var presets = LinkProfile.Presets;
                int next = (Array.FindIndex(presets, p => p.RoundTripMs == Motion.Simulation.RoundTripMs && p.LossPercent == Motion.Simulation.LossPercent) + 1) % presets.Length;
                Motion.Simulation = presets[next];
                Debug.Log("[ChessFight] 지연 시뮬레이터: " + Motion.Simulation);
            }

            FollowMatch();
            // A broken loading screen falls back to loading without one, never to
            // a player stuck behind it.
            try { loader.Update(); }
            catch (Exception e) { Debug.LogException(e); loader.Cancel(); }

            // The chat: bottom left in the lobby, bottom right in any match scene
            // (its own simulation or not), hidden on the title and under the
            // entrance screen (matchmaking and loading).
            if (chat != null)
            {
                string shown = SceneManager.GetActiveScene().name;
                chat.OverFoot = shown == SceneNames.PawnRushVictory || shown == SceneNames.PawnRushLose;
                // R698: over a room's waiting room too (the entrance screen in its room layout).
                chat.Where = !loading && loader.RoomUp ? ChatBox.Layout.Room
                    : loading || loader.Covering ? ChatBox.Layout.Hidden
                    : inMatchScene ? ChatBox.Layout.Match
                    : SceneManager.GetActiveScene().name == SceneNames.Lobby ? ChatBox.Layout.Lobby
                    : SceneManager.GetActiveScene().name == SceneNames.PracticeYard ? ChatBox.Layout.Match   // R870: the yard plays like a match scene
                    : ChatBox.Layout.Hidden;
            }
            // The voice HUD the same way: talkers and the sheet in a match; the lobby shows voice on
            // its nameplates. Sword Fight keeps its team badge in the corner, so the list starts below it.
            if (voiceHud != null)
            {
                string active = SceneManager.GetActiveScene().name;
                voiceHud.Where = loading || loader.Covering ? VoiceHud.Layout.Hidden
                    : inMatchScene ? VoiceHud.Layout.Match
                    : active == SceneNames.Lobby ? VoiceHud.Layout.Lobby
                    : active == SceneNames.PracticeYard ? VoiceHud.Layout.Match   // R870: talkers top left, the sheet on its key
                    : VoiceHud.Layout.Hidden;
                voiceHud.TalkersTop = active == SceneNames.SwordFight ? 78f : 18f;
                // R1168: the scene is up and still covered - the sheet's letters are made now, not as it first opens.
                voiceHud.Behind = !loading && (inMatchScene ? active == matchScene && loader.Covering
                                                            : active == SceneNames.PracticeYard && SceneTransition.Busy);
            }
        }

        // ---------- voice chat (R131) ----------

        ulong voiceMatch;
        readonly VoiceKey talkKey = new VoiceKey();

        void StartVoice()
        {
            if (Voice != null || !Session.Online) return;
            Voice = new SteamVoice(Session) { Muted = VoiceBoard.IsMuted };
            if (GameSettings.MicUsual < 0f) Voice.Mic.Recall(GameSettings.MicUsual);
            Voice.Sink = (id, pcm, bytes, gain) => { if (id != Session.Self) tally.Real(id, bytes, Voice.SampleRate); if (speakers != null) speakers.Push(id, pcm, bytes, gain); };
            Voice.Missed = (id, bytes) => { if (speakers != null) speakers.Missing(id, bytes); };
            Voice.PieceSink = (id, talk, count) => { if (id != Session.Self) tally.Piece(id, count); if (speakers != null) speakers.PushPiece(id, talk, count); };
            Voice.PieceMissed = (id, count) => { tally.Lost(count); if (speakers != null) speakers.PieceMissing(id, count); };
            Voice.Mine = (pcm, bytes, gain, talking) =>
            {
                if (GameSettings.Bubbles) speech?.Hear(pcm, bytes, Voice.SampleRate, gain, talking, Time.realtimeSinceStartupAsDouble);
            };
            // Covered once more here: another player's game is not to be trusted with it.
            Voice.Said = (id, number, last, shout, text) =>
            {
                if (last) tally.Bubble(id);
                if (bubbles != null) bubbles.Say(id, number, last, shout, SpeechFilter.Cover(text));
            };
            SettingsWindow.VoiceLevel = () => Voice != null ? Voice.MicLevel : 0f;
            SettingsWindow.VoiceProblem = () => Voice != null ? Voice.Problem : "";
        }

        // Settings and keys into the voice, the voice into the board the HUDs read.
        void UpdateVoice()
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            if (Voice != null)
            {
                Voice.Enabled = GameSettings.VoiceOn;
                Voice.ListenParty = GameSettings.VoicePartyAuto;
                Voice.ListenTeam = GameSettings.VoiceTeamAuto;
                Voice.PushToTalk = GameSettings.PushToTalk;
                // Not while typing (a chat line, a name, a room number: ImeGuard), nor behind the settings window; and a key
                // still down from there is no talk key until it is let go (R1168, VoiceKey).
                Voice.TalkHeld = talkKey.Talking(GameSettings.TalkHeld, Application.isFocused && !ChatBox.KeysHeld && !ImeGuard.Typing &&
                                                                        !NameScreen.Showing && !SettingsWindow.IsOpen);
                // The output device may have changed (a headset put in).
                if (speakers != null) Voice.SampleRate = speakers.DecodeRate;
                Voice.Threshold = GameSettings.VoiceThreshold;
                Voice.GainPercent = Mathf.RoundToInt(GameSettings.MicGain * 100f);
                Voice.AutoLevel = GameSettings.MicAuto;
                // The sheet's pick lasts for one match; the next one starts from the rule again.
                if (Session.Match != voiceMatch) { voiceMatch = Session.Match; VoiceBoard.Picked = null; }
                Voice.Picked = VoiceBoard.Picked;
                Voice.Testing = SettingsWindow.VoicePageOpen;
                Voice.Echo = SettingsWindow.VoiceEcho;
                Voice.AllOn = GameSettings.VoiceAll;
                Voice.Stage = SpeakingPieces.Any;
                Voice.MatesAsPieces = GameSettings.MatesAsPieces;
                Voice.EchoPiece = GameSettings.EchoPiece;
                if (speakers != null) { speakers.PieceVoice = GameSettings.PieceVoice; speakers.Reach = GameSettings.PieceReach; }
                Voice.Tick();
                Voice.Talkers(talkers);
                Words();
                long drawn = bubbles != null ? bubbles.Spent() : 0;
                if (!Covered) tally.Frame(System.Diagnostics.Stopwatch.GetTimestamp() - from + drawn);
                if (tally.Ended(SpeakingPieces.Any, out string told))
                {
                    Debug.Log(told + (Voice.Mic.Known ? $", 내 마이크 평소 {Voice.Mic.Usual:0} dB(맞춤 {(Voice.AutoLevel ? 20 * Mathf.Log10(Voice.Mic.Gain) : 0f):+0;-0;0} dB)" : ""));
                    KeepMic();
                }
            }
            else talkers.Clear();
            VoiceBoard.Running = Voice != null && GameSettings.VoiceOn;
            VoiceBoard.Self = Session.Online ? Session.Self : 0;
            VoiceBoard.Target = Voice?.Target;
            VoiceBoard.PartyUsable = Voice != null && Voice.PartyUsable;
            VoiceBoard.TeamUsable = Voice != null && Voice.TeamUsable;
            VoiceBoard.AllUsable = Voice != null && Voice.AllUsable;
            VoiceBoard.PartyOthers = Voice != null ? Voice.PartyOthers : 0;
            VoiceBoard.TeamOthers = Voice != null ? Voice.TeamOthers : 0;
            VoiceBoard.Problem = Voice != null ? Voice.Problem : "";
            VoiceBoard.SetTalking(talkers);
            if (speakers != null) speakers.Volume = GameSettings.Voice;
            if (Session.Match == 0) MatchPieces.Clear();
        }

        // A loading screen, or the way into or out of the practice yard, stands before the scene.
        static bool Covered => LoadingScreenView.Showing || SceneTransition.Busy;

        // R1193: my own talk into words, over my piece and to everyone who hears me here. The recogniser's files are beside the
        // built game (SpeechReader); it is read in when pieces first stand somewhere, two seconds on a thread of its own.
        void Words()
        {
            bool want = GameSettings.VoiceOn && GameSettings.Bubbles;
            if (bubbles != null) { bubbles.On = want; bubbles.Covered = Covered; }
            // What the first word would make in the middle of a match is made while a screen still covers it, a thing a frame.
            if (GameSettings.VoiceOn && Covered && (speakers == null || !speakers.Warm()) && want && bubbles != null) bubbles.Warm();
            if (speech != null && speechLang != Loc.Lang)
            {
                // Another language was picked: the recogniser is opened anew and listens for that one.
                speech.Close();
                speech = null;
                speechTried = speechTold = false;
            }
            if (want && !speechTried && SpeakingPieces.Any)
            {
                speechTried = true;
                speechLang = Loc.Lang;
                string folder = System.IO.Path.Combine(Application.streamingAssetsPath, "Speech");
                if (SpeechReader.Present(folder))
                {
                    speech = new SpeechToText(folder, Loc.Lang == "ko" ? "ko" : Loc.Lang == "en" ? "en" : Loc.Lang.StartsWith("zh") ? "zh" : "none");
                    speech.Start();
                }
                else Debug.Log("[ChessFight] 말풍선: 음성 인식 파일이 없어 글자 없이 점 세 개만 보임 (" + folder + ")");
            }
            if (speech == null) return;
            if (!speechTold && (speech.Ready || speech.Problem != ""))
            {
                speechTold = true;
                if (speech.Ready) Debug.Log("[ChessFight] 말풍선: 음성 인식 준비됨");
                else Debug.LogWarning("[ChessFight] 말풍선: 음성 인식을 켜지 못함 - " + speech.Problem);
            }
            speech.Tick(Time.realtimeSinceStartupAsDouble);
            while (speech.Next(out var saying))
            {
                string text = saying.Text != "" ? SpeechFilter.Cover(saying.Text) : saying.Cry == Cry.Laugh ? Loc.T("ㅋㅋㅋㅋ") : saying.Cry == Cry.Scream ? Loc.T("으아아아!") : "";
                bool shout = saying.Shout || saying.Cry == Cry.Scream;
                if (saying.Last) tally.Mine(text != "" || toldNumber == saying.Number, saying);
                // Nothing said in it (a cough, a key): nothing to end either.
                if (!want || (text == "" && toldNumber != saying.Number)) continue;
                toldNumber = saying.Number;
                if (bubbles != null) bubbles.Say(Session.Self, saying.Number, saying.Last, shout, text);
                Voice.Say(saying.Number, saying.Last, shout, text);
            }
        }

        // How much was said and heard while pieces stood together, one line in the log when they are gone. Only numbers: no
        // word and no name.
        readonly VoiceTally tally = new VoiceTally();

        sealed class VoiceTally
        {
            readonly HashSet<ulong> bubbled = new HashSet<ulong>(), pieced = new HashSet<ulong>(), real = new HashSet<ulong>();
            readonly StringBuilder unread = new StringBuilder();
            int said, read, silent, bubbles, frames;
            double pieceSeconds, lostSeconds, realSeconds;
            long ticks, longest;
            bool on;

            // One of my utterances is over. Without words: somebody not understood where a tenth of a second or more had a tone,
            // else the talk key held down in silence, or a noise.
            public void Mine(bool words, SpeechToText.Saying saying)
            {
                if (!words && saying.Tone < .1f) { silent++; return; }
                said++;
                if (words) read++;
                else if (said - read <= 8) unread.Append(unread.Length > 0 ? ", " : "").Append($"{saying.Seconds:0.0}초(소리 {saying.Tone:0.0}초)");
            }
            public void Bubble(ulong id) { bubbles++; bubbled.Add(id); }
            public void Piece(ulong id, int readings) { pieceSeconds += readings * .01; pieced.Add(id); }
            public void Lost(int readings) => lostSeconds += readings * .01;
            public void Real(ulong id, int bytes, int rate) { realSeconds += bytes / 2.0 / Mathf.Max(1, rate); real.Add(id); }
            // What all of it took of this frame, the bubbles' drawing with it.
            public void Frame(long took) { frames++; ticks += took; longest = Math.Max(longest, took); }

            // True once, when the pieces are gone and there is something to tell.
            public bool Ended(bool stage, out string told)
            {
                told = "";
                if (on == stage) return false;
                on = stage;
                bool any = said + silent + bubbles + pieced.Count + real.Count > 0;
                if (!stage && any)
                    told = $"[ChessFight] 음성 정리: 내 말 {said}번(글자로 {read}번{(unread.Length > 0 ? "; 못 읽은 것 " + unread : "")}), 말소리 없이 지나감 {silent}번, 받은 말풍선 {bubbles}번({bubbled.Count}명), " +
                           $"기물 목소리 {pieceSeconds:0.0}초({pieced.Count}명, 빠진 소리 {lostSeconds:0.0}초), 원래 목소리 {realSeconds:0.0}초({real.Count}명), " +
                           $"한 프레임에 든 시간 평균 {Ms(ticks) / Math.Max(1, frames):0.00} ms, 가장 길 때 {Ms(longest):0.0} ms";
                said = read = silent = bubbles = frames = 0;
                unread.Clear();
                ticks = longest = 0;
                pieceSeconds = lostSeconds = realSeconds = 0;
                bubbled.Clear();
                pieced.Clear();
                real.Clear();
                return told != "";
            }

            static double Ms(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        // How loud this player comes out of their microphone, for the next game's first word.
        void KeepMic()
        {
            if (Voice != null && Voice.Mic.Known && Mathf.Abs((float)Voice.Mic.Usual - GameSettings.MicUsual) > .5f) GameSettings.MicUsual = (float)Voice.Mic.Usual;
        }

        // The match sheet's two columns: my team (me, then my party, then the rest) and the other team.
        SheetData FillSheet()
        {
            sheet.Mine.Clear();
            sheet.Theirs.Clear();
            int mine = Session.Roster.TryGetValue(Session.Self, out var me) ? me.Team : 0;
            sheet.MyTeam = mine;
            var party = Session.PartyMembers;
            bool partyHasOthers = party.Length > 1;
            foreach (var p in Session.Roster.Values.OrderBy(p => p.Team != mine ? 3 : p.Id == Session.Self ? 0 : Array.IndexOf(party, p.Id) >= 0 ? 1 : 2)
                                                  .ThenBy(p => p.Slot))
            {
                var player = new SheetPlayer
                {
                    Id = p.Id, Name = Session.Name(p.Id), Me = p.Id == Session.Self, Bot = BotIdentity.IsBot(p.Id),
                    Party = p.Team == mine && partyHasOthers && Array.IndexOf(party, p.Id) >= 0, VoiceOff = Session.VoiceOff(p.Id),
                };
                (p.Team == mine ? sheet.Mine : sheet.Theirs).Add(player);
            }
            return sheet;
        }

        void FollowMatch()
        {
            if (loading) return;
            string active = SceneManager.GetActiveScene().name;
            // R870: a way into or out of the practice yard is still running - the match loads once it has finished, from
            // wherever it ended (two scene loads must not overlap). From the yard as from the lobby.
            if (PracticeYard.Moving) return;
            if (!inMatchScene && Session.Started && (active == SceneNames.Lobby || active == SceneNames.PracticeYard))
            {
                var mode = Session.MatchMode ?? GameModes.Default;
                // The lobby never offers a mode without a scene, but a room joined
                // by its number is the host's choice, so check before loading.
                if (!mode.Playable) { Session.Abort(mode.Name + " 모드는 아직 준비 중입니다."); return; }
                // R1020: the match found - from the lobby or the practice yard, once, as its loading starts
                MenuSound.Play(MenuSound.Kind.MatchFound);
                inMatchScene = true;
                matchScene = mode.Scene;
                PlaytestSpawner.NetworkDriven = true;
                // Every client reads the same Steam server clock, so obstacles line
                // up across screens without any obstacle messages.
                ObstacleClock.Use(clock.Now);
                // In the background behind the loading screen, not a frozen LoadScene.
                loading = true;
                MovementGate = null;
                if (!loader.Begin(matchScene, mode))
                {
                    loading = inMatchScene = false;
                    matchScene = "";
                    PlaytestSpawner.NetworkDriven = false;
                    ObstacleClock.Use(null); ObstacleClock.Authority = true;
                    Session.Abort(mode.Name + " 경기 씬을 불러오지 못했습니다.");
                }
            }
            // R1048: or back to the room's screen after the match, still in the room a player made (SteamSession.Again.cs).
            else if (inMatchScene && (Session.Match == 0 || Session.BackInRoom))
            {
                inMatchScene = false;
                matchScene = "";
                PlaytestSpawner.NetworkDriven = false;
                ObstacleClock.Use(null); ObstacleClock.Authority = true;
                loader.Cancel();
                Load(SceneNames.Lobby);
            }
        }

        void Load(string scene)
        {
            loading = true;
            MovementGate = null;
            SceneManager.LoadScene(scene);
        }

        // Shared by the lobby and the match HUD.
        public static string MatchRoster(SteamSession session) =>
            string.Join("\n", session.Roster.Values.OrderBy(p => p.Team).ThenBy(p => p.Slot)
                .Select(p => $"{(p.Team == 0 ? "청팀" : "주황팀")}  {session.Name(p.Id)}{(p.Id == session.Self ? " (나)" : "")}{(p.Id == session.Manager ? " · 방장" : "")}{(session.TellsHost && p.Id == session.Host ? " · 물리 담당" : "")}"));

        // R1013: the play-log share, every frame while Steam is up in a test build. Pieces wait behind a loading screen
        // (sessions are set up then, R683) and go small in a match room or the practice yard, where the game's own streams
        // share the connection (Core PlayLogPace). An error stops it for 30 seconds: a share that failed every frame would
        // fill the very log it sends.
        void UpdatePlayLogs()
        {
            if (!TestRules || !TestSwitch.Logs || Session == null || !Session.Online || Time.realtimeSinceStartup < playLogsResume) return;
            try
            {
                if (PlayLogs == null) PlayLogs = new SteamPlayLogs(Session, !Application.isEditor);
                PlayLogs.Collecting = GameSettings.Bool(SettingsWindow.PlayLogSwitch, false);
                PlayLogs.Mode = loading || loader == null || loader.Blocking ? PlayLogPace.Mode.Paused
                              : Session.Match != 0 || Session.Yard != 0 ? PlayLogPace.Mode.Busy
                              : PlayLogPace.Mode.Idle;
                PlayLogs.Tick();
            }
            catch (Exception e)
            {
                playLogsResume = Time.realtimeSinceStartup + 30f;
                Debug.LogException(e);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) CourtSignals.ReadPeer = null;
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PlayerProfile.Changed -= OnNameChanged;
            loader?.Cancel();
            ObstacleClock.Use(null); ObstacleClock.Authority = true;
            PlaytestSpawner.NetworkDriven = false;
            Controls?.Disable();
            // The voice stops recording while Steam is still up.
            KeepMic();
            Voice?.Dispose();
            Voice = null;
            speech?.Dispose();
            speech = null;
            VoiceBoard.Running = false;
            SettingsWindow.VoiceLevel = null;
            SettingsWindow.VoiceProblem = null;
            GameMenu.OnlineCost = null;
            GameMenu.OnlineHead = null;
            PawnRushResultFlow.Rematch = null;
            PawnRushResultFlow.AskRematch = null;
            // The leaderboards' Steam calls go while Steam is still up.
            leaderboards?.Dispose();
            leaderboards = null;
            // R862: stops listening for friend messages while Steam is still up.
            FriendChat?.Dispose();
            FriendChat = null;
            // R1013: the play logs' streams and Steam callback, while Steam is still up.
            PlayLogs?.Dispose();
            PlayLogs = null;
            SettingsWindow.PlayLogs = null;
            // Motion must go before the session: it unregisters from SessionChanged.
            Motion?.Dispose();
            Session?.Dispose();
            Instance = null;
        }

        // Steam's server clock is identical on every client but ticks in whole
        // seconds. The fraction comes from the local clock, re-anchored at each
        // tick, which keeps clients within about a frame of each other.
        // A first cut: its real skew between machines is for the network review.
        sealed class SharedClock
        {
            uint lastSecond;
            double anchoredAt;

            public double Now()
            {
                uint second = SteamUtils.GetServerRealTime();
                double local = Time.realtimeSinceStartupAsDouble;
                if (second != lastSecond) { lastSecond = second; anchoredAt = local; }
                return second + Math.Min(.999, local - anchoredAt);
            }
        }
    }
}
