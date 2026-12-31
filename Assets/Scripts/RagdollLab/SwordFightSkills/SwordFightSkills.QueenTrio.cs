using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-29 (개편판, SwordFeature.Third; the user: "퀸만 셋 다 새로", "그냥 다 개발 진행해"): the queen's two new
    /// skills on her F and her E. Only where the match has third skills (<see cref="QueenNew"/>): in the user's fixed
    /// version (SwordVariant.Final, R1025) her F is 꼬치 베기 and her E 체크메이트 일섬, to the line.
    /// - F, 왕관 검진 (plan 6-5): eight swords of light round her for two and a half seconds, at once, while she walks at
    ///   70%. They go slowly round her, a quarter turn in all (2026-12-31, the user: "f를 누르면 천천히 돌아가는 칼과 상대가
    ///   다가오면 그 특정 칼이 상대를 때리는"): an enemy on its feet that comes within 1.9 m is struck by the sword nearest
    ///   it, and a sword's cut at her is taken on the sword nearest its cutter - either way its cut ends, it is shoved a
    ///   step and a half back on its feet, and that sword is gone. A piece in the middle of a skill is not struck: skills
    ///   go through. Then a star shows on the floor for 0.4 s and the swords that are left fly five metres, each along its
    ///   own ray. The rays are the ones she began with (the way she faced, every 45 degrees) and do not turn with her, so
    ///   the gaps between them can be stood in; the turn brings the swords to rest on them.
    ///   The swords left are a set of eight bits, sent in the F block's wave number (a byte: 0..255 as it is); how far
    ///   round they are is the skill's clock, which every screen has.
    /// - E, 암전 (plan 6-6). Remade 2026-12-31 (the user: "암전을 가장자리 말고 플레이어 위치에 따라서 판 전체에 할 수 있으며 상대
    ///   플레이어는 암전으로 가둬지고 암전으로 가둔 플레이어 칼을 휘두르면 상대 화면에 칼 휘두르는 게 보이게"): it takes any enemy on
    ///   the board. The floor 4 m round it goes dark and red eyes open beside it; half a second later she is where they
    ///   were, and the dark stands for three seconds more. Every enemy in it is shut in: it cannot walk out of it (nor off
    ///   the board), starts no skill but its ultimate, and sees black, her eyes and her sword as it swings
    ///   (<see cref="SwordDarkView"/>). She walks and cuts as ever, her other skills waiting. E again, or the end of its
    ///   time with someone in reach, is the last cut: everyone within 2.2 m of her thrown away from her, the dark gone.
    ///   Out of it: a blow that sends a piece past its edge, its ultimate, or her being floored (it ends at once).
    /// The host runs both; a client draws them from the F and E state it is sent and their moments.
    /// Not seen in Unity yet.
    /// </summary>
    public partial class SwordFightSkills
    {
        const string CrownText = "왕관 검진", CrownStarText = "별", DarkText = "암전";

        /// <summary>This queen's F and E are the reworked version's.</summary>
        public bool QueenNew => Piece == PieceKind.Queen && SwordReworkNow.Has(SwordFeature.Third);

        /// <summary>The swords still up, a bit each (bit i: the one on ray i).</summary>
        public int CrownSwords => QueenNew ? Mathf.Clamp(Mathf.RoundToInt(WaveFront * 20f), 0, 255) : 0;

        /// <summary>Ray <paramref name="i"/> of the eight (0: the way she faced as she began, then every 45 degrees to
        /// her right).</summary>
        public static Vector3 CrownWay(Vector3 dir, int i) => Quaternion.AngleAxis(45f * i, Vector3.up) * dir;

        /// <summary>Sword 0's way now: where she faced as she began, and the slow turn since. Sword i's is CrownWay of it.</summary>
        public Vector3 CrownAlong => Quaternion.AngleAxis(CrownTurned(StageTime), Vector3.up) * Dir;

        /// <summary>How far round the swords have gone (degrees) this long into the skill.</summary>
        public static float CrownTurned(float time) => SwordThird.CrownTurn(time / Mathf.Max(0.05f, Third.crownHold), Third.crownTurn);

        /// <summary>The sword nearest an enemy that way from her, of those left (-1: none).</summary>
        public int CrownNearest(Vector3 toward) =>
            SwordThird.CrownNearest(CrownSwords, CrownTurned(StageTime), Vector3.SignedAngle(Dir, Flat(toward), Vector3.up));

        /// <summary>Her swords are up (the hold and the star).</summary>
        public bool CrownUp => QueenNew && EdgeStage == SfEdge.None && Stage == SfStage.Active;

        /// <summary>The star on the floor as it draws out (0 through the hold, 0..1 through the star).</summary>
        public float CrownStar => CrownUp ? Mathf.Clamp01((StageTime - Third.crownHold) / Mathf.Max(0.05f, Third.crownStar)) : 0f;

        // ---------------------------------------------------------------- F: 왕관 검진

        void BeginCrown()
        {
            Uses++;
            glanced.Clear();
            hitSet.Clear();
            crownStruck.Clear();
            Vector3 face = Flat(Pawn.Facing);
            Dir = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
            Point = Floor(Pawn.Hips.position);
            WaveFront = 255f / 20f;   // all eight
            Fighter.CancelSwing();
            SetStage(SfStage.Active, CrownText);
            Raise(SfFxKind.QueenCrownCast, null, Point, Dir, Third.crownHold);
            Say($"{Pawn.DisplayName}: 왕관 검진 — 빛의 검 여덟 자루");
        }

        void StepCrown()
        {
            var T = Third;
            switch (Stage)
            {
                case SfStage.Active:
                    if (StageTime < T.crownHold)
                    {
                        Point = Floor(Pawn.Hips.position);   // the swords go with her
                        CrownStrikes();
                        break;
                    }
                    if (Detail != CrownStarText)
                    {
                        // The star is where she stands now, and she stands there until they fly.
                        Detail = CrownStarText;
                        Point = Floor(Pawn.Hips.position);
                    }
                    if (StageTime < T.crownHold + T.crownStar) break;
                    CrownBurst();
                    SetStage(SfStage.Recovery, "후딜");
                    break;
                case SfStage.Recovery:
                    if (StageTime >= T.crownRecovery) Finish();
                    break;
                default:
                    Finish();
                    break;
            }
        }

        /// <summary>A sword's cut is about to land on her (SwordFightPawn, through Parry): a sword of light takes it.</summary>
        bool CrownParry(SwordFightPawn attacker, Vector3 at)
        {
            var T = Third;
            if (!QueenNew || NetPuppet || EdgeStage != SfEdge.None || Stage != SfStage.Active || StageTime >= T.crownHold) return false;
            if (Fighter == null || !Fighter.Alive || Pawn == null || attacker == null || attacker.Pawn == null) return false;
            int mask = CrownSwords;
            if (mask == 0) return false;
            Vector3 toward = Flat(attacker.Pawn.Hips.position - Pawn.Hips.position);
            toward = toward.sqrMagnitude > 1e-4f ? toward.normalized : Dir;
            if (!CrownBlow(attacker, toward)) return false;
            Say($"{Pawn.DisplayName}: 왕관 검진 — {attacker.Pawn.DisplayName}의 칼을 받아침 (남은 검 {CrownCount(CrownSwords)}자루)");
            return true;
        }

        // When each piece was last struck by a sword of the crown (the skill's clock).
        readonly Dictionary<RagdollPawn, float> crownStruck = new Dictionary<RagdollPawn, float>();

        /// <summary>The hold: whoever has come near on its feet is struck by the sword nearest it.</summary>
        void CrownStrikes()
        {
            var T = Third;
            if (T.crownNear <= 0f || StageTime < T.crownReady) return;
            foreach (var other in All)
            {
                if (CrownSwords == 0) return;
                if (!IsEnemy(other) || other.Pawn.State != PawnState.Active || Untargetable(other) || CrownSpares(other)) continue;
                Vector3 away = Flat(other.Pawn.Hips.position - Pawn.Hips.position);
                if (away.magnitude > T.crownNear || Over(other, Point.y)) continue;
                if (crownStruck.TryGetValue(other.Pawn, out float last) && StageTime - last < T.crownAgain) continue;
                if (CrownBlow(other.Fighter, away.sqrMagnitude > 1e-4f ? away.normalized : Dir))
                    Say($"{Pawn.DisplayName}: 왕관 검진 — 다가온 {other.Pawn.DisplayName}을(를) 검이 때림 (남은 검 {CrownCount(CrownSwords)}자루)");
            }
        }

        /// <summary>A piece in the middle of a skill goes through the swords (they do not stop skills): not while it aims, nor
        /// once it is recovering.</summary>
        static bool CrownSpares(SwordFightSkills o) =>
            o.Stage == SfStage.Windup || o.Stage == SfStage.Active || o.EdgeStage == SfEdge.Windup || o.EdgeStage == SfEdge.Active
            || o.ThirdStage == SfThird.Windup || o.ThirdStage == SfThird.Active || o.UltStage != SfUlt.None;

        /// <summary>The sword nearest <paramref name="enemy"/> strikes it and is spent: its cut ends and it is shoved back on
        /// its feet, not floored. False with no sword left.</summary>
        bool CrownBlow(SwordFightPawn enemy, Vector3 toward)
        {
            var T = Third;
            int sword = CrownNearest(toward);
            if (sword < 0) return false;
            Vector3 from = Pawn.Hips.position + CrownWay(CrownAlong, sword) * T.crownRing + Vector3.up * 0.35f;
            WaveFront = (CrownSwords & ~(1 << sword)) / 20f;
            crownStruck[enemy.Pawn] = StageTime;
            enemy.StopCombat();
            // (TakeHit, not a bare velocity: a standing piece's feet take that back within a few steps - 0.05 m, measured.)
            if (enemy.Pawn.State == PawnState.Active) enemy.Pawn.TakeHit(toward * T.crownParrySpeed, 0f, 0f, false);
            Raise(SfFxKind.QueenCrownParry, enemy.Pawn, from, toward, T.crownParryPush, sword);
            return true;
        }

        static int CrownCount(int mask)
        {
            int n = 0;
            for (int i = 0; i < 8; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }

        /// <summary>The swords that are left fly: each along its ray, throwing whoever it meets along it, the nearest
        /// furthest (3.72 / 2.6 / 1.86 m). A piece is thrown by one sword only.</summary>
        void CrownBurst()
        {
            var T = Third;
            int mask = CrownSwords, struck = 0;
            Vector3 along = CrownAlong;   // the whole turn is made: on the rays she began with
            for (int i = 0; i < 8; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                Vector3 way = CrownWay(along, i);
                var line = InLine(Point, way, 0.2f, T.crownReach, T.crownHalf);
                int order = 0;
                foreach (var (p, _) in line)
                {
                    if (hitSet.Contains(p)) continue;
                    var other = ThirdSkillsOf(p);
                    if (other == null || !Reaches(other)) continue;
                    Hit(other, way, SwordThird.Push(SwordThird.MaxPush, order++), "왕관 검진", SfFxKind.QueenCrownHit, struck++);
                }
            }
            // order = the swords that flew (the set of bits), so every screen draws the same rays.
            Raise(SfFxKind.QueenCrownBurst, null, Point, along, T.crownReach, mask);
            Say($"{Pawn.DisplayName}: 왕관 검진 — 검 {CrownCount(mask)}자루 발사, 적 {struck}명");
        }

        // ---------------------------------------------------------------- E: 암전

        /// <summary>Why she cannot use it (EdgeWhy; on the wire by its place in WhyTexts).</summary>
        public const string DarkWhy = "판 위에 쓸 수 있는 적이 없음";

        /// <summary>Her dark has closed and stands (EdgeTime is its clock). Not an edge stage: she walks and cuts as ever.</summary>
        public bool DarkOn { get; private set; }

        /// <summary>There is a dark round <see cref="EdgeAt"/> now, closing or standing.</summary>
        public bool DarkUp => QueenNew && (DarkOn || EdgeStage == SfEdge.Windup);

        /// <summary>How long it still stands (s).</summary>
        public float DarkLeft => DarkOn ? Mathf.Max(0f, Third.darkHold - EdgeTime) : 0f;

        /// <summary>This piece is shut in her dark now (every machine tells it the same way, from where the bodies are):
        /// an enemy within its edge, on the board. Not one under its protection, under the board, or in its ultimate.
        /// <paramref name="caught"/>: it already was (kept a little past the edge).</summary>
        public bool DarkTakes(SwordFightSkills other, bool caught)
        {
            if (!DarkUp || !IsEnemy(other) || other.UltActive || Untargetable(other)) return false;
            Vector3 h = other.Pawn.Hips.position;
            if (!SwordThird.DarkTakes(Flat(h - EdgeAt).magnitude, Third.darkZone, caught) || h.y < EdgeAt.y) return false;
            var floor = SwordFightEdgeFloor.Current;
            return floor == null || floor.OnFloor(h);
        }

        /// <summary>Whom she would take: any enemy on the board; the one the camera looks at most, then the nearest.</summary>
        RagdollPawn DarkPick(SwordFightEdgeFloor floor)
        {
            RagdollPawn best = null;
            float least = float.MaxValue;
            Vector3 me = Flat(Pawn.Hips.position), aim = AimFlat();
            foreach (var other in All)
            {
                if (!IsEnemy(other) || Untargetable(other)) continue;
                Vector3 h = other.Pawn.Hips.position, d = Flat(h) - me;
                if (!floor.OnFloor(h) || d.magnitude > Third.darkRange) continue;
                float score = Vector3.Angle(aim, d) + d.magnitude * 4f;
                if (score >= least) continue;
                least = score;
                best = other.Pawn;
            }
            return best;
        }

        /// <summary>BeginEdge's part for the new queen: the dark round the enemy, and the eyes on the side she comes from.</summary>
        void BeginDark(SwordFightEdgeFloor floor)
        {
            var T = Third;
            var target = EdgeTarget;
            Vector3 hips = Pawn.Hips.position, th = target.Hips.position, way = Flat(th - hips);
            float apart = way.magnitude;
            EdgeOut = apart > 1e-2f ? way / apart : Flat(Pawn.Facing).normalized;
            EdgeAt = Floor(th);
            // The eyes open between the two of them - nearer the enemy where the floor is missing, where she stands if she
            // is that near already.
            Vector3 spot = Flat(hips);
            for (float back = Mathf.Min(T.darkEye, apart); back >= 0.39f; back -= 0.2f)
            {
                Vector3 at = Flat(th) - EdgeOut * back;
                if (!floor.OnFloor(at + Vector3.up * floor.Top)) continue;
                spot = at;
                break;
            }
            EdgeLand = Floor(spot + Vector3.up * floor.Top);
            Pawn.Face(way);
            SetEdge(SfEdge.Windup, DarkText);
            Raise(SfFxKind.EdgeCast, target, Floor(hips), EdgeOut, 0f);
            Raise(SfFxKind.QueenDarkCast, target, EdgeAt, EdgeOut, T.darkZone);
            Say($"{Pawn.DisplayName}: 암전 예고 → {target.DisplayName} ({apart:0.0} m)");
            ShutIn();
        }

        /// <summary>StepQueenEdge's windup for the new queen: half a second of dark, then she is where the eyes were, free
        /// to walk and cut, and it stands.</summary>
        void StepDark()
        {
            if (Pawn.State != PawnState.Active) { InterruptEdge("넘어짐"); return; }
            int shut = ShutIn();
            if (EdgeTime < Third.darkWarn) return;
            Vector3 to = EdgeTarget != null ? Flat(EdgeTarget.Hips.position - EdgeLand) : EdgeOut;
            to = to.sqrMagnitude > 1e-2f ? to.normalized : EdgeOut;
            EdgeStart = Pawn.Hips.position;
            Pawn.Teleport(EdgeLand + Vector3.up * (Pawn.standHeight + 0.02f), to);
            SetEdge(SfEdge.None, "");
            DarkOn = true;
            EdgeCondition = false;
            StartEdgeCooldown(1f);   // (held at the whole of it until the dark is gone)
            Say($"{Pawn.DisplayName}: 암전 — 적 {shut}명을 가둠, {Third.darkHold:0.0}초");
        }

        /// <summary>The dark standing: who is in it stays in it. It ends as she is floored, with its last cut, or by itself
        /// once nobody is left in it. True while it stands (her other skills wait).</summary>
        bool StepDarkHold(bool press, float dt)
        {
            var T = Third;
            EdgeTime += dt;
            edgeCooldownLeft = EdgeCooldownTotal;
            if (Pawn.State != PawnState.Active || Seized) { InterruptEdge("넘어짐"); return false; }
            int shut = ShutIn();
            if (press && EdgeTime >= T.darkLeast) { DarkCut(); return true; }
            if (shut == 0 && EdgeTime >= T.darkLeast) { DarkLifts("안에 남은 적 없음"); return false; }
            if (EdgeTime < T.darkHold) return true;
            // Its time is up. A swing under way is let out first.
            if (Fighter.Attacking && EdgeTime < T.darkHold + 0.5f) return true;
            if (ThirdReached(Pawn.Hips.position, T.darkRadius).Count > 0) { DarkCut(); return true; }
            DarkLifts("시간이 다 됨");
            return false;
        }

        void DarkLifts(string why)
        {
            Say($"{Pawn.DisplayName}: 암전 걷힘 ({why})");
            FinishEdge();
        }

        /// <summary>The last cut: all round her where she stands, everyone in reach thrown away from her, the dark cut open.</summary>
        void DarkCut()
        {
            var T = Third;
            Vector3 ground = Floor(Pawn.Hips.position);
            Fighter.CancelSwing();
            var reached = new List<(SwordFightSkills other, Vector3 away)>(ThirdReached(ground, T.darkRadius));
            Vector3 way = reached.Count > 0 && reached[0].away.sqrMagnitude > 0.01f ? reached[0].away : Flat(Pawn.Facing);
            EdgeOut = way.normalized;
            EdgeStart = Pawn.Hips.position;
            EdgeLand = ground;
            DarkOn = false;
            QueenArrives(ground, EdgeOut, reached.Count > 0 ? reached[0].other.Pawn : null);
            Raise(SfFxKind.QueenDarkCut, null, ground, EdgeOut, T.darkRadius);
            for (int i = 0; i < reached.Count; i++)
            {
                Vector3 off = reached[i].away;
                Hit(reached[i].other, off.sqrMagnitude > 0.01f ? off.normalized : EdgeOut, SwordThird.Push(SwordThird.MaxPush, i), "암전", SfFxKind.QueenDarkHit, i);
            }
            Say($"{Pawn.DisplayName}: 암전 — 마지막 베기, 반경 {T.darkRadius:0.0} m 안 적 {reached.Count}명");
            SetEdge(SfEdge.Recovery, "후딜");
        }

        /// <summary>Everyone her dark has, shut in for this step. How many.</summary>
        int ShutIn()
        {
            int n = 0;
            foreach (var other in All)
            {
                if (!DarkTakes(other, other != null && other.Caged && other.cagedBy == this)) continue;
                other.Cage(this);
                n++;
            }
            return n;
        }

        // ---------------------------------------------------------------- the piece shut in it

        // (Told again every step by the queen's: gone two steps after she stops.)
        float cagedLeft;
        SwordFightSkills cagedBy;

        /// <summary>Host: this piece is shut in an enemy queen's dark. It keeps its sword, its feet and its ultimate; it does
        /// not walk out and starts no other skill.</summary>
        public bool Caged => cagedLeft > 0f && cagedBy != null;

        void Cage(SwordFightSkills by)
        {
            if (!Caged)
            {
                // What it was aiming is let go of (no cooldown).
                if (Stage == SfStage.Aim) Clear();
                if (EdgeStage == SfEdge.Aim) BishopCallsOff("암전에 갇힘");
            }
            cagedBy = by;
            cagedLeft = 2.5f * Time.fixedDeltaTime;
            HoldIn();
        }

        /// <summary>The ways out near it: the dark's wall and the board's edge, each with the metres left to it.</summary>
        int CageWalls(out Vector3 outA, out float roomA, out Vector3 outB, out float roomB)
        {
            outA = outB = Vector3.zero;
            roomA = roomB = 99f;
            if (cagedBy == null) return 0;
            Vector3 h = Pawn.Hips.position, off = Flat(h - cagedBy.EdgeAt);
            float d = off.magnitude;
            if (d > 0.05f) { outA = off / d; roomA = Third.darkZone - Third.darkWall - d; }
            var floor = SwordFightEdgeFloor.Current;
            if (floor != null && floor.Nearest(h, out var e)) { outB = e.outward; roomB = e.distance - Third.darkWall; }
            return 2;
        }

        /// <summary>On its own feet it is stopped at the wall. Thrown, or carried by a skill it had begun, it is not.</summary>
        void HoldIn()
        {
            if (Pawn.State != PawnState.Active || Pawn.OuterFlying || Pawn.OuterDashing || FallTime >= 0f || CageWalls(out var a, out float ra, out var b, out float rb) == 0) return;
            for (int i = 0; i < 2; i++)
            {
                Vector3 way = i == 0 ? a : b;
                float room = i == 0 ? ra : rb;
                if (way == Vector3.zero || room > 1.2f) continue;
                float over = Vector3.Dot(Flat(Pawn.Hips.linearVelocity), way) - SwordThird.DarkWall(room);
                if (over > 0f) Pawn.AddVelocity(-way * over);
            }
        }

        /// <summary>What it is told to walk, without the part that goes on into a wall it stands at.</summary>
        Vector3 CagedMove(Vector3 move)
        {
            if (CageWalls(out var a, out float ra, out var b, out float rb) == 0) return move;
            for (int i = 0; i < 2; i++)
            {
                Vector3 way = i == 0 ? a : b;
                float room = i == 0 ? ra : rb, on = Vector3.Dot(move, way);
                if (room < 0.25f && on > 0f) move -= way * on;
            }
            return move;
        }

        // ---------------------------------------------------------------- the sword and the body through 왕관 검진

        Vector3? CrownBlade(Vector3 f)
        {
            Vector3 home = Fighter != null ? Fighter.HomeBlade : f;
            Vector3 salute = (Vector3.up + f * 0.14f).normalized, high = (Vector3.up - f * 0.1f).normalized;
            Vector3 swept = (f - Vector3.up * 0.35f).normalized;
            var T = Third;
            switch (Stage)
            {
                case SfStage.Active:
                    // Upright before her through the hold; raised as the star draws out.
                    if (StageTime < T.crownHold) return Vector3.Slerp(home, salute, Smooth(StageTime / 0.2f));
                    return Vector3.Slerp(salute, high, Smooth((StageTime - T.crownHold) / Mathf.Max(0.05f, T.crownStar)));
                case SfStage.Recovery:
                    // Brought down as they fly, then handed back.
                    return Vector3.Slerp(Vector3.Slerp(high, swept, Out2(StageTime / 0.08f)), home, Sm(0.12f, Mathf.Max(0.15f, T.crownRecovery), StageTime));
            }
            return null;
        }

        bool CrownKey(ref BodyKey k)
        {
            var T = Third;
            var poised = Upper(0f, -3f, new Vector3(-5f, 0f, 0f), new Vector3(-4f, 0f, 0f));
            poised.armL = new Vector3(-0.75f, 0.25f, 0.2f).normalized; poised.armW = 1f;
            var lifted = Upper(0f, -8f, new Vector3(-12f, 0f, 0f), new Vector3(-14f, 0f, 0f));
            lifted.armL = new Vector3(-0.5f, 0.8f, 0.1f).normalized; lifted.armW = 1f;
            var loosed = Upper(0f, 10f, new Vector3(12f, 0f, 0f), new Vector3(6f, 0f, 0f));
            loosed.armL = new Vector3(-0.8f, -0.3f, -0.2f).normalized; loosed.armW = 1f;
            switch (Stage)
            {
                case SfStage.Active:
                    if (StageTime < T.crownHold)
                    {
                        k = poised;
                        k.w = k.armW = Out2(StageTime / 0.2f);
                        return true;
                    }
                    k = Mix(poised, lifted, Smooth((StageTime - T.crownHold) / Mathf.Max(0.05f, T.crownStar)));
                    return true;
                case SfStage.Recovery:
                    k = Mix(lifted, loosed, Out2(StageTime / 0.08f));
                    k.w = k.armW = 1f - Sm(0.12f, Mathf.Max(0.15f, T.crownRecovery), StageTime);
                    return true;
            }
            return false;
        }
    }
}
