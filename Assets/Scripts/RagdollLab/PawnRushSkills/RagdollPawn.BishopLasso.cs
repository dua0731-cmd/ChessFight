using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>Where the bishop's rope is (10-26): out of its hands, flying; on a piece's waist, held; coming back. R1250: swung before it
    /// flies; the piece on it slammed down, yanked in; the bishop's end being tied; hooked on the floor or a wall and held.</summary>
    public enum LassoPhase : byte { None = 0, Fly = 1, Hold = 2, Rewind = 3, Snap = 4, Swing = 5, Slam = 6, Yank = 7, Tie = 8, Anchor = 9 }

    /// <summary>
    /// The Pawn Rush bishop's rope (10-26, 승규 님: "소드파이트에서 비숍이 구원의 손 할 때 밧줄 그걸로 비숍 손에서 x 자로 상대 배에다가 걸고
    /// 실제로 내가 wasd나 마우스 휠로 밧줄 탄력을 늘렸다 줄였다 할 수 있게"; it was the guarded X trap, kept behind
    /// <see cref="PawnRushSkillParams.bishopRope"/>). While it holds an enemy the bishop walks with WASD as ever and the rope goes
    /// with it; the wheel sets its length (up: looser, down: tighter); stretched past its length it drags the enemy toward the
    /// bishop, and he can lean away and run against it.
    ///
    /// R1250 (the user 2026-12-30): a real rope now, not a shot and then a line. What the user asked for, and the keys:
    ///   "그냥 크게 팔을 천천히 휘두르면서 휘릭 하고 발사하는 느낌"  F aims (the camera comes in over the shoulder), the left button swings the
    ///                                     loop once round over the head, slowly, then it whips out; held down it goes on round
    ///   "적한테 발사할 수도 있고 땅이나 지형지물에 발사할 수도 있어"   at an enemy it goes round his waist; at the floor, a wall, a pillar it
    ///                                     hooks there and the bishop holds the other end (<see cref="LassoPhase.Anchor"/>)
    ///   "그 상태에서 밧줄을 획 낚아채거나 반대쪽 끈 묶기"          F tapped yanks the enemy off his feet to the bishop's own, or into the
    ///                                     pillar the rope is bent round; F held ties the bishop's end to a post, the floor or
    ///                                     another enemy (<see cref="SkillRope.Tie"/>)
    ///   "좌클릭이나 우클릭으로 밧줄을 원하는 방향으로 패대기"        the left button swings him over the head and slams him down on the left,
    ///                                     the right button on the right; whoever he is swung into goes down too
    ///   "저기 걸려 넘어질 수 있는 밧줄 장애물"                 a rope hooked on the course and tied off stays there and trips enemies
    /// The rope itself - its bends, the turns round his legs, who falls over it - is <see cref="SkillRope"/>.
    /// The host runs it; the others draw it from the bishop's rope phase, length, tip and piece in the skill packet and the
    /// packet's ropes.
    /// </summary>
    public partial class RagdollPawn
    {
        LassoPhase lassoPhase;
        /// <summary>The rope out of its hands and caught on something, while the bishop holds its end (the host's).</summary>
        SkillRope lassoRope;
        RagdollPawn lassoOn, lassoAim, lassoHoming;
        /// <summary>The bishop whose rope is round this piece's waist (the host's).</summary>
        RagdollPawn lassoBy;
        Vector3 lassoTip, lassoFrom, lassoDir = Vector3.forward, lassoRewindFrom, lassoDrag;
        float lassoOut, lassoT, lassoRest, lassoRestWant, lassoStretch, lassoWheel;
        // The body on the rope (10-26): how much it leans back hauling against a piece pulling away, how much it takes the
        // rope in hand over hand as a piece comes toward it, and the clock of the hands.
        float lassoPull, lassoReel, lassoHands;
        // R965: the rope's length when it caught (the limit is this, or its length let out further, and bishopRopeGive more),
        // when the bishop last flinched, and whether the piece on it is dragging the bishop along now (a fall, a big hit).
        float lassoCatch, lassoFlinchAt;
        // lassoTowed: the rope gives the piece no pull (it falls, or something threw it); lassoYanking: and the rope is taut,
        // pulling the bishop along.
        bool lassoTowed, lassoYanking;
        int lassoYanks;
        // R1250: how long it has been held in all (a slam does not stop the clock); the button held on through the swing; the keys while
        // it is held - a slam asked for (-1 left, 1 right), F down and for how long; what the bishop's end is being tied to.
        float lassoHeld, lassoKeyT;
        bool lassoSwingHeld, lassoGrabWas, lassoKeyDown, lassoTieAsk, lassoWound;
        int lassoSlamAsk;
        SkillRope.End lassoTieTo;
        // Where a rope thrown at nobody comes down (LassoGoal), and where the loop slides down a wall to.
        bool lassoGoalSet;
        Vector3 lassoGoal, lassoGoalUp, lassoSlideTo;
        Collider lassoGoalOn;

        /// <summary>R965: the piece on the rope drags this bishop along now (it fell, or something threw it).</summary>
        public bool BishopLassoTowed => lassoYanking;
        /// <summary>R966: how many times a piece on this bishop's rope has started dragging it (the probe counts them: one
        /// yank may last a single physics step).</summary>
        public int BishopLassoYanks => lassoYanks;

        /// <summary>How far (degrees) the whole body leans back hauling on the rope (the chest leans back further on top). R1250: out after it
        /// and then thrown back as it yanks, over forward as the one it swings comes down.</summary>
        public float LassoLeanBack
        {
            get
            {
                var s = PawnRushSkills;
                if (skillPiece != PieceKind.Bishop || s == null) return 0f;
                switch (lassoPhase)
                {
                    case LassoPhase.Hold:
                    case LassoPhase.Anchor: return 20f * lassoPull * (1f - lassoReel);
                    case LassoPhase.Yank: return lassoT < s.ropeYankPre ? -10f : 24f;
                    case LassoPhase.Slam:
                        float u = Mathf.Clamp01((lassoT - s.ropeSlamPre) / Mathf.Max(0.05f, s.ropeSlamSwing));
                        return slamDown ? -20f : lassoT < s.ropeSlamPre ? 14f : Mathf.Lerp(16f, -20f, u * u);
                    case LassoPhase.Swing:
                    case LassoPhase.Fly: return LassoSway(s, out _, out float back) ? back : 0f;
                    default: return 0f;
                }
            }
        }
        /// <summary>The body turned with the rope (degrees; +: to its right): with the loop as it goes round, whipped through as it flies.</summary>
        public float LassoTurn => skillPiece == PieceKind.Bishop && PawnRushSkills != null && LassoSway(PawnRushSkills, out float turn, out _) ? turn : 0f;
        /// <summary>The body leaning over against the weight going round (degrees; +: to its left).</summary>
        public float LassoRoll => skillPiece == PieceKind.Bishop && PawnRushSkills != null && lassoPhase == LassoPhase.Swing
            ? 11f * Mathf.Clamp01(lassoT / 0.2f) * Mathf.Cos(LassoRound(PawnRushSkills, lassoT) * Mathf.PI * 2f) : 0f;

        /// <summary>Its arms are short: the whole body goes round with the loop over its head (the user: "크게 팔을 천천히 휘두르면서").</summary>
        bool LassoSway(PawnRushSkillParams s, out float turn, out float back)
        {
            turn = back = 0f;
            if (lassoPhase == LassoPhase.Swing)
            {
                float a = LassoRound(s, lassoT) * Mathf.PI * 2f, grow = Mathf.Clamp01(lassoT / 0.2f);
                turn = 24f * grow * Mathf.Cos(a);
                back = 11f * grow * Mathf.Sin(a);
                return true;
            }
            if (lassoPhase != LassoPhase.Fly) return false;
            // The whip: from wound up to the right through to the left, bent after the throw, and back upright.
            float k = Mathf.Clamp01(lassoT / Mathf.Max(0.02f, s.ropeFlick)), rest = Mathf.Clamp01((lassoT - s.ropeFlick - 0.12f) / 0.25f);
            turn = Mathf.Lerp(24f, -30f, k) * (1f - rest);
            back = Mathf.Lerp(6f, -18f, k) * (1f - rest);
            return true;
        }

        /// <summary>Holding its rope it keeps facing the piece on it (or where it is hooked), walking any way (the run does not turn it);
        /// swinging the loop, the way it aims.</summary>
        public bool LassoFacesTarget => skillPiece == PieceKind.Bishop && lassoPhase != LassoPhase.None && lassoPhase != LassoPhase.Rewind && lassoPhase != LassoPhase.Snap;

        public LassoPhase BishopLassoPhase => lassoPhase;
        /// <summary>The piece its rope is round (held), or none.</summary>
        public RagdollPawn BishopLassoOn => lassoOn;
        /// <summary>The enemy it would throw at while it aims (null: none near the aim).</summary>
        public RagdollPawn BishopLassoAim => lassoAim;
        public Vector3 BishopLassoTip => lassoTip;
        /// <summary>How far the rope in the air now was thrown (m).</summary>
        public float BishopLassoThrown => lassoThrown;
        float lassoThrown = 7f;
        /// <summary>A client is told of a throw: how far it goes.</summary>
        public void HearLassoThrown(float metres)
        {
            if (metres > 0f) lassoThrown = metres;
        }

        /// <summary>The rope out of the bishop's hands now, whole (null: none): the host's own, a client's copy.</summary>
        public SkillRope BishopRope
        {
            get
            {
                if (lassoRope != null) return lassoRope;
                foreach (var r in SkillRope.Live) if (r != null && !r.Tied && r.Owner == this) return r;
                return null;
            }
        }
        /// <summary>F is held to tie the bishop's end: how full its ring is (0..1).</summary>
        public float RopeTieShare => lassoPhase == LassoPhase.Tie ? 1f
            : lassoKeyDown && PawnRushSkills != null ? Mathf.Clamp01(lassoKeyT / Mathf.Max(0.05f, PawnRushSkills.ropeKeyHold)) : 0f;

        /// <summary>R1250: the camera comes in over the shoulder while it aims and swings the rope, and goes back out as it flies.</summary>
        public bool RopeAiming => skillPiece == PieceKind.Bishop && PawnRushSkills != null && PawnRushSkills.bishopRope
            && (skillStage == SkillStage.Windup || lassoPhase == LassoPhase.Swing || (lassoPhase == LassoPhase.Fly && lassoT < 0.35f));

        // ---------------------------------------------------------------- what the rope asks of its pieces (SkillRope)

        /// <summary>The bishop still holds this rope.</summary>
        public bool HoldsRope(SkillRope r) => r != null && lassoRope == r && LassoOut;
        bool LassoOut => lassoPhase == LassoPhase.Hold || lassoPhase == LassoPhase.Slam || lassoPhase == LassoPhase.Yank || lassoPhase == LassoPhase.Tie || lassoPhase == LassoPhase.Anchor;
        /// <summary>A rope round this piece's waist stays there: it is not guarded, in the water, on a chain or in a strongman's hands.</summary>
        public bool RopeStaysOn => !SkillUntargetable && !Floating && !chainCarry && !kingCarry && LiftedBy4 == null;
        /// <summary>Off its feet with nothing solid within <paramref name="drop"/> under its waist.</summary>
        public bool RopeFalling(float drop) => !Grounded && !SolidRay(LassoBelly, Vector3.down, drop, out _);
        /// <summary>The one on this bishop's rope hangs or flies over a drop: F lets go of him.</summary>
        public bool RopeOverDrop => lassoOn != null && (lassoPhase == LassoPhase.Slam || lassoPhase == LassoPhase.Hold) && !SolidRay(lassoOn.LassoBelly, Vector3.down, 4.5f, out _);
        /// <summary>The rope in the bishop's hands is taut enough to trip over.</summary>
        public bool RopeTaut => lassoPhase == LassoPhase.Anchor || ((lassoPhase == LassoPhase.Hold || lassoPhase == LassoPhase.Tie) && lassoStretch > -0.25f);
        /// <summary>It can fall over a rope now.</summary>
        public bool RopeTrippable => State == PawnState.Active && !SkillUntargetable && !Floating && !Climbing && !NetworkPuppet && !flight && !Frozen4 && !JyGiantNow
            && rope == null && !chainCarry && !kingCarry && ccLeft <= 0f;

        /// <summary>This bishop's rope caught <paramref name="who"/>'s legs (or neck) as he went <paramref name="way"/>: he falls over it. True
        /// when he did.</summary>
        public bool RopeTrips(RagdollPawn who, Vector3 way, Vector3 at, float over)
        {
            var s = PawnRushSkills;
            if (s == null || who == null) return false;
            bool neck = over > 0.62f;
            SkillHit(who, neck ? Vector3.up * 0.8f - way * 0.6f : Vector3.up * 0.9f + way * 0.8f, true, "교차 밧줄: 걸려 넘어짐", false, s.ropeTripHold);
            if (!skillHitFloored) return false;
            // The part the rope holds stays, the rest goes on over it.
            for (int i = 0; i < Count; i++)
            {
                var id = (BodyId)i;
                bool legs = id == BodyId.FootL || id == BodyId.FootR || id == BodyId.ThighL || id == BodyId.ThighR;
                bool caught = neck ? !legs : legs;
                Vector3 v = who.bodies[i].linearVelocity;
                Vector3 flat = Flat(v);
                who.bodies[i].linearVelocity = v - flat + (caught ? flat * 0.15f - way * 0.6f : flat + way * 1.4f);
            }
            Fx(SkillFxKind.RopeTrip, who, at, way, neck ? 1 : 0);
            Log($"비숍 밧줄: {who.DisplayName} 줄에 {(neck ? "목이" : "발이")} 걸려 넘어짐");
            return true;
        }

        // ---------------------------------------------------------------- where it would go

        /// <summary>Where a rope thrown now at nobody comes down (R1227: "마우스에 따라서 조정" - where the middle of the screen meets the floor or a
        /// wall, within its range; further off or over nothing, straight ahead as far as it goes and down to the floor there).
        /// False: nothing to hook on.</summary>
        bool LassoGoal(PawnRushSkillParams s, Vector3 way, out Vector3 at, out Vector3 up, out Collider on)
        {
            Vector3 from = LassoHands, eye = bodies[0].position, aim = AimRay();
            // (From the camera's own pivot over the piece, not its head, which bobs as it runs. The floor is looked for here: a
            // client's pieces do not sense theirs, SenseGround is the host's.)
            if (SolidRay(eye, Vector3.down, standHeight + 0.6f, out var under)) eye.y = under.point.y + standHeight;
            eye.y += 0.6f;
            Vector3 to = from + way * s.bishopRopeRange;
            bool met = SolidRay(eye, aim, 40f, out var hit);
            if (met)
            {
                Vector3 off = hit.point - from;
                float ahead = Vector3.Dot(Flat(off), way);
                if (ahead > 0.6f && Flat(off).magnitude <= s.bishopRopeRange) to = hit.point + hit.normal * 0.12f; else met = false;
            }
            // Something solid on the way there first (a wall, a step) - unless it goes over it: the ground beyond the edge the bishop stands
            // on, or behind a low wall, seen over them (R1250).
            Vector3 line = to - from;
            if (SolidRay(from, line.normalized, line.magnitude, out var first) && !(met && LassoWay(from, to, out _, out _))) hit = first;
            else if (!met && !SolidRay(to + Vector3.up * 0.1f, Vector3.down, 3.5f, out hit))
            {
                at = to;
                up = Vector3.up;
                on = null;
                return false;
            }
            at = hit.point;
            up = hit.normal;
            on = hit.collider;
            return true;
        }

        /// <summary>Where a rope thrown now at nobody would end. False: nothing there to hook on. (A client's own bishop goes by this PC's
        /// camera at once: ViewAim's bishopYaw.)</summary>
        public bool BishopLassoEnd(out Vector3 floor, out Vector3 up)
        {
            floor = up = Vector3.up;
            return PawnRushSkills != null && LassoGoal(PawnRushSkills, FlatDir(NetworkPuppet ? bishopYaw : lassoDir), out floor, out up, out _);
        }
        public Vector3 BishopLassoDir => lassoDir;
        public float BishopLassoTime => lassoT;
        /// <summary>The rope's own length now (m): pulled in it is shorter, let out longer.</summary>
        public float BishopLassoRest => lassoRest;
        /// <summary>How far past its length the rope is stretched now (m, 0 or less: slack).</summary>
        public float BishopLassoStretch => lassoOn == null ? lassoStretch : (BishopRope != null ? BishopRope.Length : Vector3.Distance(LassoHands, lassoOn.LassoBelly)) - lassoRest;
        /// <summary>A bishop's rope is round this piece's waist (the host's).</summary>
        public RagdollPawn LassoedBy => lassoBy;
        /// <summary>The mouse wheel works the rope now, not the camera: from the aim until the rope is back (the camera
        /// zoomed whenever the rope was not held, and the view ended up inside the bishop's back).</summary>
        public bool WheelOnSkill => (skillPiece == PieceKind.Bishop && PawnRushSkills != null && PawnRushSkills.bishopRope && skillStage != SkillStage.None)
                                    || (chainPool && skillPiece == PieceKind.Rook && skillStage == SkillStage.Active);   // the rook's chain, reeling (KitTwo)
        /// <summary>The two mouse buttons slam the one on the rope to the left and to the right now (a controller's triggers go by their sides then).</summary>
        public bool SidesOnSkill => lassoOn != null && (lassoPhase == LassoPhase.Hold || lassoPhase == LassoPhase.Slam);

        /// <summary>Between the bishop's hands, where the rope leaves from.</summary>
        public Vector3 LassoHands => (bodies[(int)BodyId.HandL].position + bodies[(int)BodyId.HandR].position) * 0.5f;
        /// <summary>The middle of a piece's waist, where the rope goes round.</summary>
        public Vector3 LassoBelly => bodies[0].position + Vector3.up * 0.02f;

        /// <summary>The mouse wheel's notches since the last physics step (up: looser), its player's: this PC's own, or as its
        /// input brought them to the host. Turned while no skill takes the wheel, they were the camera's.</summary>
        public void AddSkillWheel(float notches)
        {
            if (WheelOnSkill) lassoWheel += notches;
        }

        /// <summary>R1250: the keys while the rope is out (PreSkills). The swing: the left button held keeps it going round, the right calls it
        /// off. An enemy on the rope: the left button slams him to the left, the right to the right (F: HoldLasso). Hooked on the
        /// course: the left button ties the near end here, the right takes the rope back. It runs only while the rope is slack.</summary>
        void LassoKeys()
        {
            bool right = input.grab && !skillGrabLatch && !lassoGrabWas;
            lassoGrabWas = input.grab;
            switch (lassoPhase)
            {
                case LassoPhase.Swing:
                    lassoSwingHeld = input.shoveHeld;
                    skillCancel |= right;
                    break;
                case LassoPhase.Hold:
                case LassoPhase.Slam:   // (kept for the next one)
                    if (input.shove) lassoSlamAsk = -1;
                    else if (right) lassoSlamAsk = 1;
                    break;
                case LassoPhase.Anchor:
                    lassoTieAsk |= input.shove;
                    skillCancel |= right;
                    break;
            }
            bool still = lassoPhase == LassoPhase.Slam || lassoPhase == LassoPhase.Yank || lassoPhase == LassoPhase.Tie;
            if (still)
            {
                input.move = Vector3.zero;
                input.jump = false;
            }
            if (!(lassoPhase == LassoPhase.Hold && lassoStretch < -0.1f)) input.sprint = false;
            input.shove = false;
            input.shoveHeld = false;
            input.grab = false;
        }

        void UpdateBishopLasso(PawnRushSkillParams s, bool press, bool confirm, bool cancel, float dt)
        {
            if (lassoPhase != LassoPhase.Hold) lassoWheel = 0f;
            switch (skillStage)
            {
                case SkillStage.None:
                    if (press && CanStartSkill())
                    {
                        skillStage = SkillStage.Windup;
                        stageTime = 0f;
                        skillGrabLatch = skillGrabRaw;
                        lassoDir = LassoAim(s);
                        SkillDetail = Loc.T("조준 (좌클릭으로 크게 휘둘러 던지기, 누르고 있으면 계속 돌림, 우클릭이나 F로 취소)");
                    }
                    break;
                case SkillStage.Windup:
                    stageTime += dt;
                    lassoDir = LassoAim(s);
                    if (Flat(skillMoveRaw).sqrMagnitude < 0.04f) facing = FlatDir(lassoDir);
                    if (cancel || press)
                    {
                        if (cancel) skillGrabLatch = true;
                        ClearSkills();
                        Log("비숍: 조준 취소");
                        break;
                    }
                    if (confirm)
                    {
                        SkillUses++;
                        skillStage = SkillStage.Active;
                        stageTime = 0f;
                        lassoPhase = LassoPhase.Swing;
                        lassoT = 0f;
                        lassoSwingHeld = true;
                        lassoGrabWas = skillGrabRaw;
                        SkillDetail = Loc.T("밧줄을 휘두름 (떼면 던지기, 우클릭으로 취소)");
                        Fx(SkillFxKind.RopeSwing, lassoAim, LassoHands, lassoDir, 0, s.ropeSwing);
                    }
                    break;
                case SkillStage.Active:
                    stageTime += dt;
                    if (Staggered || bindLeft > 0f)
                    {
                        // Hit while it throws or holds: the rope drops from its hands.
                        LetGoLasso(s, Staggered ? "비숍이 휘청" : "비숍이 묶임");
                        break;
                    }
                    StepLasso(s, press, cancel, dt);
                    break;
                default:
                    ClearSkills();
                    break;
            }
        }

        /// <summary>The way the rope would go: an enemy within bishopRopeAssist of the aim, in reach and in sight, is aimed at
        /// (its waist); otherwise level along the aim.</summary>
        Vector3 LassoAim(PawnRushSkillParams s)
        {
            Vector3 flat = AimFlat();
            Vector3 from = LassoHands;
            lassoAim = null;
            float best = float.MaxValue;
            foreach (var other in All)
            {
                if (other == null || other == this || !IsEnemyOf(other) || other.State != PawnState.Active || other.SkillUntargetable
                    || other.chainCarry || other.kingCarry || other.lassoBy != null) continue;
                // R819: where it is, or (online) where the bishop's player saw it, whichever is nearer the aim.
                Vector3 belly = other.LassoBelly;
                float angle = LassoAngle(s, flat, from, belly);
                if (SeenBy(other, out var seenHips, out _, out _))
                {
                    Vector3 seenBelly = seenHips + Vector3.up * 0.02f;
                    float seen = LassoAngle(s, flat, from, seenBelly);
                    if (seen < angle && LassoWay(from, seenBelly, out _, out _))
                    {
                        angle = seen;
                        belly = seenBelly;
                    }
                }
                if (angle >= best || !LassoWay(from, belly, out _, out _)) continue;
                lassoAim = other;
                best = angle;
            }
            if (lassoAim != null) return (lassoAim.LassoBelly - from).normalized;
            return flat;
        }

        /// <summary>R819: how far off the aim (degrees) a waist at <paramref name="belly"/> is for the rope; out of its reach or too far to the
        /// side, more than any angle. R1250 (the user 2026-12-30: "3차원이고 그 캐릭터들의 높이가 각각 서로 다를 수가 있어 … 같은 높이 선상일 때만 스킬을
        /// 적중하고"): at any height within its reach. Whoever is more than 2 m up or down must be in the picture (ropeLook, from where the
        /// camera stands), and of two one above the other the one nearer the middle of the picture is meant.</summary>
        float LassoAngle(PawnRushSkillParams s, Vector3 flat, Vector3 from, Vector3 belly)
        {
            Vector3 to = belly - from;
            float across = Flat(to).magnitude;
            if (across < 0.4f || to.magnitude > s.bishopRopeRange + s.bishopRopeCatch) return float.MaxValue;
            float side = Vector3.Angle(flat, Flat(to));
            if (side > s.bishopRopeAssist) return float.MaxValue;
            Vector3 look = AimRay(), eye = bodies[0].position + Vector3.up * 0.6f - look * 3.5f, seen = belly - eye;
            float up = Mathf.Abs(Mathf.Atan2(seen.y, Flat(seen).magnitude) - Mathf.Atan2(look.y, Flat(look).magnitude)) * Mathf.Rad2Deg;
            return Mathf.Abs(to.y) > 2f && up > s.ropeLook ? float.MaxValue : side + up * 0.25f;
        }

        /// <summary>R1250: how a rope thrown from <paramref name="from"/> gets to a waist at <paramref name="to"/>: straight, or - an edge in the
        /// way, his ledge's or the bishop's own - over it by way of <paramref name="over"/>. False: there is no way.</summary>
        bool LassoWay(Vector3 from, Vector3 to, out bool lob, out Vector3 over)
        {
            lob = false;
            over = to;
            if (LassoClear(from, to)) return true;
            lob = true;
            float top = Mathf.Max(from.y, to.y);
            // Low and near the edge first, then higher and further along.
            for (int high = 0; high < 3; high++)
                for (int along = 0; along < 4; along++)
                {
                    over = Vector3.Lerp(from, to, 0.35f + 0.17f * along);
                    over.y = top + 0.5f + 0.6f * high;
                    if (LassoClear(from, over) && LassoClear(over, to)) return true;
                }
            return false;
        }

        /// <summary>Room for the loop along a line (as LassoSweep meets things), to a hand's breadth before its end.</summary>
        bool LassoClear(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.05f) return true;
            d /= length;
            int n = Physics.SphereCastNonAlloc(from, 0.17f, d, hits, Mathf.Max(0.01f, length - 0.2f), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || ownSet.Contains(h.collider) || ColliderOwner.ContainsKey(h.collider) || PassesThrough(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (h.distance <= 0f) { if (SolidRay(from, d, length, out _)) return false; continue; }   // (the wall beside it)
                if (h.distance < 0.5f && Vector3.Dot(h.normal, d) > -0.05f) continue;
                return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- swung, and out

        /// <summary>How far round the loop has gone over the head (turns), <paramref name="t"/> seconds into the swing: once, slowly at first,
        /// and on at an even pace while the button is held.</summary>
        public static float LassoRound(PawnRushSkillParams s, float t)
        {
            float x = t / Mathf.Max(0.05f, s.ropeSwing);
            return x < 1f ? 0.5f * x + 0.5f * x * x : 1f + (t - s.ropeSwing) / Mathf.Max(0.1f, s.ropeSwingAgain);
        }

        void StepSwing(PawnRushSkillParams s, bool cancel, float dt)
        {
            lassoDir = LassoAim(s);
            facing = FlatDir(Vector3.RotateTowards(FlatDir(facing), FlatDir(lassoDir), 14f * dt, 0f));
            lassoTip = LassoHands;
            if (cancel)
            {
                skillGrabLatch = true;
                lassoPhase = LassoPhase.None;   // (nothing was thrown: no cooldown)
                ClearSkills();
                Log("비숍: 휘두르다 그만둠");
                return;
            }
            if (lassoT < s.ropeSwing || lassoSwingHeld) return;
            ThrowLasso(s);
        }

        void ThrowLasso(PawnRushSkillParams s)
        {
            lassoPhase = LassoPhase.Fly;
            lassoT = lassoOut = 0f;
            lassoFrom = LassoHands;
            lassoTip = lassoFrom;
            lassoOn = null;
            lassoHoming = lassoAim;
            lassoGoalSet = lassoLob = lassoOver = false;
            if (lassoHoming != null)
            {
                lassoThrown = s.bishopRopeRange + s.bishopRopeCatch;   // (at an enemy its whole range, as ever)
                if (LobLasso(lassoHoming.LassoBelly)) lassoThrown += 1.2f;
            }
            else
            {
                // At nobody: down to the very place aimed at. (Flown to a hand's breadth over a floor, not to grind along it before.)
                lassoGoalSet = LassoGoal(s, FlatDir(lassoDir), out lassoGoal, out lassoGoalUp, out lassoGoalOn);
                Vector3 to = lassoGoal + (lassoGoalUp.y > 0.6f ? Vector3.up * 0.2f : Vector3.zero) - lassoFrom;
                lassoThrown = Mathf.Max(0.3f, to.magnitude);
                lassoDir = to.normalized;
                if (lassoGoalSet && (lassoGoalUp.y > 0.6f || SolidRay(lassoFrom, lassoDir, lassoThrown - 0.1f, out _))) LobLasso(LassoGoalOff);
            }
            facing = FlatDir(lassoDir);
            SkillDetail = Loc.T("밧줄이 날아감");
            Fx(SkillFxKind.BishopRopeThrow, lassoHoming, lassoFrom, lassoDir, 0, lassoThrown);
            Log($"비숍: 밧줄 던짐{(lassoHoming != null ? $" → {lassoHoming.DisplayName}" : lassoGoalSet ? $" → 지형 {lassoThrown:0.0} m" : "")}");
        }

        void StepLasso(PawnRushSkillParams s, bool press, bool cancel, float dt)
        {
            lassoT += dt;
            switch (lassoPhase)
            {
                case LassoPhase.Swing:
                    StepSwing(s, cancel, dt);
                    break;
                case LassoPhase.Fly:
                    FlyLasso(s, dt);
                    break;
                case LassoPhase.Hold:
                    HoldLasso(s, press, dt);
                    break;
                case LassoPhase.Slam:
                    StepSlam(s, press, dt);
                    break;
                case LassoPhase.Yank:
                    StepYank(s, dt);
                    break;
                case LassoPhase.Tie:
                    StepTie(s, dt);
                    break;
                case LassoPhase.Anchor:
                    StepAnchor(s, press, cancel, dt);
                    break;
                case LassoPhase.Rewind:
                case LassoPhase.Snap:
                {
                    float t = Mathf.Clamp01(lassoT / 0.28f);
                    lassoTip = Vector3.Lerp(lassoRewindFrom, LassoHands, t * t);
                    if (t >= 1f) FinishLasso(s);
                    break;
                }
            }
        }

        void FlyLasso(PawnRushSkillParams s, float dt)
        {
            // The flick first: the loop whips round to the front.
            if (lassoT < s.ropeFlick)
            {
                lassoTip = lassoFrom = LassoHands;
                return;
            }
            // Thrown at a piece, it curves after it a little (a thrown rope is aimed, not a bullet).
            var homing = lassoHoming;
            bool after = homing != null && homing.State == PawnState.Active && !homing.SkillUntargetable;
            if (after || (lassoLob && homing == null))
            {
                // (R1250: lobbed over an edge, up over it first and then down on him, or on the ground aimed at.)
                if (lassoOver && (Vector3.Distance(lassoTip, lassoVia) < 0.4f || Vector3.Dot(lassoVia - lassoTip, lassoVia - lassoFrom) <= 0f)) lassoOver = false;
                Vector3 to = (lassoOver ? lassoVia : after ? homing.LassoBelly : LassoGoalOff) - lassoTip;
                if (to.sqrMagnitude > 1e-4f) lassoDir = Vector3.Slerp(lassoDir, to.normalized, Mathf.Clamp01((lassoLob ? 30f : 12f) * dt)).normalized;
            }
            float step = s.bishopRopeSpeed * dt;
            float left = lassoThrown - lassoOut;
            bool last = step >= left;
            if (last) step = Mathf.Max(0f, left);
            bool met = LassoSweep(lassoTip, lassoDir, step, out var at, out var normal, out var on, out var other);
            // R819: the enemy it was thrown at is caught when the tip passes within bishopRopeCatch of its body (hips
            // to head: a jump lifts the waist off the rope's line), unless something the sweep met comes first.
            if ((!met || other == null) && homing != null && homing.State == PawnState.Active && !homing.SkillUntargetable
                && !homing.NetworkPuppet && !homing.chainCarry && !homing.kingCarry && homing.lassoBy == null && IsEnemyOf(homing)
                && homing.RopeCatchable4)   // R1034 (skill priority §4-3): not frozen, not lifted, no other rope on it
            {
                float before = met ? Vector3.Distance(lassoTip, at) : step;
                if (SegmentToBody(lassoTip, lassoTip + lassoDir * step, homing, out var near) <= s.bishopRopeCatch
                    && Vector3.Distance(lassoTip, near) <= before + 0.01f && ClearSight(lassoTip, homing.LassoBelly))
                {
                    lassoTip = near;
                    HookLasso(s, homing);
                    return;
                }
            }
            if (met)
            {
                lassoTip = at;
                if (other != null && IsEnemyOf(other) && other.lassoBy == null && other.RopeCatchable4) HookLasso(s, other);   // (R1034 §4-3)
                else if (other == null && on != null) AnchorLasso(s, at, normal, on);
                else LassoRewind("걸 수 없는 기물에 닿음");
                return;
            }
            lassoTip += lassoDir * step;
            lassoOut += step;
            if (!last) return;
            // At the end of its way: down where it was aimed, or (an enemy missed) on the floor under it.
            if (lassoGoalSet) AnchorLasso(s, lassoGoal, lassoGoalUp, lassoGoalOn);
            else if (SolidRay(lassoTip + Vector3.up * 0.1f, Vector3.down, 3.5f, out var floor)) AnchorLasso(s, floor.point, floor.normal, floor.collider);
            else LassoRewind("걸 곳이 없음");
        }

        // R1250: this throw goes over an edge, by way of there; it has not passed there yet.
        bool lassoLob, lassoOver;
        Vector3 lassoVia;
        /// <summary>Just off the place on the course it is thrown at.</summary>
        Vector3 LassoGoalOff => lassoGoal + lassoGoalUp * 0.2f;

        /// <summary>The throw just begun goes to <paramref name="end"/> over an edge in between, if there is one.</summary>
        bool LobLasso(Vector3 end)
        {
            if (!LassoWay(lassoFrom, end, out lassoLob, out lassoVia) || !lassoLob) return lassoLob = false;
            lassoOver = true;
            lassoThrown = Vector3.Distance(lassoFrom, lassoVia) + Vector3.Distance(lassoVia, end);
            lassoDir = (lassoVia - lassoFrom).normalized;
            return true;
        }

        /// <summary>One step of the rope's flight: the first piece or solid thing in its way.</summary>
        bool LassoSweep(Vector3 from, Vector3 dir, float distance, out Vector3 at, out Vector3 normal, out Collider on, out RagdollPawn piece)
        {
            at = from;
            normal = -dir;
            on = null;
            piece = null;
            if (distance <= 1e-4f) return false;
            int n = Physics.SphereCastNonAlloc(from, 0.16f, dir, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || ownSet.Contains(h.collider) || h.distance >= best) continue;
                if (ColliderOwner.TryGetValue(h.collider, out var other))
                {
                    if (other == null || other == this) continue;
                    best = h.distance;
                    found = true;
                    bool takes = !other.SkillUntargetable && !other.NetworkPuppet && other.State == PawnState.Active && !other.chainCarry && !other.kingCarry;
                    piece = takes ? other : null;
                    on = null;
                    at = h.distance > 0f ? h.point : other.LassoBelly;
                    continue;
                }
                if (PassesThrough(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                // The floor it leaves from, grazed as it is thrown down off a ledge: not a wall.
                if (lassoOut + h.distance < 0.8f && (h.normal.y > 0.6f || h.point.y < FeetPoint.y + 0.1f)) continue;
                best = h.distance;
                found = true;
                piece = null;
                on = h.collider;
                normal = h.normal;
                at = h.distance > 0f ? h.point : from;
            }
            return found;
        }

        // ---------------------------------------------------------------- hooked on the course

        /// <summary>The loop caught on the floor, a wall, a pillar (the user: "땅이나 지형지물에 발사할 수도 있어"): the bishop holds the other end,
        /// and the rope between trips whoever runs into it already. On the floor a peg holds it at shin height; on a wall the
        /// loop slides down to shin height over the floor there, if there is one (a rope over their heads trips nobody).</summary>
        void AnchorLasso(PawnRushSkillParams s, Vector3 at, Vector3 normal, Collider on)
        {
            bool floor = normal.y > 0.6f;
            Vector3 tie = floor ? at + Vector3.up * s.bishopHeight : at + normal * 0.05f;
            lassoSlideTo = tie;
            if (!floor && SolidRay(tie, Vector3.down, 3f, out var under) && under.normal.y > 0.6f)
                lassoSlideTo = new Vector3(tie.x, Mathf.Min(tie.y, under.point.y + s.bishopHeight), tie.z);
            lassoPhase = LassoPhase.Anchor;
            lassoT = lassoHeld = 0f;
            lassoOn = lassoHoming = null;
            lassoTip = tie;
            lassoTieAsk = lassoKeyDown = false;
            lassoRope = SkillRope.Hold(this, SkillRope.On(tie, normal, on, floor), Vector3.Distance(LassoHands, tie));
            lassoRest = lassoRestWant = lassoRope.Rest;
            lassoStretch = 0f;
            SkillDetail = Loc.T("지형에 걸림! 좌클릭이나 F로 내 쪽 끝도 여기 묶고, 우클릭으로 거두기");
            Fx(SkillFxKind.RopeAnchor, null, at, normal, floor ? 0 : 1);
            Log($"비숍 밧줄 → {(floor ? "땅" : "벽 · 기둥")}에 걸림 ({lassoRest:0.0} m)");
        }

        void StepAnchor(PawnRushSkillParams s, bool press, bool cancel, float dt)
        {
            lassoHeld += dt;
            var r = lassoRope;
            if (r == null || r.B.kind != RopeEndKind.Point || HoldBreaks4)
            {
                LetGoLasso(s, "줄을 놓침");
                return;
            }
            if (r.B.on == null && lassoTip != lassoSlideTo) r.MoveFar(lassoTip = Vector3.MoveTowards(lassoTip, lassoSlideTo, 4f * dt));
            lassoTip = r.PointB;
            Vector3 toward = Flat(r.NextFrom(this) - LassoHands);
            if (toward.sqrMagnitude > 1e-4f) facing = toward.normalized;
            // It pays out and is taken in as the bishop walks: taut always, no longer than ropeLong (UpdateLassoDrag holds the bishop there).
            lassoRest = r.Rest = Mathf.Min(r.Length, s.ropeLong);
            lassoStretch = 0f;
            lassoPull = Mathf.MoveTowards(lassoPull, 0.35f, 4f * dt);
            lassoReel = Mathf.MoveTowards(lassoReel, 0f, 5f * dt);
            if (cancel)
            {
                LetGoLasso(s, "우클릭");
                return;
            }
            if (press || lassoTieAsk || lassoHeld >= s.ropeAnchorHold) StartTie(s);
        }

        // ---------------------------------------------------------------- an enemy on it

        void HookLasso(PawnRushSkillParams s, RagdollPawn target)
        {
            lassoPhase = LassoPhase.Hold;
            lassoT = lassoHeld = 0f;
            lassoOn = target;
            lassoHoming = null;
            target.lassoBy = this;
            target.LetGo(0.3f);
            // It starts as long as the way to the piece is: no jolt as it closes, the bishop takes it in from there.
            // It closes a little shorter than the way to the piece (bishopRopeTighten), within its range: taut from the start,
            // taken in from further away no faster than the piece gives (bishopRopeHaul).
            // (R1250: along the rope, which may lie over the edge of a ledge between the two.)
            lassoRope = SkillRope.Hold(this, SkillRope.On(target), 0f);
            float dist = lassoRope.Length;
            lassoStood = target.Grounded ? target.LassoBelly.y
                : SolidRay(target.LassoBelly, Vector3.down, 2.5f, out var under) ? under.point.y + target.standHeight : LassoHands.y;
            lassoCatch = dist;
            lassoTowed = lassoYanking = false;
            lassoFlinchAt = 0f;
            lassoRestWant = Mathf.Clamp(dist - s.bishopRopeTighten, s.bishopRopeMin, s.bishopRopeMax);
            lassoRest = Mathf.Max(lassoRestWant, dist - s.bishopRopeHaul);
            lassoStretch = 0f;
            lassoWheel = 0f;
            lassoTip = target.LassoBelly;
            lassoSlamAsk = slams = 0;
            lassoKeyDown = lassoWound = false;
            lassoRope.Rest = lassoRest;
            SkillDetail = Loc.T("밧줄 걸림! 좌클릭은 왼쪽, 우클릭은 오른쪽으로 패대기, F로 낚아채기, F를 길게 눌러 내 쪽 끝 묶기, 휠로 길이 조절");
            Fx(SkillFxKind.BishopRopeHook, target, target.LassoBelly, Flat(target.bodies[0].position - bodies[0].position), 0, lassoRest);
            Log($"비숍 밧줄 → {target.DisplayName}: 허리에 걸림 (길이 {lassoRest:0.0} m, {s.bishopRopeHold:0.#}초)");
        }

        /// <summary>The bishop holds the rope (the host's step): its length from the wheel, then what its player asks for, whether it
        /// drags the bishop, or runs out of time. The bishop walks meanwhile; the rope's pull is in <see cref="UpdateLassoDrag"/>.</summary>
        void HoldLasso(PawnRushSkillParams s, bool press, float dt)
        {
            var on = lassoOn;
            var r = lassoRope;
            lassoHeld += dt;
            if (r == null || on == null || on.lassoBy != this || !on.RopeStaysOn)
            {
                LetGoLasso(s, "상대를 놓침");
                return;
            }
            if (HoldBreaks4)
            {
                // R1034 (skill priority §4-6): the bishop flat or bound cannot keep its hold - the rope goes.
                LetGoLasso(s, "납작이·묶임이라 놓침");
                return;
            }
            Vector3 hands = LassoHands, belly = on.LassoBelly;
            if (on.Grounded) lassoStood = belly.y;
            // The wheel: up lets it out (looser), down takes it in (tighter), a notch at a time, within its range; the length
            // follows at bishopRopeReel m/s (hand over hand, not in a jump).
            lassoRestWant = Mathf.Clamp(lassoRestWant + lassoWheel * s.bishopRopeWheel, s.bishopRopeMin, s.bishopRopeMax);
            lassoWheel = 0f;
            lassoRest = Mathf.MoveTowards(lassoRest, lassoRestWant, s.bishopRopeReel * dt);
            float dist = r.Length;   // (R1250: along the rope, round what it is bent round)
            // It cannot be taken in further than the piece gives: no shorter than bishopRopeHaul under the way to it.
            lassoRest = Mathf.Max(lassoRest, dist - s.bishopRopeHaul);
            r.Rest = lassoRest;
            lassoTip = belly;
            lassoStretch = dist - lassoRest;
            // It faces the way the rope goes; its body answers the rope (LassoPose): leaning back against a piece pulling away (the
            // rope taut), hand over hand as one comes toward it (or as the wheel takes the rope in).
            Vector3 mine = r.NextFrom(this) - hands, his = r.NextFrom(on) - belly;
            Vector3 along = mine.sqrMagnitude > 1e-6f ? mine.normalized : facing, hisWay = his.sqrMagnitude > 1e-6f ? his.normalized : -along;
            Vector3 toward = Flat(mine);
            if (toward.sqrMagnitude > 1e-4f) facing = toward.normalized;
            // How fast the rope gets longer: both ends' speeds away along it.
            float apart = -Vector3.Dot(on.bodies[0].linearVelocity, hisWay) - Vector3.Dot(bodies[0].linearVelocity, along);
            float coming = -apart;
            float pullWant = Mathf.Clamp01((lassoStretch + 0.05f) / 0.45f) * (coming > 0.8f ? 0.3f : 1f);
            float reelWant = Mathf.Max(Mathf.Clamp01((coming - 0.5f) / 1.2f), lassoRest < lassoRestWant - 0.01f || lassoRestWant < lassoRest - 0.01f ? 0.8f : 0f);
            lassoPull = Mathf.MoveTowards(lassoPull, pullWant, 4f * dt);
            lassoReel = Mathf.MoveTowards(lassoReel, reelWant, 5f * dt);
            lassoHands += dt * Mathf.Lerp(3f, 11f, lassoReel);
            // R965: past its limit the rope does not snap. A run or a dive is held there (LassoPullOn) and the bishop only
            // flinches; a piece falling off below the bishop's hands, or thrown away faster than any run or dive (a pendulum's
            // hit), drags the bishop along with it - off its feet when it pulls hard - until the bishop lets go (F) or the
            // time runs out. Far past the limit (a respawn that was not seen as one) it is cut.
            float limit = LassoLimit(s), over = dist - limit;
            if (over > s.bishopRopeCut)
            {
                SnapLasso(s);
                return;
            }
            // Falling: off its feet below the bishop's hands - the rope gives it no pull at all (it pulled harder than gravity
            // and held the piece hanging over the drop: the bug), so it falls until the rope is taut and then pulls the bishop.
            bool falling = LassoFalling(on, s);
            bool thrown = LassoThrown(on, s, apart);
            bool towed = falling || thrown;
            bool yanking = towed && over > 0f;
            if (yanking && !lassoYanking)
            {
                lassoYanks++;
                Fx(SkillFxKind.BishopRopeHook, on, belly, Flat(belly - hands), 1, dist);
                Log($"비숍 밧줄: {on.DisplayName}에게 끌려감 ({(falling ? "떨어짐" : $"날아감 {apart:0.0} m/s")})");
            }
            lassoTowed = towed;
            lassoYanking = yanking;
            if (yanking) TowLasso(s, along, apart, over);
            else if (over > 0f && apart > 1f && Time.time >= lassoFlinchAt && !NetworkPuppet)
            {
                // A run or a dive tugging at the limit: the bishop only twitches its way (the piece is held).
                lassoFlinchAt = Time.time + s.bishopRopeFlinchEvery;
                AddVelocity(Flat(along).normalized * s.bishopRopeFlinch);
            }
            // R1250, 칭칭 감기: wound round his legs often enough, he is tied up and falls.
            if (!lassoWound && Mathf.Abs(r.Turns) >= s.ropeWindTurns && !towed)
            {
                lassoWound = true;
                SkillHit(on, Vector3.up * 1.2f, true, "교차 밧줄: 칭칭 감김", false, 1f);
                on.GiveCc(Cc4.BoundHop, s.ropeWindBound, this);
                Fx(SkillFxKind.RopeWound, on, belly, Flat(belly - hands), 0, s.ropeWindBound);
                Log($"비숍 밧줄: {on.DisplayName} 다리에 {Mathf.Abs(r.Turns):0.0}바퀴 감겨 쓰러짐");
            }
            SkillDetail = yanking ? Loc.T("끌려감! F로 밧줄 놓기")
                : Loc.T("밧줄 걸림! 좌클릭은 왼쪽, 우클릭은 오른쪽으로 패대기, F로 낚아채기, F를 길게 눌러 내 쪽 끝 묶기, 휠로 길이 조절");
            if (towed && (yanking || thrown || !SolidRay(belly, Vector3.down, Mathf.Max(0f, belly.y - FeetPoint.y) + 1.5f, out _)))
            {
                // Dragged along, or the piece flung away or on its way down a hole: F lets go at once, nothing else can be done with
                // it. (R1250: one the rope drew off a ledge above the bishop can be yanked and slammed on his way down.)
                lassoSlamAsk = 0;
                lassoKeyDown = false;
                if (press) LetGoLasso(s, "F");
                return;
            }
            if (press && !lassoKeyDown)
            {
                lassoKeyDown = true;
                lassoKeyT = 0f;
            }
            else if (lassoKeyDown)
            {
                lassoKeyT += dt;
                if (lassoKeyT >= s.ropeKeyHold) { StartTie(s); return; }
                if (!input.skillHeld) { StartYank(s); return; }
            }
            if (lassoSlamAsk != 0 && !lassoKeyDown)
            {
                int side = lassoSlamAsk;
                lassoSlamAsk = 0;
                StartSlam(s, side);
                return;
            }
            if (lassoHeld >= s.bishopRopeHold && !lassoKeyDown) LetGoLasso(s, "시간 끝");
        }

        /// <summary>R966: the piece on the rope is falling - off its feet and below where it last stood, or over a drop (nothing
        /// solid within bishopRopeDrop under its waist): the rope gives it no pull and, taut, drags the bishop. (A dive over
        /// the floor is not falling: it is held at the rope's limit. R1250: "below the bishop's hands" took every jump of one who
        /// stands lower than the bishop for a fall, and the bishop was dragged off his ledge by it; and one above the bishop is not:
        /// the rope leads down from him and cannot hold him up.)</summary>
        bool LassoFalling(RagdollPawn target, PawnRushSkillParams s) =>
            !target.Grounded && !LassoAbove(target) && (target.LassoBelly.y < lassoStood - 0.8f || target.RopeFalling(s.bishopRopeDrop));

        /// <summary>R1250: the one on the rope is above the bishop, on a ledge or on his way down from it.</summary>
        bool LassoAbove(RagdollPawn target) => target.LassoBelly.y > LassoHands.y + 0.4f;

        /// <summary>How high the waist of the one on the rope was when he last stood.</summary>
        float lassoStood;

        /// <summary>R965: how long the rope may get before it pulls the bishop (m): its length when it caught, or as long as the
        /// wheel let it out, and bishopRopeGive more. (Not lassoRest: that follows a piece moving away, bishopRopeHaul behind it,
        /// so a limit on it grew with the piece and never came - the probe's third run.)</summary>
        float LassoLimit(PawnRushSkillParams s) => Mathf.Max(lassoCatch, lassoRestWant) + s.bishopRopeGive;

        /// <summary>How fast the rope drags <paramref name="target"/> this step (m/s): toward the next point of the rope - the bishop's hands,
        /// or the corner it is bent round (R1250) - as far as it is stretched past its length. R965: at its limit, at least as
        /// fast as the piece goes away and the gap closed (a run or a dive goes no further); none while the piece drags the
        /// bishop (a fall is not held up - the bishop goes).</summary>
        Vector3 LassoPullOn(RagdollPawn target, PawnRushSkillParams s)
        {
            var r = lassoRope;
            if (lassoTowed || r == null || lassoPhase == LassoPhase.Slam || lassoPhase == LassoPhase.Yank) return Vector3.zero;
            Vector3 to = r.NextFrom(target) - target.LassoBelly;
            float d = to.magnitude, length = r.Length, stretch = length - lassoRest;
            if (stretch <= 0f || d <= 1e-3f) return Vector3.zero;
            Vector3 mine = r.NextFrom(this) - LassoHands;
            float away = -Vector3.Dot(target.bodies[0].linearVelocity, to / d) - Vector3.Dot(bodies[0].linearVelocity, mine.normalized);
            // Thrown (a pendulum's hit): no pull at all - the rope would take the speed out of it before it is taut and the
            // bishop would never go (the probe's first run). HoldLasso pulls the bishop along once it is taut.
            if (LassoThrown(target, s, away)) return Vector3.zero;
            float over = length - LassoLimit(s);
            // (R1250: leaning out over the lip of a ledge above the bishop he is drawn on, off it: with no tug he hung there.)
            if (!target.Grounded && !(LassoAbove(target) && Mathf.Abs(target.bodies[0].linearVelocity.y) < 0.6f))
            {
                // Off its feet (a jump, a dive, a knock, a fall): no tug at all until the rope is at its limit, and then only
                // across, to stop it going further - never up. A tug in the air, stronger than gravity, held a piece hanging
                // over a drop (the bug), and took a thrown piece's speed before the rope was taut (the probe's first runs).
                if (over <= 0f || LassoFalling(target, s)) return Vector3.zero;
                Vector3 across = Flat(to);
                if (across.sqrMagnitude < 1e-4f) return Vector3.zero;
                return across.normalized * (Mathf.Max(0f, away) + over * 6f);
            }
            // R1250: one who stands goes along his floor; a rope that comes from above or below draws him as fast as a level one.
            float level = Flat(to).magnitude / d, speed = Mathf.Min(s.bishopRopeStiffness * stretch, s.bishopRopePull);
            if (over > 0f) speed = Mathf.Max(speed, Mathf.Max(0f, away) / Mathf.Max(0.35f, level) + over * 6f);
            return level > 0.2f ? Flat(to).normalized * speed : to / d * speed;
        }

        /// <summary>R965: the piece goes away faster than any run or dive - a pendulum's hit, a launch - off its feet and not
        /// diving (bishopRopeTowSpeed, half of it for a piece knocked down): the rope does not hold it, it drags the bishop.</summary>
        static bool LassoThrown(RagdollPawn target, PawnRushSkillParams s, float away) =>
            !target.Grounded && !target.Diving
            && (away > s.bishopRopeTowSpeed || (target.State == PawnState.Ragdoll && away > s.bishopRopeTowSpeed * 0.5f));

        /// <summary>R965: the rope at its limit holds the piece (not the bishop): firmer than the rope's own pull.</summary>
        bool LassoAtLimit(RagdollPawn target, PawnRushSkillParams s) =>
            !lassoTowed && lassoRope != null && lassoRope.Length > LassoLimit(s);

        /// <summary>R965: the piece drags the bishop - along the rope as fast as the piece goes away and the gap closed, off its
        /// feet when that is more than bishopRopeTowLift (it flies after the piece; standing, it is pulled across the floor).</summary>
        void TowLasso(PawnRushSkillParams s, Vector3 along, float apart, float over)
        {
            if (NetworkPuppet) return;
            // As fast along the rope as the piece goes away, and the gap closed at 3 m/s at most (uncapped, a 7 m fall flung the
            // bishop 12.6 m past where the piece landed - the probe's fourth run).
            float need = Mathf.Max(0f, apart) + Mathf.Min(over, 0.6f) * 5f;
            if (need <= 0.01f) return;
            if (State == PawnState.Active && Grounded && need > s.bishopRopeTowLift)
                Launch(bodies[0].linearVelocity + along * need + Vector3.up * Mathf.Min(2f, need * 0.15f));
            else AddVelocity(along * Mathf.Min(need, 40f * Time.fixedDeltaTime + Mathf.Max(0f, apart)));
        }

        // ---------------------------------------------------------------- 패대기: swung over the head and down

        int slamSide, slams;
        bool slamDown, slamOver, slamKey;
        float slamLen0, slamHigh, slamLen1;
        Vector3 slamFrom, slamMid, slamTo, slamWas, slamSpeed;
        readonly System.Collections.Generic.HashSet<RagdollPawn> slamHit = new System.Collections.Generic.HashSet<RagdollPawn>();

        /// <summary>Which way the slam under way goes (-1 left, 1 right).</summary>
        public int RopeSlamSide => slamSide;
        /// <summary>What the rope swings round: over the bishop's shoulders.</summary>
        Vector3 SlamPivot => bodies[0].position + Vector3.up * 0.35f;

        /// <summary>The user 2026-12-30: "좌클릭이나 우클릭으로 밧줄을 원하는 방향으로 패대기 치는 것도 가능했으면 좋겠어": the enemy on the rope is
        /// swung up over the bishop's head and down on the floor on the left (-1) or the right (1) of the view.</summary>
        void StartSlam(PawnRushSkillParams s, int side)
        {
            var on = lassoOn;
            if (on.JyGiantNow || on.Frozen4 || on.LiftedBy4 != null)
            {
                Fx(SkillFxKind.SkillFail, null, FeetPoint, AimFlat(), (int)piece);
                return;
            }
            lassoPhase = LassoPhase.Slam;
            lassoT = 0f;
            slamSide = side;
            slams++;
            slamDown = slamKey = false;
            slamHit.Clear();
            Vector3 pivot = SlamPivot, ahead = AimFlat(), right = Vector3.Cross(Vector3.up, ahead);
            Vector3 off = on.bodies[0].position - pivot;
            slamLen0 = Mathf.Clamp(off.magnitude, 0.5f, 5f);
            slamFrom = off.normalized;
            // Down a little ahead of straight across, where the camera sees it, on the floor there (none: out over the drop).
            // R1250: with the bishop at an edge, on his own floor if it goes on at that side at all; else down on whatever is below.
            Vector3 way = default, spot = default;
            RaycastHit floor = default;
            for (int i = 0; i < 4; i++)
            {
                way = (right * side + ahead * (i == 1 ? 0f : i == 2 ? -0.45f : 0.35f)).normalized;
                spot = pivot + way * Mathf.Clamp(slamLen0, s.ropeSlamNear, s.ropeSlamFar);
                slamOver = !SolidRay(spot + Vector3.up * 0.5f, Vector3.down, 5.5f, out floor);
                if (!slamOver && Mathf.Abs(floor.point.y - FeetPoint.y) < 0.7f) break;
            }
            spot = slamOver ? spot + Vector3.down * 0.4f : floor.point + Vector3.up * 0.14f;
            slamTo = (spot - pivot).normalized;
            slamLen1 = Vector3.Distance(spot, pivot);
            // As high as the rope is long, or as the ceiling lets it.
            slamMid = (Vector3.up * 1.5f + (Flat(slamFrom).normalized + way) * 0.3f).normalized;
            slamHigh = Mathf.Clamp(slamLen0, 1.4f, 2.6f);
            if (SolidRay(pivot, slamMid, slamHigh + 0.4f, out var roof)) slamHigh = Mathf.Max(0.5f, roof.distance - 0.4f);
            slamWas = on.bodies[0].position;
            slamSpeed = Vector3.zero;
            PawnRushBlame.NoteSkillHit(this, on, "교차 밧줄: 패대기");
            Fx(SkillFxKind.RopeSlam, on, on.LassoBelly, way, side < 0 ? 0 : 1, s.ropeSlamPre + s.ropeSlamSwing);
        }

        void StepSlam(PawnRushSkillParams s, bool press, float dt)
        {
            var on = lassoOn;
            var r = lassoRope;
            lassoHeld += dt;
            // F meanwhile is kept for the end of it: swung out over a drop he is let go of there (else he takes the bishop down with him),
            // on the floor he is hauled in next.
            slamKey |= press;
            if (r == null || on == null || on.lassoBy != this || !on.RopeStaysOn || HoldBreaks4 || on.Frozen4)
            {
                if (on != null) on.EndFlight();
                LetGoLasso(s, "상대를 놓침");
                return;
            }
            lassoTip = on.LassoBelly;
            Vector3 look = Flat(on.bodies[0].position - bodies[0].position);
            if (!slamDown && look.sqrMagnitude > 0.09f) facing = FlatDir(Vector3.RotateTowards(FlatDir(facing), look.normalized, 9f * dt, 0f));
            lassoRest = r.Rest = r.Length;
            lassoRestWant = Mathf.Clamp(slamLen1, s.bishopRopeMin, s.bishopRopeMax);
            lassoStretch = 0f;
            if (slamDown)
            {
                if (slamOver && slamKey)
                {
                    LetGoLasso(s, "F, 낭떠러지로 던짐");
                    return;
                }
                if (lassoT < s.ropeSlamRest) return;
                lassoPhase = LassoPhase.Hold;
                lassoT = 0f;
                lassoCatch = Mathf.Max(slamLen1, r.Length);
                if (slams >= s.ropeSlams) LetGoLasso(s, $"패대기 {slams}번, 밧줄이 풀림");
                else if (slamKey) StartYank(s);
                return;
            }
            if (lassoT < s.ropeSlamPre) return;
            if (on.State != PawnState.Ragdoll) on.Knockdown("교차 밧줄: 패대기", s.ropeSlamHold);   // limp, arms and legs flying
            float u = Mathf.Clamp01((lassoT - s.ropeSlamPre) / Mathf.Max(0.05f, s.ropeSlamSwing));
            float e = Mathf.Pow(u, 1.55f);   // up slowly, down hard
            Vector3 dir = Vector3.Slerp(Vector3.Slerp(slamFrom, slamMid, e), Vector3.Slerp(slamMid, slamTo, e), e).normalized;
            float len = Mathf.Lerp(Mathf.Lerp(slamLen0, slamHigh, e), Mathf.Lerp(slamHigh, slamLen1, e), e);
            Vector3 at = SlamPivot + dir * len, step = at - slamWas;
            slamSpeed = step / Mathf.Max(1e-4f, dt);
            Vector3 body = on.bodies[0].position;
            // A wall in the way: he is thrown against it, and that is the end of it.
            bool wall = step.sqrMagnitude > 1e-6f && u > 0.05f && u < 0.93f && on.ChainBlocked(body, step.normalized * Mathf.Max(step.magnitude, 0.05f));
            on.Fly(at, slamSpeed, 0f, default, 22f);
            // Held by the waist he swings out along the rope: upright at the top, flat on the floor as he lands, head away from the bishop.
            on.TumbleTo(Vector3.Slerp(Vector3.up, (dir + Vector3.up * 0.15f).normalized, Mathf.Clamp01(u * 1.6f - 0.35f)), dt);
            slamWas = at;
            foreach (var o in All)
            {
                // Whoever he is swung into goes down too.
                if (o == null || o == on || o == this || !IsEnemyOf(o) || o.SkillUntargetable || slamHit.Contains(o) || o.LiftedBy4 != null) continue;
                if (SegmentToBody(body, body + step, o, out _) > s.ropeSlamBody) continue;
                slamHit.Add(o);
                SkillHit(o, Vector3.ClampMagnitude(slamSpeed, 14f) * 0.4f + Vector3.up * 2f, true, "교차 밧줄: 패대기에 휘말림", false, 0.9f);
            }
            if (u < 1f && !wall) return;
            // Down.
            slamDown = true;
            slamOver &= !wall;
            lassoT = 0f;
            Vector3 way = Flat(slamTo).normalized;
            on.EndFlight(slamOver ? slamSpeed * 0.5f : wall ? -slamSpeed.normalized * 1.5f + Vector3.up : way * 0.8f + Vector3.up * 1.7f);
            on.Knockdown("교차 밧줄: 패대기", s.ropeSlamHold);
            on.LastSkillHit = "교차 밧줄: 패대기";
            if (slamOver) return;
            Vector3 crash = on.bodies[0].position;
            foreach (var o in All)
            {
                if (o == null || o == on || o == this || !IsEnemyOf(o) || o.SkillUntargetable || slamHit.Contains(o)) continue;
                Vector3 off = o.bodies[0].position - crash;
                if (Flat(off).magnitude > s.ropeSlamRound || Mathf.Abs(off.y) > 1f) continue;
                slamHit.Add(o);
                SkillHit(o, FlatDir(off, way) * 2.5f + Vector3.up * 2.2f, true, "교차 밧줄: 패대기에 휘말림", false, 0.9f);
            }
            Fx(SkillFxKind.RopeSlam, on, crash, way, wall ? 3 : 2, slams);
            FeelHit(on, on.Chest, way, FeelHard);
            Log($"비숍 밧줄: {on.DisplayName} {(slamSide < 0 ? "왼쪽" : "오른쪽")}으로 패대기{(wall ? " (벽에 부딪힘)" : "")}{(slamHit.Count > 0 ? $", {slamHit.Count}명 휘말림" : "")}");
        }

        /// <summary>A limp body turned about its waist until its spine runs along <paramref name="spine"/> (its own loose swing on top).</summary>
        void TumbleTo(Vector3 spine, float dt)
        {
            if (NetworkPuppet) return;
            Rigidbody hips = bodies[0];
            Vector3 now = (bodies[(int)BodyId.Head].position - hips.position).normalized, axis = Vector3.Cross(now, spine);
            float off = Mathf.Atan2(axis.magnitude, Vector3.Dot(now, spine));
            Vector3 spin = axis.sqrMagnitude > 1e-8f ? axis.normalized * Mathf.Min(off / Mathf.Max(1e-3f, dt * 6f), 22f) : Vector3.zero;
            foreach (var rb in bodies)
            {
                if (rb.isKinematic) continue;
                Vector3 rel = rb.linearVelocity - hips.linearVelocity, want = Vector3.Cross(spin, rb.position - hips.position);
                if (rb != hips) rb.linearVelocity += (want - rel) * 0.5f;
                rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, spin, 0.5f);
            }
        }

        // ---------------------------------------------------------------- 낚아채기

        bool yankDone;

        void StartYank(PawnRushSkillParams s)
        {
            lassoKeyDown = false;
            yankDone = false;
            lassoPhase = LassoPhase.Yank;
            lassoT = 0f;
            Fx(SkillFxKind.RopeYank, lassoOn, LassoHands, FlatDir(lassoOn.LassoBelly - LassoHands), 0, s.ropeYankPre);
        }

        /// <summary>The bishop leans out along the rope, then hauls with all it has: the enemy is off his feet and flies to the bishop's own -
        /// or, with the rope bent round a pillar, into the pillar - and the rope comes off.</summary>
        void StepYank(PawnRushSkillParams s, float dt)
        {
            var on = lassoOn;
            var r = lassoRope;
            lassoHeld += dt;
            if (yankDone)
            {
                // The rope comes in with him, slack, and falls off as he lands.
                if (on != null && r != null)
                {
                    lassoTip = on.LassoBelly;
                    lassoRest = r.Rest = r.Length + 0.25f;
                    lassoStretch = -0.25f;
                }
                if (lassoT < s.ropeYankPre + 0.45f && r != null && on != null && on.RopeStaysOn) return;
                DropRope(r);
                FinishLasso(s);
                return;
            }
            if (r == null || on == null || on.lassoBy != this || !on.RopeStaysOn || HoldBreaks4)
            {
                LetGoLasso(s, "상대를 놓침");
                return;
            }
            lassoTip = on.LassoBelly;
            lassoStretch = 0f;
            if (lassoT < s.ropeYankPre) return;
            Vector3 body = on.bodies[0].position, next = r.NextFrom(on);
            bool corner = r.Bends > 0 && !r.OverLedge;   // (over the edge of a ledge he comes flying, not into it)
            Vector3 v;
            bool levels = false;
            if (corner)
            {
                // Into the corner the rope goes round (the solid itself, not along its face), a little up so that his feet leave the floor.
                Vector3 to = next - r.CornerOut(on) * 0.35f - on.LassoBelly;
                float d = Mathf.Max(0.3f, Flat(to).magnitude), time = d / s.ropeYankWall;
                v = Flat(to).normalized * s.ropeYankWall + Vector3.up * Mathf.Clamp(to.y / time + 0.5f * -Physics.gravity.y * time, 1.2f, 6f);
            }
            else
            {
                Vector3 to = YankSpot(FlatDir(body - bodies[0].position));
                levels = Mathf.Abs(to.y - body.y) > 0.5f || r.Bends > 0;
                v = levels ? on.ArcOver(body, to, s.ropeYankHigh) : ArcTo4(body, to, s.ropeYankHigh, out _);
            }
            SkillHit(on, Vector3.up * 0.4f, true, "교차 밧줄: 낚아채기", false, s.ropeYankHold);
            bool took = skillHitFloored;
            if (took)
            {
                v = on.CcThrow4(v);
                // By the waist: head, hands and feet are left behind and he folds over the rope. (R1250: between two heights the waist is that
                // much faster, for the whole of him to come as far as it should: he fell back at the edge.)
                var behind = new[] { BodyId.Head, BodyId.HandL, BodyId.HandR, BodyId.FootL, BodyId.FootR, BodyId.ThighL, BodyId.ThighR };
                float all = 0f, lost = 0f;
                foreach (var rb in on.bodies) all += rb.mass;
                foreach (var id in behind) lost += on.bodies[(int)id].mass * (id == BodyId.Head ? 0.38f : 0.55f);
                Vector3 waist = levels ? v / Mathf.Max(0.4f, 1f - lost / all) : v;
                on.Launch(waist);
                foreach (var id in behind) on.bodies[(int)id].linearVelocity = waist * (id == BodyId.Head ? 0.62f : 0.45f);
                if (corner) on.flungLeft = 0.8f;
            }
            Fx(SkillFxKind.RopeYank, on, on.LassoBelly, v.normalized, corner ? 2 : 1, v.magnitude);
            FeelHit(on, on.Chest, v.normalized, FeelHard);
            Log($"비숍 밧줄: {on.DisplayName} 낚아챔{(corner ? " → 기둥 쪽으로" : "")}{(took ? "" : " (버팀)")}");
            yankDone = true;
        }

        /// <summary>R1250: where one yanked in lands: before the bishop's feet, or - the bishop at an edge, with nothing there to land on -
        /// beside or behind it. (The height of its waist.)</summary>
        Vector3 YankSpot(Vector3 toward)
        {
            Vector3 mine = bodies[0].position, right = Vector3.Cross(Vector3.up, toward);
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = i == 0 ? toward * 0.7f : i == 1 ? right * 0.95f - toward * 0.25f : i == 2 ? -right * 0.95f - toward * 0.25f : -toward * 1.1f;
                if (SolidRay(mine, way.normalized, way.magnitude + 0.25f, out _)) continue;
                if (SolidRay(mine + way + Vector3.up * 0.4f, Vector3.down, standHeight + 1.2f, out var floor) && floor.normal.y > 0.6f) return mine + way;
            }
            return mine + toward * 0.7f;
        }

        /// <summary>R1250: the throw that takes this body from one height to another, <paramref name="high"/> over the higher of the two or as much
        /// higher as the edges between them ask for. (By Pawn Rush's own pull, stronger than the plain one, above all falling: ArcTo4 leaves it
        /// out, which one level never showed, but up a ledge he came a third short and fell back at the edge.)</summary>
        Vector3 ArcOver(Vector3 from, Vector3 to, float high)
        {
            var q = PawnRushPhysics;
            float rise = Mathf.Max(0.01f, -Physics.gravity.y) * (q != null ? Mathf.Max(1f, q.gravityScale) : 1f), fall = rise * (q != null ? Mathf.Max(1f, q.fallGravity) : 1f);
            Vector3 first = default;
            for (int i = 0; i < 7; i++)
            {
                float top = Mathf.Max(from.y, to.y) + high + 0.35f * i, vy = Mathf.Sqrt(2f * rise * (top - from.y)), up = vy / rise;
                float time = up + Mathf.Sqrt(2f * (top - to.y) / fall);
                Vector3 across = Flat(to - from) / Mathf.Max(0.1f, time), was = from;
                if (i == 0) first = across + Vector3.up * vy;
                bool free = true;
                for (int k = 1; k <= 10 && free; k++)   // (all but the end of it, where he comes down)
                {
                    float t = time * 0.085f * k;
                    Vector3 at = from + across * t;
                    at.y = t < up ? from.y + vy * t - 0.5f * rise * t * t : top - 0.5f * fall * (t - up) * (t - up);
                    free = !ChainBlocked(was, at - was);
                    was = at;
                }
                if (free) return across + Vector3.up * vy;
            }
            return first;
        }

        void DropRope(SkillRope r)
        {
            var on = lassoOn;
            if (on != null && on.lassoBy == this) on.lassoBy = null;
            lassoRewindFrom = lassoTip;
            lassoRope = null;
            lassoOn = null;
            if (r != null) r.Drop();
        }

        // R1250: yanked at a corner - for a moment, whatever solid it flies into is a thump (every piece, the host's step).
        float flungLeft;
        Vector3 flungWas;

        void StepFlung(float dt)
        {
            if (flungLeft <= 0f) return;
            flungLeft -= dt;
            Vector3 v = bodies[0].linearVelocity;
            Vector3 lost = Flat(flungWas) - Flat(v);
            bool thump = Flat(flungWas).magnitude > 3f && Vector3.Dot(lost, Flat(flungWas).normalized) > 2.5f;
            flungWas = v;
            if (!thump) return;
            flungLeft = 0f;
            Knockdown("기둥에 쿵", 1.2f);
            LastSkillHit = "교차 밧줄: 낚아채여 기둥에 쿵";
            Fx(SkillFxKind.RopeYank, this, bodies[(int)BodyId.Chest].position, -lost.normalized, 3, lost.magnitude);
        }

        // ---------------------------------------------------------------- 반대쪽 끝 묶기

        void StartTie(PawnRushSkillParams s)
        {
            lassoKeyDown = lassoTieAsk = false;
            lassoTieTo = FindTie(s);
            lassoPhase = LassoPhase.Tie;
            lassoT = 0f;
            Fx(SkillFxKind.RopeTie, lassoTieTo.piece, lassoTieTo.kind == RopeEndKind.Piece ? lassoTieTo.piece.LassoBelly : lassoTieTo.point, FlatDir(facing), 0, s.ropeTieTime);
        }

        /// <summary>What the bishop's end is tied to: an enemy beside it (the two on one rope), a wall or a pillar in reach, a moving part of
        /// the course too, or else a peg driven into the floor at its feet.</summary>
        SkillRope.End FindTie(PawnRushSkillParams s)
        {
            Vector3 aim = AimFlat(), from = LassoHands;
            RagdollPawn best = null;
            float near = s.ropeTieReach;
            foreach (var o in All)
            {
                if (o == null || o == this || o == lassoOn || !IsEnemyOf(o) || !o.RopeStaysOn || !o.RopeCatchable4 || o.State != PawnState.Active) continue;
                Vector3 off = o.LassoBelly - from;
                if (off.magnitude > near || Vector3.Angle(aim, Flat(off)) > 75f || !ClearSight(from, o.LassoBelly)) continue;
                near = off.magnitude;
                best = o;
            }
            if (best != null) return SkillRope.On(best);
            Vector3 low = new Vector3(bodies[0].position.x, FeetPoint.y + s.bishopHeight, bodies[0].position.z);
            RaycastHit post = default;
            float closest = float.MaxValue;
            for (int i = 0; i < 9; i++)
            {
                // Ahead first, then round to the sides; something behind it is not what the player looks at.
                float turn = (i + 1) / 2 * 20f * (i % 2 == 0 ? 1f : -1f);
                if (!SolidRay(low, Quaternion.AngleAxis(turn, Vector3.up) * aim, s.ropeTieReach, out var h) || Mathf.Abs(h.normal.y) > 0.5f) continue;
                float score = h.distance + Mathf.Abs(turn) * 0.008f;
                if (score >= closest) continue;
                closest = score;
                post = h;
            }
            if (closest < float.MaxValue) return SkillRope.On(post.point + post.normal * 0.05f, post.normal, post.collider, false);
            Vector3 peg = bodies[0].position + facing * 0.32f;
            if (!SolidRay(peg + Vector3.up * 0.3f, Vector3.down, 1.6f, out var floor) && !SolidRay(bodies[0].position, Vector3.down, 1.6f, out floor))
                return SkillRope.On(FeetPoint + Vector3.up * s.bishopHeight, Vector3.up, null, true);
            return SkillRope.On(floor.point + Vector3.up * s.bishopHeight, floor.normal, floor.collider, true);
        }

        void StepTie(PawnRushSkillParams s, float dt)
        {
            var on = lassoOn;
            var r = lassoRope;
            if (r == null || (on != null && (on.lassoBy != this || !on.RopeStaysOn)) || HoldBreaks4 || (lassoTieTo.kind == RopeEndKind.Piece && (lassoTieTo.piece == null || !lassoTieTo.piece.RopeStaysOn)))
            {
                LetGoLasso(s, "묶다가 놓침");
                return;
            }
            lassoRest = r.Rest = Mathf.Max(lassoRest, r.Length - s.bishopRopeHaul);
            lassoStretch = r.Length - lassoRest;
            lassoTip = r.PointB;
            if (lassoT < s.ropeTieTime) return;
            bool pair = lassoTieTo.kind == RopeEndKind.Piece;
            r.Tie(lassoTieTo, on == null && !pair ? s.ropeObstacle : on != null && pair ? s.ropePair : s.ropeLeash);
            // (Two enemies, or one and a post, have a little rope to run with: not dragged together as it closes.)
            r.Rest = Mathf.Max(r.Rest, on != null || pair ? 1.2f : 0f);
            Vector3 at = r.PointA;
            if (pair) PawnRushBlame.NoteSkillHit(this, lassoTieTo.piece, "교차 밧줄: 묶임");
            Fx(SkillFxKind.RopeTie, on, at, FlatDir(r.PointB - at), pair ? 3 : lassoTieTo.peg ? 1 : 2, r.Left);
            Log($"비숍 밧줄: 내 쪽 끝을 {(pair ? lassoTieTo.piece.DisplayName + "에게" : lassoTieTo.peg ? "땅에" : "벽 · 기둥에")} 묶음 ({r.Rest:0.0} m, {r.Left:0.#}초)");
            if (on != null && on.lassoBy == this) on.lassoBy = null;
            lassoRope = null;
            lassoOn = null;
            FinishLasso(s);
        }

        // ---------------------------------------------------------------- the pull on every piece

        /// <summary>R965 (the user: "줄이 묶인 상태로 상대가 낙사를 하게 되면 줄이 안끊기고 귀속되는 버그"): a piece put somewhere
        /// else at once (a respawn after a fall, a checkpoint, a skill that moves it) takes no rope with it - the one round its
        /// waist and the one in its hands both go.</summary>
        void DropLassoTies(string why)
        {
            var by = lassoBy;
            if (by != null && by.lassoOn == this && by.LassoOut && by.PawnRushSkills != null) by.LetGoLasso(by.PawnRushSkills, why);
            lassoBy = null;
            flungLeft = 0f;
            if (LassoOut && PawnRushSkills != null) LetGoLasso(PawnRushSkills, why);
            if (!NetworkPuppet) SkillRope.LetGoOf(this);
        }

        /// <summary>Every piece's step (the host's): a bishop's rope round its waist drags it; a bishop at the end of a rope it has hooked on
        /// the course is held there; a tied rope holds whoever is on it. Added to the run like a moving floor, taken off again
        /// before the next run.</summary>
        void UpdateLassoDrag(PawnRushSkillParams s, float dt)
        {
            StepFlung(dt);
            Vector3 want = Vector3.zero;
            var by = lassoBy;
            if (by != null && (by.lassoOn != this || !by.LassoOut))
            {
                lassoBy = null;
                by = null;
            }
            bool firm = false;
            if (by != null)
            {
                // R1034 (skill priority §4-3): a bound piece (묶임) is not dragged - the rope stays on it, pulling nothing;
                // a frozen one is held by its freeze. (R1250: bound by this very rope, wound round its legs, it is.)
                if ((!Bound4 || by.lassoWound) && !Frozen4)
                {
                    want = by.LassoPullOn(this, by.PawnRushSkills ?? s);
                    firm = by.LassoAtLimit(this, by.PawnRushSkills ?? s);
                }
            }
            else if (lassoPhase == LassoPhase.Hold && lassoOn != null && lassoRope != null)
            {
                Vector3 to = lassoRope.NextFrom(this) - LassoHands;
                float d = to.magnitude, stretch = lassoRope.Length - lassoRest;
                if (stretch > 0f && d > 1e-3f) want = to / d * (Mathf.Min(s.bishopRopeStiffness * stretch, s.bishopRopePull) * s.bishopRopeBrace);
            }
            else if (lassoPhase == LassoPhase.Anchor && lassoRope != null && lassoRope.Length > s.ropeLong)
            {
                // The end of the rope: no further from where it is hooked.
                Vector3 to = Flat(lassoRope.NextFrom(this) - LassoHands);
                if (to.sqrMagnitude > 1e-4f)
                {
                    to.Normalize();
                    want = to * (Mathf.Max(0f, -Vector3.Dot(bodies[0].linearVelocity, to)) + (lassoRope.Length - s.ropeLong) * 6f);
                    firm = true;
                }
            }
            if (!Frozen4)
                foreach (var r in SkillRope.Live)
                {
                    if (r == null || !r.Tied || r.Remote || !r.Holds(this)) continue;
                    want += r.PullOn(this, s, out bool held);
                    firm |= held;
                }
            want += PinPull(s);   // plan 1-나: a bishop's pin ties this piece to another, or to a post (RagdollPawn.SkillPlans.cs)
            ApplyLassoDrag(want, dt, firm);
        }

        /// <summary>R1250: how slowly it runs with a bishop's rope wound round its legs (1: as ever).</summary>
        float RopeMoveScale
        {
            get
            {
                var r = lassoBy != null ? lassoBy.lassoRope : null;
                var s = r != null ? lassoBy.PawnRushSkills : null;
                return s == null ? 1f : Mathf.Lerp(1f, s.ropeWindSlow, Mathf.Clamp01((Mathf.Abs(r.Turns) - 0.25f) / Mathf.Max(0.25f, s.ropeWindTurns - 0.25f)));
            }
        }

        void ApplyLassoDrag(Vector3 want, float dt, bool firm = false)
        {
            if (NetworkPuppet) return;
            bool standing = State == PawnState.Active && !Climbing && rope == null && hookPhase != HookPhase.Pulling && !Floating
                            && !chainCarry && !kingCarry && bindLeft <= 0f;
            if (standing)
            {
                Vector3 flat = Flat(want);
                if (flat.sqrMagnitude < 1e-8f && lassoDrag.sqrMagnitude < 1e-8f) return;
                anchorVel += flat;
                anchorPos.x += flat.x * dt;
                anchorPos.z += flat.z * dt;
                anchor.MovePosition(anchorPos);
                AddVelocity(flat - lassoDrag);
                lassoDrag = flat;
                return;
            }
            lassoDrag = Vector3.zero;
            if (want.sqrMagnitude < 1e-6f) return;
            // Down or in the air: the body is pulled along the rope up to the rope's speed (R965: at the rope's limit - a dive
            // - at once, so a dive does not take the rope further).
            Vector3 dir = want.normalized;
            float need = want.magnitude - Vector3.Dot(bodies[0].linearVelocity, dir);
            if (need > 0f) AddVelocity(dir * Mathf.Min(need, (firm ? 120f : 25f) * dt));
        }

        /// <summary>Before the run: the rope's drag of the last step is taken off again (the run works on its own speed).</summary>
        void PreLassoDrag()
        {
            if (lassoDrag.sqrMagnitude > 0f) anchorVel -= lassoDrag;
        }

        // ---------------------------------------------------------------- back in, let go, snapped

        void LassoRewind(string why)
        {
            lassoPhase = LassoPhase.Rewind;
            lassoT = 0f;
            lassoRewindFrom = lassoTip;
            lassoOn = null;
            lassoHoming = null;
            SkillDetail = Loc.T("밧줄 거둠");
            Fx(SkillFxKind.BishopRopeMiss, null, lassoTip, lassoDir);
            Log($"비숍 밧줄: {why} → 거둠");
        }

        /// <summary>The bishop lets go (F while it is dragged along, the time up, a blow): the rope comes off and is drawn back in.
        /// (R1250: a taut rope let go no longer throws the piece - the yank does that, on purpose.)</summary>
        void LetGoLasso(PawnRushSkillParams s, string why)
        {
            var on = lassoOn;
            Vector3 at = on != null ? on.LassoBelly : lassoTip;
            if (lassoPhase == LassoPhase.Slam && on != null) on.EndFlight();
            if (lassoPhase != LassoPhase.Rewind && lassoPhase != LassoPhase.Snap)
                Fx(SkillFxKind.BishopRopeRelease, on, at, Flat(LassoHands - at), 0, 0f);
            Log($"비숍 밧줄: 놓음 ({why})");
            lassoTip = at;
            DropRope(lassoRope);
            lassoPhase = LassoPhase.Rewind;
            lassoT = 0f;
            lassoHoming = null;
            lassoStretch = 0f;
            lassoTowed = lassoYanking = lassoKeyDown = lassoTieAsk = false;
            lassoSlamAsk = 0;
            SkillDetail = Loc.T("밧줄 거둠");
        }

        void SnapLasso(PawnRushSkillParams s)
        {
            var on = lassoOn;
            Vector3 at = on != null ? on.LassoBelly : lassoTip;
            Fx(SkillFxKind.BishopRopeSnap, on, Vector3.Lerp(LassoHands, at, 0.5f), Flat(at - LassoHands), 0, lassoStretch);
            Log($"비숍 밧줄: 너무 멀어져 끊어짐 ({lassoStretch:0.0} m — 되살아남 등)");
            lassoTip = at;
            DropRope(lassoRope);
            lassoTowed = lassoYanking = false;
            lassoPhase = LassoPhase.Snap;
            lassoT = 0f;
            lassoHoming = null;
            SkillDetail = Loc.T("밧줄 끊어짐");
        }

        void FinishLasso(PawnRushSkillParams s)
        {
            lassoPhase = LassoPhase.None;
            lassoOn = null;
            lassoRope = null;
            lassoT = 0f;
            lassoStretch = 0f;
            skillStage = SkillStage.None;
            stageTime = 0f;
            SkillDetail = Loc.T("");
            StartCooldown(s.bishopCooldown);
        }

        /// <summary>The skills are cleared (a knockdown, a piece switch): a rope out drops, and the cooldown runs.</summary>
        void ClearLasso()
        {
            lassoPull = lassoReel = 0f;
            lassoAim = null;
            lassoWheel = 0f;
            lassoTowed = lassoYanking = lassoKeyDown = lassoTieAsk = lassoSwingHeld = false;
            lassoSlamAsk = 0;
            if (lassoPhase == LassoPhase.None) return;
            var on = lassoOn;
            if (lassoPhase == LassoPhase.Slam && on != null) on.EndFlight();
            if (lassoPhase == LassoPhase.Fly || LassoOut)
                Fx(SkillFxKind.BishopRopeRelease, on, on != null ? on.LassoBelly : lassoTip, lassoDir, 0, 0f);
            DropRope(lassoRope);
            lassoPhase = LassoPhase.None;
            lassoHoming = null;
            lassoStretch = 0f;
            if (PawnRushSkills != null && !NetworkPuppet) StartCooldown(PawnRushSkills.bishopCooldown);
        }

        // ---------------------------------------------------------------- its body

        /// <summary>
        /// The bishop's body on its rope (10-26, 승규 님: "상대가 비숍 플레이어한테 멀어지려고 하면 나는 뒤로 몸을 져치면서 잡아당기는
        /// 몸 연출이랑 나랑 가까워지려고 하면 그에 맞는 동작"): aiming, the coiled rope held out in both hands; holding, the rope in both
        /// hands out ahead - leaning back with the arms straight along the rope and the legs braced, straining, as the piece
        /// pulls away; taking it in hand over hand, upright, as the piece comes toward it. R1250: the big slow swing over the head and the
        /// whip out of it, the slam over the shoulder, the yank, the crouch to tie. False when its rope is not out.
        /// </summary>
        bool LassoPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head,
                       ref Quaternion thighL, ref Quaternion thighR, ref Quaternion footL, ref Quaternion footR)
        {
            var s = PawnRushSkills;
            if (skillPiece != PieceKind.Bishop || s == null || !s.bishopRope) return false;
            // The spare rope, coiled in the left hand at its side.
            Quaternion coilArm = Quaternion.Euler(0f, 48f, 38f);
            if (skillStage == SkillStage.Windup)
            {
                // The loop hangs from the right hand, ready.
                armL = coilArm;
                armR = Quaternion.Euler(0f, -34f, -30f);
                chest = Quaternion.Euler(4f, 0f, 0f);
                head = Quaternion.Euler(-4f, 0f, 0f);
                return true;
            }
            if (lassoPhase == LassoPhase.Swing || (lassoPhase == LassoPhase.Fly && lassoT < s.ropeFlick))
            {
                // Round over the head, the whole body going with the arm: out to the right, ahead, over to the left, behind.
                bool flick = lassoPhase == LassoPhase.Fly;
                float turn = flick ? 0f : LassoRound(s, lassoT) * 360f;
                float up = flick ? Mathf.Lerp(66f, 30f, lassoT / Mathf.Max(0.02f, s.ropeFlick)) : 66f;
                if (flick) turn = 360f + 80f * Mathf.Clamp01(lassoT / Mathf.Max(0.02f, s.ropeFlick));
                float grow = flick ? 1f : Mathf.Clamp01(lassoT / 0.16f);
                float side = Mathf.Cos(turn * Mathf.Deg2Rad), ahead = Mathf.Sin(turn * Mathf.Deg2Rad);
                armL = coilArm;
                armR = Quaternion.Slerp(Quaternion.Euler(0f, -34f, -30f), Quaternion.Euler(0f, -turn, up), grow);
                chest = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(9f * ahead - 4f, 14f * side - 4f, -9f * side), grow);
                head = Quaternion.Euler(-5f * ahead, -8f * side, 0f);
                return true;
            }
            if (lassoPhase == LassoPhase.Fly)
            {
                // Out it goes: the arm flung forward after it, the body following.
                float k = Mathf.Clamp01((lassoT - s.ropeFlick) / 0.12f);
                armL = coilArm;
                armR = Quaternion.Slerp(Quaternion.Euler(0f, -80f, 30f), Quaternion.Euler(0f, -88f, -4f), k);
                chest = Quaternion.Slerp(Quaternion.Euler(4f, -18f, 0f), Quaternion.Euler(20f, -26f, 0f), k);
                head = Quaternion.Euler(4f, 12f, 0f);
                thighR = Quaternion.Slerp(thighR, Quaternion.Euler(22f, 0f, 4f), 0.7f * k);
                thighL = Quaternion.Slerp(thighL, Quaternion.Euler(-20f, 0f, -4f), 0.7f * k);
                return true;
            }
            if (lassoPhase == LassoPhase.Slam && lassoOn != null)
            {
                // Both arms go with him up over the head and down; the back arches as he goes over and folds as he comes down.
                Aim(lassoOn.LassoBelly, ref armL, ref armR);
                float high = Mathf.Clamp((lassoOn.LassoBelly.y - LassoHands.y) / 1.6f, 0f, 1f);
                bool falling = slamDown || (!NetworkPuppet && slamSpeed.y < -1f) || (NetworkPuppet && lassoT > s.ropeSlamPre + s.ropeSlamSwing * 0.62f);
                chest = falling ? Quaternion.Euler(Mathf.Lerp(38f, -8f, high), 0f, 0f) : Quaternion.Euler(Mathf.Lerp(8f, -30f, high), 0f, 0f);
                head = Quaternion.Euler(falling ? 6f : -14f * high, 0f, 0f);
                thighL = Quaternion.Slerp(thighL, Quaternion.Euler(falling ? -34f : -8f, 0f, -10f), 0.8f);
                thighR = Quaternion.Slerp(thighR, Quaternion.Euler(falling ? -34f : 4f, 0f, 10f), 0.8f);
                footL = footR = Quaternion.Euler(falling ? 30f : 4f, 0f, 0f);
                return true;
            }
            if (lassoPhase == LassoPhase.Yank)
            {
                // Out along the rope, then the whole back into it, hands to the hip.
                float k = Mathf.Clamp01((lassoT - s.ropeYankPre) / 0.09f);
                armL = Quaternion.Slerp(Quaternion.Euler(0f, 88f, 4f), Quaternion.Euler(0f, 20f, 50f), k);
                armR = Quaternion.Slerp(Quaternion.Euler(0f, -88f, -4f), Quaternion.Euler(0f, -20f, -50f), k);
                chest = Quaternion.Slerp(Quaternion.Euler(26f, 0f, 0f), Quaternion.Euler(-34f, 24f, 0f), k);
                head = Quaternion.Slerp(Quaternion.Euler(-10f, 0f, 0f), Quaternion.Euler(-6f, -16f, 0f), k);
                thighL = Quaternion.Slerp(thighL, Quaternion.Euler(-30f, 0f, -8f), 0.8f);
                thighR = Quaternion.Slerp(thighR, Quaternion.Euler(Mathf.Lerp(16f, -14f, k), 0f, 8f), 0.8f);
                footL = Quaternion.Euler(24f, 0f, 0f);
                return true;
            }
            if (lassoPhase == LassoPhase.Tie)
            {
                // Down to it, both hands at the knot.
                float k = Mathf.Sin(Mathf.Clamp01(lassoT / Mathf.Max(0.05f, s.ropeTieTime)) * Mathf.PI);
                float w = Mathf.Sin(lassoT * 60f) * 8f * k;
                armL = Quaternion.Euler(0f, 78f, 30f + w);
                armR = Quaternion.Euler(0f, -78f, -30f + w);
                chest = Quaternion.Euler(12f + 40f * k, 0f, 0f);
                head = Quaternion.Euler(-10f * k, 0f, 0f);
                thighL = Quaternion.Slerp(thighL, Quaternion.Euler(-52f, 0f, -8f), k);
                thighR = Quaternion.Slerp(thighR, Quaternion.Euler(-40f, 0f, 8f), k);
                footL = footR = Quaternion.Euler(40f * k, 0f, 0f);
                return true;
            }
            if (lassoPhase != LassoPhase.Hold && lassoPhase != LassoPhase.Anchor) return false;
            float pull = lassoPull, reel = lassoReel, c = lassoHands;
            float strain = Mathf.Sin(Time.time * 23f) * 2.5f * pull;
            // Held: the rope in both hands out ahead at the waist.
            Quaternion holdL = Quaternion.Euler(0f, 70f, 28f), holdR = Quaternion.Euler(0f, -70f, -28f);
            // Hauling against it: arms straight out along the rope, straining.
            Quaternion pullL = Quaternion.Euler(strain, 86f, 6f), pullR = Quaternion.Euler(-strain, -86f, -6f);
            // Hand over hand: one hand reaches out along the rope while the other draws in to the chest.
            float a = Mathf.Sin(c), b = -a;
            Quaternion reelL = Quaternion.Euler(0f, 66f + 20f * a, 26f - 22f * a), reelR = Quaternion.Euler(0f, -66f - 20f * b, -26f + 22f * b);
            armL = Quaternion.Slerp(Quaternion.Slerp(holdL, pullL, pull), reelL, reel);
            armR = Quaternion.Slerp(Quaternion.Slerp(holdR, pullR, pull), reelR, reel);
            chest = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(4f, 0f, 0f), Quaternion.Euler(-28f, 0f, strain), pull), Quaternion.Euler(8f, 7f * a, 0f), reel);
            head = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(-2f, 0f, 0f), Quaternion.Euler(-12f, 0f, 0f), pull), Quaternion.Euler(4f, 0f, 0f), reel);
            // Standing to haul, the legs brace ahead (walking, the steps go on).
            float brace = pull * (1f - reel) * Mathf.Clamp01(1f - GroundSpeed / 1.5f);
            if (brace > 0.001f)
            {
                thighL = Quaternion.Slerp(thighL, Quaternion.Euler(-24f, 0f, -6f), brace);
                thighR = Quaternion.Slerp(thighR, Quaternion.Euler(-12f, 0f, 6f), brace);
                footL = Quaternion.Slerp(footL, Quaternion.Euler(22f, 0f, 0f), brace);
                footR = Quaternion.Slerp(footR, Quaternion.Euler(14f, 0f, 0f), brace);
            }
            return true;

            // Both arms straight at a point.
            void Aim(Vector3 at, ref Quaternion l, ref Quaternion r)
            {
                Transform chestT = bodies[(int)BodyId.Chest].transform;
                Vector3 to = chestT.InverseTransformDirection((at - bodies[(int)BodyId.Chest].position).normalized);
                l = Quaternion.FromToRotation(Vector3.left, (to + Vector3.left * 0.15f).normalized);
                r = Quaternion.FromToRotation(Vector3.right, (to + Vector3.right * 0.15f).normalized);
            }
        }
    }
}
