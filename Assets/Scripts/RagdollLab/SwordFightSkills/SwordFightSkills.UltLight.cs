using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework: the light ultimates (Retouch's, and Expansion's while its deep ones are not there), one per piece,
    /// staged 준비 -> 나감 -> 맞음 -> 뒷맛 in third person (the camera is never steered). The host's physics, every throw through
    /// the knockdown door (<see cref="SwordFightPawn.Down"/>, kind Ult); the moments carry everything a screen draws
    /// (SwordFightSkillFx.UltLight.cs): UltCast (at/dir/size of the whole thing), UltBeat (order = the beat), UltHit
    /// (target: the kill credit), UltEnd.
    /// <list type="bullet">
    /// <item>킹 왕의 호령: sword raised 0.45 s, a shout ring of 5 m: enemies thrown outward, allies in it stand up.</item>
    /// <item>퀸 거대 검: a giant sword falls on the aimed spot (9 m at most) after a 0.8 s warning: 2.2 m round thrown out and up.</item>
    /// <item>룩 성벽 밀기: a wall 2.5 m wide, 1.6 m high rises in front and slides 8 m in 1.2 s, shovelling enemies, then crumbles.</item>
    /// <item>비숍 대각 광선: 0.6 s of charge, then a 1.2 m beam 10 m along the board diagonal nearest the aim: pushed off the line.</item>
    /// <item>나이트 대도약: a leap to the aimed square (8 m at most); the landing stomps the eight L squares round it.</item>
    /// </list>
    /// Numbers are first guesses for JY to tune by playing. Nobody has seen any of it in Unity yet.
    /// </summary>
    public partial class SwordFightSkills
    {
        // King 왕의 호령
        internal const float KingUltWind = 0.45f, KingUltRadius = 5f, KingUltSpeed = 9f, KingUltUp = 2.6f, KingUltDown = 0.9f;
        // Queen 거대 검
        internal const float QueenUltWind = 0.8f, QueenUltRange = 9f, QueenUltRadius = 2.2f, QueenUltOut = 6.5f, QueenUltUp = 6.5f, QueenUltDown = 1.0f;
        // Rook 성벽 밀기
        internal const float RookUltWind = 0.3f, RookUltSlide = 8f, RookUltSlideTime = 1.2f, RookUltWidth = 2.5f, RookUltHeight = 1.6f, RookUltThick = 0.5f,
                    RookUltAhead = 1.1f, RookUltDown = 0.9f, RookUltCrumble = 0.4f;
        // Bishop 대각 광선
        internal const float BishopUltWind = 0.6f, BishopUltLength = 10f, BishopUltWidth = 1.2f, BishopUltSide = 7.5f, BishopUltUp = 2.2f, BishopUltDown = 0.8f;
        // Knight 대도약
        internal const float KnightUltWind = 0.3f, KnightUltRange = 8f, KnightUltMin = 2f, KnightUltOut = 5.5f, KnightUltUp = 7f, KnightUltDown = 1.0f;
        // Every piece: how long the blow is held (맞음) and the after-taste (뒷맛).
        internal const float UltHitHold = 0.3f, UltAfter = 0.35f;

        /// <summary>The ultimates' names (Korean, shown on the HUD and in the log).</summary>
        public static string UltName(PieceKind kind) => kind switch
        {
            PieceKind.King => "왕의 호령",
            PieceKind.Queen => "거대 검",
            PieceKind.Rook => "성벽 밀기",
            PieceKind.Bishop => "대각 광선",
            PieceKind.Knight => "대도약",
            _ => "",
        };

        /// <summary>Seconds from the cast to the blow (the pose and the pictures key on it; every PC).</summary>
        public float UltWindup(PieceKind kind) => kind switch
        {
            PieceKind.King => KingUltWind,
            PieceKind.Queen => QueenUltWind,
            PieceKind.Rook => RookUltWind,
            PieceKind.Bishop => BishopUltWind,
            PieceKind.Knight => KnightUltWind + KnightTime,
            _ => 0.4f,
        };

        GameObject rookWall;
        Rigidbody rookWallBody;
        Vector3 ultFrom, ultLand;

        // ---------------------------------------------------------------- start

        /// <summary>Aims and starts this piece's light ultimate; false if it has nothing to go to (kept, not spent).</summary>
        bool StartLightUlt()
        {
            Vector3 hips = Pawn.Hips.position, feet = Floor(hips);
            Vector3 face = Flat(aimOverride ?? rawAim);
            if (face.sqrMagnitude < 1e-4f) face = Flat(Pawn.Facing);
            face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
            switch (Piece)
            {
                case PieceKind.King:
                    BeginUlt(feet, face, KingUltRadius, false);
                    return true;
                case PieceKind.Queen:
                {
                    Vector3 spot = UltAimPoint(feet, face, QueenUltRange, 0.5f);
                    Vector3 way = Flat(spot - feet);
                    BeginUlt(spot, way.sqrMagnitude > 1e-4f ? way : face, QueenUltRadius, false);
                    return true;
                }
                case PieceKind.Rook:
                    BeginUlt(Flat(feet + face * RookUltAhead) + Vector3.up * feet.y, face, RookUltSlide, false);
                    return true;
                case PieceKind.Bishop:
                    BeginUlt(feet, NearestDiagonal(face), BishopUltLength, false);
                    return true;
                case PieceKind.Knight:
                {
                    Vector3 spot = UltAimPoint(feet, face, KnightUltRange, KnightUltMin);
                    Vector3 way = Flat(spot - feet);
                    way = way.sqrMagnitude > 1e-4f ? way.normalized : face;
                    // Back toward the knight until there is floor to land on (never a leap into the void).
                    float d = Flat(spot - feet).magnitude;
                    while (d > KnightUltMin && !HasFloor(Flat(feet + way * d))) d -= 0.5f;
                    if (!HasFloor(Flat(feet + way * d))) { Say($"{Pawn.DisplayName}: 대도약 — 내려설 칸이 없음"); return false; }
                    ultFrom = hips;
                    ultLand = Floor(feet + way * d);
                    BeginUlt(ultLand, way, d, false);
                    return true;
                }
            }
            return false;
        }

        /// <summary>The point the camera's centre looks at on the floor (a remote player's from its input), within range.</summary>
        Vector3 UltAimPoint(Vector3 origin, Vector3 face, float range, float min)
        {
            Vector3 p;
            if (pointOverride.HasValue) p = pointOverride.Value;
            else
            {
                p = origin + face * range * 0.6f;
                var cam = aimCamera != null ? aimCamera : Camera.main;
                if (cam != null)
                {
                    var ray = new Ray(cam.transform.position, cam.transform.forward);
                    var plane = new Plane(Vector3.up, origin);
                    if (plane.Raycast(ray, out float d) && d > 0f) p = ray.GetPoint(d);
                }
            }
            Vector3 off = Flat(p - origin);
            float dist = Mathf.Clamp(off.magnitude, min, range);
            Vector3 along = off.sqrMagnitude > 1e-4f ? off.normalized : face;
            return Floor(origin + along * dist);
        }

        /// <summary>The board's diagonal (the floor is square to the world's x/z) nearest a direction.</summary>
        static Vector3 NearestDiagonal(Vector3 dir)
        {
            float x = dir.x >= 0f ? 1f : -1f, z = dir.z >= 0f ? 1f : -1f;
            return new Vector3(x, 0f, z).normalized;
        }

        // ---------------------------------------------------------------- the step

        void StepLightUlt(float dt)
        {
            // Knocked down in its windup: called off, the gauge given back (nothing came of it).
            if (UltStage == SfUlt.Windup && Pawn.State != PawnState.Active)
            {
                Say($"{Pawn.DisplayName}: {UltName(Piece)} 끊김 (넘어짐)");
                RefundUlt();
                StopUlt(true);
                return;
            }
            switch (Piece)
            {
                case PieceKind.King:
                    if (UltStage == SfUlt.Windup && UltTime >= KingUltWind) { KingShout(); UltNext(SfUlt.Hit); }
                    break;
                case PieceKind.Queen:
                    if (UltStage == SfUlt.Windup && UltTime >= QueenUltWind) { QueenSwordFalls(); UltNext(SfUlt.Hit); }
                    break;
                case PieceKind.Rook:
                    StepRookUlt(dt);
                    return;
                case PieceKind.Bishop:
                    if (UltStage == SfUlt.Windup && UltTime >= BishopUltWind) { BishopBeam(); UltNext(SfUlt.Hit); }
                    break;
                case PieceKind.Knight:
                    StepKnightUlt(dt);
                    return;
                default:
                    StopUlt(true);
                    return;
            }
            StepUltTail();
        }

        /// <summary>The blow held (맞음), then the after-taste (뒷맛), then over.</summary>
        void StepUltTail()
        {
            if (UltStage == SfUlt.Hit && UltTime >= UltHitHold) UltNext(SfUlt.After);
            else if (UltStage == SfUlt.After && UltTime >= UltAfter) EndUlt();
        }

        /// <summary>What a called-off or finished light ultimate leaves: the rook's wall goes, the knight lands.</summary>
        void DropLightUlt()
        {
            if (rookWall != null) Destroy(rookWall);
            rookWall = null;
            rookWallBody = null;
            if (Piece == PieceKind.Knight)
            {
                if (Pawn != null && Pawn.OuterFlying) Pawn.EndFlight();
                PassThrough(false);
            }
        }

        // ---------------------------------------------------------------- the throw

        /// <summary>One enemy thrown by the ultimate (once each): through the knockdown door (kind Ult, weight-free as every
        /// skill's), its own skill cut short as a skill hit does, and the moment for the pictures and the kill credit.</summary>
        void UltThrow(SwordFightSkills other, Vector3 velocity, float down, int order)
        {
            var target = other.Pawn;
            if (target == null || !ultHit.Add(target)) return;
            if (target.OuterFlying) target.EndFlight();
            target.StopDash(0f);
            SwordFightPawn.Down(target, velocity * SwordFightPawn.SameFall(target), down, 0f, true, SwordHurtKind.Ult, this);
            other.Fighter.StopCombat();
            other.pinLeft = 0f;
            other.struckLeft = 0f;
            if (other.Stage != SfStage.None && other.Stage != SfStage.Aim) other.StartCooldown();
            if (other.Stage != SfStage.None) other.Clear();
            Vector3 flat = Flat(velocity);
            Raise(SfFxKind.UltHit, target, target.bodies[(int)BodyId.Chest].position, flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.up, velocity.magnitude, order);
            Say($"{Pawn.DisplayName} → {target.DisplayName}: {UltName(Piece)} (바깥 {flat.magnitude:0.0} · 위 {velocity.y:0.0} m/s)");
        }

        // ---------------------------------------------------------------- king

        void KingShout()
        {
            Vector3 c = Pawn.Hips.position;
            Raise(SfFxKind.UltBeat, null, Floor(c), UltDir, KingUltRadius, 1);
            int n = 0, raised = 0;
            foreach (var other in All)
            {
                if (other == null || other == this || other.Pawn == null || other.Fighter == null || !other.Fighter.Alive) continue;
                Vector3 d = Flat(other.Pawn.Hips.position - c);
                if (d.magnitude > KingUltRadius || Mathf.Abs(other.Pawn.Hips.position.y - c.y) > 2.5f) continue;
                if (other.Pawn.Team == Pawn.Team)
                {
                    // His side gets up at his call (a no-op on a piece already standing).
                    if (other.Pawn.State != PawnState.Active) { other.Pawn.StandUp(); raised++; }
                    continue;
                }
                if (!IsEnemy(other)) continue;
                Vector3 away = d.sqrMagnitude > 1e-4f ? d.normalized : UltDir;
                UltThrow(other, away * KingUltSpeed + Vector3.up * KingUltUp, KingUltDown, n++);
            }
            Say($"{Pawn.DisplayName}: 왕의 호령 — 적 {n}명 날림 · 아군 {raised}명 일으킴");
        }

        // ---------------------------------------------------------------- queen

        void QueenSwordFalls()
        {
            Raise(SfFxKind.UltBeat, null, UltAt, UltDir, QueenUltRadius, 1);
            int n = 0;
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                Vector3 d = Flat(other.Pawn.Hips.position - UltAt);
                if (d.magnitude > QueenUltRadius || Mathf.Abs(other.Pawn.Hips.position.y - UltAt.y) > 2.5f) continue;
                Vector3 away = d.sqrMagnitude > 1e-4f ? d.normalized : UltDir;
                UltThrow(other, away * QueenUltOut + Vector3.up * QueenUltUp, QueenUltDown, n++);
            }
        }

        // ---------------------------------------------------------------- rook

        void StepRookUlt(float dt)
        {
            switch (UltStage)
            {
                case SfUlt.Windup:
                    if (UltTime < RookUltWind) return;
                    MakeRookWall();
                    Raise(SfFxKind.UltBeat, null, UltAt, UltDir, RookUltSlide, 1);
                    UltNext(SfUlt.Go);
                    return;
                case SfUlt.Go:
                {
                    float k = Mathf.Clamp01(UltTime / RookUltSlideTime);
                    Vector3 at = UltAt + UltDir * (RookUltSlide * k);
                    if (rookWallBody != null) rookWallBody.MovePosition(at + Vector3.up * (RookUltHeight * 0.5f));
                    RookWallPush(at);
                    if (UltTime < RookUltSlideTime) return;
                    // It crumbles where it stopped (the pictures from the beat's numbers; the body goes now).
                    if (rookWall != null) Destroy(rookWall);
                    rookWall = null;
                    rookWallBody = null;
                    UltNext(SfUlt.After);
                    return;
                }
                default:
                    if (UltTime >= RookUltCrumble) EndUlt();
                    return;
            }
        }

        /// <summary>The wall's body on the host: a kinematic box (so no floor finder ever takes it), moved with MovePosition
        /// so the physics sees it sweep; the rook's own side passes through it. Clients draw it from the moments only.</summary>
        void MakeRookWall()
        {
            rookWall = new GameObject("Rook ultimate wall");
            rookWall.transform.SetPositionAndRotation(UltAt + Vector3.up * (RookUltHeight * 0.5f), Quaternion.LookRotation(UltDir, Vector3.up));
            var box = rookWall.AddComponent<BoxCollider>();
            box.size = new Vector3(RookUltWidth, RookUltHeight, RookUltThick);
            rookWallBody = rookWall.AddComponent<Rigidbody>();
            rookWallBody.isKinematic = true;
            rookWallBody.interpolation = RigidbodyInterpolation.Interpolate;
            rookWallBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            foreach (var kv in RagdollPawn.ColliderOwner)
                if (kv.Key != null && kv.Value != null && kv.Value.Team == Pawn.Team) Physics.IgnoreCollision(box, kv.Key, true);
        }

        /// <summary>Enemies just ahead of the wall's face: the first touch throws them (the door), afterwards their speed is
        /// topped up to the wall's so a limp body rolls ahead of it (as PawnRushKitWall does).</summary>
        void RookWallPush(Vector3 foot)
        {
            Vector3 side = Vector3.Cross(Vector3.up, UltDir);
            float speed = RookUltSlide / RookUltSlideTime, face = RookUltThick * 0.5f;
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                var p = other.Pawn;
                Vector3 d = Flat(p.Hips.position - foot);
                float along = Vector3.Dot(d, UltDir), across = Vector3.Dot(d, side);
                if (Mathf.Abs(across) > RookUltWidth * 0.5f + 0.3f || along < -face - 0.2f || along > face + 0.6f) continue;
                if (p.Hips.position.y < foot.y - 0.5f || p.Hips.position.y > foot.y + RookUltHeight + 1.2f) continue;
                if (!ultHit.Contains(p))
                {
                    UltThrow(other, UltDir * (speed + 2f) + Vector3.up * 1.6f, RookUltDown, ultHit.Count);
                    continue;
                }
                Vector3 v = p.Hips.linearVelocity;
                float ahead = Vector3.Dot(Flat(v), UltDir);
                if (ahead < speed + 1f) p.AddVelocity(UltDir * (speed + 1f - ahead));
            }
        }

        // ---------------------------------------------------------------- bishop

        void BishopBeam()
        {
            Raise(SfFxKind.UltBeat, null, UltAt, UltDir, BishopUltLength, 1);
            Vector3 side = Vector3.Cross(Vector3.up, UltDir);
            int n = 0;
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                Vector3 d = Flat(other.Pawn.Hips.position - UltAt);
                float along = Vector3.Dot(d, UltDir), across = Vector3.Dot(d, side);
                if (along < -0.3f || along > BishopUltLength || Mathf.Abs(across) > BishopUltWidth * 0.5f + 0.25f) continue;
                if (Mathf.Abs(other.Pawn.Hips.position.y - UltAt.y - Pawn.standHeight) > 2f) continue;
                // Off the line to the side it stands on (dead centre: alternately).
                float s = Mathf.Abs(across) > 0.05f ? Mathf.Sign(across) : (n % 2 == 0 ? 1f : -1f);
                UltThrow(other, side * (s * BishopUltSide) + UltDir * 1f + Vector3.up * BishopUltUp, BishopUltDown, n++);
            }
        }

        // ---------------------------------------------------------------- knight

        void StepKnightUlt(float dt)
        {
            switch (UltStage)
            {
                case SfUlt.Windup:
                    if (UltTime < KnightUltWind) return;
                    ultFrom = Pawn.Hips.position;
                    PassThrough(true);
                    Pawn.Face(UltDir);
                    Raise(SfFxKind.UltBeat, null, Floor(ultFrom), UltDir, UltSize, 1);
                    UltNext(SfUlt.Go);
                    return;
                case SfUlt.Go:
                {
                    Vector3 land = ultLand + Vector3.up * (Pawn.standHeight + 0.03f);
                    float t = UltTime;
                    if (t < KnightTime)
                    {
                        Vector3 pos = KnightFlight(S, ultFrom, land, UltDir, t, out float tip);
                        Vector3 next = KnightFlight(S, ultFrom, land, UltDir, t + dt, out _);
                        Pawn.Fly(pos, (next - pos) / dt, tip, default, 26f);
                        return;
                    }
                    if (HasFloor(Flat(land))) Pawn.Fly(land + Vector3.down * 0.035f, Vector3.zero, 12f, default, 30f);
                    else Pawn.EndFlight(Vector3.down * 3.5f);
                    KnightStomp();
                    UltNext(SfUlt.Hit);
                    return;
                }
                case SfUlt.Hit:
                    if (Pawn.OuterFlying)
                    {
                        Vector3 land = ultLand + Vector3.up * (Pawn.standHeight + 0.03f);
                        if (UltTime < 0.24f) Pawn.Fly(land + Vector3.down * 0.035f, Vector3.zero, 12f, default, 30f);
                        else Pawn.EndFlight(Vector3.zero);
                    }
                    if (UltTime >= UltHitHold)
                    {
                        if (Pawn.OuterFlying) Pawn.EndFlight(Vector3.zero);
                        PassThrough(false);
                        UltNext(SfUlt.After);
                    }
                    return;
                default:
                    StepUltTail();
                    return;
            }
        }

        /// <summary>The landing: the eight L squares round it (and whoever is under it) thrown up and out.</summary>
        void KnightStomp()
        {
            Vector3 land = Floor(Pawn.Hips.position);
            KnightSquaresAt(land, UltDir);
            Raise(SfFxKind.UltBeat, null, land, UltDir, S.knightCell, 2);
            int n = 0;
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                Vector3 o = Flat(other.Pawn.Hips.position);
                bool on = Flat(o - land).magnitude <= S.knightSquare * 0.75f;
                for (int i = 0; i < KnightMoves.Length && !on; i++)
                {
                    if (!KnightSquareOn[i] || Flat(o - KnightSquares[i]).magnitude > S.knightSquare + 0.15f) continue;
                    if (Mathf.Abs(other.Pawn.Hips.position.y - Pawn.standHeight - KnightSquares[i].y) > 1.4f) continue;
                    on = true;
                }
                if (!on) continue;
                Vector3 d = o - Flat(land);
                Vector3 away = d.sqrMagnitude > 1e-4f ? d.normalized : UltDir;
                UltThrow(other, away * KnightUltOut + Vector3.up * KnightUltUp, KnightUltDown, n++);
            }
        }
    }
}
