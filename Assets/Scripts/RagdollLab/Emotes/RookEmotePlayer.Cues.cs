using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What happens when: the preview's effects replayed from the manifest, the stone and iron sounds, a few extra
    /// sparkles on the big moments, and what the eyes and cheeks do. Times are seconds into the performance
    /// (EMOTE_SCRIPTS_ROOK §7).
    /// </summary>
    public sealed partial class RookEmotePlayer
    {
        struct Cue { public float at; public System.Action act; }

        readonly List<Cue> cues = new List<Cue>();
        int round;      // which round of the dance a repeated cue fires in

        void At(float t, System.Action act) => cues.Add(new Cue { at = t, act = act });
        void Play(float t, string name, float level = 1f, float pitch = 1f) =>
            At(t, () => Sound?.Invoke("rook_" + name, level, pitch, HeadCentre));

        /// <summary>One-off emotes fire each cue once. The dance repeats the cues of its second round
        /// [open + round, open + 2 round) every round after it.</summary>
        void RunCues(float from, float to)
        {
            if (!Info.loop)
            {
                foreach (var c in cues)
                    if (c.at > from && c.at <= to) c.act();
                return;
            }
            float second = Info.open + Info.length, third = second + Info.length;
            foreach (var c in cues)
            {
                if (c.at < second)
                {
                    if (c.at > from && c.at <= to) { round = 0; c.act(); }
                }
                else if (c.at < third)
                {
                    for (int r = 0; c.at + r * Info.length <= to; r++)
                        if (c.at + r * Info.length > from) { round = r + 1; c.act(); }
                }
            }
        }

        void BuildCues()
        {
            foreach (var e in data.Effects)
            {
                RookEmoteData.Fx fxLine = e;
                At((fxLine.first - 1) / 30f - RookEmoteCatalog.ClipLead, () => Replay(fxLine));
            }
            switch (Id)
            {
                case RookEmoteId.Slide: SlideCues(); break;
                case RookEmoteId.Taunt: TauntCues(); break;
                case RookEmoteId.Dance: DanceCues(); break;
                case RookEmoteId.Crumble: CrumbleCues(); break;
                case RookEmoteId.Fury: FuryCues(); break;
            }
            cues.Sort((a, b) => a.at.CompareTo(b.at));
        }

        // ------------------------------------------------------------------ the preview's effects, drawn again

        static readonly Regex DustKind = new Regex("^(Dust[FSR]?|.*Puff|Rise[LR]|puff.*|dust|big_dust.*|Cloud(Hi)?|LandDust|Sigh|msmoke|fusesmoke|snap_puff|poof|big_smoke)$"),
            RingKind = new Regex("^(DustSweep|SlamRing|ring_.*|dustring|big_dustring|big_ring|mring|FlashRing|Shock)$"),
            SteamKind = new Regex("^steam.*$"),
            FlashKind = new Regex("^(flash_.*|fw_open.*|muzzle.*|big_muzzle.*|spark_core|Star|twinkle)$"),
            FireworkKind = new Regex("^(fw|fw_.*|fwh_.*|fwc.*|fwch.*)$"),
            SparkKind = new Regex("^(GateSpark|TorchSpark|Knock|fusespark|clank_spark.*|spark_star|ember|flagfire|Snap|Burst.*|Ray|big_shell_tail|shell.*_tail|rtail_.*|rocket_.*)$"),
            DebrisKind = new Regex("^(Pebble|Crumb|splinter|scorch|flake|grit)$");

        static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Warm = new Color(1f, 0.6f, 0.2f), White = Color.white;

        void Replay(in RookEmoteData.Fx e)
        {
            string kind = e.kind;
            float life = Mathf.Max(2, e.last - e.first + 1) / 30f;
            Vector3 p0 = At(e.from), p1 = At(e.middle), p2 = At(e.to);
            float s0 = e.sizeFrom * W, s1 = e.sizeMiddle * W, s2 = e.sizeTo * W;
            Color c = e.color;
            if (DustKind.IsMatch(kind) && !RingKind.IsMatch(kind))      // "big_dustring" is a ring
            {
                c.a = kind.StartsWith("Cloud") || kind.StartsWith("big") ? 0.7f : 0.8f;
                Follow(PawnEmoteFx.Shape.Ball, c, false, life, p0, p1, p2, s0, s1, s2, 0.5f);
            }
            else if (SteamKind.IsMatch(kind))
                Follow(PawnEmoteFx.Shape.Ball, new Color(1f, 1f, 1f, 0.55f), false, life, p0, p1, p2, s0, s1, s2, 0.45f);
            else if (kind == "aura")
                Follow(PawnEmoteFx.Shape.Ball, new Color(1f, 0.16f, 0.08f, 0.45f), true, life, p0, p1, p2, s0, s1, s2, 0.4f);
            else if (RingKind.IsMatch(kind))
            {
                bool bright = kind == "FlashRing" || kind == "Shock" || kind.StartsWith("ring_");
                c = bright ? new Color(1f, 0.93f, 0.7f, 0.85f) : new Color(c.r, c.g, c.b, 0.7f);
                var b = Follow(PawnEmoteFx.Shape.Ring, c, bright, life, p0, p1, p2, s0, s1, s2, 0.35f);
                b.facing = Quaternion.identity;
            }
            else if (FireworkKind.IsMatch(kind))
            {
                if (kind.StartsWith("fwc")) return;     // the preview's stand-in cores and heads: the sparks glow on their own
                Follow(PawnEmoteFx.Shape.Spark, c, true, life * 1.15f, p0, p1, p2, s0 * 1.6f, s1 * 1.5f, s2 * 1.1f, 0.55f);
            }
            else if (FlashKind.IsMatch(kind))
            {
                if (kind.EndsWith("_c")) return;
                Color hot = kind.StartsWith("flash") || kind == "Star" || kind == "twinkle" ? new Color(1f, 0.95f, 0.75f) : Warm;
                var b = Follow(PawnEmoteFx.Shape.Star, hot, true, life * 1.3f, p0, p1, p2, s0 * 0.9f, s1 * 0.95f, s2 * 0.7f, 0.4f);
                b.roll = fx.Range(-40f, 40f);
                b.spin = fx.Range(-90f, 90f);
            }
            else if (SparkKind.IsMatch(kind))
            {
                Color spark = c.maxColorComponent < 0.35f ? Warm : c;
                Follow(PawnEmoteFx.Shape.Spark, spark, true, life, p0, p1, p2, s0 * 2f, s1 * 2f, s2 * 1.5f, 0.6f);
            }
            else if (DebrisKind.IsMatch(kind))
                Tumble(c, life, p0, p1, p2, s1, Vector3.one);
            else if (kind == "conf")
                Tumble(c, life, p0, p1, p2, Mathf.Max(s1, 0.03f * W), new Vector3(1f, 0.15f, 0.65f));
            else
                Follow(PawnEmoteFx.Shape.Ball, c, false, life, p0, p1, p2, s0, s1, s2, 0.6f);
        }

        /// <summary>A shape that goes through the preview particle's start, middle and end, at its sizes.</summary>
        PawnEmoteFx.Bit Follow(PawnEmoteFx.Shape shape, Color color, bool additive, float life, Vector3 p0, Vector3 p1, Vector3 p2,
                               float s0, float s1, float s2, float fadeFrom)
        {
            var b = fx.Spawn(shape, time, p0, color, life, Mathf.Max(0.001f, s0), additive);
            b.fadeFrom = fadeFrom;
            b.popIn = 0f;
            Vector3 control = p1 * 2f - (p0 + p2) * 0.5f;      // a curve through the middle point
            b.update = (bit, age) =>
            {
                float k = Mathf.Clamp01(age / bit.life), m = 1f - k;
                bit.t.position = p0 * (m * m) + control * (2f * m * k) + p2 * (k * k);
                float size = k < 0.5f ? Mathf.Lerp(s0, s1, k * 2f) : Mathf.Lerp(s1, s2, k * 2f - 1f);
                bit.t.localScale = Vector3.one * Mathf.Max(0f, size);
            };
            return b;
        }

        void Tumble(Color color, float life, Vector3 p0, Vector3 p1, Vector3 p2, float size, Vector3 shape)
        {
            var b = fx.Spawn(PawnEmoteFx.Shape.Cube, time, p0, color, life, Mathf.Max(0.004f, size), false);
            b.fadeFrom = 0.75f;
            b.popIn = 0f;
            Vector3 control = p1 * 2f - (p0 + p2) * 0.5f;
            Vector3 axis = new Vector3(fx.Range(-1f, 1f), fx.Range(-1f, 1f), fx.Range(-1f, 1f)).normalized;
            float spin = fx.Range(300f, 800f), phase = fx.Range(0f, 360f);
            b.update = (bit, age) =>
            {
                float k = Mathf.Clamp01(age / bit.life), m = 1f - k;
                bit.t.position = p0 * (m * m) + control * (2f * m * k) + p2 * (k * k);
                bit.t.rotation = Quaternion.AngleAxis(phase + spin * age, axis);
                bit.t.localScale = shape * size;
            };
        }

        // ------------------------------------------------------------------ the extra sparkle on the big moments

        void Twinkles(Vector3 at, int count, Color color, float size, float spread, float life = 0.45f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 off = new Vector3(fx.Range(-1f, 1f), fx.Range(-1f, 1f), fx.Range(-1f, 1f)) * (spread * W);
                var b = fx.Spawn(PawnEmoteFx.Shape.Spark, time, at + off, color, life * fx.Range(0.7f, 1.2f), size * W * fx.Range(0.6f, 1.2f), true);
                b.velocity = off * 0.8f;
                b.drag = 3f;
                b.spin = fx.Range(-120f, 120f);
                b.size1 = size * W * 0.2f;
                b.fadeFrom = 0.4f;
            }
        }

        void StarBurst(Vector3 at, int count, Color color, float size, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (i + fx.Range(0f, 0.6f)) * Mathf.PI * 2f / count;
                Vector3 dir = Side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a) + Fwd * fx.Range(-0.2f, 0.4f);
                var b = fx.Spawn(PawnEmoteFx.Shape.Star, time, at, i % 2 == 0 ? color : White, fx.Range(0.4f, 0.65f), size * W * fx.Range(0.7f, 1.2f), true);
                b.velocity = dir * (speed * W) * fx.Range(0.7f, 1.2f);
                b.drag = 3f;
                b.gravity = 0.8f * W;
                b.spin = fx.Range(-300f, 300f);
                b.size1 = size * W * 0.3f;
            }
        }

        void Glint() => Twinkles(At(0.16f, -0.27f, 0.75f), 3, White, 0.09f, 0.03f, 0.5f);
        void LandStars(int count) => StarBurst(At(0f, -0.3f, 0.12f), count, Gold, 0.08f, 1.4f);

        /// <summary>A firework in the shape of a rook, high over the head (every fourth round of the dance).</summary>
        void RookFirework(Vector3 centre)
        {
            Vector2[] outline =
            {
                new Vector2(-0.42f, -0.5f), new Vector2(0.42f, -0.5f), new Vector2(0.36f, -0.36f), new Vector2(0.24f, -0.3f),
                new Vector2(0.2f, 0.16f), new Vector2(0.34f, 0.24f), new Vector2(0.34f, 0.5f), new Vector2(0.2f, 0.5f),
                new Vector2(0.2f, 0.38f), new Vector2(0.07f, 0.38f), new Vector2(0.07f, 0.5f), new Vector2(-0.07f, 0.5f),
                new Vector2(-0.07f, 0.38f), new Vector2(-0.2f, 0.38f), new Vector2(-0.2f, 0.5f), new Vector2(-0.34f, 0.5f),
                new Vector2(-0.34f, 0.24f), new Vector2(-0.2f, 0.16f), new Vector2(-0.24f, -0.3f), new Vector2(-0.36f, -0.36f),
            };
            Color blue = new Color(0.35f, 0.62f, 1f);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], z = outline[(i + 1) % outline.Length];
                int steps = Mathf.Max(1, Mathf.RoundToInt((z - a).magnitude / 0.07f));
                for (int k = 0; k < steps; k++)
                {
                    Vector2 q = Vector2.Lerp(a, z, k / (float)steps) * 1.1f;
                    Vector3 goal = centre + (Side * -q.x + Vector3.up * q.y) * W;
                    var b = fx.Spawn(PawnEmoteFx.Shape.Spark, time, centre, blue, 1.3f, 0.13f * W, true);
                    b.fadeFrom = 0.65f;
                    b.update = (bit, age) =>
                    {
                        float open = 1f - Mathf.Exp(-age * 11f);
                        bit.t.position = Vector3.Lerp(centre, goal, open) + Vector3.down * (0.12f * W * age * age);
                    };
                }
            }
        }

        // ------------------------------------------------------------------ the sounds, per emote

        void SlideCues()
        {
            Play(0.05f, "cute_brace", 0.45f);      // R950: toy sounds here, no stone grinding
            Play(0.55f, "cute_scoot", 0.8f);
            Play(0.95f, "cute_bonk", 0.9f);
            At(0.95f, () => LandStars(5));
            Play(1.70f, "cute_scoot", 0.55f, 0.9f);
            Play(2.10f, "cute_bonk", 0.55f, 1.1f);
            Play(2.55f, "cute_scoot", 0.8f, 1.06f);
            Play(2.95f, "cute_bonk", 0.85f, 1.06f);
            At(2.95f, () => LandStars(5));
            Play(3.45f, "cute_scoot", 0.5f, 0.95f);
            Play(3.80f, "cute_bonk", 0.5f, 1.12f);
            Play(4.20f, "whoosh", 0.4f);
            Play(4.55f, "cute_land", 1f);
            At(4.55f, () => { LandStars(10); Glint(); });
        }

        void TauntCues()
        {
            Play(0.05f, "cute_brace", 0.55f);
            Play(0.74f, "cute_land", 1f);
            At(0.74f, () => LandStars(8));
            Play(0.98f, "tick", 0.8f, 0.8f);
            Play(1.06f, "cute_rise", 0.9f);
            Play(1.43f, "flag", 0.8f);
            Play(1.96f, "chain", 0.8f);
            Play(2.12f, "clang", 1f);
            Play(2.28f, "poof", 0.6f, 1.2f);
            At(2.36f, Glint);
            Play(2.36f, "tick", 0.5f, 1.4f);
            Play(2.68f, "tick", 0.5f, 1.5f);
            Play(3.22f, "tok", 0.9f);
            Play(3.52f, "tok", 0.95f, 0.95f);
            Play(3.82f, "brickpop", 1f);
            Play(4.04f, "tick", 1f, 0.7f);
            Play(4.40f, "cute_scoot", 0.6f, 1.1f);
            Play(4.76f, "cute_bonk", 0.45f, 1.12f);
            Play(5.12f, "cute_sink", 0.7f);
            Play(5.46f, "cute_scoot", 0.4f, 0.95f);
        }

        void DanceCues()
        {
            Play(0.0f, "flutter", 0.8f);
            Play(0.53f, "thud", 0.8f);
            // two rounds are listed: the first plays once, the second repeats for as long as the dance goes on
            for (int k = 0; k < 2; k++)
            {
                float u = Info.open + k * Info.length;
                Play(u + 0.53f, "thud", 0.9f);
                Play(u + 1.13f, "thud", 0.9f, 1.05f);
                Play(u + 1.43f, "rattle", 0.7f);
                Play(u + 1.73f, "rattle", 0.7f, 1.1f);
                Play(u + 2.33f, "slam", 0.85f);
                At(u + 2.33f, () => { Play("whistle", Loudness * 0.5f, 1f); LandStars(6); });
                At(u + 2.57f, () => Play("firework", Loudness * 0.8f, 1.15f));
                Play(u + 2.40f, "spin", 0.7f);
                Play(u + 3.53f, "thud", 0.8f);
                Play(u + 3.87f, "hop", 0.6f);
                Play(u + 4.13f, "hop", 0.6f, 1.1f);
                Play(u + 4.73f, "slam", 1f);
                At(u + 4.73f, () => { Play("whistle", Loudness * 0.6f, 0.9f); LandStars(10); });
            }
            // the three big fireworks spill into the next round's first beat
            for (int k = 1; k <= 2; k++)
            {
                float u = Info.open + k * Info.length;
                At(u + 0.13f, () =>
                {
                    Play("firework", Loudness, 1f);
                    if (round % 4 == 3) RookFirework(At(0f, 0.1f, 2.75f));
                });
                At(u + 0.27f, () => Play("firework", Loudness * 0.9f, 1.12f));
                At(u + 0.40f, () => Play("firework", Loudness * 0.9f, 0.92f));
            }
        }

        /// <summary>After three rounds the fireworks quieten, so the neighbours do not tire of them.</summary>
        float Loudness => round >= 3 ? 0.45f : 1f;
        void Play(string name, float level, float pitch) => Sound?.Invoke("rook_" + name, level, pitch, HeadCentre);

        void CrumbleCues()
        {
            Play(0.10f, "boing", 0.9f);
            Play(0.30f, "crack", 0.9f);
            Play(0.84f, "tok", 0.8f, 1.3f);
            Play(1.04f, "crack", 0.85f, 1.1f);
            Play(1.24f, "tok", 0.8f, 1.4f);
            Play(1.90f, "cute_loose", 0.9f);      // R951: toy blocks, no stone grinding
            Play(2.18f, "cute_drop", 0.9f);
            Play(2.36f, "crackle", 1f);
            Play(2.88f, "cute_tumble", 1f);
            Play(3.42f, "tick", 1f, 0.8f);
            Play(3.98f, "tick", 0.7f, 1.2f);
            // the bricks fly back: faster and higher each time
            float at = 4.40f, gap = 0.12f;
            for (int i = 0; i < 8; i++)
            {
                Play(at, "snap", 0.7f, 0.85f + i * 0.08f);
                at += gap;
                gap *= 0.85f;
            }
            Play(5.08f, "snap", 1f, 1.7f);
            Play(5.08f, "sparkle", 0.8f);
            At(5.08f, () => Twinkles(At(0f, -0.3f, 0.75f), 12, Gold, 0.11f, 0.4f, 0.7f));
            Play(5.48f, "tok", 0.9f);
            Play(5.72f, "tick", 0.8f, 1.6f);
            Play(5.76f, "sigh", 0.6f);
        }

        void FuryCues()
        {
            Play(0.05f, "kettle", 0.9f);
            Play(0.73f, "slam", 0.9f, 1.1f);
            Play(1.13f, "slam", 1f, 1.05f);
            Play(1.33f, "drum", 0.9f);
            Play(1.47f, "drum", 0.95f);
            Play(1.50f, "flag", 0.9f, 0.8f);
            Play(1.61f, "drum", 1f);
            for (int i = 0; i < 4; i++) Play(1.67f + i * 0.1f, "clank", 0.8f, 1f + i * 0.06f);
            Play(2.07f, "spin", 0.9f, 0.9f);
            for (int i = 0; i < 4; i++)
            {
                float shot = 2.22f + i * 0.27f;
                Play(shot, "cannon", 0.85f, 1f + i * 0.05f);
                At(shot, () => Twinkles(At(0f, 0f, 1.25f), 4, Warm, 0.13f, 0.35f));
            }
            Play(3.19f, "clank", 1f, 0.7f);
            Play(3.36f, "fuse", 0.9f);
            Play(4.00f, "bigcannon", 1f);
            At(4.00f, () => StarBurst(At(0f, -0.1f, 1.6f), 10, Gold, 0.14f, 2.2f));
            Play(4.08f, "whistle", 0.7f, 0.8f);
            Play(4.30f, "firework", 1f, 0.8f);
            Play(4.98f, "poof", 0.9f);
            Play(5.18f, "tick", 1f, 1.1f);
            Play(5.36f, "rattle", 0.8f, 0.8f);
        }

        // ------------------------------------------------------------------ eyes and cheeks over time

        /// <summary>Key poses (seconds, face); each blends in over 0.09 s from its time.</summary>
        static FacePose Keys(float t, params (float at, FacePose pose)[] keys)
        {
            FacePose p = keys[0].pose;
            foreach (var k in keys)
            {
                float w = Mathf.Clamp01((t - k.at) / 0.09f);
                if (w <= 0f) break;
                p = FacePose.Lerp(p, k.pose, w);
            }
            return p;
        }

        static FacePose E(float open = 1f, float size = 1f, float slant = 0f, float lookX = 0f, float lookY = 0f,
                          float openR = -1f, float blush = 1f) =>
            new FacePose { openL = open, openR = openR < 0f ? open : openR, size = size, slant = slant, look = new Vector2(lookX, lookY), blush = blush };

        static FacePose Dizzy(FacePose p, float t, float from, float to)
        {
            float d = Mathf.Clamp01((t - from) / 0.06f) * (1f - Mathf.Clamp01((t - to) / 0.15f));
            if (d <= 0f) return p;
            p.spin = (t - from) * 900f * d;
            p.roll = (t - from) * 760f;
            p.orbit = 0.024f * d;
            p.openL = p.openR = Mathf.Lerp(p.openL, 0.55f, d);
            p.size = Mathf.Lerp(p.size, 1.35f, d);
            return p;
        }

        // happy shut eyes of the dance
        static FacePose Happy => E(0.16f, 1.12f, -10f, blush: 1.2f);

        FacePose FaceAt(float t)
        {
            switch (Id)
            {
                case RookEmoteId.Slide:     // stony and proud: braces, startled by its own stop, a pleased squint
                    return Keys(t,
                        (0f, E()), (0.45f, E(0.6f, 1.05f, 16f)), (0.95f, E(1f, 1.35f, 0f)),
                        (1.3f, E(0.7f, 1f, 8f, 0f, -0.018f)), (2.1f, E(1f, 1.15f)), (2.55f, E(0.65f, 1f, 12f, -0.022f, 0f)),
                        (2.95f, E(1f, 1.3f, 0f, -0.02f, 0f)), (3.45f, E(0.8f, 1f, 6f)), (4.2f, E(1f, 1.2f)),
                        (4.55f, E(0.1f, 1.1f, 14f)), (4.82f, E(0.22f, 1.15f, -10f, blush: 1.25f)), (5.35f, E()));

                case RookEmoteId.Taunt:     // smug, winks while beckoning, eyes pop at its own brick, looks innocently away
                    return Keys(t,
                        (0f, E()), (0.42f, E(0.4f, 1.05f, 20f)), (0.74f, E(0.1f, 1.1f, 14f)), (0.98f, E(0.55f, 1.05f, 12f, blush: 1.15f)),
                        (1.78f, E(0.62f, 1.1f, 18f, 0f, 0.008f)), (2.38f, E(0.62f, 1.1f, 14f, openR: 0.08f)), (2.66f, E(0.62f, 1.1f, 16f)),
                        (3.0f, E(0.45f, 1.05f, 8f, 0.024f, -0.008f)), (3.34f, E(0.15f, 1.15f, -10f, blush: 1.3f)),
                        (3.82f, E(1f, 1.6f)), (4.06f, E(1f, 1.45f, -8f, 0.028f, -0.022f)),
                        (4.42f, E(1f, 1.25f, -6f, blush: 1.45f)), (4.8f, E(0.6f, 1f, -10f, -0.028f, 0.014f, blush: 1.55f)),
                        (5.08f, E(1f, 1.15f, -6f, 0.028f, -0.008f, blush: 1.55f)), (5.24f, E(0.6f, 1f, -10f, -0.028f, 0.012f, blush: 1.5f)),
                        (5.72f, E()));

                case RookEmoteId.Dance:     // eyes shut with joy, wide open on the big stomps and the fireworks
                {
                    if (t < Info.open) return Keys(t, (0f, E(1f, 1.2f)), (0.5f, Happy));
                    float u = (t - Info.open) % Info.length;
                    bool fireworks = t >= Info.open + Info.length && u < 0.55f;
                    var p = Keys(u,
                        (0f, Happy), (1.36f, E(1f, 1.2f, -6f)), (1.8f, Happy), (2.3f, E(1f, 1.4f, 0f, 0f, 0.014f)),
                        (2.6f, Happy), (3.55f, E(1f, 1.2f, -8f, openR: 0.1f)), (3.87f, E(0.1f, 1.2f, -8f, openR: 1f)),
                        (4.14f, Happy), (4.7f, E(1f, 1.45f, 0f, 0f, 0.016f, blush: 1.25f)));
                    // the big fireworks of the last beat: still wide as the next round starts
                    if (fireworks) p = E(1f, 1.45f, 0f, 0f, 0.018f, blush: 1.3f);
                    return p;
                }

                case RookEmoteId.Crumble:
                {
                    var p = Keys(t,
                        (0f, E()), (0.10f, E(1f, 1.65f)), (0.84f, E(0.1f, 1.1f, -18f)), (1.06f, E(1f, 1.5f, -8f, -0.028f, 0f)),
                        (1.24f, E(0.1f, 1.1f, -18f)), (1.38f, E(1f, 1.3f, -12f, -0.03f, 0f)), (1.64f, E(1f, 1.3f, -12f, 0.03f, 0f)),
                        (2.20f, E(1f, 1.5f, -14f, 0f, -0.028f)), (2.40f, E(1f, 1.65f, -22f)), (2.80f, E(1f, 1.8f, -22f)),
                        (5.08f, E()), (5.2f, E(0.6f, 1f, -8f, 0.02f, 0.008f, blush: 1.5f)), (5.48f, E(0.1f, 1.1f, -14f, blush: 1.5f)),
                        (5.74f, E(1f, 1.1f, -10f, blush: 1.4f)), (5.84f, E(0.25f, 1.05f, -12f, blush: 1.3f)), (5.98f, E()));
                    return Dizzy(p, t, 2.90f, 3.35f);
                }

                case RookEmoteId.Fury:
                {
                    var p = Keys(t,
                        (0f, E(0.62f, 1.1f, 32f)), (0.73f, E(0.2f, 1.2f, 34f)), (0.86f, E(0.7f, 1.2f, 34f)), (1.13f, E(0.2f, 1.2f, 34f)),
                        (1.30f, E(0.85f, 1.3f, 32f, blush: 1.3f)), (2.07f, E(1f, 1.2f, 28f)),
                        (2.22f, E(0.55f, 1.15f, 32f, 0.025f, 0.012f)), (2.49f, E(0.55f, 1.15f, 32f, -0.025f, 0.012f)),
                        (2.76f, E(0.55f, 1.15f, 32f, 0.025f, 0.012f)), (3.03f, E(0.55f, 1.15f, 32f, -0.025f, 0.012f)),
                        (3.22f, E(1f, 1.35f, 0f, 0f, 0.024f)), (3.45f, E(0.08f, 1.15f, -26f)), (4.30f, E(1f, 1.6f)),
                        (4.98f, E(1f, 1.5f, -8f)), (5.12f, E(0.4f, 1.05f, -18f, 0f, -0.012f)), (5.7f, E()));
                    return Dizzy(p, t, 4.42f, 4.92f);
                }
            }
            return E();
        }
    }
}
