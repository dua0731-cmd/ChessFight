using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The Sword Fight prototype match (R149; spec "소드 파이트 프로토타입 구현 명세 v1.0 — 떨어뜨리고 빼앗기",
    /// Docs/GameModes/SwordFight/PROTOTYPE.md). SwordFightGame adds it in the match scene (the lobby's, or played alone in
    /// the editor); the skill test scene keeps its bed instead. The rules are Core's <see cref="SwordMatchRules"/>: pick a
    /// piece (15 s) → 3·2·1 → play: every fall is a point for the other side, ten wins, at 4:00 the higher score wins,
    /// a tie is sudden death (60 s more is a draw). A fallen piece comes back a pawn after 3 s; a pawn whose hit made an
    /// enemy piece fall takes that piece. From 2:00 a ghost piece erases squares every 30 s.
    /// <list type="bullet">
    /// <item>The host runs the rules (this PC offline). Online (the lobby's room, LabNetLink with SteamMatchLabLink) its
    /// state goes to every client as text ten times a second (<see cref="WireText"/>, <see cref="ApplyRemote"/>); the
    /// clients' screens read only that and the bodies. The squares erased come from the seed and the clock on every PC.</item>
    /// <item>The fighters carry the piece skills (F, E) of the skill test scene with the plan's cooldowns, the pawn's F
    /// is its first two steps, the king's guard takes swords only, the sword is the click cut only.</item>
    /// </list>
    /// The HUD, the board's pictures and the development keys are this class's other files.
    /// </summary>
    [DefaultExecutionOrder(200)]   // after the player's camera (LabCamera, 150): the wide shots and the shake
    public sealed partial class SwordFightMatch : MonoBehaviour
    {
        public SwordFightSkillParams skills = new SwordFightSkillParams { testCooldown = 0f };
        public SwordFightEdgeParams edge = new SwordFightEdgeParams { testCooldown = 0f };
        [Tooltip("칸 크기 (m): 3 대 3까지")]
        public float cellSize = 2f;
        [Tooltip("칸 크기 (m): 한 팀 4명 이상 (명세 §5)")]
        public float bigCellSize = 2.5f;
        public SwordMatchSettings settings = new SwordMatchSettings();

        SwordFightGame game;
        SwordFightEdgeFloor floor;
        SwordMatchRules rules;
        SwordMatchState view = new SwordMatchState();
        float viewAt;               // when a client's view arrived (realtime)
        bool viewHeard;             // R504: a text from the current host is in view (SwordMatchWire.Older)
        bool slowing;
        float slowUntil;
        bool overReported;

        public float Cell { get; private set; }
        public SwordPhase Phase => view.Phase;
        public int White => view.White;
        public int Black => view.Black;
        public bool Finished => view.Phase == SwordPhase.Result;
        /// <summary>The match clock now: the host's rules, a client's view moved on since it arrived (R504: by no more
        /// than SwordMatchState.MoveOnLimit, so a silent host's clock stands still).</summary>
        public double Clock => Authority ? rules.Clock : view.ClockAfter(Time.realtimeSinceStartup - viewAt);
        public double PhaseTime => Authority ? rules.PhaseTime : view.PhaseTimeAfter(Time.realtimeSinceStartup - viewAt);
        public float Remaining => view.Phase == SwordPhase.Pick || view.Phase == SwordPhase.Countdown ? (float)settings.Duration
            : Mathf.Max(0f, (float)(settings.Duration - Clock));
        bool Authority => game != null && game.Authority && rules != null;
<<<<<<< HEAD
=======

        /// <summary>R624: in a lobby match the pieces were picked on the entrance screen (SwordPickDraft, set by
        /// LabNetLink.Sword): the host holds the pick until the shared start (<see cref="StartHeld"/>), then gives every
        /// fighter its piece and goes straight to 3·2·1. The scene's pick cards never show then. Null offline and in the
        /// lab rooms: the scene's own 15 s pick runs as before.</summary>
        public System.Func<Dictionary<ulong, PieceKind>> PresetPicks;
        public System.Func<bool> StartHeld;
        bool PicksBefore => PresetPicks != null;
        /// <summary>R645: a lobby match opens on the camera's flight round the map (FlySeconds) before 3·2·1; the entrance
        /// screen's music carries on over it (SwordMusicCarry) and fades as the count starts.</summary>
        public const float FlySeconds = 6.5f;
        public float IntroSeconds => PicksBefore ? FlySeconds : 0f;
        /// <summary>R645 (사용자 "카메라 무빙 할 때 이름이 뜨고 … 초기 상태에서 이상해"): the held pick before it (the
        /// screen gone, the shared start not yet in, or a client still without the host's countdown) counts as the
        /// flight's first frame, so the camera waits at the flight's start rather than circling for the scene's own pick.</summary>
        public bool Flying => PicksBefore && (view.Phase == SwordPhase.Pick || (view.Phase == SwordPhase.Countdown && PhaseTime < IntroSeconds));
        /// <summary>Seconds into the flight (0 while the pick is still held).</summary>
        public float FlyTime => view.Phase == SwordPhase.Countdown ? (float)PhaseTime : 0f;
        /// <summary>Seconds into 3·2·1 (below 0 during the flight).</summary>
        public double CountTime => PhaseTime - IntroSeconds;
        // When the held pick began (realtime, -1 not yet): a start that never comes stops holding after MaxHold.
        float heldSince = -1f;
        const float MaxHold = 90f;
>>>>>>> main
        static bool Live(SwordPhase p) => p == SwordPhase.Playing || p == SwordPhase.SuddenDeath;

        void Awake()
        {
            game = GetComponent<SwordFightGame>();
            if (GetComponent<SwordFightSkillFx>() == null) gameObject.AddComponent<SwordFightSkillFx>();
            if (GetComponent<SwordFightSkillSfx>() == null) gameObject.AddComponent<SwordFightSkillSfx>();
<<<<<<< HEAD
=======
            // R813: the click cut's feel, one block in Player.log when the match ends (what this PC saw).
            if (GetComponent<SwordFightFeelLog>() == null) gameObject.AddComponent<SwordFightFeelLog>();
>>>>>>> main
            floor = GetComponent<SwordFightEdgeFloor>();
            if (floor == null) floor = gameObject.AddComponent<SwordFightEdgeFloor>();
            SwordFightSkills.GuardTakesSwordOnly = true;
            SwordFightSkills.PawnSteps = true;
            SizeBoard(cellSize);
            game.PieceRequest = OnPieceRequest;
            NewRules();
        }

        void OnEnable()
        {
            SwordFightPawn.Struck += OnStruck;
<<<<<<< HEAD
            SwordFightSkills.Fx += OnSkillFx;
=======
            SwordFightPawn.Cut += OnCutMark;   // R808 (SwordFightMatch.Hud.cs)
            SwordFightSkills.Fx += OnSkillFx;
            SwordFightSkills.Fx += OnRecordSkill;   // R742 (SwordFightMatch.Hud.cs)
>>>>>>> main
            SwordFightEdgeFloor.KnockedLoose += OnKnockedLoose;
        }

        void OnDisable()
        {
            SwordFightPawn.Struck -= OnStruck;
<<<<<<< HEAD
            SwordFightSkills.Fx -= OnSkillFx;
=======
            SwordFightPawn.Cut -= OnCutMark;
            SwordFightSkills.Fx -= OnSkillFx;
            SwordFightSkills.Fx -= OnRecordSkill;
>>>>>>> main
            SwordFightEdgeFloor.KnockedLoose -= OnKnockedLoose;
        }

        void OnDestroy()
        {
            SwordFightSkills.GuardTakesSwordOnly = false;
            SwordFightSkills.PawnSteps = false;
            SwordFightGame.InputLocked = false;
<<<<<<< HEAD
=======
            ChessFight.Game.SwordMusicCarry.Release();
            MatchNameplate.Hidden = false;
>>>>>>> main
            if (slowing) Time.timeScale = 1f;
            DestroyBoardPictures();
        }

        // ---------------------------------------------------------------- the round's start and its owners

        void NewRules()
        {
            rules = new SwordMatchRules(Random.Range(1, int.MaxValue), settings);
            view = rules.State();
            overReported = false;
<<<<<<< HEAD
=======
            heldSince = -1f;
>>>>>>> main
            ResetBoard();
        }

        /// <summary>The round starts again (SwordFightGame.ResetRound: an online match starting or ending). A client keeps
        /// no rules: it waits for the host's state.</summary>
        public void Restart()
        {
            NewRules();
            if (game.Networked && !game.Authority) { rules = null; view = new SwordMatchState(); }
            else foreach (var f in game.Fighters.Values) if (f != null) rules.Add(f.Id, f.Pawn.Team);
            if (slowing) { Time.timeScale = 1f; slowing = false; }
        }

        /// <summary>This PC became the host mid-match (HOST.md): the rules go on from the last state the old host sent.</summary>
        public void TakeOver()
        {
            var last = view;
            rules = new SwordMatchRules(last.Seed != 0 ? last.Seed : Random.Range(1, int.MaxValue), settings);
            foreach (var f in game.Fighters.Values) if (f != null) rules.Add(f.Id, f.Pawn.Team);
            // R504: the clocks as this screen showed them (moved on since the text arrived), not back at the text's time.
            rules.Restore(last, Time.realtimeSinceStartup - viewAt);
            foreach (var s in last.Fighters)
            {
                var r = rules.Get(s.Id);
                if (r == null) continue;
                r.Piece = s.Piece;
                r.Picked = s.Picked;
                r.Alive = s.Alive;
                r.SpawnCell = s.SpawnCell;
                if (!s.Alive) r.RespawnAt = rules.Time + s.Respawn;
            }
            overReported = last.Phase == SwordPhase.Result;
            // R502: then who is out, and each piece, as the bodies show them (LabNetLink has put the newest sword frame
            // and pose on them): the text can be up to a tenth of a second older, and a fall in that gap left a piece
            // the rules took for alive out for good (FixedUpdate respawns only bodies that are out and rules that agree).
<<<<<<< HEAD
            var phase = rules.Phase;
            foreach (var f in game.Fighters.Values)
                if (f != null) rules.Adopt(f.Id, f.Alive, f.Pawn.Piece, f.RespawnSeconds);
            // The tenth point may have been one of them: the result as the old host would have shown it.
            if (rules.Phase != phase) EnterPhase(rules.Phase);
=======
            foreach (var f in game.Fighters.Values)
                if (f != null) rules.Adopt(f.Id, f.Alive, f.Pawn.Piece, f.RespawnSeconds);
            // The tenth point may have been one of them: the result as the old host would have shown it. (R683: asked
            // of the rules, like every other step. A result the old host had already shown is not entered again here:
            // this PC saw it as a client, and the room hears of it from the session - SteamSession.ChangeHost.)
            EnterNewPhases();
>>>>>>> main
        }

        /// <summary>A fighter came into the match (SwordFightGame.Add).</summary>
        public void Joined(SwordFightPawn f)
        {
            if (rules != null && (game == null || game.Authority)) rules.Add(f.Id, f.Pawn.Team);
<<<<<<< HEAD
            if (Cell > 0f && TeamSize() >= 4 && !Mathf.Approximately(Cell, bigCellSize) && view.Phase == SwordPhase.Pick) SizeBoard(bigCellSize);
        }

=======
            // R655: only the host (or an offline round) chooses the board; a client builds the one the host's state says.
            if (ClientBoard) return;
            if (Cell > 0f && TeamSize() >= 4 && !Mathf.Approximately(Cell, bigCellSize) && view.Phase == SwordPhase.Pick) SizeBoard(bigCellSize);
        }

        /// <summary>R655: an online client: its board's size comes from the host (SwordMatchState.Cell).</summary>
        bool ClientBoard => game != null && game.Networked && !game.Authority;

>>>>>>> main
        public void Left(ulong id) => rules?.Remove(id);

        int TeamSize()
        {
            int w = 0, b = 0;
            foreach (var f in game.Fighters.Values) if (f != null) { if (f.Pawn.Team == 0) w++; else b++; }
            return Mathf.Max(w, b);
        }

        // ---------------------------------------------------------------- where pieces stand

        public Vector3 CellCentre(int cell)
        {
            SwordBoard.Centre(cell, Cell, out double x, out double z);
            return new Vector3((float)x, floor != null && floor.Found ? floor.Top : 0f, (float)z);
        }

        public Rect CellRect(int cell)
        {
            float x0 = (SwordBoard.X(cell) - SwordBoard.Size / 2) * Cell, z0 = (SwordBoard.Y(cell) - SwordBoard.Size / 2) * Cell;
            return new Rect(x0, z0, Cell, Cell);
        }

        public Vector3 StartPoint(int team, int slot) => CellCentre(SwordBoard.StartCell(team, slot));

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (game == null) return;
            // Every fighter carries the piece skills (as the skill test bed gives them).
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f.Skills != null) continue;
                f.gameObject.AddComponent<SwordFightSkills>().Init(f, skills, edge);
            }
