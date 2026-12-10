using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What happens when: the preview's effects replayed from the manifest, the hoof, horn and snort sounds
    /// (Resources/Emotes/Sfx/knight_*), embers off the burning mane, a few extra sparkles on the big moments, and what
    /// the eyes, lid lines and cheeks do. Times are seconds into the performance (EMOTE_SCRIPTS_KNIGHT §5).
    /// </summary>
    public sealed partial class KnightEmotePlayer
    {
        struct Cue { public float at; public System.Action act; }

        readonly List<Cue> cues = new List<Cue>();
        int round;      // which round of the dance a repeated cue fires in

        void At(float t, System.Action act) => cues.Add(new Cue { at = t, act = act });
        void Play(float t, string name, float level = 1f, float pitch = 1f) => At(t, () => Say(name, level * Loudness, pitch));
        void Say(string name, float level, float pitch = 1f) => Sound?.Invoke("knight_" + name, level, pitch, HeadCentre);

        /// <summary>After three rounds the dance's hooves quieten: it is the loudest of the five.</summary>
        float Loudness => Id == KnightEmoteId.Dance && round >= 3 ? 0.55f : 1f;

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
                At((fxLine.first - 1) / 30f - KnightEmoteCatalog.ClipLead, () => Replay(fxLine));
            }
            switch (Id)
            {
                case KnightEmoteId.LJump: LJumpCues(); break;
                case KnightEmoteId.Joust: JoustCues(); break;
                case KnightEmoteId.Dance: DanceCues(); break;
                case KnightEmoteId.Hay: HayCues(); break;
                case KnightEmoteId.Fury: FuryCues(); break;
            }
            cues.Sort((a, b) => a.at.CompareTo(b.at));
        }

        // ------------------------------------------------------------------ the preview's effects, drawn again

        static readonly Regex DustKind = new Regex("^(Dust|Gallop|HelmPoof|HobGone|HobPoof|LancePoof|MountPuff|PoleDust|PoleSink|QuinRise|QuinSink|WhackDust|scrape_dust|fence_dust|sink_dust|skid_smoke|slam_dust|wall_dust)$"),
            SteamKind = new Regex("^(Steam|Snort|Sniff|snort|brr)$"),
            SmokeKind = new Regex("^(douse|smoke_line)$"),
            FlashKind = new Regex("^(Sparkle|HitStar|fence_flash|slam_flash|wall_flash|ignite|clank|ting|shoe_off|eye_spark|Spark)$"),
            SparkKind = new Regex("^(ClankSpark|HitSpark|LanceSpark|Whack|hop|open|slam|stomp|tap|hoof_spark|ember)$"),
            FlakeKind = new Regex("^(conf|petal_turn)$");

        static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Warm = new Color(1f, 0.6f, 0.2f), White = Color.white,
            DustColor = new Color(0.86f, 0.82f, 0.74f), SteamColor = new Color(0.96f, 0.97f, 1f), SmokeColor = new Color(0.42f, 0.42f, 0.44f);

        void Replay(in RookEmoteData.Fx e)
        {
            string kind = e.kind;
            float life = Mathf.Max(2, e.last - e.first + 1) / 30f;
            Vector3 p0 = At(e.from), p1 = At(e.middle), p2 = At(e.to);
            float s0 = e.sizeFrom * W, s1 = e.sizeMiddle * W, s2 = e.sizeTo * W;
            Color c = e.color;
            if (DustKind.IsMatch(kind))
            {
                c = Color.Lerp(DustColor, c, 0.4f);
                c.a = 0.65f;
                Follow(PawnEmoteFx.Shape.Ball, c, false, life * 1.15f, p0, p1, p2, s0, s1, s2 * 1.2f, 0.4f);
            }
            else if (SteamKind.IsMatch(kind))
            {
                c = SteamColor;
                c.a = 0.6f;
                Follow(PawnEmoteFx.Shape.Ball, c, false, life, p0, p1, p2, s0, s1, s2, 0.45f);
            }
            else if (SmokeKind.IsMatch(kind))
            {
                c = SmokeColor;
                c.a = 0.6f;
                Follow(PawnEmoteFx.Shape.Ball, c, false, life * 1.2f, p0, p1, p2, s0, s1, s2, 0.4f);
            }
            else if (FlashKind.IsMatch(kind))
            {
                Color hot = c.maxColorComponent < 0.35f ? Warm : c;
                var b = Follow(PawnEmoteFx.Shape.Star, hot, true, life * 1.3f, p0, p1, p2, s0 * 0.95f, s1, s2 * 0.75f, 0.4f);
                b.roll = fx.Range(-40f, 40f);
                b.spin = fx.Range(-90f, 90f);
            }
            else if (SparkKind.IsMatch(kind))
            {
                Color spark = c.maxColorComponent < 0.35f ? Warm : c;
                Follow(PawnEmoteFx.Shape.Spark, spark, true, life, p0, p1, p2, s0 * 1.8f, s1 * 1.8f, s2 * 1.3f, 0.6f);
            }
            else if (FlakeKind.IsMatch(kind))
            {
                // confetti in mixed colours, petals in the wreath's own
                if (kind == "conf")
                    c = Color.HSVToRGB(fx.Range(0f, 1f), 0.75f, 1f);
                Tumble(c, life, p0, p1, p2, Mathf.Max(s1, 0.028f * W), new Vector3(1f, 0.15f, 0.65f));
            }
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

        // ------------------------------------------------------------------ extra sparkle on the big moments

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

        /// <summary>Embers rising off the mane while it burns.</summary>
        void Embers(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 at = At(fx.Range(-0.08f, 0.08f), fx.Range(0.08f, 0.32f), fx.Range(0.65f, 1.2f));
                var b = fx.Spawn(PawnEmoteFx.Shape.Spark, time, at, i % 2 == 0 ? Warm : Gold, fx.Range(0.35f, 0.7f), fx.Range(0.03f, 0.06f) * W, true);
                b.velocity = (Vector3.up * fx.Range(0.5f, 1.1f) - Fwd * fx.Range(0.2f, 0.9f) + Side * fx.Range(-0.3f, 0.3f)) * W;
                b.drag = 2f;
                b.size1 = 0.005f * W;
            }
        }

        /// <summary>The wreath bursts into blossom (every fourth round of the dance).</summary>
        void Blossom()
        {
            Color[] petals = { new Color(1f, 0.25f, 0.3f), new Color(1f, 0.85f, 0.3f), White, new Color(1f, 0.55f, 0.75f) };
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 40f;
                Vector3 ring = Side * Mathf.Cos(a) + Fwd * Mathf.Sin(a);
                var b = fx.Spawn(PawnEmoteFx.Shape.Heart, time, At(0f, 0f, 0.66f) + ring * (0.22f * W), petals[i % 4], fx.Range(0.8f, 1.3f), fx.Range(0.04f, 0.07f) * W, false);
                b.velocity = (ring * fx.Range(0.7f, 1.5f) + Vector3.up * fx.Range(0.8f, 1.8f)) * W;
                b.drag = 1.8f;
                b.gravity = 1.4f * W;
                b.spin = fx.Range(-300f, 300f);
            }
        }

        // ------------------------------------------------------------------ the sounds, per emote

        void LJumpCues()
        {
            Play(0.12f, "clop", 0.8f);
            Play(0.36f, "clop", 0.8f, 1.05f);
            Play(0.96f, "tok", 0.75f);
            Play(1.36f, "tok", 0.8f, 1.08f);
            Play(1.58f, "whoosh", 0.8f);
            Play(1.98f, "tok", 1f, 0.92f);
            At(2.00f, () => Twinkles(At(0f, 0f, 0.05f), 8, Gold, 0.09f, 0.35f));
            Play(2.43f, "snort", 0.9f);
            Play(3.05f, "whoosh", 0.3f, 1.3f);
            Play(3.35f, "tok", 0.75f);
        }

        void JoustCues()
        {
            Play(0.28f, "fanfare", 1f);
            Play(0.30f, "flag", 0.7f);
            Play(0.38f, "flag", 0.7f, 1.1f);
            Play(0.76f, "clank", 0.9f);
            Play(0.96f, "flag", 0.4f, 1.4f);
            Play(1.18f, "woodrattle", 0.7f);
            Play(1.50f, "tok", 0.7f);
            Play(1.57f, "gallop", 0.85f);
            Play(1.72f, "woodrattle", 0.5f, 0.85f);
            Play(2.60f, "whoosh", 0.4f, 0.8f);
            Play(2.95f, "ironhit", 1f);
            Play(3.00f, "toot", 0.8f);
            At(2.96f, () => Twinkles(At(0.25f, -1.0f, 0.5f), 8, Gold, 0.12f, 0.3f));
            Play(3.28f, "sandbag", 1f);
            Play(3.52f, "helm", 0.9f);
            Play(4.48f, "longsnort", 0.8f);
            Play(4.80f, "whoosh", 0.6f, 1.15f);
            Play(4.96f, "flagdown", 0.7f);
            Play(5.14f, "snort", 0.55f, 1.15f);
        }

        void DanceCues()
        {
            Play(0.34f, "wreath", 0.8f);
            Play(0.52f, "knock", 0.9f, 0.85f);
            Play(0.55f, "flag", 0.6f);
            // two rounds are listed: the first plays once, the second repeats for as long as the dance goes on
            for (int k = 0; k < 2; k++)
            {
                float u = Info.open + k * Info.length;
                Play(u + 0.10f, "clop", 0.8f);
                Play(u + 0.40f, "clop", 0.8f, 1.06f);
                Play(u + 0.70f, "clop", 0.8f, 0.96f);
                Play(u + 1.00f, "clop", 0.85f, 1.1f);
                Play(u + 1.72f, "knock", 1f);
                Play(u + 1.90f, "whoosh", 0.5f, 1.1f);
                Play(u + 2.13f, "ching", 0.75f);
                Play(u + 2.62f, "tok", 0.75f);
                Play(u + 2.92f, "tok", 0.75f, 1.06f);
                Play(u + 3.00f, "whoosh", 0.45f, 1.3f);
                Play(u + 3.23f, "tok", 0.7f, 0.95f);
                Play(u + 3.52f, "tok", 0.8f, 1.12f);
                Play(u + 3.72f, "longsnort", 0.65f);
                Play(u + 4.71f, "stomp", 1f);
                At(u + 4.73f, () =>
                {
                    Say("toot", 0.7f * Loudness);
                    if (round % 4 != 3) return;      // the fourth round's reward
                    Blossom();
                    Say("fanfare", 0.8f);
                });
            }
        }

        void HayCues()
        {
            Play(0.08f, "boing", 0.9f);
            Play(0.38f, "clop", 0.8f, 1.2f);
            float[] steps = { 0.66f, 0.84f, 1.00f, 1.13f, 1.24f, 1.33f, 1.41f, 1.48f, 1.54f };
            for (int i = 0; i < steps.Length; i++) Play(steps[i], "tok", 0.35f + i * 0.025f, 1.15f + i * 0.025f);
            Play(0.94f, "haythud", 0.6f, 1.25f);
            Play(1.60f, "rustle", 0.5f, 1.3f);
            Play(1.96f, "whoosh", 0.8f);
            Play(2.28f, "haythud", 1f);
            Play(2.42f, "rustle", 0.85f);
            Play(2.86f, "rustle", 0.7f, 1.12f);
            Play(3.24f, "rope", 0.7f);
            Play(3.68f, "rustle", 0.4f, 1.25f);
            Play(3.86f, "sniff", 0.9f);
            Play(4.18f, "rustle", 0.6f, 0.95f);
            Play(4.50f, "tok", 0.6f);
            At(3.62f, () => Twinkles(At(-0.5f, 0.36f, 0.75f), 4, Gold, 0.08f, 0.15f, 0.6f));
            Play(4.60f, "crunch", 0.95f);
            Play(4.83f, "crunch", 0.75f, 1.08f);
            Play(5.01f, "crunch", 0.6f, 1.15f);
            Play(5.42f, "shake", 0.9f);
            Play(5.80f, "snort", 0.45f, 1.25f);
        }

        void FuryCues()
        {
            Play(0.08f, "steam", 0.85f);
            Play(0.45f, "steam", 0.9f, 1.06f);
            Play(0.26f, "scrape", 0.85f);
            Play(0.60f, "scrape", 0.9f, 0.94f);
            Play(1.00f, "neigh", 1f);             // the one neigh of the whole set
            Play(1.14f, "fire", 0.9f);
            Play(1.83f, "stomp", 1f);
            Play(1.98f, "gallop", 0.9f, 1.1f);
            Play(2.90f, "gallop", 0.9f, 1.15f);
            Play(2.45f, "woodsmash", 0.95f);
            Play(3.09f, "woodsmash", 1f, 0.93f);
            Play(3.85f, "wallboom", 1f);
            Play(3.94f, "rubble", 0.85f);
            Play(4.04f, "skid", 0.8f);
            Play(4.88f, "snort", 0.8f);
            Play(4.82f, "ting", 0.7f);
            Play(5.17f, "bonk", 1f);
            // embers for as long as the mane burns (IGNITE 1.16 - the douse after the horseshoe)
            for (float t = 1.16f; t < 5.18f; t += 0.07f) At(t, () => Embers(2));
            At(1.16f, () => Embers(18));
        }

        // ------------------------------------------------------------------ eyes, lid lines and cheeks over time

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
                          float brow = 0f, float blush = 1f) =>
            new FacePose { open = open, size = size, slant = slant, look = new Vector2(lookX, lookY), brow = brow, blush = blush };

        static FacePose Dizzy(FacePose p, float t, float from, float to)
        {
            float d = Mathf.Clamp01((t - from) / 0.06f) * (1f - Mathf.Clamp01((t - to) / 0.15f));
            if (d <= 0f) return p;
            p.spin = (t - from) * 900f * d;
            p.roll = (t - from) * 760f;
            p.orbit = 0.016f * d;
            p.open = Mathf.Lerp(p.open, 0.55f, d);
            p.size = Mathf.Lerp(p.size, 1.3f, d);
            return p;
        }

        // happy shut eyes of the dance
        static FacePose Happy => E(0.18f, 1.1f, -12f, brow: 0.006f, blush: 1.2f);

        FacePose FaceAt(float t)
        {
            switch (Id)
            {
                case KnightEmoteId.LJump:   // eager: braces before the hops, wide in the twist, a smug lid at the profile
                    return Keys(t,
                        (0f, E()), (0.16f, E(1f, 1.15f)), (0.55f, E(0.6f, 1.05f, 18f, brow: -0.006f)), (0.70f, E(1f, 1.25f)),
                        (1.40f, E(0.55f, 1.05f, 20f, -0.012f, brow: -0.008f)), (1.60f, E(1f, 1.45f, 0f, 0.01f)),
                        (2.00f, E(0.8f, 1.1f, 12f)), (2.22f, E(0.42f, 1.1f, 6f, brow: 0.01f, blush: 1.25f)),
                        (2.45f, E(0.1f, 1.1f, -6f, blush: 1.3f)), (2.78f, E(0.5f, 1.05f, 6f, 0.012f, brow: 0.008f)),
                        (3.37f, E(0.15f, 1.1f, -12f, blush: 1.2f)), (3.7f, E()));

                case KnightEmoteId.Joust:   // brave face, fierce charge, smug, whacked, blind, then innocent
                {
                    var p = Keys(t,
                        (0f, E()), (0.30f, E(0.45f, 1.05f, 14f, brow: 0.008f)), (0.78f, E(1f, 1.45f)), (0.96f, E(0.8f, 1.15f, 20f)),
                        (1.55f, E(0.65f, 1.1f, 28f, 0.016f, brow: -0.008f)), (2.62f, E(0.4f, 1.05f, 32f, -0.008f, brow: -0.012f)),
                        (2.96f, E(1f, 1.4f, 24f, 0.016f)), (3.08f, E(0.12f, 1.15f, -8f, brow: 0.012f, blush: 1.35f)),
                        (3.46f, E(1f, 1.7f, -14f, brow: 0.016f)), (3.62f, E(0.1f, 1.1f, -18f)), (4.80f, E(1f, 1.35f, -8f)),
                        (5.00f, E(0.7f, 1f, -10f, -0.018f, 0.006f, blush: 1.5f)), (5.18f, E(0.55f, 1f, -10f, 0.018f, blush: 1.5f)),
                        (5.62f, E()));
                    return Dizzy(p, t, 3.50f, 4.40f);
                }

                case KnightEmoteId.Dance:   // shut with joy, wide on the stamps and the last big hit
                {
                    if (t < Info.open) return Keys(t, (0f, E(1f, 1.2f)), (0.38f, Happy));
                    float u = (t - Info.open) % Info.length;
                    return Keys(u,
                        (0f, Happy), (1.55f, E(0.6f, 1.1f, 16f)), (1.73f, E(1f, 1.4f, 0f, 0f, 0.01f)), (1.95f, Happy),
                        (2.15f, E(0.45f, 1.15f, 8f, brow: 0.012f, blush: 1.3f)), (2.55f, Happy), (3.05f, E(1f, 1.25f, -6f)),
                        (3.55f, Happy), (3.72f, E(0.1f, 1.15f, 10f, blush: 1.3f)), (4.35f, E(1f, 1.35f, 0f, 0f, 0.01f)),
                        (4.73f, E(1f, 1.5f, 0f, blush: 1.35f)));
                }

                case KnightEmoteId.Hay:     // pop-eyed fright, glances back, dizzy in the hay, drawn to the carrot, caught out
                {
                    var p = Keys(t,
                        (0f, E()), (0.10f, E(1f, 1.75f, -16f, brow: 0.016f)), (0.60f, E(1f, 1.3f, -18f)),
                        (0.86f, E(1f, 1.35f, -18f, -0.024f)), (1.12f, E(1f, 1.3f, -18f, 0.01f)), (1.27f, E(1f, 1.35f, -18f, -0.024f)),
                        (1.60f, E(1f, 1.7f, -10f)), (1.84f, E(0.1f, 1.15f, -18f)), (3.30f, E(1f, 1.15f, -8f, 0f, 0.012f)),
                        (3.72f, E(1f, 1.6f, 0f, 0.02f, brow: 0.014f, blush: 1.25f)), (4.18f, E(1f, 1.75f, 0f, 0.022f, brow: 0.016f, blush: 1.35f)),
                        (4.62f, E(0.12f, 1.15f, -12f, blush: 1.35f)), (5.10f, E(1f, 1.55f, -6f, brow: 0.014f)),
                        (5.24f, E(1f, 1.4f, -8f, -0.024f, blush: 1.45f)), (5.42f, E(0.1f, 1.1f, -12f, blush: 1.4f)),
                        (5.80f, E(0.5f, 1f, -6f, 0.016f, 0.006f, blush: 1.3f)), (5.96f, E()));
                    return Dizzy(p, t, 2.34f, 2.75f);
                }

                case KnightEmoteId.Fury:
                {
                    var p = Keys(t,
                        (0f, E(0.6f, 1.15f, 34f, brow: -0.01f)), (0.86f, E(0.2f, 1.15f, 34f, brow: -0.012f)),
                        (1.02f, E(1f, 1.55f, 30f, brow: 0.004f, blush: 1.3f)), (1.84f, E(0.2f, 1.2f, 34f, brow: -0.012f)),
                        (2.00f, E(0.75f, 1.3f, 34f, 0.018f, brow: -0.008f, blush: 1.25f)), (3.72f, E(0.1f, 1.15f, 30f, brow: -0.012f)),
                        (4.04f, E(0.1f, 1.2f, -14f)), (4.62f, E(1f, 1.35f, 0f, -0.016f)),
                        (4.86f, E(0.38f, 1.15f, 8f, brow: 0.014f, blush: 1.35f)), (5.18f, E(1f, 1.6f, -14f)),
                        (5.78f, E(0.45f, 1.05f, -14f)), (5.88f, E()));
                    return Dizzy(p, t, 5.22f, 5.72f);
                }
            }
            return E();
        }
    }
}
