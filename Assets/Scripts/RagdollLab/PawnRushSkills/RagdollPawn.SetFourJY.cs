using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The skills the user wrote (Docs/Skills/PAWN_RUSH_SET4_USER_SKILLS.md, 11-26: "지금 먼저 할 작업은 내가 기획한 스킬들을
    /// 너가 다듬어서 게임에 넣는거"), bundle 1: the pawn's two and the knight's one. Host side; every PC draws them from the
    /// moments (SkillFxKind.JyStep, JyRope, JyStomp; PawnRushSkillFx.SetFourJY.cs). The rule over all of them (2.1, the
    /// user: "너무 이동을 도와줄법한 스킬은 있어선 안됨"): the steps only from the floor and their speed gone when they end; the
    /// rope only catches enemies and the pawn goes on at its own speed after the chop; the knight rises straight up with
    /// no run speed and no steering in the air, and comes down where it rose unless it stomps. Not seen in Unity yet.
    ///
    ///   폰      첫 두걸음 (초급): a crouch, two steps (3 m, 0.35 s) - an enemy met straight on is pushed a little, a
    ///           downed teammate helped up. (Until R965 the key again within 1 s headbutted a diagonal enemy: that is the
    ///           skill below now, the team's meeting: "폰의 대각선 박치기는 개별 스킬로 분리해야해".)
    ///           대각선 공격 (초급, R965): the key headbutts an enemy on a front diagonal (25-65° to either side, 2.5 m) - a
    ///           lunge onto it, it flies a little and falls; nobody there, the two cells wait a moment where they were laid (R1255)
    ///           앙파상-밧줄 (중급): the key takes the rope out (again puts it away); the left button held swings it (up to
    ///           1 s), let go throws it (4 m to 10 m, a lob); an enemy it catches is pulled in as the pawn is pulled on,
    ///           and when they meet the pawn chops its neck by itself: 콰당! 1.5 s
    ///   나이트  점프&밟기 (중급): up 3 m where it stands; in the air a horseshoe mark where the aim meets a floor one can
    ///           walk on within 6 m (R965, the team's meeting: "이동 가능한 바닥에만 뜨는 논타겟 스킬로 변경" - no enemy
    ///           is marked any more); the key again dives onto the mark: the nearest enemy within 1.5 m of it 납작이, and the
    ///           other enemies within 3 m of that one are tied (묶임 제자리형 1.5 s); no mark (a wall, a pit, too far), the
    ///           key again drops it fast
    /// </summary>
    public partial class RagdollPawn
    {
        // The two steps: the cells' last state told, the headbutt's target and its lunge.
        int jyDiagCells = -1;
        bool jyStepHit;
        const byte JyLungeNote = 1;

        // The rope: held, swinging (how long), thrown (the knot's way), caught.
        bool jyRopeClick, jyRopeHeld, jyRopeSwinging;
        int jyRopeLetGo;   // steps the button has been up while swinging (a throw takes two: a flicker is not one)
        float jyRopeCharge, jyRopeFlight;
        Vector3 jyKnotPos, jyKnotVel;
        const byte JyRopeFlyNote = 1, JyRopePullNote = 2;

        // The knight: where it rose from, the marks, the dive; the floor mark (R965) - where, whether there is one, when and
        // where it was last told.
        Vector3 jyJumpFrom, jyDiveFrom, jySpot, jySpotTold;
        float jyDiveT, jySpotAt;
        bool jySpotOk;
        RagdollPawn jyLit;
        readonly System.Collections.Generic.List<RagdollPawn> jyMarked = new System.Collections.Generic.List<RagdollPawn>();
        const byte JyUpNote = 1, JyDiveNote = 2, JyDropNote = 4, JyStompedNote = 8;

        /// <summary>점프&밟기: up in the air with its key still to press (any PC; PawnRushSkillPrompts).</summary>
        public bool JyCanStomp => PlanSkill == PawnRushSkillIds.JumpStomp && planPhase == PlanPhase.Active
                                  && (planNote & (JyDiveNote | JyDropNote | JyStompedNote)) == 0;
        /// <summary>The rope is out in the hand (any PC that runs this piece; the marks draw its landing ring).</summary>
        public bool JyRopeOut => PlanSkill == PawnRushSkillIds.RopePassant && planPhase == PlanPhase.Windup;
        /// <summary>Where a throw now would come down (the pawn's own PC draws a cream ring there).</summary>
        public Vector3 JyRopeLanding { get; private set; }
        public float JyRopeChargeShare => Mathf.Clamp01(jyRopeCharge / Mathf.Max(0.05f, PawnRushSkills != null ? PawnRushSkills.jyRopeSpin : 1f));
        // ---------------------------------------------------------------- 폰: 첫 두걸음 (and, since R965 on its own key, 대각선 공격)

        void UpdateStepsDiag(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;   // (on the floor only)
                    SkillUses++;
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planTarget = null;
                    planNote = 0;
                    planDir = MoveOrAim();
                    skillDir = planDir;
                    facing = planDir;
                    skillHitSet.Clear();
                    jyStepHit = false;
                    jyDiagCells = -1;
                    StepFeelBegin();   // (the knobs, 12-05: PawnStepFeel, RagdollPawn.PawnStepFeel.cs)
                    SkillDetail = Loc.T("첫 두걸음");
                    Fx(SkillFxKind.JyStep, null, FeetPoint, planDir, 0, PawnStepFeel.CrouchOf(s) + PawnStepFeel.SecondsOf(s));
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    if (PawnStepFeel.CrouchHoldsKeys) HoldStill(0.05f);
                    if (planTime < PawnStepFeel.CrouchOf(s)) break;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    skillDir = planDir;
                    StartDash(PawnStepFeel.DistanceOf(s) / Mathf.Max(0.05f, PawnStepFeel.SecondsOf(s)), PawnStepFeel.SecondsOf(s));
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    if (planNote == JyLungeNote)
                    {
                        JyLungeStep(s, dt);
                        break;
                    }
                    if (WallAhead(dashBase * dt + 0.25f, out _)) dashLeft = 0f;
                    else
                    {
                        DriveDash(dt);
                        JyStepHits(s);
                        dashLeft -= dt;
                    }
                    if (dashLeft > 0f) break;
                    // (2.1: the steps' speed is gone when they end: it stands where they took it.) R965: the headbutt is a
                    // skill of its own now (UpdateDiagHit) - the steps end here. (12-05: PawnStepFeel.Carry may leave some on.)
                    StepFeelEnd(s, false);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        /// <summary>대각선 공격 (R965, split off the two steps): the key headbutts an enemy on a front diagonal cell - both
        /// taken, the one nearer the aim; none, the two cells show a moment and it does not go (no cooldown, as the set's
        /// aimed skills).</summary>
        void UpdateDiagHitBase(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                {
                    if (!press || !CanStartSkill()) break;   // (on the floor only)
                    var t = JyDiagTarget(s, out int cells, out Vector3 face);
                    if (t == null)
                    {
                        Fx(SkillFxKind.JyStep, null, FeetPoint, FlatDir(facing), 1, 0.6f);
                        SkipNoTarget4("대각선 공격");
                        break;
                    }
                    SkillUses++;
                    skillHitSet.Clear();
                    planTarget = t;
                    planNote = JyLungeNote;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    Vector3 d = Flat(t.bodies[0].position - bodies[0].position);
                    skillDir = d.sqrMagnitude > 0.01f ? d.normalized : FlatDir(facing);
                    planDir = skillDir;
                    Fx(SkillFxKind.JyStep, null, FeetPoint, FlatDir(facing), 1, s.jyDiagLunge + 0.3f);
                    Fx(SkillFxKind.JyStep, null, FeetPoint, FlatDir(facing), 10 + cells);
                    funDiagFace = face;   // (12-05 fun test: its side is reckoned from here - the lunge turns it, RagdollPawn.FunNumbers.cs)
                    // (R1137: one picked in the picture may be past the reach by now: no faster than onto one at it, on the way a
                    // little longer - 2.1 m at most with 135 ms, 1.7 m before - and always at the one it was aimed at.)
                    StartDash(Mathf.Max(2f, (Mathf.Min(d.magnitude, s.jyDiagReach) - 0.3f) / Mathf.Max(0.05f, s.jyDiagLunge)), s.jyDiagLunge + 0.1f);
                    SkillDetail = Loc.F("대각선 공격 → {0}", t.DisplayName);
                    break;
                }
                case PlanPhase.Active:
                    planTime += dt;
                    JyLungeStep(s, dt);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        // R1257: what follows is 폰 러쉬 추가판's alone (PawnRushPlus.On); off, UpdateDiagHitBase and every number of it are as before.
        // The two cells as they lay when the key went down (R1255): where, which way, until when. They stay there whatever the pawn
        // does after it.
        Look4 diagPin;
        float diagPinUntil = -1f;
        /// <summary>How long the cells wait for one (s), how far over and under the pawn's hips the headbutt reaches (m), how much
        /// farther than the cells' own reach the pawn may have walked off meanwhile (m), how fast it goes up or down (m/s).</summary>
        const float DiagWait = 0.6f, DiagUp = 1.8f, DiagDown = 3f, DiagStray = 0.7f, DiagClimb = 10f;

        /// <summary>대각선 공격 (R965, split off the two steps): the key headbutts an enemy on a front diagonal cell - both
        /// taken, the one nearer the aim. R1255 (user 12-30: "공중에서도 쓸 수 있도록", "F 처음에 누른 순간 그 공격 위치가 변하지 않고
        /// 고정되게"): in the air too, at enemies higher and lower; and with nobody there yet the two cells stay in the world where
        /// the key laid them for DiagWait - whoever is in one by then is headbutted. None, it does not go (no cooldown, as the
        /// set's aimed skills). The key again while they wait does not move them.</summary>
        void UpdateDiagHit(PawnRushSkillParams s, bool press, float dt)
        {
            if (!PawnRushPlus.On)
            {
                diagPinUntil = -1f;
                UpdateDiagHitBase(s, press, dt);
                return;
            }
            switch (planPhase)
            {
                case PlanPhase.None:
                {
                    bool waiting = diagPinUntil > 0f;
                    if (!waiting && !press) break;
                    if (!CanStartSkill(true) || (waiting && Bound4))
                    {
                        if (waiting) DiagUnpin();   // (knocked down, caught, tied: the cells go out)
                        break;
                    }
                    RagdollPawn t;
                    int cells;
                    Vector3 face;
                    if (waiting)
                    {
                        bool late = Time.time >= diagPinUntil;
                        cells = 0;
                        t = late ? null : JyDiagPick(s, false, diagPin, out cells, true);
                        face = diagPin.face;
                        if (t == null)
                        {
                            if (!late) break;
                            DiagUnpin();
                            SkipNoTarget4("대각선 공격");
                            break;
                        }
                    }
                    else
                    {
                        t = JyDiagTarget(s, out cells, out face);
                        // (Online the cells lie where the player saw the pawn as the key went down.)
                        if (!SeenSelf4(out diagPin)) diagPin = LookNow4();
                        diagPin.face = face;
                        Fx(SkillFxKind.JyStep, null, diagPin.hips - Vector3.up * standHeight, face, 1, DiagWait);
                        if (t == null)
                        {
                            diagPinUntil = Time.time + DiagWait + 0.15f;   // (while the squares still show, fading: one on a red square is hit)
                            break;
                        }
                    }
                    diagPinUntil = -1f;
                    SkillUses++;
                    skillHitSet.Clear();
                    planTarget = t;
                    planNote = JyLungeNote;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    Vector3 way = t.bodies[0].position - bodies[0].position, d = Flat(way);
                    skillDir = d.sqrMagnitude > 0.01f ? d.normalized : FlatDir(facing);
                    planDir = skillDir;
                    Fx(SkillFxKind.JyStep, null, FeetPoint, face, 10 + cells);
                    funDiagFace = face;   // (12-05 fun test: its side is reckoned from here - the lunge turns it, RagdollPawn.FunNumbers.cs)
                    // (R1137: one picked in the picture may be past the reach by now: no faster than onto one at it, on the way a
                    // little longer - 2.1 m at most with 135 ms, 1.7 m before - and always at the one it was aimed at.)
                    float lunge = Mathf.Max(0.05f, Mathf.Max(s.jyDiagLunge, Mathf.Abs(way.y) / DiagClimb));   // (R1255: longer onto one far below)
                    StartDash(Mathf.Max(2f, (Mathf.Min(d.magnitude, s.jyDiagReach) - 0.3f) / lunge), lunge + 0.1f);
                    SkillDetail = Loc.F("대각선 공격 → {0}", t.DisplayName);
                    break;
                }
                case PlanPhase.Active:
                    planTime += dt;
                    JyLungeStep(s, dt);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        /// <summary>R1255: nothing solid between two chests, straight, or - at different heights - over the edge between them: up
        /// and then across onto a ledge, across and then down off one.</summary>
        bool DiagSight(Vector3 from, Vector3 to) => InSight4(from, to) || (PawnRushPlus.On && Mathf.Abs(to.y - from.y) > 0.35f && DiagOver(from, to));

        bool DiagOver(Vector3 from, Vector3 to)
        {
            Vector3 bend = to.y > from.y ? new Vector3(from.x, to.y + 0.1f, from.z) : new Vector3(to.x, from.y, to.z);
            return InSight4(from, bend) && InSight4(bend, to);
        }

        /// <summary>One whose hips are <paramref name="over"/> m over the pawn's is not too high or low for the headbutt.</summary>
        internal static bool DiagHigh(float over) => PawnRushPlus.On ? over <= DiagUp && over >= -DiagDown : Mathf.Abs(over) <= 1.2f;

        /// <summary>The waiting cells go out, on every screen.</summary>
        void DiagUnpin()
        {
            diagPinUntil = -1f;
            Fx(SkillFxKind.JyStep, null, FeetPoint, FlatDir(facing), 3);
        }

        /// <summary>The two steps meet someone: a downed teammate is helped up; the first enemy straight on is pushed a
        /// little and the steps stop on it.</summary>
        void JyStepHits(PawnRushSkillParams s)
        {
            Vector3 at = bodies[(int)BodyId.Chest].position + skillDir * 0.3f;
            int n = Physics.OverlapSphereNonAlloc(at, s.pawnHitRadius, skillOverlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!ColliderOwner.TryGetValue(skillOverlap[i], out var other) || other == null || other == this || skillHitSet.Contains(other)) continue;
                if (IsAllyOf(other))
                {
                    if (!other.DownedForHelp) continue;
                    skillHitSet.Add(other);
                    HelpUp(s, other);
                    continue;
                }
                if (jyStepHit || !IsEnemyOf(other) || other.SkillUntargetable) continue;
                skillHitSet.Add(other);
                jyStepHit = true;
                SkillHit(other, skillDir * PawnStepFeel.PushOf(s), false, "첫 두걸음", false, 0f, true);
                Fx(SkillFxKind.PawnHit, other, SkillContact(other), skillDir, 0);
                dashLeft = Mathf.Min(dashLeft, 0.02f);
            }
        }

        /// <summary>Whom the headbutt goes for (JyDiagPick), and the facing the cells lie before. R1137 (S1): online, when its
        /// player's screen gave another one (RagdollPawn.SkillLag.cs), the one of the two that was the nearer to the aim there -
        /// the screen's only if it is still about there.</summary>
        RagdollPawn JyDiagTarget(PawnRushSkillParams s, out int cells, out Vector3 face)
        {
            var now = LookNow4();
            var here = JyDiagPick(s, false, now, out cells);
            face = now.face;
            if (!SeenSelf4(out var was)) return here;
            var seen = JyDiagPick(s, true, was, out int then);
            if (seen == here || !NearerAim4(was, seen, here) || !StillThere4(seen, s.jyDiagReach + SkillLag.FartherNow, PawnRushPlus.On ? DiagDown : 1.2f)) return here;
            SeenNote4("대각선 공격", seen);
            cells = then;
            face = was.face;
            return seen;
        }

        /// <summary>The enemy on the two diagonal cells in front (<paramref name="cells"/>: bit 1 left, 2 right) - the nearest on
        /// each, both taken the one nearer the aim. <paramref name="pinned"/>: <paramref name="me"/> is where the cells were laid
        /// (R1255), and the pawn has to reach the one in them from where it is now.</summary>
        RagdollPawn JyDiagPick(PawnRushSkillParams s, bool seen, in Look4 me, out int cells, bool pinned = false)
        {
            RagdollPawn left = null, right = null;
            Vector3 toLeft = Vector3.zero, toRight = Vector3.zero;
            float bestL = float.MaxValue, bestR = float.MaxValue;
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.State == PawnState.Ragdoll) continue;
                if (!LookAt4(o, seen, out var it)) continue;
                Vector3 d = it.hips - me.hips;
                if (!DiagHigh(d.y)) continue;
                if (pinned)
                {
                    Vector3 now = it.hips - bodies[0].position;
                    if (!DiagHigh(now.y) || Flat(now).magnitude > s.jyDiagReach + DiagStray) continue;
                }
                Vector3 f = Flat(d);
                float dist = f.magnitude;
                if (dist > s.jyDiagReach || dist < 0.2f) continue;
                float angle = Vector3.SignedAngle(me.face, f, Vector3.up);
                float a = Mathf.Abs(angle);
                if (a < s.jyDiagInner || a > s.jyDiagOuter) continue;
                if (!DiagSight(pinned ? Chest : me.chest, it.chest)) continue;   // R1034 (skill priority §4-2): one behind a wall is no target (its cell stays dark)
                if (angle < 0f && dist < bestL)
                {
                    bestL = dist;
                    left = o;
                    toLeft = f;
                }
                else if (angle > 0f && dist < bestR)
                {
                    bestR = dist;
                    right = o;
                    toRight = f;
                }
            }
            cells = (left != null ? 1 : 0) | (right != null ? 2 : 0);
            return left != null && right != null
                ? (Vector3.Angle(AimFlat(), toLeft) <= Vector3.Angle(AimFlat(), toRight) ? left : right)
                : left ?? right;
        }

        void JyLungeStep(PawnRushSkillParams s, float dt)
        {
            var t = planTarget;
            float rise = 0f;
            if (t != null)
            {
                Vector3 d = t.bodies[0].position - bodies[0].position;
                rise = d.y;
                float high = PawnRushPlus.On ? Mathf.Abs(rise) : 0f;   // (R1255: near in height too - it no longer strikes from up in the air)
                d = Flat(d);
                if (d.sqrMagnitude > 0.01f) skillDir = d.normalized;
                if (((d.magnitude < 1.3f && high < 0.7f) || JyTouches(t, Physics.OverlapSphereNonAlloc(Chest + skillDir * 0.35f, s.pawnHitRadius + 0.15f, skillOverlap, ~0, QueryTriggerInteraction.Ignore))
                    || (dashLeft <= dt && d.magnitude < 1.9f && high < 1.2f)) && InSight4(t))   // R1034 (§4-2): not through a thin wall
                {
                    // The base headbutt applies a single held fall. The experimental spin keeps its own hit.
                    Vector3 contact = Vector3.Lerp(bodies[(int)BodyId.Head].position, t.bodies[(int)BodyId.Head].position, 0.5f);
                    if (!FunDiagHit(t))   // (12-05 fun test: up 1.5 m, 2 m to its side, spinning - RagdollPawn.FunNumbers.cs)
                    {
                        bool standing = t.State != PawnState.Ragdoll;
                        SkillHit(t, Throw4(skillDir, 1), true, "대각선 공격",
                            hold: PawnRushFunTest.On ? 0f : PawnRushSkillParams.DiagonalFlop, flop: !PawnRushFunTest.On);
                        // (STAGING_REVIEW 3.1: only the light 2 m - the lunge's bump added more.) R1034: only after a real hit
                        // (B3), and as far as a push for a hindered one (D9: 쪼꼬미 twice).
                        if (skillHitFloored)
                        {
                            t.Launch(t.CcThrow4(Throw4(skillDir, 1) * 0.6f));
                            if (!PawnRushFunTest.On && standing && t.State == PawnState.Ragdoll) t.JyTipOver(skillDir);
                        }
                        else if (!PawnRushFunTest.On)
                        {
                            JyEndSteps(s);
                            return;   // no knockout flash on a blocked hit
                        }
                    }
                    Fx(SkillFxKind.JyStep, t, contact, skillDir, 2);
                    FeelHit(t, contact, skillDir, FeelHard);
                    JyEndSteps(s);
                    return;
                }
            }
            // R1255: an edge between the two - up first and then across, or across first and then down (0.5 s at most).
            bool plus = PawnRushPlus.On, edge = plus && t != null && activeSkill == PawnRushSkillIds.DiagHit && Mathf.Abs(rise) > 0.35f && planTime < 0.5f
                        && !InSight4(t) && DiagOver(Chest, t.Chest);
            if (edge) dashLeft = Mathf.Max(dashLeft, 0.12f + dt);
            float fast = dashBase;
            if (edge && rise > 0f) dashBase = Mathf.Min(fast, 0.5f);
            DriveDash(dt);
            dashBase = fast;
            // R1255: off the floor, or at one higher or lower, the lunge goes straight at it, up and down too.
            if (plus && t != null && activeSkill == PawnRushSkillIds.DiagHit && (!Grounded || Mathf.Abs(rise) > 0.35f))
            {
                float want = Mathf.Clamp(rise / Mathf.Max(0.05f, dashLeft - 0.1f), -DiagClimb * 1.3f, DiagClimb * 1.3f);
                if (edge) want = rise > 0f ? DiagClimb : Mathf.Max(0f, bodies[0].linearVelocity.y);
                AddVelocity(Vector3.up * (want - bodies[0].linearVelocity.y));
                freeFlight = Mathf.Max(freeFlight, 0.1f);   // (the standing spring lets it go)
            }
            dashLeft -= dt;
            if (dashLeft <= 0f || t == null) JyEndSteps(s);
        }

        // Launch sets the same speed on all limbs, which can leave a limp piece standing on both feet.
        // Tip it about its centre of mass, without adding to the throw's straight-line momentum.
        void JyTipOver(Vector3 direction)
        {
            Vector3 centre = Vector3.zero;
            float mass = 0f;
            foreach (var part in bodies)
            {
                if (part == null || part.isKinematic) continue;
                centre += part.worldCenterOfMass * part.mass;
                mass += part.mass;
            }
            if (mass <= 0f) return;
            centre /= mass;
            Vector3 spin = Vector3.Cross(Vector3.up, FlatDir(direction)) * 5.4f;
            foreach (var part in bodies)
            {
                if (part == null || part.isKinematic) continue;
                part.angularVelocity += spin;
                part.linearVelocity += Vector3.Cross(spin, part.worldCenterOfMass - centre);
            }
        }

        /// <summary>The first <paramref name="n"/> colliders of the last overlap include one of <paramref name="t"/>'s.</summary>
        bool JyTouches(RagdollPawn t, int n)
        {
            for (int i = 0; i < n && i < skillOverlap.Length; i++)
                if (skillOverlap[i] != null && ColliderOwner.TryGetValue(skillOverlap[i], out var o) && o == t) return true;
            return false;
        }

        void JyEndSteps(PawnRushSkillParams s)
        {
            HaltDash();
            int which = activeSkill;
            // (R1255: what the lunge had up or down goes with the rest of its speed, but for a short fall's.)
            if (PawnRushPlus.On && which == PawnRushSkillIds.DiagHit && !Grounded)
                AddVelocity(Vector3.up * (Mathf.Clamp(bodies[0].linearVelocity.y, -3f, 1.5f) - bodies[0].linearVelocity.y));
            EndPlanSkill();
            StartCooldown(SetFourCooldown(which == PawnRushSkillIds.DiagHit ? PawnRushSkillIds.DiagHit : PawnRushSkillIds.StepsDiag, s));
        }

        /// <summary>No faster across the floor than its own run (2.1: a skill's speed does not carry into the jump after it).</summary>
        void JyCapToRun()
        {
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            float top = Mathf.Max(1f, TopSpeed);
            if (own.magnitude > top) AddVelocity(own.normalized * top - own);
        }

        // ---------------------------------------------------------------- 폰: 앙파상-밧줄

        void UpdateRopePassant(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planTarget = null;
                    planNote = 0;
                    planDir = AimFlat();
                    jyRopeCharge = 0f;
                    jyRopeSwinging = false;
                    jyRopeClick = jyRopeHeld = false;
                    SkillDetail = Loc.T("좌클릭을 누르고 있다가 떼면 밧줄을 던집니다. 스킬 키로 넣기");
                    Fx(SkillFxKind.JyRope, null, Chest, FlatDir(facing), 0);
                    break;
                case PlanPhase.Windup:
                {
                    // In the hand, walking and jumping as ever.
                    planTime += dt;
                    planDir = AimFlat();
                    JyRopeAimLanding(s);
                    if (State != PawnState.Active || Climbing || Floating || HoldBreaks4)   // (R1034 §4-6: flat or bound drops it too)
                    {
                        JyRopeAway(false);
                        break;
                    }
                    if (press && !jyRopeSwinging)
                    {
                        JyRopeAway(true);
                        break;
                    }
                    jyRopeLetGo = jyRopeHeld ? 0 : jyRopeLetGo + 1;
                    if (jyRopeHeld || (jyRopeSwinging && jyRopeLetGo < 2))
                    {
                        if (!jyRopeSwinging)
                        {
                            jyRopeSwinging = true;
                            jyRopeCharge = 0f;
                            Fx(SkillFxKind.JyRope, null, Chest, FlatDir(facing), 2, s.jyRopeSpin);
                        }
                        jyRopeCharge = Mathf.Min(s.jyRopeSpin, jyRopeCharge + dt);
                        SkillDetail = Loc.F("밧줄 돌리는 중 {0}%, 떼면 던집니다", Mathf.RoundToInt(JyRopeChargeShare * 100f));
                    }
                    else if (jyRopeSwinging) JyRopeThrow(s);
                    break;
                }
                case PlanPhase.Active:
                    planTime += dt;
                    if (planNote == JyRopeFlyNote) JyKnotStep(s, dt);
                    else JyRopePullStep(s, dt);
                    break;
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime >= 0.4f) EndPlanSkill();
                    break;
            }
        }

        /// <summary>Put back (the key again, or knocked over while holding it): no cooldown, nothing thrown.</summary>
        void JyRopeAway(bool tell)
        {
            jyRopeSwinging = false;
            EndPlanSkill();   // (it puts the rope away on every screen: JyCutShort4, R1034)
            SkillDetail = Loc.T(tell ? "밧줄을 넣었습니다" : "밧줄을 놓쳤습니다");
        }

        /// <summary>How far a throw now would go: the short one at once, the long one after the whole swing.</summary>
        float JyRopeRange(PawnRushSkillParams s) => Mathf.Lerp(s.jyRopeShort, s.jyRopeLong, JyRopeChargeShare);

        /// <summary>The lob's first speed: up at 35° along the aim, so it comes down <paramref name="range"/> ahead on flat
        /// ground (from the hand's height).</summary>
        Vector3 JyRopeLob(float range, out Vector3 hand)
        {
            hand = Chest + Vector3.up * 0.55f;
            float angle = 35f * Mathf.Deg2Rad, g = Gravity4, h = hand.y - FeetPoint.y;
            // range = v cos a * t, 0 = h + v sin a t - g t^2 / 2  ->  v^2 = g R^2 / (2 cos^2 a (R tan a + h))
            float c = Mathf.Cos(angle), v = Mathf.Sqrt(g * range * range / Mathf.Max(0.1f, 2f * c * c * (range * Mathf.Tan(angle) + h)));
            return FlatDir(planDir) * (v * c) + Vector3.up * (v * Mathf.Sin(angle));
        }

        void JyRopeAimLanding(PawnRushSkillParams s)
        {
            Vector3 v = JyRopeLob(JyRopeRange(s), out var hand);
            float t = 0f, g = Gravity4;
            Vector3 p = hand;
            for (int i = 0; i < 40; i++)
            {
                t += 0.05f;
                Vector3 q = hand + v * t + Vector3.down * (0.5f * g * t * t);
                if (Physics.Linecast(p, q, out var hit, ~0, QueryTriggerInteraction.Ignore) && !ColliderOwner.ContainsKey(hit.collider))
                {
                    JyRopeLanding = hit.point;
                    return;
                }
                p = q;
            }
            JyRopeLanding = p;
        }

        void JyRopeThrow(PawnRushSkillParams s)
        {
            jyRopeSwinging = false;
            jyKnotVel = JyRopeLob(JyRopeRange(s), out var hand);
            jyKnotPos = hand;
            jyRopeFlight = 0f;
            planPhase = PlanPhase.Active;
            planNote = JyRopeFlyNote;
            planTime = 0f;
            planPoint = jyKnotPos;
            facing = FlatDir(planDir);
            skillHitSet.Clear();
            SkillDetail = Loc.T("밧줄을 던졌습니다");
            Log($"앙파상-밧줄: 던짐 (돌린 {jyRopeCharge:0.00}초, {JyRopeRange(s):0.#} m)");
            // (A moment's way is a unit on the wire: the first speed goes as its size.)
            Fx(SkillFxKind.JyRope, null, hand, jyKnotVel.normalized, 3, jyKnotVel.magnitude, JyRopeLanding);
            StartCooldown(SetFourCooldown(PawnRushSkillIds.RopePassant, s));   // (the cooldown runs from the throw)
        }

        /// <summary>The knot in flight, a lob under gravity: the first enemy it passes catches it; a wall or the floor ends it.</summary>
        void JyKnotStep(PawnRushSkillParams s, float dt)
        {
            Vector3 next = jyKnotPos + jyKnotVel * dt + Vector3.down * (0.5f * Gravity4 * dt * dt);
            jyKnotVel += Vector3.down * (Gravity4 * dt);
            jyRopeFlight += dt;
            Vector3 step = next - jyKnotPos;
            float len = step.magnitude;
            // An enemy within the catch of the knot's way is caught (2026-11-27: a wide catch, the pieces' alone); the floor and
            // the walls meet the knot itself (but the floor not for the first moment out of the hand).
            if (len > 1e-4f && JyRopeCatchSweep(jyKnotPos, step / len, len, s.jyRopeCatch, out var caught, out var caughtAt, true))
            {
                JyRopeCatch(s, caught, caughtAt);
                return;
            }
            if (len > 1e-4f && S3Sweep(jyKnotPos, step / len, len, s.jyRopeKnot, jyRopeFlight < 0.12f ? 1f : 0f, out var at, out var piece))
            {
                if (piece != null && UltFoe(piece) && piece.RopeCatchable4) JyRopeCatch(s, piece, at);   // (R1034 §4-3: one rope)
                else JyRopeMiss(at);
                return;
            }
            jyKnotPos = next;
            planPoint = jyKnotPos;
            if (jyRopeFlight > 3f) JyRopeMiss(jyKnotPos);
        }

        /// <summary>The nearest enemy whose body comes within <paramref name="r"/> of the knot's way this step (the walls and
        /// the floor do not count here). R1034 (skill priority): not one with something solid between it and the knot's way
        /// (§4-2); a <paramref name="rope"/>'s not one frozen, lifted or on a rope already (§4-3).</summary>
        bool JyRopeCatchSweep(Vector3 p, Vector3 dir, float len, float r, out RagdollPawn caught, out Vector3 at, bool rope = false)
        {
            caught = null;
            at = p;
            float best = float.MaxValue;
            foreach (var o in All)
            {
                if (o == null || !UltFoe(o) || o.SkillUntargetable || o.State != PawnState.Active) continue;
                if (rope && !o.RopeCatchable4) continue;
                Vector3 c = o.Chest;
                float t = Mathf.Clamp(Vector3.Dot(c - p, dir), 0f, len);
                Vector3 near = p + dir * t;
                float d = (c - near).magnitude;
                if (d > r || t >= best) continue;
                if (!InSight4(near, o)) continue;
                best = t;
                caught = o;
                at = near;
            }
            return caught != null;
        }

        void JyRopeCatch(PawnRushSkillParams s, RagdollPawn e, Vector3 at)
        {
            planTarget = e;
            planNote = JyRopePullNote;
            planTime = 0f;
            planPoint = at;
            // The recoil: the pawn is pulled on, a little faster than it ran.
            Vector3 toward = FlatDir(e.bodies[0].position - bodies[0].position);
            AddVelocity(toward * s.jyRopeLunge);
            e.LastSkillHit = "앙파상-밧줄: 허리에 감김";
            Fx(SkillFxKind.JyRope, e, at, toward, 4);
            FeelHit(e, at, toward, FeelWeak);
        }

        void JyRopeMiss(Vector3 at)
        {
            planPhase = PlanPhase.Recovery;
            planTime = -0.6f;   // (a while to coil it back in)
            planNote = 0;
            planPoint = at;
            Fx(SkillFxKind.JyRope, null, at, FlatDir(facing), 6);
            FeelMiss(at, FlatDir(facing));
            SkillDetail = Loc.T("밧줄이 빗나갔습니다");
        }

        /// <summary>The second of pulling: the enemy comes in fast, the pawn goes on; when they meet, the neck chop.</summary>
        void JyRopePullStep(PawnRushSkillParams s, float dt)
        {
            var e = planTarget;
            // R1034 (skill priority §4-3): a guard, the water, a strongman's lift or a flight from a hit takes it off the rope;
            // frozen (above) or bound (below) it stays on the rope and is not dragged meanwhile.
            if (e == null || e.SkillUntargetable || e.Floating || e.LiftedBy4 != null || e.HitFlying4)
            {
                JyRopeMiss(e != null ? e.Chest : Chest);
                return;
            }
            bool frozen = e.CurrentCc == Cc4.Frozen;
            Vector3 me = bodies[0].position, there = e.bodies[0].position, flat = Flat(there - me);
            float dist = flat.magnitude;
            Vector3 toMe = dist > 0.01f ? -flat / dist : -FlatDir(facing);
            planPoint = e.Chest;
            if (dist <= s.jyRopeChop && !frozen)
            {
                // The chop, by itself: the neck, flat out.
                Vector3 neck = e.bodies[(int)BodyId.Head].position;
                e.GiveCc(Cc4.Flop, s.jyRopeFlop, this);
                Fx(SkillFxKind.JyRope, e, neck, -toMe, 5);
                FeelHit(e, neck, -toMe, FeelHard);
                JyCapToRun();   // (and on at its own speed)
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                planNote = 0;
                SkillDetail = Loc.F("뒷목 탁! → {0}", e.DisplayName);
                return;
            }
            if (e.State == PawnState.Active && !frozen && !e.Bound4)
            {
                Vector3 own = Flat(e.bodies[0].linearVelocity);
                float inward = Vector3.Dot(own, toMe);
                if (inward < s.jyRopePull) e.AddVelocity(toMe * (s.jyRopePull - inward));
                e.Face(-toMe);   // (dragged in back first: its neck to the pawn)
            }
            // The recoil keeps the pawn going toward it: its own run and jyRopeLunge more. R1034 (§4-3, "이미 걸려 있던 밧줄은
            // 남되 당기지 않는다"): not while it is frozen - the rope pulls neither end. (Seen in the skill test scene, 12-09:
            // pulled on, the pawn ran into the piece nothing moves for the rest of the second and was flung 8 m off it.)
            if (!frozen)
            {
                Vector3 mine = Flat(bodies[0].linearVelocity) - carryVel;
                float onward = Vector3.Dot(mine, -toMe), want = Mathf.Max(TopSpeed * 0.5f, 0f) + s.jyRopeLunge;
                if (onward < want) AddVelocity(-toMe * (want - onward));
            }
            if (planTime >= s.jyRopeTime) JyRopeMiss(there);
        }

        // ---------------------------------------------------------------- 나이트: 점프&밟기

        void UpdateJumpStomp(PawnRushSkillParams s, bool press, float dt)
        {
            KnightForkTick(s, dt);   // 12-05 fun test: the floor it last stood on, the beat before the flight home (RagdollPawn.KnightFun.cs)
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill(KnightAirCast(PawnRushSkillIds.JumpStomp))) break;   // (the knight's passive: in the air too)
                    SkillUses++;
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planTarget = null;
                    planNote = 0;
                    planDir = AimFlat();
                    jyMarked.Clear();
                    jyLit = null;
                    jySpotOk = false;
                    HaltDash();
                    SkillDetail = Loc.T("점프&밟기");
                    Fx(SkillFxKind.JyStomp, null, FeetPoint, FlatDir(facing), 0, s.jyJumpPrep);
                    break;
                case PlanPhase.Windup:
                {
                    planTime += dt;
                    HoldStill(0.05f);
                    if (planTime < s.jyJumpPrep) break;
                    // Up where it stands: no run speed, none to steer by on the way (2.1).
                    jyJumpFrom = FeetPoint;
                    KnightForkUp();   // 12-05 fun test: where it goes back to; in the air, no speed across (RagdollPawn.KnightFun.cs)
                    float up = Mathf.Sqrt(2f * Gravity4 * Mathf.Max(0.3f, s.jyJumpHigh)) * (s.leapLift > 0f ? s.leapLift : 1f);
                    up = KnightForkRise(s, up);   // 12-05 fun test: from the air no higher than from its floor
                    Launch(Vector3.up * up + carryVel);
                    skillAirSteer = 0f;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    planNote = JyUpNote;
                    planPoint = jyJumpFrom;
                    SkillDetail = Loc.T("공중에서 한 번 더 누르면 밟습니다");
                    Fx(SkillFxKind.JyStomp, null, jyJumpFrom, FlatDir(facing), 1, up / Gravity4);
                    break;
                }
                case PlanPhase.Active:
                {
                    planTime += dt;
                    if ((planNote & JyDiveNote) != 0)
                    {
                        JyDiveStep(s, dt);
                        break;
                    }
                    if ((planNote & JyStompedNote) == 0 && (planNote & JyDropNote) == 0)
                    {
                        // Straight up and down: nothing across.
                        Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
                        if (own.sqrMagnitude > 0.01f) AddVelocity(-own);
                        JyAimSpot(s);
                        if (press && planTime >= 0.1f)
                        {
                            if (jySpotOk) JyBeginDive(s);
                            else
                            {
                                // No mark: the key again drops it fast.
                                JyHideSpot();
                                planNote |= JyDropNote;
                                AddVelocity(Vector3.down * 10f);
                                SkillDetail = Loc.T("빨리 내려옵니다");
                            }
                            break;
                        }
                    }
                    if (planTime > 0.25f && Grounded) JyLand(s);
                    else if (planTime > 4f || Climbing || rope != null) JyLand(s);
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime < 0.2f) break;
                    EndPlanSkill();
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.JumpStomp, s));
                    break;
            }
        }

        /// <summary>The floor mark (R965, "이동 가능한 바닥에만 뜨는 논타겟 스킬"): where the camera's line meets the world,
        /// brought within jyMarkRange of where it rose, then straight down onto a floor one can walk on - a face turned up
        /// (not a wall), no higher than jyMarkAbove over where it rose and no deeper than jyMarkBelow under it (not a pit's
        /// bottom). Every PC is told of a new place (0.3 m on, a tenth of a second at most) and of it going.</summary>
        void JyAimSpot(PawnRushSkillParams s)
        {
            bool ok = JyFloorSpot(s, out var spot);
            if (ok != jySpotOk || (ok && (spot - jySpotTold).sqrMagnitude > 0.09f && Time.time >= jySpotAt + 0.1f))
            {
                jySpotAt = Time.time;
                jySpotTold = spot;
                Fx(SkillFxKind.JyStomp, null, ok ? spot : FeetPoint, Vector3.up, 8, ok ? 1f : 0f);
            }
            jySpotOk = ok;
            if (ok) jySpot = spot;
        }

        void JyHideSpot()
        {
            if (jySpotOk) Fx(SkillFxKind.JyStomp, null, FeetPoint, Vector3.up, 8, 0f);
            jySpotOk = false;
        }

        bool JyFloorSpot(PawnRushSkillParams s, out Vector3 spot)
        {
            spot = default;
            Vector3 aim = AimPoint(s.jyMarkRange + 6f), flat = Flat(aim - jyJumpFrom);
            if (flat.magnitude > s.jyMarkRange) aim = jyJumpFrom + flat.normalized * s.jyMarkRange + Vector3.up * (aim.y - jyJumpFrom.y);
            float top = jyJumpFrom.y + s.jyMarkAbove + 0.5f, bottom = jyJumpFrom.y - s.jyMarkBelow;
            if (!SolidRay(new Vector3(aim.x, top, aim.z), Vector3.down, top - bottom, out var hit)) return false;
            // R1034 (skill priority §4-7, "편자 표시 · 웅덩이도 벽 위에 안 생긴다"): never on a rook wall's top - brought
            // back toward the knight a quarter metre at a time, to the floor before the wall's face.
            Vector3 back = FlatDir(jyJumpFrom - aim, Vector3.zero);
            for (int i = 0; OnWall4(hit.point); i++)
            {
                aim += back * 0.25f;
                if (i >= 60 || Flat(aim - jyJumpFrom).magnitude < 0.3f) return false;
                if (!SolidRay(new Vector3(aim.x, top, aim.z), Vector3.down, top - bottom, out hit)) return false;
            }
            // A camera ray aimed at a tall vertical face puts the mark flush against the wall.
            // Leave enough room for the landing body and validate the new floor too.
            if (!PawnRushFunTest.On && back.sqrMagnitude > 0.5f &&
                SolidRay(hit.point + back * 0.65f + Vector3.up * 0.45f, -back, 1.1f, out var face) &&
                Mathf.Abs(face.normal.y) < 0.3f)
            {
                Vector3 safe = face.point + back * 0.52f;
                if (Vector3.Dot(Flat(safe - jyJumpFrom), -back) < 0.3f ||
                    !SolidRay(new Vector3(safe.x, top, safe.z), Vector3.down, top - bottom, out hit) ||
                    OnWall4(hit.point)) return false;
            }
            if (hit.normal.y < s.jyFloorNormal || hit.point.y > jyJumpFrom.y + s.jyMarkAbove) return false;
            if (JyDeadly(hit.point)) return false;
            spot = hit.point;
            return true;
        }

        // R1025 (the 12-07 test: "대연회장에서 나이트 점프 스킬이 샹들리에 쪽 낙사지점과 겹쳐짐"): no mark where the dive ends a
        // run - a floor inside a fall's kill box (KillVolume), or with one over it where the knight would stand.
        static readonly Collider[] jyDeadlyHits = new Collider[16];

        static bool JyDeadly(Vector3 floor)
        {
            int n = Physics.OverlapCapsuleNonAlloc(floor + Vector3.up * .15f, floor + Vector3.up * 2f, .3f, jyDeadlyHits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
                if (jyDeadlyHits[i] != null && jyDeadlyHits[i].isTrigger && jyDeadlyHits[i].GetComponent<ChessFight.Gameplay.KillVolume>() != null) return true;
            return false;
        }

        void JyBeginDive(PawnRushSkillParams s)
        {
            planNote |= JyDiveNote;
            planTarget = null;
            planPoint = jySpot;
            jyDiveT = 0f;
            jyDiveFrom = bodies[0].position;
            KnightForkDive();   // 12-05 fun test: the print it comes back to (RagdollPawn.KnightFun.cs)
            SkillDetail = Loc.T("밟기!");
            Fx(SkillFxKind.JyStomp, null, jyDiveFrom, FlatDir(jySpot - jyDiveFrom), 3, s.jyDiveTime);
        }

        void JyDiveStep(PawnRushSkillParams s, float dt)
        {
            jyDiveT += dt;
            float u = Mathf.Clamp01(jyDiveT / Mathf.Max(0.05f, s.jyDiveTime));
            if (!PawnRushFunTest.On)
            {
                // Aim at the floor as before. If occupied, approach above the nearest head, not through the torso.
                // Fly is consumed later in this same fixed step. Do not ask for one last high-speed step and then
                // immediately cancel it (that leaves the preceding step's velocity on every limb).
                var victim = JyStompTarget(s, jySpot);
                Vector3 goal = jySpot + Vector3.up * standHeight;
                if (victim != null)
                {
                    var head = victim.bodies[(int)BodyId.Head];
                    var cap = head.GetComponent<Collider>();
                    float top = cap != null ? cap.bounds.max.y : head.position.y + 0.12f;
                    goal = new Vector3(head.position.x, top + standHeight + 0.035f, head.position.z);
                }
                skillGrace = Mathf.Max(skillGrace, 0.1f);
                if (u >= 1f)
                {
                    // A solid wall can stop an early dive. Never hit a piece on its far side.
                    if (victim != null && (!InSight4(victim) ||
                        Flat(bodies[0].position - goal).sqrMagnitude > s.jyStompRadius * s.jyStompRadius))
                        victim = null;
                    JyStomp(s, jySpot, victim);
                    return;
                }
                float along = Mathf.SmoothStep(0f, 1f, u);
                Vector3 next = Vector3.Lerp(jyDiveFrom, goal, along);
                next.y = Mathf.Lerp(jyDiveFrom.y, goal.y, u * u);
                Fly(next, Vector3.zero, gain: 1f / Mathf.Max(0.001f, dt));
                Face(goal - jyDiveFrom);
                return;
            }
            Vector3 onFloor = jySpot + Vector3.up * standHeight;
            Fly(Vector3.Lerp(jyDiveFrom, onFloor, u * u), (onFloor - jyDiveFrom) / Mathf.Max(0.05f, s.jyDiveTime), 0f, default, 30f);
            Face(onFloor - jyDiveFrom);
            if (u >= 1f || (bodies[0].position - onFloor).magnitude < 0.3f) JyStomp(s, jySpot);
        }

        /// <summary>The hooves come down on the mark: the nearest enemy within jyStompRadius of it pressed flat (납작이) and the
        /// other enemies near that one tied (the fork); nobody there, a thud and dust.</summary>
        RagdollPawn JyStompTarget(PawnRushSkillParams s, Vector3 at)
        {
            RagdollPawn e = null;
            float best = s.jyStompRadius;
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.SkillUntargetable || o.Floating) continue;
                float dist = Flat(o.bodies[0].position - at).magnitude;
                if (dist > best || Mathf.Abs(o.FeetPoint.y - at.y) > 1.5f) continue;
                if (!PawnRushFunTest.On && !InSight4(o)) continue;
                best = dist;
                e = o;
            }
            return e;
        }

        void JyStomp(PawnRushSkillParams s, Vector3 at, RagdollPawn victim = null)
        {
            Vector3 dir = FlatDir(at - jyDiveFrom);
            var e = PawnRushFunTest.On ? JyStompTarget(s, at) : victim;
            if (PawnRushFunTest.On) EndFlight();
            else
            {
                EndFlight(Vector3.zero);
                launched = false;
                carryVel = anchorVel = Vector3.zero;
                skillAirSteer = 0f;
                KeepSkillLandingSafe();
            }
            JyHideSpot();
            planNote = (byte)((planNote & ~JyDiveNote) | JyStompedNote);
            planTime = 0f;
            if (e == null)
            {
                SkillDetail = Loc.T("밟은 적이 없습니다");
                KnightForkHomeNow();   // 12-05 fun test: back to the floor it last stood on (RagdollPawn.KnightFun.cs)
                return;
            }
            var headBody = e.bodies[(int)BodyId.Head];
            var headCollider = headBody.GetComponent<Collider>();
            Vector3 head = headBody.position;
            Vector3 hitAt = new Vector3(head.x, headCollider != null ? headCollider.bounds.max.y : head.y + 0.12f, head.z);
            // Pressed flat: 납작이.
            if (!e.GiveCc(Cc4.Flat, s.flatSeconds, this) && !PawnRushFunTest.On)
            {
                SkillDetail = Loc.T("밟기가 통하지 않습니다");
                return;
            }
            if (!PawnRushFunTest.On) e.HoldFlatTop();   // support under the hooves in this physics step
            Fx(SkillFxKind.JyStomp, e, hitAt, dir, 4);
            FeelHit(e, hitAt, dir, FeelHard);
            // The fork: the other enemies near it, their ankles shackled.
            Vector3 ground = e.FeetPoint;
            if (KnightForkBonk(s, e, ground, dir)) return;   // 12-05 fun test: two heads knocked, then home (RagdollPawn.KnightFun.cs)
            Fx(SkillFxKind.JyStomp, null, ground, dir, 5, s.jyForkRange);
            foreach (var o in All)
            {
                if (o == e || !UltFoe(o)) continue;
                if (Flat(o.bodies[0].position - ground).magnitude > s.jyForkRange || Mathf.Abs(o.FeetPoint.y - ground.y) > 1.5f) continue;
                o.GiveCc(Cc4.BoundRoot, s.jyForkBind, this, o.bodies[0].position);
                Fx(SkillFxKind.JyStomp, o, o.FeetPoint, FlatDir(o.bodies[0].position - ground), 6, s.jyForkBind);
            }
            if (KnightForkHomeNow()) { SkillDetail = Loc.F("{0} 납작!", e.DisplayName); return; }   // 12-05 fun test: home in place of the bounce
            if (!PawnRushFunTest.On)
            {
                SkillDetail = Loc.F("{0} 납작!", e.DisplayName);
                return;   // settle on the flat top without another launch
            }
            // Only the experimental kit without the return keeps its old bounce.
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Launch(side * 1.6f + dir * 0.6f + Vector3.up * Mathf.Sqrt(2f * Gravity4 * Mathf.Max(0.1f, s.jyStompBounce)));
            SkillDetail = Loc.F("{0} 납작!", e.DisplayName);
        }

        void JyLand(PawnRushSkillParams s)
        {
            JyHideSpot();
            Fx(SkillFxKind.JyStomp, null, FeetPoint, FlatDir(facing), 7, (planNote & JyStompedNote) != 0 ? 1f : 0f);
            jyMarked.Clear();
            jyLit = null;
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
        }

        // ---------------------------------------------------------------- keys and states

        /// <summary>Before the run (SetFourKeys): what the user's own skills do to the keys in their phases.</summary>
        void SetFourJYKeys()
        {
            if (planPhase == PlanPhase.None) return;
            switch (activeSkill)
            {
                case PawnRushSkillIds.RopePassant:
                    // The rope out: the left button swings and throws it (no dive).
                    if (planPhase != PlanPhase.Windup) break;
                    jyRopeHeld = rawShoveHeld || input.shove;   // (input's own is cleared below every step)
                    input.shove = false;
                    input.shoveHeld = false;
                    break;
                case PawnRushSkillIds.JumpStomp:
                    if (planPhase == PlanPhase.Windup || (planPhase == PlanPhase.Active &&
                        ((planNote & JyStompedNote) == 0 || (!PawnRushFunTest.On && !Grounded && planTime < 0.25f))))
                    {
                        // Straight up and down: no steering, no dive, no grab on the way.
                        input.move = Vector3.zero;
                        input.shove = false;
                        input.shoveHeld = false;
                        input.grab = false;
                        input.jump = false;
                    }
                    break;
                case PawnRushSkillIds.StepsDiag:
                    StepFeelKeys();   // no jump in the crouch or the steps - or, PawnStepFeel.JumpCuts, one cuts them short
                    break;
                case PawnRushSkillIds.DiagHit:
                    if (planPhase == PlanPhase.Windup || planPhase == PlanPhase.Active) input.jump = false;
                    break;
                case PawnRushSkillIds.SwordThrow:
                    // The sword held: the left button aims and throws it (no dive).
                    if (planPhase != PlanPhase.Aim) break;
                    jySwordClick = rawShoveHeld || input.shove;
                    input.shove = false;
                    input.shoveHeld = false;
                    break;
            }
            SetFourJYCKeys();   // the rook's: the strongman's buttons, the clone's keys (RagdollPawn.SetFourJYC.cs)
        }

        /// <summary>Every step (UpdateSetFourStates).</summary>
        void UpdateSetFourJYStates(PawnRushSkillParams s, float dt)
        {
            StepFeelTick(dt);   // the speed the pawn's steps left, when PawnStepFeel.Carry leaves some (RagdollPawn.PawnStepFeel.cs)
            UpdateSetFourJYBStates(s, dt);
            UpdateSetFourJYCStates(s, dt);
        }

        void ClearSetFourJYStates()
        {
            jyRopeSwinging = false;
            diagPinUntil = -1f;
            jyMarked.Clear();
            jyLit = null;
            jySpotOk = false;
            ClearSetFourJYBStates();
            ClearSetFourJYCStates();
        }
    }
}
