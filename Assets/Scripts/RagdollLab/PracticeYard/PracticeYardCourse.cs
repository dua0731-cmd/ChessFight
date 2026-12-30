using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The matchmaking practice yard (R870, Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md; user 11-27: "튜토리얼 맵을 불러와서
    /// 거기서 랜덤 매칭 중 미니게임 둘러보기를 선택한 사람들이 …", "독수리가 3개가 있는데"): the tutorial's map (the scene
    /// Assets/Scenes/PracticeYard.unity, a copy of the tutorial's with its lessons and opening taken out -
    /// RagdollLabBuilder.PracticeYard) with the player's own pawn played as in a Pawn Rush match (PlaytestSpawner, the
    /// Pawn Rush movement and skills - CourseSkills.PawnRush) and three eagles on three perches (YardEagle). No lessons:
    /// the tutorial's hurdles, bar, walls, slopes and beam are there to play on.
    ///
    /// What this changes that every scene shares - the physics rate (the match profile, 120 Hz with 24 iterations, as
    /// PhysicsProfile does in a match scene) and the Pawn Rush movement - it gives back when the yard is about to be left
    /// (Game.PracticeYard.StandDown: under the transition's cover, or the moment a match is found), not on destroy: the
    /// next scene may already have set its own by then (a match scene has a PhysicsProfile too). On destroy it gives
    /// back only what nobody else has taken (the Editor's Play stopped, or a scene with no profile of its own).
    ///
    /// The yard opened on its own in the Editor is an offline practice: Esc's 나가기 goes to the lobby. From the lobby's
    /// matching card, PracticeYardBootstrap (the online flow) puts the matching on the screen instead.
    /// R895 (the design's step 5, user 11-28: "설계대로 완전한 방식"): the players of one waiting room who are in the
    /// yard see each other. One PC simulates everybody's pawn, the eagles and the practice bots (YardNet; Remote is
    /// false there), the others send their keys and draw what comes back (Remote is true). Every player here has a
    /// seat (YardSeat): the eagles read their rider's keys from it. Alone (no room yet, or nobody else of the room in
    /// the yard) it is the offline yard as before. The chess board, the keyboard's tunes and the clones stay each PC's own.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class PracticeYardCourse : MonoBehaviour
    {
        const int PhysicsRate = 120, SolverIterations = 24;

        [SerializeField] PlaytestSpawner spawner;
        [Tooltip("TU_Eagle.fbx: the three eagles are made from it at Play (RagdollLabBuilder.PracticeYard sets it).")]
        [SerializeField] GameObject eagleModel;
        [Tooltip("The perches' dais (cream marble).")]
        [SerializeField] Material stone;
        [Tooltip("The dais's rim (walnut).")]
        [SerializeField] Material trim;
        [Tooltip("The ring where the pawn stands to get on.")]
        [SerializeField] Material gold;

        public static PracticeYardCourse Current { get; private set; }
        public PlaytestSpawner Spawner => spawner;
        public RagdollPawn Pawn => spawner != null && spawner.Driver is RagdollDriver driver ? driver.Pawn : null;
        public OrbitCamera Orbit => spawner != null ? spawner.Orbit : null;
        public IReadOnlyList<YardEagle> Eagles => eagles;
        /// <summary>The eagle the local pawn rides, or null.</summary>
        public YardEagle Ridden => Local.Ridden;
        /// <summary>This PC's own player, and everyone in the yard (this one first).</summary>
        public YardSeat Local { get; } = new YardSeat { Local = true };
        public IReadOnlyList<YardSeat> Seats => seats;
        readonly List<YardSeat> seats = new List<YardSeat>();
        /// <summary>Another PC simulates the yard: this one sends its keys and draws (YardNet sets it).</summary>
        public bool Remote { get; private set; }
        /// <summary>Other players are in this yard (YardNet).</summary>
        public bool Online { get; set; }
        /// <summary>A line (YardEagle.Line's number) for a player who is not at this PC: YardNet carries it.</summary>
        public Action<YardSeat, int> Tell;
        public YardNet Net { get; private set; }
        IMoveInputSource keys;
        public PracticeYardBots Bots => bots;
        public YardFlightCoach Coach => coach;
        public YardChess Chess => chess;
        YardChess chess;
        public YardPiano Piano => piano;
        public YardClones Clones => clones;
        /// <summary>R1159: the other pieces and the two sides to try, and the snow (null out of the winter, L.Winter).</summary>
        public YardPieces Pieces => pieces;
        public YardSnow Snow => snow;
        YardPiano piano;
        YardClones clones;
        YardPieces pieces;
        YardSnow snow;
        YardFlightCoach coach;
        PracticeYardBots bots;
        // Pawns the talons let go, and until when they cannot be taken again.
        readonly Dictionary<RagdollPawn, float> spared = new Dictionary<RagdollPawn, float>();

        public void Spare(RagdollPawn pawn, float seconds) { if (pawn != null) spared[pawn] = Time.time + seconds; }
        public bool Spared(RagdollPawn pawn) => pawn != null && spared.TryGetValue(pawn, out float until) && Time.time < until;

        readonly List<YardEagle> eagles = new List<YardEagle>();
        readonly List<Transform> rings = new List<Transform>();
        readonly List<Material> made = new List<Material>();
        float savedStep;
        int savedIterations, savedVelocityIterations;
        bool physicsHeld, skillsHeld, keysWhenUseUp;
        Func<Vector3, Vector2> widen;

        void Awake()
        {
            Current = this;
            if (spawner == null) spawner = FindFirstObjectByType<PlaytestSpawner>();
            seats.Add(Local);
            keys = MoveInputSources.Create();
            keys.Enable();
            // The match physics before any body is made (the spawner makes the pawn in its Start).
            savedStep = Time.fixedDeltaTime;
            savedIterations = Physics.defaultSolverIterations;
            savedVelocityIterations = Physics.defaultSolverVelocityIterations;
            Time.fixedDeltaTime = 1f / PhysicsRate;
            Physics.defaultSolverIterations = SolverIterations;
            Physics.defaultSolverVelocityIterations = Mathf.Max(4, SolverIterations / 4);
            physicsHeld = true;
            // The Pawn Rush movement, piece skills and key card, as in a match (PawnRushCourseSkills attaches itself).
            CourseSkills.PawnRush = true;
            CourseSkills.MatchKit = true;   // R1043: the match's skills (the 1st confirmed loadout), not the old ones
            skillsHeld = true;
            OrbitCamera.FlyKey = OrbitCamera.DefaultFlyKey;   // F4 (F1 flies the pawn, DevCheats)
            PracticeYard.StandDown += StandDown;

            // No grappling hook in Pawn Rush (SectionPlaytest, TutorialCourse): one hook zone far below the map.
            var noHook = new GameObject("No hook here");
            noHook.transform.SetParent(transform, false);
            noHook.transform.position = new Vector3(0f, -500f, 0f);
            noHook.AddComponent<BoxCollider>().isTrigger = true;
            noHook.AddComponent<HookStartZone>();
            // The tutorial's fall and moat (TutorialCourse.BuildKillFloor / BuildMoat): under the map a kill box, in the
            // moat water that floats a pawn and puts it back after a moment (PlaytestSpawner).
            var kill = new GameObject("Fall (KillVolume)");
            kill.transform.SetParent(transform, false);
            kill.transform.position = TutorialLayout.KillCenter;
            kill.AddComponent<BoxCollider>().size = TutorialLayout.KillSize;
            kill.AddComponent<KillVolume>();
            var moat = new GameObject("Moat (WaterZone)");
            moat.transform.SetParent(transform, false);
            moat.transform.position = TutorialLayout.MoatCenter;
            moat.AddComponent<BoxCollider>().size = TutorialLayout.MoatSize;
            JsonUtility.FromJsonOverwrite("{\"respawnDelay\":" + TutorialLayout.MoatRespawnDelay.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}",
                                          moat.AddComponent<WaterZone>());

            // Esc on its own (the Editor's offline practice): the in-game menu, its 나가기 to the lobby. In a matching the
            // online flow puts its own in (PracticeYardBootstrap), which replaces this one.
            // R910: the yard's own menu (no "경기 진행 중"; no matching to call off here).
            if (!GameMenu.Installed) GameMenu.UseYard(gameObject, () => PracticeYard.Leave(new Vector2(.5f, .5f)), null, null);
            PracticeYardHud.Ensure(transform);
        }

        void Start()
        {
            gameObject.AddComponent<TutorialAmbience>();   // the breeze and the birds
            gameObject.AddComponent<TutorialSunset>();     // the tutorial's sunset light (sun, ambient, haze)
            BuildUnseenWalls();
            BuildPerches();
            // Who a rider swoops on when nobody else is here (R877): four practice pawns (they never ride).
            bots = gameObject.AddComponent<PracticeYardBots>();
            bots.Spawn(this, spawner != null ? spawner.CharacterPrefab : null);
            // The chess board (R887): a whole game against the computer, three levels.
            chess = new GameObject("Chess board (YardChess)").AddComponent<YardChess>();
            chess.transform.SetParent(transform, false);
            chess.Setup(this);
            // The big keyboard and the clone loop (R890).
            piano = new GameObject("Keyboard (YardPiano)").AddComponent<YardPiano>();
            piano.transform.SetParent(transform, false);
            piano.Setup(this);
            clones = new GameObject("Clone loop (YardClones)").AddComponent<YardClones>();
            clones.transform.SetParent(transform, false);
            clones.Setup(this, piano);
            // The other pieces and the two sides to try, and the winter's snow to throw (R1159, user 12-24).
            pieces = new GameObject("Pieces to try (YardPieces)").AddComponent<YardPieces>();
            pieces.transform.SetParent(transform, false);
            pieces.Setup(this);
            if (L.Winter)
            {
                snow = new GameObject("Snow (YardSnow)").AddComponent<YardSnow>();
                snow.transform.SetParent(transform, false);
                snow.Setup(this);
            }
            // The flying lesson, a step at a time on the screen (R881).
            coach = gameObject.AddComponent<YardFlightCoach>();
            coach.Setup(this);
            // The online yard (R895): nothing until a carrier is given to it and somebody else of the room is here.
            Net = gameObject.AddComponent<YardNet>();
            Net.Setup(this);
            widen = WidenView;
            OrbitCamera.Widen = widen;
            // R883 (user 11-28, a picture from under the moat's water - all pale sky): riding low over the moat with the
            // view turned up, the camera went under the waves (WaterZone keeps it 0.3 m over the flat surface; the
            // waves are higher). Over the moat it stays CameraOverWater above the water here.
            floorBefore = OrbitCamera.FloorAt;
            floorHere = CameraFloor;
            OrbitCamera.FloorAt = floorHere;
        }

        // The camera while riding (OrbitCamera.Widen: degrees of view more, metres further back; eased by
        // OrbitCamera.WidenEase, quicker here so a catch is not over before the camera has moved). R880 (user 11-28):
        //   flying: a little wider and further back than a pawn's;
        //   the sprint key ("쉬프트를 누르면 카메라도 급강하 급상승 같은 연출"): the view opens with the speed and the camera
        //   falls behind - more coming down (the dive's rush), with a climb it also opens but stays closer (the pull up);
        //   the talons ("잡기를 할 때도 카메라 줌 인으로 잡는 모션을 더 부각"): open, the view closes in on the feet; a
        //   pawn taken, it closes in hard for a moment, then opens a little to show who hangs there.
        const float RideFov = 8f, RideBack = 1.2f;   // R884 (user 11-28: the flying camera a little closer): 3 -> 1.2 m further back than a pawn's
        const float WidenEaseRiding = 7f, WidenEaseElse = 2.5f;
        const float RushFov = 16f, RushBack = 2f, ClimbFov = 10f, ClimbBack = 0.5f;
        const float AimFov = -12f, CatchFov = -24f, CatchFor = 0.55f, CarryFov = 2f, CarryBack = 1.5f;

        Func<Vector3, float> floorBefore, floorHere;

        float CameraFloor(Vector3 at)
        {
            float floor = floorBefore != null ? floorBefore(at) : float.NegativeInfinity;
            bool overMoat = at.x > L.MoatMin.x && at.x < L.MoatMax.x && at.z > L.MoatMin.y && at.z < L.MoatMax.y;
            return overMoat ? Mathf.Max(floor, L.WaterTopY + L.CameraOverWater) : floor;
        }

        void GiveCameraFloorBack()
        {
            if (floorHere != null && OrbitCamera.FloorAt == floorHere) OrbitCamera.FloorAt = floorBefore;
            floorHere = null;
        }

        Vector2 WidenView(Vector3 at)
        {
            if (Local.Vehicle.Active)
            {
                OrbitCamera.WidenEase = WidenEaseRiding;
                return new Vector2(3 + Mathf.Abs(Local.Vehicle.Speed) * .28f, 1.15f);
            }
            var e = Ridden;
            OrbitCamera.WidenEase = e != null ? WidenEaseRiding : WidenEaseElse;
            if (e == null) return snow != null ? snow.WidenView() : Vector2.zero;   // R1159 ③: behind a huge snowball, or in one
            float fov = RideFov, back = RideBack;
            if (e.DiveHeld)
            {
                float fast = Mathf.InverseLerp(L.GlideSpeed, L.DiveSpeed + L.ClimbCost, e.Velocity.magnitude);
                float down = Mathf.Clamp01(-e.Velocity.y / 8f), up = Mathf.Clamp01(e.Velocity.y / 6f);
                fov += Mathf.Lerp(RushFov * 0.5f, RushFov, down) * fast * (1f - up) + ClimbFov * up * fast;
                back += Mathf.Lerp(RushBack * 0.4f, RushBack, down) * fast * (1f - up) + ClimbBack * up;
            }
            if (e.Carried != null)
            {
                float held = e.SinceCatch;
                float close = held < CatchFor ? 1f : Mathf.Clamp01(1f - (held - CatchFor) / 0.5f);
                fov = Mathf.Lerp(RideFov + CarryFov, RideFov + CatchFov, close);
                back = Mathf.Lerp(RideBack + CarryBack, RideBack, close);
            }
            else if (e.TalonsOpen) { fov = RideFov + AimFov; back = RideBack; }
            return new Vector2(fov, back);
        }

        // ------------------------------------------------------------------ walls that are drawn but were not there (R876)

        /// <summary>How many walls BuildUnseenWalls put in (for the check).</summary>
        public int UnseenWalls { get; private set; }

        // User 11-27: "비행을 하게 되면 … 카메라가 통과 할 때가 있어서 카메라가 벽을 통과 하지 못하게 해". The camera
        // (OrbitCamera) stops at colliders, and much of what the map draws has none (the map's look is drawn only): the
        // moat's inner walls under the floors (the floors' own boxes are 1 m thick), the rim round the moat, the castle's
        // outer wall and its towers. Riding an eagle the camera hangs 9 m behind it, so it went through all of these.
        // Boxes are put there, unseen: under every fixed box that stands over the moat, down to the moat's floor; the
        // rim's four sides; the outer wall's four sides; the seven towers. They stop the camera, the eagle and a pawn alike.
        void BuildUnseenWalls()
        {
            var root = new GameObject("Unseen walls (R876)").transform;
            root.SetParent(transform, false);
            float floorY = L.MoatFloorY;
            foreach (var box in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (box.isTrigger || !box.enabled || box.attachedRigidbody != null || box.transform.IsChildOf(transform)) continue;
                Bounds b = box.bounds;
                if (b.size.x < 2f || b.size.z < 2f || b.max.y < -0.3f || b.min.y < floorY + 0.5f) continue;
                if (b.center.x < L.MoatMin.x || b.center.x > L.MoatMax.x || b.center.z < L.MoatMin.y || b.center.z > L.MoatMax.y) continue;
                Wall(root, "Under " + box.name, new Vector3(b.min.x, floorY, b.min.z), new Vector3(b.max.x, b.min.y, b.max.z));
            }
            // The rim round the moat: from the moat's edge out to the castle's edge, the moat's floor up to the paving.
            Wall(root, "Rim south", new Vector3(L.CastleMinX, floorY, L.CastleMinZ), new Vector3(L.CastleMaxX, L.RimTopY, L.MoatMin.y));
            Wall(root, "Rim north", new Vector3(L.CastleMinX, floorY, L.MoatMax.y), new Vector3(L.CastleMaxX, L.RimTopY, L.CastleMaxZ));
            Wall(root, "Rim west", new Vector3(L.CastleMinX, floorY, L.MoatMin.y), new Vector3(L.MoatMin.x, L.RimTopY, L.MoatMax.y));
            Wall(root, "Rim east", new Vector3(L.MoatMax.x, floorY, L.MoatMin.y), new Vector3(L.CastleMaxX, L.RimTopY, L.MoatMax.y));
            // The castle's outer wall on the rim's outer edge, and its towers.
            float deep = L.CastleWallDepth, high = L.RimTopY + L.CastleWallHeight;
            Wall(root, "Castle wall south", new Vector3(L.CastleMinX, L.RimTopY, L.CastleMinZ), new Vector3(L.CastleMaxX, high, L.CastleMinZ + deep));
            Wall(root, "Castle wall north", new Vector3(L.CastleMinX, L.RimTopY, L.CastleMaxZ - deep), new Vector3(L.CastleMaxX, high, L.CastleMaxZ));
            Wall(root, "Castle wall west", new Vector3(L.CastleMinX, L.RimTopY, L.CastleMinZ), new Vector3(L.CastleMinX + deep, high, L.CastleMaxZ));
            Wall(root, "Castle wall east", new Vector3(L.CastleMaxX - deep, L.RimTopY, L.CastleMinZ), new Vector3(L.CastleMaxX, high, L.CastleMaxZ));
            foreach (var tower in L.Towers)
                Wall(root, "Castle tower", new Vector3(tower.x - L.TowerRadius, L.RimTopY, tower.y - L.TowerRadius),
                     new Vector3(tower.x + L.TowerRadius, L.TowerTopY, tower.y + L.TowerRadius));
        }

        void Wall(Transform parent, string title, Vector3 min, Vector3 max)
        {
            Vector3 size = max - min;
            if (size.x < 0.05f || size.y < 0.05f || size.z < 0.05f) return;
            var go = new GameObject(title);
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            go.AddComponent<BoxCollider>().size = size;
            UnseenWalls++;
        }

        // ------------------------------------------------------------------ the perches and the eagles

        void BuildPerches()
        {
            if (stone == null) stone = Made(new Color(.86f, .82f, .74f));
            if (trim == null) trim = Made(new Color(.36f, .24f, .16f));
            if (gold == null) { gold = Made(new Color(1f, .78f, .22f)); LitMaterials.SetEmission(gold, new Color(.55f, .38f, .06f)); }
            for (int i = 0; i < L.Perches.Length; i++)
            {
                var perch = L.Perches[i];
                var root = new GameObject(perch.name).transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(perch.top, Quaternion.Euler(0f, perch.yaw, 0f));
                // The dais: cream marble on a walnut rim, its top at perch.top.
                Part(root, "Dais", PrimitiveType.Cube, new Vector3(0f, -L.DaisHeight * 0.5f, 0f),
                     new Vector3(L.DaisSize, L.DaisHeight, L.DaisSize), stone, true);
                Part(root, "Dais rim", PrimitiveType.Cube, new Vector3(0f, -L.DaisHeight * 0.75f, 0f),
                     new Vector3(L.DaisSize + 0.16f, L.DaisHeight * 0.5f, L.DaisSize + 0.16f), trim, true);
                // The gold ring in front where the pawn stands to get on (drawn only).
                var ring = Part(root, "Ring", PrimitiveType.Cylinder, new Vector3(0f, 0.012f, L.RingAhead),
                                new Vector3(L.RingRadius * 2f, 0.012f, L.RingRadius * 2f), gold, false);
                rings.Add(ring);
                if (eagleModel == null) continue;
                var eagle = Instantiate(eagleModel, transform);
                eagle.name = "Eagle " + (i + 1) + " (YardEagle)";
                var bird = eagle.AddComponent<YardEagle>();
                bird.Setup(this, perch, i);
                eagles.Add(bird);
            }
            if (eagleModel == null) Debug.LogWarning("[PracticeYard] 독수리 모델이 지정되지 않아 독수리가 없습니다 (ChessFight > Development > Practice Yard > Rebuild).");
        }

        Transform Part(Transform parent, string name, PrimitiveType shape, Vector3 local, Vector3 size, Material look, bool solid)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = look;
            if (!solid) Destroy(go.GetComponent<Collider>());
            return go.transform;
        }

        Material Made(Color color)
        {
            var m = LitMaterials.NewLit(color, .35f);
            made.Add(m);
            return m;
        }

        GUIStyle staminaStyle;

        // QA 21 (2026-12-09: "광장에선 스테미너가 안보임"): the match's stamina bar (StaminaBarGui, R1010's look) at the bottom
        // middle for this PC's own pawn - the spawner draws it only with its help box, which is off here (as in the tutorial).
        void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (SettingsWindow.IsOpen || LoadingScreenView.Showing) return;
            if (spawner == null || !(spawner.Driver is IStaminaReadout readout)) return;
            if (staminaStyle == null) staminaStyle = new GUIStyle(GUI.skin.label) { font = RuntimePanels.KoreanFont, fontSize = 14, richText = true };
            var me = Pawn;
            StaminaBarGui.Draw(readout.Stamina01, staminaStyle, me != null ? me.Piece : ChessFight.Network.PieceKind.Pawn, me != null ? me.Team : 0);
        }

        void Update()
        {
            ReadLocalSeat();
            foreach (var s in seats)
            {
                s.UsePressed = s.Use && !s.useWas;
                s.useWas = s.Use;
            }
            if (keysWhenUseUp && Ridden == null && !GameSettings.Held(GameKey.Use)) keysWhenUseUp = false;
            Local.Ready = !keysWhenUseUp;
            if (!Remote)
                foreach (var seat in seats)
                    seat.Vehicle.Step(this, seat, Time.deltaTime);
            // The pawn's own keys (the spawner): off on an eagle, off until the use key that got off is let go, and off
            // while another PC simulates the yard (the keys travel there instead, YardNet).
            if (spawner != null && spawner.Driver != null)
            {
                bool on = !Remote && !Local.Mounted && !keysWhenUseUp;
                if (spawner.enabled != on)
                {
                    if (!on) spawner.Driver.SetCommand(default);
                    spawner.enabled = on;
                }
            }
            // The rings breathe; the one whose eagle is away is dim and still.
            float t = Time.time;
            for (int i = 0; i < rings.Count && i < eagles.Count; i++)
            {
                bool home = eagles[i].Now == YardEagle.Mode.Perched;
                float s = home ? 1f + 0.06f * Mathf.Sin(t * 3f + i) : 0.85f;
                rings[i].localScale = new Vector3(L.RingRadius * 2f * s, 0.012f, L.RingRadius * 2f * s);
            }
        }

        // ------------------------------------------------------------------ the rider

        // This PC's player as the eagles read it: the keys (none behind a menu, the chat or the free camera) and the camera.
        void ReadLocalSeat()
        {
            var s = Local;
            if (Pawn != null && (s.Pawn != Pawn || Pawn.Appearance == null)) CourtAppearance.Bind(Pawn, true, 0);
            s.Pawn = Pawn;
            var orbit = Orbit;
            bool blocked = !Application.isFocused || GameMenu.IsOpen || ChatBox.KeysHeld || SettingsWindow.IsOpen || NameScreen.Showing
                           || (orbit != null && orbit.FreeFly);
            var intent = blocked ? default : keys.Read();
            s.Move = intent.Move;
            s.Jump = intent.Jump;
            s.Dive = intent.Shove;
            s.Ability = intent.Ability;
            s.Talons = intent.ShoveHeld || intent.Shove;
            s.Cry = intent.Grab;
            s.Sprint = intent.Sprint;
            s.Use = !blocked && (intent.Interact || GameSettings.Held(GameKey.Use));
            s.Home = !blocked && (LegacyKeys.Down(KeyCode.R) || GamePad.Pressed(GamePad.Down));
            s.Emote = intent.Emote;   // R967: Ctrl+1 .. (offline and on the PC that runs the yard the spawner plays it; YardNet asks it otherwise)
            s.Reel = intent.Reel;
            s.Safe = chess != null && chess.AtPlay;
            YardRide.Read(s, !blocked && !EmoteKeys.Blocked && !EmoteKeys.CtrlHeld && GameSettings.Pressed(GameKey.YardRide));
            // R1159 ②: the right button, when the snow is what it was pressed for (YardSnow.Aim.cs).
            s.Snow = (snow != null && snow.TakesRight(s.Cry)) || YardSnow.KeyForTest;
            if (orbit != null) { s.CamYaw = orbit.Yaw; s.Aim = orbit.AimForward; }
            if (spawner != null) { s.Start = spawner.StartPosition; s.StartRotation = spawner.StartRotation; }
        }

        /// <summary>Another player of the room is in the yard (YardNet): its pawn here, and where it starts.</summary>
        public YardSeat AddSeat(ulong id, RagdollPawn pawn, Vector3 start, Quaternion facing)
        {
            var seat = new YardSeat { Id = id, Pawn = pawn, Start = start, StartRotation = facing };
            CourtAppearance.Bind(pawn, false, id);
            seats.Add(seat);
            return seat;
        }

        public void RemoveSeat(YardSeat seat)
        {
            if (seat == null || seat.Local) return;
            if (seat.Ridden != null) seat.Ridden.Unseat();
            seat.Vehicle.Dispose();
            seats.Remove(seat);
        }

        public YardSeat SeatOf(RagdollPawn pawn)
        {
            if (pawn == null) return null;
            foreach (var s in seats) if (s.Pawn == pawn) return s;
            return null;
        }

        /// <summary>This pawn is on an eagle (the talons do not take it).</summary>
        public bool Rides(RagdollPawn pawn)
        {
            var s = SeatOf(pawn);
            return s != null && s.Mounted;
        }

        /// <summary>YardNet: another PC simulates the yard from now on (true), or this one does again.</summary>
        public void SetRemote(bool on)
        {
            if (Remote == on) return;
            Remote = on;
            foreach (var e in eagles) { if (on) e.NetGiveUp(); else e.NetTakeOver(); }
            if (on) return;
            // Taking over: a seat whose eagle no longer carries it is on foot.
            foreach (var s in seats)
            {
                if (s.Ridden == null || s.Ridden.Rider == s.Pawn) continue;
                if (s.Local) NetUnride(s, s.Ridden); else s.Ridden = null;
            }
        }

        /// <summary>On a PC that only draws: the simulating PC says this seat is on `eagle` / off it again.</summary>
        public void NetRide(YardSeat seat, YardEagle eagle)
        {
            if (seat == null) return;
            seat.Ridden = eagle;
            if (seat.Local) RideView(eagle);
        }

        public void NetUnride(YardSeat seat, YardEagle eagle)
        {
            if (seat == null || seat.Ridden != eagle) return;
            seat.Ridden = null;
            if (seat.Local) WalkView(Orbit != null ? Orbit.FlatForward : Vector3.forward);
        }

        // The local player's screen on an eagle (its keys off, the camera on the eagle) and on foot again.
        void RideView(YardEagle eagle)
        {
            if (spawner != null)
            {
                spawner.Driver?.SetCommand(default);
                spawner.enabled = false;
            }
            var pawn = Local.Pawn;
            if (Orbit != null && pawn != null) Orbit.Follow(eagle.transform, pawn.transform.root, Quaternion.Euler(0f, eagle.Perch.yaw, 0f) * Vector3.forward);
            PracticeYardHud.Riding = true;
        }

        void WalkView(Vector3 facing)
        {
            PracticeYardHud.Riding = false;
            PracticeYardHud.Current?.Hold(-1f, "");
            var pawn = Local.Pawn;
            if (pawn != null && Orbit != null) Orbit.Follow(pawn.Hips.transform, pawn.transform.root, facing);
        }

        /// <summary>A player's pawn gets on `eagle`. This PC's own: its keys off (the spawner off), the camera on the
        /// eagle. Another player's (on the PC that simulates the yard): its pawn stands still under the eagle's hold.</summary>
        public bool TakeRider(YardEagle eagle, YardSeat seat)
        {
            if (seat == null || seat.Mounted || seat.Pawn == null) return false;
            if (seat.Local && (spawner == null || !seat.Ready)) return false;
            seat.Ridden = eagle;
            if (seat.Local) RideView(eagle);
            else seat.Pawn.SetInput(default);
            return true;
        }

        /// <summary>The rider gets off `eagle`: put at `at` facing `facing` (null: where it is), or thrown with `launch`;
        /// its keys and the camera back.</summary>
        public void ReleaseRider(YardEagle eagle, YardSeat seat, Vector3? at, Vector3 facing, Vector3? launch)
        {
            if (seat == null || seat.Ridden != eagle) return;
            seat.Ridden = null;
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            var turn = Quaternion.LookRotation(facing.normalized, Vector3.up);
            var pawn = seat.Pawn;
            if (seat.Local)
            {
                PracticeYardHud.Riding = false;
                if (spawner == null) return;
                // The skill key (Use, the Pawn Rush skill) still held from getting off would fire the pawn's skill on its
                // first frame: the keys come back once it is let go (Update).
                if (GameSettings.Held(GameKey.Use)) keysWhenUseUp = true;
                else if (!Remote) spawner.enabled = true;
                if (at.HasValue) spawner.MoveTo(at.Value, turn);
                if (pawn != null && Orbit != null) Orbit.Follow(pawn.Hips.transform, pawn.transform.root, facing);
            }
            else if (at.HasValue && pawn != null)
            {
                var driver = pawn.GetComponent<RagdollDriver>();
                if (driver != null) driver.Teleport(at.Value, turn);
            }
            if (launch.HasValue && pawn != null) pawn.Launch(launch.Value);
        }

        // ------------------------------------------------------------------ giving back what every scene shares

        void StandDown()
        {
            foreach (var seat in seats) { seat.RideRequest = 0; seat.Vehicle.Dispose(); }
            if (physicsHeld)
            {
                physicsHeld = false;
                Time.fixedDeltaTime = savedStep;
                Physics.defaultSolverIterations = savedIterations;
                Physics.defaultSolverVelocityIterations = savedVelocityIterations;
            }
            if (skillsHeld)
            {
                skillsHeld = false;
                CourseSkills.PawnRush = false;
                CourseSkills.MatchKit = false;
            }
            if (widen != null && OrbitCamera.Widen == widen) { OrbitCamera.Widen = null; OrbitCamera.WidenEase = WidenEaseElse; }
            GiveCameraFloorBack();
            Debug.Log("[PracticeYard] 연습장을 떠나며 물리 설정과 폰 러시 이동을 돌려놓았습니다.");
        }

        void OnDestroy()
        {
            foreach (var seat in seats) seat.Vehicle.Dispose();
            PracticeYard.StandDown -= StandDown;
            keys?.Disable();
            if (Current == this) Current = null;
            PracticeYardHud.Riding = false;
            // Not stood down (the Editor's Play stopped, an unexpected scene load): give back only what the scene in charge
            // now has not set for itself.
            bool ours = SceneManager.GetActiveScene() == gameObject.scene;
            if (physicsHeld && (ours || FindAnyObjectByType<PhysicsProfile>() == null))
            {
                physicsHeld = false;
                Time.fixedDeltaTime = savedStep;
                Physics.defaultSolverIterations = savedIterations;
                Physics.defaultSolverVelocityIterations = savedVelocityIterations;
            }
            if (skillsHeld && ours) { skillsHeld = false; CourseSkills.PawnRush = false; CourseSkills.MatchKit = false; }
            if (widen != null && OrbitCamera.Widen == widen) { OrbitCamera.Widen = null; OrbitCamera.WidenEase = WidenEaseElse; }
            GiveCameraFloorBack();
            foreach (var m in made) if (m != null) Destroy(m);
        }

        // ------------------------------------------------------------------ for the automatic check (PracticeYardValidation)

        /// <summary>The yard gave back the shared settings (StandDown ran).</summary>
        public bool StoodDown => !physicsHeld && !skillsHeld;
    }
}
