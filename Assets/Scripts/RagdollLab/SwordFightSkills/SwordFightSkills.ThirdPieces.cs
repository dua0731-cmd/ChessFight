using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-29 (개편판, SwordFeature.Third; the user: "그냥 다 개발 진행해"): the third skills of the other four pieces,
    /// in the frame the king's 왕명 runs in (SwordFightSkills.Third.cs: the key, the rung, the cooldown, the wire).
    /// - the rook's 성채검 (plan 6-2): a second and a half with the sword up, then one low sweep through the half circle
    ///   ahead, right to left. Whoever the blade passes is thrown the way it goes - unless its feet are more than
    ///   0.35 m off the floor as it passes (a jump clears it);
    /// - the knight's 달빛 행마 (plan 6-4): three knight's moves in a row (2.5 m ahead, 1.25 m aside, the sides in turn),
    ///   through anyone in the way; it turns its back, and 0.8 s on the whole path is cut at once;
    /// - the bishop's 그림자 비숍 (plan 6-3, at the edge only): he throws himself backwards off the lip, flies under the
    ///   board to the enemy he looked at, the spot is fixed under it for half a second, and he bursts up through it;
    /// - the queen's 장미 사슬검 (plan 6-7): the sword thrown as a chain along her aim, the first enemy it reaches is
    ///   dragged to her feet and floored there.
    /// All of it is the host's (StepThird); a client draws what the state and the moments bring.
    /// Nothing here runs in the user's fixed version (HasThird is false there).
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

        // The knight's path (the floor points it turned at and landed on, the start first) and the hop it is at.
        readonly List<Vector3> moonPath = new List<Vector3>();
        readonly List<(SwordFightSkills other, Vector3 away, float along)> moonStruck = new List<(SwordFightSkills, Vector3, float)>();
        int moonHop, moonSide = 1;

        // The bishop's dive: the lip he goes off, where he stood, where the shadow is, how far it has gone.
        EdgeHit shadeLip, shadeLipPick;
        RagdollPawn shadePick;
        Vector3 shadeFrom, shadePos, shadeRiseFrom;
        float shadeTravelled;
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
        /// (SwordFightMatch). Host only.</summary>
        public bool Submerged { get; private set; }

        /// <summary>The knight's path so far, for whoever draws or tests it.</summary>
        public IReadOnlyList<Vector3> MoonPath => moonPath;

        // ---------------------------------------------------------------- the condition (the bishop's)

        /// <summary>Whether this piece's third skill can be begun where it stands (the cooldown aside): always, but the
        /// bishop's, which needs the edge and an enemy. Worked out from the bodies and the floor, so any PC can ask.</summary>
        public bool ThirdOpen(out string why)
        {
            why = "";
            if (Piece != PieceKind.Bishop) return true;
            return ShadeOpen(out shadeLipPick, out shadePick, out why);
        }

        bool ShadeOpen(out EdgeHit lip, out RagdollPawn target, out string why)
        {
            var T = Third;
            lip = default;
            target = null;
            why = "";
            var floor = SwordFightEdgeFloor.Current;
            if (floor == null || !floor.Find()) { why = "발판을 못 찾음"; return false; }
            if (Pawn == null || Pawn.State != PawnState.Active) { why = "넘어져 있음"; return false; }
            Vector3 hips = Pawn.Hips.position;
            if (!floor.OnFloor(hips)) { why = "발판 위에서만"; return false; }
            if (!floor.Nearest(hips, out lip) || lip.distance > T.bishopEdge) { why = $"가장자리 {T.bishopEdge:0.#} m 안에 서야 함"; return false; }
            target = ShadePick(floor, T.bishopRange);
            if (target == null) { why = $"{T.bishopRange:0.#} m 안에 적이 없음"; return false; }
            return true;
        }

        /// <summary>The bishop's enemy: on the board, within range, the one the camera looks at most, then the nearest.</summary>
        RagdollPawn ShadePick(SwordFightEdgeFloor floor, float range)
        {
            RagdollPawn best = null;
            float bestScore = float.MaxValue;
            Vector3 me = Flat(Pawn.Hips.position), aim = AimFlat();
            foreach (var other in All)
            {
                if (!IsEnemy(other) || Untargetable(other)) continue;
                Vector3 h = other.Pawn.Hips.position;
                if (!floor.OnFloor(h)) continue;
                Vector3 d = Flat(h) - me;
                if (d.magnitude > range) continue;
                float score = Vector3.Angle(aim, d) + d.magnitude * 2f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = other.Pawn;
            }
            return best;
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
                    shadeLip = shadeLipPick;
                    ThirdTarget = shadePick;
                    shadeFrom = Pawn.Hips.position;
                    shadeTravelled = 0f;
                    // His back to the void: he goes off it backwards, and the shadow sets out the way he faced.
                    ThirdDir = -Flat(shadeLip.outward).normalized;
                    ThirdDetail = ThirdDiveText;
                    Pawn.Face(ThirdDir);
                    Raise(SfFxKind.BishopShadeDive, ThirdTarget, shadeLip.point, shadeLip.outward, Third.bishopDive);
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
                if (Pawn.OuterFlying) Pawn.EndFlight();
                PassThrough(false);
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
                // dir = the way it goes, size = how far aside (+ to its right), order = which move.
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
                return floor != null && floor.Find() ? floor.Top : shadeLip.point.y;
            }
        }

        void StepBishopShade(float dt)
        {
            var T = Third;
            switch (ThirdStage)
            {
                case SfThird.Windup:
                {
                    // Up and back over the lip, then down under the board, turning over backwards. He can be struck
                    // all the way (a windup holds nothing): then it ends here and he falls where he is.
                    float top = ShadeTop;
                    Vector3 over = Flat(shadeLip.point + shadeLip.outward * 0.95f);
                    Vector3 pos = ShadeDiveAt(ThirdTime / T.bishopDive, over, top), next = ShadeDiveAt((ThirdTime + dt) / T.bishopDive, over, top);
                    float u = Mathf.Clamp01(ThirdTime / T.bishopDive);
                    Pawn.Fly(pos, (next - pos) / dt, -150f * Smooth(u), default, 20f);
                    // Past the lip his bodies go through the stone (the lip would catch his feet).
                    if (u >= 0.5f) Ghost(true);
                    if (ThirdTime < T.bishopDive) break;
                    Submerged = true;
                    shadePos = over;
                    shadeTravelled = 0f;
                    ThirdAt = new Vector3(shadePos.x, top, shadePos.z);
                    SetThird(SfThird.Active, ThirdUnderText);
                    Say($"{Pawn.DisplayName}: 그림자 비숍 — 판 밑으로 사라짐");
                    break;
                }
                case SfThird.Active:
                    if (ThirdDetail == ThirdUnderText) ShadeTravel(dt);
                    else
                    {
                        ShadeCarry(Flat(ThirdAt), Vector3.zero);
                        if (ThirdTime >= T.bishopLock) ShadeRise();
                    }
                    break;
                case SfThird.Recovery:
                    if (ThirdDetail == ThirdRiseText)
                    {
                        // Up two metres and down again on the spot, carried all the way (he lands on his feet).
                        float u = Mathf.Clamp01(ThirdTime / Mathf.Max(0.1f, T.bishopAir));
                        Vector3 pos = shadeRiseFrom + Vector3.up * (T.bishopRise * 4f * u * (1f - u));
                        Vector3 vel = Vector3.up * (T.bishopRise * 4f * (1f - 2f * u) / Mathf.Max(0.1f, T.bishopAir));
                        Pawn.Fly(pos, vel, 0f, default, 22f);
                        if (u < 1f) break;
                        Pawn.EndFlight(Vector3.zero);
                        PassThrough(false);
                        SetThird(SfThird.Recovery, ThirdRecoverText);
                        break;
                    }
                    if (ThirdTime >= T.bishopRecovery) FinishThird();
                    break;
            }
        }

        /// <summary>Where the camera follows while he is off the board (null: his body, as always): over where he left
        /// it through the dive, over his shadow while he is under it. Worked out from what every PC is sent.</summary>
        Vector3? ShadeCamera
        {
            get
            {
                if (Piece != PieceKind.Bishop || Pawn == null) return null;
                var floor = SwordFightEdgeFloor.Current;
                if (floor == null || !floor.Find()) return null;
                float y = floor.Top + Pawn.standHeight;
                if (ThirdStage == SfThird.Windup)
                {
                    // Only once he has left the floor: his body goes over the lip and down.
                    Vector3 hips = Pawn.Hips.position;
                    if (floor.OnFloor(hips) && hips.y > floor.Top) return null;
                    floor.Nearest(hips, out var lip);
                    return new Vector3(lip.point.x, y, lip.point.z);
                }
                if (ThirdStage == SfThird.Active) return new Vector3(ThirdAt.x, y, ThirdAt.z);
                return null;
            }
        }

        Vector3 ShadeDiveAt(float u, Vector3 over, float top)
        {
            u = Mathf.Clamp01(u);
            Vector3 high = new Vector3(over.x, top + Pawn.standHeight + 0.45f, over.z);
            Vector3 low = new Vector3(over.x, top - Third.bishopDepth, over.z);
            return u < 0.5f ? Vector3.Lerp(shadeFrom, high, Out2(u / 0.5f)) : Vector3.Lerp(high, low, In2((u - 0.5f) / 0.5f));
        }

        /// <summary>His body held under the board at <paramref name="flat"/>, lying back.</summary>
        void ShadeCarry(Vector3 flat, Vector3 velocity)
        {
            Pawn.Fly(new Vector3(flat.x, ShadeTop - Third.bishopDepth, flat.z), velocity, -90f, default, 18f);
        }

        /// <summary>Under the board: the shadow goes for the enemy it was sent at, wherever that goes, at its speed and
        /// no further than its reach; under it, or out of reach, or with nobody left to go for, the spot is fixed.</summary>
        void ShadeTravel(float dt)
        {
            var T = Third;
            var floor = SwordFightEdgeFloor.Current;
            var ts = ThirdSkillsOf(ThirdTarget);
            bool gone = ts == null || ts.Fighter == null || !ts.Fighter.Alive || ts.Fighter.Protection > 0f
                        || floor == null || !floor.OnFloor(ThirdTarget.Hips.position);
            Vector3 goal = gone ? shadePos : Flat(ThirdTarget.Hips.position);
            Vector3 to = goal - shadePos;
            float left = T.bishopTravel - shadeTravelled;
            float move = Mathf.Min(to.magnitude, Mathf.Min(T.bishopSpeed * dt, left));
            Vector3 vel = Vector3.zero;
            if (move > 1e-4f)
            {
                ThirdDir = to.normalized;
                shadePos += ThirdDir * move;
                shadeTravelled += move;
                vel = ThirdDir * (move / dt);
            }
            ThirdAt = new Vector3(shadePos.x, ShadeTop, shadePos.z);
            ShadeCarry(shadePos, vel);
            if (gone || to.magnitude - move < 0.15f || left - move <= 0.01f) ShadeLock();
        }

        /// <summary>The spot is fixed: under the enemy if it got there - moved to the nearest whole floor if that spot
        /// is broken or erased. It shows for half a second, then he comes up through it.</summary>
        void ShadeLock()
        {
            var T = Third;
            Vector3 spot = shadePos;
            if (!ShadeSpotGood(spot))
            {
                bool found = false;
                for (float r = 0.5f; r <= 5f && !found; r += 0.5f)
                    for (int i = 0; i < 12 && !found; i++)
                    {
                        Vector3 p = shadePos + Quaternion.AngleAxis(30f * i, Vector3.up) * Vector3.forward * r;
                        if (!ShadeSpotGood(p)) continue;
                        spot = p;
                        found = true;
                    }
            }
            shadePos = spot;
            ThirdAt = Floor(new Vector3(spot.x, ShadeTop, spot.z));
            SetThird(SfThird.Active, ThirdLockText);
            Raise(SfFxKind.BishopShadeLock, ThirdTarget, ThirdAt, ThirdDir, T.bishopRadius);
            Say($"{Pawn.DisplayName}: 그림자 비숍 — 자리 고정 ({shadeTravelled:0.0} m 이동)");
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
            Ghost(false);
            Submerged = false;
            if (Pawn.OuterFlying) Pawn.EndFlight(Vector3.zero);
            shadeRiseFrom = ThirdAt + Vector3.up * (Pawn.standHeight + 0.03f);
            Pawn.Teleport(shadeRiseFrom, ThirdDir);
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
                    Vector3 high = (Vector3.up - f * 0.12f).normalized;
                    Vector3 laid = (side - Vector3.up * 0.16f).normalized;   // out to his right, low
                    switch (ThirdStage)
                    {
                        case SfThird.Windup:
                        {
                            // Up over his head while the stones gather, laid down to his right in the last fifth of a second.
                            Vector3 up = Vector3.Slerp(home, high, Smooth(ThirdTime / 0.4f));
                            return Vector3.Slerp(up, laid, Sm(T.rookWindup - 0.2f, T.rookWindup, ThirdTime));
                        }
                        case SfThird.Active:
                        {
                            float a = Mathf.Lerp(-90f, 90f, RookSweep) * Mathf.Deg2Rad;
                            return (f * Mathf.Cos(a) - side * Mathf.Sin(a) - Vector3.up * 0.16f).normalized;
                        }
                        case SfThird.Recovery:
                            return Vector3.Slerp((-side - Vector3.up * 0.16f).normalized, home, Smooth(ThirdTime / Mathf.Max(0.05f, T.rookRecovery)));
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
                    Vector3 held = (Vector3.up * 0.85f + side * 0.3f - f * 0.2f).normalized;
                    Vector3 high = (side * 0.6f + Vector3.up * 0.8f).normalized, low = (-side * 0.7f - Vector3.up * 0.3f + f * 0.5f).normalized;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup: return Vector3.Slerp(home, held, Smooth(ThirdTime / 0.15f));
                        case SfThird.Active: return held;
                        case SfThird.Recovery:
                            if (ThirdDetail == ThirdRiseText) return Vector3.Slerp(high, low, Smooth(ThirdTime / 0.22f));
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
                    // Both hands up under the weight; then the whole body goes round with the blade, right to left.
                    var raised = Upper(0f, -5f, new Vector3(-8f, 0f, 0f), new Vector3(-8f, 0f, 0f));
                    raised.armL = new Vector3(0.25f, 0.9f, 0.3f).normalized; raised.armW = 1f;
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
                    // Arms crossed on his chest as he goes over; thrown wide as he comes up.
                    var folded = Upper(0f, -14f, new Vector3(-16f, 0f, 0f), new Vector3(-12f, 0f, 0f));
                    folded.armL = new Vector3(0.6f, 0.3f, 0.6f).normalized; folded.armW = 1f;
                    var burst = Upper(0f, -6f, new Vector3(-12f, 0f, 0f), new Vector3(-14f, 0f, 0f));
                    burst.armL = new Vector3(-0.8f, 0.5f, 0.1f).normalized; burst.armW = 1f;
                    switch (ThirdStage)
                    {
                        case SfThird.Windup: k = folded; k.w = k.armW = Out2(ThirdTime / 0.12f); return true;
                        case SfThird.Active: k = folded; return true;
                        case SfThird.Recovery:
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
