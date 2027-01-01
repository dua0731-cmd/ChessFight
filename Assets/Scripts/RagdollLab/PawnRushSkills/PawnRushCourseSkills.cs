using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The Pawn Rush piece skills on Pawn Rush course 01 (R125), offline and online, as they are in the skill test
    /// scene (PawnRushSkillBed) but without its test tools: every pawn gets the skills (the design cooldowns, not the
    /// test bed's 2 s), the effects (design A) and the sounds, and the person at this PC sees the same skill key card
    /// at the bottom right. F is the skill key (the playtest and the match link send it as the skill press); the rook
    /// and the bishop aim on F and go on the left click. Every piece starts as a pawn; a station's single-use pad
    /// promotes it (StationPromotion, ChessFight.PawnRush).
    ///
    /// Made when a scene with the course loads (the course raises CourseSkills.PawnRush; this assembly cannot see the
    /// course's types). Online the match link tells it whose pawn is this PC's and that a hit stop may only hold the
    /// picture (the host's physics must not stop).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public sealed class PawnRushCourseSkills : MonoBehaviour
    {
        public static PawnRushCourseSkills Current { get; private set; }

        /// <summary>The round plays the skill system (R965; JY-skill-test-1127 merged into main, the user 2026-11-30: "개발자
        /// 스킬트리는 남겨놓되 방장만 열 수 있고, 방장만 각 기물의 스킬들을 자유롭게 넣었다 뺐다 할 수 있고 그게 모든 유저한테
        /// 적용돼. 오른쪽 패널에 치트들도 마찬가지"): every Pawn Rush round - the match's, the section and map tests offline -
        /// raises CourseSkills.SkillTree. It starts from the game's loadout (PawnRushLoadout.GameDefault: the 1st confirmed
        /// skills, two slots, no support, no ultimate), and in a room a player made its manager's last one is played over it
        /// (the match link, ReplaySaved); the developers' skill tree (F2) opens for that manager alone (offline: for the
        /// one playing), whose changes - every piece's slots, the options, the cheats - everyone plays. A random match has
        /// no manager for it: the game's loadout as it is. Off: the tutorial and the practice yard play the match's skills
        /// without the tree (<see cref="Kit"/>, R1043); anything else the skills as they were - the loadout 0, no skill tree,
        /// no hand feel, no edge guard. (Named for the skill test mode it came from, 11-26.)</summary>
        public static bool SkillTest => CourseSkills.SkillTree;

        /// <summary>R1232 (the user 12-30: "둘 다 막아주고"): this build lets a loadout be changed at all, as the F2 window it is
        /// changed in - a test build's. The Steam submission plays the game's loadout in every room: what a PC kept from the
        /// team's builds is not read, and no change is made or taken, whoever asks for it.</summary>
        public static bool LoadoutEdits => TestSwitch.Allowed(Debug.isDebugBuild);

        /// <summary>The course plays the skill system's skills and its skill bar: a Pawn Rush round (<see cref="SkillTest"/>),
        /// or the tutorial and the practice yard with the game's loadout and no skill tree (CourseSkills.MatchKit, R1043 -
        /// the user 12-09: "대기열 중 광장(연습장), 튜토리얼 맵에 적용되어있는 폰의 스킬은 예전 버전 스킬이야. 최신 버전으로 업데이트 해줘").</summary>
        public static bool Kit => CourseSkills.SkillTree || CourseSkills.MatchKit;

        /// <summary>The skills' numbers here: the design (v0.1 previz, D2) cooldowns, not the test bed's 2 s.</summary>
        public readonly PawnRushSkillParams skills = new PawnRushSkillParams { testCooldown = 0f };

        /// <summary>The Pawn Rush pieces' own movement (jump, gravity, lips and ledges; seoungtest 10-30). Sword Fight
        /// and the other modes keep the shared tuning. Shown in the Inspector during Play to try numbers live.</summary>
        public PawnRushPhysicsParams physics = new PawnRushPhysicsParams();

        PawnRushSkillFx fx;
        PawnRushSkillSfx sfx;
        PlaytestSpawner spawner;
        PawnRushSkillWindow window;
        // The loadout the course starts from: the skills as they were, the one this PC kept (offline), the game's (a match),
        // the game's without the skill tree (R1043: the tutorial, the practice yard).
        const int PlainLoadout = 0, KeptLoadout = 1, MatchLoadout = 2, KitLoadout = 3;
        int loadoutPreset = -1;
        bool loadoutPlus;   // R1257: the edition the loadout was read for (PawnRushPlus)
        System.Action<int, int> loadoutAsk;

        // ---- the developers' skill tree over a match (JY-skill-lab; the match link sets these) ----

        /// <summary>Set by the match link on a PC that does not run the skills: a change made in the skill tree is asked
        /// of the host with it (unset - offline, the host - the change is made here).</summary>
        public System.Action<int, int> LoadoutAsk
        {
            get => loadoutAsk;
            set
            {
                loadoutAsk = value;
                if (window != null) window.Send = value;
            }
        }

        /// <summary>Set by the match link: this PC may open the skill tree and change the loadout - the manager of a room a
        /// player made (R965: no one in a random match). Unset (offline): yes.</summary>
        public System.Func<bool> LoadoutManager { get; set; }

        /// <summary>R1149: the loadout being played began as this PC's own (offline: always). Not so for a player the room came to
        /// during the match, who plays on with the last manager's.</summary>
        public bool PlaysOwn { get; set; } = true;

        /// <summary>R1149: the course has taken the loadout a match begins with (Update: the game's; what is played over it before
        /// that would be lost).</summary>
        public bool PlaysMatch => loadoutPreset == MatchLoadout;

        /// <summary>Goes up with every change to the loadout made on this PC (the host sends it to everyone again).</summary>
        public int LoadoutVersion { get; private set; }

        bool Manager => LoadoutManager == null || LoadoutManager();

        /// <summary>The loadout changed on the PC that runs the skills: every skill under way and every cooldown start over.</summary>
        void OnLoadoutChanged()
        {
            foreach (var pawn in RagdollPawn.All)
                if (pawn != null && !pawn.NetworkPuppet) pawn.ResetSkill();
            LoadoutVersion++;
        }

        /// <summary>The host's (or offline): a change a player asked for (PawnRushLoadout.Apply's two numbers), if that
        /// player may make it - the room's manager (offline: the one playing) alone, since R965 (the user: "방장만 각 기물의
        /// 스킬들을 자유롭게 넣었다 뺐다 할 수 있고 그게 모든 유저한테 적용돼. 오른쪽 패널에 치트들도 마찬가지"): every piece's slots,
        /// the options and the cheats, the piece cheat for the manager's own piece. (From 11-27 to R965 each player had its
        /// own slots and the piece cheat was anyone's.)</summary>
        public bool EditLoadout(int op, int value, bool manager, RagdollPawn asker = null)
        {
            if (op == PawnRushLoadout.OpPrayPick) return SkillTest && asker != null && asker.PickPrayer(PawnRushPrayer.IdOf(value - 1));   // (R1251: any bishop's own)
            if (!SkillTest || !manager || !LoadoutEdits || op == PawnRushLoadout.OpHostOnly) return false;
            if (op == PawnRushLoadout.OpPiece) return ChangePiece(asker, value);
            if (!skills.loadout.Apply(op, value)) return false;
            if (PawnRushLoadout.PrayerOp(op)) LoadoutVersion++;   // (R1251: what the prayer draws from: no skill starts over)
            else OnLoadoutChanged();
            return true;
        }

        /// <summary>A client's: the host's loadout as it arrived.</summary>
        public void TakeLoadout(PawnRushLoadout from)
        {
            if (from != null && !skills.loadout.Same(from)) skills.loadout.CopyFrom(from);
        }

        /// <summary>The room manager's PC as its match begins (the match link): the loadout this PC kept in the skill tree,
        /// played over the game's as the changes it is from it - made here by the host, asked of the host by a client.</summary>
        public void ReplaySaved(System.Action<int, int> apply)
        {
            if (apply == null || !SkillTest) return;
            var kept = new PawnRushSkillParams { loadout = PawnRushFunHud.GameLoadout() };   // (12-05 fun test: the pawn's F the old step, PawnRushFunHud.cs; GameDefault with the switch off)
            PawnRushSkillWindow.LoadSaved(kept);
            var want = kept.loadout;
            var from = PawnRushFunHud.GameLoadout();
            if (want.system == PawnRushLoadout.Many) { if (want.slotCount != from.slotCount) apply(PawnRushLoadout.OpSlots, want.slotCount); }
            else apply(PawnRushLoadout.OpSystem, want.system);
            if (want.supportOn != from.supportOn) apply(PawnRushLoadout.OpSupport, want.supportOn ? 1 : 0);
            if (want.ultOn != from.ultOn) apply(PawnRushLoadout.OpUlt, want.ultOn ? 1 : 0);
            if (want.cooldownStep != from.cooldownStep) apply(PawnRushLoadout.OpCooldown, want.cooldownStep);
            if (want.unlockTiming != from.unlockTiming) apply(PawnRushLoadout.OpUnlock, want.unlockTiming);
            if (want.gaugeCheat != from.gaugeCheat) apply(PawnRushLoadout.OpGauge, want.gaugeCheat ? 1 : 0);
            for (int row = 0; row < PawnRushLoadout.Rows; row++)
                for (int k = 0; k < PawnRushLoadout.Slots; k++)
                    if (want.Raw(row, k) != from.Raw(row, k)) apply(row * PawnRushLoadout.Slots + k, want.Raw(row, k));
            // R1251, the prayer's: what is out of its draw (eight at a time), the one it always gives, whose list, how he prays.
            for (int i = 0; i < PawnRushLoadout.PrayOutParts; i++)
                if (((want.prayOut ^ from.prayOut) & (0xFF << (8 * i))) != 0) apply(PawnRushLoadout.PrayOutOp(i), (want.prayOut >> (8 * i)) & 0xFF);
            if (want.prayAlways != from.prayAlways) apply(PawnRushLoadout.OpPrayAlways, PawnRushPrayer.IndexOf(want.prayAlways) + 1);
            if (want.praySide != from.praySide) apply(PawnRushLoadout.OpPraySide, want.praySide);
            if (want.prayCrawl != from.prayCrawl) apply(PawnRushLoadout.OpPrayCrawl, want.prayCrawl ? 1 : 0);
            if (want.prayWay != from.prayWay) apply(PawnRushLoadout.OpPrayDraw, want.prayWay);
            Debug.Log("[PawnRush] 스킬트리: 방장이 지난번에 쓴 구성을 이번 판에 적용 (" + want.Encode() + ")");
        }

        /// <summary>The piece cheat ("기물 변경 - 폰/비숍/나이트/룩/퀸"): the asker's piece becomes this one at once.</summary>
        bool ChangePiece(RagdollPawn asker, int value)
        {
            // (Any piece the game has: the queen is the last of PieceKind, after the king - 2026-11-27, the user: "퀸은 이 기물로
            // 바꾸기 버튼이 안먹히던데?", it was refused as past the king.)
            if (asker == null || !ChessPieces.IsValid(value)) return false;
            var kind = (PieceKind)value;
            if (kind == PieceKind.King || asker.Piece == kind) return false;
            var driver = asker.GetComponent<RagdollDriver>();
            if (driver != null) driver.Promote(kind);
            else
            {
                asker.SetPiece(kind);
                asker.ResetSkill();
            }
            Debug.Log($"[PawnRush] 스킬트리: {PlayerLog.Pawn(asker.DisplayName, asker.Team)} → {ChessPieces.Name(kind)} (기물 변경)");
            return true;
        }

        // ---- the slots' unlocking (the user 11-26, Docs/Skills/PAWN_RUSH_SKILL_SET4.md 1.1: F at the first mini-game place, E at
        // the second; R, the third, with E) and its timing (R965, the options' "스킬 해금 타이밍": all at once, by the mini-games,
        // by the mini-games with the pawn's three, F from the start) ----

        /// <summary>The mini-games a team has cleared (0..3): the host's, sent with the loadout.</summary>
        public int TeamGames(int team) => team >= 0 && team < 2 ? Mathf.Clamp(gamesDone[team], 0, 3) : 0;

        /// <summary>A client's: the teams' mini-games as the host has them.</summary>
        public void TakeTeamGames(int games0, int games1)
        {
            gamesDone[0] = games0;
            gamesDone[1] = games1;
        }

        /// <summary>The normal slots closed for a pawn now (1 F, 2 E, 4 R): those of its piece its team has not cleared
        /// enough mini-games for (PawnRushLoadout.GamesToOpen).</summary>
        public int LocksFor(RagdollPawn pawn)
        {
            if (!SkillTest || pawn == null) return 0;
            var rules = skills.loadout;
            int games = TeamGames(pawn.Team), locks = 0;
            for (int k = 0; k < PawnRushLoadout.MaxNormal; k++)
                if (games < rules.GamesToOpen(pawn.Piece, k)) locks |= 1 << k;
            return locks;
        }

        string CardName(PieceKind piece)
        {
            var lo = skills.loadout;
            string names = "";
            for (int k = 0; k < lo.SlotCount; k++)
            {
                int id = lo.Skill(piece, k);
                if (id != 0) names += (names.Length > 0 ? ", " : "") + PawnRushSkillBook.Name(id);
            }
            return names.Length > 0 ? names : "스킬 없음";
        }

        string CardLine(PieceKind piece)
        {
            var lo = skills.loadout;
            for (int k = 0; k < lo.SlotCount; k++)
            {
                int id = lo.Skill(piece, k);
                if (id != 0) return PawnRushSkillBook.Card(id);
            }
            return "고를 수 있는 스킬이 없습니다";
        }

        // R1160: the skills one by one, with their pictures' names (the promotion cards).
        (string name, string file, string line)[] CardSkills(PieceKind piece)
        {
            var lo = skills.loadout;
            var rows = new List<(string, string, string)>();
            for (int k = 0; k < lo.SlotCount; k++)
            {
                int id = lo.Skill(piece, k);
                if (id == 0) continue;
                int from = PawnRushSkillIds.BaseOf(id);
                string file = PawnRushSkillBook.Stole(id) ? PawnRushSkillBook.StolePicture : PawnRushSkillFacts.IdName(id);
                rows.Add((PawnRushSkillBook.Name(id), from != id ? file + "|" + PawnRushSkillFacts.IdName(from) : file, PawnRushSkillBook.Card(id)));
            }
            return rows.ToArray();
        }

        /// <summary>The pawn played at this PC (set by the online link; offline it is the playtest's).</summary>
        public RagdollPawn Local { get; set; }

        /// <summary>Online: a hit stop holds only the two pieces' picture on each screen (D-S2).</summary>
        public bool Online
        {
            get => fx != null && fx.OnlineOverride;
            set { if (fx != null) fx.OnlineOverride = value; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            Attach(SceneManager.GetActiveScene());
        }

        static void OnScene(Scene scene, LoadSceneMode mode) => Attach(scene);

        static void Attach(Scene scene)
        {
            if (!CourseSkills.PawnRush || Current != null || !scene.IsValid()) return;
            // The course's own scene (it has the playtest spawner), not whatever loads while the course is going.
            bool course = false;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<PlaytestSpawner>(true) != null) { course = true; break; }
            if (!course) return;
            var go = new GameObject("Pawn Rush skills (course)");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<PawnRushCourseSkills>();
        }

        void Awake()
        {
            Current = this;
            RagdollPawn.ResetTeamGauges();   // JY-skill-lab: the teams' ultimate gauges start empty with the round
            ChessFight.Gameplay.CourseSkills.MiniGameDone += OnMiniGameDone;   // the set 2안-a's endgame shapes
            fx = gameObject.AddComponent<PawnRushSkillFx>();
            fx.ParamsOverride = skills;
            fx.ViewerOverride = () => Viewer;
            // R1227 (the user 2026-12-29: "지금이 좋아 이제 기물도감 인게임 모든 씬에서 적용 시켜줘"): the skills drawn and heard for real.
            fx.RealSet = true;
            // R1251: the bishop's prayer: what its results leave in the match, the view from the sky and the corner window.
            gameObject.AddComponent<PrayerThings>();
            gameObject.AddComponent<RookBlocks>();   // R1260: the rook's stone blocks
            var sky = gameObject.AddComponent<PrayerSky>();
            sky.Viewer = () => Viewer;
            sky.Params = () => skills;
            PawnRushRealStone.Warm();   // (a tenth of a second's painting: here, not as the first wall goes up)
            sfx = gameObject.AddComponent<PawnRushSkillSfx>();
            gameObject.AddComponent<PawnRushStepSfx>();   // R652: footsteps, timed on every PC from what it sees
            gameObject.AddComponent<PawnRushClimbSfx>();  // R1020: the climbing taps, between the climb's start and end
            // JY-skill-lab: the 2.0 skill plan prototypes' lines and rings (plan 1-나, RagdollPawn.SkillPlans.cs).
            var marks = gameObject.AddComponent<PawnRushPlanMarks>();
            marks.Viewer = () => Viewer;
            // JY-skill-lab: the developers' skill tree - under the skill system (R965: every Pawn Rush round) for the room's
            // manager alone (offline: the one playing), who changes everything in it for everyone; the match link carries it.
            window = gameObject.AddComponent<PawnRushSkillWindow>();
            window.Skills = skills;
            window.OwnCursor = true;
            // 2026-11-27 (the user: "스킬트리 키는 f1~f4중 빈 것으로, esc를 눌러 나갈 수 있도록"): F2 (F1 is the flight cheat,
            // F3 the network box, F4 the free camera; F2 was only the library section's fly camera, which leaves it to the
            // skill test: RoyalLibraryFlyCam.KeyTaken), and Esc closes it.
            window.toggleKey = KeyCode.F2;
            window.KeyName = CourseKey;
            window.Apply = (op, value) => EditLoadout(op, value, Manager, Viewer);
            window.MyPiece = () => Viewer != null ? Viewer.Piece : PieceKind.Pawn;
            window.Me = () => SkillTest ? Viewer : null;   // (R1251: the prayer's results, picked by click)
            window.MyTeam = () => Viewer != null ? Viewer.Team : Teams.White;
            window.CanEdit = op => SkillTest && Manager && op != PawnRushLoadout.OpHostOnly;
            window.LockedNote = op => "스킬트리는 방장만 바꿀 수 있어요";
            window.ShowLock = () => false;
            window.Manager = () => Manager;
            // (R965: closed to everyone but the room's manager - "방장만 열 수 있고".)
            window.Blocked = () => !SkillTest || !Manager || !LoadoutEdits || ChessFight.Game.LoadingScreenView.Showing;
            window.KeepsOwn = true;
            window.Changed = OnLoadoutChanged;
            window.Send = loadoutAsk;
            // The promotion cards name the skills in the piece's slots (the plain round: their own names, as on main).
            PawnRushPromotion.NameNow = piece => Kit ? CardName(piece) : null;
            PawnRushPromotion.LineNow = piece => Kit ? CardLine(piece) : null;
            PawnRushPromotion.SkillsNow = piece => Kit ? CardSkills(piece) : null;
            spawner = FindFirstObjectByType<PlaytestSpawner>(FindObjectsInactive.Include);
            // 2026-11-27: the skill test's stamina is a ring beside this player's piece, as in the skill lab (StaminaHud;
            // the match's bar at the bottom gives its place to the skill bar there).
            // 2026-11-27: the match's camera in close over the shoulder while this player aims the holy sword.
            ChessFight.Game.OrbitCamera.AimShare = AimShare;
            staminaRing = gameObject.AddComponent<StaminaHud>();
            // QA 24 (2026-12-09: "스테미너 바 업데이트된게 반영되지 않았음"): a match (Local set by the match link) shows R1010's
            // bar (MatchStaminaBar) instead; the ring stays for the offline skill tests.
            staminaRing.Single = () => SkillTest && Local == null ? Viewer : null;
            staminaRing.SingleCam = () => Camera.main;
            gameObject.AddComponent<PawnRushFunHudView>().Setup(fx, () => Viewer, skills);   // 12-05 fun test: the incoming arrow, "?", "쿵!" (PawnRushFunHudView.cs)
            // R1052 (the 12-09 build test: every PC froze 0.13-0.32 s together early in each round): behind a round's loading
            // screen, what the skills make and draw the first time is made and drawn once (PawnRushPrewarm.cs). Not in the
            // offline tests (no loading screen) or the practice yard (its match kit is not SkillTest).
            if (ChessFight.Game.LoadingScreenView.Showing && SkillTest && GetComponent<PawnRushPrewarm>() == null)
                gameObject.AddComponent<PawnRushPrewarm>();
        }

        StaminaHud staminaRing;

        /// <summary>This player aims the holy sword now (held, the left click down here): the camera comes in. R1250: and while the bishop
        /// aims and swings its rope.</summary>
        float AimShare(Transform followed)
        {
            var me = Viewer;
            if (me != null && me.RopeAiming && (window == null || !window.Open)) return 1f;
            if (me != null && me.RookBuilding && (window == null || !window.Open)) return RookBuildFeel.CameraIn;   // R1260: the rook's builder
            if (!SkillTest || me == null || !me.JySwordHolding || (window != null && window.Open)) return 0f;
            return ChessFight.Game.GameSettings.Held(ChessFight.Game.GameKey.Shove) ? 1f : 0f;
        }

        // JY-skill-lab (the set 2안-a, Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6.9: "미니게임 2가 끝나면 엔드게임 모양"): how many
        // mini-games each team has cleared; at its second, every piece of the team plays its endgame shapes.
        readonly int[] gamesDone = new int[2];

        void OnMiniGameDone(int team)
        {
            if (team < 0 || team > 1) return;
            gamesDone[team]++;
            if (gamesDone[team] != 2) return;
            foreach (var pawn in RagdollPawn.All)
                if (pawn != null && pawn.Team == team) pawn.ShapeStage = 2;
            Debug.Log($"[PawnRush] {ChessFight.Gameplay.Teams.Name(team)}팀 미니게임 2 끝 — 2안 스킬이 엔드게임 모양으로");
        }

        void OnDestroy()
        {
            ChessFight.Gameplay.CourseSkills.MiniGameDone -= OnMiniGameDone;
            ChessFight.Game.LegacyMoveInputSource.SkillTestKeys = false;
            ChessFight.Gameplay.RoyalLibraryFlyCam.KeyTaken = false;
            if (ChessFight.Game.OrbitCamera.AimShare == (System.Func<Transform, float>)AimShare) ChessFight.Game.OrbitCamera.AimShare = null;
            if (Current != this) return;
            Current = null;
            PawnRushPromotion.NameNow = PawnRushPromotion.LineNow = null;
            PawnRushPromotion.SkillsNow = null;
        }

        /// <summary>The key of a slot as the settings bind it: 기물 스킬 (Use), then 두 번째 스킬 (Skill). The third slot (the
        /// queen's R, JY-skill-lab's kits' second version) has no key on the course (R is main's way back when stuck, R786),
        /// and neither has the ultimate's since main's R786 took Q (Skill2) out of the settings.</summary>
        internal static string CourseKey(int slot) =>
            slot == 2 ? (SkillTest ? "R" : "R (아직 코스 없음)")
            : slot == PawnRushLoadout.UltSlot ? (SkillTest ? "Q" : "Q (코스에 키 없음)")
            : ChessFight.Game.GameSettings.KeyCap(slot == 0 ? ChessFight.Game.GameKey.Use : ChessFight.Game.GameKey.Skill);

        RagdollPawn Viewer
        {
            get
            {
                if (Local != null) return Local;
                return spawner != null && spawner.Driver is RagdollDriver driver ? driver.Pawn : null;
            }
        }

        void Update()
        {
            if (!CourseSkills.PawnRush)
            {
                Destroy(gameObject);
                return;
            }
            // R965: the skill system starts offline from the loadout this PC last made in the skill tree (the game's when it
            // made none), in a match from the game's (the host's reaches the others over the match link and replaces theirs;
            // a room's manager plays its own over it, ReplaySaved), with the skill lab's hand feel and edge guard; a course
            // without it (the tutorial, the practice yard) plays the skills as they were. (Looked at every frame: the match
            // link hooks in a moment after the course is up.) R1043: the tutorial and the practice yard play the game's loadout
            // as a random match does (GameDefault, not the fun test's), with the hand feel and the edge guard, no skill tree.
            int start = SkillTest ? (LoadoutManager != null ? MatchLoadout : KeptLoadout) : CourseSkills.MatchKit ? KitLoadout : PlainLoadout;
            PawnRushFunNumbers.Follow(skills, SkillTest);   // (12-05 fun test: the trial numbers while the switch is on, PawnRushFunNumbers.cs)
            if (start != loadoutPreset || PawnRushPlus.On != loadoutPlus)
            {
                loadoutPreset = start;
                loadoutPlus = PawnRushPlus.On;
                if (start == KeptLoadout) PawnRushSkillWindow.LoadSaved(skills);
                else if (start == MatchLoadout) skills.loadout.CopyFrom(PawnRushFunHud.GameLoadout());   // (12-05 fun test: GameDefault, the pawn's F the old step while it plays)
                else
                {
                    skills.loadout.CopyFrom(start == KitLoadout ? PawnRushLoadout.GameDefault() : PawnRushLoadout.Preset(0));
                    if (window != null && window.Open) window.Toggle();
                }
                skills.loadout.hostOnly = start != PlainLoadout;
                skills.feel = skills.basicEdgeSafe = start != PlainLoadout;
                OnLoadoutChanged();
                if ((start == MatchLoadout || start == KeptLoadout) && loadoutAsk == null) PawnRushFunNumbers.Announce(start == MatchLoadout ? "match, host" : "offline");   // (12-05 fun test: the one [FunTest] line)
            }
            // 2026-11-27: the skill test's keys (Q the ultimate's, R the third slot's) and F2 (the skill tree's, not the
            // library's fly camera).
            ChessFight.Game.LegacyMoveInputSource.SkillTestKeys = SkillTest;
            ChessFight.Gameplay.RoyalLibraryFlyCam.KeyTaken = SkillTest;
            PawnRushSkillBar.Tick(Kit && !ChessFight.Game.LoadingScreenView.Showing);
            foreach (var pawn in RagdollPawn.All)
            {
                if (pawn == null) continue;
                if (pawn.PawnRushSkills == null) pawn.PawnRushSkills = skills;
                if (pawn.PawnRushPhysics == null) pawn.PawnRushPhysics = physics;
                // The slots not open yet (the unlock timing).
                pawn.SkillSlotLocks = LocksFor(pawn);
                // The gauge cheat (the room's option, on by default): the host keeps the gauge full, filling it again as
                // soon as an ultimate is over (the game's once-a-match rule does not hold it back).
                if (SkillTest && skills.loadout.gaugeCheat && !pawn.NetworkPuppet && pawn.HasUltimate && !pawn.UltReady && !pawn.UltUnderWay)
                    pawn.FillGauge();
            }
            Mash();
        }

        // 2026-11-25 (the tutorial's struggle feel, then user "이건 실제 인게임에서도 플레이어들끼리 작동이 되야해 단 플레이
        // 연타 같은 건 자기 화면에만 나타나게"): each struggle click of this PC's own pawn while it is held - the key the
        // struggle reads (GameKey.Shove, the left click), pressed here, so a client hears it at once without waiting for
        // the host - is a '탁' (PawnRushSkillSfx.PlayMash) and a short judder of this PC's view (0.06 m and 0.6°, gone in
        // 0.14 s; a skill hit is 0.1 - 0.2 over 0.2 - 0.3 s). Nothing is sent: the other players do not hear or feel it.
        const float MashShake = .06f, MashShakeFor = .14f;

        /// <summary>This PC's own view judders, as a struggle click makes it (R1159: a snowball in the practice yard, YardSnow).</summary>
        public void ShakeView(float amplitude, float seconds)
        {
            if (fx != null) fx.ShakeView(amplitude, seconds);
        }

        void Mash()
        {
            var me = Viewer;
            if (me == null || !me.BeingHeld || me.State == PawnState.Ragdoll) return;
            // R1166: while the chat is open the pawn does not struggle, so the click makes no sound of it either.
            if (ChessFight.Game.GameMenu.IsOpen || ChessFight.Game.SettingsWindow.IsOpen || ChessFight.Game.ChatBox.KeysHeld) return;
            if (!ChessFight.Game.GameSettings.Pressed(ChessFight.Game.GameKey.Shove)) return;
            if (sfx != null) sfx.PlayMash(me.Hips.position);
            if (fx != null) fx.ShakeView(MashShake, MashShakeFor);
        }

        /// <summary>The skill key card at the bottom right, in the same colours as the skill test bed's (PawnRushSkillFx.SkillCard,
        /// the board look). Not while the entrance screen still covers the course (R148: it showed through at 100 %).</summary>
        void OnGUI()
        {
            if (ChessFight.Game.LoadingScreenView.Showing) return;
            if (ChessFight.Game.SettingsWindow.IsOpen) return;     // OnGUI draws over the settings window's canvas (user 11-23)
            var me = Viewer;
            if (me == null || me.PawnRushSkills == null || me.Piece == PieceKind.King) return;
            if (Kit)
            {
                // 2026-11-27: the skill bar at the bottom centre, F7 its sheet (PawnRushSkillBar). R1043: the tutorial's and
                // the practice yard's too (the match's skills there).
                PawnRushSkillBar.Draw(me, CourseKey, skills);
                return;
            }
            bool running = me.SkillStage != SkillStage.None, ready = !running && me.SkillCooldown <= 0f;
            // R674: the keys as the settings window has them bound (F and the left click unless rebound).
            string key = ChessFight.Game.GameSettings.KeyCap(ChessFight.Game.GameKey.Use);
            string click = ChessFight.Game.GameSettings.KeyCap(ChessFight.Game.GameKey.Shove);
            string how = me.Piece == PieceKind.Rook || me.Piece == PieceKind.Bishop ? Loc.F("{0} 조준 → {1}", key, click) : Loc.F("{0} 사용", key);
            if (me.Piece == PieceKind.Pawn) how += ", " + Loc.T("승격 발판에 서서 승격");
            PawnRushSkillFx.SkillCard(SkillKeyCard.Slot(0), key, Loc.T(ChessPieces.Name(me.Piece)) + ": " + Loc.T(RagdollPawn.SkillName(me.Piece)),
                SkillKeyCard.Line(running ? PawnRushSkillBed.StageName(me) : null, me.SkillCooldown, how), me.Piece,
                ready || running, me.SkillCooldownTotal > 0f ? me.SkillCooldown / me.SkillCooldownTotal : 0f);
        }
    }
}
