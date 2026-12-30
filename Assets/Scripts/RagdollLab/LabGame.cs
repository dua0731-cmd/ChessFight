using System;
using System.Collections.Generic;
using System.IO;
using ChessFight.Gameplay;
using UnityEngine;
using XInputPad = ChessFight.Game.XInputPad;

namespace ChessFight.RagdollLab
{
    public enum LabDevice { KeyboardMouse, KeyboardArrows, Pad1, Pad2, Pad3, Pad4 }

    /// <summary>
    /// Local two-player ragdoll test rig: spawns pawns, routes input, and owns the lab hotkeys
    /// (R respawn, T slow motion, F free camera, F2 split screen, Tab tuning panel). No networking
    /// by design. Each player has their own third-person camera; P2's appears on the right half of
    /// the screen the moment P2 touches their controls.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class LabGame : MonoBehaviour
    {
        [Serializable]
        public class Slot
        {
            public string name = "P1";
            public LabDevice device = LabDevice.KeyboardMouse;
            public Vector3 spawn;
            public Material material;
            [NonSerialized] public RagdollPawn pawn;
        }

        public RagdollPawn pawnPrefab;
        public RagdollTuning tuning;
        public LabCamera labCamera;
        public LabParamSlots slots;
        public SpinningBar bar;
        public Slot[] players = { new Slot(), new Slot { name = "P2", device = LabDevice.Pad1 } };
        public Material dummyMaterial;
        [Tooltip("120 Hz: the leg chain needs it (or ~40 solver iterations at 60 Hz) to carry the body weight.")]
        public int physicsRate = 120;
        public int solverIterations = 24;
        public float slowMotionScale = 0.3f;

        public readonly List<RagdollPawn> dummies = new List<RagdollPawn>();
        public bool PanelOpen { get; set; }
        public bool SlowMotion { get; private set; }
        public bool AutoTest { get; private set; }

        /// <summary>A networked match owns the pawns and the input routing; local play stands down.</summary>
        public bool NetworkControlled { get; set; }

        /// <summary>In a networked match: this PC runs the physics (the host); false = it draws the host's puppets.</summary>
        public bool NetworkHost { get; set; }

        /// <summary>In a networked match: this PC's own pawn (the network link sets it).</summary>
        public RagdollPawn NetworkLocal { get; set; }

        /// <summary>The pawn the person at this PC plays: P1 offline, the network's own pawn online. The skill test beds'
        /// panels and the effects' "mine / my side / theirs" colours follow it.</summary>
        public RagdollPawn LocalPawn => NetworkControlled ? NetworkLocal : players.Length > 0 ? players[0].pawn : null;

        /// <summary>The piece skill key (a skill test bed sets it; none elsewhere). It goes into P1's input as
        /// <see cref="PawnInput.skill"/>, so online it reaches the host like a jump (R111).</summary>
        public KeyCode SkillKey { get; set; } = KeyCode.None;

        /// <summary>Online, the piece the person here asked for (the host switches the pawn): the piece and a number
        /// that changes with every ask, so the ask is repeated in every input packet and a lost one does not matter.</summary>
        public ChessFight.Network.PieceKind NetPieceAsk { get; private set; }
        public byte NetPieceSeq { get; private set; }

        public void AskPiece(ChessFight.Network.PieceKind kind)
        {
            NetPieceAsk = kind;
            NetPieceSeq = (byte)(NetPieceSeq == 255 ? 1 : NetPieceSeq + 1);
        }

        /// <summary>Online, the Pawn Rush king's picks from his list (R146): the link sends them to the host a few times over,
        /// with a number that changes with every call.</summary>
        public RagdollPawn NetKingCallA { get; private set; }
        public RagdollPawn NetKingCallB { get; private set; }
        public byte NetKingCallSeq { get; private set; }

        public void AskKingCall(RagdollPawn a, RagdollPawn b)
        {
            NetKingCallA = a;
            NetKingCallB = b;
            NetKingCallSeq = (byte)(NetKingCallSeq == 255 ? 1 : NetKingCallSeq + 1);
        }

        /// <summary>Online, the emote slot the person here asked for and a number that changes with every ask (like the piece
        /// ask), so a lost input packet does not lose the emote. Ctrl+1 .. asks for it (R967, EmoteKeys).</summary>
        public byte NetEmoteAsk { get; private set; }
        public byte NetEmoteSeq { get; private set; }

        public void AskEmote(int slot)
        {
            NetEmoteAsk = (byte)slot;
            NetEmoteSeq = (byte)(NetEmoteSeq == 255 ? 1 : NetEmoteSeq + 1);
        }

        /// <summary>Development only (the loopback test link's commands): presses added to P1's next input, and a move and
        /// a right-click held until a time.</summary>
        public PawnInput DevPress;
        public Vector3 DevMove;
        public float DevMoveUntil, DevGrabUntil;

        /// <summary>Set while the player types in a network field so the keys do not also drive a pawn.</summary>
        public bool SuppressInput { get; set; }
        /// <summary>F does not work bells, levers or hooks: the Pawn Rush skill test bed has the skills on F.</summary>
        public bool InteractKeyOff { get; set; }
        /// <summary>The third ability key (PawnInput.ability3; JY-skill-lab): the Pawn Rush skill test bed sets R while
        /// the piece played has a skill in its third slot (the queen's), and R then does not put everyone back.</summary>
        public KeyCode Ability3Key { get; set; }
        /// <summary>The Pawn Rush support key (G; None in every other scene): held, it goes into P1's input (supportHeld).</summary>
        public KeyCode SupportKey { get; set; }

        /// <summary>R997 (the user 12-03: "그 폰 러쉬 스킬 테스트를 조작감을 실제 인게임에 맞쳐"): P1's keyboard and mouse are read
        /// the way the Pawn Rush match reads them (SteamPawnRushLink.ReadLocalInput, PlaytestSpawner): the settings' key
        /// bindings and sprint mode (GameSettings), the skill on the use key's press, no rope reel on the wheel (it zooms
        /// the camera there), and the clicks blocked while a panel has the mouse (GameSettings.PointerTaken) instead of
        /// the first click being swallowed. The Pawn Rush skill test bed sets it, with labCamera's match camera.</summary>
        public bool MatchControls { get; set; }

        ChessFight.Game.IMoveInputSource matchKeys;
        bool matchUseWasDown, wrotePointer;

        /// <summary>Another on-screen panel needs the mouse; keep the cursor free so its buttons work.</summary>
        public bool UiWantsCursor { get; set; }
        /// <summary>A skill's list is open and is clicked (R146, the Pawn Rush king's call): the cursor stays free. Its own flag:
        /// the network panel sets <see cref="UiWantsCursor"/> every frame.</summary>
        public bool SkillListOpen { get; set; }
        /// <summary>The test screen's panels hidden, the game alone (R146, for recording the network test: launched with
        /// -labCleanView, or the development command "panels off").</summary>
        // (R1226: not in the Steam submission. The switch alone: Unity may not be asked for the build's kind in a static field.)
        public static bool CleanView = ChessFight.Network.TestSwitch.Allowed(false) && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-labCleanView") >= 0;

        /// <summary>
        /// The skill network test (R112, branch skill-network-test): the skill test scenes are only for trying the skills
        /// online, so the lab's own tools stand down. No tuning panel (Tab, F1, a pad's Start) and its slot keys, no slow
        /// motion (T), no free camera (F4), no split screen (F2) and no second local player, no [7] test bed (F9). The
        /// skill test beds set it in Awake (before Start); SkillNetTest draws the numbers instead.
        /// </summary>
        public bool NetTestMode { get; set; }

        /// <summary>Each local player has their own half of the screen and their own camera.</summary>
        public bool SplitScreen { get; private set; }
        public string Status { get; set; } = "";
        public string ParamsPath => Path.Combine(Application.persistentDataPath, "RagdollLabParams.json");

        readonly Dictionary<RagdollPawn, (Vector3 position, Vector3 forward)> spawnOf =
            new Dictionary<RagdollPawn, (Vector3, Vector3)>();
        Vector3 savedGravity;
        float savedFixedDelta;
        bool swallowMouse;
        LabCamera[] cameras = Array.Empty<LabCamera>();
        bool splitChosen;   // F2 was used, so stop switching split screen on by itself

        void Awake()
        {
            savedGravity = Physics.gravity;
            savedFixedDelta = Time.fixedDeltaTime;
            AutoTest = LabAutoTest.Requested;
            // Two people testing on one PC shouldn't freeze the build when the window loses focus.
            Application.runInBackground = true;
        }

        void OnDestroy()
        {
            Physics.gravity = savedGravity;
            Time.fixedDeltaTime = savedFixedDelta;
            Time.timeScale = 1f;
            if (wrotePointer) ChessFight.Game.GameSettings.PointerTaken = false;
            // The lab locks the mouse for look controls; the lobby HUD needs it back.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Start()
        {
            ApplyTime();
            ApplyGravity();
            // The shared physics mechanics test bed, south-east of the arena. Built from code, so the
            // scene does not need rebuilding; the automated checks use it too. Not in the skill network test (R112).
            if (!NetTestMode && GetComponent<PhysicsMechanicsBed>() == null) gameObject.AddComponent<PhysicsMechanicsBed>().game = this;
            PawnHookView.LocalAim = LocalAim;
            if (AutoTest) return;
            SetUpCameras();
            if (GetComponent<StaminaHud>() == null) gameObject.AddComponent<StaminaHud>().game = this;
            SpawnLocalPlayers();
        }

        /// <summary>
        /// One camera per player slot. The scene's camera is P1's; the others are copies of it made
        /// here, without an AudioListener (Unity wants exactly one).
        /// </summary>
        void SetUpCameras()
        {
            cameras = new LabCamera[players.Length];
            if (labCamera == null) return;
            labCamera.game = this;
            labCamera.playerIndex = 0;
            cameras[0] = labCamera;
            var source = labCamera.Cam;
            for (int i = 1; i < players.Length; i++)
            {
                var go = new GameObject(players[i].name + " Camera");
                var cam = go.AddComponent<Camera>();
                if (source != null)
                {
                    cam.CopyFrom(source);
                    cam.depth = source.depth + i;
                }
                var follow = go.AddComponent<LabCamera>();
                follow.game = this;
                follow.playerIndex = i;
                follow.mouseSensitivity = labCamera.mouseSensitivity;
                cam.enabled = false;
                cameras[i] = follow;
            }
            ApplyViewports();
        }

        /// <summary>The camera a slot looks through: its own when the screen is split, P1's otherwise.</summary>
        /// <summary>The camera aim of the local player who controls this pawn; zero for anyone else's pawn
        /// (the hook's aim arc is only drawn for your own).</summary>
        public Vector3 LocalAim(RagdollPawn pawn)
        {
            if (pawn == null || labCamera == null) return Vector3.zero;
            // The camera's own pawn (online, and the recordings) is the local one.
            if (labCamera.soloTarget != null) return labCamera.soloTarget == pawn ? labCamera.AimForward : Vector3.zero;
            for (int i = 0; i < players.Length; i++)
                if (players[i].pawn == pawn) return CameraFor(i).AimForward;
            return Vector3.zero;
        }

        public LabCamera CameraFor(int slotIndex) =>
            SplitScreen && slotIndex >= 0 && slotIndex < cameras.Length && cameras[slotIndex] != null
                ? cameras[slotIndex] : labCamera;

        public void SetSplitScreen(bool on)
        {
            splitChosen = true;
            SplitScreen = on;
            ApplyViewports();
        }

        void ApplyViewports()
        {
            // Online there is one player per PC; the extra local cameras stand down.
            bool split = SplitScreen && !NetworkControlled && cameras.Length > 1;
            int views = split ? cameras.Length : 1;
            for (int i = 0; i < cameras.Length; i++)
            {
                var c = cameras[i] != null ? cameras[i].Cam : null;
                if (c == null) continue;
                bool on = i == 0 || split;
                if (i > 0) c.enabled = on;
                if (on) c.rect = new Rect((float)i / views, 0f, 1f / views, 1f);
            }
        }

        /// <summary>Pawns to draw a stamina gauge for, and the camera each one is seen through.</summary>
        public IEnumerable<(RagdollPawn pawn, LabCamera camera)> HudTargets()
        {
            if (labCamera == null) yield break;
            if (NetworkControlled)
            {
                if (labCamera.soloTarget != null) yield return (labCamera.soloTarget, labCamera);
                yield break;
            }
            for (int i = 0; i < players.Length; i++)
                if (players[i].pawn != null) yield return (players[i].pawn, CameraFor(i));
        }

        public void SpawnLocalPlayers()
        {
            if (players.Length > 1 && PadIndex(players[1].device) >= 0 && !XInputPad.Get(PadIndex(players[1].device)).connected)
                players[1].device = LabDevice.KeyboardArrows;
            for (int i = 0; i < players.Length; i++)
            {
                var slot = players[i];
                if (slot.pawn != null) continue;
                // One person per PC in the skill network test (R112): no second local player (P2's slot stays for its
                // team colour, which the network's other team wears).
                if (NetTestMode && i > 0) continue;
                slot.pawn = Spawn(slot.spawn, Vector3.forward, slot.material, slot.name);
                // P1 white, P2 black, so the lab has two sides to try team rules with (M10). Dummies have none.
                slot.pawn.Team = i % 2 == 0 ? Teams.White : Teams.Black;
            }
            if (dummies.Count == 0) AddDummy();
        }

        /// <summary>Clear the arena before a networked match takes over (and after it ends).</summary>
        public void DespawnAll()
        {
            foreach (var pawn in RagdollPawn.All.ToArray())
            {
                spawnOf.Remove(pawn);
                Destroy(pawn.gameObject);
            }
            dummies.Clear();
            foreach (var slot in players) slot.pawn = null;
        }

        public Material TeamMaterial(int team) =>
            team == 0 ? players[0].material : players.Length > 1 ? players[1].material : players[0].material;

        /// <summary>Input for one local player slot, so a network link can read it without duplicating key maps.</summary>
        public PawnInput ReadPlayerInput(int index) =>
            index >= 0 && index < players.Length ? ReadInput(index) : default;

        public RagdollPawn Spawn(Vector3 groundPosition, Vector3 forward, Material material, string displayName)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            var pawn = Instantiate(pawnPrefab, groundPosition + Vector3.up * 0.02f, Quaternion.LookRotation(forward, Vector3.up));
            pawn.name = displayName;
            pawn.DisplayName = displayName;
            pawn.tuning = tuning;
            if (material != null && pawn.skin != null) pawn.skin.sharedMaterial = material;
            ApplySolver(pawn);
            spawnOf[pawn] = (groundPosition, forward);
            return pawn;
        }

        void ApplySolver(RagdollPawn pawn)
        {
            foreach (var rb in pawn.bodies)
            {
                rb.solverIterations = solverIterations;
                rb.solverVelocityIterations = Mathf.Max(4, solverIterations / 4);
            }
        }

        public void SetSolverIterations(int iterations)
        {
            solverIterations = iterations;
            foreach (var pawn in RagdollPawn.All) ApplySolver(pawn);
        }

        public void Respawn(RagdollPawn pawn)
        {
            if (pawn == null) return;
            var spot = spawnOf.TryGetValue(pawn, out var s) ? s : (LabLayout.SpawnP1, Vector3.forward);
            pawn.Teleport(spot.Item1 + Vector3.up * (pawn.standHeight + 0.02f), spot.Item2);
            // R153 (Pawn Rush skill plan v0.3 §2.5): no skill takes a piece for a moment after it respawns; R1034: its
            // hindrances go at once and the enemies' screens blink it meanwhile (RagdollPawn.RespawnGuard.cs).
            pawn.RespawnGuard();
        }

        public void RespawnAll()
        {
            foreach (var pawn in RagdollPawn.All) Respawn(pawn);
        }

        public void AddDummy()
        {
            var spots = LabLayout.DummySpawns;
            if (dummies.Count >= spots.Length) return;
            dummies.Add(Spawn(spots[dummies.Count], Vector3.back, dummyMaterial, "더미 " + (dummies.Count + 1)));
        }

        public void RemoveDummy()
        {
            if (dummies.Count == 0) return;
            var dummy = dummies[dummies.Count - 1];
            dummies.RemoveAt(dummies.Count - 1);
            spawnOf.Remove(dummy);
            Destroy(dummy.gameObject);
        }

        void Update()
        {
            XInputPad.Poll();
            // R1233: the lab's own players take the pads (P2); with the match's controls the first is the player's (GamePad).
            if (!MatchControls) ChessFight.Game.GamePad.Rest();
            ApplyGravity();
            if (AutoTest) return;
            HandleHotkeys();
            ApplyViewports();
            if (!NetworkControlled)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    var slot = players[i];
                    if (slot.pawn == null) continue;
                    var input = ReadInput(i);
                    // P2 joins the moment they touch their controls: split the screen so they get
                    // their own camera. F2 turns it off (or on) for good.
                    if (i > 0 && !SplitScreen && !splitChosen && Touched(input))
                    {
                        SplitScreen = true;
                        ApplyViewports();
                        input = ReadInput(i);   // re-read against the camera it will actually use
                    }
                    slot.pawn.SetInput(input);
                }
                foreach (var pawn in RagdollPawn.All)
                    if (pawn.Hips.position.y < LabLayout.KillHeight) Respawn(pawn);
            }
            swallowMouse = false;
        }

        void HandleHotkeys()
        {
            if (Input.GetKeyDown(KeyCode.R) && !NetworkControlled && Ability3Key != KeyCode.R) RespawnAll();
            if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
            if (NetTestMode)
            {
                // The skill network test (R112): none of the lab's tools below.
                PanelOpen = false;
            }
            else
            {
                if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.F1)) PanelOpen = !PanelOpen;
                for (int i = 0; i < XInputPad.MaxPads; i++)
                    if (XInputPad.Pressed(i, XInputPad.Start)) PanelOpen = !PanelOpen;
                if (Input.GetKeyDown(KeyCode.T) && !NetworkControlled) SetSlowMotion(!SlowMotion);
                // F4, not F: F is the game's interact key now (bells, levers, en passant).
                if (Input.GetKeyDown(KeyCode.F4)) labCamera.SetFreeMode(!labCamera.freeMode);
                if (Input.GetKeyDown(KeyCode.F2) && !NetworkControlled) SetSplitScreen(!SplitScreen);
            }

            if (slots != null && !NetTestMode)
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                for (int i = 0; i < LabParamSlots.Count; i++)
                {
                    if (!Input.GetKeyDown(KeyCode.Alpha1 + i) || ChessFight.Game.EmoteKeys.CtrlHeld) continue;   // Ctrl+number: an emote (R967)
                    if (shift) slots.Save(i);
                    else slots.Load(i);
                }
                if (Input.GetKeyDown(KeyCode.B)) slots.Randomize();
                if (Input.GetKeyDown(KeyCode.LeftBracket)) slots.Vote(false);
                if (Input.GetKeyDown(KeyCode.RightBracket)) slots.Vote(true);
            }

            // (JY-skill-lab: the developers' skill tree too - its own flag, as the skill list's: the network panel sets
            // UiWantsCursor every frame, before this reads it.)
            bool panelMouse = PanelOpen || UiWantsCursor || SkillListOpen || PawnRushSkillWindow.AnyOpen;
            // R997: with the match's controls the clicks are the settings' (and the match camera locks the cursor on a
            // click by itself): over a panel they are the panel's, as over the match's own windows.
            if (MatchControls && panelMouse)
            {
                ChessFight.Game.GameSettings.PointerTaken = true;
                wrotePointer = true;
            }
            else if (wrotePointer)
            {
                ChessFight.Game.GameSettings.PointerTaken = false;
                wrotePointer = false;
            }
            if (panelMouse) Cursor.lockState = CursorLockMode.None;
            else if (Cursor.lockState != CursorLockMode.Locked)
            {
                ChessFight.Game.GamePad.GameWaits();
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || ChessFight.Game.GamePad.Stirred)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    swallowMouse = true;
                }
            }
            Cursor.visible = Cursor.lockState != CursorLockMode.Locked && !ChessFight.Game.PadFocus.Active;
        }

        static bool Touched(PawnInput input) =>
            input.move.sqrMagnitude > 0.04f || input.jump || input.shove || input.grab || input.sprint
            || input.ability || input.ability2 || input.ability3 || input.interact;

        PawnInput ReadInput(int slotIndex)
        {
            var slot = players[slotIndex];
            var cam = CameraFor(slotIndex);
            var input = new PawnInput();
            Vector2 mv = Vector2.zero;
            if (SuppressInput) return input;
            switch (slot.device)
            {
                case LabDevice.KeyboardMouse:
                    if (labCamera.freeMode) break;
                    if (MatchControls)
                    {
                        mv = ReadMatchKeys(ref input);
                        break;
                    }
                    mv.x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                    mv.y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                    input.jump = Input.GetKeyDown(KeyCode.Space);
                    input.sprint = Input.GetKey(KeyCode.LeftShift);
                    input.ability = Input.GetKeyDown(KeyCode.E);
                    input.ability2 = Input.GetKeyDown(KeyCode.Q);
                    input.ability3 = Ability3Key != KeyCode.None && Input.GetKeyDown(Ability3Key);
                    input.interact = !InteractKeyOff && Input.GetKey(KeyCode.F);
                    input.skill = SkillKey != KeyCode.None && Input.GetKeyDown(SkillKey);
                    input.skillHeld = SkillKey != KeyCode.None && Input.GetKey(SkillKey);
                    input.supportHeld = SupportKey != KeyCode.None && Input.GetKey(SupportKey);
                    input.abilityHeld = Input.GetKey(KeyCode.E);
                    input.ability3Held = Ability3Key != KeyCode.None && Input.GetKey(Ability3Key);
                    // The emotes: Ctrl+1 .., as in the game (R967; the skill network test's bare 1..4 and its wheel are gone).
                    input.emote = (byte)ChessFight.Game.EmoteKeys.Pressed();
                    // The clicks only count once the cursor is locked to the game (click the view once;
                    // Esc frees it again). Otherwise the click that locks it would also dive.
                    if (Cursor.lockState == CursorLockMode.Locked && !PanelOpen && !swallowMouse)
                    {
                        input.shove = Input.GetMouseButtonDown(0);
                        input.shoveHeld = Input.GetMouseButton(0);
                        input.grab = Input.GetMouseButton(1);
                        // 10-26: the wheel works the Pawn Rush bishop's rope while it holds one (the camera's zoom otherwise).
                        input.reel = Input.mouseScrollDelta.y;
                    }
                    break;
                case LabDevice.KeyboardArrows:
                    mv.x = (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                    mv.y = (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                    input.jump = Input.GetKeyDown(KeyCode.RightShift);
                    input.shove = Input.GetKeyDown(KeyCode.RightControl);
                    input.shoveHeld = Input.GetKey(KeyCode.RightControl);
                    input.grab = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);
                    input.sprint = Input.GetKey(KeyCode.Slash);
                    input.ability = Input.GetKeyDown(KeyCode.Period);
                    input.ability2 = Input.GetKeyDown(KeyCode.Comma);
                    input.interact = Input.GetKey(KeyCode.Quote);
                    break;
                default:
                    int index = PadIndex(slot.device);
                    var pad = XInputPad.Get(index);
                    if (!pad.connected) break;
                    mv = pad.left;
                    input.jump = XInputPad.Pressed(index, XInputPad.A);
                    input.shove = XInputPad.Pressed(index, XInputPad.RB) || XInputPad.Pressed(index, XInputPad.B);
                    input.shoveHeld = XInputPad.Held(index, XInputPad.RB) || XInputPad.Held(index, XInputPad.B);
                    input.grab = XInputPad.Held(index, XInputPad.LB);
                    input.sprint = pad.leftTrigger > 0.35f || XInputPad.Held(index, XInputPad.LeftThumb);
                    input.ability = XInputPad.Pressed(index, XInputPad.Y);
                    input.ability2 = XInputPad.RightTriggerPressed(index);
                    input.interact = XInputPad.Held(index, XInputPad.X);
                    if (XInputPad.Pressed(index, XInputPad.Back)) Respawn(slot.pawn);
                    if (!cam.freeMode)
                    {
                        cam.AddYaw(pad.right.x * 150f * Time.unscaledDeltaTime);
                        cam.AddPitch(-pad.right.y * 90f * Time.unscaledDeltaTime);
                    }
                    break;
            }
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            input.move = cam.FlatRight * mv.x + cam.FlatForward * mv.y;
            input.aim = cam.AimForward;
            if (slotIndex == 0) AddDevInput(ref input);
            return input;
        }

        /// <summary>R997: P1's keys as the Pawn Rush match reads them (SteamPawnRushLink.ReadLocalInput): the settings' bindings
        /// through the game's own input source - move, jump, dive (click), grab, sprint (held, or toggled if the settings
        /// say so), E the second slot, the use key (F) the first slot on its press - and the emotes. Q and R are the
        /// match's skill-test keys there (the ultimate, the third slot), the same keys as here. Returns the move keys.</summary>
        Vector2 ReadMatchKeys(ref PawnInput input)
        {
            if (matchKeys == null)
            {
                matchKeys = ChessFight.Game.MoveInputSources.Create();
                matchKeys.Enable();
            }
            var intent = matchKeys.Read();
            bool use = Application.isFocused && intent.Interact;
            input.jump = intent.Jump;
            input.shove = intent.Shove;
            input.shoveHeld = intent.ShoveHeld;
            input.grab = intent.Grab;
            input.sprint = intent.Sprint;
            input.ability = intent.Ability;
            input.ability2 = Input.GetKeyDown(KeyCode.Q) || ChessFight.Game.GamePad.Pressed(ChessFight.Game.GamePad.Ultimate);
            input.ability3 = Ability3Key != KeyCode.None && Input.GetKeyDown(Ability3Key);
            // The match: interact only off the Pawn Rush course (CourseSkills.PawnRush), the skill on the use key's press.
            input.interact = !InteractKeyOff && use;
            input.skill = use && !matchUseWasDown;
            matchUseWasDown = use;
            // (The match sends no hold of it; the support slot's test here reads it - off in the game's loadout.)
            input.skillHeld = use;
            input.supportHeld = SupportKey != KeyCode.None && Input.GetKey(SupportKey);
            input.abilityHeld = intent.AbilityHeld;
            input.ability3Held = Ability3Key != KeyCode.None && Input.GetKey(Ability3Key);
            input.emote = intent.Emote;
            input.reel = intent.Reel;
            return intent.Move;
        }

        /// <summary>The loopback test link's commands (development): taken once, then cleared.</summary>
        void AddDevInput(ref PawnInput input)
        {
            input.jump |= DevPress.jump;
            input.shove |= DevPress.shove;
            input.skill |= DevPress.skill;
            if (DevPress.emote != 0) input.emote = DevPress.emote;
            input.ability |= DevPress.ability;
            input.ability2 |= DevPress.ability2;
            DevPress = default;
            if (Time.unscaledTime < DevMoveUntil) input.move = DevMove;
            if (Time.unscaledTime < DevGrabUntil) input.grab = true;
        }

        public static int PadIndex(LabDevice device) => device >= LabDevice.Pad1 ? device - LabDevice.Pad1 : -1;

        public static string DeviceName(LabDevice device)
        {
            switch (device)
            {
                case LabDevice.KeyboardMouse: return "키보드+마우스";
                case LabDevice.KeyboardArrows: return "키보드 방향키";
                default: return "게임패드 " + (PadIndex(device) + 1);
            }
        }

        public void CycleDevice(int slotIndex)
        {
            var slot = players[slotIndex];
            slot.device = (LabDevice)(((int)slot.device + 1) % 6);
        }

        public void SetSlowMotion(bool on)
        {
            SlowMotion = on;
            ApplyTime();
        }

        public void ApplyTime()
        {
            Time.timeScale = SlowMotion ? slowMotionScale : 1f;
            Time.fixedDeltaTime = Time.timeScale / Mathf.Max(20, physicsRate);
        }

        void ApplyGravity() => Physics.gravity = new Vector3(0f, -9.81f * tuning.values.gravityScale, 0f);

        public void SaveParams()
        {
            try
            {
                File.WriteAllText(ParamsPath, tuning.ToJson());
                Status = "저장했어요: " + ParamsPath;
            }
            catch (Exception e)
            {
                Status = "저장 실패: " + e.Message;
            }
        }

        public void LoadParams()
        {
            if (!File.Exists(ParamsPath))
            {
                Status = "저장된 파일이 없어요: " + ParamsPath;
                return;
            }
            tuning.LoadJson(File.ReadAllText(ParamsPath));
            MarkTuningDirty();
            Status = "불러왔어요: " + ParamsPath;
        }

        public void CopyParams()
        {
            GUIUtility.systemCopyBuffer = tuning.ToJson();
            Status = "파라미터 JSON을 클립보드에 복사했어요";
        }

        /// <summary>
        /// The measured "walks on its feet" set. Slower step cadence with a much wider leg swing is
        /// what does most of the work: at the spec defaults the legs only swing 16 degrees at full
        /// speed, which is why the pawn reads as a sliding ball. The rest adds weight to the controls.
        /// </summary>
        /// Written with single quotes and swapped for real ones on use, to keep it readable.
        public const string WeightPresetJson =
            "{'lowerBodySpring':2600," +
            "'moveSpeed':6.0,'acceleration':10.0,'stopDeceleration':14.0," +
            "'turnResponsiveness':8.0,'turnRateTopSpeed':260.0,'jumpImpulse':3.0," +
            "'balanceDamper':120.0,'yawStrength':600.0," +
            "'strideLength':1.5,'legSwing':60.0,'armSwing':55.0,'runLean':8.0,'runLift':0.045," +
            "'stepLock':0.3,'stanceThrust':0.45,'stepBob':0.05,'stepRoll':8.0," +
            "'turnLean':14.0,'landingDip':0.06,'stepLength':0.22," +
            "'boundGait':1.0,'driveFeedForward':1.0,'hopCadence':2.6," +
            "'knockdownImpulseThreshold':4.5,'hitImpactThreshold':2.2," +
            "'getUpDelay':0.7,'getUpBlendTime':0.22,'hitRecoveryTime':0.5,'momentumRetention':1.0}";

        /// <summary>
        /// The party-game set: legs alternate, but big and slow rather than honest. The cadence is
        /// locked low (1.6 cycles a second) while the speed is 12 m/s, so each stride is huge and the
        /// feet slide - which is exactly what Gang Beasts and Party Animals do. Amplitude is what
        /// reads at speed; foot contact is not. 140 deg is commanded and 95 comes out, because the
        /// hip joint's own limit (-75..60) is the ceiling - asking for more only adds limp.
        ///
        /// The cadence is 3.2 cycles a second - cartoon-fast legs, twice what amplitude alone wanted.
        /// Tripling a swing's frequency needs nine times the torque, so this only holds because the
        /// legs get their own damping ratio (0.04 = 4 Hz of tracking against the shared 1.59). Past
        /// 3.2 the top speed falls to 9.5 m/s and the legs push hard enough downhill that running
        /// beats rolling, which breaks the spec's rule 3. Lighter legs were tried and did not help:
        /// the bottleneck is drive bandwidth, not inertia.
        ///
        /// Speed was then cut to 80% (12 -> 9.6 m/s) on playtest feedback. That approved run is now the
        /// SPRINT (held Shift, spends stamina: sprintSpeed and the sprint* gait numbers). The everyday
        /// run at 5.5 m/s is its own gait, not the sprint slowed down. It runs rather than walks: 2.9
        /// steps a second with the legs at the hip's full 60 degrees, a light bounce (the hips follow
        /// the legs down only 30% of the way, so there is a short float at each stride), 8 degrees of
        /// forward lean plus a nod on each footfall (runDrive), arms pumping at the sides, a little
        /// kick-out of the back foot. The sprint is the approved cartoon one rebuilt inside the hip
        /// joint: legs to the 60 degree stop and no further (the old 140 rammed it), the back foot
        /// kicked out beside the skirt on purpose (sprintSplay), a deep forward lean (hips 12 +
        /// chest 16 + a 7 degree drive on each footfall), 3.5 steps a second, big bounding hops.
        /// Both lean into their acceleration (accelLean) instead of rolling with the facing.
        ///
        /// 2026-10-08 (R87): the speeds were cut to a Fall Guys pace on playtest feedback ("everything
        /// is too fast and too big"). Measured in body heights (the pawn is 1 m) the run went from
        /// 5.5 to 4 a second and the sprint from 9.6 to 5.6 - a 1.4x burst instead of a second game.
        /// Acceleration and the stop scale with the speed, so reaching speed and stopping take the
        /// same time as before. The jump went from 4.5 to 4.2 m/s (hips about 1.0 -> 0.9 m up, 0.86 s
        /// in the air); it stays over 0.8 m because the courses are built around 0.8 m steps (King
        /// Rush clock buttons, the box rim, the imported map's jump bars). A running jump now carries
        /// 3.4 m instead of 5 m, a sprinting one 4.8 m instead of 8.8 m. The gait is untouched.
        /// The designer then tuned it by hand in the lab (commit 4a3c569): run 2.5, sprint 3.6, jump 3.8,
        /// turnResponsiveness 40, airControl 0.4, knockdown at 9 m/s (by fall height), getUpDelay 1 and a
        /// shorter dive. This preset is that set.
        /// Baked into Settings/RagdollTuning.asset, so the lab and the prefab start with it;
        /// "명세 시작값" still resets to the spec for A/B, and this button brings the set back.
        /// </summary>
        public const string StepPresetJson =
            "{'lowerBodySpring':2600,'upperBodySpring':1600," +
            "'moveSpeed':2.5,'sprintSpeed':3.6,'acceleration':22.0,'stopDeceleration':29.0," +
            "'turnResponsiveness':40.0,'turnRateTopSpeed':260.0,'jumpImpulse':3.8,'airControl':0.4," +
            "'balanceDamper':120.0,'yawStrength':600.0,'overspeedClamp':1.1," +
            "'strideLength':1.5,'legSwing':60.0,'armSwing':55.0,'runLean':8.0,'runLift':0.0," +
            "'runArmDown':35.0,'runTwist':8.0,'runLegDrop':0.3,'runDrive':4.0,'runSplay':10.0," +
            "'sprintCadence':3.5,'sprintLegSwing':60.0,'sprintArmSwing':76.0,'sprintLean':12.0," +
            "'sprintLift':0.05,'sprintBob':0.07,'sprintRoll':6.0,'sprintTurnLean':15.0," +
            "'sprintChestLean':16.0,'sprintDrive':7.0,'sprintSplay':22.0," +
            "'stepLock':0.0,'stanceThrust':0.45,'stepBob':0.0,'stepRoll':3.0," +
            "'turnLean':10.0,'accelLean':0.6,'anchorBrakeLeash':0.3,'anchorDamperRatio':0.21,'hipAnchorStrength':4500.0,'landingDip':0.06,'stepLength':0.22," +
            "'boundGait':0.0,'driveFeedForward':1.0,'hopCadence':2.9,'legDamperRatio':0.04," +
            "'knockdownImpulseThreshold':9.0,'hitImpactThreshold':2.2," +
            "'diveBoost':1.55,'diveLift':0.55,'diveMaxSpeed':5.3,'diveLieTime':0.51," +
            "'getUpDelay':1.0,'getUpBlendTime':0.22,'hitRecoveryTime':0.5,'momentumRetention':1.0}";

        public void ApplyStepPreset()
        {
            tuning.LoadJson(StepPresetJson.Replace('\'', '"'));
            MarkTuningDirty();
            Status = "기본 프리셋: 달리기 2.5 m/s · Shift 전력질주 3.6 m/s · 점프 3.8 m/s. 명세 시작값과 비교하려면 각각 Shift+1·2로 저장하고 1·2 키로 전환하세요";
        }

        public void ApplyWeightPreset()
        {
            tuning.LoadJson(WeightPresetJson.Replace('\'', '"'));
            MarkTuningDirty();
            Status = "무게감 프리셋을 적용했어요 (Shift+2로 B 슬롯에 저장해 A와 비교해보세요)";
        }

        public void PasteParams()
        {
            string json = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(json) || !json.TrimStart().StartsWith("{"))
            {
                Status = "클립보드에 파라미터 JSON이 없어요";
                return;
            }
            try
            {
                tuning.LoadJson(json);
                MarkTuningDirty();
                Status = "클립보드의 값을 적용했어요";
            }
            catch (Exception e)
            {
                Status = "붙여넣기 실패: " + e.Message;
            }
        }

        public void ResetParams()
        {
            tuning.ResetToSpec();
            MarkTuningDirty();
            Status = "명세서 시작값으로 되돌렸어요";
        }

        public void MarkTuningDirty()
        {
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(tuning);
#endif
        }
    }
}
