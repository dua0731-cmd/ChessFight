using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.RagdollLab
{
    [DefaultExecutionOrder(-90)]
    public sealed partial class SwordFightGame : MonoBehaviour
    {
        public RagdollPawn pawnPrefab;
        public RagdollTuning tuning;
        public int targetScore = 20;
        public float roundSeconds = 240, respawnDelay = 3;
        /// <summary>승규 님's sandbox (seoungtest, 10-30): none of the game's rules, for the skills' balance. No score, no
        /// clock, no end; a fighter who falls off is back on its spot at once. N adds an enemy dummy (Shift: a teammate),
        /// M takes the last dummy away, Esc's leave starts the scene again.</summary>
        public bool sandbox;
        public bool Networked { get; set; }
        public bool Authority { get; set; } = true;
        public bool Automated { get; set; }
        public ulong LocalId { get; set; } = 1;
        public Action LeaveMatch;
        // R1109: leaving once the result is seen, fixed as such - for the result scene (SwordFightMatch.ResultStage.cs),
        // which calls it after this scene is gone. Set by the online link with LeaveMatch.
        public Action LeaveAfterResult;
        // R1048: leaving after the result goes back to the room a player made (its screen), not to the lobby - the end card
        // says so. Set by the online link.
        public bool BackToRoom { get; set; }
        public readonly Dictionary<ulong, SwordFightPawn> Fighters = new Dictionary<ulong, SwordFightPawn>();
        public SwordFightRules Rules { get; private set; }
        public LabCamera CameraRig { get; private set; }
        public int White => Match != null ? Match.White : Authority ? Rules.White : remoteWhite;
        public int Black => Match != null ? Match.Black : Authority ? Rules.Black : remoteBlack;
        public float Remaining => Match != null ? Match.Remaining : Authority ? Mathf.Max(0, roundSeconds - (float)Rules.Elapsed) : remoteRemaining;
        public bool Finished => Match != null ? Match.Finished : Authority ? Rules.Finished : remoteFinished;
        /// <summary>R149: the prototype match (spec v1.0) runs this scene: the match scene from the lobby, or played alone
        /// in the editor. Null in the skill test scene (its bed) and the automated sword checks.</summary>
        public SwordFightMatch Match { get; private set; }
        /// <summary>R149: the countdown and the result hold every fighter still (SwordFightPawn.SetInput, the skills).</summary>
        public static bool InputLocked;
        /// <summary>R149: a player asks for a piece (online: LabNetLink hands a client's ask to this on the host).</summary>
        public Func<ulong, PieceKind, bool> PieceRequest;
        /// <summary>This PC's keys go to its fighter: no menu, no chat, the window in front with the mouse taken.</summary>
        public bool KeysFree => !MenuOpen && !Finished && !ChatBox.KeysHeld && Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
        public SwordFightPawn Local => Fighters.TryGetValue(LocalId, out var f) ? f : null;
        public bool MenuOpen { get; private set; }
        public bool ClassicControls { get; private set; }
        public int Revision { get; private set; }
        /// <summary>The skill test's online panel is open (LabNetLink, R121): the mouse is free for its buttons.</summary>
        public bool UiWantsCursor { get; set; }
        /// <summary>2026-12-29: F6 alone is the skill test bed's (the fixed version and 개편판); the sword's controls are Shift+F6.</summary>
        public bool PlainF6Taken { get; set; }
        bool cursorWanted;
        Material white, black;
        SwordFightHud hud;
        int remoteWhite, remoteBlack;
        float remoteRemaining;
        bool remoteFinished;
        Vector3 savedGravity;
        CursorLockMode savedLock;
        bool savedCursor;
        bool waitForAttackRelease;
        bool menuOnline;
        // JY-sword-rework (lanes-spec-r2 "bot"): the dummies' brains (SwordReworkBot.cs), made only once a new version's Bots
        // switch has them fight offline (StepBots); null in Classic and online. botsOn: they fought last step.
        Dictionary<ulong, SwordReworkBot> bots;
        bool botsOn;

        void Awake()
        {
            Rules = new SwordFightRules(targetScore, roundSeconds, respawnDelay);
            savedGravity = Physics.gravity;
            if (tuning != null) Physics.gravity = Vector3.down * 9.81f * tuning.values.gravityScale;
            savedLock = Cursor.lockState; savedCursor = Cursor.visible;
            // JY 11-12 ("팀 구분은 체스처럼 흑/백으로"): white is the pawn's own material, black the black set's pawn
            // (Resources/PieceModels/Black/Pawn: charcoal body, ivory eyes); a navy tint only if that is missing.
            white = new Material(pawnPrefab.skin.sharedMaterial);
            var blackSet = Resources.Load<Material>("PieceModels/Black/Pawn");
            black = blackSet != null ? new Material(blackSet) : new Material(white) { color = new Color(.15f, .18f, .24f) };
            CameraRig = FindFirstObjectByType<LabCamera>();
            Automated = TestSwitch.Allowed(Debug.isDebugBuild) && Array.IndexOf(Environment.GetCommandLineArgs(), "-swordFightTest") >= 0;
            if (Automated) Application.runInBackground = true;
            InputLocked = false;
            // R149: the match scene plays the prototype match (the skill test scene has its bed instead).
            if (!Automated && FindFirstObjectByType<SwordFightSkillBed>() == null)
            {
                Match = gameObject.AddComponent<SwordFightMatch>();
                ClassicControls = true;   // spec §6: the click cut only (the drag stays in the code, switched off)
            }
            // R1026 (2026-12-08, the user: "스킬테스트 씬에 소드파이트 아레나 씬에도 궁극기나 베기 이런것들 넣어줘"): the skill
            // test scenes start on the match's click cut too, so the locked rules' charged cut is there to try (F6 still
            // switches to the drag sword there).
            else if (!Automated) ClassicControls = true;
        }
        void Start()
        {
            hud = gameObject.AddComponent<SwordFightHud>();
            if (Match != null) hud.SetVisible(false);   // the match draws its own HUD
            hud.Resume += () => SetMenu(false);
            hud.Leave += Exit;
            hud.SwitchControls += ToggleControls;
            // R148: Esc is the shared in-game menu (back, settings, leave with a confirmation).
            menuOnline = Networked || LeaveMatch != null;
            GameMenu.Use(gameObject, Exit, menuOnline);
            if (!Networked && !Automated) SpawnOffline();
            RefreshCursor();
            if (Automated) gameObject.AddComponent<SwordFightAutoTest>();
        }

        /// <summary>The offline line-up: me and three dummies (also what an online skill test goes back to, R121).</summary>
        public void SpawnOffline()
        {
            if (sandbox) { SpawnSandbox(); return; }
            Add(1, 0, 0, false, "나 · 폰");
            Add(2, 0, 1, true, "아군 더미");
            Add(3, 1, 0, true, "적군 더미 1");
            Add(4, 1, 1, true, "적군 더미 2");
        }

        /// <summary>Every fighter gone (an online skill test starting or ending, R121).</summary>
        public void ClearFighters()
        {
            foreach (var id in new List<ulong>(Fighters.Keys)) Remove(id);
        }

        /// <summary>A fresh round: no score, the clock from the start, nobody waiting to come back.</summary>
        public void ResetRound()
        {
            Rules = new SwordFightRules(targetScore, roundSeconds, respawnDelay);
            remoteWhite = remoteBlack = 0;
            remoteRemaining = roundSeconds;
            remoteFinished = false;
            Revision++;
            Match?.Restart();
        }

        /// <summary>This PC became the host mid-round (R121): the round goes on from the score and the clock the old host
        /// last sent, and whoever was out comes back when they would have.</summary>
        public void TakeOverRound()
        {
            Rules = new SwordFightRules(targetScore, roundSeconds, respawnDelay);
            Rules.Restore(remoteWhite, remoteBlack, roundSeconds - remoteRemaining);
            foreach (var f in Fighters.Values) if (f != null && !f.Alive) Rules.Wait(f.Id, f.RespawnSeconds);
            Revision++;
            Match?.TakeOver();
        }

        public static Vector3 SpawnPoint(int team, int slot) => new Vector3((slot % 3 - 1) * 1.8f, 0, (team == 0 ? -1 : 1) * (3.3f + slot / 3 * 1.4f));
        public static Vector3 Facing(int team) => team == 0 ? Vector3.forward : Vector3.back;
        public SwordFightPawn Add(ulong id, int team, int slot, bool bot, string displayName)
        {
            if (Fighters.TryGetValue(id, out var old))
            {
                old.Pawn.DisplayName = displayName;
                return old;
            }
            if (!Networked && !bot && id == LocalId && PlayerProfile.HasName)
                displayName = PlayerProfile.Name;
            Vector3 at = Match != null ? Match.StartPoint(team, slot) : SpawnPoint(team, slot);
            var pawn = Instantiate(pawnPrefab, at + Vector3.up * .02f, Quaternion.LookRotation(Facing(team)));
            pawn.name = displayName; pawn.DisplayName = displayName; pawn.tuning = tuning; pawn.Team = team;
            pawn.skin.sharedMaterial = team == 0 ? white : black;
            foreach (var rb in pawn.bodies) { rb.solverIterations = 24; rb.solverVelocityIterations = 6; }
            var fighter = pawn.gameObject.AddComponent<SwordFightPawn>();
            fighter.Initialize(id, slot, bot); fighter.Respawn(at, Facing(team), Authority);
            Fighters.Add(id, fighter);
            Match?.Joined(fighter);
            pawn.IsSelf = id == LocalId;
            if (!bot) CourtAppearance.Bind(pawn, pawn.IsSelf, id);
            if (Match == null && !Automated) MatchNameplate.Attach(pawn, fighter);
            if (!bot && !Automated) SpeakingPiece.Attach(pawn, id, fighter);
            if (id == LocalId && CameraRig != null) CameraRig.soloTarget = pawn;
            return fighter;
        }
        public void Remove(ulong id)
        {
            if (!Fighters.TryGetValue(id, out var f)) return;
            Destroy(f.gameObject); Fighters.Remove(id); Rules.Remove(id); Match?.Left(id);
            bots?.Remove(id);   // JY-sword-rework: its brain goes with it (never made in Classic)
        }

        void Update()
        {
            if (Automated) return;
            // The match sheet (VoiceHud, R131) frees the mouse like the HUD's own panels.
            bool wants = UiWantsCursor || GameSettings.PointerTaken;
            if (wants != cursorWanted)
            {
                cursorWanted = wants;
                waitForAttackRelease = true;
                RefreshCursor();
            }
            // R148: the shared in-game menu owns Esc (it leaves the chat's and the match sheet's Esc alone).
            if (GameMenu.IsOpen != MenuOpen) SetMenu(GameMenu.IsOpen);
            bool online = Networked || LeaveMatch != null;
            if (online != menuOnline) { menuOnline = online; GameMenu.Use(gameObject, Exit, online); }
            if (Match == null && !Finished && !ChatBox.KeysHeld && Input.GetKeyDown(KeyCode.F6)
                && (!PlainF6Taken || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))) ToggleControls();
            if (sandbox && !Networked) SandboxKeys();
            if (!Networked && !Finished && Local != null) Local.SetInput(ReadLocalInput());
            if (Finished) RefreshCursor();
        }
        public PawnInput ReadLocalInput()
        {
            if (MenuOpen || Finished || ChatBox.KeysHeld || !Application.isFocused || Cursor.lockState != CursorLockMode.Locked)
            { waitForAttackRelease = true; return new PawnInput { ability2 = ClassicControls }; }
            if (!GameSettings.Held(GameKey.Shove) && !GameSettings.Held(GameKey.Grab)) waitForAttackRelease = false;
            float x = GameSettings.Move.x;
            float y = GameSettings.Move.y;
            Vector3 move = CameraRig.FlatRight * x + CameraRig.FlatForward * y;
            // R1114 (user 12-18: "좌클릭을 꾹 누르면 베기가 나오는데 우클릭 꾹 누르기로 바꿔주고"): the charged cut is the right
            // click held (GameKey.Grab, the settings' key), carried in grab; the left click only cuts. The right click's press
            // still calls a skill's aim off (the match reads it as the cancel), and SwordFightPawn waits for a right click
            // held through an aim or a skill to be let go before it charges.
            return new PawnInput { move = Vector3.ClampMagnitude(move, 1), aim = CameraRig.AimForward,
                jump = GameSettings.Pressed(GameKey.Jump), sprint = GameSettings.Sprint, ability2 = ClassicControls,
                shove = !waitForAttackRelease && GameSettings.Pressed(GameKey.Shove), shoveHeld = !waitForAttackRelease && GameSettings.Held(GameKey.Shove),
                grab = !waitForAttackRelease && GameSettings.Held(GameKey.Grab) };
        }
        public void ToggleControls()
        {
            if (Finished) return;
            ClassicControls = !ClassicControls; waitForAttackRelease = true;
            ResetSwordLook();
            if (Authority) Local?.SetControlStyle(ClassicControls);
        }
        void FixedUpdate()
        {
            if (!Authority || Automated) return;
            // The prototype match steps its own round. JY-sword-rework: played alone in a new version its dummies fight
            // (StepBots: nothing in Classic or online).
            if (Match != null) { StepBots(Time.fixedDeltaTime); return; }
            StepRound(Time.fixedDeltaTime);
        }

        /// <summary>JY-sword-rework (lanes-spec-r2 "bot"): the match scene played alone (not <see cref="Networked"/>) in a new
        /// version with its Bots switch: each dummy's brain (<see cref="SwordReworkBot"/>) steps here, before the skills
        /// (-75) and the swords (-60), through the door a remote player's input takes on the host (SetInput and the skills'
        /// keys, as LabNetLink.SwordFixedUpdate). The switch going off (the F5 panel, F6 back to Classic) hands every dummy a
        /// still input once (standing as in Classic), and the brains rest. In Classic and online this returns at its second
        /// line.</summary>
        void StepBots(float dt)
        {
            bool on = !Networked && SwordReworkNow.Has(SwordFeature.Bots);
            if (!on && !botsOn) return;
            botsOn = on;
            if (bots == null) bots = new Dictionary<ulong, SwordReworkBot>();
            foreach (var f in Fighters.Values)
            {
                if (f == null || !f.Bot || f.Scripted) continue;
                if (!bots.TryGetValue(f.Id, out var brain) || brain.Me != f) bots[f.Id] = brain = new SwordReworkBot(f);
                if (on) brain.Step(this, dt);
                else brain.Rest();
            }
        }
        public void StepRound(float dt)
        {
            if (sandbox) { StepSandbox(); return; }
            Rules.Advance(dt);
            foreach (var f in Fighters.Values)
            {
                if (Finished) { f.StopCombat(); continue; }
                // 2026-12-29 (개편판): a bishop under the board on purpose (그림자 비숍) has not fallen, as in SwordFightMatch.
                bool under = f.Skills != null && f.Skills.Submerged;
                if (f.Alive && ((f.Pawn.Hips.position.y < -3 && !under) || !f.Pawn.IsFinite()))
                {
                    if (Rules.RingOut(f.Id, f.Pawn.Team)) { f.Eliminate(); Revision++; }
                }
                if (!f.Alive)
                {
                    f.RespawnSeconds = (float)Rules.RespawnRemaining(f.Id);
                    if (Rules.TryRespawn(f.Id)) { f.Respawn(SpawnPoint(f.Pawn.Team, f.Slot), Facing(f.Pawn.Team), true); Revision++; }
                }
                // Test dummies are physical pawns, not pursuing or attacking AI.
                // Neutral input still permits normal hits, knockdowns and respawns.
                if (f.Bot && f.Alive && !f.Scripted) f.SetInput(default);
            }
        }
        static readonly PieceKind[] SandboxPieces =
            { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight, PieceKind.Pawn };

        /// <summary>The sandbox line-up (10-30, 승규 님): six a side, one of each piece; I am white's king.</summary>
        void SpawnSandbox()
        {
            ulong id = 1;
            for (int team = 0; team < 2; team++)
                for (int slot = 0; slot < SandboxPieces.Length; slot++)
                {
                    var kind = SandboxPieces[slot];
                    bool me = team == 0 && slot == 0;
                    string name = me ? "나 · " + ChessPieces.Name(kind) : (team == 0 ? "백 " : "흑 ") + ChessPieces.Name(kind);
                    var f = Add(id++, team, slot, !me, name);
                    f.Pawn.SetPiece(kind);
                }
        }

        void StepSandbox()
        {
            foreach (var f in Fighters.Values)
            {
                if (!f.Alive || f.Pawn.Hips.position.y < -3 || !f.Pawn.IsFinite())
                {
                    f.Respawn(SpawnPoint(f.Pawn.Team, f.Slot), Facing(f.Pawn.Team), true);
                    Revision++;
                }
                if (f.Bot && f.Alive && !f.Scripted) f.SetInput(default);
            }
        }

        void SandboxKeys()
        {
            if (ChatBox.KeysHeld || !Application.isFocused) return;
            if (Input.GetKeyDown(KeyCode.N))
            {
                bool ally = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                int team = ally ? 0 : 1, slot = 0;
                foreach (var f in Fighters.Values) if (f.Pawn.Team == team) slot = Mathf.Max(slot, f.Slot + 1);
                ulong id = 1;
                foreach (var key in Fighters.Keys) if (key >= id) id = key + 1;
                Add(id, team, slot, true, (ally ? "아군 더미 " : "적군 더미 ") + id);
            }
            if (Input.GetKeyDown(KeyCode.M))
            {
                ulong last = 0;
                foreach (var f in Fighters.Values) if (f.Bot && f.Id > last) last = f.Id;
                if (last != 0) Remove(last);
            }
        }

        public void ApplyScore(int w, int b, float remaining, bool finished)
        { remoteWhite = w; remoteBlack = b; remoteRemaining = remaining; remoteFinished = finished; }

        public void SetMenu(bool open)
        { MenuOpen = open; waitForAttackRelease = true; if (open) ResetSwordLook(); RefreshCursor(); }
        void RefreshCursor()
        {
            bool free = MenuOpen || Finished || Automated || UiWantsCursor || GameSettings.PointerTaken;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = free && !PadFocus.Active;
        }
        public void Exit()
        {
            if (LeaveMatch != null) LeaveMatch();
            else if (sandbox) SceneManager.LoadScene(gameObject.scene.name);
            else SceneManager.LoadScene("Lobby");
        }
        void LateUpdate()
        {
            if (!Automated)
                StepSwordLook(!ClassicControls && Local != null && Local.Alive && Local.Pawn.State == PawnState.Active &&
                    !MenuOpen && !Finished && !waitForAttackRelease && Application.isFocused &&
                    Cursor.lockState == CursorLockMode.Locked && GameSettings.Held(GameKey.Shove),
                    new Vector2(GameSettings.LookX, -GameSettings.LookY), Time.unscaledDeltaTime);
            if (hud == null || Rules == null) return;
            var local = Local;
            // During the respawn wait, watch an alive teammate instead of staring under the floor.
            if (local != null && CameraRig != null)
            {
                var focus = local;
                if (!local.Alive)
                    foreach (var candidate in Fighters.Values)
                    {
                        if (!candidate.Alive) continue;
                        focus = candidate;
                        if (candidate.Pawn.Team == local.Pawn.Team) break;
                    }
                CameraRig.soloTarget = focus.Pawn;
            }
            if (Match != null) return;   // R149: the match draws its own HUD
            string status = local == null ? "입장 중" : !local.Alive ? $"{local.RespawnSeconds:0.0}초 뒤 부활"
                : local.Protection > 0 ? "부활 보호 (발도 / 공격 시 해제)" : local.Pawn.State != PawnState.Active ? "넘어짐 · 일어나는 중"
                : ClassicControls ? "좌클릭 → 기물마다 4연속 베기 (누를 때마다 방향이 바뀜)" : local.Drawn ? "넓고 빠르게 휘두르면 넘어뜨립니다 · 무게감 있는 드래그" : "좌클릭을 누르고 드래그 → 물리 칼 휘두르기";
            // The HUD's own menu now shows only at the end (Esc opens GameMenu instead).
            hud.Draw(White, Black, Remaining, targetScore, local == null ? -1 : local.Pawn.Team, status, false, Finished, ClassicControls);
        }
        void OnDestroy()
        {
            ResetSwordLook();
            InputLocked = false;
            Physics.gravity = savedGravity; Cursor.lockState = savedLock; Cursor.visible = savedCursor;
            if (white != null) Destroy(white); if (black != null) Destroy(black);
        }
    }
}