<<<<<<< HEAD
            if (Authority) view = HostView();
            var phase = view.Phase;
            SwordFightGame.InputLocked = phase == SwordPhase.Pick || phase == SwordPhase.Countdown || phase == SwordPhase.Result;
            // The pick and the result want the mouse for their buttons.
            game.UiWantsCursor = phase == SwordPhase.Pick || phase == SwordPhase.Result;
=======
            settings.IntroSeconds = IntroSeconds;
            if (Authority) view = HostView();
            var phase = view.Phase;
            // R645: the entrance screen's music lasts until the flight is over (or the pick is over without one)
            if (phase != SwordPhase.Pick && !Flying) ChessFight.Game.SwordMusicCarry.Release();
            MatchNameplate.Hidden = Flying;
            SwordFightGame.InputLocked = phase == SwordPhase.Pick || phase == SwordPhase.Countdown || phase == SwordPhase.Result;
            // The pick and the result want the mouse for their buttons (R624: not a pick made on the entrance screen).
            game.UiWantsCursor = (phase == SwordPhase.Pick && !PicksBefore) || phase == SwordPhase.Result;
>>>>>>> main

            var me = game.Local;
            if (me != null && me.Skills != null)
            {
                if (game.CameraRig != null) me.Skills.SetAimCamera(game.CameraRig.Cam);
                // F starts the aim (the pawn's steps, the king's guard), the left click uses it, the right click calls it
                // off, E is the edge skill. A client's presses go to the host (LabNetLink.Sword.cs reads them).
                if (!LabNetLink.SwordClient && game.KeysFree && !SwordFightGame.InputLocked)
                {
<<<<<<< HEAD
                    if (Input.GetKeyDown(KeyCode.F)) me.Skills.PressKey();
=======
                    // R674: F is the settings' 기물 스킬 key (GameKey.Use), as in Pawn Rush.
                    if (GameSettings.Pressed(GameKey.Use)) me.Skills.PressKey();
>>>>>>> main
                    if (GameSettings.Pressed(GameKey.Grab)) me.Skills.CancelAim();
                    if (GameSettings.Pressed(GameKey.Skill)) me.Skills.PressEdge();
                }
                // R236: the bishop picks his diagonal while E is held (let go: he goes).
                if (!LabNetLink.SwordClient) me.Skills.HoldEdge(game.KeysFree && !SwordFightGame.InputLocked && GameSettings.Held(GameKey.Skill));
            }
