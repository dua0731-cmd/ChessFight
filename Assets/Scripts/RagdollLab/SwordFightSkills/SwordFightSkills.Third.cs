using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>The parts of a third skill. SwordWire sends the number as it is (SwordWire.ThirdStages is the last one):
    /// add only at the end.</summary>
    public enum SfThird : byte { None, Windup, Active, Recovery }

    /// <summary>
    /// The third skills' numbers (개편판, SwordFeature.Third). All of them are first numbers out of
    /// Docs/GameModes/SwordFight/SKILL_REWORK_PLAN_v0.1.md (6): nothing here has been measured or seen in Unity yet. One
    /// shared set (<see cref="SwordFightSkills.Third"/>), not a field of the match: the scene and Init stay as they are.
    /// The cooldowns, the 100 / 70 / 50% of a blow on several and the furthest throw are Core's (SwordThird).
    /// </summary>
    [System.Serializable]
    public class SwordFightThirdParams
    {
        [Header("킹 · 왕명")]
        [Tooltip("The sword drawn back low and brought down on the floor, the circle shown (s). He stands where he is.")]
        public float kingWindup = 0.55f;
        [Tooltip("How long the blow itself takes, at the windup's end (s).")]
        public float kingBlowTime = 0.13f;
        [Tooltip("The circle: every enemy standing in it goes down as the splits in the floor get to it (m).")]
        public float kingCircle = 3.0f;
        [Tooltip("How far ahead of him the sword strikes (m): the splits run from there.")]
        public float kingTip = 0.95f;
        [Tooltip("The splits take this long out to the rim (s).")]
        public float kingSplit = 0.45f;
        [Tooltip("Everyone down and held flat, the sword in the floor (s); then it is torn out and lifted (s).")]
        public float kingPress = 0.3f;
        public float kingRaise = 0.35f;
        [Tooltip("A piece held down gets up this long after he is stopped (s).")]
        public float kingKeep = 0.4f;
        [Tooltip("From the sword going in the second time to the turn's blow (s).")]
        public float kingSpinDelay = 0.25f;
        [Tooltip("How long the blade takes round him (s); it starts kingSpinLead before the blow.")]
        public float kingSpinTime = 0.32f;
        public float kingSpinLead = 0.08f;
        [Tooltip("The turn's reach (m): the seal's own ring, so all it pinned are swept; and its throw (m).")]
        public float kingSpinRadius = 3.0f;   // 2027-01-01 balance: was 2.5
        public float kingSpinPush = 3f;   // 2027-01-01 balance: was 2.8
        [Tooltip("The opening after the turn (s).")]
        public float kingRecovery = 0.4f;
        // Its beats, in seconds after the first blow.
        public float KingRaiseAt => kingSplit + kingPress;
        public float KingPlantAt => KingRaiseAt + kingRaise;
        public float KingSpinAt => KingPlantAt + kingSpinDelay;
        public float KingSweepAt => KingSpinAt - kingSpinLead;
        public float KingTurnedAt => KingSweepAt + kingSpinTime + 0.04f;

        [Header("룩 · 성채검")]
        [Tooltip("The sword held up while the stones gather, the half circle ahead shown (s). He walks with it (rookWalk).")]
        public float rookWindup = 1.5f;
        [Tooltip("He walks at this share of his speed while it is built and swept (2026-12-31, the user: \"성채검 움직이면서도 할 수 있게\"); no jump, no sprint. The opening after it he stands.")]
        public float rookWalk = 0.6f;
        [Tooltip("The half circle turns after his camera at this many degrees a second while the sword is built, and is fixed this long before the sweep (s).")]
        public float rookTurn = 120f;
        public float rookSet = 0.2f;
        [Tooltip("The sweep: the half circle ahead out to this far (m), in this long (s), right to left.")]
        public float rookRadius = 5f;
        public float rookSweep = 0.25f;
        [Tooltip("The throw, the way the blade goes (m): the open file's near push.")]
        public float rookPush = 3.72f;
        [Tooltip("Feet higher than this over the floor as the blade passes are cleared (m): a jump.")]
        public float rookJump = 0.35f;
        [Tooltip("The opening after the sweep (s).")]
        public float rookRecovery = 0.5f;

        [Header("나이트 · 달빛 행마")]
        [Tooltip("The gather before the first move (s).")]
        public float knightWindup = 0.06f;
        [Tooltip("How many knight's moves, and how long each takes (s).")]
        public int knightHops = 3;
        public float knightHopTime = 0.15f;
        [Tooltip("One move: this far ahead, then this far aside (m).")]
        public float knightAhead = 2.5f;
        public float knightAside = 1.25f;
        [Tooltip("How long the path stays before it is cut (s), and how far from it a piece is still on it (m).")]
        public float knightLinger = 0.8f;
        public float knightHalf = 0.7f;   // 2027-01-01 balance: was 0.5
        [Tooltip("The throw away from the path (m).")]
        public float knightPush = 3.2f;   // 2027-01-01 balance: was 1.94
        [Tooltip("The opening after the cut (s).")]
        public float knightRecovery = 0.3f;

        [Header("비숍 · 그림자 비숍")]
        [Tooltip("The shadow opens under him and he sinks into it (s); for this share of it he still stands, and can be struck out of it.")]
        public float bishopDive = 0.5f;
        public float bishopOpen = 0.4f;
        [Tooltip("Under the board his player moves him: the speed (m/s), how fast he gathers it and turns (m/s2).")]
        public float bishopSpeed = 7.5f;
        public float bishopTurn = 48f;
        [Tooltip("He is under it for at least this long (s) before he can be sent up, and at most this long: then he comes up by himself.")]
        public float bishopLeast = 0.3f;
        public float bishopUnder = 4f;
        [Tooltip("The spot shows this long before he comes up (s).")]
        public float bishopLock = 0.5f;
        [Tooltip("The burst: its reach (m), its throw (m), how hard it lifts.")]
        public float bishopRadius = 1.45f;
        public float bishopPush = 2.2f;   // 2027-01-01 balance: was 2.6
        public float bishopLift = 2.2f;
        [Tooltip("He goes this high (m) and is down again in this long (s: 2026-12-31, the user: \"좀 더 풍 하고 공중에서 채공시간이 약간만 더 길 것\"; it was 2 m and 0.7 s); then the opening (s).")]
        public float bishopRise = 2.3f;
        public float bishopAir = 0.9f;
        public float bishopRecovery = 0.5f;
        [Tooltip("How far under the floor's top his hips are carried (m): just below the board (0.6 m thick), less than the 3 m that rings a piece out.")]
        public float bishopDepth = 1.35f;

        [Header("퀸 · 장미 사슬검")]
        [Tooltip("The sword drawn back (s).")]
        public float queenWindup = 0.3f;
        [Tooltip("The chain: this far along her aim (m) in this long (s), this wide to either side (m).")]
        public float queenChain = 7f;
        public float queenChainTime = 0.35f;
        public float queenChainHalf = 0.55f;   // 2027-01-01 balance: was 0.45
        [Tooltip("The chain winds round the piece it caught, where it stands (s), and turns it about this many times by the time it is before her (1..2: it ends facing her).")]
        public float queenBind = 0.3f;
        public float queenTurns = 1.5f;
        [Tooltip("The pull: to this far before her (m) in this long (s).")]
        public float queenPull = 0.4f;
        public float queenPullTo = 1.5f;
        [Tooltip("The opening after a catch, and after a miss (s).")]
        public float queenCaughtRecovery = 0.25f;
        public float queenMissRecovery = 0.5f;

        [Header("퀸 · 왕관 검진 (개편판의 F)")]
        [Tooltip("The eight swords stay up this long (s); she walks at this share of her speed.")]
        public float crownHold = 2.5f;
        public float crownWalk = 0.7f;
        [Tooltip("The star on the floor before they fly (s); how far each flies (m) and how wide its line is to either side (m).")]
        public float crownStar = 0.4f;
        public float crownReach = 5f;
        public float crownHalf = 0.75f;   // 2027-01-01 balance: was 0.45
        [Tooltip("A cut taken on a sword: the cutter is shoved back about this far (m), at this speed (m/s), on its feet.")]
        public float crownParryPush = 1.5f;
        public float crownParrySpeed = 8.5f;   // (6 slid a walking piece 0.8 m and 8 1.36 m, measured)
        [Tooltip("How far from her the swords float (m).")]
        public float crownRing = 1.1f;
        [Tooltip("How far round the swords go through the hold (degrees). A whole number of eighths (45), so that they come to rest on the rays she began with.")]
        public float crownTurn = 90f;
        [Tooltip("An enemy on its feet that comes this near her (m) is struck by the sword nearest it and shoved back as a cut taken on a sword is; that sword is spent. 0: the swords only take cuts.")]
        public float crownNear = 1.9f;
        [Tooltip("The first strike comes no sooner than this after F (s: the swords are still coming up); the same enemy is struck again no sooner than this (s).")]
        public float crownReady = 0.35f, crownAgain = 0.8f;
        [Tooltip("The opening after they fly (s).")]
        public float crownRecovery = 0.3f;

        [Header("퀸 · 암전 (개편판의 E)")]
        [Tooltip("How far off an enemy may be for her to take it into the dark (m): anywhere on the board (2026-12-31, the user: \"가장자리 말고 플레이어 위치에 따라서 판 전체에\").")]
        public float darkRange = 40f;
        [Tooltip("The dark and the red eyes before she is there (s).")]
        public float darkWarn = 0.5f;
        [Tooltip("Then it stands this long (s), whoever is in it shut in, she free to walk and cut; as it ends she cuts all round her if anyone is in reach. E again ends it with that cut sooner (not within the first darkLeast s).")]
        public float darkHold = 3f;
        public float darkLeast = 0.3f;
        [Tooltip("Its wall for whoever is in it: their hips no nearer its edge than this (m), nor nearer than this to the board's edge. On their own feet only: a blow sends them out.")]
        public float darkWall = 0.35f;
        [Tooltip("The dark round the enemy (m); the eyes this far inside it (m); the cut's reach round the eyes (m).")]
        public float darkZone = 4f;
        public float darkEye = 1.2f;
        public float darkRadius = 3.4f;   // 2027-01-01 balance: was 2.2
    }

    /// <summary>
    /// 2026-12-29 (개편판, SwordFeature.Third; the user: "스킬은 모든 기물 폰은 안나옴 3개까지 늘릴 생각이야", "네 기물의
    /// F · E는 두고 셋째 스킬만 더하는 구성"): a third skill for each piece, beside its F and its E - its own state, key,
    /// cooldown and place on the wire, so nothing of F or E changes and a version without the switch (Classic)
    /// never runs a line of it (no key is read, no stage ever starts).
    /// The frame every third skill shares (plan 5):
    /// - the key is the right click (the king's is E and the right click his edge skill, SwordThird.EdgeOnClick), by SwordThird.Click: an aim's call-off first, the ultimate's while one runs, and not
    ///   within 0.3 s of an aim call-off;
    /// - it is on F's rung of the ladder (SwordFightSkills.Priority.cs): anything that floors its piece in the windup ends
    ///   it, its active part holds against a cut and is broken by a skill's blow or an ultimate's;
    /// - its piece stands where it is while it runs (the rook walks with his: RookWalks), and its F, E and ultimate wait; the cooldown starts as it ends, or as
    ///   it is cut short;
    /// - its blows are F's kind of hurt (SwordHurtKind.Skill), so they open 연계 베기 for the next cut.
    /// The king's 왕명 (plan 6-1) is in SwordFightSkills.KingDecree.cs; the rook's 성채검, the knight's 달빛 행마, the bishop's 그림자 비숍 and the queen's
    /// 장미 사슬검 are in SwordFightSkills.ThirdPieces.cs.
    /// The host runs it (StepSkills); a client's copy shows what SwordWire brings (SwordFightSkills.Net.cs).
    /// </summary>
    public partial class SwordFightSkills
    {
        /// <summary>The numbers every piece's third skill reads.</summary>
        public static SwordFightThirdParams Third = new SwordFightThirdParams();

        public SfThird ThirdStage { get; private set; }
        public float ThirdTime { get; private set; }
        public string ThirdDetail { get; private set; } = "";
        /// <summary>Where it was begun (the floor under its piece) and the way its piece faced.</summary>
        public Vector3 ThirdAt { get; private set; }
        public Vector3 ThirdDir { get; private set; } = Vector3.forward;
        /// <summary>The piece it is after (none of the king's; the queen's chain will have one).</summary>
        public RagdollPawn ThirdTarget { get; private set; }
        public float ThirdCooldown => Mathf.Max(0f, thirdCooldownLeft);
        public float ThirdCooldownTotal { get; private set; }
        public int ThirdUses { get; private set; }

        float thirdCooldownLeft, sinceAimOff = 99f;
        bool rightKey, thirdKey, thirdPlanted, thirdSwept;

        /// <summary>The pieces whose third skill is made (the rest keep their two).</summary>
        public static bool ThirdMade(PieceKind kind) =>
            kind == PieceKind.King || kind == PieceKind.Queen || kind == PieceKind.Rook || kind == PieceKind.Bishop || kind == PieceKind.Knight;

        /// <summary>This match has third skills and this piece's is made: it has a key, a card and a cooldown.</summary>
        public bool HasThird => HasSkill && SwordReworkNow.Has(SwordFeature.Third) && ThirdMade(Piece);

        /// <summary>2026-12-31: this piece's edge skill is on the right click and its third on E (the king's, where the match
        /// has third skills).</summary>
        public bool KeysSwapped => HasThird && SwordThird.EdgeOnClick(Piece);

        public static string ThirdName(PieceKind kind) => SwordSkillNames.Third(kind);

        /// <summary>The third skill's key, whatever the right click means now (bots, scripted runs). Kept until the next
        /// step. A player's comes in as a right click (<see cref="CancelAim"/>).</summary>
        public void PressThird() => thirdKey = true;

        // ---------------------------------------------------------------- the key

        /// <summary>What this step's right click and third key come to (StepSkills, after the pawn's and the dead's ways
        /// out): true when the third skill is asked for. The king's right click asks for his edge skill instead (<paramref name="edge"/>).</summary>
        bool ThirdAsked(bool right, bool key, float dt, ref bool edge)
        {
            sinceAimOff = Mathf.Min(99f, sinceAimOff + dt);
            bool asked = key && HasThird;
            if (!right) return asked;
            bool aiming = Stage == SfStage.Aim || EdgeStage == SfEdge.Aim;
            switch (SwordThird.Click(HasThird, aiming, UltStage != SfUlt.None, sinceAimOff))
            {
                case SwordRightClick.CancelAim: sinceAimOff = 0f; break;
                case SwordRightClick.Third:
                    if (KeysSwapped) edge = true;
                    else asked = true;
                    break;
            }
            return asked;
        }

        // ---------------------------------------------------------------- the step (host)

        /// <summary>The third skill's part of the step; true while one runs (the F skill waits).</summary>
        bool StepThird(bool press, float dt)
        {
            if (ThirdStage == SfThird.None)
            {
                if (press) TryStartThird();
                return ThirdStage != SfThird.None;
            }
            ThirdTime += dt;
            if (press) AskShadeRise();   // the bishop under the board: its key again sends him up
            // Floored in any part of it - a cut in its windup, a skill's blow that got through (HoldTier keeps a cut out
            // of its active part), the floor going: it ends here, and its cooldown starts.
            if (Pawn.State != PawnState.Active)
            {
                BreakThird("넘어짐");
                return false;
            }
            switch (Piece)
            {
                case PieceKind.King: StepKingDecree(); break;
                // The other four (SwordFightSkills.ThirdPieces.cs).
                case PieceKind.Rook: StepRookKeep(); break;
                case PieceKind.Knight: StepKnightMoon(); break;
                case PieceKind.Bishop: StepBishopShade(dt); break;
                case PieceKind.Queen: StepQueenChain(dt); break;
                default: FinishThird(); break;
            }
            return ThirdStage != SfThird.None;
        }

        void TryStartThird()
        {
            if (!HasThird) return;
            if (thirdCooldownLeft > 0f) { Say($"{Pawn.DisplayName}: {ThirdName(Piece)} 쿨타임 {thirdCooldownLeft:0.0}초"); return; }
            if (Pawn.State != PawnState.Active) return;
            if (Stage != SfStage.None && Stage != SfStage.Aim) { Say($"{Pawn.DisplayName}: 다른 스킬을 쓰는 중"); return; }
            // The bishop's needs the board under him (ThirdOpen): no cooldown is spent on a press without it.
            if (!ThirdOpen(out string why)) { Say($"{Pawn.DisplayName}: {ThirdName(Piece)} — {why}"); return; }
            if (Stage == SfStage.Aim) Clear();
            // Attacking ends the respawn protection (as F, E and Q: StepSkills).
            if (Fighter.Protection > 0f) Fighter.EndProtection();
            ThirdUses++;
            glanced.Clear();
            hitSet.Clear();
            // A click cut still going stops (as BeginKing's): its blade would sweep on under the windup.
            Fighter.CancelSwing();
            // The king's goes all round him; the rook's sweep, the knight's moves and the queen's chain go where the
            // camera looks (they have no aim of their own to turn with); the bishop's sets its own way.
            Vector3 face = Piece == PieceKind.Rook || Piece == PieceKind.Knight || Piece == PieceKind.Queen ? AimFlat() : Flat(Pawn.Facing);
            ThirdDir = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
            ThirdAt = Floor(Pawn.Hips.position);
            ThirdTarget = null;
            thirdPlanted = thirdSwept = false;
            SetThird(SfThird.Windup, "준비");
            BeginThirdPiece();
            Raise(SfFxKind.ThirdCast, null, ThirdAt, ThirdDir, ThirdReach);
            Say($"{Pawn.DisplayName}: {ThirdName(Piece)} — 준비");
        }

        /// <summary>How far this piece's third skill reaches (m), for its cast's picture.</summary>
        float ThirdReach => Piece switch
        {
            PieceKind.King => Third.kingCircle,
            PieceKind.Rook => Third.rookRadius,
            PieceKind.Bishop => Third.bishopRadius,
            PieceKind.Queen => Third.queenChain,
            _ => 0f,
        };

        void SetThird(SfThird stage, string detail)
        {
            ThirdStage = stage;
            ThirdTime = 0f;
            ThirdDetail = detail;
        }

        void ClearThird()
        {
            EndThirdPiece();   // a piece it holds, a flight, the bishop's bodies (SwordFightSkills.ThirdPieces.cs)
            ThirdStage = SfThird.None;
            ThirdTime = 0f;
            ThirdDetail = "";
            ThirdTarget = null;
            thirdPlanted = thirdSwept = false;
            pressed.Clear();   // whoever the king's splits brought down gets up by itself (SwordFightSkills.KingDecree.cs)
            // (F's own set: F never runs beside a third skill, and must not find its pieces taken already.)
            hitSet.Clear();
        }

        void StartThirdCooldown()
        {
            float c = S != null && S.testCooldown > 0f ? S.testCooldown : SwordThird.Cooldown(Piece);
            ThirdCooldownTotal = thirdCooldownLeft = c;
        }

        void FinishThird()
        {
            ClearThird();
            StartThirdCooldown();
        }

        /// <summary>The third skill is cut short (floored, a skill's blow, an ultimate, seized): over, with its cooldown.</summary>
        void BreakThird(string why)
        {
            if (ThirdStage == SfThird.None) return;
            Raise(SfFxKind.Interrupted, null, Pawn.Hips.position, Vector3.zero, 0f);
            Say($"{Pawn.DisplayName}: {ThirdName(Piece)} 끊김 ({why})");
            FinishThird();
        }

        /// <summary>The whole of it back to nothing: the match's start, a round's reset (ResetSkill).</summary>
        void ResetThird()
        {
            ClearThird();
            thirdCooldownLeft = ThirdCooldownTotal = 0f;
            sinceAimOff = 99f;
            rightKey = thirdKey = false;
        }

        // ---------------------------------------------------------------- who a blow round a spot gets to

        readonly List<(SwordFightSkills other, Vector3 away)> thirdReached = new List<(SwordFightSkills, Vector3)>();

        /// <summary>The enemies a blow round <paramref name="centre"/> gets to, the nearest first: on the other side, alive
        /// and unprotected (IsEnemy), within <paramref name="radius"/> on the floor, not high over it (D8) and not driving
        /// an ultimate or seized (D1, D10).</summary>
        List<(SwordFightSkills other, Vector3 away)> ThirdReached(Vector3 centre, float radius)
        {
            thirdReached.Clear();
            Vector3 c = Flat(centre);
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                Vector3 d = Flat(other.Pawn.Hips.position) - c;
                if (d.magnitude > radius) continue;
                if (Over(other, centre.y) || !Reaches(other)) continue;
                thirdReached.Add((other, d));
            }
            thirdReached.Sort((a, b) => a.away.sqrMagnitude.CompareTo(b.away.sqrMagnitude));
            return thirdReached;
        }

        // ---------------------------------------------------------------- the sword and the body while it runs

        /// <summary>Where the blade points through a third skill (null: the sword's own).</summary>
        Vector3? ThirdBlade() => Piece == PieceKind.King ? KingDecreeBlade() : ThirdPieceBlade();

        /// <summary>The body's motion through a third skill (SwordFightSkills.Motion.cs, BuildKey).</summary>
        bool ThirdKey(ref BodyKey k) => Piece == PieceKind.King ? KingDecreeKey(ref k) : ThirdPieceKey(ref k);

        // ---------------------------------------------------------------- online (SwordFightSkills.Net.cs)

        // The detail lines as codes on the wire (appended only: the codes before a new one stay).
        static readonly string[] ThirdDetailCodes =
        {
            "", "준비", "꽂기", "회전 베기", "후딜",
            // The other four pieces' (SwordFightSkills.ThirdPieces.cs), appended.
            ThirdSweepText, ThirdHopsText, ThirdTrailText, ThirdDiveText, ThirdUnderText, ThirdLockText, ThirdRiseText, ThirdChainText, ThirdPullText,
        };

        /// <summary>Host: this piece's third skill for the state packet. Only what a client cannot work out itself.</summary>
        void CaptureThird(ref SwordWireFighter w, System.Func<RagdollPawn, byte> refOf)
        {
            w.ThirdTarget = SkillWire.None;
            w.Third = HasThird && (ThirdStage != SfThird.None || thirdCooldownLeft > 0f);
            if (!w.Third) return;
            w.ThirdStage = (byte)ThirdStage;
            w.ThirdCooldown = Mathf.Max(0f, thirdCooldownLeft);
            w.ThirdCooldownTotal = ThirdCooldownTotal;
            if (ThirdStage == SfThird.None) return;
            w.ThirdDetail = Code(ThirdDetailCodes, ThirdDetail);
            w.ThirdTarget = ThirdTarget != null ? refOf(ThirdTarget) : SkillWire.None;
            w.ThirdTime = ThirdTime;
            w.TDx = ThirdDir.x; w.TDy = ThirdDir.y; w.TDz = ThirdDir.z;
            w.Tx = ThirdAt.x; w.Ty = ThirdAt.y; w.Tz = ThirdAt.z;
        }

        /// <summary>Client: the host's word on this piece's third skill.</summary>
        void ApplyThird(in SwordWireFighter w, System.Func<byte, RagdollPawn> pawnOf)
        {
            bool running = w.Third && w.ThirdStage != 0;
            ThirdStage = running ? (SfThird)Mathf.Min(w.ThirdStage, SwordWire.ThirdStages) : SfThird.None;
            ThirdTime = running ? w.ThirdTime : 0f;
            thirdCooldownLeft = w.Third ? w.ThirdCooldown : 0f;
            if (w.Third) ThirdCooldownTotal = w.ThirdCooldownTotal;
            ThirdDetail = running ? Text(ThirdDetailCodes, w.ThirdDetail) : "";
            ThirdTarget = running ? pawnOf(w.ThirdTarget) : null;
            if (!running) return;
            var d = new Vector3(w.TDx, w.TDy, w.TDz);
            if (d.sqrMagnitude > 0.5f) ThirdDir = d;
            ThirdAt = new Vector3(w.Tx, w.Ty, w.Tz);
        }

        /// <summary>Client, between two of the host's packets: the timers run on at the screen's rate.</summary>
        void AdvanceThirdView(float dt, float coolDt)
        {
            if (ThirdStage != SfThird.None) ThirdTime += dt;
            thirdCooldownLeft -= coolDt;
        }

        /// <summary>This PC takes the host role over: a third skill in flight is called off, with its cooldown.</summary>
        void AdoptThird()
        {
            bool mid = ThirdStage != SfThird.None;
            float cd = thirdCooldownLeft, total = ThirdCooldownTotal;
            ClearThird();
            thirdCooldownLeft = Mathf.Max(0f, cd);
            ThirdCooldownTotal = total;
            rightKey = thirdKey = false;
            sinceAimOff = 99f;
            if (mid && thirdCooldownLeft <= 0f && HasThird) StartThirdCooldown();
        }

        // ---------------------------------------------------------------- 연계 베기

        /// <summary>연계 베기 (SwordFeature.Combo): this piece's cut landed on <paramref name="target"/> inside the window a
        /// skill's hit opened and threw it further (SwordFightPawn.Rework.cs, ReworkHit). A moment like the skills', so
        /// the host's link sends it and every screen shows it once.</summary>
        internal void RaiseCombo(RagdollPawn target, Vector3 push)
        {
            if (Pawn == null || target == null) return;
            Vector3 way = Flat(push);
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Flat(Pawn.Facing).normalized;
            Raise(SfFxKind.ComboCut, target, target.bodies[(int)BodyId.Chest].position, way, SwordReworkNow.Tune.ComboPush);
        }
    }
}
