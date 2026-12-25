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
                    dir = JyBeamWay(s, from, dir);   // R1137 (S1)
                    float len = JyBeamLength(from, dir, s.jyBeamRange);
                    // The first two enemies on its line, nearest first.
                    var on = JyBeamOn(s, from, dir, len);
                    // R1138 (S24): ended by a wall right at the body: the light goes from the body to that wall.
                    if (JyBeamEnds(from, on, out float wall))
                    {
                        from = Chest + Vector3.up * 0.25f;
                        len = wall;
                    }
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

        /// <summary>The enemies on the beam, everyone where they are now, nearest first. R1138 (S24): with a wall right at the body
        /// (JyBeamWalled), only those the bishop has in sight.</summary>
        System.Collections.Generic.List<(float along, RagdollPawn who)> JyBeamOn(PawnRushSkillParams s, Vector3 from, Vector3 dir, float len)
        {
            var on = new System.Collections.Generic.List<(float along, RagdollPawn who)>();
            bool walled = JyBeamWalled(Chest, from, out _);
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.CurrentCc == Cc4.Frozen) continue;
                if (JyOnBeam(s, from, dir, len, o.Chest, out float along) && (!walled || JyBeamSees(Chest, o.Chest))) on.Add((along, o));
            }
            on.Sort((a, b) => a.along.CompareTo(b.along));
            return on;
        }

        /// <summary>A chest on the beam: along it before its end, within half its width and half a body of its line.</summary>
        static bool JyOnBeam(PawnRushSkillParams s, Vector3 from, Vector3 dir, float len, Vector3 chest, out float along)
        {
            Vector3 rel = chest - from;
            along = Vector3.Dot(rel, dir);
            if (along < 0f || along > len + 0.3f) return false;
            return (rel - dir * along).magnitude <= s.jyBeamWide * 0.5f + 0.45f;
        }

        /// <summary>R1137 (S1): the way the beam goes. The aim itself; online, when one it was about to stop in the picture its
        /// player aimed at (the first jyBeamHits on its line there: RagdollPawn.SkillLag.cs, from the bishop's chest there, as far
        /// as the walls let it) has run off it since, onto that one or between two of them. Only for more of them than the aim
        /// itself stops, and never at the cost of anyone it does stop: it can only add. Whom it stops is then asked of that beam
        /// as every screen draws it: nobody off it.</summary>
        Vector3 JyBeamWay(PawnRushSkillParams s, Vector3 from, Vector3 dir)
        {
            if (!SeenSelf4(out var me)) return dir;
            Vector3 then = me.chest + Vector3.up * 0.25f + FlatDir(dir) * 0.35f;
            float len = JyBeamLength(then, dir, s.jyBeamRange);
            bool walled = JyBeamWalled(me.chest, then, out _);   // (R1138: as JyBeamOn)
            var line = new System.Collections.Generic.List<(float along, RagdollPawn who)>();
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.CurrentCc == Cc4.Frozen) continue;
                if (SeenOn4(o, out var it) && JyOnBeam(s, then, dir, len, it.chest, out float along) && (!walled || JyBeamSees(me.chest, it.chest))) line.Add((along, o));
            }
            line.Sort((a, b) => a.along.CompareTo(b.along));
            var told = JyFirst(s, line);
            var kept = JyBeamStops(s, from, dir);
            // Onto each of the told that is about there still, then between two of them.
            var onto = told.FindAll(o => SeenOn4(o, out var it) && Stayed4(o, it));
            var ways = onto.ConvertAll(o => o.Chest - from);
            for (int i = 1; i < onto.Count; i++) ways.Add((onto[i - 1].Chest + onto[i].Chest) * 0.5f - from);
            Vector3 way = dir;
            int most = kept.FindAll(told.Contains).Count;
            RagdollPawn more = null;
            foreach (var to in ways)
            {
                if (to.magnitude < 0.5f || Vector3.Angle(dir, to) > 45f) continue;
                var on = JyBeamStops(s, from, to.normalized);
                var got = on.FindAll(told.Contains);
                if (got.Count <= most || !kept.TrueForAll(on.Contains)) continue;
                most = got.Count;
                way = to.normalized;
                more = got.Find(o => !kept.Contains(o));
            }
            if (more != null) SeenNote4("핀!", more);
            return way;
        }

        /// <summary>Whom a beam that way would stop now.</summary>
        System.Collections.Generic.List<RagdollPawn> JyBeamStops(PawnRushSkillParams s, Vector3 from, Vector3 dir)
            => JyFirst(s, JyBeamOn(s, from, dir, JyBeamLength(from, dir, s.jyBeamRange)));

        /// <summary>As many as the beam stops, from the near end of a line already in order.</summary>
        static System.Collections.Generic.List<RagdollPawn> JyFirst(PawnRushSkillParams s, System.Collections.Generic.List<(float along, RagdollPawn who)> line)
            => line.GetRange(0, Mathf.Min(line.Count, Mathf.Max(1, s.jyBeamHits))).ConvertAll(x => x.who);

        /// <summary>R1138 (S24): something solid between the body and the beam's start, 0.35 m ahead of it (<paramref name="wall"/>:
        /// how far from the body, m). A ray does not see what it starts in or past, so JyBeamLength missed the wall a bishop was
        /// pressed to (its body is 0.2 m from it), and the beam stopped the enemies behind it.</summary>
        bool JyBeamWalled(Vector3 chest, Vector3 from, out float wall)
        {
            Vector3 body = chest + Vector3.up * 0.25f;
            bool walled = SolidRay(body, (from - body).normalized, 0.36f, out var hit);   // (a hair past the start)
            wall = hit.distance;
            return walled;
        }

        /// <summary>Nothing solid between the two chests, not even a board right at the other's (InSight4 leaves the last 0.2 m).</summary>
        bool JyBeamSees(Vector3 chest, Vector3 other)
        {
            Vector3 to = other - chest;
            return !SolidRay(chest, to.normalized, to.magnitude, out _);
        }

        /// <summary>R1138 (S24): a wall right at the body ends the beam there, unless one on it (JyBeamOn) stands farther on than the
        /// wall (by JyOnBeam's 0.3 m), in the bishop's sight past a door frame, a wall's end or a bar: then it goes on as before.</summary>
        bool JyBeamEnds(Vector3 from, System.Collections.Generic.List<(float along, RagdollPawn who)> on, out float wall)
            => JyBeamWalled(Chest, from, out wall) && (on.Count == 0 || on[on.Count - 1].along <= wall - 0.05f);

        /// <summary>R1138: how far the beam that way would go now, and its start, for the screens before the shot
        /// (PawnRushSkillFx.FunBeamLine); 0, ended by a wall right at the body.</summary>
        public float JyBeamReach(PawnRushSkillParams s, float range, Vector3 dir, out Vector3 from)
        {
            from = Chest + Vector3.up * 0.25f + FlatDir(dir) * 0.35f;
            float len = JyBeamLength(from, dir, range);
            return s != null && JyBeamEnds(from, JyBeamOn(s, from, dir, len), out _) ? 0f : len;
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
