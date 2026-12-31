using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The Sword Fight skill test bed (scene SwordFight_SkillTest, a copy of the Sword Fight match scene, R91): the match
    /// runs as it is (swords, the 14 m platform, ring-out points, respawns, dummies) and this adds the piece skills. Every
    /// fighter gets a <see cref="SwordFightSkills"/>; as in the other skill test scenes F starts the aim, the left click
    /// uses the skill and the right click (or F again) calls it off; the king's F is his guard. Keys (temporary): 1 킹 · 2 퀸 · 3 룩 · 4 비숍 · 5 나이트 · 6 폰
    /// (or Z / X), F7 puts the dummies where the chosen skill is best tried, F8 makes the nearest enemy come up beside you
    /// and cut at you, anywhere on the platform (the king's guard waits for that cut, R102), F9 sends the dummies home.
    /// The left panel shows the same (Esc frees the mouse for its buttons).
    /// The edge skills (R103) are on E (the settings' skill key): Shift+F7 puts the pieces where the chosen piece's edge
    /// skill is tried, Shift+F8 does what that test needs done to it (an enemy pushes the king off the edge, or the
    /// bishop's ally; the queen's enemy steps in out of the edge zone); the badge at the bottom lights when it can be used.
    /// The effects are design A "잉크 테두리 장난감 체스" (<see cref="SwordFightSkillFx"/>).
    /// R121: online like the other two skill tests (F3: a Steam test room, or the loopback test; LabNetLink.Sword.cs), with
    /// the network numbers at the top right (<see cref="SkillNetTest"/>). Online the players are put on two sides at
    /// random by the host and there are no dummies, so F7–F9 and Shift+F7/F8 are off; a client's keys go to the host.
    /// R1026 (2026-12-08, the user: "스킬테스트 씬에 소드파이트 아레나 씬에도 궁극기나 베기 이런것들 넣어줘"): the bed plays
    /// the user's locked Sword Fight rules (SwordVariant.Final, HANDOFF §4 rule 16) through its own settings
    /// (<see cref="SwordReworkNow"/>, as a match would set them): Q the ultimate with its gauge, the held click's charged
    /// cut (the scene starts on the click cut, SwordFightGame.Awake), the hurt meter. G fills this player's gauge, H
    /// empties every piece's hurt. Online a client's own gauge and hurt are not shown (no match text carries them here).
    /// R1027: the ultimate is the piece's Pawn Rush one, and with no match here the bed hands the pawns Pawn Rush's
    /// numbers and draws its pictures itself (<see cref="StepRush"/>, as SwordFightMatch.Rush.cs).
    /// R1028 ② 다듬기 8 이어서 (사용자 "이거 확인이 안되니까 스킬 아레나 에서도 상대 기물이 낙하하면 보호막 생성되게 해"): a piece that fell and came back
    /// shows its respawn protection's bubble here as in a match (<see cref="SwordFightBubbles"/>), brightening under an
    /// ultimate's night, and no ultimate takes it while it lasts (as the match's, RagdollPawn.SkillUntouchable).
    /// 2026-12-29 (the user, of 개편판: "이거 소드 파이트 스킬 시험 씬에도 적용 해주고 스킬은 무제한으로 할 수 있게 해놔"): the bed starts
    /// on 개편판 (SwordVariant.Trio: the third skill on the right click, the queen's new F and E); F6 goes to the fixed version
    /// and back (Shift+F6: the sword's controls, F6 before). Skills are unlimited (<see cref="unlimited"/>): no cooldown on
    /// F, E and the third, Q always full; what a skill needs (the edge, an enemy near) it still needs. Online every PC
    /// plays 개편판 (nothing here sends the version). Scripted runs keep the fixed version and the cooldowns.
    /// </summary>
    [DefaultExecutionOrder(-80)]   // after the match's step (-90), before the skills (-75) and the sword (-60)
    public class SwordFightSkillBed : MonoBehaviour
    {
        public SwordFightSkillParams skills = new SwordFightSkillParams();
        [Tooltip("가장자리 스킬 (E, R103)")]
        public SwordFightEdgeParams edge = new SwordFightEdgeParams();

        [Header("키 (임시, 다른 스킬 시험 씬과 같음: F 조준 → F 발동 · 좌·우클릭 취소)")]
        public KeyCode skillKey = KeyCode.F;

        [Tooltip("경기 HUD로 보기 (R1039 이어서): 궁극기 도장 · 시계판 밑 궁극기 판 · 오른쪽 아래 스킬 칸과 조작 줄을 경기와 똑같이. 끄면 예전 시험 카드와 폰 러쉬 궁극기 화면")]
        public bool matchHud = true;

        [Tooltip("스킬 무제한: F · E · 셋째 스킬(우클릭)의 쿨타임이 없고 궁극기 게이지가 늘 가득. 끄면 시험용 쿨타임")]
        public bool unlimited = true;

        public static readonly PieceKind[] Pieces = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight, PieceKind.Pawn };
        /// <summary>The platform's half width (SwordFightBuilder: 14 m × 14 m).</summary>
        public const float Half = 7f;

        public SwordFightGame Game { get; private set; }
        public SwordFightPawn Local => Game != null ? Game.Local : null;
        public SwordFightSkillFx FxLayer { get; private set; }
        public SwordFightSkillSfx Sfx { get; private set; }
        public SwordFightEdgeFloor Floor { get; private set; }
        /// <summary>2026-12-31: the enemy's own screen, shown beside mine (O).</summary>
        public SwordRivalView RivalView { get; private set; }
        /// <summary>The probe or the film drives the local fighter: the bed does not read the mouse.</summary>
        public static bool Scripted { get; set; }

        static readonly List<string> log = new List<string>();
        const int LogLines = 8;
        readonly Dictionary<SwordFightPawn, (Vector3 aim, float age)> cuts = new Dictionary<SwordFightPawn, (Vector3, float)>();
        GUIStyle text, small, header, button, selected, box;
        Texture2D panel, bar;
        bool showPanel = true;
        // R1026: the rules this bed plays (SwordReworkNow points at them while it lives).
        SwordMatchSettings rules;
        // 2026-12-29: 개편판 (F6), else the user's fixed version. The bed's own: SwordTrial, the match scene's, is not touched.
        bool reworked = true;

        public static void Report(string line)
        {
            log.Add($"{Time.time:0.0}s  {line}");
            if (log.Count > LogLines) log.RemoveAt(0);
        }

        void Awake()
        {
            log.Clear();
            Game = GetComponent<SwordFightGame>();
            if (Game == null) Game = FindFirstObjectByType<SwordFightGame>();
            SwordFightSkills.Log += OnLog;
            SwordFightSkills.Fx += OnShellFx;   // R1028: a cut stopped on a bubble flares it (as the match's)
            FxLayer = GetComponent<SwordFightSkillFx>();
            if (FxLayer == null) FxLayer = gameObject.AddComponent<SwordFightSkillFx>();
            Sfx = GetComponent<SwordFightSkillSfx>();
            if (Sfx == null) Sfx = gameObject.AddComponent<SwordFightSkillSfx>();
            Floor = GetComponent<SwordFightEdgeFloor>();
            if (Floor == null) Floor = gameObject.AddComponent<SwordFightEdgeFloor>();
            // The skill network test screen (R121, as in the other two skill tests): the key line and the numbers.
            if (GetComponent<SkillNetTest>() == null) gameObject.AddComponent<SkillNetTest>();
            // R1026: the user's locked Sword Fight (SwordVariant.Final) - the pieces, the skills and the board read it from
            // SwordReworkNow as they do in a match. The bed has no match clock: always in play, its clock the scene's.
            rules = new SwordMatchSettings();
            // (2026-12-29: or 개편판, which the bed starts on: Wanted.)
            SwordRework.Apply(rules, Wanted());
            SwordReworkNow.Settings = rules;
            SwordReworkNow.ClockOf = () => Time.timeSinceLevelLoad;
            SwordReworkNow.LiveOf = () => true;
            if (Game != null) Game.PlainF6Taken = true;
            if (Debug.isDebugBuild && GetComponent<SwordTrialBadge>() == null) gameObject.AddComponent<SwordTrialBadge>();
            // 2026-12-31 (the user, of 암전: "상대 화면 시점도 보여줘"): what the enemy being tried on sees on their screen (O).
            RivalView = gameObject.AddComponent<SwordRivalView>();
            RivalView.Init(this);
        }

        // ---------------------------------------------------------------- the version and the unlimited skills (2026-12-29)

        /// <summary>What the bed should play now: 개편판, or the fixed version (F6 offline, a scripted run, a players' build).</summary>
        SwordVariant Wanted() => !TestSwitch.InEveryBuild ? SwordVariant.Final
            : Scripted ? SwordTrial.Played
            : reworked || LabNetLink.SwordOnline ? SwordVariant.Trio : SwordVariant.Final;

        /// <summary>The bed onto the version it should play: whatever runs is called off first, under its own version's rules.</summary>
        public void FollowVariant()
        {
            var want = Wanted();
            if (rules == null || rules.Variant == want) return;
            foreach (var f in Game.Fighters.Values)
            {
                if (f == null) continue;
                if (f.Skills != null) f.Skills.ResetSkill();
                if (!f.Authority) continue;
                if (f.Pawn != null && f.Pawn.SkillRunning) f.Pawn.ResetSkill();   // a Pawn Rush ultimate still going
                f.StopCombat();
                f.AdoptHurt(0f);
            }
            SwordRework.Apply(rules, want);
            Report($"{SwordRework.Name(want)}으로 시험 중");
        }

        void SwitchVariant()
        {
            if (LabNetLink.SwordOnline) { Report("온라인 시험은 모두 개편판이에요 — 판은 혼자일 때만 바꿀 수 있어요"); return; }
            reworked = !reworked;
            FollowVariant();
        }

        /// <summary>스킬 무제한: every player's F, E and third skill ready and the ultimate full. The host's numbers (a client's
        /// come from it). Before the skills' step, and in Update before the HUD is drawn.</summary>
        void StepUnlimited()
        {
            if (!unlimited || Scripted || Game == null || LabNetLink.SwordClient) return;
            foreach (var f in Game.Fighters.Values)
            {
                if (f == null || f.Bot || f.Skills == null) continue;
                f.Skills.EndCooldowns();
                if (!f.Skills.UltActive) f.Skills.AddUlt(100f);
            }
        }

        /// <summary>This PC's keys go to its fighter: no menu, no chat, the window in front with the mouse taken, and
        /// the online panel's text field not typing.</summary>
        public bool KeysFree => Game != null && !Game.MenuOpen && !Game.Finished && !ChatBox.KeysHeld && !LabNetLink.KeysTaken
                                && Application.isFocused && Cursor.lockState == CursorLockMode.Locked;

        void OnDestroy()
        {
            SwordFightSkills.Log -= OnLog;
            SwordFightSkills.Fx -= OnShellFx;
            bubbleFx.Clear();
            // Statics outlive the scene; a new scene's match may already have set its own (its Awake can come first).
            DropRush();
            if (SwordReworkNow.Settings == rules) SwordReworkNow.Clear();
        }
        static void OnLog(SwordFightSkills s, string line) => Report(line);

        void Start()
        {
            Floor.Find();
            // R1039 이어서 (사용자 12-09: "스킬 아레나 테스트 씬에도 알 수 있게 인게임 UI를 적용 시켜줘"): the match's HUD, only its
            // ultimate and skill parts (SwordFightMatch.BedHud.cs), in place of the key cards and Pawn Rush's ultimate screen.
            if (Game != null) matchHudView = SwordFightMatch.ForBed(gameObject, Game);
            Report("소드 파이트 스킬 시험 준비 완료 — 1~5로 기물, F 조준 → F 발동 · 좌·우클릭 취소 · E 가장자리 스킬 · 우클릭 셋째 스킬 · Q 궁극기 · 쿨타임 없음 · F6 개편판과 확정판");
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (Game == null) return;
            foreach (var f in Game.Fighters.Values)
            {
                if (f == null || f.Skills != null) continue;
                var s = f.gameObject.AddComponent<SwordFightSkills>();
                s.Init(f, skills, edge);
            }
            FollowVariant();
            StepUnlimited();
            StepRush();   // R1027: the Pawn Rush ultimates' numbers and pictures (no match here to give them)
            var me = Local;
            if (me == null || me.Skills == null) return;
            if (Game.CameraRig != null) me.Skills.SetAimCamera(Game.CameraRig.Cam);
            if (Scripted) return;

            bool free = KeysFree;
            // F starts the aim (or is the king's guard); the left click uses it (it comes with the match's input); the right
            // click calls it off. E (the settings' skill key) is the edge skill, one press (R236: the bishop's held: he picks
            // his diagonal while it is down and goes when it comes up). Online a client's presses go to the host instead
            // (LabNetLink.Sword.cs reads them); the host's own act here, as offline.
            if (!LabNetLink.SwordClient)
            {
                if (free && (Input.GetKeyDown(skillKey) || GamePad.Pressed(GameKey.Use))) me.Skills.PressKey();
                if (free && GameSettings.Pressed(GameKey.Grab)) me.Skills.CancelAim();
                if (free && GameSettings.Pressed(GameKey.Skill)) me.Skills.PressEdge();
                me.Skills.HoldEdge(free && GameSettings.Held(GameKey.Skill));
                // R1026: Q, the ultimate (as the match reads it, SwordFightMatch; a client's goes to the host).
                if (free && (Input.GetKeyDown(KeyCode.Q) || GamePad.Pressed(GamePad.Ultimate))) me.Skills.PressUlt();
            }
            if (ChatBox.KeysHeld || LabNetLink.KeysTaken) return;
            // R1026: G fills this player's ultimate gauge, H empties every piece's hurt (the host's numbers: not a client).
            if (Input.GetKeyDown(KeyCode.G)) FillUlt(me);
            if (Input.GetKeyDown(KeyCode.H)) ClearHurt();
            for (int i = 0; i < Pieces.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) SetPiece(me, Pieces[i]);
            if (Input.GetKeyDown(KeyCode.Z)) StepPiece(me, -1);
            if (Input.GetKeyDown(KeyCode.X)) StepPiece(me, 1);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.F6) && !shift && TestSwitch.InEveryBuild) SwitchVariant();
            if (Input.GetKeyDown(KeyCode.F7) || Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.F9))
            {
                if (LabNetLink.SwordOnline) Report(OnlineHelpers);
                else if (Input.GetKeyDown(KeyCode.F7)) { if (shift) StageEdge(me.Pawn.Piece); else Stage(me.Pawn.Piece); }
                else if (Input.GetKeyDown(KeyCode.F8)) { if (shift) EdgeHelp(); else EnemyCuts(); }
                else Home();
            }
            if (Input.GetKeyDown(KeyCode.F10)) showPanel = !showPanel;
            if (Input.GetKeyDown(KeyCode.O) && RivalView != null) Report(RivalView.Next());
        }

        // ---------------------------------------------------------------- the respawn protection's bubble (R1028)

        // R1028 ② 다듬기 8 이어서 (사용자 "이거 확인이 안되니까 스킬 아레나 에서도 상대 기물이 낙하하면 보호막 생성되게 해"):
        // the match's bubble (SwordFightBubbles) on every piece under its respawn protection (1.25 s after it comes back,
        // until it attacks: SwordFightPawn.Respawn), lit up with an ultimate's night. Every PC (a client's protection comes
        // from the host's state).
        readonly SwordFightBubbles bubbleFx = new SwordFightBubbles();
        readonly Dictionary<SwordFightPawn, float> shellStruck = new Dictionary<SwordFightPawn, float>();
        const float ShellRingTime = .25f;

        void LateUpdate()
        {
            if (Game == null) return;
            float night = rushFx != null ? rushFx.UltNight : 0f;
            foreach (var f in Game.Fighters.Values)
            {
                if (f == null || f.Pawn == null) continue;
                bool on = f.Alive && f.Protection > 0f;
                float rang = on && shellStruck.TryGetValue(f, out float struck) ? 1f - Mathf.Clamp01((Time.time - struck) / ShellRingTime) : 0f;
                bubbleFx.Step(f, on, rang, night);
            }
            bubbleFx.DropGone();
        }

        void OnShellFx(SfFxEvent e)
        {
            if (e.kind != SfFxKind.SwordBlocked || e.target == null) return;
            var shielded = e.target.GetComponent<SwordFightPawn>();
            if (shielded != null) shellStruck[shielded] = Time.time;
        }

        /// <summary>A piece under its respawn protection now (its bubble on), as SwordFightMatch.RushShielded.</summary>
        bool BedShielded(RagdollPawn p)
        {
            if (Game == null || p == null) return false;
            foreach (var f in Game.Fighters.Values) if (f != null && f.Pawn == p) return f.Alive && f.Protection > 0f;
            return false;
        }

        /// <summary>R1049 (D10, as SwordFightMatch.RushUntouchable): what no ultimate takes - the protected, and a piece a
        /// skill has seized.</summary>
        bool BedUntouchable(RagdollPawn p) => BedShielded(p) || SwordFightSkills.SeizedPawn(p);

        const string OnlineHelpers = "온라인 시험에는 더미가 없어서 F7·F8·F9 도우미가 꺼져 있어요 — 같은 방 사람끼리 맞고 살려 보세요";

        // ---------------------------------------------------------------- things done a moment from now

        readonly List<(float at, System.Action act)> later = new List<(float, System.Action)>();

        /// <summary>Do <paramref name="act"/> <paramref name="seconds"/> of game time from now (in the physics step).</summary>
        public void After(float seconds, System.Action act) => later.Add((Time.fixedTime + seconds, act));

        void RunLater()
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (Time.fixedTime + 1e-4f < later[i].at) continue;
                var act = later[i].act;
                later.RemoveAt(i);
                act?.Invoke();
            }
        }

        /// <summary>A dummy walking <paramref name="dir"/> for <paramref name="seconds"/> (the match leaves its input alone).</summary>
        public void Walk(SwordFightPawn dummy, Vector3 dir, float seconds)
        {
            if (dummy == null || !dummy.Alive) return;
            dir.y = 0f;
            walks[dummy] = (dir.normalized, seconds);
            dummy.Scripted = true;
        }

        readonly Dictionary<SwordFightPawn, (Vector3 dir, float left)> walks = new Dictionary<SwordFightPawn, (Vector3, float)>();

        /// <summary>A dummy jumps (the queen's edge test: dodging her cut).</summary>
        public void Jump(SwordFightPawn dummy)
        {
            if (dummy == null || !dummy.Alive) return;
            dummy.Scripted = true;
            dummy.SetInput(new PawnInput { jump = true });
            After(0.6f, () => { if (dummy != null && !walks.ContainsKey(dummy) && !cuts.ContainsKey(dummy)) dummy.Scripted = false; });
        }

        void StepWalks()
        {
            var done = new List<SwordFightPawn>();
            foreach (var d in new List<SwordFightPawn>(walks.Keys))
            {
                var (dir, left) = walks[d];
                left -= Time.fixedDeltaTime;
                walks[d] = (dir, left);
                if (d == null || !d.Alive || left <= 0f) { done.Add(d); continue; }
                if (!cuts.ContainsKey(d)) d.SetInput(new PawnInput { move = dir, aim = dir });
            }
            foreach (var d in done)
            {
                walks.Remove(d);
                if (d != null && !cuts.ContainsKey(d)) { d.Scripted = false; d.SetInput(default); }
            }
        }

        void FixedUpdate()
        {
            StepUnlimited();
            RunLater();
            StepWalks();
            // Scripted cuts: the match has just emptied every dummy's input (−90); this runs before the sword (−60).
            var done = new List<SwordFightPawn>();
            var keys = new List<SwordFightPawn>(cuts.Keys);
            foreach (var d in keys)
            {
                var (aim, age) = cuts[d];
                age += Time.fixedDeltaTime;
                cuts[d] = (aim, age);
                if (d == null || !d.Alive) { done.Add(d); continue; }
                // One step to change to the click cut, one with the button up, then the click; hold the style through it.
                bool click = age > 2.5f * Time.fixedDeltaTime && age < 3.5f * Time.fixedDeltaTime;
                d.SetInput(new PawnInput { aim = aim, ability2 = true, shove = click, shoveHeld = click });
                if (age > SwordFightPawn.SwingDuration + 0.15f) done.Add(d);
            }
            foreach (var d in done)
            {
                cuts.Remove(d);
                if (d != null) { d.Scripted = false; d.SetInput(default); }
            }
        }

        /// <summary>Make <paramref name="dummy"/> cut once toward <paramref name="at"/> (the click cut: wind-up 0.16 s,
        /// cut 0.2 s).</summary>
        public void Cut(SwordFightPawn dummy, Vector3 at)
        {
            if (dummy == null || !dummy.Alive) return;
            Vector3 aim = at - dummy.Pawn.Hips.position;
            aim.y = 0f;
            dummy.Scripted = true;
            cuts[dummy] = (aim.normalized, 0f);
        }

        // ---------------------------------------------------------------- pieces

        void StepPiece(SwordFightPawn f, int step)
        {
            int i = System.Array.IndexOf(Pieces, f.Pawn.Piece);
            i = i < 0 ? 0 : (i + step + Pieces.Length) % Pieces.Length;
            SetPiece(f, Pieces[i]);
        }

        /// <summary>This player's piece: at once offline (and on the host online); a client asks the host for it (R121).</summary>
        public void SetPiece(SwordFightPawn f, PieceKind kind)
        {
            if (LabNetLink.SwordOnline && f == Local)
            {
                LabNetLink.Current.AskSwordPiece(kind);
                if (LabNetLink.SwordClient) Report($"{ChessPieces.Name(kind)} 요청 → 방장");
                return;
            }
            SetPieceNow(f, kind);
        }

        /// <summary>The piece changes here and now (offline; the host online), its skills start over.</summary>
        public void SetPieceNow(SwordFightPawn f, PieceKind kind)
        {
            f.Pawn.SetPiece(kind);
            f.Skills?.ResetSkill();
            Report($"{f.Pawn.DisplayName} → {ChessPieces.Name(kind)} ({SwordFightSkills.Name(kind)})");
        }

        // ---------------------------------------------------------------- dummies

        public List<SwordFightPawn> Dummies(int team)
        {
            var list = new List<SwordFightPawn>();
            foreach (var f in Game.Fighters.Values)
                if (f != null && f.Bot && f.Pawn.Team == team) list.Add(f);
            list.Sort((a, b) => a.Id.CompareTo(b.Id));
            return list;
        }

        /// <summary>At least <paramref name="n"/> dummies on <paramref name="team"/> (the match scene starts with one ally
        /// and two enemies).</summary>
        public List<SwordFightPawn> Ensure(int team, int n)
        {
            var list = Dummies(team);
            ulong id = 10;
            while (list.Count < n)
            {
                while (Game.Fighters.ContainsKey(id)) id++;
                var f = Game.Add(id, team, list.Count + 1, true, team == 0 ? $"아군 더미 {list.Count + 1}" : $"적군 더미 {list.Count + 1}");
                list.Add(f);
            }
            return list;
        }

        public static void Place(SwordFightPawn f, Vector3 ground, Vector3 face)
        {
            if (f == null || !f.Alive) return;
            // The spots are laid out for the 14 m platform: on a wider floor (the 16 m board, SwordFightArenaStage) they
            // spread out with it, so an edge test still stands as near its edge.
            var floor = SwordFightEdgeFloor.Current;
            if (floor != null && floor.Found && floor.Area.width > 2f * Half + 0.1f)
            {
                float k = floor.Area.width * 0.5f / Half;
                ground = new Vector3(ground.x * k, ground.y, ground.z * k);
            }
            f.Pawn.Teleport(ground + Vector3.up * (f.Pawn.standHeight + 0.02f), face);
            f.SetInput(default);
            f.Skills?.ResetSkill();
        }

        /// <summary>Where each skill is best tried (the previz's scenes on the 14 m platform: its east edge is x = 7).
        /// Returns false if a dummy is still waiting to come back.</summary>
        public bool Stage(PieceKind kind)
        {
            var me = Local;
            if (me == null) return false;
            var enemies = Ensure(1, 3);
            var allies = Ensure(0, 1);
            foreach (var f in enemies) if (!f.Alive) { Report("부활 대기 중인 더미가 있어요 — 잠시 뒤 다시"); return false; }
            Vector3 east = Vector3.right, west = Vector3.left;
            Vector3 far = new Vector3(-5.5f, 0f, 5.5f);
            switch (kind)
            {
                case PieceKind.King:
                    Place(me, new Vector3(4.8f, 0f, 0f), west);
                    Place(enemies[0], new Vector3(5.6f, 0f, -0.75f), Dir(new Vector3(5.6f, 0f, -0.75f), new Vector3(4.8f, 0f, 0f)));
                    Place(enemies[1], new Vector3(3.7f, 0f, 0.5f), east);
                    Place(enemies[2], far + Vector3.right * 2f, east);
                    Place(allies[0], far, east);
                    Report("킹 시험: 가장자리를 등진 킹, 가장자리 쪽 적 1 · 안쪽 적 1 — F 후 F8 (적이 칼을 휘두름)");
                    break;
                case PieceKind.Queen:
                    Place(me, new Vector3(0.6f, 0f, 0f), east);
                    Place(enemies[0], new Vector3(3.0f, 0f, 0.05f), west);
                    Place(enemies[1], new Vector3(5.4f, 0f, -0.05f), west);
                    Place(enemies[2], new Vector3(3.8f, 0f, 2.2f), west);
                    Place(allies[0], far, east);
                    Report("퀸 시험: 동쪽으로 줄 선 적 2 (뒤는 가장자리) · 줄 밖 적 1");
                    break;
                case PieceKind.Rook:
                    Place(me, new Vector3(-3.4f, 0f, -2f), east);
                    Place(enemies[0], new Vector3(0.2f, 0f, -2.05f), west);
                    Place(enemies[1], new Vector3(5.8f, 0f, -1.9f), west);
                    Place(enemies[2], new Vector3(1.5f, 0f, 1.6f), west);
                    Place(allies[0], far, east);
                    Report("룩 시험: 동쪽 통로에 적 2 (3.6 m · 9.2 m) · 통로 밖 적 1");
                    break;
                case PieceKind.Bishop:
                    Place(me, new Vector3(-0.2f, 0f, 0.4f), east);
                    Place(enemies[0], new Vector3(5.9f, 0f, 0.4f), west);
                    Place(enemies[1], new Vector3(1.0f, 0f, -3.6f), east);
                    Place(enemies[2], new Vector3(-4f, 0f, 3.5f), east);
                    Place(allies[0], new Vector3(4.85f, 0f, 0.15f), east);
                    Report("비숍 시험: 가장자리 1 m 앞 적 · 그 옆 아군 — 묶은 뒤 F8은 아군이 와서 벰 (묶기는 맵 어디서든)");
                    break;
                case PieceKind.Knight:
                    // R129, the fork dive: aimed 4.1 m east (x 4.5), two enemies on knight-move squares from there (one
                    // ahead and two across either way: a fork) and one on the landing square (stamped).
                    Place(me, new Vector3(0.4f, 0f, 0f), east);
                    Place(enemies[0], new Vector3(5.75f, 0f, 2.5f), west);
                    Place(enemies[1], new Vector3(5.75f, 0f, -2.5f), west);
                    Place(enemies[2], new Vector3(4.7f, 0f, -0.3f), west);
                    Place(allies[0], far, east);
                    Report("나이트 시험: 착지점 (동쪽 4.1 m) 칸에 적 1 · 그 칸에서 나이트 행마(L자) 두 칸에 적 2 = 포크");
                    break;
                default:
                    Home();
                    return true;
            }
            return true;
        }

        static Vector3 Dir(Vector3 from, Vector3 to) { var d = to - from; d.y = 0f; return d.normalized; }

        // ---------------------------------------------------------------- the edge skills' tests (R103)

        /// <summary>Shift+F7: where the chosen piece's edge skill is tried, by the east edge (x = 7). Returns false if a
        /// dummy is still waiting to come back.</summary>
        public bool StageEdge(PieceKind kind)
        {
            var me = Local;
            if (me == null) return false;
            var enemies = Ensure(1, 3);
            var allies = Ensure(0, 1);
            foreach (var f in enemies) if (!f.Alive) { Report("부활 대기 중인 더미가 있어요 — 잠시 뒤 다시"); return false; }
            foreach (var f in allies) if (!f.Alive) { Report("부활 대기 중인 더미가 있어요 — 잠시 뒤 다시"); return false; }
            Vector3 east = Vector3.right, west = Vector3.left;
            Vector3 far = new Vector3(-5.5f, 0f, 5.5f);
            Vector3 look = west;
            switch (kind)
            {
                case PieceKind.King:
                    Place(me, new Vector3(5.7f, 0f, 0f), west);
                    Place(enemies[0], new Vector3(4.9f, 0f, 0.05f), east);
                    Place(enemies[1], new Vector3(5.2f, 0f, 1.45f), east);
                    Place(enemies[2], new Vector3(-4f, 0f, -4f), east);
                    Place(allies[0], far, east);
                    Report("왕의 귀환 시험: 가장자리를 등진 킹 — Shift+F8 = 적이 밀어 떨어뜨림 → 떨어지는 0.6초 안에 E");
                    break;
                case PieceKind.Queen:
                    Place(me, new Vector3(1.6f, 0f, 0.4f), east);
                    Place(enemies[0], new Vector3(5.6f, 0f, 0f), west);
                    Place(enemies[1], new Vector3(2.8f, 0f, -3.2f), west);
                    Place(enemies[2], new Vector3(-5.8f, 0f, -5.8f), east);
                    Place(allies[0], far, east);
                    look = east;
                    Report("체크메이트 일섬 시험: 가장자리 1.4 m 앞 적 (4 m) — E · Shift+F8 = 그 적이 안쪽으로 걸어 들어옴 (금색 선 동안이면 취소)");
                    break;
                case PieceKind.Rook:
                    Place(me, new Vector3(5.9f, 0f, -0.4f), east);
                    Place(enemies[0], new Vector3(6.3f, 0f, 0.6f), west);
                    Place(enemies[1], new Vector3(5.5f, 0f, -1.5f), west);
                    Place(enemies[2], new Vector3(3.4f, 0f, 2.8f), west);
                    Place(allies[0], new Vector3(6.4f, 0f, -1.1f), west);
                    look = east;
                    Report("성벽 붕괴 시험: 동쪽 가장자리를 보고 E → 0.8초 안에 안쪽으로 걸어 나와야 룩도 안 떨어짐 (덩어리 위 적 2 · 아군 1)");
                    break;
                case PieceKind.Bishop:
                    // R236: cornered on the east edge's last file (on the board, h5's middle), one enemy in front of him
                    // and one on the square his north-west diagonal goes through first.
                    Place(me, new Vector3(6.1f, 0f, 0.9f), west);
                    Place(enemies[0], new Vector3(4.9f, 0f, 0.7f), east);
                    Place(enemies[1], new Vector3(4.0f, 0f, 3.0f), east);
                    Place(enemies[2], new Vector3(-4f, 0f, -4f), east);
                    Place(allies[0], far, east);
                    Report("대각선 미끄럼 시험: 가장자리에 몰린 비숍 — E → 안쪽 대각선 2칸이 은색 (마우스 쪽이 진하게) → E 한 번 더 = 미끄러짐 · 좌·우클릭 = 취소 · Shift+F8 = 앞의 적이 다가옴");
                    break;
                case PieceKind.Knight:
                    Place(me, new Vector3(6.0f, 0f, 0f), west);
                    Place(enemies[0], new Vector3(4.1f, 0f, 0.1f), east);
                    Place(enemies[1], new Vector3(-2f, 0f, 4.5f), east);
                    Place(enemies[2], new Vector3(-4f, 0f, -3f), east);
                    Place(allies[0], far, east);
                    Report("벼랑 끝 역전 시험: 가장자리를 등진 나이트, 앞 1.9 m 적 — 적을 보고 E · Shift+F8 = 적이 뒤로 물러남");
                    break;
                default:
                    Report("폰은 스킬이 없어요");
                    return true;
            }
            if (Game.CameraRig != null) Game.CameraRig.yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>Shift+F8: what the chosen piece's edge test needs done to it.</summary>
        public void EdgeHelp()
        {
            var me = Local;
            if (me == null) return;
            switch (me.Pawn.Piece)
            {
                case PieceKind.King:
                {
                    var foe = NearestTo(me, me.Pawn.Team, false);
                    if (foe == null) return;
                    PushOff(foe, me);
                    Report($"{foe.Pawn.DisplayName} → 킹: 가장자리 밖으로 밀어냄 — 0.6초 안에 E");
                    break;
                }
                case PieceKind.Queen:
                {
                    var target = me.Skills != null && me.Skills.EdgeTarget != null ? me.Skills.EdgeTarget.GetComponent<SwordFightPawn>() : NearestTo(me, me.Pawn.Team, false);
                    if (target == null) return;
                    Vector3 inward = Floor != null && Floor.Nearest(target.Pawn.Hips.position, out var e) ? -e.outward : Vector3.left;
                    Walk(target, inward, 0.9f);
                    Report($"{target.Pawn.DisplayName}: 안쪽으로 걸어 들어옴");
                    break;
                }
                case PieceKind.Bishop:
                {
                    var foe = NearestTo(me, me.Pawn.Team, false);
                    if (foe == null) return;
                    Walk(foe, Dir(foe.Pawn.Hips.position, me.Pawn.Hips.position), 0.8f);
                    Report($"{foe.Pawn.DisplayName}: 비숍에게 다가옴 — E를 누르고 대각선을 골라 떼기");
                    break;
                }
                case PieceKind.Knight:
                {
                    var foe = me.Skills != null && me.Skills.EdgeTarget != null ? me.Skills.EdgeTarget.GetComponent<SwordFightPawn>() : NearestTo(me, me.Pawn.Team, false);
                    if (foe == null) return;
                    Walk(foe, Dir(me.Pawn.Hips.position, foe.Pawn.Hips.position), 0.8f);
                    Report($"{foe.Pawn.DisplayName}: 뒤로 물러남");
                    break;
                }
                default:
                    Report("이 기물은 Shift+F8 도우미가 없어요 (E만)");
                    break;
            }
        }

        /// <summary>An enemy swings at <paramref name="victim"/> and shoves it off the nearest edge (a set speed whatever it
        /// weighs: the king is three times as heavy and a cut alone hardly moves him).</summary>
        public void PushOff(SwordFightPawn by, SwordFightPawn victim)
        {
            if (by == null || victim == null || !victim.Alive) return;
            Vector3 o = Floor != null && Floor.Nearest(victim.Pawn.Hips.position, out var e) ? e.outward : Vector3.right;
            Cut(by, victim.Pawn.Hips.position);
            After(SwordFightPawn.Windup + 0.04f, () =>
            {
                if (victim == null || !victim.Alive) return;
                victim.Pawn.TakeHit((o * 3.4f + Vector3.up * 1.3f) * victim.Pawn.Weight, 0.65f, 0f, true);
                victim.StopCombat();
            });
        }

        /// <summary>F8: the enemy dummy nearest to me comes up beside me (wherever I am on the platform) and cuts at me; if I
        /// am a king in his guard, the guard waits for that cut. A bishop's ally (when an enemy is slowed or pinned) comes
        /// up to that enemy and cuts at it instead.</summary>
        public void EnemyCuts()
        {
            var me = Local;
            if (me == null) return;
            if (me.Skills != null && me.Skills.KingHanging)
            {
                // The king hangs on his sword (edge skill): the nearest enemy comes to the lip by the hilt and cuts at it.
                var foe = NearestTo(me, me.Pawn.Team, false);
                if (foe == null) return;
                Vector3 o = me.Skills.EdgeOut, lip = me.Skills.EdgeAt;
                Vector3 side = Vector3.Cross(Vector3.up, o);
                Place(foe, lip - o * 0.55f + side * 0.3f, o);
                Cut(foe, me.Skills.Hilt);
                Report($"{foe.Pawn.DisplayName} → 박힌 칼을 벰");
                return;
            }
            SwordFightPawn pinned = null;
            foreach (var s in SwordFightSkills.All)
                if (s != null && s.Fighter != null && s.Fighter.Alive && s.Pawn.Team != me.Pawn.Team && (s.PinLeft > 0f || s.SlowLeft > 0f)) pinned = s.Fighter;
            if (pinned != null)
            {
                var ally = NearestTo(pinned, me.Pawn.Team, true);
                if (ally != null)
                {
                    BringNear(ally, pinned);
                    Cut(ally, pinned.Pawn.Hips.position);
                    Report($"{ally.Pawn.DisplayName}이 {pinned.Pawn.DisplayName}을 벰");
                    return;
                }
            }
            var enemy = NearestTo(me, me.Pawn.Team, false);
            if (enemy == null) return;
            BringNear(enemy, me);
            Cut(enemy, me.Pawn.Hips.position);
            // The cut lands 0.2 to 0.4 s from now: a king already in his guard keeps it up until then.
            me.Skills?.HoldGuard(SwordFightPawn.SwingDuration + 0.1f);
            Report($"{enemy.Pawn.DisplayName}이 나를 벰");
        }

        /// <summary>A dummy more than a sword's reach from <paramref name="target"/> (or lying down) is put beside it first,
        /// on its own side of it if the floor is there (else the first way round that has floor), facing it.</summary>
        public static void BringNear(SwordFightPawn dummy, SwordFightPawn target)
        {
            if (dummy == null || target == null || !dummy.Alive) return;
            Vector3 at = target.Pawn.Hips.position, off = dummy.Pawn.Hips.position - at;
            off.y = 0f;
            if (off.magnitude <= 1.3f && dummy.Pawn.State == PawnState.Active) return;
            Vector3 dir = off.sqrMagnitude > 1e-4f ? off.normalized : target.Pawn.Facing;
            for (int i = 0; i < 8; i++)
            {
                Vector3 d = Quaternion.AngleAxis(45f * ((i + 1) / 2) * (i % 2 == 0 ? 1f : -1f), Vector3.up) * dir;
                Vector3 spot = at + d * 1.0f;
                if (!FloorAt(spot, at.y, out Vector3 floor)) continue;
                Place(dummy, floor, -d);
                return;
            }
        }

        /// <summary>The floor under a spot near a piece's height (not a piece, not a moving body).</summary>
        static bool FloorAt(Vector3 spot, float hipsY, out Vector3 floor)
        {
            floor = spot;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(new Vector3(spot.x, hipsY + 1f, spot.z), Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (RagdollPawn.ColliderOwner.ContainsKey(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (h.normal.y < 0.5f || h.distance >= best) continue;
                best = h.distance;
                floor = h.point;
            }
            return best < float.MaxValue;
        }

        /// <summary>The enemy dummy nearest to a piece, or null.</summary>
        public SwordFightPawn NearestEnemy(SwordFightPawn of) => of != null ? NearestTo(of, of.Pawn.Team, false) : null;

        SwordFightPawn NearestTo(SwordFightPawn of, int team, bool sameTeam)
        {
            SwordFightPawn best = null;
            float bd = float.MaxValue;
            foreach (var f in Game.Fighters.Values)
            {
                if (f == null || f == of || !f.Bot || !f.Alive || (f.Pawn.Team == team) != sameTeam) continue;
                float d = (f.Pawn.Hips.position - of.Pawn.Hips.position).sqrMagnitude;
                if (d < bd) { bd = d; best = f; }
            }
            return best;
        }

        void Home()
        {
            foreach (var f in Game.Fighters.Values)
                if (f != null && f.Bot && f.Alive) Place(f, SwordFightGame.SpawnPoint(f.Pawn.Team, f.Slot), SwordFightGame.Facing(f.Pawn.Team));
            Report("더미를 처음 자리로");
        }

        // ---------------------------------------------------------------- the locked rules' helpers (R1026)

        /// <summary>G: this player's ultimate gauge full now (the host's number: a client's own is the host's to fill).</summary>
        void FillUlt(SwordFightPawn me)
        {
            if (LabNetLink.SwordClient) { Report("궁극기 게이지는 방장 PC에서만 채울 수 있어요"); return; }
            if (me == null || me.Skills == null) return;
            if (!me.Skills.HasUlt) { Report("폰은 궁극기가 없어요"); return; }
            if (me.Skills.UltActive) { Report("궁극기를 쓰는 중이에요"); return; }
            me.Skills.AddUlt(100f);
            Report($"궁극기 게이지 100% — Q: {UltLabel(me.Pawn.Piece)}");
        }

        // R1027: the ultimate is the piece's Pawn Rush one (SwordFeature.RushUlt, SwordFightSkills.UltRush.cs). In a match
        // SwordFightMatch.Rush.cs hands the pawns Pawn Rush's numbers and draws its pictures; the bed has no match, so it
        // does the same here (no fall credit: the bed keeps no score).
        PawnRushSkillParams rushParams;
        float rushCell, rushKeepUntil = -1f;
        bool rushHooked;
        PawnRushSkillFx rushFx;
        PawnRushSkillSfx rushSfx;
        const float RushKeep = 3f;

        /// <summary>The board's square here: the floor's width over the board's eight squares (14 m platform: 1.75 m; the
        /// arena's 16 m board: 2 m).</summary>
        float BedCell() => Floor != null && Floor.Found && Floor.Area.width > 1f ? Floor.Area.width / SwordBoard.Size : 2f * Half / SwordBoard.Size;

        /// <summary>Every frame (Update), as SwordFightMatch.StepRush: while anyone's ultimate is ready or running (and 3 s
        /// after), every pawn carries Pawn Rush's numbers sized to the floor and this PC draws Pawn Rush's pictures.</summary>
        void StepRush()
        {
            bool on = SwordReworkNow.Has(SwordFeature.RushUlt) && SwordReworkNow.Has(SwordFeature.Ultimate);
            float cell = BedCell();
            if (on && (rushParams == null || !Mathf.Approximately(rushCell, cell)))
            {
                rushParams = SwordFightMatch.RushParams(cell);
                rushCell = cell;
            }
            // R1030 ② 다듬기 2: the queen's flight zone is this floor (as the match's).
            if (on && rushParams != null && Floor != null && Floor.Found)
            {
                rushParams.qdZone = Floor.Area;
                rushParams.qdZoneY = Floor.Top;
            }
            if (on && RushNeeded()) rushKeepUntil = Time.time + RushKeep;
            bool want = on && Time.time < rushKeepUntil;
            foreach (var f in Game.Fighters.Values)
            {
                if (f == null || f.Pawn == null) continue;
                var p = want ? rushParams : null;
                if (f.Pawn.PawnRushSkills == p) continue;
                if (p == null && f.Pawn.SkillRunning) f.Pawn.ResetSkill();
                f.Pawn.PawnRushSkills = p;
            }
            if (on != rushHooked)
            {
                rushHooked = on;
                // Every piece's ultimate as big as Pawn Rush's even match makes it (as the match).
                RagdollPawn.TeamComeback = on ? _ => 1f : (System.Func<int, float>)null;
                // R1028 ② 다듬기 8 이어서: no ultimate takes a piece under its respawn protection (UltFoe, DriveFoe), as the match.
                // R1049 (D10): nor one a skill has seized (the queen's edge cut, another bishop's chains), as the match.
                RagdollPawn.SkillUntouchable = on ? BedUntouchable : (System.Func<RagdollPawn, bool>)null;
                if (on) RagdollPawn.ResetTeamGauges();
            }
            if (on)
            {
                if (rushFx == null)
                {
                    rushFx = gameObject.AddComponent<PawnRushSkillFx>();
                    rushSfx = gameObject.AddComponent<PawnRushSkillSfx>();
                }
                rushFx.ParamsOverride = rushParams;
                rushFx.ViewerOverride = () => Local != null ? Local.Pawn : null;
                rushFx.OnlineOverride = true;
                rushFx.SwordLook = true;   // R1028: as the match's (PawnRushSkillFx.SwordLook.cs)
                rushFx.SwordHud = MatchHudOn;   // R1039 이어서: the match's HUD draws the ultimate, not Pawn Rush's screen
                rushFx.ShieldedOverride = BedShielded;   // R1028 ② 다듬기 8: the protected kept plain under the night
                rushFx.effects = want;
                var a = Floor != null && Floor.Found ? Floor.Area : new Rect(-Half, -Half, 2f * Half, 2f * Half);
                PawnRushSkillFx.GridShift = new Vector2(a.xMin + cell * 0.5f, a.yMin + cell * 0.5f);
                rushFx.SwordSkyCentre = new Vector3(a.center.x, Floor != null && Floor.Found ? Floor.Top : 0f, a.center.y);   // R1028: the aurora round this floor
            }
            else DropRush();
            if (matchHudView != null)
            {
                matchHudView.enabled = matchHud;
                matchHudView.BedRush(rushFx);
            }
        }

        bool RushNeeded()
        {
            foreach (var f in Game.Fighters.Values)
            {
                if (f == null || f.Skills == null) continue;
                if (f.Skills.UltActive || (f.Skills.HasUlt && f.Skills.UltGauge >= SwordFightSkills.UltFull)) return true;
                if (f.Pawn != null && f.Pawn.PawnRushSkills != null && f.Pawn.SkillRunning) return true;
            }
            return false;
        }

        /// <summary>Off, or the bed going: no pawn keeps the numbers, no hook or picture stays.</summary>
        void DropRush()
        {
            if (Game != null)
                foreach (var f in Game.Fighters.Values)
                    if (f != null && f.Pawn != null && f.Pawn.PawnRushSkills != null)
                    {
                        if (f.Pawn.SkillRunning) f.Pawn.ResetSkill();
                        f.Pawn.PawnRushSkills = null;
                    }
            if (rushHooked) { RagdollPawn.TeamComeback = null; RagdollPawn.SkillUntouchable = null; rushHooked = false; }
            if (rushFx != null) Destroy(rushFx);
            if (rushSfx != null) Destroy(rushSfx);
            rushFx = null;
            rushSfx = null;
            PawnRushSkillFx.GridShift = Vector2.zero;
        }

        /// <summary>H: every piece's hurt meter empty (the host's numbers).</summary>
        void ClearHurt()
        {
            if (LabNetLink.SwordClient) { Report("피해는 방장 PC에서만 비울 수 있어요"); return; }
            foreach (var f in Game.Fighters.Values) if (f != null) f.AdoptHurt(0f);
            Report("모든 기물의 쌓인 피해를 0으로");
        }

        // ---------------------------------------------------------------- the panel

        static bool Trio => SwordReworkNow.Has(SwordFeature.Third);

        /// <summary>개편판's third skill (the right click): what it does and what it needs.</summary>
        static string ThirdHowTo(PieceKind kind)
        {
            var t = SwordFightSkills.Third;
            string how = SwordSkillNames.ThirdLine(kind);
            return kind switch
            {
                PieceKind.King => how + "\n누르면 제자리에서 바로 시작",
                PieceKind.Bishop => how + $"\n판 어디서나 나감. 판 밑에서는 이동 키로 최대 {t.bishopUnder:0.#}초 움직이고, 좌클릭이나 우클릭이나 점프로 솟구침",
                _ => how + "\n조준 없이 카메라가 보는 방향으로 바로 나감",
            };
        }

        static string HowTo(PieceKind kind) => kind switch
        {
            PieceKind.Queen when Trio => SwordSkillNames.TrioSkillLine(kind) + "\n조준 없음: F를 누르면 바로 시작 · F8 = 적이 와서 벰 (받아치기 시험)",
            PieceKind.King => "F = 받아내기 자세 0.9초 (제자리, 조준 없음) — 칼뿐 아니라 퀸·룩·비숍·나이트 스킬과 퀸·나이트 가장자리 스킬도 막음\n막으면 0.16초 멈칫한 뒤 한 바퀴 돌며 반경 2.5 m 적을 2.8 m 밀어냄 (가까이 온 퀸·나이트는 막는 순간 튕겨 나감) · 후딜 0.4초\n안 오면 빈틈 0.6초 · F8 = 가장 가까운 적이 옆으로 와서 벰 (맵 어디서든, 받아내기 중이면 그 칼을 기다림)",
            PieceKind.Queen => "F = 조준: 6 m × 1.2 m 줄 (걸을 수 있음)\n좌클릭 = 0.4초 예고 → 줄을 따라 돌진하며 벰: 첫째 3.0 m · 둘째 2.1 m · 셋째 1.5 m 밀림\n벽 앞에서 멈춤 · 가장자리 밖까지 겨누면 달려 나가 떨어짐 (빨간 칸) · 후딜 0.45초 · 우클릭(또는 F) = 취소",
            PieceKind.Rook => "F = 조준: 10 m × 1.5 m 통로\n좌클릭 = 0.5초 예고(제자리) → 칸마다 체스 말 모양 돌탑이 솟음(순서는 매번 무작위): 4 m 안 2.6 m · 그 뒤 1.6 m 밀림\n장애물·가장자리에서 끊김 · 발동 중 방향 못 바꿈 · 후딜 0.4초 · 우클릭 = 취소",
            PieceKind.Bishop => "F = 조준: 화면 가운데가 가리키는 바닥 (8 m까지)\n좌클릭 = 0.4초 예고 → 손 두 개가 대각선으로 뻗어 반경 1 m 적의 발목을 잡음\n묶임 0.8초 + 감속 40% 1.5초 (맵 어디서든) · 우클릭 = 취소",
            PieceKind.Knight => "F = 조준: 내리꽂을 칸 (1.5~6 m) · 그 칸에서 나이트 행마(L자) 여덟 칸이 보임 (적이 선 칸은 금색)\n좌클릭 = 높이 솟음 0.3초 → 꼭대기 0.14초 → 내리꽂음 0.16초: 착지 칸의 적 1.6 m · L자 칸의 적 모두 2.4 m 밀림 (둘 이상이면 포크)\n바로 옆 칸은 뛰어넘음 · 후딜 0.35초 · 우클릭 = 취소",
            _ => "폰은 스킬이 없어요 (소드 파이트 규칙)",
        };

        static string EdgeHowTo(PieceKind kind, SwordFightEdgeParams e) => kind switch
        {
            PieceKind.Queen when Trio => SwordSkillNames.TrioEdgeLine(kind) + $"\n판 어디서든 E: 보고 있는 적을 {SwordFightSkills.Third.darkHold:0.#}초 가둠. 그동안 좌클릭으로 벰, E를 다시 누르면 둘레 {SwordFightSkills.Third.darkRadius:0.#} m를 베고 끝남. O로 상대 화면",
            PieceKind.King => $"밀려 떨어지는 {e.fallWindow:0.#}초 안에 E → 칼을 가장자리에 박고 {e.kingHang:0.#}초 매달림 → 힘차게 뛰어올라 쿵 착지, 반경 {e.kingLandRadius:0.#} m 적 {e.kingLandPush:0.#} m 밀림\n박힌 칼을 베면(F8) 떨어짐",
            PieceKind.Queen => $"가장자리 구역({e.edgeZone:0.#} m) 적이 {e.queenRange:0.#} m 안: E → 금색 선 {e.queenLine:0.#}초 → 순식간에 다가가 바깥 위로 {e.queenFling:0.#} m\n그 사이 적이 구역 밖으로 들어오면 취소(쿨 반) · 점프해도 맞음 · 킹 받아내기로 막힘",
            PieceKind.Rook => $"가장자리 구역에서 E → 보는 쪽 가장자리 {e.rookChunkWidth:0.#} × {e.rookChunkDepth:0.#} m에 {e.rookCrack:0.#}초 금 → 무너져 위의 기물이 모두 떨어짐(룩·아군도)\n{e.rookRestore:0.#}초 뒤 바닥이 다시 솟음",
            PieceKind.Bishop => $"가장자리 구역({e.edgeZone:0.#} m)에서 E → 비숍 칸부터 안쪽 대각선 {e.bishopSquares}칸이 은색 (마우스 쪽에 가까운 것이 진하게)\n좌클릭 = 그 대각선 끝 칸까지 미끄러짐 · E 한 번 더 또는 우클릭 = 취소(쿨 안 돎) · 길 위 적은 옆으로 {e.bishopPush:0.#} m 밀림 · 미끄러지다 맞으면 멈춤",
            PieceKind.Knight => $"가장자리를 등지고({e.knightBackEdge:0.#} m) 앞 {e.knightFront:0.#} m 안 적: E → {e.knightCrouch:0.##}초 웅크림 → 벼랑 밖으로 뛰어 공중제비로 적을 넘어 착지 → 뒷발차기 {e.knightKick:0.#} m\n웅크린 동안 적이 3 m 밖으로 물러나면 취소(쿨 반)",
            _ => "폰은 스킬이 없어요",
        };

        void Styles()
        {
            if (text != null) return;
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI", "Arial" }, 13);
            text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13, richText = true, wordWrap = true };
            text.normal.textColor = Color.white;
            small = new GUIStyle(text) { fontSize = 12 };
            small.normal.textColor = new Color(0.85f, 0.88f, 0.92f);
            header = new GUIStyle(text) { fontSize = 15, fontStyle = FontStyle.Bold };
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 12 };
            selected = new GUIStyle(button) { fontStyle = FontStyle.Bold };
            selected.normal.textColor = selected.hover.textColor = new Color(1f, 0.85f, 0.3f);
            panel = Solid(new Color(0.05f, 0.07f, 0.12f, 0.82f));
            bar = Solid(Color.white);
            box = new GUIStyle { padding = new RectOffset(10, 10, 8, 8) };
            box.normal.background = panel;
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static string StageName(SwordFightSkills s) =>
            s.Stage == SfStage.None ? s.Cooldown > 0f ? "쿨타임" : "준비됨" : string.IsNullOrEmpty(s.Detail) ? s.Stage.ToString() : s.Detail;

        void OnGUI()
        {
            if (Game == null || SwordFightSkillFilm.Rolling || LabGame.CleanView) return;   // R534: "panels off" / -labCleanView too
            var me = Local;
            if (me == null || me.Skills == null) return;
            Styles();
            if (!MatchHudOn) EdgeBadge(me.Skills);   // R1039 이어서: the match HUD's dock has F, E and Q

            if (!showPanel) return;
            var s = me.Skills;
            float top = Mathf.Max(80f, Screen.height / 1080f * 76f);   // under SwordTrialBadge
            GUILayout.BeginArea(new Rect(8f, top, 370f, Mathf.Min(Screen.height - top - 80f, 900f)), box);
            // R1026: the locked rules' sections made the panel longer than a small window: it scrolls (Esc frees the mouse).
            panelScroll = GUILayout.BeginScrollView(panelScroll);
            GUILayout.Label($"소드 파이트 스킬 시험 — {SwordRework.Name(rules.Variant)}", header);
            GUILayout.BeginHorizontal();
            if (!LabNetLink.SwordOnline && TestSwitch.InEveryBuild && GUILayout.Button(Trio ? "확정판으로 (F6)" : "개편판으로 (F6)", button)) SwitchVariant();
            if (!LabNetLink.SwordClient && GUILayout.Button(unlimited ? "스킬 무제한 켜짐" : "스킬 무제한 꺼짐", unlimited ? selected : button)) unlimited = !unlimited;
            GUILayout.EndHorizontal();
            GUILayout.Label("1 킹 · 2 퀸 · 3 룩 · 4 비숍 · 5 나이트 · 6 폰  (Z ◀ ▶ X)\n스킬: <b>F</b> 조준 → <b>좌클릭</b> 발동 · <b>우클릭</b>(또는 F) 취소 · F7 시험 배치 · F8 더미가 와서 벰 · F9 더미 원위치 · F10 창 숨김\n가장자리 스킬: <b>E</b> · Shift+F7 시험 배치 · Shift+F8 도우미\n" + (Trio ? "개편판: <b>우클릭</b> 셋째 스킬 · <b>Q</b> 궁극기 · G 게이지 채우기 · <b>O</b> 상대가 보는 화면" : "확정판: <b>Q</b> 궁극기 · <b>우클릭 꾹</b> 모아 베기 · G 게이지 채우기 · H 피해 비우기")
                + " · F6 개편판과 확정판 · Shift+F6 칼 조작 바꾸기", small);
            GUILayout.BeginHorizontal();
            foreach (var kind in Pieces)
                if (GUILayout.Button(ChessPieces.Name(kind), me.Pawn.Piece == kind ? selected : button, GUILayout.Height(24f))) SetPiece(me, kind);
            GUILayout.EndHorizontal();
            GUILayout.Label($"<b>{ChessPieces.Name(me.Pawn.Piece)} — {SwordFightSkills.Name(me.Pawn.Piece)}</b>", text);
            GUILayout.Label(HowTo(me.Pawn.Piece), small);
            GUILayout.Label($"단계: <b>{StageName(s)}</b>" + (s.Stage != SfStage.None ? $"  {s.StageTime:0.00}초" : ""), text);
            float cd = s.CooldownTotal > 0f ? s.Cooldown / s.CooldownTotal : 0f;
            Bar(1f - cd, cd > 0f ? new Color(0.45f, 0.5f, 0.6f) : new Color(0.3f, 0.85f, 1f), cd > 0f ? $"쿨타임 {s.Cooldown:0.0}초" : "사용 가능");
            GUILayout.Label(unlimited ? "스킬 무제한: 쿨타임 없음" : skills.testCooldown > 0f ? $"시험용 쿨타임 {skills.testCooldown:0.#}초 (기획 쿨은 Inspector에서 0으로)" : "기획 쿨타임", small);
            if (FxLayer != null)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(FxLayer.effects ? "이펙트 켜짐" : "이펙트 꺼짐", FxLayer.effects ? selected : button)) FxLayer.effects = !FxLayer.effects;
                if (GUILayout.Button(FxLayer.hitStop ? "멈춤 켜짐" : "멈춤 꺼짐", FxLayer.hitStop ? selected : button)) FxLayer.hitStop = !FxLayer.hitStop;
                if (GUILayout.Button(FxLayer.slowMotion ? "슬로 켜짐" : "슬로 꺼짐", FxLayer.slowMotion ? selected : button)) FxLayer.slowMotion = !FxLayer.slowMotion;
                if (GUILayout.Button(FxLayer.shake ? "흔들기 켜짐" : "흔들기 꺼짐", FxLayer.shake ? selected : button)) FxLayer.shake = !FxLayer.shake;
                if (Sfx != null && GUILayout.Button(Sfx.sound ? "소리 켜짐" : "소리 꺼짐", Sfx.sound ? selected : button)) Sfx.sound = !Sfx.sound;
                GUILayout.EndHorizontal();
            }
            bool online = LabNetLink.SwordOnline;
            if (online) GUILayout.Label("<b>온라인 시험</b>: 더미 없이 사람끼리 (팀은 방장이 무작위로, F5로 다시 섞기) · F7~F9 도우미 꺼짐", small);
            else
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("시험 배치 (F7)", button)) Stage(me.Pawn.Piece);
                if (GUILayout.Button("더미가 와서 벰 (F8)", button)) EnemyCuts();
                if (GUILayout.Button("원위치 (F9)", button)) Home();
                GUILayout.EndHorizontal();
            }

            // The edge skill (E, R103).
            GUILayout.Space(6f);
            GUILayout.Label($"<b>가장자리 스킬 (E) — {SwordFightSkills.EdgeName(me.Pawn.Piece)}</b>", text);
            GUILayout.Label(EdgeHowTo(me.Pawn.Piece, edge), small);
            string state = s.DarkOn ? $"<b>적을 가둠</b>  남은 {s.DarkLeft:0.0}초" : s.EdgeStage != SfEdge.None ? $"<b>{s.EdgeDetail}</b>  {s.EdgeTime:0.00}초"
                : s.EdgeCooldown > 0f ? "쿨타임" : s.EdgeCondition ? "<color=#7CFF8A><b>지금 쓸 수 있음</b></color>" : $"조건 안 됨: {s.EdgeWhy}";
            GUILayout.Label("상태: " + state, text);
            float ecd = s.EdgeCooldownTotal > 0f ? s.EdgeCooldown / s.EdgeCooldownTotal : 0f;
            Bar(1f - ecd, ecd > 0f ? new Color(0.45f, 0.5f, 0.6f) : s.EdgeCondition ? new Color(1f, 0.82f, 0.3f) : new Color(0.3f, 0.85f, 1f),
                ecd > 0f ? $"쿨타임 {s.EdgeCooldown:0.0}초" : s.EdgeCondition ? "E 사용 가능" : "조건 기다림");
            GUILayout.Label(unlimited ? $"스킬 무제한: 쿨타임 없음 (기획 {edge.Cooldown(me.Pawn.Piece):0}초)" : edge.testCooldown > 0f ? $"시험용 쿨타임 {edge.testCooldown:0.#}초 (기획 {edge.Cooldown(me.Pawn.Piece):0}초, 예고 중 취소 = 반)" : "기획 쿨타임", small);
            if (!online)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("가장자리 시험 배치 (Shift+F7)", button)) StageEdge(me.Pawn.Piece);
                if (GUILayout.Button("도우미 (Shift+F8)", button)) EdgeHelp();
                GUILayout.EndHorizontal();
            }
            if (s.HasThird) ThirdPanel(s);
            ReworkPanel(me, s, online);
            if (Cursor.lockState == CursorLockMode.Locked) GUILayout.Label("버튼은 Esc로 마우스를 푼 뒤에 눌러요", small);
            GUILayout.Space(4f);
            GUILayout.Label("<b>최근 결과</b>", text);
            for (int i = log.Count - 1; i >= 0; i--) GUILayout.Label(log[i], small);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        Vector2 panelScroll;
        SwordFightMatch matchHudView;
        bool MatchHudOn => matchHud && matchHudView != null;
        static readonly Color Gold = new Color(1f, 0.82f, 0.3f), Sky = new Color(0.3f, 0.85f, 1f), Ember = new Color(1f, 0.45f, 0.3f);

        /// <summary>2026-12-29: 개편판's third skill (the right click).</summary>
        void ThirdPanel(SwordFightSkills s)
        {
            GUILayout.Space(6f);
            GUILayout.Label($"<b>셋째 스킬 (우클릭) — {SwordFightSkills.ThirdName(s.Piece)}</b>", text);
            GUILayout.Label(ThirdHowTo(s.Piece), small);
            GUILayout.Label("상태: " + (s.ThirdStage != SfThird.None ? $"<b>{s.ThirdDetail}</b>  {s.ThirdTime:0.00}초" : s.ThirdCooldown > 0f ? "쿨타임" : "준비됨"), text);
            float cd = s.ThirdCooldownTotal > 0f ? s.ThirdCooldown / s.ThirdCooldownTotal : 0f;
            Bar(1f - cd, cd > 0f ? new Color(0.45f, 0.5f, 0.6f) : Sky, cd > 0f ? $"쿨타임 {s.ThirdCooldown:0.0}초" : "사용 가능");
            GUILayout.Label((unlimited ? "스킬 무제한: 쿨타임 없음" : skills.testCooldown > 0f ? $"시험용 쿨타임 {skills.testCooldown:0.#}초" : "기획 쿨타임") + $" (기획 {SwordThird.Cooldown(s.Piece):0}초)", small);
        }

        /// <summary>R1026: the locked rules' part of the panel - the ultimate (Q), the charged cut, the hurt meter.</summary>
        void ReworkPanel(SwordFightPawn me, SwordFightSkills s, bool online)
        {
            var t = SwordReworkNow.Tune;
            bool client = LabNetLink.SwordClient;

            GUILayout.Space(6f);
            GUILayout.Label($"<b>궁극기 (Q) — {UltLabel(me.Pawn.Piece)}</b>", text);
            if (!s.HasUlt) GUILayout.Label("폰은 궁극기가 없어요", small);
            else
            {
                string state = s.UltActive ? "<b>쓰는 중</b>" + (s.UltStage != SfUlt.None ? $"  {s.UltTime:0.00}초" : "")
                    : s.UltReady ? "<color=#FFE07A><b>Q 사용 가능</b></color>" : $"게이지 {s.UltGauge:0}%";
                GUILayout.Label("상태: " + state, text);
                Bar(s.UltGauge / 100f, s.UltReady || s.UltActive ? Gold : Sky, client ? "게이지 (방장 PC에서만 보여요)" : $"게이지 {s.UltGauge:0}%");
                // R1027: the Pawn Rush ultimate's own keys while it runs (its pawn takes the clicks and the jump).
                if (SwordReworkNow.Has(SwordFeature.RushUlt)) GUILayout.Label("폰 러쉬 궁극기 — 쓰는 동안 칼은 넣고 이 키로: " + SwordFightSkills.RushUltHow(me.Pawn.Piece), small);
                // R1039 이어서: the match's HUD (its ultimate plates, stamp and skills dock) or the bed's old cards.
                if (GUILayout.Button(matchHud ? "경기 HUD로 보기 켜짐" : "경기 HUD로 보기 꺼짐", matchHud ? selected : button)) matchHud = !matchHud;
                GUILayout.Label($"차는 양: 1초마다 {t.UltPerSecond:0.##}% · 적을 넘어뜨리면 {t.UltPerHit:0.#}% · 내가 넘어지면 {t.UltPerHurt:0.#}% · 다 차면 Q", small);
                if (!client)
                {
                    if (GUILayout.Button("게이지 채우기 (G)", button)) FillUlt(me);
                }
            }

            if (!SwordReworkNow.Has(SwordFeature.Charge)) return;   // 개편판: no charged cut and no hurt meter
            GUILayout.Space(6f);
            GUILayout.Label("<b>모아 베기 (우클릭 꾹)</b>", text);
            if (Game != null && !Game.ClassicControls) GUILayout.Label("지금은 드래그 칼이에요 — Shift+F6으로 클릭 베기로 바꾸면 쓸 수 있어요", small);
            else
            {
                GUILayout.Label($"좌클릭을 누른 채로 {t.Charge1:0.##}초 = 1단 · {t.Charge2:0.##}초 = 2단 → 떼면 기물마다 다른 강한 베기\n모으는 동안 걸음 {t.ChargeMove * 100f:0}% · {t.ChargeHold:0.#}초 넘게 쥐면 저절로 나감 · 맞으면 풀림", small);
                string charge = me.Charging ? $"<color=#FFB060><b>모으는 중 — {me.ChargeLevel}단</b></color>" : "대기";
                GUILayout.Label("상태: " + charge, text);
            }

            GUILayout.Space(6f);
            GUILayout.Label("<b>쌓이는 피해</b>", text);
            GUILayout.Label($"넘어질 때마다 쌓임: 칼 {t.HurtSword:0} · 모아 1단 {t.HurtCharge1:0} · 2단 {t.HurtCharge2:0} · 스킬 {t.HurtSkill:0} · 가장자리 {t.HurtEdge:0} · 궁극기 {t.HurtUlt:0}\n많이 쌓일수록 넘어진 뒤 늦게 일어남 ({t.DownMin:0.##}~{t.DownMax:0.##}배) · 떨어지면 0", small);
            Bar(me.Hurt / 100f, Ember, client ? "나 (방장 PC에서만 보여요)" : $"나 {me.Hurt:0}");
            var foe = NearestTo(me, me.Pawn.Team, false);
            if (foe != null) Bar(foe.Hurt / 100f, Ember, $"{foe.Pawn.DisplayName} {foe.Hurt:0}");
            if (!client && GUILayout.Button("모두 피해 0 (H)", button)) ClearHurt();
        }

        /// <summary>The ultimate's name for the panel and the Q card (R1027: the piece's Pawn Rush one, as the match's Q slot says it).</summary>
        static string UltLabel(PieceKind piece)
        {
            string name = SwordReworkNow.Has(SwordFeature.RushUlt) ? SwordFightSkills.RushUltName(piece) : SwordFightSkills.UltName(piece);
            return string.IsNullOrEmpty(name) ? "궁극기" : name;
        }

        /// <summary>The skill key cards at the bottom right of the view (<see cref="SkillKeyCard"/>, the same cards as the
        /// Pawn Rush and Queen of the Hill beds): F, the piece's skill, at the bottom; E, the edge skill, above it — E in the
        /// piece's colour when it can be used now (blinking), grey otherwise, the cooldown draining it from the top; under
        /// each name, what it is doing, the cooldown left, or what it is waiting for.</summary>
        void EdgeBadge(SwordFightSkills s)
        {
            if (!s.HasSkill) return;
            // The board look's card (R126 colours: the pads' navy, the key in the piece's pad colour), or design A's.
            var pal = SwordFightSkillFx.CardColors(s.Piece);
            bool board = SwordFightSkillFx.BoardLook;
            bool fRunning = s.Stage != SfStage.None, fReady = !fRunning && s.Cooldown <= 0f;
            string fHow = s.Piece == PieceKind.Queen && Trio ? $"{skillKey} 바로 사용" : s.Piece == PieceKind.King ? $"{skillKey} 받아내기 자세" : $"{skillKey} 조준 → 좌클릭";
            SkillKeyCard.Draw(SkillKeyCard.Slot(0), skillKey.ToString(), SwordFightSkills.Name(s.Piece),
                SkillKeyCard.Line(fRunning ? StageName(s) : null, s.Cooldown, fHow), pal, fReady || fRunning, false,
                s.CooldownTotal > 0f ? s.Cooldown / s.CooldownTotal : 0f, board);
            // R1026: Q, the locked rules' ultimate, above E - gold-lit and blinking when ready, its gauge draining the key
            // from the top while it fills.
            if (s.HasUlt)
            {
                bool uRun = s.UltActive, uReady = s.UltReady;
                string uLine = uRun ? (s.RushUltOn ? SwordFightSkills.RushUltHow(s.Piece) : "<b>쓰는 중</b>") : uReady ? "<color=#FFE07A><b>지금 쓸 수 있어요!</b></color>"
                    : LabNetLink.SwordClient ? "게이지는 방장 PC에서" : $"게이지 {s.UltGauge:0}%";
                SkillKeyCard.Draw(SkillKeyCard.Slot(2), GamePad.UltimateName, UltLabel(s.Piece), uLine, pal, uRun || uReady, uReady,
                    uRun ? 0f : 1f - Mathf.Clamp01(s.UltGauge / 100f), board);
            }
            if (s.HasThird)
                SkillKeyCard.Draw(SkillKeyCard.Slot(3), "우", SwordFightSkills.ThirdName(s.Piece),
                    SkillKeyCard.Line(s.ThirdStage != SfThird.None ? s.ThirdDetail : null, s.ThirdCooldown, "우클릭"), pal, s.ThirdStage != SfThird.None || s.ThirdCooldown <= 0f, false,
                    s.ThirdCooldownTotal > 0f ? s.ThirdCooldown / s.ThirdCooldownTotal : 0f, board);
            if (s.EdgeParams == null) return;
            bool ready = s.EdgeReady, running = s.EdgeStage != SfEdge.None || s.DarkOn;
            string line = SkillKeyCard.Line(s.DarkOn ? $"가둠 {s.DarkLeft:0.0}초, E로 마지막 베기" : running ? s.EdgeDetail : null, s.EdgeCooldown,
                ready ? "<color=#FFE07A><b>지금 쓸 수 있어요!</b></color>" : s.EdgeWhy);
            SkillKeyCard.Draw(SkillKeyCard.Slot(1), "E", SwordFightSkills.EdgeName(s.Piece), line, pal, ready || running, ready,
                s.EdgeCooldownTotal > 0f && !s.DarkOn ? s.EdgeCooldown / s.EdgeCooldownTotal : 0f, board);
        }

        void Bar(float fill, Color color, string label)
        {
            var r = GUILayoutUtility.GetRect(10f, 18f, GUILayout.ExpandWidth(true));
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            GUI.DrawTexture(r, bar);
            GUI.color = color;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fill), r.height), bar);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 6f, r.y, r.width, r.height), label, small);
        }
    }
}
