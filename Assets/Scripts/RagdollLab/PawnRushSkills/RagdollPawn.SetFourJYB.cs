using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The skills the user wrote (USER_SKILLS 4.2), bundle 2: the bishop's three. Host side; every PC draws them from the
    /// moments (SkillFxKind.JySword, JyBow, JyBeam; PawnRushSkillFx.SetFourJYB.cs). None of them moves the bishop
    /// anywhere (2.1); the cross is a post no one climbs or stands on. Not seen in Unity yet.
    ///
    ///   성검 던지기 (중급): since 2026-11-27 held (F), aimed over the shoulder with its path shown (the left click held),
    ///              thrown out on a diagonal left or right and curving in to the point looked at; the first enemy on the
    ///              way is pushed a little and bound 5 s in the middle of tilted X crosses (a picture: see below)
    ///   케틀 궁 (상급): the other team's leader is aimed at by itself (1 s, a red line and a target over its head, the
    ///              bishop free to move), then a homing bullet (40 m/s, through walls, stopped only by bodies): the leader
    ///              is blown back along the course; any other enemy it meets first takes it instead and is pushed a little;
    ///              no leader, no shot (and no cooldown)
    ///   핀! (중급): a narrow beam at once (0.4 m wide, 25 m, stopped by walls): the first two enemies on it freeze where
    ///              they are (멈춤 2 s)
    /// </summary>
    public partial class RagdollPawn
    {
        Vector3 jyBowPos;
        const byte JyBowStolenNote = 1;

        /// <summary>The leader the bow is on (its aim's second), or null.</summary>
        public RagdollPawn JyBowAimingAt => PlanSkill == PawnRushSkillIds.KettleBow && planPhase == PlanPhase.Windup ? planTarget : null;
        /// <summary>The bow's bullet was taken by another (the one in PlanTarget) - the notice says so.</summary>
        public bool JyBowStolen => PlanSkill == PawnRushSkillIds.KettleBow && planPhase == PlanPhase.Recovery && (planNote & JyBowStolenNote) != 0;

        // ---------------------------------------------------------------- 성검 던지기 (2026-11-27)

        // The user: "스킬 키를 누르면 성검을 든 상태가 되고, 클릭을 누르고 있으면 3인칭 게임에서 투사체를 던질때처럼 시점이
        // 변하며, 칼의 궤적이 표시됨. 칼이 던져지는 방향은 마우스를 참고하며, 좌/우 대각선으로만 가능. 칼은 그쪽방향으로
        // 날라가다 휘어져서 원래 바라보는 시점에 도달하고 사라짐. 적이 칼에 맞으면 살짝 넉백 후 그 위치해 거대한 x자
        // 십자가가 여러개 소환되어 그 중앙에 5초동안 꽁꽁 묶이며, 십자가는 살짝 비스듬한 모양".
        //   held      F: the sword in the hand (F again: put away, no cooldown; floored, it is dropped)
        //   aim       left click held: the camera comes in over the shoulder (CameraReachScale, OrbitCamera.AimShare) and
        //             the path shows (PawnRushPlanMarks); the side it goes out on is the way the mouse last turned since the
        //             click (more than jySwordSideTurn: left or right, 45° off the aim)
        //   throw     the click let go: out on that diagonal, curving in to the point looked at (a quadratic curve through
        //             a point jySwordBend of the way out), at jySwordSpeed; gone there
        //   hit       the first enemy on the way: pushed a little along it (no fall), and jySwordBindDelay later, where it
        //             has come to, the crosses come down round it: bound in the middle for jyCrossBind (5 s). The crosses are
        //             a picture (PawnRushSkillFx.SetFourJYB.cs): nothing to climb, nothing in anyone's way.
        Vector3 jySwordPos, jySwordHand, jySwordCtrl, jySwordEnd, jySwordAimStart;
        float jySwordT, jySwordDur, jySwordSide = 1f;
        bool jySwordClick, jySwordAimed, jySwordBound;
        RagdollPawn jySwordHit;
        const byte JySwordAimNote = 1, JySwordRightNote = 2;

        /// <summary>The holy sword is in the hand (the left click aims and throws it).</summary>
        public bool JySwordHolding => PlanSkill == PawnRushSkillIds.SwordThrow && planPhase == PlanPhase.Aim;
        /// <summary>Aiming the holy sword now (the host's word: every PC).</summary>
        public bool JySwordAiming => JySwordHolding && (planNote & JySwordAimNote) != 0;
        /// <summary>The way the sword goes out (or would): right of the aim (else left).</summary>
        public bool JySwordRight => (planNote & JySwordRightNote) != 0;

        /// <summary>The sword's way: from the hand out through <paramref name="ctrl"/>'s pull to <paramref name="end"/>.</summary>
        public static Vector3 JySwordCurve(Vector3 hand, Vector3 ctrl, Vector3 end, float t)
        {
            float u = 1f - t;
            return hand * (u * u) + ctrl * (2f * u * t) + end * (t * t);
        }

        /// <summary>The curve's pull point: out along the diagonal <paramref name="bend"/> of the flat way, a little up.</summary>
        public static Vector3 JySwordControl(Vector3 hand, Vector3 end, Vector3 diag, float bend)
        {
            Vector3 flat = end - hand;
            flat.y = 0f;
            return hand + diag * (flat.magnitude * bend) + Vector3.up * 0.3f;
        }

        /// <summary>The diagonal out of the aim's flat way to <paramref name="end"/>: 45° to the side.</summary>
        public static Vector3 JySwordDiagonal(Vector3 hand, Vector3 end, Vector3 fallback, bool right)
        {
            Vector3 flat = end - hand;
            flat.y = 0f;
            Vector3 way = flat.sqrMagnitude > 0.01f ? flat.normalized : fallback;
            return Quaternion.AngleAxis(right ? 45f : -45f, Vector3.up) * way;
        }

        void UpdateSwordThrow(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planTarget = null;
                    planNote = (byte)(jySwordSide > 0f ? JySwordRightNote : 0);
                    planDir = AimFlat();
                    jySwordClick = jySwordAimed = jySwordBound = false;
                    jySwordHit = null;
                    SkillDetail = "성검 소환";
                    Fx(SkillFxKind.JySword, null, Chest, planDir, 0, s.jySwordSummon);
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    planDir = AimFlat();
                    if (planTime < s.jySwordSummon) break;
                    planPhase = PlanPhase.Aim;
                    planTime = 0f;
                    SkillDetail = "성검 (좌클릭 꾹 = 겨누기, 떼면 던지기, F = 넣기)";
                    break;
                case PlanPhase.Aim:
                {
                    // In the hand, walking and jumping as ever.
                    planTime += dt;
                    if (State != PawnState.Active || Climbing || Floating)
                    {
                        JySwordAway(false);
                        break;
                    }
                    if (press && !jySwordAimed)
                    {
                        JySwordAway(true);
                        break;
                    }
                    if (jySwordClick && !jySwordAimed)
                    {
                        jySwordAimed = true;
                        jySwordAimStart = AimFlat();
                    }
                    if (!jySwordAimed) break;
                    // The side: the way the mouse last turned since the click.
                    float turn = Vector3.SignedAngle(jySwordAimStart, AimFlat(), Vector3.up);
                    if (Mathf.Abs(turn) > s.jySwordSideTurn) jySwordSide = Mathf.Sign(turn);
                    planNote = (byte)(JySwordAimNote | (jySwordSide > 0f ? JySwordRightNote : 0));
                    planPoint = JySwordAimPoint(s);
                    facing = AimFlat();
                    planDir = facing;
                    if (!jySwordClick) JySwordThrow(s);
                    break;
                }
                case PlanPhase.Active:
                    planTime += dt;
                    JySwordStep(s, dt);
                    break;
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (jySwordHit != null && !jySwordBound)
                    {
                        if (planTime >= s.jySwordBindDelay) JyCrossDown(s, jySwordHit);
                        break;
                    }
                    if (planTime >= 0.3f) EndPlanSkill();
                    break;
            }
        }

        /// <summary>Where the sword would go now: along the aim from the eyes, the first solid thing within jySwordRange,
        /// else that far; no nearer than 3 m.</summary>
        Vector3 JySwordAimPoint(PawnRushSkillParams s)
        {
            Vector3 eye = bodies[(int)BodyId.Head].position + Vector3.up * 0.2f;
            Vector3 aim = input.aim.sqrMagnitude > 0.01f ? input.aim.normalized : FlatDir(facing);
            Vector3 end = SolidRay(eye, aim, s.jySwordRange, out var hit) ? hit.point : eye + aim * s.jySwordRange;
            // An enemy on the aim (within 0.7 m of it, before what it meets) is the point looked at.
            float reach = (end - eye).magnitude, nearest = float.MaxValue;
            foreach (var o in All)
            {
                if (o == null || !UltFoe(o) || o.State == PawnState.Ragdoll && o.Floating) continue;
                Vector3 c = o.bodies[(int)BodyId.Chest].position;
                float t = Vector3.Dot(c - eye, aim);
                if (t < 1f || t > reach || t >= nearest || (eye + aim * t - c).magnitude > 0.7f) continue;
                nearest = t;
                end = c;
            }
            Vector3 flat = end - eye;
            flat.y = 0f;
            if (flat.magnitude < 3f) end = eye + AimFlat() * 3f + Vector3.down * 0.6f;
            return end;
        }

        void JySwordThrow(PawnRushSkillParams s)
        {
            Vector3 hand = Chest + Vector3.up * 0.4f + AimFlat() * 0.3f;
            Vector3 end = JySwordAimPoint(s);
            bool right = jySwordSide > 0f;
            Vector3 diag = JySwordDiagonal(hand, end, AimFlat(), right);
            jySwordHand = hand;
            jySwordEnd = end;
            jySwordCtrl = JySwordControl(hand, end, diag, s.jySwordBend);
            float length = 0.5f * ((jySwordCtrl - hand).magnitude + (end - jySwordCtrl).magnitude + (end - hand).magnitude);
            jySwordDur = Mathf.Max(0.25f, length / Mathf.Max(1f, s.jySwordSpeed));
            jySwordT = 0f;
            jySwordPos = hand;
            planPhase = PlanPhase.Active;
            planTime = 0f;
            planNote = (byte)(right ? JySwordRightNote : 0);
            planPoint = hand;
            facing = FlatDir(end - hand);
            skillHitSet.Clear();
            SkillDetail = "성검 던지기 (" + (right ? "오른쪽" : "왼쪽") + "으로)";
            Fx(SkillFxKind.JySword, null, hand, diag, 1, jySwordDur, end);
            StartCooldown(SetFourCooldown(PawnRushSkillIds.SwordThrow, s));   // (the cooldown runs from the throw)
        }

        /// <summary>The sword on its curve: the first enemy near its way is struck; a wall ends it early; at its end it is gone.</summary>
        void JySwordStep(PawnRushSkillParams s, float dt)
        {
            jySwordT = Mathf.Min(1f, jySwordT + dt / Mathf.Max(0.05f, jySwordDur));
            Vector3 next = JySwordCurve(jySwordHand, jySwordCtrl, jySwordEnd, jySwordT);
            Vector3 step = next - jySwordPos;
            float len = step.magnitude;
            if (len > 1e-4f)
            {
                Vector3 dir = step / len;
                if (JyRopeCatchSweep(jySwordPos, dir, len, s.jySwordCatch, out var caught, out var at))
                {
                    JySwordStrike(s, caught, at, dir);
                    return;
                }
                // A wall on the way (the floor at its very end is where it is going anyway).
                if (jySwordT < 0.9f && S3Sweep(jySwordPos, dir, len, 0.2f, planTime < 0.12f ? 1f : 0f, out var wallAt, out var piece))
                {
                    if (piece != null && UltFoe(piece)) JySwordStrike(s, piece, wallAt, dir);
                    else JySwordGone(wallAt);
                    return;
                }
            }
            jySwordPos = next;
            planPoint = next;
            if (jySwordT >= 1f) JySwordGone(jySwordEnd);
        }

        /// <summary>Struck: pushed a little along the sword's way (no fall); the crosses come jySwordBindDelay later.</summary>
        void JySwordStrike(PawnRushSkillParams s, RagdollPawn e, Vector3 at, Vector3 dir)
        {
            Vector3 way = FlatDir(dir);
            SkillHit(e, way * s.jySwordPush + Vector3.up * 1.2f, false, "성검");
            jySwordHit = e;
            jySwordBound = false;
            Fx(SkillFxKind.JySword, e, at, way, 4);
            FeelHit(e, at, way, FeelHard);
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
            SkillDetail = $"성검 → {e.DisplayName}";
        }

        /// <summary>The crosses round the one struck, where it has come to: bound in the middle for jyCrossBind.</summary>
        void JyCrossDown(PawnRushSkillParams s, RagdollPawn e)
        {
            jySwordBound = true;
            if (e == null || e.State == PawnState.Ragdoll && e.Floating) return;
            Vector3 feet = e.FeetPoint;
            if (SolidRay(feet + Vector3.up * 1.5f, Vector3.down, 4f, out var floor)) feet = floor.point;
            e.GiveCc(Cc4.BoundRoot, s.jyCrossBind, this, e.bodies[0].position);
            Fx(SkillFxKind.JySword, e, feet, FlatDir(facing), 2, s.jyCrossBind);
            SkillDetail = $"성검 → {e.DisplayName}: 십자가 {s.jyCrossBind:0}초";
            planTime = 0f;
        }

        /// <summary>At the end of its way (or a wall): gone in gold.</summary>
        void JySwordGone(Vector3 at)
        {
            Fx(SkillFxKind.JySword, null, at, FlatDir(facing), 3);
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
            SkillDetail = "성검이 사라짐";
        }

        /// <summary>Put away (F again, or dropped when floored): no cooldown, nothing thrown.</summary>
        void JySwordAway(bool tell)
        {
            Fx(SkillFxKind.JySword, null, Chest, FlatDir(facing), 5);
            jySwordAimed = false;
            EndPlanSkill();
            SkillDetail = tell ? "성검을 넣었어요" : "성검을 놓쳤어요";
        }

        // ---------------------------------------------------------------- 케틀 궁

        void UpdateKettleBow(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                {
                    if (!press || !CanStartSkill()) break;
                    var leader = EnemyLeader();
                    if (leader == null)
                    {
                        SkipNoTarget4("케틀 궁");
                        break;
                    }
                    SkillUses++;
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planTarget = leader;
                    planNote = 0;
                    planDir = FlatDir(leader.Chest - Chest);
                    SkillDetail = $"케틀 궁 → {leader.DisplayName} (1등)";
                    Fx(SkillFxKind.JyBow, leader, Chest, planDir, 0, s.jyBowAim);
                    break;
                }
                case PlanPhase.Windup:
                {
                    // The aim's second: the bishop goes where it likes; the leader may change hands meanwhile (it stays on
                    // the one it named).
                    planTime += dt;
                    var t = planTarget;
                    if (t == null || t.SkillUntargetable)
                    {
                        EndPlanSkill();   // (gone before the shot: nothing spent)
                        break;
                    }
                    planDir = FlatDir(t.Chest - Chest);
                    if (planTime < s.jyBowAim) break;
                    jyBowPos = Chest + Vector3.up * 0.45f + planDir * 0.35f;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    planPoint = jyBowPos;
                    // The kick of the shot: back half a metre, a stagger.
                    AddVelocity(-planDir * 2.5f);
                    Fx(SkillFxKind.JyBow, t, jyBowPos, planDir, 1, s.jyBowSpeed);
                    break;
                }
                case PlanPhase.Active:
                {
                    planTime += dt;
                    var t = planTarget;
                    if (t == null || t.SkillUntargetable || planTime > 6f)
                    {
                        planPhase = PlanPhase.Recovery;
                        planTime = 0f;
                        break;
                    }
                    // Homing on the leader's chest; through walls; the first body on its way takes it.
                    Vector3 to = t.Chest - jyBowPos;
                    float step = s.jyBowSpeed * dt, dist = to.magnitude;
                    Vector3 dir = dist > 1e-3f ? to / dist : planDir;
                    float go = Mathf.Min(step, dist);
                    RagdollPawn first = null;
                    float firstAlong = float.MaxValue;
                    foreach (var o in All)
                    {
                        if (!UltFoe(o) || o.CurrentCc == Cc4.Frozen) continue;
                        Vector3 rel = o.Chest - jyBowPos;
                        float along = Mathf.Clamp(Vector3.Dot(rel, dir), 0f, go + s.jyBowCatch);
                        float off = (rel - dir * along).magnitude;
                        if (off > s.jyBowCatch + 0.3f || along >= firstAlong) continue;
                        first = o;
                        firstAlong = along;
                    }
                    if (first != null && (first != t || dist <= go + s.jyBowCatch + 0.3f || firstAlong <= go))
                    {
                        JyBowHit(s, first, first == t, dir);
                        break;
                    }
                    jyBowPos += dir * go;
                    planPoint = jyBowPos;
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime < 0.7f) break;
                    EndPlanSkill();
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.KettleBow, s));
                    break;
            }
        }

        void JyBowHit(PawnRushSkillParams s, RagdollPawn o, bool leader, Vector3 dir)
        {
            if (leader)
            {
                // Blown back along the course (the way the race runs, backwards; its own facing in a course).
                Vector3 back = RaceProgress == null ? Vector3.back : -FlatDir(o.Facing);
                SkillHit(o, Throw4(back, 3), true, "케틀 궁");
                Fx(SkillFxKind.JyBow, o, o.Chest, back, 3);
                FeelHit(o, o.Chest, back, FeelHard);
                SkillDetail = $"케틀 궁: {o.DisplayName} 맞음!";
            }
            else
            {
                // Someone in the way: it takes it, pushed a little.
                SkillHit(o, Throw4(FlatDir(dir), 1), false, "케틀 궁 (대신 맞음)");
                Fx(SkillFxKind.JyBow, o, o.Chest, FlatDir(dir), 2);
                planNote |= JyBowStolenNote;
                SkillDetail = $"케틀 궁: {o.DisplayName}이(가) 대신 맞음";
            }
            planTarget = o;
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
            Fx(SkillFxKind.JyBow, null, Chest, FlatDir(facing), 4, 0.6f);
        }

        // ---------------------------------------------------------------- 핀!

        void UpdatePinBeam(PawnRushSkillParams s, bool press, float dt)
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
                    SkillDetail = "핀!";
                    Fx(SkillFxKind.JyBeam, null, Chest, planDir, 0, s.jyBeamPrep);
                    break;
                case PlanPhase.Windup:
                {
                    planTime += dt;
                    planDir = AimFlat();
                    if (planTime < s.jyBeamPrep) break;
                    Vector3 dir = Pitched(AimRay(), 10f);
                    Vector3 from = Chest + Vector3.up * 0.25f + FlatDir(dir) * 0.35f;
                    float len = JyBeamLength(from, dir, s.jyBeamRange);
                    // The first two enemies on its line, nearest first.
                    var on = new System.Collections.Generic.List<(float along, RagdollPawn who)>();
                    foreach (var o in All)
                    {
                        if (!UltFoe(o) || o.CurrentCc == Cc4.Frozen) continue;
                        Vector3 rel = o.Chest - from;
                        float along = Vector3.Dot(rel, dir);
                        if (along < 0f || along > len + 0.3f) continue;
                        if ((rel - dir * along).magnitude > s.jyBeamWide * 0.5f + 0.45f) continue;
                        on.Add((along, o));
                    }
                    on.Sort((a, b) => a.along.CompareTo(b.along));
                    Fx(SkillFxKind.JyBeam, null, from, dir, 1, len);
                    for (int i = 0; i < on.Count && i < Mathf.Max(1, s.jyBeamHits); i++)
                    {
                        var o = on[i].who;
                        if (FunPinCatch(o, dir)) continue;   // (12-05 fun test: a rubber pin, not 멈춤 - RagdollPawn.FunNumbers.cs)
                        o.GiveCc(Cc4.Frozen, s.jyBeamFreeze, this);
                        Fx(SkillFxKind.JyBeam, o, o.Chest, dir, 2 + i, s.jyBeamFreeze);
                    }
                    // (12-05 merge: with the rubber pin on, they are pinned, not stopped.)
                    SkillDetail = on.Count > 0 ? $"핀! {Mathf.Min(on.Count, s.jyBeamHits)}명 {(PawnRushFunNumbers.PinOn ? "핀" : "멈춤")}" : "핀! (빗나감)";
                    planPhase = PlanPhase.Recovery;
                    planTime = 0f;
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime < 0.25f) break;
                    EndPlanSkill();
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.PinBeam, s));
                    break;
            }
        }

        /// <summary>How far the beam goes before a wall (pieces do not stop it).</summary>
        float JyBeamLength(Vector3 from, Vector3 dir, float range)
        {
            int n = Physics.RaycastNonAlloc(from, dir, hits, range, ~0, QueryTriggerInteraction.Ignore);
            float best = range;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || ownSet.Contains(h.collider) || ColliderOwner.ContainsKey(h.collider) || PassesThrough(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (h.distance < best) best = h.distance;
            }
            return best;
        }

        // ---------------------------------------------------------------- states

        void UpdateSetFourJYBStates(PawnRushSkillParams s, float dt) { }

        void ClearSetFourJYBStates()
        {
            jySwordHit = null;
            jySwordAimed = jySwordClick = false;
        }
    }
}
