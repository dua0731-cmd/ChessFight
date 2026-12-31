using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-29 (개편판, SwordFeature.Third; the user: "퀸만 셋 다 새로", "그냥 다 개발 진행해"): the queen's two new
    /// skills on her F and her E. Only where the match has third skills (<see cref="QueenNew"/>): in the user's fixed
    /// version (SwordVariant.Final, R1025) her F is 꼬치 베기 and her E 체크메이트 일섬, to the line.
    /// - F, 왕관 검진 (plan 6-5): eight swords of light round her for two and a half seconds, at once, while she walks at
    ///   70%. A sword's cut at her is taken on the sword nearest its cutter - the cut ends, the cutter is shoved a step
    ///   and a half back on its feet, that sword is gone. Then a star shows on the floor for 0.4 s and the swords that are
    ///   left fly five metres, each along its own ray. The rays are set as she begins (the way she faced, every 45
    ///   degrees) and do not turn with her, so the gaps between them can be stood in.
    ///   The swords left are a set of eight bits, sent in the F block's wave number (a byte: 0..255 as it is).
    /// - E, 암전 (plan 6-6): the same condition as the cut it replaces (an enemy in the edge zone within 5 m). The floor
    ///   round that enemy goes dark for half a second and red eyes open on its inner side; then she is there and cuts
    ///   everyone within 2.2 m out toward the edge. Nobody is held: walking in from the edge is the way out.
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
            int best = -1;
            float bestAngle = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                float a = Vector3.Angle(CrownWay(Dir, i), toward);
                if (a >= bestAngle) continue;
                bestAngle = a;
                best = i;
            }
            if (best < 0) return false;
            mask &= ~(1 << best);
            WaveFront = mask / 20f;
            // The cutter: its cut ends, and it is shoved back on its feet (not floored).
            attacker.StopCombat();
            if (attacker.Pawn.State == PawnState.Active) attacker.Pawn.AddVelocity(toward * T.crownParrySpeed);
            Vector3 sword = Pawn.Hips.position + CrownWay(Dir, best) * T.crownRing + Vector3.up * 0.35f;
            Raise(SfFxKind.QueenCrownParry, attacker.Pawn, sword, toward, T.crownParryPush, best);
            Say($"{Pawn.DisplayName}: 왕관 검진 — {attacker.Pawn.DisplayName}의 칼을 받아침 (남은 검 {CrownCount(mask)}자루)");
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
            for (int i = 0; i < 8; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                Vector3 way = CrownWay(Dir, i);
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
            Raise(SfFxKind.QueenCrownBurst, null, Point, Dir, T.crownReach, mask);
            Say($"{Pawn.DisplayName}: 왕관 검진 — 검 {CrownCount(mask)}자루 발사, 적 {struck}명");
        }

        // ---------------------------------------------------------------- E: 암전

        /// <summary>BeginEdge's part for the new queen: the dark round the enemy and the eyes on its inner side.</summary>
        void BeginDark(SwordFightEdgeFloor floor)
        {
            var T = Third;
            var target = EdgeTarget;
            Vector3 hips = Pawn.Hips.position, th = target.Hips.position;
            EdgeOut = EdgeGlow.outward;
            EdgeAt = Floor(th);
            // The eyes open on the enemy's inner side - nearer it where the floor is missing there, where she stands
            // if there is none at all.
            Vector3 spot = Flat(th) - EdgeOut * T.darkEye;
            for (float back = T.darkEye - 0.2f; back >= 0.39f && !floor.OnFloor(spot + Vector3.up * floor.Top); back -= 0.2f) spot = Flat(th) - EdgeOut * back;
            if (!floor.OnFloor(spot + Vector3.up * floor.Top)) spot = Flat(hips);
            EdgeLand = Floor(spot + Vector3.up * floor.Top);
            Pawn.Face(th - hips);
            SetEdge(SfEdge.Windup, DarkText);
            Raise(SfFxKind.EdgeCast, target, Floor(hips), Flat(th - hips).normalized, 0f);
            Raise(SfFxKind.QueenDarkCast, target, EdgeAt, EdgeOut, T.darkZone);
            Say($"{Pawn.DisplayName}: 암전 예고 → {target.DisplayName} ({Flat(th - hips).magnitude:0.0} m)");
        }

        /// <summary>StepQueenEdge's windup for the new queen: half a second of dark, then she is where the eyes were and
        /// cuts everyone near out toward the edge. (Its recovery is the old cut's: nobody is held, so it only waits.)</summary>
        void StepDark()
        {
            var T = Third;
            if (Pawn.State != PawnState.Active) { InterruptEdge("넘어짐"); return; }
            if (EdgeTime < T.darkWarn) return;
            Vector3 ground = EdgeLand;
            EdgeStart = Pawn.Hips.position;
            QueenArrives(ground, EdgeOut, EdgeTarget);
            Raise(SfFxKind.QueenDarkCut, null, ground, EdgeOut, T.darkRadius);
            var reached = ThirdReached(ground, T.darkRadius);
            for (int i = 0; i < reached.Count; i++)
                Hit(reached[i].other, EdgeOut, SwordThird.Push(SwordThird.MaxPush, i), "암전", SfFxKind.QueenDarkHit, i);
            Say($"{Pawn.DisplayName}: 암전 — 반경 {T.darkRadius:0.0} m 안 적 {reached.Count}명을 판 바깥쪽으로 벰");
            SetEdge(SfEdge.Recovery, "후딜");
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
