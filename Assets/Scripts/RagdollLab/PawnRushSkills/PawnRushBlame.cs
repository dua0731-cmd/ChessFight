using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using How = ChessFight.Game.PawnRushTease.BlameHow;
using What = ChessFight.Game.PawnRushTease.BlameWhat;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The tease loop's blame and revenge (놀림 고리 1, PawnRushTease; spec 폰러쉬-스킬-재미_12-05/04_구현/요청_놀림고리.md 1절, 4절).
    ///
    /// On the PC that simulates the pieces (offline that PC, online the host - a client's pieces are all network puppets),
    /// when a piece falls over (its Knockdowns rise) or falls (the course's four fall rules: KillVolume, WaterZone,
    /// FallDistanceRespawn, TeamZone; one fall per SameFall), it decides which enemy did it:
    ///   1. that moment's own: the skill hit that floored it (SkillHit, NoteSkillHit), the 콰당! of a hindrance (its giver),
    ///      a dive's tackle (the diver whose Tackles rose);
    ///   2. else the enemy that last grabbed, threw, tackled or hit it with a skill (a hit, a hindrance or a skill's catch)
    ///      within BlameWindow (3 s) - a knockdown blamed on a dive or a body bump counts as such a touch too, and a fall
    ///      uses them all up (the piece goes back to a checkpoint);
    ///   3. else, for a knockdown by a body bump ("캐릭터 충돌") only, the nearest enemy body within BumpRange (2.5 m).
    /// A teammate is never blamed (a team's own accident blames nobody). It works it out as the match play log does
    /// (PawnRushPlayLog, 04_구현/telemetry.md 2절) without depending on it. If the enemy blamed is paying back the last enemy
    /// that did that to it, within RevengeWindow (60 s) and not yet paid back, it is a revenge as well.
    ///
    /// Each goes to every PC as a SkillFxKind.Tease moment on the host's timed stream (the skills' own way); every PC, the
    /// host included, writes what it hears into PawnRushTease and draws "복수!" (PawnRushBlameLook). The pieces are only
    /// read here, after they stepped (DefaultExecutionOrder 1000); nothing is moved.
    ///
    /// Off outside a Pawn Rush round (CourseSkills.SkillTree: not the tutorial, not the practice yard) and with
    /// PawnRushTease.Enabled or PawnRushTease.Blame off; with -noTease it is not even made.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after the pieces (-50) have stepped
    public sealed class PawnRushBlame : MonoBehaviour
    {
        /// <summary>The tease moment's count (SkillFxKind.Tease): the moment in bits 0-2 (these two are this class's; 2-7
        /// are free for the tease and its reply), then a blame's or a revenge's how in bits 3-5 and what in bits 6-7.</summary>
        public const int MomentBlame = 0, MomentRevenge = 1;

        // The knockdown words the pawn itself uses (RagdollPawn.cs, RagdollPawn.Cc.cs).
        const string DiveWords = "다이빙 태클", FlopWords = "콰당!", BumpWords = "캐릭터 충돌";
        const float Never = -1e6f;

        static PawnRushBlame instance;
        static RagdollPawn self;

        sealed class Rec
        {
            public RagdollPawn Pawn;
            public bool Live, Throwing;
            public int Seen, Knockdowns, Tackles, TackleRise;
            public RagdollPawn TouchBy, HitBy, CcBy;
            public Rec Holding;
            public How TouchHow;
            public string HitCause;
            // 12-05 merge: the skill of the last skill touch, hit and hindrance (0: not known) - the blame's skill=, the
            // fall notice's skill name (SkillOf)
            public int TouchSkill, HitSkill, CcSkill;
            public float TouchT = Never, HitT = Never, CcT = Never, LastFallT = Never;
        }

        struct Fall
        {
            public RagdollPawn Pawn;
            public What What;
        }

        readonly Dictionary<RagdollPawn, Rec> recs = new Dictionary<RagdollPawn, Rec>();
        readonly List<Rec> list = new List<Rec>();
        readonly List<Fall> falls = new List<Fall>(8);
        int stamp, warnings;
        float now;
        PawnRushBlameLook look;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // (-noTease: PawnRushTease read it already. The loop's own knob, not the fun test switch: with the switch off it
            // is made and stays idle - Active and Heard ask Enabled - so the editor menu can turn the test on later.)
            if (!PawnRushTease.Knob || instance != null) return;
            var holder = new GameObject("PawnRushBlame");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<PawnRushBlame>();
        }

        static bool Active => PawnRushTease.Enabled && PawnRushTease.Blame && CourseSkills.SkillTree;

        static bool Enemies(RagdollPawn a, RagdollPawn b) => a != null && b != null && a != b && Teams.AreEnemies(a.Team, b.Team);

        void Awake()
        {
            look = gameObject.AddComponent<PawnRushBlameLook>();
            look.enabled = false;
            gameObject.AddComponent<PawnRushTeaseShow>();   // (part B: the teases' pictures and sounds, PawnRushTease.Tease.cs)
        }

        void OnEnable()
        {
            RagdollPawn.SkillFx += OnFx;
            KillVolume.Entered += OnKill;
            WaterZone.Entered += OnWater;
            FallDistanceRespawn.Fell += OnFell;
            TeamZone.Intruded += OnZone;
        }

        void OnDisable()
        {
            RagdollPawn.SkillFx -= OnFx;
            KillVolume.Entered -= OnKill;
            WaterZone.Entered -= OnWater;
            FallDistanceRespawn.Fell -= OnFell;
            TeamZone.Intruded -= OnZone;
            recs.Clear();
            list.Clear();
            falls.Clear();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Warn(Exception e)
        {
            if (warnings++ < 3) Debug.LogWarning("[ChessFight] 놀림 고리: a blame step failed (the game is not affected): " + e);
        }

        // ------------------------------------------------------------------ the query (every PC; for the tease and the HUD)

        /// <summary>The pawn this PC plays (RagdollPawn.IsSelf), or null.</summary>
        public static RagdollPawn Self
        {
            get
            {
                if (self != null && self.IsSelf) return self;
                self = null;
                var all = RagdollPawn.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].IsSelf) { self = all[i]; break; }
                return self;
            }
        }

        /// <summary>The newest blame that named <paramref name="pawn"/> as the enemy who did it: the piece it made fall over
        /// or fall, and how many seconds ago this PC heard it.</summary>
        public static bool LastBlameAsAttacker(RagdollPawn pawn, out RagdollPawn victim, out float age)
        {
            victim = null;
            age = float.PositiveInfinity;
            if (pawn == null || !PawnRushTease.LastBlameAsAttacker(pawn.gameObject, out var b)) return false;
            victim = PawnOf(b.On);
            age = b.Age;
            return true;
        }

        /// <summary>The newest blame on <paramref name="pawn"/>: the enemy that made it fall over or fall, and how many
        /// seconds ago this PC heard it.</summary>
        public static bool LastBlameAsVictim(RagdollPawn pawn, out RagdollPawn attacker, out float age)
        {
            attacker = null;
            age = float.PositiveInfinity;
            if (pawn == null || !PawnRushTease.LastBlameAsVictim(pawn.gameObject, out var b)) return false;
            attacker = PawnOf(b.By);
            age = b.Age;
            return true;
        }

        /// <summary>The newest revenge <paramref name="pawn"/> took: the one it paid back, and how many seconds ago.</summary>
        public static bool LastRevenge(RagdollPawn pawn, out RagdollPawn on, out float age)
        {
            on = null;
            age = float.PositiveInfinity;
            if (pawn == null || !PawnRushTease.LastRevenge(pawn.gameObject, out var b)) return false;
            on = PawnOf(b.On);
            age = b.Age;
            return true;
        }

        /// <summary>MatchNameplate's: <paramref name="target"/> is the enemy that made this PC's pawn fall over or fall within
        /// RevengeNameplateSeconds, not yet paid back - its name shows from farther off (RevengeNameplateRange).</summary>
        public static bool FarName(RagdollPawn target)
        {
            if (!PawnRushTease.Enabled || !PawnRushTease.RevengeNameplate || target == null || !CourseSkills.SkillTree) return false;
            var me = Self;
            if (me == null || me == target) return false;
            var mine = me.gameObject;
            if (!PawnRushTease.LastBlameAsVictim(mine, out var b) || b.By != target.gameObject) return false;
            if (b.Age > PawnRushTease.RevengeNameplateSeconds) return false;
            return !(PawnRushTease.LastRevenge(mine, out var paid) && paid.On == b.By && paid.At >= b.At);
        }

        static RagdollPawn PawnOf(GameObject go) => go != null ? go.GetComponent<RagdollPawn>() : null;

        // ------------------------------------------------------------------ what it hears

        /// <summary>SkillHit's (RagdollPawn.PawnRushSkills.cs), on the PC that simulates <paramref name="target"/>: an
        /// enemy's skill settled on it (pushed, floored, staggered).</summary>
        public static void NoteSkillHit(RagdollPawn by, RagdollPawn target, string cause)
        {
            var me = instance;
            if (me == null || !Active || !Enemies(by, target)) return;
            try
            {
                var r = me.RecOf(target);
                r.HitBy = by;
                r.HitCause = cause;
                r.HitT = Time.time;
                r.HitSkill = SkillOf(by, cause);
                Touch(r, by, How.Skill, Time.time, r.HitSkill);
            }
            catch (Exception e) { me.Warn(e); }
        }

        /// <summary>12-05 merge: which of <paramref name="by"/>'s skills a hit was - the slot skill whose book name the hit's
        /// cause words start with ("힘세지기 (던지기)", "성수병: 엉덩방아"), else the skill under way, else 0 (not known).</summary>
        static int SkillOf(RagdollPawn by, string cause)
        {
            if (by == null) return 0;
            if (!string.IsNullOrEmpty(cause))
            {
                int best = 0, bestLength = 0, n = by.SlotCount;
                for (int k = 0; k < n; k++)
                {
                    int id = by.SlotSkill(k);
                    if (id == 0) continue;
                    string name = PawnRushSkillBook.Name(id);
                    if (string.IsNullOrEmpty(name) || name.Length <= bestLength || !cause.StartsWith(name, StringComparison.Ordinal)) continue;
                    best = id;
                    bestLength = name.Length;
                }
                if (best != 0) return best;
            }
            return by.ActiveSkill;
        }

        // A skill moment's skill: the one under way, else the skill these moments belong to (a wall, a pig or a pit outlives
        // the run that made it), else 0.
        static int SkillOf(RagdollPawn by, SkillFxKind kind)
        {
            int id = by != null ? by.ActiveSkill : 0;
            if (id != 0) return id;
            switch (kind)
            {
                case SkillFxKind.JyBuild: return PawnRushSkillIds.WallBuild;
                case SkillFxKind.JyStrong: return PawnRushSkillIds.Strongman;
                case SkillFxKind.S4Pig: return PawnRushSkillIds.GatePig;
                case SkillFxKind.S4Pit: return PawnRushSkillIds.Pit;
                case SkillFxKind.S4Brick: return PawnRushSkillIds.Brick;
                case SkillFxKind.S4Trip: return PawnRushSkillIds.Trip4;
                case SkillFxKind.KnightRush: return PawnRushSkillIds.KnightRage;   // (its back kick; the leap is under way itself)
                default: return 0;
            }
        }

        void OnFx(SkillFxEvent e)
        {
            if (e.kind == SkillFxKind.Tease)
            {
                try { Heard(e); }
                catch (Exception ex) { Warn(ex); }
                return;
            }
            // The simulating PC's own moments (a client's are replays on puppets): a hindrance or a skill's catch on an
            // enemy, which SkillHit does not see.
            if (!Active || e.target == null || e.by == null || e.by.NetworkPuppet || e.target.NetworkPuppet) return;
            if (!(e.kind == SkillFxKind.S4Cc ? e.count > 0 : Caught(e.kind, e.count)) || !Enemies(e.by, e.target)) return;
            try
            {
                var r = RecOf(e.target);
                int skill = SkillOf(e.by, e.kind);
                if (e.kind == SkillFxKind.S4Cc)
                {
                    // 12-05 review: the skill the giver named (a puddle, a carpet rolling on, a pin's snap - their caster
                    // runs no skill by then), else the skill hit the same enemy landed this very moment (SkillHit just
                    // before, "성수병: 엉덩방아"), before the one under way: a hindrance never takes a known skill to 0.
                    if (e.target.CcGivenSkill != 0) skill = e.target.CcGivenSkill;
                    else if (r.HitBy == e.by && r.HitSkill != 0 && Time.time - r.HitT <= PawnRushTease.MomentWindow) skill = r.HitSkill;
                    r.CcBy = e.by;
                    r.CcT = Time.time;
                    r.CcSkill = skill;
                }
                Touch(r, e.by, How.Skill, Time.time, skill);
            }
            catch (Exception ex) { Warn(ex); }
        }

        // A skill moment that catches a piece without SkillHit or a hindrance (as PawnRushPlayLog.ContactName).
        static bool Caught(SkillFxKind kind, int count)
        {
            switch (kind)
            {
                case SkillFxKind.BishopRopeHook: return count == 0;
                case SkillFxKind.RopeTie: return count == 3;     // R1250: the bishop's end tied round another
                case SkillFxKind.BishopTrip: return true;
                case SkillFxKind.JyRope: return count == 4;
                case SkillFxKind.JyStrong: return count == 2;
                case SkillFxKind.JyBuild: return count == 2;
                case SkillFxKind.S4Pig: return count == 1;
                case SkillFxKind.JyStep: return count == 2;
                case SkillFxKind.S4Trip: return count == 1;
                case SkillFxKind.S4Brick: return count == 1;
                case SkillFxKind.S4Pit: return count == 1;
                default: return false;
            }
        }

        void OnKill(ICharacterDriver who, KillVolume _) => Fallen(who, What.Fall);
        void OnWater(ICharacterDriver who, WaterZone _) => Fallen(who, What.Water);
        void OnFell(ICharacterDriver who, FallDistanceRespawn _) => Fallen(who, What.Fall);
        void OnZone(ICharacterDriver who, TeamZone _) => Fallen(who, What.Zone);

        // Called from physics callbacks: only noted here, judged in the next step (HANDOFF rule 14).
        void Fallen(ICharacterDriver who, What what)
        {
            if (!Active) return;
            var pawn = who is RagdollDriver driver && driver != null ? driver.Pawn : null;
            if (pawn == null || pawn.NetworkPuppet) return;
            // (as the fall notice: the garden's water puts pieces back through a kill volume just under its surface)
            if (what == What.Fall && pawn.Hips != null && WaterZone.SurfaceAt(pawn.Hips.position, out _, 1.5f)) what = What.Water;
            falls.Add(new Fall { Pawn = pawn, What = what });
        }

        // ------------------------------------------------------------------ every step (the simulating PC)

        void FixedUpdate()
        {
            if (!Active)
            {
                if (list.Count > 0)
                {
                    recs.Clear();
                    list.Clear();
                }
                falls.Clear();
                return;
            }
            try { Step(); }
            catch (Exception e) { Warn(e); }
            falls.Clear();
        }

        void Step()
        {
            now = Time.time;
            Refresh();
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (!r.Live) { r.TackleRise = 0; continue; }
                int t = r.Pawn.Tackles;
                r.TackleRise = t - r.Tackles;
                r.Tackles = t;
            }
            for (int i = 0; i < list.Count; i++)
                if (list[i].Live) Grab(list[i]);
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (!r.Live) continue;
                int kd = r.Pawn.Knockdowns;
                bool rose = kd > r.Knockdowns;
                r.Knockdowns = kd;
                if (rose) Down(r);   // (several in one step are one knockdown)
            }
            for (int i = 0; i < falls.Count; i++) FallNow(falls[i]);
        }

        // Every piece in the scene has a record; one that is not a puppet here is live (this PC simulates it).
        void Refresh()
        {
            stamp++;
            var all = RagdollPawn.All;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (p == null || p.Hips == null) continue;
                var r = RecOf(p);
                r.Seen = stamp;
                bool live = !p.NetworkPuppet;
                if (live && !r.Live) Rebase(r);   // (a new host: what it knows starts now)
                r.Live = live;
            }
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var r = list[i];
                if (r.Seen == stamp) continue;
                list.RemoveAt(i);
                recs.Remove(r.Pawn);
            }
        }

        Rec RecOf(RagdollPawn p)
        {
            if (recs.TryGetValue(p, out var r)) return r;
            r = new Rec { Pawn = p, Seen = stamp, Live = !p.NetworkPuppet };
            Rebase(r);
            recs[p] = r;
            list.Add(r);
            return r;
        }

        static void Rebase(Rec r)
        {
            var p = r.Pawn;
            r.Knockdowns = p.Knockdowns;
            r.Tackles = p.Tackles;
            r.TackleRise = 0;
            r.Holding = null;
            r.Throwing = false;
            r.TouchBy = r.HitBy = r.CcBy = null;
            r.TouchT = r.HitT = r.CcT = r.LastFallT = Never;
            r.TouchSkill = r.HitSkill = r.CcSkill = 0;
        }

        // An enemy's grab, throw, tackle or skill on r: the newest is the one a fall goes to. skill: a skill touch's skill
        // (0 for the others, or not known).
        static void Touch(Rec r, RagdollPawn by, How how, float at, int skill = 0)
        {
            if (!Enemies(by, r.Pawn)) return;
            r.TouchBy = by;
            r.TouchHow = how;
            r.TouchT = at;
            r.TouchSkill = how == How.Skill ? skill : 0;
        }

        // Grabs: what r's hands hold that is another piece, a touch every step it is held; a shove while holding is a throw
        // (as PawnRushPlayLog.Grab).
        void Grab(Rec r)
        {
            var p = r.Pawn;
            var held = HeldPawn(p.handL, p) ?? HeldPawn(p.handR, p);
            if (held == r.Holding)
            {
                if (held != null)
                {
                    if (p.Shoving) r.Throwing = true;
                    Touch(held, p, r.Throwing ? How.Throw : How.Grab, now);
                }
                return;
            }
            if (r.Holding != null)
            {
                if (r.Throwing) Touch(r.Holding, p, How.Throw, now);
                r.Holding = null;
                r.Throwing = false;
            }
            if (held == null) return;
            r.Holding = held;
            r.Throwing = false;
            Touch(held, p, How.Grab, now);
        }

        Rec HeldPawn(PawnHand hand, RagdollPawn holder)
        {
            if (hand == null || !hand.IsHolding) return null;
            var collider = hand.HeldCollider;
            if (collider == null || !RagdollPawn.ColliderOwner.TryGetValue(collider, out var owner)) return null;
            if (owner == null || owner == holder) return null;
            return RecOf(owner);
        }

        void Down(Rec r)
        {
            var p = r.Pawn;
            string cause = p.LastKnockdownCause;
            RagdollPawn by = null;
            var how = How.Skill;
            int skill = 0;   // (12-05 merge: the skill, when it was one)
            bool hitNow = r.HitBy != null && now - r.HitT <= PawnRushTease.MomentWindow;
            // 1. that moment's own: the skill that floored it, a hindrance's 콰당! (its giver), a dive's tackle (the diver)
            if (hitNow && cause == r.HitCause) { by = r.HitBy; skill = r.HitSkill; }
            else if (cause == FlopWords && r.CcBy != null && now - r.CcT <= PawnRushTease.MomentWindow) { by = r.CcBy; skill = r.CcSkill; }
            else if (cause == DiveWords)
            {
                by = Tackler(r);
                how = How.Dive;
            }
            else if (hitNow) { by = r.HitBy; skill = r.HitSkill; }
            // 2. else the enemy that last grabbed, threw, tackled or hit it within BlameWindow
            if (by == null && r.TouchBy != null && now - r.TouchT <= PawnRushTease.BlameWindow)
            {
                by = r.TouchBy;
                how = r.TouchHow;
                skill = r.TouchSkill;
            }
            // 3. else a body bump: the nearest enemy body
            if (by == null && cause == BumpWords)
            {
                by = NearestEnemy(r, PawnRushTease.BumpRange);
                how = How.Bump;
            }
            if (!Enemies(by, p)) return;
            // (a fall right after the tackle or the bump is the diver's or the bumper's too: a floored piece that rolls off
            // a ledge is the most common fall, and a bump alone leaves no touch - the one exception to "bumps only for
            // knockdowns")
            if (how == How.Dive || how == How.Bump) Touch(r, by, how, now);
            Decide(by, p, how, What.Down, skill);
        }

        void FallNow(Fall f)
        {
            var p = f.Pawn;
            if (p == null || p.NetworkPuppet) return;
            var r = RecOf(p);
            if (now - r.LastFallT < PawnRushTease.SameFall) return;
            r.LastFallT = now;
            RagdollPawn by = null;
            var how = How.Skill;
            int skill = 0;   // (12-05 merge: the skill, when it was one)
            // 1. a skill hit that very moment; 2. else the enemy that last grabbed, threw, tackled or hit it within BlameWindow
            if (r.HitBy != null && now - r.HitT <= PawnRushTease.MomentWindow) { by = r.HitBy; skill = r.HitSkill; }
            else if (r.TouchBy != null && now - r.TouchT <= PawnRushTease.BlameWindow)
            {
                by = r.TouchBy;
                how = r.TouchHow;
                skill = r.TouchSkill;
            }
            // The fall uses them up: the piece goes back to a checkpoint, and a knockdown there (an obstacle) is not the
            // thrower's again.
            r.TouchBy = r.HitBy = r.CcBy = null;
            r.TouchT = r.HitT = r.CcT = Never;
            r.TouchSkill = r.HitSkill = r.CcSkill = 0;
            if (!Enemies(by, p)) return;
            Decide(by, p, how, f.What, skill);
        }

        // The enemy diver whose tackle count rose this step, nearest to the one it floored.
        RagdollPawn Tackler(Rec r)
        {
            RagdollPawn best = null;
            float bestD = float.MaxValue;
            Vector3 at = r.Pawn.Hips.position;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o == r || !o.Live || o.TackleRise <= 0 || !Enemies(o.Pawn, r.Pawn)) continue;
                float d = (o.Pawn.Hips.position - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = o.Pawn; }
            }
            return best;
        }

        RagdollPawn NearestEnemy(Rec r, float range)
        {
            RagdollPawn best = null;
            float bestD = range * range;
            Vector3 at = r.Pawn.Hips.position;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o == r || !o.Live || o.Pawn == null || o.Pawn.Hips == null || !Enemies(o.Pawn, r.Pawn)) continue;
                float d = (o.Pawn.Hips.position - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = o.Pawn; }
            }
            return best;
        }

        // ------------------------------------------------------------------ telling everyone

        void Decide(RagdollPawn by, RagdollPawn victim, How how, What what, int skill = 0)
        {
            bool revenge = PawnRushTease.Revenge && Owed(by, victim);   // (read before this blame is written down)
            int detail = ((int)how & 7) << 3 | ((int)what & 3) << 6;
            // 12-05 merge: a skill's doing carries the skill - skill= first in the log's words (0: a skill, not known which;
            // no key when it was no skill), and its number in the moment's size (the count's bits are all taken; the size
            // goes over the wire as hundredths up to 655, SkillSync) for every PC's fall notice. Was size 0, read by nobody.
            if (how != How.Skill) skill = 0;
            float size = Mathf.Clamp(skill, 0, 255);
            string kv = (how == How.Skill ? "skill=" + Mathf.Max(0, skill) + " " : "")
                        + "how=" + PawnRushTease.Words(how) + " what=" + PawnRushTease.Words(what);
            Vector3 hips = victim.Hips != null ? victim.Hips.position : victim.transform.position;
            RagdollPawn.RaiseSkillFx(new SkillFxEvent
            {
                kind = SkillFxKind.Tease, by = by, target = victim, at = hips, dir = Vector3.up, count = MomentBlame | detail, size = size,
            });
            PawnRushTease.Log("blame", by.gameObject, victim.gameObject, kv);
            if (revenge)
            {
                RagdollPawn.RaiseSkillFx(new SkillFxEvent
                {
                    kind = SkillFxKind.Tease, by = by, target = victim, at = by.Hips != null ? by.Hips.position : hips, dir = Vector3.up,
                    count = MomentRevenge | detail, size = size,
                });
                PawnRushTease.Log("revenge", by.gameObject, victim.gameObject, kv);
            }
            // (part B) A fall is blamed only when a fall rule fires, after a second or more of flight: the tease key pressed
            // on either side before it found nothing yet - that press is the tease now (RagdollPawn.TeaseLate). A knockdown
            // is blamed at once, so it needs none.
            if (what == What.Down) return;
            by.TeaseLate();
            victim.TeaseLate();
        }

        // The avenger's own last blame was by the one it has just floored, within RevengeWindow, and not yet paid back.
        static bool Owed(RagdollPawn avenger, RagdollPawn paidBack)
        {
            var mine = avenger.gameObject;
            if (!PawnRushTease.LastBlameAsVictim(mine, out var owed)) return false;
            if (owed.By != paidBack.gameObject || owed.Age > PawnRushTease.RevengeWindow) return false;
            return !(PawnRushTease.LastRevenge(mine, out var paid) && paid.On == owed.By && paid.At >= owed.At);
        }

        // Every PC (the host as it raises it, a client as its playback reaches it): written down for everyone to read.
        void Heard(SkillFxEvent e)
        {
            if (!PawnRushTease.Enabled || e.by == null || e.target == null) return;
            int moment = e.count & 7;
            if (moment != MomentBlame && moment != MomentRevenge) return;   // (2-4: the tease's own moments, PawnRushTeaseShow)
            var how = (How)((e.count >> 3) & 7);
            int skill = how == How.Skill ? Mathf.Clamp(Mathf.RoundToInt(e.size), 0, 255) : 0;   // (12-05 merge: Decide)
            var b = new PawnRushTease.BlameNote
            {
                By = e.by.gameObject, On = e.target.gameObject,
                ByName = e.by.DisplayName, OnName = e.target.DisplayName,
                ByPiece = e.by.Piece, OnPiece = e.target.Piece,
                ByTeam = e.by.Team, OnTeam = e.target.Team,
                How = how, What = (What)((e.count >> 6) & 3), At = Time.time,
                Skill = skill, SkillName = skill != 0 ? PawnRushSkillBook.Name(skill) : "",
            };
            if (moment == MomentBlame)
            {
                PawnRushTease.HeardBlame(b);
                return;
            }
            PawnRushTease.HeardRevenge(b);
            if (look != null) look.Stamp(e.by, e.target);
        }
    }
}
