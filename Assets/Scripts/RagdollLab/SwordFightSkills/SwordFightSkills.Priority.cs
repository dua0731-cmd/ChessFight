using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1049 (2026-12-09; the user's "전부 권장안으로" on D1-D11 of Docs/Skills/SWORD_FIGHT_SKILL_PRIORITY_v0.1.md): what wins
    // when the sword, the F and E skills and the ultimate meet. The ladder: respawn protection > the ultimate > E > F >
    // the sword; the floor is outside it (no floor under it, a piece falls). Host side, as every judgement here. In
    // Classic (SwordFightPawn.PriorityOn false) none of it runs: the skills strike as they did.
    //   D1   a piece driving its ultimate is not struck, held or stopped: a blow rings off it (Glance), it is no edge
    //        skill's target (QueenPick, KnightPick) and it is not counted among a skill's struck
    //   D5   the active part of a skill holds against a lower tier - hurt, not floored (HoldTier; SwordFightPawn.Down
    //        answers SwordLanding.Held)
    //   D6   what has left the hands goes on though its piece is floored: the rook's wave, the bishop's swords (Released)
    //   D7   the king's guard takes the sword only (Block; the skills no longer ask it). 개편판 since 2026-12-31: a skill's
    //        blow too, on his shield and unanswered - but the bishop's from under the floor (SwordFightSkills.Guard.cs)
    //   D8   a blow along the floor passes under a piece whose feet are over 1.4 m up (Over)
    //   D9   the blows of one physics step all land: they are kept and land together before the next step (LandBlows)
    //   D10  a piece the queen's edge cut holds, or the bishop's ultimate has in its chains, is its holder's alone, and
    //        starts no skill and no ultimate meanwhile (Seized; the other ultimates pass it too: SwordFightMatch.Rush.cs)
    // An ultimate breaks every skill, in any part of it (it floors its piece itself, past the door: OnRushStrike).
    // The ultimates' own side (D2 no ultimate on an ultimate, D4 the downed are struck, U4 no bump) is in the shared
    // drive ultimates, behind switches only Sword Fight turns on (PawnRushSkillParams: ultSparesUlts, ultHitsDowned,
    // ultNoBump). D3 (the floor) and D11 (no hurt from an ultimate) are as they were.
    // Not covered: two sword cuts that meet in one physics step still land in the order Unity steps the pieces (a cut
    // lands as it is judged); a skill's blow and a cut of one step both land.
    public partial class SwordFightSkills
    {
        // ---------------------------------------------------------------- the tiers (D5)

        /// <summary>The tier this piece's running skill holds against now: 0 nothing, 1 the active part of its F (a blow
        /// of the sword does not floor it), 2 the active part of its E (nor one of an F). A windup, an aim, a crouch, a
        /// hang hold nothing: there a skill is broken by anything, as before.</summary>
        public int HoldTier
        {
            get
            {
                if (!SwordFightPawn.PriorityOn || NetPuppet || Pawn == null) return 0;
                // 2026-12-29 (Third): a third skill is on F's rung - its active part holds against a cut, its windup
                // and its recovery against nothing.
                if (ThirdStage != SfThird.None) return ThirdStage == SfThird.Active ? 1 : 0;
                if (EdgeStage != SfEdge.None)
                {
                    switch (Piece)
                    {
                        // He has left the stone and is on his way up (the catch and the hang are his weak moment).
                        case PieceKind.King: return EdgeStage == SfEdge.Active && vaulted ? 2 : 0;
                        // The slam (the cracked floor is the floor's from then on).
                        case PieceKind.Rook: return EdgeStage == SfEdge.Windup ? 2 : 0;
                        // The slide (not the aim, not the push off).
                        // (2026-12-31, 개편판: the push off too - he slides out though they are still hitting him.)
                        case PieceKind.Bishop: return EdgeStage == SfEdge.Active || EdgeStage == SfEdge.Windup && GoesStruck ? 2 : 0;
                        // The somersault up to the kick (not the crouch).
                        case PieceKind.Knight: return EdgeStage == SfEdge.Active ? 2 : 0;
                        // The queen's cut is one moment; the piece it went through is thrown though she is floored.
                        default: return 0;
                    }
                }
                switch (Piece)
                {
                    // The guard and the counter (the guard takes a sword's cut itself: Block).
                    case PieceKind.King: return Stage == SfStage.Windup || Stage == SfStage.Active ? 1 : 0;
                    case PieceKind.Queen: return Stage == SfStage.Active ? 1 : 0;
                    // Off its square (not the gather).
                    case PieceKind.Knight: return Stage == SfStage.Active && KnightClock >= 0f ? 1 : 0;
                    // The rook and the bishop stand still: nothing holds - but what they sent goes on (Released).
                    default: return 0;
                }
            }
        }

        /// <summary>D6: what has left this piece's hands goes on to its end though it is floored or struck - the rook's
        /// wave on its way, the bishop's two swords in the air. (Its cooldown starts as that ends, as a skill's that ran
        /// through.)</summary>
        bool Released => SwordFightPawn.PriorityOn && EdgeStage == SfEdge.None && Stage == SfStage.Active
                         && (Piece == PieceKind.Rook || Piece == PieceKind.Bishop);

        // ---------------------------------------------------------------- a seized piece (D10)

        float seizedLeft;

        /// <summary>D10: something holds this piece and will throw it - the queen's edge cut that has gone through it
        /// (0.4 s), the chains of the bishop's ultimate. No other blow lands on it meanwhile (the holder's throw does),
        /// and it starts no skill and no ultimate.</summary>
        public bool Seized => SwordFightPawn.PriorityOn && !NetPuppet && (seizedLeft > 0f || (Pawn != null && Pawn.HolyChained));

        /// <summary><see cref="Seized"/> as far as a PC that only draws it can tell (2027-01-01): a queen's chain has it (장미 사슬검), or a
        /// bishop's (성검 소환). For what is drawn and guessed there - whom a queen's dark still has, an aim to show ahead of the host's
        /// word - never for a blow: those are judged where the fight is run.</summary>
        bool SeenSeized
        {
            get
            {
                if (!NetPuppet || Pawn == null) return false;
                if (Pawn.ChainsSeen) return true;
                for (int i = 0; i < All.Count; i++)
                {
                    var s = All[i];
                    if (s == null || s == this || s.Pawn == null || s.Pawn.Team == Pawn.Team) continue;
                    if (s.Piece == PieceKind.Queen && s.ThirdStage == SfThird.Active && s.ThirdDetail == ThirdPullText && s.ThirdTarget == Pawn) return true;
                }
                return false;
            }
        }

        /// <summary>D10 for the ultimates: this pawn is seized now, so no ultimate but its holder's takes it either. The
        /// match and the skill test scene answer RagdollPawn.SkillUntouchable with it (beside the respawn protection),
        /// which every target test of a driven ultimate asks (UltFoe, DriveFoe, HdFoe, NmFling). The holder does not ask:
        /// the queen throws through the door, the bishop's chains go by his own list (RagdollPawn.HolyDescent.cs).</summary>
        public static bool SeizedPawn(RagdollPawn p)
        {
            if (p == null || !SwordFightPawn.PriorityOn) return false;
            for (int i = 0; i < All.Count; i++)
            {
                var s = All[i];
                if (s != null && s.Pawn == p) return s.Seized || s.Submerged;   // 2026-12-29: nor a bishop under the board
            }
            return false;
        }

        /// <summary>D10: the queen's edge cut went through this piece. Whatever it was doing ends here (what has left its
        /// hands goes on), as a blow of an edge skill ends it; it is hers for <paramref name="seconds"/>.</summary>
        void Seize(float seconds)
        {
            seizedLeft = Mathf.Max(seizedLeft, seconds);
            Break("붙잡힘");
        }

        /// <summary>Whatever skill this piece runs ends here, in any part of it (a blow from the top of the ladder: an
        /// edge skill's hold, an ultimate): its F with its cooldown (an aim costs none), its E as a hit ends it. What has
        /// left its hands goes on (D6).</summary>
        void Break(string why)
        {
            if (Pawn == null) return;
            BreakThird(why);   // 2026-12-29 (Third): its third skill too, with its cooldown
            if (Stage != SfStage.None && !Released)
            {
                bool started = Stage != SfStage.Aim;
                Raise(SfFxKind.Interrupted, null, Pawn.Hips.position, Vector3.zero, 0f);
                Say($"{Pawn.DisplayName}: {Name(Piece)} 끊김 ({why})");
                Clear();
                if (started) StartCooldown();
                // The knight's leap carried it: let go here, so the blow that broke it throws a free body (an ultimate's
                // throw leaves a piece another skill still flies alone - RagdollPawn.NmFling).
                if (Piece == PieceKind.Knight && Pawn.OuterFlying) Pawn.EndFlight();
            }
            // (ClearEdge lets go of an edge skill's flight the same way.)
            if (EdgeStage == SfEdge.None) return;
            if (EdgeStage == SfEdge.Aim) BishopCallsOff(why);
            // The rook's slam cracked the floor as it began: the floor's from then on (D6) - nothing of it is called off,
            // so no "cancelled" moment (it would cut the crack's sound under a floor that still falls).
            else if (Piece == PieceKind.Rook) FinishEdge();
            // The king still on his hilt falls as a hit there drops him (his sword comes out of the stone: KingDrop).
            else if (Piece == PieceKind.King && EdgeStage == SfEdge.Active && !vaulted) KingDrops(null);
            else InterruptEdge(why);
        }

        /// <summary>D6: what left its hands has run to its end. Standing, its piece recovers as ever; floored meanwhile
        /// (under the rules alone: before them its skill ended with the fall), the skill is simply over and its cooldown
        /// starts - there is no recovery to break, so no "interrupted" moment for a skill that was not.</summary>
        void EndReleased(string detail)
        {
            if (SwordFightPawn.PriorityOn && Pawn.State != PawnState.Active) Finish();
            else SetStage(SfStage.Recovery, detail);
        }

        // ---------------------------------------------------------------- an ultimate's blow on a skill

        static bool rushHooked;

        /// <summary>The drive ultimates floor a piece themselves (RagdollPawn.Knockdown), not through the door, so a
        /// piece's skills did not always know: its F ended at its next step (floored), but a leaping knight flew on and
        /// an edge skill that carries its piece - the king's vault, the bishop's slide, the knight's somersault - went
        /// on to its end. Under the priority rules an ultimate breaks every skill: the host listens for its strikes.</summary>
        static void HookRush(bool on)
        {
            if (on == rushHooked) return;
            rushHooked = on;
            if (on) RagdollPawn.SkillFx += OnRushStrike;
            else
            {
                RagdollPawn.SkillFx -= OnRushStrike;
                blows.Clear();
            }
        }

        static void OnRushStrike(SkillFxEvent e)
        {
            if (e.kind != SkillFxKind.UltStrike || e.target == null || !SwordFightPawn.PriorityOn) return;
            for (int i = 0; i < All.Count; i++)
            {
                var s = All[i];
                if (s == null || s.Pawn != e.target) continue;
                // (A client's copies only draw: the host's state ends them.)
                if (!s.NetPuppet && s.Fighter != null && s.Fighter.Authority) s.Break("궁극기에 맞음");
                return;
            }
        }

        // ---------------------------------------------------------------- who a blow reaches (D1, D8, D10)

        const float OverHeight = 1.4f;

        /// <summary>D8: a blow that runs along the floor (the queen's thrust, the rook's wave, the king's counter) passes
        /// under a piece whose feet are more than 1.4 m above it - the height the bishop's X and the knight's fork already
        /// keep to. Only the knight's dive gets that high: it leaps over them.</summary>
        bool Over(SwordFightSkills other, float floorY) =>
            SwordFightPawn.PriorityOn && other.Pawn.Hips.position.y - other.Pawn.standHeight - floorY > OverHeight;

        // The pieces this skill's blows have rung off (the bounce shows once a skill).
        readonly HashSet<RagdollPawn> glanced = new HashSet<RagdollPawn>();

        /// <summary>D1, D10: whether this skill's blow gets to an enemy in its reach now. One driving its ultimate turns
        /// it (<see cref="Glance"/>): it is not struck and not counted among the struck. One that is seized is left to
        /// its holder.</summary>
        bool Reaches(SwordFightSkills other)
        {
            if (!SwordFightPawn.PriorityOn) return true;
            if (other.RushDriving) { Glance(other); return false; }
            return !other.Seized;
        }

        /// <summary>D1, D10: an edge skill takes no aim at a piece driving its ultimate, nor at one that is seized: it is
        /// not its target (no gold line, no crouch), so the skill's cooldown is not spent on it.</summary>
        bool Untargetable(SwordFightSkills other) => SwordFightPawn.PriorityOn && (other.RushDriving || other.Seized || other.SeenSeized);

        /// <summary>D1: a skill's blow on a piece driving its ultimate rings off it - the ring and the sparks of a cut
        /// stopped on a protection shell (SfFxKind.SwordBlocked), no flash, no stop, no hurt. Once a skill a piece.</summary>
        void Glance(SwordFightSkills other)
        {
            if (Pawn == null || other == null || other.Pawn == null || !glanced.Add(other.Pawn)) return;
            Vector3 mine = Pawn.bodies[(int)BodyId.Chest].position, theirs = other.Pawn.bodies[(int)BodyId.Chest].position;
            Vector3 way = Flat(theirs - mine);
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Flat(Pawn.Facing).normalized;
            Raise(SfFxKind.SwordBlocked, other.Pawn, theirs - way * 0.45f, way, 0f);
            Say($"{Pawn.DisplayName} → {other.Pawn.DisplayName}: 튕김 (궁극기 중)");
        }

        // ---------------------------------------------------------------- the blows of one step (D9)

        struct Blow
        {
            public SwordFightSkills by, other;
            public Vector3 dir;
            public float metres, lift, carry, down;
            public string cause;
            public SfFxKind kind;
            public int order;
        }

        // The blows the skills judged in the physics step that is running (or just ran), not landed yet.
        static readonly List<Blow> blows = new List<Blow>();
        static float blowsLanded = -1f;

        /// <summary>
        /// D9 (two pieces that strike each other in one physics step both land): a skill's blow is not landed as it is
        /// judged - the piece it floors may not have made its own step yet, and would lose a blow of the same moment to
        /// the order Unity steps them in. Every blow judged in a step is kept, and they all land here, before any piece
        /// makes the next step (the first skill step of a physics step calls this). A cut of the same step meets them the
        /// same way: the skills step before the swords. What a blow does is decided as it lands: a piece that has begun
        /// its ultimate or been seized in that step is not struck.
        /// </summary>
        static void LandBlows()
        {
            if (blowsLanded == Time.fixedTime) return;
            blowsLanded = Time.fixedTime;
            if (blows.Count == 0) return;
            for (int i = 0; i < blows.Count; i++)
            {
                var b = blows[i];
                if (b.by != null) b.by.Land(b);
            }
            blows.Clear();
        }

        /// <summary>The skills' hit under the priority rules: kept for the step's end (it counts among the struck at once,
        /// so the same skill does not take the piece twice).</summary>
        void Strike(SwordFightSkills other, Vector3 dir, float metres, string cause, SfFxKind kind, int order, float lift, float carry, float down)
        {
            hitSet.Add(other.Pawn);
            blows.Add(new Blow
            {
                by = this, other = other, dir = dir, metres = metres, lift = lift, carry = carry, down = down,
                cause = cause, kind = kind, order = order,
            });
        }

        void Land(in Blow b)
        {
            var other = b.other;
            if (Pawn == null || S == null || other == null || other.Pawn == null || other.Fighter == null) return;
            if (!other.Fighter.Alive || other.Fighter.Protection > 0f) return;
            if (other.RushDriving) { Glance(other); return; }
            if (other.Seized) return;
            if (other.ShieldTakes(this, b.kind)) { other.ShieldStops(this, b.kind, b.cause, b.dir); return; }
            var target = other.Pawn;
            Vector3 dir = Flat(b.dir).normalized;
            // R995: weight-free - the same push throws every piece equally far (SwordFightPawn.SameFall).
            Vector3 push = (dir * (b.metres * S.pushPerMetre * b.carry) + Vector3.up * (b.lift >= 0f ? b.lift : S.pushLift)) * SwordFightPawn.SameFall(target);
            var landing = SwordFightPawn.Down(target, push, b.down >= 0f ? b.down : S.knockdownSeconds, 0f, true, HurtOf(b.kind), this);
            if (landing == SwordLanding.Bounced) { Glance(other); return; }
            if (landing == SwordLanding.Held)
            {
                // D5: its own skill's active part holds: hurt (Down), not thrown, not stopped - only the flash of a hit.
                other.Fighter.HeldFlash(Fighter);
                Say($"{Pawn.DisplayName} → {target.DisplayName}: {b.cause} — 버팀 ({Name(other.Piece)} 발동 중)");
                return;
            }
            other.Struck();
            Raise(b.kind, target, Vector3.Lerp(Pawn.bodies[(int)BodyId.Chest].position, target.bodies[(int)BodyId.Chest].position, 0.7f), dir, b.metres, b.order);
            Say($"{Pawn.DisplayName} → {target.DisplayName}: {b.cause} {b.metres:0.0} m 밀림");
        }

        /// <summary>A skill's blow landed on this piece: its sword stops, a hold on it ends, and its own F skill ends with
        /// its cooldown - but what has left its hands goes on (D6). Its E skill sees the hit in its own step.</summary>
        void Struck()
        {
            Fighter.StopCombat();
            pinLeft = 0f;
            struckLeft = 0f;
            seizedLeft = 0f;
            // 2026-12-29 (Third): a third skill ends with its cooldown, as an F skill does below.
            if (ThirdStage != SfThird.None) FinishThird();
            if (Released) return;
            if (Stage != SfStage.None && Stage != SfStage.Aim) StartCooldown();
            if (Stage != SfStage.None) Clear();
        }
    }
}
