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
    /// 2027-01-01 (R1033 · R1028 · R1029 · R1030 · R1038; the user: "궁극기 밸런스도 맞춰줘 너무 한 기물만 편향 되지 않게 … 아무리 궁극기여도 다
    /// 죽이면 안돼"): how many enemies one cast of each ultimate throws and how many of them fall, counted in the game's own code. On the
    /// match's 4 v 4 board (2.5 m squares, the arena skill test) a caster with three teammates meets four enemies who roam the
    /// board as fighting players do. The caster is played as a fair player would (it goes for whoever it can put over the
    /// edge, with a hand's error); the enemies are played two ways: "busy" - they pay the ultimate no heed - and "wary" -
    /// each sees a warning a human moment later (0.25-0.5 s) and three times in four does the right thing about it.
    /// Results: Logs/SwordUltBalance/casts.csv (a line a cast), report.txt (the table). Options after -ultbalance:
    /// n=12 (casts a piece and a way of play), only=King+Bishop, wit=busy|wary|both, frame=0.5, seed=1,
    /// set=field:value;field:value (PawnRushSkillParams fields tried without a compile). SwordUltBalanceCheck plays it,
    /// Tools/Run-SwordUltBalance.ps1 on the test copy. A count with scripted players, not a play test, not online.
    /// </summary>
    [DefaultExecutionOrder(-79)]   // after the match (-90) and the bed (-80), before the skills (-75) and the swords (-60)
    public sealed class SwordUltBalanceProbe : MonoBehaviour
    {
        public const string Folder = "Logs/SwordUltBalance";
        public const int HdHoleState = 6;   // (RagdollPawn.HdHole: the bishop's hole opening under one, told with DriveState)
        public static bool Done { get; private set; }
        public static int Failures { get; private set; }

        static readonly PieceKind[] Casters = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };
        static readonly PieceKind[] FoePieces = { PieceKind.Rook, PieceKind.Queen, PieceKind.Knight, PieceKind.Bishop };
        static readonly PieceKind[] MatePieces = { PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop };

        sealed class Mind
        {
            public SwordFightPawn f;
            public Vector3 goal;
            public float pause, sprintLeft, patience;
            public int strikes, falls, cuts;   // (cuts: the queen's in it now, and the way of the last)
            public Vector3 cutWay;
            public float struckAt = -99f, out_;   // seconds it could do nothing
            public bool alive = true;
            // what it means to do about a warning, and from when
            public float actAt = -1f, actUntil;
            public Vector3 actAway;
            public bool judged;   // (the rook: one roll of the die an approach)
        }

        struct Job { public PieceKind piece; public bool wary; public int index; }

        readonly List<Job> jobs = new List<Job>();
        readonly List<Mind> foes = new List<Mind>(), mates = new List<Mind>();
        int foeCount = 4;
        readonly StringBuilder rows = new StringBuilder(), said = new StringBuilder();
        readonly Dictionary<(PieceKind, bool), List<(int hit, int fell, float lost, float took, int train, bool self)>> count =
            new Dictionary<(PieceKind, bool), List<(int, int, float, float, int, bool)>>();
        SwordFightSkillBed bed;
        SwordFightPawn hero;
        PawnRushSkillParams numbers;
        System.Random dice = new System.Random(1);
        int at = -1, samples = 12, sinceRound;
        float frame = 0.5f, clock, endedAt, settle, waited, aimErrTurn, aimErrAt, clickAt;
        readonly StringBuilder fallsText = new StringBuilder();
        bool cleared, ready, cast, over, pressed, selfFell;
        int train;
        string only = "", wit = "both", sets = "";
        double began;

        float Range(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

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
                if (given[i] != "-ultbalance") continue;
                foreach (string part in given[i + 1].Split(','))
                {
                    int cut = part.IndexOf('=');
                    if (cut < 0) continue;
                    string k = part.Substring(0, cut), v = part.Substring(cut + 1);
                    if (k == "n") samples = Mathf.Max(1, int.Parse(v, CultureInfo.InvariantCulture));
                    else if (k == "frame") frame = float.Parse(v, CultureInfo.InvariantCulture);
                    else if (k == "seed") dice = new System.Random(int.Parse(v, CultureInfo.InvariantCulture));
                    else if (k == "only") only = v;
                    else if (k == "foes") foeCount = Mathf.Clamp(int.Parse(v, CultureInfo.InvariantCulture), 1, 4);
                    else if (k == "wit") wit = v;
                    else if (k == "set") sets = v;
                }
            }
            UnityEngine.Random.InitState(20270101);
            foreach (var p in Casters)
            {
                if (only.Length > 0 && Array.IndexOf(only.Split('+'), p.ToString()) < 0) continue;
                for (int w = 0; w < 2; w++)
                {
                    if (wit == "busy" && w == 1 || wit == "wary" && w == 0) continue;
                    for (int i = 0; i < samples; i++) jobs.Add(new Job { piece = p, wary = w == 1, index = i });
                }
            }
            rows.AppendLine("piece,foes,index,hit,fell,lost_s,took_s,train,self_fell,falls");
            RagdollPawn.SkillFx += Hear;
        }

        void OnDestroy()
        {
            RagdollPawn.SkillFx -= Hear;
            Time.captureDeltaTime = 0f;
        }

        void Update()
        {
            LateUpdate();
            if (Done || !ready) return;
            Quiet();
            Time.maximumDeltaTime = 4f;
            Time.captureDeltaTime = frame;
            if (Time.timeScale != 1f) Time.timeScale = 1f;
        }

        // (Nothing is drawn: no picture decides anything here.)
        void LateUpdate() { foreach (var eye in Camera.allCameras) eye.cullingMask = 0; }

        object Private(string field) => typeof(SwordFightSkillBed).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(bed);

        /// <summary>The ultimates' pictures and sounds rest too.</summary>
        void Quiet()
        {
            if (Private("rushFx") is Behaviour fx && fx != null && fx.enabled) fx.enabled = false;
            if (Private("rushSfx") is Behaviour sfx && sfx != null && sfx.enabled) sfx.enabled = false;
        }

        bool Ready()
        {
            if (ready) return true;
            if (bed == null) bed = FindFirstObjectByType<SwordFightSkillBed>();
            if (bed == null || bed.Local == null || bed.Local.Skills == null || bed.Floor == null || !bed.Floor.Find()) return false;
            if (FindFirstObjectByType<SwordFightArenaStage>() != null && bed.Floor.Snap <= 0f) return false;
            if (Time.fixedTime < 1f) return false;
            hero = bed.Local;
            if (!cleared)
            {
                // (Once: the new ones get their skills a frame later, and must still be here then.)
                cleared = true;
                foreach (var other in new List<SwordFightPawn>(bed.Game.Fighters.Values)) if (other != hero) bed.Game.Remove(other.Id);
            }
            var a = bed.Ensure(0, foeCount - 1);
            var b = bed.Ensure(1, foeCount);
            foreach (var f in a) if (f.Skills == null) return false;
            foreach (var f in b) if (f.Skills == null) return false;
            for (int i = 0; i < a.Count; i++) { bed.SetPieceNow(a[i], MatePieces[i]); a[i].Scripted = true; mates.Add(new Mind { f = a[i] }); }
            for (int i = 0; i < b.Count; i++) { bed.SetPieceNow(b[i], FoePieces[i]); b[i].Scripted = true; foes.Add(new Mind { f = b[i] }); }
            bed.unlimited = false;
            bed.matchHud = false;
            bed.FxLayer.hitStop = bed.FxLayer.slowMotion = bed.FxLayer.shake = bed.FxLayer.effects = false;
            bed.FxLayer.enabled = false;
            if (bed.Sfx != null) bed.Sfx.enabled = false;
            typeof(SwordFightSkillBed).GetField("showPanel", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(bed, false);
            numbers = Private("rushParams") as PawnRushSkillParams;
            if (numbers == null) return false;
            foreach (string one in sets.Split(';'))
            {
                var kv = one.Split(':');
                if (kv.Length != 2) continue;
                var field = typeof(PawnRushSkillParams).GetField(kv[0]);
                if (field == null) { Failures++; said.AppendLine("no such number: " + kv[0]); continue; }
                object v = field.FieldType == typeof(bool) ? kv[1] == "1" || kv[1] == "true"
                    : field.FieldType == typeof(int) ? int.Parse(kv[1], CultureInfo.InvariantCulture)
                    : (object)float.Parse(kv[1], CultureInfo.InvariantCulture);
                field.SetValue(numbers, v);
                said.AppendLine($"set {kv[0]} = {v}");
            }
            ready = true;
            Debug.Log($"[SwordUltBalance] board {bed.Floor.Area}, squares {numbers.famSquare} m, {jobs.Count} casts");
            return true;
        }

        // ---------------------------------------------------------------- the board

        Rect Area => bed.Floor.Area;
        float C => numbers.famSquare;
        bool OnBoard(Vector3 p, float inset = 0f) =>
            p.x > Area.xMin + inset && p.x < Area.xMax - inset && p.z > Area.yMin + inset && p.z < Area.yMax - inset;
        bool ByStatue(Vector3 p, float pad = 0.7f)
        {
            foreach (int cell in SwordBoard.Obstacles)
            {
                SwordBoard.Centre(cell, C, out double cx, out double cz);
                if (Mathf.Abs(p.x - (float)cx) < C * 0.5f + pad && Mathf.Abs(p.z - (float)cz) < C * 0.5f + pad) return true;
            }
            return false;
        }
        Vector3 Spot(float inset)
        {
            for (int i = 0; i < 60; i++)
            {
                var p = new Vector3(Range(Area.xMin + inset, Area.xMax - inset), 0f, Range(Area.yMin + inset, Area.yMax - inset));
                if (!ByStatue(p)) return p;
            }
            return Vector3.zero;
        }
        bool Free(Vector3 p, float apart)
        {
            if (Flat(hero.Pawn.Hips.position - p).magnitude < apart) return false;
            foreach (var m in foes) if (Flat(m.f.Pawn.Hips.position - p).magnitude < apart) return false;
            foreach (var m in mates) if (Flat(m.f.Pawn.Hips.position - p).magnitude < apart) return false;
            return true;
        }
        void Put(SwordFightPawn f, Vector3 where)
        {
            f.Pawn.Teleport(new Vector3(where.x, bed.Floor.Top + f.Pawn.standHeight + 0.02f, where.z), Vector3.forward);
            f.StopCombat();
            f.Skills.ResetSkill();
            f.EndProtection();
        }

        // ---------------------------------------------------------------- one cast

        void Begin()
        {
            var j = jobs[at];
            if (bed.Floor.Collapses.Count > 0) bed.Floor.ClearAll();
            if (hero.Pawn.Piece != j.piece) bed.SetPieceNow(hero, j.piece);
            foreach (var m in foes) m.f.Pawn.Teleport(new Vector3(60f, 5f, 0f), Vector3.forward);
            foreach (var m in mates) m.f.Pawn.Teleport(new Vector3(-60f, 5f, 0f), Vector3.forward);
            Put(hero, Spot(2.6f));
            hero.Skills.AddUlt(100f);   // (ahead of the key: the pawns are given the ultimates' numbers a frame after it is full)
            foreach (var m in foes) Place(m);
            foreach (var m in mates) Place(m);
            settle = 0.9f;
            cast = over = pressed = selfFell = false;
            clock = endedAt = clickAt = aimErrAt = 0f;
            train = 0;
        }

        void Place(Mind m)
        {
            Vector3 p = Vector3.zero;
            for (int i = 0; i < 40; i++) { p = Spot(1f); if (Free(p, 1.4f)) break; }
            Put(m.f, p);
            m.goal = Spot(1f);
            m.pause = Range(0f, 0.4f);
            m.sprintLeft = 0f;
            m.patience = 1f;
            m.strikes = m.falls = m.cuts = 0;
            m.struckAt = -99f;
            m.out_ = 0f;
            m.alive = true;
            m.actAt = -1f;
            m.judged = false;
        }

        void FixedUpdate()
        {
            if (Done || !Ready()) return;
            float dt = Time.fixedDeltaTime;
            if (at < 0) { Next(); return; }
            if (!pressed && settle > 0f)
            {
                bool all = hero.Alive;
                foreach (var m in foes) all &= m.f.Alive;
                foreach (var m in mates) all &= m.f.Alive;
                if (!all)
                {
                    waited += dt;
                    if (waited > 20f) { Failures++; Debug.LogError("[SwordUltBalance] FAIL: a piece never came back"); Finish(); }
                    return;
                }
                if (waited >= 0f) { waited = -1f; Begin(); return; }
                settle -= dt;
                Roam(dt);
                hero.SetInput(new PawnInput { aim = Vector3.forward, ability2 = true });
                if (settle > 0f) return;
                if (hero.Pawn.State != PawnState.Active) { settle = 0.3f; return; }
                hero.Skills.PressUlt();
                pressed = true;
                clock = 0f;
                return;
            }
            clock += dt;
            Roam(dt);
            if (hero.Alive) DriveHero(dt);
            else if (!selfFell) selfFell = true;
            foreach (var m in foes)
            {
                bool alive = m.f.Alive;
                if (m.alive && !alive && clock - m.struckAt < 5f)
                {
                    m.falls++;
                    fallsText.Append($" {m.f.name}+{clock - m.struckAt:0.0}s");
                }
                if (!m.alive && alive) { m.struckAt = -99f; m.cuts = 0; }
                m.alive = alive;
                if (alive && (m.f.Pawn.State != PawnState.Active || m.f.Pawn.HolyChained)) m.out_ += dt;
            }
            if (hero.Pawn.ActiveSkill == PawnRushSkillIds.KingWalk && hero.Pawn.SkillRunning) train = Mathf.Max(train, (hero.Pawn.PlanNote >> RagdollPawn.KwTrainShift) & RagdollPawn.KwTrainMask);
            if (!cast && clock > 1.5f) { Failures++; Debug.LogError($"[SwordUltBalance] FAIL: {jobs[at].piece}'s did not start"); Next(); return; }
            if (cast && !over && !hero.Skills.UltActive) { over = true; endedAt = clock; }
            if (over && clock > endedAt + 3f || clock > 25f) End();
        }

        void Hear(SkillFxEvent e)
        {
            if (!pressed || hero == null || e.by != hero.Pawn) return;
            bool wary = at >= 0 && at < jobs.Count && jobs[at].wary;
            switch (e.kind)
            {
                case SkillFxKind.UltCast: cast = true; break;
                case SkillFxKind.UltStrike:
                    // (체크메이트 일섬 tells each cut too, size 0: only the blow at its end is a hit here.)
                    bool cut = hero.Pawn.ActiveSkill == PawnRushSkillIds.CheckmateCut && e.size < 0.5f;
                    foreach (var m in foes)
                        if (m.f.Pawn == e.target)
                        {
                            m.struckAt = clock;
                            if (cut) { m.cuts = e.count; m.cutWay = e.dir; }
                            else m.strikes++;
                        }
                    break;
                case SkillFxKind.DriveWarn when wary && hero.Pawn.ActiveSkill == PawnRushSkillIds.CheckmateCut:
                    // The groove: whoever stands on it steps off its nearer side.
                    foreach (var m in foes)
                    {
                        Vector3 d = Flat(m.f.Pawn.FeetPoint - e.at), side = new Vector3(e.dir.z, 0f, -e.dir.x);
                        float along = Vector3.Dot(d, e.dir), off = Vector3.Dot(d, side);
                        if (along < -1f || along > e.size + 1.5f || Mathf.Abs(off) > numbers.cmHalf + 0.6f) continue;
                        Dodge(m, off >= 0f ? side : -side, 0.6f);
                    }
                    break;
                case SkillFxKind.DriveWarn when wary && hero.Pawn.Piece == PieceKind.King:
                    // The fan: whoever stands in it steps out of its nearer side (or back out of its reach).
                    foreach (var m in foes)
                    {
                        Vector3 d = Flat(m.f.Pawn.FeetPoint - e.at);
                        float angle = Vector3.SignedAngle(e.dir, d, Vector3.up);
                        if (d.magnitude > e.size + 1f || Mathf.Abs(angle) > numbers.kwWaveHalf + 8f) continue;
                        Dodge(m, Quaternion.AngleAxis(angle >= 0f ? 90f : -90f, Vector3.up) * d.normalized, 0.7f);
                    }
                    break;
                case SkillFxKind.DriveWarn when wary && hero.Pawn.Piece == PieceKind.Queen:
                    foreach (var m in foes)
                    {
                        Vector3 d = Flat(m.f.Pawn.FeetPoint - e.at);
                        if (d.magnitude < e.size + 0.6f) Dodge(m, d.magnitude > 0.2f ? d.normalized : Vector3.right, 0.9f);
                    }
                    break;
                case SkillFxKind.UltGo when wary && hero.Pawn.Piece == PieceKind.Knight:
                    foreach (var m in foes)
                    {
                        Vector3 d = Flat(m.f.Pawn.FeetPoint - e.at);
                        if (d.magnitude > numbers.nmStomp + 1.5f && m.f.Pawn != e.target) continue;
                        Vector3 side = new Vector3(e.dir.z, 0f, -e.dir.x);
                        Dodge(m, Vector3.Dot(d, side) >= 0f ? side : -side, 1f);
                    }
                    break;
                case SkillFxKind.DriveState when wary && hero.Pawn.Piece == PieceKind.Bishop && e.count == HdHoleState && e.target != null:
                    foreach (var m in foes)
                        if (m.f.Pawn == e.target)
                        {
                            Vector3 d = Flat(m.f.Pawn.FeetPoint - e.at), run = Flat(m.f.Pawn.Hips.linearVelocity);
                            // Out of the hole it sees: away from its middle; running at it, back the way it came.
                            Vector3 way = run.magnitude > 1f ? -run.normalized : d.magnitude > 0.2f ? d.normalized : Vector3.right;
                            Dodge(m, way, 0.8f);
                        }
                    break;
            }
        }

        /// <summary>A wary one's answer to a warning: a human moment later, and three times in four at all; never off the board.</summary>
        void Dodge(Mind m, Vector3 way, float seconds)
        {
            if (!m.f.Alive || Range(0f, 1f) > 0.75f) return;
            Vector3 p = m.f.Pawn.FeetPoint;
            if (!OnBoard(p + way * 2f, 0.6f))
            {
                Vector3 back = -way;
                way = OnBoard(p + back * 2f, 0.6f) ? back : -Flat(p).normalized;
            }
            m.actAt = clock + Range(0.25f, 0.5f);
            m.actUntil = m.actAt + seconds;
            m.actAway = way;
        }

        // ---------------------------------------------------------------- everyone but the caster

        void Roam(float dt)
        {
            bool wary = jobs[at].wary;
            if (wary && pressed && cast && !over && hero.Pawn.Piece == PieceKind.Rook && hero.Pawn.ActiveSkill == PawnRushSkillIds.RookRoll)
                foreach (var m in foes)
                {
                    // The column coming at it within 0.6 s: aside.
                    Vector3 v = Flat(hero.Pawn.Hips.linearVelocity), d = Flat(m.f.Pawn.FeetPoint - hero.Pawn.Hips.position);
                    float speed = v.magnitude, along = speed > 0.5f ? Vector3.Dot(d, v / speed) : -1f;
                    bool comes = along > 0f && along < speed * 0.9f + 1f && (d - v / Mathf.Max(0.1f, speed) * along).magnitude < numbers.rrLength * 0.5f + 1f;
                    if (!comes) { m.judged = false; continue; }
                    if (m.judged) continue;
                    m.judged = true;
                    Vector3 side = d - v / speed * along;
                    if (side.magnitude < 0.1f) side = new Vector3(v.z, 0f, -v.x);
                    Dodge(m, side.normalized, 0.6f);
                }
            foreach (var m in foes) Walk(m, dt);
            foreach (var m in mates) Walk(m, dt);
        }

        void Walk(Mind m, float dt)
        {
            var f = m.f;
            if (!f.Alive) return;
            Vector3 p = f.Pawn.FeetPoint, move = Vector3.zero;
            bool sprint = false;
            m.sprintLeft -= dt;
            m.patience -= dt;
            if (m.actAt >= 0f && clock >= m.actAt && clock < m.actUntil && pressed)
            {
                move = m.actAway;
                sprint = true;
                if (!OnBoard(p + move * 1.2f, 0.3f)) move = -Flat(p).normalized;
            }
            else if (m.pause > 0f) m.pause -= dt;
            else
            {
                Vector3 to = Flat(m.goal - p);
                if (to.magnitude < 0.5f || m.patience <= 0f)
                {
                    m.goal = Spot(1f);
                    m.patience = Range(0.7f, 2.2f);
                    m.pause = Range(0f, 1f) < 0.35f ? Range(0.2f, 0.7f) : 0f;
                    if (Range(0f, 1f) < 0.35f) m.sprintLeft = Range(0.5f, 1.2f);
                }
                else move = to.normalized;
                sprint = m.sprintLeft > 0f;
                if (ByStatue(p + move * 0.8f, 0.4f)) m.goal = Spot(1f);
                if (!OnBoard(p + move * 0.9f, 0.4f)) move = -Flat(p).normalized;
            }
            f.SetInput(new PawnInput { move = move, aim = move.sqrMagnitude > 0.01f ? move : f.Pawn.Facing, sprint = sprint, ability2 = true });
        }

        // ---------------------------------------------------------------- the caster, played fairly

        /// <summary>Those it may still take: on the board, not struck yet by this one (or back from a fall), not protected.</summary>
        List<Mind> Left()
        {
            var l = new List<Mind>();
            foreach (var m in foes)
                if (m.f.Alive && m.f.Protection <= 0f && (m.struckAt < 0f || hero.Pawn.ActiveSkill == PawnRushSkillIds.CheckmateCut) && OnBoard(m.f.Pawn.FeetPoint) && m.f.Pawn.Hips.position.y > bed.Floor.Top) l.Add(m);
            return l;
        }

        static Vector3 Ahead(Mind m, float t) => m.f.Pawn.FeetPoint + Flat(m.f.Pawn.Hips.linearVelocity) * t;

        void DriveHero(float dt)
        {
            var p = hero.Pawn;
            var left = Left();
            Vector3 me = p.FeetPoint, move = Vector3.zero, aim = Flat(p.Facing).normalized;
            bool click = false, sprint = false;
            if (clock > aimErrAt) { aimErrAt = clock + 0.4f; aimErrTurn = Range(-6f, 6f); }
            Mind near = null;
            foreach (var m in left) if (near == null || Flat(m.f.Pawn.FeetPoint - me).sqrMagnitude < Flat(near.f.Pawn.FeetPoint - me).sqrMagnitude) near = m;
            float t = p.SkillRunning ? p.PlanTime : 0f, stay = p.DriveSeconds - t;
            if (near != null && cast && !over)
                switch (p.Piece)
                {
                    case PieceKind.King:
                    {
                        // To the inner side of the nearest, then the way that puts the most of them over the edge.
                        Vector3 e = Ahead(near, 0.4f), inner = e - Flat(e).normalized * 3.2f;
                        Vector3 to = Flat(inner - me);
                        if (to.magnitude > 0.6f) move = to.normalized;
                        float best = 0f;
                        Vector3 way = aim;
                        for (int a = 0; a < 36; a++)
                        {
                            Vector3 w = Quaternion.Euler(0f, a * 10f, 0f) * Vector3.forward;
                            float worth = 0f;
                            foreach (var m in left)
                            {
                                Vector3 d = Flat(Ahead(m, 0.35f) - me);
                                if (d.magnitude > numbers.kwWaveReach - 0.8f || Vector3.Angle(w, d) > numbers.kwWaveHalf - 6f) continue;
                                worth += OnBoard(Ahead(m, 0.35f) + d.normalized * numbers.kwThrow * 0.95f) ? 0.4f : 1f;
                            }
                            if (worth > best) { best = worth; way = w; }
                        }
                        aim = Turn(way);
                        // (Two at once, or one after a look round; anyone at all when the time runs out.)
                        click = clock > clickAt && t > 0.9f && (best >= 1.9f || best >= 1f && t > 2f || best > 0f && stay < 3.2f);
                        if (click) clickAt = clock + numbers.kwWarn + numbers.kwWaveGap + Range(0.15f, 0.4f);
                        break;
                    }
                    case PieceKind.Queen when p.ActiveSkill == PawnRushSkillIds.CheckmateCut:
                    {
                        // The way whose cut is worth the most: over the edge at the end, or one more cut in them, and then near
                        // the others for the next. She picks it a human moment after she may, and waits a little for a good one.
                        if (p.CmStageNow != RagdollPawn.CmAim) { cutFrom = clock; cutAt = clock + Range(0.2f, 0.45f); }
                        Vector3 way = aim;
                        float best = -1f;
                        int more = numbers.cmCuts - 1 - p.CmCutsNow;
                        for (int a = 0; a < 72; a++)
                        {
                            Vector3 w = Quaternion.Euler(0f, a * 5f, 0f) * Vector3.forward, side = new Vector3(w.z, 0f, -w.x);
                            float longs = 0f, worth = 0f;
                            while (longs < numbers.cmLength && OnBoard(me + w * (longs + 0.25f), 0.3f) && !ByStatue(me + w * (longs + 0.25f), 0.35f)) longs += 0.25f;
                            foreach (var m in left)
                            {
                                Vector3 e = Ahead(m, 0.35f), d = Flat(e - me);
                                float along = Vector3.Dot(d, w);
                                bool struck = along > -0.4f && along < longs + 0.4f && Mathf.Abs(Vector3.Dot(d, side)) < numbers.cmHalf - 0.1f;
                                int cuts = Mathf.Min(3, m.cuts + (struck ? 1 : 0));
                                if (cuts > 0) worth += OnBoard(e + (struck ? w : m.cutWay) * CutThrow(cuts) * 0.95f) ? 0.3f + 0.1f * cuts : 1f;
                                if (more > 0) worth += 0.2f * Mathf.Clamp01(1f - Flat(e - me - w * longs).magnitude / (numbers.cmLength + 1f));
                            }
                            if (worth > best) { best = worth; way = w; }
                        }
                        float had = 0f;
                        foreach (var m in left) if (m.cuts > 0) had += OnBoard(m.f.Pawn.FeetPoint + m.cutWay * CutThrow(m.cuts) * 0.95f) ? 0.3f + 0.1f * m.cuts : 1f;
                        aim = Turn(way);
                        click = p.CmStageNow == RagdollPawn.CmAim && clock > cutAt && (best - had >= 0.9f || clock - cutFrom > 0.6f);
                        break;
                    }
                    case PieceKind.Queen:
                    {
                        // The spot whose blast takes the most of them, from their inner side.
                        float best = 0f;
                        Vector3 spot = near.f.Pawn.FeetPoint;
                        foreach (var m in left)
                            for (int k = 0; k < 3; k++)
                            {
                                Vector3 e = Ahead(m, 0.5f), s = e - Flat(e).normalized * (0.6f + k * 0.8f);
                                float worth = 0f;
                                foreach (var o in left)
                                {
                                    Vector3 d = Flat(Ahead(o, 0.5f) - s);
                                    if (d.magnitude > numbers.qdRadius - 0.4f) continue;
                                    worth += OnBoard(Ahead(o, 0.5f) + d.normalized * numbers.qdThrow * 0.95f) ? 0.4f : 1f;
                                }
                                worth -= Flat(s - me).magnitude * 0.02f;
                                if (worth > best) { best = worth; spot = s; }
                            }
                        Vector3 to = Flat(spot - me);
                        if (to.magnitude > 1f) move = to.normalized;
                        aim = Look(p, spot, 0.5f);
                        click = clock > clickAt && t > 1.1f && to.magnitude < numbers.qdReach - 0.5f && (best >= 1.7f || best >= 0.7f && t > 1.6f || stay < 2.5f);
                        if (click) clickAt = clock + numbers.qdDiveTime + numbers.qdLandHold + numbers.qdRiseTime + Range(0.1f, 0.35f);
                        break;
                    }
                    case PieceKind.Rook:
                    {
                        Vector3 c = p.Hips.position, v = Flat(p.Hips.linearVelocity), dir = p.PlanDir;
                        float speed = Mathf.Max(2f, v.magnitude);
                        Mind pick = null;
                        float least = float.MaxValue;
                        foreach (var m in left)
                        {
                            Vector3 d = Flat(m.f.Pawn.FeetPoint - c);
                            float cost = d.magnitude + Vector3.Angle(dir, d) * 0.05f;
                            if (cost < least) { least = cost; pick = m; }
                        }
                        Vector3 want = Flat(Ahead(pick, Mathf.Clamp(Flat(pick.f.Pawn.FeetPoint - c).magnitude / speed, 0f, 0.6f)) - c).normalized;
                        move = Turn(want);
                        // The edge ahead within the turn it takes: round toward the middle first.
                        float look = speed * 0.42f + 1.2f;
                        if (!OnBoard(c + dir * look, 0.4f)) move = -Flat(c).normalized;
                        aim = move;
                        break;
                    }
                    case PieceKind.Knight:
                    {
                        Mind pick = null;
                        float least = float.MaxValue;
                        foreach (var m in left)
                        {
                            Vector3 e = m.f.Pawn.FeetPoint, d = Flat(e - me);
                            if (d.magnitude > numbers.nmRange0 + 1f || ByStatue(e, 0f)) continue;
                            float cost = d.magnitude - (OnBoard(e + d.normalized * numbers.nmBounce * 0.95f) ? 0f : 4f);
                            if (cost < least) { least = cost; pick = m; }
                        }
                        if (pick == null) { move = Flat(near.f.Pawn.FeetPoint - me).normalized; aim = move; break; }
                        aim = Look(p, pick.f.Pawn.FeetPoint + Vector3.up * 0.8f, 0.4f);
                        move = Flat(aim).normalized;
                        click = clock > clickAt && t > 0.3f;
                        if (click) clickAt = clock + Range(0.2f, 0.4f);
                        break;
                    }
                }
            else if (p.Piece == PieceKind.Rook && cast && !over)
            {
                Vector3 c = p.Hips.position, dir = p.PlanDir;
                if (!OnBoard(c + dir * 5f, 0.4f)) move = -Flat(c).normalized;
                else move = Quaternion.Euler(0f, 60f, 0f) * dir;
                aim = move;
            }
            hero.SetInput(new PawnInput { move = move, aim = aim, sprint = sprint, shove = click, shoveHeld = click, ability2 = hero.ClassicControls });
        }

        float cutAt, cutFrom;
        float CutThrow(int cuts) => cuts >= 3 ? numbers.cmThrow3 : cuts == 2 ? numbers.cmThrow2 : numbers.cmThrow1;

        Vector3 Turn(Vector3 way) => Quaternion.Euler(0f, aimErrTurn, 0f) * way;

        /// <summary>The look that meets <paramref name="point"/>, a hand's error off (m).</summary>
        Vector3 Look(RagdollPawn p, Vector3 point, float error)
        {
            Vector3 eye = p.bodies[(int)BodyId.Head].position + Vector3.up * 1.1f;
            float k = aimErrTurn / 6f * error;
            return (point + new Vector3(k, 0f, -k) - eye).normalized;
        }

        // ---------------------------------------------------------------- the count

        void End()
        {
            var j = jobs[at];
            int hit = 0, fell = 0;
            float lost = 0f;
            foreach (var m in foes) { if (m.strikes > 0) hit++; fell += m.falls; lost += m.out_; }
            if (!count.TryGetValue((j.piece, j.wary), out var list)) count[(j.piece, j.wary)] = list = new List<(int, int, float, float, int, bool)>();
            list.Add((hit, fell, lost, endedAt, train, selfFell));
            rows.AppendLine(string.Join(",", j.piece, j.wary ? "wary" : "busy", j.index, hit, fell, lost.ToString("0.0", CultureInfo.InvariantCulture),
                endedAt.ToString("0.0", CultureInfo.InvariantCulture), train, selfFell ? 1 : 0, fallsText));
            fallsText.Clear();
            Next();
        }

        void Next()
        {
            at++;
            pressed = false;
            settle = 1f;
            waited = 0f;
            if (++sinceRound > 6) { sinceRound = 0; bed.Game.ResetRound(); }
            if (at >= jobs.Count) Finish();
        }

        void Finish()
        {
            var r = new StringBuilder();
            r.Append(said);
            r.AppendLine("piece    foes   casts  hit   fell  (0/1/2/3/4+ fell)      most  lost s  took s  train  self fell");
            foreach (var p in Casters)
                for (int w = 0; w < 2; w++)
                {
                    if (!count.TryGetValue((p, w == 1), out var l) || l.Count == 0) continue;
                    float hit = 0f, fell = 0f, lost = 0f, took = 0f, tr = 0f;
                    int most = 0, self = 0;
                    var by = new int[5];
                    foreach (var o in l) { hit += o.hit; fell += o.fell; lost += o.lost; took += o.took; tr += o.train; most = Mathf.Max(most, o.fell); by[Mathf.Min(4, o.fell)]++; if (o.self) self++; }
                    float n = l.Count;
                    r.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-8} {1,-6} {2,4}  {3,4:0.00}  {4,4:0.00}  {5,-22}  {6,3}  {7,6:0.0}  {8,6:0.0}  {9,5:0.0}  {10,3}",
                        p, w == 1 ? "wary" : "busy", l.Count, hit / n, fell / n, string.Join("/", by), most, lost / n, took / n, tr / n, self));
                }
            r.AppendLine($"RESULT {Failures} failed, {jobs.Count} casts, {Time.realtimeSinceStartupAsDouble - began:0} s, game time {Time.time:0} s");
            File.WriteAllText(Folder + "/report.txt", r.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Folder + "/casts.csv", rows.ToString(), new UTF8Encoding(false));
            Debug.Log("[SwordUltBalance]\n" + r);
            Time.captureDeltaTime = 0f;
            Done = true;
        }
    }
}