<<<<<<< HEAD
            if (phase == SwordPhase.Pick) PickKeys();
=======
            if (phase == SwordPhase.Pick && !PicksBefore) PickKeys();
>>>>>>> main
            DevKeys();
            if (slowing && Time.realtimeSinceStartup >= slowUntil) { Time.timeScale = 1f; slowing = false; }
            StepBoard(Clock, view.Seed);
            StepPictures();
            StepFeed();
            StepClockSound();
        }

        SwordMatchState HostView()
        {
            var s = rules.State();
<<<<<<< HEAD
=======
            s.Cell = Cell;   // R655: the clients build this board
>>>>>>> main
            for (int i = 0; i < s.Fighters.Count; i++)
            {
                var v = s.Fighters[i];
                if (game.Fighters.TryGetValue(v.Id, out var f) && f != null && f.Skills != null)
                    v.EReady = v.Alive && v.Piece != PieceKind.Pawn && f.Skills.EdgeCooldown <= 0f && f.Skills.EdgeStage == SfEdge.None;
                s.Fighters[i] = v;
            }
            return s;
        }

        void FixedUpdate()
        {
            if (!Authority) return;
            float dt = Time.fixedDeltaTime;
<<<<<<< HEAD
            // Dummies pick at once.
            if (rules.Phase == SwordPhase.Pick)
=======
            // R624: picked on the entrance screen: wait for the shared start, then everyone takes their piece.
            bool hold = false;
            if (rules.Phase == SwordPhase.Pick && PicksBefore)
            {
                if (heldSince < 0f) heldSince = Time.realtimeSinceStartup;
                hold = StartHeld != null && StartHeld() && Time.realtimeSinceStartup - heldSince < MaxHold;
                if (!hold) TakePresetPicks();
            }
            // Dummies pick at once.
            else if (rules.Phase == SwordPhase.Pick)
>>>>>>> main
                foreach (var f in game.Fighters.Values)
                {
                    if (f == null || !f.Bot) continue;
                    var r = rules.Get(f.Id);
                    if (r == null || r.Picked) continue;
                    foreach (var p in SwordMatchRules.Pickable) if (rules.Pick(f.Id, p)) break;
                }
<<<<<<< HEAD
            var before = rules.Phase;
            rules.Advance(dt);
            if (rules.Phase != before) EnterPhase(rules.Phase);
=======
            if (!hold) rules.Advance(dt);
            EnterNewPhases();
>>>>>>> main
            foreach (var f in game.Fighters.Values)
            {
                if (f == null) continue;
                bool fell = f.Alive && (f.Pawn.Hips.position.y < floor.Top - 3f || !f.Pawn.IsFinite());
                if (fell)
                {
                    if (rules.Live) RingOut(f);
                    // Off the board before or after play: back on its square.
                    else if (rules.Phase != SwordPhase.Result) Place(f, StartPoint(f.Pawn.Team, f.Slot));
                }
                if (!f.Alive)
                {
                    var r = rules.Get(f.Id);
                    f.RespawnSeconds = (float)rules.RespawnLeft(f.Id);
                    if (r != null && rules.WantsCell(f.Id)) r.SpawnCell = ChooseSpawn(f);
                    if (rules.TryRespawn(f.Id)) Respawn(f, r);
                }
            }
<<<<<<< HEAD
=======
            // R683 (the 11-15 build test): the fall that decides the match - the tenth point, or a point in sudden
            // death - is scored in the loop above, after the phases Advance entered were looked at. The host compared
            // the phase before and after Advance only, so a match won on points never entered its result here: the
            // room was not told it was over (everyone who left was offered the way back into it, and could not start
            // a new match), and nobody saw the last point's slow motion. Only a match that ran out of time did.
            EnterNewPhases();
        }

        // R683: every phase the rules entered since the last look, in the order they were entered, wherever in the step
        // that happened (SwordMatchRules.TakeEntered).
        void EnterNewPhases()
        {
            while (rules.TakeEntered(out var phase)) EnterPhase(phase);
>>>>>>> main
        }

        void EnterPhase(SwordPhase phase)
        {
            switch (phase)
            {
                case SwordPhase.Countdown:
                    // Everyone on their square with the piece picked, F and E ready (spec §7.3).
                    foreach (var f in game.Fighters.Values)
                    {
                        if (f == null) continue;
                        var r = rules.Get(f.Id);
                        if (r == null) continue;
                        f.Pawn.SetPiece(r.Piece);
                        f.Skills?.Ready(0f);
                        Place(f, StartPoint(f.Pawn.Team, f.Slot));
<<<<<<< HEAD
=======
                        // R645 (11-14, 사용자 "카메라 돌 때 잠깐 보호막이 형성 돼"): putting them on their squares is not a
                        // respawn: no protection bubble (nobody can move until 3·2·1 is over anyway).
                        f.EndProtection();
>>>>>>> main
                    }
                    break;
                case SwordPhase.Result:
                    // The 1.5 s slow motion everyone sees (the host's physics, so the bodies on every screen).
                    Time.timeScale = 0.3f;
                    slowing = true;
                    slowUntil = Time.realtimeSinceStartup + 1.5f;
                    foreach (var f in game.Fighters.Values) f?.StopCombat();
                    if (!overReported) { overReported = true; LabNetLink.Current?.ReportMatchOver(); }
                    break;
            }
        }

        void Place(SwordFightPawn f, Vector3 floorPoint)
        {
            if (!f.Alive) return;
            f.Respawn(floorPoint, SwordFightGame.Facing(f.Pawn.Team), true);
        }

        void RingOut(SwordFightPawn f)
        {
            var result = rules.RingOut(f.Id);
            if (!result.Valid) return;
<<<<<<< HEAD
            f.Eliminate();
            if (!result.Stole || !game.Fighters.TryGetValue(result.Credit, out var credit) || credit == null) return;
            // The steal (spec §8.3): the pawn becomes the fallen piece at once, F ready, E half its cooldown away.
            credit.Pawn.SetPiece(result.NewPiece);
            credit.Skills?.Ready(0.5f);
        }

