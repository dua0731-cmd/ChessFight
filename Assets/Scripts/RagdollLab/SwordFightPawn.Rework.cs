using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>JY-sword-rework: what kind of hit a knockdown was, for the hurt meter's gain (SwordTune.Hurt*).</summary>
    public enum SwordHurtKind : byte { Sword, Charge1, Charge2, Skill, Edge, Ult, Board }

    /// <summary>R1049 (the skill priority rules, Docs/Skills/SWORD_FIGHT_SKILL_PRIORITY_v0.1.md): what a blow through the
    /// door did. Landed: floored and thrown, as before. Held: its target is in the active part of a skill of a higher
    /// tier (E over F over the sword) - not floored, not thrown, hurt all the same. Bounced: its target drives its
    /// ultimate - nothing at all.</summary>
    public enum SwordLanding : byte { Landed, Held, Bounced }

    // JY-sword-rework (2026-12-05, Core/SwordVariants.cs): the new versions' side of the sword fighter - the hurt meter, the
    // one door every Sword Fight knockdown goes through, and the charged cut (Expansion v0.1 "차지 공격": hold the click
    // through a cut, let go for the piece's own strong cut). It all runs where the fight is simulated (the host, offline);
    // a client sees the meter in the match text, the charge as the host's poses plus its moments (SfFxKind.Charge*, drawn
    // by SwordFightPawn.ChargeFx.cs). Classic reaches nothing here but the door's first line: main's TakeHit.
    public sealed partial class SwordFightPawn
    {
        /// <summary>The hurt meter, 0..100 (the Hurt switch; the host's number, a client shows the match text's).</summary>
        public float Hurt { get; private set; }
        /// <summary>The charged cut: the level reached while the click is held (0 none, 1, 2).</summary>
        public int ChargeLevel { get; private set; }
        /// <summary>The click is held past a cut and the charge is building (the walk is slowed).</summary>
        public bool Charging { get; private set; }

        // ---------------------------------------------------------------- the hurt meter and the door

        // Seconds since this piece was last hit (HurtFade), and what follow-up hits have added to the knockdown it is in
        // (DownDelay's cap is per knockdown).
        float sinceHurt, downGranted;
        // 연계 베기 (Combo, 2026-12-29): seconds since a skill last landed on this piece, -1 with none waiting for its cut.
        float sinceSkill = -1f;
        /// <summary>연계 베기: a skill has just landed on this piece and the next cut on it throws further (the host's).</summary>
        public bool ComboOpen => sinceSkill >= 0f && SwordRework.Combo(SwordReworkNow.Settings, sinceSkill) > 1f;

        /// <summary>
        /// Every Sword Fight knockdown goes through here (the click cut, the skills, the ultimates, the floor, the board's
        /// moves): <paramref name="push"/> as RagdollPawn.TakeHit takes it (SameFall already applied). In Classic it is
        /// exactly <c>target.TakeHit(push, seconds, stamina, drop)</c>. In the new versions it reads and fills the target's
        /// hurt meter (Sway, SlowRise, DownDelay) and the ultimate gauges of both pieces (UltGauge).
        /// <paramref name="by"/> may be null (the board, the floor). R1049: it answers what the blow did (the priority
        /// rules: <see cref="SwordLanding"/>).
        /// </summary>
        public static SwordLanding Down(RagdollPawn target, Vector3 push, float seconds, float stamina, bool drop, SwordHurtKind kind, SwordFightSkills by)
        {
            if (target == null) return SwordLanding.Bounced;
            // Classic, outside a match, a machine that only sees the fight: main's call and nothing else.
            if (!SwordReworkNow.On || target.NetworkPuppet) { target.TakeHit(push, seconds, stamina, drop); return SwordLanding.Landed; }
            var fighter = target.GetComponent<SwordFightPawn>();
            if (fighter == null || fighter.Pawn == null) { target.TakeHit(push, seconds, stamina, drop); return SwordLanding.Landed; }
            // 2026-12-06 (RushUlt): a piece driving its Pawn Rush ultimate is not knocked down (a fall still counts).
            if (fighter.Skills != null && fighter.Skills.RushDriving) return SwordLanding.Bounced;
            // R1049 (D5): the active part of its own skill holds against a blow of a lower tier - hurt, not floored.
            if (fighter.Skills != null && TierOf(kind) < fighter.Skills.HoldTier)
            {
                fighter.ReworkHeld(kind, by);
                return SwordLanding.Held;
            }
            fighter.ReworkHit(push, seconds, stamina, drop, kind, by);
            return SwordLanding.Landed;
        }

        /// <summary>R1049: the priority rules run (every new version; Classic strikes as it did).</summary>
        public static bool PriorityOn => SwordReworkNow.On;

        /// <summary>R1049: a blow's tier on the ladder - the sword 0 (a cut, a charged cut), an F skill 1, an edge skill 2.
        /// An ultimate is above them, and the floor (a collapse, an erased square, the board's own pieces) is outside the
        /// ladder: nothing holds against either.</summary>
        static int TierOf(SwordHurtKind kind)
        {
            switch (kind)
            {
                case SwordHurtKind.Sword: case SwordHurtKind.Charge1: case SwordHurtKind.Charge2: return 0;
                case SwordHurtKind.Skill: return 1;
                case SwordHurtKind.Edge: return 2;
                default: return 3;
            }
        }

        /// <summary>R1049 (D5): a blow this piece's running skill held against. It is not floored and not thrown; its
        /// hurt meter and both ultimate gauges gain as for a blow that landed.</summary>
        void ReworkHeld(SwordHurtKind kind, SwordFightSkills by)
        {
            var s = SwordReworkNow.Settings;
            var tune = SwordReworkNow.Tune;
            if (s.Has(SwordFeature.Hurt))
            {
                Hurt = SwordRework.Hurt(Hurt, Gain(tune, kind));
                sinceHurt = 0f;
            }
            if (s.Has(SwordFeature.UltGauge))
            {
                if (by != null && by.Pawn != null && by.Pawn.Team != Pawn.Team) by.AddUlt(tune.UltPerHit);
                if (Skills != null) Skills.AddUlt(tune.UltPerHurt);
            }
        }

        /// <summary>R1049 (D5): the flash of a hit on a piece that held against it (every screen, as a cut's).</summary>
        internal void HeldFlash(SwordFightPawn by) => FlashHit(CutFlash, by);

        void ReworkHit(Vector3 push, float seconds, float stamina, bool drop, SwordHurtKind kind, SwordFightSkills by)
        {
            var s = SwordReworkNow.Settings;
            var tune = SwordReworkNow.Tune;
            // A hit calls a charge off (a cut's victim is stopped by its cutter anyway; the board and the floor stop nobody).
            if (Charging) CancelCharge();
            bool hurtOn = s.Has(SwordFeature.Hurt);
            float before = Hurt;
            // Sway: the more hurt, the further (by the meter before this hit).
            if (hurtOn) push *= SwordRework.Fly(s, before);
            // 연계 베기: the cut after a skill's hit, once (the switch off, no skill before it, too late: times 1).
            float combo = kind == SwordHurtKind.Sword ? SwordRework.Combo(s, sinceSkill) : 1f;
            push *= combo;
            // 2026-12-29 (개편판, SwordVariant.Trio): the knockdown's two rules no longer wait for the hurt meter - a version
            // without the meter still keeps a downed piece's count (DownDelay). Every version before it has the meter
            // wherever it has either rule, so they play as they did.
            float left = Pawn.KnockdownLeft;
            // DownDelay: a piece already down keeps what it still owes and gains a little, up to the knockdown's cap -
            // instead of a fresh count every hit (so rolling a downed piece to the edge still works, but not for ever).
            if (left > 0f && s.Has(SwordFeature.DownDelay)) seconds = SwordRework.DownAgain(s, left, seconds, ref downGranted);
            else
            {
                // SlowRise: a fresh knockdown lasts longer the more hurt the piece is (the blow's own seconds without it).
                if (hurtOn) seconds = SwordRework.Down(s, before, seconds);
                downGranted = 0f;
            }
            Pawn.TakeHit(push, seconds, stamina, drop);
            if (seconds <= 0f && push.sqrMagnitude <= 1e-4f) return;   // nothing landed
            // (Every screen shows that cut: a moment like the skills', SwordFightSkills.Third.cs.)
            if (combo > 1f && by != null) by.RaiseCombo(Pawn, push);
            // 연계 베기: a skill's hit opens the window, a cut closes it (an ultimate, the board and the floor leave it).
            if (kind == SwordHurtKind.Skill || kind == SwordHurtKind.Edge) sinceSkill = s.Has(SwordFeature.Combo) ? 0f : -1f;
            else if (kind == SwordHurtKind.Sword) sinceSkill = -1f;
            if (hurtOn)
            {
                Hurt = SwordRework.Hurt(Hurt, Gain(tune, kind));
                sinceHurt = 0f;
            }
            if (s.Has(SwordFeature.UltGauge))
            {
                if (by != null && by.Pawn != null && by.Pawn.Team != Pawn.Team) by.AddUlt(tune.UltPerHit);
                if (Skills != null) Skills.AddUlt(tune.UltPerHurt);
            }
        }

        static float Gain(SwordTune t, SwordHurtKind kind)
        {
            switch (kind)
            {
                case SwordHurtKind.Charge1: return t.HurtCharge1;
                case SwordHurtKind.Charge2: return t.HurtCharge2;
                case SwordHurtKind.Skill: return t.HurtSkill;
                case SwordHurtKind.Edge: return t.HurtEdge;
                case SwordHurtKind.Ult: return t.HurtUlt;
                case SwordHurtKind.Board: return t.HurtBoard;
                default: return t.HurtSword;
            }
        }

        /// <summary>The new versions' step where the fight is run (FixedUpdate, alive): the meter fading while the piece is
        /// left alone (HurtFade), the bishop's charged wave flying.</summary>
        void StepRework(float dt)
        {
            var s = SwordReworkNow.Settings;
            var t = SwordReworkNow.Tune;
            sinceHurt += dt;
            if (sinceSkill >= 0f && (sinceSkill += dt) > t.ComboWindow) sinceSkill = -1f;
            if (Hurt > 0f && s.Has(SwordFeature.Hurt) && s.Has(SwordFeature.HurtFade) && sinceHurt >= t.FadeAfter)
                Hurt = Mathf.Max(0f, Hurt - t.FadeRate * dt);
            if (waveOn) StepWave(dt);
        }

        /// <summary>A fall or a new round (Respawn, Eliminate): the meter empty, no charge, nothing flying.</summary>
        void ClearRework()
        {
            Hurt = 0f; sinceHurt = 0f; downGranted = 0f; sinceSkill = -1f;
            Charging = false; ChargeLevel = 0; chargeAge = 0f; chargeRaise = 0f; chargedCut = 0; chargedHits = 0;
            chargeHeld = chargeWait = false; shapeDone = false;
            waveOn = false; waveHit.Clear();
            glowLevel = -1; glowOddSince = -1f;
        }

        /// <summary>This PC took over as host (SwordFightMatch.TakeOver): the meter as the old host last sent it (the match
        /// text's), its fade starting afresh. The meter lived only on the old host's PC (review #3).</summary>
        internal void AdoptHurt(float h)
        {
            Hurt = Mathf.Clamp(h, 0f, 100f);
            sinceHurt = 0f; downGranted = 0f;
        }

        // ---------------------------------------------------------------- the charged cut (Expansion)

        // How long the click has been held since the blade went through; how far the sword is in the charge's raised pose
        // (0..1: eased in while charging and, after a charge let go at level 0, out again through the cut's recovery);
        // the charged cut running (its level; 0 = a plain click cut), how many pieces its blade caught (it bites only in
        // the first) and whether its piece's shape went off; and whether the click that started this cut is still held.
        float chargeAge, chargeRaise;
        /// <summary>R1114: the charged cut's button (the right click) held now, as SetInput last had it; and one held since a
        /// skill ran, waiting to be let go.</summary>
        bool chargeHeld, chargeWait;
        int chargedCut, chargedHits;
        bool shapeDone;

        /// <summary>Seconds the sword takes into the charge's pose and back out of it; how fast (degrees a second) the
        /// charged cut's way follows the aim while charging.</summary>
        const float ChargeRaiseTime = .16f, ChargeLowerTime = .2f, ChargeTurnRate = 240f;
        /// <summary>A click cut's throw (CutPush: m/s along the ground) and knockdown (s), which a charged cut multiplies.</summary>
        const float CutSpeed = 2.3f, CutDown = .65f;
        /// <summary>The pieces' charged shapes (metres): the rook's slam (a shockwave this far ahead and this wide), the
        /// queen's fan (a sword wave thrown this far, QueenFanHalf degrees either side of the way), the knight's spin, the
        /// king's shout (smaller push, longer knockdown), the bishop's wave (this long, bending onto the board's nearest
        /// diagonal after the first BishopBend, at this speed).
        /// JY-sword-rework (round5 intent-6): the queen's 왕관참 is JY's plan's "넓은 부채꼴 검기를 날림", a wide fan; it was
        /// a 1.2 m-wide thrust line of the same reach, which missed a foe standing more than 0.6 m off the line.</summary>
        const float RookSlamReach = 3f, RookSlamHalf = 1.3f, QueenFanReach = 4.5f, QueenFanHalf = 50f,
            KnightSpinRadius = 2.3f, KingShoutRadius = 3f, KingShoutPush = .6f, KingShoutDown = 1.5f,
            BishopWaveLength = 5f, BishopBend = 2f, BishopWaveSpeed = 12f, BishopWaveHalf = .7f;

        bool SkillBusy => Skills != null && (Skills.Stage != SfStage.None || Skills.EdgeStage != SfEdge.None || Skills.UltActive || Skills.ThirdStage != SfThird.None);

        /// <summary>What the piece is given to walk with while charging: ChargeMove of it, no sprint, no jump (SetInput,
        /// after the skills' own filter).</summary>
        PawnInput ChargeWalk(PawnInput raw)
        {
            raw.move *= SwordReworkNow.Tune.ChargeMove;
            raw.sprint = false;
            raw.jump = false;
            return raw;
        }

        /// <summary>R1114 (user 12-18: "우클릭 꾹 누르기로 바꿔주고"): the right click held starts the charge - at once from
        /// rest, or as a cut's blade has gone through (the cut waits there, its recovery the charge's raise). It was the left
        /// click held on through the cut it started. StepClickSwing asks on every step with the right click held.</summary>
        void TryBeginCharge()
        {
            if (Charging || chargedCut != 0 || inputBuffer > 0f || (Attacking && SwingAge < windup + style.Active)) return;
            if (SwordFightGame.InputLocked || SkillBusy || Pawn.State != PawnState.Active) return;
            if (!Attacking)
            {
                // From rest: the way it will go is where the player looks, the body unturned.
                Vector3 want = requestedAim; want.y = 0f;
                swingDirection = want.sqrMagnitude > .01f ? want.normalized : FlatWay(Pawn.Facing);
                fromBody = 0f; pull = 0f;
                Pawn.BodyTurn = 0f;
            }
            Charging = true; ChargeLevel = 0; chargeAge = 0f;
            Skills?.RaiseRework(SfFxKind.ChargeStart, null, Hand.position, FlatWay(swingDirection), 0f, 0);
        }

        /// <summary>One step of a charge (StepClickSwing, the piece standing): the levels, the aim, the let-go.</summary>
        void StepCharge(float dt)
        {
            // A skill, the countdown or the result, or the switch turned off: called off (a release only counts from a
            // click the player let go).
            if (SwordFightGame.InputLocked || SkillBusy || !SwordReworkNow.Has(SwordFeature.Charge)) { CancelCharge(); return; }
            var t = SwordReworkNow.Tune;
            chargeAge += dt;
            chargeRaise = Mathf.MoveTowards(chargeRaise, 1f, dt / ChargeRaiseTime);
            // The way the charged cut will go follows the aim (slower than a cut's windup), and the body turns to it.
            Vector3 want = requestedAim; want.y = 0f;
            if (want.sqrMagnitude > .01f) swingDirection = TurnFlat(FlatWay(swingDirection), want.normalized, ChargeTurnRate * dt);
            Pawn.FaceHold = swingDirection;
            Pawn.FaceHoldRate = FaceTurnRate * .5f;
            // The cut's own body turn handed back as the sword comes up.
            Pawn.BodyTurn = Mathf.Lerp(SwingPhase(fromBody, style.BodyUp, style.BodyThrough), 0f, Smooth(chargeRaise));
            int level = chargeAge >= t.Charge2 ? 2 : chargeAge >= t.Charge1 ? 1 : 0;
            if (level > ChargeLevel)
            {
                ChargeLevel = level;
                Skills?.RaiseRework(SfFxKind.ChargeLevel, null, Hand.position, swingDirection, 0f, level);
            }
            if (!chargeHeld)
            {
                if (ChargeLevel >= 1) ReleaseCharge();
                else CancelCharge();   // let go too soon: nothing, the cut's recovery goes on
                return;
            }
            if (chargeAge >= t.ChargeHold) ReleaseCharge();   // held too long: it goes by itself
        }

        /// <summary>The charge called off with nothing let go (a hit, a skill, let go at level 0): its moment tells every
        /// screen the glow is over (ChargeRelease at level 0).</summary>
        void CancelCharge()
        {
            if (!Charging) return;
            Charging = false; ChargeLevel = 0;
            Skills?.RaiseRework(SfFxKind.ChargeRelease, null, FeetOf(Pawn), FlatWay(swingDirection), 0f, 0);
        }

        /// <summary>CancelClickSwing (a knockdown, StopCombat, a parry): the charge and a charged cut are over.</summary>
        void DropCharge()
        {
            CancelCharge();
            // A charged cut stopped before its shape went: the glow ends on every screen all the same.
            if (chargedCut != 0 && !shapeDone) Skills?.RaiseRework(SfFxKind.ChargeRelease, null, FeetOf(Pawn), FlatWay(swingDirection), 0f, 0);
            chargeRaise = 0f; chargedCut = 0; chargedHits = 0; shapeDone = false;
        }

        /// <summary>Let go at level 1 or 2 (or held past ChargeHold): the piece's charged cut starts from the raised sword,
        /// as a chained cut winds up from where the last one ended. Its blade sweeps as a cut's does (DetectClickHit, with
        /// the charged numbers) and its piece's shape goes off as the blade starts (ChargeShape).</summary>
        void ReleaseCharge()
        {
            int level = Mathf.Clamp(ChargeLevel, 1, 2);
            Vector3 lineNow = Attacking ? SwingLine(SwingAge) : IdleLine();
            if (chargeRaise > 0f) lineNow = ChargeBlend(lineNow);
            fromLine = BodyLocal(lineNow);
            fromArm = BodyLocal(ArmLine(ClickBladeDirection()));
            ChestChannels(out fromLean, out fromTwist, out fromRoll);
            fromBody = Pawn.BodyTurn;
            Charging = false; ChargeLevel = 0; chargeRaise = 0f;
            chargedCut = level; chargedHits = 0; shapeDone = false;
            chargeWait = true;   // R1114: the same hold does not charge again after the charged cut
            style = ChargedStyle(Pawn.Piece);
            windup = style.Windup;
            ComboStep = 0; comboPiece = (int)Pawn.Piece;
            SwingAge = 0f; Swings++; inputBuffer = 0f; Protection = 0f;
            hitThisSwing.Clear(); wasActive = false; pull = 0f; biteLeft = 0f; snapping = false; snapSaved = 0f;
        }

        /// <summary>The cut's line <paramref name="line"/> taken toward the charge's raised sword, as far as it is raised.</summary>
        Vector3 ChargeBlend(Vector3 line) => Vector3.Slerp(line, ChargeLine(), Smooth(chargeRaise));

        /// <summary>The raised sword of a charge, per piece (the body's frame: x to the sword hand, y up, z ahead): the
        /// rook's high over his head and back for the slam, the queen's held out level to her sword side for her wide
        /// slash, the knight's out low to the side for his spin, the king's straight up, the bishop's raised out to the
        /// side, the pawn's over its shoulder.</summary>
        Vector3 ChargeLine()
        {
            Vector3 local;
            switch (Pawn.Piece)
            {
                case PieceKind.Rook: local = new Vector3(.15f, 1f, -.55f); break;
                // JY-sword-rework (round5 intent-6): out to the side, where her fan's slash starts (it was drawn back for a thrust).
                case PieceKind.Queen: local = new Vector3(1f, .2f, -.35f); break;
                case PieceKind.Knight: local = new Vector3(1f, .05f, -.45f); break;
                case PieceKind.King: local = new Vector3(.1f, 1f, .1f); break;
                case PieceKind.Bishop: local = new Vector3(.75f, .7f, -.25f); break;
                default: local = new Vector3(.35f, 1f, -.35f); break;
            }
            return BodyWorld(local.normalized).normalized;
        }

        /// <summary>The chest wound up for the charge (leaning back, turned toward the sword hand), eased in with the sword.</summary>
        void ChargeChest(ref float lean, ref float twist, ref float roll)
        {
            float k = Smooth(chargeRaise);
            lean = Mathf.Lerp(lean, -8f, k);
            twist = Mathf.Lerp(twist, Pawn.Piece == PieceKind.Knight ? 40f : 25f, k);
            roll = Mathf.Lerp(roll, 0f, k);
        }

        static Vector3 FlatWay(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        static Vector3 FeetOf(RagdollPawn p)
        {
            Vector3 h = p.Hips.position;
            return new Vector3(h.x, h.y - p.standHeight, h.z);
        }

        // The pieces' charged cuts (the motion; the shape is ChargeShape). New styles beside the click cut's own, which is
        // never changed (Classic's QueenSwing): the sword starts raised, so every windup is short.
        static readonly SwingStyle PawnCharged = new SwingStyle
        {
            Windup = .08f, Active = .17f, Recovery = .40f,
            Keys = Arc(new Vector3(.6f, 1f, 0f), 110f, -70f, 8), TwistUp = 20f, TwistThrough = -25f, LeanIn = 16f, LeanBack = -6f,
            BodyUp = 0f, BodyThrough = -50f,
        };
        static readonly SwingStyle RookCharged = new SwingStyle
        {
            // 파쇄검: straight down from high over the head into the floor ahead, both hands, a snapping chop.
            Windup = .08f, Active = .16f, Recovery = .50f,
            Keys = Arc(new Vector3(.15f, 1f, 0f), 120f, -35f, 8), TwistUp = 5f, TwistThrough = 0f, LeanIn = 22f, LeanBack = -10f,
            Snap = true, TwoHands = true,
        };
        static readonly SwingStyle QueenCharged = new SwingStyle
        {
            // 왕관참: one wide flat slash from the sword held out at her side right across her front to the far side, the
            // body turning through it - the sweep that throws the fan (ChargeShape's ShapeFan). JY-sword-rework (round5
            // intent-6): it was a thrust (the arm drawn back, then driven out along the blade).
            Windup = .08f, Active = .16f, Recovery = .45f,
            Keys = Arc(new Vector3(1f, .12f, 0f), 85f, -85f, 10), TwistUp = 30f, TwistThrough = -30f, LeanIn = 12f, LeanBack = -5f,
            BodyUp = 20f, BodyThrough = -50f,
        };
        static readonly SwingStyle KnightCharged = new SwingStyle
        {
            // 회오리 베기: a wide flat sweep most of the way round (the spin's own reach is ChargeShape's ring).
            Windup = .07f, Active = .22f, Recovery = .45f,
            Keys = Arc(new Vector3(1f, -.1f, 0f), 110f, -190f, 12), TwistUp = 30f, TwistThrough = -30f, LeanIn = 8f, LeanBack = -4f,
            BodyUp = 25f, BodyThrough = -60f,
        };
        static readonly SwingStyle BishopCharged = new SwingStyle
        {
            // 굴절 마탄: a flat rising slash that lets the wave go.
            Windup = .08f, Active = .16f, Recovery = .42f,
            Keys = Arc(new Vector3(.9f, .45f, 0f), 95f, -70f, 8), TwistUp = 18f, TwistThrough = -22f, LeanIn = 12f, LeanBack = -5f,
            BodyThrough = -35f,
        };
        static readonly SwingStyle KingCharged = new SwingStyle
        {
            // 왕의 호령: the raised sword brought down and planted before him with both hands as he shouts.
            Windup = .10f, Active = .14f, Recovery = .55f,
            Keys = Arc(new Vector3(0f, 1f, 0f), 88f, -25f, 6), TwistUp = 0f, TwistThrough = 0f, LeanIn = 18f, LeanBack = -8f,
            Snap = true, TwoHands = true,
        };

        static SwingStyle ChargedStyle(PieceKind piece) => piece switch
        {
            PieceKind.Rook => RookCharged,
            PieceKind.Queen => QueenCharged,
            PieceKind.Knight => KnightCharged,
            PieceKind.Bishop => BishopCharged,
            PieceKind.King => KingCharged,
            _ => PawnCharged,
        };

        /// <summary>How far a piece's charged shape reaches (the ChargeRelease moment's size: the pictures draw it).</summary>
        internal static float ShapeReach(PieceKind piece) => piece switch
        {
            PieceKind.Rook => RookSlamReach,
            PieceKind.Queen => QueenFanReach,
            PieceKind.Knight => KnightSpinRadius,
            PieceKind.King => KingShoutRadius,
            PieceKind.Bishop => BishopWaveLength,
            _ => 1f,
        };

        /// <summary>A click cut's hit, the new versions (DetectClickHit): a charged cut's push and knockdown, and the upper
        /// body's extra thrown as far as the door will throw the push (Sway reads the meter before this hit fills it).</summary>
        void ReworkCut(SwordFightPawn victim, ref Vector3 push, ref Vector3 topple, ref float down)
        {
            var t = SwordReworkNow.Tune;
            if (chargedCut > 0)
            {
                float k = chargedCut >= 2 ? t.ChargePush2 : t.ChargePush1;
                push *= k;
                topple *= k;
                down *= chargedCut >= 2 ? t.ChargeDown2 : t.ChargeDown1;
            }
            topple *= SwordRework.Fly(SwordReworkNow.Settings, victim.Hurt);
        }

        SwordHurtKind CutKind => chargedCut >= 2 ? SwordHurtKind.Charge2 : chargedCut == 1 ? SwordHurtKind.Charge1 : SwordHurtKind.Sword;

        /// <summary>The charged cut's blade has started (StepClickSwing): its piece's own shape goes off once - the rook's
        /// shockwave, the queen's fan, the knight's spin, the king's shout ring, the bishop's wave (the pawn's is its blade
        /// alone) - and its moment tells every screen (ChargeRelease: at the feet, the way, the reach, the level).</summary>
        void ChargeShape()
        {
            shapeDone = true;
            int level = chargedCut;
            var t = SwordReworkNow.Tune;
            float pushK = level >= 2 ? t.ChargePush2 : t.ChargePush1, downK = level >= 2 ? t.ChargeDown2 : t.ChargeDown1;
            Vector3 way = FlatWay(swingDirection), from = Pawn.Hips.position;
            var piece = Pawn.Piece;
            Skills?.RaiseRework(SfFxKind.ChargeRelease, null, FeetOf(Pawn), way, ShapeReach(piece), level);
            switch (piece)
            {
                case PieceKind.Rook: ShapeLine(from, way, RookSlamReach, RookSlamHalf, pushK, downK, 1f, level); break;
                case PieceKind.Queen: ShapeFan(from, way, QueenFanReach, QueenFanHalf, pushK, downK, .6f, level); break;
                case PieceKind.Knight: ShapeRing(from, way, KnightSpinRadius, pushK, downK, .7f, level); break;
                case PieceKind.King: ShapeRing(from, way, KingShoutRadius, pushK * KingShoutPush, downK * KingShoutDown, .9f, level); break;
                case PieceKind.Bishop: StartWave(from, way, level); break;
            }
        }

        // 2026-12-06 (RushUlt): one driving its ultimate is not hit. R1049 (D1): under the priority rules it is still met -
        // the charged cut rings off it (ChargedHit).
        bool Foe(SwordFightPawn f) =>
            f != null && f != this && f.Pawn != null && f.Alive && f.Protection <= 0f && f.Pawn.Team != Pawn.Team
            && (PriorityOn || !(f.Skills != null && f.Skills.RushDriving));

        /// <summary>Foes on a strip of floor ahead (within <paramref name="half"/> of the line, up to <paramref name="reach"/>),
        /// thrown along it.</summary>
        void ShapeLine(Vector3 from, Vector3 way, float reach, float half, float pushK, float downK, float lift, int level)
        {
            for (int i = 0; i < everyone.Count; i++)
            {
                var f = everyone[i];
                if (!Foe(f)) continue;
                Vector3 d = f.Pawn.Hips.position - from;
                if (Mathf.Abs(d.y) > 1.4f) continue;
                d.y = 0f;
                float along = Vector3.Dot(d, way);
                if (along < -.3f || along > reach || (d - way * along).magnitude > half) continue;
                if (!ShapeHit(f, way, pushK, downK, lift, level)) return;
            }
        }

        /// <summary>Foes within <paramref name="radius"/> of the piece, thrown straight out from it.</summary>
        void ShapeRing(Vector3 from, Vector3 way, float radius, float pushK, float downK, float lift, int level)
        {
            for (int i = 0; i < everyone.Count; i++)
            {
                var f = everyone[i];
                if (!Foe(f)) continue;
                Vector3 d = f.Pawn.Hips.position - from;
                if (Mathf.Abs(d.y) > 1.4f) continue;
                d.y = 0f;
                float r = d.magnitude;
                if (r > radius) continue;
                if (!ShapeHit(f, r > .05f ? d / r : way, pushK, downK, lift, level)) return;
            }
        }

        /// <summary>JY-sword-rework (round5 intent-6): foes in a fan ahead - within <paramref name="reach"/> of the piece
        /// and <paramref name="halfAngle"/> degrees either side of the way (within half a metre at any angle, but never
        /// more than 0.3 m behind it: ShapeLine's own limit) - thrown straight out from it, all at once as the blade starts,
        /// like the other shapes (the wave on the screens flies out after, SwordFightPawn.ChargeFx.cs FanWave).</summary>
        void ShapeFan(Vector3 from, Vector3 way, float reach, float halfAngle, float pushK, float downK, float lift, int level)
        {
            for (int i = 0; i < everyone.Count; i++)
            {
                var f = everyone[i];
                if (!Foe(f)) continue;
                Vector3 d = f.Pawn.Hips.position - from;
                if (Mathf.Abs(d.y) > 1.4f) continue;
                d.y = 0f;
                float r = d.magnitude;
                if (r > reach || Vector3.Dot(d, way) < -.3f || (r > .5f && Vector3.Angle(way, d) > halfAngle)) continue;
                if (!ShapeHit(f, r > .05f ? d / r : way, pushK, downK, lift, level)) return;
            }
        }

        /// <summary>One piece in this charged cut's shape (once a cut, with the blade's own hits). False: a king's guard took
        /// it and the cut is stopped, as a cut is.</summary>
        bool ShapeHit(SwordFightPawn f, Vector3 dir, float pushK, float downK, float lift, int level)
        {
            if (!hitThisSwing.Add(f)) return true;
            Vector3 at = Vector3.Lerp(Pawn.bodies[(int)BodyId.Chest].position, f.Pawn.bodies[(int)BodyId.Chest].position, .7f);
            if (ChargedHit(f, at, dir, pushK, downK, lift, level)) return true;
            CancelClickSwing();
            return false;
        }

        /// <summary>A charged cut's (or the bishop's wave's) hit on <paramref name="f"/>, through the door. Its credit is the
        /// ChargedHit moment's (SwordFightMatch: SwordCause.Charge), not Struck's; the cut flash plays the hit on every
        /// screen as a cut's does. False if a king's guard took it.</summary>
        bool ChargedHit(SwordFightPawn f, Vector3 at, Vector3 dir, float pushK, float downK, float lift, int level)
        {
            var target = f.Pawn;
            if (PriorityOn && f.Skills != null)
            {
                // R1049 (D1): on a piece driving its ultimate it rings off, as off a protection shell (D10: one a skill
                // has seized is its holder's). The cut goes on.
                if (f.Skills.RushDriving) { Skills?.RaiseBlocked(target, at, FlatWay(dir)); return true; }
                if (f.Skills.Seized) return true;
            }
            if (f.Skills != null && f.Skills.Parry(this, at)) { HitFlash = StrikeFlash; return false; }
            dir = FlatWay(dir);
            Vector3 push = (dir * (CutSpeed * pushK) + Vector3.up * lift) * SameFall(target);
            var landing = Down(target, push, CutDown * downK, 0f, true, level >= 2 ? SwordHurtKind.Charge2 : SwordHurtKind.Charge1, Skills);
            // R1049 (D5): the active part of its skill holds against a sword, a charged one too - hurt, not thrown, not
            // stopped (no credit for a throw that did not happen: no ChargedHit moment).
            if (landing == SwordLanding.Held) { f.FlashHit(CutFlash, this); HitFlash = StrikeFlash; HitsLanded++; return true; }
            f.StopCombat(); f.FlashHit(CutFlash, this); HitFlash = StrikeFlash; HitsLanded++;
            Skills?.RaiseRework(SfFxKind.ChargedHit, target, at, dir, pushK, level);
            return true;
        }

        // ---------------------------------------------------------------- the bishop's wave

        bool waveOn;
        Vector3 waveFrom, waveWay;
        float waveTravel;
        int waveLevel;
        readonly HashSet<SwordFightPawn> waveHit = new HashSet<SwordFightPawn>();

        void StartWave(Vector3 from, Vector3 way, int level)
        {
            waveOn = true; waveFrom = from; waveWay = way; waveTravel = 0f; waveLevel = level;
            waveHit.Clear();
        }

        /// <summary>Where the bishop's wave is <paramref name="travel"/> metres out from <paramref name="from"/> (flat) and
        /// the way it goes there: along <paramref name="way"/> for BishopBend metres, then along the board's diagonal
        /// nearest that way (the board's files and ranks are world x and z). Every screen draws it by the same rule
        /// from the ChargeRelease moment.</summary>
        internal static Vector3 WavePoint(Vector3 from, Vector3 way, float travel, out Vector3 along)
        {
            way = FlatWay(way);
            from.y = 0f;
            if (travel <= BishopBend) { along = way; return from + way * travel; }
            along = new Vector3(way.x >= 0f ? 1f : -1f, 0f, way.z >= 0f ? 1f : -1f).normalized;
            return from + way * BishopBend + along * (travel - BishopBend);
        }

        internal static float WaveSeconds => BishopWaveLength / BishopWaveSpeed;

        void StepWave(float dt)
        {
            float was = waveTravel;
            waveTravel = Mathf.Min(BishopWaveLength, waveTravel + BishopWaveSpeed * dt);
            Vector3 a = WavePoint(waveFrom, waveWay, was, out _), b = WavePoint(waveFrom, waveWay, waveTravel, out Vector3 along);
            var t = SwordReworkNow.Tune;
            float pushK = waveLevel >= 2 ? t.ChargePush2 : t.ChargePush1, downK = waveLevel >= 2 ? t.ChargeDown2 : t.ChargeDown1;
            for (int i = 0; i < everyone.Count && waveOn; i++)
            {
                var f = everyone[i];
                // One blow a piece: the wave passes a piece the charged blade itself just cut, and the blade one the wave took.
                if (!Foe(f) || waveHit.Contains(f) || chargedCut != 0 && hitThisSwing.Contains(f)) continue;
                Vector3 p = f.Pawn.Hips.position;
                if (Mathf.Abs(p.y - waveFrom.y) > 1.4f) continue;
                Vector3 flat = new Vector3(p.x, 0f, p.z);
                if ((NearestOnLine(a, b, flat) - flat).sqrMagnitude > BishopWaveHalf * BishopWaveHalf) continue;
                waveHit.Add(f);
                if (chargedCut != 0) hitThisSwing.Add(f);
                // A king's guard takes the wave: it goes no further.
                if (!ChargedHit(f, f.Pawn.bodies[(int)BodyId.Chest].position, along, pushK, downK, .6f, waveLevel)) waveOn = false;
            }
            if (waveTravel >= BishopWaveLength) waveOn = false;
        }
    }
}
