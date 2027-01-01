using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229; the user: "스킬 vs 스킬, 스킬 vs 칼 모든 확률을 계산해서 나한테 우선 순위를 표로 보여줘 궁극기는 제외"): what happens when two moves
    /// meet, counted in the game's own code. On the match's board (the arena skill test) two pieces stand within reach of one another, each
    /// uses one move through the doors a player's keys use - the fifteen skills and the sword's cut, every pair of them, a
    /// move against itself too - and it is written down who was struck. Neither walks (but the one who cuts, who keeps within
    /// a sword's reach until his click); each aims at the other all along.
    /// When the second is pressed runs evenly over the whole time in which both are under way and neither has struck yet: from
    /// one move's press to its blow on an idle enemy, either way round (measured first, a move at a time). Which of the two
    /// pieces makes which move is swapped every other try. Two more tries a pair press both at the same moment (index -1, -2).
    /// Results: Logs/SwordPriority/trials.csv (a line a try), report.txt (each move alone and the counts), log.txt (what the skills said).
    /// Options after -swordpriority: n=20 (tries a pair), frame=0.5 (game seconds a frame: only how fast it runs),
    /// only=RookWave+Sword (pairs of these), pair=RookWave-Sword (this pair), ground=Corner (there, whatever the pair), at=12 (one try's offsets only). SwordPriorityCheck plays it,
    /// Tools/Run-SwordPriority.ps1 on the test copy. Not a play test, not online; the ultimates are left out.
    /// </summary>
    [DefaultExecutionOrder(-79)]   // after the match (-90) and the bed (-80), before the skills (-75) and the swords (-60)
    public sealed class SwordPriorityProbe : MonoBehaviour
    {
        public const string Folder = "Logs/SwordPriority";
        public static bool Done { get; private set; }
        public static int Failures { get; private set; }

        public enum Move
        {
            Sword, KingGuard, KingReturn, KingDecree, QueenCrown, QueenDark, QueenChain, RookWave, RookBreach, RookKeep,
            BishopThrow, BishopSlide, BishopShade, KnightFork, KnightFlip, KnightMoon, None,
        }

        const int Moves = 16;
        enum Ground { Open, Near, Corner, CornerNear, BreachNear, Fall }

        sealed class Side
        {
            public SwordFightPawn f;
            public Move move;
            public float at;
            public Vector3 home, way;
            public bool opened, pressed, came, dropped, caged;
            public string named = "";
            public float namedAt = -1f;
            public int downs, uses, edgeUses, thirdUses;
            // what was done to it
            public float struckAt = -1f;
            public string struckBy = "", struckIn = "";
            public bool loose, fell;
            public int shield, parry, shoved;
            public float fast;   // its hips' greatest speed on the floor once a shield has stopped something (m/s)
            // what its own blows came to
            public int held;
            public string phase = "";
            // where its cut's blade went (told of a cut that met nobody)
            public int blades;
            public float nearest = 99f, nearestAt;
            public string nearestHow = "";
            public SwordFightSkills Sk => f.Skills;
            /// <summary>A blow that has just reached it, by name (it counts only if it is struck in the same moment).</summary>
            public void Name(string by, float when) { if (struckAt < 0f && (named.Length == 0 || when - namedAt > 0.03f)) { named = by; namedAt = when; } }
        }

        struct Job { public Move a, b; public Ground ground; public float offset; public int slot, index; public bool solo; }

        readonly List<Job> jobs = new List<Job>();
        readonly Dictionary<(Move, Ground), float> solo = new Dictionary<(Move, Ground), float>();
        readonly StringBuilder trials = new StringBuilder(), alone = new StringBuilder(), said = new StringBuilder();
        SwordFightSkillBed bed;
        SwordFightPawn me, foe;
        Side a, b;
        int at = -1, still, sinceRound, settle, again;
        bool running, soloDone;
        float clock, waited;
        float frame = 0.5f;
        int samples = 20, onlyAt = int.MinValue;
        string only = "", pairs = "";
        Ground? forced;
        double began;

        void Start()
        {
            Done = false;
            Failures = 0;
            began = Time.realtimeSinceStartupAsDouble;
            Application.runInBackground = true;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Directory.CreateDirectory(Folder);
            var given = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < given.Length; i++)
            {
                if (given[i] != "-swordpriority") continue;
                foreach (string part in given[i + 1].Split(','))
                {
                    var kv = part.Split('=');
                    if (kv.Length != 2) continue;
                    if (kv[0] == "n") samples = Mathf.Max(1, int.Parse(kv[1], CultureInfo.InvariantCulture));
                    else if (kv[0] == "frame") frame = float.Parse(kv[1], CultureInfo.InvariantCulture);
                    else if (kv[0] == "at") onlyAt = int.Parse(kv[1], CultureInfo.InvariantCulture);
                    else if (kv[0] == "only") only = kv[1];
                    else if (kv[0] == "pair") pairs = kv[1];
                    else if (kv[0] == "ground") forced = (Ground)Enum.Parse(typeof(Ground), kv[1]);
                }
            }
            trials.AppendLine("a,b,ground,index,offset,slot,a_came,b_came,a_struck,a_by,a_in,b_struck,b_by,b_in,a_fell,b_fell,a_shield,b_shield,a_parry,b_parry,a_shoved,b_shoved,a_held,b_held,a_caged,b_caged,a_fast,b_fast,seconds");
            SwordFightSkills.Fx += OnFx;
            SwordFightSkills.Log += OnLog;
            SwordFightPawn.Struck += OnStruck;
            SwordFightPawn.BoxStruck += OnBlade;
            SwordFightEdgeFloor.KnockedLoose += OnLoose;
        }

        void OnDestroy()
        {
            SwordFightSkills.Fx -= OnFx;
            SwordFightSkills.Log -= OnLog;
            SwordFightPawn.Struck -= OnStruck;
            SwordFightPawn.BoxStruck -= OnBlade;
            SwordFightEdgeFloor.KnockedLoose -= OnLoose;
            Time.captureDeltaTime = 0f;
        }

        void Update()
        {
            LateUpdate();
            if (Done || !soloReady) return;
            // As fast as this PC steps: the same steps of the same length, only more of them a frame.
            Time.maximumDeltaTime = 4f;
            Time.captureDeltaTime = frame;
            if (Time.timeScale != 1f) Time.timeScale = 1f;
        }

        // (Nothing is drawn: no picture decides anything here.)
        void LateUpdate() { foreach (var eye in Camera.allCameras) eye.cullingMask = 0; }

        bool soloReady;

        bool Ready()
        {
            if (soloReady) return true;
            if (bed == null) bed = FindFirstObjectByType<SwordFightSkillBed>();
            if (bed == null || bed.Local == null || bed.Local.Skills == null || bed.Floor == null || !bed.Floor.Find()) return false;
            if (FindFirstObjectByType<SwordFightArenaStage>() != null && bed.Floor.Snap <= 0f) return false;   // the board is laid first
            if (Time.fixedTime < 1f) return false;
            if (SwordReworkNow.Settings == null || SwordReworkNow.Settings.Variant != SwordVariant.Trio) return false;
            me = bed.Local;
            foe = bed.Ensure(1, 1)[0];
            if (foe.Skills == null) return false;
            foreach (var other in new List<SwordFightPawn>(bed.Game.Fighters.Values)) if (other != me && other != foe) bed.Game.Remove(other.Id);
            foe.Scripted = true;
            bed.unlimited = false;
            // The pictures and sounds rest: none of them decides anything, and the hit's stop would hold the clock.
            bed.FxLayer.hitStop = bed.FxLayer.slowMotion = bed.FxLayer.shake = bed.FxLayer.effects = false;
            bed.FxLayer.enabled = false;
            if (bed.Sfx != null) bed.Sfx.enabled = false;
            typeof(SwordFightSkillBed).GetField("showPanel", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(bed, false);
            soloReady = true;
            Plan(true);
            Debug.Log($"[SwordPriority] step {Time.fixedDeltaTime:0.0000} s, floor {bed.Floor.Area}, squares {bed.Floor.Snap} m, {jobs.Count} moves alone first");
            return true;
        }

        // ---------------------------------------------------------------- what is tried

        static PieceKind PieceOf(Move m) =>
            m >= Move.KingGuard && m <= Move.KingDecree ? PieceKind.King : m >= Move.QueenCrown && m <= Move.QueenChain ? PieceKind.Queen
            : m >= Move.RookWave && m <= Move.RookKeep ? PieceKind.Rook : m >= Move.BishopThrow && m <= Move.BishopShade ? PieceKind.Bishop
            : m >= Move.KnightFork && m <= Move.KnightMoon ? PieceKind.Knight : PieceKind.Rook;   // (the one who only cuts, or only stands)

        static bool ByEdge(Move m) => m == Move.RookBreach || m == Move.KnightFlip;
        Ground GroundOf(Move a, Move b)
        {
            if (a == Move.KingReturn || b == Move.KingReturn) return Ground.Fall;
            if (forced.HasValue) return forced.Value;
            bool near = a == Move.Sword || b == Move.Sword, edge = ByEdge(a) || ByEdge(b);
            if (near && (a == Move.RookBreach || b == Move.RookBreach)) return Ground.BreachNear;   // (the squares he breaks, and he beside them)
            return edge ? near ? Ground.CornerNear : Ground.Corner : near ? Ground.Near : Ground.Open;
        }

        bool Wanted(Move x, Move y)
        {
            if (pairs.Length > 0)
            {
                foreach (string one in pairs.Split('+')) if (one == $"{x}-{y}" || one == $"{y}-{x}") return true;
                return false;
            }
            if (only.Length == 0) return true;
            foreach (string name in only.Split('+')) if (name == x.ToString() || name == y.ToString()) return true;
            return false;
        }

        void Plan(bool first)
        {
            jobs.Clear();
            at = -1;
            if (first)
            {
                for (int i = 0; i < Moves; i++)
                {
                    var m = (Move)i;
                    if (m == Move.KingReturn) { jobs.Add(new Job { a = m, b = Move.None, ground = Ground.Fall, solo = true }); continue; }
                    var there = new List<Ground>();
                    for (int j = 0; j < Moves; j++)
                    {
                        var g = GroundOf(m, (Move)j);
                        if (g != Ground.Fall && !there.Contains(g)) there.Add(g);
                    }
                    foreach (var g in there) jobs.Add(new Job { a = m, b = Move.None, ground = g, solo = true });
                }
                return;
            }
            for (int i = 0; i < Moves; i++)
                for (int j = i; j < Moves; j++)
                {
                    Move x = (Move)i, y = (Move)j;
                    if (!Wanted(x, y)) continue;
                    var g = GroundOf(x, y);
                    if (y == Move.KingReturn && x != y) (x, y) = (y, x);   // (he who falls is always the first)
                    float hx = Lands(x, g), hy = Lands(y, g);
                    // Off the board he is only while he falls: nobody uses a skill on him before that.
                    if (g == Ground.Fall) hy = 0.1f;
                    // (One way round first, then the other: a piece changes its shape twice a pair, not every try.)
                    for (int slot = 0; slot < 2; slot++)
                    {
                        for (int k = slot; k < samples; k += 2)
                            if (onlyAt == int.MinValue || k == onlyAt)
                                jobs.Add(new Job { a = x, b = y, ground = g, offset = -hy + (k + 0.5f) / samples * (hx + hy), slot = slot, index = k });
                        if (onlyAt == int.MinValue || onlyAt == -1 - slot) jobs.Add(new Job { a = x, b = y, ground = g, offset = 0f, slot = slot, index = -1 - slot });
                    }
                }
        }

        /// <summary>From its press to its blow on an idle enemy there (s); the king's guard: while it is up.</summary>
        float Lands(Move m, Ground g)
        {
            if (solo.TryGetValue((m, g), out float t) && t > 0f) return t;
            if (m == Move.KingGuard) return bed.skills.kingGuard;
            foreach (var known in solo) if (known.Key.Item1 == m && known.Value > 0f) return known.Value;
            return 1f;
        }

        // ---------------------------------------------------------------- one try

        Side New(SwordFightPawn f, Move move, float press, Vector3 home, Vector3 toward)
        {
            var kind = PieceOf(move);
            if (f.Pawn.Piece != kind) bed.SetPieceNow(f, kind);
            var s = new Side { f = f, move = move, at = press, home = home, way = Flat(toward - home).normalized };
            Put(s, home);
            return s;
        }

        void Put(Side s, Vector3 where)
        {
            s.f.Pawn.Teleport(new Vector3(where.x, bed.Floor.Top + where.y + s.f.Pawn.standHeight + 0.02f, where.z), s.way);
            s.f.StopCombat();
            s.f.SetInput(new PawnInput { aim = s.way, ability2 = true });
            s.f.Skills.ResetSkill();
            s.f.EndProtection();
            s.f.AdoptHurt(0f);
        }

        const float FallX = -3f;

        void Begin()
        {
            var j = jobs[at];
            if (bed.Floor.Collapses.Count > 0) bed.Floor.ClearAll();
            Vector3 pa, pb;
            float e = -bed.Floor.Area.width * 0.5f;   // the near edges (x and z)
            switch (j.ground)
            {
                // (A sword's: a metre apart. Its blade ends about 1.3 m from the hips of the one who cuts, and a piece moves a little as it starts a skill.)
                case Ground.Near: pa = new Vector3(-0.354f, 0f, -0.354f); pb = -pa; break;
                case Ground.Corner: pa = new Vector3(e + 2.4f, 0f, e + 0.8f); pb = new Vector3(e + 0.8f, 0f, e + 2.4f); break;
                case Ground.CornerNear: pa = new Vector3(e + 1.5f, 0f, e + 0.79f); pb = new Vector3(e + 0.79f, 0f, e + 1.5f); break;
                case Ground.BreachNear:
                    // The rook a step off the squares he takes, the other on them.
                    pa = new Vector3(e + 2.35f, 0f, e + 1.8f); pb = new Vector3(e + 1.6f, 0f, e + 2.45f);
                    if (j.b == Move.RookBreach) (pa, pb) = (new Vector3(pb.z, 0f, pb.x), new Vector3(pa.z, 0f, pa.x));
                    break;
                case Ground.Fall:
                    pa = new Vector3(6f, 0f, 6f);   // away until he falls
                    pb = j.b == Move.Sword ? new Vector3(FallX, 0f, e + 0.65f) : j.b == Move.RookBreach ? new Vector3(FallX + 1.7f, 0f, e + 1.4f)
                        : j.b == Move.KnightFlip ? new Vector3(FallX + 0.8f, 0f, e + 0.8f) : j.b == Move.KingReturn ? new Vector3(6f, 0f, 4f)
                        : new Vector3(FallX + 1.1f, 0f, e + 1.3f);
                    break;
                default: pa = new Vector3(-0.813f, 0f, -0.813f); pb = -pa; break;
            }
            float early = 0.12f;
            float ta = early + Mathf.Max(0f, -j.offset), tb = j.b == Move.None ? 99f : early + Mathf.Max(0f, j.offset);
            if (j.ground == Ground.Fall) { ta += 0.12f; tb += 0.12f; }
            var first = j.slot == 0 ? me : foe;
            a = New(first, j.a, ta, pa, j.ground == Ground.Fall ? new Vector3(FallX, 0f, e + 2f) : pb);
            b = New(first == me ? foe : me, j.b, tb, pb, j.ground == Ground.Fall ? new Vector3(FallX, 0f, e - 0.4f) : pa);
            settle = Mathf.CeilToInt(0.35f / Time.fixedDeltaTime);
            clock = 0f;
            still = 0;
            running = false;
        }

        void Launch()
        {
            foreach (var s in new[] { a, b })
            {
                s.downs = s.f.Pawn.Knockdowns;
                s.uses = s.Sk.Uses;
                s.edgeUses = s.Sk.EdgeUses;
                s.thirdUses = s.Sk.ThirdUses;
                s.shield = s.parry = s.shoved = s.held = 0;
                s.struckAt = -1f;
                s.struckBy = s.struckIn = s.named = "";
                s.loose = s.fell = false;
                s.fast = 0f;
            }
            running = true;
            clock = 0f;
        }

        void FixedUpdate()
        {
            if (Done || !Ready()) return;
            float dt = Time.fixedDeltaTime;
            if (at < 0) { Next(); return; }
            if (!running && (!me.Alive || !foe.Alive))
            {
                // Someone fell out and waits to come back: nothing to try meanwhile.
                waited += dt;
                if (waited > 20f) { Failures++; Debug.LogError("[SwordPriority] FAIL: a piece never came back"); Finish(); }
                return;
            }
            waited = 0f;
            if (a == null) { Begin(); return; }
            if (!running)
            {
                Hold(a); Hold(b);
                if (--settle > 0) return;
                if (me.Pawn.State != PawnState.Active || foe.Pawn.State != PawnState.Active)
                {
                    // (Something of the try before reached one of them: stood up again.)
                    if (++again > 10) { Failures++; Debug.LogError("[SwordPriority] FAIL: a piece does not stand"); Finish(); return; }
                    Put(a, a.home); Put(b, b.home);
                    settle = Mathf.CeilToInt(0.35f / dt);
                    return;
                }
                again = 0;
                Launch();
            }
            Watch(a, b); Watch(b, a);
            Drive(a, b); Drive(b, a);
            clock += dt;
            bool over = Over(a, b) && Over(b, a);
            still = over ? still + 1 : 0;
            if (still > 4 || clock > 8f) End();
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        void Hold(Side s) => s.f.SetInput(new PawnInput { aim = s.way, ability2 = true });

        /// <summary>What it is doing now, in one word: the windup, the active part, the recovery, or nothing.</summary>
        static string Phase(SwordFightPawn f)
        {
            var k = f.Skills;
            if (k.DarkOn) return "active";
            if (k.EdgeStage != SfEdge.None) return k.EdgeStage == SfEdge.Aim ? "aim" : k.EdgeStage.ToString().ToLowerInvariant();
            if (k.ThirdStage != SfThird.None) return k.ThirdStage.ToString().ToLowerInvariant();
            if (k.Stage != SfStage.None) return k.Guarding ? "guard" : k.Stage.ToString().ToLowerInvariant();
            return f.Attacking ? "cut" : "idle";
        }

        void Watch(Side s, Side o)
        {
            var p = s.f.Pawn;
            var k = s.Sk;
            if (s.struckAt < 0f && (p.Knockdowns > s.downs || k.Seized || s.loose))
            {
                s.struckAt = clock;
                s.struckIn = s.phase;
                s.struckBy = s.named.Length > 0 && clock - s.namedAt < 0.03f ? s.named : k.Seized ? "Seized" : s.loose ? "Loose" : "?" + p.LastKnockdownCause;
            }
            if (!s.fell && s.move != Move.KingReturn && !k.Submerged && k.ThirdStage == SfThird.None && p.Hips.position.y < bed.Floor.Top - 0.6f) s.fell = true;
            if (s.move == Move.KingReturn && s.came && k.EdgeStage == SfEdge.None && p.Hips.position.y < bed.Floor.Top - 0.6f) s.fell = true;
            if (s.struckAt < 0f) s.phase = Phase(s.f);
            if (s.shield + o.shield > 0) s.fast = Mathf.Max(s.fast, Flat(p.bodies[0].linearVelocity).magnitude);
            if (s.pressed && !s.came)
                s.came = s.move == Move.Sword ? s.f.Attacking : k.Uses > s.uses || k.EdgeUses > s.edgeUses || k.ThirdUses > s.thirdUses
                    || s.move == Move.KingGuard && k.Stage != SfStage.None;
            if (s.pressed && !s.came && k.Caged) s.caged = true;
        }

        bool Busy(Side s)
        {
            var k = s.Sk;
            // The floor he broke goes on falling whatever has become of him.
            foreach (var c in bed.Floor.Collapses)
                if (c.by == k && (c.phase == SwordFightEdgeFloor.Phase.Crack || c.phase == SwordFightEdgeFloor.Phase.Open && c.age < c.crack + 0.3f)) return true;
            if (!s.f.Alive) return false;
            if (k.Stage != SfStage.None && k.Stage != SfStage.Aim || k.EdgeStage != SfEdge.None && k.EdgeStage != SfEdge.Aim) return true;
            return k.DarkOn || k.ThirdStage != SfThird.None || s.f.Attacking;
        }

        /// <summary>Nothing of <paramref name="s"/>'s can strike the other any more (or it has).</summary>
        bool Over(Side s, Side o) => s.move == Move.None || o.struckAt >= 0f || o.fell || clock > s.at + 0.08f && !Busy(s);

        /// <summary>Its keys this step, as its player's: the aim on the other all along, the move at its moment.</summary>
        void Drive(Side s, Side o)
        {
            if (!s.f.Alive) return;
            var k = s.Sk;
            var p = s.f.Pawn;
            float dt = Time.fixedDeltaTime;
            Vector3 there = o.f.Pawn.Hips.position;
            // The king hanging by the edge is aimed at where he comes up.
            float edge = -bed.Floor.Area.width * 0.5f;
            if (o.move == Move.KingReturn && !o.dropped) there = new Vector3(FallX, 0f, edge + 0.4f);
            if (jobs[at].ground == Ground.Fall && s.move == Move.RookBreach) there = new Vector3(FallX - 1.2f, 0f, edge);   // (not the floor under himself)
            Vector3 d = Flat(there - p.Hips.position);
            if (d.magnitude > 0.2f) s.way = d.normalized;
            k.OverrideAim(s.way, new Vector3(there.x, bed.Floor.Top, there.z));
            var input = new PawnInput { aim = s.way, ability2 = true };
            bool now = !s.pressed && clock >= s.at - 1e-4f;
            bool open = !s.opened && clock >= s.at - 2.5f * dt;
            switch (s.move)
            {
                case Move.None: break;
                case Move.Sword:
                    if (now) input.shove = input.shoveHeld = true;
                    else if (!s.pressed && d.magnitude > 1.1f && o.move != Move.KingReturn) input.move = s.way;
                    break;
                case Move.RookWave: case Move.BishopThrow: case Move.KnightFork:
                    if (open) { s.opened = true; k.PressKey(); }
                    if (now) k.Confirm();
                    break;
                case Move.KingGuard: case Move.QueenCrown:
                    if (now) k.PressKey();
                    break;
                case Move.BishopSlide:
                    if (open) { s.opened = true; k.PressEdge(); }
                    if (now) k.PressEdge();
                    break;
                case Move.RookBreach: case Move.KnightFlip:
                    if (now) k.PressEdge();
                    break;
                case Move.KingReturn:
                    if (!s.dropped && clock >= s.at - 0.1f)
                    {
                        s.dropped = true;
                        float x = FallX + (s == b ? 1.6f : 0f);
                        s.way = Vector3.forward;
                        p.Teleport(new Vector3(x, bed.Floor.Top + p.standHeight - 0.1f, edge - 0.45f), Vector3.forward);
                    }
                    if (now) k.PressEdge();
                    break;
                case Move.QueenDark:
                    if (now) k.PressEdge();
                    // Her last cut as soon as it may come with him in reach of it.
                    else if (k.DarkOn && k.EdgeTime >= SwordFightSkills.Third.darkLeast)
                    {
                        if (d.magnitude < SwordFightSkills.Third.darkRadius - 0.2f) k.PressEdge();
                        else input.move = s.way;
                    }
                    break;
                case Move.BishopShade:
                    if (now) k.PressThird();
                    else if (k.ShadeBelow)
                    {
                        if (d.magnitude > 0.3f) input.move = s.way;
                        else if (k.ThirdTime >= SwordFightSkills.Third.bishopLeast) k.PressThird();
                    }
                    break;
                default:
                    if (now) k.PressThird();
                    break;
            }
            if (now) s.pressed = true;
            s.f.SetInput(input);
        }

        // ---------------------------------------------------------------- what was heard

        Side Of(RagdollPawn p) => a != null && a.f != null && a.f.Pawn == p ? a : b != null && b.f != null && b.f.Pawn == p ? b : null;

        void OnFx(SfFxEvent e)
        {
            if (!running) return;
            var hit = Of(e.target);
            switch (e.kind)
            {
                case SfFxKind.KingParry:
                    // (Its target is the one who struck: the guard is the raiser's.)
                    var king = e.by != null ? Of(e.by.Pawn) : null;
                    if (king != null) { if (e.order == (int)SfBlock.Skill) king.shield++; else king.parry++; }
                    return;
                case SfFxKind.QueenCrownParry:
                    if (hit != null) hit.shoved++;
                    return;
                case SfFxKind.KingCounterHit: case SfFxKind.KingLandHit: case SfFxKind.KingDecreeDown: case SfFxKind.KingDecreeHit: case SfFxKind.KingRepel:
                case SfFxKind.QueenCrownHit: case SfFxKind.QueenDarkHit: case SfFxKind.QueenChainCatch: case SfFxKind.QueenChainHit:
                case SfFxKind.RookHit: case SfFxKind.RookKeepHit: case SfFxKind.BishopHit: case SfFxKind.BishopSlideHit: case SfFxKind.BishopShadeHit:
                case SfFxKind.KnightHit: case SfFxKind.KnightKickHit: case SfFxKind.KnightMoonHit: case SfFxKind.KingDrop:
                    hit?.Name(e.kind.ToString(), clock);
                    return;
            }
        }

        void OnStruck(SwordFightPawn by, SwordFightPawn victim)
        {
            if (!running || victim == null) return;
            Of(victim.Pawn)?.Name("Cut", clock);
        }

        /// <summary>A cut's blade, from its grip to its tip, as it is tried against the bodies.</summary>
        void OnBlade(SwordFightPawn by, Vector3 from, Vector3 to, int blows)
        {
            var s = running && by != null ? Of(by.Pawn) : null;
            if (s == null) return;
            var o = s == a ? b : a;
            s.blades++;
            Vector3 h = o.f.Pawn.Hips.position, along = to - from;
            float t = Mathf.Clamp01(Vector3.Dot(h - from, along) / Mathf.Max(1e-6f, along.sqrMagnitude));
            float d = Vector3.Distance(from + along * t, h);
            if (d >= s.nearest) return;
            s.nearest = d;
            s.nearestAt = clock;
            Vector3 mine = s.f.Pawn.Hips.position, way = Flat(h - mine);
            s.nearestHow = $"hips {way.magnitude:0.00} m apart, its body {Vector3.SignedAngle(way, Flat(s.f.Pawn.Hips.transform.forward), Vector3.up):0} deg off, grip {Vector3.Dot(from - mine, way.normalized):0.00} m ahead "
                + $"{from.y - bed.Floor.Top:0.00} m up, tip {to.y - bed.Floor.Top:0.00} m up, the other's hips {h.y - bed.Floor.Top:0.00} m up";
        }

        void OnLoose(SwordFightEdgeFloor.Collapse c, RagdollPawn p)
        {
            if (!running) return;
            var s = Of(p);
            if (s == null) return;
            s.loose = true;
            s.Name(c.by == s.Sk ? "OwnBreach" : "Breach", clock);
        }

        void OnLog(SwordFightSkills s, string line)
        {
            if (!running || a == null) return;
            var by = Of(s.Pawn);
            if (by != null && line.Contains("버팀")) by.held++;
            said.Append(at).Append(soloDone ? "" : "s").Append('\t').Append(clock.ToString("0.000", CultureInfo.InvariantCulture)).Append('\t').AppendLine(line);
        }

        // ---------------------------------------------------------------- the count

        static string N(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        static int I(bool v) => v ? 1 : 0;

        void End()
        {
            running = false;
            var j = jobs[at];
            foreach (var s in new[] { a, b })
                if (s.move == Move.Sword && s.came && (s == a ? b : a).struckAt < 0f)
                    said.AppendLine($"{at}{(soloDone ? "" : "s")}\t{N(s.nearestAt)}\tMISS: {s.blades} blade lines, the nearest {s.nearest:0.00} m from the hips; {s.nearestHow}");
            if (j.solo)
            {
                bool struck = b.struckAt >= 0f || b.fell;
                float after = b.struckAt >= 0f ? b.struckAt - a.at : -1f;
                if (struck) solo[(j.a, j.ground)] = after;
                bool wanted = j.a != Move.KingGuard;
                bool good = a.came && struck == wanted && a.struckAt < 0f && !a.fell;
                if (!good) Failures++;
                string line = $"{(good ? "OK  " : "FAIL")} {j.a} {j.ground}: came {a.came}, struck {struck} {b.struckBy} after {N(after)} s, shoved {b.shoved}; itself struck {a.struckAt >= 0f} {a.struckBy}, fell {a.fell} ({N(clock)} s)";
                alone.AppendLine(line);
                Debug.Log("[SwordPriority] " + line);
            }
            else
                trials.AppendLine(string.Join(",", j.a, j.b, j.ground, j.index, N(j.offset), j.slot, I(a.came), I(b.came),
                    N(a.struckAt), a.struckBy.Replace(',', ' '), a.struckIn, N(b.struckAt), b.struckBy.Replace(',', ' '), b.struckIn, I(a.fell), I(b.fell),
                    a.shield, b.shield, a.parry, b.parry, a.shoved, b.shoved, a.held, b.held, I(a.caged), I(b.caged), N(a.fast), N(b.fast), N(clock)));
            Next();
        }

        void Next()
        {
            a = b = null;
            running = false;
            at++;
            // (Under an hour a round: the bed's clock would end it, and nobody would come back.)
            if (++sinceRound > 60 && me.Alive && foe.Alive) { sinceRound = 0; bed.Game.ResetRound(); }
            if (at < jobs.Count) return;
            if (!soloDone)
            {
                soloDone = true;
                Plan(false);
                Debug.Log($"[SwordPriority] {jobs.Count} tries, {Time.realtimeSinceStartupAsDouble - began:0} s so far");
                Next();
                return;
            }
            Finish();
        }

        void Finish()
        {
            Time.captureDeltaTime = 0f;
            var utf = new UTF8Encoding(false);
            File.WriteAllText(Folder + "/trials.csv", trials.ToString(), utf);
            File.WriteAllText(Folder + "/log.txt", said.ToString(), utf);
            alone.AppendLine($"RESULT {Failures} failed, {(soloDone ? jobs.Count : 0)} tries, {Time.realtimeSinceStartupAsDouble - began:0} s, game time {Time.time:0} s");
            File.WriteAllText(Folder + "/report.txt", alone.ToString(), utf);
            Debug.Log("[SwordPriority] " + $"{Failures} failed, {jobs.Count} tries, {Time.realtimeSinceStartupAsDouble - began:0} s");
            Done = true;
        }
    }
}