=======
            // R640: no steal (spec §8.3 is gone): the credit keeps its own piece.
            f.Eliminate();
        }

        /// <summary>R640 (승규 님: "떨어져도 처음 고른 기물 되살아나게"): back as the piece it picked, not a pawn, and its F
        /// and E cooldowns go on from where the fall left them (they kept running while it was out,
        /// SwordFightSkills.StepSkills): a fall refills nothing.</summary>
>>>>>>> main
        void Respawn(SwordFightPawn f, SwordMatchRules.Fighter r)
        {
            int cell = r != null && r.SpawnCell >= 0 ? r.SpawnCell : ChooseSpawn(f);
            if (r != null) r.SpawnCell = -1;
            f.Respawn(CellCentre(cell), SwordFightGame.Facing(f.Pawn.Team), true);
<<<<<<< HEAD
            f.Pawn.SetPiece(PieceKind.Pawn);
            f.Skills?.Ready(0f);
=======
            if (r != null && f.Pawn.Piece != r.Piece) f.Pawn.SetPiece(r.Piece);
>>>>>>> main
        }

        int ChooseSpawn(SwordFightPawn who)
        {
            var ox = new List<double>(); var oz = new List<double>(); var ex = new List<double>(); var ez = new List<double>();
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f == who || !f.Alive) continue;
                var p = f.Pawn.Hips.position;
                ox.Add(p.x); oz.Add(p.z);
                if (f.Pawn.Team != who.Pawn.Team) { ex.Add(p.x); ez.Add(p.z); }
            }
            int cell = SwordBoard.ChooseSpawn(who.Pawn.Team, ErasedNow, QueenDone, Cell, ox.ToArray(), oz.ToArray(), ex.ToArray(), ez.ToArray());
            return cell >= 0 ? cell : SwordBoard.StartCell(who.Pawn.Team, who.Slot);
        }

        // ---------------------------------------------------------------- who hit whom (the credit, spec §8.2)

        void OnStruck(SwordFightPawn by, SwordFightPawn victim)
        {
            if (Authority && by != null && victim != null) rules.Hit(by.Id, victim.Id, SwordCause.Sword, (byte)by.Pawn.Piece);
        }

        void OnSkillFx(SfFxEvent e)
        {
            // Every screen: the demo's named stamps, the shake, the pawn's capture ring.
            ShakeFor(e.kind);
            NamedStamp(e);
            if (e.kind == SfFxKind.PawnHit && e.target != null) Ring(e.target.Hips.position, 1f, "#ffffff");
<<<<<<< HEAD
=======
            // R808: a cut stopped on a protected piece's shell - its bubble flares (SwordFightMatch.Board, Bubble).
            if (e.kind == SfFxKind.SwordBlocked && e.target != null)
            {
                var shielded = e.target.GetComponent<SwordFightPawn>();
                if (shielded != null) shellStruck[shielded] = Time.time;
            }
>>>>>>> main
            if (!Authority || e.by == null || e.by.Fighter == null || e.target == null) return;
            var victim = e.target.GetComponent<SwordFightPawn>();
            if (victim == null) return;
            SwordCause cause;
            switch (e.kind)
            {
                case SfFxKind.KingCounterHit: case SfFxKind.KingRepel: case SfFxKind.QueenHit: case SfFxKind.RookHit:
                case SfFxKind.BishopPin: case SfFxKind.BishopSlow: case SfFxKind.KnightHit:
                    cause = SwordCause.Skill; break;
                case SfFxKind.KingLandHit: case SfFxKind.QueenCut: case SfFxKind.KnightKickHit:
                    cause = SwordCause.Edge; break;
                case SfFxKind.PawnHit: case SfFxKind.PawnBounce:
                    cause = SwordCause.PawnStep; break;
                default: return;
            }
            rules.Hit(e.by.Fighter.Id, victim.Id, cause, (byte)e.by.Piece);
        }

        void OnKnockedLoose(SwordFightEdgeFloor.Collapse c, RagdollPawn p)
        {
            if (!Authority || c.by == null || c.by.Fighter == null || p == null) return;
            var victim = p.GetComponent<SwordFightPawn>();
            if (victim != null) rules.Hit(c.by.Fighter.Id, victim.Id, SwordCause.Collapse, (byte)PieceKind.Rook);
        }

        // ---------------------------------------------------------------- picks

        /// <summary>The host takes a pick (or, in a development build, F8's piece change at any time).</summary>
        bool OnPieceRequest(ulong id, PieceKind kind)
        {
            if (!Authority) return false;
            if (rules.Phase == SwordPhase.Pick) return rules.Pick(id, kind);
            if (!Debug.isDebugBuild) return false;
            DevSetPiece(id, kind);
            return true;
        }

