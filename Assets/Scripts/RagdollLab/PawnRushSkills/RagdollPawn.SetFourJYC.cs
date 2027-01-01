using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The skills the user wrote (USER_SKILLS 4.4), bundle 3: the rook's four. Host side; every PC draws them from the
    /// moments (SkillFxKind.JyGiant, JyStrong, JyTWall, JyBuild, JyWallLeg, JyWallEnd; PawnRushSkillFx.SetFourJYC.cs) and
    /// stands the walls' pictures (PawnRushKitWall). The rule over them (2.1): the giant goes back where it grew; the
    /// strongman lifts enemies only; no wall is a step up (NoTop) and the rook is where it was after building. Not seen in
    /// Unity yet.
    ///
    ///   거대화 (상급): 0.5 s to grow four times as big, 8 s a giant (it walks and jumps as ever): any enemy inside its drawn
    ///          body is kicked away (뻥), nothing pushes it; then it shrinks back to where it grew. With no room over its
    ///          head it does not grow (no cooldown). Its body's collision: the enemies inside the giant's size are kicked
    ///          out (no physical collider: the small body still walks the level)
    ///   힘세지기 (상급): 15 s big (drawn 1.5x) and heavy (pushed 30%, runs at 90%); the right button held lifts the enemy in
    ///          front (2 m, nearest the aim) over its head; the left button throws it 4 m ahead (1.5 m up), down it goes and
    ///          whoever it lands on too; a lifted one slips out after 3 s; teammates are never lifted
    ///   벨코즈 q 성벽 (중급): a wall runs out from its feet along the aim (20 m/s, 10 m), then - the key again or at 10 m - it
    ///          splits both ways at its head (4 m each): a T, 2 m high, 5 s
    ///   성벽 짓기 (상급): a clone slides along the aim (10 m/s, keeping its height) raising a wall behind it; the rook stays
    ///          put and the camera follows the clone; W, A, S or D turns it to that side (the nearest right angle; not ahead
    ///          or back), at most four times, 0.5 s apart; 24 m of its way (R1138: over a drop too), a wall in it or the key
    ///          again ends it; the rook knocked over or hindered meanwhile ends it too; no wall over a drop
    /// </summary>
    public partial class RagdollPawn
    {
        sealed class JyLeg
        {
            public PawnRushKitWall wall;
            public Vector3 a, dir;
            public float len, max, high, thick;
            public bool done;
            /// <summary>The enemies it has bounced off as it rose (each once).</summary>
            public readonly HashSet<RagdollPawn> bounced = new HashSet<RagdollPawn>();
        }

        // The giant: where it grew, the enemies it kicked lately.
        Vector3 jyGiantHome, jyGiantFace;
        readonly Dictionary<RagdollPawn, float> jyKicked = new Dictionary<RagdollPawn, float>();
        // The strongman: the one held, how long, the one thrown and its flight.
        RagdollPawn jyHeld, jyThrown, jyUnignore;
        float jyHeldFor, jyThrownFor, jyUnignoreFor;
        bool jyGrabKey, jyThrowKey;
        float jyGrabFor;   // R1137: how long the right button has been down since the skill's key (s; its 0.3 s windup is longer than any look-back)
        readonly HashSet<RagdollPawn> jyThrownHit = new HashSet<RagdollPawn>();
        // The walls: the T's legs, the clone's legs.
        readonly List<JyLeg> jyLegs = new List<JyLeg>();
        Vector3 jyClone, jyCloneDir, jyBuildMove;
        float jyBuildTurnWait, jyBuildBuilt;
        int jyBuildTurns;
        bool jyBuildMoveWas, jyBuildGap;
        const byte JyHoldNote = 1, JyWingsNote = 1;

        /// <summary>A giant now (nothing pushes it; its camera stands back).</summary>
        public bool JyGiantNow => PlanSkill == PawnRushSkillIds.Giant && planPhase == PlanPhase.Active;
        /// <summary>A strongman now (heavy and slow).</summary>
        public bool JyStrongNow => PlanSkill == PawnRushSkillIds.Strongman && planPhase == PlanPhase.Active;
        /// <summary>R1208 (the user, 12-27): a strongman stays one through a fall. First its own dive ("룩 힘세지기를 한 후 좌클릭을
        /// 누르거나 점프를하면 풀리는 문제가 있어": the left click with empty hands is the plain dive, limp as a fall is, and cut it
        /// short in RunSlots), then any ("힘세기지 적에도 다이빙이나 이런걸로 맞았을 때 풀리지 않게 해줘"): it goes down as ever and
        /// lets go of the one it holds (JyHoldStep), its time runs on, and it gets up as strong. The water still ends it.</summary>
        bool KeepsThroughFall4 => PlanSkill == PawnRushSkillIds.Strongman;
        /// <summary>The enemy a strongman holds over its head (its PlanTarget while the hold note is up), or null. For the screens
        /// (the rules go by jyHeld). R1138: nobody while 멈춤 has the rook - its hands carry no one then, the one it held fell at
        /// once, and the note goes only at the thaw (JyHoldStep): that one was drawn lying and kicking as it walked away.</summary>
        public RagdollPawn JyHolding => JyStrongNow && (planNote & JyHoldNote) != 0 && CurrentCc != Cc4.Frozen ? planTarget : null;
        /// <summary>R1138: the strongman whose hands carry this piece now, or null: its own hands lift nobody meanwhile. By
        /// JyHolding, so nobody's once 멈춤 has that strongman (this one fell free then), and the same on every PC.</summary>
        RagdollPawn CarriedBy4
        {
            get
            {
                foreach (var o in All)
                    if (o != null && o != this && o.JyHolding == this) return o;
                return null;
            }
        }
        /// <summary>Building walls: the camera follows the clone (any PC: the plan point is the clone).</summary>
        public bool JyBuilding => PlanSkill == PawnRushSkillIds.WallBuild && planPhase == PlanPhase.Active;

        /// <summary>2026-12-29 (Sword Fight's 개편판): a point a skill hands the camera while its body is somewhere the
        /// camera should not go (the bishop under the board: his shadow on it). Null - as it always is outside that
        /// skill - leaves the camera as it was.</summary>
        public Vector3? SkillCameraPoint { get; set; }

        /// <summary>2026-12-31 (Sword Fight's 개편판): that point is under the board and the camera looks up at it from below
        /// (LabCamera). False - as it always is outside that skill - leaves the camera as it was.</summary>
        public bool SkillCameraBelow { get; set; }

        /// <summary>Where the camera follows instead of the body (LabCamera): the clone while building.</summary>
        public Vector3? CameraFollowOverride => GiantNow && GiantPawnBody.Of(this) != null ? GiantPawnBody.Of(this).Shoulders : JyBuilding   // (R1259: a giant's shoulders)
            ? planPoint + Vector3.up * ((PawnRushSkills != null ? PawnRushSkills.jyWallHigh : 2f) + 0.12f)
            : SkillCameraPoint ?? QueenBladeEye;   // (R1252)
        /// <summary>How far back the camera stands (LabCamera): a giant's 2.5 times.</summary>
        public float CameraReachScale => JyGiantNow ? 2.5f : GiantNow ? 1f + 0.12f * GiantScale : RageSeen ? KnightRushFeel.RageCamera : KrAloft ? KnightRushFeel.ViewBack : JySwordAiming ? 0.45f : QueenBladeTower ? 2.4f : 1f;

        /// <summary>How far pushes take it (RagdollPawn.PushScale): a strongman 30%.</summary>
        float JyPushScale => JyStrongNow && PawnRushSkills != null ? PawnRushSkills.jyStrongPush : 1f;
        /// <summary>Its run's top speed (SkillMoveScale): a strongman 90%.</summary>
        float JyMoveScale => JyStrongNow && PawnRushSkills != null ? PawnRushSkills.jyStrongMove : 1f;

        // ---------------------------------------------------------------- 거대화

        void UpdateGiant(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                {
                    if (!press || !CanStartSkill()) break;
                    // Room to grow: nothing over its head up to its giant height.
                    float tall = Mathf.Max(1.2f, bodies[(int)BodyId.Head].position.y - FeetPoint.y + 0.3f) * s.jyGiantScale;
                    if (SolidRay(bodies[(int)BodyId.Head].position, Vector3.up, tall, out _))
                    {
                        SkillDetail = "거대화: 커질 자리가 없어요 (쿨 없음)";
                        Fx(SkillFxKind.SkillFail, null, FeetPoint, AimFlat(), (int)piece);
                        break;
                    }
                    SkillUses++;
                    MarkHome4(4);   // (STAGING_REVIEW 3.1: the big print where it grew, as the way back's)
                    jyGiantHome = FeetPoint;
                    jyGiantFace = FlatDir(facing);
                    jyKicked.Clear();
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planPoint = jyGiantHome;
                    SkillDetail = "거대화 (흐읍—)";
                    Fx(SkillFxKind.JyGiant, null, jyGiantHome, jyGiantFace, 0, s.jyGiantPrep);
                    break;
                }
                case PlanPhase.Windup:
                    planTime += dt;
                    if (planTime < s.jyGiantPrep) break;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    SkillDetail = "거대화!";
                    Fx(SkillFxKind.JyGiant, null, jyGiantHome, jyGiantFace, 1, s.jyGiantSeconds);
                    break;
                case PlanPhase.Active:
                {
                    planTime += dt;
                    // Every enemy inside its giant body is kicked away (each once in a while).
                    float k = Mathf.Clamp01(planTime / Mathf.Max(0.05f, s.jyGiantGrow)) * (s.jyGiantScale - 1f) + 1f;
                    float reach = 0.55f * k, high = 1.7f * k;
                    Vector3 me = bodies[0].position;
                    foreach (var o in All)
                    {
                        if (!UltFoe(o)) continue;
                        Vector3 d = o.bodies[0].position - me;
                        if (Flat(d).magnitude > reach + 0.35f || d.y > high || d.y < -1.5f) continue;
                        if (jyKicked.TryGetValue(o, out var at) && Time.time - at < 0.7f) continue;
                        jyKicked[o] = Time.time;
                        Vector3 away = Flat(d).sqrMagnitude > 0.01f ? Flat(d).normalized : FlatDir(facing);
                        SkillHit(o, Throw4(away, 2), true, "거대화");
                        Fx(SkillFxKind.JyGiant, o, o.Chest, away, 2);
                    }
                    if (planTime < s.jyGiantSeconds) break;
                    // Over: let go like a balloon, it flies back shrinking into where it grew (the way back's flight).
                    Vector3 was = FeetPoint;
                    Fx(SkillFxKind.JyGiant, null, jyGiantHome, jyGiantFace, 3, s.jyGiantDeflate, was);
                    FlyHomeNow4(s.jyGiantDeflate);
                    if (ret4Stage == Ret4None) Teleport(jyGiantHome + Vector3.up * standHeight, jyGiantFace);   // (on a client's copy)
                    planPhase = PlanPhase.Recovery;
                    planTime = 0f;
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime < s.jyGiantDeflate + 0.1f) break;
                    EndPlanSkill();
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.Giant, s));
                    break;
            }
        }

        // ---------------------------------------------------------------- 힘세지기

        void UpdateStrongman(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    jyHeld = jyThrown = null;
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planTarget = null;
                    planNote = 0;
                    SkillDetail = Loc.T("힘세지기");
                    Fx(SkillFxKind.JyStrong, null, FeetPoint, FlatDir(facing), 0, s.jyStrongPrep);
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    if (State == PawnState.Active) HoldStill(0.05f);   // (R1208: not one a blow has just sent flying)
                    if (planTime < s.jyStrongPrep) break;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    SkillDetail = Loc.T("우클릭을 누르고 있으면 들고, 좌클릭으로 던집니다");
                    Fx(SkillFxKind.JyStrong, null, FeetPoint, FlatDir(facing), 1, s.jyStrongSeconds);
                    break;
                case PlanPhase.Active:
                {
                    planTime += dt;
                    if (jyHeld != null) JyHoldStep(s, dt);
                    // (R1034 §4-6: flat or bound, its hands lift nobody. R1138: nor lifted itself ("들린 적은 버둥거리기만 한다"): two
                    // strongmen running at each other lifted one another in the same step, each then drawn up over the other's head.)
                    else if (jyGrabKey && !HoldBreaks4 && CarriedBy4 == null && State == PawnState.Active)   // (R1208: not lying down)
                    {
                        var o = JyLiftable(s);
                        if (o != null)
                        {
                            jyHeld = o;
                            jyHeldFor = 0f;
                            if (jyUnignore == o) jyUnignore = null;   // (R1208: held again, it passes through until let go)
                            o.LiftedFree4();   // R1034 (skill priority §4-3): a rope round it lets go, a tie or a bind comes off
                            IgnorePiece(o, true);   // (held over its head: the two pass through each other)
                            planTarget = o;
                            planNote |= JyHoldNote;
                            o.LastSkillHit = "힘세지기: 들림";
                            Fx(SkillFxKind.JyStrong, o, o.Chest, FlatDir(facing), 2, s.jyStrongEscape);
                            // A grab and a throw pressed in the same tick still form a throw, not a dive.
                            if (jyThrowKey) JyHoldStep(s, dt);
                        }
                    }
                    JyThrownStep(dt);
                    jyThrowKey = false;
                    if (planTime < s.jyStrongSeconds) break;
                    if (jyHeld != null) JyDropHeld(false);
                    Fx(SkillFxKind.JyStrong, null, FeetPoint, FlatDir(facing), 5);
                    planPhase = PlanPhase.Recovery;
                    planTime = 0f;
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    JyThrownStep(dt);
                    if (planTime < 0.5f) break;
                    EndPlanSkill();
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.Strongman, s));
                    break;
            }
        }

        /// <summary>The enemy in front it can lift: within jyStrongReach, in front (60° either side), nearest the aim.</summary>
        RagdollPawn JyLiftable(PawnRushSkillParams s)
        {
            // R1137 (S1): online, the button just gone down (no longer ago than the picture is old) and another one in front on its
            // player's screen: the one of the two that was the nearer to the aim there - the screen's only if it is still about
            // there, not behind its back and not in another rook's hands since. (With one enemy about, that is the one over the
            // red cell there: PawnRushSkillFx.JyStrongRunFx.) Held on, whoever comes in front is taken as they do, on every screen.
            var now = LookNow4();
            var here = JyLiftable(s, false, now);
            if (jyGrabFor > skillViewLag || !SeenSelf4(out var was)) return here;
            var seen = JyLiftable(s, true, was);
            if (seen == here || !NearerAim4(was, seen, here) || seen.LiftedBy4 != null
                || !StillThere4(seen, s.jyStrongReach + 0.3f + SkillLag.FartherNow, 1.3f)
                || Vector3.Angle(now.face, Flat(seen.bodies[0].position - now.hips)) > 90f) return here;
            SeenNote4("힘세지기 (들기)", seen);
            return seen;
        }

        RagdollPawn JyLiftable(PawnRushSkillParams s, bool seen, in Look4 me)
        {
            Vector3 aim = AimFlat();
            RagdollPawn best = null;
            float bestA = float.MaxValue;
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.CurrentCc == Cc4.Frozen || o.JyGiantNow) continue;
                if (!LookAt4(o, seen, out var it)) continue;
                Vector3 d = it.hips - me.hips;
                if (Flat(d).magnitude > s.jyStrongReach + 0.3f || Mathf.Abs(d.y) > 1.3f || Vector3.Angle(me.face, Flat(d)) > 60f) continue;
                if (!InSight4(me.chest, it.chest)) continue;   // R1034 (skill priority §4-2): no hands through a wall
                float a = Vector3.Angle(aim, Flat(d));
                if (a < bestA)
                {
                    bestA = a;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>The view's side of JyLiftable (the cell under the one it could lift, PawnRushSkillFx.JyStrongRunFx): what
        /// keeps one in reach out of its hands - frozen, a giant, a wall between the two. R1034 (skill priority §4-2, §4-3;
        /// seen in the skill test scene, 12-09: the cell lay under the enemy behind a wall while the hands took the one in
        /// the open). R1138: nor any while its own hands lift nobody (멈춤; flat, bound or
        /// carried itself, as in UpdateStrongman).</summary>
        public bool JyLiftBarred4(RagdollPawn o) =>
            o == null || o.CurrentCc == Cc4.Frozen || o.JyGiantNow || CurrentCc == Cc4.Frozen || HoldBreaks4 || CarriedBy4 != null || !InSight4(o);

        /// <summary>Held over its head, kicking: thrown on the left button, slipping out after jyStrongEscape.</summary>
        void JyHoldStep(PawnRushSkillParams s, float dt)
        {
            var o = jyHeld;
            // (R1034, skill priority §4-3: frozen in the hands, it stays where it is frozen - 멈춤 is over 들림; B6: a respawn's
            // guard lets go of it at once, as the water does. §4-6: the rook flat or bound lets go; the rook frozen held it
            // no longer meanwhile - its flight lapsed and it fell - so at the thaw it is not snatched back. R1208: the rook
            // floored lets go too, from the step after the blow: a throw of the same moment still goes, StruckThisStep4.)
            if (o == null || (State == PawnState.Ragdoll && !StruckThisStep4) || o.SkillUntargetable || o.Floating || o.Frozen4 || HoldBreaks4 || (jyHeldFor > 0f && !o.flight))
            {
                JyDropHeld(false);
                return;
            }
            jyHeldFor += dt;
            Vector3 over = bodies[(int)BodyId.Head].position + Vector3.up * 0.9f;
            o.Fly(over, Flat(bodies[0].linearVelocity), 0f, default, 20f);
            o.Face(Vector3.Cross(Vector3.up, FlatDir(facing)));
            if (jyThrowKey)
            {
                // Thrown: 4 m ahead along the aim, 1.5 m up, down it goes where it lands.
                Vector3 to = FeetPoint + AimFlat() * s.jyStrongThrow;
                o.EndFlight();
                float arcTop = Mathf.Max(0.2f, FeetPoint.y + s.jyStrongThrowHigh - Mathf.Max(o.FeetPoint.y, to.y));
                Vector3 v = ArcTo4(o.FeetPoint, to, arcTop, out _);   // (STAGING_REVIEW 3.1: no higher than the spec's 1.5 m)
                SkillHit(o, v, true, "힘세지기 (던지기)");
                // The arc exactly, the hit's own push added to it. R1034 (skill priority B3, D9): only onto a piece the hit put
                // down (not a guarded or just-risen one, which slips down from the head), and as far as a push would go under
                // its hindrance (쪼꼬미 twice), no farther than 12 m.
                if (skillHitFloored) o.Launch(o.CcThrow4(v));
                Fx(SkillFxKind.JyStrong, o, o.Chest, AimFlat(), 3);
                FeelHit(o, o.Chest, AimFlat(), FeelHard);
                jyThrown = o;
                jyThrownFor = 0f;
                jyThrownHit.Clear();
                jyHeld = null;
                JyPassLeft(o);   // (touching again once it is clear of the head)
                planNote = (byte)(planNote & ~JyHoldNote);
                return;
            }
            if (jyHeldFor >= s.jyStrongEscape) JyDropHeld(true);
        }

        void JyDropHeld(bool slipped)
        {
            var o = jyHeld;
            jyHeld = null;
            planNote = (byte)(planNote & ~JyHoldNote);
            if (o == null) return;
            o.EndFlight(Vector3.down * 1f);
            JyPassLeft(o);
            if (slipped) Fx(SkillFxKind.JyStrong, o, o.Chest, FlatDir(facing), 4);
        }

        /// <summary>One just out of the hands: the two pass through each other until it is clear (JyThrownStep). R1208: one let
        /// go before it, still near, touches again now - only the last one was kept, and the other passed for good.</summary>
        void JyPassLeft(RagdollPawn o)
        {
            if (jyUnignore != null && jyUnignore != o) IgnorePiece(jyUnignore, false);
            jyUnignore = o;
            jyUnignoreFor = 0f;
        }

        /// <summary>A thrown enemy for a second: whoever it flies into goes down too.</summary>
        void JyThrownStep(float dt)
        {
            // (R1208: the 3 s run while it is strong too - it falls and lets go, and stays strong beside the one it dropped.)
            // (After them the two need only not lie in each other: touching again inside one another throws both.)
            if (jyUnignore != null) jyUnignoreFor += dt;
            if (jyUnignore != null && (jyUnignore.bodies[0].position - bodies[0].position).magnitude > (jyUnignoreFor >= 3f ? 0.9f : 1.6f))
            {
                IgnorePiece(jyUnignore, false);
                jyUnignore = null;
            }
            if (jyThrown == null) return;
            jyThrownFor += dt;
            if (jyThrownFor > 1.2f)
            {
                jyThrown = null;
                return;
            }
            Vector3 at = jyThrown.bodies[0].position;
            foreach (var o in All)
            {
                if (o == jyThrown || !UltFoe(o) || jyThrownHit.Contains(o)) continue;
                if ((o.bodies[0].position - at).magnitude > 0.95f) continue;
                jyThrownHit.Add(o);
                Vector3 away = FlatDir(o.bodies[0].position - at);
                SkillHit(o, Throw4(away, 1), true, "힘세지기 (날아온 적)");
                Fx(SkillFxKind.S3Hit, o, o.bodies[(int)BodyId.Head].position, away, 1);
            }
        }

        // ---------------------------------------------------------------- the walls (the T and the clone's)

        /// <summary>A wall leg starting at <paramref name="a"/> along <paramref name="dir"/>, growing as it is told; solid on
        /// the host, a picture elsewhere (JyWallLeg tells them); teammates pass. Nobody stands on it, but an enemy may climb
        /// over it (2026-11-27: "소환된 후에는 벽을 타고 넘을 수 있음": NoTop slides a climber down the far side).</summary>
        JyLeg JyStartLeg(PawnRushSkillParams s, Vector3 a, Vector3 dir, float max, float speed, float high, float thick)
        {
            if (SolidRay(a + Vector3.up * 1.5f, Vector3.down, 4f, out var floor)) a = floor.point;
            // R1227: along the floor's own line where that slopes (PawnRushKitWall.Floor.cs).
            var line = PawnRushKitWall.FloorLine.Trace(this, a, dir, max, thick);
            var wall = PawnRushKitWall.Raise(PawnRushKitWall.NextId(), this, a, a + dir * 0.05f, high, thick, 60f, 0.15f, true, line);
            wall.NoTop = true;
            foreach (var o in All)
                if (o != null && o != this && IsAllyOf(o)) wall.LetPass(o);
            var leg = new JyLeg { wall = wall, a = a, dir = dir, len = 0.05f, max = max, high = high, thick = thick };
            jyLegs.Add(leg);
            Fx(SkillFxKind.JyWallLeg, null, a, dir, wall.Id, speed, new Vector3(max, high, thick));
            return leg;
        }

        /// <summary>Where the leg has come to, on its floor.</summary>
        static Vector3 JyHead(JyLeg leg)
        {
            Vector3 head = leg.a + leg.dir * leg.len;
            if (leg.wall != null && leg.wall.Follows) head.y = leg.wall.FloorAlong(leg.len);
            return head;
        }

        /// <summary>R1227: the height of the floor a wall stands on under <paramref name="from"/>, no more than
        /// <paramref name="down"/> below it: any level thing, but the rooks' walls themselves.</summary>
        public bool WallFloor(Vector3 from, float down, out float y)
        {
            y = 0f;
            float best = float.MaxValue;
            int n = Physics.RaycastNonAlloc(new Ray(from, Vector3.down), hits, down, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= best || ownSet.Contains(h.collider) || ColliderOwner.ContainsKey(h.collider) || PassesThrough(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (PawnRushKitWall.All.Count > 0 && h.collider.GetComponentInParent<PawnRushKitWall>() != null) continue;
                best = h.distance;
                y = h.point.y;
            }
            return best < float.MaxValue;
        }

        /// <summary>The leg grows <paramref name="step"/> (to its most); an enemy it rises into bounces back off it a little
        /// (2026-11-27: "벽이 소환될 때 적이 닿으면 살짝 뒤로 튕겨나가고"), each once.</summary>
        void JyGrowLeg(PawnRushSkillParams s, JyLeg leg, float step)
        {
            if (leg.done || leg.wall == null) return;
            float was = leg.len;
            leg.len = Mathf.Min(leg.max, leg.len + step);
            Vector3 end = leg.a + leg.dir * leg.len;
            leg.wall.SetLine(leg.a, end);
            Vector3 side = Vector3.Cross(Vector3.up, leg.dir);
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.State != PawnState.Active) continue;
                Vector3 d = o.bodies[0].position - leg.a;
                float along = Vector3.Dot(Flat(d), leg.dir), across = Vector3.Dot(Flat(d), side);
                if (along < was - 0.4f || along > leg.len + 0.4f || Mathf.Abs(across) > leg.thick * 0.5f + 0.55f || Mathf.Abs(d.y - (leg.wall.FloorAlong(along) - leg.a.y)) > leg.high + 0.5f) continue;
                Vector3 back = side * (across >= 0f ? 1f : -1f);
                if (leg.bounced.Add(o))
                {
                    o.AddVelocity(back * s.jyWallBounce + Vector3.up * s.jyWallBounceUp);
                    o.LastSkillHit = "성벽에 튕김";
                    Fx(SkillFxKind.S3Hit, o, o.bodies[(int)BodyId.Head].position, back, 1);
                }
                else o.AddVelocity(back * 1.5f);   // (still in its way: out of it)
            }
        }

        /// <summary>The leg stops growing and stands <paramref name="seconds"/> (JyWallEnd tells the other PCs).</summary>
        void JyEndLeg(JyLeg leg, float seconds)
        {
            if (leg == null || leg.done) return;
            leg.done = true;
            if (leg.wall == null) return;
            leg.wall.StandFor(seconds);
            Fx(SkillFxKind.JyWallEnd, null, JyHead(leg), leg.dir, leg.wall.Id, seconds);
        }

        // ---------------------------------------------------------------- 벨코즈 q 성벽

        void UpdateTWall(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    jyLegs.Clear();
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planNote = 0;
                    planDir = AimFlat();
                    planPoint = FeetPoint;
                    SkillDetail = "벨코즈 q 성벽";
                    Fx(SkillFxKind.JyTWall, null, FeetPoint, planDir, 0, s.jyTWallPrep);
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    HoldStill(0.05f);
                    if (planTime < s.jyTWallPrep) break;
                    planPoint = JyStartLeg(s, FeetPoint + planDir * 0.8f, planDir, s.jyTWallLength, s.jyTWallSpeed, s.jyTWallHigh, s.jyTWallThick).a;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    SkillDetail = Loc.T("성벽이 뻗어요 (스킬 키: 가르기)");   // (R1138: "F" was wrong in the second slot, or bound anew)
                    break;
                case PlanPhase.Active:
                {
                    planTime += dt;
                    if ((planNote & JyWingsNote) == 0)
                    {
                        var stem = jyLegs.Count > 0 ? jyLegs[0] : null;
                        if (stem == null)
                        {
                            EndPlanSkill();
                            break;
                        }
                        // A wall or a drop ahead of its head stops it there.
                        Vector3 head = JyHead(stem);
                        bool blocked = SolidRay(head + Vector3.up * 1f, stem.dir, s.jyTWallSpeed * dt + 0.4f, out _)
                                       || !SolidRay(head + stem.dir * 0.6f + Vector3.up * 1.5f, Vector3.down, 3.5f, out _);
                        if (!blocked) JyGrowLeg(s, stem, s.jyTWallSpeed * dt);
                        planPoint = JyHead(stem);   // R1134: how far, for the other PCs' pictures (JyWallLegFx)
                        if (press || blocked || stem.len >= stem.max - 0.01f)
                        {
                            // The split: both ways at its head.
                            JyEndLeg(stem, s.jyTWallSeconds + 0.3f);
                            Vector3 at = JyHead(stem), side = Vector3.Cross(Vector3.up, stem.dir);
                            JyStartLeg(s, at, side, s.jyTWallWing, s.jyTWallSpeed, s.jyTWallHigh, s.jyTWallThick);
                            JyStartLeg(s, at, -side, s.jyTWallWing, s.jyTWallSpeed, s.jyTWallHigh, s.jyTWallThick);
                            planNote |= JyWingsNote;
                            planPoint = at;
                            Fx(SkillFxKind.JyTWall, null, at, stem.dir, 1);
                        }
                        break;
                    }
                    bool growing = false;
                    for (int i = 1; i < jyLegs.Count; i++)
                    {
                        var w = jyLegs[i];
                        if (w.done) continue;
                        JyGrowLeg(s, w, s.jyTWallSpeed * dt);
                        if (i == 1) planPoint = JyHead(w);
                        if (w.len >= w.max - 0.01f) JyEndLeg(w, s.jyTWallSeconds);
                        else growing = true;
                    }
                    if (growing) break;
                    planPhase = PlanPhase.Recovery;
                    planTime = 0f;
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime < 0.2f) break;
                    jyLegs.Clear();
                    EndPlanSkill();
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.TWall, s));
                    break;
            }
        }

        // ---------------------------------------------------------------- 성벽 짓기

        void UpdateWallBuild(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    jyLegs.Clear();
                    jyClone = FeetPoint;
                    jyCloneDir = AimFlat();
                    jyBuildTurns = 0;
                    jyBuildTurnWait = 0f;
                    jyBuildBuilt = 0f;
                    jyBuildGap = false;
                    jyBuildMoveWas = true;   // (a key already down does not turn it)
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    planNote = 0;
                    planDir = jyCloneDir;
                    planPoint = jyClone;
                    HaltDash();
                    JyStartLeg(s, jyClone, jyCloneDir, s.jyBuildLength, s.jyBuildSpeed, s.jyWallHigh, s.jyWallThick);
                    SkillDetail = Loc.T("성벽 짓기 (이동 키로 꺾고 스킬 키로 끝내기)");   // (R1138: the same)
                    Fx(SkillFxKind.JyBuild, null, jyClone, jyCloneDir, 0, s.jyBuildLength);
                    break;
                case PlanPhase.Active:
                {
                    planTime += dt;   // (the rook sits still, a statue: its keys go to the clone, SetFourJYCKeys)
                    // (R1034, skill priority D8: any hindrance ends it, as it did - but a freeze, which holds the rook's whole
                    // step: the build stands still and goes on after it, as it did. Said here for the one step a freeze of
                    // this very moment still lets it make, §4-5.)
                    if (State != PawnState.Active || (CurrentCc != Cc4.None && CurrentCc != Cc4.Frozen))
                    {
                        JyBuildOver(s, false);
                        break;
                    }
                    if (press && planTime > 0.2f)
                    {
                        JyBuildOver(s, true);
                        break;
                    }
                    // A turn: the move key's side of the way it goes (the nearest right angle), a fresh press, 0.5 s apart.
                    jyBuildTurnWait -= dt;
                    Vector3 m = Flat(jyBuildMove);
                    bool held = m.sqrMagnitude > 0.25f;
                    if (held && !jyBuildMoveWas && jyBuildTurnWait <= 0f && jyBuildTurns < s.jyBuildTurns)
                    {
                        Vector3 right = Vector3.Cross(Vector3.up, jyCloneDir);
                        float across = Vector3.Dot(m.normalized, right), ahead = Vector3.Dot(m.normalized, jyCloneDir);
                        if (Mathf.Abs(across) > Mathf.Abs(ahead))
                        {
                            var leg = jyLegs.Count > 0 ? jyLegs[jyLegs.Count - 1] : null;
                            JyEndLeg(leg, 60f);   // (stands until the whole build is over)
                            jyCloneDir = right * Mathf.Sign(across);
                            planDir = jyCloneDir;
                            jyBuildTurns++;
                            planNote = (byte)jyBuildTurns;   // (every PC's screen shows the turns left)
                            jyBuildTurnWait = s.jyBuildTurnCool;
                            Fx(SkillFxKind.JyBuild, null, jyClone, jyCloneDir, 1, jyBuildTurns);
                            if (!jyBuildGap) JyStartLeg(s, jyClone, jyCloneDir, s.jyBuildLength - jyBuildBuilt, s.jyBuildSpeed, s.jyWallHigh, s.jyWallThick);
                        }
                    }
                    jyBuildMoveWas = held;
                    // On along its way, keeping its height; a wall ahead ends it.
                    float step = s.jyBuildSpeed * dt;
                    if (SolidRay(jyClone + Vector3.up * 1f, jyCloneDir, step + 0.35f, out var hit) && !JyOwnWall(hit.collider))
                    {
                        JyBuildOver(s, true);
                        break;
                    }
                    jyClone += jyCloneDir * step;
                    var under = jyLegs.Count > 0 ? jyLegs[jyLegs.Count - 1] : null;
                    if (!jyBuildGap && under != null && !under.done && under.wall != null && under.wall.Follows)
                        jyClone.y = under.wall.FloorAlong(under.len + step);   // R1227: up and down with the floor
                    planPoint = jyClone;
                    // No floor under it: no wall there (the leg stops; a new one starts where the floor comes back).
                    bool floor = SolidRay(jyClone + Vector3.up * 1.2f, Vector3.down, 3.2f, out _);
                    var cur = jyLegs.Count > 0 ? jyLegs[jyLegs.Count - 1] : null;
                    if (!floor && !jyBuildGap)
                    {
                        JyEndLeg(cur, 60f);
                        jyBuildGap = true;
                    }
                    else if (floor && jyBuildGap)
                    {
                        jyBuildGap = false;
                        cur = JyStartLeg(s, jyClone, jyCloneDir, s.jyBuildLength - jyBuildBuilt, s.jyBuildSpeed, s.jyWallHigh, s.jyWallThick);
                    }
                    if (!jyBuildGap && cur != null && !cur.done) JyGrowLeg(s, cur, step);
                    // R1138: the way over a drop counts as well (still no wall there), so the build is over as its bar runs out:
                    // a clone past an edge never came to its length, and flew on until the key or a wall ahead.
                    jyBuildBuilt += step;
                    if (jyBuildBuilt >= s.jyBuildLength) JyBuildOver(s, true);
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime < 0.3f) break;
                    jyLegs.Clear();
                    EndPlanSkill();
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.WallBuild, s));
                    break;
            }
        }

        bool JyOwnWall(Collider c)
        {
            foreach (var leg in jyLegs)
                if (leg.wall != null && leg.wall.Has(c)) return true;
            return false;
        }

        /// <summary>The build ends: every leg stands jyBuildSeconds; enemies shut in on all four sides are told ("!").</summary>
        void JyBuildOver(PawnRushSkillParams s, bool finished)
        {
            foreach (var leg in jyLegs)
            {
                if (leg.done && leg.wall != null) leg.wall.StandFor(s.jyBuildSeconds);
                JyEndLeg(leg, s.jyBuildSeconds);
            }
            // (Every PC: the legs ended above stood 60 s; tell them the real time.)
            foreach (var leg in jyLegs)
                if (leg.wall != null) Fx(SkillFxKind.JyWallEnd, null, JyHead(leg), leg.dir, leg.wall.Id, s.jyBuildSeconds);
            if (finished)
            {
                foreach (var o in All)
                {
                    if (!UltFoe(o) || Flat(o.bodies[0].position - jyClone).magnitude > 20f) continue;
                    if (JyShutIn(o)) Fx(SkillFxKind.JyBuild, o, o.Chest, Vector3.up, 2);
                }
            }
            Fx(SkillFxKind.JyBuild, null, jyClone, jyCloneDir, finished ? 3 : 4);
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
        }

        /// <summary>Walls of this build on four sides of <paramref name="o"/> (flat rays along the first leg's way and across).</summary>
        bool JyShutIn(RagdollPawn o)
        {
            if (jyLegs.Count == 0) return false;
            Vector3 f = jyLegs[0].dir, r = Vector3.Cross(Vector3.up, f), c = o.bodies[0].position;
            foreach (var way in new[] { f, -f, r, -r })
            {
                bool hitOwn = false;
                int n = Physics.RaycastNonAlloc(c, way, hits, 16f, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n && !hitOwn; i++) hitOwn = JyOwnWall(hits[i].collider);
                if (!hitOwn) return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- the walls' bumps, the keys, the states

        /// <summary>Before the run (SetFourJYKeys): the strongman's buttons, the clone's keys.</summary>
        void SetFourJYCKeys()
        {
            switch (activeSkill)
            {
                case PawnRushSkillIds.Strongman:
                    jyGrabFor = input.grab ? jyGrabFor + Time.fixedDeltaTime : 0f;
                    if (planPhase != PlanPhase.Active) break;
                    // The right button lifts (no plain grab meanwhile); with one held, the left button throws (no dive).
                    jyGrabKey = input.grab;
                    input.grab = false;
                    if (jyHeld != null || (jyGrabKey && input.shove && !HoldBreaks4 && JyLiftable(PawnRushSkills) != null))
                    {
                        jyThrowKey |= input.shove;
                        input.shove = false;
                        input.shoveHeld = false;
                    }
                    break;
                case PawnRushSkillIds.WallBuild:
                    if (planPhase != PlanPhase.Active) break;
                    // The keys steer the clone: the rook itself stands (12-05 fun test: walks along the wall's way instead,
                    // PawnRushQueenRookFun.WallWalk; RagdollPawn.FunQueenRook.cs).
                    jyBuildMove = input.move;
                    input.move = FunBuildWalk4(jyBuildMove);
                    input.jump = false;
                    input.sprint = false;
                    input.shove = false;
                    input.shoveHeld = false;
                    input.grab = false;
                    break;
            }
        }

        void UpdateSetFourJYCStates(PawnRushSkillParams s, float dt)
        {
            // (2026-11-27: no bump off a standing wall any more - an enemy may climb over it; it bounces only as it rises.)
            // R1034 (skill priority B5): one let go when the strongman was cut short, or still on the rook when it ended,
            // touches the rook again once clear of it - or after 3 s, not passing through it for good.
            if (jyUnignore == null || PlanSkill == PawnRushSkillIds.Strongman) return;   // (strong: JyThrownStep sees to it)
            jyUnignoreFor += dt;
            if (jyUnignoreFor < 3f && (jyUnignore.bodies[0].position - bodies[0].position).magnitude <= 1.6f) return;
            IgnorePiece(jyUnignore, false);
            jyUnignore = null;
        }

        /// <summary>R1034 (skill priority B4, B5, B7; EndPlanSkill, first): a skill of the user's rook or pawn cut short -
        /// knocked over, the water, a respawn, a piece switch - leaves nothing behind: its walls stand their own few seconds
        /// (not the 60 s a leg is raised with), the one held overhead is let go, a rope in the hand is put away on every
        /// screen.</summary>
        void JyCutShort4()
        {
            if (NetworkPuppet) return;   // (the host's: its moments tell the other PCs)
            if (jyHeld != null) JyDropHeld(false);
            // R1138: cut short, a strongman tells its end as at its own (which has left Active by now: never twice). Nothing
            // was told, and every screen drew the rook big for the rest of its 15 s, its arms up until its next grab.
            if (JyStrongNow) Fx(SkillFxKind.JyStrong, null, FeetPoint, FlatDir(facing), 5);
            if (planPhase == PlanPhase.Windup && activeSkill == PawnRushSkillIds.RopePassant)
            {
                jyRopeSwinging = false;
                Fx(SkillFxKind.JyRope, null, Chest, FlatDir(facing), 1);
            }
            var s = PawnRushSkills;
            if (planPhase != PlanPhase.Active || s == null || jyLegs.Count == 0) return;
            if (activeSkill == PawnRushSkillIds.WallBuild) JyBuildOver(s, false);
            else if (activeSkill == PawnRushSkillIds.TWall)
                foreach (var leg in jyLegs)
                    if (!leg.done) JyEndLeg(leg, s.jyTWallSeconds);
        }

        void ClearSetFourJYCStates()
        {
            if (jyHeld != null) JyDropHeld(false);
            if (jyUnignore != null) IgnorePiece(jyUnignore, false);
            jyUnignore = null;
            jyThrown = null;
            jyLegs.Clear();
            jyKicked.Clear();
        }
    }
}
