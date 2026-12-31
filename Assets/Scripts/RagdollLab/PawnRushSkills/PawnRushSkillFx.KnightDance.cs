using System;
using System.Collections.Generic;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1253: the knight's vault (hands on his head, legs apart, off it) and its 나이트댄스 as every PC draws them, on dy's words of
    /// 2026-12-31 13:46 ("적들한테 붙잡힐듯 말듯 피하면서 농락하는 … 공중을 날라다니는 컨셉은 아니야", "이펙트도 지나치게 과하고"): the hop
    /// off a head with a click of its heels, both hind legs against a wall and off it. What tells is the body itself: each motion
    /// is a shape held long enough to be read, and one runs on into the next without a jump. How it brakes, starts and turns on
    /// the floor is drawn with its gallop (KrRageLook). Drawn only (WantKick, WantPose, WantStretch); hardly any effects: a little
    /// dust, a faint short wisp.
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
            public KdKey drawn = KdAs(default), was = KdAs(default);
            public Func<float, KdKey> key;
            public float born, until, blend = 0.07f, foot;   // (foot: 1 drawn in and out about its hooves, on something; 0 about its middle)
            public int deed = -1;
            public bool running, stands;
        }

        readonly Dictionary<RagdollPawn, KdMotion> kdMotions = new Dictionary<RagdollPawn, KdMotion>();

        // The shapes, in the body's own upright frame (KickKey: pitch, chest, head, arms, legs, swing).
        // Knees and front legs drawn up. Its hooves reaching down for a head, the front legs out for balance. On it, down in its knees.
        // Thrown up, drawn long. The heels together off to one side. Both hind legs straight out behind. Coming down.
        static readonly KickPose KdCoil = KickKey(0f, 16f, 6f, 80f, -0.05f, -46f).Apart(4f).Out(0.04f, 10f), KdTreadDown = KickKey(0f, -2f, 14f, 104f, 0.2f, -8f).Apart(9f).Out(0.18f, 58f),
            KdSquat = KickKey(0f, 8f, 4f, 72f, -0.06f, -18f).Apart(30f).Out(0.18f, 66f), KdTall = KickKey(0f, -8f, -14f, 128f, 0.24f, 0f).Apart(3f, 26f).Out(0.24f, 62f),
            KdKickOut = KickKey(0f, -16f, -40f, 128f, 0.36f, 12f).Apart(8f).Out(0.16f, 12f), KdDrop = KickKey(0f, 2f, 10f, 60f, 0.12f, 4f).Apart(15f).Out(0.12f, 50f);

        /// <summary>The heels clicked in the air: the hind legs apart, together, apart, together.</summary>
        static KickPose KdHeels(float t) => KickKey(0f, -6f, -10f, 118f, 0.28f, 8f).Apart(30f * Mathf.Abs(Mathf.Cos(t * 21f))).Out(0.26f, 70f);

        /// <summary>A new shape for <paramref name="by"/> from now, out of whatever it is in (<paramref name="stands"/>: with its hooves on
        /// something, which they do not leave as it goes down in its knees).</summary>
        void KdMove(RagdollPawn by, float seconds, Func<float, KdKey> key, float blend = 0.07f, bool stands = false)
        {
            var show = KrOf(by);
            if (!kdMotions.TryGetValue(by, out var m)) kdMotions[by] = m = new KdMotion();
            bool ours = m.running && show.deed == m.deed;
            if (!ours)
            {
                m.drawn = KdAs(default);
                m.foot = 0f;
            }
            m.stands = stands;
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
                m.foot = Mathf.MoveTowards(m.foot, m.stands ? 1f : 0f, d / Mathf.Max(0.02f, m.blend));
                float thin = 1f / Mathf.Sqrt(Mathf.Max(0.3f, now.tall));
                WantKick(by, now.pose);
                WantPose(by, now.tilt, true);
                WantStretch(by, new Vector3(thin, now.tall, thin));
                WantGiantFeet(by, Vector3.Lerp(by.Hips.position, by.FeetPoint, m.foot));   // (in the air about its middle, not about the floor far under it)
                return true;
            });
            f.end = () => m.running = false;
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
                case RagdollPawn.KdVault:
                {
                    // Two quick strides at him, then a leap along the floor with both front legs stretched out for his head.
                    float run = Mathf.Max(0.1f, e.size);
                    SkSay("KnJump", 0.7f * lvl, 1.1f * high);
                    if (e.normal.y < 1.5f || by.Grounded) RealPuff(RealGround(e.at + Vector3.up * 0.3f) + Vector3.up * 0.06f, ToneDust, 2, 0.45f, 0.22f, 0.36f, 0.25f, -way * 1.4f);
                    KdMove(by, run + 0.05f, t =>
                    {
                        float u = Mathf.Clamp01(t / run), leap = KdEase(u, 0.25f, 0.75f), s = Mathf.Sin(t * 42f);
                        var gallop = KickKey(0f, 4f, -10f, 40f, 0.1f, 0f).Apart(3f, 40f * s).Out(0.1f, 12f, -40f * s);
                        var reach = KickKey(0f, -10f, -34f, 128f, 0.3f, 16f).Apart(14f).Out(0.28f, 4f);
                        return KdAs(KickPose.Lerp(gallop, reach, leap), 1f + 0.1f * leap, Quaternion.AngleAxis(Mathf.Lerp(12f, 54f, leap), side));
                    });
                    break;
                }
                case RagdollPawn.KvPlant:
                {
                    // Both hands on his head: it goes down into its shoulders over him, legs thrown wide past him; he goes down like a spring.
                    SkSay("KnLand", 0.9f * lvl, 0.95f * high);
                    SkSay("KnFlatPress", 0.6f * lvl, 1.2f * high);
                    float hold = Mathf.Max(0.05f, e.size);
                    KdMove(by, hold + 0.12f, t =>
                    {
                        float u = Mathf.Clamp01(t / hold);
                        return KdAs(KickKey(0f, 6f, -30f, Mathf.Lerp(74f, 48f, u), 0.24f, -8f).Apart(Mathf.Lerp(50f, 82f, u)).Out(0.22f, -6f), 0.84f, Quaternion.AngleAxis(Mathf.Lerp(54f, 38f, u), side));
                    }, 0.03f);
                    KvPressed(e.target, way, hold);
                    RealBurst(e.at, Vector3.up, 4, 0.6f, 0.03f, ToneDust.light, 80f);
                    HitStop(0.02f);
                    break;
                }
                case RagdollPawn.KdOnto:
                {
                    // Gathered over him, then both hooves down for the top of his head.
                    float there = Mathf.Max(0.08f, e.size);
                    SkSay("KnJump", 0.5f * lvl, high * 1.2f);
                    KdMove(by, there + 0.06f, t => KdKey.Lerp(KdAs(KdCoil, 0.92f, Quaternion.AngleAxis(-8f, side)), KdAs(KdTreadDown, 1.1f, Quaternion.AngleAxis(-4f, side)), KdEase(t / there, 0.3f, 0.85f)), 0.06f);
                    break;
                }
                case RagdollPawn.KdTrod:
                {
                    // On his head, down in its knees for an instant, and he goes down into himself.
                    float hold = Mathf.Max(0.05f, e.size);
                    SkSay("KnLand", 0.8f * lvl, high * 1.15f);
                    SkSay("KnFlatPress", 0.8f * lvl, high * 1.25f);
                    KdMove(by, hold + 0.1f, t => KdAs(KdSquat, Mathf.Lerp(0.84f, 0.68f, KdEase(t, 0f, hold * 0.7f))), 0.025f, true);
                    KvPressed(e.target, way, hold, hold + 0.02f);   // (then he is flat)
                    HitStop(0.025f);
                    break;
                }
                case RagdollPawn.KdOff:
                {
                    // Off him: drawn long, then - up there, in no hurry at all - a click of its heels to one side, the next time to the
                    // other; off its hands the legs come together from apart. Down again with the hooves reaching for the next.
                    float air = Mathf.Max(0.35f, e.size), lean = n % 2 == 0 ? -24f : 24f;
                    bool hooves = e.normal.x > 0.5f;
                    SkSay("KnUnflat", 0.55f * lvl, high * 1.15f);
                    SkSay("KnJump", 0.6f * lvl, high * 1.25f);
                    SkSay("KnScrape", 0.7f * lvl, 1.9f, 0.2f);
                    SkSay("KnScrape", 0.7f * lvl, 2.05f, 0.35f);
                    var push = KickKey(0f, -4f, -22f, 6f, 0.26f, -20f).Apart(80f).Out(0.24f, 14f);
                    Quaternion click = Quaternion.AngleAxis(lean, way);
                    KdMove(by, air + 0.06f, t =>
                    {
                        var up = hooves ? KdAs(KdTall, 1.2f) : KdKey.Lerp(KdAs(push, 1.12f, Quaternion.AngleAxis(26f, side)), KdAs(KdTall, 1.12f), KdEase(t, 0.04f, 0.13f));
                        var top = KdAs(KdHeels(t - 0.12f), 1.04f, click);
                        return KdKey.Lerp(KdKey.Lerp(up, top, KdEase(t, 0.08f, 0.18f)), KdAs(KdDrop), KdEase(t, 0.4f, Mathf.Max(0.5f, air - 0.05f)));
                    }, 0.035f);
                    KrStreak(by, 0.24f, 0.2f, 0.16f, 0.5f);
                    break;
                }
                case RagdollPawn.KdWallOn:
                {
                    // Its tail to the wall, the body thrown forward, both hind legs drawn in against it.
                    float hold = Mathf.Max(0.05f, e.size);
                    SkSay("KnLand", 0.8f * lvl, 1.2f);
                    KdMove(by, hold + 0.1f, t => KdAs(KickKey(0f, 10f, -26f, 84f, -0.05f, 4f).Apart(10f).Out(0.1f, 16f), Mathf.Lerp(0.88f, 0.72f, KdEase(t, 0f, hold)), Quaternion.AngleAxis(66f, side)), 0.04f);
                    RealPuff(e.at, ToneDust, 2, 0.4f, 0.2f, 0.34f, 0.2f, way * 0.6f);
                    break;
                }
                case RagdollPawn.KdWallOff:
                {
                    // Out it goes like off a spring, both hind legs straight behind it; upright again over the middle.
                    Vector3 off = FlatDirOr(e.normal);
                    float air = Mathf.Max(0.4f, e.size);
                    SkSay("KnKickHit", 0.75f * lvl, 1.2f);
                    SkSay("KnJump", 0.7f * lvl, 1.1f);
                    RealPuff(e.at, ToneDust, 3, 0.5f, 0.24f, 0.4f, 0.25f, off * 1.2f);
                    RealChips(e.at, off + Vector3.up * 0.4f, FloorColor(by.FeetPoint), 5, 2.6f);
                    KdMove(by, air + 0.05f, t =>
                    {
                        var shot = KdAs(KdKickOut, 1.24f - 0.1f * KdEase(t, 0.1f, 0.3f), Quaternion.AngleAxis(Mathf.Lerp(68f, 46f, KdEase(t, 0.05f, 0.25f)), side));
                        return KdKey.Lerp(shot, KdAs(KdDrop), KdEase(t, 0.24f, 0.46f));
                    }, 0.025f);
                    KrStreak(by, 0.28f, 0.22f, 0.18f, 0.55f);
                    break;
                }
                case RagdollPawn.KdMiss:
                    // Nobody there: its front legs paw the empty air.
                    SkSay("KnScrape", 0.45f * lvl, 1.5f);
                    KdMove(by, 0.2f, t =>
                    {
                        float k = Mathf.Sin(Mathf.Clamp01(t / 0.2f) * Mathf.PI);
                        return KdAs(KickKey(0f, 6f * k, 10f * k, 100f * k, 0.03f * k, 0f).Out(0.16f * k, 10f * k, 60f * Mathf.Sin(t * 40f) * k), 1f - 0.06f * k, Quaternion.AngleAxis(9f * k, side));
                    }, 0.03f);
                    break;
                case RagdollPawn.KdDodged:
                    // He has only just missed it: a whinny through the nose.
                    SkSay("KnSnort", 0.9f * lvl, 1.35f);
                    RealSnort(by);
                    break;
            }
        }

        /// <summary>The dance's back kick: the back kick's own motion (KickPose), a little dust where it stands and a tap where it lands,
        /// nothing more (dy 2026-12-31: "이펙트도 지나치게 과하고"); he flying off is the picture.</summary>
        void KdKickLook(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            if (by == null) return;
            if (e.count == RagdollPawn.KrBob)
            {
                KickGather(by, Mathf.Max(0.1f, e.size));
                return;
            }
            bool hit = e.size > 0.5f;
            Vector3 back = -FlatDirOr(e.dir);
            SkSay(hit ? "KnKickHit" : "KnKickMiss", lvl);
            KickThrow(by, hit);
            if (by.Grounded) RealPuff(RealGround(e.at + Vector3.up * 0.4f) + Vector3.up * 0.06f, ToneDust, 2, 0.5f, 0.24f, 0.36f, 0.2f, back * 1.2f);
            if (!hit) return;
            HitStop(0.05f);
            RealBurst(e.at + back * 1.05f + Vector3.up * 0.55f, back, 5, 0.55f, 0.035f, ToneDust.light, 70f);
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
                float tread = (t - rise) * 17f, down = KdEase(t, air - 0.26f, air);
                var top = KickKey(8f, 12f, 28f, 62f, 0.13f, 6f).Apart(18f, 44f * Mathf.Sin(tread)).Out(0.12f, 30f, 46f * Mathf.Sin(tread + 0.9f));
                return KdKey.Lerp(KdKey.Lerp(KdAs(sky, 1.16f), KdAs(top), KdEase(t, rise * 0.9f, rise * 0.9f + 0.14f)), KdAs(KrReachDown), down);
            }, 0.04f);
        }

        /// <summary>He who is vaulted over: pressed down into himself, front legs flung out, up again too far, and a wobble.</summary>
        void KvPressed(RagdollPawn who, Vector3 way, float hold, float life = 0.62f)
        {
            if (who == null) return;
            KrPose(who, life, t =>
            {
                float press = t < hold ? RagdollPawn.KvDip(t / hold) : Mathf.Exp(-(t - hold) * 7f) * Mathf.Cos((t - hold) * 22f), k = Mathf.Clamp01(Mathf.Abs(press)), low = KnightRushFeel.VaultPress * press;
                WantStretch(who, new Vector3(1f + 0.6f * low, 1f - low, 1f + 0.6f * low));
                WantKick(who, KickKey(5f * press, 8f * press, 22f * press, 24f * k, 0f, 0f).Apart(12f * k));
            });
        }
    }
}