<<<<<<< HEAD
=======
        /// <summary>R624: every fighter takes the piece the entrance screen gave it; anyone it missed (a development
        /// dummy) draws one of the pieces left, so the next step goes on to 3·2·1.</summary>
        void TakePresetPicks()
        {
            var picks = PresetPicks();
            if (picks != null)
                foreach (var f in game.Fighters.Values)
                    if (f != null && picks.TryGetValue(f.Id, out var kind)) rules.Assign(f.Id, kind);
            rules.PickRest();
        }

>>>>>>> main
        public void PickLocal(PieceKind kind)
        {
            if (Authority) rules.Pick(game.LocalId, kind);
            else LabNetLink.Current?.AskSwordPiece(kind);
            pickAsked = kind;
        }

        PieceKind? pickAsked;
        // 10-30 (사용자: "마우스를 누르면 바로 시작 하지 말고 더블클릭으로 하거나 마우스 한 번 터치 후 엔터 키로"): a click or
        // 1~5 only marks a card; Enter or a double click (DrawPick) sends it.
        PieceKind? pickChosen;

        void PickKeys()
        {
            if (ChatBox.KeysHeld || game.MenuOpen) return;
            for (int i = 0; i < SwordMatchRules.Pickable.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) pickChosen = SwordMatchRules.Pickable[i];
<<<<<<< HEAD
            if (pickChosen.HasValue && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
=======
            if (pickChosen.HasValue && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
>>>>>>> main
            {
                var mine = view.Find(game.LocalId);
                if (!(mine.HasValue && mine.Value.Picked) && !TakenByTeammate(pickChosen.Value)) PickLocal(pickChosen.Value);
            }
        }

        // A teammate already holds this piece (the pick screen greys it out).
        bool TakenByTeammate(PieceKind kind)
        {
            var me = game.Local;
            int myTeam = me != null ? me.Pawn.Team : 0;
            foreach (var f in view.Fighters)
                if (f.Picked && f.Piece == kind && f.Id != game.LocalId && game.Fighters.TryGetValue(f.Id, out var o) && o != null && o.Pawn.Team == myTeam) return true;
            return false;
        }

        // ---------------------------------------------------------------- the wire

        /// <summary>The host's state for the clients (LabNetLink.Sword.cs sends it).</summary>
        public string WireText(System.Func<ulong, byte> refOf) => SwordMatchWire.Encode(view, refOf);

        /// <summary>A client: the host's state arrived.</summary>
        public void ApplyRemote(string text)
        {
            if (game.Authority && rules != null) return;
            var link = LabNetLink.Current;
            if (link == null || !SwordMatchWire.Decode(text, link.SwordIdOf, out var state)) return;
            // R504: a text overtaken by a newer one is left (the phase or the score went back a tenth of a second).
            if (viewHeard && SwordMatchWire.Older(state, view)) return;
            view = state;
            viewAt = Time.realtimeSinceStartup;
            viewHeard = true;
<<<<<<< HEAD
            if (TeamSize() >= 4 && !Mathf.Approximately(Cell, bigCellSize) && state.Phase == SwordPhase.Pick) SizeBoard(bigCellSize);
=======
            // R640 (승규 님 팀 시험: "경기 끝나고 탈주됨"): a client sees the result too. Only the host's EnterPhase used to
            // say so, so a client leaving from the end card before the room's "ended" arrived was counted a deserter.
            if (state.Phase == SwordPhase.Result && !overReported) { overReported = true; link.ReportMatchOver(); }
            // R655: the host's board, in whatever phase this text found the client (it used to choose its own, during the
            // pick only, and a client that heard of the fourth fighter a side after it kept the small board).
            if (state.Cell >= SwordMatchState.MinCell && !Mathf.Approximately(Cell, state.Cell)) SizeBoard(state.Cell);
>>>>>>> main
        }

        /// <summary>R504: another PC hosts now (LabNetLink.Sword.cs): its texts are compared from scratch. Its clock goes
        /// on from its own view, which may be a text behind this one's.</summary>
        public void NewHost() => viewHeard = false;
    }
}
