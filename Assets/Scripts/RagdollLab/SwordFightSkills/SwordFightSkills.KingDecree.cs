using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The king's third skill, 왕명 (개편판, SwordFeature.Third; plan 6-1), in two halves since 2026-12-31 (the user:
    /// "앞에 사전 작업이 필요해 … 이건 후반 작업이야 칼을 들지 말고 칼을 바닥에다가 내려 치고 그로 인한 잔금과 플레이어들이
    /// 땅에 엎드려 있어야 해"):
    /// <list type="number">
    /// <item>The blow (windup 0.55 s, he can be struck out of it): the sword is not held up - he draws it back low at his side
    /// and brings it straight down on the floor ahead of him.</item>
    /// <item>The splits: from where it struck they run out to the circle's rim in 0.45 s (1.0 s after the press, when the old
    /// 왕명 struck), and each enemy standing in the circle goes down as they get to it - face down, its head toward him, and
    /// kept down flat while he holds the sword in the floor.</item>
    /// <item>What it did before: the sword is torn out and lifted, driven in, and he turns once, cutting everyone within the
    /// counter's reach away.</item>
    /// </list>
    /// The host runs it; a client's copy draws it from the stage and its clock (SwordWire: the same stages and detail
    /// lines as before, so nothing new goes on the wire but the blow's own moment, SfFxKind.KingDecreeStrike).
    /// </summary>
    public partial class SwordFightSkills
    {
        // The enemies the splits have reached, and the way each lies (its head).
        readonly List<(SwordFightSkills other, Vector3 head)> pressed = new List<(SwordFightSkills, Vector3)>();

        /// <summary>How far round the king's turn is (0..1; 0 before it starts).</summary>
        public float ThirdSpin => Piece == PieceKind.King && ThirdStage == SfThird.Active
            ? Mathf.Clamp01((ThirdTime - Third.KingSweepAt) / Mathf.Max(0.05f, Third.kingSpinTime)) : 0f;

        /// <summary>Where the king's blade is held as his turn starts: this far to his right of the way he faces (degrees).</summary>
        public const float KingSweepFrom = 34.5f;

        /// <summary>Where the sword strikes the floor: what the splits run from.</summary>
        public Vector3 KingBlowAt => ThirdAt + ThirdDir * Third.kingTip;

        /// <summary>How far the splits have run from the blow (m) <paramref name="after"/> s after it: fast at first.</summary>
        public static float KingSplitFront(float after)
        {
            var T = Third;
            float k = Mathf.Clamp01(after / Mathf.Max(0.05f, T.kingSplit));
            return (T.kingCircle + T.kingTip) * (1f - Mathf.Pow(1f - k, 1.35f));
        }

        /// <summary>The blade's tip against the floor's top (m; SwordFightPawn.AboveFloor): it bites into the floor in 왕명,
        /// deeper as it is driven in the second time. Any other time it is kept over it.</summary>
        public float BladeOverFloor
        {
            get
            {
                const float Over = 0.07f;
                if (Piece != PieceKind.King || ThirdStage == SfThird.None) return Over;
                var T = Third;
                if (ThirdStage == SfThird.Windup) return Mathf.Lerp(Over, -0.05f, Mathf.InverseLerp(T.kingWindup - 0.06f, T.kingWindup, ThirdTime));
                if (ThirdStage != SfThird.Active) return Over;
                if (ThirdTime < T.KingRaiseAt) return -0.05f;
                if (ThirdTime < T.KingPlantAt - 0.05f) return Mathf.Lerp(-0.05f, Over, (ThirdTime - T.KingRaiseAt) / 0.08f);
                return Mathf.Lerp(-0.24f, Over, Mathf.InverseLerp(T.KingSweepAt - 0.08f, T.KingSweepAt - 0.02f, ThirdTime));
            }
        }

        // ---------------------------------------------------------------- the step (host)

        void StepKingDecree()
        {
            var T = Third;
            switch (ThirdStage)
            {
                case SfThird.Windup:
                    Pawn.Face(ThirdDir);
                    if (ThirdTime < T.kingWindup) break;
                    SetThird(SfThird.Active, "꽂기");
                    KingDecreeStrike();
                    break;
                case SfThird.Active:
                    Pawn.Face(ThirdDir);
                    if (ThirdTime <= T.kingSplit + 2f * Time.fixedDeltaTime) KingDecreeSplits();
                    if (!thirdSwept) KingDecreePress();
                    if (!thirdPlanted && ThirdTime >= T.KingPlantAt)
                    {
                        thirdPlanted = true;
                        Raise(SfFxKind.KingDecreePlant, null, KingBlowAt, ThirdDir, T.kingCircle, pressed.Count);
                    }
                    if (!thirdSwept && ThirdTime >= T.KingSpinAt)
                    {
                        thirdSwept = true;
                        ThirdDetail = "회전 베기";
                        KingDecreeSpin();
                    }
                    if (ThirdTime >= T.KingTurnedAt) SetThird(SfThird.Recovery, "후딜");
                    break;
                case SfThird.Recovery:
                    if (ThirdTime >= T.kingRecovery) FinishThird();
                    break;
            }
        }

        /// <summary>The sword comes down on the floor: the circle is where he stands now (he may have been shoved a step
        /// through the windup), and the splits start from the blade.</summary>
        void KingDecreeStrike()
        {
            pressed.Clear();
            ThirdAt = Floor(Pawn.Hips.position);
            Raise(SfFxKind.KingDecreeStrike, null, KingBlowAt, ThirdDir, Third.kingCircle);
            Say($"{Pawn.DisplayName}: 왕명 — 칼을 내려침, 잔금이 반경 {Third.kingCircle:0.0} m로 번짐");
        }

        /// <summary>The splits run out: each enemy in the circle goes down as they get to it (once), not thrown.</summary>
        void KingDecreeSplits()
        {
            var T = Third;
            float front = KingSplitFront(ThirdTime);
            Vector3 blow = Flat(KingBlowAt);
            foreach (var (other, away) in ThirdReached(ThirdAt, T.kingCircle))
            {
                if (hitSet.Contains(other.Pawn)) continue;
                if ((Flat(other.Pawn.Hips.position) - blow).magnitude > front) continue;
                // It falls on its face, its head toward the king: as far round to him as it can turn in the fall.
                Vector3 toKing = away.sqrMagnitude > 0.01f ? -away.normalized : -ThirdDir;
                Vector3 facing = Flat(other.Pawn.Facing);
                Vector3 head = facing.sqrMagnitude > 1e-4f ? Vector3.RotateTowards(facing.normalized, toKing, 100f * Mathf.Deg2Rad, 0f) : toKing;
                int order = pressed.Count;
                // (2026-12-31: not a king whose shield stops it: he is not brought down, so he is not his to hold.)
                if (!other.ShieldTakes(this, SfFxKind.KingDecreeDown)) pressed.Add((other, Flat(head).normalized));
                Hit(other, toKing, 0f, "왕명 · 엎드림", SfFxKind.KingDecreeDown, order, 0f, 1f, SwordThird.Knockdown);
            }
        }

        /// <summary>While the sword is in the floor everyone it brought down lies flat and does not get up (until the turn's
        /// blow; at most <see cref="SwordFightThirdParams.kingKeep"/> s longer if he is stopped first).</summary>
        void KingDecreePress()
        {
            var T = Third;
            foreach (var (other, head) in pressed)
            {
                if (other == null || other.Pawn == null || other.Fighter == null || !other.Fighter.Alive || other.Seized) continue;
                Vector3 off = other.Pawn.Hips.position - ThirdAt;
                // Knocked out of the circle by someone else, or over the edge: no longer his to hold.
                if (off.y < -0.6f || Flat(off).magnitude > T.kingCircle + 0.7f) continue;
                other.Pawn.PressProne(head, T.kingKeep, Time.fixedDeltaTime);
            }
        }

        /// <summary>The turn: everyone within its reach thrown away from him, the nearest furthest (100 / 70 / 50%).</summary>
        void KingDecreeSpin()
        {
            var T = Third;
            Vector3 c = Floor(Pawn.Hips.position);
            Raise(SfFxKind.KingDecreeSpin, null, c, ThirdDir, T.kingSpinRadius);
            var reached = ThirdReached(c, T.kingSpinRadius);
            for (int i = 0; i < reached.Count; i++)
            {
                var (other, d) = reached[i];
                Hit(other, d.sqrMagnitude > 1e-4f ? d.normalized : ThirdDir, SwordThird.Push(T.kingSpinPush, i), "왕명 · 회전 베기", SfFxKind.KingDecreeHit, i);
            }
            Say($"{Pawn.DisplayName}: 왕명 — 회전 베기, 반경 {T.kingSpinRadius:0.0} m 안 적 {reached.Count}명 밀어냄 (엎드린 적 {pressed.Count}명)");
            pressed.Clear();
        }

        // ---------------------------------------------------------------- the sword and the body

        /// <summary>Where the blade points through 왕명.</summary>
        Vector3? KingDecreeBlade()
        {
            var T = Third;
            Vector3 f = Flat(ThirdDir).sqrMagnitude > 1e-4f ? Flat(ThirdDir).normalized : Flat(Pawn.Facing).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, f);
            Vector3 home = Fighter != null ? Fighter.HomeBlade : f;
            // Drawn back low behind his right side; over his shoulder on the way; on the floor before him (AboveFloor stops
            // it there, BladeOverFloor deep); lifted; driven in; out to his side for the turn.
            Vector3 back = (side * 0.74f - f * 0.60f + Vector3.up * 0.10f).normalized;
            Vector3 over = (Vector3.up * 0.86f + side * 0.36f - f * 0.20f).normalized;
            Vector3 struck = (f * 0.80f - side * 0.12f - Vector3.up * 0.75f).normalized;
            Vector3 high = (Vector3.up - f * 0.32f + side * 0.10f).normalized;
            Vector3 down = (f * 0.30f - side * 0.06f - Vector3.up).normalized;
            Vector3 swept = (Quaternion.AngleAxis(KingSweepFrom, Vector3.up) * f - Vector3.up * 0.1f).normalized;
            switch (ThirdStage)
            {
                case SfThird.Windup:
                {
                    float blow = T.kingWindup - T.kingBlowTime;
                    if (ThirdTime < blow)
                    {
                        // Back by a way round his right (never across his front), and a last bit further before it goes.
                        Vector3 mid = (side * 0.9f + f * 0.35f + Vector3.up * 0.05f).normalized;
                        float k = Smooth(ThirdTime / Mathf.Max(0.05f, blow * 0.72f));
                        Vector3 drawn = k < 0.5f ? Vector3.Slerp(home, mid, k * 2f) : Vector3.Slerp(mid, back, k * 2f - 1f);
                        return Quaternion.AngleAxis(9f * Sm(blow * 0.72f, blow, ThirdTime), Vector3.up) * drawn;
                    }
                    float x = In2((ThirdTime - blow) / Mathf.Max(0.02f, T.kingBlowTime));
                    Vector3 set = Quaternion.AngleAxis(9f, Vector3.up) * back;
                    return x < 0.38f ? Vector3.Slerp(set, over, x / 0.38f) : Vector3.Slerp(over, struck, (x - 0.38f) / 0.62f);
                }
                case SfThird.Active:
                {
                    if (ThirdTime < T.KingRaiseAt) return struck;
                    const float Drive = 0.07f;
                    if (ThirdTime < T.KingPlantAt - Drive)
                    {
                        // Torn out (it sticks a moment), swung up before him and over his head, and a last lift.
                        float up = Sm(T.KingRaiseAt + 0.03f, T.KingRaiseAt + 0.24f, ThirdTime);
                        Vector3 front = (f * 0.75f + Vector3.up * 0.62f).normalized;
                        Vector3 risen = up < 0.45f ? Vector3.Slerp(struck, front, up / 0.45f) : Vector3.Slerp(front, high, (up - 0.45f) / 0.55f);
                        return Vector3.Slerp(risen, (Vector3.up - f * 0.5f).normalized, Sm(T.KingPlantAt - 0.16f, T.KingPlantAt - Drive, ThirdTime));
                    }
                    if (ThirdTime < T.KingPlantAt)
                    {
                        float x = In2((ThirdTime - (T.KingPlantAt - Drive)) / Drive);
                        Vector3 front = (f * 0.8f + Vector3.up * 0.35f).normalized;
                        return x < 0.5f ? Vector3.Slerp((Vector3.up - f * 0.5f).normalized, front, x * 2f) : Vector3.Slerp(front, down, x * 2f - 1f);
                    }
                    if (ThirdTime < T.KingSweepAt) return Vector3.Slerp(down, swept, Sm(T.KingSweepAt - 0.08f, T.KingSweepAt, ThirdTime));
                    // Held out as he turns: the turn is the body's (KingDecreeKey), the blade goes round with it.
                    return Quaternion.AngleAxis(360f * Smooth(ThirdSpin), Vector3.up) * swept;
                }
                case SfThird.Recovery:
                    return Vector3.Slerp(swept, home, Smooth(ThirdTime / Mathf.Max(0.05f, T.kingRecovery)));
            }
            return null;
        }

        /// <summary>The body through 왕명 (SwordFightSkills.Motion.cs, BuildKey).</summary>
        bool KingDecreeKey(ref BodyKey k)
        {
            var T = Third;
            // Coiled round his sword side, the free hand out ahead of him; thrown down over the sword, both hands on it;
            // leaning his weight on it; up tall with it over his head; down over it again; the free arm back as he turns.
            var coiled = Upper(30f, -3f, new Vector3(6f, 24f, 0f), new Vector3(4f, -26f, 0f));
            coiled.armL = new Vector3(-0.35f, 0.05f, 0.95f).normalized; coiled.armW = 1f;
            coiled.legs = true; coiled.thighL = -20f; coiled.thighR = 18f; coiled.splay = 6f;
            var struck = Upper(-10f, 16f, new Vector3(27f, -18f, 0f), new Vector3(10f, 10f, 0f));
            struck.armL = new Vector3(0.28f, -0.45f, 0.85f).normalized; struck.armW = 1f;
            struck.legs = true; struck.thighL = -22f; struck.thighR = 22f; struck.splay = 5f;
            var raised = Upper(0f, -7f, new Vector3(-13f, 0f, 0f), new Vector3(-8f, 0f, 0f));
            raised.armL = new Vector3(0.25f, 0.9f, 0.35f).normalized; raised.armW = 1f;
            var driven = Upper(0f, 14f, new Vector3(25f, 0f, 0f), new Vector3(14f, 0f, 0f));
            driven.armL = new Vector3(0.2f, -0.75f, 0.6f).normalized; driven.armW = 1f;
            var turning = Upper(0f, 6f, new Vector3(8f, -14f, 0f), new Vector3(4f, 10f, 0f));
            turning.armL = new Vector3(-0.6f, -0.3f, -0.5f).normalized; turning.armW = 1f;
            switch (ThirdStage)
            {
                case SfThird.Windup:
                {
                    float blow = T.kingWindup - T.kingBlowTime;
                    k = Mix(coiled, struck, In2((ThirdTime - blow) / Mathf.Max(0.02f, T.kingBlowTime)));
                    k.w = k.armW = Out2(ThirdTime / 0.22f);
                    return true;
                }
                case SfThird.Active:
                {
                    const float Drive = 0.07f;
                    if (ThirdTime < T.KingRaiseAt)
                    {
                        k = struck;
                        // The weight goes onto the sword as the splits reach the rim.
                        float lean = Sm(T.kingSplit - 0.12f, T.kingSplit + 0.06f, ThirdTime);
                        k.lean += 3f * lean;
                        k.head.x += 5f * lean;
                        return true;
                    }
                    if (ThirdTime < T.KingPlantAt - Drive) k = Mix(struck, raised, Sm(T.KingRaiseAt, T.KingRaiseAt + 0.22f, ThirdTime));
                    else if (ThirdTime < T.KingSweepAt) k = Mix(raised, driven, In2((ThirdTime - (T.KingPlantAt - Drive)) / Drive));
                    else
                    {
                        k = Mix(driven, turning, Out2((ThirdTime - T.KingSweepAt) / 0.08f));
                        // Once round and back where he faced: 360 is 0 again as the recovery takes over.
                        k.turn = 360f * Smooth(ThirdSpin);
                    }
                    return true;
                }
                case SfThird.Recovery:
                    k = turning;
                    k.w = k.armW = 1f - Smooth(ThirdTime / Mathf.Max(0.05f, T.kingRecovery));
                    return true;
            }
            return false;
        }
    }
}
