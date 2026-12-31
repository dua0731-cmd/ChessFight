using System;
using System.Collections.Generic;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1253, as dy asked for it on 2026-12-31: the knight's vault (hands on his head, legs apart, off it and up) and the steps of
    /// its 나이트댄스 as every PC draws them. What tells is the body itself: each motion is a shape held long enough to be read (a
    /// ball, an arrow, a star), thrown round once by its own weight, and one runs on into the next without a jump - the turns lie
    /// over one another, each ending where it began, and an older one hurries to its end when a new one starts. From horses and
    /// gymnasts: the capriole (up, and both hind legs kicked out behind), the somersault, the wheel without hands, the pirouette.
    /// Drawn only (WantKick, WantPose, WantStretch); no finished effects yet: a streak, a puff, the first pair's sounds.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>How a body is drawn at one moment: its limbs, how it lies in the world (over its upright self), how long it is
        /// drawn out along itself (1 as it is, less a ball).</summary>
        struct KdKey
        {
            public KickPose pose;
            public Quaternion tilt;
            public float tall;

            public static KdKey Lerp(in KdKey a, in KdKey b, float t) => new KdKey
            {
                pose = KickPose.Lerp(a.pose, b.pose, t), tilt = Quaternion.SlerpUnclamped(a.tilt, b.tilt, t), tall = Mathf.LerpUnclamped(a.tall, b.tall, t),
            };
        }

        static KdKey KdAs(in KickPose pose, float tall = 1f) => new KdKey { pose = pose, tilt = Quaternion.identity, tall = tall };
        static KdKey KdAs(in KickPose pose, float tall, Quaternion tilt) => new KdKey { pose = pose, tilt = tilt, tall = tall };

        sealed class KdMotion
        {
            public sealed class Turn { public Vector3 axis; public float from, degrees, born, seconds; }
            public readonly List<Turn> turns = new List<Turn>();
            public KdKey drawn = KdAs(default), was = KdAs(default);
            public Func<float, KdKey> key;
            public float born, until, blend = 0.07f;
            public int deed = -1;
            public bool running;
        }

        readonly Dictionary<RagdollPawn, KdMotion> kdMotions = new Dictionary<RagdollPawn, KdMotion>();

        /// <summary>One of these motions has it now.</summary>
        bool KdMoving(RagdollPawn by) => by != null && kdMotions.TryGetValue(by, out var m) && m.running && Clock < m.until && KrOf(by).deed == m.deed;

        // The shapes, in the body's own upright frame (KickKey: pitch, chest, head, arms, legs, swing).
        // A ball: knees and front legs drawn in, chin down. Let out of it, reaching. An arrow: front legs ahead, hind legs behind, the
        // head up along the way. The capriole's kick. A star. An arched back.
        static readonly KickPose KdBall = KickKey(0f, 26f, 32f, 50f, -0.05f, -56f).Apart(5f).Out(0.02f, 8f), KdReach = KickKey(0f, -8f, -4f, 116f, 0.14f, 10f).Apart(16f).Out(0.16f, 24f),
            KdArrow = KickKey(0f, -10f, -46f, 168f, 0.28f, 12f).Apart(5f).Out(0.3f, 4f), KdKickOut = KickKey(0f, -20f, -52f, 120f, 0.36f, 34f).Apart(9f).Out(0.12f, 12f),
            KdCoil = KickKey(0f, 16f, 6f, 80f, -0.05f, -46f).Apart(4f).Out(0.04f, 10f), KdStar = KickKey(0f, -4f, -6f, 150f, 0.25f, 0f).Apart(60f).Out(0.26f, 40f),
            KdArch = KickKey(0f, -24f, -36f, 170f, 0.24f, 24f).Apart(9f).Out(0.28f, 10f), KdTall = KickKey(0f, -8f, -12f, 172f, 0.24f, 0f).Apart(3f, 26f).Out(0.24f, 6f),
            KdBloom = KickKey(0f, -10f, -10f, 96f, 0.2f, 0f).Apart(26f, 34f).Out(0.2f, 66f), KdDrop = KickKey(0f, 2f, 10f, 60f, 0.12f, 4f).Apart(15f).Out(0.12f, 50f);

        /// <summary>A new shape for <paramref name="by"/> from now, out of whatever it is in; what is still turning hurries home.</summary>
        void KdMove(RagdollPawn by, float seconds, Func<float, KdKey> key, float blend = 0.07f)
        {
            var show = KrOf(by);
            if (!kdMotions.TryGetValue(by, out var m)) kdMotions[by] = m = new KdMotion();
            bool ours = m.running && show.deed == m.deed;
            if (!ours)
            {
                m.turns.Clear();
                m.drawn = KdAs(default);
            }
            foreach (var t in m.turns)
            {
                t.from = KdAngle(t);
                t.born = Clock;
                t.seconds = Mathf.Min(0.11f, 0.02f + Mathf.Abs(t.degrees - t.from) / 2600f);
            }
            m.was = m.drawn;
            m.key = key;
            m.born = Clock;
            m.until = Clock + seconds;
            m.blend = blend;
            m.deed = ++show.deed;   // (a pose of the older kind ends; the next of those ends this)
            show.busyUntil = m.until + 0.06f;
            if (m.running) return;
            m.running = true;
            var f = kit.Run(600f, (fx, d) =>
            {
                if (by == null || KrOf(by).deed != m.deed) return false;
                float t = Clock - m.born, over = Clock - m.until;
                if (over > 0.1f) return false;
                var now = KdKey.Lerp(m.was, m.key(Mathf.Min(t, m.until - m.born)), Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.001f, m.blend)));
                if (over > 0f) now = KdKey.Lerp(now, KdAs(default), over / 0.1f);
                m.drawn = now;
                Quaternion turned = Quaternion.identity;
                for (int i = 0; i < m.turns.Count; i++)
                {
                    var turn = m.turns[i];
                    if (Clock >= turn.born + turn.seconds) { m.turns.RemoveAt(i--); continue; }
                    turned = Quaternion.AngleAxis(KdAngle(turn), turn.axis) * turned;
                }
                float thin = 1f / Mathf.Sqrt(Mathf.Max(0.3f, now.tall));
                WantKick(by, now.pose);
                WantPose(by, turned * now.tilt, true);
                WantStretch(by, new Vector3(thin, now.tall, thin));
                WantGiantFeet(by, by.Hips.position);   // (drawn out about its middle, not about the floor far under it)
                return true;
            });
            f.end = () => m.running = false;
        }

        /// <summary>Once round (or more) on top of the shape, thrown: quick at first, let out at the end.</summary>
        void KdTurn(RagdollPawn by, Vector3 axis, float degrees, float seconds)
        {
            if (kdMotions.TryGetValue(by, out var m)) m.turns.Add(new KdMotion.Turn { axis = axis, degrees = degrees, born = Clock, seconds = Mathf.Max(0.05f, seconds) });
        }

        float KdAngle(KdMotion.Turn t)
        {
            float u = Mathf.Clamp01((Clock - t.born) / t.seconds);
            return Mathf.Lerp(t.from, t.degrees, t.from != 0f ? u : 1f - Mathf.Pow(1f - u, 1.55f));
        }

        static float KdEase(float t, float from, float to) => Mathf.SmoothStep(0f, 1f, (t - from) / Mathf.Max(0.001f, to - from));

        /// <summary>The moments of the vault and of the dance (KnightRushFx hands them on).</summary>
        void KnightDanceFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            Vector3 way = FlatDirOr(e.dir), side = Vector3.Cross(Vector3.up, way);
            int n = Mathf.RoundToInt(e.normal.y);
            float high = 1f + Mathf.Min(0.6f, 0.045f * Mathf.Max(0, n - 1));   // (each of a flurry a little higher)
            switch (e.count)
            {
                case RagdollPawn.KvRun:
                {
                    // Two strides at him, then a leap along the floor with both front legs stretched out for his head.
                    float run = Mathf.Max(0.1f, e.size);
                    SkSay("KnJump", 0.8f * lvl, 1.1f);
                    RealPuff(RealGround(e.at + Vector3.up * 0.3f) + Vector3.up * 0.06f, ToneDust, 3, 0.5f, 0.24f, 0.4f, 0.3f, -way * 1.6f);
                    KdMove(by, run + 0.05f, t =>
                    {
                        float u = Mathf.Clamp01(t / run), leap = KdEase(u, 0.4f, 0.8f), s = Mathf.Sin(t * 42f);
                        var gallop = KickKey(0f, 4f, -10f, 40f, 0.1f, 0f).Apart(3f, 40f * s).Out(0.1f, 12f, -40f * s);
                        var reach = KickKey(0f, -10f, -34f, 128f, 0.3f, 16f).Apart(14f).Out(0.28f, 4f);
                        return KdAs(KickPose.Lerp(gallop, reach, leap), 1f + 0.12f * leap, Quaternion.AngleAxis(Mathf.Lerp(16f, 62f, leap), side));
                    });
                    KrStreak(by, run + 0.05f, 0.34f, 0.2f, 0.7f);
                    break;
                }
                case RagdollPawn.KvPlant:
                {
                    // Both hands on his head: it goes down into its shoulders over him, legs thrown wide past him; he goes down like a spring.
                    SkSay("KnLand", lvl, 0.9f);
                    SkSay("KnFlatPress", 0.8f * lvl, 1.2f);
                    float hold = Mathf.Max(0.05f, e.size);
                    KdMove(by, hold + 0.12f, t =>
                    {
                        float u = Mathf.Clamp01(t / hold);
                        return KdAs(KickKey(0f, 6f, -30f, Mathf.Lerp(74f, 48f, u), 0.24f, -8f).Apart(Mathf.Lerp(50f, 82f, u)).Out(0.22f, -6f), 0.84f, Quaternion.AngleAxis(Mathf.Lerp(60f, 44f, u), side));
                    }, 0.035f);
                    KvPressed(e.target, way, hold);
                    RealBurst(e.at, Vector3.up, 8, 0.8f, 0.035f, ToneDust.light, 80f);
                    JyShake(e.at, 0.08f);
                    HitStop(0.03f);
                    break;
                }
                case RagdollPawn.KdStep:
                {
                    int look = Mathf.RoundToInt(e.normal.x);
                    bool floor = e.normal.z > 0.5f;
                    SkSay(look == RagdollPawn.KdWall ? "KnKickHit" : "KnJump", (floor ? 0.85f : 0.65f) * lvl, high * (look == RagdollPawn.KdWall ? 1.2f : 1.12f));
                    if (floor || look == RagdollPawn.KdWall)
                    {
                        Vector3 ground = look == RagdollPawn.KdWall ? by.Hips.position + way * 0.3f : RealGround(e.at + Vector3.up * 0.3f) + Vector3.up * 0.06f;
                        RealPuff(ground, ToneDust, 3, 0.55f, 0.24f, 0.38f, 0.3f, -way * 1.8f);
                    }
                    else RealBurst(e.at, -way + Vector3.down * 0.4f, 5, 0.5f, 0.03f, ToneDust.light, 60f);   // (off the bare air)
                    KdStepLook(by, look, way, side, Mathf.Max(0.3f, e.size));
                    KrStreak(by, 0.26f, 0.34f, 0.24f, 0.85f);
                    break;
                }
                case RagdollPawn.KdOnto:
                {
                    // Once over in a ball, let out at the last with both hind legs driven down at his head.
                    float there = Mathf.Max(0.12f, e.size);
                    SkSay("KnJump", 0.8f * lvl, high * 1.1f);
                    SkSay("KnDive", 0.7f * lvl, high, Mathf.Max(0f, there - 0.2f));
                    KdMove(by, there + 0.1f, t =>
                    {
                        float stamp = KdEase(t / there, 0.55f, 0.85f);
                        return KdKey.Lerp(KdAs(KdBall, 0.9f), KdAs(KrStampDown, 1.24f), stamp);
                    });
                    KdTurn(by, side, 360f, there * 0.86f);
                    KrStreak(by, there + 0.05f, 0.36f, 0.24f, 0.9f);
                    break;
                }
                case RagdollPawn.KdOff:
                {
                    // Thrown up off him: drawn long, over twice in a ball - or once over and once round -, a star at the top.
                    float air = Mathf.Max(0.4f, e.size), open = air * 0.62f;
                    bool flat = e.target != null && e.target.CurrentCc == Cc4.Flat;
                    SkSay("KnUnflat", 0.7f * lvl, high * (flat ? 1.15f : 1f));
                    SkSay("KnJump", 0.8f * lvl, high * 1.2f);
                    if (e.target != null) RealBurst(e.at, Vector3.up, 7, 0.9f, 0.035f, ToneDust.light, 70f);
                    KdMove(by, air + 0.1f, t =>
                        t < 0.12f ? KdAs(KdTall, 1.28f)
                        : t < open ? KdKey.Lerp(KdAs(KdTall, 1.28f), KdAs(KdBall, 0.9f), KdEase(t, 0.12f, 0.2f))
                        : KdKey.Lerp(KdKey.Lerp(KdAs(KdBall, 0.9f), KdAs(KdStar, 1.06f), KdEase(t, open, open + 0.09f)), KdAs(KdDrop), KdEase(t, open + 0.2f, air)), 0.04f);
                    if (Mathf.RoundToInt(e.normal.x) == RagdollPawn.KdRoll) KdTurn(by, side, 720f, open + 0.05f);
                    else
                    {
                        KdTurn(by, side, 360f, open + 0.05f);
                        KdTurn(by, Vector3.up, 360f, open + 0.05f);
                    }
                    KrStreak(by, open, 0.36f, 0.28f, 0.8f);
                    break;
                }
                case RagdollPawn.KdStamp:
                {
                    // Straight down: gathered an instant, then both hind legs like a hammer.
                    float there = Mathf.Max(0.05f, e.size);
                    SkSay("KnDive", 0.55f * lvl, 1.25f * high);
                    KdMove(by, there + 0.08f, t => KdKey.Lerp(KdAs(KdBall, 0.86f), KdAs(KrStampDown.Out(0.26f, 26f), 1.26f), KdEase(t, 0f, Mathf.Min(0.07f, there))), 0.03f);
                    KrStreak(by, there + 0.05f, 0.4f, 0.2f, 0.9f);
                    break;
                }
                case RagdollPawn.KdFloor:
                {
                    if (e.normal.x > 0.5f)
                    {
                        // The stamp: down into its knees, all four wide.
                        SkSay("KnStomp", 0.62f * lvl, 1.25f);
                        Vector3 under = RealGround(e.at + Vector3.up * 0.3f);
                        RealThud(under, 0.8f, 3, 0.24f, 6);
                        JyShake(under, 0.07f);
                        KdMove(by, 0.2f, t => KdKey.Lerp(KdAs(KickKey(0f, 4f, -16f, 70f, 0.02f, 0f).Apart(64f).Out(0.24f, 62f), 0.66f), KdAs(KickKey(0f, -4f, -8f, 90f, 0.06f, 0f).Apart(22f).Out(0.16f, 40f), 1.05f), KdEase(t, 0.05f, 0.18f)), 0.02f);
                        break;
                    }
                    SkSay("KnLand", 0.6f * lvl, 1.2f);
                    Vector3 c = RealGround(e.at + Vector3.up * 0.3f);
                    RealPuff(c + Vector3.up * 0.06f, ToneDust, 3, 0.5f, 0.24f, 0.4f, 0.25f, way * 0.6f);
                    Hoofprints(c, way, 0.1f, 0.8f);
                    KdMove(by, 0.14f, t => KdAs(KickKey(6f, 8f, 4f, 30f, 0f, 0f).Apart(10f).Out(0.05f, 40f), 1f - 0.2f * Mathf.Sin(Mathf.Clamp01(t / 0.14f) * Mathf.PI)), 0.05f);
                    break;
                }
            }
        }

        /// <summary>One step of the dance.</summary>
        void KdStepLook(RagdollPawn by, int look, Vector3 way, Vector3 side, float air)
        {
            float full = Mathf.Max(0.42f, air);
            switch (look)
            {
                case RagdollPawn.KdLong:
                {
                    // The capriole: gathered, thrown flat along the way, and there both hind legs kicked out behind.
                    KdMove(by, full, t =>
                    {
                        if (t < 0.05f) return KdAs(KdCoil, 0.88f, Quaternion.AngleAxis(34f, side));
                        var key = KdKey.Lerp(KdAs(KdCoil, 0.92f, Quaternion.AngleAxis(60f, side)), KdAs(KdKickOut, 1.2f, Quaternion.AngleAxis(80f, side)), KdEase(t, 0.05f, 0.12f));
                        return KdKey.Lerp(key, KdAs(KdDrop), KdEase(t, 0.27f, 0.4f));
                    }, 0.045f);
                    break;
                }
                case RagdollPawn.KdScrew:
                {
                    // An arrow through the air, once round its own length.
                    KdMove(by, full, t => KdKey.Lerp(KdAs(KdArrow, 1.16f, Quaternion.AngleAxis(84f, side)), KdAs(KdDrop), KdEase(t, 0.29f, 0.42f)), 0.06f);
                    KdTurn(by, way, 360f, 0.34f);
                    break;
                }
                case RagdollPawn.KdWheel:
                {
                    KdMove(by, full, t => KdKey.Lerp(KdAs(KdStar, 1.05f), KdAs(KdDrop), KdEase(t, 0.32f, 0.43f)), 0.06f);
                    KdTurn(by, side, 360f, 0.4f);
                    break;
                }
                case RagdollPawn.KdBack:
                {
                    // Head first, back arched, a ball only over the top.
                    KdMove(by, full, t => KdKey.Lerp(KdKey.Lerp(KdAs(KdArch, 1.14f), KdAs(KdBall, 0.92f), KdEase(t, 0.13f, 0.2f)), KdAs(KdDrop), KdEase(t, 0.3f, 0.42f)), 0.05f);
                    KdTurn(by, side, 360f, 0.4f);
                    break;
                }
                case RagdollPawn.KdSpin:
                {
                    // Straight up, drawn long, twice round; its legs come open at the top.
                    KdMove(by, full, t => KdKey.Lerp(KdKey.Lerp(KdAs(KdTall, 1.24f), KdAs(KdBloom), KdEase(t, 0.24f, 0.36f)), KdAs(KdDrop), KdEase(t, full - 0.18f, full)), 0.05f);
                    KdTurn(by, Vector3.up, 720f, Mathf.Min(0.6f, full));
                    break;
                }
                case RagdollPawn.KdWall:
                {
                    // Up the wall as if it were the floor.
                    KdMove(by, full, t =>
                    {
                        float s = Mathf.Sin(t * 38f);
                        return KdKey.Lerp(KdAs(KickKey(0f, 0f, -14f, 50f, 0.14f, 0f).Apart(4f, 42f * s).Out(0.12f, 6f, -40f * s), 1.06f, Quaternion.AngleAxis(-74f, side)), KdAs(KdDrop), KdEase(t, 0.3f, 0.44f));
                    }, 0.06f);
                    break;
                }
                default:
                {
                    KdMove(by, full, t => KdKey.Lerp(KdKey.Lerp(KdAs(KdBall, 0.88f), KdAs(KdReach, 1.1f), KdEase(t, 0.24f, 0.32f)), KdAs(KdDrop), KdEase(t, 0.36f, 0.46f)), 0.05f);
                    KdTurn(by, side, 360f, 0.35f);
                    break;
                }
            }
        }

        /// <summary>Off his head with a push, legs apart over his shoulders, up drawn long with the front legs thrown to the sky; up
        /// there it treads the air, looking down.</summary>
        void KvRiseLook(RagdollPawn by, Vector3 way, float rise, float air)
        {
            Vector3 side = Vector3.Cross(Vector3.up, way);
            var push = KickKey(0f, -4f, -22f, 6f, 0.26f, -26f).Apart(84f).Out(0.24f, 14f);
            var sky = KickKey(0f, -18f, -26f, 162f, 0.28f, 4f).Apart(62f).Out(0.26f, 32f);
            KdMove(by, air + 0.1f, t =>
            {
                if (t < rise * 0.9f)
                    return KdKey.Lerp(KdAs(push, 1.2f, Quaternion.AngleAxis(Mathf.Lerp(40f, 4f, KdEase(t, 0f, 0.13f)), side)), KdAs(sky, 1.16f), KdEase(t, 0.1f, 0.2f));
                float tread = (t - rise) * 17f, down = KdEase(t, air - 0.3f, air);
                var top = KickKey(8f, 12f, 28f, 62f, 0.13f, 6f).Apart(18f, 44f * Mathf.Sin(tread)).Out(0.12f, 30f, 46f * Mathf.Sin(tread + 0.9f));
                return KdKey.Lerp(KdKey.Lerp(KdAs(sky, 1.16f), KdAs(top), KdEase(t, rise * 0.9f, rise * 0.9f + 0.2f)), KdAs(KrReachDown), down);
            }, 0.04f);
        }

        /// <summary>He who is vaulted over: pressed down into himself, front legs flung out, up again too far, and a wobble.</summary>
        void KvPressed(RagdollPawn who, Vector3 way, float hold)
        {
            if (who == null) return;
            const float life = 0.62f;
            KrPose(who, life, t =>
            {
                float press = t < hold ? RagdollPawn.KvDip(t / hold) : Mathf.Exp(-(t - hold) * 7f) * Mathf.Cos((t - hold) * 22f), k = Mathf.Clamp01(Mathf.Abs(press)), low = KnightRushFeel.VaultPress * press;
                WantStretch(who, new Vector3(1f + 0.6f * low, 1f - low, 1f + 0.6f * low));
                WantKick(who, KickKey(5f * press, 8f * press, 22f * press, 24f * k, 0f, 0f).Apart(12f * k));
            });
        }
    }
}
