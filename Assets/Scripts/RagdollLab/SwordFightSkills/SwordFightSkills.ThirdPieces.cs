using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-29 (개편판, SwordFeature.Third; the user: "그냥 다 개발 진행해"): the third skills of the other four pieces,
    /// in the frame the king's 왕명 runs in (SwordFightSkills.Third.cs: the key, the rung, the cooldown, the wire).
    /// - the rook's 성채검 (plan 6-2): a second and a half with the sword up, then one low sweep through the half circle
    ///   ahead, right to left. He walks through both, and the half circle goes with him and turns after his camera.
    ///   Whoever the blade passes is thrown the way it goes - unless its feet are more than
    ///   0.35 m off the floor as it passes (a jump clears it);
    /// - the knight's 달빛 행마 (plan 6-4): three knight's moves in a row (2.5 m ahead, 1.25 m aside, the sides in turn),
    ///   through anyone in the way; it turns its back, and 0.8 s on the whole path is cut at once;
    /// - the bishop's 그림자 비숍 (plan 6-3; the user, 2026-12-31: "판 전체 어디에서도 암살자처럼 내려갔다가 밑에 판에 적에서 조작을 할
    ///   수 있게"): he sinks through the board where he stands, his player moves him about under it (bishopUnder at most),
    ///   a click or a jump fixes the spot for half a second, and he bursts up through it;
    /// - the queen's 장미 사슬검 (plan 6-7): the sword thrown as a chain along her aim, the first enemy it reaches is
    ///   dragged to her feet and floored there.
    /// All of it is the host's (StepThird); a client draws what the state and the moments bring.
    /// Nothing here runs without SwordFeature.Third (HasThird).
    /// Not seen in Unity yet.
    /// </summary>
    public partial class SwordFightSkills
    {
        // The detail lines (also codes on the wire: ThirdDetailCodes).
        public const string ThirdSweepText = "쓸기", ThirdHopsText = "행마", ThirdTrailText = "빛길", ThirdDiveText = "잠수",
            ThirdUnderText = "판 밑", ThirdLockText = "고정", ThirdRiseText = "솟구침", ThirdChainText = "사슬",
            ThirdPullText = "끌어오기", ThirdRecoverText = "후딜";

        // The rook's sweep: where the blade was a step ago (degrees: -90 his right, 0 ahead, +90 his left), who it has
        // passed, how many it has thrown.
        float rookAngle;
        readonly HashSet<RagdollPawn> thirdPassed = new HashSet<RagdollPawn>();
        int thirdStruck;

        /// <summary>The rook walks (slower) while his great sword is built and while he sweeps with it (Filter).</summary>
        bool RookWalks => Piece == PieceKind.Rook && EdgeStage == SfEdge.None && (ThirdStage == SfThird.Windup || ThirdStage == SfThird.Active);
        /// <summary>The way a piece that walks through its third skill keeps facing, whichever way it walks (null: the walk's own);
        /// SwordFightPawn.Click.cs hands it to the pawn.</summary>
        internal Vector3? ThirdWalkFace => RookWalks ? ThirdDir : (Vector3?)null;

        // The knight's path (the floor points it turned at and landed on, the start first) and the hop it is at.
        readonly List<Vector3> moonPath = new List<Vector3>();
        readonly List<(SwordFightSkills other, Vector3 away, float along)> moonStruck = new List<(SwordFightSkills, Vector3, float)>();
        int moonHop, moonSide = 1;

        // The bishop under the board: where he went in, where he is, how he moves, how far he has gone, whether his player has
        // asked to come up.
        Vector3 shadeFrom, shadePos, shadeVel, shadeRiseFrom;
        float shadeTravelled;
        bool shadeAsked;
        // How he moves himself along under it: where in a stroke he is (0..1), how hard he goes (0..1), the way his body lies, how far
        // it leans into a turn (degrees).
        float swimPhase, swimGo, swimBank;
        Vector3 swimWay;
        readonly List<(Rigidbody body, bool was)> ghosted = new List<(Rigidbody, bool)>();

        // The queen's chain: who it holds, where it took it from.
        SwordFightSkills thirdPulled;
        Vector3 pullFrom;
        bool chainCaught;
        // Which way the piece she caught faced, how far round the chain turns it (degrees), and (on that piece) until when
        // its arms are held to its sides by the chain.
        Vector3 boundFacing;
        float boundTurn, chainBoundUntil = -1f;

        /// <summary>The bishop is under the board (그림자 비숍): nothing reaches him - no skill (IsEnemy), no ultimate
        /// (SeizedPawn), no sword (his bodies collide with nothing) - and he is not rung out for being under it
        /// (SwordFightMatch). The host's own word where the fight is judged; a PC that only draws him works it out from the
        /// stage it is sent, the same moment (2027-01-01: it was never true there, so the swords of a queen's 왕관 검진 woke for
        /// a bishop under the board on those screens alone, and her dark could take him).</summary>
        public bool Submerged
        {
            get => NetPuppet ? ShadeBelow || Piece == PieceKind.Bishop && ThirdStage == SfThird.Windup && ThirdTime >= Third.bishopDive * Third.bishopOpen : submerged;
            private set => submerged = value;
        }
        bool submerged;

        /// <summary>The knight's path so far, for whoever draws or tests it.</summary>
        public IReadOnlyList<Vector3> MoonPath => moonPath;

        // ---------------------------------------------------------------- the condition (the bishop's)

        /// <summary>Whether this piece's third skill can be begun where it stands (the cooldown aside): always, but the
        /// bishop's, which needs the board under him. Worked out from the bodies and the floor, so any PC can ask.</summary>
        public bool ThirdOpen(out string why)
        {
            why = "";
            if (Piece != PieceKind.Bishop) return true;
            var floor = SwordFightEdgeFloor.Current;
            if (floor == null || !floor.Find()) { why = "발판을 못 찾음"; return false; }
            if (Pawn == null || Pawn.State != PawnState.Active) { why = "넘어져 있음"; return false; }
            Vector3 hips = Pawn.Hips.position;
            if (!floor.OnFloor(hips) || hips.y < floor.Top) { why = "발판 위에서만"; return false; }
            return true;
        }

        // ---------------------------------------------------------------- the start and the end (the frame calls these)

        /// <summary>What a piece's third skill sets as it starts (TryStartThird, after the frame's own).</summary>
        void BeginThirdPiece()
        {
            thirdPassed.Clear();
            thirdStruck = 0;
            moonPath.Clear();
            moonHop = 0;
            thirdPulled = null;
            chainCaught = false;
            switch (Piece)
            {
                case PieceKind.Rook:
                case PieceKind.Knight:
                case PieceKind.Queen:
                    Pawn.Face(ThirdDir);
                    break;
                case PieceKind.Bishop:
                    shadeFrom = Pawn.Hips.position;
                    shadePos = Flat(shadeFrom);
                    shadeVel = Vector3.zero;
                    shadeTravelled = 0f;
                    shadeAsked = false;
                    ThirdDir = AimFlat();
                    ThirdDetail = ThirdDiveText;
                    Pawn.Face(ThirdDir);
                    Raise(SfFxKind.BishopShadeDive, null, Floor(shadeFrom), ThirdDir, Third.bishopDive);
                    break;
            }
        }

        /// <summary>What a piece's third skill lets go of as it ends, however it ends (ClearThird).</summary>
        void EndThirdPiece()
        {
            if (thirdPulled != null)
            {
                if (thirdPulled.Pawn != null && thirdPulled.Pawn.OuterFlying) thirdPulled.Pawn.EndFlight();
                thirdPulled.seizedLeft = 0f;
                thirdPulled = null;
            }
            if (Piece == PieceKind.Bishop && Pawn != null)
            {
                if (Pawn.OuterFlying) Pawn.EndFlight(Vector3.zero);
                PassThrough(false);
                // However it ends while he is under the board (the host's role changing hands, say), he is put back on it: he never
                // falls away from there.
                if (ThirdStage != SfThird.None && !Pawn.NetworkPuppet && Pawn.State == PawnState.Active && Pawn.Hips.position.y < ShadeTop - 0.1f)
                {
                    Vector3 back = ShadeSpot(Flat(ThirdStage == SfThird.Active ? ThirdAt : Pawn.Hips.position));
                    Pawn.Teleport(Floor(new Vector3(back.x, ShadeTop, back.z)) + Vector3.up * (Pawn.standHeight + 0.03f), ThirdDir);
                }
            }
            Ghost(false);
            Submerged = false;
            chainCaught = false;
            thirdPassed.Clear();
            moonStruck.Clear();
        }

        /// <summary>The bishop's bodies (and his sword) collide with nothing while he is under the board, and again as he
        /// comes up. What each was before is kept, so nothing that was off is turned on.</summary>
        void Ghost(bool on)
        {
            if (on == (ghosted.Count > 0)) return;
            if (!on)
            {
                foreach (var (body, was) in ghosted) if (body != null) body.detectCollisions = was;
                ghosted.Clear();
                return;
            }
            if (Pawn == null) return;
            foreach (var body in Pawn.GetComponentsInChildren<Rigidbody>())
            {
                if (body == null) continue;
                ghosted.Add((body, body.detectCollisions));
                body.detectCollisions = false;
            }
            var sword = Fighter != null ? Fighter.SwordBody : null;
            if (sword != null && !sword.transform.IsChildOf(Pawn.transform))
            {
                ghosted.Add((sword, sword.detectCollisions));
                sword.detectCollisions = false;
            }
        }

        SwordFightSkills ThirdSkillsOf(RagdollPawn p)
        {
            if (p == null) return null;
            for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i].Pawn == p) return All[i];
            return null;
        }

        // ---------------------------------------------------------------- the rook: 성채검

        void StepRookKeep()
        {
            var T = Third;
            switch (ThirdStage)
            {
                case SfThird.Windup:
                    if (ThirdTime < T.rookWindup - T.rookSet)
                    {
                        Vector3 aim = AimFlat();
                        float yaw = Mathf.MoveTowardsAngle(Mathf.Atan2(ThirdDir.x, ThirdDir.z) * Mathf.Rad2Deg, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, T.rookTurn * Time.fixedDeltaTime) * Mathf.Deg2Rad;
                        ThirdDir = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                    }
                    Pawn.Face(ThirdDir);
                    if (ThirdTime < T.rookWindup) break;
                    SetThird(SfThird.Active, ThirdSweepText);
                    ThirdAt = Floor(Pawn.Hips.position);
                    rookAngle = -90.01f;
                    thirdPassed.Clear();
                    thirdStruck = 0;
                    Raise(SfFxKind.RookKeepSweep, null, ThirdAt, ThirdDir, T.rookRadius);
                    Say($"{Pawn.DisplayName}: 성채검 — 앞 반원 {T.rookRadius:0.0} m를 쓸어 냄");
                    break;
                case SfThird.Active:
                {
                    Pawn.Face(ThirdDir);
                    ThirdAt = Floor(Pawn.Hips.position);   // the half circle goes with him
                    float now = Mathf.Lerp(-90f, 90f, Mathf.Clamp01(ThirdTime / Mathf.Max(0.02f, T.rookSweep)));
                    RookKeepCut(now);
                    rookAngle = now;
                    if (ThirdTime >= T.rookSweep) SetThird(SfThird.Recovery, ThirdRecoverText);
                    break;
                }
                case SfThird.Recovery:
                    if (ThirdTime >= T.rookRecovery) FinishThird();
                    break;
            }
        }

        /// <summary>The blade has come round to <paramref name="now"/> degrees: everyone in the half circle it has gone
        /// by since the last step is judged, once - thrown the way the blade goes, or cleared if it is in the air.</summary>
        void RookKeepCut(float now)
        {
            var T = Third;
            Vector3 f = ThirdDir, side = Vector3.Cross(Vector3.up, f), c = Flat(ThirdAt);
            thirdReached.Clear();
            foreach (var other in All)
            {
                if (!IsEnemy(other) || thirdPassed.Contains(other.Pawn)) continue;
                Vector3 d = Flat(other.Pawn.Hips.position) - c;
                float ahead = Vector3.Dot(d, f);
                if (ahead < 0f || d.magnitude > T.rookRadius) continue;
                float at = Mathf.Atan2(-Vector3.Dot(d, side), ahead) * Mathf.Rad2Deg;
                if (at > now) continue;   // the blade has not got there yet
                thirdPassed.Add(other.Pawn);
                // Plan 6-2: feet more than 0.35 m off the floor as the blade goes by - it passes under.
                if (other.Pawn.Hips.position.y - other.Pawn.standHeight - ThirdAt.y > T.rookJump)
                {
                    Say($"{Pawn.DisplayName} → {other.Pawn.DisplayName}: 성채검 — 뛰어서 피함");
                    continue;
                }
                if (!Reaches(other)) continue;
                thirdReached.Add((other, d));
            }
            // The ones nearer where the blade came from first.
            thirdReached.Sort((a, b) => RookAngleOf(a.away, f, side).CompareTo(RookAngleOf(b.away, f, side)));
            for (int i = 0; i < thirdReached.Count; i++)
            {
                var (other, d) = thirdReached[i];
                float at = RookAngleOf(d, f, side) * Mathf.Deg2Rad;
                // The way the blade is going where it meets the piece, and a little away from him.
                Vector3 along = -f * Mathf.Sin(at) - side * Mathf.Cos(at);
                Vector3 way = along * 0.85f + (d.sqrMagnitude > 1e-4f ? d.normalized : f) * 0.35f;
                Hit(other, way.normalized, SwordThird.Push(T.rookPush, thirdStruck), "성채검", SfFxKind.RookKeepHit, thirdStruck);
                thirdStruck++;
            }
        }

        static float RookAngleOf(Vector3 d, Vector3 f, Vector3 side) => Mathf.Atan2(-Vector3.Dot(d, side), Vector3.Dot(d, f)) * Mathf.Rad2Deg;

        /// <summary>When the parts of the great sword shut on it (s into the windup) and how far each knocks it down; the last is
        /// the spearhead. The picture and his arm keep to it (SwordFightSkillFx.RookKeep.cs); no judgment does.</summary>
        internal static readonly (float at, float jolt)[] RookBeats =
        {
            (0.40f, 0.035f), (0.52f, 0.045f), (0.64f, 0.035f), (0.77f, 0.04f), (0.89f, 0.045f), (1.01f, 0.05f), (1.14f, 0.10f),
        };

        /// <summary>Where his blade points as the castle is built on it, <paramref name="t"/> s into the windup: held out
        /// ahead and to his right, where his own camera has all of it too, knocked by every part that shuts, then swung over to his right.</summary>
        internal static Vector3 RookKeepBlade(float t, Vector3 f, Vector3 home)
        {
            float pace = Third.rookWindup / 1.5f;
            t /= Mathf.Max(0.1f, pace);
            Vector3 side = Vector3.Cross(Vector3.up, f);
            Vector3 held = (f * 0.52f + Vector3.up * 0.46f + side * 0.72f).normalized;
            Vector3 over = (Vector3.up * 0.50f + side * 0.85f - f * 0.22f).normalized;
            float sag = 0f;
            foreach (var (at, jolt) in RookBeats)
            {
                float since = (t - at) / 0.045f;
                if (since > 0f) sag += jolt * since * Mathf.Exp(1f - since);
            }
            Vector3 way = Vector3.Slerp(home, held, Smooth(t / 0.30f));
            way = (way + (f * 0.6f - Vector3.up) * sag).normalized;
            way = Vector3.Slerp(way, over, Sm(1.22f, 1.38f, t));
            return Vector3.Slerp(way, RookSweepBlade(0f, f), Sm(1.35f, 1.5f, t));
        }

        /// <summary>And in the sweep, <paramref name="share"/> (0..1) of the way round from his right to his left: the judged angle.</summary>
        internal static Vector3 RookSweepBlade(float share, Vector3 f)
        {
            float a = Mathf.Lerp(-90f, 90f, share) * Mathf.Deg2Rad;
            return (f * Mathf.Cos(a) - Vector3.Cross(Vector3.up, f) * Mathf.Sin(a) - Vector3.up * 0.16f).normalized;
        }

        /// <summary>How far round the rook's sweep is (0..1), on any PC.</summary>
        public float RookSweep => Piece == PieceKind.Rook && ThirdStage == SfThird.Active ? Mathf.Clamp01(ThirdTime / Mathf.Max(0.02f, Third.rookSweep))
            : Piece == PieceKind.Rook && ThirdStage == SfThird.Recovery ? 1f : 0f;

        // ---------------------------------------------------------------- the knight: 달빛 행마

        void StepKnightMoon()
        {
            var T = Third;
            switch (ThirdStage)
            {
                case SfThird.Windup:
                {
                    Pawn.Face(ThirdDir);
                    if (ThirdTime < T.knightWindup) break;
                    moonPath.Clear();
                    moonPath.Add(Floor(Pawn.Hips.position));
                    moonHop = 0;
                    // The first step aside goes the way the player leans (to the right with no lean).
                    Vector3 side = Vector3.Cross(Vector3.up, ThirdDir);
                    moonSide = Vector3.Dot(Flat(rawMove), side) < -0.1f ? -1 : 1;
                    SetThird(SfThird.Active, ThirdHopsText);
                    MoonHops();
                    break;
                }
                case SfThird.Active:
                    if (ThirdDetail == ThirdHopsText)
                    {
                        MoonHops();
                        // The three moves take their time whether or not all three could be made, so the path's cut
                        // comes at the same moment on every screen.
                        if (ThirdTime >= T.knightHops * T.knightHopTime)
                        {
                            SetThird(SfThird.Active, ThirdTrailText);
                            Pawn.Face(-ThirdDir);
                        }
                        break;
                    }
                    Pawn.Face(-ThirdDir);   // its back to the path
                    if (ThirdTime < T.knightLinger) break;
                    MoonCut();
                    SetThird(SfThird.Recovery, ThirdRecoverText);
                    break;
                case SfThird.Recovery:
                    if (ThirdTime >= T.knightRecovery) FinishThird();
                    break;
            }
        }

        void MoonHops()
        {
            var T = Third;
            while (moonHop < T.knightHops && ThirdTime >= moonHop * T.knightHopTime - 1e-4f)
            {
                if (!MoonHop()) { moonHop = T.knightHops; break; }
                moonHop++;
            }
        }

        /// <summary>One knight's move from where the path ends: ahead, then aside - the other side if this one is off
        /// the board, broken or walled. False when it cannot be made (the knight stays where it is).</summary>
        bool MoonHop()
        {
            var T = Third;
            Vector3 from = moonPath[moonPath.Count - 1], f = ThirdDir, side = Vector3.Cross(Vector3.up, f);
            Vector3 corner = from + f * T.knightAhead;
            if (!HasFloor(Flat(corner)) || WallDistance(from, f, T.knightAhead) < T.knightAhead - 0.05f)
            {
                Say($"{Pawn.DisplayName}: 달빛 행마 — 앞이 막혀 멈춤");
                return false;
            }
            for (int tries = 0; tries < 2; tries++)
            {
                int s = tries == 0 ? moonSide : -moonSide;
                Vector3 end = corner + side * (s * T.knightAside);
                if (!HasFloor(Flat(end)) || WallDistance(corner, side * s, T.knightAside) < T.knightAside - 0.05f) continue;
                Vector3 cornerGround = Floor(corner), ground = Floor(end);
                Pawn.Teleport(ground + Vector3.up * (Pawn.standHeight + 0.02f), f);
                moonPath.Add(cornerGround);
                moonPath.Add(ground);
                // dir = the way it goes, size = how far aside (+ to its right; to its left a joining PC reads 0, KnightMoonHopFx), order = which move.
                Raise(SfFxKind.KnightMoonHop, null, ground, f, s * T.knightAside, moonHop);
                moonSide = -s;
                return true;
            }
            Say($"{Pawn.DisplayName}: 달빛 행마 — 양옆이 막혀 멈춤");
            return false;
        }

        /// <summary>The path is cut: everyone within half a metre of it thrown away from it, those nearer its start
        /// further (100 / 70 / 50%).</summary>
        void MoonCut()
        {
            var T = Third;
            moonStruck.Clear();
            if (moonPath.Count >= 2)
            {
                foreach (var other in All)
                {
                    if (!IsEnemy(other)) continue;
                    Vector3 p = Flat(other.Pawn.Hips.position);
                    float best = float.MaxValue, bestAlong = 0f, run = 0f;
                    Vector3 away = Vector3.zero;
                    for (int i = 0; i + 1 < moonPath.Count; i++)
                    {
                        Vector3 a = Flat(moonPath[i]), b = Flat(moonPath[i + 1]), ab = b - a;
                        float len = ab.magnitude;
                        if (len < 1e-3f) continue;
                        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / (len * len));
                        Vector3 off = p - (a + ab * t);
                        if (off.magnitude < best)
                        {
                            best = off.magnitude;
                            bestAlong = run + len * t;
                            away = off.sqrMagnitude > 0.0025f ? off.normalized : Vector3.Cross(Vector3.up, ab / len);
                        }
                        run += len;
                    }
                    if (best > T.knightHalf) continue;
                    if (Over(other, moonPath[0].y) || !Reaches(other)) continue;
                    moonStruck.Add((other, away, bestAlong));
                }
                moonStruck.Sort((x, y) => x.along.CompareTo(y.along));
                for (int i = 0; i < moonStruck.Count; i++)
                    Hit(moonStruck[i].other, moonStruck[i].away, SwordThird.Push(T.knightPush, i), "달빛 행마", SfFxKind.KnightMoonHit, i);
            }
            Raise(SfFxKind.KnightMoonCut, null, moonPath.Count > 0 ? moonPath[moonPath.Count - 1] : Floor(Pawn.Hips.position), ThirdDir, T.knightHalf, moonStruck.Count);
            Say($"{Pawn.DisplayName}: 달빛 행마 — 빛길이 베임, 적 {moonStruck.Count}명");
        }

        // ---------------------------------------------------------------- the bishop: 그림자 비숍

        float ShadeTop
        {
            get
            {
                var floor = SwordFightEdgeFloor.Current;
                return floor != null && floor.Find() ? floor.Top : shadeFrom.y - (Pawn != null ? Pawn.standHeight : 0.9f);
            }
        }

        /// <summary>His player's click (or jump) while he is under the board: he comes up where he is (Filter, StepThird).</summary>
        void AskShadeRise()
        {
            if (Piece == PieceKind.Bishop && ThirdStage == SfThird.Active && ThirdDetail == ThirdUnderText && ThirdTime >= Third.bishopLeast) shadeAsked = true;
        }

        void StepBishopShade(float dt)
        {
            var T = Third;
            switch (ThirdStage)
            {
                case SfThird.Windup:
                {
                    // The shadow opens under him (he can still be struck, standing); then he goes straight down into it. From the
                    // moment he leaves the floor nothing reaches him and his bodies touch nothing: he is never carried over the
                    // edge, and cannot be knocked loose half way.
                    float open = T.bishopDive * T.bishopOpen;
                    if (ThirdTime < open) { Pawn.Face(ThirdDir); break; }
                    if (!Submerged)
                    {
                        Submerged = true;
                        Ghost(true);
                        shadeFrom = Pawn.Hips.position;
                        shadePos = Flat(shadeFrom);
                    }
                    Vector3 pos = ShadeSinkAt(ThirdTime), next = ShadeSinkAt(ThirdTime + dt);
                    Pawn.Fly(pos, (next - pos) / dt, -90f * Sm(T.bishopDive * 0.72f, T.bishopDive, ThirdTime), default, 24f);
                    if (ThirdTime < T.bishopDive) break;
                    shadeVel = Vector3.zero;
                    shadeTravelled = 0f;
                    shadeAsked = false;
                    swimPhase = swimGo = swimBank = 0f;
                    swimWay = ThirdDir;
                    ThirdAt = new Vector3(shadePos.x, ShadeTop, shadePos.z);
                    SetThird(SfThird.Active, ThirdUnderText);
                    Say($"{Pawn.DisplayName}: 그림자 비숍 — 판 밑으로 사라짐");
                    break;
                }
                case SfThird.Active:
                    if (ThirdDetail == ThirdUnderText) ShadeTravel(dt);
                    else
                    {
                        // Drawn down and upright under the spot, then up.
                        float u = Mathf.Clamp01(ThirdTime / Mathf.Max(0.05f, T.bishopLock));
                        Pawn.Face(ThirdDir);
                        Pawn.Fly(new Vector3(ThirdAt.x, ShadeTop - T.bishopDepth - 0.7f * Smooth(u * 1.3f), ThirdAt.z), Vector3.zero, -90f * (1f - Smooth(u * 1.6f)), default, 18f);
                        if (ThirdTime >= T.bishopLock) ShadeRise();
                    }
                    break;
                case SfThird.Recovery:
                    if (ThirdDetail == ThirdRiseText)
                    {
                        // Out of the floor and two metres up, once round himself, and down again on the spot, carried all the way
                        // (he lands on his feet). His bodies are solid again as his feet clear the floor.
                        float air = Mathf.Max(0.1f, T.bishopAir), u = Mathf.Clamp01(ThirdTime / air);
                        Vector3 pos = shadeRiseFrom + Vector3.up * ShadeAirAt(u), next = shadeRiseFrom + Vector3.up * ShadeAirAt(u + dt / air);
                        if (pos.y >= shadeRiseFrom.y) Ghost(false);
                        Pawn.Face(Quaternion.AngleAxis(-360f * Smooth(ThirdTime / ShadeSpin), Vector3.up) * ThirdDir);
                        Pawn.Fly(pos, (next - pos) / dt, 0f, default, 26f);
                        if (u < 1f) break;
                        Ghost(false);
                        Pawn.EndFlight(Vector3.zero);
                        PassThrough(false);
                        SetThird(SfThird.Recovery, ThirdRecoverText);
                        break;
                    }
                    if (ThirdTime >= T.bishopRecovery) FinishThird();
                    break;
            }
        }

        /// <summary>Where his hips are as he sinks, <paramref name="time"/> s into the windup.</summary>
        Vector3 ShadeSinkAt(float time)
        {
            var T = Third;
            float open = T.bishopDive * T.bishopOpen, u = Mathf.Clamp01((time - open) / Mathf.Max(0.05f, T.bishopDive - open));
            return new Vector3(shadePos.x, Mathf.Lerp(shadeFrom.y, ShadeTop - T.bishopDepth, u * u * (1.6f - 0.6f * u)), shadePos.z);
        }

        /// <summary>His height over standing on the spot (m), <paramref name="u"/> (0..1) of the way through the leap.</summary>
        static float ShadeAirAt(float u)
        {
            // Shot up; then he hangs, and drops at the last.
            float top = Third.bishopRise, up = ShadeUp / Mathf.Max(ShadeUp * 1.5f, Third.bishopAir);
            u = Mathf.Clamp01(u);
            if (u < up) { float k = 1f - u / up; return Mathf.Lerp(-1.1f, top, 1f - k * k * k); }
            float d = (u - up) / (1f - up);
            return top * (1f - d * d * d);
        }

        /// <summary>From under the board to the top of the leap, and once round himself (s).</summary>
        const float ShadeUp = 0.26f, ShadeSpin = 0.385f;

        /// <summary>Where the camera follows while he is off the board (null: his body, as always): just under the board where he
        /// is. Worked out from what every PC is sent. <see cref="ShadeBelow"/>: and it looks up from below.</summary>
        Vector3? ShadeCamera
        {
            get
            {
                if (!ShadeBelow || Pawn == null) return null;
                // (2027-01-01) On a PC that only draws him, where he is drawn: the point it is sent steps with the packets and is the
                // playback delay ahead of his body (the camera went up to 0.9 m before him, in jerks).
                Vector3 at = NetPuppet ? Pawn.Hips.position : ThirdAt;
                return new Vector3(at.x, ShadeTop - 1.25f, at.z);
            }
        }

        /// <summary>He is under the board and his player looks up at it (any PC).</summary>
        public bool ShadeBelow => Piece == PieceKind.Bishop && ThirdStage == SfThird.Active;

        /// <summary>How long he can still stay under the board (s; 0: he is not, or he is on his way up already). Any PC.</summary>
        public float ShadeLeft => ShadeBelow && ThirdDetail == ThirdUnderText ? Mathf.Max(0.01f, Third.bishopUnder - ThirdTime) : 0f;

        /// <summary>Under the board his player moves him, as he would walk: on his back just below it, head first, hauling himself
        /// along it (ShadeSwim), at the shadow's speed, never out past the board's edge. He comes up when he is asked to, or when his time is out.</summary>
        void ShadeTravel(float dt)
        {
            var T = Third;
            var floor = SwordFightEdgeFloor.Current;
            Vector3 want = Vector3.ClampMagnitude(Flat(rawMove), 1f) * T.bishopSpeed;
            shadeVel = Vector3.MoveTowards(shadeVel, want, T.bishopTurn * dt);
            Vector3 to = shadePos + shadeVel * dt;
            if (floor != null && floor.Find())
            {
                const float In = 0.55f;
                var a = floor.Area;
                to.x = Mathf.Clamp(to.x, a.xMin + In, a.xMax - In);
                to.z = Mathf.Clamp(to.z, a.yMin + In, a.yMax - In);
            }
            Vector3 vel = (to - shadePos) / dt;
            shadeTravelled += (to - shadePos).magnitude;
            shadePos = to;
            if (vel.sqrMagnitude > 0.6f) ThirdDir = vel.normalized;
            ThirdAt = new Vector3(shadePos.x, ShadeTop, shadePos.z);
            ShadeSwim(vel, dt);
            if (shadeAsked || ThirdTime >= T.bishopUnder) ShadeLock();
        }

        /// <summary>2026-12-31 (the user: "판 아래로 가서 움직이는 애니메이션 동작을 넣을 것"): how his body goes along under the board, face
        /// up to it. A stroke is a pull: the free hand reaches ahead along the board, that shoulder up to it, and is drawn down to
        /// his side; his legs beat twice; he lies flatter the faster he goes and leans into his turns. Where he stops he hangs
        /// there, half upright, treading slowly. The arm and the legs are ShadeSwimKey's.</summary>
        void ShadeSwim(Vector3 vel, float dt)
        {
            var T = Third;
            const float Slow = 0.55f, Fast = 1.7f, Turn = 620f;   // strokes a second, degrees a second
            swimGo = Mathf.MoveTowards(swimGo, Mathf.Clamp01(vel.magnitude / Mathf.Max(0.1f, T.bishopSpeed)), dt * 5f);
            swimPhase = Mathf.Repeat(swimPhase + dt * Mathf.Lerp(Slow, Fast, swimGo), 1f);
            float left = Vector3.SignedAngle(swimWay, ThirdDir, Vector3.up), turned = Mathf.Clamp(left, -Turn * dt, Turn * dt);
            swimWay = (Quaternion.AngleAxis(turned, Vector3.up) * swimWay).normalized;
            swimBank = Mathf.Lerp(swimBank, Mathf.Clamp(-turned / dt * 0.11f, -36f, 36f), 1f - Mathf.Exp(-9f * dt));
            float a = swimPhase * Mathf.PI * 2f, rate = Mathf.Lerp(Slow, Fast, swimGo) * Mathf.PI * 2f;
            float roll = swimBank + Mathf.Lerp(9f, 34f, swimGo) * Mathf.Cos(a);
            float tilt = Mathf.Lerp(-52f, -82f, Smooth(swimGo)) + Mathf.Lerp(4f, 9f, swimGo) * Mathf.Sin(a);
            float bob = Mathf.Lerp(0.05f, 0.08f, swimGo);
            // His length snakes to either side of the way he goes, a quarter behind the roll: his own player sees him from behind and below.
            Vector3 length = Quaternion.AngleAxis(Mathf.Lerp(3f, 13f, swimGo) * Mathf.Sin(a), Vector3.up) * swimWay;
            // (Face turned off his length, the tilt's axis not: that is a roll about it.)
            Pawn.Face(Quaternion.AngleAxis(roll, Vector3.up) * -length);
            Pawn.Fly(new Vector3(shadePos.x, ShadeTop - T.bishopDepth + bob * Mathf.Cos(a), shadePos.z), vel - Vector3.up * (bob * rate * Mathf.Sin(a)),
                tilt, Vector3.Cross(Vector3.up, -length), 24f);
        }

        /// <summary>The free arm through one stroke, in the chest's frame (x to his right, y to his head, z up to the board): ahead,
        /// pulled down before him to the hip, out and round ahead again.</summary>
        static readonly (float at, Vector3 way)[] SwimArm =
        {
            (0f, new Vector3(-0.10f, 0.95f, 0.40f)), (0.22f, new Vector3(-0.85f, 0.35f, 0.60f)), (0.45f, new Vector3(-0.60f, -0.85f, 0.25f)),
            (0.68f, new Vector3(-0.98f, -0.20f, 0f)), (0.86f, new Vector3(-0.75f, 0.70f, 0.05f)), (1f, new Vector3(-0.10f, 0.95f, 0.40f)),
        };

        BodyKey ShadeSwimKey()
        {
            float a = swimPhase * Mathf.PI * 2f, go = swimGo, beat = Mathf.Sin(a * 2f) * Mathf.Lerp(0.4f, 1f, go);
            int i = 1;
            while (i < SwimArm.Length - 1 && swimPhase > SwimArm[i].at) i++;
            Vector3 arm = Vector3.Slerp(SwimArm[i - 1].way.normalized, SwimArm[i].way.normalized, Mathf.InverseLerp(SwimArm[i - 1].at, SwimArm[i].at, swimPhase));
            var k = Upper(0f, 0f, new Vector3(-5f + 7f * Mathf.Sin(a), 0f, -9f * Mathf.Cos(a) * go), new Vector3(-16f, 0f, 9f * Mathf.Cos(a) * go));
            // (Hanging still he only sculls: the arm stays out to his side.)
            k.armL = Vector3.Slerp(new Vector3(-0.85f, 0.25f, 0.45f).normalized, arm, Mathf.Lerp(0.45f, 1f, go)); k.armW = 1f;
            k.legs = true; k.thighL = 56f * beat; k.thighR = -56f * beat; k.splay = 9f; k.foot = 16f;
            return k;
        }

        /// <summary>The spot is fixed: where he is, or the nearest whole floor if that spot is broken or erased. It shows for half
        /// a second, then he comes up through it.</summary>
        void ShadeLock()
        {
            var T = Third;
            shadePos = ShadeSpot(shadePos);
            shadeVel = Vector3.zero;
            ThirdAt = Floor(new Vector3(shadePos.x, ShadeTop, shadePos.z));
            SetThird(SfThird.Active, ThirdLockText);
            Raise(SfFxKind.BishopShadeLock, null, ThirdAt, ThirdDir, T.bishopRadius);
            Say($"{Pawn.DisplayName}: 그림자 비숍 — 자리 고정 ({shadeTravelled:0.0} m 이동)");
        }

        static Vector3 ShadeSpot(Vector3 flat)
        {
            if (ShadeSpotGood(flat)) return flat;
            for (float r = 0.5f; r <= 6f; r += 0.5f)
                for (int i = 0; i < 12; i++)
                {
                    Vector3 p = flat + Quaternion.AngleAxis(30f * i, Vector3.up) * Vector3.forward * r;
                    if (ShadeSpotGood(p)) return p;
                }
            return flat;
        }

        static bool ShadeSpotGood(Vector3 flat)
        {
            var floor = SwordFightEdgeFloor.Current;
            Vector3 p = Flat(flat);
            if (floor != null && floor.Find() && !floor.OnFloor(p + Vector3.up * floor.Top)) return false;
            return HasFloor(p);
        }

        /// <summary>He bursts up through the spot: everyone within the X cut's reach thrown away from it and up a little
        /// (one standing right on it, the way the shadow came), the nearest furthest.</summary>
        void ShadeRise()
        {
            var T = Third;
            Submerged = false;
            shadeRiseFrom = ThirdAt + Vector3.up * (Pawn.standHeight + 0.03f);
            if (Pawn.OuterFlying) Pawn.EndFlight(Vector3.zero);
            Pawn.Teleport(shadeRiseFrom + Vector3.up * ShadeAirAt(0f), ThirdDir);   // (still through the floor: Ghost)
            PassThrough(true);   // through whoever stands on the spot, until he is down again
            var reached = ThirdReached(ThirdAt, T.bishopRadius);
            for (int i = 0; i < reached.Count; i++)
            {
                var (other, d) = reached[i];
                Vector3 way = d.magnitude > 0.2f ? d.normalized : ThirdDir;
                Hit(other, way, SwordThird.Push(T.bishopPush, i), "그림자 비숍", SfFxKind.BishopShadeHit, i, T.bishopLift);
            }
            Raise(SfFxKind.BishopShadeRise, null, ThirdAt, ThirdDir, T.bishopRadius, reached.Count);
            Say($"{Pawn.DisplayName}: 그림자 비숍 — 솟구침, 반경 {T.bishopRadius:0.00} m 안 적 {reached.Count}명");
            SetThird(SfThird.Recovery, ThirdRiseText);
        }

        // ---------------------------------------------------------------- the queen: 장미 사슬검

        void StepQueenChain(float dt)
        {
            var T = Third;
            switch (ThirdStage)
            {
                case SfThird.Windup:
                    Pawn.Face(ThirdDir);
                    if (ThirdTime < T.queenWindup) break;
                    SetThird(SfThird.Active, ThirdChainText);
                    ThirdAt = Floor(Pawn.Hips.position);
                    Raise(SfFxKind.QueenChainThrow, null, ThirdAt, ThirdDir, T.queenChain);
                    Say($"{Pawn.DisplayName}: 장미 사슬검 — 사슬을 던짐");
                    break;
                case SfThird.Active:
                    Pawn.Face(ThirdDir);
                    if (ThirdDetail == ThirdChainText) ChainFlies();
                    else ChainPulls(dt);
                    break;
                case SfThird.Recovery:
                    if (ThirdTime >= (chainCaught ? T.queenCaughtRecovery : T.queenMissRecovery)) FinishThird();
                    break;
            }
        }

        /// <summary>The chain's tip runs out along her aim; the first enemy it reaches is taken.</summary>
        void ChainFlies()
        {
            var T = Third;
            Vector3 origin = Floor(Pawn.Hips.position);
            float most = Mathf.Min(T.queenChain, WallDistance(origin, ThirdDir, T.queenChain));
            float reach = Mathf.Min(most, T.queenChain * ThirdTime / Mathf.Max(0.05f, T.queenChainTime));
            ThirdAt = origin + ThirdDir * reach;
            SwordFightSkills best = null;
            float bestAlong = float.MaxValue;
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                Vector3 d = Flat(other.Pawn.Hips.position - origin);
                float along = Vector3.Dot(d, ThirdDir);
                if (along <= 0.3f || along > reach || along >= bestAlong) continue;
                if ((d - ThirdDir * along).magnitude > T.queenChainHalf) continue;
                if (Over(other, origin.y) || !Reaches(other)) continue;
                best = other;
                bestAlong = along;
            }
            if (best != null && best.ShieldTakes(this, SfFxKind.QueenChainHit))
            {
                // 2026-12-31: a king's shield turns the chain: it ends there and comes back with nobody.
                ThirdAt = origin + ThirdDir * bestAlong;
                best.ShieldStops(this, SfFxKind.QueenChainHit, "장미 사슬검", ThirdDir);
                Raise(SfFxKind.QueenChainMiss, null, ThirdAt, ThirdDir, bestAlong);
                SetThird(SfThird.Recovery, ThirdRecoverText);
                return;
            }
            if (best != null)
            {
                thirdPulled = best;
                chainCaught = true;
                pullFrom = best.Pawn.Hips.position;
                ThirdTarget = best.Pawn;
                // It is hers until it is at her feet: what it was doing ends, no other blow lands on it meanwhile.
                best.Seize(T.queenBind + T.queenPull + 0.15f);
                // The chain goes round it clockwise and turns it with it, ending face to face with her.
                boundFacing = Flat(best.Pawn.Facing).sqrMagnitude > 1e-4f ? Flat(best.Pawn.Facing).normalized : -ThirdDir;
                boundTurn = Mathf.Repeat(Vector3.SignedAngle(boundFacing, -ThirdDir, Vector3.up), 360f);
                boundTurn += 360f * Mathf.Round(T.queenTurns - boundTurn / 360f);
                best.Fighter.StopCombat();
                SetThird(SfThird.Active, ThirdPullText);
                Raise(SfFxKind.QueenChainCatch, best.Pawn, best.Pawn.bodies[(int)BodyId.Chest].position, ThirdDir, bestAlong);
                Say($"{Pawn.DisplayName} → {best.Pawn.DisplayName}: 장미 사슬검 — 감음 ({bestAlong:0.0} m)");
                return;
            }
            if (reach < most - 1e-3f) return;
            Raise(SfFxKind.QueenChainMiss, null, ThirdAt, ThirdDir, reach);
            Say($"{Pawn.DisplayName}: 장미 사슬검 — 빗나감");
            SetThird(SfThird.Recovery, ThirdRecoverText);
        }

        /// <summary>How far through the winding and the pull she is, 0..1 (the piece turns by it, the chain is drawn by it).</summary>
        public float ChainWound => Mathf.Clamp01(ThirdTime / Mathf.Max(0.05f, Third.queenBind + Third.queenPull));

        /// <summary>The chain winds round the piece it caught where it stands, turning it; then it is dragged, still turning, to
        /// a step and a half before her and floored there (no throw).</summary>
        void ChainPulls(float dt)
        {
            var T = Third;
            var held = thirdPulled;
            if (held == null || held.Pawn == null || held.Fighter == null || !held.Fighter.Alive)
            {
                if (held != null) { if (held.Pawn != null && held.Pawn.OuterFlying) held.Pawn.EndFlight(); held.seizedLeft = 0f; }
                thirdPulled = null;
                SetThird(SfThird.Recovery, ThirdRecoverText);
                return;
            }
            Vector3 feet = Floor(Pawn.Hips.position) + ThirdDir * T.queenPullTo;
            Vector3 dest = feet + Vector3.up * held.Pawn.standHeight;
            float len = Mathf.Max(0.05f, T.queenPull);
            float u = Mathf.Clamp01((ThirdTime - T.queenBind) / len), next = Mathf.Clamp01((ThirdTime + dt - T.queenBind) / len);
            // Plucked off its feet as the coils close; a pull that starts hard and comes in easy.
            Vector3 Where(float time, float k) =>
                Vector3.Lerp(pullFrom + Vector3.up * (0.12f * Smooth(time / Mathf.Max(0.05f, T.queenBind))), dest, Smooth(Mathf.Pow(k, 0.8f)));
            Vector3 pos = Where(ThirdTime, u), ahead = Where(ThirdTime + dt, next);
            held.Pawn.Fly(pos, (ahead - pos) / dt, 0f, default, 20f);
            held.Pawn.Face(Quaternion.AngleAxis(boundTurn * Smooth(ChainWound), Vector3.up) * boundFacing);
            held.chainBoundUntil = Time.fixedTime + dt * 2.5f;
            ThirdAt = Floor(held.Pawn.Hips.position);
            if (u < 1f) return;
            held.Pawn.EndFlight(Vector3.zero);
            held.seizedLeft = 0f;   // the blow below is hers: it lands as the step ends
            thirdPulled = null;
            Hit(held, -ThirdDir, 0f, "장미 사슬검", SfFxKind.QueenChainHit, 0, 0f, 1f, SwordThird.Knockdown);
            Say($"{Pawn.DisplayName} → {held.Pawn.DisplayName}: 장미 사슬검 — 끌어와 넘어뜨림");
            SetThird(SfThird.Recovery, ThirdRecoverText);
        }

        // ---------------------------------------------------------------- the sword and the body while they run

        /// <summary>Where the blade points through one of these (null: the sword's own).</summary>
        Vector3? ThirdPieceBlade()
        {
            var T = Third;
            Vector3 f = Flat(ThirdDir).sqrMagnitude > 1e-4f ? Flat(ThirdDir).normalized : Flat(Pawn.Facing).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, f);
            Vector3 home = Fighter != null ? Fighter.HomeBlade : f;
            switch (Piece)
            {
                case PieceKind.Rook:
                {
                    switch (ThirdStage)
                    {
                        // Held up ahead while the castle is built on it, laid down to his right in the last of it.
                        case SfThird.Windup: return RookKeepBlade(ThirdTime, f, home);
                        case SfThird.Active: return RookSweepBlade(RookSweep, f);
                        case SfThird.Recovery: return Vector3.Slerp(RookSweepBlade(1f, f), home, Smooth(ThirdTime / Mathf.Max(0.05f, T.rookRecovery)));
                    }
                    return null;
                }
                case PieceKind.Knight:
                {
                    Vector3 trailing = (-f * 0.7f - Vector3.up * 0.45f + side * 0.3f).normalized;
                    // (Its back is to the path from here: f is the way it came, the pawn faces -f.)
                    Vector3 raised = (Vector3.up + f * 0.15f).normalized, lowered = (-f * 0.35f - Vector3.up).normalized;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup: return Vector3.Slerp(home, trailing, Smooth(ThirdTime / Mathf.Max(0.02f, T.knightWindup)));
                        case SfThird.Active:
                            if (ThirdDetail == ThirdHopsText) return trailing;
                            // Held up, and brought down as the path is cut.
                            return Vector3.Slerp(Vector3.Slerp(trailing, raised, Smooth(ThirdTime / 0.25f)), lowered, Sm(T.knightLinger - 0.14f, T.knightLinger, ThirdTime));
                        case SfThird.Recovery: return Vector3.Slerp(lowered, home, Smooth(ThirdTime / Mathf.Max(0.05f, T.knightRecovery)));
                    }
                    return null;
                }
                case PieceKind.Bishop:
                {
                    // Point down as the shadow opens and he follows it in; ahead of him, the way he goes, under the board; then
                    // up through the spot first, and across as he turns.
                    Vector3 drop = (Vector3.down + f * 0.25f + side * 0.15f).normalized, held = (f + Vector3.up * 0.22f).normalized;
                    Vector3 high = (Vector3.up + side * 0.12f).normalized, low = (-side * 0.7f - Vector3.up * 0.3f + f * 0.5f).normalized;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup: return Vector3.Slerp(home, drop, Smooth(ThirdTime / 0.16f));
                        case SfThird.Active:
                            if (ThirdDetail == ThirdLockText) return Vector3.Slerp(held, high, Smooth(ThirdTime / 0.25f));
                            // The sword hand answers the pull: out to its side and back ahead.
                            held = (held + side * (0.30f * swimGo * Mathf.Sin(swimPhase * Mathf.PI * 2f))).normalized;
                            return Vector3.Slerp(drop, held, Smooth(ThirdTime / 0.2f));
                        case SfThird.Recovery:
                            if (ThirdDetail == ThirdRiseText)
                            {
                                // Up, and flung out level as he spins: the two cuts.
                                Vector3 out_ = (Quaternion.AngleAxis(-360f * Smooth(ThirdTime / ShadeSpin), Vector3.up) * side - Vector3.up * 0.1f).normalized;
                                return Vector3.Slerp(Vector3.Slerp(high, out_, Smooth(ThirdTime / 0.10f)), low, Sm(0.30f, 0.45f, ThirdTime));
                            }
                            return Vector3.Slerp(low, home, Smooth(ThirdTime / Mathf.Max(0.05f, T.bishopRecovery)));
                    }
                    return null;
                }
                case PieceKind.Queen:
                {
                    Vector3 back = (-f * 0.45f + Vector3.up * 0.7f + side * 0.45f).normalized, thrown = (f + Vector3.up * 0.05f).normalized;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup: return Vector3.Slerp(home, back, Smooth(ThirdTime / Mathf.Max(0.05f, T.queenWindup * 0.8f)));
                        case SfThird.Active:
                            // Thrown out along her aim; hauled back toward her shoulder as she pulls.
                            if (ThirdDetail == ThirdChainText) return Vector3.Slerp(back, thrown, Out2(ThirdTime / 0.08f));
                            if (ThirdTime < T.queenBind)
                            {
                                // The wrist goes round once, which sends the chain round whoever it caught.
                                float a = ThirdTime / Mathf.Max(0.05f, T.queenBind) * Mathf.PI * 2f, wide = 0.30f * Mathf.Sin(a * 0.5f);
                                return (thrown + (side * Mathf.Sin(a) + Vector3.up * (1f - Mathf.Cos(a)) * 0.7f) * wide).normalized;
                            }
                            return Vector3.Slerp(thrown, (f * 0.35f + Vector3.up * 0.62f + side * 0.55f).normalized, Smooth((ThirdTime - T.queenBind) / Mathf.Max(0.05f, T.queenPull)));
                        case SfThird.Recovery: return Vector3.Slerp(thrown, home, Smooth(ThirdTime / 0.25f));
                    }
                    return null;
                }
            }
            return null;
        }

        /// <summary>The body's motion through one of these (SwordFightSkills.Motion.cs, BuildKey).</summary>
        bool ThirdPieceKey(ref BodyKey k)
        {
            var T = Third;
            switch (Piece)
            {
                case PieceKind.Rook:
                {
                    // Leaning back against the weight, the free hand out under it; then the whole body goes round with the
                    // blade, right to left.
                    var raised = Upper(8f, -9f, new Vector3(-9f, 6f, 0f), new Vector3(-10f, -4f, 0f));
                    raised.armL = new Vector3(0.35f, 0.45f, 0.85f).normalized; raised.armW = 1f;
                    var wound = Upper(55f, 8f, new Vector3(10f, 18f, 0f), new Vector3(4f, -30f, 0f));
                    wound.armL = new Vector3(0.5f, -0.1f, 0.7f).normalized; wound.armW = 1f;
                    var through = Upper(-55f, 10f, new Vector3(12f, -18f, 0f), new Vector3(4f, 20f, 0f));
                    through.armL = new Vector3(-0.7f, -0.2f, -0.3f).normalized; through.armW = 1f;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup:
                            k = Mix(raised, wound, Sm(T.rookWindup - 0.2f, T.rookWindup, ThirdTime));
                            k.w = k.armW = Out2(ThirdTime / 0.3f);
                            return true;
                        case SfThird.Active:
                            k = Mix(wound, through, Smooth(RookSweep));
                            return true;
                        case SfThird.Recovery:
                            k = through;
                            k.w = k.armW = 1f - Smooth(ThirdTime / Mathf.Max(0.05f, T.rookRecovery));
                            return true;
                    }
                    return false;
                }
                case PieceKind.Knight:
                {
                    var low = Upper(0f, 16f, new Vector3(14f, 0f, 0f), new Vector3(-8f, 0f, 0f));
                    low.armL = new Vector3(-0.4f, -0.4f, -0.8f).normalized; low.armW = 1f;
                    var still = Upper(0f, 0f, new Vector3(-4f, 0f, 0f), new Vector3(8f, 0f, 0f));
                    still.armL = new Vector3(-0.3f, -0.9f, 0.1f).normalized; still.armW = 1f;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup: k = low; k.w = k.armW = Out2(ThirdTime / Mathf.Max(0.02f, T.knightWindup)); return true;
                        case SfThird.Active:
                            k = ThirdDetail == ThirdHopsText ? low : Mix(low, still, Out2(ThirdTime / 0.2f));
                            return true;
                        case SfThird.Recovery:
                            k = still;
                            k.w = k.armW = 1f - Smooth(ThirdTime / Mathf.Max(0.05f, T.knightRecovery));
                            return true;
                    }
                    return false;
                }
                case PieceKind.Bishop:
                {
                    // Bent over the shadow as it opens; hauling himself along under the board (ShadeSwimKey); drawn up small under the
                    // spot; thrown wide as he comes up, a leg drawn up while he hangs, both down before he lands.
                    var bent = Upper(-18f, 14f, new Vector3(20f, -10f, 0f), new Vector3(12f, 0f, 0f));
                    bent.armL = new Vector3(0.35f, -0.7f, 0.5f).normalized; bent.armW = 1f;
                    bent.legs = true; bent.thighL = -34f; bent.thighR = 16f; bent.splay = 6f;
                    var folded = Upper(0f, 4f, new Vector3(4f, 0f, 0f), new Vector3(-14f, 0f, 0f));
                    folded.armL = new Vector3(0.6f, 0.1f, 0.6f).normalized; folded.armW = 1f;
                    var burst = Upper(0f, -6f, new Vector3(-12f, 0f, 0f), new Vector3(-14f, 0f, 0f));
                    burst.armL = new Vector3(-0.8f, 0.5f, 0.1f).normalized; burst.armW = 1f;
                    burst.legs = true;
                    var coiled = Upper(0f, 10f, new Vector3(18f, 0f, 0f), new Vector3(-20f, 0f, 0f));
                    coiled.armL = new Vector3(-0.35f, -0.8f, 0.45f).normalized; coiled.armW = 1f;
                    coiled.legs = true; coiled.thighL = -44f; coiled.thighR = -38f; coiled.splay = 10f;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup: k = Mix(bent, folded, Sm(T.bishopDive * 0.6f, T.bishopDive, ThirdTime)); k.w = k.armW = Out2(ThirdTime / 0.12f); return true;
                        case SfThird.Active:
                            k = ThirdDetail == ThirdLockText ? Mix(ShadeSwimKey(), coiled, Smooth(ThirdTime / 0.2f)) : Mix(folded, ShadeSwimKey(), Smooth(ThirdTime / 0.2f));
                            return true;
                        case SfThird.Recovery:
                            if (ThirdDetail == ThirdRiseText)
                            {
                                float up = Sm(0.06f, 0.22f, ThirdTime) * (1f - Sm(T.bishopAir - 0.28f, T.bishopAir - 0.08f, ThirdTime));
                                burst.thighL = -44f * up; burst.thighR = 26f * up; burst.splay = 7f * up;
                            }
                            k = burst;
                            if (ThirdDetail != ThirdRiseText) k.w = k.armW = 1f - Smooth(ThirdTime / Mathf.Max(0.05f, T.bishopRecovery));
                            return true;
                    }
                    return false;
                }
                case PieceKind.Queen:
                {
                    var drawn = Upper(20f, -4f, new Vector3(-4f, 22f, 0f), new Vector3(0f, -18f, 0f));
                    drawn.armL = new Vector3(-0.3f, 0.1f, 0.9f).normalized; drawn.armW = 1f;
                    var thrown = Upper(-14f, 10f, new Vector3(8f, -18f, 0f), new Vector3(0f, 12f, 0f));
                    thrown.armL = new Vector3(-0.6f, -0.3f, -0.6f).normalized; thrown.armW = 1f;
                    // Her whole weight back on it, the sword shoulder turned away, the free hand out to the chain.
                    var hauling = Upper(24f, -11f, new Vector3(-12f, 20f, 0f), new Vector3(8f, -20f, 0f));
                    hauling.armL = new Vector3(0.1f, 0.1f, 0.9f).normalized; hauling.armW = 1f;
                    hauling.legs = true; hauling.thighL = -20f; hauling.thighR = 14f; hauling.splay = 5f;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup: k = drawn; k.w = k.armW = Out2(ThirdTime / Mathf.Max(0.05f, T.queenWindup * 0.7f)); return true;
                        case SfThird.Active:
                            k = ThirdDetail == ThirdChainText ? Mix(drawn, thrown, Out2(ThirdTime / 0.08f)) : Mix(thrown, hauling, Smooth((ThirdTime - T.queenBind) / Mathf.Max(0.05f, T.queenPull * 0.8f)));
                            return true;
                        case SfThird.Recovery:
                            k = chainCaught || ThirdTarget != null ? hauling : thrown;
                            k.w = k.armW = 1f - Smooth(ThirdTime / 0.25f);
                            return true;
                    }
                    return false;
                }
            }
            return false;
        }
    }
}
