using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>The set 4판's hindrances (Docs/Skills/PAWN_RUSH_SET4_ROUND1.md 3장; the user 11-26: "적의 넘어뜨리거나 띄우는건
    /// 항상 일어나기때문에 그건 cc기로 만들어선 안돼. 뭐 디버프를 받아 변신했거나, 무거워졌거나, 미끄럽게 됐거나, 스테미나 소모가
    /// 심해진다던가, 조작이 몇초동안 안된다거나 뭐 이런 류여야해").</summary>
    /// <remarks>Pinned (11-26, the bishop's 핀!): 묶임 as ROUND1 counts it, but on a 2 m rubber band round where the pin
    /// went in, the keys free inside it, springing back there at the end.</remarks>
    public enum Cc4 : byte { None = 0, Flop = 1, Dizzy = 2, Tired = 3, Heavy = 4, BoundHop = 5, BoundRoot = 6, Slippery = 7, Tiny = 8, Pinned = 9, Flat = 10, Frozen = 11 }

    /// <summary>
    /// The set 4판's seven hindrances (ROUND1 3장): a body state for a few seconds, one at a time - a new one ends the last -
    /// and the keys still work (all but 콰당!). Falling over and flying are not hindrances: they happen as they happen.
    ///
    ///   콰당! (Flop)        flat out, no keys (a knockdown held as long as it lasts)
    ///   헤롱헤롱 (Dizzy)     the way it goes wobbles ±35° back and forth (1.2 s), pushes take it 1.5 times as far
    ///   지침 (Tired)         no stamina and none coming back: no sprint, no dive; jumps 60% as high
    ///   무거움 (Heavy)       runs at 60%, jumps half as high, pushed half as far
    ///   묶임 (BoundHop)      legs tied: no walking, the jump key hops it 1.2 m (one every 0.5 s)
    ///   묶임 (BoundRoot)     feet stuck where it is (a pit, a pin): no walking, no jumping; the arms still work
    ///   미끌미끌 (Slippery)  speeding up, stopping and turning take only 20%
    ///   쪼꼬미 (Tiny)        drawn at half size (PawnRushSkillFx), base match: moves at 40%, jumps at 50% speed, pushed twice as far
    ///
    /// Two more from the skills the user wrote (USER_SKILLS 3장, 11-26):
    ///
    ///   납작이 (Flat)        pressed into a flat drum (drawn 25% high, 150% wide): walks at 70%, jumps 30% as high; its top
    ///                        is a floor anyone stands on (a box the others meet instead of its body); five presses of the
    ///                        jump key pop it back (8 s at most)
    ///   멈춤 (Frozen)        held exactly as it was hit, in the air too, no keys, not pushed, nothing else takes; then it
    ///                        goes on with the speed it had
    ///
    /// The host gives them (GiveCc) and every PC hears of it (SkillFxKind.S4Cc for the look; the kind in Flags3's bits 2-5
    /// for the keys and the speed of a piece its own PC drives). Not seen in Unity by anyone yet.
    ///
    /// R1034 (the skill priority, Docs/Skills/PAWN_RUSH_SKILL_PRIORITY_v0.1.md §4-4): still one at a time, but the stronger
    /// wins instead of the newest (멈춤 > 납작이 > 묶임 > the rest); 멈춤 holds the one under it; 콰당! leaves it on.
    /// </summary>
    public partial class RagdollPawn
    {
        Cc4 cc;
        float ccLeft, ccTotal, ccPhase, ccHopWait;
        Vector3 ccAt;
        int flatPresses;
        GameObject flatTop;
        Vector3[] frozenPos, frozenVel, frozenSpin;
        Quaternion[] frozenRot;
        bool frozenHeld;

        /// <summary>The jump presses a flattened piece has made towards popping back (0..5).</summary>
        public int FlatPresses => cc == Cc4.Flat && ccLeft > 0f ? flatPresses : 0;

        /// <summary>R1138: on a PC that only draws this piece, the presses its host has counted (each S4Flat moment tells): its
        /// player's dots stayed empty. Never back to fewer, whatever is late or missing.</summary>
        public void SeeFlatPress(int presses)
        {
            if (NetworkPuppet && cc == Cc4.Flat && ccLeft > 0f) flatPresses = Mathf.Max(flatPresses, presses);
        }

        /// <summary>The hindrance on this piece now (None when there is none).</summary>
        public Cc4 CurrentCc => ccLeft > 0f ? cc : Cc4.None;
        public float CcLeft => Mathf.Max(0f, ccLeft);
        public float CcTotal => ccTotal;

        PawnRushSkillParams CcParams => PawnRushSkills;

        /// <summary>Host: <paramref name="kind"/> on this piece for <paramref name="seconds"/>.
        /// <paramref name="at"/>: where a stuck piece is held (its hips' spot if not given). <paramref name="skill"/> (12-05
        /// fun test review): the skill it comes from when the giver knows it and may run no skill now (a puddle, a carpet
        /// rolling on, a pin's snap) - only read by the blame (PawnRushBlame, <see cref="CcGivenSkill"/>); 0: not said.
        /// R1034 (Docs/Skills/PAWN_RUSH_SKILL_PRIORITY_v0.1.md §4-4, the grades - the user 12-08: "나머지는 제안과 권장대로"):
        /// no longer "the newest wins" but "the stronger wins" (CcGrade4): a weaker one is turned away; the same grade, another
        /// kind, takes over; the same one again keeps the longer of the two times (not added; a flat piece keeps its presses);
        /// 멈춤 holds the one it comes over and gives it back when it runs out (Thaw4); 콰당! is no grade (GiveFlop4).
        /// True when it took - a skill's "once a piece" counts only that (B2).</summary>
        public bool GiveCc(Cc4 kind, float seconds, RagdollPawn by, Vector3? at = null, int skill = 0)
        {
            CcGivenSkill = skill;
            if (NetworkPuppet || kind == Cc4.None || seconds <= 0f) return false;
            if (SkillUntargetable || Floating) return false;
            if (ccLeft > 0f && cc == Cc4.Frozen) return false;   // (멈춤: nothing else takes meanwhile, nor its time again)
            if (kind == Cc4.Flop) return GiveFlop4(seconds, by);
            if (CcGuarded(kind)) return false;   // (PawnRushCcTuning: the repeat guard; none by default)
            seconds = PawnRushCcTuning.SecondsOf(kind, seconds);   // (×1 by default)
            if (seconds <= 0f) return false;
            // (A 콰당! still counting is no state: anything takes over it, as before.)
            bool held = ccLeft > 0f && cc != Cc4.None && cc != Cc4.Flop;
            if (held && CcGrade4(kind) < CcGrade4(cc)) return false;   // §4-4 rule 4: the weaker is turned away
            // §4-5 (D10): two of one grade in the same physics step - the longer stays, whichever of the two came first.
            bool sameStep = held && ccStep4 == StepCount;
            if (sameStep && kind != cc && CcGrade4(kind) == CcGrade4(cc) && seconds <= ccLeft) return false;
            if (held && kind == cc)
            {
                // §4-4 rule 3: the same one again - the longer time stays (the new one whole, where it caught), never the
                // two added; a flat piece's presses towards popping back stay as they were.
                if (seconds > ccLeft)
                {
                    ccLeft = ccTotal = seconds;
                    ccAt = at ?? bodies[0].position;
                    ResetCcClock();
                }
                struckStep4 = StepCount;
                TellCc4(by, cc, ccLeft);
                return true;
            }
            // (§4-5: one given in this very step is not held under a freeze of the same step - the higher grade alone
            // stays, as it would had the freeze come first.)
            if (kind == Cc4.Frozen && held && !sameStep)
            {
                // §4-4 rule 5: 멈춤 does not end what it comes over - it holds it (its time standing still) and gives it
                // back as it was (a flat piece's top stays where it is meanwhile).
                ccUnder = cc;
                ccUnderLeft = ccLeft;
                ccUnderTotal = ccTotal;
                ccUnderPhase = ccPhase;
                ccUnderAt = ccAt;
                ccUnderPresses = flatPresses;
            }
            else EndCc(false);
            cc = kind;
            ccLeft = ccTotal = seconds;
            ccPhase = 0f;
            ccHopWait = 0f;
            ResetCcClock();
            ccAt = at ?? bodies[0].position;
            ccStep4 = struckStep4 = StepCount;   // (§4-5, D10: the step it came in)
            switch (kind)
            {
                case Cc4.Tired:
                    if (stamina > 0f) stamina = 0f;
                    Exhausted = true;
                    break;
                case Cc4.Flat:
                    flatPresses = 0;
                    break;
            }
            TellCc4(by, kind, seconds, kind == Cc4.Frozen ? ccUnder : Cc4.None);
            return true;
        }

        /// <summary>Every PC hears of it: raised by its giver (the moment's "by"; the skill grades count it as the giver's
        /// hit), on this piece (its "target"); one it got by itself (a rook into a wall) is its own. R1034: the normal's x
        /// carries the hindrance kept under this one (멈춤 over one, 콰당! over one): its look is not this one's to end.</summary>
        void TellCc4(RagdollPawn by, Cc4 kind, float seconds, Cc4 under = Cc4.None)
        {
            (by != null ? by : this).Fx(SkillFxKind.S4Cc, this, bodies[(int)BodyId.Head].position + Vector3.up * 0.3f, Vector3.up, (int)kind, seconds,
                under != Cc4.None || rbPrinting ? new Vector3((int)under, rbPrinting ? 1f : 0f, 0f) : default);   // (y: R1260, pressed into the floor)
            if (by != null) by.LastSkillHitOther = $"{DisplayName}: {CcName(kind)} {seconds:0.#}초";
        }

        /// <summary>R1034 (§4-4): how strong a hindrance is - 멈춤 4, 납작이 3, 묶임 2, the rest 1 (쪼꼬미, 헤롱헤롱, 지침, 무거움,
        /// 미끌미끌). 콰당! has none: a knockdown, as it happens.</summary>
        static int CcGrade4(Cc4 kind)
        {
            switch (kind)
            {
                case Cc4.Frozen: return 4;
                case Cc4.Flat: return 3;
                case Cc4.BoundHop:
                case Cc4.BoundRoot:
                case Cc4.Pinned: return 2;
                case Cc4.None:
                case Cc4.Flop: return 0;
                default: return 1;
            }
        }

        // R1034 (§4-4 rule 5): the hindrance a freeze came over, as it was - its kind, time, place, a flat piece's presses.
        Cc4 ccUnder;
        float ccUnderLeft, ccUnderTotal, ccUnderPhase;
        Vector3 ccUnderAt;
        int ccUnderPresses;

        /// <summary>R1034 (§4-4 rules 6, 7 and 9): 콰당! is no grade - the piece goes down for <paramref name="seconds"/> and
        /// the hindrance it has stays on, its clock running. Not onto a piece down already (it is only pushed), a flat one
        /// (flat already: only pushed) or one just up (a stagger, as SkillHit's getting-up guard).</summary>
        bool GiveFlop4(float seconds, RagdollPawn by)
        {
            seconds = PawnRushCcTuning.SecondsOf(Cc4.Flop, seconds);   // (×1 by default)
            if (seconds <= 0f) return false;
            if (State == PawnState.Ragdoll && !Diving) return false;
            bool kept = ccLeft > 0f && cc != Cc4.None && cc != Cc4.Flop;
            if (kept && cc == Cc4.Flat) return false;
            if (getUpGuardLeft > 0f)
            {
                Stagger(PawnRushSkills != null ? PawnRushSkills.guardStagger : 0.3f);
                return false;
            }
            if (!kept)
            {
                // Down with no hindrance: 콰당! counts as before (its look, the end told).
                EndCc(false);
                cc = Cc4.Flop;
                ccLeft = ccTotal = seconds;
                ccPhase = 0f;
                ccHopWait = 0f;
                ResetCcClock();
                ccAt = bodies[0].position;
            }
            Knockdown("콰당!", seconds);
            struckStep4 = StepCount;   // (§4-5, D10: its own hit of this moment still lands)
            TellCc4(by, Cc4.Flop, seconds, kept ? cc : Cc4.None);
            return true;
        }

        /// <summary>R1034 (§4-4 rule 5): a freeze run out gives back what it came over, with the time it had left; every PC
        /// hears that hindrance again (dir down: "told again" - its look resumes quietly, no new hit is counted).</summary>
        void Thaw4()
        {
            StartCcGuard(Cc4.Frozen);   // (PawnRushCcTuning.RepeatGuard; 0 by default)
            ReleaseFrozen4();
            cc = ccUnder;
            ccLeft = ccUnderLeft;
            ccTotal = ccUnderTotal;
            ccPhase = ccUnderPhase;
            ccAt = ccUnderAt;
            flatPresses = ccUnderPresses;
            ccHopWait = 0f;
            ccUnder = Cc4.None;
            ResetCcClock();
            if (cc == Cc4.Tired)
            {
                if (stamina > 0f) stamina = 0f;
                Exhausted = true;
            }
            Fx(SkillFxKind.S4Cc, this, bodies[(int)BodyId.Head].position + Vector3.up * 0.3f, Vector3.down, (int)cc, ccLeft);
        }

        /// <summary>For the test bed's log: the last hindrance this piece gave.</summary>
        public string LastSkillHitOther { get; private set; }

        /// <summary>The skill the last GiveCc on this piece named (0: none), as its S4Cc moment is raised (12-05 review).</summary>
        public int CcGivenSkill { get; private set; }

        public static string CcName(Cc4 kind) => kind switch
        {
            Cc4.Flop => "콰당!",
            Cc4.Dizzy => "헤롱헤롱",
            Cc4.Tired => "지침",
            Cc4.Heavy => "무거움",
            Cc4.BoundHop => "묶임",
            Cc4.BoundRoot => "묶임",
            Cc4.Pinned => "묶임",
            Cc4.Slippery => "미끌미끌",
            Cc4.Tiny => "쪼꼬미",
            Cc4.Flat => "납작이",
            Cc4.Frozen => "멈춤",
            _ => "",
        };

        /// <summary>It ends (and every PC hears so, unless <paramref name="quiet"/>: a new one is about to be told).</summary>
        void EndCc(bool tell = true)
        {
            if (ccLeft <= 0f && cc == Cc4.None) return;
            bool was = ccLeft > 0f;
            if (tell && !NetworkPuppet) StartCcGuard(cc);   // (PawnRushCcTuning.RepeatGuard; 0 by default)
            LeaveCcBody();
            ccLeft = 0f;
            cc = Cc4.None;
            ccUnder = Cc4.None;   // (R1034: one a freeze held goes with it - the water, a respawn's guard)
            if (tell && was && !NetworkPuppet) Fx(SkillFxKind.S4Cc, this, bodies[(int)BodyId.Head].position, Vector3.up, 0, 0f);
        }

        /// <summary>Every step (UpdateKitTwoStates; on the PC that drives this piece): the time runs out; the water or a
        /// respawn ends it.</summary>
        void UpdateCc(float dt)
        {
            TickCcGuard(dt);   // (PawnRushCcTuning.RepeatGuard)
            if (ccLeft <= 0f) return;
            ccPhase += dt;
            ccHopWait -= dt;
            if (!NetworkPuppet)
            {
                if (!CcClockHeld(dt)) ccLeft -= dt;   // (PawnRushCcTuning.PauseWhileDown: held while down; off by default)
                if (ccLeft <= 0f || Floating || skillGuardLeft > 0f)
                {
                    // R1034 (§4-4 rule 5): a freeze run out gives back what it came over (not the water's or a respawn's end).
                    if (cc == Cc4.Frozen && ccUnder != Cc4.None && ccLeft <= 0f && !Floating && skillGuardLeft <= 0f)
                    {
                        Thaw4();
                        return;
                    }
                    // A pin's band, run out: it springs back to where the pin went in.
                    bool snap = cc == Cc4.Pinned && ccLeft <= 0f && !Floating && State == PawnState.Active;
                    Vector3 home = ccAt;
                    EndCc();
                    if (snap && !FunPinEnd(home) && Flat(home - FeetPoint).magnitude > 0.4f) Launch(ArcTo4(FeetPoint, home, 0.7f, out _));   // (12-05 fun test: a rubber pin pops, RagdollPawn.FunNumbers.cs)
                    return;
                }
            }
            if (cc == Cc4.Tired)
            {
                if (stamina > 0f) stamina = 0f;
                Exhausted = true;
            }
            if (cc == Cc4.BoundRoot && State == PawnState.Active) HoldCcSpot(dt);
            if (cc == Cc4.Pinned && State == PawnState.Active) HoldCcLeash();
            if (cc == Cc4.Flat) HoldFlatTop();
        }

        // ---------------------------------------------------------------- 납작이 and 멈춤

        /// <summary>A standing piece's height and width as the flat drum is measured from (about a pawn's).</summary>
        const float FlatBaseTall = 1.6f, FlatBaseWide = 0.7f;

        /// <summary>A flattened piece's top, a floor anyone stands on: a box over its feet as high as it is drawn (the others
        /// pass through its real body meanwhile, so they meet the box and not an unseen head).</summary>
        void HoldFlatTop()
        {
            var s = CcParams;
            float high = Mathf.Max(0.15f, FlatBaseTall * (s != null ? s.flatHigh : 0.25f));
            float wide = Mathf.Max(0.4f, FlatBaseWide * (s != null ? s.flatWide : 1.5f));
            Vector3 at = new Vector3(bodies[0].position.x, FeetPoint.y + 0.02f, bodies[0].position.z);
            Quaternion rotation = Quaternion.LookRotation(FlatDir(facing), Vector3.up);
            if (flatTop == null)
            {
                flatTop = new GameObject("Flat top (납작이)");
                // A kinematic first MovePosition from world zero can launch a piece standing on this box.
                flatTop.transform.SetPositionAndRotation(at, rotation);
                var rb = flatTop.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                var box = flatTop.AddComponent<BoxCollider>();
                box.size = new Vector3(wide, high, wide);
                box.center = new Vector3(0f, high * 0.5f, 0f);
                IgnoreBody(box, true);
                foreach (var o in All)
                    if (o != null && o != this) IgnorePiece(o, true);
                return;
            }
            var body = flatTop.GetComponent<Rigidbody>();
            body.MovePosition(at);
            body.MoveRotation(rotation);
        }

        /// <summary>R1165: the box of this piece's own flat top (<see cref="HoldFlatTop"/>; only on the PC that drives it). To the
        /// others it is a floor; what looks for the floor under this piece goes past it.</summary>
        public bool IsOwnFlatTop(Collider c) => flatTop != null && c != null && c.gameObject == flatTop;

        /// <summary>Every step before anything else (RagdollPawn.FixedUpdate): a frozen piece keeps exactly its pose and
        /// place, and its clock runs; true while it is held (the step does nothing else).</summary>
        bool FrozenStep(float dt)
        {
            if (!(ccLeft > 0f && cc == Cc4.Frozen) || bodies == null) return false;
            // R1034 (skill priority §4-5, D10): frozen in this very step by a piece that stepped before it, it still makes
            // this step - what its own skill was to hit this moment lands too - and is held from the next.
            if (StruckThisStep4) return false;
            if (!frozenHeld)
            {
                int n = bodies.Length;
                frozenPos = new Vector3[n];
                frozenVel = new Vector3[n];
                frozenSpin = new Vector3[n];
                frozenRot = new Quaternion[n];
                for (int i = 0; i < n; i++)
                {
                    if (bodies[i] == null) continue;
                    frozenPos[i] = bodies[i].position;
                    frozenRot[i] = bodies[i].rotation;
                    frozenVel[i] = bodies[i].linearVelocity;
                    frozenSpin[i] = bodies[i].angularVelocity;
                }
                frozenHeld = true;
            }
            UpdateCc(dt);
            if (!(ccLeft > 0f && cc == Cc4.Frozen)) return false;
            DropFrozenKeys4();   // R1034 (skill priority §4-6): what is pressed meanwhile does not go off at the thaw
            if (rbPrinted)
            {
                RookPrintStep(dt);   // R1260: a rook's block presses it into the floor (RagdollPawn.RookBuild.cs)
                return true;
            }
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] == null) continue;
                bodies[i].position = frozenPos[i];
                bodies[i].rotation = frozenRot[i];
                bodies[i].linearVelocity = Vector3.zero;
                bodies[i].angularVelocity = Vector3.zero;
            }
            return true;
        }

        /// <summary>A hindrance's hold on the body let go: a frozen piece goes on as it was going, a flat one's top goes.</summary>
        void LeaveCcBody()
        {
            ReleaseFrozen4();
            if (flatTop != null)
            {
                foreach (var o in All)
                    if (o != null && o != this) IgnorePiece(o, false);
                Destroy(flatTop);
                flatTop = null;
            }
        }

        /// <summary>A frozen piece let go: it goes on as it was going (R1034: on its own, for a thaw that gives back a flat
        /// piece's state with its top).</summary>
        void ReleaseFrozen4()
        {
            if (rbPrinted)
            {
                frozenHeld = false;
                RookPrintOut();   // R1260: out of the floor
                return;
            }
            if (!frozenHeld) return;
            frozenHeld = false;
            if (bodies != null && frozenVel != null)
                for (int i = 0; i < bodies.Length && i < frozenVel.Length; i++)
                {
                    if (bodies[i] == null) continue;
                    bodies[i].linearVelocity = frozenVel[i];
                    bodies[i].angularVelocity = frozenSpin[i];
                }
        }

        /// <summary>On a pin's band: free inside its length, pulled back past it (harder the farther).</summary>
        void HoldCcLeash()
        {
            if (FunPinLeash()) return;   // (12-05 fun test: 175's rubber pin snaps back, RagdollPawn.FunNumbers.cs)
            float r = CcParams != null ? Mathf.Max(0.3f, CcParams.pinLeash) : 2f;
            Vector3 off = Flat(bodies[0].position - ccAt);
            float d = off.magnitude;
            if (d <= r) return;
            Vector3 back = -off / d;
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            float outward = Mathf.Max(0f, -Vector3.Dot(own, back));
            AddVelocity(back * (outward + Mathf.Min(4f, (d - r) * 6f)));
        }

        /// <summary>Stuck where it was caught: pulled back there, standing (as the R138 rope holds).</summary>
        void HoldCcSpot(float dt)
        {
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            Vector3 want = Vector3.ClampMagnitude(Flat(ccAt - bodies[0].position) * 8f, 2f);
            AddVelocity(want - own);
        }

        /// <summary>Before the run (PreSkills): what the hindrance does to the keys.</summary>
        void CcKeys()
        {
            if (ccLeft <= 0f) return;
            var s = CcParams;
            switch (cc)
            {
                case Cc4.Dizzy:
                    if (input.move.sqrMagnitude > 0.01f)
                    {
                        float period = s != null ? Mathf.Max(0.2f, s.ccDizzyPeriod) : 1.2f;
                        float angle = PawnRushCcTuning.Angle(Cc4.Dizzy, s != null ? s.ccDizzyAngle : 35f) * Mathf.Sin(ccPhase * Mathf.PI * 2f / period);
                        input.move = Quaternion.AngleAxis(angle, Vector3.up) * input.move;
                    }
                    break;
                case Cc4.Tired:
                    input.sprint = false;
                    input.shove = false;     // no dive
                    input.shoveHeld = false;
                    break;
                case Cc4.BoundHop:
                {
                    // Legs tied: it goes only by hops, the jump key's, the way the move keys say (or the way it faces).
                    Vector3 way = Flat(input.move).sqrMagnitude > 0.01f ? Flat(input.move).normalized : FlatDir(facing);
                    if (input.jump && ccHopWait <= 0f && Grounded && State == PawnState.Active)
                    {
                        float g = Mathf.Max(0.01f, -Physics.gravity.y);
                        float up = 2.6f, air = 2f * up / g;
                        float dist = PawnRushCcTuning.HopDist(s != null ? s.ccHopDist : 1.2f);
                        Launch(way * (dist / air) + Vector3.up * up);
                        ccHopWait = PawnRushCcTuning.HopEvery(s != null ? s.ccHopEvery : 0.5f);
                        Fx(SkillFxKind.S4Hop, this, FeetPoint, way, 0, 0f);
                    }
                    input.move = Vector3.zero;
                    input.jump = false;
                    input.sprint = false;
                    break;
                }
                case Cc4.BoundRoot:
                    input.move = Vector3.zero;
                    input.jump = false;
                    input.sprint = false;
                    break;
                case Cc4.Flat:
                    // Five presses of the jump key pop it back (each one a little hop, 30% high).
                    if (input.jump && !NetworkPuppet)
                    {
                        flatPresses++;
                        int need = s != null ? Mathf.Max(1, s.flatPresses) : 5;
                        Fx(SkillFxKind.S4Flat, this, FeetPoint, FlatDir(facing), Mathf.Min(flatPresses, need), need);
                        if (flatPresses >= need)
                        {
                            EndCc();
                            input.jump = false;
                        }
                    }
                    input.sprint = false;
                    input.shove = false;
                    input.shoveHeld = false;
                    break;
                case Cc4.Frozen:
                    input = default(PawnInput);
                    break;
            }
        }

        /// <summary>The run's top speed under the hindrance (SkillMoveScale).</summary>
        float CcMoveScale
        {
            get
            {
                if (ccLeft <= 0f) return 1f;
                var s = CcParams;
                return PawnRushCcTuning.Felt(cc, cc switch   // (PawnRushCcTuning: ×1 by default)
                {
                    Cc4.Heavy => s != null ? s.ccHeavyMove : 0.6f,
                    Cc4.Tiny => !ChessFight.Network.PawnRushFunTest.On ? PawnRushSkillParams.BaseTinyMove : (s != null ? s.ccTinyMove : 0.7f),
                    Cc4.Flat => s != null ? s.flatMove : 0.7f,
                    _ => 1f,
                }) * (cc == Cc4.Tired ? PawnRushCcTuning.TiredRunScale : 1f);   // (지침's run: 1 by default)
            }
        }

        /// <summary>How high its jumps go under the hindrance (SkillJumpScale).</summary>
        float CcJumpScale
        {
            get
            {
                if (ccLeft <= 0f) return 1f;
                var s = CcParams;
                return PawnRushCcTuning.Felt(cc, cc switch   // (PawnRushCcTuning: ×1 by default)
                {
                    Cc4.Tired => s != null ? s.ccTiredJump : 0.6f,
                    Cc4.Heavy => s != null ? s.ccHeavyJump : 0.5f,
                    Cc4.Tiny => !ChessFight.Network.PawnRushFunTest.On ? PawnRushSkillParams.BaseTinyJump : (s != null ? s.ccTinyJump : 0.6f),
                    Cc4.Flat => s != null ? s.flatJump : 0.3f,
                    _ => 1f,
                });
            }
        }

        /// <summary>How far pushes take it under the hindrance (PushScale).</summary>
        float CcPushScale
        {
            get
            {
                if (ccLeft <= 0f) return 1f;
                var s = CcParams;
                return PawnRushCcTuning.Felt(cc, cc switch   // (PawnRushCcTuning: ×1 by default)
                {
                    Cc4.Dizzy => s != null ? s.ccDizzyPush : 1.5f,
                    Cc4.Heavy => s != null ? s.ccHeavyPush : 0.5f,
                    Cc4.Tiny => s != null ? s.ccTinyPush : 2f,
                    _ => 1f,
                });
            }
        }

        /// <summary>How much speeding up, stopping and turning take (the run's acceleration): slippery feet.</summary>
        float CcAccelScale => ccLeft > 0f && cc == Cc4.Slippery ? PawnRushCcTuning.Felt(Cc4.Slippery, CcParams != null ? Mathf.Clamp(CcParams.ccSlipAccel, 0.02f, 1f) : 0.2f) : 1f;

        /// <summary>Gone with the skills' states (a reset, a respawn): every PC hears it ended (its look stops).</summary>
        void ClearCc()
        {
            bool had = ccLeft > 0f;
            LeaveCcBody();
            ccLeft = 0f;
            cc = Cc4.None;
            ccUnder = Cc4.None;   // (R1034: one a freeze held)
            ccGuardLeft = 0f;   // (PawnRushCcTuning: a respawn starts clear)
            ResetCcClock();
            if (had && !NetworkPuppet && bodies != null && bodies.Length > 0 && bodies[0] != null)
                Fx(SkillFxKind.S4Cc, this, bodies[0].position, Vector3.up, 0, 0f);
        }

        // ---------------------------------------------------------------- over the network (RagdollPawn.SkillNet.cs)

        // Flags3 bits 2-5 (1 and 2 are light and heavy): the hindrance's kind.
        const int NetCcShift = 2, NetCcMask = 15;

        bool CcNetBusy => ccLeft > 0f;

        void CaptureCcNet(ref SkillWireState s)
        {
            if (ccLeft > 0f) s.Flags3 |= (byte)(((int)cc & NetCcMask) << NetCcShift);
        }

        void ApplyCcNet(in SkillWireState s)
        {
            var kind = (Cc4)((s.Flags3 >> NetCcShift) & NetCcMask);
            if (kind == Cc4.None)
            {
                if (ccLeft > 0f) LeaveCcBody();
                ccLeft = 0f;
                cc = Cc4.None;
                flatPresses = 0;
                return;
            }
            if (cc != kind || ccLeft <= 0f)
            {
                if (ccLeft > 0f) LeaveCcBody();
                if (kind == Cc4.Flat && cc != Cc4.Frozen) flatPresses = 0;   // (R1138: one a 멈춤 held goes on from its presses, Thaw4)
                cc = kind;
                ccPhase = 0f;
                ccLeft = ccTotal = 3f;   // (this PC's own count until the host's state says it is over)
                ccAt = bodies[0].position;
            }
        }

        void AdvanceCcView(float dt)
        {
            if (ccLeft > 0f)
            {
                ccLeft = Mathf.Max(0.05f, ccLeft - dt);
                ccPhase += dt;
            }
        }
    }
}
