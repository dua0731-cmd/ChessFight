using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework (2026-12-05, JY: "깊은 쪽은 거기에 맞게"): Expansion's deep ultimates, one per piece - bigger and longer
    /// than the light ones, with a second press (Q again while it runs, <see cref="DeepUltAgain"/>). They run on the host
    /// for their whole length (the ultimate stays "running": F and E wait, the HUD shows it on), every throw through the
    /// knockdown door (<see cref="SwordFightPawn.Down"/>, kind Ult, by = this), and every screen draws them from their
    /// moments only (SwordFightSkillFx.UltDeep.cs; positions in the event, a lasting thing drawn for its known length):
    /// <list type="bullet">
    /// <item>킹 왕의 행차: a 5 m shockwave (enemies out), then for 8 s a gold aura 4 m round him: allies down in it get up after
    /// 0.35 s, enemies stepping in are pushed back out (once a second each, a short knockdown). He walks and cuts meanwhile.</item>
    /// <item>퀸 여왕의 차례: three giant swords, each on the aimed spot (9 m at most): the first with the cast, the next two on Q
    /// within 6 s of it; each a 0.6 s warning circle, then 2 m round thrown out and up.</item>
    /// <item>룩 성채 선포: two walls 8 m long, 4 m apart, along the aim, for 8 s (kinematic bodies); Q again sends a pushing wall
    /// down the corridor between them (8 m in 1.2 s) that shovels enemies out of its end.</item>
    /// <item>비숍 공간 접기: two portals for 6 s, at his feet and on the aimed spot (10 m at most): any piece whose hips enter one
    /// comes out of the other with its speed (lying pieces stay lying), at most once a second each.</item>
    /// <item>나이트 폭풍 유랑: three chained leaps to the aimed spot (6 m at most), the next on Q within 1.5 s of a landing; each
    /// landing stomps the eight L squares round it.</item>
    /// </list>
    /// Moments (UltCast order 1 = deep; at/dir/size of the cast):
    /// king: cast at = his feet, size = the shock's radius; beat 1 = the shock (the aura starts there).
    /// queen: cast = sword 1's warning (at = its spot, size = its radius); beat 11 + k = sword k+1's warning (k = 1, 2);
    /// beat k = sword k's blow (k = 1..3).
    /// rook: cast at = the corridor's mouth, dir = its way, size = its length; beat 1 = the walls stand, beat 2 = the pushing
    /// wall goes (at/dir/size = the corridor), beat 3 = the walls sink.
    /// bishop: cast at = the far mouth, dir = from his mouth to it, size = their distance; beat 1 = open; beat 10 = a piece went
    /// from his mouth to the far one, 11 = back (at = the mouth it entered, dir/size = to the other).
    /// knight: cast at = landing 1 (dir, size = distance); beat 1 = a take-off (at = its landing, size = distance); beat 1 + k =
    /// landing k's stomp (k = 1..3; at = the landing, size = the cell).
    /// Never in Classic or Retouch (only with the DeepUlt switch, through SwordFightSkills.Ult.cs). Numbers are first guesses
    /// for JY to tune. Nobody has seen any of it in Unity yet.
    /// </summary>
    public partial class SwordFightSkills
    {
        // King 왕의 행차
        internal const float DeepKingWind = 0.45f, DeepKingShock = 5f, DeepKingSpeed = 9f, DeepKingUp = 2.6f, DeepKingDown = 0.9f,
            DeepKingAura = 4f, DeepKingTime = 8f, DeepKingRaise = 0.35f, DeepKingEvery = 1f,
            DeepKingRepel = 5.5f, DeepKingRepelUp = 1.6f, DeepKingRepelDown = 0.35f;
        // Queen 여왕의 차례
        internal const float DeepQueenRange = 9f, DeepQueenWarn = 0.6f, DeepQueenRadius = 2f, DeepQueenWindow = 6f, DeepQueenGap = 0.25f,
            DeepQueenOut = 6.5f, DeepQueenUp = 6.5f, DeepQueenDown = 1.0f;
        internal const int DeepQueenSwords = 3;
        // Rook 성채 선포
        internal const float DeepRookWind = 0.35f, DeepRookLength = 8f, DeepRookGap = 4f, DeepRookTall = 1.8f, DeepRookThick = 0.4f,
            DeepRookBack = 1f, DeepRookTime = 8f, DeepRookSink = 0.3f, DeepRookPushTime = 1.2f, DeepRookPushTall = 1.6f,
            DeepRookPushThick = 0.5f, DeepRookPushDown = 0.9f;
        // Bishop 공간 접기
        internal const float DeepBishopWind = 0.5f, DeepBishopRange = 10f, DeepBishopMin = 2.5f, DeepBishopTime = 6f,
            DeepBishopMouth = 0.75f, DeepBishopEvery = 1f;
        // Knight 폭풍 유랑
        internal const float DeepKnightWind = 0.3f, DeepKnightRange = 6f, DeepKnightMin = 2f, DeepKnightWindow = 1.5f,
            DeepKnightOut = 5.5f, DeepKnightUp = 7f, DeepKnightDown = 1.0f;
        internal const int DeepKnightLeaps = 3;

        /// <summary>The deep ultimates' names (Korean; the HUD's slot and the cast line in Expansion).</summary>
        public static string DeepUltName(PieceKind piece) => piece switch
        {
            PieceKind.King => "왕의 행차",
            PieceKind.Queen => "여왕의 차례",
            PieceKind.Rook => "성채 선포",
            PieceKind.Bishop => "공간 접기",
            PieceKind.Knight => "폭풍 유랑",
            _ => "",
        };

        /// <summary>Host: a second press would do something now (the queen's next sword, the rook's pushing wall, the
        /// knight's next leap). For a HUD hint or a bot; false on a client.</summary>
        public bool DeepUltWantsAgain
        {
            get
            {
                if (!UltDeep || UltStage == SfUlt.None) return false;
                switch (Piece)
                {
                    case PieceKind.Queen: return deepCount < DeepQueenSwords && deepClock < DeepQueenWindow;
                    case PieceKind.Rook: return deepCount == 0 && UltStage != SfUlt.After;
                    case PieceKind.Knight: return deepCount < DeepKnightLeaps && UltStage == SfUlt.After;
                }
                return false;
            }
        }

        // The press kept until the stage that uses it; how many swords / leaps / pushing walls so far; seconds since the cast.
        bool deepKey;
        int deepCount;
        float deepClock, deepLastPress;
        // King: allies' seconds lying in the aura, enemies' next push. Bishop: each piece's next pass.
        readonly Dictionary<RagdollPawn, float> deepDown = new Dictionary<RagdollPawn, float>();
        readonly Dictionary<RagdollPawn, float> deepNext = new Dictionary<RagdollPawn, float>();
        // Rook: enemies the pushing wall has thrown. Bishop: pieces that came out of a mouth and have not left it yet.
        readonly HashSet<RagdollPawn> deepSet = new HashSet<RagdollPawn>();
        // Queen: the swords hanging over their spots, and seconds until each falls (<= 0: fallen).
        readonly Vector3[] deepSpots = new Vector3[DeepQueenSwords];
        readonly float[] deepFall = new float[DeepQueenSwords];
        // Rook: the two walls and the pushing wall (host bodies; clients draw them).
        GameObject deepWallA, deepWallB, deepPush;
        Rigidbody deepWallBodyA, deepWallBodyB, deepPushBody;
        float deepPushAge = -1f;
        // Bishop: the mouths. Knight: where the leap left from and where it lands.
        Vector3 deepMouthA, deepMouthB, deepFrom, deepLand;

        // ---------------------------------------------------------------- the contract (SwordFightSkills.Ult.cs)

        /// <summary>Q again while the deep ultimate runs (StepUlt hands its press here). Kept until a stage can use it.</summary>
        void DeepUltAgain()
        {
            if (UltDeep && UltStage != SfUlt.None) deepKey = true;
        }

        /// <summary>What the sword is handed while a deep ultimate runs (UltFilter hands it here): rooted in a windup and
        /// through the knight's leaps; afterwards the king, the rook and the bishop walk and cut (no sprint), the queen walks.</summary>
        PawnInput DeepUltFilter(PawnInput raw)
        {
            bool rooted = UltStage == SfUlt.Windup || Piece == PieceKind.Knight;
            bool cut = !rooted && Piece != PieceKind.Queen;
            raw.sprint = false;
            if (!cut) raw.shove = raw.shoveHeld = false;
            if (rooted)
            {
                raw.move = Vector3.zero;
                raw.jump = false;
            }
            return raw;
        }

        /// <summary>Aims and starts this piece's deep ultimate (BeginUlt, deep); false when it has nothing to go to (the light
        /// one is tried instead, SwordFightSkills.Ult.cs).</summary>
        bool StartDeepUlt()
        {
            if (Pawn == null || S == null) return false;
            Vector3 feet = Floor(Pawn.Hips.position);
            Vector3 face = DeepFace();
            ClearDeep();
            switch (Piece)
            {
                case PieceKind.King:
                    BeginUlt(feet, face, DeepKingShock, true);
                    break;
                case PieceKind.Queen:
                {
                    Vector3 spot = UltAimPoint(feet, face, DeepQueenRange, 0.5f);
                    Vector3 way = Flat(spot - feet);
                    BeginUlt(spot, way.sqrMagnitude > 1e-4f ? way : face, DeepQueenRadius, true);
                    DeepSword(spot);
                    break;
                }
                case PieceKind.Rook:
                    BeginUlt(feet - face * DeepRookBack, face, DeepRookLength, true);
                    MakeDeepWalls();
                    break;
                case PieceKind.Bishop:
                {
                    if (!DeepSpot(feet, face, DeepBishopRange, DeepBishopMin, out Vector3 far, out Vector3 way, out float d))
                    {
                        Say($"{Pawn.DisplayName}: 공간 접기 — 문을 열 바닥이 없음");
                        return false;
                    }
                    deepMouthA = feet;
                    deepMouthB = far;
                    BeginUlt(far, way, d, true);
                    break;
                }
                case PieceKind.Knight:
                {
                    if (!DeepSpot(feet, face, DeepKnightRange, DeepKnightMin, out Vector3 land, out Vector3 way, out float d))
                    {
                        Say($"{Pawn.DisplayName}: 폭풍 유랑 — 내려설 칸이 없음");
                        return false;
                    }
                    deepLand = land;
                    BeginUlt(land, way, d, true);
                    break;
                }
                default:
                    return false;
            }
            PoseDeepUlt(UltDir);
            return true;
        }

        /// <summary>One step of the running deep ultimate (host); false = over (StepUlt raises UltEnd and lets go).</summary>
        bool StepDeepUlt(float dt)
        {
            if (Pawn == null) return false;
            deepClock += dt;
            // Knocked down in its windup: called off, the gauge or the cooldown given back (as the light ones).
            if (UltStage == SfUlt.Windup && Pawn.State != PawnState.Active)
            {
                Say($"{Pawn.DisplayName}: {DeepUltName(Piece)} 끊김 (넘어짐)");
                RefundUlt();
                StopUlt(true);
                return true;   // already let go: StopUlt ended it
            }
            switch (Piece)
            {
                case PieceKind.King: return StepDeepKing(dt);
                case PieceKind.Queen: return StepDeepQueen(dt);
                case PieceKind.Rook: return StepDeepRook(dt);
                case PieceKind.Bishop: return StepDeepBishop(dt);
                case PieceKind.Knight: return StepDeepKnight(dt);
            }
            return false;
        }

        /// <summary>Whatever the deep ultimate holds lets go (its end, a call-off, a new round, a host change).</summary>
        void StopDeepUlt()
        {
            DropDeepBody(ref deepWallA, ref deepWallBodyA);
            DropDeepBody(ref deepWallB, ref deepWallBodyB);
            DropDeepBody(ref deepPush, ref deepPushBody);
            if (Piece == PieceKind.Knight)
            {
                if (Pawn != null && Pawn.OuterFlying) Pawn.EndFlight();
                PassThrough(false);
            }
            ClearDeep();
        }

        /// <summary>The sword raised through the cast, as the light ones (every PC: the host here, a client from the
        /// UltCast moment through SwordFightSkillFx.UltDeep.cs; Ult.cs leaves the deep ones' pose to them).</summary>
        internal void PoseDeepUlt(Vector3 dir)
        {
            Vector3 d = Flat(dir);
            ultPoseOn = true;
            ultPoseAt = Time.time;
            ultPoseDir = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }

        // ---------------------------------------------------------------- king 왕의 행차

        bool StepDeepKing(float dt)
        {
            if (UltStage == SfUlt.Windup)
            {
                if (UltTime < DeepKingWind) return true;
                DeepKingShockwave();
                UltNext(SfUlt.Go);
                return true;
            }
            if (UltTime >= DeepKingTime) return false;
            DeepKingAuraStep(dt);
            return true;
        }

        void DeepKingShockwave()
        {
            Vector3 c = Pawn.Hips.position;
            Raise(SfFxKind.UltBeat, null, Floor(c), UltDir, DeepKingShock, 1);
            int n = 0;
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                Vector3 d = Flat(other.Pawn.Hips.position - c);
                if (d.magnitude > DeepKingShock || Mathf.Abs(other.Pawn.Hips.position.y - c.y) > 2.5f) continue;
                Vector3 away = d.sqrMagnitude > 1e-4f ? d.normalized : UltDir;
                DeepThrow(other, away * DeepKingSpeed + Vector3.up * DeepKingUp, DeepKingDown, n++);
            }
            Say($"{Pawn.DisplayName}: 왕의 행차 — 적 {n}명 날림 · {DeepKingTime:0}초 동안 오라");
        }

        /// <summary>The aura round his hips: his side's fallen get up, the other side is kept out.</summary>
        void DeepKingAuraStep(float dt)
        {
            Vector3 c = Pawn.Hips.position;
            int n = 0;
            foreach (var other in All)
            {
                if (other == null || other == this || other.Pawn == null || other.Fighter == null || !other.Fighter.Alive) continue;
                var p = other.Pawn;
                Vector3 d = Flat(p.Hips.position - c);
                bool inside = d.magnitude <= DeepKingAura && Mathf.Abs(p.Hips.position.y - c.y) <= 2.5f;
                if (p.Team == Pawn.Team)
                {
                    if (!inside || p.State != PawnState.Ragdoll) { deepDown.Remove(p); continue; }
                    deepDown.TryGetValue(p, out float lying);
                    lying += dt;
                    if (lying < DeepKingRaise) { deepDown[p] = lying; continue; }
                    deepDown.Remove(p);
                    p.StandUp();
                    Say($"{Pawn.DisplayName}: 왕의 행차 — {p.DisplayName} 일으킴");
                    continue;
                }
                if (!inside || !IsEnemy(other)) continue;
                if (deepNext.TryGetValue(p, out float next) && deepClock < next) continue;
                deepNext[p] = deepClock + DeepKingEvery;
                Vector3 away = d.sqrMagnitude > 1e-4f ? d.normalized : -Flat(p.Facing).normalized;
                if (away.sqrMagnitude < 1e-4f) away = UltDir;
                DeepThrow(other, away * DeepKingRepel + Vector3.up * DeepKingRepelUp, DeepKingRepelDown, n++);
            }
        }

        // ---------------------------------------------------------------- queen 여왕의 차례

        bool StepDeepQueen(float dt)
        {
            bool hanging = false;
            for (int i = 0; i < deepCount; i++)
            {
                if (deepFall[i] <= 0f) continue;
                deepFall[i] -= dt;
                if (deepFall[i] <= 0f) DeepSwordFalls(i);
                else hanging = true;
            }
            if (UltStage == SfUlt.Windup)
            {
                if (UltTime >= DeepQueenWarn) UltNext(SfUlt.Go);
            }
            bool open = deepCount < DeepQueenSwords && deepClock < DeepQueenWindow;
            if (deepKey)
            {
                if (!open) deepKey = false;
                else if (Pawn.State == PawnState.Active && deepClock - deepLastPress >= DeepQueenGap)
                {
                    deepKey = false;
                    Vector3 feet = Floor(Pawn.Hips.position);
                    Vector3 spot = UltAimPoint(feet, DeepFace(), DeepQueenRange, 0.5f);
                    DeepSword(spot);
                    hanging = true;
                }
            }
            if (UltStage == SfUlt.After) return UltTime < UltAfter;
            if (!hanging && !open && UltStage != SfUlt.Windup) UltNext(SfUlt.After);
            return true;
        }

        /// <summary>A sword hangs over <paramref name="spot"/> (the first one's warning is the cast itself).</summary>
        void DeepSword(Vector3 spot)
        {
            if (deepCount >= DeepQueenSwords) return;
            int i = deepCount++;
            deepSpots[i] = spot;
            deepFall[i] = DeepQueenWarn;
            deepLastPress = deepClock;
            Vector3 way = Flat(spot - Pawn.Hips.position);
            Vector3 dir = way.sqrMagnitude > 1e-4f ? way.normalized : UltDir;
            if (i > 0) Raise(SfFxKind.UltBeat, null, spot, dir, DeepQueenRadius, 11 + i);
            Say($"{Pawn.DisplayName}: 여왕의 차례 — 검 {i + 1}/{DeepQueenSwords}");
        }

        void DeepSwordFalls(int i)
        {
            Vector3 at = deepSpots[i];
            Raise(SfFxKind.UltBeat, null, at, UltDir, DeepQueenRadius, i + 1);
            int n = 0;
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                Vector3 d = Flat(other.Pawn.Hips.position - at);
                if (d.magnitude > DeepQueenRadius || Mathf.Abs(other.Pawn.Hips.position.y - at.y) > 2.5f) continue;
                Vector3 away = d.sqrMagnitude > 1e-4f ? d.normalized : UltDir;
                DeepThrow(other, away * DeepQueenOut + Vector3.up * DeepQueenUp, DeepQueenDown, n++);
            }
        }

        // ---------------------------------------------------------------- rook 성채 선포

        bool StepDeepRook(float dt)
        {
            Vector3 side = Vector3.Cross(Vector3.up, UltDir);
            switch (UltStage)
            {
                case SfUlt.Windup:
                {
                    // The walls rise out of the floor (moved, so a piece on their line is lifted aside, not popped).
                    float k = Mathf.Clamp01(UltTime / DeepRookWind);
                    MoveDeepWalls(side, k);
                    if (UltTime < DeepRookWind) return true;
                    Raise(SfFxKind.UltBeat, null, UltAt, UltDir, UltSize, 1);
                    UltNext(SfUlt.Go);
                    return true;
                }
                case SfUlt.Go:
                {
                    if (deepKey)
                    {
                        deepKey = false;
                        if (deepCount == 0) SendDeepPush();
                    }
                    if (deepPushAge >= 0f) StepDeepPush(dt, side);
                    if (UltTime < DeepRookTime || deepPushAge >= 0f) return true;
                    Raise(SfFxKind.UltBeat, null, UltAt, UltDir, UltSize, 3);
                    UltNext(SfUlt.After);
                    return true;
                }
                default:
                {
                    deepKey = false;
                    MoveDeepWalls(side, 1f - Mathf.Clamp01(UltTime / DeepRookSink));
                    return UltTime < DeepRookSink;
                }
            }
        }

        /// <summary>The two walls' bodies on the host: kinematic boxes (no floor finder takes them, the arena's origin stays
        /// free), sunk under the floor until the windup raises them. Solid for every piece.</summary>
        void MakeDeepWalls()
        {
            deepWallA = MakeDeepBox("Rook deep wall L", new Vector3(DeepRookThick, DeepRookTall, DeepRookLength), out deepWallBodyA);
            deepWallB = MakeDeepBox("Rook deep wall R", new Vector3(DeepRookThick, DeepRookTall, DeepRookLength), out deepWallBodyB);
            MoveDeepWalls(Vector3.Cross(Vector3.up, UltDir), 0f, true);
        }

        /// <summary>The walls <paramref name="up"/> of the way out of the floor (0 = sunk, 1 = standing).</summary>
        void MoveDeepWalls(Vector3 side, float up, bool snap = false)
        {
            Vector3 mid = UltAt + UltDir * (DeepRookLength * 0.5f) + Vector3.up * (DeepRookTall * (up - 0.5f) - 0.02f);
            Vector3 off = side * (DeepRookGap * 0.5f);
            PlaceDeepBody(deepWallA, deepWallBodyA, mid - off, snap);
            PlaceDeepBody(deepWallB, deepWallBodyB, mid + off, snap);
        }

        void SendDeepPush()
        {
            deepCount = 1;
            deepPushAge = 0f;
            deepSet.Clear();
            float wide = DeepRookGap - DeepRookThick - 0.2f;
            deepPush = MakeDeepBox("Rook deep pushing wall", new Vector3(wide, DeepRookPushTall, DeepRookPushThick), out deepPushBody);
            // The rook's own side passes through it.
            var box = deepPush.GetComponent<BoxCollider>();
            foreach (var kv in RagdollPawn.ColliderOwner)
                if (kv.Key != null && kv.Value != null && kv.Value.Team == Pawn.Team) Physics.IgnoreCollision(box, kv.Key, true);
            PlaceDeepBody(deepPush, deepPushBody, UltAt + Vector3.up * (DeepRookPushTall * 0.5f), true);
            Raise(SfFxKind.UltBeat, null, UltAt, UltDir, UltSize, 2);
            Say($"{Pawn.DisplayName}: 성채 선포 — 밀어내는 벽");
        }

        void StepDeepPush(float dt, Vector3 side)
        {
            deepPushAge += dt;
            float k = Mathf.Clamp01(deepPushAge / DeepRookPushTime);
            Vector3 foot = UltAt + UltDir * (DeepRookLength * k);
            if (deepPushBody != null) deepPushBody.MovePosition(foot + Vector3.up * (DeepRookPushTall * 0.5f));
            DeepPushes(foot, side);
            if (deepPushAge < DeepRookPushTime) return;
            DropDeepBody(ref deepPush, ref deepPushBody);
            deepPushAge = -1f;
        }

        /// <summary>Enemies just ahead of the pushing wall in the corridor: the first touch throws them (the door), then their
        /// speed is topped up to the wall's so a limp body rolls ahead of it and out of the end (as the light wall does).</summary>
        void DeepPushes(Vector3 foot, Vector3 side)
        {
            float speed = DeepRookLength / DeepRookPushTime, face = DeepRookPushThick * 0.5f;
            float half = DeepRookGap * 0.5f - DeepRookThick * 0.5f;
            foreach (var other in All)
            {
                if (!IsEnemy(other)) continue;
                var p = other.Pawn;
                Vector3 d = Flat(p.Hips.position - foot);
                float along = Vector3.Dot(d, UltDir), across = Vector3.Dot(d, side);
                if (Mathf.Abs(across) > half + 0.2f || along < -face - 0.2f || along > face + 0.6f) continue;
                if (p.Hips.position.y < foot.y - 0.5f || p.Hips.position.y > foot.y + DeepRookPushTall + 1.2f) continue;
                if (deepSet.Add(p))
                {
                    DeepThrow(other, UltDir * (speed + 2f) + Vector3.up * 1.6f, DeepRookPushDown, deepSet.Count - 1);
                    continue;
                }
                float ahead = Vector3.Dot(Flat(p.Hips.linearVelocity), UltDir);
                if (ahead < speed + 1f) p.AddVelocity(UltDir * (speed + 1f - ahead));
            }
        }

        GameObject MakeDeepBox(string name, Vector3 size, out Rigidbody body)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(UltAt + Vector3.down * 5f, Quaternion.LookRotation(UltDir, Vector3.up));
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // A safety net: never outlives its ultimate by much, even if this component goes first.
            Destroy(go, DeepRookWind + DeepRookTime + DeepRookPushTime + DeepRookSink + 3f);
            return go;
        }

        static void PlaceDeepBody(GameObject go, Rigidbody body, Vector3 at, bool snap)
        {
            if (go == null || body == null) return;
            if (snap)
            {
                go.transform.position = at;
                body.position = at;
            }
            else body.MovePosition(at);
        }

        static void DropDeepBody(ref GameObject go, ref Rigidbody body)
        {
            if (go != null) Destroy(go);
            go = null;
            body = null;
        }

        // ---------------------------------------------------------------- bishop 공간 접기

        bool StepDeepBishop(float dt)
        {
            deepKey = false;
            if (UltStage == SfUlt.Windup)
            {
                if (UltTime < DeepBishopWind) return true;
                // Whoever stands in a mouth as it opens (the bishop in his own, at least) has to step off it first.
                foreach (var other in All)
                    if (other != null && other.Pawn != null && (InDeepMouth(other.Pawn, deepMouthA) || InDeepMouth(other.Pawn, deepMouthB)))
                        deepSet.Add(other.Pawn);
                Raise(SfFxKind.UltBeat, null, UltAt, UltDir, UltSize, 1);
                UltNext(SfUlt.Go);
                return true;
            }
            if (UltTime >= DeepBishopTime) return false;
            foreach (var other in All)
            {
                if (other == null || other.Pawn == null || other.Fighter == null || !other.Fighter.Alive) continue;
                var p = other.Pawn;
                bool inA = InDeepMouth(p, deepMouthA), inB = InDeepMouth(p, deepMouthB);
                if (deepSet.Contains(p))
                {
                    // Out of a mouth: it has to step off it before either takes it again.
                    if (!inA && !inB) deepSet.Remove(p);
                    continue;
                }
                if (!inA && !inB) continue;
                if (deepNext.TryGetValue(p, out float next) && deepClock < next) continue;
                // A piece a skill is carrying (a leap, a dash, an edge skill) is left to it: its driver would pull it back.
                if (p.OuterFlying || p.OuterDashing || other.EdgeStage != SfEdge.None) continue;
                DeepPass(other, inA ? deepMouthA : deepMouthB, inA ? deepMouthB : deepMouthA, inA ? 10 : 11);
            }
            return true;
        }

        bool InDeepMouth(RagdollPawn p, Vector3 mouth)
        {
            Vector3 h = p.Hips.position;
            float dy = h.y - mouth.y;
            return dy > -0.6f && dy < 2f && Flat(h - mouth).magnitude <= DeepBishopMouth;
        }

        /// <summary>The whole body moved from one mouth to the other with its speed (Teleport stands a pawn up: one that was
        /// lying is knocked down again for what it still owed, a plain knockdown - not a hit, so the meter is untouched).</summary>
        void DeepPass(SwordFightSkills other, Vector3 from, Vector3 to, int order)
        {
            var p = other.Pawn;
            Vector3 v = p.Hips.linearVelocity;
            bool down = p.State == PawnState.Ragdoll;
            float left = p.KnockdownLeft;
            float lift = Mathf.Max(p.standHeight + 0.02f, p.Hips.position.y - from.y);
            Vector3 face = Flat(v).sqrMagnitude > 0.04f ? Flat(v).normalized : Flat(p.Facing);
            other.Fighter.StopCombat();
            p.Teleport(to + Vector3.up * lift, face.sqrMagnitude > 1e-4f ? face : UltDir);
            if (down) p.Knockdown("공간 접기", Mathf.Max(0.3f, left));
            else if (BodyMotion) p.SnapPose(part => p.puppet[part] != null ? p.puppet[part].localRotation : (Quaternion?)null);
            p.AddVelocity(v);
            deepNext[p] = deepClock + DeepBishopEvery;
            deepSet.Add(p);
            Vector3 way = Flat(to - from);
            Raise(SfFxKind.UltBeat, null, from, way.sqrMagnitude > 1e-4f ? way.normalized : UltDir, way.magnitude, order);
            Say($"{Pawn.DisplayName}: 공간 접기 — {p.DisplayName} 통과");
        }

        // ---------------------------------------------------------------- knight 폭풍 유랑

        bool StepDeepKnight(float dt)
        {
            switch (UltStage)
            {
                case SfUlt.Windup:
                    if (UltTime < DeepKnightWind) return true;
                    DeepLeapOff();
                    return true;
                case SfUlt.Go:
                {
                    Vector3 land = deepLand + Vector3.up * (Pawn.standHeight + 0.03f);
                    float t = UltTime;
                    if (t < KnightTime)
                    {
                        Vector3 pos = KnightFlight(S, deepFrom, land, UltDir, t, out float tip);
                        Vector3 next = KnightFlight(S, deepFrom, land, UltDir, t + dt, out _);
                        Pawn.Fly(pos, (next - pos) / Mathf.Max(1e-4f, dt), tip, default, 26f);
                        return true;
                    }
                    if (HasFloor(Flat(land))) Pawn.Fly(land + Vector3.down * 0.035f, Vector3.zero, 12f, default, 30f);
                    else Pawn.EndFlight(Vector3.down * 3.5f);
                    DeepStomp();
                    UltNext(SfUlt.Hit);
                    return true;
                }
                case SfUlt.Hit:
                    if (Pawn.OuterFlying)
                    {
                        Vector3 land = deepLand + Vector3.up * (Pawn.standHeight + 0.03f);
                        if (UltTime < 0.24f) Pawn.Fly(land + Vector3.down * 0.035f, Vector3.zero, 12f, default, 30f);
                        else Pawn.EndFlight(Vector3.zero);
                    }
                    if (UltTime >= UltHitHold)
                    {
                        if (Pawn.OuterFlying) Pawn.EndFlight(Vector3.zero);
                        PassThrough(false);
                        UltNext(SfUlt.After);
                    }
                    return true;
                default:
                {
                    // Poised on the landing: Q again within the window leaps on; the last landing only has its after-taste.
                    if (deepCount >= DeepKnightLeaps) { deepKey = false; return UltTime < UltAfter; }
                    if (Pawn.State != PawnState.Active) return false;
                    if (deepKey)
                    {
                        deepKey = false;
                        Vector3 feet = Floor(Pawn.Hips.position);
                        if (DeepSpot(feet, DeepFace(), DeepKnightRange, DeepKnightMin, out Vector3 land, out Vector3 way, out float d))
                        {
                            deepLand = land;
                            UltAt = land;
                            UltDir = way;
                            UltSize = d;
                            DeepLeapOff();
                            return true;
                        }
                        Say($"{Pawn.DisplayName}: 폭풍 유랑 — 내려설 칸이 없음");
                    }
                    return UltTime < DeepKnightWindow;
                }
            }
        }

        void DeepLeapOff()
        {
            deepCount++;
            deepFrom = Pawn.Hips.position;
            PassThrough(true);
            Pawn.Face(UltDir);
            Raise(SfFxKind.UltBeat, null, deepLand, UltDir, UltSize, 1);
            UltNext(SfUlt.Go);
        }

        /// <summary>A landing: the eight L squares round it (and whoever is under it) thrown up and out.</summary>
        void DeepStomp()
        {
            Vector3 land = Floor(Pawn.Hips.position);
            KnightSquaresAt(land, UltDir);
            Raise(SfFxKind.UltBeat, null, land, UltDir, S.knightCell, 1 + deepCount);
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
                DeepThrow(other, away * DeepKnightOut + Vector3.up * DeepKnightUp, DeepKnightDown, n++);
            }
        }

        // ---------------------------------------------------------------- shared

        /// <summary>One enemy thrown by a deep ultimate: as the light ones' throw (the door, its own skill cut short, the
        /// moment for the pictures and the kill credit), but not once per cast - each blow decides who it takes.</summary>
        void DeepThrow(SwordFightSkills other, Vector3 velocity, float down, int order)
        {
            var target = other.Pawn;
            if (target == null || other.Fighter == null) return;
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
        }

        /// <summary>Where the piece aims now (the mouse's way, else its facing).</summary>
        Vector3 DeepFace()
        {
            Vector3 face = Flat(aimOverride ?? rawAim);
            if (face.sqrMagnitude < 1e-4f) face = Flat(Pawn.Facing);
            return face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
        }

        /// <summary>The aimed spot within range, pulled back toward the piece until there is floor under it.</summary>
        bool DeepSpot(Vector3 feet, Vector3 face, float range, float min, out Vector3 spot, out Vector3 way, out float d)
        {
            Vector3 aim = UltAimPoint(feet, face, range, min);
            way = Flat(aim - feet);
            d = way.magnitude;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : face;
            while (d > min && !HasFloor(Flat(feet + way * d))) d -= 0.5f;
            d = Mathf.Max(d, min);
            spot = Floor(feet + way * d);
            return HasFloor(Flat(feet + way * d));
        }

        void ClearDeep()
        {
            deepKey = false;
            deepCount = 0;
            deepClock = 0f;
            deepLastPress = -10f;
            deepPushAge = -1f;
            deepDown.Clear();
            deepNext.Clear();
            deepSet.Clear();
            for (int i = 0; i < deepFall.Length; i++) deepFall[i] = 0f;
        }
    }
}
